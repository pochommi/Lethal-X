using System;
using System.Collections.Generic;
using System.Reflection;
using BepInEx.Bootstrap;
using HarmonyLib;

namespace CelestiX {
 public sealed partial class Localization {
  static readonly Dictionary<string,string> words = new Dictionary<string,string>(StringComparer.OrdinalIgnoreCase){
   {"I'm always watching.","Я всегда за тобой слежу."},{"behind you.","У тебя за спиной."},
   {"did you see that?","Ты это видел?"},{"Time is running out.","Время на исходе."},
   {"You will never make it out of here.","Тебе отсюда не выбраться."},
   {"you are the only one alive","В живых остался только ты."},
   {"The company is just using you. This is all pointless.","Компания просто использует тебя. Всё это бессмысленно."},
   {"You will regret that.","Ты об этом пожалеешь."},
   {"Unknown lifeform detected nearby.","Рядом обнаружена неизвестная форма жизни."},
   {"Biological anomaly detected.","Обнаружена биологическая аномалия."},
   {"WARNING:\n\nLife support systems compromised.\nLie down and hope it ends quickly.","ВНИМАНИЕ!\n\nЖизнеобеспечение нарушено.\nЛяг и надейся, что всё быстро закончится."},
   {"SYSTEM ERROR: SECURITY BREACH.\n\nAvoid all other crew members.","СИСТЕМНАЯ ОШИБКА. ПРОРЫВ ЗАЩИТЫ.\n\nИзбегай остальных членов экипажа."},
   {"SYSTEM ERROR: CRITICAL RADIATION EXPOSURE.\n\nImmediately discard all flashlights.","СИСТЕМНАЯ ОШИБКА. КРИТИЧЕСКАЯ ДОЗА РАДИАЦИИ.\n\nНемедленно выброси все фонари."},
   {"Left Punch : [Left Click]","Удар левой [ЛКМ]"},{"Right Punch : [Right Click]","Удар правой [ПКМ]"},
   {"WE SEE YOU","МЫ ТЕБЯ ВИДИМ"},{"WE CAN SEE YOU","МЫ ТЕБЯ ВИДИМ"},{"YOU ARE ALONE","ТЫ ОДИН"},
   {"TURN AROUND","ОБЕРНИСЬ"},{"RUN","БЕГИ"},{"HE SEES YOU","ОН ТЕБЯ ВИДИТ"},
   {"YOU ARE NOT ALONE","ТЫ НЕ ОДИН"},{"BEHIND YOU","ЗА СПИНОЙ"},{"LEAVE","УХОДИ"},
   {"DONT LOOK BACK","НЕ ОГЛЯДЫВАЙСЯ"},{"HE IS HERE","ОН ЗДЕСЬ"},
   {"THEY ARE BEHIND YOU","ОНИ ЗА СПИНОЙ"},{"LOOK BEHIND YOU","ОГЛЯНИСЬ"},
   {"DON'T LOOK AT THE SCREEN","НЕ СМОТРИ НА ЭКРАН"},{"HE IS STANDING BEHIND YOU","ОН СТОИТ ЗА ТОБОЙ"},
   {"LEAVE THE SHIP","БЕГИ С КОРАБЛЯ"},{"YOU ARE NOT ALONE ON BOARD","НА БОРТУ ТЫ НЕ ОДИН"},
   {"SIGNAL LOST","СИГНАЛ ПОТЕРЯН"},{"THE CREW IS ALREADY GONE","ЭКИПАЖ УЖЕ ПОГИБ"},
   {"WHY ARE YOU STILL HERE","ПОЧЕМУ ТЫ ЕЩЁ ЗДЕСЬ"}
  };
  static void Message(ref string __result){
   if(__result==null)return;
   string key=__result.Replace("\r","").Replace("\\'","'").Trim();
   if(key.StartsWith("WARNING:\n\nMultiple organ failures detected.",StringComparison.Ordinal))
    __result=key.Replace("WARNING:","ВНИМАНИЕ!").Replace("Multiple organ failures detected.","Отказ внутренних органов.");
   else if(words.TryGetValue(key,out var ru))__result=ru;
  }
  static void Messages(string[] __result){
   if(__result!=null)for(int i=0;i<__result.Length;i++)Message(ref __result[i]);
  }
  // Only short, exact hallucination phrases. Never patch player chat or general TMP text.
  static readonly Dictionary<string,string> hud=new Dictionary<string,string>(StringComparer.OrdinalIgnoreCase){
   {"we see you","Мы тебя видим"},{"we can see you","Мы тебя видим"},
   {"we are watching you","Мы следим за тобой"},{"we're watching you","Мы следим за тобой"},
   {"you are alone","Ты один"},{"you're alone","Ты один"},{"you are not alone","Ты не один"},
   {"you're not alone","Ты не один"},{"i see you","Я тебя вижу"},{"i can see you","Я тебя вижу"},
   {"he sees you","Он тебя видит"},{"they see you","Они тебя видят"}
  };
  static readonly char[] ends={' ','.','!','?','…'};
  static void Notice(ref string __0){
   if(string.IsNullOrEmpty(__0)||__0.Length>40)return;
   string key=__0.TrimEnd(ends);
   if(hud.TryGetValue(key,out var ru))
    __0=(key==key.ToUpperInvariant()?ru.ToUpperInvariant():ru)+__0.Substring(key.Length);
  }
  static void Tip(ref string __0,ref string __1){Notice(ref __0);Notice(ref __1);}
  void Extra(Harmony h){
   foreach(var target in new[]{"DisplayTip","DisplayStatusEffect","DisplayGlobalNotification"}){
    try{h.Patch(AccessTools.Method(typeof(HUDManager),target),prefix:new HarmonyMethod(typeof(Localization),target=="DisplayTip"?nameof(Tip):nameof(Notice)));}
    catch(Exception e){Logger.LogWarning("RU56 "+target+" "+e.Message);}
   }
   void Apply(string id,string version,Action<Assembly> run){
    if(!Chainloader.PluginInfos.TryGetValue(id,out var p)||p.Metadata.Version.ToString()!=version)return;
    try{run(p.Instance.GetType().Assembly);}catch(Exception e){Logger.LogWarning("RU56 "+id+" "+e);}
   }
   void ArrayText(Type t,string name){
    var a=(string[])t.GetField(name,Flags).GetValue(null);
    Messages(a);
    Logger.LogInfo("RU56 "+name+" "+Array.FindAll(a,s=>s!=null&&System.Text.RegularExpressions.Regex.IsMatch(s,"[А-Яа-я]")).Length+"/"+a.Length);
   }
   Apply("Epicool.InsanityRemastered","1.2.0",a=>{
    var t=a.GetType("InsanityRemastered.General.InsanityRemasteredConfiguration");
    ArrayText(t,"tipMessageTexts");ArrayText(t,"statusEffectTexts");
   });
   Apply("SlapitNow.LethalHands","23.0.2",a=>ArrayText(a.GetType("LethalHands.LethalHands"),"controlTips"));
   Apply("Chaos.Diversity","3.1.0",a=>{
    var f=a.GetType("DiversityRemastered.DiversityManager").GetField("text",Flags);
    if((string)f.GetValue(null)=="Free from head : [E]")f.SetValue(null,"Снять с головы [E]");
   });
   Apply("local.paranoiamod","2.8.1",a=>{
    h.Patch(a.GetType("ParanoiaMod.TerminalHaunt").GetMethod("ChooseMessage",Flags),postfix:new HarmonyMethod(typeof(Localization),nameof(Message)));
    var glyphs=(Dictionary<char,float[][]>)a.GetType("ParanoiaMod.BloodText").GetField("Glyphs",Flags).GetValue(null);
    Letters(glyphs);
    h.Patch(a.GetType("ParanoiaMod.RedLightEvent").GetMethod("ParseMessages",Flags),postfix:new HarmonyMethod(typeof(Localization),nameof(Messages)));
    Logger.LogInfo("RU56 terminal and blood ready");
   });
  }
  // Stroke pairs on Paranoia's 4 x 8 grid, origin at bottom left.
  static void Letters(Dictionary<char,float[][]> g){
   void Draw(char c,string lines){
    if(!g.ContainsKey(c))g[c]=Array.ConvertAll(lines.Split(' '),s=>Array.ConvertAll(s.ToCharArray(),n=>(float)(n-'0')));
   }
   Draw('Ъ',"0818103041433414");Draw('Ы',"08002031332404 4840");
   Draw('Э',"0718384741301001 1444");Draw('Ё',"47070040 0434 1817 3837");
  }
 }
}

