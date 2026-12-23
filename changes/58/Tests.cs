using System;
partial class Gameplay {
 static void Main(){
  if(Rarity58(30)!=10||Rarity58(0)!=0||Rarity58(1)!=1)throw new Exception("Weight");
  if(Phase58(0)!=0||Phase58(2.49f)!=0||Phase58(2.5f)!=2||Phase58(44)!=2||Phase58(45)!=1)throw new Exception("Watcher");
  Console.WriteLine("Passed 8 watcher checks");
 }
}
