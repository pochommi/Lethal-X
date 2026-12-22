using System;
using System.IO;
using System.Collections.Generic;
using BepInEx;
using UnityEngine;
using HarmonyLib;
using Dawn;
[BepInPlugin("celestix.progression","CelestiX Progression","1.2.0")]
[BepInDependency("com.github.teamxiaolan.dawnlib")]
public sealed class Progression:BaseUnityPlugin {

 static readonly string[] moons={"Experimentation","Assurance","Vow","Offense","March","Adamance","Rend","Dine","Titan","Artifice","Embrion"};
 static string Moon(SelectableLevel l){
  if(!l||string.IsNullOrEmpty(l.PlanetName))return null;
  var n=l.PlanetName.Trim();int i=0;while(i<n.Length&&char.IsDigit(n[i]))i++;
  n=n.Substring(i).Trim();
  foreach(var moon in moons)if(string.Equals(moon,n,StringComparison.OrdinalIgnoreCase))return moon;
  return null;
 }
 static int Quota=>1+Math.Max(0,TimeOfDay.Instance?.timesFulfilledQuota??0);
 static float Factor=>Mathf.Clamp01((Quota-2)/7f);
 static bool CR(NamespacedKey k)=>k!=null&&(k.Namespace=="code_rebirth"||string.Equals(k.Namespace,"CodeRebirth",StringComparison.OrdinalIgnoreCase));
 static SelectableLevel Current=>RoundManager.Instance?.currentLevel;
 static bool Allow(string key){
  if(Moon(Current)==null||Quota>=9)return true;
  return Pass(key);
 } static bool Pass(string key){if(Quota<=2)return false;
  uint hash=unchecked((uint)StartOfRound.Instance.randomMapSeed);
  foreach(char c in key)hash=unchecked((hash^c)*16777619u);
  return hash%7<Quota-2;
 }
 static readonly System.Runtime.CompilerServices.ConditionalWeakTable<object,Action> undo=new System.Runtime.CompilerServices.ConditionalWeakTable<object,Action>();
 static void RestoreRows<T>(IEnumerable<T> rows) where T:class{
  if(rows==null)return;
  foreach(var row in rows)if(row!=null&&undo.TryGetValue(row,out var revert)){revert();undo.Remove(row);}
 }
 static void ResetEnemies(SelectableLevel __0){if(Moon(__0)==null)return;RestoreRows(__0.Enemies);RestoreRows(__0.OutsideEnemies);RestoreRows(__0.DaytimeEnemies);}
 static void ResetItems(SelectableLevel __0){if(Moon(__0)!=null)RestoreRows(__0.spawnableScrap);}
 static void ResetIndoor(SelectableLevel __0){if(Moon(__0)!=null)RestoreRows(__0.indoorMapHazards);}
 static void Weather(Dictionary<SelectableLevel,LevelWeatherType> __result){
  if(__result==null||Quota>=9)return;
  foreach(var l in new List<SelectableLevel>(__result.Keys)){
   if(Moon(l)==null||__result[l]==LevelWeatherType.None)continue;
   var name=WeatherRegistry.WeatherManager.GetWeather(__result[l])?.Name?.Replace(" ","");
   if((name=="MeteorShower"||name=="NightShift"||name=="Tornado")&& !Pass(l.PlanetName+name))__result[l]=LevelWeatherType.None;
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
  Patch("Dawn.MapObjectRegistrationHandler","UpdateIndoorMapHazardSpawnWeightsOnLevel",nameof(Indoor));
  Patch("Dawn.MapObjectRegistrationHandler","HandleSpawningOutsideObjects",nameof(Outdoor),true);
  Patch("CodeRebirth.src.Patches.RoundManagerPatch","SpawnOutsideMapObjects",nameof(Flora),true);
  Patch("RoundManager","RefreshEnemiesList",nameof(Power));
  Patch("Dawn.EnemyRegistrationHandler","UpdateEnemyWeightsOnLevel",nameof(ResetEnemies),true);
  Patch("Dawn.ItemRegistrationHandler","UpdateItemWeightsOnLevel",nameof(ResetItems),true);
  Patch("Dawn.MapObjectRegistrationHandler","UpdateIndoorMapHazardSpawnWeightsOnLevel",nameof(ResetIndoor),true);
  Patch("WeatherRegistry.Algorithms.WeatherRegistryWeatherSelection","SelectWeathers",nameof(Weather));
  HarmonyMethod H(string n)=>new HarmonyMethod(typeof(Progression),n);
  h.Patch(AccessTools.Method(typeof(RoundManager),"AssignRandomEnemyToVent"),prefix:H(nameof(BeforeVent)),finalizer:H(nameof(AfterVent)));
  h.Patch(AccessTools.Method(typeof(RoundManager),"SpawnMapObjects"),prefix:H(nameof(BeforeTraps)),finalizer:H(nameof(AfterTraps)));
  Patch("RoundManager","InsideEnemyCannotBeSpawned",nameof(Deny));
  var insanity=AccessTools.TypeByName("InsanityRemastered.General.InsanityGameManager");
  if(insanity!=null)h.Patch(AccessTools.Method(insanity,"NearLightSource"),prefix:H(nameof(Near)));
  Logger.LogInfo("LX54 ecology enabled");
 }
 static void Power(RoundManager __instance){
  if(!__instance.IsServer||Moon(__instance.currentLevel)==null)return;
  float k=Mathf.Lerp(.45f,1,Mathf.Clamp01((Quota-1)/9f));
  __instance.currentMaxInsidePower*=k;
  __instance.currentMaxOutsidePower*=k;
  Debug.Log($"LX54 {Moon(__instance.currentLevel)} quota={Quota} budget={k} CR={Factor}");
 }
 static void Enemies(SelectableLevel __0){
  string moon=Moon(__0);if(moon==null)return;
  void Filter(List<SpawnableEnemyWithRarity> list){
   if(list==null)return;
   foreach(var row in list){
    var t=row?.enemyType;if(!t||row.rarity<=0)continue;

    if(Quota<9&&CR(t.GetDawnInfo()?.Key)){int before=row.rarity,after=Mathf.RoundToInt(before*Factor);row.rarity=after;undo.Remove(row);undo.Add(row,()=>{if(row.rarity==after)row.rarity=before;});}
   }
  }
  Filter(__0.Enemies);Filter(__0.OutsideEnemies);Filter(__0.DaytimeEnemies);
 }
 static void Scrap(SelectableLevel __0){
  if(Moon(__0)==null||Quota>=9||__0.spawnableScrap==null)return;
  foreach(var row in __0.spawnableScrap)if(row?.spawnableItem&&row.rarity>0&&CR(row.spawnableItem.GetDawnInfo()?.Key)){int before=row.rarity,after=Mathf.RoundToInt(before*Factor);row.rarity=after;undo.Remove(row);undo.Add(row,()=>{if(row.rarity==after)row.rarity=before;});}
 }
 static void Indoor(SelectableLevel __0){
  if(Moon(__0)==null||Quota>=9||__0.indoorMapHazards==null)return;
  foreach(var row in __0.indoorMapHazards){
   if(row==null||!row.hazardType||row.numberToSpawn==null||Ecology.Special(row.hazardType.name)||(row.hazardType.prefabToSpawn&&Ecology.Special(row.hazardType.prefabToSpawn.name))||!CR(row.hazardType.GetDawnInfo()?.Key))continue;
   var saved=row.numberToSpawn;var keys=saved.keys;
   for(int i=0;i<keys.Length;i++){keys[i].value*=Factor;keys[i].inTangent*=Factor;keys[i].outTangent*=Factor;}
   row.numberToSpawn=Quota<=2?AnimationCurve.Constant(0,1,0):new AnimationCurve(keys);var edited=row.numberToSpawn;undo.Remove(row);undo.Add(row,()=>{if(ReferenceEquals(row.numberToSpawn,edited))row.numberToSpawn=saved;});
  }
 }
 static bool Outdoor(DawnOutsideMapObjectInfo __0)=>!CR(__0?.ParentInfo?.Key)||Allow(__0.ParentInfo.Key.ToString());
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
  if(!__result)__result=Weight(__instance.currentLevel.Enemies[__0].enemyType,Group(__instance))==0;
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
 static void BeforeTraps(RoundManager __instance,out List<(IndoorMapHazard,AnimationCurve)> __state){
  __state=null;
  var rows=__instance.currentLevel.indoorMapHazards;
  if(rows==null)return;
  int reduced=0;
  foreach(var row in rows){
   if(row==null||!row.hazardType||row.numberToSpawn==null)continue;
   var prefab=row.hazardType.prefabToSpawn;
   string key=prefab?prefab.name:row.hazardType.name;
   if(!Ecology.Special(key)&&!Ecology.Special(row.hazardType.name))continue;
   if(Ecology.Keep(StartOfRound.Instance.randomMapSeed,key,Quota))continue;
   if(__state==null)__state=new List<(IndoorMapHazard,AnimationCurve)>();
   __state.Add((row,row.numberToSpawn));row.numberToSpawn=AnimationCurve.Constant(0,1,0);reduced++;
  }
  Debug.Log($"LX54 group={Group(__instance)} reduced={reduced}");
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


