using System;
using System.IO;
using System.Linq;
using System.Threading;
using UnityEngine.SceneManagement;
namespace CelestiX.Memory {
 public sealed partial class Bootstrap {
  static int ticket61;
  static void Warm61(StartOfRound __instance){
   int id=Interlocked.Increment(ref ticket61);
   try{
    var level=__instance.currentLevel;
    var rm=RoundManager.Instance;
    if(!level||!rm||level.dungeonFlowTypes==null||rm.dungeonFlowTypes==null)return;
    var files=new System.Collections.Generic.List<string>();
    foreach(var option in level.dungeonFlowTypes.OrderByDescending(x=>x.rarity)){
     if(option.rarity<=0||option.id<0||option.id>=rm.dungeonFlowTypes.Length)continue;
     var flow=rm.dungeonFlowTypes[option.id].dungeonFlow;
     if(!flow)continue;
     Pair pair;
     lock(ready)flows.TryGetValue(flow.name.Replace("(Clone)","").Trim(),out pair);
     if(pair!=null&&!files.Contains(pair.path))files.Add(pair.path);
     if(files.Count==2)break;
    }
    if(files.Count==0)return;
    // Only warm the OS file cache. All Unity objects stay on the main thread.
    new Thread(()=>{
     try{
      byte[] buffer=new byte[65536];
      foreach(var path in files){
       if(Volatile.Read(ref ticket61)!=id)return;
       using(var f=File.OpenRead(path))while(Volatile.Read(ref ticket61)==id&&f.Read(buffer,0,buffer.Length)>0){}
      }
     }catch(IOException){}catch(UnauthorizedAccessException){}
    }){IsBackground=true,Priority=ThreadPriority.Lowest,Name="CelestiX decor read"}.Start();
   }catch(Exception e){log.LogWarning("LX61 warm skipped "+e.Message);}
  }
  static void Orbit61(StartOfRound __instance){
   if(!loaded||!__instance.inShipPhase||__instance.shipHasLanded)return;
   try{
    var level=__instance.currentLevel;
    if(!level||SceneManager.GetSceneByName(level.sceneName).isLoaded)return;
    Release();
    log.LogInfo("LX61 released interior decor");
   }catch(Exception e){log.LogWarning("LX61 decor "+e.Message);}
  }
 }
}
