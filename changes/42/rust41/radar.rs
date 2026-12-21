//! One exact topology, one writable Unity mesh, no unmanaged pointer escapes this call.
//! Vertices consist of position, area-weighted normal and UV0 (8 contiguous f32s).
use std::{slice,thread};

type Vertex = [f32;8];
struct Grid<'a> {
    n:usize,
    size:[f32;3],
    h:&'a [f32],
    solid:&'a [u8],
}
impl Grid<'_> {
    // Each quad uses (A,C,B) and (B,C,D). For each incident triangle,
    // the upward cross product divided by dx*dz is (-dh/dx,1,-dh/dz).
    // Only read immutable height/holes arrays so stripes never race on shared edges.
    #[inline]
    fn normal(&self,x:usize,z:usize,gx:f32,gz:f32)->[f32;3]{
        let n=self.n; let last=n-1; let j=z*n+x; let k=z*last+x;
        let h=self.h; let cells=self.solid;
        let (mut sx,mut sy,mut sz)=(0.0,0.0,0.0);
        if x<last && z<last && cells[k]!=0 {
            sx+=h[j]-h[j+1]; sz+=h[j]-h[j+n];sy+=1.0;
        }
        if x>0 && z>0 && cells[k-n]!=0 {
            sx+=h[j-1]-h[j];sz+=h[j-n]-h[j];sy+=1.0;
        }
        if x>0 && z<last && cells[k-1]!=0 {
            sx+=h[j-1]-h[j]+(h[j+n-1]-h[j+n]);
            sz+=h[j-1]-h[j+n-1]+(h[j]-h[j+n]);sy+=2.0;
        }
        if x<last && z>0 && cells[k-last]!=0 {
            sx+=h[j-n]-h[j-n+1]+(h[j]-h[j+1]);
            sz+=h[j-n]-h[j]+(h[j-n+1]-h[j+1]);sy+=2.0;
        }
        if sy==0.0 {return [0.0,1.0,0.0]}
        sx*=gx;sz*=gz;
        let r=(sx*sx+sy*sy+sz*sz).sqrt().recip();
        [sx*r,sy*r,sz*r]
    }
    fn stripe(&self,first:usize,v:&mut [Vertex],ix:&mut [i32])->Option<[f32;2]>{
        let n=self.n; let last=n-1;
        let u=1.0/last as f32;
        let [w,y,d]=self.size;
        let gx=y/(w*u);let gz=y/(d*u);
        let mut min=f32::INFINITY; let mut max=f32::NEG_INFINITY;
        let mut count=0;
        for (dz,row) in v.chunks_exact_mut(n).enumerate(){
            let z=first+dz;let tz=z as f32*u;
            for (x,pt) in row.iter_mut().enumerate(){
                let j=z*n+x;
                let tx=x as f32*u;
                let elev=self.h[j]*y;
                if !elev.is_finite(){return None}
                min=min.min(elev);max=max.max(elev);
                let [a,b,c]=self.normal(x,z,gx,gz);
                *pt=[tx*w,elev,tz*d,a,b,c,tx,tz];
                if x<last && z<last && self.solid[z*last+x]!=0 {
                    let i=j as i32;let k=i+n as i32;
                    ix[count..count+6].copy_from_slice(&[i,k,i+1,i+1,k,k+1]);count+=6;
                }
            }
        }
        (count==ix.len()).then_some([min,max])
    }
}
// Exact index count is computed before spawning workers, so each stripe writes
// compact triangles at the final position, even for irregular holes.
fn build(g:&Grid,v:&mut [Vertex],ix:&mut [i32],workers:usize)->Option<([f32;2],usize)>{
    let n=g.n;
    let rows=n.div_ceil(workers.clamp(1,4));
    let mut bounds=[None;4]; let mut count=0;
    let ok=thread::scope(|scope|{
        let mut remaining=ix;
        for (s,(chunk,out)) in v.chunks_mut(n*rows).zip(&mut bounds).enumerate(){
            let z=s*rows;
            let end=(z+rows).min(n-1);
            let len=g.solid[z*(n-1)..end*(n-1)].iter().filter(|&&b|b!=0).count()*6;
            count+=len;
            let (tri,next)=remaining.split_at_mut(len);remaining=next;
            let mut work=move || *out=g.stripe(z,chunk,tri);
            if z+rows>=n {work();}
            else if thread::Builder::new().spawn_scoped(scope,work).is_err(){return false;}
        }
        true
    });
    if !ok||count==0{return None}
    let mut lo=f32::INFINITY;let mut hi=f32::NEG_INFINITY;
    for b in bounds.iter().take(n.div_ceil(rows)){
        let [min,max]=(*b)?;lo=lo.min(min);hi=hi.max(max);
    }
    Some(([lo,hi],count))
}
/// # Safety
/// Caller pins n*n f32 heights, (n-1)^2 byte cells, n*n vertices of eight
/// floats, 6*(n-1)^2 signed indices and two floats for bounds, all disjoint.
#[no_mangle]
pub unsafe extern "C" fn lx_radar41(n:i32,w:f32,y:f32,d:f32,h:*const f32,solid:*const u8,
        vertices:*mut Vertex,indices:*mut i32,bounds:*mut f32)->i32{
    if !(2..=1025).contains(&n)||h.is_null()||solid.is_null()||vertices.is_null()||indices.is_null()||bounds.is_null()
        || ![w,y,d].iter().all(|v|v.is_finite()&&(0.001..=1.0e6).contains(v)){return -1}
    std::panic::catch_unwind(||{
        let n=n as usize;let area=(n-1)*(n-1);
        let g=Grid{n,size:[w,y,d],h:slice::from_raw_parts(h,n*n),solid:slice::from_raw_parts(solid,area)};
        let workers=if n>=257{thread::available_parallelism().map_or(1,|p|p.get().min(4))}else{1};
        if let Some((b,count))=build(&g,slice::from_raw_parts_mut(vertices,n*n),slice::from_raw_parts_mut(indices,area*6),workers){
            bounds.copy_from_nonoverlapping(b.as_ptr(),2);count as i32
        }else{-1}
    }).unwrap_or(-1)
}
#[cfg(test)]
mod tests {
    use super::*;
    #[test] fn topology_normal_bounds_and_threads(){
        for n in [2,3,7,17,257,513]{
            let area=(n-1)*(n-1);
            let mut h=vec![0.0;n*n];let mut holes=vec![1u8;area];
            for (j,a) in h.iter_mut().enumerate(){*a=((j*7%119)as f32)/119.0;}
            for a in holes.iter_mut().skip(3).step_by(7){*a=0;}
            let g=Grid{n,h:&h,solid:&holes,size:[128.,8.,256.]};
            let mut v=vec![[0.;8];n*n];let mut ix=vec![-1;area*6];
            let one=build(&g,&mut v,&mut ix,1).unwrap();
            let mut ref_ix=Vec::new();
            for z in 0..n-1 {for x in 0..n-1 {
                if holes[z*(n-1)+x]!=0{
                    let a=(z*n+x)as i32;let b=a+n as i32;
                    ref_ix.extend([a,b,a+1,a+1,b,b+1]);
                }
            }}
            assert_eq!(one.1,ref_ix.len());
            assert_eq!(&ix[..one.1],ref_ix.as_slice());
            let mut accum=vec![[0.0f32;3];n*n];
            for t in ref_ix.chunks_exact(3){
                let a=v[t[0]as usize];let b=v[t[1]as usize];let c=v[t[2]as usize];
                let s=[b[0]-a[0],b[1]-a[1],b[2]-a[2]];
                let d=[c[0]-a[0],c[1]-a[1],c[2]-a[2]];
                let normal=[s[1]*d[2]-s[2]*d[1],s[2]*d[0]-s[0]*d[2],s[0]*d[1]-s[1]*d[0]];
                for &j in t{for k in 0..3{accum[j as usize][k]+=normal[k];}}
            }
            for (j,pt) in v.iter().enumerate(){
                assert_eq!(pt[1],8.0*h[j]);
                assert!(one.0[0]<=pt[1]&&pt[1]<=one.0[1]);
                let a=accum[j];let len=(a[0]*a[0]+a[1]*a[1]+a[2]*a[2]).sqrt();
                if len>0.0 {for k in 0..3{assert!((pt[3+k]-a[k]/len).abs()<0.00001);}}
            }
            for workers in 2..=4 {
                let mut v2=vec![[0.;8];n*n];let mut ix2=vec![-1;area*6];
                assert_eq!(one,build(&g,&mut v2,&mut ix2,workers).unwrap());
                assert_eq!(v,v2);assert_eq!(ix,ix2);
            }
        }
    }
    #[test] fn invalid_and_empty(){
        let mut v=[[0.;8];4];let mut ix=[0;6];let mut b=[0.;2];
        for (n,h,s) in [(2,[0.;4],0),(2,[f32::NAN;4],1),(1026,[0.;4],1)]{
            unsafe{assert_eq!(lx_radar41(n,1.,1.,1.,h.as_ptr(),&s,v.as_mut_ptr(),ix.as_mut_ptr(),b.as_mut_ptr()),-1);}
        }
    }
}
