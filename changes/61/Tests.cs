using System;
using System.Collections.Generic;
namespace UnityEngine.SceneManagement {
 public static class SceneManager {
  public struct Scene {public bool isLoaded;}
  public static Scene scene;
  public static Scene GetSceneByName(string name)=>scene;
 }
}
namespace CelestiX.Memory {
 using UnityEngine.SceneManagement;
 class Ref {public static implicit operator bool(Ref r)=>r!=null;}
 class Choice {public int id,rarity;}
 class Level:Ref {public Choice[] dungeonFlowTypes;public string sceneName="test";}
 class StartOfRound {public Level currentLevel;public bool inShipPhase,shipHasLanded;}
 class Flow:Ref {public string name="Test";}
 class Map {public Flow dungeonFlow=new Flow();}
 class RoundManager:Ref {public static RoundManager Instance=new RoundManager();public Map[] dungeonFlowTypes={new Map()};}
 public sealed partial class Bootstrap {
  class Pair {public string path="tiles-missing";}
  static bool loaded=true;static void Release(){loaded=false;}
  static object ready=new object();
  static Dictionary<string,Pair> flows=new Dictionary<string,Pair>{{"Test",new Pair()}};
  class Log {public void LogWarning(string s){throw new Exception(s);}public void LogInfo(string s){}}
  static Log log=new Log();
  static void Main(){
   var round=new StartOfRound{currentLevel=new Level{dungeonFlowTypes=new[]{new Choice{id=-1,rarity=2},new Choice{id=0,rarity=1}}}};
   Warm61(round);Warm61(round);if(ticket61!=2)throw new Exception();
   Orbit61(round);if(!loaded)throw new Exception();
   round.inShipPhase=true;round.shipHasLanded=true;Orbit61(round);if(!loaded)throw new Exception();
   round.shipHasLanded=false;SceneManager.scene.isLoaded=true;Orbit61(round);if(!loaded)throw new Exception();
   SceneManager.scene.isLoaded=false;Orbit61(round);if(loaded)throw new Exception();
   Console.WriteLine("Passed orbit guard and route tests");
  }
 }
}
