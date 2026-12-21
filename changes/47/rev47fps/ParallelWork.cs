using System;
using System.Collections;
using System.Collections.Generic;
using System.Runtime.InteropServices;
using System.Threading;
using System.IO;
using BepInEx;
using HarmonyLib;
using UnityEngine;
using Room=VELDDev.BackroomsRenewed.BackroomsManagement.Backrooms;

public sealed partial class ParallelCore {
 [DllImport("kernel32",CharSet=CharSet.Unicode,SetLastError=true)] static extern IntPtr LoadLibraryW(string path);
 [DllImport("kernel32",ExactSpelling=true)] static extern IntPtr GetProcAddress(IntPtr lib,string name);
 [UnmanagedFunctionPointer(CallingConvention.Cdecl)] delegate int Grid(long n,float x,float y,float z,IntPtr h,IntPtr solid,IntPtr v,IntPtr uv,IntPtr indices);
 [UnmanagedFunctionPointer(CallingConvention.Cdecl)] delegate IntPtr Index(IntPtr cells,long count);
 [UnmanagedFunctionPointer(CallingConvention.Cdecl)] delegate int View(IntPtr data,IntPtr cameras,long count,float far,IntPtr dest,long length);
 [UnmanagedFunctionPointer(CallingConvention.Cdecl)] delegate void Free(IntPtr data);
 static Grid grid;
 static Index build;
 static View view;
 static Free free;
 Action release;
 void InitNative(){
  try{
   if(IntPtr.Size!=8)return;
   var file=Path.Combine(Path.GetDirectoryName(Info.Location),"lx_parallel.bin");
   var lib=LoadLibraryW(file);
   if(lib==IntPtr.Zero)throw new System.ComponentModel.Win32Exception(Marshal.GetLastWin32Error());
   build=(Index)Marshal.GetDelegateForFunctionPointer(GetProcAddress(lib,"lx_index"),typeof(Index));
   view=(View)Marshal.GetDelegateForFunctionPointer(GetProcAddress(lib,"lx_view"),typeof(View));
   free=(Free)Marshal.GetDelegateForFunctionPointer(GetProcAddress(lib,"lx_free"),typeof(Free));
   grid=(Grid)Marshal.GetDelegateForFunctionPointer(GetProcAddress(lib,"lx_grid"),typeof(Grid));
   pose=(Pose)Marshal.GetDelegateForFunctionPointer(GetProcAddress(lib,"lx_pose"),typeof(Pose));
   Logger.LogInfo("LXPAR Rust x64 ready"); BindRadar(lib);
  }catch(Exception e){Logger.LogWarning("LXPAR managed fallback: "+e.Message);}
 }
 public static unsafe int TerrainGrid(int n,Vector3 size,float[,] h,bool[,] solid,Vector3[] v,Vector2[] uv,int[] ix){
  if(grid==null||n<2||n>1025||h.Length!=n*n||solid.Length!=(n-1)*(n-1)||v.Length!=h.Length||uv.Length!=v.Length||ix.Length!=6*solid.Length)return -1;
  fixed(float* heights=h)fixed(bool* mask=solid)fixed(Vector3* vertices=v)fixed(Vector2* tex=uv)fixed(int* faces=ix)
   return grid(n,size.x,size.y,size.z,(IntPtr)heights,(IntPtr)mask,(IntPtr)vertices,(IntPtr)tex,(IntPtr)faces);
 }
 void InstallModels(){
  foreach(var name in new[]{"ModelReplacement.BodyReplacementBase","ModelReplacement.Monobehaviors.Enemies.MaskedReplacementBase"}){
   try{
    var type=AccessTools.TypeByName(name);
    if(type==null||type.Module.ModuleVersionId.ToString()!="7c38ca55-f274-4489-8520-9ecc6772099f")continue;
    var method=AccessTools.DeclaredMethod(type,"GetBounds",new[]{typeof(GameObject)});
    if(method!=null&&method.ReturnType==typeof(Bounds))hooks.Patch(method,prefix:new HarmonyMethod(typeof(ParallelCore),nameof(BoundsFast)));
   }catch(Exception e){Logger.LogWarning(e.Message);}
  }
 }
 [ThreadStatic] static List<SkinnedMeshRenderer> skins;
 static bool BoundsFast(GameObject __0,ref Bounds __result){
  if(!__0)return true;
  var list=skins??(skins=new List<SkinnedMeshRenderer>(24));
  try{
   __0.GetComponentsInChildren<SkinnedMeshRenderer>(false,list);
   if(list.Count==0)return true;
   var b=list[0].bounds;var min=b.min;var max=b.max;
   for(int i=1;i<list.Count;i++){b=list[i].bounds;min=Vector3.Min(min,b.min);max=Vector3.Max(max,b.max);}
   __result.SetMinMax(min,max);return false;
  }finally{list.Clear();}
 }
 // Only prime the selected streamed scene. Never open an AssetBundle on the worker.
 IEnumerator MoonWarmup(){
  string dir=Path.Combine(Paths.PluginPath,"Magic_Wesley-Wesleys_Moons");
  if(!Directory.Exists(dir))yield break;
  var available=new Dictionary<string,string>(StringComparer.OrdinalIgnoreCase);
  foreach(var file in Directory.GetFiles(dir,"*scene.lethalbundle")){
   var key=Path.GetFileNameWithoutExtension(file);
   available[key]=file;available[key.Substring(0,key.Length-5)]=file;
  }
  var delay=new WaitForSecondsRealtime(.8f);
  while(true){
   yield return delay;
   if(cached==pending||Time.realtimeSinceStartup-changed<1.6f||!available.TryGetValue(pending,out var file)||Interlocked.CompareExchange(ref busy,1,0)!=0)continue;
   cached=pending;int revision=Volatile.Read(ref epoch);
   ThreadPool.QueueUserWorkItem(_=>Warm(file,revision,-1));
  }
 }

