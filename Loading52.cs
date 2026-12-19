using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Globalization;
using System.Reflection;
using System.Reflection.Emit;
using HarmonyLib;
using UnityEngine;
using UnityEngine.SceneManagement;
using Unity.Netcode;
using Synced=VELDDev.BackroomsRenewed.Config.SyncedConfig;
using Obj=UnityEngine.Object;

public sealed partial class ParallelCore {
 static ParallelCore live;
 void Install52(){
  live=this;
  foreach(var a in AppDomain.CurrentDomain.GetAssemblies()){
   if(a.IsDynamic)continue;
   try{
    switch(a.ManifestModule.ModuleVersionId.ToString()){
     case "7c38ca55-f274-4489-8520-9ecc6772099f":
      if(pose==null)continue;
      foreach(string name in new[]{"ModelReplacement.AvatarBodyUpdater.AvatarUpdater","ModelReplacement.Scripts.Enemies.MaskedAvatarUpdater"})
       hooks.Patch(AccessTools.DeclaredMethod(a.GetType(name),"UpdateModel"),transpiler:Patch52(nameof(RigLoop)));
      Logger.LogInfo("LXPAR cached avatar + masked rigs active");break;
     case "c722afec-ec90-4190-8715-c2d5d5599875":
      hooks.Patch(AccessTools.Method(a.GetType("LC_ScrapOutside.Patches.SpawnScrap"),"GetWeatherMultipliersDict"),transpiler:Patch52(nameof(Weather52)));
      Logger.LogInfo("LXPAR ScrapOutside decimal fix active");break;
     case "894613b5-f027-4c9c-9716-1943ffb2b796":
      sounds=AccessTools.Method(a.GetType("DreadAmbience.GameSounds"),"Build");
      hooks.Patch(sounds,prefix:Patch52(nameof(StartSounds)),transpiler:Patch52(nameof(SoundCalls)));
      Logger.LogInfo("LXPAR audio queries "+queries.Count);break;
     case "5e23b726-f2cc-4177-b736-79460c71e521":
      RoomSync.Install(hooks);Logger.LogInfo("LXPAR Backrooms bounded config sync active");break;
    }
   }catch(Exception e){Logger.LogWarning("LXPAR "+a.GetName().Name+" "+e);}
  }
 }
 static HarmonyMethod Patch52(string name)=>new HarmonyMethod(typeof(ParallelCore),name);
 static IEnumerable<CodeInstruction> Weather52(IEnumerable<CodeInstruction> instructions){
  foreach(var item in instructions){
   if(item.operand is MethodInfo m&&m.DeclaringType==typeof(float)&&m.Name=="TryParse"&&m.GetParameters().Length==2)
    item.operand=AccessTools.Method(typeof(ParallelCore),nameof(ParseWeather));
   yield return item;
  }
 }
 internal static bool ParseWeather(string s,out float f)=>
  float.TryParse(s,NumberStyles.Float,CultureInfo.InvariantCulture,out f)||float.TryParse(s,NumberStyles.Float,CultureInfo.CurrentCulture,out f);

