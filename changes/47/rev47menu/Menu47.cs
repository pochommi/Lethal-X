using System;
using System.Collections;
using System.Runtime.InteropServices;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.Profiling;

namespace CelestiX.Memory {
 public sealed partial class Bootstrap {
  [StructLayout(LayoutKind.Sequential)] struct Counters {
   public uint cb, faults;
   public UIntPtr peak, working, poolPeak, pool, nonPagedPeak, nonPaged, page, peakPage, commit;
  }
  [DllImport("psapi.dll")] static extern bool GetProcessMemoryInfo(IntPtr process, out Counters data, uint length);
  static void ReportMenu(string stage){
   try{
    string stats="";
    if(GetProcessMemoryInfo(new IntPtr(-1),out var mem,(uint)Marshal.SizeOf(typeof(Counters))))
     stats=$" wsMiB={mem.working.ToUInt64()>>20} peakMiB={mem.peak.ToUInt64()>>20} privateMiB={mem.commit.ToUInt64()>>20}";
    log.LogInfo($"LXMENU47 {stage}{stats} unityMiB={Profiler.GetTotalAllocatedMemoryLong()>>20} reservedMiB={Profiler.GetTotalReservedMemoryLong()>>20} monoMiB={Profiler.GetMonoUsedSizeLong()>>20} monoHeapMiB={Profiler.GetMonoHeapSizeLong()>>20} textureMiB={Texture.currentTextureMemory>>20} mip={QualitySettings.globalTextureMipmapLimit} gfxMiB={Profiler.GetAllocatedMemoryForGraphicsDriver()>>20}");
   }catch(Exception e){log.LogWarning("LXMENU47 counters "+e.GetType().Name);}
  }
  void BeginMenuReport(){
   try{
    ReportMenu("start");
    if(Config.Bind("Menu","ReportMemory",true,"Report memory after the main menu stabilizes.").Value)
     StartCoroutine(FirstMenuReport());
   }catch(Exception e){log.LogWarning("LXMENU47 disabled "+e.GetType().Name);}
  }
  IEnumerator FirstMenuReport(){
   var wait=new WaitForSecondsRealtime(1);
   int ticks=0, stable=0, count=-1,frames=0;
   long last=0;
   bool entered=false;
   while(++ticks<=180){
    yield return wait;
    if(StartOfRound.Instance)yield break;
    var scene=SceneManager.GetActiveScene();
    if(!scene.isLoaded||scene.name!="MainMenu"){
     if(entered)yield break;
     continue;
    }
    if(!entered){entered=true;ReportMenu("entered");}
    long current=Profiler.GetTotalAllocatedMemoryLong()>>20;
    int bundles=System.Threading.Volatile.Read(ref used);
    bool quiet=Math.Abs(current-last)<=16 && bundles==count && Time.frameCount-frames>=10;
    stable=quiet?stable+1:0;
    count=bundles;last=current;frames=Time.frameCount;
    if(stable<5)continue;
    ReportMenu("settled");
    yield break;
   }
  }
 }
}

