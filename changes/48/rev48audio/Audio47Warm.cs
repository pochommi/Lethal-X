using System;
using System.IO;
using System.Threading;
using System.Collections.Concurrent;
using System.Runtime.InteropServices;
using BepInEx;
using HarmonyLib;
using UnityEngine;
[BepInPlugin("000.celestix.audio47","CelestiX Local Audio Cache","1.1.0")]
public class Audio47:BaseUnityPlugin{
 [DllImport("kernel32",CharSet=CharSet.Unicode,SetLastError=true)]static extern IntPtr LoadLibraryW(string file);
 [DllImport("kernel32",ExactSpelling=true)] static extern IntPtr GetProcAddress(IntPtr lib,string name);
 [UnmanagedFunctionPointer(CallingConvention.Cdecl,CharSet=CharSet.Unicode)] delegate int ConvertOne(string src,int n,string dst,int m);
 [UnmanagedFunctionPointer(CallingConvention.Cdecl,CharSet=CharSet.Unicode)] delegate int VerifyOne(string src,int n,[In]byte[] hash);
 static VerifyOne verify;
 static ConvertOne convert;
 static readonly ConcurrentDictionary<string,string> ready=new ConcurrentDictionary<string,string>(StringComparer.OrdinalIgnoreCase);
 static string root,cache,original;
 static BepInEx.Logging.ManualLogSource log;
 void Awake(){
  try{
   log=Logger;root=Path.Combine(Paths.PluginPath,"XuXiaolan-CodeRebirth","CodeRebirth","Assets");
   original=Path.Combine(Paths.PluginPath,"IntegrityChaos-Diversity","Diversity","original.data");
   cache=Path.Combine(Paths.CachePath,"celestix47");
   var lib=LoadLibraryW(Path.Combine(Path.GetDirectoryName(Info.Location),"lx_audio47.bin"));
   if(lib==IntPtr.Zero)return;
   convert=(ConvertOne)Marshal.GetDelegateForFunctionPointer(GetProcAddress(lib,"lx_pack"),typeof(ConvertOne));
   verify=(VerifyOne)Marshal.GetDelegateForFunctionPointer(GetProcAddress(lib,"lx_verify"),typeof(VerifyOne));
   var h=new Harmony("celestix.audio47");
   foreach(string s in new[]{"LoadFromFile","LoadFromFileAsync"}){
    foreach(var types in new[]{new[]{typeof(string)},new[]{typeof(string),typeof(uint)},new[]{typeof(string),typeof(uint),typeof(ulong)}})
     h.Patch(AccessTools.Method(typeof(AssetBundle),s,types),prefix:new HarmonyMethod(typeof(Audio47),types.Length==1?nameof(One):types.Length==2?nameof(Two):nameof(Three)));
   }
   new Thread(Worker){IsBackground=true,Priority=System.Threading.ThreadPriority.BelowNormal}.Start();
  }catch(Exception e){Logger.LogWarning(e.Message);}
 }
 static void One(ref string __0){
  if(__0!=null&&ready.TryGetValue(__0,out string dest)&&File.Exists(dest)){log.LogInfo("LX47AUDIO used "+Path.GetFileName(__0));__0=dest;}
 }
 static void Two(ref string __0,uint __1){if(__1==0)One(ref __0);}
 static void Three(ref string __0,uint __1,ref ulong __2){
  if(__1!=0)return;
  if(__2==0){One(ref __0);return;}
  if(string.Equals(__0,original,StringComparison.OrdinalIgnoreCase)&&ready.TryGetValue(__2.ToString(),out string dest)&&File.Exists(dest)){
   log.LogInfo("LX47AUDIO used "+__2);__0=dest;__2=0;
  }
 }
 static bool Valid(string path,string hash){
  if(!File.Exists(path)||hash.Length!=64)return false;
  byte[] digest=new byte[32];
  for(int i=0;i<32;i++)digest[i]=Convert.ToByte(hash.Substring(i*2,2),16);
  return verify(path,path.Length,digest)==1;
 }
 static bool? originalValid;
 const string OriginalHash="081C66DB6963F69EBA839FECE9C71C21FFBD7686B76FBD1EDEACE5C6386F7AC1";
 static void Worker(){
  try{
   Directory.CreateDirectory(cache);
   using(var reader=new StreamReader(typeof(Audio47).Assembly.GetManifestResourceStream("audio.txt"))){
    string line;
    while((line=reader.ReadLine())!=null){
     try{Prepare(line.Split('|'));}catch(Exception e){log.LogWarning("LX47AUDIO "+e.Message);}
    }
   }
   log.LogInfo("LX47AUDIO ready "+ready.Count);
  }catch(Exception e){log.LogWarning(e.Message);}
 }
 static void Prepare(string[] r){
  bool embedded=long.TryParse(r[0],out long offset);
  string source=embedded?original:Path.GetFullPath(Path.Combine(r[0].Contains("/")?Paths.PluginPath:root,r[0]));
  string dest=Path.Combine(cache,r[3]+".bundle");
  if(!File.Exists(source))return;
  if(embedded){
   if(!originalValid.HasValue)originalValid=Valid(original,OriginalHash);
   if(!originalValid.Value)return;
  }
  if(Valid(dest,r[3])){
   bool matches=embedded||Valid(source,r[2]);
   if(matches)ready[embedded?r[0]:source]=dest;
   return;
  }
  string tmp=Path.Combine(cache,Guid.NewGuid().ToString("N"));
  Directory.CreateDirectory(tmp);
  string src=embedded?Path.Combine(tmp,r[0]):source;
  string outFile=Path.Combine(tmp,"result");
  try{
   if(embedded){
    using(var input=File.OpenRead(original))
    using(var output=File.Create(src)){
     input.Position=offset;int left=int.Parse(r[1]);var buffer=new byte[131072];
     while(left>0){int n=input.Read(buffer,0,Math.Min(left,buffer.Length));if(n==0)throw new EndOfStreamException();output.Write(buffer,0,n);left-=n;}
    }
   }
   if(!Valid(src,r[2]))return;
   if(!Valid(dest,r[3])){
    if(convert(src,src.Length,outFile,outFile.Length)!=1||!Valid(outFile,r[3]))return;
    if(File.Exists(dest))File.Replace(outFile,dest,null);else File.Move(outFile,dest);
   }
   ready[embedded?r[0]:source]=dest;
  }finally{if(embedded)File.Delete(src);File.Delete(outFile);Directory.Delete(tmp);}
 }
}




