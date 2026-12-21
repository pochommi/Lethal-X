using BepInEx;
using UnityEngine;
using UnityEngine.UI;
using HarmonyLib;
[BepInPlugin("celestix.visor","CelestiX Visor","1.0.0")]
public sealed class Visor:BaseUnityPlugin {
 AudioSource breath;Texture2D texture;RawImage blood;
 float until;int hp=100;
 void Start(){
  new Harmony("celestix.visor").Patch(AccessTools.Method(typeof(HUDManager),"UpdateHealthUI"),postfix:new HarmonyMethod(typeof(Visor),nameof(Extend)));
  InvokeRepeating(nameof(Tick),1,.25f);
 }
 static void Extend(ref float ___visorCracksDecreaseTimer){
  if(___visorCracksDecreaseTimer>0)___visorCracksDecreaseTimer=Mathf.Max(6,___visorCracksDecreaseTimer);
 }
 void Prepare(){
  var rand=new System.Random(188);
  texture=new Texture2D(256,144,TextureFormat.RGBA32,false);
  var pixels=new Color32[256*144];
  for(int n=0;n<115;n++){
   int x=rand.Next(256),y=rand.Next(144),r=rand.Next(1,5);
   if(x>40&&x<216&&y>20&&y<124)continue;
   for(int a=-r;a<=r;a++)for(int b=-r;b<=r;b++){
    int i=x+a,j=y+b;
    if(i>=0&&i<256&&j>=0&&j<144&&a*a+b*b<=r*r)pixels[j*256+i]=new Color32(78,6,3,155);
   }
  }
  texture.SetPixels32(pixels);texture.Apply(false,true);
  var canvas=new GameObject("Visor droplets",typeof(Canvas)).GetComponent<Canvas>();
  canvas.transform.SetParent(transform,false);canvas.renderMode=RenderMode.ScreenSpaceOverlay;canvas.sortingOrder=-5;
  blood=new GameObject("Drops",typeof(RectTransform),typeof(RawImage)).GetComponent<RawImage>();
  blood.transform.SetParent(canvas.transform,false);blood.texture=texture;blood.raycastTarget=false;
  var rt=blood.rectTransform;rt.anchorMin=Vector2.zero;rt.anchorMax=Vector2.one;rt.offsetMin=rt.offsetMax=Vector2.zero;blood.enabled=false;
  breath=gameObject.AddComponent<AudioSource>();breath.playOnAwake=false;breath.loop=true;breath.volume=.12f;
  var samples=new float[32000];float z=0;
  for(int i=0;i<samples.Length;i++){
   z=z*.84f+.16f*((float)rand.NextDouble()*2-1);
   float phase=i/16000f;
   samples[i]=z*Mathf.Sin(Mathf.PI*(phase%1))*(phase<1?.7f:1);
  }
  breath.clip=AudioClip.Create("Exhaustion",samples.Length,1,16000,false);breath.clip.SetData(samples,0);
 }
 void Tick(){
  var p=GameNetworkManager.Instance?.localPlayerController;
  if(!p||!p.isPlayerControlled||p.isPlayerDead||!StartOfRound.Instance||!StartOfRound.Instance.shipHasLanded){
   hp=100;until=0;if(blood)blood.enabled=false;if(breath&&breath.isPlaying)breath.Stop();return;
  }
  if(!blood)Prepare();
  if(p.health<hp)until=Time.time+4;
  hp=p.health;
  if(until>Time.time){blood.enabled=true;blood.color=new Color(1,1,1,Mathf.Clamp01((until-Time.time)*.5f));}
  else if(blood.enabled)blood.enabled=false;
  if(p.isExhausted||p.sprintMeter<.1f){if(!breath.isPlaying)breath.Play();}
  else if(breath.isPlaying)breath.Stop();
 }
 void OnDestroy(){if(texture)Destroy(texture);if(breath)Destroy(breath.clip);}
}
