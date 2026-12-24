using System;
using System.IO;
using BepInEx;
using UnityEngine;
using UnityEngine.SceneManagement;
using ModelReplacement;
namespace CelestiX.Wardrobe {
 [BepInPlugin("celestix.wardrobe","CelestiX Wardrobe","1.1.3")]
 [BepInDependency("meow.ModelReplacementAPI")]
 [BepInDependency("com.dia.hsrmodelreplacement",BepInDependency.DependencyFlags.SoftDependency)]
 public sealed partial class Wardrobe:BaseUnityPlugin {
  static readonly GameObject[] loaded=new GameObject[33];
  static readonly System.Collections.Generic.Dictionary<string,AssetBundle> bundles=new System.Collections.Generic.Dictionary<string,AssetBundle>();
  void Awake(){
   Register();
   ModelReplacementAPI.RegisterSuitModelReplacement("Orbit",typeof(Orbit));
   SceneManager.sceneLoaded+=SceneLoaded;
   Logger.LogInfo("LX66 registered 34 suits, zero new bundles opened");
  }
  void OnDestroy(){SceneManager.sceneLoaded-=SceneLoaded;}
  static void SceneLoaded(Scene s,LoadSceneMode mode){
   if(s.name!="MainMenu")return;
   Orbit.ClearCache();
   if(bundles.Count==0)return;
   Array.Clear(loaded,0,loaded.Length);
   foreach(var b in bundles.Values)if(b)b.Unload(false);
   bundles.Clear();
  }
  internal static GameObject Get(int i,string folder,ulong offset,string path){
   if(loaded[i])return loaded[i];
   // Both upstream archives share CAB-f76e96b4a75c558eae071f89ac300ffa.
   // Detach only the archive. Keep live models and their dependencies.
   const string gg="Muddii-GuiltyGearCharacters", bh="vampy-BoothillPlayerModel";
   string conflict=folder==gg?bh:folder==bh?gg:null;
   if(conflict!=null && bundles.TryGetValue(conflict,out var other)){
    if(other)other.Unload(false);
    bundles.Remove(conflict);
   }
   if(!bundles.TryGetValue(folder,out var b)||!b){
    b=AssetBundle.LoadFromFile(Path.Combine(Paths.PluginPath,folder,"models.data"),0,offset);
    if(!b)throw new IOException("LX51 bundle "+folder);
    bundles[folder]=b;
   }
   var prefab=b.LoadAsset<GameObject>(path);
   if(!prefab)throw new InvalidDataException("LX51 prefab "+path);
   return loaded[i]=prefab;
  }
 }
}



