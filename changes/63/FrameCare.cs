using BepInEx;
using HarmonyLib;
using System;
using System.Collections;
using System.Collections.Generic;
using System.Reflection;
using System.Reflection.Emit;
using UnityEngine;
using UnityEngine.Rendering;

[BepInPlugin("celestix.framecare","CelestiX FrameCare FIXED","1.8.0")]
[BepInDependency("ainavt.lc.lethalconfig")]
[DefaultExecutionOrder(31000)]
public sealed class FrameCare: BaseUnityPlugin {
 readonly Harmony hooks=new Harmony("celestix.framecare");
 sealed class Monitor {public Camera cam; public float next,period; public bool scheduled; public int frames; public bool paused,hidden;}
 readonly List<Monitor> monitors=new List<Monitor>();
 readonly HashSet<int> seen=new HashSet<int>();
 readonly float[] samples=new float[12000];
 int count,slow;
 float sum;
 string zone="";
 int cap;
 int outsideGoal;
 float elapsed48,regular48,originalLod48,appliedLod48;
 int frames48;
 bool active48;
 struct TerrainState48 {
  public Terrain t;
  public float error,detail,appliedError,appliedDetail;
  public void Restore(){
   if(!t)return;
   if(Mathf.Approximately(t.heightmapPixelError,appliedError))t.heightmapPixelError=error;
   if(Mathf.Approximately(t.detailObjectDistance,appliedDetail))t.detailObjectDistance=detail;
  }
 }
 readonly List<TerrainState48> ground48=new List<TerrainState48>();
 void Restore48(){
  regular48=elapsed48=0;frames48=0;
  if(!active48)return;
  active48=false;
  if(Mathf.Approximately(QualitySettings.lodBias,appliedLod48))QualitySettings.lodBias=originalLod48;
  foreach(var entry in ground48)entry.Restore();
  ground48.Clear();
 }
 void Budget48(bool outdoors){
  if(!outdoors||outsideGoal==0){Restore48();return;}
  if(active48)return;
  float dt=Time.unscaledDeltaTime;
  if(dt<=0||dt>.050f)return;
  elapsed48+=dt;regular48+=dt;frames48++;
  if(elapsed48<1.5f)return;
  float fps=frames48/regular48;
  elapsed48=regular48=0;frames48=0;
  int goal=Application.targetFrameRate>0?Math.Min(Application.targetFrameRate,outsideGoal):outsideGoal;
  if(fps>=goal*.9f)return;
  active48=true;
  originalLod48=QualitySettings.lodBias;
  appliedLod48=Mathf.Min(originalLod48,Mathf.Max(.65f,originalLod48*.75f));
  if(appliedLod48<originalLod48)QualitySettings.lodBias=appliedLod48;
  foreach(var t in Terrain.activeTerrains){
   if(!t)continue;
   var e=new TerrainState48{t=t,error=t.heightmapPixelError,detail=t.detailObjectDistance};
   e.appliedError=Mathf.Max(e.error,Mathf.Min(12f,e.error*1.6f));
   e.appliedDetail=Mathf.Min(e.detail,Mathf.Max(40f,e.detail*.65f));
   ground48.Add(e);
   if(e.appliedError!=e.error)t.heightmapPixelError=e.appliedError;
   if(e.appliedDetail!=e.detail)t.detailObjectDistance=e.appliedDetail;
  }
  Logger.LogInfo($"LX48 exterior fps={fps:F1} goal={goal} lod={originalLod48:F2}->{appliedLod48:F2} terrains={ground48.Count}");
 }
 BepInEx.Configuration.ConfigEntry<bool> showFps;
 Canvas fpsCanvas;
 UnityEngine.UI.Text fpsText;
 int fpsFrames;
 double fpsStart;
 void DisplayFps(){
  if(!showFps.Value){
   if(fpsCanvas){Destroy(fpsCanvas.gameObject);fpsCanvas=null;fpsText=null;}
   return;
  }
  double now=Time.realtimeSinceStartupAsDouble;
  if(!fpsCanvas){
   var root=new GameObject("CelestiX FPS",typeof(RectTransform),typeof(Canvas));
   DontDestroyOnLoad(root);
   fpsCanvas=root.GetComponent<Canvas>();
   fpsCanvas.renderMode=RenderMode.ScreenSpaceOverlay;
   fpsCanvas.sortingOrder=32000;
   var scaler=root.AddComponent<UnityEngine.UI.CanvasScaler>();
   scaler.uiScaleMode=UnityEngine.UI.CanvasScaler.ScaleMode.ScaleWithScreenSize;
   scaler.referenceResolution=new Vector2(1920,1080);
   scaler.matchWidthOrHeight=1;
   var label=new GameObject("FPS",typeof(RectTransform));
   label.transform.SetParent(root.transform,false);
   fpsText=label.AddComponent<UnityEngine.UI.Text>();
   fpsText.raycastTarget=false;
   fpsText.font=Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
   fpsText.fontSize=22;
   fpsText.fontStyle=FontStyle.Bold;
   fpsText.alignment=TextAnchor.UpperRight;
   var rect=fpsText.rectTransform;
   rect.anchorMin=rect.anchorMax=rect.pivot=Vector2.one;
   rect.anchoredPosition=new Vector2(-16,-12);
   rect.sizeDelta=new Vector2(180,40);
   label.AddComponent<UnityEngine.UI.Shadow>().effectColor=new Color(0,0,0,.9f);
   fpsFrames=0;fpsStart=now;
   return;
  }
  fpsFrames++;
  if(now-fpsStart<.5)return;
  fpsText.text=Math.Round(fpsFrames/(now-fpsStart)).ToString()+" FPS";
  fpsFrames=0;fpsStart=now;
 }
 void Awake(){
  showFps=Config.Bind("Интерфейс","Показывать FPS",false,"Частота кадров в правом верхнем углу экрана.");
  LethalConfig.LethalConfigManager.AddConfigItem(new LethalConfig.ConfigItems.BoolCheckBoxConfigItem(showFps,false));
  outsideGoal=Mathf.Clamp(Config.Bind("Exterior","Target",180,"Reduce outdoor LOD and terrain detail after sustained low FPS. Set 0 to disable.").Value,0,360);
  cap=Mathf.Clamp(Config.Bind("Monitors","RefreshHz",20,"MapCamera and HeadMountedCamera only. Set 0 to disable.").Value,0,60);
  foreach(var target in new[]{"EnemyAI:PlayerIsTargetable","PumaAI:RunTreeMode","PumaAI:Update"}){
   try{var method=AccessTools.Method(target);if(method!=null)hooks.Patch(method,transpiler:new HarmonyMethod(typeof(FrameCare),nameof(Trim)));}
   catch(Exception e){Logger.LogWarning(target+" "+e.Message);}
  }
  RenderPipelineManager.beginCameraRendering+=Rendered;
  StartCoroutine(Restore());
 }
 // Only replace the exact diagnostic expression. Keep labels and exception boundaries.
 static IEnumerable<CodeInstruction> Trim(IEnumerable<CodeInstruction> instructions){
  var il=new List<CodeInstruction>(instructions);
  for(int i=0;i<il.Count;i++){
   if(il[i].opcode!=OpCodes.Ldstr)continue;
   string s=il[i].operand as string;
   int n=s=="Targetable A"?1:s=="Set puma tree mode to idle; {0}"?5:s=="Stalking frozen. Client #{0} A; seenByPumaThroughTrees: {1}; hidingQuickly: {2}"?13:0;
   if(n==0||i+n>=il.Count||!(il[i+n].operand is MethodInfo m)||m.DeclaringType!=typeof(Debug)||m.Name!="Log"||m.GetParameters().Length!=1)continue;
   bool safe=true;
   for(int j=i+1;j<i+n;j++){
    var c=il[j];if(c.labels.Count!=0||c.blocks.Count!=0)safe=false;
    if(c.opcode==OpCodes.Call&&c.operand is MethodInfo f&&f.DeclaringType==typeof(string)&&f.Name=="Format")continue;
    if(c.opcode!=OpCodes.Ldarg_0&&c.opcode!=OpCodes.Ldloc_S&&c.opcode!=OpCodes.Ldloc&&c.opcode!=OpCodes.Ldfld&&c.opcode!=OpCodes.Ldelem_Ref&&c.opcode!=OpCodes.Box)safe=false;
   }
   if(!safe||il[i+n].labels.Count!=0)continue;
   for(int j=i;j<=i+n;j++){il[j].opcode=OpCodes.Nop;il[j].operand=null;}
  }
  return il;
 }
 static FrameCare instance;
 static int Ms()=> (int)(Time.realtimeSinceStartup*1000);
 readonly System.Text.StringBuilder stalls=new System.Text.StringBuilder(512);
 int last,begin,frames,peak,collections;string phase="orbit",slowest="-";int cost;
 static void Enter(System.Reflection.MethodBase __originalMethod,out int __state){
 __state=Ms();var s=instance;if(!s)return;
 string n=__originalMethod.Name;
 switch(n){
 case "StartGame":s.phase="load";break;
 case "GenerateNewFloor":s.phase="dungeon";break;
 case "FinishGeneratingLevel":s.phase="spawn";break;
 case "openingDoorsSequence":return;
 case "OnShipLandedMiscEvents":s.phase="landed";break;
 case "ShipLeave":s.phase="return";break;
 case "ShipHasLeft":s.phase="orbit";break;
 default:return;
 }
 s.Logger.LogInfo("LXMARK "+__state+" "+s.phase);
 }
 static void Done(System.Reflection.MethodBase __originalMethod,int __state){
 var s=instance;int d=Ms()-__state;if(s&&d>s.cost){s.cost=d;s.slowest=__originalMethod.Name.Replace("_","");}
 if(s&&d>=100)s.Logger.LogInfo("LXLOAD "+__originalMethod.DeclaringType.Name+"."+__originalMethod.Name+" "+d+"ms");
 }
 readonly FrameTiming[] timing=new FrameTiming[1];
 bool canTime;
 long busyMs;int busyFrames;
 float nextBudget;
 void Budget(int at,string area,long cpu){
  if(cpu>=0){busyMs+=cpu;busyFrames++;}
  if(at<nextBudget)return;
  nextBudget=at+5000;
  string detail="";
  if(canTime)try{
   if(FrameTimingManager.GetLatestTimings(1,timing)>0){
    var t=timing[0];
    detail=FormattableString.Invariant($" renderMs={t.cpuRenderThreadFrameTime:F2} gpuMs={t.gpuFrameTime:F2} presentMs={t.cpuMainThreadPresentWaitTime:F2}");
   }
   FrameTimingManager.CaptureFrameTimings();
  }catch{canTime=false;}
  Logger.LogInfo("LXBUDGET "+at+" "+area+" frames="+busyFrames+" cpuTotalMs="+busyMs+" target="+Application.targetFrameRate+" vsync="+QualitySettings.vSyncCount+detail);
  busyMs=busyFrames=0;
 }
 void Measure(string area){
 int at=Ms();long ticks=Cpu();long cpu=prevTicks==0||ticks==0?-1:ticks-prevTicks;prevTicks=ticks;int gc=GC.CollectionCount(0);
 Budget(at,area,cpu);
 if(last==0){begin=last=at;collections=gc;return;}
 int delta=at-last;last=at;frames++;peak=Math.Max(peak,delta);
 if(delta>=100&&cpu>=0)Logger.LogInfo("LXCPU "+at+" "+delta+" "+cpu);
 if(delta>=50)stalls.Append(at).Append(':').Append(delta).Append(':').Append(gc-collections).Append(':').Append(slowest).Append(':').Append(cost).Append(':').Append(phase).Append(',');
 collections=gc;slowest="-";cost=0;
 if(at-begin>=1000)Emit(area);
 }
 void Emit(string area){
 if(frames==0||last<=begin)return;
 Logger.LogInfo("LXFRAME "+last+" "+(last-begin)+" "+frames+" "+peak+" "+area+" "+phase+" "+UnityEngine.Profiling.Profiler.GetTotalAllocatedMemoryLong()/1048576+" "+stalls);
 frames=peak=0;begin=last;stalls.Length=0;
 }
 void Instrument(){
 instance=this;
 foreach(var method in new[]{"StartOfRound:SceneManager_OnLoadComplete1","UnityEngine.SceneManagement.SceneManager:Internal_SceneLoaded","Unity.Netcode.NetworkSceneManager:OnSceneLoaded","Unity.AI.Navigation.NavMeshSurface:UpdateNavMesh","RoundManager:LoadNewLevel","RoundManager:SpawnOutsideEnemies"}){
  try{var m=AccessTools.Method(method);if(m!=null&&m.GetMethodBody()!=null)hooks.Patch(m,new HarmonyMethod(typeof(FrameCare),nameof(Enter)){priority=Priority.First},new HarmonyMethod(typeof(FrameCare),nameof(Done)){priority=Priority.Last});}
  catch(Exception e){Logger.LogWarning(method+" "+e.Message);}
 }
 foreach(var method in new[]{"StartOfRound:StartGame","StartOfRound:openingDoorsSequence","StartOfRound:OnShipLandedMiscEvents","StartOfRound:ShipLeave","StartOfRound:ShipHasLeft","RoundManager:GenerateNewFloor","RoundManager:FinishGeneratingLevel","RoundManager:BakeDunGenNavMesh","RoundManager:SpawnCaveDoorLights","RoundManager:SetToCurrentLevelWeather","Unity.AI.Navigation.NavMeshSurface:BuildNavMesh","RoundManager:SpawnScrapInLevel","RoundManager:SpawnMapObjects","RoundManager:SpawnSyncedProps","RoundManager:GeneratedFloorPostProcessing","RoundManager:SpawnOutsideHazards","LazyLanding+Runner:RunJobs"}){
 try{var m=AccessTools.Method(method);if(m!=null)hooks.Patch(m,new HarmonyMethod(typeof(FrameCare),nameof(Enter)),new HarmonyMethod(typeof(FrameCare),nameof(Done)));}
 catch(Exception e){Logger.LogWarning(method+" "+e.Message);}
 }
 }

