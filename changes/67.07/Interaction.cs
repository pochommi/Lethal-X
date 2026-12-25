using System;
using GameNetcodeStuff;
using HarmonyLib;
using UnityEngine;
using U=UnityEngine.Object;

public sealed partial class Gameplay {
 static void InstallInteraction67(){
  Bind(typeof(EntranceTeleport),"FindExitPoint",null,nameof(Exit67));
  Bind(typeof(PlayerControllerB),"ClickHoldInteraction",nameof(CheckHands67));
 }
 static bool Matches67(EntranceTeleport src,EntranceTeleport dst){
  return dst&&dst.entrancePoint&&dst.gameObject.activeInHierarchy&&
   dst.entranceId==src.entranceId&&dst.isEntranceToBuilding!=src.isEntranceToBuilding;
 }
 sealed class ExitDelay67 { public float next; }
 static readonly System.Runtime.CompilerServices.ConditionalWeakTable<EntranceTeleport,ExitDelay67> exits67=new System.Runtime.CompilerServices.ConditionalWeakTable<EntranceTeleport,ExitDelay67>();
 static void Exit67(EntranceTeleport __instance,ref bool __result,ref bool ___exitPointDoesntExist){
  if(__result&&Matches67(__instance,__instance.exitScript)){
   ___exitPointDoesntExist=false;
   return;
  }
  var s=StartOfRound.Instance;
  if(!s||!s.shipHasLanded||s.inShipPhase)return;
  __result=false;
  __instance.exitScript=null;
  var now=Time.unscaledTime;
  var delay=exits67.GetOrCreateValue(__instance);if(now<delay.next)return;
  delay.next=now+2;
  // Bypass stale FindObjectsOfType caches. Never synthesize a destination or open a disabled door.
  foreach(var other in U.FindObjectsByType<EntranceTeleport>(FindObjectsInactive.Exclude,FindObjectsSortMode.InstanceID)){
   if(Matches67(__instance,other))__instance.exitScript=other;
  }
  if(__instance.exitScript){
   ___exitPointDoesntExist=false;
   __result=true;delay.next=0;
   log.LogInfo("LXUSE exit recovered id="+__instance.entranceId);
  }else log.LogWarning("LXUSE missing active exit id="+__instance.entranceId+" outside="+__instance.isEntranceToBuilding);
 }
 static PlayerControllerB hands67;
 static Coroutine attempt67;
 static float grab67,drop67;
 static void CheckHands67(PlayerControllerB __instance,ref bool ___throwingObject,
   GrabbableObject ___currentlyGrabbingObject,Coroutine ___grabObjectCoroutine,ref bool ___grabInvalidated){
  var p=__instance;
  if(!p.isGrabbingObjectAnimation&&!___throwingObject){hands67=null;return;}
  if(!p.IsOwner||!p.isPlayerControlled||p.isPlayerDead||p.inSpecialInteractAnimation||p.inAnimationWithEnemy||p.inTerminalMenu){
   hands67=null;return;
  }
  float now=Time.time;
  if(hands67!=p){hands67=p;grab67=drop67=0;}
  if(!___throwingObject)drop67=0;
  else if(drop67==0)drop67=now+6;
  else if(now>drop67){
   ___throwingObject=false;drop67=0;
   log.LogWarning("LXUSE released stalled throw");
  }
  if(!p.isGrabbingObjectAnimation){grab67=0;return;}
  if(grab67==0||attempt67!=___grabObjectCoroutine){
   attempt67=___grabObjectCoroutine;
   grab67=now+Mathf.Max(5,p.grabObjectAnimationTime+2);return;
  }
  if(now<grab67)return;
  var obj=___currentlyGrabbingObject;
  bool slotted=obj&&p.ItemSlots!=null&&Array.IndexOf(p.ItemSlots,obj)>=0;
  // Prefer vanilla invalidation, which restores weight and parenting for a rejected grab.
  if(obj&&!slotted&&obj!=p.currentlyHeldObjectServer&&!___grabInvalidated&&now<grab67+1){
   ___grabInvalidated=true;return;
  }
  if(attempt67!=null)p.StopCoroutine(attempt67);
  grab67=0;attempt67=null;
  p.isGrabbingObjectAnimation=false;p.queueDiscardObject=false;___grabInvalidated=false;
  var held=p.currentlyHeldObjectServer;
  if(!held){p.twoHanded=false;p.twoHandedAnimation=false;p.isHoldingObject=false;}
  if(p.playerBodyAnimator){
   p.playerBodyAnimator.SetBool("Grab",held!=null);
   p.playerBodyAnimator.SetBool("GrabValidated",slotted);
   p.playerBodyAnimator.SetBool("GrabInvalidated",!slotted);
  }
  log.LogWarning("LXUSE released orphan grab slotted="+slotted);
  ResetReserved67(p);
 }
 static void ResetReserved67(PlayerControllerB p){
  try{
   var t=AccessTools.TypeByName("ReservedItemSlotCore.Data.ReservedPlayerData");
   if(t==null)return;
   var data=AccessTools.Property(t,"localPlayerData")?.GetValue(null);
   if(data==null||AccessTools.Field(t,"playerController")?.GetValue(data)!=p as object)return;
   foreach(string field in new[]{"grabbingReservedItem","grabbingReservedItemData","grabbingReservedItemSlotData"})
    AccessTools.Field(t,field)?.SetValue(data,null);
   AccessTools.Field(t,"previousHotbarIndex")?.SetValue(data,-1);
  }catch(Exception e){log.LogWarning("LXUSE reserved "+e.Message);}
 }
}

