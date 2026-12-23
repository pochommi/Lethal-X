using System;
using System.Reflection;
using System.Collections;
using System.Collections.Generic;
using TMPro;
using UnityEngine.UI;
using HarmonyLib;
using UnityEngine;
using UnityEngine.InputSystem;

namespace CelestiX {
public sealed partial class ShipBridge {
    static Terminal terminal;
    static bool injecting, opening, held;
    static int openedFrame;
    static void Economy(object __instance) {
        if(__instance==null)return;
        var type=__instance.GetType();
        F(type,"syncShareEverything").SetValue(__instance,false);
        F(type,"syncStartingEmoteCredits").SetValue(__instance,500);
        F(type,"syncAddEmoteCreditsMultiplier").SetValue(__instance,.3333f*5);
        F(type,"syncNumEmotesStoreRotation").SetValue(__instance,18);
    }
    static void InstallEconomy(Type type) {
        Hooks.Patch(AccessTools.Constructor(type),postfix:new HarmonyMethod(M(typeof(ShipBridge),nameof(Economy))));
        foreach(string name in new[]{"defaultConfig","instance"})Economy(F(type,name).GetValue(null));
        log.LogInfo("LX62 personal emote credits 500, rate x5, rotation 18");
    }
    static MethodInfo stateOf, machineKey, isRoot, pending, ensure, clear;
    static FieldInfo rowsField,selectedField,viewField,managerField,emotesField,purchaseField;
    static Type keyType;
    static readonly Dictionary<Type,Dictionary<string,MemberInfo>> members=new Dictionary<Type,Dictionary<string,MemberInfo>>();
    static object Read(object instance,string name) {
        if(instance==null) return null;
        Type type=instance.GetType();
        if(!members.TryGetValue(type,out var map)) members[type]=map=new Dictionary<string,MemberInfo>();
        if(!map.TryGetValue(name,out var member))
            map[name]=member=(MemberInfo)AccessTools.Field(type,name)??AccessTools.Property(type,name);
        return member is FieldInfo f? f.GetValue(instance):(member as PropertyInfo)?.GetValue(instance);
    }
    static object Call(object obj,string name) => AccessTools.Method(obj.GetType(),name,Type.EmptyTypes)?.Invoke(obj,null);
    static string Mode()=>stateOf.Invoke(machine,null).ToString();
    static void Press(object session,string key) {
        Run(machineKey.Invoke(machine,new[]{Enum.Parse(keyType,key),isRoot.Invoke(session,null)}));
    }
    static void InstallMouse() {
        stateOf=M(Machine,"get_State"); machineKey=M(Machine,"Key"); keyType=machineKey.GetParameters()[0].ParameterType;
        isRoot=M(Session,"get_IsAtRoot"); pending=M(Session,"get_IsLedgerConfirmationPending");
        ensure=M(Session,"EnsureSelectionVisible"); clear=M(Session,"ClearLedgerResult");
        rowsField=F(Session,"_rows"); selectedField=F(Session,"_selected"); viewField=F(Session,"_view");
        var tme=AccessTools.TypeByName("TooManyEmotes.Patches.TerminalPatcher");
        if(tme!=null){emotesField=tme.GetField("emoteSelection",Flags); purchaseField=tme.GetField("purchasingEmote",Flags);}
        managerField=AccessTools.TypeByName("InteractiveTerminalAPI.UI.InteractiveTerminalManager")?.GetField("Instance",Flags);
        Hook(M(Session,"BuildHomeRows"),after:nameof(ExtraHome));
        Hook(M(Machine,"Submit"),nameof(RussianInput));
        Hook(M(Driver,"OnTextInput"),nameof(AutoRussian));
        Hook(M(Driver,"SubmitKeyPressed"),nameof(MouseEnter));
        Hooks.Patch(M(typeof(Terminal),"OnSubmit"),prefix:new HarmonyMethod(M(typeof(ShipBridge),nameof(VanillaRussian))){priority=1000});
        Hook(M(typeof(Terminal),"BeginUsingTerminal"),after:nameof(MouseStart));
        Hook(M(typeof(Terminal),"QuitTerminal"),after:nameof(MouseStop));
        log.LogInfo("Terminal text picking and Russian aliases ready");
        if(tme!=null)InstallEconomy(tme.Assembly.GetType("TooManyEmotes.Networking.ConfigSync",true));
    }
    static void MouseStart(Terminal __instance) {terminal=__instance;opening=true;openedFrame=Time.frameCount;
        held=Keyboard.current?.eKey.isPressed==true;}
    static void MouseStop() {terminal=null;opening=held=false;}
    static void ExtraHome(object __instance) {
        IList home=(IList)Read(__instance,"_homeRows"), other=(IList)Read(__instance,"_otherRows");
        var rowType=home.GetType().GetGenericArguments()[0];
        int pos=Math.Min(3,home.Count);
        foreach(string cmd in new[]{"emotes","lgu","help","decor","other"}) {
            bool present=false;
            foreach(object x in home) if((Read(x,"Payload") as string)==cmd){present=true;break;}
            if(present) continue;
            if(cmd=="emotes" || cmd=="lgu") {
                if(cmd=="emotes" && emotesField==null) continue;
                if(cmd=="lgu" && managerField==null) continue;
                object row=Activator.CreateInstance(rowType,BindingFlags.Public|BindingFlags.NonPublic|BindingFlags.Instance,null,
                    new object[]{cmd=="emotes"?"ЭМОЦИИ":"УЛУЧШЕНИЯ LGU",null,true,true,false,false,cmd},null);
                home.Insert(pos++,row);
            } else foreach(object row in other) if((Read(row,"Payload") as string)==cmd){home.Insert(Math.Max(0,home.Count-1),row);break;}
        }
    }
    static bool AutoRussian(char __0) {
        if(terminal && TerminalTargets.OpeningKey(__0,held && Keyboard.current?.eKey.isPressed==true,Time.frameCount-openedFrame))return false;
        if(__0<'А' || __0>'ё' || !terminal || !terminal.terminalInUse || Mode()!="Menu" || mapOpen())return true;
        object s=getSession.Invoke(null,null);
        if(s!=null && !(bool)pending.Invoke(s,null))Press(s,"Tab");
        return true;
    }
    static void RussianInput(ref string __0) {
        __0=RussianCommands.Translate(__0);

    }
    static void ReplaceInput(Terminal t,string cmd) {
        string text=t.screenText.text;
        string changed=text.Substring(0,Math.Max(0,text.Length-t.textAdded))+cmd;
        t.screenText.SetTextWithoutNotify(changed);
        t.currentText=changed; t.textAdded=cmd.Length;
    }
    static void VanillaRussian(Terminal __instance) {
        if(ready && terminal==__instance && __instance.screenText && __instance.terminalInUse && !injecting){
            var keyboard=Keyboard.current;
            if(keyboard!=null && (keyboard.enterKey.wasPressedThisFrame || keyboard.numpadEnterKey.wasPressedThisFrame)){
                var node=__instance.currentNode;
                bool confirm=node && node.terminalOptions!=null && Array.Exists(node.terminalOptions,
                    option=>option!=null && option.noun && option.noun.word=="confirm");
                if(mapOpen() || Mode()=="Handoff"){
                    if(__instance.textAdded==0 && (confirm || purchaseField?.GetValue(null)!=null))
                        ReplaceInput(__instance,"confirm");
                }else if(Mode()=="Menu" && getSession.Invoke(null,null) is object session && viewField.GetValue(session)?.ToString()=="Reader"
                         && purchaseField?.GetValue(null)!=null)
                    submit.Invoke(machine,new object[]{"confirm"});
            }
        }
        if(!__instance.screenText || __instance.textAdded<=0 || (terminal && !mapOpen() && Mode()!="Handoff")) return;
        string text=__instance.screenText.text;
        if(text==null || text.Length<__instance.textAdded)return;
        string raw=text.Substring(text.Length-__instance.textAdded);
        string result=RussianCommands.Translate(raw);
        if(result!=raw)ReplaceInput(__instance,result);
    }
    static bool MouseEnter(ref bool __result) {
        if(!injecting)return true;
        __result=true;return false;
    }
    static void Enter() {
        injecting=true;
        try {terminal.OnSubmit();} finally {injecting=false;}
    }
    static void Send(object s,string cmd) {
        if(Mode()=="Typed") Press(s,"Escape");
        if(Mode()=="Menu") M(Driver,"SubmitForPage").Invoke(null,new[]{s,cmd});
        else {ReplaceInput(terminal,cmd);Enter();}
    }
    struct Hit {
        internal readonly string command;
        internal readonly int index;
        internal Hit(string action,int i=-1){command=action;index=i;}
    }
    TerminalPointer arrow;
    RectTransform window;
    TMP_InputField field;
    ScrollRect scroll;
    Vector2 pointer;
    bool hidden,failed;
    int previousGlyph=-1;
    string lastText;

