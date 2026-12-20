use std::{collections::HashSet, slice};
/// Unity stores PPtr as a little endian i32 file index and i64 object ID.
/// Reject even potential references from unknown component formats.
#[no_mangle]
pub unsafe extern "C" fn isolate_mesh(data:*const u8,n:usize,ids:*mut i64,count:usize)->usize{
 if data.is_null() || ids.is_null() || count==0 {return 0;}
 let bytes=slice::from_raw_parts(data,n);
 let ids=slice::from_raw_parts_mut(ids,count);
 let mut candidates:HashSet<_>=ids.iter().copied().collect();
 let mut first=[false;65536];
 for id in ids.iter(){first[*id as u16 as usize]=true;}
 for w in bytes.windows(12){
  if w[0]==0 && w[1]==0 && w[2]==0 && w[3]==0 && first[u16::from_le_bytes([w[4],w[5]]) as usize]{
   candidates.remove(&i64::from_le_bytes(w[4..].try_into().unwrap()));
  }
 }
 let mut write=0;
 for i in 0..count {if candidates.contains(&ids[i]){ids[write]=ids[i];write+=1;}}
 write
}
#[test] fn refs(){
 let mut a=[3,5,-8]; let mut buf=vec![1,0,0,0,0];buf.extend_from_slice(&5i64.to_le_bytes());
 unsafe{assert_eq!(isolate_mesh(buf.as_ptr(),buf.len(),a.as_mut_ptr(),3),2);}
 assert_eq!(a[..2],[3,-8]);
}
