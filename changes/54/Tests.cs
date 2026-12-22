using System;
class Tests{
 static void Check(bool ok){if(!ok)throw new Exception();}
 static void Main(){
  Check(Ecology.Weight(Ecology.Group("Level1Flow"),"Nutcracker")==0);
  Check(Ecology.Weight(Ecology.Group("ToystoreFlow"),"Nutcracker")==3);
  Check(Ecology.Weight(Ecology.Group("unlisted"),"Nutcracker")==1);
  foreach(string key in new[]{"FunctionalMicrowave","FlashTurretUpdated","Laser Turret"}){
   Check(Ecology.Special(key));int a=0,b=0;
   for(int i=0;i<10000;i++){if(Ecology.Keep(i,key,1))a++;if(Ecology.Keep(i,key,3))b++;}
   Check(a>1300&&a<1700&&b>3300&&b<3700);
   Console.WriteLine(key+" "+a+" "+b);
  }
  Check(!Ecology.Special("Turret")&&!Ecology.Special("Landmine"));
 }
}
