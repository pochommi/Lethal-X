using System;
using System.IO;
using System.Threading;
using System.Collections.Generic;
using System.Reflection;
using System.Reflection.Emit;
using BepInEx;
using HarmonyLib;
using UnityEngine;
using UnityEngine.SceneManagement;
[BepInPlugin("celestix.parallelcore","CelestiX ParallelCore","0.5.1")]
public sealed partial class ParallelCore:BaseUnityPlugin {
 readonly Harmony hooks=new Harmony("celestix.parallelcore");
 int epoch,busy;
 float check,changed;
 string pending="",cached="",message;
 readonly Dictionary<string,int> scenes=new Dictionary<string,int>(StringComparer.OrdinalIgnoreCase);
 void Start(){
 InitNative();
 InstallModels(); Install52();
 StartCoroutine(MoonWarmup());
 for(int i=0;i<SceneManager.sceneCountInBuildSettings;i++){
 var path=SceneUtility.GetScenePathByBuildIndex(i);
 if(!string.IsNullOrEmpty(path))scenes[Path.GetFileNameWithoutExtension(path)]=i;
 }
 foreach(var a in AppDomain.CurrentDomain.GetAssemblies()){
 if(a.IsDynamic||a.GetName().Name!="LC-Backrooms-Renewed"||a.ManifestModule.ModuleVersionId.ToString()!="5e23b726-f2cc-4177-b736-79460c71e521")continue;
 try{
 var room=a.GetType("VELDDev.BackroomsRenewed.BackroomsManagement.Backrooms");
 var iterator=room.GetNestedType("<GenerateBackrooms>d__36",BindingFlags.NonPublic|BindingFlags.Public);
 var move=AccessTools.Method(iterator,"MoveNext");
 hooks.Patch(move,transpiler:new HarmonyMethod(typeof(ParallelCore),nameof(Slice)));
 if(grid!=null)StartCoroutine(RoomWorker());
 Logger.LogInfo("Backrooms placement scheduler active");
 }catch(Exception e){Logger.LogWarning(e.Message);}
 }
 }
 static IEnumerable<CodeInstruction> Slice(IEnumerable<CodeInstruction> instructions){
 var il=new List<CodeInstruction>(instructions);
 for(int i=1;i<il.Count;i++){
 if(il[i].opcode!=OpCodes.Ldc_I4_S||Convert.ToInt32(il[i].operand)!=16||
 !(il[i-1].operand is MethodInfo m)||m.Name!="get_ElapsedMilliseconds")continue;
 il[i].operand=(sbyte)2;break;
 }
 return il;
 }
 void Update(){
 float now=Time.realtimeSinceStartup;
 if(now<check)return;check=now+.25f;
 var note=Interlocked.Exchange(ref message,null);if(note!=null)Logger.LogInfo(note);
 var s=StartOfRound.Instance;
 string name=s&&s.inShipPhase&&s.currentLevel?s.currentLevel.sceneName:"";
 if(name!=pending){pending=name;changed=now;Interlocked.Increment(ref epoch);}
 if(string.IsNullOrEmpty(name)||now-changed<1.5f||name==cached||!scenes.TryGetValue(name,out var id)||Interlocked.CompareExchange(ref busy,1,0)!=0)return;
 var path=Path.Combine(Application.dataPath,"level"+id);
 int revision=Volatile.Read(ref epoch);cached=name;
 ThreadPool.QueueUserWorkItem(_=>Warm(path,revision,id));
 }
 void Warm(string path,int revision,int id){
 try{
 var block=new byte[131072];long bytes=0;
 foreach(string suffix in new[]{"",".resS",".resource"}){
 if(!File.Exists(path+suffix))continue;
 using(var input=new FileStream(path+suffix,FileMode.Open,FileAccess.Read,FileShare.ReadWrite|FileShare.Delete,4096,FileOptions.None)){
 while(Volatile.Read(ref epoch)==revision&&bytes<32*1024*1024){
 int n=input.Read(block,0,block.Length);if(n==0)break;
 bytes+=n;Thread.Sleep(3);
 }
 }
 }
 Interlocked.Exchange(ref message,"LXWARM level"+id+" bytes="+bytes);
 }catch(Exception e){Interlocked.Exchange(ref message,"LXWARM skipped "+e.GetType().Name);}
 finally{Interlocked.Exchange(ref busy,0);}
 }
 void OnDestroy(){Interlocked.Increment(ref epoch);release?.Invoke();hooks.UnpatchSelf();}
}



