using System;
using System.Collections;
using System.Collections.Generic;
using System.Reflection;
using System.Reflection.Emit;
using BepInEx.Logging;
using GameNetcodeStuff;
using HarmonyLib;
using Unity.Netcode;
using UnityEngine;
using UnityEngine.AI;

namespace CelestiX.MaskedRules {
 // The mod is loaded for standard saves too. Only the original sandbox
 // bonuses are controlled by Plugin.Active; these rules apply to both modes.
 internal static class MaskRules {
  sealed class Victim {
   internal readonly DeathGate gate;
   internal readonly ulong user;
   internal bool missing,seen,inside,anchored;
   internal float retry,probe,expectBodyUntil;
   internal Vector3 position,anchor;
   internal GrabbableObject item;
   internal Victim(PlayerControllerB player,object life){
    gate=new DeathGate(random.Next(500),Time.time,random.Next(120,181));
    user=player.actualClientId;
    position=life!=null?(Vector3)last.GetValue(life):player.transform.position;
    inside=life!=null?(bool)indoors.GetValue(life):player.isInsideFactory;
    anchored=life!=null&&(bool)hasGround.GetValue(life);
    anchor=anchored?(Vector3)ground.GetValue(life):position;
    item=life!=null?held.GetValue(life) as GrabbableObject:null;
   }
  }
  static ManualLogSource log;
  static readonly System.Random random=new System.Random();
  static LandingGate gate=new LandingGate();
  static Dictionary<EnemyType,bool> kinds=new Dictionary<EnemyType,bool>();
  static readonly Dictionary<PlayerControllerB,Victim> victims=new Dictionary<PlayerControllerB,Victim>();
  static readonly List<PlayerControllerB> removed=new List<PlayerControllerB>();
  static FieldInfo current,lives,indoors,last,ground,hasGround,held;
  static MethodInfo spawn;
  static Func<GrabbableObject,bool> multi;
  internal static void Reset(){
   victims.Clear();removed.Clear();kinds.Clear();gate=new LandingGate();
  }
  static bool Landed(StartOfRound r){
   return r&&r.IsServer&&r.shipHasLanded&&!r.shipIsLeaving&&!r.inShipPhase&&
    RoundManager.Instance&&RoundManager.Instance.currentLevel&&RoundManager.Instance.currentLevel.planetHasTime;
  }
  internal static void Prune(StartOfRound r){
   if(victims.Count==0)return;
   if(!Landed(r)){victims.Clear();return;}
   foreach(var kv in victims){
    var p=kv.Key;
    if(!p||!p.isPlayerDead||p.disconnectedMidGame||p.actualClientId!=kv.Value.user)removed.Add(p);
   }
   foreach(var p in removed)victims.Remove(p);
   removed.Clear();
  }
  internal static void Install(Harmony harmony,ManualLogSource logger){
   log=logger;
   try{
    if(typeof(RoundManager).Module.ModuleVersionId.ToString()!="aca1e98d-6f84-4d3f-85cd-22b6f7be2f9b")
     throw new NotSupportedException("game version");
    HarmonyMethod H(string method)=>new HarmonyMethod(typeof(MaskRules),method);
    MethodInfo Game(string name)=>AccessTools.DeclaredMethod(typeof(RoundManager),name);
    harmony.Patch(Game("LoadNewLevel"),prefix:H(nameof(Reset)));
    harmony.Patch(Game("InsideEnemyCannotBeSpawned"),postfix:H(nameof(Inside)));
    harmony.Patch(Game("AssignRandomEnemyToVent"),postfix:H(nameof(Assigned)));
    foreach(string name in new[]{"SpawnRandomDaytimeEnemy","SpawnRandomOutsideEnemy","SpawnRandomWeedEnemy"})
     harmony.Patch(Game(name),transpiler:H(nameof(FilterOutdoor)));
    var crew=AccessTools.TypeByName("LethalIntelligence.Patches.CrewEvents");
    if(crew==null||crew.Module.ModuleVersionId.ToString()!="5eb61d0f-dd8a-407b-b478-f448c0fed72f")
     throw new NotSupportedException("CrewEvents version");
    var life=AccessTools.Inner(crew,"Life");
    FieldInfo F(Type t,string name)=>AccessTools.Field(t,name)??throw new MissingFieldException(name);
    current=F(crew,"Current");lives=F(crew,"lives");
    last=F(life,"Position");indoors=F(life,"Inside");hasGround=F(life,"HasGround");
    ground=F(life,"Ground");held=F(life,"Item");
    spawn=AccessTools.DeclaredMethod(crew,"Spawn")??throw new MissingMethodException("Spawn");
    multi=(Func<GrabbableObject,bool>)Delegate.CreateDelegate(typeof(Func<GrabbableObject,bool>),
     AccessTools.DeclaredMethod(crew.Assembly.GetType("LethalIntelligence.Patches.MaskedAIRevamp"),"MultiCarrier"));
    harmony.Patch(AccessTools.DeclaredMethod(crew,"TrySwap"),prefix:H(nameof(NoSwap)));
    harmony.Patch(AccessTools.DeclaredMethod(crew,"CheckDeath"),prefix:H(nameof(DeathTick)));
    harmony.Patch(AccessTools.DeclaredMethod(typeof(PlayerControllerB),"KillPlayerClientRpc"),postfix:H(nameof(Killed)));
    harmony.Patch(AccessTools.DeclaredMethod(typeof(DeadBodyInfo),"OnDestroy"),prefix:H(nameof(Deleted)));
    harmony.Patch(AccessTools.DeclaredMethod(typeof(MaskedPlayerEnemy),"CreateMimicClientRpc"),postfix:H(nameof(Link)));
    log.LogInfo("LXMASK rules active: landing 1/100 max 1, recoverable 1/500, lost guaranteed");
   }catch(Exception e){log.LogError("LXMASK hooks failed: "+e);}
  }
  static bool NoSwap()=>false;

