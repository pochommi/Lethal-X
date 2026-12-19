using UnityEngine;
using UnityEngine.AI;
using GameNetcodeStuff;
namespace LethalIntelligence.Patches {
 public partial class MaskedAIRevamp {
  private const int PointPose=16;
  private int replica=-1, shown=-1;
  private GameObject replicaView;
  private float pointUntil, nextPoint, turnRate, gazeUntil, twist;
  private Vector3 sight;
  private Quaternion beforeTwist, afterTwist;
  private Transform chest, arm, elbow, hand;
  private bool heavyPose;
  private int carryLayer;
  private Transform head;
  private float responseAt;
  private int response;
  private Quaternion preResponse, postResponse;
  private PlayerControllerB modelPlayer;
  private readonly System.Collections.Generic.List<(Transform src,Transform dst)> joints=new();
  private void Snapshot(){
   if(replica>=0 || !IsServer || !maskedEnemy.mimickingPlayer)return;
   var held=maskedEnemy.mimickingPlayer.currentlyHeldObjectServer;
   replica=held?StartOfRound.Instance.allItemsList.itemsList.IndexOf(held.itemProperties)+1:0;
  }
  private void DisplayItem(int id){
   if(shown==id||!itemHolder)return;
   shown=id;
   if(replicaView)Destroy(replicaView);
   var items=StartOfRound.Instance.allItemsList.itemsList;
   if(id<=0||id>items.Count)return;
   var info=items[id-1];
   if(!info||!info.spawnPrefab)return;
   var root=info.spawnPrefab.transform;
   replicaView=new GameObject("Crew visual");
   replicaView.transform.SetParent(itemHolder.transform,false);
   replicaView.transform.localPosition=info.positionOffset;
   replicaView.transform.localRotation=Quaternion.Euler(info.rotationOffset);
   foreach(var mesh in root.GetComponentsInChildren<MeshFilter>(true)){
    if(!mesh.sharedMesh||!mesh.TryGetComponent<MeshRenderer>(out var renderer)||!renderer.enabled)continue;
    var obj=new GameObject("Visual mesh");obj.layer=gameObject.layer;
    obj.transform.SetParent(replicaView.transform,false);
    obj.transform.localPosition=Quaternion.Inverse(root.rotation)*(mesh.transform.position-root.position);
    obj.transform.localRotation=Quaternion.Inverse(root.rotation)*mesh.transform.rotation;
    obj.transform.localScale=mesh.transform.lossyScale;
    obj.AddComponent<MeshFilter>().sharedMesh=mesh.sharedMesh;
    obj.AddComponent<MeshRenderer>().sharedMaterials=renderer.sharedMaterials;
   }
  }
  private void CrewMotion(){
   if(!maskedEnemy||maskedEnemy.isEnemyDead||maskedEnemy.inSpecialAnimation||!creatureAnimator||!itemHolder)return;
   int pose=crewPose.Value;
   DisplayItem(isHoldingObject?0:pose>>8);
   if(IsServer&&agent&&agent.enabled&&agent.isOnNavMesh){
    var v=agent.velocity;v.y=0;
    bool moving=!agent.isStopped&&v.sqrMagnitude>.08f;
    var look=moving?v:(Now<gazeUntil?sight-Here:transform.forward);
    look.y=0;
    if(look.sqrMagnitude>.001f){
     float angle=Vector3.SignedAngle(transform.forward,look,Vector3.up);
     agent.angularSpeed=Mathf.Clamp(95f+Mathf.Abs(angle)*2+v.magnitude*12,105,410);
     if(!moving&&Now<gazeUntil){
      float delta=Mathf.SmoothDampAngle(transform.eulerAngles.y,Quaternion.LookRotation(look).eulerAngles.y,ref turnRate,.16f,340f);
      transform.rotation=Quaternion.Euler(0,delta,0);
     }else turnRate=0;
    }
   }
   if(!chest){
    hand=itemHolder.transform.parent;
    if(!hand||!hand.parent||!hand.parent.parent)return;
    elbow=hand.parent;arm=elbow.parent;chest=arm.parent?.parent;
    if(chest){
     foreach(var t in chest.GetComponentsInChildren<Transform>(true)){
      if(t.name=="spine.006" || t.name=="head"){head=t;break;}
      if(t.name=="spine.005")head=t;
     }
     if(!head)head=chest;
    }
   }
   var player=maskedEnemy.mimickingPlayer;
   if(player&&player.performingEmote&&!isHoldingObject&&!heavyPose&&player.playerBodyAnimator){
    if(modelPlayer!=player){
     modelPlayer=player;joints.Clear();
     var rig=player.playerBodyAnimator.transform;
     var sources=rig.GetComponentsInChildren<Transform>();
     foreach(var bone in creatureAnimator.GetComponentsInChildren<Transform>()){
      if(bone==creatureAnimator.transform||bone.IsChildOf(itemHolder.transform))continue;
      if(!(bone.name.StartsWith("spine")||bone.name.Contains("arm.")||bone.name.Contains("hand.")||bone.name.Contains("shoulder.")||bone.name.Contains("finger")))continue;
      foreach(var src in sources)if(src.name==bone.name){joints.Add((src,bone));break;}
     }
    }
    foreach(var joint in joints)if(joint.src&&joint.dst)joint.dst.localRotation=joint.src.localRotation;
    if(joints.Count>0)return;
   }
   if(!chest)return;
   Vector3 dir=maskedEnemy.focusOnPosition-Here-Vector3.up*1.4f;
   float yaw=maskedEnemy.lookAtPositionTimer>0?Mathf.Clamp(Vector3.SignedAngle(transform.forward,Vector3.ProjectOnPlane(dir,Vector3.up),Vector3.up),-32,32):0;
   twist=Mathf.Lerp(twist,yaw,1-Mathf.Exp(-9*Time.deltaTime));
   if(creatureAnimator.isActiveAndEnabled&&creatureAnimator.cullingMode==AnimatorCullingMode.AlwaysAnimate||creatureAnimator.isActiveAndEnabled&&creatureAnimator.GetCurrentAnimatorStateInfo(0).length>0){
    if(chest.localRotation==afterTwist)chest.localRotation=beforeTwist;
    beforeTwist=chest.localRotation;
    chest.rotation=Quaternion.AngleAxis(twist,Vector3.up)*chest.rotation;
    afterTwist=chest.localRotation;
    if((pose&PointPose)!=0&&!isHoldingObject&&!heavyPose){
     var forward=transform.forward;
     arm.rotation=Quaternion.FromToRotation(elbow.position-arm.position,forward)*arm.rotation;
     elbow.rotation=Quaternion.FromToRotation(hand.position-elbow.position,forward)*elbow.rotation;
    }
    if(head){
     if(response!=0 && head.localRotation==postResponse)head.localRotation=preResponse;
     int sign=pose&(Nod|Shake);
     if(sign!=response){response=sign;responseAt=Now;}
     if(response!=0){
      float phase=Mathf.Clamp01((Now-responseAt)/1.08f);
      float swing=Mathf.Sin(phase*Mathf.PI*4)*Mathf.Sin(phase*Mathf.PI);
      preResponse=head.localRotation;
      head.rotation=Quaternion.AngleAxis(swing*(sign==Nod?17:24),
        sign==Nod?transform.right:Vector3.up)*head.rotation;
      postResponse=head.localRotation;
     }
    }
   }
  }
 }
}