 bool menu;
 void SceneLoaded(UnityEngine.SceneManagement.Scene scene,UnityEngine.SceneManagement.LoadSceneMode mode){
 if(mode==UnityEngine.SceneManagement.LoadSceneMode.Single)seen.Clear();
 if(mode==UnityEngine.SceneManagement.LoadSceneMode.Single)menu=scene.name.IndexOf("MainMenu",StringComparison.OrdinalIgnoreCase)>=0;
 if(mode!=UnityEngine.SceneManagement.LoadSceneMode.Additive||!StartOfRound.Instance)return;
 var level=StartOfRound.Instance.currentLevel;
 if(level&&scene.name==level.sceneName)Logger.LogInfo("LXMARK "+Ms()+" scene");
 }
 Action<string> profileNote;
 FieldInfo roomsInstance,roomPlayers;
 float nextRoomCheck;
 bool inRooms;
 bool InsideRooms(ulong client,float now){
  if(roomsInstance==null||roomPlayers==null)return false;
  if(now<nextRoomCheck)return inRooms;
  nextRoomCheck=now+.2f;
  try{
   var room=roomsInstance.GetValue(null) as Component;
   inRooms=room&&roomPlayers.GetValue(room) is Unity.Netcode.NetworkList<ulong> ids&&ids.Contains(client);
  }catch{inRooms=false;}
  return inRooms;
 }
 void Start(){profileNote=s=>Logger.LogInfo(s);CrewProfiler.Init(hooks,Mathf.Clamp(Config.Bind("Profiler","SampleEvery",7,"0 disables sampling; 1 samples every frame").Value,0,120),profileNote);UnityEngine.SceneManagement.SceneManager.sceneLoaded+=SceneLoaded;Instrument();
  try{canTime=FrameTimingManager.IsFeatureEnabled();}catch{canTime=false;}
  foreach(var a in AppDomain.CurrentDomain.GetAssemblies()){
   if(a.IsDynamic||a.GetName().Name!="LC-Backrooms-Renewed"||a.ManifestModule.ModuleVersionId.ToString()!="5e23b726-f2cc-4177-b736-79460c71e521")continue;
   try{
    var t=a.GetType("VELDDev.BackroomsRenewed.Generation.CellBehaviour");
 var room=a.GetType("VELDDev.BackroomsRenewed.BackroomsManagement.Backrooms");
 roomsInstance=AccessTools.Field(room,"Instance");roomPlayers=AccessTools.Field(room,"PlayersInBackrooms");
 foreach(var name in new[]{"SetupBackroomsClientRpc","BuildVariantLayout"}){
 var method=AccessTools.Method(room,name);
 if(method!=null)hooks.Patch(method,new HarmonyMethod(typeof(FrameCare),nameof(Enter)),new HarmonyMethod(typeof(FrameCare),nameof(Done)));
 }
    hooks.Patch(AccessTools.Method(t,"InitializeClientRpc"),transpiler:new HarmonyMethod(typeof(FrameCare),nameof(TrimCell)));
   }catch(Exception e){Logger.LogWarning(e.Message);}
  }
 }
 StartOfRound bound;
 void Descent(){phase="descent";Logger.LogInfo("LXMARK "+Ms()+" descent");}
 void BindRound(StartOfRound round){
 if(bound==round)return;
 if(bound)bound.StartedLandingShip-=Descent;
 bound=round;if(bound)bound.StartedLandingShip+=Descent;
 }
 [System.Runtime.InteropServices.DllImport("kernel32.dll")]static extern IntPtr GetCurrentThread();
 [System.Runtime.InteropServices.DllImport("kernel32.dll")]static extern bool GetThreadTimes(IntPtr handle,out long creation,out long exit,out long kernel,out long user);
 long prevTicks;
 static long Cpu(){
 return GetThreadTimes(GetCurrentThread(),out long a,out long b,out long kernel,out long user)?(kernel+user)/10000:0;
 }
 static IEnumerable<CodeInstruction> TrimCell(IEnumerable<CodeInstruction> input,ILGenerator generator){
 var il=new List<CodeInstruction>(input);
 foreach(string text in new[]{"Initializing cell ceiling has {0} materials","Cell {0} initialized with light source disabled.","Cell {0} initialized with light source enabled."}){
 int i=il.FindIndex(x=>x.opcode==OpCodes.Ldstr&&x.operand as string==text);
 int end=i+(text.StartsWith("Initializing")?8:5);
 if(i<2||end>=il.Count||!(il[i-2].operand is MethodInfo first)||first.Name!="get_Instance"||
 !(il[end].operand is MethodInfo log)||!log.Name.StartsWith("Log")||il.GetRange(i-2,end-i+3).Exists(c=>c.labels.Count>0||c.blocks.Count>0))continue;
 for(int k=i-2;k<=end;k++){il[k].opcode=OpCodes.Nop;il[k].operand=null;}
 }
 var reads=il.FindAll(c=>c.operand is MethodInfo m&&m.Name=="get_materials");
 if(reads.Count==3){
 var temp=generator.DeclareLocal(typeof(Material[]));
 foreach(var c in reads){
 int n=il.IndexOf(c);
 if(c==reads[0])il.InsertRange(n+1,new[]{new CodeInstruction(OpCodes.Dup),new CodeInstruction(OpCodes.Stloc,temp)});
 else{c.opcode=OpCodes.Pop;c.operand=null;il.Insert(n+1,new CodeInstruction(OpCodes.Ldloc,temp));}
 }
 }
 return il;
 }


