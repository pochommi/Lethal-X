using BepInEx;
using HarmonyLib;
using System;
using System.Collections;
using System.Collections.Generic;
using System.Reflection.Emit;
using UnityEngine;
[BepInPlugin("celestix.landing","LazyLanding FIXED","1.2.0")]
[BepInDependency("local.LazyLanding")]
public class LandingFix:BaseUnityPlugin {
 static LandingFix self;
 Harmony h=new Harmony("celestix.landing");
 bool active; float until;
 UnityEngine.ThreadPriority prior; int upload;
 ICollection queue,builds;
 void Start(){
 self=this;
 try{
 var t=AccessTools.TypeByName("LazyLanding");
 queue=AccessTools.Field(t,"queue").GetValue(null) as ICollection;
 builds=AccessTools.Field(t,"navBuilds").GetValue(null) as ICollection;
 var runner=AccessTools.Inner(t,"Runner");
 h.Patch(AccessTools.Method(runner,"RunJobs"),transpiler:new HarmonyMethod(typeof(LandingFix),nameof(Budget)));
 var handler=AccessTools.TypeByName("Unity.Netcode.DefaultSceneManagerHandler");
 if(handler!=null)h.Patch(AccessTools.Method(handler,"LoadSceneAsync"),prefix:new HarmonyMethod(typeof(LandingFix),nameof(ClientBegin)));
 h.Patch(AccessTools.Method(typeof(StartOfRound),"StartGame"),prefix:new HarmonyMethod(typeof(LandingFix),nameof(Begin)));
 h.Patch(AccessTools.Method(typeof(StartOfRound),"openingDoorsSequence"),postfix:new HarmonyMethod(typeof(LandingFix),nameof(Gate)));
 h.Patch(AccessTools.Method(typeof(StartOfRound),"OnShipLandedMiscEvents"),prefix:new HarmonyMethod(typeof(LandingFix),nameof(End)));
 Logger.LogInfo("Landing scheduler ready");
 }catch(Exception e){Logger.LogWarning(e);h.UnpatchSelf();}
 }
 static IEnumerable<CodeInstruction> Budget(IEnumerable<CodeInstruction> src){
 foreach(var ins in src){if(ins.opcode==OpCodes.Ldc_R8&&(double)ins.operand==8d)ins.operand=1d;yield return ins;}
 }
 static void ClientBegin(string __0){
 var r=StartOfRound.Instance;
 if(r&&r.currentLevel&&r.currentLevel.sceneName==__0)Begin();
 }
 static void Begin(){
 if(!self||self.active)return;
 self.prior=Application.backgroundLoadingPriority;self.upload=QualitySettings.asyncUploadTimeSlice;
 self.active=true;self.until=Time.realtimeSinceStartup+150;
 Application.backgroundLoadingPriority=UnityEngine.ThreadPriority.Low;
 QualitySettings.asyncUploadTimeSlice=Math.Min(self.upload,1);
 }
 static void End(){if(self)self.Restore();}
 static void Gate(ref IEnumerator __result){if(self&&__result!=null)__result=self.Wait(__result);}
 IEnumerator Wait(IEnumerator original){
 float limit=Time.realtimeSinceStartup+4f;
 while(Time.realtimeSinceStartup<limit&&((queue?.Count??0)>0||(builds?.Count??0)>0))yield return null;
 yield return original;
 }
 void Restore(){
 if(!active)return;active=false;
 if(Application.backgroundLoadingPriority==UnityEngine.ThreadPriority.Low)Application.backgroundLoadingPriority=prior;
 if(QualitySettings.asyncUploadTimeSlice==Math.Min(upload,1))QualitySettings.asyncUploadTimeSlice=upload;
 }
 void Update(){if(active&&(!StartOfRound.Instance||Time.realtimeSinceStartup>until))Restore();}
 void OnDisable(){Restore();}
 void OnDestroy(){Restore();h.UnpatchSelf();}
}
