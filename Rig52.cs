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
  var target=AccessTools.Field(renderer.DeclaringType,"replacementAnimator");
  if(target==null||target.FieldType!=typeof(Animator))return il;
  var done=generator.DefineLabel();il[end+1].labels.Add(done);
  il.InsertRange(bones-2,new[]{
    new CodeInstruction(OpCodes.Ldarg_0),new CodeInstruction(OpCodes.Ldarg_0),
    new CodeInstruction(OpCodes.Ldfld,renderer),new CodeInstruction(OpCodes.Ldarg_0),
    new CodeInstruction(OpCodes.Ldfld,target),
    new CodeInstruction(OpCodes.Call,AccessTools.Method(typeof(Rig52),nameof(Rig52.Apply))),
    new CodeInstruction(OpCodes.Brtrue,done)});
  return il;
 }
 static class Rig52 {
  sealed class Cache {
   internal Animator animator;
   internal Avatar avatar;
   internal SkinnedMeshRenderer source;
   internal Mesh mesh;
   internal Transform[] from,to;
   internal RotationOffset[] adjust;
   internal Quaternion[] input,offset,output;
   internal int n,refresh;
   internal void Populate(object self,SkinnedMeshRenderer renderer,Animator target){
    var all=renderer.bones;
    if(from==null||all.Length!=from.Length){
     int k=all.Length;
     from=new Transform[k];to=new Transform[k];adjust=new RotationOffset[k];
     input=new Quaternion[k];offset=new Quaternion[k];output=new Quaternion[k];
    }else{
     Array.Clear(from,0,n);Array.Clear(to,0,n);Array.Clear(adjust,0,n);
    }
    n=0;
    foreach(var bone in all){
     if(!bone)continue;
     var dest=self is AvatarUpdater user?user.GetAvatarTransformFromBoneName(bone.name):
      ((MaskedAvatarUpdater)self).GetAvatarTransformFromBoneName(bone.name);
     if(!dest)continue;
     from[n]=bone;to[n]=dest;adjust[n]=dest.GetComponent<RotationOffset>();n++;
    }
    animator=target;avatar=target.avatar;source=renderer;mesh=renderer.sharedMesh;
    refresh=Time.frameCount+240+(renderer.GetInstanceID()&63);
   }
  }
  static readonly ConditionalWeakTable<object,Cache> rigs=new ConditionalWeakTable<object,Cache>();
  static Cache Make(object self)=>new Cache();
  static readonly ConditionalWeakTable<object,Cache>.CreateValueCallback create=Make;
  internal static unsafe bool Apply(object self,SkinnedMeshRenderer source,Animator target){
   if(pose==null||!source||!target)return false;
   try{
    var c=rigs.GetValue(self,create);
    if(c.source!=source||c.animator!=target||target.avatar!=c.avatar||source.sharedMesh!=c.mesh||Time.frameCount>=c.refresh)
     c.Populate(self,source,target);
    if(c.n==0)return false;
    for(int i=0;i<c.n;i++){
     if(!c.from[i]||!c.to[i]){c.refresh=0;return false;}
     c.input[i]=c.from[i].rotation;
     c.offset[i]=c.adjust[i]?c.adjust[i].offset:Quaternion.identity;
    }
    fixed(Quaternion* a=c.input,b=c.offset,d=c.output)
     if(pose((IntPtr)a,(IntPtr)b,(IntPtr)d,(UIntPtr)(uint)c.n)!=c.n)return false;
    for(int i=0;i<c.n;i++)c.to[i].rotation=c.output[i];
    return true;
   }catch(Exception){rigs.Remove(self);return false;}
  }
 }
}
