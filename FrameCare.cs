using BepInEx;
using HarmonyLib;
using System;
using System.Collections;
using System.Collections.Generic;
using System.Reflection;
using System.Reflection.Emit;
using UnityEngine;
using UnityEngine.Rendering;

[BepInPlugin("celestix.framecare","CelestiX FrameCare FIXED","1.1.0")]
[DefaultExecutionOrder(31000)]
public sealed class FrameCare: BaseUnityPlugin {
 readonly Harmony hooks=new Harmony("celestix.framecare");
 sealed class Monitor {public Camera cam; public float next; public int frames; public bool paused;}
 readonly List<Monitor> monitors=new List<Monitor>();
 readonly HashSet<int> seen=new HashSet<int>();
 readonly float[] samples=new float[12000];
 int count,slow;
 float sum;
 string zone="";
 int cap;
 void Awake(){
  cap=Mathf.Clamp(Config.Bind("Monitors","RefreshHz",20,"MapCamera and HeadMountedCamera only. Set 0 to disable.").Value,0,60);
  foreach(var target in new[]{"EnemyAI:PlayerIsTargetable","PumaAI:RunTreeMode","PumaAI:Update"}){
   try{var method=AccessTools.Method(target);if(method!=null)hooks.Patch(method,transpiler:new HarmonyMethod(typeof(FrameCare),nameof(Trim)));}
   catch(Exception e){Logger.LogWarning(target+" "+e.Message);}
  }
  RenderPipelineManager.beginCameraRendering+=Rendered;
  StartCoroutine(Restore());
 }
 // Only replace the exact diagnostic expression. Keep labels and exception boundaries.
 static IEnumerable<CodeInstruction> Trim(IEnumerable<CodeInstruction> instructions){
  var il=new List<CodeInstruction>(instructions);
  for(int i=0;i<il.Count;i++){
   if(il[i].opcode!=OpCodes.Ldstr)continue;
   string s=il[i].operand as string;
   int n=s=="Targetable A"?1:s=="Set puma tree mode to idle; {0}"?5:s=="Stalking frozen. Client #{0} A; seenByPumaThroughTrees: {1}; hidingQuickly: {2}"?13:0;
   if(n==0||i+n>=il.Count||!(il[i+n].operand is MethodInfo m)||m.DeclaringType!=typeof(Debug)||m.Name!="Log"||m.GetParameters().Length!=1)continue;
   bool safe=true;
   for(int j=i+1;j<i+n;j++){
    var c=il[j];if(c.labels.Count!=0||c.blocks.Count!=0)safe=false;
    if(c.opcode==OpCodes.Call&&c.operand is MethodInfo f&&f.DeclaringType==typeof(string)&&f.Name=="Format")continue;
    if(c.opcode!=OpCodes.Ldarg_0&&c.opcode!=OpCodes.Ldloc_S&&c.opcode!=OpCodes.Ldloc&&c.opcode!=OpCodes.Ldfld&&c.opcode!=OpCodes.Ldelem_Ref&&c.opcode!=OpCodes.Box)safe=false;
   }
   if(!safe||il[i+n].labels.Count!=0)continue;
   for(int j=i;j<=i+n;j++){il[j].opcode=OpCodes.Nop;il[j].operand=null;}
  }
  return il;
 }
 static FrameCare instance;
 static int Ms()=> (int)(Time.realtimeSinceStartup*1000);
 readonly System.Text.StringBuilder stalls=new System.Text.StringBuilder(512);
 int last,begin,frames,peak,collections;string phase="orbit",slowest="-";int cost;
 static void Enter(System.Reflection.MethodBase __originalMethod,out int __state){
 __state=Ms();var s=instance;if(!s)return;
 string n=__originalMethod.Name;
 switch(n){
 case "StartGame":s.phase="load";break;
 case "GenerateNewFloor":s.phase="dungeon";break;
 case "FinishGeneratingLevel":s.phase="spawn";break;
 case "openingDoorsSequence":s.phase="descent";break;
 case "OnShipLandedMiscEvents":s.phase="landed";break;
 case "ShipLeave":s.phase="return";break;
 case "ShipHasLeft":s.phase="orbit";break;
 default:return;
 }
 s.Logger.LogInfo("LXMARK "+__state+" "+s.phase);
 }
 static void Done(System.Reflection.MethodBase __originalMethod,int __state){
 var s=instance;int d=Ms()-__state;if(s&&d>s.cost){s.cost=d;s.slowest=__originalMethod.Name;}
 }
 void Measure(string area){
 int at=Ms();int gc=GC.CollectionCount(0);
 if(last==0){begin=last=at;collections=gc;return;}
 int delta=at-last;last=at;frames++;peak=Math.Max(peak,delta);
 if(delta>=50)stalls.Append(at).Append(':').Append(delta).Append(':').Append(gc-collections).Append(':').Append(slowest).Append(':').Append(cost).Append(':').Append(phase).Append(',');
 collections=gc;slowest="-";cost=0;
 if(at-begin>=1000)Emit(area);
 }
 void Emit(string area){
 if(frames==0||last<=begin)return;
 Logger.LogInfo("LXFRAME "+last+" "+(last-begin)+" "+frames+" "+peak+" "+area+" "+phase+" "+UnityEngine.Profiling.Profiler.GetTotalAllocatedMemoryLong()/1048576+" "+stalls);
 frames=peak=0;begin=last;stalls.Length=0;
 }
 void Instrument(){
 instance=this;
 foreach(var method in new[]{"StartOfRound:StartGame","StartOfRound:openingDoorsSequence","StartOfRound:OnShipLandedMiscEvents","StartOfRound:ShipLeave","StartOfRound:ShipHasLeft","RoundManager:GenerateNewFloor","RoundManager:FinishGeneratingLevel","RoundManager:SpawnScrapInLevel","RoundManager:SpawnMapObjects","RoundManager:SpawnSyncedProps","RoundManager:GeneratedFloorPostProcessing","RoundManager:SpawnOutsideHazards","LazyLanding+Runner:RunJobs"}){
 try{var m=AccessTools.Method(method);if(m!=null)hooks.Patch(m,new HarmonyMethod(typeof(FrameCare),nameof(Enter)),new HarmonyMethod(typeof(FrameCare),nameof(Done)));}
 catch(Exception e){Logger.LogWarning(method+" "+e.Message);}
 }
 }

