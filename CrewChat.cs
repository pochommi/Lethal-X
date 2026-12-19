using System;
using System.Collections.Generic;
using System.Reflection;
using System.Reflection.Emit;
using BepInEx;
using GameNetcodeStuff;
using HarmonyLib;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;
using TMPro;

[assembly: AssemblyVersion("1.0.0.0")]

[BepInPlugin("celestix.crewchat","CelestiX CrewChat","1.0.0")]
[BepInDependency("RTLC.Font",BepInDependency.DependencyFlags.SoftDependency)]
public sealed class CrewChat:BaseUnityPlugin {
    const int PacketChars=320;
    readonly Harmony harmony=new Harmony("celestix.crewchat");
    static readonly Queue<string> Outbox=new Queue<string>();
    static HUDManager destination;
    static PlayerControllerB author;
    static float nextSend,lostFocus;
    static bool closing;
    HUDManager spectatorHud;
    RectTransform shelf;
    readonly List<Attachment> moved=new List<Attachment>();

    sealed class Attachment {
        public RectTransform Child;
        public Transform Parent;
        public int Index;
        public Vector2 Size;
        public Vector3 Position,Scale;
        public Quaternion Rotation;
    }

    // HideHUD animates the whole parent to zero alpha on death. Keep that animation and
    // put only the chat elements in its neighbouring canvas until the player respawns.
    void Attach(Transform transform) {
        var child=transform as RectTransform;
        if(!child||!child.IsChildOf(spectatorHud.HUDContainer.transform)||child==spectatorHud.HUDContainer.transform)return;
        moved.Add(new Attachment {
            Child=child,Parent=child.parent,Index=child.GetSiblingIndex(),Size=child.sizeDelta,
            Position=child.anchoredPosition3D,Scale=child.localScale,Rotation=child.localRotation
        });
        var size=child.rect.size;
        var position=child.position;
        child.SetParent(shelf,true);
        child.SetSizeWithCurrentAnchors(RectTransform.Axis.Horizontal,size.x);
        child.SetSizeWithCurrentAnchors(RectTransform.Axis.Vertical,size.y);
        child.position=position;
    }

    void Restore() {
        for(int i=moved.Count-1;i>=0;i--) {
            var item=moved[i];
            if(!item.Child||!item.Parent)continue;
            item.Child.SetParent(item.Parent,false);
            item.Child.SetSiblingIndex(item.Index);
            item.Child.sizeDelta=item.Size;
            item.Child.anchoredPosition3D=item.Position;
            item.Child.localScale=item.Scale;
            item.Child.localRotation=item.Rotation;
        }
        moved.Clear();
        if(shelf)Destroy(shelf.gameObject);
        shelf=null;
        spectatorHud=null;
    }

    void Spectate(HUDManager hud,PlayerControllerB p) {
        if(shelf&&(!p||!p.isPlayerDead||!hud||hud!=spectatorHud))Restore();
        if(!p||!p.isPlayerDead||!hud||shelf||!hud.HUDContainer||!hud.chatTextField||!hud.chatText)return;
        var parent=hud.HUDContainer.transform.parent;
        if(!parent||!parent.GetComponentInParent<Canvas>())return;
        spectatorHud=hud;
        shelf=(RectTransform)new GameObject("CelestiX • Чат наблюдателя",typeof(RectTransform)).transform;
        shelf.SetParent(parent,false);
        shelf.SetSiblingIndex(hud.HUDContainer.transform.GetSiblingIndex()+1);
        shelf.anchorMin=Vector2.zero;
        shelf.anchorMax=Vector2.one;
        shelf.sizeDelta=Vector2.zero;
        shelf.anchoredPosition3D=Vector3.zero;
        var background=hud.chatTextField.transform.parent?.Find("Image");
        if(hud.Chat?.canvasGroup)Attach(hud.Chat.canvasGroup.transform);
        Attach(background);
        Attach(hud.chatText.transform);
        Attach(hud.chatTextField.transform);
        if(hud.typingIndicator)Attach(hud.typingIndicator.transform);
    }

