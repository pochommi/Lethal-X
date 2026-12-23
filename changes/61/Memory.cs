using System;
using System.IO;
using System.Globalization;
using System.Reflection;
using System.Collections.Generic;
using System.Threading;
using System.Runtime.InteropServices;
using BepInEx;
using BepInEx.Bootstrap;
using BepInEx.Logging;
using HarmonyLib;
using Mono.Cecil;
using UnityEngine;

namespace CelestiX.Memory {
 [BepInPlugin("000.celestix.memory","CelestiX Memory","1.6.1")] public sealed partial class Bootstrap : BaseUnityPlugin {
  [DllImport("kernel32",CharSet=CharSet.Unicode,SetLastError=true)] static extern IntPtr LoadLibraryW(string path);
  [DllImport("kernel32",ExactSpelling=true)] static extern IntPtr GetProcAddress(IntPtr lib,string name);
  [UnmanagedFunctionPointer(CallingConvention.Cdecl,CharSet=CharSet.Unicode)] delegate int ConvertOne(string src,int n,string dst,int m);
  [UnmanagedFunctionPointer(CallingConvention.Cdecl,CharSet=CharSet.Unicode)] delegate int VerifyOne(string src,int n,[In]byte[] hash);
  static ConvertOne pack;
  static VerifyOne verify;
  static string dest;
  static ManualLogSource log;
  static Harmony h;
  static readonly Dictionary<string,string> ready=new Dictionary<string,string>(StringComparer.OrdinalIgnoreCase);
  static readonly HashSet<string> served=new HashSet<string>(StringComparer.OrdinalIgnoreCase);
  static int used; static readonly ManualResetEvent preflight=new ManualResetEvent(false);
  internal class Row {
   internal string file,cache,previous; internal long prevSize; internal byte[] prevHash;
   internal long n,m;
   internal byte[] before,after;
   internal bool Valid(string path,long size,byte[] hash)=>File.Exists(path)&&new FileInfo(path).Length==size&&verify(path,path.Length,hash)==1;
  }
  static byte[] Hex(string hex){
   if(hex.Length!=64)throw new FormatException();
   byte[] b=new byte[32];for(int i=0;i<32;i++)b[i]=byte.Parse(hex.Substring(2*i,2),NumberStyles.HexNumber,CultureInfo.InvariantCulture);return b;
  }
  static List<Row> Catalogue(string root){
   var rows=new List<Row>();
   using(var reader=new StreamReader(typeof(Bootstrap).Assembly.GetManifestResourceStream("cache.txt"))){
    string line;while((line=reader.ReadLine())!=null){
     if(line.Length==0)continue;var x=line.Split('|');
     rows.Add(new Row{file=Path.GetFullPath(Path.Combine(root,x[0],x[1])),previous=x.Length==9?Path.Combine(dest,x[3]+".bundle"):null,prevSize=x.Length==9?long.Parse(x[7]):0,prevHash=x.Length==9?Hex(x[8]):null,cache=Path.Combine(dest,(x.Length==9?"61-":"")+x[3]+".bundle"),n=long.Parse(x[2]),m=long.Parse(x[4]),before=Hex(x[3]),after=Hex(x[5])});
    }
   }
   rows.Sort((a,b)=>a.n.CompareTo(b.n));return rows;
  }
  void Awake(){
   log=BepInEx.Logging.Logger.CreateLogSource("CelestiX.Memory");
   try{
    int requested=Mathf.Clamp(Config.Bind("Menu","TextureMipLimit",1,"0 keeps game quality, 1 skips highest mip for supported textures, 2 skips two.").Value,0,2);
    QualitySettings.asyncUploadPersistentBuffer=false;
    int current=QualitySettings.globalTextureMipmapLimit;
    if(requested>current)QualitySettings.globalTextureMipmapLimit=requested;
    log.LogInfo($"LX47TEX original={current} active={QualitySettings.globalTextureMipmapLimit}");
   }catch(Exception e){log.LogWarning("LX47TEX "+e.Message);}
   try{
    h=new Harmony("celestix.memory");
    InstallBudget();
    
    string native=Path.Combine(Path.GetDirectoryName(Info.Location),"lx_cache.bin");
    var lib=LoadLibraryW(native);
    if(lib==IntPtr.Zero)throw new System.ComponentModel.Win32Exception(Marshal.GetLastWin32Error());
    verify=(VerifyOne)Marshal.GetDelegateForFunctionPointer(GetProcAddress(lib,"lx_verify"),typeof(VerifyOne));
    pack=(ConvertOne)Marshal.GetDelegateForFunctionPointer(GetProcAddress(lib,"lx_pack"),typeof(ConvertOne));
    dest=Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),"LethalX","bundle-cache","v36");
    InitializeUnity();if(verify!=null)Register();var entries=Catalogue(Paths.PluginPath);
    var worker=new Thread(()=>Prepare(entries)){Name="CelestiX file cache",IsBackground=true,Priority=System.Threading.ThreadPriority.BelowNormal};
    worker.Start();
    if(File.Exists(entries[0].cache))preflight.WaitOne(5000);
   }catch(Exception e){log.LogWarning("LXCACHE originals: "+e);}
  }
  static void InitializeUnity(){
   try{
    int old=Shader.maximumChunksOverride;
    if(old<=0||old>2)Shader.maximumChunksOverride=2;
    log.LogInfo("LXCACHE shaderChunks="+Shader.maximumChunksOverride+" previous="+old);
    if(verify!=null)h.Patch(AccessTools.Method(typeof(AssetBundle),"LoadFromFileAsync",new[]{typeof(string)}),
      prefix:new HarmonyMethod(typeof(Bootstrap),nameof(OnLoad)));
   }catch(Exception e){log.LogWarning("LXCACHE default loading: "+e);}
  }
  static void OnLoad(ref string __0){
   if(string.IsNullOrEmpty(__0)||!__0.EndsWith(".lethalbundle",StringComparison.OrdinalIgnoreCase))return;
   try{
    string path=Path.GetFullPath(__0),cached;
    lock(ready){if(!ready.TryGetValue(path,out cached))return; served.Add(path);}
    if(!File.Exists(cached))return;
    __0=cached;
    int count=Interlocked.Increment(ref used);
    if(count==1||count%10==0||count==73)log.LogInfo("LXCACHE redirected="+count);
   }catch(Exception e){log.LogWarning(e.Message);}
  }
  static void Prepare(List<Row> rows){
   try{
    Directory.CreateDirectory(dest);
    var watch=System.Diagnostics.Stopwatch.StartNew();
    int skipped=0,created=0;
    var missing=new List<Row>();PrepareTiles(rows);
    foreach(var item in rows){
     if(!File.Exists(item.file)||new FileInfo(item.file).Length!=item.n){skipped++;continue;}
     if(!File.Exists(item.cache)){
      if(item.previous!=null&&item.Valid(item.file,item.n,item.before)&&item.Valid(item.previous,item.prevSize,item.prevHash))
       lock(ready)ready[item.file]=item.previous;
      missing.Add(item);continue;
     }
     if(!item.Valid(item.file,item.n,item.before)||!item.Valid(item.cache,item.m,item.after)){skipped++;continue;}
     lock(ready)ready[item.file]=item.cache;
    }
    preflight.Set();log.LogInfo("LXCACHE verified="+ready.Count+" missing="+missing.Count+" skipped="+skipped+" ms="+watch.ElapsedMilliseconds);
    PrepareTileAudio();
    if(missing.Count==0)return;
    var volume=new DriveInfo(Path.GetPathRoot(dest));
    Thread.CurrentThread.Priority=System.Threading.ThreadPriority.Lowest;
    // Never block a load waiting for conversion. First run may still use originals.
    foreach(var item in missing){
     if(volume.AvailableFreeSpace<item.m+2147483648L)break;
     if(!item.Valid(item.file,item.n,item.before))continue;
     string tmp=item.cache+"."+Guid.NewGuid().ToString("N")+".part";
     try{
      if(pack(item.file,item.file.Length,tmp,tmp.Length)!=1||!item.Valid(tmp,item.m,item.after))continue;
      if(File.Exists(item.cache))continue;
      File.Move(tmp,item.cache);created++;
      lock(ready)ready[item.file]=item.cache;
     }finally{if(File.Exists(tmp))File.Delete(tmp);}
    }
    log.LogInfo("LXCACHE built="+created+" ms="+watch.ElapsedMilliseconds);
   }catch(Exception e){preflight.Set();log.LogWarning("LXCACHE skipped: "+e.Message);}
  }
 }
}










