// Only numeric buffers owned and pinned for the duration of the call.
// Nothing in this module stores data or touches the codec, files or network.

/// # Safety
/// The caller supplies disjoint readable and writable buffers for n PCM16
/// samples. The source can have arbitrary byte alignment.
#[no_mangle]
pub unsafe extern "C" fn lx_pcm16_f32(input:*const u8,output:*mut f32,n:i32)->i32 {
    if !(1..=1_048_576).contains(&n) || input.is_null() || output.is_null(){return 0;}
    let len=n as usize;
    let src=unsafe { std::slice::from_raw_parts(input.cast::<[u8;2]>(),len) };
    let dst=unsafe { std::slice::from_raw_parts_mut(output,len) };
    for (to,&from) in dst.iter_mut().zip(src.iter()){
        // Preserve Mirage's divisor, including the -32768 endpoint.
        *to=i16::from_le_bytes(from) as f32 / 32767.0;
    }
    n
}

type V=[f32;3];
#[inline]
fn sub(a:V,b:V)->V{[a[0]-b[0],a[1]-b[1],a[2]-b[2]]}
#[inline]
fn dot(a:V,b:V)->f32{a[0]*b[0]+a[1]*b[1]+a[2]*b[2]}
#[inline]
fn inside(p:V,a:V,b:V,c:V)->bool{
    let (e,f,q)=(sub(b,a),sub(c,a),sub(p,a));
    let (ee,ef,ff,qe,qf)=(dot(e,e),dot(e,f),dot(f,f),dot(q,e),dot(q,f));
    let det=ee*ff-ef*ef;
    if det.abs()<1e-10{return false;}
    let u=(ff*qe-ef*qf)/det;
    let v=(ee*qf-ef*qe)/det;
    if 1.0-u-v < -0.03 || u < -0.03 || v < -0.03{return false;}
    let [x,y,z]=[e[1]*f[2]-e[2]*f[1],e[2]*f[0]-e[0]*f[2],e[0]*f[1]-e[1]*f[0]];
    let n=[x,y,z];
    let len=dot(n,n).sqrt();
    let normal=if len>1e-5{[x/len,y/len,z/len]}else{[0.;3]};
    dot(q,normal).abs()<0.06
}

/// # Safety
/// Pointers identify immutable arrays of nv positions and ni triangle indices.
/// Returns the original loop's starting index (0) on unsupported input.
#[no_mangle]
pub unsafe extern "C" fn lx_door_triangles(verts:*const V,nv:i32,indices:*const i32,ni:i32,x:f32,y:f32,z:f32)->i32{
    if verts.is_null()||indices.is_null()||nv<1||ni<3||ni%3!=0{return 0;}
    let vertices=unsafe{std::slice::from_raw_parts(verts,nv as usize)};
    let tris=unsafe{std::slice::from_raw_parts(indices,ni as usize)};
    for (i,t) in tris.chunks_exact(3).enumerate(){
        let (Some(&a),Some(&b),Some(&c))=(vertices.get(t[0] as usize),vertices.get(t[1] as usize),vertices.get(t[2] as usize)) else{return 0;};
        if inside([x,y,z],a,b,c){return i as i32;}
    }
    ni/3
}
#[cfg(test)]
mod tests{
    use super::*;
    #[test]
    fn pcm_full_range(){
        let mut bytes=vec![17u8];
        for value in i16::MIN..=i16::MAX{bytes.extend(value.to_le_bytes());}
        let mut out=vec![2.0;65537];
        assert_eq!(unsafe{lx_pcm16_f32(bytes[1..].as_ptr(),out.as_mut_ptr(),65536)},65536);
        for (i,value) in (i16::MIN..=i16::MAX).enumerate(){
            assert_eq!(out[i].to_bits(),(value as f32/32767.).to_bits());
        }
        assert_eq!(out[65536],2.);
        assert_eq!(unsafe{lx_pcm16_f32(std::ptr::null(),out.as_mut_ptr(),4)},0);
    }
    #[test]
    fn triangle_order_edges_and_miss(){
        let verts=[[0.,0.,0.],[1.,0.,0.],[0.,1.,0.]];
        let find=|idx:&[i32],p:V|unsafe{lx_door_triangles(verts.as_ptr(),3,idx.as_ptr(),idx.len() as i32,p[0],p[1],p[2])};
        let idx=[0,0,0,0,1,2,2,1,0];
        assert_eq!(find(&idx,[0.2,0.2,0.]),1);
        assert_eq!(find(&idx,[-0.029,0.5,0.059]),1);
        assert_eq!(find(&idx,[-0.031,0.5,0.]),3);
        assert_eq!(find(&idx,[0.2,0.2,0.06]),3);
        assert_eq!(find(&[0,-1,8],[0.;3]),0);
    }
}
