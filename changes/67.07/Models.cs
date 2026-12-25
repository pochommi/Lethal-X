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
  public int layer=-1,verifyLayer;
  public ShadowCastingMode shadows;
  public List<Renderer> renderers=new List<Renderer>(16);
  public int refresh=-1,frame=-1;
  public bool tracked;
  public int seen;
  public BodyReplacementBase body;
  public GameObject model;
  public readonly List<SkinnedMeshRenderer> manual=new List<SkinnedMeshRenderer>();
  public bool warned;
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
   layer=-1;model.GetComponentsInChildren(true,renderers);
   Repair();refresh=Time.frameCount+120+(model.GetInstanceID()&31);
  }
 }
 static readonly ConditionalWeakTable<GameObject,Skin> skins=new ConditionalWeakTable<GameObject,Skin>();
 static void InstallModels(){
  RenderPipelineManager.beginContextRendering+=CheckRemoteSkins;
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
  AfterLoad58();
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
 static bool Animate(AvatarUpdater __instance,GameObject ___replacement,SkinnedMeshRenderer ___playerModelRenderer,Vector3 ___rootPositionOffset){
  if(!___replacement)return true;
  if(!___replacement.activeInHierarchy)return false;
  return !ApplyPose(__instance,___replacement,___playerModelRenderer,___rootPositionOffset);
 }
 static bool Layers(ViewStateManager __instance,int __0,ShadowCastingMode __1){
  var body=__instance.GetComponent<BodyReplacementBase>();
  if(!body||!body.replacementModel)return true;
  var model=body.replacementModel;
  var cache=skins.GetOrCreateValue(model);
  cache.Ensure(model);
  var player=body.controller;
  bool remote=player&&player.isPlayerControlled&&!player.isPlayerDead&&!__instance.localPlayer&&__0==__instance.VisibleLayer;
  // Keep the per-camera visibility and bounds checks live. Amortize unchanged layer audits.
  int now=Time.frameCount;
  if(cache.layer==__0&&cache.shadows==__1&&cache.tracked==remote&&now<cache.verifyLayer&&
     (!remote||cache.body==body)){
   if(remote)cache.seen=now;
   return false;
  }
  cache.layer=__0;cache.shadows=__1;cache.verifyLayer=now+4;
  foreach(var r in cache.renderers){
   if(!r)continue;
   if(r.shadowCastingMode!=__1)r.shadowCastingMode=__1;
   if(r.gameObject.layer!=__0)r.gameObject.layer=__0;
   if(remote&&r is SkinnedMeshRenderer sm&&sm.sharedMesh){
    // A replacement is bound before its final world pose. Never freeze that first box.
    if(!sm.updateWhenOffscreen){
     sm.ResetLocalBounds();
     sm.updateWhenOffscreen=true;
    }
    if(sm.allowOcclusionWhenDynamic)sm.allowOcclusionWhenDynamic=false;
   }
  }
  if(remote){
   cache.model=model;cache.body=body;cache.seen=Time.frameCount;
   if(!cache.tracked){remotes.Add(cache);cache.tracked=true;}
  }else if(cache.tracked)Forget(cache);
  return false;
 }
 static readonly List<Skin> remotes=new List<Skin>();
 static void RestoreBoxes(Skin c){
  foreach(var sm in c.manual)if(sm)sm.ResetBounds();
  c.manual.Clear();
 }
 static void Forget(Skin c){
  RestoreBoxes(c);remotes.Remove(c);c.tracked=false;c.body=null;c.model=null;c.frame=-1;
 }
 void OnDestroy(){
  RenderPipelineManager.beginContextRendering-=CheckRemoteSkins;
  while(remotes.Count!=0)Forget(remotes[remotes.Count-1]);
 }
 static void CheckRemoteSkins(ScriptableRenderContext context,List<Camera> cameras){
  // After LateUpdate and suit-specific cloth deformation, before camera culling.
  // World-space overrides are temporary; let Unity retry the actual bone bounds each frame.
  for(int i=remotes.Count-1;i>=0;i--){
   var c=remotes[i];
   var player=c.body?c.body.controller:null;
   if(!player||!player.isPlayerControlled||player.isPlayerDead||!c.model||
      !c.body.isActiveAndEnabled||c.body.replacementModel!=c.model||!c.model.activeInHierarchy||
      c.seen!=Time.frameCount||!GameNetworkManager.Instance||GameNetworkManager.Instance.localPlayerController==player){
    Forget(c);continue;
   }
   RestoreBoxes(c);
   var center=player.transform.position+Vector3.up*.95f;
   foreach(var r in c.renderers){
    if(!r||!(r is SkinnedMeshRenderer sm)||!sm.enabled||!sm.gameObject.activeInHierarchy||!sm.sharedMesh)continue;
    var box=sm.bounds;
    if(!NeedsAnchor(box,center))continue;
    sm.ResetBounds();sm.ResetLocalBounds();sm.updateWhenOffscreen=true;
    if(!NeedsAnchor(sm.bounds,center))continue;
    sm.bounds=new Bounds(center,new Vector3(3.6f,4f,3.6f));
    c.manual.Add(sm);c.frame=-1;
    if(!c.warned){log.LogInfo("LXSKIN repaired displaced remote bounds distance="+(box.center-center).magnitude);c.warned=true;}
   }
  }
 }
 static bool NeedsAnchor(Bounds box,Vector3 center){
  float d=(box.center-center).sqrMagnitude;
  float e=box.extents.sqrMagnitude;
  return !(d<=16f&&e>0.000001f&&e<400f);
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









