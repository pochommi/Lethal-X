//! Audio-aware local UnityFS-v8 repacker. Only the single-block LZMA layout in the
//! CelestiX inventory is supported. Never mutate the source file.
use std::{fs::{File,OpenOptions},io::{self,Read,Write,Seek,SeekFrom,BufReader,BufWriter},path::Path};
use lzma_rust2::LzmaReader;
include!("audio.rs");
include!("tiles.rs");
const CHUNK:usize=128*1024;
type R<T>=io::Result<T>;
fn bad()->io::Error{io::Error::from(io::ErrorKind::InvalidData)}
fn check(b:bool)->R<()>{if b {Ok(())}else{Err(bad())}}
fn be(b:&[u8])->usize{u32::from_be_bytes(b[..4].try_into().unwrap()) as usize}
fn put(out:&mut [u8],v:usize){out[..4].copy_from_slice(&(v as u32).to_be_bytes());}
pub fn convert(src:&Path,dst:&Path)->R<()> {
 if src.extension().is_some_and(|n|n=="base"){return tile_pack(src,dst)}
 let mut pending=offsets(src.file_name().and_then(|n|n.to_str()).ok_or_else(bad)?);
 let source=File::open(src)?;
 let len=source.metadata()?.len();
 let mut f=BufReader::with_capacity(CHUNK,source);
 let mut head=[0u8;128]; f.read_exact(&mut head)?;
 check(head.starts_with(b"UnityFS\0\0\0\0\x08"))?;
 let mut s=12;
 for _ in 0..2{s+=head[s..].iter().position(|&x|x==0).ok_or_else(bad)?+1;check(s<100)?;}
 let start=(s+20+15)&!15;
 check(u64::from_be_bytes(head[s..s+8].try_into().unwrap())==len && be(&head[s+16..])==579)?;
 let cn=be(&head[s+8..]);let rn=be(&head[s+12..]);
 check((34..1048576).contains(&rn)&&cn>0&&cn<1048576)?;
 f.seek(SeekFrom::Start(start as u64))?;
 let mut compressed=vec![0;cn]; f.read_exact(&mut compressed)?;
 let info=lz4_flex::block::decompress(&compressed,rn).map_err(|_|bad())?;
 check(info.len()==rn&&be(&info[16..])==1&&info[28..30]==[0,65])?;
 let total=be(&info[20..]);let data=(start+cn+15)&!15;
 check((1..536870912).contains(&total)&&(data+be(&info[24..])) as u64==len)?;
 f.seek(SeekFrom::Start(data as u64))?;
 let mut props=[0u8;5];f.read_exact(&mut props)?;
 let dict=u32::from_le_bytes(props[1..].try_into().unwrap());
 check(dict<=64*1024*1024)?;
 let mut dec=LzmaReader::new_with_props(f,total as u64,props[0],dict,None)?;
 let count=total.div_ceil(CHUNK);
 let mut index=vec![0u8;rn+10*(count-1)];
 index[..16].copy_from_slice(&info[..16]);put(&mut index[16..],count);
 index[20+count*10..].copy_from_slice(&info[30..]); // exact original directory
 let offset=(start+index.len()+15)&!15;
 let file=OpenOptions::new().create_new(true).write(true).open(dst)?;
 let mut w=BufWriter::with_capacity(CHUNK*2,file);
 w.seek(SeekFrom::Start(offset as u64))?;
 let mut buf=vec![0u8;CHUNK];
 let mut encoded=vec![0u8;lz4_flex::block::get_maximum_output_size(CHUNK)];
 let mut decoded=vec![0u8;CHUNK];
 for i in 0..count {
   let n=(total-i*CHUNK).min(CHUNK);let src=&mut buf[..n];
   dec.read_exact(src)?; apply(src,i*CHUNK,&mut pending)?;
   let end=lz4_flex::block::compress_into(src,&mut encoded).map_err(|_|bad())?;
   let entry=&mut index[20+i*10..];put(entry,n);
   if end<n {
     let dst=&encoded[..end];
     let got=lz4_flex::block::decompress_into(dst,&mut decoded[..n]).map_err(|_|bad())?;
     check(got==n&&decoded[..n]==*src)?;
     put(&mut entry[4..],end);entry[9]=2;w.write_all(dst)?;
   }else{put(&mut entry[4..],n);w.write_all(src)?;}
 }
 check(pending.is_empty())?; let size=w.stream_position()?;
 head[s..s+8].copy_from_slice(&size.to_be_bytes());
 put(&mut head[s+8..],index.len());put(&mut head[s+12..],index.len());
 put(&mut head[s+16..],576); // combined directory, uncompressed index, aligned blocks
 w.seek(SeekFrom::Start(0))?;w.write_all(&head[..start])?;w.write_all(&index)?;w.flush()?;
 Ok(())
}
#[cfg(windows)]
unsafe fn path(p:*const u16,n:i32)->Option<std::path::PathBuf>{
 use std::os::windows::ffi::OsStringExt;
 if p.is_null() || !(1..32767).contains(&n){return None}
 Some(std::ffi::OsString::from_wide(std::slice::from_raw_parts(p,n as usize)).into())
}
/// # Safety
/// Caller provides two valid UTF-16 paths and their sizes in UTF-16 code units.
#[cfg(windows)]
#[no_mangle]
pub unsafe extern "C" fn lx_pack(a:*const u16,na:i32,b:*const u16,nb:i32)->i32 {
 std::panic::catch_unwind(||{
  let (Some(src),Some(dst))=(path(a,na),path(b,nb)) else{return -2};
  if convert(&src,&dst).is_ok(){1}else{0}
 }).unwrap_or(-1)
}
// File-integrity check for the signed catalogue, on the background worker only.
#[cfg(windows)]
#[no_mangle]
pub unsafe extern "C" fn lx_verify(a:*const u16,na:i32,expected:*const u8)->i32 {
 use sha2::{Sha256,Digest};
 std::panic::catch_unwind(||{
  let Some(p)=path(a,na) else{return 0};
  if expected.is_null(){return 0}
  let Ok(mut f)=File::open(p) else{return 0};
  let mut h=Sha256::new();
  let mut buf=vec![0u8;256*1024];
  loop{
    match f.read(&mut buf){
     Ok(0)=>break,Ok(n)=>h.update(&buf[..n]),Err(_)=>return 0,
    }
  }
  (h.finalize().as_slice()==std::slice::from_raw_parts(expected,32)) as i32
 }).unwrap_or(0)
}


