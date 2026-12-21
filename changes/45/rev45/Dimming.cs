using BepInEx;
using UnityEngine;
using System.Collections.Generic;
[BepInPlugin("celestix.dimming","CelestiX Dimming","1.0.0")]
public sealed class Dimming:BaseUnityPlugin {
 readonly Dictionary<Light,(float original,float written)> saved=new Dictionary<Light,(float,float)>();
 int cursor,enemy;
 float danger;
 void Start()=>InvokeRepeating(nameof(Tick),1,.2f);
 void Restore(){
  foreach(var pair in saved)if(pair.Key && Mathf.Approximately(pair.Key.intensity,pair.Value.written))pair.Key.intensity=pair.Value.original;
  saved.Clear(); danger=0;
 }
 void OnDisable()=>Restore();
 void Tick(){
  var r=RoundManager.Instance;var s=StartOfRound.Instance;var day=TimeOfDay.Instance;
  var me=GameNetworkManager.Instance?.localPlayerController;
  if(!s||!r||!day||!s.shipHasLanded||!me||me.isPlayerDead||!me.isInsideFactory){
   if(saved.Count>0)Restore();return;
  }
  var lights=r.allPoweredLights;
  if(lights==null||lights.Count==0)return;
  var pos=me.transform.position;
  var mobs=r.SpawnedEnemies;
  for(int j=0;mobs!=null&&j<Mathf.Min(4,mobs.Count);j++){
   if(enemy>=mobs.Count)enemy=0;
   var e=mobs[enemy++];
   if(e&&!e.isEnemyDead&&!e.isOutside&&(e.transform.position-pos).sqrMagnitude<144)danger=Time.time+1;
  }
  float k=1-.55f*Mathf.InverseLerp(.45f,1,day.normalizedTimeOfDay);
  bool flicker=(danger>Time.time||k<.6f)&&Mathf.PerlinNoise(Time.time*3,3)<.32f;
  for(int i=0;i<Mathf.Min(24,lights.Count);i++){
   if(cursor>=lights.Count)cursor=0;
   var l=lights[cursor++];if(!l||!l.isActiveAndEnabled)continue;
   float v=l.intensity;
   if(saved.TryGetValue(l,out var old)&&Mathf.Approximately(old.written,v))v=old.original;
   if(v<=0)continue;
   float target=v*((l.transform.position-pos).sqrMagnitude<625?(flicker?.09f:k):1);
   if(!Mathf.Approximately(l.intensity,target))l.intensity=target;
   saved[l]=(v,target);
  }
 }
}
