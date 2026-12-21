using System;
using System.Collections.Generic;
using System.Reflection;
using System.Reflection.Emit;
using System.Runtime.CompilerServices;
using System.Runtime.InteropServices;
using ModelReplacement.AvatarBodyUpdater;
using ModelReplacement.Scripts.Enemies;
using HarmonyLib;
using UnityEngine;

public sealed partial class ParallelCore {
 [UnmanagedFunctionPointer(CallingConvention.Cdecl)] delegate int Pose(IntPtr src,IntPtr offsets,IntPtr dst,UIntPtr count);
 static Pose pose;
 // Patch only the audited bone loop. Keep root motion, IK and item handling in the mod.
 static IEnumerable<CodeInstruction> RigLoop(IEnumerable<CodeInstruction> instructions,ILGenerator generator){
  var il=new List<CodeInstruction>(instructions);
  int bones=il.FindIndex(x=>x.operand is MethodInfo m&&m.Name=="get_bones");
  if(bones<2||il[bones-2].opcode!=OpCodes.Ldarg_0||!(il[bones-1].operand is FieldInfo renderer))return il;
  int end=il.FindIndex(bones,x=>x.opcode==OpCodes.Blt_S||x.opcode==OpCodes.Blt);
  if(end<bones||end+1>=il.Count)return il;
  var target=renderer.DeclaringType.GetField("replacementAnimator",BindingFlags.Public|BindingFlags.NonPublic|BindingFlags.Instance);
  if(target==null||target.FieldType!=typeof(Animator))return il;
  var done=generator.DefineLabel();il[end+1].labels.Add(done);
  il.InsertRange(bones-2,new[]{
    new CodeInstruction(OpCodes.Ldarg_0),new CodeInstruction(OpCodes.Ldarg_0),
    new CodeInstruction(OpCodes.Ldfld,renderer),new CodeInstruction(OpCodes.Ldarg_0),
    new CodeInstruction(OpCodes.Ldfld,target),
    new CodeInstruction(OpCodes.Call,typeof(Rig52).GetMethod(nameof(Rig52.Apply),BindingFlags.Static|BindingFlags.NonPublic)),
    new CodeInstruction(OpCodes.Brtrue,done)});
  // The original root-motion prologue (or masked epilogue) performs a second
  // bones[] allocation and a LINQ search for "spine" even after the pose patch.
  // Change only this audited site. Keep labels on the original instance load.
  int spine=il.FindIndex(x=>x.opcode==OpCodes.Call&&x.operand is MethodInfo m&&
    m.Name=="GetPlayerTransformFromBoneName"&&m.DeclaringType==renderer.DeclaringType&&
    m.GetParameters().Length==1&&m.GetParameters()[0].ParameterType==typeof(string)&&m.ReturnType==typeof(Transform));
  if(spine>=2&&il[spine-2].opcode==OpCodes.Ldarg_0&&il[spine-1].opcode==OpCodes.Ldstr&&
      (string)il[spine-1].operand=="spine"&&il[spine].labels.Count==0&&il[spine].blocks.Count==0){
   il[spine].operand=typeof(Rig52).GetMethod(nameof(Rig52.Spine),BindingFlags.Static|BindingFlags.NonPublic);
   il.InsertRange(spine,new[]{new CodeInstruction(OpCodes.Ldarg_0),new CodeInstruction(OpCodes.Ldfld,renderer)});
  }
  return il;
 }
 static class Rig52 {
  sealed class Cache {
   internal Transform spine;
   internal SkinnedMeshRenderer spineSource;
   internal Mesh spineMesh;
   internal int spineExpiry;
   internal Animator animator;
   internal Avatar avatar;
   internal SkinnedMeshRenderer source;
   internal Mesh mesh;
   internal Transform[] from,to;
   internal RotationOffset[] adjust;
   internal Quaternion[] input,offset,output;
   internal int n,refresh,adjustCount; internal int[] adjusted;
   internal void Populate(object self,SkinnedMeshRenderer renderer,Animator target){
    var all=renderer.bones;
    if(from==null||all.Length!=from.Length){
     int k=all.Length;
     adjusted=new int[k];from=new Transform[k];to=new Transform[k];adjust=new RotationOffset[k];
     input=new Quaternion[k];offset=new Quaternion[k];output=new Quaternion[k];
    }else{
     Array.Clear(from,0,n);Array.Clear(to,0,n);Array.Clear(adjust,0,n);
    }
    n=0;adjustCount=0;
    foreach(var bone in all){
     if(!bone)continue;
     var dest=self is AvatarUpdater user?user.GetAvatarTransformFromBoneName(bone.name):
      ((MaskedAvatarUpdater)self).GetAvatarTransformFromBoneName(bone.name);
     if(!dest)continue;
     from[n]=bone;to[n]=dest;adjust[n]=dest.GetComponent<RotationOffset>();offset[n]=Quaternion.identity;if(adjust[n])adjusted[adjustCount++]=n;n++;
    }
    animator=target;avatar=target.avatar;source=renderer;mesh=renderer.sharedMesh;
    refresh=Time.frameCount+240+(renderer.GetInstanceID()&63);
   }
  }
  static readonly ConditionalWeakTable<object,Cache> rigs=new ConditionalWeakTable<object,Cache>();
  static Cache Make(object self)=>new Cache();
  static readonly ConditionalWeakTable<object,Cache>.CreateValueCallback create=Make;
  internal static Transform Spine(object self,string name,SkinnedMeshRenderer source){
   var c=rigs.GetValue(self,create);
   int f=Time.frameCount;
   if(c.spineSource==source&&f<c.spineExpiry&&c.spine&&source&&source.sharedMesh==c.spineMesh)
    return c.spine;
   var result=self is AvatarUpdater user?user.GetPlayerTransformFromBoneName(name):
    ((MaskedAvatarUpdater)self).GetPlayerTransformFromBoneName(name);
   if(result&&source){
    c.spine=result;c.spineSource=source;c.spineMesh=source.sharedMesh;
    c.spineExpiry=f+120+(source.GetInstanceID()&31);
   }else c.spine=null;
   return result;
  }
  internal static unsafe bool Apply(object self,SkinnedMeshRenderer source,Animator target){
   if(pose==null||!source||!target)return false;
   try{
    var c=rigs.GetValue(self,create);
    if(c.source!=source||c.animator!=target||target.avatar!=c.avatar||source.sharedMesh!=c.mesh||Time.frameCount>=c.refresh)
     c.Populate(self,source,target);
    if(c.n==0)return false;
    // Accessing a destroyed source throws into the original-loop fallback below.
    // Validate destinations before writes, then refresh only real offset components.
    for(int i=0;i<c.n;i++){
     if(!c.to[i]){c.refresh=0;return false;}
     c.input[i]=c.from[i].rotation;
    }
    for(int k=0;k<c.adjustCount;k++){
     int i=c.adjusted[k];
     c.offset[i]=c.adjust[i]?c.adjust[i].offset:Quaternion.identity;
    }
    if(c.adjustCount==0){
     for(int i=0;i<c.n;i++)c.to[i].rotation=c.input[i];
     return true;
    }
    fixed(Quaternion* a=c.input,b=c.offset,d=c.output)
     if(pose((IntPtr)a,(IntPtr)b,(IntPtr)d,(UIntPtr)(uint)c.n)!=c.n)return false;
    for(int i=0;i<c.n;i++)c.to[i].rotation=c.output[i];
    return true;
   }catch(Exception){rigs.Remove(self);return false;}
  }
 }
}


