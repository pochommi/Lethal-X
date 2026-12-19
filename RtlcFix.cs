using System;
using System.Collections;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Reflection;
using System.Runtime.CompilerServices;
using System.Threading.Tasks;
using BepInEx;
using BepInEx.Configuration;
using HarmonyLib;
using UnityEngine;
using UnityEngine.Experimental.Rendering;
using UnityEngine.Rendering;
using UnityEngine.SceneManagement;

[assembly: AssemblyVersion("1.0.0.0")]

[BepInPlugin("celestix.rtlc","RTLC + RTLC.Mods FIXED","1.0.0")]
[BepInDependency("RTLC",BepInDependency.DependencyFlags.SoftDependency)]
[BepInDependency("RTLC.Mods",BepInDependency.DependencyFlags.SoftDependency)]
public sealed class RtlcFix:BaseUnityPlugin {
    const string Id="celestix.rtlc";
    const int CacheLimit=32*1024*1024;
    const double BudgetMs=1.5;
    const BindingFlags StaticMembers=BindingFlags.Public|BindingFlags.NonPublic|BindingFlags.Static;
    static RtlcFix instance;
    readonly Harmony harmony=new Harmony(Id);
    readonly List<Translation> readers=new List<Translation>();
    readonly HashSet<int> scheduled=new HashSet<int>();
    readonly ConditionalWeakTable<Texture2D,Translation> done=new ConditionalWeakTable<Texture2D,Translation>();
    readonly Stopwatch frame=new Stopwatch();
    int cacheBytes;
    bool pending;
    IEnumerator work;
    double worst;
    int faults;

    sealed class Translation {
        public ConfigEntry<bool> Enabled;
        public AssetBundle Bundle;
        public Dictionary<string,string> Paths=new Dictionary<string,string>(StringComparer.OrdinalIgnoreCase);
        public Dictionary<string,byte[]> Png=new Dictionary<string,byte[]>(StringComparer.OrdinalIgnoreCase);
    }
    sealed class Match {
        public Translation Reader;
        public string Path;
        public List<Texture2D> Targets=new List<Texture2D>();
    }

    // Only the two inspected versions. Leave any new RTLC code and other postfixes alone.
    static bool Supported(MethodInfo method) {
        if(method.Name!="Postfix"||method.DeclaringType?.FullName!="Patchers.PatchOnSceneLoad")return false;
        string mvid=method.Module.ModuleVersionId.ToString();
        return mvid=="08ab8721-8cfd-4abb-a36f-039e6012f2b5"||mvid=="070de388-5a1d-41fa-9d3f-8de541ee3718";
    }

    void Start() {
        var original=AccessTools.Method(typeof(StartOfRound),"SceneManager_OnLoadComplete1");
        if(original==null)return;
        var info=Harmony.GetPatchInfo(original);
        if(info==null)return;
        var methods=new List<MethodInfo>();
        foreach(var patch in info.Postfixes)
            if(Supported(patch.PatchMethod)&&!methods.Contains(patch.PatchMethod))methods.Add(patch.PatchMethod);
        if(methods.Count==0) { Logger.LogInfo("Патчи RTLC совместимой версии не найдены."); return; }

        instance=this;
        // Install our callback first. Both RTLC plugins use the SAME Harmony owner. Never unpatch by owner.
        harmony.Patch(original,postfix:new HarmonyMethod(typeof(RtlcFix),nameof(Schedule)));
        SceneManager.sceneUnloaded+=Unloaded;
        foreach(var method in methods) {
            try {
                var assembly=method.Module.Assembly;
                var bundle=assembly.GetType("BundleLoader",true).GetField("RTLCBundle",StaticMembers).GetValue(null) as AssetBundle;
                var enabled=assembly.GetType("RTLC.Configuration",true).GetProperty("IsPatchEnabled",StaticMembers).GetValue(null,null) as ConfigEntry<bool>;
                if(!bundle||enabled==null)continue;
                var source=new Translation { Enabled=enabled,Bundle=bundle };
                foreach(var path in bundle.GetAllAssetNames()) {
                    if(!path.EndsWith(".png",StringComparison.OrdinalIgnoreCase))continue;
                    source.Paths[Path.GetFileNameWithoutExtension(path)]=path;
                    source.Paths[Path.GetFileName(path)]=path;
                    source.Paths[path]=path;
                }
                if(source.Paths.Count==0)continue;
                harmony.Unpatch(original,method);
                readers.Add(source);
                Logger.LogInfo("LXRTLC "+assembly.GetName().Name+" indexed="+bundle.GetAllAssetNames().Length);
            } catch(Exception ex) { Logger.LogWarning("Оставлен исходный перевод RTLC. "+ex.Message); }
        }
    }

    static void Schedule(string __1) {
        if(!instance||instance.readers.Count==0)return;
        var scene=SceneManager.GetSceneByName(__1);
        // A host receives this callback once per peer for the same scene.
        if(scene.IsValid()&&!instance.scheduled.Add(scene.handle))return;
        instance.pending=true;
    }

    void Unloaded(Scene scene) {scheduled.Remove(scene.handle);}

    void Update() {
        if(work==null&&!pending)return;
        if(work==null) {
            pending=false;
            worst=0;
            faults=0;
            work=Run();
        }
        try {
            frame.Restart();
            bool more=work.MoveNext();
            worst=Math.Max(worst,frame.Elapsed.TotalMilliseconds);
            if(!more)work=null;
        } catch(Exception ex) {
            Logger.LogWarning("Ошибка смены локализованных текстур. "+ex);
            work=null;
        }
    }

