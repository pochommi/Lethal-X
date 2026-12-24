using System;
using System.Collections.Generic;
using System.Runtime.CompilerServices;
using ModelReplacement.AvatarBodyUpdater;
using UnityEngine;

public sealed partial class Gameplay {
 struct Link59 { public Transform from,to; public RotationOffset correction; }
 sealed class Pose59 {
  public GameObject model;
  public SkinnedMeshRenderer source;
  public Mesh mesh;
  public Transform spine,hips;
  public Link59[] links;
  public bool disabled;
 }
 static readonly ConditionalWeakTable<AvatarUpdater,Pose59> poses59=new ConditionalWeakTable<AvatarUpdater,Pose59>();
 static bool ApplyPose(AvatarUpdater avatar,GameObject model,SkinnedMeshRenderer source,Vector3 offset){
  if(!source)return false;
  var type=avatar.GetType();
  if(type!=typeof(AvatarUpdater)&&type.FullName!="CelestiX.Wardrobe.Orbit+PawUpdater")return false;
  var pose=poses59.GetOrCreateValue(avatar);
  try{
   if(pose.model!=model||pose.source!=source||pose.mesh!=source.sharedMesh){
    pose.model=model;pose.source=source;pose.mesh=source.sharedMesh;
    pose.disabled=true;
    pose.spine=avatar.GetPlayerTransformFromBoneName("spine");
    pose.hips=avatar.GetAvatarTransformFromBoneName("spine");
    if(!pose.spine||!pose.hips)return false;
    var list=new List<Link59>();
    foreach(var bone in source.bones){
     if(!bone)continue;
     var dest=avatar.GetAvatarTransformFromBoneName(bone.name);
     if(dest)list.Add(new Link59{from=bone,to=dest,correction=dest.GetComponent<RotationOffset>()});
    }
    pose.links=list.ToArray();pose.disabled=pose.links.Length==0;
   }
   if(pose.disabled)return false;
   var t=source.transform;
   model.transform.SetPositionAndRotation(t.position,t.rotation);
   pose.hips.position=pose.spine.position+pose.spine.TransformVector(offset);
   foreach(var link in pose.links){
    var rotation=link.from.rotation;
    link.to.rotation=link.correction?rotation*link.correction.offset:rotation;
   }
   return true;
  }catch(Exception e){
   pose.disabled=true;
   log.LogWarning("LX59 using original avatar update: "+e.Message);
   return false;
  }
 }
}
