using System;
using System.Collections.Generic;
using System.Reflection;
using System.Runtime.CompilerServices;
using System.Runtime.InteropServices;
using UnityEngine;
using Unity.Collections;
using HarmonyLib;
using CullFactory.Services;
using CullFactory.Data;
using CullFactory.Behaviours.CullingMethods;
using Tile=CullFactory.Data.TileContents;
using Callback=CullFactory.Services.VisibilityTesting.LineOfSightCallback;

public sealed partial class Gameplay{
 static void InstallVisibility(IntPtr lib){
  try{PortalWalk.Install(lib);}catch(Exception e){log.LogWarning("LXVIS original "+e.Message);}
 }
 static class PortalWalk{
  [StructLayout(LayoutKind.Sequential)]
  struct Gate{
   public int next; public Bounds bounds; public Vector3 a,b,c,d; public Plane plane;
  }
  [UnmanagedFunctionPointer(CallingConvention.Cdecl)]
  unsafe delegate int Native(int* offsets,int n,Gate* edges,int m,int start,Vector3* eye,Plane* camera,Bounds* goals,int count,int* result,byte* seen);
  static Native native;
  static Func<Camera,NativeSlice<Plane>> frustum;
  static FieldInfo lastPlane;
  static readonly ConditionalWeakTable<Tile,Graph> cache=new ConditionalWeakTable<Tile,Graph>();
  static bool disabled;
  internal static unsafe void Install(IntPtr lib){
   if(typeof(VisibilityTesting).Module.ModuleVersionId.ToString()!="1921001e-eb80-4220-acfa-65d5923480e3"||
      sizeof(Gate)!=92||sizeof(Plane)!=16||sizeof(Bounds)!=24)return;
   native=(Native)Marshal.GetDelegateForFunctionPointer(GetProcAddress(lib,"lx_visibility"),typeof(Native));
   lastPlane=AccessTools.Field(typeof(Portal),"_plane");
   var util=typeof(VisibilityTesting).Assembly.GetType("CullFactory.Services.CameraUtility",true);
   frustum=(Func<Camera,NativeSlice<Plane>>)Delegate.CreateDelegate(typeof(Func<Camera,NativeSlice<Plane>>),AccessTools.Method(util,"GetTempFrustum"));
   h.Patch(AccessTools.DeclaredMethod(typeof(PortalOcclusionCuller),"AddVisibleObjects"),
     transpiler:new HarmonyMethod(typeof(PortalWalk),nameof(Patch)));
  }
  // Only these two call sites consume sets of last tiles. Other clients depend on
  // complete path/frustum histories and must keep using the original API.
  static IEnumerable<CodeInstruction> Patch(IEnumerable<CodeInstruction> instructions){
   var a=typeof(VisibilityTesting).GetMethod("CallForEachLineOfSight",new[]{typeof(Camera),typeof(Tile),typeof(Callback)});
   var b=typeof(VisibilityTesting).GetMethod("CallForEachLineOfSightTowardTiles",new[]{typeof(Vector3),typeof(Tile),typeof(HashSet<Tile>),typeof(Callback)});
   foreach(var op in instructions){
    if(op.Calls(a))op.operand=typeof(PortalWalk).GetMethod(nameof(CameraPath),BindingFlags.NonPublic|BindingFlags.Static);
    else if(op.Calls(b))op.operand=typeof(PortalWalk).GetMethod(nameof(LightPath),BindingFlags.NonPublic|BindingFlags.Static);
    yield return op;
   }
  }
  static void CameraPath(Camera cam,Tile start,Callback cb){
   if(!Try(cam,start,cam.transform.position,null,cb,out _))VisibilityTesting.CallForEachLineOfSight(cam,start,cb);
  }
  static bool LightPath(Vector3 eye,Tile start,HashSet<Tile> goals,Callback cb){
   if(goals.Count!=0&&Try(null,start,eye,goals,cb,out bool hit))return hit;
   return VisibilityTesting.CallForEachLineOfSightTowardTiles(eye,start,goals,cb);
  }
  sealed class Graph{
   internal Dictionary<Tile,int> id=new Dictionary<Tile,int>();
   internal List<Tile> tiles=new List<Tile>();
   internal int[] offsets,output;
   internal Gate[] gates;
   internal byte[] seen;
   internal Plane[] camera=new Plane[5];
   internal Bounds[] targets=new Bounds[16];
   internal int views,lights; internal bool skipViews,skipLights;
   internal Tile[] one=new Tile[1];
   internal HashSet<Tile> reference=new HashSet<Tile>();
   int Index(Tile t){
    if(!id.TryGetValue(t,out int i)){id.Add(t,i=tiles.Count);tiles.Add(t);}
    return i;
   }
   internal Graph(Tile root){
    Index(root);
    var index=new List<int>();var data=new List<Gate>();
    for(int i=0;i<tiles.Count;i++){
     index.Add(data.Count);
     foreach(var portal in tiles[i].portals){
      if(portal.NextTile==null)continue;
      var p=portal.Corners;
      data.Add(new Gate{next=Index(portal.NextTile),bounds=portal.Bounds,a=p[0],b=p[1],c=p[2],d=p[3],plane=(Plane)lastPlane.GetValue(portal)});
     }
    }
    index.Add(data.Count);offsets=index.ToArray();gates=data.ToArray();
    output=new int[tiles.Count];seen=new byte[tiles.Count];
    foreach(var t in tiles)if(!cache.TryGetValue(t,out _))cache.Add(t,this);
   }
   internal unsafe int Run(Camera cam,Tile start,Vector3 eye,HashSet<Tile> goals){
    int ng=0;
    if(goals==null){
     var slices=frustum(cam);if(slices.Length!=5)return -1;
     for(int i=0;i<5;i++)camera[i]=slices[i];
    }else{
     if(targets.Length<=goals.Count)Array.Resize(ref targets,goals.Count+16);
     Bounds group=default;
     foreach(var tile in goals){
      targets[++ng]=tile.bounds;
      if(group.Equals(default(Bounds)))group=tile.bounds;else group.Encapsulate(tile.bounds);
     }
     targets[0]=group;ng++;
    }
    fixed(int* rows=offsets,ids=output)fixed(Gate* e=gates)fixed(Plane* c=camera)fixed(Bounds* t=targets)fixed(byte* s=seen)
     return native(rows,tiles.Count,e,gates.Length,id[start],&eye,goals==null?c:null,t,ng,ids,s);
   }
  }
  static bool Try(Camera cam,Tile start,Vector3 eye,HashSet<Tile> goals,Callback cb,out bool hit){
   hit=false;
   if(disabled||start==null||start.portals==null||start.portals.Length==0)return false;
   Graph g;
   int count;
   try{
    if(!cache.TryGetValue(start,out g))g=new Graph(start);
    if(goals==null?g.skipViews:g.skipLights)return false;
    count=g.Run(cam,start,eye,goals);
    if(count<=0||count>g.tiles.Count)return false;
    // Compare sets before activation for every new dungeon, then sample for drift.
    int pass=goals==null?++g.views:++g.lights;
    if(pass<=8||pass%1024==0){
     var set=g.reference;set.Clear();
     Callback collect=(tiles,planes,i)=>set.Add(tiles[i]);
     if(goals==null)VisibilityTesting.CallForEachLineOfSight(cam,start,collect);
     else VisibilityTesting.CallForEachLineOfSightTowardTiles(eye,start,goals,collect);
     bool same=set.Count==count;
     for(int i=0;i<count&&same;i++)same=set.Contains(g.tiles[g.output[i]]);
     if(!same){
      if(goals==null)g.skipViews=true;else g.skipLights=true;
      log.LogWarning("LXVIS mismatch, using CullFactory for this dungeon "+(goals==null?"camera":"light")+" rooms="+g.tiles.Count);
      return false;
     }
     if(pass==8)log.LogInfo("LXVIS Rust "+(goals==null?"camera":"light")+" verified rooms="+g.tiles.Count);
    }
   }catch(Exception ex){disabled=true;log.LogWarning("LXVIS fallback "+ex);return false;}
   for(int i=0;i<count;i++){
    var t=g.tiles[g.output[i]];g.one[0]=t;
    if(goals!=null&&goals.Contains(t))hit=true;
    cb(g.one,null,0);
   }
   return true;
  }
 }
}


