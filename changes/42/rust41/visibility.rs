// Immutable portal graph. Rust only sees flat value arrays pinned for this call.
// Each camera/light gets its own traversal; no cross-camera visibility state.
type V=[f32;3];
type P=[f32;4];
type Box3=[f32;6]; // center, extents

#[repr(C)]
#[derive(Clone,Copy)]
pub struct Gate { next:i32, b:Box3, corners:[V;4], plane:P }

fn sub(a:V,b:V)->V { [a[0]-b[0],a[1]-b[1],a[2]-b[2]] }
fn side(a:V,b:V,eye:V)->P {
 let [x,y,z]=sub(b,a);
 let [i,j,k]=sub(eye,a);
 let (nx,ny,nz)=(y*k-z*j,z*i-x*k,x*j-y*i);
 let len=(nx*nx+ny*ny+nz*nz).sqrt();
 let [u,v,w]=if len>1e-5 {[nx/len,ny/len,nz/len]}else{[0.;3]};
 [u,v,w,-(u*a[0]+v*a[1]+w*a[2])]
}
fn inside(ps:&[P],b:&Box3)->bool{
 for &[x,y,z,d] in ps{
  let center=x*b[0]+y*b[1]+z*b[2];
  let radius=x.abs()*b[3]+y.abs()*b[4]+z.abs()*b[5];
  if center+radius+d<=0. {return false}
 }
 true
}

struct Walk<'a> {
 offsets:&'a [i32], gates:&'a [Gate], goals:&'a [Box3], eye:V,
 planes:[P;160], out:&'a mut [i32], seen:&'a mut [u8], n:usize, budget:usize
}
impl Walk<'_>{
 fn visit(&mut self,room:usize,prev:usize,depth:usize,base:usize)->bool{
  if self.seen[room]==0{
   self.seen[room]=1;self.out[self.n]=room as i32;self.n+=1;
  }
  let start=self.offsets[room] as usize;
  let end=self.offsets[room+1] as usize;
  if start>end||end>self.gates.len(){return false}
  for k in start..end{
   if self.budget==0{return false} self.budget-=1;
   let g=&self.gates[k];
   let next=g.next as usize;
   if next==prev||!inside(&self.planes[..base],&g.b){continue}
   if next>=self.seen.len()||depth>=31{return false}
   for j in 0..4{
    self.planes[base+j]=side(g.corners[j],g.corners[(j+1)%4],self.eye);
   }
   self.planes[base+4]=g.plane;
   if !self.goals.is_empty(){
    // First entry is the combined bounding box, other entries are individual goals.
    let ps=&self.planes[base..base+5];
    if !inside(ps,&self.goals[0])||!self.goals[1..].iter().any(|b|inside(ps,b)){continue}
   }
   // A tile reached from another branch may expose different portals.
   // Deduplicate the output only, never the traversal.
   if !self.visit(next,room,depth+1,base+5){return false}
  }
  true
 }
}
#[no_mangle]
pub unsafe extern "C" fn lx_visibility(offsets:*const i32,n:i32,gates:*const Gate,m:i32,origin:i32,
 eye:*const V,frustum:*const P,goals:*const Box3,ng:i32,out:*mut i32,seen:*mut u8)->i32{
 if !(1..=65536).contains(&n)||!(1..=1048576).contains(&m)||!(0..n).contains(&origin)||
    !(0..=65537).contains(&ng)||offsets.is_null()||gates.is_null()||out.is_null()||seen.is_null()||eye.is_null()||
    (frustum.is_null()&&goals.is_null())||(frustum.is_null()&&ng<2){return -1}
 use std::slice::{from_raw_parts as read,from_raw_parts_mut as write};
 let mut w=Walk{offsets:read(offsets,n as usize+1),gates:read(gates,m as usize),
  goals:if frustum.is_null(){read(goals,ng as usize)}else{&[]},eye:*eye,
  planes:[[0.;4];160],out:write(out,n as usize),seen:write(seen,n as usize),n:0,budget:32768};
 w.seen.fill(0);
 let base=if frustum.is_null(){0}else{w.planes[..5].copy_from_slice(read(frustum,5));5};
 if w.visit(origin as usize,usize::MAX,0,base){w.n as i32}else{-1}
}
#[cfg(test)]
mod tests{
 use super::*;
 fn gate(x:f32,z:f32,next:i32)->Gate{
  Gate{next,b:[x,0.,z,1.,1.,0.],corners:[[x+1.,-1.,z],[x+1.,1.,z],[x-1.,1.,z],[x-1.,-1.,z]],plane:[0.,0.,1.,-z-0.001]}
 }
 fn check(g:&[Gate],offs:&[i32],cam:Option<&[P;5]>,targets:&[Box3])->i32{
  let mut ids=[0;40];let mut seen=[0;40];
  unsafe{lx_visibility(offs.as_ptr(),offs.len() as i32-1,g.as_ptr(),g.len() as i32,0,&[0.;3],
    cam.map_or(std::ptr::null(),|a|a.as_ptr()),targets.as_ptr(),targets.len() as i32,ids.as_mut_ptr(),seen.as_mut_ptr())}
 }
 #[test]fn independent_views(){
  let g=[gate(0.,1.,1),gate(0.,1.,0),gate(0.,2.,2),gate(7.,2.,3)];
  let o=[0,1,4,4,4];
  assert_eq!(check(&g,&o,Some(&[[0.,0.,1.,0.];5]),&[]),3);
  assert_eq!(check(&g,&o,Some(&[[0.,0.,-1.,0.];5]),&[]),1);
  assert_eq!(check(&g,&o,None,&[[0.,0.,4.,0.5,0.5,0.5];2]),3);
  assert_eq!(check(&g,&o,None,&[[18.,0.,4.,0.5,0.5,0.5];2]),1);
 }
 #[test]fn bounds_and_fallback(){
  assert!(!inside(&[[1.,0.,0.,0.]],&[-1.,0.,0.,1.,1.,1.]));
  assert_eq!(check(&[gate(0.,1.,7)],&[0,1],Some(&[[0.,0.,1.,0.];5]),&[]),-1);
  assert_eq!(check(&[gate(0.,1.,1)],&[0,2,2],Some(&[[0.,0.,1.,0.];5]),&[]),-1);
 }
 #[test]fn alternate_paths(){
  let g=[gate(-3.,1.,1),gate(3.,1.,1),gate(6.,2.,2)];
  assert_eq!(check(&g,&[0,2,3,3],Some(&[[0.,0.,1.,0.];5]),&[]),3);
 }
}