    void Awake() {
        try {
            Patch("AddChatMessage",il:nameof(History));
            Patch("AddPlayerChatMessageServerRpc",il:nameof(Server));
            Patch("AddPlayerChatMessageClientRpc",il:nameof(Receive));
            Patch("EnableChat_performed",after:nameof(Open));
            Patch("SubmitChat_performed",before:nameof(SubmitInput));
            var rtl=Array.Find(AppDomain.CurrentDomain.GetAssemblies(),a=>a.GetName().Name=="RTLC.Font");
            var rtlType=rtl?.GetType("HUDManagerPatch",false);
            if(rtlType!=null) {
                // Russian fonts install a second 50-character submit handler on the TMP field.
                var submit=AccessTools.Method(rtlType,"OnSubmitChat",new[]{typeof(string)});
                if(submit!=null)harmony.Patch(submit,prefix:new HarmonyMethod(typeof(CrewChat),nameof(SubmitRussian)));
            }
            Logger.LogInfo("Чат экипажа и наблюдателей готов.");
        } catch(Exception ex) {
            harmony.UnpatchSelf();
            Logger.LogError("Чат оставлен в обычном режиме. "+ex);
            enabled=false;
        }
    }

    void Patch(string name,string before=null,string after=null,string il=null) {
        harmony.Patch(AccessTools.Method(typeof(HUDManager),name),
            prefix:before==null?null:new HarmonyMethod(typeof(CrewChat),before){priority=Priority.First},
            postfix:after==null?null:new HarmonyMethod(typeof(CrewChat),after),
            transpiler:il==null?null:new HarmonyMethod(typeof(CrewChat),il));
    }

    static PlayerControllerB Local {
        get { var game=GameNetworkManager.Instance; return game?game.localPlayerController:null; }
    }

    static void Open(HUDManager __instance,InputAction.CallbackContext __0) {
        var p=Local;
        if(!__0.performed||!p||!p.IsOwner||p.inTerminalMenu||closing||!__instance.chatTextField)return;
        if(!p.isTypingChat&&!p.isPlayerDead)return;
        var field=__instance.chatTextField;
        if(!field.isActiveAndEnabled)return;
        field.characterLimit=0;
        field.lineLimit=0;
        p.isTypingChat=true;
        __instance.typingIndicator.enabled=true;
        __instance.PingHUDElement(__instance.Chat,0.1f,1f,1f);
        lostFocus=Time.unscaledTime+0.25f;
        field.Select();
        field.ActivateInputField();
    }

    static bool SubmitRussian(string __0) {
        var p=Local;
        if(!closing&&p&&p.isTypingChat&&HUDManager.Instance)Send(HUDManager.Instance,p,__0);
        return false;
    }

    static bool SubmitInput(HUDManager __instance,InputAction.CallbackContext __0) {
        var p=Local;
        if(!closing&&__0.performed&&p&&p.isTypingChat&&__instance.chatTextField)
            Send(__instance,p,__instance.chatTextField.text);
        return false;
    }

    static void Send(HUDManager hud,PlayerControllerB p,string text) {
        try {
            if(string.IsNullOrWhiteSpace(text))return;
            if(destination!=hud||author!=p) { Outbox.Clear(); destination=hud;author=p;nextSend=0; }
            foreach(var part in Split(text))Outbox.Enqueue(part);
        } finally { Close(hud,p); }
    }

    // Keep individual RPCs small. A long message is drained over several ticks, preserving UTF-16 pairs.
    static IEnumerable<string> Split(string text) {
        int index=0;
        while(index<text.Length) {
            int length=Math.Min(PacketChars,text.Length-index);
            if(index+length<text.Length&&char.IsHighSurrogate(text[index+length-1]))length--;
            yield return text.Substring(index,length);
            index+=length;
        }
    }

    static void Close(HUDManager hud,PlayerControllerB p) {
        closing=true;
        p.isTypingChat=false;
        try {
            var field=hud.chatTextField;
            if(field) {
                field.SetTextWithoutNotify("");
                field.DeactivateInputField();
                if(EventSystem.current&&EventSystem.current.currentSelectedGameObject==field.gameObject)
                    EventSystem.current.SetSelectedGameObject(null);
            }
            if(hud.typingIndicator)hud.typingIndicator.enabled=false;
            hud.PingHUDElement(hud.Chat,2f,1f,0.2f);
        } finally { closing=false; }
    }

