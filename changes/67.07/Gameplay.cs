using System;
using System.Collections.Generic;
using System.Reflection;
using System.Runtime.CompilerServices;
using BepInEx;
using HarmonyLib;
using UnityEngine;
using UnityEngine.AI;
using Unity.Netcode;
using Object=UnityEngine.Object;

[BepInDependency("com.fumiko.CullFactory",BepInDependency.DependencyFlags.SoftDependency)]
[BepInDependency("Zaggy1024.PathfindingLagFix",BepInDependency.DependencyFlags.SoftDependency)]
[BepInDependency("Zaggy1024.PathfindingLib",BepInDependency.DependencyFlags.SoftDependency)]
[BepInDependency("ScienceBird.UniversalRadar",BepInDependency.DependencyFlags.SoftDependency)]
[BepInDependency("Zaggy1024.OpenBodyCams",BepInDependency.DependencyFlags.SoftDependency)]
[BepInDependency("Kasablanca.Unconfirmed",BepInDependency.DependencyFlags.SoftDependency)]
[BepInDependency("celestix.sandbox")]
[BepInPlugin("celestix.gameplay","CelestiX Gameplay FIXED","1.5.6")]
[BepInDependency("meow.ModelReplacementAPI")]
[BepInDependency("celestix.parallelcore",BepInDependency.DependencyFlags.SoftDependency)]
[BepInDependency("VirusTLNR.LethalIntelligence")]
[BepInDependency("com.y4ngz.company.shipsystems")]
public sealed partial class Gameplay:BaseUnityPlugin{
 static Harmony h=new Harmony("celestix.gameplay");
 static BepInEx.Logging.ManualLogSource log;
 void Awake(){
  log=Logger;
  InstallVisions();
  Install58();
  Bind(typeof(EnemyAI),"ChooseClosestNodeToPosition",nameof(ValidNodes));
  Bind(typeof(RoundManager),"SpawnMapObjects",nameof(Events),null,nameof(Restore));
  Bind(typeof(MaskedPlayerEnemy),"Update",null,nameof(Walk));
  Bind(typeof(MaskedPlayerEnemy),"OnCollideWithPlayer",nameof(BlockHit));
  InstallFuel33();
  Bind(typeof(MaskedPlayerEnemy),"LookAtFocusedPosition",null,nameof(KeepHeading));
  var cams=AccessTools.TypeByName("OpenBodyCams.BodyCamComponent");
  if(cams!=null)Bind(cams,"ApplyCullingOverrides",null,nameof(MaskedCamera));
  var ai=AccessTools.TypeByName("LethalIntelligence.Patches.MaskedAIRevamp");
  Bind(ai,"CheckOutdoorRoute",nameof(NoWarp));
  Bind(ai,"Walk",nameof(WaitForDoor)); Bind(ai,"LateUpdate",null,nameof(FinishMotion));
  foreach(var name in new[]{"SpawnEnemiesOutside","PlotOutEnemiesForNextHour"}){
   try{h.Patch(AccessTools.DeclaredMethod(typeof(RoundManager),name),transpiler:new HarmonyMethod(typeof(Gameplay),nameof(Batch)));}
   catch(Exception e){log.LogWarning("LXDAY "+e.Message);}
  }
  Install42(); InstallInteraction67(); Install36(); InstallBatch36(); InstallModels(); InstallHotPaths();
 }
 static void Bind(Type type,string name,string pre=null,string post=null,string final=null){
  try{
   HarmonyMethod Patch(string s)=>s==null?null:new HarmonyMethod(typeof(Gameplay),s);
   h.Patch(AccessTools.DeclaredMethod(type,name),Patch(pre),Patch(post),null,Patch(final),null);
  }catch(Exception e){log.LogError(name+" "+e.Message);}
 }
 static bool NoWarp(Component __instance,Vector3 __0){
  var s=StartOfRound.Instance;
  if(!s||!s.hangarDoorsClosed||!s.shipInnerRoomBounds)return true;
  var area=s.shipInnerRoomBounds.bounds;
  area.Expand(new Vector3(5,4,5));
  var p=__instance.transform.position;
  if(area.Contains(p)||area.Contains(__0))return false;
  var d=__0-p;
  return !area.IntersectRay(new Ray(p,d),out var t)||t>d.magnitude;
 }
 static bool WaitForDoor(MaskedPlayerEnemy ___maskedEnemy){
  return !___maskedEnemy||!StartOfRound.Instance||!StartOfRound.Instance.hangarDoorsClosed||
   !moves.TryGetValue(___maskedEnemy,out var m)||!m.frozen;
 }
 static IEnumerable<CodeInstruction> Batch(IEnumerable<CodeInstruction> instructions,MethodBase __originalMethod){
  bool outside=__originalMethod.Name=="SpawnEnemiesOutside";
  var code=new List<CodeInstruction>(instructions);
  var target=outside?AccessTools.Method(typeof(Mathf),"Clamp",new[]{typeof(int),typeof(int),typeof(int)}):
   AccessTools.Method(typeof(Mathf),"RoundToInt",new[]{typeof(float)});
  int i=code.FindIndex(x=>x.Calls(target));
  if(i<0)return code;
  code.InsertRange(i+1,new[]{
   new CodeInstruction(System.Reflection.Emit.OpCodes.Ldarg_0),
   new CodeInstruction(outside?System.Reflection.Emit.OpCodes.Ldc_I4_1:System.Reflection.Emit.OpCodes.Ldc_I4_0),
   new CodeInstruction(System.Reflection.Emit.OpCodes.Call,AccessTools.Method(typeof(Gameplay),nameof(ScaleBatch)))
  });
  return code;
 }
 static int ScaleBatch(int n,RoundManager rm,bool outside){
  if(n<=0||!rm.IsServer||!rm.currentLevel)return n;
  float rate=Curve67.Rate(Curve67.Quota,rm.currentLevel.riskLevel);
  var rng=outside?rm.OutsideEnemySpawnRandom:rm.EnemySpawnRandom;
  float f=n*rate;
  int result=(int)f;
  return result+(rng!=null&&rng.NextDouble()<f-result?1:0);
 }
 static bool ValidNodes(EnemyAI __instance,ref Transform __result){
  var nodes=__instance.allAINodes;
  if(nodes!=null){
   for(int i=0;i<nodes.Length;i++){
    if(nodes[i])continue;
    nodes=Array.FindAll(nodes,x=>x);
    __instance.allAINodes=nodes;
    break;
   }
   if(nodes.Length>0)return true;
  }
  __result=__instance.transform;
  return false;
 }
 const string Lgu="MoreShipUpgrades.";
 static Type contract;
 static Func<NetworkBehaviour> currentContract;
 static FieldInfo level,kind;
 static MethodInfo sync;
 static List<string> choices;
 static void Events(RoundManager __instance,out Action __state){
  __state=null;
  if(!__instance.IsServer)return;
  var map=__instance.currentLevel;
  if(!map||map.indoorMapHazards==null)return;
  string stage="bind";
  try{
   if(currentContract==null){
    // Resolve against the actual plugin, not a global name search in loaded assemblies.
    if(!BepInEx.Bootstrap.Chainloader.PluginInfos.TryGetValue("com.malco.lethalcompany.moreshipupgrades",out var entry)||!entry.Instance){
     log.LogWarning("LXEVENT LGU plugin unavailable");return;
    }
    var assembly=entry.Instance.GetType().Assembly;
    var manager=assembly.GetType(Lgu+"Managers.ContractManager",true);
    contract=assembly.GetType(Lgu+"UpgradeComponents.Contracts.ContractObject",true);
    level=AccessTools.Field(manager,"contractLevel");kind=AccessTools.Field(manager,"contractType");
    sync=AccessTools.Method(manager,"SyncContractDetailsClientRpc",new[]{typeof(string),typeof(int)});
    choices=(List<string>)AccessTools.Field(assembly.GetType(Lgu+"Misc.CommandParser",true),"contracts").GetValue(null);
    if(level==null||kind==null||sync==null||choices==null)throw new MissingMemberException("LGU contract API");
    currentContract=(Func<NetworkBehaviour>)Delegate.CreateDelegate(typeof(Func<NetworkBehaviour>),AccessTools.PropertyGetter(manager,"Instance"));
   }
   stage="manager";
   var cm=currentContract();
   if(!cm||!cm.IsSpawned){log.LogWarning("LXEVENT no spawned LGU manager; keeping native rules");return;}
   stage="prefabs";
   string active=cm==null?"None":(string)kind.GetValue(cm);
   var hazards=map.indoorMapHazards;
   var tags=new Dictionary<int,string>();
   var possible=new List<int>();
   for(int i=0;i<hazards.Length;i++){
    var prefab=hazards[i].hazardType?.prefabToSpawn;
    if(!prefab||contract==null)continue;
    if(prefab.name.IndexOf("MedkitMapItem",StringComparison.OrdinalIgnoreCase)>=0){tags.Add(i,"Extraction");continue;}
    var c=prefab.GetComponent(contract);
    if(!c)continue;
    var tag=c.GetType().Name.Replace("Contract","").Replace("DataRetrieval","Data");
    tags.Add(i,tag);
    int index=choices.IndexOf(tag);
    if(index>=0&&!possible.Contains(index))possible.Add(index);
   }
   stage="roll";
   var rng=new System.Random(StartOfRound.Instance.randomMapSeed^0x34a289);
   if(cm!=null&&active=="None"&&(string)level.GetValue(cm)=="None"&&possible.Count>0&&rng.Next(100)<Mathf.RoundToInt(45*Curve67.Rate(Curve67.Quota,__instance.currentLevel.riskLevel))){
    int n=possible[rng.Next(possible.Count)];
    try{
     var send=(Action<string,int>)Delegate.CreateDelegate(typeof(Action<string,int>),cm,sync);
     send(map.PlanetName,n);
    }catch(Exception e){
     // Continue suppressing unrelated contract objects even if initiating one fails.
     log.LogError("LXEVENT sync "+e);
    }
    active=(string)kind.GetValue(cm);
   }
   if(cm==null||(string)level.GetValue(cm)!=map.PlanetName)active="None";
   stage="curves";
   var restore=new List<Action>();
   __state=()=>{foreach(var undo in restore)undo();};
   var zero=AnimationCurve.Constant(0,1,0);
   foreach(var pair in tags){
    int i=pair.Key;
    if(pair.Value==active)continue;
    var curve=hazards[i].numberToSpawn;
    restore.Add(()=>hazards[i].numberToSpawn=curve);
    hazards[i].numberToSpawn=zero;
   }
   log.LogInfo($"LXEVENT active={active} prefabs={tags.Count}");
  }catch(Exception e){log.LogError("LXEVENT "+stage+" "+e);}
 }
 static void Restore(Action __state)=>__state?.Invoke();

