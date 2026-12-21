using BepInEx;
using UnityEngine;
[BepInPlugin("celestix.acoustics","CelestiX Acoustics","1.0.0")]
public sealed class Acoustics:BaseUnityPlugin {
 struct Slot {
  public AudioSource source;
  public float original,written;
  public void Restore(){
   if(source&&Mathf.Approximately(source.volume,written))source.volume=original;
   source=null;
  }
 }
 Slot[] slots=new Slot[8];int index;
 void Start()=>InvokeRepeating(nameof(Tick),1,.1f);
 void OnDisable(){for(int i=0;i<slots.Length;i++)slots[i].Restore();}
 void Tick(){
  var r=StartOfRound.Instance;var me=GameNetworkManager.Instance?.localPlayerController;
  if(!r||!me||me.isPlayerDead||!r.shipHasLanded||r.allPlayerScripts==null){OnDisable();return;}
  var players=r.allPlayerScripts;
  if(slots.Length<players.Length)System.Array.Resize(ref slots,players.Length);
  for(int j=0;j<Mathf.Min(players.Length,4);j++){
   if(index>=players.Length)index=0;
   int i=index++;ref var slot=ref slots[i];slot.Restore();
   var p=players[i];
   if(!p||p==me||!p.isPlayerControlled||p.isPlayerDead||!p.gameplayCamera||!me.gameplayCamera)continue;
   var a=p.currentVoiceChatAudioSource;
   if(!a||!a.isPlaying||a.volume<=0||(!p.isInsideFactory&&!me.isInsideFactory&&!p.speakingToWalkieTalkie))continue;
   Vector3 x=me.gameplayCamera.transform.position,y=p.gameplayCamera.transform.position;
   float k=1;
   if(p.speakingToWalkieTalkie&&me.holdingWalkieTalkie){
    float loss=Mathf.Clamp01((Vector3.Distance(x,y)-55)/180+(me.isInsideFactory!=p.isInsideFactory?.35f:0));
    if(loss>0)k=Mathf.PerlinNoise(Time.time*4,i+.1f)<loss*.42f?0:1-loss*.48f;
   }else if(a.spatialBlend>.5f&&(x-y).sqrMagnitude<1600&&Physics.Linecast(x,y,r.collidersAndRoomMaskAndDefault,QueryTriggerInteraction.Ignore))k=.44f;
   if(k<1){slot.source=a;slot.original=a.volume;slot.written=a.volume*k;a.volume=slot.written;}
  }
 }
}
