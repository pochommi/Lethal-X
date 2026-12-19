using System;
using System.Collections.Generic;
using System.IO;
using System.Reflection;
using BepInEx;
using BepInEx.Logging;
using Mono.Cecil;

namespace CelestiX.JsonBinding {
 public static class UnityJson {
  public static IEnumerable<string> TargetDLLs {get{yield return "Assembly-CSharp.dll";}}
  public static void Patch(AssemblyDefinition asm) {}
  public static void Initialize(){
   var log=Logger.CreateLogSource("CelestiX.Json");
   try{
    // FullNET has its own Json.NET for external translator processes. Unity uses a
    // different build with the same assembly identity, plus its AOT extensions.
    string path=Path.Combine(Paths.ManagedPath,"Newtonsoft.Json.dll");
    const string aot="Newtonsoft.Json.Utilities.AotHelper";
    const string id="Newtonsoft.Json, Version=13.0.0.0, Culture=neutral, PublicKeyToken=30ad4fe6b2a6aeed";
    foreach(var item in AppDomain.CurrentDomain.GetAssemblies()){
     if(!item.IsDynamic && item.FullName==id){
      if(item.GetType(aot)==null)log.LogWarning("Json.NET previously bound without Unity AotHelper");
      return;
     }
    }
    using(var meta=AssemblyDefinition.ReadAssembly(path)){
     if(meta.Name.FullName!=id || meta.MainModule.GetType(aot)==null)return;
    }
    if(Assembly.LoadFrom(path).GetType(aot)!=null)log.LogInfo("Unity Json.NET AOT ready");
   }catch(Exception e){log.LogWarning("Json.NET default loader: "+e.Message);}
  }
 }
}
