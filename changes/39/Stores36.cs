using System;
using System.Collections.Generic;
using System.Reflection;
using System.Reflection.Emit;
using HarmonyLib;
using ModelReplacement;
using UnityEngine;
using UnityEngine.Profiling;

public sealed partial class Gameplay {
 static void Install36(){
  void Patch36(Type t,string name,string guid){
   if(t.Module.ModuleVersionId.ToString()!=guid)return;
   try{h.Patch(AccessTools.DeclaredMethod(t,name),transpiler:new HarmonyMethod(typeof(Gameplay),nameof(Stores36)){priority=Priority.Last});}
   catch(Exception e){log.LogWarning("LX36 "+name+" "+e.Message);}
  }
  foreach(string n in new[]{"Update","DisableAllScanElements","UpdateScanNodes","UpdateBoxesSpectateUI","SetScreenFilters"})
   Patch36(typeof(HUDManager),n,"aca1e98d-6f84-4d3f-85cd-22b6f7be2f9b");
  Patch36(typeof(BodyReplacementBase),"LateUpdate","7c38ca55-f274-4489-8520-9ecc6772099f");
 }
 static void Active36(GameObject target,bool value){
  if(target.activeSelf!=value)target.SetActive(value);
 }
 static void Center36(BoxCollider box,Vector3 value){
  if(!box.center.Equals(value))box.center=value;
 }
 static void Size36(BoxCollider box,Vector3 value){
  if(!box.size.Equals(value))box.size=value;
 }
 static void Fade36(CanvasGroup group,float old,float target,float scale){
  float value=Mathf.Lerp(old,target,scale);
  if(old!=value)group.alpha=value;
 }
 static IEnumerable<CodeInstruction> Stores36(IEnumerable<CodeInstruction> instructions){
  var il=new List<CodeInstruction>(instructions);
  int changes=0;
  for(int i=1;i<il.Count;i++){
   var op=il[i];
   if(op.opcode!=OpCodes.Callvirt||!(op.operand is MethodInfo m))continue;
   string replacement=null;
   if(m.DeclaringType==typeof(GameObject)&&m.Name=="SetActive")replacement=nameof(Active36);
   if(m.DeclaringType==typeof(BoxCollider)){
    if(m.Name=="set_center")replacement=nameof(Center36);
    if(m.Name=="set_size")replacement=nameof(Size36);
   }
   if(m.DeclaringType==typeof(CanvasGroup)&&m.Name=="set_alpha"&&
      op.labels.Count==0&&op.blocks.Count==0&&il[i-1].opcode==OpCodes.Call&&
      il[i-1].operand is MethodInfo lerp&&lerp.DeclaringType==typeof(Mathf)&&lerp.Name=="Lerp"){
    // Require two loads of the same group, including the same HUD element index.
    int n=0,k=i-6;
    if(k>=4 && il[k].operand is MethodInfo get && get.DeclaringType==typeof(CanvasGroup)&&get.Name=="get_alpha")n=2;
    else if(i>=20 && il[i-10].operand is MethodInfo read && read.DeclaringType==typeof(CanvasGroup)&&read.Name=="get_alpha"){n=5;k=i-10;}
    if(n==0||il[k-2*n].opcode!=OpCodes.Ldarg_0||il[k-1].opcode!=OpCodes.Ldfld)continue;
    bool same=true;
    for(int j=k-2*n;j<i;j++){
     if(j<k-n&&(il[j].opcode!=il[j+n].opcode||!Equals(il[j].operand,il[j+n].operand)))same=false;
     if(j>k-2*n&&(il[j].labels.Count!=0||il[j].blocks.Count!=0))same=false;
     if(j!=k&&j<i-1&&il[j].opcode==OpCodes.Callvirt)same=false;
     if(j!=i-3&&j<i-1&&il[j].opcode==OpCodes.Call)same=false;
    }
    if(!same||!(il[i-3].operand is MethodInfo dt)||dt.DeclaringType!=typeof(Time)||dt.Name!="get_deltaTime")continue;
    il[i-1].opcode=OpCodes.Nop;il[i-1].operand=null;
    replacement=nameof(Fade36);
   }
   if(replacement!=null){
    op.opcode=OpCodes.Call;
    op.operand=typeof(Gameplay).GetMethod(replacement,BindingFlags.Static|BindingFlags.NonPublic);
    changes++;
   }
  }
  log?.LogInfo("LX36 conditional stores="+changes);
  return il;
 }
 readonly FrameTiming[] timing36=new FrameTiming[1];
 float next36;
 bool disabled36; int capture36;
 void LateUpdate(){
  if(disabled36||Time.realtimeSinceStartup<next36)return;
  if(capture36!=0 && Time.frameCount-capture36<4)return;
  try{
   if(capture36==0 && FrameTimingManager.IsFeatureEnabled()){FrameTimingManager.CaptureFrameTimings();capture36=Time.frameCount;return;}
   capture36=0;next36=Time.realtimeSinceStartup+15;
   long ws,priv;
   using(var p=System.Diagnostics.Process.GetCurrentProcess()){p.Refresh();ws=p.WorkingSet64;priv=p.PrivateMemorySize64;}
   string timing="timing=off";
   if(FrameTimingManager.IsFeatureEnabled()){
    if(FrameTimingManager.GetLatestTimings(1,timing36)>0){
     var t=timing36[0];
     timing=FormattableString.Invariant($"mainMs={t.cpuMainThreadFrameTime:F2} waitMs={t.cpuMainThreadPresentWaitTime:F2} renderMs={t.cpuRenderThreadFrameTime:F2} gpuMs={t.gpuFrameTime:F2} timestamp={t.frameStartTimestamp}");
    }else timing="timing=pending";

   }
   log.LogInfo($"LX36 ms={(long)(Time.realtimeSinceStartup*1000)} wsMiB={ws>>20} privateMiB={priv>>20} unityMiB={Profiler.GetTotalAllocatedMemoryLong()>>20} monoMiB={Profiler.GetMonoUsedSizeLong()>>20} cap={Application.targetFrameRate} vsync={QualitySettings.vSyncCount} "+timing);
  }catch(Exception e){disabled36=true;log.LogWarning("LX36 metrics off "+e.Message);}
 }
}

