using BepInEx;
using UnityEngine;
using HarmonyLib;
using GameNetcodeStuff;
using Dissonance;
using System.IO;
[BepInPlugin("celestix.voicewatch","CelestiX VoiceWatch FIXED","1.0.0")]
public sealed class VoiceWatch:BaseUnityPlugin {
 int attempts;
 float retry;
 bool failed;
 void Awake(){
  new Harmony("celestix.hide.names").Patch(AccessTools.Method(typeof(PlayerControllerB),"ShowNameBillboard"),prefix:new HarmonyMethod(typeof(VoiceWatch),nameof(Hide)));
  try{Directory.CreateDirectory(Path.Combine(Paths.GameRootPath,"Mirage","Recording"));}catch(System.Exception ex){Logger.LogWarning(ex.Message);}
  Application.logMessageReceived+=Watch;
  InvokeRepeating(nameof(CheckCapture),6,4);
 }
 static bool Hide()=>false;
 void Watch(string msg,string trace,LogType type){
  if(msg!=null&&(msg.Contains("Failed to start microphone capture")||msg.Contains("Starting microphone failed"))){
   failed=true;
  }
 }
 void CheckCapture(){
  if(!failed||Time.realtimeSinceStartup<retry||!StartOfRound.Instance)return;
  var comms=FindObjectOfType<DissonanceComms>();
  if(!comms||!comms.isActiveAndEnabled||comms.IsMuted||comms.MicrophoneCapture==null)return;
  if(comms.MicrophoneCapture.IsRecording){failed=false;attempts=0;Logger.LogInfo("Voice capture active");return;}
  if(attempts>=3){failed=false;Logger.LogWarning("Check the selected microphone and Windows permissions.");return;}
  attempts++;retry=Time.realtimeSinceStartup+10*attempts;
  Logger.LogInfo("Retrying selected Dissonance input "+attempts);
  comms.ResetMicrophoneCapture();
 }
 void OnDestroy(){Application.logMessageReceived-=Watch;}
}
