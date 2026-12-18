using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using System.Reflection.Emit;
using BepInEx;
using HarmonyLib;
using UnityEngine;
using Unity.Netcode;
using LethalNetworkAPI;
using ModelReplacement;

[BepInPlugin("celestix.lifecycle.fixed","CelestiX Lifecycle FIXED","1.0.0")]
public sealed class Lifecycle : BaseUnityPlugin {
 const BindingFlags Any=BindingFlags.Public|BindingFlags.NonPublic|BindingFlags.Instance|BindingFlags.Static;
 static readonly List<Component> owners=new List<Component>();
 static readonly Dictionary<object,FieldInfo> owned=new Dictionary<object,FieldInfo>();
 static FieldInfo[] fields;
 static PropertyInfo registry,identifier;
 static MethodInfo detach;
 static readonly HashSet<string> shared=new HashSet<string>{"appTrigger","signalTranslatorTrigger","landDropshipTrigger","objectCodeTrigger","signalTranslatorMessage"};
 static void Capture(Component __instance){
  if(!owners.Any(o=>ReferenceEquals(o,__instance)))owners.Add(__instance);
  foreach(var f in fields){
   var v=f.GetValue(__instance);if(v==null)continue;
   if(f.IsStatic&&!shared.Contains(f.Name))continue;
   owned[v]=f;
  }
 }
 internal static bool ValidSlot(int index,int length){return (uint)index<(uint)length;}
 static bool Slot(BodyReplacementBase __instance){
  var item=__instance.heldItem;
  if(!item||item is BeltBagItem||!item.parentObject||item.playerHeldBy!=__instance.controller)return true;
  var c=__instance.controller;
  return c && c.ItemSlots!=null && ValidSlot(c.currentItemSlot,c.ItemSlots.Length);
 }
 static void SetIfReady<T>(LNetworkVariable<T> variable,T next){
  // Replicate the original API's accepted-write condition. Never queue stale actions.
  if(variable==null)return;
  if(variable.IsInitialized){variable.Value=next;return;}
  var mgr=NetworkManager.Singleton;
  if(mgr!=null&&mgr.IsServer)variable.Value=next;
 }
 static bool Setter(MethodInfo m)=>m!=null&&m.Name=="set_Value"&&m.DeclaringType!=null&&m.DeclaringType.IsGenericType&&m.DeclaringType.GetGenericTypeDefinition()==typeof(LNetworkVariable<>);
 static IEnumerable<CodeInstruction> Guard(IEnumerable<CodeInstruction> instructions){
  foreach(var i in instructions){
   if(i.opcode==OpCodes.Callvirt&&i.operand is MethodInfo m&&Setter(m)){
    i.opcode=OpCodes.Call;i.operand=typeof(Lifecycle).GetMethod(nameof(SetIfReady),Any).MakeGenericMethod(m.DeclaringType.GetGenericArguments());
   }
   yield return i;
  }
 }
 static HashSet<int> FindSetters(Type type){
  var ids=new HashSet<int>();
  using(var assembly=Mono.Cecil.AssemblyDefinition.ReadAssembly(type.Assembly.Location)){
   foreach(var method in assembly.MainModule.GetType(type.FullName).Methods){
    if(method.HasBody && method.Body.Instructions.Any(i=>i.OpCode==Mono.Cecil.Cil.OpCodes.Callvirt && i.Operand is Mono.Cecil.MethodReference m && m.Name=="set_Value" && m.DeclaringType.GetElementType().FullName==typeof(LNetworkVariable<>).FullName))ids.Add(method.MetadataToken.ToInt32());
   }
  }
  return ids;
 }
 static void Retire(object v,FieldInfo f,IDictionary map){
  string id=(string)identifier.GetValue(v);

  var type=v.GetType();
  var check=Delegate.CreateDelegate(typeof(Action),v,type.GetMethod("CheckForDirt",Any));
  detach.Invoke(null,new object[]{check});
  if(ReferenceEquals(map[id],v))type.GetMethod("Dispose",Any).Invoke(v,null);
  if(f.IsStatic&&ReferenceEquals(f.GetValue(null),v))f.SetValue(null,null);
 }
 internal static void Sweep(){
  if(owners.Count==0&&owned.Count==0)return;
  owners.RemoveAll(x=>!x);
  if(owners.Count!=0)return;
  var map=(IDictionary)registry.GetValue(null);
  foreach(var pair in owned.ToArray()){
   Retire(pair.Key,pair.Value,map);
   owned.Remove(pair.Key);
  }
 }
 IEnumerator MonitorLifetime(){
  var wait=new WaitForSecondsRealtime(2);
  while(true){
   yield return wait;
   try{Sweep();}catch(Exception e){Logger.LogWarning("Cleanup stopped: "+e.Message);yield break;}
  }
 }
 void Start(){
  var h=new Harmony("celestix.lifecycle.fixed");
  try{
   h.Patch(AccessTools.Method(typeof(BodyReplacementBase),"UpdateItemTransform"),prefix:new HarmonyMethod(typeof(Lifecycle),nameof(Slot)));
   var t=AccessTools.TypeByName("LethalIntelligence.Patches.MaskedAIRevamp");
   if(t==null)return;
   var handler=typeof(LNetworkVariable<>).Assembly.GetType("LethalNetworkAPI.Internal.UnnamedMessageHandler",true);
   registry=handler.GetProperty("LNetworkVariables",Any);
   identifier=typeof(LNetworkVariable<>).BaseType.GetProperty("Identifier",Any);
   detach=handler.GetEvent("VariableCheck",Any)?.GetRemoveMethod(true);
   fields=t.GetFields(Any|BindingFlags.DeclaredOnly).Where(f=>f.FieldType.IsGenericType&&f.FieldType.GetGenericTypeDefinition()==typeof(LNetworkVariable<>)).ToArray();
   if(fields.Length!=42||registry==null||identifier==null||detach==null||t.GetMethod("InitCrew",Any)==null)throw new Exception("Incompatible mod versions");
   foreach(var name in new[]{"setupLNAPIvariables","InitCrew"})h.Patch(t.GetMethod(name,Any),postfix:new HarmonyMethod(typeof(Lifecycle),nameof(Capture)));
   StartCoroutine(MonitorLifetime());
   int n=0;var writes=FindSetters(t);
   foreach(var method in t.GetMethods(Any|BindingFlags.DeclaredOnly)){
    if(method.ContainsGenericParameters||!writes.Contains(method.MetadataToken))continue;
    h.Patch(method,transpiler:new HarmonyMethod(typeof(Lifecycle),nameof(Guard)));n++;
   }
   Logger.LogInfo("Lifecycle ready, guarded methods: "+n);
  }catch(Exception e){Logger.LogError(e);}
 }
}