 sealed class Tile {
  public MeshRenderer[] meshes;
  public Light light;
  bool hidden,relight;
  public void SetHidden(bool hide){
   if(hidden==hide)return;
   hidden=hide;
   if(light){if(hide){relight=light.enabled;if(relight)light.enabled=false;}else if(relight)light.enabled=true;}
   foreach(var m in meshes)if(m)m.forceRenderingOff=hide;
  }
 }
 sealed class Batch {
  public readonly List<Tile> tiles=new List<Tile>();
  public readonly List<Vector4> locations=new List<Vector4>();
  public readonly float[] cameras=new float[32*7];
  public byte[] output;
  public Vector4[] spheres;
  public int eyes,visible;
  public volatile bool ready;
  public bool pending;
  public float far;
  IntPtr index;
  bool dead;
  public void Close(){
   lock(this){dead=true;if(index!=IntPtr.Zero){free(index);index=IntPtr.Zero;}}
   foreach(var tile in tiles)tile.SetHidden(false);
  }
  public unsafe void Run(object unused){
   lock(this){
    if(dead)return;
    visible=-1;
    try{
     if(index==IntPtr.Zero)fixed(Vector4* p=spheres)index=build((IntPtr)p,spheres.Length);
     if(index!=IntPtr.Zero)fixed(float* e=cameras)fixed(byte* dest=output)
      visible=view(index,(IntPtr)e,eyes,far,(IntPtr)dest,output.Length);
    }catch{visible=-1;}finally{ready=true;}
   }
  }
 }
 IEnumerator RoomWorker(){
  try{
   var m=AccessTools.Method(typeof(Unity.AI.Navigation.NavMeshSurface),"GetBuildSettings");
   if(m!=null)hooks.Patch(m,postfix:new HarmonyMethod(typeof(ParallelCore),nameof(LimitJobs)));
  }catch(Exception e){Logger.LogWarning(e.Message);}
  var interval=new WaitForSecondsRealtime(.10f);
  var far=Mathf.Clamp(Config.Bind("Rooms","DrawDistance",64f,"Room lighting and static meshes. 0 disables visibility filtering.").Value,0,500);
  if(far<=0)yield break;
  Camera[] cams=new Camera[16];
  while(true){
   yield return interval;
   var room=Room.Instance;
   if(!room||room.Cells==null||room.Cells.Length==0||room.Cells.Length>65536)continue;
   var cells=room.Cells;
   // Wait until placement and network initialization are complete.
   if(room.IsGenerated==null||!room.IsGenerated.Value)continue;
   var batch=new Batch{far=Mathf.Max(far,36)};
   release=batch.Close;
   int tick=0;
   foreach(var cell in cells){
    if(!room||room.Cells!=cells)break;
    if(!cell)continue;
    var light=cell.cellLightSource;
    var meshes=new List<MeshRenderer>();
    Vector3 pos=cell.transform.position;float radius=7;
    foreach(var r in cell.GetComponentsInChildren<MeshRenderer>(true)){
     if(!r||r.forceRenderingOff||r.GetComponentInParent<GrabbableObject>()||r.GetComponentInParent<EnemyAI>()||r.GetComponentInParent<GameNetcodeStuff.PlayerControllerB>())continue;
     meshes.Add(r);var b=r.bounds;radius=Mathf.Max(radius,Vector3.Distance(pos,b.center)+b.extents.magnitude);
    }
    if(light)radius=Mathf.Max(radius,Vector3.Distance(pos,light.transform.position)+light.range);
    batch.locations.Add(new Vector4(pos.x,pos.y,pos.z,radius));
    batch.tiles.Add(new Tile{meshes=meshes.ToArray(),light=light});
    if(++tick%12==0)yield return null;
   }
   batch.spheres=batch.locations.ToArray();batch.locations.Clear();
   batch.output=new byte[batch.tiles.Count];
   float nextLog=0;
   while(room&&room.Cells==cells&&room.IsGenerated.Value&&batch.tiles.Count>0){
    if(batch.pending){
     if(!batch.ready){yield return null;continue;}
     if(batch.visible<0)break;
     for(int i=0;i<batch.tiles.Count;i++)batch.tiles[i].SetHidden(batch.output[i]==0);
     if(Time.realtimeSinceStartup>=nextLog){
      Logger.LogInfo("LXROOM visible="+batch.visible+"/"+batch.tiles.Count+" views="+batch.eyes);
      nextLog=Time.realtimeSinceStartup+30f;
     }
     batch.pending=false;
    }
    if(Camera.allCamerasCount>cams.Length)cams=new Camera[Camera.allCamerasCount+4];
    int total=Camera.GetAllCameras(cams);batch.eyes=0;
    for(int i=0;i<total;i++){
     var c=cams[i];cams[i]=null;
     if(!c||!c.isActiveAndEnabled||c.cameraType!=CameraType.Game||c.orthographic||c.cullingMask==0)continue;
     if(batch.eyes>=32){batch.eyes=0;break;}
     int k=batch.eyes++*7;
     var tr=c.transform;var v=tr.position;var f=tr.forward;
     var dst=batch.cameras;
     dst[k]=v.x;dst[k+1]=v.y;dst[k+2]=v.z;dst[k+3]=f.x;dst[k+4]=f.y;dst[k+5]=f.z;
     float half=Mathf.Atan(Mathf.Tan(.5f*c.fieldOfView*Mathf.Deg2Rad)*Mathf.Sqrt(1+c.aspect*c.aspect));
     dst[k+6]=Mathf.Cos(Mathf.Min(Mathf.PI,half+.65f));
    }
    if(batch.eyes==0)foreach(var tile in batch.tiles)tile.SetHidden(false);
    else {batch.ready=false;batch.pending=true;ThreadPool.QueueUserWorkItem(batch.Run);}
    yield return interval;
   }
   batch.Close();release=null;
  }
 }
 static void LimitJobs(Unity.AI.Navigation.NavMeshSurface __instance,ref UnityEngine.AI.NavMeshBuildSettings __result){
  var room=Room.Instance;
  if(!room||room.BackroomsNavMesh!=__instance)return;
  uint limit=(uint)Mathf.Clamp(Environment.ProcessorCount/3,1,4);
  if(__result.maxJobWorkers==0||__result.maxJobWorkers>limit)__result.maxJobWorkers=limit;
 }
}


