include!("tile_offsets.rs");

// The split interior bases use a different UnityFS layout from .lethalbundle.
// Stream intact blocks verbatim. Rebuild only blocks containing an audio flag.
fn tile_pack(src:&Path, dst:&Path)->R<()> {
    let name=src.file_name().and_then(|n|n.to_str()).ok_or_else(bad)?;
    let mut pending=tile_offsets(name);
    check(!pending.is_empty())?;
    let file=File::open(src)?;
    let len=file.metadata()?.len();
    let mut f=BufReader::with_capacity(CHUNK,file);
    let mut head=[0u8;64]; f.read_exact(&mut head)?;
    let sig=b"UnityFS\0\0\0\0\x085.x.x\x002022.3.62f2\0";
    check(head.starts_with(sig))?;
    let s=sig.len();
    let c=be(&head[s+8..]);let r=be(&head[s+12..]);
    check(be(&head[s+16..])==194 && (1..65536).contains(&c) &&
          (64..65536).contains(&r) && len>=64+c as u64 &&
          u64::from_be_bytes(head[s..s+8].try_into().unwrap())==len)?;
    let end=len-c as u64;
    f.seek(SeekFrom::Start(end))?;
    let mut compressed=vec![0u8;c];f.read_exact(&mut compressed)?;
    let mut idx=lz4_flex::block::decompress(&compressed,r).map_err(|_|bad())?;
    check(idx.len()==r && idx[..16]==[0;16])?;
    let count=be(&idx[16..]);
    check((1..=4096).contains(&count)&&20+count*10+12<=r)?;
    check(be(&idx[20+count*10..])==3 && idx[24+count*10..32+count*10]==[0;8])?;
    f.seek(SeekFrom::Start(64))?;
    let output=OpenOptions::new().create_new(true).write(true).open(dst)?;
    let mut w=BufWriter::with_capacity(CHUNK*2,output);
    w.write_all(&head)?;
    let mut block=vec![0u8;CHUNK];
    let mut pos=0;
    for i in 0..count {
        let entry=&mut idx[20+i*10..30+i*10];
        let n=be(entry);let m=be(&entry[4..]);
        let mode=u16::from_be_bytes([entry[8],entry[9]]);
        check((1..=CHUNK).contains(&n)&&(1..=n).contains(&m)&&
              (mode==2 || (mode==0 && n==m)))?;
        f.read_exact(&mut block[..m])?;
        if pending.first().is_some_and(|&a|a<pos+n) {
            let mut raw=if mode==0 {block[..m].to_vec()} else {
                lz4_flex::block::decompress(&block[..m],n).map_err(|_|bad())?
            };
            check(raw.len()==n)?;
            apply(&mut raw,pos,&mut pending)?;
            let packed=lz4_flex::block::compress(&raw);
            if packed.len()<n {
                put(&mut entry[4..],packed.len());entry[9]=2;w.write_all(&packed)?;
            }else{
                put(&mut entry[4..],n);entry[9]=0;w.write_all(&raw)?;
            }
        }else{w.write_all(&block[..m])?;}
        pos+=n;
    }
    check(pending.is_empty() && f.stream_position()?==end)?;
    let packed=lz4_flex::block::compress(&idx);
    w.write_all(&packed)?;
    let size=w.stream_position()?;
    head[s..s+8].copy_from_slice(&size.to_be_bytes());
    put(&mut head[s+8..],packed.len());
    w.seek(SeekFrom::Start(0))?;w.write_all(&head)?;w.flush()
}
#[cfg(test)]
mod tile_tests{
 use super::*;
 #[test] fn unknown(){assert!(tile_offsets("no.base").is_empty());}
 #[test] fn ordered(){
  for line in include_str!("../tiles.txt").lines(){
   let name=format!("{}.base",line.split('|').nth(2).unwrap());
   let offsets=tile_offsets(&name);
   assert!(!offsets.is_empty()&&offsets.windows(2).all(|s|s[1]>s[0]));
   assert!(offsets.iter().all(|n|n%4==0));
  }
 }
}
