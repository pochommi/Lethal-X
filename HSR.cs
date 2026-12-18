using System;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Collections.Generic;
using BepInEx;
using BepInEx.Logging;
using HarmonyLib;
using UnityEngine;
namespace CelestiX.HSR {
public sealed class Entry : ILogListener {
 public static IEnumerable<string> TargetDLLs {get{yield return "Assembly-CSharp.dll";}}
 public static void Patch(Mono.Cecil.AssemblyDefinition asm){}
 public static void Finish(){BepInEx.Logging.Logger.Listeners.Add(new Entry());}
 bool done;
 public void Dispose(){}
 public void LogEvent(object sender,LogEventArgs e){
 if(done || !(e.Data is string s) || s!="Loading [HSR Models replacement 0.2.0]" || e.Source.SourceName!="BepInEx")return;
 done=true;
 try{
 var path=Path.Combine(Paths.PluginPath,@"nmpdia-Genshin_HSR_Models_Replacement\GenshinHSRModelReplacement.dll");
 if(!File.Exists(path))return;
 var a=Assembly.LoadFile(path);
 if(a.ManifestModule.ModuleVersionId.ToString()!="a5c00dd4-6a81-43b8-a94a-3f5a640483c5")return;
 Fix.Install(new Harmony("celestix.fixed.HSR"),a);
 Debug.Log("CelestiX HSR FIXED active");
 }catch(Exception ex){Debug.LogError("CelestiX HSR FIXED: "+ex);}
 }
}
static class Fix {
 static HarmonyMethod H(string method)=>new HarmonyMethod(typeof(Fix),method);
 static FieldInfo bundle;
 static AssetBundleCreateRequest pending;
 static readonly Dictionary<MethodBase,GameObject> cache=new Dictionary<MethodBase,GameObject>();
 static string path,packed,temp,output;
 static volatile bool ready;
 static bool started;
 static void Prepare(){
 try{
 if(new DriveInfo(Path.GetPathRoot(packed)).AvailableFreeSpace<3200000000L)return;
 using(var source=File.OpenRead(path))
 using(var dest=new FileStream(temp,FileMode.Create,FileAccess.Write,FileShare.None)){
 source.Position=13144;
 var buf=new byte[1048576];
 int left=0x30ac64ef;
 while(left>0){
 int n=source.Read(buf,0,Math.Min(left,buf.Length));
 if(n==0)throw new EndOfStreamException();
 dest.Write(buf,0,n);left-=n;
 }
 }
 ready=true;
 }catch(Exception){Clean(temp);}
 }
 static void Clean(string file){try{File.Delete(file);}catch(Exception){}}
 static void StartCache(){
 if(!ready||started||File.Exists(packed))return;
 started=true;
 try{
 var job=AssetBundle.RecompressAssetBundleAsync(temp,output,BuildCompression.LZ4Runtime,0,UnityEngine.ThreadPriority.Low);
 job.completed+=op=>{
 Clean(temp);
 try{if(job.success&&!File.Exists(packed)){File.Move(output,packed);Debug.Log("CelestiX HSR disk cache ready");}
 else Debug.LogWarning("HSR cache: "+job.humanReadableResult);}
 catch(Exception e){Debug.LogWarning(e.Message);}
 Clean(output);
 };
 }catch(Exception e){Debug.LogWarning(e.Message);Clean(temp);Clean(output);}
 }
 public static void Install(Harmony h,Assembly a){
 path=a.Location;
 using(var r=new BinaryReader(File.OpenRead(path))){
 r.BaseStream.Position=13140;
 if(r.ReadInt32()!=0x30ac64ef || new string(r.ReadChars(7))!="UnityFS")return;
 }
 var t=a.GetType("ModelReplacement.Assets");
 bundle=t.GetField("MainAssetBundle");
 var methods=a.GetTypes().Select(v=>AccessTools.DeclaredMethod(v,"LoadAssetsAndReturnModel")).Where(v=>v!=null).ToArray();
 if(methods.Length!=25)throw new InvalidDataException("models "+methods.Length);
 foreach(var m in methods)h.Patch(m,H(nameof(Get)),H(nameof(Store)));
 h.Patch(t.GetMethod("PopulateAssets"),H(nameof(Open)));
 var root=Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),"LethalX","ModelCache");
 Directory.CreateDirectory(root);
 packed=Path.Combine(root,"HSR-"+a.ManifestModule.ModuleVersionId+".bundle");
 temp=packed+".source";output=packed+".partial";
 if(!File.Exists(packed))System.Threading.ThreadPool.QueueUserWorkItem(_=>Prepare());
 UnityEngine.SceneManagement.SceneManager.sceneLoaded+=(scene,mode)=>{
 StartCache();
 if(scene.name!="MainMenu")return;
 if(cache.Count==0){Warm();return;}
 cache.Clear();
 var old=bundle.GetValue(null) as AssetBundle;
 if(old){bundle.SetValue(null,null);old.Unload(false);}
 };
 }
 static bool Open()=>false;
 static void Warm(){
 if(pending!=null || (bundle.GetValue(null) as AssetBundle))return;
 if(!File.Exists(packed))return;
 try{pending=AssetBundle.LoadFromFileAsync(packed);
 if(pending!=null)pending.completed+=op=>{
 if(pending!=op)return;
 bundle.SetValue(null,pending.assetBundle);pending=null;
 Debug.Log("CelestiX HSR async ready");
 };
 }catch(Exception e){Debug.LogWarning(e.Message);}
 }
 static bool Get(MethodBase __originalMethod,ref GameObject __result){
 if(cache.TryGetValue(__originalMethod,out var model)&&model){__result=model;return false;}
 if(!(bundle.GetValue(null) as AssetBundle)){
 var loaded=pending?.assetBundle;
 pending=null;
 if(!loaded&&File.Exists(packed)){
 loaded=AssetBundle.LoadFromFile(packed);
 if(!loaded)Clean(packed);
 }
 if(!loaded)loaded=AssetBundle.LoadFromFile(path,0,13144UL);
 bundle.SetValue(null,loaded);
 }
 return true;
 }
 static void Store(MethodBase __originalMethod,GameObject __result){if(__result)cache[__originalMethod]=__result;}
}}