 void Rendered(ScriptableRenderContext ctx,Camera cam){
  if(!cam||!cam.targetTexture)return;
  foreach(var m in monitors)if(m.cam==cam){m.frames++;return;}
  if(!seen.Add(cam.GetInstanceID()))return;
  if(cam.name=="MapCamera"||cam.name=="HeadMountedCamera")monitors.Add(new Monitor{cam=cam,frames=1});
 }
 readonly Plane[] screenPlanes=new Plane[6];
 bool Hidden(ManualCameraRenderer display,Camera cam){
  if(!display||!display.mesh||display.overrideCameraForOtherUse||display.overrideRadarCameraOnAlways)return false;
  if(display.cam!=cam&&display.mapCamera!=cam&&display.headMountedCam!=cam)return false;
  return !GeometryUtility.TestPlanesAABB(screenPlanes,display.mesh.bounds)&&
    (!display.mesh2||!GeometryUtility.TestPlanesAABB(screenPlanes,display.mesh2.bounds));
 }
 // Frame time is unscaled. Avoid feedback from one long load or a single missed frame.
 float rolling=1f/60f;
 static int Rate42(int cap,float dt,bool priority){
  if(priority)return cap;
  int budget=dt>=.023f?8:dt>=.016f?10:dt>=.011f?12:dt>=.0084f?15:20;
  return Math.Min(cap,budget);
 }
 static float Deadline42(float now,float previous,float period){
  // Drop missed slots instead of queuing multiple expensive renders after a stall.
  return previous+period<=now?now+period:previous+period;
 }
 void Schedule42(StartOfRound round,GameNetcodeStuff.PlayerControllerB pl,float now,bool test){
  if(cap==0||monitors.Count==0)return;
  float dt=Time.unscaledDeltaTime;
  if(dt>0f&&dt<.1f)rolling+=.045f*(dt-rolling);
  var display=round.mapScreen;
  bool priority=pl.inTerminalMenu||(display&&(display.overrideCameraForOtherUse||display.overrideRadarCameraOnAlways));
  int hz=Rate42(cap,rolling,priority);
  Camera main=null;bool queried=false,planes=false;
  Monitor due=null;
  // A single offscreen pass per frame. The earliest deadline wins; a visible
  // monitor gets immediate priority when the player turns back to it.
  for(int i=monitors.Count-1;i>=0;i--){
   var m=monitors[i];var cam=m.cam;
   if(!cam){monitors.RemoveAt(i);continue;}
   m.scheduled=false;
   if(!cam.enabled||!cam.targetTexture||cam==pl.gameplayCamera||cam==round.activeCamera)continue;
   if(!queried){main=Camera.main;queried=true;}
   if(cam==main)continue;
   if(test&&!planes){GeometryUtility.CalculateFrustumPlanes(pl.gameplayCamera,screenPlanes);planes=true;}
   bool hidden=test&&Hidden(display,cam);
   if(hidden!=m.hidden){m.next=hidden?now+1:now-.1f;m.hidden=hidden;}
   m.period=hidden?1f:1f/hz;
   m.scheduled=true;
   if(now>=m.next&&(due==null||m.next<due.next))due=m;
  }
  foreach(var m in monitors){
   if(!m.scheduled)continue;
   if(m==due){m.next=Deadline42(now,m.next,m.period);continue;}
   m.cam.enabled=false;m.paused=true;
  }
 }
 string summary;
 void Update(){DisplayFps();Resume();if(summary!=null){var note=System.Threading.Interlocked.Exchange(ref summary,null);if(note!=null)Logger.LogInfo(note);}}
 void LateUpdate(){
  var round=StartOfRound.Instance;BindRound(round);
  if(!round||!round.localPlayerController){
   Restore48();bool track=menu&&!round;
   CrewProfiler.Tick(track?"menu":"",Time.realtimeSinceStartup,profileNote);
   if(track){phase="menu";Measure("menu");}
   else if(last!=0){Emit(phase=="menu"?"menu":zone);last=0;prevTicks=0;}
   return;
  }
  if(phase=="menu"){Emit("menu");last=0;prevTicks=0;phase="orbit";}
  var pl=round.localPlayerController;
  float now=Time.unscaledTime;
  bool test=cap>0&&monitors.Count>0&&!pl.isPlayerDead&&!pl.inTerminalMenu&&pl.gameplayCamera&&round.activeCamera==pl.gameplayCamera;
  
  Schedule42(round,pl,now,test);
  string z=pl.isPlayerDead?"spectator":InsideRooms(pl.playerClientId,now)?"backrooms":pl.isInsideFactory?"facility":pl.isInHangarShipRoom?"ship":"outside";
  Budget48(z=="outside"&&(phase=="landed"||phase=="descent")); CrewProfiler.Tick(phase=="landed"?z:phase,Time.realtimeSinceStartup,profileNote);Measure(z);if(z!=zone){zone=z;sum=0;slow=count=0;foreach(var m in monitors)m.frames=0;return;}
  float dt=Time.unscaledDeltaTime;if(dt<=0)return;
  sum+=dt;samples[count++]=dt*1000;if(dt>.05f)slow++;
  if(sum<30&&count<samples.Length)return;
  QueueSummary();sum=0;slow=count=0;
 }
 void QueueSummary(){
  var copy=new float[count];Array.Copy(samples,copy,count);
  string cams="";
  foreach(var m in monitors){cams+=" "+m.cam.name+"="+(m.frames/sum).ToString("F1");m.frames=0;}
  string localZone=zone;float fps=count/sum;int stutters=slow;long mb=UnityEngine.Profiling.Profiler.GetTotalAllocatedMemoryLong()/1048576;
  System.Threading.ThreadPool.QueueUserWorkItem(_=>{
   Array.Sort(copy);System.Threading.Interlocked.Exchange(ref summary,$"zone={localZone} fps={fps:F1} p99ms={copy[(copy.Length-1)*99/100]:F1} over50ms={stutters} unityMiB={mb}"+cams);
  });
  sum=0;slow=count=0;
 }
 void Resume(){foreach(var m in monitors)if(m.paused){if(m.cam)m.cam.enabled=true;m.paused=false;}}
 IEnumerator Restore(){var end=new WaitForEndOfFrame();while(true){yield return end;Resume();}}
 void OnDisable(){Restore48();CrewProfiler.Flush(profileNote);Emit(zone);last=0;Resume();}
 void OnDestroy(){if(fpsCanvas)Destroy(fpsCanvas.gameObject);Restore48();UnityEngine.SceneManagement.SceneManager.sceneLoaded-=SceneLoaded;BindRound(null);RenderPipelineManager.beginCameraRendering-=Rendered;Resume();hooks.UnpatchSelf();}
}




