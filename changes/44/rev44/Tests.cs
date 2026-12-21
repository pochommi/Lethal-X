using System;
using CelestiX.MaskedRules;
class Tests {
 static int n;
 static void Assert(bool check,string msg){
  if(!check)throw new Exception(msg);
  n++;
 }
 static void Main(){
  int allowed=0,corpse=0,lost=0;
  for(int i=0;i<100;i++){
   var g=new LandingGate();
   g.Roll(i);
   for(int j=0;j<90;j++)g.Roll(0);
   if(g.Open)allowed++;
   g.Consume();g.Roll(0);
   Assert(!g.Open,"second natural spawn");
  }
  Assert(allowed==1,"one eligible landing per 100 tickets");
  for(int i=0;i<500;i++){
   var d=new DeathGate(i,25,120);
   if(d.Check(200,false,false,false,false,true)==MaskAction.Corpse)corpse++;
   if(d.Check(25,false,false,false,true,false)==MaskAction.Lost)lost++;
   d.Done=true;
   Assert(d.Check(230,false,false,false,true,true)==MaskAction.None,"duplicate");
  }
  Assert(corpse==1,"one corpse ticket per 500");
  Assert(lost==500,"no missing body roll");
  var rare=new DeathGate(0,0,180);
  Assert(rare.Check(179,false,false,false,false,true)==MaskAction.None,"too soon");
  Assert(rare.Check(180,false,false,true,false,true)==MaskAction.None,"busy");
  Assert(rare.Check(180,false,false,false,false,true)==MaskAction.Corpse,"delay passed");
  Assert(rare.Check(180,false,false,false,false,false)==MaskAction.None,"unconfirmed loss");
  rare.Locked=true;
  Assert(rare.Check(181,false,false,false,true,false)==MaskAction.None,"reentrant");
  rare.Locked=false;
  Assert(rare.Check(181,false,true,false,true,false)==MaskAction.None&&rare.Done,"managed");
  var invalid=new DeathGate(0,10,120);
  Assert(invalid.Check(200,true,false,false,true,false)==MaskAction.None&&invalid.Done,"invalid");
  Assert(DeathGate.Abyss(3,0,true,true),"permanent out of bounds");
  Assert(!DeathGate.Abyss(2,0,false,false),"successful recovery");
  Assert(!DeathGate.Abyss(0,30,true,false),"lower floor");
  Assert(!DeathGate.Abyss(0,30,false,true),"lower path");
  Assert(DeathGate.Abyss(0,30,false,false),"void");
  Assert(DeathGate.Infection(false,4,4,false),"masked kill");
  Assert(DeathGate.Infection(true,0,0,true),"attacker");
  Assert(!DeathGate.Infection(false,2,4,false),"gravity");
  Console.WriteLine("OK "+n+" policy checks");
 }
}

