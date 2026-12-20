using System;
using System.Collections.Generic;
using System.Runtime.CompilerServices;
using System.Reflection.Emit;
using HarmonyLib;
using UnityEngine;
using UnityEngine.Rendering;
using ModelReplacement;
using ModelReplacement.AvatarBodyUpdater;

public sealed partial class Gameplay{
 sealed class Skin{
  public List<Renderer> renderers=new List<Renderer>(16);
  public int refresh=-1,frame=-1;
  public bool wasVisible; public HashSet<int> expanded=new HashSet<int>();
  public Vector3 last;
  public Bounds box; public Bounds[] boxes;
  // Keep the source materials per renderer. Only restore missing slots or a broken
  // shader, so transparent hair, visor and other intentional alpha remain intact.
  public Dictionary<Renderer,Material[]> source=new Dictionary<Renderer,Material[]>();
  public List<Material> scratch=new List<Material>();
  public void Repair(){
   foreach(var r in renderers){
    if(!(r is SkinnedMeshRenderer)||!r)continue;
    if(!source.TryGetValue(r,out var original)){source[r]=r.sharedMaterials;continue;}
    r.GetSharedMaterials(scratch);
    if(scratch.Count!=original.Length)continue;
    bool repair=false;
    for(int i=0;i<scratch.Count;i++){
     var mat=scratch[i];var good=original[i];
     if(good&&good.shader&&good.shader.isSupported&&(!mat||!mat.shader||!mat.shader.isSupported||mat.shader.name=="Hidden/InternalErrorShader")){
      scratch[i]=good;repair=true;
     }
    }
    if(repair)r.SetSharedMaterials(scratch);
   }
  }
  public void Ensure(GameObject model){
   if(Time.frameCount<refresh)return;
   model.GetComponentsInChildren(true,renderers);
   Repair();refresh=Time.frameCount+120+(model.GetInstanceID()&31);
  }
 }
 static readonly ConditionalWeakTable<GameObject,Skin> skins=new ConditionalWeakTable<GameObject,Skin>();
 static void InstallModels(){
  var body=typeof(BodyReplacementBase);
  Bind(typeof(ViewStateManager),"SetAvatarLayers",nameof(Layers));
  Bind(typeof(AvatarUpdater),"UpdateModel",nameof(Animate));
  try{
   h.Patch(AccessTools.DeclaredMethod(body,"LateUpdate"),transpiler:new HarmonyMethod(typeof(Gameplay),nameof(SafeDeadBody)));
   var bounds=AccessTools.DeclaredMethod(body,"GetBounds");
   h.Patch(bounds,prefix:new HarmonyMethod(typeof(Gameplay),nameof(BoundsCached)){priority=Priority.First});

  }catch(Exception e){log.LogWarning(e.Message);}
 }
 System.Collections.IEnumerator Start(){
  yield return null;
  var bounds=AccessTools.DeclaredMethod(typeof(BodyReplacementBase),"GetBounds");
  var info=Harmony.GetPatchInfo(bounds);
  if(info==null||!System.Linq.Enumerable.Contains(info.Owners,"celestix.gameplay"))yield break;
  foreach(var patch in info.Prefixes)
   if(patch.owner=="celestix.parallelcore"&&patch.PatchMethod.Name=="BoundsFast")h.Unpatch(bounds,patch.PatchMethod);
 }
 static GameObject BodyObject(DeadBodyInfo body)=>body?body.gameObject:null;
 static IEnumerable<CodeInstruction> SafeDeadBody(IEnumerable<CodeInstruction> instructions){
  var list=new List<CodeInstruction>(instructions);
  for(int i=1;i<list.Count;i++){
   if(list[i-1].operand is System.Reflection.FieldInfo f&&f.FieldType==typeof(DeadBodyInfo)&&
      list[i].operand is System.Reflection.MethodInfo m&&m.Name=="get_gameObject"){
    list[i].opcode=OpCodes.Call;list[i].operand=AccessTools.Method(typeof(Gameplay),nameof(BodyObject));break;
   }
  }
  return list;
 }
 static bool Animate(GameObject ___replacement){
  if(!___replacement)return true;
  if(!___replacement.activeInHierarchy)return false;
  var cam=StartOfRound.Instance?.activeCamera;
  if(!cam)return true;
  float d=(cam.transform.position-___replacement.transform.position).sqrMagnitude;
  int step=d>2500?4:d>625?2:1;
  return step==1||(Time.frameCount+(___replacement.GetInstanceID()&255))%step==0;
 }
 static bool Layers(ViewStateManager __instance,int __0,ShadowCastingMode __1){
  var body=__instance.GetComponent<BodyReplacementBase>();
  if(!body||!body.replacementModel)return true;
  var model=body.replacementModel;
  var cache=skins.GetOrCreateValue(model);
  cache.Ensure(model);
  var player=body.controller;
  bool remote=player&&player.isPlayerControlled&&!player.isPlayerDead&&!__instance.localPlayer&&__0==__instance.VisibleLayer;
  foreach(var r in cache.renderers){
   if(!r)continue;
   if(r.shadowCastingMode!=__1)r.shadowCastingMode=__1;
   if(r.gameObject.layer!=__0)r.gameObject.layer=__0;
   if(remote&&!cache.wasVisible&&r is SkinnedMeshRenderer sm&&sm.sharedMesh&&cache.expanded.Add(sm.GetInstanceID())){
    var b=sm.localBounds;
    if(b.size.sqrMagnitude<.00001f)b=sm.sharedMesh.bounds;
    if(b.extents.magnitude>0){
     var pad=Vector3.one*(b.extents.magnitude*1.35f);sm.updateWhenOffscreen=false;
     b.extents=Vector3.Max(b.extents,pad);sm.localBounds=b;
    }
    sm.allowOcclusionWhenDynamic=false;
   }
  }
  cache.wasVisible=remote;
  return false;
 }
 static bool BoundsCached(GameObject __0,ref Bounds __result){
  if(!__0)return true;
  var c=skins.GetOrCreateValue(__0);
  c.Ensure(__0);
  var pos=__0.transform.position;
  if(c.frame<0||Time.frameCount-c.frame>=4){
   if(!Merge31(c)){bool any=false;
   foreach(var r in c.renderers){
    if(!(r is SkinnedMeshRenderer)||!r||!r.gameObject.activeInHierarchy)continue;
    if(!any)c.box=r.bounds;else c.box.Encapsulate(r.bounds);
    any=true;
   }
   if(!any)return true;}
   c.last=pos;c.frame=Time.frameCount;
  }
  __result=c.box;__result.center+=pos-c.last;
  return false;
 }
}




