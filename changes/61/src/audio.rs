include!("offsets.rs");
// Source and output SHA256 checked by Memory.cs. Only modify the load type
// of known Vorbis clips, never audio data or directory offsets.
fn apply(data:&mut [u8], base:usize, pending:&mut &[usize])->R<()> {
 while let Some((&at,tail))=pending.split_first() {
  let i=at.checked_sub(base).ok_or_else(bad)?;
  if i>=data.len(){break}
  check(i%4==0 && data.get(i..i+4)==Some(&[0,0,0,0]))?;
  data[i]=1;
  *pending=tail;
 }
 Ok(())
}
#[cfg(test)]
mod tests {
 use super::*;
 #[test] fn boundary(){
  let mut a=[0u8;8];let mut p=&[4usize,8][..];
  apply(&mut a,0,&mut p).unwrap();assert_eq!(a,[0,0,0,0,1,0,0,0]);
  apply(&mut a,8,&mut p).unwrap();assert!(p.is_empty());assert_eq!(a[0],1);
 }
 #[test] fn reject_bad(){
  for i in [1,4,8] {assert!(apply(&mut [3;6],4,&mut &[i][..]).is_err());}
  assert!(apply(&mut [0;8],0,&mut &[0,0][..]).is_err());
 }
}
