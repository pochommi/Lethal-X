using System;
using System.Collections.Generic;
using System.Reflection;
using System.Reflection.Emit;
using GameNetcodeStuff;
using HarmonyLib;
using UnityEngine;
using Unity.Netcode;
using TMPro;
public sealed partial class Gameplay {
 static void AfterLoad58(){
  Bind(AccessTools.TypeByName("Dawn.Internal.DawnNetworkSceneManager"),"HashFromScene",nameof(Scene58));
  try{
   var setup=AccessTools.Method(AccessTools.TypeByName("DiversityRemastered.DiversityManager"),"SetupGame");
   h.Patch(setup,transpiler:new HarmonyMethod(typeof(Gameplay),nameof(Weight58)));
  }catch(Exception e){log.LogWarning("LX58 weight "+e);}

 }
 static void Scene58(ref string __2,Dictionary<string,string> ____nameToPath,Dictionary<string,uint> ____pathToHash){
  if(__2==null||!__2.EndsWith(".unity",StringComparison.OrdinalIgnoreCase)||____nameToPath==null||____pathToHash==null||____pathToHash.ContainsKey(__2))return;
  var name=System.IO.Path.GetFileNameWithoutExtension(__2);
  if(____nameToPath.TryGetValue(name,out var path)&&____pathToHash.ContainsKey(path))__2=name;
 }
 static void Install58(){
  Bind(typeof(GrabbableObject),"Start",nameof(Writer58));
  Bind(typeof(PlayerControllerB),"NearOtherPlayers",nameof(Near58));
  Bind(AccessTools.TypeByName("Unity.Netcode.NetworkConnectionManager"),"HandleConnectionApproval",nameof(Approval58));
  Bind(typeof(HUDManager),"UpdateBoxesSpectateUI",null,nameof(Boxes58));
  Bind(typeof(HUDManager),"RemoveSpectateUI",null,nameof(ResetBoxes58));
  Bind(typeof(HUDManager),"ReadDialogue",nameof(Dialog58));
  Bind(typeof(StartOfRound),"SetShipReadyToLand",null,nameof(Orbit58));
  Bind(typeof(StartOfRound),"ReviveDeadPlayers",null,nameof(Orbit58));
  Bind(AccessTools.TypeByName("DiversityRemastered.Monsters.WatcherAI"),"GrabPlayer",nameof(Grab58));
  var manager=AccessTools.TypeByName("InsanityRemastered.General.HallucinationManager");
  foreach(var name in new[]{"HallucinateStatusEffect","HallucinateTipMessage","PanicAttackSymptom"})
   Bind(manager,name,nameof(In58),null,nameof(Out58));
  Bind(AccessTools.TypeByName("InsanityRemastered.Patches.HUDPatcher"),"_Update",nameof(In58),null,nameof(Out58));
  Bind(typeof(HUDManager),"DisplayTip",nameof(Notice58));
  Bind(typeof(HUDManager),"DisplayStatusEffect",nameof(Notice58));
  log.LogInfo("LX58 round fixes installed");
 }
 static void Writer58(GrabbableObject __instance){
  var item=__instance.itemProperties;
  if(!item||!__instance.name.StartsWith("TypewriterPrefab",StringComparison.Ordinal))return;
  item.twoHanded=false;item.twoHandedAnimation=false;item.itemIsTrigger=false;
  item.grabAnim="";item.pocketAnim="";item.useAnim="";item.holdButtonUse=false;
  item.grabAnimationTime=0.4f;
  log.LogInfo("LX58 typewriter standard carry");
 }
 static bool Near58(PlayerControllerB __instance,float __0,ref bool __result){
  var r=StartOfRound.Instance;
  __result=false;
  if(!r||!__instance||r.allPlayerScripts==null)return false;
  var pos=__instance.transform.position;
  foreach(var p in r.allPlayerScripts)
   if(p&&p!=__instance&&p.isPlayerControlled&&(pos-p.transform.position).sqrMagnitude<__0*__0){__result=true;break;}
  return false;
 }
 static bool Approval58(ulong __0,Dictionary<ulong,NetworkClient> ___ConnectedClients){
  if(___ConnectedClients==null||!___ConnectedClients.ContainsKey(__0))return true;
  log.LogWarning("LX58 ignored repeated approval for connected client "+__0);
  return false;
 }
 static IEnumerable<CodeInstruction> Weight58(IEnumerable<CodeInstruction> code){
  bool next=false;int count=0;
  foreach(var op in code){
   yield return op;
   if(next&&op.operand is MethodInfo m&&m.Name=="get_Value"&&m.ReturnType==typeof(int)){
    yield return new CodeInstruction(OpCodes.Call,AccessTools.Method(typeof(Gameplay),nameof(Rarity58)));count++;
   }
   next=op.operand is FieldInfo f&&f.Name=="watcherWeight";
  }
  log.LogInfo("LX58 watcher weight sites="+count);
 }
 static int Rarity58(int weight)=>weight<=0?weight:Math.Max(1,weight/3);
 static readonly Dictionary<(int,ulong),float> warnings58=new Dictionary<(int,ulong),float>();
 static int Phase58(float elapsed)=>elapsed<2.5f?0:elapsed<45f?2:1;
 // GrabPlayer runs from the same client RPC on every peer. Only the victim applies damage.
 static bool Grab58(Component __instance,PlayerControllerB __0,bool ___grabbingPlayer){
  if(!__0||__0.isPlayerDead||___grabbingPlayer)return false;
  var key=(__instance.GetInstanceID(),__0.actualClientId);
  var now=Time.time;
  int phase=warnings58.TryGetValue(key,out float last)?Phase58(now-last):1;
  if(phase==2)return true;
  if(phase==1){
   warnings58[key]=now;
   if(__0.IsOwner&&__0.health>1)__0.DamagePlayer(Math.Min(20,__0.health-1),true,true,CauseOfDeath.Bludgeoning);
  }
  return false;
 }
 static int depth58;
 static float next58;
 static void In58()=>depth58++;
 static void Out58()=>depth58--;
 static bool Notice58(){
  if(depth58<=0)return true;
  if(Time.unscaledTime<next58)return false;
  next58=Time.unscaledTime+180;
  return true;
 }
 static void Boxes58(Dictionary<Animator,PlayerControllerB> ___spectatingPlayerBoxes){
  if(___spectatingPlayerBoxes==null)return;
  foreach(var kv in ___spectatingPlayerBoxes){
   if(!kv.Key)continue;
   var p=kv.Value;
   var go=kv.Key.gameObject;
   bool show=p&&p.isPlayerDead;
   if(go.activeSelf!=show)go.SetActive(show);
   if(!show)continue;
   var label=go.GetComponentInChildren<TextMeshProUGUI>(true);
   if(label&&label.text!=p.playerUsername)label.text=p.playerUsername;
  }
 }
 static void ResetBoxes58(Dictionary<Animator,PlayerControllerB> ___spectatingPlayerBoxes){
  if(___spectatingPlayerBoxes==null)return;
  foreach(var box in ___spectatingPlayerBoxes.Keys)if(box)UnityEngine.Object.Destroy(box.gameObject);
  ___spectatingPlayerBoxes.Clear();
 }
 static bool leaving58;
 static void Dialog58(DialogueSegment[] __0){
  var t=TimeOfDay.Instance;var r=StartOfRound.Instance;
  leaving58=__0!=null&&((t&&(__0==t.shipLeavingSoonDialogue||__0==t.shipLeavingEarlyDialogue))||(r&&__0==r.shipLeavingOnMidnightDialogue));
 }
 static readonly AccessTools.FieldRef<HUDManager,Coroutine> reading58=AccessTools.FieldRefAccess<HUDManager,Coroutine>("readDialogueCoroutine");
 static void Orbit58(){
  warnings58.Clear();next58=0;
  var hud=HUDManager.Instance;
  if(!hud)return;
  if(hud.shipLeavingEarlyIcon)hud.shipLeavingEarlyIcon.enabled=false;
  if(!leaving58)return;
  leaving58=false;
  var co=reading58(hud);
  if(co!=null){hud.StopCoroutine(co);reading58(hud)=null;}
  if(hud.dialogueBoxSFX)hud.dialogueBoxSFX.Stop();
  if(hud.dialogueBoxAnimator)hud.dialogueBoxAnimator.SetBool("Open",false);
 }
}