// Included in FrameCare. Only the main Unity thread writes the counters.
internal static class CrewProfiler {
 internal class Meter {
  public string group,name;
  public long ticks,bytes,peak,calls;
 }
 internal struct Sample {public Meter meter;public long start,mem,nested,allocated;}
 static readonly Dictionary<MethodBase,Meter> map=new Dictionary<MethodBase,Meter>();
 static Func<long> allocated;
 static int thread,interval,frame,samples;
 static long nested,used;
 static bool capture;
 static float next;
 static string area="orbit";
 static readonly string[] targets={
 "Game|PlayerControllerB|Update,LateUpdate,FixedUpdate",
 "Game|HUDManager|Update","Game|RoundManager|Update","Game|StartOfRound|Update",
 "Game|EnemyAI|Update","Game|MaskedPlayerEnemy|Update,DoAIInterval",
 "LethalIntelligence|MaskedAIRevamp|FixedUpdate,LateUpdate","LethalIntelligence|GlobalItemList|Update",
 "ModelReplacementAPI|BodyReplacementBase|LateUpdate,UpdateItemTransform",
 "DreadAmbience|ScareDirector|Update,RefreshSceneCache","DreadAmbience|DreadDirector|Update",
 "DreadAmbience|GameSounds|Build","Game|ManualCameraRenderer|Update,LateUpdate",
 "Game|MenuManager|Update","Game|Terminal|Update","Game|TimeOfDay|Update",
 "TooManyEmotes|EmoteControllerPlayer|Update,LateUpdate","TooManyEmotes|EmoteController|LateUpdate",
 "OpenBodyCams|BodyCamComponent|LateUpdate","OpenBodyCams|OverlayManager|Update",
 "CullFactory|CullingMethod|Update,LateUpdate",
 "LC-Backrooms-Renewed|Backrooms|FixedUpdate"};
 internal static void Init(Harmony h,int every,Action<string> note){
 if(every<=0)return;
 interval=every;thread=System.Threading.Thread.CurrentThread.ManagedThreadId;
 try{var m=typeof(GC).GetMethod("GetAllocatedBytesForCurrentThread",Type.EmptyTypes);
 if(m!=null){allocated=(Func<long>)Delegate.CreateDelegate(typeof(Func<long>),m);allocated();}}catch{allocated=null;}
 foreach(var asm in AppDomain.CurrentDomain.GetAssemblies()){
 if(asm.IsDynamic)continue;
 string key=asm.GetName().Name;if(key=="Assembly-CSharp")key="Game";
 Type[] types=null;
 foreach(string row in targets){
 var fields=row.Split('|');if(fields[0]!=key)continue;
 if(types==null)try{types=asm.GetTypes();}catch(ReflectionTypeLoadException e){types=e.Types;}catch{break;}
 var type=Array.Find(types,t=>t!=null&&t.Name==fields[1]);if(type==null)continue;
 foreach(string method in fields[2].Split(',')){
 try{
 var m=type.GetMethod(method,BindingFlags.DeclaredOnly|BindingFlags.Instance|BindingFlags.Static|BindingFlags.Public|BindingFlags.NonPublic,null,Type.EmptyTypes,null);
 if(m==null||m.IsAbstract||m.ContainsGenericParameters||m.GetMethodBody()==null||map.ContainsKey(m))continue;
 map.Add(m,new Meter{group=key,name=type.Name+"."+method});
 try{h.Patch(m,new HarmonyMethod(typeof(CrewProfiler),nameof(Before)){priority=Priority.First},new HarmonyMethod(typeof(CrewProfiler),nameof(After)){priority=Priority.Last});}
 catch{map.Remove(m);throw;}
 }catch(Exception e){note("LXPROF skip "+method+" "+e.GetType().Name);}
 }
 }
 }
 note("LXPROF hooks="+map.Count+" interval="+interval+" alloc="+(allocated!=null));
 }
 static void Before(MethodBase __originalMethod,out Sample __state){
 __state=default;
 if(!capture||System.Threading.Thread.CurrentThread.ManagedThreadId!=thread||!map.TryGetValue(__originalMethod,out var m))return;
 __state.meter=m;__state.nested=nested;__state.allocated=used;
 __state.mem=allocated==null?0:allocated();
 __state.start=System.Diagnostics.Stopwatch.GetTimestamp();
 }
 static void After(Sample __state){
 var m=__state.meter;if(m==null)return;
 long dt=Math.Max(0,System.Diagnostics.Stopwatch.GetTimestamp()-__state.start-(nested-__state.nested));
 long mem=allocated==null?0:Math.Max(0,allocated()-__state.mem-(used-__state.allocated));
 nested+=dt;used+=mem;m.ticks+=dt;m.bytes+=mem;m.calls++;m.peak=Math.Max(m.peak,dt);
 }
 static long Us(long ticks)=> (long)Math.Round(ticks*(1000000.0/System.Diagnostics.Stopwatch.Frequency));
 internal static void Tick(string zone,float time,Action<string> note){
 if(interval==0)return;
 if(capture)samples++;
 capture=false;
 if(area!=zone||time>=next){Flush(note);area=zone;next=time+15;}
 nested=used=0;
 capture=zone!=""&&++frame%interval==0;
 }
 internal static void Flush(Action<string> note){
 capture=false;
 if(samples==0)return;
 var b=new System.Text.StringBuilder("LXPROF ").Append(area).Append(' ').Append(samples).Append(' ');
 foreach(var m in map.Values){
 if(m.calls==0)continue;
 b.Append(m.group).Append(':').Append(m.name).Append(':').Append(m.calls).Append(':').Append(Us(m.ticks)).Append(':').Append(Us(m.peak)).Append(':').Append(allocated==null?-1:m.bytes).Append(',');
 m.ticks=m.peak=m.calls=m.bytes=0;
 }
 note(b.ToString());samples=0;
 }
}

