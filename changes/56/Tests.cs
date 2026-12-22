using System;
using System.Collections.Generic;
namespace CelestiX {
 public sealed partial class Localization {
  static void Main(){
   var checks=new Dictionary<string,string>{
    {"WE SEE YOU!","МЫ ТЕБЯ ВИДИМ!"},{"You are alone...","Ты один..."},{"You are not alone","Ты не один"},
    {"We're watching you","Мы следим за тобой"},{"I see your ship","I see your ship"},{"<b>Run</b>","<b>Run</b>"}
   };
   foreach(var pair in checks){string s=pair.Key;Notice(ref s);Notice(ref s);if(s!=pair.Value)throw new Exception(s);}
   var g=new Dictionary<char,float[][]>();Letters(g);
   foreach(var c in "ЫЪЭЁ")foreach(var line in g[c])if(line.Length%2!=0||line.Length<4)throw new Exception();
   int n=0;
   foreach(var line in System.IO.File.ReadAllLines("stage/BepInEx/config/local.paranoiamod.cfg")){
    if(!line.Contains("Messages = ")||line.StartsWith("#"))continue;
    var a=line.Substring(line.IndexOf(" = ")+3).Split(new[]{'|'});Messages(a);
    foreach(var s in a){if(!System.Text.RegularExpressions.Regex.IsMatch(s,"^[А-ЯЁ ]+$"))throw new Exception(s);n++;}
   }
   if(n!=19)throw new Exception(n.ToString());
   Console.WriteLine("Passed 19 config entries, 6 HUD checks, 4 glyphs");
  }
 }
}

