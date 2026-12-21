// Pure numerical kernels. Positions never outlive the caller's pinned arrays.
type V=[f32;3];
fn dist(p:V,t:V)->f32{
 let x=p[0]-t[0];let y=p[1]-t[1];let z=p[2]-t[2];
 x*x+y*y+z*z
}

// low bits retain the original index. PathfindingLagFix reverses ties for farthest.
#[no_mangle]
pub unsafe extern "C" fn lx_order_ai(p:*const V,n:i32,x:f32,y:f32,z:f32,far:i32,keys:*mut u64)->i32{
 if p.is_null()||keys.is_null()||!(1..=65536).contains(&n){return 0;}
 let vs=std::slice::from_raw_parts(p,n as usize);
 let out=std::slice::from_raw_parts_mut(keys,n as usize);
 for (i,&v) in vs.iter().enumerate(){
  let d=dist(v,[x,y,z]);if !d.is_finite(){return 0;}
  out[i]=((d.to_bits() as u64)<<32)|i as u64;
 }
 out.sort_unstable();
 if far!=0{out.reverse();}
 n
}

// mode 0: SmartRoaming. mode 1: MaskedAIRevamp.PickCorner.
#[no_mangle]
pub unsafe extern "C" fn lx_scan_ai(p:*const V,n:i32,origin:*const V,partner:*const V,r2:f32)->u32{
 if p.is_null()||origin.is_null()||!(1..=32).contains(&n){return 0;}
 let mut mask=0;
 for (i,&v) in std::slice::from_raw_parts(p,n as usize).iter().enumerate(){
  let accept=if partner.is_null(){dist(v,*origin)<r2}
    else {(25.0..=144.0).contains(&dist(v,*partner))&&dist(v,*origin)<=144.0};
  if accept{mask|=1<<i;}
 }
 mask
}
#[no_mangle]
pub unsafe extern "C" fn lx_route_ai(p:*const V,n:i32)->f32{
 if p.is_null()||!(1..=65536).contains(&n){return -1.;}
 std::slice::from_raw_parts(p,n as usize).windows(2)
  .fold(0.,|sum,w|sum+dist(w[0],w[1]).sqrt())
}
#[cfg(test)] mod tests{
 use super::*;
 #[test]fn order_matches_lagfix(){
  let p:Vec<_>=(0..125).map(|j|[(j%11) as f32,(j%7) as f32,0.]).collect();
  for far in [false,true]{
   let mut expected:Vec<_>=(0..p.len()).collect();let t=[2.,1.,0.];
   for j in 1..p.len(){
    let mut k=j;
    while k>0&&!((dist(p[expected[k-1]],t)<=dist(p[expected[k]],t))^far){expected.swap(k-1,k);k-=1;}
   }
   let mut keys=vec![0;p.len()];
   unsafe{assert_eq!(lx_order_ai(p.as_ptr(),125,2.,1.,0.,far as i32,keys.as_mut_ptr()),125);}
   assert_eq!(keys.iter().map(|k|*k as u32 as usize).collect::<Vec<_>>(),expected);
  }
 }
 #[test]fn radius_and_route(){
  let a=[0.,0.,0.];let p=[a,[3.,4.,0.],[3.,4.,12.],[12.,0.,0.]];
  unsafe{
   assert_eq!(lx_route_ai(p.as_ptr(),3),17.);
   assert_eq!(lx_scan_ai(p.as_ptr(),4,&a,&a,0.),10);
   assert_eq!(lx_scan_ai(p.as_ptr(),4,&a,std::ptr::null(),25.),1);
   assert_eq!(lx_scan_ai(p.as_ptr(),33,&a,&a,0.),0);
  }
 }
}