    float nextProbe;

    void HidePointer(){
        if(arrow && arrow.gameObject.activeSelf)arrow.gameObject.SetActive(false);
        previousGlyph=-1;
        lastText=null;

    }
    void DiscardPointer(){
        HidePointer();
        if(arrow)Destroy(arrow.gameObject);
        arrow=null;field=null;window=null;scroll=null;
    }
    void OnDestroy(){DiscardPointer();}
    bool PreparePointer(TMP_InputField input) {
        if(field!=input || !window || !arrow) {
            DiscardPointer();
            field=input;
            scroll=input.GetComponentInParent<ScrollRect>();
            window=scroll?(scroll.viewport?scroll.viewport:(RectTransform)scroll.transform):input.textViewport;
            if(!window)window=(RectTransform)input.transform;
            if(!window || window.rect.width<1 || window.rect.height<1)return false;
            var obj=new GameObject("CelestiX.TerminalCursor",typeof(RectTransform));
            obj.layer=window.gameObject.layer;
            obj.transform.SetParent(window,false);
            obj.AddComponent<LayoutElement>().ignoreLayout=true;
            arrow=obj.AddComponent<TerminalPointer>();
            arrow.raycastTarget=false;
            pointer=window.rect.center;
        }
        if(!window.gameObject.activeInHierarchy||window.rect.width<1||window.rect.height<1)return false;
        if(!arrow.gameObject.activeSelf)arrow.gameObject.SetActive(true);
        var r=arrow.rectTransform;
        if(r.GetSiblingIndex()!=window.childCount-1)r.SetAsLastSibling();
        float size=window.rect.width*.022f;
        if(!Mathf.Approximately(r.sizeDelta.x,size))r.sizeDelta=Vector2.one*size;
        return true;
    }
    void MovePointer(Vector2 delta,Mouse mouse){
        var b=window.rect;
        var cv=arrow.canvas;
        // A locked cursor provides deltas. Only an overlay uses absolute OS pixels.
        if(Cursor.lockState!=CursorLockMode.Locked && cv && cv.renderMode==RenderMode.ScreenSpaceOverlay
            && RectTransformUtility.ScreenPointToLocalPointInRectangle(window,mouse.position.ReadValue(),null,out var absolute))
            pointer=absolute;
        else {
            pointer+=delta*(b.width/Mathf.Max(320f,Screen.width*.72f));
            pointer.x=Mathf.Clamp(pointer.x,b.xMin,b.xMax);
            pointer.y=Mathf.Clamp(pointer.y,b.yMin,b.yMax);
        }
        arrow.rectTransform.localPosition=pointer;
    }
    int Glyph(TMP_Text t){
        if(!window.rect.Contains(pointer))return -1;
        Vector3 world=window.TransformPoint(pointer);
        var crop=field.textViewport;
        if(crop && !crop.rect.Contains((Vector2)crop.InverseTransformPoint(world)))return -1;
        Vector2 p=t.rectTransform.InverseTransformPoint(world);
        var info=t.textInfo;
        int target=-1;
        float best=float.MaxValue;
        // Character indices in textInfo refer to actual glyphs. Do not divide by
        // a fixed line pitch: marks, wrapped text, fonts and offsets vary per row.
        for(int i=0;i<info.characterCount;i++){
            var c=info.characterInfo[i];
            if(c.lineNumber>=t.maxVisibleLines || i>=t.maxVisibleCharacters)continue;
            if(!c.isVisible){
                // Include one space within a name. Ignore all margin padding.
                if(c.character!=' '||i==0||i+1>=info.characterCount||
                   !info.characterInfo[i-1].isVisible||!info.characterInfo[i+1].isVisible)continue;
            }
            float left=c.isVisible?Mathf.Min(c.origin,c.bottomLeft.x):c.origin;
            float right=c.isVisible?Mathf.Max(c.xAdvance,c.topRight.x):c.xAdvance;
            if(!TerminalTargets.Inside(p.x,p.y,left,right,c.descender,c.ascender))continue;
            float score=Mathf.Abs(p.y-(c.descender+c.ascender)*.5f);
            if(score<best){best=score;target=i;}
        }
        return target;
    }
    static Hit RowHit(object session,string view,TMP_Text text,int glyph) {
        if(!(rowsField.GetValue(session) is IList rows)||rows.Count==0)return default;
        int top=(int)Read(session,"_top");
        string property=view=="Archive"?"ArchiveVisibleRows":
            view=="Store"||view=="ShipUpgrades"?"LedgerVisibleRows":"ListVisibleRows";
        int start=TerminalTargets.FirstRow(view,top,Read(session,"_frameBody") as string,
            Read(session,"_noteBlock") as string,(int)Read(session,"ScreenRows"),text.text);
        int line=TerminalTargets.Lines(text.text,text.textInfo.characterInfo[glyph].index);
        int index=TerminalTargets.Row(line,start,top,(int)Read(session,property),rows.Count);
        if(index<0||!(Read(rows[index],"Enabled") is bool ok && ok))return default;
        return new Hit("row",index);
    }
    static Hit LabelHit(IList list,string property,string action,string line,int index) {
        if(list==null)return default;
        Hit result=default;
        int longest=0;
        for(int i=0;i<list.Count;i++){
            var obj=list[i];
            if(property=="noun")obj=Read(obj,"noun");
            string label=TerminalTargets.Name(Read(obj,property=="noun"?"word":property) as string);
            if(label.Length<longest || !TerminalTargets.At(line,index,label))continue;
            if(label.Length==longest){result=default;continue;}
            longest=label.Length;
            result=new Hit(action=="app"?action:action+label,i);
        }
        return result;
    }
    static Hit ReaderHit(object s,string line,int col){
        string title=Read(s,"_resultTitle") as string;
        if((title=="STORAGE"||title=="СКЛАД") && StartOfRound.Instance){
            foreach(var entry in StartOfRound.Instance.unlockablesList.unlockables)
                if(entry.inStorage && TerminalTargets.At(line,col,entry.unlockableName))return new Hit(entry.unlockableName);
        } else if((title=="DECOR"||title=="ДЕКОР") && terminal.ShipDecorSelection!=null){
            foreach(var item in terminal.ShipDecorSelection)
                if(item && TerminalTargets.At(line,col,item.creatureName))return new Hit(item.creatureName);
        } else if(title=="HELP"||title=="СПРАВКА"||title=="OTHER"||title=="ПРОЧЕЕ"){
            foreach(var cmd in new[]{"view monitor","switch","scan","storage","store","moons","help","decor","other","bestiary","sigurd","emotes","lgu"})
                if(TerminalTargets.At(line,col,cmd))return new Hit(cmd);
        }
        return default;
    }
    static Hit Pick(object s,object app,object menu,string mode,bool ledger,bool purchase,TMP_Text text,int glyph){
        var info=text.textInfo;
        var ch=info.characterInfo[glyph];
        var row=info.lineInfo[ch.lineNumber];
        int begin=row.firstCharacterIndex,end=Math.Min(row.lastCharacterIndex+1,info.characterCount);
        if(glyph<begin||glyph>=end)return default;
        char[] chars=new char[end-begin];
        for(int i=begin;i<end;i++)chars[i-begin]=info.characterInfo[i].character;
        string line=new string(chars);
        int col=glyph-begin;
        if(app!=null){
            var pick=LabelHit(Read(menu,"elements") as IList,"Name","app",line,col);
            if(pick.command!=null)return pick;
            if(TerminalTargets.At(line,col,"+") || TerminalTargets.At(line,col,"[D]"))return new Hit("plus");
            if(TerminalTargets.At(line,col,"-") || TerminalTargets.At(line,col,"[A]"))return new Hit("minus");
            return new Hit(TerminalTargets.Hint(line,col,false));
        }
        if(purchase)return new Hit(TerminalTargets.Confirmation(line,col));
        if(line.Contains("//") && emotesField?.GetValue(null) is IList offers){
            foreach(object offer in offers){
                string name=TerminalTargets.Name(Read(offer,"displayName") as string);
                if(name.Length>0 && TerminalTargets.EmoteRow(line,name))return new Hit("emote "+name);
            }
        }
        if(mode=="Menu"||mode=="Typed"){
            string view=viewField.GetValue(s).ToString();
            if(!ledger && (mode=="Menu" || view=="Store") && view!="Reader"&&view!="Moons"){
                Hit pick=RowHit(s,view,text,glyph);
                if(pick.command!=null)return pick;
            }
            if(line.IndexOf("ENTER",StringComparison.OrdinalIgnoreCase)>=0 ||
                line.IndexOf("ESC",StringComparison.OrdinalIgnoreCase)>=0 ||
                line.IndexOf("TAB",StringComparison.OrdinalIgnoreCase)>=0){
                string hint=TerminalTargets.Hint(line,col,ledger);
                if(hint!=null)return new Hit(hint);
            }
            if(ledger||mode=="Typed")return default;
            if(view=="Reader"){
                Hit pick=ReaderHit(s,line,col);
                if(pick.command!=null)return pick;
            }
            if(line.Contains("ещё")||line.Contains("more")){
                if(line.Contains("↑")||line.Contains("▲")||line.Contains("^"))return new Hit("up");
                if(line.Contains("↓")||line.Contains("▼")||line.Contains("v"))return new Hit("down");
            }
        }

        if(mode=="Handoff" && terminal.currentNode){
            if(terminal.currentNode.isConfirmationNode){
                string cmd=TerminalTargets.Confirmation(line,col);
                if(cmd!=null)return new Hit(cmd);
            }
            if(!terminal.currentNode.isConfirmationNode && terminal.currentNode.displayText?.IndexOf("[buyableItemsList]",StringComparison.OrdinalIgnoreCase)>=0){
                Hit itemHit=default; int longest=0;
                foreach(var verb in terminal.terminalNodes.allKeywords){
                    if(!verb || verb.word!="buy" || verb.compatibleNouns==null)continue;
                    foreach(var option in verb.compatibleNouns){
                        if(option==null || !option.result || !option.noun)continue;
                        int i=option.result.buyItemIndex;
                        if(i>=0 && i<terminal.buyableItemsList.Length && terminal.buyableItemsList[i] &&
                           TerminalTargets.At(line,col,terminal.buyableItemsList[i].itemName))
                        {
                            int length=terminal.buyableItemsList[i].itemName.Length;
                            if(length>longest){longest=length;itemHit=new Hit("buy "+option.noun.word,i);}
                            else if(length==longest && itemHit.index!=i)itemHit=default;
                        }
                    }
                }
                if(itemHit.command!=null)return itemHit;
            }
            return LabelHit(terminal.currentNode.terminalOptions,"noun","",line,col);
        }
        return default;
    }
    void LateUpdate(){
        if(!terminal || !terminal.terminalInUse){
            if(!ReferenceEquals(arrow,null) || !ReferenceEquals(field,null))DiscardPointer();
            failed=false;hidden=false;return;
        }
        if(failed)return;
        try{
            if(held && Keyboard.current?.eKey.isPressed!=true)held=false;
            if(opening && ready && !mapOpen()){
                var active=getSession.Invoke(null,null);
                if(active!=null && ReferenceEquals(screen.GetValue(active),terminal)){
                    opening=false;
                    if(Mode()=="Typed")Press(active,"Escape");
                }
            }
            var input=terminal.screenText;
            var mouse=Mouse.current;
            if(!ready||!Application.isFocused||mouse==null||mapOpen()||!enabledShip()||!input||
               !input.textComponent||!input.textComponent.isActiveAndEnabled){HidePointer();return;}
            var delta=mouse.delta.ReadValue();
            float wheel=mouse.scroll.ReadValue().y;
            bool left=mouse.leftButton.wasPressedThisFrame,right=mouse.rightButton.wasPressedThisFrame;
            if(Keyboard.current!=null && Keyboard.current.anyKey.wasPressedThisFrame && Time.frameCount>openedFrame+1)hidden=true;
            if(Time.frameCount<=openedFrame+1)hidden=false;
            if(delta.sqrMagnitude>.001f||left||right||wheel!=0)hidden=false;
            if(hidden||!PreparePointer(input)){HidePointer();return;}
            MovePointer(delta,mouse);
            var text=input.textComponent;
            if(!left && !right && wheel==0 && Time.unscaledTime<nextProbe && delta.sqrMagnitude<.001f)return;
            nextProbe=Time.unscaledTime+.08f;
            // The input field may have changed since its last Canvas rebuild.
            // Refresh only for an actual press, never in the steady hover path.
            if(left && text.havePropertiesChanged)text.ForceMeshUpdate();
            int glyph=Glyph(text);
            if(!left && !right && wheel==0 && glyph==previousGlyph && ReferenceEquals(text.text,lastText))return;
            previousGlyph=glyph;lastText=text.text;
            if(glyph<0 && !right && wheel==0){arrow.Hover(false);return;}
            var session=getSession.Invoke(null,null);
            if(session==null || (screen.GetValue(session) as Terminal)!=terminal){HidePointer();return;}
            object manager=managerField?.GetValue(null);
            object app=manager is UnityEngine.Object u && u ? Read(manager,"mainApplication"):null;
            object menu=Read(app,"currentCursorMenu");
            string mode=Mode();
            bool ledger=mode=="Menu" && (bool)pending.Invoke(session,null);
            bool purchase=purchaseField?.GetValue(null)!=null;
            if(right){
                Act(session,app,menu,new Hit(purchase?"deny":"back"));
                HidePointer();return;
            }
            if(wheel!=0 && !ledger && !purchase){
                if(app!=null)Call(app,wheel>0?"MoveCursorUp":"MoveCursorDown");
                else if(mode=="Menu")Press(session,wheel>0?"Up":"Down");
                else if(scroll && scroll.content){
                    float size=scroll.content.rect.height-window.rect.height;
                    if(size>0)scroll.verticalNormalizedPosition=Mathf.Clamp01(scroll.verticalNormalizedPosition+
                        Mathf.Sign(wheel)*window.rect.height*.18f/size);
                }
                previousGlyph=-1;arrow.Hover(false);return;
            }
            if(glyph<0)return;
            // Do not submit a target from the previous page between text assignment
            // and the Canvas rebuild. The next frame always revalidates the target.
            if(left && text.havePropertiesChanged){previousGlyph=-1;arrow.Hover(false);return;}
            var hover=Pick(session,app,menu,mode,ledger,purchase,text,glyph);
            arrow.Hover(hover.command!=null);
            if(left && hover.command!=null){
                Act(session,app,menu,hover);
                previousGlyph=-1;arrow.Hover(false);
            }
        }catch(Exception e){HidePointer();failed=true;log.LogWarning("Terminal cursor suspended until next use: "+e);}
    }

