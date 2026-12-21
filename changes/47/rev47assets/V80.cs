using UnityEngine;
using GameNetcodeStuff;
using System.Collections.Generic;
public static class V80 {
 public static void Kill4(PlayerControllerB p,Vector3 v,bool body,CauseOfDeath c,int anim)=>p.KillPlayer(v,body,c,anim);
 public static void Kill5(PlayerControllerB p,Vector3 v,bool body,CauseOfDeath c,int anim,Vector3 offset)=>p.KillPlayer(v,body,c,anim,offset);
 public static bool Sight(PlayerControllerB p,Vector3 v,float w,int range,float prox)=>p.HasLineOfSightToPosition(v,w,range,prox);
 public static SpawnableEnemyWithRarity Spawn()=>new SpawnableEnemyWithRarity(null,0);
 public static void Drop(PlayerControllerB p)=>p.DropAllHeldItemsAndSyncNonexact();
 public static GameObject[] Nodes(string tag){
  var r=RoundManager.Instance;
  if(r&&tag=="AINode"&&r.insideAINodes!=null&&r.insideAINodes.Length>0)return (GameObject[])r.insideAINodes.Clone();
  return GameObject.FindGameObjectsWithTag(tag);
 }
 public static CentipedeAI[] Fleas(FindObjectsSortMode mode){
  var r=RoundManager.Instance;
  if(!r||r.SpawnedEnemies==null||mode!=FindObjectsSortMode.None)return Object.FindObjectsByType<CentipedeAI>(mode);
  List<CentipedeAI> found=null;
  foreach(var e in r.SpawnedEnemies)if(e is CentipedeAI f&&f&&f.gameObject.activeInHierarchy){
   if(found==null)found=new List<CentipedeAI>();found.Add(f);
  }
  return found==null?System.Array.Empty<CentipedeAI>():found.ToArray();
 }
 static class Cache<T> where T:Component {internal static Component key;internal static T value;internal static int frame;}
 static T Read<T>(Component c) where T:Component {
  if(Cache<T>.frame==Time.frameCount&&ReferenceEquals(c,Cache<T>.key)&&Cache<T>.value)return Cache<T>.value;
  var value=c.GetComponent<T>();Cache<T>.key=c;Cache<T>.value=value;Cache<T>.frame=Time.frameCount;return value;
 }
 public static EnemyAI Enemy(Component c)=>Read<EnemyAI>(c);
 public static EnemyAICollisionDetect Collision(Component c)=>Read<EnemyAICollisionDetect>(c);
 public static List<Collider> Take(Collider[] buffer,int count){
  int n=Mathf.Clamp(count,0,buffer.Length);var list=new List<Collider>(n);
  for(int i=0;i<n;i++)list.Add(buffer[i]);return list;
 }
 public static List<T> Copy<T>(IEnumerable<T> src){
  if(src is List<T> list&&list.Count==0)return Empty<T>.list;
  return new List<T>(src);
 }
 static class Empty<T>{internal static readonly List<T> list=new List<T>();}
 public static byte[] Bundle(string name){
  int offset,size;
  switch(name){
   case "diversity":offset=113940;size=146129386;break;
   case "diversity_extra":offset=146243331;size=1283743;break;
   case "diversity_scenes":offset=147527079;size=910157;break;
   default:throw new System.ArgumentException(name);
  }
  var path=System.IO.Path.Combine(BepInEx.Paths.PluginPath,"IntegrityChaos-Diversity","Diversity","original.data");
  using(var f=System.IO.File.OpenRead(path)){
   f.Position=offset;
   var bytes=new System.IO.BinaryReader(f).ReadBytes(size);
   if(bytes.Length!=size||System.Text.Encoding.ASCII.GetString(bytes,0,7)!="UnityFS")throw new System.IO.InvalidDataException(name);
   return bytes;
  }
 }
 // Diversity 3.1.0, original.data is the unmodified upstream assembly.
 public static AssetBundle OpenDiversity(string name){
  ulong offset;
  switch(name){
   case "diversity":offset=113940;break;
   case "diversity_extra":offset=146243331;break;
   case "diversity_scenes":offset=147527079;break;
   default:throw new System.ArgumentException(name);
  }
  var path=System.IO.Path.Combine(BepInEx.Paths.PluginPath,"IntegrityChaos-Diversity","Diversity","original.data");
  try{
   var asset=AssetBundle.LoadFromFile(path,0,offset);
   if(asset){Debug.Log("LX47ASSET direct "+name+" offset="+offset);return asset;}
  }catch(System.Exception ex) when(!(ex is System.OutOfMemoryException)){
   Debug.LogWarning("LX47ASSET "+ex.Message);
  }
  Debug.LogWarning("LX47ASSET fallback "+name);
  return AssetBundle.LoadFromMemory(Bundle(name));
 }
}
