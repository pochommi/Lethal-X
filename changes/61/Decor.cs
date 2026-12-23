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
  sealed class AudioTile {
   internal string source,original,cached;
   internal byte[] digest;
   internal long size;
   internal int clips;
   internal bool Valid(string f)=>File.Exists(f)&&new FileInfo(f).Length==size&&verify(f,f.Length,digest)==1;
  }
  static readonly List<AudioTile> tileQueue=new List<AudioTile>();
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
   h.Patch(AccessTools.Method(typeof(StartOfRound),"ChangeLevel"),postfix:new HarmonyMethod(typeof(Bootstrap),nameof(Warm61)));
   h.Patch(AccessTools.Method(typeof(StartOfRound),"SetShipReadyToLand"),postfix:new HarmonyMethod(typeof(Bootstrap),nameof(Orbit61)));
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
     if(x.Length==11)tileQueue.Add(new AudioTile{
       source=main,original=row.file,cached=Path.Combine(dest,"interiors-"+x[9]+".base"),
       size=long.Parse(x[8]),digest=Hex(x[9]),clips=int.Parse(x[10])});
    }
   }
   log.LogInfo("LXTILES verified="+ready.Count);
  }
  // Only from the low-priority file worker, after preflight. Existing v36
  // routes remain usable while this optional cache is being built.
  static void PrepareTileAudio(){
   int reused=0,built=0,routed=0,clips=0;
   foreach(var tile in tileQueue.OrderByDescending(x=>File.Exists(x.cached))) {
    try{
     if(File.Exists(tile.cached)){
      if(!tile.Valid(tile.cached))continue;
      reused++;
     }else{
      var disk=new DriveInfo(Path.GetPathRoot(dest));
      if(disk.AvailableFreeSpace<tile.size+2147483648L)continue;
      string tmp=tile.cached+"."+Guid.NewGuid().ToString("N")+".part";
      try{
       if(pack(tile.source,tile.source.Length,tmp,tmp.Length)!=1||!tile.Valid(tmp))continue;
       File.Move(tmp,tile.cached);built++;
      }finally{if(File.Exists(tmp))File.Delete(tmp);}
     }
     lock(ready){
      if(served.Contains(tile.original))continue;
      ready[tile.original]=tile.cached;routed++;clips+=tile.clips;
     }
    }catch(Exception e){log.LogWarning("LXAUDIO41 fallback "+e.GetType().Name);}
   }
   log.LogInfo($"LXAUDIO41 verified={reused} built={built} routed={routed} clips={clips}");
  }
  static void Release(){
   foreach(var entry in undo)if(entry.Key)entry.Key.sharedMesh=entry.Value;
   undo.Clear();
   if(loaded)loaded.Unload(true);
   loaded=null;active=null;
  }
  static void SelectFlow(DungeonGenerator __instance){
   System.Threading.Interlocked.Increment(ref ticket61);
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