 void Start(){Instrument();
  foreach(var a in AppDomain.CurrentDomain.GetAssemblies()){
   if(a.IsDynamic||a.GetName().Name!="LC-Backrooms-Renewed"||a.ManifestModule.ModuleVersionId.ToString()!="5e23b726-f2cc-4177-b736-79460c71e521")continue;
   try{
    var t=a.GetType("VELDDev.BackroomsRenewed.Generation.CellBehaviour");
    hooks.Patch(AccessTools.Method(t,"InitializeClientRpc"),transpiler:new HarmonyMethod(typeof(FrameCare),nameof(TrimCell)));
   }catch(Exception e){Logger.LogWarning(e.Message);}
  }
 }
 static IEnumerable<CodeInstruction> TrimCell(IEnumerable<CodeInstruction> input){
  var il=new List<CodeInstruction>(input);
  int i=il.FindIndex(x=>x.opcode==OpCodes.Ldstr&&x.operand as string=="Initializing cell ceiling has {0} materials");
  if(i<2||i+8>=il.Count||!(il[i-2].operand is MethodInfo start)||start.Name!="get_Instance"||
     !(il[i+8].operand is MethodInfo end)||end.Name!="LogInfo"||il.GetRange(i-1,10).Exists(c=>c.labels.Count>0||c.blocks.Count>0))return il;
  for(int j=i-2;j<=i+8;j++){il[j].opcode=OpCodes.Nop;il[j].operand=null;}
  return il;
 }
 void Rendered(ScriptableRenderContext ctx,Camera cam){
  if(!cam||!cam.targetTexture)return;
  foreach(var m in monitors)if(m.cam==cam){m.frames++;return;}
  if(!seen.Add(cam.GetInstanceID()))return;
  if(cam.name=="MapCamera"||cam.name=="HeadMountedCamera")monitors.Add(new Monitor{cam=cam,frames=1});
 }
 void Update(){Resume();}
 void LateUpdate(){
  var round=StartOfRound.Instance;
  if(!round||!round.localPlayerController)return;
  var pl=round.localPlayerController;
  float now=Time.unscaledTime;
  for(int i=monitors.Count-1;i>=0;i--){
   var m=monitors[i];var cam=m.cam;
   if(!cam){monitors.RemoveAt(i);continue;}
   if(cap==0||!cam.enabled||!cam.targetTexture||cam==pl.gameplayCamera||cam==Camera.main||cam==round.activeCamera)continue;
   if(now>=m.next){m.next=Mathf.Max(now,m.next+1f/cap)+((now-m.next)>1f/cap?1f/cap:0);continue;}
   cam.enabled=false;m.paused=true;
  }
  string z=pl.isPlayerDead?"spectator":pl.isInsideFactory?"facility":pl.isInHangarShipRoom?"ship":"outside";
  Measure(z);if(z!=zone){zone=z;sum=0;slow=count=0;foreach(var m in monitors)m.frames=0;return;}
  float dt=Time.unscaledDeltaTime;if(dt<=0)return;
  sum+=dt;samples[count++]=dt*1000;if(dt>.05f)slow++;
  if(sum<30&&count<samples.Length)return;
  Array.Sort(samples,0,count);
  string cams="";
  foreach(var m in monitors){cams+=" "+m.cam.name+"="+(m.frames/sum).ToString("F1");m.frames=0;}
  Logger.LogInfo($"zone={zone} fps={count/sum:F1} p99ms={samples[(count-1)*99/100]:F1} over50ms={slow} unityMiB={UnityEngine.Profiling.Profiler.GetTotalAllocatedMemoryLong()/1048576}"+cams);
  sum=0;slow=count=0;
 }
 void Resume(){foreach(var m in monitors)if(m.paused){if(m.cam)m.cam.enabled=true;m.paused=false;}}
 IEnumerator Restore(){var end=new WaitForEndOfFrame();while(true){yield return end;Resume();}}
 void OnDisable(){Emit(zone);last=0;Resume();}
 void OnDestroy(){RenderPipelineManager.beginCameraRendering-=Rendered;Resume();hooks.UnpatchSelf();}
}

