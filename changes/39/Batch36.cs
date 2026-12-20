using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Reflection;
using System.Reflection.Emit;
using System.Runtime.CompilerServices;
using HarmonyLib;
using UnityEngine;
using Unity.Netcode;

public sealed partial class Gameplay {
 sealed class SpawnBatch36 {
  public SpawnSyncedObject[] items;
  public SelectableLevel level;
  public int index,steps;
  public long start,peak,work;
 }
 static readonly ConditionalWeakTable<object,SpawnBatch36> batches36=new ConditionalWeakTable<object,SpawnBatch36>();
 static readonly MethodInfo spawn36=typeof(RoundManager).GetMethod("SpawnSyncedProps",Type.EmptyTypes);
 static void InstallBatch36(){
  if(typeof(RoundManager).Module.ModuleVersionId.ToString()!="aca1e98d-6f84-4d3f-85cd-22b6f7be2f9b"||spawn36==null)return;
  try{
   var iterator=AccessTools.Inner(typeof(RoundManager),"<LoadNewLevelWait>d__167");
   h.Patch(AccessTools.DeclaredMethod(iterator,"MoveNext"),transpiler:new HarmonyMethod(typeof(Gameplay),nameof(BatchIL36)){priority=Priority.Last});
  }catch(Exception e){log.LogWarning("LX36 vanilla spawn "+e.Message);}
 }
 // Re-enter the existing coroutine at its wait-complete state. No detached job
 // can outlive a cancelled load. Leave post-processing and the finish RPC in place.
 static IEnumerable<CodeInstruction> BatchIL36(IEnumerable<CodeInstruction> instructions,ILGenerator generator){
  var il=new List<CodeInstruction>(instructions);
  int i=il.FindIndex(x=>x.opcode==OpCodes.Call&&Equals(x.operand,spawn36));
  if(i<10||i+1>=il.Count||il.FindLastIndex(x=>Equals(x.operand,spawn36))!=i||
     il[i-1].opcode!=OpCodes.Ldloc_1||il[i-2].opcode!=OpCodes.Stfld||
     !(il[i-2].operand is FieldInfo state)||state.Name!="<>1__state"||
     il[i-3].opcode!=OpCodes.Ldc_I4_M1||il[i-4].opcode!=OpCodes.Ldarg_0||
     il[i-5].opcode!=OpCodes.Ret||il[i-6].opcode!=OpCodes.Ldc_I4_1||
     !Equals(il[i-7].operand,state)||il[i-8].opcode!=OpCodes.Ldc_I4_6||
     il[i-10].opcode!=OpCodes.Stfld||!(il[i-10].operand is FieldInfo current)||
     current.Name!="<>2__current"||il[i].blocks.Count!=0)return il;
  int post=il.FindIndex(i,x=>(x.operand as MethodInfo)?.Name=="GeneratedFloorPostProcessing");
  if(post<=i||!il.Exists(x=>(x.operand as MethodInfo)?.Name=="FinishGeneratingNewLevelClientRpc"))return il;
  var done=generator.DefineLabel();il[i+1].labels.Add(done);
  il[i].opcode=OpCodes.Ldarg_0;il[i].operand=null;
  var wait=generator.DefineLabel();var resume=new CodeInstruction(OpCodes.Ldarg_0);resume.labels.Add(wait);
  il.InsertRange(i+1,new[]{
   new CodeInstruction(OpCodes.Call,typeof(Gameplay).GetMethod(nameof(Step36),BindingFlags.Static|BindingFlags.NonPublic)),
   new CodeInstruction(OpCodes.Switch,new[]{wait,done}),
   new CodeInstruction(OpCodes.Ldc_I4_0),new CodeInstruction(OpCodes.Ret),
   resume,new CodeInstruction(OpCodes.Ldnull),new CodeInstruction(OpCodes.Stfld,current),
   new CodeInstruction(OpCodes.Ldarg_0),new CodeInstruction(OpCodes.Ldc_I4_6),new CodeInstruction(OpCodes.Stfld,state),
   new CodeInstruction(OpCodes.Ldc_I4_1),new CodeInstruction(OpCodes.Ret)
  });
  return il;
 }
 static bool Budget36(int processed,long ticks,long elapsed,long frequency){
  return processed>0 && elapsed<frequency*2 && (processed>=24 || ticks>=frequency/250);
 }
 // -1 cancels the obsolete coroutine, 0 yields one frame, 1 continues.
 static int Step36(RoundManager round,object iterator){
  long begin=Stopwatch.GetTimestamp(),freq=Stopwatch.Frequency;
  if(!batches36.TryGetValue(iterator,out var b)){
   var patches=Harmony.GetPatchInfo(spawn36);
   if(patches!=null)foreach(string owner in patches.Owners)
    if(owner!="celestix.framecare"){log.LogInfo("LX36 spawn compatibility fallback");round.SpawnSyncedProps();return 1;}
   if(!round.IsServer||!round.currentLevel){round.SpawnSyncedProps();return 1;}
   b=new SpawnBatch36{level=round.currentLevel,start=begin};
   try{
    b.items=UnityEngine.Object.FindObjectsOfType<SpawnSyncedObject>();
    if(b.items==null||b.items.Length==0){round.SpawnSyncedProps();return 1;}
    round.mapPropsContainer=GameObject.FindGameObjectWithTag("MapPropsContainer");
    if(!round.mapPropsContainer){round.SpawnSyncedProps();return 1;}
    var bounds=GameObject.FindGameObjectWithTag("SpecialStartRoomBounds");
    if(bounds)round.startRoomSpecialBounds=bounds.GetComponent<Collider>();
    round.spawnedSyncedObjects.Clear();
    batches36.Add(iterator,b);
   }catch(Exception e){log.LogWarning("LX36 spawn setup "+e.Message);round.SpawnSyncedProps();return 1;}
  }
  int first=b.index;
  try{
   if(!round||!round.IsServer||round.currentLevel!=b.level||!round.mapPropsContainer){
    batches36.Remove(iterator);log.LogWarning("LX36 spawn context changed");return -1;
   }
   while(b.index<b.items.Length){
    var marker=b.items[b.index++];
    var tr=marker.transform;
    var obj=UnityEngine.Object.Instantiate(marker.spawnPrefab,tr.position,tr.rotation,round.mapPropsContainer.transform);
    if(obj){
     obj.GetComponent<NetworkObject>().Spawn(true);
     round.spawnedSyncedObjects.Add(obj);
    }
    long now=Stopwatch.GetTimestamp();
    if(Budget36(b.index-first,now-begin,now-b.start,freq))break;
   }
  }catch(Exception e){
   // As in the original, never replay the already networked prefix.
   batches36.Remove(iterator);log.LogError("LX36 spawn "+b.index+"/"+b.items.Length+" "+e);return 1;
  }
  long end=Stopwatch.GetTimestamp();
  b.steps++;b.peak=Math.Max(b.peak,end-begin);b.work+=end-begin;
  if(b.index<b.items.Length)return 0;
  batches36.Remove(iterator);
  log.LogInfo($"LX36 spawn={b.index} steps={b.steps} peakMs={b.peak*1000/freq} workMs={b.work*1000/freq} wallMs={(end-b.start)*1000/freq}");
  return 1;
 }
}
