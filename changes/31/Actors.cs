using System;
using System.Collections.Generic;
using System.Reflection;
using System.Reflection.Emit;
using System.Runtime.InteropServices;
using GameNetcodeStuff;
using HarmonyLib;
using UnityEngine;
using UnityEngine.AI;

public sealed partial class Gameplay {
 [UnmanagedFunctionPointer(CallingConvention.Cdecl)]delegate int AIOrder(IntPtr p,int n,float x,float y,float z,int far,IntPtr keys);
 [UnmanagedFunctionPointer(CallingConvention.Cdecl)]delegate uint AIScan(IntPtr p,int n,IntPtr origin,IntPtr partner,float radius);
 [UnmanagedFunctionPointer(CallingConvention.Cdecl)]delegate float AIRoute(IntPtr p,int n);
 static AIOrder orderNodes;
 static AIScan scanNodes;
 static AIRoute routeLength;
 static Action<EnemyAI,int> eliminate;
 static void InstallActors(IntPtr lib){
  orderNodes=(AIOrder)Marshal.GetDelegateForFunctionPointer(GetProcAddress(lib,"lx_order_ai"),typeof(AIOrder));
  scanNodes=(AIScan)Marshal.GetDelegateForFunctionPointer(GetProcAddress(lib,"lx_scan_ai"),typeof(AIScan));
  routeLength=(AIRoute)Marshal.GetDelegateForFunctionPointer(GetProcAddress(lib,"lx_route_ai"),typeof(AIRoute));
  void Hook(Type t,string m,string patch,string id,bool il=false){
   try{
    if(t==null||t.Module.ModuleVersionId.ToString()!=id){log.LogWarning("LXAI skip "+m);return;}
    var target=AccessTools.DeclaredMethod(t,m);
    var hook=new HarmonyMethod(typeof(Gameplay),patch);
    if(il)h.Patch(target,transpiler:hook);else h.Patch(target,prefix:hook);
    log.LogInfo("LXAI hook "+m);
   }catch(Exception ex){log.LogWarning("LXAI "+m+" "+ex);}
  }
  const string lag="18a9a6af-51e9-4434-9ce7-2f41ddc17c57";
  Hook(AccessTools.TypeByName("PathfindingLagFix.Utilities.AsyncDistancePathfinding+EnemyDistancePathfindingStatus"),"SortNodes",nameof(SortEnemyNodes),lag);
  Hook(AccessTools.TypeByName("PathfindingLagFix.Utilities.NodeOrdering"),"Sort",nameof(SortIndices),lag);
  Hook(AccessTools.TypeByName("LethalIntelligence.Patches.MaskedAIRevamp"),"PickCorner",nameof(MaskCorner),"5eb61d0f-dd8a-407b-b478-f448c0fed72f");
  Hook(typeof(EnemyAI),"GetPathDistance",nameof(RouteLoop),"aca1e98d-6f84-4d3f-85cd-22b6f7be2f9b",true);
  var roaming=AccessTools.TypeByName("PathfindingLib.API.SmartPathfinding.SmartRoaming");
  if(roaming==null)return;
  var remove=AccessTools.Method(typeof(EnemyAI),"EliminateNodeFromSearch",new[]{typeof(int)});
  if(remove==null)return;
  eliminate=(Action<EnemyAI,int>)Delegate.CreateDelegate(typeof(Action<EnemyAI,int>),remove);
  Hook(roaming.GetNestedType("<CurrentSmartSearchCoroutine>d__9",BindingFlags.NonPublic),"MoveNext",nameof(RoamLoop),"5bc5b786-5ac7-4fcd-8e74-ef2bc1cff3b1",true);
 }
 // Scalar jobs retain the original code. Reuse scratch space across calls,
 // never retain scene objects in the per-thread scratch buffer.
 [ThreadStatic] static ulong[] aiKeys;
 [ThreadStatic] static Vector3[] aiPositions;
 [ThreadStatic] static Transform[] aiNodes;
 [ThreadStatic] static int[] aiIDs;
 static unsafe bool OrderAI(Vector3[] a,int n,Vector3 target,int order){
  if(aiKeys==null||aiKeys.Length<n){
   int capacity=Mathf.NextPowerOfTwo(n);
   aiKeys=new ulong[capacity];aiPositions=new Vector3[capacity];aiNodes=new Transform[capacity];aiIDs=new int[capacity];
  }
  fixed(Vector3* p=a)fixed(ulong* k=aiKeys)
    return orderNodes((IntPtr)p,n,target.x,target.y,target.z,order==2?1:0,(IntPtr)k)==n;
 }
 static bool SortEnemyNodes(EnemyAI __0,Vector3 __1,int __2,ref GameObject[] ___AINodes,ref Transform[] ___SortedNodes,ref Vector3[] ___SortedPositions){
  var nodes=__0.allAINodes;
  if(nodes==null||nodes.Length<24||nodes.Length>65536||__2<1||__2>2)return true;
  int n=nodes.Length;
  if(nodes!=___AINodes){
   var tr=new Transform[n];var pos=new Vector3[n];
   for(int i=0;i<n;i++){if(!nodes[i])return true;tr[i]=nodes[i].transform;pos[i]=tr[i].position;}
   ___AINodes=nodes;___SortedNodes=tr;___SortedPositions=pos;
  }
  if(___SortedNodes?.Length!=n||___SortedPositions?.Length!=n||!OrderAI(___SortedPositions,n,__1,__2))return true;
  for(int i=0;i<n;i++){
   int j=unchecked((int)aiKeys[i]);aiNodes[i]=___SortedNodes[j];aiPositions[i]=___SortedPositions[j];
  }
  Array.Copy(aiNodes,___SortedNodes,n);Array.Copy(aiPositions,___SortedPositions,n);
  Array.Clear(aiNodes,0,n);
  return false;
 }
 static bool SortIndices(Vector3[] __0,int __1,Vector3 __2,int __3,ref int[] ___sortedToSourceIndex,ref int ___count){
  int n=__1;
  if(n<24||n>65536||__0==null||n>__0.Length||__3<1||__3>2)return true;
  if(___sortedToSourceIndex.Length<n)___sortedToSourceIndex=new int[n];
  if(___count!=n){for(int i=0;i<n;i++)___sortedToSourceIndex[i]=i;___count=n;}
  if(aiPositions==null||aiPositions.Length<n)aiPositions=new Vector3[Mathf.NextPowerOfTwo(n)];
  for(int i=0;i<n;i++)aiPositions[i]=__0[___sortedToSourceIndex[i]];
  if(!OrderAI(aiPositions,n,__2,__3))return true;
  for(int i=0;i<n;i++)aiIDs[i]=___sortedToSourceIndex[unchecked((int)aiKeys[i])];
  Array.Copy(aiIDs,___sortedToSourceIndex,n);
  return false;
 }
 static unsafe bool MaskCorner(Component __instance,MaskedPlayerEnemy ___maskedEnemy,System.Random ___rng,PlayerControllerB ___companion,NavMeshAgent ___agent,NavMeshPath ___destinationProbe,ref Vector3 ___waypoint,ref bool __result){
  var nodes=___maskedEnemy?___maskedEnemy.allAINodes:null;
  if(nodes==null||nodes.Length<16||!___companion||!___agent||___destinationProbe==null||___rng==null)return true;
  int start=___rng.Next(nodes.Length),tried=0;
  Vector3 here=__instance.transform.position,partner=___companion.transform.position;
  Vector3* chunk=stackalloc Vector3[16];
  __result=false;
  for(int i=0;i<nodes.Length;){
   int n=0;
   while(i<nodes.Length&&n<16){
    var go=nodes[(start+i++)%nodes.Length];if(go)chunk[n++]=go.transform.position;
   }
   uint mask=scanNodes((IntPtr)chunk,n,(IntPtr)(&here),(IntPtr)(&partner),0);
   for(int j=0;j<n;j++){
    if((mask&(1u<<j))==0)continue;
    var pos=chunk[j];
    if(Physics.Linecast(partner+Vector3.up,pos+Vector3.up,StartOfRound.Instance.collidersAndRoomMaskAndDefault,QueryTriggerInteraction.Ignore)
     &&___agent.CalculatePath(pos,___destinationProbe)&&___destinationProbe.status==NavMeshPathStatus.PathComplete){
     ___waypoint=pos;__result=true;return false;
    }
    if(++tried==4)return false;
   }
  }
  return false;
 }
 // Retain the game's NavMesh query and final waypoint validation.
 static unsafe bool RouteSum(EnemyAI enemy,Vector3[] points,int n){
  if(n<8||points==null||n>points.Length)return false;
  fixed(Vector3* p=points){
   float len=routeLength((IntPtr)p,n);
   if(!(len>=0))return false;
   enemy.pathDistance+=len;return true;
  }
 }
 static IEnumerable<CodeInstruction> RouteLoop(IEnumerable<CodeInstruction> instructions,ILGenerator generator){
  var il=new List<CodeInstruction>(instructions);
  int i=il.FindLastIndex(x=>x.opcode==OpCodes.Stfld&&(x.operand as FieldInfo)?.Name=="pathDistance");
  int a=i-16,b=i+8;
  if(a<0||b>=il.Count||il[a].opcode!=OpCodes.Ldc_I4_1||il[a+6].opcode!=OpCodes.Ldloc_1||il[i+6].opcode!=OpCodes.Ldloc_0||
    il[b].opcode!=OpCodes.Ldc_I4_1||(il[i-2].operand as MethodInfo)?.Name!="Distance")return il;
  var end=generator.DefineLabel();il[b].labels.Add(end);
  var first=new CodeInstruction(OpCodes.Ldarg_0);first.labels.AddRange(il[a].labels);il[a].labels.Clear();
  il.InsertRange(a,new[]{first,new CodeInstruction(OpCodes.Ldloc_1),new CodeInstruction(OpCodes.Ldloc_0),
   new CodeInstruction(OpCodes.Call,typeof(Gameplay).GetMethod(nameof(RouteSum),BindingFlags.NonPublic|BindingFlags.Static)),new CodeInstruction(OpCodes.Brtrue,end)});
  log?.LogInfo("LXAI route sum"); return il;
 }
 // Each original yield (i % 10 == 0) stays in the iterator. Only fuse tests
 // up to that yield. Eliminate in descending order through the original method.
 static unsafe void RoamChunk(EnemyAI enemy,Vector3 center,float radius,ref int index){
  int n=index%10+1;
  Vector3* points=stackalloc Vector3[10];
  var nodes=enemy.currentSearch.unsearchedNodes;
  for(int i=0;i<n;i++)points[i]=nodes[index-i].transform.position;
  uint hits=scanNodes((IntPtr)points,n,(IntPtr)(&center),IntPtr.Zero,radius);
  for(int i=0;i<n;i++)if((hits&(1u<<i))!=0)eliminate(enemy,index-i);
  index-=n-1;
 }
 static IEnumerable<CodeInstruction> RoamLoop(IEnumerable<CodeInstruction> instructions){
  var il=new List<CodeInstruction>(instructions);
  int i=il.FindIndex(x=>(x.operand as MethodInfo)?.Name=="EliminateNodeFromSearch");
  int a=i-24;
  if(a<0||i+4>=il.Count||il[a].opcode!=OpCodes.Ldarg_0||il[i+4].opcode!=OpCodes.Rem||
    (il[a+1].operand as FieldInfo)?.FieldType!=typeof(Vector3)||(il[a+4].operand as FieldInfo)?.FieldType!=typeof(EnemyAI)||
    (il[a+17].operand as FieldInfo)?.FieldType!=typeof(float)||(il[i-1].operand as FieldInfo)?.FieldType!=typeof(int))return il;
  for(int j=a;j<=i;j++)if(il[j].blocks.Count!=0||(j>a&&il[j].labels.Count!=0))return il;
  var start=new CodeInstruction(OpCodes.Ldarg_0);start.labels.AddRange(il[a].labels);
  var call=new[]{start,new CodeInstruction(OpCodes.Ldfld,il[a+3].operand),new CodeInstruction(OpCodes.Ldfld,il[a+4].operand),
    new CodeInstruction(OpCodes.Ldarg_0),new CodeInstruction(OpCodes.Ldfld,il[a+1].operand),
    new CodeInstruction(OpCodes.Ldarg_0),new CodeInstruction(OpCodes.Ldfld,il[a+17].operand),
    new CodeInstruction(OpCodes.Ldarg_0),new CodeInstruction(OpCodes.Ldflda,il[i-1].operand),
    new CodeInstruction(OpCodes.Call,typeof(Gameplay).GetMethod(nameof(RoamChunk),BindingFlags.NonPublic|BindingFlags.Static))};
  il.RemoveRange(a,i-a+1);il.InsertRange(a,call);
  return il;
 }
}



