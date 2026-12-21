//! Win64 C ABI. Inputs are pinned numeric buffers owned by the managed caller.
//! Never retain a managed pointer or access Unity on worker threads.
use std::{slice, thread};

fn rows(n: usize, first: usize, size: [f32;3], h: &[f32], solid: &[u8],
        vertices: &mut [[f32;3]], uv: &mut [[f32;2]], ix: &mut [i32]) -> usize {
    let unit=1.0/((n-1) as f32);
    let mut k=0;
    for (j,(v,t)) in vertices.iter_mut().zip(uv).enumerate() {
        let i=first*n+j;
        let (x,z)=(i%n,i/n);
        *t=[x as f32*unit,z as f32*unit];
        *v=[t[0]*size[0],h[i]*size[1],t[1]*size[2]];
        if x+1<n && z+1<n && solid[z*(n-1)+x]!=0 {
            let (a,b)=(i as i32,(i+n) as i32);
            ix[k..k+6].copy_from_slice(&[a,b,a+1,a+1,b,b+1]);
            k+=6;
        }
    }
    k
}

#[no_mangle]
pub unsafe extern "C" fn lx_grid(n:usize, sx:f32, sy:f32, sz:f32, h:*const f32, solid:*const u8,
                                vertices:*mut [f32;3], uv:*mut [f32;2], ix:*mut i32) -> i32 {
    if !(2..=1025).contains(&n) || h.is_null() || solid.is_null() || vertices.is_null() || uv.is_null() || ix.is_null() { return -1 }
    let (a,b)=(n*n,(n-1)*(n-1));
    let heights=slice::from_raw_parts(h,a);
    let holes=slice::from_raw_parts(solid,b);
    let v=slice::from_raw_parts_mut(vertices,a);
    let t=slice::from_raw_parts_mut(uv,a);
    let i=slice::from_raw_parts_mut(ix,b*6);
    let size=[sx,sy,sz];
    if n<257 { return rows(n,0,size,heights,holes,v,t,i) as i32 }
    let chunk=n.div_ceil(4);
    let stride=chunk*(n-1)*6;
    let mut counts=[0usize;4];
    let ok=thread::scope(|scope| {
        for (z,(((vs,ts),is),count)) in v.chunks_mut(chunk*n).zip(t.chunks_mut(chunk*n))
                .zip(i.chunks_mut(stride)).zip(counts.iter_mut()).enumerate() {
            let mut run=move || *count=rows(n,z*chunk,size,heights,holes,vs,ts,is);
            if z==3 { run(); }
            else if thread::Builder::new().spawn_scoped(scope,run).is_err(){return false}
        }
        true
    });
    if !ok { return -1 }
    let mut k=0;
    for (j,length) in counts.into_iter().enumerate(){
        if length>0 && k!=j*stride {i.copy_within(j*stride..j*stride+length,k);}
        k+=length;
    }
    k as i32
}

type Sphere=[f32;4]; // x, y, z, radius
type Eye=[f32;7];    // position, forward, cos(expanded half-FOV)
struct Bucket { center:Sphere, items:Vec<(usize,Sphere)> }
pub struct Index { buckets:Vec<Bucket>, count:usize }
fn visible(s:&Sphere, eye:&Eye, far:f32)->bool{
    let (x,y,z)=(s[0]-eye[0],s[1]-eye[1],s[2]-eye[2]);
    let d2=x*x+y*y+z*z;
    if d2 <= (18.0+s[3]).powi(2) {return true}
    if d2 > (far+s[3]).powi(2) {return false}
    let along=x*eye[3]+y*eye[4]+z*eye[5];
    along+2.0*s[3] >= d2.sqrt()*eye[6]
}
#[no_mangle]
pub unsafe extern "C" fn lx_index(ptr:*const Sphere, count:usize)->*mut Index {
    if count==0 || count>65536 || ptr.is_null(){return std::ptr::null_mut()}
    let mut map=std::collections::BTreeMap::new();
    for (i,s) in slice::from_raw_parts(ptr,count).iter().enumerate() {
        let key=[s[0],s[1],s[2]].map(|x|(x/16.0).floor() as i32);
        let b=map.entry(key).or_insert_with(||Bucket{center:[key[0] as f32*16.+8.,key[1] as f32*16.+8.,key[2] as f32*16.+8.,14.],items:Vec::new()});
        b.center[3]=b.center[3].max(14.+s[3]);
        b.items.push((i,*s));
    }
    Box::into_raw(Box::new(Index{buckets:map.into_values().collect(),count}))
}
#[no_mangle]
pub unsafe extern "C" fn lx_view(index:*const Index, ptr:*const Eye, n:usize, far:f32, result:*mut u8, len:usize)->i32 {
    if index.is_null()||ptr.is_null()||result.is_null()||n==0||n>32||(*index).count!=len {return -1}
    let eyes=slice::from_raw_parts(ptr,n);
    let out=slice::from_raw_parts_mut(result,len);
    out.fill(0);
    let mut shown=0;
    for b in &(*index).buckets {
        if !eyes.iter().any(|e|visible(&b.center,e,far)){continue}
        for (i,s) in &b.items {
            if eyes.iter().any(|e|visible(s,e,far)) {out[*i]=1;shown+=1;}
        }
    }
    shown
}
#[no_mangle]
pub unsafe extern "C" fn lx_free(p:*mut Index){if !p.is_null(){drop(Box::from_raw(p))}}