 sealed class Motion{
  public Gaze gaze;
  public bool frozen,stopped,started;
  public GameNetcodeStuff.PlayerControllerB visitor;
  public float nextScan,met,check,stuck,until;
  public Vector3 exit,probe,visual;
  public float visualSpeed;
  public bool pause;
  public Vector3 previous;
  public float heading,speed,limited=-1;
  public bool rotation;
 }
 static ConditionalWeakTable<MaskedPlayerEnemy,Motion> moves=new ConditionalWeakTable<MaskedPlayerEnemy,Motion>();
 static Vector3 Flat(Vector3 x){x.y=0;return x;}
 static bool BlockHit(MaskedPlayerEnemy __instance,Collider __0){
  var s=StartOfRound.Instance;
  if(!s||!s.hangarDoorsClosed||!__instance.isOutside||!__0)return true;
  var player=__0.GetComponentInParent<GameNetcodeStuff.PlayerControllerB>();
  return !player||player.isInHangarShipRoom==s.shipInnerRoomBounds.bounds.Contains(__instance.transform.position+Vector3.up);
 }
 static void MaskedCamera(Transform ___currentActualTarget,Transform ___currentAttachmentPoint,Transform ___CameraContainer){
  if(!___currentActualTarget||!___CameraContainer||!___currentAttachmentPoint||
     !___currentActualTarget.TryGetComponent(out MaskedPlayerEnemy mimic)||mimic.eye!=___currentAttachmentPoint||
     mimic.isEnemyDead||mimic.inSpecialAnimation||mimic.stunNormalizedTimer>=0||!moves.TryGetValue(mimic,out var m))return;
  ___CameraContainer.rotation=___currentAttachmentPoint.rotation*Quaternion.Euler(m.gaze.Pitch,0,0);
 }
 static void KeepHeading(MaskedPlayerEnemy __instance,float ___currentLookAngle){
  RestoreHeading(__instance);
  UpdateGaze(__instance,___currentLookAngle);
 }
 static void UpdateGaze(MaskedPlayerEnemy e,float basePitch){
  var motion=moves.GetOrCreateValue(e);
  if(e.inSpecialAnimation||e.isEnemyDead||e.stunNormalizedTimer>0){motion.gaze=default;return;}
  var net=NetworkManager.Singleton;
  motion.gaze.Step(e.transform.eulerAngles.y,Time.deltaTime,net&&net.IsListening?net.ServerTime.Time:Time.time,e.NetworkObjectId);
  var tilt=e.headTiltTarget;
  if(tilt && (!e.eye||!e.eye.IsChildOf(tilt)))
   tilt.localRotation=Quaternion.Euler(Mathf.Clamp(Mathf.Clamp(Mathf.DeltaAngle(0,basePitch),-6,13)+motion.gaze.Pitch,0,29),0,0);
 }
 static void RestoreHeading(MaskedPlayerEnemy __instance){
  if(!moves.TryGetValue(__instance,out var m)||!m.started||!__instance.IsOwner||__instance.inSpecialAnimation||__instance.isEnemyDead)return;
  var t=__instance.transform;
  if(!m.pause&&!m.frozen&&__instance.agent&&__instance.agent.enabled&&__instance.agent.isOnNavMesh&&
    (__instance.agent.isStopped||!__instance.agent.hasPath))
    m.heading=Mathf.MoveTowardsAngle(m.heading,t.eulerAngles.y,140f*Time.deltaTime);
  t.rotation=Quaternion.Euler(0,m.heading,0);
 }
 // Choose a clear navmesh corridor without allocating a path or sampling through a wall.
 static bool Corridor(NavMeshAgent a,Vector3 p,Vector3 wish,out Vector3 best){
  best=p;float score=1.6f;
  for(int i=0;i<7;i++){
   float yaw=(i%2==0?1:-1)*((i+1)/2)*38;
   var d=Quaternion.Euler(0,yaw,0)*wish.normalized;
   var end=p+6*d;
   float len=a.Raycast(end,out var hit)?Flat(hit.position-p).magnitude:6;
   if(len<2||Physics.Raycast(p+Vector3.up,d,Math.Min(1.7f,len),StartOfRound.Instance.collidersAndRoomMaskAndDefault,QueryTriggerInteraction.Ignore))continue;
   float quality=len-.26f*i;
   if(quality>score){best=p+d*(len-.55f);score=quality;}
  }
  return best!=p;
 }
 static bool Encounter(MaskedPlayerEnemy e,Motion m,Vector3 p,float now,ref Vector3 dir){
  var a=e.agent;
  if(e.isOutside||e.stunNormalizedTimer>0||a.isOnOffMeshLink){m.visitor=null;m.until=0;return false;}
  if(!m.visitor&&now>=m.nextScan&&now>=m.until){
   m.nextScan=now+.44f;
   foreach(var pl in StartOfRound.Instance.allPlayerScripts){
    if(!pl||!pl.isPlayerControlled||pl.isPlayerDead||!pl.isInsideFactory)continue;
    var off=pl.transform.position-p;
    if(off.sqrMagnitude<5||off.sqrMagnitude>32||Mathf.Abs(off.y)>1.3f||Vector3.Dot(e.transform.forward,off)<0)continue;
    if(Physics.Linecast(p+Vector3.up*1.5f,pl.transform.position+Vector3.up*1.5f,StartOfRound.Instance.collidersAndRoomMaskAndDefault,QueryTriggerInteraction.Ignore))continue;
    m.nextScan=now+28;
    if((e.NetworkObjectId+(ulong)now)%3==0)break;
    m.visitor=pl;m.met=now;break;
   }
  }
  if(m.visitor){
   var pl=m.visitor;var off=Flat(pl.transform.position-p);
   float time=now-m.met;
   if(pl.isPlayerDead||!pl.isPlayerControlled||!pl.isInsideFactory||off.sqrMagnitude>49||off.sqrMagnitude<1||a.Raycast(pl.transform.position,out _)){
    m.visitor=null;return false;
   }
   if(time<3.12f){
    dir=off;

    if(off.sqrMagnitude>8 && time<1.3f){
     dir=off.normalized;
     a.velocity=Mathf.Abs(Vector3.SignedAngle(e.transform.forward,dir,Vector3.up))<15?dir*1.95f:Vector3.zero;
     return false;
    }
    if(time<1.3f){m.met=now-1.3f;time=1.3f;}
    float yaw=time<1.52f?0:time<2.07f?26*Mathf.Sin((time-1.52f)*22):time<2.61f?155:0;
    dir=Quaternion.Euler(0,yaw,0)*off;return true;
   }
   m.visitor=null;
   if(Corridor(a,p,-off,out m.exit))m.until=now+1.6f;
  }
  if(now<m.until){
   dir=Flat(m.exit-p);
   if(dir.sqrMagnitude<.55f||a.Raycast(m.exit,out _)){m.until=0;return false;}
   a.velocity=Mathf.Abs(Vector3.SignedAngle(e.transform.forward,dir,Vector3.up))<16?dir.normalized*4.8f:Vector3.zero;
  }
  return false;
 }
 static void FinishMotion(MaskedPlayerEnemy ___maskedEnemy){
  var e=___maskedEnemy;
  if(!e||!moves.TryGetValue(e,out var m)||e.isEnemyDead||e.inSpecialAnimation)return;
  var pos=e.transform.position;
  m.visualSpeed=Mathf.Lerp(m.visualSpeed,Flat(pos-m.visual).magnitude/Mathf.Max(.001f,Time.deltaTime),Time.deltaTime*12);
  m.visual=pos;
  if(!e.isOutside&&e.creatureAnimator)e.creatureAnimator.SetBool("Running",m.visualSpeed>3.9f);
  if(!e.IsOwner||!m.started||!e.agent||!e.agent.enabled||!e.agent.isOnNavMesh)return;
  var a=e.agent;
  if(m.pause){a.speed=0;a.velocity=Vector3.zero;}
  else if(m.limited>=0&&a.speed>m.limited)a.speed=m.limited;
  e.transform.rotation=Quaternion.Euler(0,m.heading,0);
 }
 static void Walk(MaskedPlayerEnemy __instance){
  var e=__instance;var a=e.agent;var s=StartOfRound.Instance;
  if(!s||!a||!a.enabled||!a.isOnNavMesh)return;
  var t=e.transform;var p=t.position;
  var m=moves.GetOrCreateValue(e);
  if(m.limited>=0&&Mathf.Approximately(a.speed,m.limited))a.speed=m.speed;
  m.limited=-1;
  if(!e.IsOwner||e.isEnemyDead||e.inSpecialAnimation){
   if(m.started)a.updateRotation=m.rotation;
   if(m.frozen)a.isStopped=m.stopped;
   m.started=m.frozen=false;return;
  }
  if(!m.started){m.previous=p;m.heading=t.eulerAngles.y;m.rotation=a.updateRotation;m.started=true;}
  a.updateRotation=false;
  var goal=a.hasPath?Flat(a.steeringTarget-p):Vector3.zero;
  var v=Flat(a.velocity);
  bool hold=false;
  if(e.isOutside&&s.hangarDoorsClosed&&s.outsideDoorPosition&&s.shipInnerRoomBounds){
   var box=s.shipInnerRoomBounds.bounds;
   var door=s.outsideDoorPosition.position;
   var axis=Flat(box.center-door).normalized;
   var edge=box.ClosestPoint(door+Vector3.up);
   var rel=Flat(p-edge);var z=Vector3.Dot(rel,axis);
   if(Mathf.Abs(z)<2.25f&&(rel-axis*z).sqrMagnitude<3.3f&&Mathf.Abs(p.y-door.y)<2.6f){
    var prev=Flat(m.previous-edge);
    float before=Vector3.Dot(prev,axis);
    float side=before<=0?-1:1;
    bool crossed=before*z<0&&prev.sqrMagnitude<9;
    hold=m.frozen||crossed||(Mathf.Abs(z)<.95f&&Vector3.Dot(goal+v,axis)*side<0);
    if(hold){
     if(!m.frozen)m.stopped=a.isStopped;
     if(crossed)a.Warp(m.previous);
     a.isStopped=true;a.velocity=Vector3.zero;
     goal=-side*axis;v=Vector3.zero;
    }
   }
  }
  if(m.frozen&&!hold)a.isStopped=m.stopped;
  m.frozen=hold;m.previous=t.position;
  var dir=goal.sqrMagnitude>.01f?goal:v;
  float now=Time.time;

  m.pause=false;
  bool gesture=!hold&&Encounter(e,m,p,now,ref dir);
  bool special=m.visitor||now<m.until;
  if(!hold&&!special&&!e.isOutside&&now>=m.check){
   m.check=now+.45f;
   if(!a.isStopped&&a.speed>0&&a.hasPath&&!a.pathPending&&a.remainingDistance>a.stoppingDistance+.45f&&Flat(p-m.probe).sqrMagnitude<.025f){
    if(++m.stuck>=3&&Corridor(a,p,dir.sqrMagnitude>.01f?dir:t.forward,out var opening)){
     m.stuck=0;a.SetDestination(opening);dir=opening-p;
    }
   }else m.stuck=0;
   m.probe=p;
  }
  if(dir.sqrMagnitude>.01f&&(!a.isStopped||hold||special)){
   float target=Quaternion.LookRotation(dir).eulerAngles.y;
   m.heading=Mathf.MoveTowardsAngle(m.heading,target,(gesture?550:365)*Time.deltaTime);
   float delta=Mathf.Abs(Mathf.DeltaAngle(m.heading,target));
   if(!hold){
    m.pause=gesture||delta>22;
    m.speed=a.speed;
    float limit=e.isOutside?6.2f:now<m.until?4.8f:2.05f;
    if(m.pause)a.velocity=Vector3.zero;
    a.speed=m.limited=m.pause?0:Math.Min(a.speed,limit);
   }
  }else m.heading=Mathf.MoveTowardsAngle(m.heading,t.eulerAngles.y,250*Time.deltaTime);
  t.rotation=Quaternion.Euler(0,m.heading,0);
 }
}