    void Act(object s,object app,object menu,Hit c){
        switch(c.command){
            case "row":
                if(Mode()=="Typed")Press(s,"Escape");
                var rows=(IList)rowsField.GetValue(s);
                if(c.index<0||c.index>=rows.Count||!(bool)Read(rows[c.index],"Enabled")||(bool)pending.Invoke(s,null))return;
                if((int)selectedField.GetValue(s)!=c.index)clear.Invoke(s,null);
                selectedField.SetValue(s,c.index);
                ensure.Invoke(s,null);

                Enter();break;
            case "app":
                var cursor=AccessTools.Field(menu.GetType(),"cursorIndex");int old=(int)cursor.GetValue(menu);
                cursor.SetValue(menu,c.index);
                if(Call(menu,"IsCurrentElementSelectable") is bool ok && ok)Call(app,"Submit");
                else cursor.SetValue(menu,old);
                break;
            case "up":Press(s,"Up");break;
            case "down":Press(s,"Down");break;
            case "minus":Call(app,"DecrementSelectedCounter");break;
            case "plus":Call(app,"IncrementSelectedCounter");break;
            case "enter":if(app!=null)Call(app,"Submit");else Enter();break;
            case "back":

                if(app!=null)Call(app,"ScreenExit");
                else if(Mode()=="Handoff")Send(s,"deny");
                else Press(s,"Escape");
                break;
            case "type":if(Mode()=="Menu")Press(s,"Tab");break;
            default:Send(s,c.command);break;
        }
    }
}
}

