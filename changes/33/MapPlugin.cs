using System;
using System.Collections.Generic;
using System.Reflection;
using BepInEx;
using BepInEx.Bootstrap;
using BepInEx.Configuration;
using HarmonyLib;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UI;

[assembly: AssemblyVersion("1.1.0.0")]
namespace CelestiX.StarMap
{
    [BepInPlugin(Guid,"CelestiX StarMap","1.1.0")]
    [BepInDependency("com.y4ngz.company.shipsystems")]
    [BepInDependency("baconterminal","1.6.0")]
    public sealed class Plugin : BaseUnityPlugin
    {
        private const string Guid="celestix.starmap";
        private const string TestedBuild="ed9f1f40-03c8-40b9-b175-4ca3f526ec4c";
        private static Plugin instance;
        private static MapPointer pointer;
        private static Func<bool> fullView;
        private static bool failed;
        private Harmony patches;
        private ConfigEntry<float> sensitivity;
        private ConfigEntry<bool> enabledInput;
        // Bound each time the native list is rebuilt. Rows are recycled and can be headers.
        private static readonly Dictionary<object,object> entries=new Dictionary<object,object>();
        internal static readonly Dictionary<RectTransform,object> Rows=new Dictionary<RectTransform,object>();

        private void Awake()
        {
            instance=this;
            sensitivity=Config.Bind("Mouse","Sensitivity",1f,
                new ConfigDescription("Скорость курсора на звёздной карте.",new AcceptableValueRange<float>(.2f,3.5f)));
            enabledInput=Config.Bind("Mouse","Enabled",true,"Включить мышь на звёздной карте.");
            try
            {
                var asm=Chainloader.PluginInfos["baconterminal"].Instance.GetType().Assembly;
                if (asm.ManifestModule.ModuleVersionId.ToString()!=TestedBuild)
                {
                    Logger.LogWarning("Unknown BaconTerminal build. Mouse controls disabled, original map unchanged.");
                    return;
                }
                var type=asm.GetType("BaconTerminal.StarMapUi",true);
                fullView=(Func<bool>)Delegate.CreateDelegate(typeof(Func<bool>),AccessTools.Method(type,"get_IsFullView"));
                patches=new Harmony(Guid);
                Link(type,"Update",nameof(Tick));
                Link(type,"CameraTarget",nameof(Camera));
                Link(type,"HideInternal",nameof(Close),true);
                Link(type,"ShowBriefingInternal",nameof(Close),true);
                Link(type,"OnDestroy",nameof(Close),true);
                Link(type,"RebuildMapLayout",nameof(Refresh));
                Link(type,"RefreshSideList",nameof(StartRows),true);
                Link(type,"<RefreshSideList>g__MakeMoonRow|200_0",nameof(Entry));
                Link(type,"BindSideRow",nameof(Bind));
                try{RoutePrices.Install(patches,asm,type);Logger.LogInfo("LXPRICE fuel-only route display ready");}
                catch(Exception e){Logger.LogWarning("LXPRICE "+e);}
                Logger.LogInfo("StarMap mouse ready for BaconTerminal 1.6.0");
            }
            catch(Exception e)
            {
                Fail(e);
                patches?.UnpatchSelf();
            }
        }

        private void Link(Type target,string name,string hook,bool before=false)
        {
            var method=AccessTools.Method(target,name) ?? throw new MissingMethodException(name);
            var patch=new HarmonyMethod(typeof(Plugin),hook);
            patches.Patch(method,prefix:before?patch:null,postfix:before?null:patch);
        }

        private void OnDestroy()
        {
            Close();
            patches?.UnpatchSelf();
            instance=null;
        }

        private static void StartRows() { entries.Clear(); Rows.Clear(); }
        private static void Entry(object __0,object __result)
        {
            if (!failed && __result!=null) entries[__result]=__0;
        }
        private static void Bind(object __0,object __1)
        {
            if (failed || __1==null || !entries.TryGetValue(__1,out var moon)) return;
            try
            {
                var go=Api.Get<GameObject>(__0,"Root");
                if (go && go.transform is RectTransform rect) Rows[rect]=moon;
            }
            catch(Exception e) { Fail(e); }
        }
        private static void Refresh() { pointer?.Invalidate(); }
        private static void Close()
        {
            var old=pointer;
            pointer=null;
            StartRows();
            old?.Dispose();
        }
        private static void Fail(Exception e)
        {
            if (failed) return;
            failed=true;
            if (instance) instance.Logger.LogError("StarMap mouse suspended. Keyboard controls remain available. "+e);
            try { Close(); } catch { }
        }

