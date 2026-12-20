using System;
using System.Reflection;
using System.Collections;
using System.Collections.Generic;
using System.Text.RegularExpressions;
using HarmonyLib;
using UnityEngine;
using UnityEngine.InputSystem;

namespace CelestiX {
public sealed partial class ShipBridge {
    static Terminal terminal;
    static bool injecting, emotePage;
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
        log.LogInfo("Terminal menu, Russian aliases and pointer ready");
    }
    static void MouseStart(Terminal __instance) {terminal=__instance;emotePage=false;}
    static void MouseStop() {terminal=null;emotePage=false;}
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
    static void AutoRussian(char __0) {
        if(__0<'А' || __0>'ё' || !terminal || !terminal.terminalInUse || Mode()!="Menu" || mapOpen())return;
        object s=getSession.Invoke(null,null);
        if(s!=null && !(bool)pending.Invoke(s,null))Press(s,"Tab");
    }
    static void RussianInput(ref string __0) {
        __0=RussianCommands.Translate(__0);
        emotePage=__0!=null && __0.StartsWith("emote",StringComparison.OrdinalIgnoreCase);
    }
    static void ReplaceInput(Terminal t,string cmd) {
        string text=t.screenText.text;
        string changed=text.Substring(0,Math.Max(0,text.Length-t.textAdded))+cmd;
        t.screenText.SetTextWithoutNotify(changed);
        t.currentText=changed; t.textAdded=cmd.Length;
    }
    static void VanillaRussian(Terminal __instance) {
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
    struct Choice {
        internal string label,command;
        internal int index;
        internal Rect bounds;
        internal bool selected;
    }
    readonly List<Choice> choices=new List<Choice>(24);
    Vector2 pointer;
    bool shown,collapsed,error;
    int first, rowY, rowSize, panelWidth;
    object page;
    GUIStyle style;
    static readonly Regex Space=new Regex(@"<[^>]+>|\s{2,}");
    void Add(string label,string command,int index=-1,bool selected=false,int column=0,int columns=1) {
        int w=panelWidth/columns;
        choices.Add(new Choice{label=label,command=command,index=index,selected=selected,
            bounds=new Rect(8+column*w,rowY,w-2,rowSize-2)});
        if(column==columns-1)rowY+=rowSize;
    }
    void Pair(string a,string cmdA,string b,string cmdB){
        Add(a,cmdA,-1,false,0,2); Add(b,cmdB,-1,false,1,2);
    }
    readonly Dictionary<string,string> labels=new Dictionary<string,string>();
    string Label(string label) {
        if(!labels.TryGetValue(label,out var text)) {
            if(labels.Count>=256) labels.Clear();
            labels[label]=text=Space.Replace(label," ").Trim();
        }
        return text;
    }
    readonly List<string> shortcuts=new List<string>();
    void ReaderButtons(string title) {
        shortcuts.Clear();
        if(title=="STORAGE" && StartOfRound.Instance) {
            foreach(var entry in StartOfRound.Instance.unlockablesList.unlockables)
                if(entry.inStorage)shortcuts.Add(entry.unlockableName);
        } else if(title=="DECOR" && terminal.ShipDecorSelection!=null) {
            foreach(var entry in terminal.ShipDecorSelection)
                if(entry)shortcuts.Add(entry.creatureName);
        } else if(title=="OTHER") {
            Add("Монитор","view monitor");Add("Следующая камера","switch");
        } else if(title=="CONTRACTS")Add("Контракт","contract");
        else if(title=="SCAN")Add("Сканировать","scan");
    }
    void LateUpdate() {
        Mouse mouse=Mouse.current;
        if(!terminal || !terminal.terminalInUse || mouse==null || !ready || mapOpen() || !enabledShip()) {shown=false;error=false;return;}
        if(error)return;
        try {
            object s=getSession.Invoke(null,null);
            if(s==null){shown=false;return;}
            rowSize=Mathf.Clamp(Screen.height/31,22,64);
            panelWidth=Mathf.Min(Screen.width/4,rowSize*10);
            if(!shown) {pointer=new Vector2(panelWidth*.6f,Screen.height*.5f); first=0;}
            shown=true;
            if(Cursor.lockState==CursorLockMode.Locked) {
                Vector2 d=mouse.delta.ReadValue();pointer+=new Vector2(d.x,-d.y);
            } else {pointer=mouse.position.ReadValue(); pointer.y=Screen.height-pointer.y;}
            pointer.x=Mathf.Clamp(pointer.x,0,Screen.width-2);
            pointer.y=Mathf.Clamp(pointer.y,0,Screen.height-2);
            object manager=managerField?.GetValue(null);
            object app=manager is UnityEngine.Object u && u ? Read(manager,"mainApplication"):null;
            object menu=Read(app,"currentCursorMenu");
            string mode=Mode(),view=viewField.GetValue(s).ToString();
            bool ledger=mode=="Menu" && (bool)pending.Invoke(s,null);
            bool purchase=purchaseField?.GetValue(null)!=null;
            choices.Clear();
            rowY=rowSize;
            Add(collapsed?" +   ТЕРМИНАЛ":" −   ТЕРМИНАЛ    /    ПКМ назад","fold");
            if(!collapsed) {
                if(app!=null) {
                    Pair("Назад","back","Выбрать","enter");Pair("−","minus","+","plus");
                    Pair("Вверх","up","Вниз","down"); if(AccessTools.Method(app.GetType(),"ChangeScreenForward")!=null)Pair("< Страница","appPrev","Страница >","appNext");
                } else if(ledger || purchase) {
                    Add("Отмена",ledger?"back":"deny");
                    rowY+=rowSize;
                    Add("Подтвердить",ledger?"enter":"confirm");
                } else {
                    Pair("Назад","back",mode=="Menu"?"Ввести":"Отправить",mode=="Menu"?"type":"enter");
                    if(mode=="Menu") Pair("< Страница","left","Страница >","right");
                }
                int step=mouse.scroll.ReadValue().y>0?-1:mouse.scroll.ReadValue().y<0?1:0;
                if(!ledger && !purchase) {
                    IList list=null;
                    string kind="row";
                    int sel=-1;
                    object key=view;
                    if(menu!=null) {
                        kind="app";key=menu;list=Read(menu,"elements") as IList;
                        sel=(int)(Read(menu,"cursorIndex")??-1);
                    } else if(emotePage && mode!="Menu" && emotesField!=null) {
                        kind="dance";key="emotes";list=emotesField.GetValue(null) as IList;
                        Add("Назад к разделам","exitEmotes");
                    } else if(mode=="Menu" && view!="Reader" && view!="Moons") {
                        list=rowsField.GetValue(s) as IList;sel=(int)selectedField.GetValue(s);
                    } else if(mode=="Menu" && view=="Reader"){string title=Read(s,"_resultTitle") as string; ReaderButtons(title);list=shortcuts;kind="shortcut";key=title;} else if(terminal.currentNode && terminal.currentNode.terminalOptions!=null) {
                        kind="option";key=terminal.currentNode;list=terminal.currentNode.terminalOptions;
                    }
                    if(!Equals(page,key)){page=key;first=0;}
                    if(list!=null && list.Count>0) {
                        int visible=Math.Max(1,(Screen.height-rowY)/rowSize-2);
                        if(list.Count>visible)Pair("Выше","prev","Ниже","next");
                        first=Mathf.Clamp(first+step*3,0,Math.Max(0,list.Count-visible));
                        for(int i=first;i<Math.Min(first+visible,list.Count);i++) {
                            object x=list[i];string label,cmd=kind;
                            if(kind=="shortcut")label=cmd=x as string; else if(kind=="option") label=cmd=Read(Read(x,"noun"),"word") as string;
                            else if(kind=="dance"){label=Read(x,"displayName") as string;cmd="emote "+label;}
                            else {
                                label=Read(x,kind=="row"?"Text":"Name") as string;
                                if(kind=="row" && Read(x,"Enabled") is bool allowed && !allowed)cmd=null;
                            }
                            if(string.IsNullOrWhiteSpace(label))continue;
                            Add(Label(label),cmd,i,i==sel);
                        }
                    } else if(mode=="Menu" && step!=0) Press(s,step<0?"Up":"Down");
                }
            }
            if(mouse.rightButton.wasPressedThisFrame) {
                Act(s,app,menu,new Choice{command=purchase?"deny":"back"});return;
            }
            if(mouse.leftButton.wasPressedThisFrame)
                foreach(Choice c in choices)if(c.bounds.Contains(pointer) && c.command!=null){Act(s,app,menu,c);break;}
        } catch(Exception ex){shown=false;error=true;log.LogWarning(ex);}
    }
    void Act(object s,object app,object menu,Choice c) {
        switch(c.command) {
            case "fold":collapsed=!collapsed;break;
            case "prev":first-=6;break;
            case "next":first+=6;break;
            case "row":
                if((int)selectedField.GetValue(s)!=c.index)clear.Invoke(s,null);
                selectedField.SetValue(s,c.index);ensure.Invoke(s,null);emotePage=false;Enter();break;
            case "app":
                var cursor=AccessTools.Field(menu.GetType(),"cursorIndex");int old=(int)cursor.GetValue(menu);
                cursor.SetValue(menu,c.index);
                if(Call(menu,"IsCurrentElementSelectable") is bool ok && ok)Call(app,"Submit");
                else cursor.SetValue(menu,old);
                break;
            case "appPrev":Call(app,"ChangeScreenBackward");break; case "appNext":Call(app,"ChangeScreenForward");break; case "up":Call(app,"MoveCursorUp");break;
            case "down":Call(app,"MoveCursorDown");break;
            case "minus":Call(app,"DecrementSelectedCounter");break;
            case "plus":Call(app,"IncrementSelectedCounter");break;
            case "enter":if(app!=null)Call(app,"Submit");else Enter();break;
            case "exitEmotes":
            case "back":
                emotePage=false;
                if(app!=null)Call(app,"ScreenExit");
                else if(Mode()=="Handoff")Send(s,"deny");
                else Press(s,"Escape");
                break;
            case "type":Press(s,"Tab");break;
            case "left":Press(s,"Left");break;
            case "right":Press(s,"Right");break;
            default:Send(s,c.command);break;
        }
    }
    void OnGUI() {
        if(!shown || !terminal || Event.current.type!=EventType.Repaint)return;
        if(style==null) {
            style=new GUIStyle(GUI.skin.label){alignment=TextAnchor.MiddleLeft,clipping=TextClipping.Clip,wordWrap=false,richText=false};
            style.normal.textColor=new Color(.78f,1f,.88f);
        }
        style.fontSize=rowSize*46/100;
        Color old=GUI.color;
        foreach(Choice c in choices) {
            GUI.color=c.bounds.Contains(pointer)?new Color(.09f,.43f,.33f,.98f):
                c.selected?new Color(.05f,.28f,.22f,.98f):new Color(.018f,.068f,.065f,.94f);
            GUI.DrawTexture(c.bounds,Texture2D.whiteTexture);
            GUI.color=c.command==null?Color.gray:Color.white;
            GUI.Label(c.bounds,c.label,style);
        }
        GUI.color=Color.white;
        GUI.DrawTexture(new Rect(pointer.x-6,pointer.y,13,2),Texture2D.whiteTexture);
        GUI.DrawTexture(new Rect(pointer.x,pointer.y-6,2,13),Texture2D.whiteTexture);
        GUI.color=old;
    }
}
}


