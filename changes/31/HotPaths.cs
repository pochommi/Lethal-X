using System;
using System.IO;
using System.Collections.Generic;
using System.Reflection;
using System.Runtime.CompilerServices;
using System.Runtime.InteropServices;
using BepInEx;
using HarmonyLib;
using UnityEngine;
using ModelReplacement.Scripts.Player;
using ModelReplacement.AvatarBodyUpdater;
using Clock=System.Diagnostics.Stopwatch;
using U=UnityEngine.Object;

public sealed partial class Gameplay {
 [DllImport("kernel32",CharSet=CharSet.Unicode,ExactSpelling=true)] static extern IntPtr LoadLibraryW(string path);
 [DllImport("kernel32",ExactSpelling=true)] static extern IntPtr GetProcAddress(IntPtr lib,string name);
 [UnmanagedFunctionPointer(CallingConvention.Cdecl)] delegate int Pose(IntPtr src,IntPtr offsets,IntPtr dst,UIntPtr count);
 [UnmanagedFunctionPointer(CallingConvention.Cdecl)] delegate int Unique(IntPtr points,int count);
 static Pose pose;
 static Unique unique;
 static List<string> names;
 static MethodInfo scan;
 static void InstallHotPaths(){
  try{
   var lib=LoadLibraryW(Path.Combine(Paths.PluginPath,"CelestiX-ParallelCore","lx_parallel.bin"));
   if(lib==IntPtr.Zero)return;
   foreach(var init in new Action<IntPtr>[]{InstallVisibility,InstallDisplay,InstallActors,InstallSenses}){
    try{init(lib);}catch(Exception ex){log.LogWarning("LX31 "+init.Method.Name+" fallback "+ex);}
   }
   pose=(Pose)Marshal.GetDelegateForFunctionPointer(GetProcAddress(lib,"lx_pose"),typeof(Pose));
   unique=(Unique)Marshal.GetDelegateForFunctionPointer(GetProcAddress(lib,"lx_passages"),typeof(Unique));
   var type=typeof(ViewModelUpdater);
   names=(List<string>)AccessTools.Field(type,"ArmTransformNames").GetValue(null);
   Bind(type,"UpdateViewModel",nameof(Arms));
   Bind(type,"AssignViewModelReplacement",null,nameof(ResetArms));
   var doors=AccessTools.TypeByName("ParanoiaMod.DoorGaslight");
   if(doors==null)return;
   scan=AccessTools.DeclaredMethod(doors,"SafeScanPassage",new[]{typeof(Vector3),typeof(bool)});
   h.Patch(AccessTools.DeclaredMethod(doors,"RefreshDoors"),transpiler:new HarmonyMethod(typeof(Gameplay),nameof(DoorSearch)));
   Bind(doors,"Update",null,nameof(Drain));
   Bind(doors,"ClearPassages",nameof(Cancel));
   Bind(doors,"SafeScanPassage",nameof(Collect));
  }catch(Exception ex){log.LogWarning("LXHOT "+ex);}
 }
 sealed class Hands{
  public Transform root;public Animator animator;public GameObject model;public Avatar avatar;
  public Transform[] from,to;public RotationOffset[] offset;
  public Quaternion[] input,rot,outq;
  public int[] anchors;
  public int n,until;
  public bool Build(ViewModelUpdater owner,Transform rig,Animator anim,bool shoulder){
   int count=names.Count;
   if(from==null||from.Length!=count){
    from=new Transform[count];to=new Transform[count];offset=new RotationOffset[count];
    input=new Quaternion[count];rot=new Quaternion[count];outq=new Quaternion[count];anchors=new int[4];
   }
   var bones=new Dictionary<string,Transform>();
   foreach(var t in rig.GetComponentsInChildren<Transform>()){
    string key=t.name;if(!bones.ContainsKey(key))bones.Add(key,t);
   }
   n=0;until=-1;
   for(int i=0;i<4;i++)anchors[i]=-1;
   foreach(var name in names){
    if(!bones.TryGetValue(name,out var src))continue;
    var dst=owner.GetViewModelTransformFromBoneName(name);
    if(!dst)continue;
    int k=name=="arm.L_upper"?0:name=="arm.R_upper"?1:name=="shoulder.L"?2:name=="shoulder.R"?3:-1;
    if(k>=0)anchors[k]=n;
    from[n]=src;to[n]=dst;offset[n]=dst.GetComponent<RotationOffset>();n++;
   }
   for(int i=0;i<(shoulder?4:2);i++)if(anchors[i]<0)return false;
   root=rig;animator=anim;model=owner.replacementViewModel;avatar=anim.avatar;until=Time.frameCount+600;
   return true;
  }
 }
 static ConditionalWeakTable<ViewModelUpdater,Hands> hands=new ConditionalWeakTable<ViewModelUpdater,Hands>();
 static void ResetArms(ViewModelUpdater __instance)=>hands.Remove(__instance);
 static bool reported;
 static unsafe bool Arms(ViewModelUpdater __instance,Transform ___armsMetarig,Animator ___viewModelAnimator,bool ___hasShoulder){
  if(pose==null||!___armsMetarig||!___viewModelAnimator||!__instance.replacementViewModel)return true;
  var c=hands.GetOrCreateValue(__instance);
  try{
   if(c.root!=___armsMetarig||c.animator!=___viewModelAnimator||c.model!=__instance.replacementViewModel||c.avatar!=___viewModelAnimator.avatar||Time.frameCount>=c.until)
    if(!c.Build(__instance,___armsMetarig,___viewModelAnimator,___hasShoulder))return true;
   for(int i=0;i<c.n;i++){
    if(!c.from[i]||!c.to[i]){c.until=-1;return true;}
    c.input[i]=c.from[i].rotation;c.rot[i]=c.offset[i]?c.offset[i].offset:Quaternion.identity;
   }
   fixed(Quaternion* s=c.input,r=c.rot,d=c.outq)
    if(pose((IntPtr)s,(IntPtr)r,(IntPtr)d,(UIntPtr)(uint)c.n)!=c.n)return true;
   c.model.transform.SetPositionAndRotation(c.root.position,c.root.rotation);
   for(int i=0;i<(___hasShoulder?4:2);i++){int j=c.anchors[i];c.to[j].position=c.from[j].position;}
   for(int i=0;i<c.n;i++)c.to[i].rotation=c.outq[i];
   if(!reported){reported=true;log.LogInfo("LXHANDS Rust joints="+c.n);}
   return false;
  }catch(Exception ex){pose=null;log.LogWarning("LXHANDS fallback "+ex);return true;}
 }
 static IEnumerable<CodeInstruction> DoorSearch(IEnumerable<CodeInstruction> instructions){
  foreach(var op in instructions){
   if(op.operand is MethodInfo m&&m.DeclaringType==typeof(U)&&m.Name=="FindObjectsOfType"&&m.ReturnType==typeof(MonoBehaviour[])&&m.GetParameters().Length==0)
    op.operand=AccessTools.Method(typeof(Gameplay),nameof(DoorComponents));
   yield return op;
  }
 }
 static MonoBehaviour[] DoorComponents(){
  var result=new List<MonoBehaviour>(192);
  result.AddRange(U.FindObjectsByType<EntranceTeleport>(FindObjectsSortMode.None));
  result.AddRange(U.FindObjectsByType<DunGen.Doorway>(FindObjectsSortMode.None));
  result.AddRange(U.FindObjectsByType<DoorLock>(FindObjectsSortMode.None));
  result.Sort((a,b)=>a.GetInstanceID().CompareTo(b.GetInstanceID()));
  return result.ToArray();
 }
 sealed class Work{
  public Action<Vector3,bool> run;
  public List<Vector3> pending=new List<Vector3>(160);
  public Vector3[] batch;public int index,count;public bool busy;
 }
 static ConditionalWeakTable<object,Work> jobs=new ConditionalWeakTable<object,Work>();
 static void Cancel(object __instance)=>jobs.Remove(__instance);
 static bool Collect(object __instance,Vector3 __0,bool __1){
  if(__1||scan==null)return true;
  var q=jobs.GetOrCreateValue(__instance);
  if(q.busy)return true;
  if(q.run==null){
   q.run=Delegate.CreateDelegate(typeof(Action<Vector3,bool>),__instance,scan,false) as Action<Vector3,bool>;
   if(q.run==null)return true;
  }
  q.pending.Add(__0);return false;
 }
 static unsafe void Drain(object __instance){
  if(!jobs.TryGetValue(__instance,out var q))return;
  if(q.batch==null&&q.pending.Count>0){
   var a=q.pending.ToArray();q.pending.Clear();
   int n;fixed(Vector3* ptr=a)n=unique((IntPtr)ptr,a.Length);
   q.batch=a;q.index=0;q.count=n<0?a.Length:n;
   log.LogInfo($"LXDOORS sockets={a.Length} unique={q.count}");
  }
  if(q.batch==null)return;
  long now=Clock.GetTimestamp();q.busy=true;
  try{
   for(int i=0;i<3&&q.index<q.count;i++){
    q.run(q.batch[q.index++],false);
    if(Clock.GetTimestamp()-now>=Clock.Frequency/1000)break;
   }
   if(q.index>=q.count)q.batch=null;
  }finally{q.busy=false;}
 }
}