  static bool IsMask(EnemyType t){
   if(!t||!t.enemyPrefab)return false;
   if(!kinds.TryGetValue(t,out var value))kinds[t]=value=t.enemyPrefab.GetComponent<MaskedPlayerEnemy>()!=null;
   return value;
  }
  static void Inside(RoundManager __instance,int __0,ref bool __result){
   if(__result||!__instance.IsServer)return;
   var list=__instance.currentLevel.Enemies;
   if(__0<0||__0>=list.Count||!IsMask(list[__0].enemyType))return;
   if(!gate.Rolled){
    gate.Roll(random.Next(100));
    log.LogInfo("LXMASK natural eligible="+gate.Open);
   }
   if(!gate.Open)__result=true;
  }
  static void Assigned(RoundManager __instance,EnemyVent __0,bool __result){
   if(!__result||!__instance.IsServer||!__0||!IsMask(__0.enemyType))return;
   gate.Consume();log.LogInfo("LXMASK natural reserved");
  }
  // Suppress outdoor table entries only. Never change shared EnemyType data,
  // force-spawn paths or the host/client enemy indices.
  static bool OutdoorDisabled(EnemyType type)=>type.spawningDisabled||IsMask(type);
  static IEnumerable<CodeInstruction> FilterOutdoor(IEnumerable<CodeInstruction> instructions){
   var field=AccessTools.Field(typeof(EnemyType),"spawningDisabled");
   var call=AccessTools.Method(typeof(MaskRules),nameof(OutdoorDisabled));
   foreach(var op in instructions){
    if(op.opcode==OpCodes.Ldfld && Equals(op.operand,field)){op.opcode=OpCodes.Call;op.operand=call;}
    yield return op;
   }
  }
  static object Life(object crew,PlayerControllerB player){
   var table=lives.GetValue(crew) as IDictionary;
   return table!=null?table[player]:null;
  }
  static bool Exempt(PlayerControllerB p)=>!p||!p.isPlayerDead||p.disconnectedMidGame||
    p.causeOfDeath==CauseOfDeath.Abandoned||p.redirectToEnemy||p.inAnimationWithEnemy is MaskedPlayerEnemy;
  // Host processes the death RPC after the game has set the death flags and
  // created any requested body. A client reading the same RPC cannot spawn.
  static void Killed(int __0,bool __1,int __3,int __4){
   try{
    var r=StartOfRound.Instance;
    if(!Landed(r)||__0<0||__0>=r.allPlayerScripts.Length)return;
    var p=r.allPlayerScripts[__0];
    if(!p||!p.isPlayerDead||p.disconnectedMidGame||p.playerClientId!=(ulong)__0)return;
    var crew=current.GetValue(null) as MonoBehaviour;
    if(!crew)return;
    var life=Life(crew,p);
    if(!victims.TryGetValue(p,out var v)||v.user!=p.actualClientId)victims[p]=v=new Victim(p,life);
    if(DeathGate.Infection(__1,__3,__4,p.inAnimationWithEnemy is MaskedPlayerEnemy)||Exempt(p)){
     v.gate.Done=true;return;
    }
    if(!__1)v.missing=true;
    else if(!p.deadBody&&!v.seen&&v.expectBodyUntil==0)v.expectBodyUntil=Time.time+.4f;
    Evaluate(crew,p,v);
   }catch(Exception e){log.LogError("LXMASK death "+e);}
  }
  static void Deleted(DeadBodyInfo __instance){
   try{
    if(!Landed(StartOfRound.Instance))return;
    var p=__instance.playerScript;
    if(Exempt(p)||!victims.TryGetValue(p,out var v)||v.gate.Done||v.gate.Locked||v.user!=p.actualClientId)return;
    if(p.deadBody && p.deadBody!=__instance)return;
    if(Protected(__instance)){v.gate.Done=true;return;}
    v.missing=true;
    var crew=current.GetValue(null) as MonoBehaviour;
    if(crew)Evaluate(crew,p,v);
   }catch(Exception e){log.LogError("LXMASK body removed "+e);}
  }
  static bool DeathTick(object __instance,PlayerControllerB __0,object __1){
   try{
    if(!Landed(StartOfRound.Instance)||!__0)return false;
    if(!victims.TryGetValue(__0,out var v)||v.user!=__0.actualClientId){
     victims[__0]=v=new Victim(__0,__1);
     // The normal kill RPC supplies the explicit spawnBody flag. For a death
     // recorded only by the observer, do not infer disappearance from one
     // empty frame or a missing body on a late join.
    }
    Evaluate(__instance,__0,v);
   }catch(Exception e){
    if(__0&&victims.TryGetValue(__0,out var v))v.gate.Done=true;
    log.LogError("LXMASK check "+e);
   }
   return false;
  }
  static bool Protected(DeadBodyInfo b)=>b&&(b.isInShip||b.parentedToShip||
   (b.grabBodyObject&&(b.grabBodyObject.isHeld||b.grabBodyObject.isInShipRoom||b.grabBodyObject.hasBeenHeld)));
  static Vector3 Point(DeadBodyInfo body)=>body.bodyParts!=null&&body.bodyParts.Length>0&&body.bodyParts[0]?
   body.bodyParts[0].position:body.transform.position;
  static bool Pit(Victim v,DeadBodyInfo body){
   if(body.timesOutOfBounds>2)return true; // game stopped trying to return it
   var pos=Point(body);
   float fall=v.anchor.y-pos.y;
   if(fall<8f||Time.time<v.probe)return false;
   v.probe=Time.time+.5f;
   return DeathGate.Abyss(body.timesOutOfBounds,fall,
    Physics.Raycast(pos+Vector3.up,Vector3.down,5f,StartOfRound.Instance.collidersAndRoomMaskAndDefault,QueryTriggerInteraction.Ignore),
    NavMesh.SamplePosition(pos,out _,3f,NavMesh.AllAreas));
  }
  static bool Position(Victim v,DeadBodyInfo body,bool lost,out Vector3 pos){
   if(!lost && body){
    if(NavMesh.SamplePosition(Point(body),out var at,2.5f,NavMesh.AllAreas)){pos=at.position;return true;}
    pos=default;return false;
   }
   if(NavMesh.SamplePosition(v.anchor,out var hit,6f,NavMesh.AllAreas)||
      NavMesh.SamplePosition(v.position,out hit,10f,NavMesh.AllAreas)){
    pos=hit.position;return true;
   }
   var rm=RoundManager.Instance;
   var nodes=v.inside?rm.insideAINodes:rm.outsideAINodes;
   pos=default;float best=float.MaxValue;
   if(nodes!=null)foreach(var node in nodes){
    if(!node)continue;
    var point=node.transform.position;
    float dist=(point-v.anchor).sqrMagnitude;
    if(dist>=best||!NavMesh.SamplePosition(point,out hit,4f,NavMesh.AllAreas))continue;
    pos=hit.position;best=dist;
   }
   return best<float.MaxValue;
  }
  static void Evaluate(object crew,PlayerControllerB p,Victim v){
   if(v.gate.Done||v.gate.Locked||Time.time<v.retry)return;
   var body=p.deadBody;
   if(Exempt(p)||Protected(body)){v.gate.Done=true;return;}
   if(!body && v.expectBodyUntil>0 && Time.time>=v.expectBodyUntil)v.missing=true;
   if(body)v.seen=true;
   bool busy=body&&(body.attachedTo||body.secondaryAttachedTo);
   if(!busy && body && (body.deactivated||Pit(v,body)))v.missing=true;
   if(!body&&v.seen)v.missing=true;
   var action=v.gate.Check(Time.time,false,false,busy||(!v.missing&&p.inAnimationWithEnemy),v.missing,body);
   if(action==MaskAction.None)return;
   bool lost=action==MaskAction.Lost;
   if(!Position(v,body,lost,out var point)){v.retry=Time.time+.4f;return;}
   v.gate.Locked=true;
   try{
    var item=v.item;
    bool keep=item&&item.IsSpawned&&!item.playerHeldBy&&!item.isHeld&&!item.isInShipRoom&&!item.isPocketed&&
     item.grabbable&&(item.transform.position-v.position).sqrMagnitude<=64f&&!multi(item);
    var mimic=spawn.Invoke(crew,new object[]{p,point,point,keep?item:null}) as MaskedPlayerEnemy;
    if(!mimic){v.retry=Time.time+1;return;}
    v.gate.Done=true;
    Attach(mimic,p,v.inside);
    if(body&&!body.deactivated)body.DeactivateBody(false);
    mimic.CreateMimicClientRpc(mimic.NetworkObject,v.inside,(int)p.playerClientId);
    log.LogInfo("LXMASK "+action+" slot="+p.playerClientId+" id="+mimic.NetworkObjectId);
   }catch{v.gate.Done=true;throw;}
   finally{v.gate.Locked=false;}
  }
  static void Attach(MaskedPlayerEnemy mimic,PlayerControllerB p,bool inside){
   p.redirectToEnemy=mimic;
   mimic.mimickingPlayer=p;
   mimic.SetSuit(p.currentSuitID);
   mimic.SetEnemyOutside(!inside);
  }
  // Vanilla's client coroutine returns before linking the camera if no corpse
  // exists. Our own RPC is sent by the new mimic, never by its attacker.
  static void Link(MaskedPlayerEnemy __instance,NetworkObjectReference __0,bool __1,int __2){
   if(__instance.IsServer||__0.NetworkObjectId!=__instance.NetworkObjectId)return;
   var r=StartOfRound.Instance;
   if(!r||__2<0||__2>=r.allPlayerScripts.Length)return;
   var p=r.allPlayerScripts[__2];
   if(p&&p.isPlayerDead&&!p.deadBody)Attach(__instance,p,__1);
  }
 }
}

