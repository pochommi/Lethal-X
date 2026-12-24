using System;
using System.IO;
using System.Collections.Generic;
using BepInEx;
using UnityEngine;
using HarmonyLib;
using Dawn;
using System.Reflection.Emit;
[BepInPlugin("celestix.progression","CelestiX Progression","1.3.1")]
[BepInDependency("com.github.teamxiaolan.dawnlib")]
public sealed class Progression:BaseUnityPlugin {

 static int Quota=>Curve67.Quota;
 static float Factor=>Curve67.CR(Quota);
 static float Rate(SelectableLevel level)=>Curve67.Rate(Quota,level.riskLevel);
 static bool CR(NamespacedKey k)=>k!=null&&(k.Namespace=="code_rebirth"||string.Equals(k.Namespace,"CodeRebirth",StringComparison.OrdinalIgnoreCase));
 
 static bool Allow(string key)=>Curve67.Roll(StartOfRound.Instance.randomMapSeed,key)<Factor;
 static readonly System.Runtime.CompilerServices.ConditionalWeakTable<object,Action> undo=new System.Runtime.CompilerServices.ConditionalWeakTable<object,Action>();
 static void RestoreRows<T>(IEnumerable<T> rows) where T:class{
  if(rows==null)return;
  foreach(var row in rows)if(row!=null&&undo.TryGetValue(row,out var revert)){revert();undo.Remove(row);}
 }
 static void ResetEnemies(SelectableLevel __0){if(!__0)return;RestoreRows(__0.Enemies);RestoreRows(__0.OutsideEnemies);RestoreRows(__0.DaytimeEnemies);}
 static void ResetItems(SelectableLevel __0){if(__0)RestoreRows(__0.spawnableScrap);}
 static void Weather(Dictionary<SelectableLevel,LevelWeatherType> __result){
  if(__result==null||Quota>=15)return;
  foreach(var l in new List<SelectableLevel>(__result.Keys)){
   if(!l||__result[l]==LevelWeatherType.None)continue;
   var name=WeatherRegistry.WeatherManager.GetWeather(__result[l])?.Name?.Replace(" ","");
   if((name=="MeteorShower"||name=="NightShift"||name=="Tornado")&& Curve67.Roll(StartOfRound.Instance.randomMapSeed,l.PlanetName+name)>=(name=="Tornado"?Factor:Rate(l)))__result[l]=LevelWeatherType.None;
  }
 }
 void Start(){
  var h=new Harmony("celestix.progression");
  void Patch(string t,string m,string hook,bool pre=false){
   var method=AccessTools.DeclaredMethod(AccessTools.TypeByName(t),m);
   var hm=new HarmonyMethod(typeof(Progression),hook);
   h.Patch(method,pre?hm:null,pre?null:hm);
  }
  Patch("Dawn.EnemyRegistrationHandler","UpdateEnemyWeightsOnLevel",nameof(Enemies));
  Patch("Dawn.ItemRegistrationHandler","UpdateItemWeightsOnLevel",nameof(Scrap));
  Patch("Dawn.MapObjectRegistrationHandler","HandleSpawningOutsideObjects",nameof(Outdoor),true);
  Patch("CodeRebirth.src.Patches.RoundManagerPatch","SpawnOutsideMapObjects",nameof(Flora),true);
  Patch("RoundManager","RefreshEnemiesList",nameof(Power));
  h.Patch(AccessTools.Method(typeof(RoundManager),"SpawnDaytimeEnemiesOutside"),prefix:H(nameof(BeforeDay)),finalizer:H(nameof(AfterDay)));
  Patch("Dawn.EnemyRegistrationHandler","UpdateEnemyWeightsOnLevel",nameof(ResetEnemies),true);
  Patch("Dawn.ItemRegistrationHandler","UpdateItemWeightsOnLevel",nameof(ResetItems),true);
  Patch("WeatherRegistry.Algorithms.WeatherRegistryWeatherSelection","SelectWeathers",nameof(Weather));
  HarmonyMethod H(string n)=>new HarmonyMethod(typeof(Progression),n);
  h.Patch(AccessTools.Method(typeof(RoundManager),"AssignRandomEnemyToVent"),prefix:H(nameof(BeforeVent)),finalizer:H(nameof(AfterVent)));
  h.Patch(AccessTools.Method(typeof(RoundManager),"SpawnMapObjects"),prefix:H(nameof(BeforeTraps)),finalizer:H(nameof(AfterTraps)),transpiler:H(nameof(FinalCounts)));
  Patch("RoundManager","InsideEnemyCannotBeSpawned",nameof(Deny));
  var insanity=AccessTools.TypeByName("InsanityRemastered.General.InsanityGameManager");
  if(insanity!=null)h.Patch(AccessTools.Method(insanity,"NearLightSource"),prefix:H(nameof(Near)));
  Patch("CodeRebirth.src.MiscScripts.EnemyLevelSpawner","Start",nameof(Spawner));
  Patch("CodeRebirth.src.Content.Weathers.TornadoWeather","SpawnTornado",nameof(Tornado),true);
  Patch("CodeRebirth.src.Content.Maps.OxydeCrane","SpawnOutsideHazards",nameof(Crane),true);
  Logger.LogInfo("LX67 ecology enabled");
 }
 static void Power(RoundManager __instance){
  if(!__instance.IsServer||!__instance.currentLevel)return;
  float k=Rate(__instance.currentLevel);
  __instance.currentMaxInsidePower*=k;
  __instance.currentMaxOutsidePower*=k;
  Debug.Log($"LX67 {__instance.currentLevel.PlanetName} risk={__instance.currentLevel.riskLevel} quota={Quota} budget={k} CR={Factor}");
 }
 static void Enemies(SelectableLevel __0){
  if(!__0)return;
  void Filter(List<SpawnableEnemyWithRarity> list){
   if(list==null)return;
   foreach(var row in list){
    var t=row?.enemyType;if(!t||row.rarity<=0)continue;

    if(Quota<15&&CR(t.GetDawnInfo()?.Key)){int before=row.rarity,after=Mathf.RoundToInt(before*Factor);row.rarity=after;undo.Remove(row);undo.Add(row,()=>{if(row.rarity==after)row.rarity=before;});}
   }
  }
  Filter(__0.Enemies);Filter(__0.OutsideEnemies);Filter(__0.DaytimeEnemies);
 }
 static void Scrap(SelectableLevel __0){
  if(!__0||Quota>=15||__0.spawnableScrap==null)return;
  foreach(var row in __0.spawnableScrap)if(row?.spawnableItem&&row.rarity>0&&CR(row.spawnableItem.GetDawnInfo()?.Key)){int before=row.rarity,after=Mathf.RoundToInt(before*Factor);row.rarity=after;undo.Remove(row);undo.Add(row,()=>{if(row.rarity==after)row.rarity=before;});}
 }
 static void BeforeDay(RoundManager __instance,out (SelectableLevel,int) __state){
  var l=__instance.currentLevel;
  __state=(l,l?l.maxDaytimeEnemyPowerCount:0);
  if(l&&__instance.IsServer)l.maxDaytimeEnemyPowerCount=Mathf.RoundToInt(l.maxDaytimeEnemyPowerCount*Rate(l));
 }
 static void AfterDay((SelectableLevel,int) __state){
  if(__state.Item1)__state.Item1.maxDaytimeEnemyPowerCount=__state.Item2;
 }
 static bool Outdoor(DawnOutsideMapObjectInfo __0)=>!CR(__0?.ParentInfo?.Key)||Allow(__0.ParentInfo.Key.ToString());
 static void Spawner(MonoBehaviour __instance){
  if(!Allow("level:"+__instance.name))__instance.enabled=false;
 }
 static bool Tornado()=>Quota>=4;
 static bool Crane(ref System.Collections.IEnumerator __result){
  if(Allow("oxyde-crane"))return true;
  __result=Array.Empty<object>().GetEnumerator();
  return false;
 }
 static bool Flora()=>Allow("flora");
 static string Group(RoundManager r){
  var flow=r.dungeonGenerator?.Generator?.DungeonFlow;
  if(!flow && r.dungeonFlowTypes!=null && (uint)r.currentDungeonType<(uint)r.dungeonFlowTypes.Length)flow=r.dungeonFlowTypes[r.currentDungeonType]?.dungeonFlow;
  return flow?Ecology.Group(flow.name.Replace("(Clone)","").Trim()):"";
 }
 static int Weight(EnemyType e,string g){
  if(!e)return 1;
  int w=Ecology.Weight(g,e.enemyName);
  return w==1?Ecology.Weight(g,e.name):w;
 }
 static void Deny(RoundManager __instance,int __0,ref bool __result){
  if(__result)return;
  var type=__instance.currentLevel.Enemies[__0].enemyType;
  __result=(Quota<4&&type&&CR(type.GetDawnInfo()?.Key))||Weight(type,Group(__instance))==0;
 }
 static void BeforeVent(RoundManager __instance,out List<(SpawnableEnemyWithRarity,int)> __state){
  __state=null;
  var g=Group(__instance);
  if(g=="")return;
  foreach(var row in __instance.currentLevel.Enemies){
   if(row==null||row.rarity<=0)continue;
   int w=Weight(row.enemyType,g);
   if(w==1)continue;
   if(__state==null)__state=new List<(SpawnableEnemyWithRarity,int)>();
   __state.Add((row,row.rarity));row.rarity*=w;
  }
 }
 static void AfterVent(List<(SpawnableEnemyWithRarity,int)> __state){
  if(__state!=null)foreach(var x in __state)x.Item1.rarity=x.Item2;
 }
 static int usedMachines;
 // v80 checks the rolled count after the daily hazard bonus. Preserve the branch target.
 static IEnumerable<CodeInstruction> FinalCounts(IEnumerable<CodeInstruction> instructions){
  var code=new List<CodeInstruction>(instructions);
  int n=code.FindIndex(x=>x.LoadsField(AccessTools.Field(typeof(RoundManager),"increasedMapHazardSpawnRateIndex")));
  if(n<0||!code[n+1].IsLdloc()||!code[n+8].IsStloc()||!code[n+9].IsLdloc()||!code[n+10].LoadsConstant(0))
   throw new InvalidOperationException("Unexpected v80 hazard count");
  code.InsertRange(n+10,new[]{
   new CodeInstruction(OpCodes.Ldarg_0),new CodeInstruction(code[n+1].opcode,code[n+1].operand),
   CodeInstruction.Call(typeof(Progression),nameof(LimitCount)),
   new CodeInstruction(OpCodes.Dup),new CodeInstruction(code[n+8].opcode,code[n+8].operand)});
  return code;
 }
 static int LimitCount(int count,RoundManager manager,int index){
  if(count<=0)return count;
  var type=manager.currentLevel.indoorMapHazards[index].hazardType;
  var key=type.prefabToSpawn?type.prefabToSpawn.name:type.name;
  bool special=Ecology.Special(key)||Ecology.Special(type.name);
  if(!special&&!CR(type.GetDawnInfo()?.Key))return count;
  int result=Ecology.Count(count,Quota,special,Curve67.Roll(StartOfRound.Instance.randomMapSeed,key),usedMachines);
  if(special)usedMachines+=result;
  Debug.Log($"LX71 {key} quota={Quota} rolled={count} allowed={result}");
  return result;
 }
 static void BeforeTraps(RoundManager __instance,out List<(IndoorMapHazard,AnimationCurve)> __state){
  __state=null;
  usedMachines=0;
  var rows=__instance.currentLevel.indoorMapHazards;
  if(rows==null)return;
  int reduced=0;
  foreach(var row in rows){
   if(row==null||!row.hazardType||row.numberToSpawn==null)continue;
   var prefab=row.hazardType.prefabToSpawn;
   string key=prefab?prefab.name:row.hazardType.name;
   bool special=Ecology.Special(key)||Ecology.Special(row.hazardType.name);
   bool cr=special||CR(row.hazardType.GetDawnInfo()?.Key);
   if(cr)continue;
   float rate=Rate(__instance.currentLevel);

   if(rate>=1)continue;
   if(__state==null)__state=new List<(IndoorMapHazard,AnimationCurve)>();
   __state.Add((row,row.numberToSpawn));
   var keys=row.numberToSpawn.keys;
   float fraction=Curve67.Roll(StartOfRound.Instance.randomMapSeed,key);
   for(int i=0;i<keys.Length;i++){
    keys[i].value=keys[i].value*rate+fraction;
    if(!float.IsInfinity(keys[i].inTangent))keys[i].inTangent*=rate;
    if(!float.IsInfinity(keys[i].outTangent))keys[i].outTangent*=rate;
   }
   row.numberToSpawn=rate==0?AnimationCurve.Constant(0,1,0):new AnimationCurve(keys);
   reduced++;
  }
  Debug.Log($"LX67 group={Group(__instance)} reduced={reduced}");
 }
 static void AfterTraps(List<(IndoorMapHazard,AnimationCurve)> __state){
  if(__state!=null)foreach(var x in __state)x.Item1.numberToSpawn=x.Item2;
 }
 static float nextLight,radius;
 static bool lit;
 static int last;
 static bool Near(List<Light> ___bunkerLights,float __0,ref bool __result){
  var p=GameNetworkManager.Instance?.localPlayerController;
  if(!p||___bunkerLights==null){__result=false;return false;}
  int id=System.Runtime.CompilerServices.RuntimeHelpers.GetHashCode(___bunkerLights);
  if(last!=id||Time.unscaledTime>=nextLight||radius!=__0){
   last=id;radius=__0;nextLight=Time.unscaledTime+.2f;lit=false;
   var pos=p.transform.position;
   foreach(var l in ___bunkerLights)if(l&&l.isActiveAndEnabled&&l.intensity>0&&(l.transform.position-pos).sqrMagnitude<radius*radius){lit=true;break;}
  }
  __result=lit;return false;
 }
}