        private static void Tick(object __instance)
        {
            if (failed || !instance || !instance.enabledInput.Value || !fullView())
            {
                if (pointer!=null) Close();
                return;
            }
            try
            {
                Terminal terminal=Api.Get<Terminal>(__instance,"_terminal");
                var player=GameNetworkManager.Instance?.localPlayerController;
                if (!terminal || !terminal.terminalInUse || !terminal.screenText || !player || !player.inTerminalMenu ||
                    player.isPlayerDead || player.isTypingChat || (player.quickMenuManager && player.quickMenuManager.isMenuOpen) ||
                    !Application.isFocused || Mouse.current==null)
                {
                    pointer?.Suspend();
                    return;
                }
                if (pointer!=null && (!pointer.Matches(__instance,terminal) || !pointer.Alive))
                {
                    pointer.Dispose();
                    pointer=null;
                }
                if (pointer==null)
                {
                    var root=Api.Get<GameObject>(__instance,"_rootObj");
                    var viewport=Api.Get<RectTransform>(__instance,"_viewportRect");
                    if (!root || !root.activeInHierarchy || !viewport || viewport.rect.width<1) return;
                    pointer=new MapPointer(__instance,terminal,(RectTransform)root.transform,viewport);
                }
                pointer.Tick(Mouse.current,instance.sensitivity.Value);
            }
            catch(Exception e) { Fail(e); }
        }

        private static void Camera(object __instance,ref Vector2 __0,ref float __1)
        {
            try { pointer?.UpdateCamera(__instance,ref __0,ref __1); }
            catch(Exception e) { Fail(e); }
        }
    }

    // Private BaconTerminal types never escape into public APIs. Reflection is cached;
    // planet UI geometry is read directly from the live RectTransforms during picking.
    internal static class Api
    {
        private static readonly Dictionary<(Type,string),FieldInfo> fields=new Dictionary<(Type,string),FieldInfo>();
        private static readonly Dictionary<string,MethodInfo> methods=new Dictionary<string,MethodInfo>();
        private static FieldInfo Field(object o,string name)
        {
            var key=(o.GetType(),name);
            if (!fields.TryGetValue(key,out var f))
                fields[key]=f=AccessTools.Field(key.Item1,name) ?? throw new MissingFieldException(name);
            return f;
        }
        public static T Get<T>(object target,string field) => (T)Field(target,field).GetValue(target);
        public static void Set(object target,string field,object value)
        {
            var f=Field(target,field);
            f.SetValue(target,f.FieldType.IsEnum?Enum.ToObject(f.FieldType,value):value);
        }
        public static object Call(object ui,string name,params object[] args)
        {
            if (!methods.TryGetValue(name,out var method))
                methods[name]=method=AccessTools.Method(ui.GetType(),name) ?? throw new MissingMethodException(name);
            return method.Invoke(ui,args);
        }
    }

    // Drawn in the terminal Canvas itself, including when a RenderTexture is in use.
    // No OS cursor unlock, input action interception, physics raycasts or extra cameras.
    public sealed class MapCursor : MaskableGraphic
    {
        private int style=-1;
        public void Style(int value)
        {
            if (style==value) return;
            style=value;
            SetVerticesDirty();
        }
        protected override void OnPopulateMesh(VertexHelper mesh)
        {
            mesh.Clear();
            float size=rectTransform.rect.width;
            Color32 ink=style==1?new Color32(255,221,113,255):
                        style==2?new Color32(119,242,255,255):new Color32(197,255,214,255);
            Color32 outline=new Color32(4,17,14,244);
            if (style==2)
            {
                for (int i=0;i<4;i++)
                {
                    var q=Quaternion.Euler(0,0,i*90);
                    Tri(mesh,q*new Vector3(.06f,.11f),q*new Vector3(.06f,-.11f),q*new Vector3(.47f,0),size,outline);
                    Tri(mesh,q*new Vector3(.09f,.07f),q*new Vector3(.09f,-.07f),q*new Vector3(.37f,0),size,ink);
                }
                return;
            }
            Tri(mesh,new Vector2(-.04f,.05f),new Vector2(.03f,-.96f),new Vector2(.68f,-.63f),size,outline);
            Tri(mesh,Vector2.zero,new Vector2(.08f,-.84f),new Vector2(.57f,-.6f),size,ink);
        }
        private static void Tri(VertexHelper mesh,Vector2 a,Vector2 b,Vector2 c,float scale,Color32 color)
        {
            int index=mesh.currentVertCount;
            mesh.AddVert(a*scale,color,Vector2.zero);
            mesh.AddVert(b*scale,color,Vector2.zero);
            mesh.AddVert(c*scale,color,Vector2.zero);
            mesh.AddTriangle(index,index+1,index+2);
        }
    }
}

