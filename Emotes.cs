using System;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Collections.Generic;
using BepInEx;
using BepInEx.Logging;
using HarmonyLib;
using UnityEngine;
namespace CelestiX.Emotes {
public sealed class Entry : ILogListener {
 public static IEnumerable<string> TargetDLLs {get{yield return "Assembly-CSharp.dll";}}
 public static void Patch(Mono.Cecil.AssemblyDefinition asm){}
 public static void Finish(){BepInEx.Logging.Logger.Listeners.Add(new Entry());}
 bool done;
 public void Dispose(){}
 public void LogEvent(object sender,LogEventArgs e){
 if(done || !(e.Data is string s) || s!="Loading [TooManyEmotes 2.3.17]" || e.Source.SourceName!="BepInEx")return;
 done=true;
 try{
 var path=Path.Combine(Paths.PluginPath,@"FlipMods-TooManyEmotes\TooManyEmotes.dll");
 if(!File.Exists(path))return;
 var a=Assembly.LoadFile(path);
 if(a.ManifestModule.ModuleVersionId.ToString()!="ba9a980d-7898-4b3f-b839-a44a6ac6a81c")return;
 Fix.Install(new Harmony("celestix.fixed.Emotes"),a);
 Debug.Log("CelestiX Emotes FIXED active");
 }catch(Exception ex){Debug.LogError("CelestiX Emotes FIXED: "+ex);}
 }
}
static class Fix {
 static HarmonyMethod H(string method)=>new HarmonyMethod(typeof(Fix),method);
 public static void Install(Harmony h,Assembly a){
 h.Patch(AccessTools.Method(a.GetType("TooManyEmotes.SaveManager"),"SaveLocalPlayerValues"),H(nameof(NetworkAlive)));
 var player=a.GetType("TooManyEmotes.EmoteControllerPlayer");
 h.Patch(AccessTools.DeclaredMethod(player,"Update"),H(nameof(Empty)));
 h.Patch(AccessTools.DeclaredMethod(player,"LateUpdate"),transpiler:H(nameof(Idle)));
 var masked=a.GetType("TooManyEmotes.EmoteControllerMaskedEnemy");
 foreach(string field in new[]{"inKillAnimation","handsOut","stopAndStareTimer"}){
 var f=AccessTools.Field(typeof(MaskedPlayerEnemy),field);
 var getter=AccessTools.PropertyGetter(masked,field);
 if(f!=null&&getter!=null&&f.FieldType==getter.ReturnType)h.Patch(getter,transpiler:H(nameof(ReadField)));
 }
 h.Patch(AccessTools.PropertyGetter(masked,"lookingAtPlayer"),H(nameof(Look)));
 }
 static IEnumerable<CodeInstruction> ReadField(MethodBase __originalMethod){
 yield return new CodeInstruction(System.Reflection.Emit.OpCodes.Ldarg_0);
 yield return new CodeInstruction(System.Reflection.Emit.OpCodes.Ldfld,AccessTools.Field(__originalMethod.DeclaringType,"maskedEnemy"));
 yield return new CodeInstruction(System.Reflection.Emit.OpCodes.Ldfld,AccessTools.Field(typeof(MaskedPlayerEnemy),__originalMethod.Name.Substring(4)));
 yield return new CodeInstruction(System.Reflection.Emit.OpCodes.Ret);
 }
 // Shutdown can tear down NetworkManager before this save callback checks IsClient.
 static bool NetworkAlive()=>Unity.Netcode.NetworkManager.Singleton!=null;
 static bool Empty()=>false;
 static IEnumerable<CodeInstruction> Idle(IEnumerable<CodeInstruction> instructions,System.Reflection.Emit.ILGenerator generator,MethodBase __originalMethod){
 var body=instructions.ToList();
 var label=generator.DefineLabel();body[0].labels.Add(label);
 yield return new CodeInstruction(System.Reflection.Emit.OpCodes.Ldarg_0);
 yield return new CodeInstruction(System.Reflection.Emit.OpCodes.Ldfld,AccessTools.Field(__originalMethod.DeclaringType,"isPerformingEmote"));
 yield return new CodeInstruction(System.Reflection.Emit.OpCodes.Brtrue,label);
 yield return new CodeInstruction(System.Reflection.Emit.OpCodes.Ret);
 foreach(var i in body)yield return i;
 }
 static readonly System.Runtime.CompilerServices.ConditionalWeakTable<Transform,GameNetcodeStuff.PlayerControllerB> targets=new System.Runtime.CompilerServices.ConditionalWeakTable<Transform,GameNetcodeStuff.PlayerControllerB>();
 static bool Look(MaskedPlayerEnemy ___maskedEnemy,ref GameNetcodeStuff.PlayerControllerB __result){
 var t=___maskedEnemy.stareAtTransform;
 if(!t)return true;
 if(!targets.TryGetValue(t,out var p)||!p||!p.gameObject.activeInHierarchy||!t.IsChildOf(p.transform)){
 targets.Remove(t);p=t.GetComponentInParent<GameNetcodeStuff.PlayerControllerB>();if(p)targets.Add(t,p);
 }
 __result=p;return false;
 }
}}