    void Update() {
        var hud=HUDManager.Instance;
        var p=Local;
        Spectate(hud,p);
        if(!hud||!p||hud!=destination||p!=author) {
            if(Outbox.Count!=0)Outbox.Clear();
            destination=null;
            author=null;
        } else if(Outbox.Count>0&&Time.unscaledTime>=nextSend) {
            nextSend=Time.unscaledTime+0.32f;
            try { hud.AddTextToChatOnServer(Outbox.Dequeue(),(int)p.playerClientId); }
            catch(Exception ex) { Outbox.Clear(); Logger.LogWarning(ex.Message); }
        }
        if(!hud||!p||!p.isTypingChat||closing||!Application.isFocused)return;
        var field=hud.chatTextField;
        if(!field||!field.isActiveAndEnabled||p.inTerminalMenu||Keyboard.current?.escapeKey.wasPressedThisFrame==true) {
            Close(hud,p);
            return;
        }
        if(field.isFocused) { lostFocus=Time.unscaledTime+0.2f;return; }
        if(Time.unscaledTime<lostFocus)return;
        var other=EventSystem.current?.currentSelectedGameObject;
        if(other&&other!=field.gameObject) {Close(hud,p);return;}
        field.Select();
        field.ActivateInputField();
        lostFocus=Time.unscaledTime+0.35f;
    }

    // The return value of String.Remove is discarded, then the four history lines are rebuilt.
    // The translated UI string can be shorter than the stored line. Skip the redundant removal.
    static string KeepText(string value,int start,int length)=>value;
    static IEnumerable<CodeInstruction> History(IEnumerable<CodeInstruction> instructions) {
        var code=new List<CodeInstruction>(instructions);
        var remove=typeof(string).GetMethod("Remove",new[]{typeof(int),typeof(int)});
        for(int i=0;i+1<code.Count;i++) {
            if(!code[i].Calls(remove)||code[i+1].opcode!=OpCodes.Pop)continue;
            code[i].opcode=OpCodes.Call;
            code[i].operand=typeof(CrewChat).GetMethod(nameof(KeepText),BindingFlags.Static|BindingFlags.NonPublic);
        }
        return code;
    }

    static IEnumerable<CodeInstruction> Server(IEnumerable<CodeInstruction> instructions) {
        var code=new List<CodeInstruction>(instructions);
        int touched=0;
        for(int i=1;i<code.Count;i++) {
            if(!code[i].LoadsConstant(50)||(code[i-1].operand as MethodInfo)?.Name!="get_Length")continue;
            code[i].opcode=OpCodes.Ldc_I4;
            code[i].operand=PacketChars;
            touched++;
        }
        if(touched!=1)throw new InvalidOperationException("Неизвестный формат RPC чата.");
        return code;
    }

    static float ChatDistance(Vector3 self,Vector3 other) {
        var local=Local;
        return local&&local.isPlayerDead?0f:Vector3.Distance(self,other);
    }

    static IEnumerable<CodeInstruction> Receive(IEnumerable<CodeInstruction> instructions) {
        var code=new List<CodeInstruction>(instructions);
        var dead=typeof(PlayerControllerB).GetField("isPlayerDead");
        var distance=typeof(Vector3).GetMethod(nameof(Vector3.Distance));
        int flags=0,comparisons=0,ranges=0;
        for(int i=0;i<code.Count;i++) {
            if(code[i].LoadsField(dead))flags++;
            // The stack is [sender.dead, receiver.dead]. Allow 0->0, 0->1 and 1->1, never 1->0.
            if(flags==2&&i>0&&code[i-1].LoadsField(dead)&&(code[i].opcode==OpCodes.Beq_S||code[i].opcode==OpCodes.Beq)) {
                code[i].opcode=OpCodes.Ble; comparisons++;
            }
            if(code[i].Calls(distance)) {
                code[i].operand=typeof(CrewChat).GetMethod(nameof(ChatDistance),BindingFlags.Static|BindingFlags.NonPublic);
                ranges++;
            }
        }
        if(flags!=2||comparisons!=1||ranges!=1)throw new InvalidOperationException("Неизвестная маршрутизация чата.");
        return code;
    }

    void OnDestroy() {
        Restore();
        harmony.UnpatchSelf();
        Outbox.Clear();
        destination=null;
        author=null;
    }
}