    bool OverBudget()=>frame.Elapsed.TotalMilliseconds>=BudgetMs;

    // ImageConversion.EncodeArrayToPNG(Array, ...) is marked isThreadSafe in the shipped Unity bindings.
    // The encoder sees only an immutable managed pixel snapshot. All Unity objects stay on the main thread.
    static Task<byte[]> Encode(Texture2D image) {
        // The two shipped bundles contain 86 RGBA32 and 45 RGB24 textures. Take only mip 0.
        uint width=(uint)image.width,height=(uint)image.height;
        if(image.format!=TextureFormat.RGBA32&&image.format!=TextureFormat.RGB24)return null;
        bool rgb=image.format==TextureFormat.RGB24;
        var format=rgb?GraphicsFormat.R8G8B8_UNorm:GraphicsFormat.R8G8B8A8_UNorm;
        var pixels=image.GetPixelData<byte>(0).ToArray();
        return Task.Run(()=>ImageConversion.EncodeArrayToPNG(pixels,format,width,height,width*(rgb?3u:4u)));
    }

    static bool CanCopy(Texture2D src,Texture2D dst) {
        return (SystemInfo.copyTextureSupport&CopyTextureSupport.Basic)!=0&&src.width==dst.width&&src.height==dst.height
            &&src.graphicsFormat==dst.graphicsFormat&&src.mipmapCount==dst.mipmapCount&&(!dst.isReadable||src.isReadable);
    }

    void Applied(Texture2D target,Translation reader) {
        target.mipMapBias=-1f;
        done.Remove(target);
        done.Add(target,reader);
    }

    void Failed(Exception ex) {
        if(++faults<=2)Logger.LogWarning("RTLC, ошибка текстуры. "+ex.Message);
    }

    IEnumerator Run() {
        int changed=0,skipped=0,copied=0,encoded=0,matched=0;
        var grouped=new Dictionary<string,Match>(StringComparer.OrdinalIgnoreCase);
        bool hasSource=false;
        foreach(var r in readers)if(r.Enabled.Value&&r.Bundle)hasSource=true;
        if(!hasSource)yield break;

        // Snapshot once per scene, neither per player nor per translation bundle.
        var textures=Resources.FindObjectsOfTypeAll<Texture2D>();
        int total=textures.Length;
        yield return null;
        foreach(var target in textures) {
            if(OverBudget())yield return null;
            if(!target)continue;
            var name=target.name;
            if(string.IsNullOrEmpty(name))continue;
            for(int i=readers.Count-1;i>=0;i--) {
                var source=readers[i];
                if(!source.Enabled.Value||!source.Bundle||!source.Paths.TryGetValue(name,out var path))continue;
                if(done.TryGetValue(target,out var prior)&&source==prior) { skipped++; break; }
                var key=i+"|"+path;
                if(!grouped.TryGetValue(key,out var match))grouped.Add(key,match=new Match{Reader=source,Path=path});
                match.Targets.Add(target);
                matched++;
                break;
            }
        }
        textures=null;
        foreach(var group in grouped.Values) {
            if(OverBudget())yield return null;
            var source=group.Reader;
            if(!source.Enabled.Value||!source.Bundle)continue;
            AssetBundleRequest request;
            try { request=source.Bundle.LoadAssetAsync<Texture2D>(group.Path); }
            catch(Exception ex) { Failed(ex);continue; }
            while(!request.isDone)yield return null;
            var image=request.asset as Texture2D;
            if(!image)continue;
            source.Png.TryGetValue(group.Path,out var png);
            foreach(var target in group.Targets) {
                if(OverBudget())yield return null;
                if(!target||target==image||!source.Enabled.Value)continue;
                if(CanCopy(image,target)) {
                    try {
                        Graphics.CopyTexture(image,target);
                        Applied(target,source);
                        changed++;
                        copied++;
                        continue;
                    } catch(Exception ex) { Failed(ex); }
                }
                if(png==null) {
                    Task<byte[]> job=null;
                    try {
                        job=Encode(image);
                    } catch(Exception ex) { Failed(ex); }
                    if(job!=null) {
                        while(!job.IsCompleted)yield return null;
                        if(job.Status==TaskStatus.RanToCompletion)png=job.Result;
                        else if(job.Exception!=null)Failed(job.Exception.GetBaseException());
                    }
                    if(png==null||png.Length==0) {
                        // Fallback for non-standard texture formats. Never turn off the whole translation.
                        try { png=ImageConversion.EncodeToPNG(image); }
                        catch(Exception ex) { Failed(ex);break; }
                    }
                    if(png==null||png.Length==0)break;
                    encoded++;
                    if(cacheBytes+png.Length<=CacheLimit) {
                        source.Png[group.Path]=png;
                        cacheBytes+=png.Length;
                    }
                    yield return null;
                }
                if(!target||!source.Enabled.Value)continue;
                try {
                    if(ImageConversion.LoadImage(target,png)) {
                        Applied(target,source);
                        changed++;
                    } else faults++;
                } catch(Exception ex) { Failed(ex); }
                // A native upload cannot be preempted. Never issue several large decodes on one frame.
                yield return null;
            }
        }
        yield return null;
        Logger.LogInfo($"LXRTLC total={total} matched={matched} changed={changed} cached={skipped} copied={copied} encoded={encoded} bytes={cacheBytes} worstMs={worst:F1} faults={faults}");
    }

    void OnDestroy() {
        SceneManager.sceneUnloaded-=Unloaded;
        if(instance==this)instance=null;
    }
}