 // Keep the original mod's choice and ordering of clips. Snapshot the loaded objects
 // in small batches on Unity's thread, grouping all enemy subclasses in one scan.
 static readonly List<Type> queries=new List<Type>();
 static readonly Dictionary<Type,Obj[]> found=new Dictionary<Type,Obj[]>();
 static MethodInfo sounds;
 static bool committing;
 static int token;
 static IEnumerable<CodeInstruction> SoundCalls(IEnumerable<CodeInstruction> instructions){
  queries.Clear();
  foreach(var i in instructions){
   if(i.operand is MethodInfo m&&m.IsGenericMethod&&m.DeclaringType==sounds.DeclaringType&&m.Name=="All"){
    var t=m.GetGenericArguments()[0];var kind=typeof(EnemyAI).IsAssignableFrom(t)?typeof(EnemyAI):t;
    if(!queries.Contains(kind))queries.Add(kind);
    i.operand=AccessTools.Method(typeof(ParallelCore),nameof(Borrow)).MakeGenericMethod(t);
   }
   yield return i;
  }
 }
 static T[] Borrow<T>() where T:Obj {
  var key=typeof(EnemyAI).IsAssignableFrom(typeof(T))?typeof(EnemyAI):typeof(T);
  if(!committing||!found.TryGetValue(key,out var all))return Resources.FindObjectsOfTypeAll<T>();
  int n=0;
  foreach(var o in all)if(o is T&&o)n++;
  var a=new T[n];int k=0;
  foreach(var o in all)if(o is T t&&t)a[k++]=t;
  return a;
 }
 static bool StartSounds(){
  if(!live||committing||queries.Count==0||!live.isActiveAndEnabled)return true;
  live.StartCoroutine(live.LoadSounds(++token,StartOfRound.Instance));
  return false;
 }
 IEnumerator LoadSounds(int run,StartOfRound round){
  found.Clear();var watch=new System.Diagnostics.Stopwatch();double peak=0;int batches=0;
  try{
   for(int i=0;i<queries.Count;){
    yield return null;
    if(run!=token||!round||round!=StartOfRound.Instance)yield break;
    var start=watch.Elapsed.TotalMilliseconds;batches++;watch.Start();
    do{
     var type=queries[i++];
     try{found[type]=Resources.FindObjectsOfTypeAll(type);}catch(Exception e){Logger.LogWarning(e.Message);}
    }while(i<queries.Count&&watch.Elapsed.TotalMilliseconds-start<1.5);
    watch.Stop();peak=Math.Max(peak,watch.Elapsed.TotalMilliseconds-start);
   }
   yield return null;
   if(run!=token||!round||round!=StartOfRound.Instance)yield break;
   var before=watch.ElapsedMilliseconds;watch.Start();committing=true;
   try{sounds.Invoke(null,null);}catch(Exception e){Logger.LogWarning("LXPAR sound build "+e);}
   finally{committing=false;}
   Logger.LogInfo("LXAUDIO scans="+queries.Count+" frames="+batches+" scanMs="+before+" peakMs="+(int)peak+" buildMs="+(watch.ElapsedMilliseconds-before));
  }finally{if(run==token)found.Clear();}
 }
 // Versioned fixed-width payload, no object deserialization. Keep the receiver's local
 // BepInEx config binding when applying the host's public settings.
 static class RoomSync {
  const int tag=0x3152584C;
  static readonly FieldInfo[] fields=typeof(Synced).GetFields(BindingFlags.Instance|BindingFlags.Public|BindingFlags.DeclaredOnly);
  static readonly MethodInfo clone=typeof(object).GetMethod("MemberwiseClone",BindingFlags.Instance|BindingFlags.NonPublic);
  static readonly MethodInfo mark=typeof(Synced).BaseType.GetProperty("Synced",BindingFlags.Static|BindingFlags.Public|BindingFlags.NonPublic)?.GetSetMethod(true);
  internal static void Install(Harmony h){
   Array.Sort(fields,(a,b)=>a.MetadataToken.CompareTo(b.MetadataToken));
   if(fields.Length!=15||mark==null||clone==null)throw new InvalidOperationException("Unsupported config schema");
   h.Patch(AccessTools.Method(typeof(Synced),"OnReceiveSync"),prefix:new HarmonyMethod(typeof(RoomSync),nameof(Receive)));
   foreach(var method in new[]{"BroadcastSync","OnRequestSync"})
    h.Patch(AccessTools.Method(typeof(Synced),method),transpiler:new HarmonyMethod(typeof(RoomSync),nameof(Replace)));
  }
  static IEnumerable<CodeInstruction> Replace(IEnumerable<CodeInstruction> instructions){
   foreach(var i in instructions){
    if(i.operand is MethodInfo m&&m.Name=="Serialize"&&m.DeclaringType==typeof(Synced).BaseType)
     i.operand=AccessTools.Method(typeof(RoomSync),nameof(Write));
    yield return i;
   }
  }
  static byte[] Write(Synced value){
   using(var buf=new MemoryStream())using(var w=new BinaryWriter(buf)){
    w.Write(tag);
    foreach(var f in fields){
     if(f.FieldType==typeof(bool))w.Write((bool)f.GetValue(value));else w.Write((float)f.GetValue(value));
    }
    return buf.ToArray();
   }
  }
  static bool Receive(ulong __0,FastBufferReader __1){
   if(__0!=NetworkManager.ServerClientId||!__1.TryBeginRead(41))return false;
   try{
    __1.ReadValueSafe(out int n);if(n!=37)return false;
    byte[] data=new byte[n];__1.ReadBytesSafe(ref data,n);
    using(var reader=new BinaryReader(new MemoryStream(data))){
     if(reader.ReadInt32()!=tag)return false;
     var copy=(Synced)clone.Invoke(Synced.Instance,null);
     foreach(var f in fields){
      if(f.FieldType==typeof(bool))f.SetValue(copy,reader.ReadBoolean());
      else{var x=reader.ReadSingle();if(float.IsNaN(x)||float.IsInfinity(x))return false;f.SetValue(copy,x);}
     }
     Synced.Instance=copy;mark.Invoke(null,new object[]{true});
    }
   }catch(Exception e){if(live)live.Logger.LogWarning("Backrooms config skipped "+e.Message);}
   return false;
  }
 }
}

