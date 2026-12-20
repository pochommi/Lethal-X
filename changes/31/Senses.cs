using System;
using System.Collections.Generic;
using System.Reflection;
using System.Reflection.Emit;
using System.Runtime.InteropServices;
using HarmonyLib;
using BepInEx;
using UnityEngine;

[BepInDependency("qwbarch.Mirage.Core",BepInDependency.DependencyFlags.SoftDependency)]
[BepInDependency("local.paranoiamod",BepInDependency.DependencyFlags.SoftDependency)]
public sealed partial class Gameplay {
 [UnmanagedFunctionPointer(CallingConvention.Cdecl)]
 delegate int PcmBatch(IntPtr bytes,IntPtr samples,int n);
 [UnmanagedFunctionPointer(CallingConvention.Cdecl)]
 delegate int TriangleBatch(IntPtr verts,int nv,IntPtr indices,int ni,float x,float y,float z);
 static PcmBatch pcmBatch;
 static TriangleBatch triangleBatch;

 static void InstallSenses(IntPtr lib){
  try{
   var type=AccessTools.TypeByName("Mirage.Core.Audio.PCM");
   if(type!=null&&type.Module.ModuleVersionId.ToString()=="fd784601-300d-b445-3f65-ff01fd602517"){
    pcmBatch=(PcmBatch)Marshal.GetDelegateForFunctionPointer(GetProcAddress(lib,"lx_pcm16_f32"),typeof(PcmBatch));
    h.Patch(AccessTools.DeclaredMethod(type,"fromPcmData"),transpiler:new HarmonyMethod(typeof(Gameplay),nameof(PcmPatch)));
   }else log?.LogWarning("LXSENSE Mirage.Core version mismatch or unavailable");
  }catch(Exception e){log?.LogWarning("LXSENSE PCM fallback "+e.Message);}
  try{
   var type=AccessTools.TypeByName("ParanoiaMod.DoorGaslight");
   if(type!=null&&type.Module.ModuleVersionId.ToString()=="f509b23d-14f7-488e-a5fb-06c28bedd4d6"){
    triangleBatch=(TriangleBatch)Marshal.GetDelegateForFunctionPointer(GetProcAddress(lib,"lx_door_triangles"),typeof(TriangleBatch));
    h.Patch(AccessTools.DeclaredMethod(type,"ResolveTriangle"),transpiler:new HarmonyMethod(typeof(Gameplay),nameof(TrianglePatch)));
   }else log?.LogWarning("LXSENSE Paranoia version mismatch or unavailable");
  }catch(Exception e){log?.LogWarning("LXSENSE triangles fallback "+e.Message);}
 }

 // Preserve Mirage's buffer pool, sample count, timestamps and packet processing.
 // On unsupported inputs execute the original decoder conversion.
 static unsafe bool PcmFill(byte[] data,float[] output,int count){
  if(count<64||data==null||output==null||count>data.Length/2||count>output.Length)return false;
  fixed(byte* src=data)fixed(float* dst=output)
    return pcmBatch((IntPtr)src,(IntPtr)dst,count)==count;
 }
 static IEnumerable<CodeInstruction> PcmPatch(IEnumerable<CodeInstruction> instructions,ILGenerator generator){
  var il=new List<CodeInstruction>(instructions);
  int store=il.FindIndex(i=>i.opcode==OpCodes.Stloc_1);
  int src=il.FindIndex(i=>i.opcode==OpCodes.Ldfld&&i.operand is FieldInfo field&&field.Name=="data@"&&field.FieldType==typeof(byte[]));
  int end=il.FindLastIndex(i=>i.opcode==OpCodes.Newobj)-2;
  if(store<1||src<=store||src>=end||end+2>=il.Count||il[end].opcode!=OpCodes.Ldloc_1||il[end+1].opcode!=OpCodes.Ldloc_0||
    !(il[store-1].operand is MethodInfo rent)||rent.Name!="Rent"||
    (il[src-1].opcode!=OpCodes.Ldarga_S&&il[src-1].opcode!=OpCodes.Ldarga)){
   log?.LogWarning("LXSENSE PCM IL skipped");return il;
  }
  var done=generator.DefineLabel();
  il[end].labels.Add(done);
  il.InsertRange(store+1,new[]{
    new CodeInstruction(il[src-1].opcode,il[src-1].operand),
    new CodeInstruction(OpCodes.Ldfld,il[src].operand),
    new CodeInstruction(OpCodes.Ldloc_1),new CodeInstruction(OpCodes.Ldloc_0),
    new CodeInstruction(OpCodes.Call,typeof(Gameplay).GetMethod(nameof(PcmFill),BindingFlags.NonPublic|BindingFlags.Static)),
    new CodeInstruction(OpCodes.Brtrue,done)});
  log?.LogInfo("LXSENSE Mirage PCM16 -> float Rust");return il;
 }

 static unsafe int TriangleStart(Vector3 p,Vector3[] verts,int[] tris){
  if(verts==null||tris==null||tris.Length<96)return 0;
  fixed(Vector3* v=verts)fixed(int* t=tris)
   return triangleBatch((IntPtr)v,verts.Length,(IntPtr)t,tris.Length,p.x,p.y,p.z);
 }
 // Only accelerate fallback traversal. Keep Unity's first hit check, validation
 // of the resulting triangle and failure strings in the original method.
 static IEnumerable<CodeInstruction> TrianglePatch(IEnumerable<CodeInstruction> instructions){
  var il=new List<CodeInstruction>(instructions);
  int call=il.FindLastIndex(i=>i.operand is MethodInfo m&&m.Name=="PointInTriangle");
  int init=call-7;
  if(init<1||il[init-1].opcode!=OpCodes.Ret||il[init].opcode!=OpCodes.Ldc_I4_0||
    il[call-4].opcode!=OpCodes.Ldloc_3||il[call-3].opcode!=OpCodes.Ldarg_2||
    il[call-2].opcode!=OpCodes.Ldind_Ref){
   log?.LogWarning("LXSENSE triangle IL skipped");return il;
  }
  var data=((MethodInfo)il[call].operand).GetParameters()[1].ParameterType;
  var v=data.GetField("Verts",BindingFlags.Public|BindingFlags.NonPublic|BindingFlags.Instance);
  var t=data.GetField("Tris",BindingFlags.Public|BindingFlags.NonPublic|BindingFlags.Instance);
  if(v?.FieldType!=typeof(Vector3[])||t?.FieldType!=typeof(int[]))return il;
  // All original jumps target this instruction, leave labels in place.
  il[init].opcode=OpCodes.Ldloc_3;
  il.InsertRange(init+1,new[]{
   new CodeInstruction(OpCodes.Ldarg_2),new CodeInstruction(OpCodes.Ldind_Ref),new CodeInstruction(OpCodes.Ldfld,v),
   new CodeInstruction(OpCodes.Ldarg_2),new CodeInstruction(OpCodes.Ldind_Ref),new CodeInstruction(OpCodes.Ldfld,t),
   new CodeInstruction(OpCodes.Call,typeof(Gameplay).GetMethod(nameof(TriangleStart),BindingFlags.NonPublic|BindingFlags.Static))});
  log?.LogInfo("LXSENSE Paranoia mesh fallback Rust");return il;
 }
}


