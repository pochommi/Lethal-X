using Room=VELDDev.BackroomsRenewed.BackroomsManagement.Backrooms;
using Cell=VELDDev.BackroomsRenewed.Generation.CellBehaviour;
using System;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Collections.Generic;
using BepInEx;
using BepInEx.Logging;
using HarmonyLib;
using UnityEngine;
namespace CelestiX.Rooms {
public sealed class Entry : ILogListener {
 public static IEnumerable<string> TargetDLLs {get{yield return "Assembly-CSharp.dll";}}
 public static void Patch(Mono.Cecil.AssemblyDefinition asm){}
 public static void Finish(){BepInEx.Logging.Logger.Listeners.Add(new Entry());}
 bool done;
 public void Dispose(){}
 public void LogEvent(object sender,LogEventArgs e){
 if(done || !(e.Data is string s) || s!="Loading [Backrooms Renewed 0.1.5]" || e.Source.SourceName!="BepInEx")return;
 done=true;
 try{
 var path=Path.Combine(Paths.PluginPath,@"VELD-Backrooms_Renewed\VELDDev-BackroomsRenewed\LC-Backrooms-Renewed.dll");
 if(!File.Exists(path))return;
 var a=Assembly.LoadFile(path);
 if(a.ManifestModule.ModuleVersionId.ToString()!="5e23b726-f2cc-4177-b736-79460c71e521")return;
 Fix.Install(new Harmony("celestix.fixed.Rooms"),a);
 Debug.Log("CelestiX Rooms FIXED active");
 }catch(Exception ex){Debug.LogError("CelestiX Rooms FIXED: "+ex);}
 }
}
static class Fix {
 static HarmonyMethod H(string method)=>new HarmonyMethod(typeof(Fix),method);
 public static void Install(Harmony h,Assembly a){
 var room=a.GetType("VELDDev.BackroomsRenewed.BackroomsManagement.Backrooms");
 var cell=a.GetType("VELDDev.BackroomsRenewed.Generation.CellBehaviour");
 h.Patch(AccessTools.Method(cell,"InitializeClientRpc"),postfix:H(nameof(Invalidate)));
 h.Patch(AccessTools.Method(room,"TwinkleRandomLightsClientRpc"),transpiler:H(nameof(Replace)));
 }
 static int generation;
 static void Invalidate(){unchecked{generation++;}}
 static IEnumerable<CodeInstruction> Replace(IEnumerable<CodeInstruction> instructions){
 var il=instructions.ToList();
 int i=il.FindIndex(v=>v.operand is FieldInfo f && f.Name=="Cells")-1;
 if(i<0||il[i].opcode!=System.Reflection.Emit.OpCodes.Ldarg_0||il.Last().opcode!=System.Reflection.Emit.OpCodes.Ret)throw new InvalidDataException();
 return il.Take(i+1).Concat(new[]{new CodeInstruction(System.Reflection.Emit.OpCodes.Call,AccessTools.Method(typeof(Fix),nameof(Flash))),il.Last()});
 }
 sealed class Index {public int revision=-1; public List<Cell> lights=new List<Cell>();}
 static readonly System.Runtime.CompilerServices.ConditionalWeakTable<Array,Index> cache=new System.Runtime.CompilerServices.ConditionalWeakTable<Array,Index>();
 struct Pulse {public Cell cell;public float duration;}
 static void Flash(Room room){
 var cells=room.Cells;
 if(cells==null)return;
 var index=cache.GetOrCreateValue(cells);
 if(index.revision!=generation){
 index.lights.Clear();
 foreach(var c in cells)if(c&&c.hasLightSource)index.lights.Add(c);
 index.revision=generation;
 }
 var curve=room.lightTwinkleLightCurve;
 var batch=new List<Pulse>(index.lights.Count/2);
 foreach(var c in index.lights){
 if(!c||UnityEngine.Random.Range(0f,100f)>=40f)continue;
 var duration=UnityEngine.Random.Range(1f,curve[curve.length-1].time);
 if(c.cellLightSource&&c.isActiveAndEnabled)batch.Add(new Pulse{cell=c,duration=duration});
 }
 if(batch.Count>0)room.StartCoroutine(Animate(batch,curve));
 }
 static System.Collections.IEnumerator Animate(List<Pulse> batch,AnimationCurve curve){
 float elapsed=0;
 while(batch.Count>0){
 float next=elapsed+Time.deltaTime;
 for(int i=batch.Count-1;i>=0;i--){
 var v=batch[i];var c=v.cell;
 if(c&&c.cellLightSource&&c.gameObject.activeInHierarchy){
 if(elapsed<v.duration){c.cellLightSource.intensity=curve.Evaluate(next/v.duration)*c.DefaultLightIntensity;continue;}
 c.cellLightSource.intensity=c.defaultLightState?c.DefaultLightIntensity:0f;
 }
 batch.RemoveAt(i);
 }
 elapsed=next;yield return null;
 }
 }
}}
