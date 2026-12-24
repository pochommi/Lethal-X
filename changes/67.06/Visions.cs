using System;
using System.Collections.Generic;
using GameNetcodeStuff;
using HarmonyLib;
using ModelReplacement;
using ModelReplacement.AvatarBodyUpdater;
using UnityEngine;

public sealed partial class Gameplay {
 static void DressFigure(PlayerControllerB __0,GameObject __result,SkinnedMeshRenderer __3){
  if(!__result||!__0||!__3)return;
  var body=__0.GetComponent<BodyReplacementBase>();
  if(!body||!body.isActiveAndEnabled||!body.replacementModel||body.avatar==null)return;
  var skin=__result.AddComponent<VisionSkin>();
  try{skin.Build(__3,body);}
  catch(Exception e){skin.Clear();log.LogWarning("Unconfirmed skin: "+e.Message);}
 }
 static void InstallVisions(){
  var director=AccessTools.TypeByName("Unconfirmed.Director");
  if(director!=null)Bind(director,"BuildPlayerClone",null,nameof(DressFigure));
  try{
   var type=AccessTools.TypeByName("InsanityRemastered.Hallucinations.PlayerHallucination");
   if(type==null)return;
   h.Patch(AccessTools.DeclaredMethod(type,"SetSuit"),prefix:new HarmonyMethod(typeof(Gameplay),nameof(DressVision)));
   log.LogInfo("LX57 teammate visions enabled");
  }catch(Exception e){log.LogWarning("LX57 "+e);}
 }
 static bool DressVision(Component __instance,ref int __0){
  VisionSkin skin=null;
  try{
   var round=StartOfRound.Instance;
   if(!round||!__instance.gameObject.activeInHierarchy)return true;
   var local=round.localPlayerController;
   if(!local)return true;
   var choices=new List<PlayerControllerB>();
   foreach(var p in round.allPlayerScripts)
    if(p && VisionSkin.Eligible(p==local,p.isPlayerControlled,p.isPlayerDead))choices.Add(p);
   if(choices.Count==0)return true;
   var source=choices[UnityEngine.Random.Range(0,choices.Count)];
   __0=source.currentSuitID;
   var target=__instance.GetComponentInChildren<SkinnedMeshRenderer>();
   if(!target)return true;
   var body=source.GetComponent<BodyReplacementBase>();
   if(body&&body.isActiveAndEnabled&&body.replacementModel&&body.avatar!=null){
    skin=__instance.GetComponent<VisionSkin>()??__instance.gameObject.AddComponent<VisionSkin>();
    skin.Build(target,body);
    log.LogInfo("LX57 replacement suit="+__0);
    return false;
   }
   if(source.thisPlayerModel && source.thisPlayerModel.sharedMaterial){
    target.sharedMaterial=source.thisPlayerModel.sharedMaterial;
    log.LogInfo("LX57 standard suit="+__0);
    return false;
   }
  }catch(Exception e){
   if(skin)skin.Clear();
   log.LogWarning("LX57 using suit material: "+e.Message);
  }
  return true;
 }
}

