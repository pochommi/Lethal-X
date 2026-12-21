using System;
using System.Runtime.InteropServices;
using Unity.Collections.LowLevel.Unsafe;
using UnityEngine;
using UnityEngine.Rendering;

public sealed partial class ParallelCore {
 [UnmanagedFunctionPointer(CallingConvention.Cdecl)]
 delegate int Radar41(int n,float x,float y,float z,IntPtr h,IntPtr holes,IntPtr verts,IntPtr ix,IntPtr bounds);
 static Radar41 radar;
 static void BindRadar(IntPtr lib){
  var fn=GetProcAddress(lib,"lx_radar41");
  if(fn!=IntPtr.Zero)radar=(Radar41)Marshal.GetDelegateForFunctionPointer(fn,typeof(Radar41));
 }
 // This method is called only from the audited UniversalRadar contour builder.
 // All Unity calls and pointer acquisition stay on the main thread.
 public static unsafe Mesh TerrainSurface41(int n,Vector3 size,float[,] h,bool[,] solid){
  if(radar==null||n<2||n>1025||h==null||solid==null||h.GetLength(0)!=n||h.GetLength(1)!=n||
      solid.GetLength(0)!=n-1||solid.GetLength(1)!=n-1)return null;
  var data=Mesh.AllocateWritableMeshData(1);
  bool disposed=false;
  Mesh mesh=null;
  try{
   var d=data[0];int nv=n*n,ni=6*(n-1)*(n-1);
   d.SetVertexBufferParams(nv,new VertexAttributeDescriptor(VertexAttribute.Position,VertexAttributeFormat.Float32,3),
    new VertexAttributeDescriptor(VertexAttribute.Normal,VertexAttributeFormat.Float32,3),
    new VertexAttributeDescriptor(VertexAttribute.TexCoord0,VertexAttributeFormat.Float32,2));
   d.SetIndexBufferParams(ni,IndexFormat.UInt32);
   var vertices=d.GetVertexData<float>(0);var indices=d.GetIndexData<int>();
   if(vertices.Length!=nv*8||indices.Length!=ni||d.GetVertexBufferStride(0)!=32||
      d.GetVertexAttributeOffset(VertexAttribute.Position)!=0||d.GetVertexAttributeOffset(VertexAttribute.Normal)!=12||
      d.GetVertexAttributeOffset(VertexAttribute.TexCoord0)!=24)return null;
   float* limits=stackalloc float[2];
   void* v=NativeArrayUnsafeUtility.GetUnsafePtr(vertices);
   void* ix=NativeArrayUnsafeUtility.GetUnsafePtr(indices);
   // Including unused triangles at the end of the buffer on maps with holes.
   UnsafeUtility.MemClear(v,vertices.Length*4L);UnsafeUtility.MemClear(ix,indices.Length*4L);
   int count;
   fixed(float* heights=h)fixed(bool* mask=solid)
    count=radar(n,size.x,size.y,size.z,(IntPtr)heights,(IntPtr)mask,(IntPtr)v,(IntPtr)ix,(IntPtr)limits);
   if(count<=0||count>ni||count%6!=0||!(limits[1]>=limits[0]))return null;
   var box=new Bounds();
   box.SetMinMax(new Vector3(0,limits[0],0),new Vector3(size.x,limits[1],size.z));
   d.subMeshCount=1;
   var sub=new SubMeshDescriptor(0,count,MeshTopology.Triangles){bounds=box,vertexCount=nv,firstVertex=0};
   d.SetSubMesh(0,sub,MeshUpdateFlags.DontRecalculateBounds);
   mesh=new Mesh{name="CelestiX radar grid"};
   Mesh.ApplyAndDisposeWritableMeshData(data,mesh,MeshUpdateFlags.DontRecalculateBounds);
   disposed=true;
   mesh.bounds=box;
   // UniversalRadar only stores sharedMesh and reuses it with MeshRenderer.
   // No mesh collider, CPU recombination or later topology reads in this version.
   mesh.UploadMeshData(true);
   return mesh;
  }catch{
   if(mesh)Destroy(mesh);
   throw;
  }finally{if(!disposed)data.Dispose();}
 }
}
