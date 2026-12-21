using System;
using System.Collections;
using System.Collections.Generic;
using BepInEx;
using HarmonyLib;
using UnityEngine;
using UnityEngine.UI;
using UnityEngine.EventSystems;
using Unity.Netcode;
using Unity.Collections;
using UnityEngine.AI;
using U=UnityEngine.Object;

namespace CelestiX.Sandbox {
 [BepInDependency("VirusTLNR.LethalIntelligence",BepInDependency.DependencyFlags.SoftDependency)]
 [BepInPlugin("celestix.sandbox","CelestiX Sandbox","1.1.0")]
 public sealed class Plugin:BaseUnityPlugin {
  const string Marker="CelestiX.Sandbox.v1", Channel="CelestiX.Sandbox.Mode.v1";
  const int Balance=10000000;
  static Plugin self;
  static string choice,launch;
  static bool enabledChoice,hostMode,guestMode;
  static GameObject prompt;
  static SaveFileUISlot selected;
  static string offered;
  static bool resume;
  static MenuManager menu;
  static NetworkManager network;
  static CustomMessagingManager messages;
  static Terminal terminal;
  static StartOfRound round;
  static bool spawned,answered;
  static float nextAsk,nextTick;
  static readonly Harmony hooks=new Harmony("celestix.sandbox");
  public static bool Active {
   get{
    var net=NetworkManager.Singleton;
    if(!net||!net.IsListening||!round||round!=StartOfRound.Instance)return false;
    return net.IsServer?hostMode:guestMode;
   }
  }
  public static bool DayOne=>Active&&network&&network.IsServer&&round.gameStats!=null&&round.gameStats.daysSpent==0;
  static string FileName=>GameNetworkManager.Instance?GameNetworkManager.Instance.currentSaveFileName:null;
  static bool Standard(string name)=>name=="LCSaveFile1"||name=="LCSaveFile2"||name=="LCSaveFile3";
  static bool Empty(string name)=>Standard(name)&&!ES3.FileExists(name);
  static bool Saved(string name){
   if(!Standard(name))return false;
   try{return ES3.FileExists(name)&&ES3.Load(Marker,name,false);}
   catch(Exception e){self.Logger.LogWarning("LXSANDBOX save "+e.Message);return false;}
  }
  void Awake(){
   self=this;
   void Install(Type type,string name,string pre=null,string post=null){
    var source=AccessTools.DeclaredMethod(type,name);
    if(source==null)throw new MissingMethodException(type.FullName,name);
    hooks.Patch(source,prefix:pre==null?null:new HarmonyMethod(typeof(Plugin),pre),postfix:post==null?null:new HarmonyMethod(typeof(Plugin),post));
   }
   Install(typeof(MenuManager),"ClickHostButton",nameof(ResetChoice));
   Install(typeof(MenuManager),"ConfirmHostButton",nameof(Confirm));
   Install(typeof(SaveFileUISlot),"SetFileToThis",null,nameof(Picked));
   Install(typeof(SaveFileUISlot),"OnEnable",null,nameof(Label));
   Install(typeof(DeleteFileButton),"DeleteFile",null,nameof(ResetChoice));
   Install(typeof(GameNetworkManager),"SaveGameValues",null,nameof(Persist));
   Install(typeof(StartOfRound),"Start",nameof(EnterRound));
   Install(typeof(Terminal),"Start",null,nameof(Track));
   Install(typeof(MenuManager),"Start",nameof(ResetSession));
   Install(typeof(TimeOfDay),"SetNewProfitQuota",nameof(AllowQuota));
   Install(typeof(TimeOfDay),"UpdateProfitQuotaCurrentTime",nameof(ShowQuota));
   Install(typeof(StartOfRound),"PassTimeToNextDay",nameof(BeforeNewDay));
   Install(typeof(HUDManager),"DisplayDaysLeft",nameof(AllowQuota));
   Logger.LogInfo("LXSANDBOX slot prompt ready");
  }
  void Start(){
   MaskRules.Install(hooks,Logger);
   var t=AccessTools.TypeByName("TooManyEmotes.UnlockableEmote");
   if(t!=null)hooks.Patch(AccessTools.PropertyGetter(t,"price"),postfix:new HarmonyMethod(typeof(Plugin),nameof(Price)));
   else Logger.LogWarning("LXSANDBOX TooManyEmotes unavailable");
  }
  // No deadline in this slot. Keep a positive denominator for mods calculating
  // sales/progress ratios, and let vanilla run OnDayChanged and revive everyone.
  static bool AllowQuota()=>!Active;
  static void BeforeNewDay(){if(Active)HoldQuota(TimeOfDay.Instance);}
  static bool ShowQuota(TimeOfDay __instance){
   if(!Active)return true;
   HoldQuota(__instance);
   return false;
  }
  static void HoldQuota(TimeOfDay clock){
   if(!clock||!round||clock.totalTime<=0)return;
   clock.timeUntilDeadline=clock.totalTime*3f;
   clock.daysUntilDeadline=3;clock.hoursUntilDeadline=0;
   if(round.profitQuotaMonitorText&&round.profitQuotaMonitorText.text!="КВОТА\nОТКЛЮЧЕНА")
    round.profitQuotaMonitorText.text="КВОТА\nОТКЛЮЧЕНА";
   if(round.deadlineMonitorText&&round.deadlineMonitorText.text!="СРОК\nБЕЗ ЛИМИТА")
    round.deadlineMonitorText.text="СРОК\nБЕЗ ЛИМИТА";
  }
  static void Price(ref int __result){if(Active)__result=0;}
  static void ResetChoice(){
   choice=launch=offered=null;enabledChoice=false;selected=null;
   if(prompt){prompt.SetActive(false);U.Destroy(prompt);}prompt=null;
  }
  static void Label(SaveFileUISlot __instance,string ___fileString){
   if(__instance.fileStatsText&&Saved(___fileString))__instance.fileStatsText.text="ПЕСОЧНИЦА";
  }
  static void Picked(SaveFileUISlot __instance,string ___fileString){
   if(prompt||___fileString!=FileName||!Empty(___fileString))return;
   var mm=U.FindObjectOfType<MenuManager>();
   if(!mm||mm.requestingLeaderboard||!mm.HostSettingsScreen.activeInHierarchy)return;
   selected=__instance;
   Offer(mm,false);
  }
  static bool Confirm(MenuManager __instance){
   if(prompt)return false;
   launch=null;
   if(string.IsNullOrEmpty(__instance.lobbyNameInputField.text))return true;
   string file=FileName;
   if(!Empty(file))return true;
   if(choice!=file){selected=null;Offer(__instance,true);return false;}
   if(enabledChoice)launch=file;
   return true;
  }
  static RectTransform Panel(Transform parent,string name,float x,float y,float width,float height,Color bg){
   var obj=new GameObject(name,typeof(RectTransform),typeof(Image));
   var rt=obj.GetComponent<RectTransform>();rt.SetParent(parent,false);
   rt.anchorMin=rt.anchorMax=new Vector2(.5f,.5f);
   rt.anchoredPosition=new Vector2(x,y);rt.sizeDelta=new Vector2(width,height);
   obj.GetComponent<Image>().color=bg;return rt;
  }
  static void TextLine(RectTransform parent,string text,float y,float h,int size,Color color){
   var label=new GameObject("Label",typeof(RectTransform),typeof(Text));
   var rt=label.GetComponent<RectTransform>();rt.SetParent(parent,false);
   rt.anchorMin=new Vector2(0,.5f);rt.anchorMax=new Vector2(1,.5f);
   rt.anchoredPosition=new Vector2(0,y);rt.sizeDelta=new Vector2(-12,h);
   var t=label.GetComponent<Text>();t.raycastTarget=false;t.font=Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
   t.alignment=TextAnchor.MiddleCenter;t.fontSize=size;t.color=color;t.text=text;
  }
  static void Offer(MenuManager mm,bool afterConfirm){
   offered=FileName;menu=mm;resume=afterConfirm;
   prompt=new GameObject("CelestiX Sandbox",typeof(RectTransform),typeof(Canvas),typeof(CanvasScaler),typeof(GraphicRaycaster),typeof(Image));
   var canvas=prompt.GetComponent<Canvas>();canvas.renderMode=RenderMode.ScreenSpaceOverlay;canvas.sortingOrder=32000;
   var scaler=prompt.GetComponent<CanvasScaler>();scaler.uiScaleMode=CanvasScaler.ScaleMode.ScaleWithScreenSize;scaler.referenceResolution=new Vector2(1280,720);scaler.matchWidthOrHeight=.5f;
   prompt.GetComponent<Image>().color=new Color(0,0,0,.82f);
   var orange=new Color(1,.52f,.18f);var ink=new Color(.08f,.06f,.05f);
   var rim=Panel(prompt.transform,"Frame",0,0,738,322,orange);
   var panel=Panel(rim,"Dialog",0,0,732,316,ink);
   TextLine(panel,"СЛОТ "+offered.Substring(offered.Length-1)+"    /    НОВАЯ ИГРА",116,36,19,orange);
   TextLine(panel,"Включить экспериментальную песочницу?",63,50,30,Color.white);
   TextLine(panel,"Без квоты. Бесконечные кредиты и бесплатные эмоции.\nВ первый день гарантированы маска и монстр.\nРежим сохраняется только в этом слоте.",-11,94,21,Color.white);
   Button Add(float x,string title,bool yes){
    var rt=Panel(panel,title,x,-106,312,54,yes?orange:new Color(.32f,.27f,.24f));
    var btn=rt.gameObject.AddComponent<Button>();btn.targetGraphic=rt.GetComponent<Image>();
    var colors=btn.colors;colors.selectedColor=colors.highlightedColor=new Color(1.4f,1.4f,1.4f);btn.colors=colors;
    TextLine(rt,title,0,48,22,yes?Color.black:Color.white);
    btn.onClick.AddListener(()=>Choose(yes));return btn;
   }
   Add(-165,"Да, песочница",true);Add(165,"Нет, обычная игра",false).Select();
  }
  static void Choose(bool yes){
   if(!prompt)return;
   prompt.SetActive(false);U.Destroy(prompt);prompt=null;
   if(!menu||FileName!=offered||!Empty(offered))return;
   choice=offered;enabledChoice=yes;
   if(selected&&selected.fileStatsText)selected.fileStatsText.text=yes?"ПЕСОЧНИЦА":"";
   if(resume)menu.ConfirmHostButton();
  }
  static void Release(){
   MaskRules.Reset();
   if(messages!=null)try{messages.UnregisterNamedMessageHandler(Channel);}catch(Exception){}
   messages=null;network=null;round=null;terminal=null;hostMode=guestMode=answered=spawned=false;nextTick=nextAsk=0;
  }
  static void ResetSession(){Release();ResetChoice();}
  void OnDestroy(){Release();hooks.UnpatchSelf();}
  static void Track(Terminal __instance){terminal=__instance;}
  static void EnterRound(StartOfRound __instance){
   Release();round=__instance;network=NetworkManager.Singleton;
   if(!network)return;
   string file=FileName;
   hostMode=network.IsServer&&Standard(file)&&(launch==file||Saved(file));
   launch=null;
   if(hostMode){
    ES3.Save("FileGameVers",GameNetworkManager.Instance.gameVersionNum,file);
    ES3.Save(Marker,true,file);
    self.Logger.LogInfo("LXSANDBOX host active");
   }
  }
  static void Persist(GameNetworkManager __instance){
   if(hostMode&&__instance.isHostingGame&&Standard(FileName))ES3.Save(Marker,true,FileName);
  }
  static void Message(ulong from,FastBufferReader reader){
   if(network==null||!network.IsListening||reader.Length!=1)return;
   reader.ReadValueSafe(out byte code);
   if(network.IsServer){
    if(code!=2||from==NetworkManager.ServerClientId||!network.ConnectedClients.ContainsKey(from))return;
    Send(from,hostMode?(byte)1:(byte)0);
   }else if(from==NetworkManager.ServerClientId&&code<=1){
    guestMode=code==1;answered=true;
   }
  }
  static void Send(ulong id,byte code){
   using(var w=new FastBufferWriter(1,Allocator.Temp)){
    w.WriteValueSafe(code);messages.SendNamedMessage(Channel,id,w);
   }
  }
  void Update(){
   if(prompt&&(!menu||!menu.HostSettingsScreen.activeInHierarchy))ResetChoice();
   if(!network||!network.IsListening||!round||Time.unscaledTime<nextTick)return;
   nextTick=Time.unscaledTime+.25f;
   if(network.IsServer)MaskRules.Prune(round);
   if(messages==null&&network.CustomMessagingManager!=null){
    messages=network.CustomMessagingManager;
    messages.RegisterNamedMessageHandler(Channel,Message);
   }
   if(Active)HoldQuota(TimeOfDay.Instance);
   if(!network.IsServer){
    if(!answered&&messages!=null&&network.IsConnectedClient&&Time.unscaledTime>=nextAsk){
     nextAsk=Time.unscaledTime+2;Send(NetworkManager.ServerClientId,2);
    }
    return;
   }
   if(!Active)return;
   if(!terminal)terminal=U.FindObjectOfType<Terminal>();
   if(terminal&&terminal.IsSpawned&&terminal.groupCredits!=Balance){
    terminal.groupCredits=Balance;
    terminal.SyncGroupCreditsClientRpc(Balance,terminal.numberOfItemsInDropship);
   }
   if(!spawned&&DayOne&&round.shipHasLanded&&!round.inShipPhase)Spawn();
  }
  static bool Usable(EnemyType t)=>t&&t.enemyPrefab&&t.enemyPrefab.GetComponent<EnemyAI>()&&t.enemyPrefab.GetComponent<NetworkObject>();
  static void Spawn(){
   var rm=RoundManager.Instance;
   if(!rm||!rm.currentLevel||rm.currentLevel.planetHasTime==false||rm.insideAINodes==null||rm.insideAINodes.Length==0)return;
   EnemyType normal=null;
   foreach(var level in round.levels){
    if(!level||level.Enemies==null)continue;
    foreach(var e in level.Enemies){
     var type=e?.enemyType;
     if(!Usable(type))continue;
     if(type.enemyPrefab.GetComponent<MaskedPlayerEnemy>())continue;
     else if(type.enemyPrefab.GetComponent<HoarderBugAI>()&&!normal)normal=type;
    }
   }
   if(rm.currentLevel.Enemies!=null)foreach(var entry in rm.currentLevel.Enemies){
    var t=entry?.enemyType;
    if(Usable(t)&&entry.rarity>0&&!t.spawningDisabled&&!t.enemyPrefab.GetComponent<MaskedPlayerEnemy>()&&!t.isOutsideEnemy&&!t.isDaytimeEnemy&&t.MaxCount>0){normal=t;break;}
   }
   var nodes=new List<Vector3>();
   foreach(var obj in rm.insideAINodes)if(obj&&NavMesh.SamplePosition(obj.transform.position,out var hit,4f,NavMesh.AllAreas))nodes.Add(hit.position);
   if(nodes.Count==0)return;
   spawned=true;
   void Add(EnemyType t,int index){
    if(!t){self.Logger.LogWarning("LXSANDBOX no valid enemy prefab");return;}
    try{
     rm.SpawnEnemyGameObject(nodes[index],0,-1,t);
     t.numberSpawned++;rm.currentEnemyPower+=t.PowerLevel;
     self.Logger.LogInfo("LXSANDBOX spawned "+t.enemyName);
    }catch(Exception e){self.Logger.LogWarning("LXSANDBOX "+e);}
   }
   Add(normal,nodes.Count/2);
  }
 }
}