// Copy only the visual skeleton and renderers. No networking, scripts, cameras or colliders.
[DefaultExecutionOrder(500)]
public sealed class VisionSkin:MonoBehaviour {
 internal static bool Eligible(bool self,bool controlled,bool dead)=>!self && controlled && !dead;
 struct Joint { public Transform from,to; public Quaternion offset; }
 readonly List<Joint> joints=new List<Joint>();
 GameObject root;
 SkinnedMeshRenderer original;
 Transform hips,anchor,foot,playerFoot;
 Vector3 offset;
 bool wasEnabled;
 Animator animator;
 AnimatorCullingMode oldMode;
 internal void Build(SkinnedMeshRenderer target,BodyReplacementBase body){
  Clear();
  var model=body.replacementModel;
  root=new GameObject("Crew vision");
  root.SetActive(false);
  root.transform.SetParent(transform,false);
  var scale=model.transform.lossyScale;
  var parentScale=transform.lossyScale;
  root.transform.localScale=new Vector3(scale.x/parentScale.x,scale.y/parentScale.y,scale.z/parentScale.z);
  var state=body.GetComponent<ViewStateManager>();
  int layer=state?state.VisibleLayer:target.gameObject.layer;
  var copies=new Dictionary<Transform,Transform>{{model.transform,root.transform}};
  Transform Copy(Transform src){
   if(!src)return null;
   if(copies.TryGetValue(src,out var copy))return copy;
   if(!src.IsChildOf(model.transform))throw new InvalidOperationException("external bone");
   var parent=Copy(src.parent);
   copy=new GameObject(src.name).transform;
   copy.SetParent(parent,false);
   copy.localPosition=src.localPosition;copy.localRotation=src.localRotation;copy.localScale=src.localScale;
   copy.gameObject.layer=layer;
   copies.Add(src,copy);
   return copy;
  }
  int meshes=0;
  foreach(var src in model.GetComponentsInChildren<SkinnedMeshRenderer>(true)){
   if(!src.enabled||!src.sharedMesh||!src.gameObject.activeSelf)continue;
   var dst=Copy(src.transform).gameObject.AddComponent<SkinnedMeshRenderer>();
   dst.sharedMesh=src.sharedMesh;dst.sharedMaterials=src.sharedMaterials;
   dst.rootBone=Copy(src.rootBone);dst.bones=Array.ConvertAll(src.bones,Copy);
   dst.updateWhenOffscreen=true;
   for(int i=0;i<src.sharedMesh.blendShapeCount;i++)dst.SetBlendShapeWeight(i,src.GetBlendShapeWeight(i));
   meshes++;
  }
  foreach(var src in model.GetComponentsInChildren<MeshRenderer>(true)){
   if(!src.enabled||!src.gameObject.activeSelf||!src.TryGetComponent<MeshFilter>(out var filter)||!filter.sharedMesh)continue;
   var go=Copy(src.transform).gameObject;
   go.AddComponent<MeshFilter>().sharedMesh=filter.sharedMesh;
   go.AddComponent<MeshRenderer>().sharedMaterials=src.sharedMaterials;
  }
  foreach(var bone in target.bones){
   if(!bone)continue;
   var mapped=body.avatar.GetAvatarTransformFromBoneName(bone.name);
   if(!mapped)continue;
   var dest=Copy(mapped);
   var correction=mapped.GetComponent<RotationOffset>();
   joints.Add(new Joint{from=bone,to=dest,offset=correction?correction.offset:Quaternion.identity});
   if(bone.name=="foot.L" && body.GetType().FullName=="CelestiX.Wardrobe.Orbit"){foot=dest;playerFoot=bone;}
   if(bone.name=="spine"){anchor=bone;hips=dest;}
  }
  if(!hips||meshes==0||joints.Count<8)throw new InvalidOperationException("incompatible rig");
  var builder=model.GetComponent<OffsetBuilder>();
  offset=builder?builder.rootPositionOffset:Vector3.zero;
  original=target;wasEnabled=target.enabled;
  root.layer=layer;
  animator=GetComponentInChildren<Animator>();
  if(animator){oldMode=animator.cullingMode;animator.cullingMode=AnimatorCullingMode.AlwaysAnimate;}
  LateUpdate();
  root.SetActive(true);target.enabled=false;
 }
 void LateUpdate(){
  if(!root||!original)return;
  var pose=original.transform;
  root.transform.SetPositionAndRotation(pose.position,pose.rotation);
  hips.position=anchor.position+anchor.TransformVector(offset);
  foreach(var joint in joints)joint.to.rotation=joint.from.rotation*joint.offset;
  if(foot&&playerFoot)hips.position+=Vector3.up*(playerFoot.position.y+.007f-foot.position.y);
  if(original.enabled)original.enabled=false;
 }
 void OnDisable()=>Clear();
 internal void Clear(){
  if(animator)animator.cullingMode=oldMode;
  animator=null;
  if(original)original.enabled=wasEnabled;
  if(root){root.SetActive(false);Destroy(root);}
  root=null;original=null;anchor=null;hips=null;foot=playerFoot=null;joints.Clear();
 }
}