#[cfg(test)]
mod tests {
    use super::*;
    #[test] fn terrain_matches_managed_with_holes(){
        for n in [2,17,257,513,1025]{
            let h=vec![0.4f32;n*n];let mut holes=vec![1u8;(n-1)*(n-1)];
            for x in holes.iter_mut().step_by(13){*x=0}
            let mut v=vec![[0.;3];n*n];let mut uv=vec![[0.;2];n*n];let mut ix=vec![0;holes.len()*6];
            let k=unsafe{lx_grid(n,2.,5.,4.,h.as_ptr(),holes.as_ptr(),v.as_mut_ptr(),uv.as_mut_ptr(),ix.as_mut_ptr())};
            assert_eq!(v[n*n-1],[2.,2.,4.]);assert_eq!(uv[n*n-1],[1.,1.]);
            let mut count=0;
            for (j,&val) in holes.iter().enumerate(){if val!=0{let a=(j+j/(n-1)) as i32;let b=a+n as i32;
                assert_eq!(&ix[count..count+6],&[a,b,a+1,a+1,b,b+1]);count+=6;}}
            assert_eq!(count,k as usize);
        }
    }
    #[test] fn independent_cameras_and_range(){
        let cells=[[0.,0.,2.,1.],[0.,0.,-50.,2.],[0.,0.,95.,3.],[0.,0.,60.,3.]];
        let eyes=[[0.,0.,0.,0.,0.,1.,0.35],[0.,0.,-51.,0.,0.,1.,0.3]];
        let mut r=[0;4];unsafe{let p=lx_index(cells.as_ptr(),4);
            assert_eq!(lx_view(p,eyes.as_ptr(),1,75.,r.as_mut_ptr(),4),2);
            assert_eq!(r,[1,0,0,1]);assert_eq!(lx_view(p,eyes.as_ptr(),2,75.,r.as_mut_ptr(),4),3);
            assert_eq!(r,[1,1,0,1]);lx_free(p);}
    }
}

// Batch of Unity quaternions (x,y,z,w). Separate, pinned source/offset/output arrays.
#[no_mangle]
pub unsafe extern "C" fn lx_pose(src:*const [f32;4], offset:*const [f32;4], dst:*mut [f32;4], n:usize)->i32 {
    if n==0 || n>4096 || src.is_null() || offset.is_null() || dst.is_null(){return 0}
    let rotations=slice::from_raw_parts(src,n);
    let offsets=slice::from_raw_parts(offset,n);
    let output=slice::from_raw_parts_mut(dst,n);
    for ((&[x,y,z,w], &[a,b,c,d]),out) in rotations.iter().zip(offsets).zip(output) {
        *out=[w*a+x*d+y*c-z*b, w*b+y*d+z*a-x*c, w*c+z*d+x*b-y*a, w*d-x*a-y*b-z*c];
    }
    n as i32
}
#[test]
fn pose_tests(){
    let src=[[1.,0.,0.,0.],[0.,1.,0.,0.],[0.2,0.3,0.4,0.5]];
    let off=[src[1],src[0],[0.,0.,0.,1.]];
    let mut dst=[[0.;4];3];
    unsafe{
        assert_eq!(lx_pose(src.as_ptr(),off.as_ptr(),dst.as_mut_ptr(),3),3);
        assert_eq!(dst,[[0.,0.,1.,0.],[0.,0.,-1.,0.],src[2]]);
        assert_eq!(lx_pose(src.as_ptr(),off.as_ptr(),dst.as_mut_ptr(),4097),0);
    }
}

// Keep the first socket at each exact position, preserving scan order.
// Unity physics still runs on the main thread.
#[no_mangle]
pub unsafe extern "C" fn lx_passages(p:*mut [f32;3],n:i32)->i32{
 if p.is_null()||!(0..=65536).contains(&n){return -1}
 let a=slice::from_raw_parts_mut(p,n as usize);
 let mut seen=std::collections::HashSet::with_capacity(a.len());
 let mut k=0;
 for j in 0..a.len(){
  let pt=a[j];
  if !pt.iter().all(|x|x.is_finite()){return -1}
  if seen.insert(pt.map(|x|if x==0.0{0}else{x.to_bits()})){a[k]=pt;k+=1;}
 }
 k as i32
}
#[test] fn sockets(){
 let mut p=[[1.,0.,3.],[2.,0.,1.],[1.,-0.,3.],[1.,0.,3.0001]];
 let last=p[3];
 unsafe{assert_eq!(lx_passages(p.as_mut_ptr(),4),3);assert_eq!(p[2],last);assert_eq!(lx_passages(p.as_mut_ptr(),65537),-1);}
}
mod display;
mod senses;
mod actors;
mod visibility;
mod radar;
