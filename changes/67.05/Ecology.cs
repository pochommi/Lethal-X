using System;
public static class Ecology {
 public static string Group(string flow){
  switch(flow){
   case "Level1Flow":case "Level1FlowExtraLarge":case "Level1Flow3Exits":case "ExpandedFacility":case "FracturedComplexFlow":return "factory";
   case "Level2Flow":case "SpookyManorFlow":return "manor";
   case "Level3Flow":case "Level3ButCoolFlowRenewed":case "DeepSewersFlow":return "mine";
   case "ToystoreFlow":case "CarnivalFlow":return "toy";
   case "MuseumInteriorFlow":case "GrandArmoryFlowBackup":return "exhibit";
   case "GreenhouseFlow":case "AquaticDungeonFlow":return "nature";
   case "LabFlow":case "RubberRoomsFlow":return "lab";
   default:return "";
  }
 }
 public static int Weight(string g,string name){
  if(g=="")return 1;
  switch(name){
   case "Nutcracker":return g=="toy"||g=="exhibit"?3:g=="manor"?1:0;
   case "Jester":return g=="toy"?3:g=="manor"||g=="exhibit"?1:0;
   case "Butler":case "Mistress":case "Lord Of The Manor":return g=="manor"?2:g=="exhibit"?1:0;
   case "Girl":return g=="toy"||g=="manor"?2:g=="factory"||g=="mine"?0:1;
   case "Clay Surgeon":return g=="lab"||g=="exhibit"?2:g=="mine"||g=="nature"?0:1;
   case "Janitor":return g=="factory"||g=="lab"?2:g=="mine"||g=="nature"||g=="toy"?0:1;
   case "Bunker Spider":case "Centipede":return g=="mine"?2:1;
   case "Flowerman":case "Puffer":return g=="nature"?2:1;
   case "Spring":return g=="factory"||g=="lab"?2:1;
   default:return 1;
  }
 }
 public static int Count(int original,int quota,bool special,float roll,int used){
  if(original<=0||quota<4)return 0;
  int scaled=(int)(original*Curve67.CR(quota)*(special?.35f:1f)+roll);
  return special?Math.Min(scaled,Math.Max(0,Math.Min(2,1+(quota-4)/6)-used)):scaled;
 }
 public static bool Special(string id){
  id=id.Replace(" ","").Replace("_","").ToLowerInvariant();
  return id.Contains("fantrap")||id.Contains("industrialfan")||id.Contains("microwave")||id.Contains("flashturret")||id.Contains("laserturret");
 }
 public static bool Keep(int seed,string key,int quota){
  uint h=unchecked((uint)seed);
  foreach(char c in key)h=unchecked((h^c)*16777619u);
  h^=h>>16; h=unchecked(h*0x7feb352du); h^=h>>15;
  return h%100<(quota<=2?15u:35u);
 }
}


