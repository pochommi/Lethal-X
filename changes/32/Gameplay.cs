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
[BepInPlugin("celestix.gameplay","CelestiX Gameplay FIXED","1.2.1")]
[BepInDependency("meow.ModelReplacementAPI")]
[BepInDependency("celestix.parallelcore",BepInDependency.DependencyFlags.SoftDependency)]
[BepInDependency("VirusTLNR.LethalIntelligence")]
[BepInDependency("com.y4ngz.company.shipsystems")]
public sealed partial class Gameplay:BaseUnityPlugin{
 static Harmony h=new Harmony("celestix.gameplay");
 static BepInEx.Logging.ManualLogSource log;
 void Awake(){
  log=Logger;
  Bind(typeof(RoundManager),"RefreshEnemiesList",null,nameof(Power));
  Bind(typeof(RoundManager),"SpawnMapObjects",nameof(Events),null,nameof(Restore));
  Bind(typeof(MaskedPlayerEnemy),"Update",null,nameof(Walk));
  Bind(typeof(MaskedPlayerEnemy),"OnCollideWithPlayer",nameof(BlockHit));
  Bind(AccessTools.TypeByName("Y4NGZCompany.ShipSystems.Layout.ShipSystemsController"),"EnsureWorldSystems",null,nameof(Fuel));
  Bind(typeof(MaskedPlayerEnemy),"LookAtFocusedPosition",null,nameof(KeepHeading));
  var ai=AccessTools.TypeByName("LethalIntelligence.Patches.MaskedAIRevamp");
  Bind(ai,"CheckOutdoorRoute",nameof(NoWarp));
  Bind(ai,"Walk",nameof(WaitForDoor));
  foreach(var name in new[]{"SpawnEnemiesOutside","PlotOutEnemiesForNextHour"}){
   try{h.Patch(AccessTools.DeclaredMethod(typeof(RoundManager),name),transpiler:new HarmonyMethod(typeof(Gameplay),nameof(Batch)));}
   catch(Exception e){log.LogWarning("LXDAY "+e.Message);}
  }
  InstallModels(); InstallHotPaths();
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
  if(n<=0||!rm.IsServer)return n;
  int floor=outside?rm.minOutsideEnemiesToSpawn:rm.minEnemiesToSpawn;
  var rng=outside?rm.OutsideEnemySpawnRandom:rm.EnemySpawnRandom;
  float f=n*Factor(Day);
  // Fractional rounding matters for the many batches with only one enemy.
  int result=(int)f;
  if(rng!=null&&rng.NextDouble()<f-result)result++;
  return Mathf.Clamp(result,floor,20);
 }
 static int Day=>Math.Max(0,StartOfRound.Instance.gameStats.daysSpent);
 public static float Factor(int day)=>Mathf.Clamp(.65f+.065f*day,.65f,1.3f);
 public static int Chance(int day)=>Math.Min(45,10+day*4);
 static void Power(RoundManager __instance){
  if(!__instance.IsServer)return;
  float f=Factor(Day);
  float Limit(float n)=>n<=0?n:Mathf.Max(1,Mathf.Round(n*f));
  __instance.currentMaxInsidePower=Limit(__instance.currentMaxInsidePower);
  __instance.currentMaxOutsidePower=Limit(__instance.currentMaxOutsidePower);
  log.LogInfo($"LXDAY day={Day+1} power={f} event={Chance(Day)}%");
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
   if(cm!=null&&active=="None"&&(string)level.GetValue(cm)=="None"&&possible.Count>0&&rng.Next(100)<Chance(Day)){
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
  public bool frozen,stopped,started,back;
  public Vector3 previous;
  public float heading,rate,reverseUntil,deadline,speed,limited=-1;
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
 static void KeepHeading(MaskedPlayerEnemy __instance){
  if(!moves.TryGetValue(__instance,out var m)||!m.started||!__instance.IsOwner||__instance.inSpecialAnimation||__instance.isEnemyDead)return;
  var t=__instance.transform;
  if(!m.frozen&&__instance.agent&&__instance.agent.enabled&&__instance.agent.isOnNavMesh&&
    (__instance.agent.isStopped||!__instance.agent.hasPath))
    m.heading=Mathf.MoveTowardsAngle(m.heading,t.eulerAngles.y,140f*Time.deltaTime);
  t.rotation=Quaternion.Euler(0,m.heading,0);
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
  if(dir.sqrMagnitude>.01f&&(!a.isStopped||hold)){
   float target=Quaternion.LookRotation(dir).eulerAngles.y;
   float delta=Mathf.Abs(Mathf.DeltaAngle(m.heading,target));
   if(!hold&&delta>135&&now>m.deadline){
    m.reverseUntil=now+.62f;m.deadline=now+2.8f;
   }
   m.back=!hold&&now<m.reverseUntil&&delta>105;
   if(m.back)target+=180;
   m.heading=Mathf.SmoothDampAngle(m.heading,target,ref m.rate,.17f,225f);
   if(!hold&&a.speed>0){
    m.speed=a.speed;
    float limit=m.back?1.65f:Mathf.Lerp(.3f,6.2f,Mathf.InverseLerp(110,18,delta));
    a.speed=m.limited=Math.Min(a.speed,limit);
   }
  }else{
   m.rate=0;
   m.heading=Mathf.MoveTowardsAngle(m.heading,t.eulerAngles.y,140*Time.deltaTime);
  }
  t.rotation=Quaternion.Euler(0,m.heading,0);
 }
 const string FuelNs="Y4NGZCompany.ShipSystems.Fuel.";
 static Component visual;
 static float check,missing;
 static bool failed; static StartOfRound ship;
 static void Fuel(object __instance){
  var net=NetworkManager.Singleton;var s=StartOfRound.Instance;
  if(ship!=s){ship=s;failed=false;missing=check=0;visual=null;}
  if(!s||!net||net.IsServer||!net.IsConnectedClient||!s.elevatorTransform||failed)return;
  if(Time.unscaledTime<check)return;
  check=Time.unscaledTime+1;
  try{
   var t=__instance.GetType();var field=AccessTools.Field(t,"_fuelChute");var ____fuelChute=(Component)field.GetValue(__instance);
   object Read(string name)=>AccessTools.Property(t,name).GetValue(__instance);
   if(!(bool)Read("FuelSystemEnabled"))return;
   if(____fuelChute&&____fuelChute!=visual){if(visual){visual.gameObject.SetActive(false);Object.Destroy(visual.gameObject);visual=null;}missing=0;return;}
   if(!visual){
    if(missing==0){missing=Time.unscaledTime;return;}
    if(Time.unscaledTime-missing<5)return;
    var factory=AccessTools.TypeByName(FuelNs+"FuelChuteControllerFactory");
    var go=(GameObject)AccessTools.Method(factory,"Create").Invoke(null,null);
    go.transform.SetParent(s.elevatorTransform,false);
    go.transform.localPosition=new Vector3(-2.65f,.02f,-4.1f);
    go.transform.localRotation=Quaternion.Euler(0,180,0);
    visual=go.GetComponent(AccessTools.TypeByName(FuelNs+"FuelChuteController"));
    AccessTools.Method(visual.GetType(),"Configure").Invoke(visual,new object[]{__instance,Read("FuelChuteOpen"),(float)Read("Fuel")/Mathf.Max(1,(float)Read("FuelCapacity"))});
    field.SetValue(__instance,visual);
    log.LogInfo("LXFUEL client visual");
   }else{
    var reg=AccessTools.TypeByName(FuelNs+"FuelChuteFurnitureRegistry");
    object[] args={null,null};
    if((bool)AccessTools.Method(reg,"TryFindSpawnedReplica").Invoke(null,args)){
     visual.gameObject.SetActive(false);Object.Destroy(visual.gameObject);
     visual=null;field.SetValue(__instance,null);missing=0;
     AccessTools.Method(t,"AdoptReplicatedFuelChute").Invoke(__instance,null);
    }
   }
  }catch(Exception ex){failed=true;log.LogWarning("LXFUEL "+ex);}
 }
}







