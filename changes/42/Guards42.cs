using System;
using System.Collections;
using System.Collections.Generic;
using System.Reflection;
using System.Reflection.Emit;
using System.Runtime.InteropServices;
using HarmonyLib;
using UnityEngine;
using Unity.Netcode;
using GameNetcodeStuff;

public sealed partial class Gameplay {
 [StructLayout(LayoutKind.Sequential)]
 struct Counters42{
  public uint cb, faults;
  public UIntPtr peak,working,peakPaged,paged,peakNonPaged,nonPaged,pagefile,peakPagefile,commit;
 }
 [DllImport("kernel32.dll")]static extern IntPtr GetCurrentProcess();
 [DllImport("psapi.dll", SetLastError=true)]static extern bool GetProcessMemoryInfo(IntPtr process,out Counters42 counters,uint size);
 static bool unavailable42;
 static void Memory42(out long ws,out long priv){
  ws=priv=-1;
  if(unavailable42)return;
  try{
   if(GetProcessMemoryInfo(GetCurrentProcess(),out var c,(uint)Marshal.SizeOf(typeof(Counters42)))&&c.working.ToUInt64()!=0){
    ws=(long)c.working.ToUInt64();priv=(long)c.commit.ToUInt64();return;
   }
  }catch(Exception){unavailable42=true;}
 }
 static void Install42(){
  if(typeof(RoundManager).Module.ModuleVersionId.ToString()=="aca1e98d-6f84-4d3f-85cd-22b6f7be2f9b"){
   foreach(var target in new[]{typeof(PlayerControllerB).GetMethod("GrabObjectClientRpc",BindingFlags.Instance|BindingFlags.Public|BindingFlags.NonPublic),AccessTools.DeclaredMethod(typeof(PlayerControllerB),"StartSinkingClientRpc"),AccessTools.DeclaredMethod(typeof(InteractTrigger),"UpdateUsedByPlayerClientRpc")})
    try{if(target!=null)h.Patch(target,transpiler:new HarmonyMethod(typeof(Gameplay),nameof(Guard42)));}catch(Exception e){log.LogWarning("LX42 RPC "+e.Message);}
  }
  try{
   var type=AccessTools.TypeByName("DreadAmbience.ScareDirector");
   if(type==null||type.Module.ModuleVersionId.ToString()!="894613b5-f027-4c9c-9716-1943ffb2b796")return;
   doors42=AccessTools.Field(type,"bigDoors");valves42=AccessTools.Field(type,"valves");lights42=AccessTools.Field(type,"sceneLights");
   if(doors42!=null&&valves42!=null&&lights42!=null)
    h.Patch(AccessTools.DeclaredMethod(type,"RefreshSceneCache"),prefix:new HarmonyMethod(typeof(Gameplay),nameof(Refresh42)));
  }catch(Exception e){log.LogWarning("LX42 Dread "+e.Message);}
 }
 // Preserve the host RPC and all non-networked parenting. Netcode reverts these
 // client-side attempts immediately and logs NotServerException for every grab.
 static void GrabParent42(Transform item,Transform parent,bool world){
  var net=item.GetComponent<NetworkObject>();
  if(net&&net.AutoObjectParentSync){
   var manager=net.NetworkManager;
   if(manager&&manager.IsListening&&!manager.IsServer&&!manager.ShutdownInProgress)return;
  }
  item.SetParent(parent,world);
 }
 static void SinkClip42(PlayerControllerB player,int index){
  var round=StartOfRound.Instance;
  var clips=round?round.statusEffectClips:null;
  var audio=player.statusEffectAudio;
  if(!audio||clips==null||(uint)index>=(uint)clips.Length||!clips[index])return;
  audio.clip=clips[index];audio.Play();
 }
 static bool LocalLock42(Transform locked,PlayerControllerB local)=>local&&locked==local.transform;
 static IEnumerable<CodeInstruction> Guard42(IEnumerable<CodeInstruction> instructions){
  var code=new List<CodeInstruction>(instructions);
  for(int i=1;i<code.Count;i++){
   var op=code[i];
   if(!(op.operand is MethodInfo m))continue;
   if(m.DeclaringType==typeof(Transform)&&m.Name=="SetParent"&&m.GetParameters().Length==2&&code[i-1].opcode==OpCodes.Ldc_I4_1){
    op.opcode=OpCodes.Call;op.operand=typeof(Gameplay).GetMethod(nameof(GrabParent42),BindingFlags.Static|BindingFlags.NonPublic);
   }
   if(m.Name=="get_transform"&&i>=4&&i+1<code.Count&&code[i-1].operand is FieldInfo f&&f.Name=="localPlayerController"&&
      code[i-3].operand is FieldInfo lockField&&lockField.Name=="lockedPlayer"&&code[i+1].operand is MethodInfo eq&&eq.Name=="op_Equality"&&
      code[i+1].labels.Count==0&&code[i+1].blocks.Count==0){
    op.opcode=OpCodes.Call;op.operand=typeof(Gameplay).GetMethod(nameof(LocalLock42),BindingFlags.Static|BindingFlags.NonPublic);
    code[i+1].opcode=OpCodes.Nop;code[i+1].operand=null;
   }
   // Only replace the audio tail after the RPC has already applied sinking state.
   if(m.DeclaringType==typeof(AudioSource)&&m.Name=="Play"&&i>=10&&i+1<code.Count&&code[i+1].opcode==OpCodes.Ret&&
      code[i-9].opcode==OpCodes.Ldarg_0&&code[i-8].operand is FieldInfo audio&&audio.Name=="statusEffectAudio"&&
      code[i-6].operand is FieldInfo clips&&clips.Name=="statusEffectClips"&&code[i-5].opcode==OpCodes.Ldarg_2&&
      code[i-4].opcode==OpCodes.Ldelem_Ref&&code[i-3].operand is MethodInfo set&&set.Name=="set_clip"&&
      code[i-2].opcode==OpCodes.Ldarg_0&&Equals(code[i-1].operand,audio)&&
      code.GetRange(i-8,9).TrueForAll(c=>c.labels.Count==0&&c.blocks.Count==0)){
    for(int k=i-8;k<=i;k++){code[k].opcode=OpCodes.Nop;code[k].operand=null;}
    code[i-8].opcode=OpCodes.Ldarg_2;op.opcode=OpCodes.Call;op.operand=typeof(Gameplay).GetMethod(nameof(SinkClip42),BindingFlags.Static|BindingFlags.NonPublic);
   }
  }
  return code;
 }
 static FieldInfo doors42,valves42,lights42;
 // First scan is synchronous. Subsequent refreshes retain the previous snapshot
 // until the new one is complete. No Unity references go to background threads.
 static bool Refresh42(MonoBehaviour __instance,ref float ___sceneCachedAt){
  float now=Time.time;
  if(now-___sceneCachedAt<20)return false;
  if(!__instance||!__instance.isActiveAndEnabled||lights42.GetValue(__instance)==null)return true;
  try{
   var job=__instance.StartCoroutine(Scan42(__instance,StartOfRound.Instance,RoundManager.Instance?.currentLevel));
   if(job==null)return true;
   ___sceneCachedAt=now;return false;
  }catch(Exception){return true;}
 }
 static IEnumerator Scan42(MonoBehaviour owner,StartOfRound round,SelectableLevel level){
  yield return null;
  if(!owner||!round||round!=StartOfRound.Instance||!RoundManager.Instance||level!=RoundManager.Instance.currentLevel)yield break;
  var doors=UnityEngine.Object.FindObjectsOfType<TerminalAccessibleObject>();
  yield return null;
  var valves=UnityEngine.Object.FindObjectsOfType<SteamValveHazard>();
  yield return null;
  var lights=UnityEngine.Object.FindObjectsOfType<Light>();
  var chosen=new List<Light>(lights.Length);
  for(int i=0;i<lights.Length;i++){
   if((i&63)==0)yield return null;
   var light=lights[i];
   if(light&&light.type!=LightType.Directional&&!light.GetComponentInParent<GrabbableObject>()&&!light.GetComponentInParent<PlayerControllerB>())chosen.Add(light);
  }
  if(!owner||!round||round!=StartOfRound.Instance||!RoundManager.Instance||level!=RoundManager.Instance.currentLevel)yield break;
  chosen.RemoveAll(o=>!o);
  doors42.SetValue(owner,Array.FindAll(doors,o=>o));valves42.SetValue(owner,Array.FindAll(valves,o=>o));lights42.SetValue(owner,chosen.ToArray());
 }
}

