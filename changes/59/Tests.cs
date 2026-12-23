// Standalone fixture for Pose.cs. Scalar rotations check order and changing offsets.
using System;
using UnityEngine;
using ModelReplacement.AvatarBodyUpdater;
namespace UnityEngine {
 public class Obj { public static implicit operator bool(Obj obj)=>obj!=null; }
 public class Mesh:Obj{}
 public class GameObject:Obj { public Transform transform=new Transform(); }
 public struct Vector3 { public int n; public static Vector3 operator +(Vector3 a,Vector3 b)=>new Vector3{n=a.n+b.n}; }
 public class Transform:Obj {
  public string name="spine";
  public int rotation;
  public Vector3 position;
  public RotationOffset correction;
  public T GetComponent<T>() where T:class=>correction as T;
  public Vector3 TransformVector(Vector3 v)=>v;
  public void SetPositionAndRotation(Vector3 p,int r){position=p;rotation=r;}
 }
 public class SkinnedMeshRenderer:GameObject { public Mesh sharedMesh=new Mesh();public Transform[] bones; }
}
namespace ModelReplacement.AvatarBodyUpdater {
 public class RotationOffset:Obj {public int offset;}
 public class AvatarUpdater {
  public int calls;
  public Transform bone=new Transform(),dest=new Transform();
  public Transform GetPlayerTransformFromBoneName(string name)=>bone;
  public Transform GetAvatarTransformFromBoneName(string name){calls++;return dest;}
 }
}
public sealed partial class Gameplay {
 class Logger { public void LogWarning(string s){throw new Exception(s);} }
 static Logger log=new Logger();
 static void Main(){
  var avatar=new AvatarUpdater();var model=new GameObject();
  var source=new SkinnedMeshRenderer{bones=new[]{avatar.bone}};
  avatar.dest.correction=new RotationOffset{offset=3};
  for(int i=1;i<=1000;i++){
   avatar.bone.rotation=i;avatar.bone.position=new Vector3{n=i};
   if(!ApplyPose(avatar,model,source,new Vector3{n=2})||avatar.dest.rotation!=3*i||avatar.dest.position.n!=i+2)throw new Exception();
  }
  if(avatar.calls!=2)throw new Exception();
  avatar.dest=new Transform();source.sharedMesh=new Mesh();
  if(!ApplyPose(avatar,model,source,default)||avatar.dest.rotation!=1000||avatar.calls!=4)throw new Exception();
  if(!ApplyPose(avatar,new GameObject(),source,default)||avatar.calls!=6)throw new Exception();
  Console.WriteLine("Passed 1000 poses and mesh/model changes");
 }
}
