using System;
using System.Collections.Generic;
using System.Reflection;
using System.Reflection.Emit;
using BepInEx;
using HarmonyLib;
using UnityEngine;
using TerraMesh;
using TerraMesh.Utils;

[BepInPlugin("celestix.radar","Universal Radar FIXED","1.1.0")]
[BepInDependency("ScienceBird.UniversalRadar")]
[BepInDependency("voxx.TerraMesh")]
public class FastRadar:BaseUnityPlugin{
 static FieldInfo material;
 void Awake(){
 var t=AccessTools.TypeByName("UniversalRadar.Patches.RadarContourPatches");
 if(t==null||t.Module.ModuleVersionId.ToString()!="592d281e-3202-4f46-8852-73bb9b3b3096")return;
 material=AccessTools.Field(t,"contourMaterial");
 new Harmony("celestix.radar").Patch(AccessTools.Method(t,"MeshifyTerrains"),transpiler:new HarmonyMethod(typeof(FastRadar),nameof(Replace)));
 }
 static IEnumerable<CodeInstruction> Replace(IEnumerable<CodeInstruction> instructions){
 foreach(var c in instructions){
 if(c.opcode==OpCodes.Call&&c.operand is MethodInfo m&&m.DeclaringType==typeof(TerraMeshExtensions)&&m.Name=="Meshify"&&m.GetParameters().Length==2)c.operand=AccessTools.Method(typeof(FastRadar),nameof(Build));
 yield return c;
 }}
 static GameObject Build(Terrain terrain,TerraMeshConfig cfg){
 GameObject go=null; Mesh mesh=null;
 try{
 var timer=System.Diagnostics.Stopwatch.StartNew();
 var d=terrain.terrainData;int n=d.heightmapResolution;
 var mat=material.GetValue(null) as Material;
 if(mat&&n>=2&&n<=1025&&d.holesResolution==n-1){
 var h=d.GetHeights(0,0,n,n);var solid=d.GetHoles(0,0,n-1,n-1);
 var size=d.size;var v=new Vector3[n*n];var uv=new Vector2[v.Length];
 int count=-1;var indices=new int[6*(n-1)*(n-1)];
 try{
 var core=AccessTools.TypeByName("ParallelCore");
 var method=core?.GetMethod("TerrainGrid",BindingFlags.Static|BindingFlags.Public);
 if(method!=null)count=(int)method.Invoke(null,new object[]{n,size,h,solid,v,uv,indices});
 }catch(Exception e){UnityEngine.Debug.LogWarning("LXRADAR native fallback "+e.Message);}
 bool native=count>=0;
 if(!native){
 float unit=1f/(n-1);
 for(int z=0,i=0;z<n;z++)for(int x=0;x<n;x++,i++){
 uv[i]=new Vector2(x*unit,z*unit);
 v[i]=new Vector3(x*unit*size.x,h[z,x]*size.y,z*unit*size.z);
 }
 RadarGrid.Indices(n,solid,out count,indices);
 }
 if(count>0){
 mesh=new Mesh{name="CelestiX radar grid",indexFormat=UnityEngine.Rendering.IndexFormat.UInt32};
 mesh.vertices=v;mesh.uv=uv;mesh.SetIndices(indices,0,count,MeshTopology.Triangles,0,true);mesh.RecalculateNormals();
 go=new GameObject(terrain.name+"_Radar"){layer=14};
 go.transform.SetParent(terrain.transform.parent,false);
 go.transform.localPosition=terrain.transform.localPosition;
 go.AddComponent<MeshFilter>().sharedMesh=mesh;
 var renderer=go.AddComponent<MeshRenderer>();renderer.sharedMaterial=mat;renderer.shadowCastingMode=UnityEngine.Rendering.ShadowCastingMode.Off;
 UnityEngine.Debug.Log("LXRADAR "+terrain.name+" grid="+n+" indices="+count+" ms="+timer.ElapsedMilliseconds+" rust="+native);
 return go;
 }}}
 catch(Exception e){if(go)Destroy(go);if(mesh)Destroy(mesh);UnityEngine.Debug.LogWarning("LXRADAR fallback "+e.Message);}
 return TerraMeshExtensions.Meshify(terrain,cfg);
 }
}
public static class RadarGrid{
 public static int[] Indices(int n,bool[,] solid,out int count,int[] existing=null){
 var a=existing??new int[6*(n-1)*(n-1)];int k=0;
 for(int z=0;z<n-1;z++)for(int x=0;x<n-1;x++){
 if(!solid[z,x])continue;
 int i=z*n+x;
 a[k++]=i;a[k++]=i+n;a[k++]=i+1;
 a[k++]=i+1;a[k++]=i+n;a[k++]=i+n+1;
 }
 count=k;return a;
 }
}


