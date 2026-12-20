using System;
using System.IO;
using System.Linq;
using System.Collections.Generic;
using UnityEngine;
using DunGen;
using HarmonyLib;

namespace CelestiX.Memory {
 public sealed partial class Bootstrap {
  sealed class Pair {
   public string id,path;
   public int count;
  }
  static string pairDir;
  static readonly Dictionary<string,Pair> flows=new Dictionary<string,Pair>(StringComparer.Ordinal);
  static readonly Dictionary<MeshFilter,Mesh> undo=new Dictionary<MeshFilter,Mesh>();
  static AssetBundle loaded;
  static string active;
  static bool hook;
  static void Register(){
   pairDir=Path.Combine(PathsFolder(),"tiles");
   if(!Directory.Exists(pairDir))return;
   h.Patch(AccessTools.DeclaredMethod(typeof(DungeonGenerator),"Generate",Type.EmptyTypes),
           prefix:new HarmonyMethod(typeof(Bootstrap),nameof(SelectFlow)));
   hook=true;
  }
  static string PathsFolder()=>Path.Combine(BepInEx.Paths.PluginPath,"CelestiX-Memory");
  static void PrepareTiles(List<Row> rows){
   if(!hook)return;
   using(var reader=new StreamReader(typeof(Bootstrap).Assembly.GetManifestResourceStream("tiles.txt"))){
    string line;
    while((line=reader.ReadLine())!=null){
     var x=line.Split('|');
     var row=rows.FirstOrDefault(r=>Path.GetFileName(r.file)==x[0]);
     var path=Path.Combine(pairDir,x[2]);
     var main=path+".base";var decor=path+".decor";
     if(row==null||!File.Exists(main)||!File.Exists(decor)||!row.before.SequenceEqual(Hex(x[1])))continue;
     if(!row.Valid(row.file,row.n,row.before)||verify(main,main.Length,Hex(x[3]))!=1||verify(decor,decor.Length,Hex(x[4]))!=1)continue;
     var pair=new Pair{id=x[2],path=decor,count=int.Parse(x[6])};
     lock(ready){
      foreach(var name in x[5].Split(','))flows[name]=pair;
      ready[row.file]=main;
     }
     rows.Remove(row);
    }
   }
   log.LogInfo("LXTILES verified="+ready.Count);
  }
  static void Release(){
   foreach(var entry in undo)if(entry.Key)entry.Key.sharedMesh=entry.Value;
   undo.Clear();
   if(loaded)loaded.Unload(true);
   loaded=null;active=null;
  }
  static void SelectFlow(DungeonGenerator __instance){
   var flow=__instance.DungeonFlow;
   if(!flow)return;
   Pair pair;
   lock(ready)flows.TryGetValue(flow.name.Replace("(Clone)","").Trim(),out pair);
   if(pair!=null&&loaded&&pair.id==active)return;
   Release();
   if(pair==null)return;
   try{
    loaded=AssetBundle.LoadFromFile(pair.path);
    if(!loaded)throw new IOException(pair.id);
    var assets=loaded.GetAllAssetNames();
    if(assets.Length!=pair.count)throw new InvalidDataException(pair.id);
    var meshes=new Dictionary<string,Mesh>();
    foreach(var key in assets){
     var mesh=loaded.LoadAsset<Mesh>(key);
     if(!mesh)throw new InvalidDataException(key);
     meshes.Add(key,mesh);
    }
    // Shared prefab assets are restored before unloading. Never change colliders or network IDs.
    var lookup=new Dictionary<Mesh,Mesh>();
    var covered=new HashSet<string>();
    void Swap(MeshFilter f){
     if(!f||!f.sharedMesh||undo.ContainsKey(f))return;
     var original=f.sharedMesh;
     if(!lookup.TryGetValue(original,out var real)){
      string name=original.name;
      if(meshes.TryGetValue(name,out real))covered.Add(name);
      lookup.Add(original,real);
     }
     if(real){undo.Add(f,original);f.sharedMesh=real;}
    }
    var visited=new HashSet<GameObject>();
    var filters=new List<MeshFilter>();
    foreach(var set in flow.GetUsedTileSets()){
     if(!set||set.TileWeights==null)continue;
     foreach(var w in set.TileWeights.Weights){
      var root=w.Value;
      if(!root||!visited.Add(root))continue;
      root.GetComponentsInChildren(true,filters);
      foreach(var f in filters)Swap(f);
     }
    }
    // Some nested tiles are injected outside the main path.
    if(covered.Count<meshes.Count)foreach(var f in Resources.FindObjectsOfTypeAll<MeshFilter>())Swap(f);
    active=pair.id;
    log.LogInfo($"LXTILES {flow.name} {covered.Count}/{meshes.Count} filters={undo.Count}");
   }catch(Exception e){Release();log.LogError("LXTILES "+e);}
  }
 }
}

