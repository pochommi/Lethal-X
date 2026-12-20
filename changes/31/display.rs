type V = [f32;3];
#[repr(C)]
#[derive(Copy,Clone)]
pub struct Box3 { c: V, e: V }
impl Box3 {
 fn lo(self,i:usize)->f32{self.c[i]-self.e[i]}
 fn hi(self,i:usize)->f32{self.c[i]+self.e[i]}
 fn valid(self)->bool {(0..3).all(|i| self.c[i].is_finite() && self.e[i].is_finite() && self.e[i]>=0.)}
}
fn dist(a:V,b:V)->f32 {
 let [x,y,z]=[a[0]-b[0],a[1]-b[1],a[2]-b[2]];
 (x*x+y*y+z*z).sqrt()
}
// Stable selection follows UniversalRadar 1.2.4, including its running
// fallback for oversized terrain. No dictionary or sort of rejected entries.
#[no_mangle]
pub unsafe extern "C" fn lx_terrain_choices(nav:*const Box3,items:*const Box3,n:i32,ship:*const V,limit:i32,best:i32,out:*mut i32)->i32 {
 if nav.is_null()||items.is_null()||ship.is_null()||out.is_null()||!(1..=100000).contains(&n)||!(*nav).valid(){return -1}
 let a=*nav;
 let mut valid=Vec::new();
 let mut fallback=None;
 let mut key=(0,1_000_000f32);
 let mut winner=(-1,f32::INFINITY);
 for (i,&b) in std::slice::from_raw_parts(items,n as usize).iter().enumerate(){
  if !b.valid(){return -1}
  let dx=dist(*ship,b.c);
  if (0..3).any(|j|a.hi(j)<b.lo(j)||a.lo(j)>b.hi(j)){
   if key.0!=0||dx>=key.1{continue}
   key.1=dx;
  }else{
   let mut good=true;
   for j in [0,2]{
    let d=b.e[j]*2.-a.e[j]*2.;
    if (b.hi(j)>a.hi(j)||b.lo(j)<a.lo(j)) && d>a.e[j]*2.*15.{
     good=false;
     if key.0==0||d<key.1{key=(1,d)}
    }
   }
   if good {valid.push((i,dx));continue}
  }
  if key.0>winner.0||key.0==winner.0&&key.1<winner.1{winner=key;fallback=Some(i)}
 }
 valid.sort_unstable_by(|a,b|a.1.total_cmp(&b.1).then(a.0.cmp(&b.0)));
 let count=valid.len().min(limit.max(0) as usize);
 if count==0&&best!=0 {
  if let Some(i)=valid.first().map(|v|v.0).or(fallback){*out=i as i32;return 1}
 }
 for (j,x) in valid.iter().take(count).enumerate(){*out.add(j)=x.0 as i32;}
 count as i32
}

#[no_mangle]
pub unsafe extern "C" fn lx_skin_bounds(items:*const Box3,n:i32,out:*mut Box3)->i32{
 if items.is_null()||out.is_null()||!(1..=4096).contains(&n){return 0}
 let mut low=[f32::INFINITY;3];let mut high=[f32::NEG_INFINITY;3];
 for &b in std::slice::from_raw_parts(items,n as usize){
  if !b.valid(){return 0}
  for j in 0..3{low[j]=low[j].min(b.lo(j));high[j]=high[j].max(b.hi(j));}
 }
 let mut result=Box3{c:[0.;3],e:[0.;3]};
 for j in 0..3 {result.e[j]=(high[j]-low[j])*0.5;result.c[j]=low[j]+result.e[j];}
 *out=result;1
}

#[no_mangle]
pub unsafe extern "C" fn lx_hud_points(c:*const V,p:*mut V,n:i32,flip:i32)->i32{
 if c.is_null()||p.is_null()||!(1..=4096).contains(&n){return 0}
 let corners=std::slice::from_raw_parts(c,4);
 let [a,b,d,e]=if flip==0{[0,3,1,2]}else{[3,0,2,1]};
 for v in std::slice::from_raw_parts_mut(p,n as usize){
  let x=v[0].clamp(0.,1.);let y=v[1].clamp(0.,1.);
  for j in 0..3{
   let l=corners[a][j]+(corners[b][j]-corners[a][j])*x;
   let r=corners[d][j]+(corners[e][j]-corners[d][j])*x;
   v[j]=l+(r-l)*y;
  }
 }
 n
}
// 0 outside, 1 should raycast, -1 preserve original near numerical boundaries.
#[no_mangle]
pub unsafe extern "C" fn lx_sight_gate(v:*const V,range:i32,width:f32,near:f32)->i32{
 if v.is_null()||!near.is_finite()||!width.is_finite(){return -1}
 let s=std::slice::from_raw_parts(v,4);
 let d=dist(s[0],s[3]);
 if !d.is_finite()||(d-range as f32).abs()<0.001||(d-near).abs()<0.001{return -1}
 if d>=range as f32{return 0}
 if d<near{return 1}
 let mut dot=0.;let mut ff=0.;let mut dd=0.;
 for i in 0..3{let f=s[2][i];let u=s[3][i]-s[1][i];dot+=u*f;ff+=f*f;dd+=u*u;}
 let size=(ff*dd).sqrt();
 if !size.is_finite()||size<1e-7||!(0.0..=180.0).contains(&width){return -1}
 let margin=dot/size-width.to_radians().cos();
 if margin.abs()<0.00002{return -1}
 (margin>0.) as i32
}
#[cfg(test)]
mod tests{
 use super::*;
 #[test]fn hud(){unsafe{
 let c=[[0.,0.,0.],[0.,4.,2.],[8.,4.,2.],[8.,0.,0.]];
 let mut p=[[0.25,0.5,0.],[1.,0.,1.]];
 assert_eq!(lx_hud_points(c.as_ptr(),p.as_mut_ptr(),2,1),2);
 assert_eq!(p,[[6.,2.,1.],[0.,0.,0.]]);
 }}
 #[test]fn gates(){unsafe{
 let mut v=[[0.;3],[0.;3],[0.,0.,1.],[0.,0.,4.]];
 assert_eq!(lx_sight_gate(v.as_ptr(),5,45.,-1.),1);
 assert_eq!(lx_sight_gate(v.as_ptr(),4,45.,-1.),-1);
 v[3][2]= -4.;assert_eq!(lx_sight_gate(v.as_ptr(),5,45.,-1.),0);
 assert_eq!(lx_sight_gate(v.as_ptr(),5,45.,4.5),1);
 }}
 #[test]fn radar_and_skin(){unsafe{
 let a=Box3{c:[0.;3],e:[1.;3]};
 let list=[Box3{c:[2.,0.,0.],..a},a,a];
 let mut out=[-1;3];let mut b=a;
 assert_eq!(lx_terrain_choices(&a,list.as_ptr(),3,&a.c,2,1,out.as_mut_ptr()),2);
 assert_eq!(out,[1,2,-1]);
 assert_eq!(lx_skin_bounds(list.as_ptr(),3,&mut b),1);assert_eq!(b.c,[1.,0.,0.]);assert_eq!(b.e,[2.,1.,1.]);
 let huge=Box3{e:[30.,1.,1.],..a};
 let options=[Box3{c:[6.,0.,0.],..a},huge];
 assert_eq!(lx_terrain_choices(&a,options.as_ptr(),2,&a.c,10,1,out.as_mut_ptr()),1);assert_eq!(out[0],1);
 }}
}
