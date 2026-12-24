using System;
using System.IO;
using System.IO.Compression;
using System.Collections;
using UnityEngine;
using ModelReplacement;
using ModelReplacement.AvatarBodyUpdater;
namespace CelestiX.Wardrobe {
 internal static class PawHeight {
  // Standing ankle-to-sole distances at the fitted scales: Orbit 0.138, suit ~0.131.
  internal static float Correction(float left,float right,float pawL,float pawR)=>
   Math.Min(left,right)+.007f-Math.Min(pawL,pawR);
 }
 public sealed class OrbitBlink:MonoBehaviour{
  public Transform left,right;
  // ModelReplacementAPI rescales the cached source before cloning.
  void Awake(){
   if(left && right){
    transform.localScale=Vector3.one*Orbit.Scale;
    GetComponent<SkinnedMeshRenderer>().ResetBounds();
   }
  }
  void OnEnable(){if(left && right)StartCoroutine(Blink());}
  void OnDisable(){StopAllCoroutines();}
  IEnumerator Blink(){
   left.localScale=right.localScale=Vector3.one;
   var closed=new WaitForSecondsRealtime(1f);
   var open=new WaitForSecondsRealtime(5f);
   while(true){
    yield return open;
    left.localScale=right.localScale=new Vector3(1,.125f,1);
    yield return closed;
    left.localScale=right.localScale=Vector3.one;
   }
  }
 }
 public sealed class Orbit:BodyReplacementBase{
  protected override AvatarUpdater GetAvatarUpdater()=>new PawUpdater();
  sealed class PawUpdater:AvatarUpdater {
   Transform hips,playerL,playerR,catL,catR;
   protected override void UpdateModel(){
    base.UpdateModel();
    if(!hips){
     playerL=GetPlayerTransformFromBoneName("foot.L");
     playerR=GetPlayerTransformFromBoneName("foot.R");
     catL=GetAvatarTransformFromBoneName("foot.L");
     catR=GetAvatarTransformFromBoneName("foot.R");
     hips=GetAvatarTransformFromBoneName("spine");
    }
    if(!hips || !playerL || !playerR || !catL || !catR)return;
    var pos=hips.position;
    pos.y+=PawHeight.Correction(playerL.position.y,playerR.position.y,catL.position.y,catR.position.y);
    hips.position=pos;
   }
  }
  internal const float Scale=1.19f;
  static GameObject model;
  protected override GameObject LoadAssetsAndReturnModel()=>GetCat();
  internal static void ClearCache(){
   if(!model)return;
   Destroy(model.transform.parent.gameObject);
   model=null;
  }
  internal static GameObject GetCat(){
   var source=Template();
   var skin=source.GetComponent<SkinnedMeshRenderer>();
   source.transform.localScale=Vector3.one;
   // An inactive cached renderer can retain stale world bounds between equips.
   skin.bounds=skin.sharedMesh.bounds;
   return source;
  }
  static GameObject Template(){
   if(model)return model;
   using(var stream=typeof(Orbit).Assembly.GetManifestResourceStream("orbit.gz"))
   using(var reader=new BinaryReader(new GZipStream(stream,CompressionMode.Decompress))){
    var root=new GameObject("Orbit");
    try{
     Build(root,reader);
     var holder=new GameObject("Orbit cache");
     holder.SetActive(false);
     DontDestroyOnLoad(holder);
     root.transform.SetParent(holder.transform,false);
     return model=root;
    }catch{Destroy(root);throw;}
   }
  }
  static Vector3 Vec(BinaryReader r)=>new Vector3(r.ReadSingle(),r.ReadSingle(),r.ReadSingle());
  static void Build(GameObject root,BinaryReader r){
   var bones=new Transform[23];var bind=new Matrix4x4[23];
   var human=new HumanBone[21];var skeleton=new SkeletonBone[24];
   skeleton[0]=new SkeletonBone{name=root.name,rotation=Quaternion.identity,scale=Vector3.one};
   for(int i=0;i<23;i++){
    int parent=r.ReadInt32();
    string name=i<21?((HumanBodyBones)i).ToString():"Lid"+i;
    var t=bones[i]=new GameObject(name).transform;
    t.SetParent(parent<0?root.transform:bones[parent],false);
    t.position=Vec(r);bind[i]=t.worldToLocalMatrix;
    var rot=new Quaternion(r.ReadSingle(),r.ReadSingle(),r.ReadSingle(),r.ReadSingle());
    if(i<21){
     human[i]=new HumanBone{boneName=name,humanName=HumanTrait.BoneName[i],limit=new HumanLimit{useDefaultValues=true}};
     t.gameObject.AddComponent<RotationOffset>().offset=rot;
    }
    skeleton[i+1]=new SkeletonBone{name=name,position=t.localPosition,rotation=Quaternion.identity,scale=Vector3.one};
   }
   var avatar=AvatarBuilder.BuildHumanAvatar(root,new HumanDescription{human=human,skeleton=skeleton,upperArmTwist=.5f,lowerArmTwist=.5f,upperLegTwist=.5f,lowerLegTwist=.5f,armStretch=.05f,legStretch=.05f});
   if(!avatar||!avatar.isValid||!avatar.isHuman)throw new InvalidDataException("Orbit rig");
   var animator=root.AddComponent<Animator>();animator.avatar=avatar;
   var offsets=root.AddComponent<OffsetBuilder>();offsets.rootPositionOffset=new Vector3(0,0,.07f);
   var grip=new GameObject("OrbitGrip");
   grip.transform.SetParent(bones[(int)HumanBodyBones.RightHand],false);
   offsets.itemHolder=grip;
   offsets.itemRotationOffset=Quaternion.identity;
   int n=r.ReadInt32();var triangles=new int[r.ReadInt32()];
   var pos=new Vector3[n];var uv=new Vector2[n];var weights=new BoneWeight[n];
   for(int i=0;i<n;i++){
    pos[i]=Vec(r);uv[i]=new Vector2(r.ReadUInt16()/65535f,r.ReadUInt16()/65535f);
    int j=r.ReadByte(),k=r.ReadByte();float w=r.ReadByte()/255f;
    weights[i]=new BoneWeight{boneIndex0=j,boneIndex1=k,weight0=w,weight1=1-w};
   }
   for(int i=0;i<triangles.Length;i++)triangles[i]=r.ReadUInt16();
   var mesh=new Mesh{name="Orbit",vertices=pos,uv=uv,triangles=triangles,bindposes=bind,boneWeights=weights};
   mesh.RecalculateNormals();mesh.RecalculateTangents();mesh.RecalculateBounds();
   offsets.rootScale=Vector3.one*(Scale*mesh.bounds.size.y/2.93f);
   var tex=new Texture2D(256,256,TextureFormat.RGB24,false);
   tex.LoadRawTextureData(r.ReadBytes(256*256*3));tex.Apply(false,true);
   var mat=new Material(Shader.Find("HDRP/Lit")){name="Orbit Twill"};
   mat.SetTexture("_BaseColorMap",tex);mat.SetFloat("_Smoothness",.27f);
   var renderer=root.AddComponent<SkinnedMeshRenderer>();
   renderer.sharedMesh=mesh;renderer.sharedMaterial=mat;renderer.bones=bones;renderer.rootBone=bones[0];
   renderer.localBounds=new Bounds(new Vector3(0,.2f,0),new Vector3(3.2f,3.8f,3.2f));
   var blink=root.AddComponent<OrbitBlink>();blink.left=bones[21];blink.right=bones[22];
  }
 }
}

