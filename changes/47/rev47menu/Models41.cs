using System;
using System.Collections;
using System.Collections.Generic;
using System.Reflection;
using UnityEngine;
using UnityEngine.Profiling;

namespace CelestiX.Memory {
 public sealed partial class Bootstrap {
  const string HsrPatch="2ed38430-ceb6-4cb1-9155-166d981782df";
  const string ModelsApi="7c38ca55-f274-4489-8520-9ecc6772099f";
  static Type KnownType(string mvid,string name){
   foreach(var a in AppDomain.CurrentDomain.GetAssemblies()){
    if(!a.IsDynamic&&a.ManifestModule.ModuleVersionId.ToString()==mvid)return a.GetType(name);
   }
   return null;
  }
  void Start(){
   BeginMenuReport();
   try{
    if(!Config.Bind("Models","PruneIdlePrefabs",true,"During idle orbit release unused HSR cache entries after a sequence of suit changes.").Value)return;
    var fix=KnownType(HsrPatch,"CelestiX.HSR.Fix");
    var api=KnownType(ModelsApi,"ModelReplacement.BodyReplacementBase");
    var cache=fix?.GetField("cache",BindingFlags.NonPublic|BindingFlags.Static)?.GetValue(null) as Dictionary<MethodBase,GameObject>;
    var bodies=api?.GetField("allBodies",BindingFlags.Public|BindingFlags.Static);
    if(cache==null||bodies==null){
     log.LogInfo("LXSUIT41 original cache (unsupported versions)");return;
    }
    StartCoroutine(TrimModels(cache,bodies));
   }catch(Exception e){log.LogWarning("LXSUIT41 original cache "+e.GetType().Name);}
  }
  static IEnumerator TrimModels(Dictionary<MethodBase,GameObject> cache,FieldInfo bodies){
   var policy=new ModelPolicy();
   var active=new HashSet<Type>();
   var discard=new List<MethodBase>();
   var delay=new WaitForSecondsRealtime(2);
   AsyncOperation sweep=null; long before=0;
   log.LogInfo("LXSUIT41 idle orbit policy active");
   while(true){
    yield return delay;
    try{
     if(sweep!=null){
      if(!sweep.isDone)continue;
      log.LogInfo("LXSUIT41 beforeMiB="+before+" afterMiB="+(Profiler.GetTotalAllocatedMemoryLong()>>20));
      sweep=null;
     }
     var round=StartOfRound.Instance;
     bool idle=round&&round.inShipPhase&&!round.shipIsLeaving&&!round.shipHasLanded&&!round.newGameIsLoading&&
         !round.beganLoadingNewLevel&&round.localPlayerController&&!round.localPlayerController.inTerminalMenu;
     float time=Time.realtimeSinceStartup;
     if(!idle||cache.Count<4){policy.ShouldTrim(time,false,cache.Count,active,0);continue;}
     if(!(bodies.GetValue(null) is IList live))continue;
     active.Clear();
     foreach(var item in live)if(item is MonoBehaviour b&&b)active.Add(b.GetType());
     ModelPolicy.Collect(cache.Keys,active,discard);
     if(!policy.ShouldTrim(time,true,cache.Count,active,discard.Count))continue;
     int count=cache.Count;
     foreach(var key in discard)cache.Remove(key);
     discard.Clear();
     before=Profiler.GetTotalAllocatedMemoryLong()>>20;
     // This is Unity's reachability pass. No Destroy or AssetBundle.Unload(true)
     // on model resources. Keep all assets referenced by the scene or statics.
     sweep=Resources.UnloadUnusedAssets();
     log.LogInfo($"LXSUIT41 idle prune removed={count-cache.Count} kept={cache.Count}");
    }catch(Exception e){log.LogWarning("LXSUIT41 cleanup stopped "+e.GetType().Name);yield break;}
   }
  }
 }
}


