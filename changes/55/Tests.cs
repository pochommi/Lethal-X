using System;
using CelestiX.Memory;
class Tests {
 static void Check(bool ok){if(!ok)throw new Exception();}
 static void Main(){
  Check(Policy.Small(.14f*.14f)&&!Policy.Small(.15f*.15f));
  Check(!Policy.Far(5,0)&&Policy.Far(6,0)&&!Policy.Far(6,5));
  Check(!Policy.Far(float.PositiveInfinity,0)&&!Policy.Far(float.NaN,0));
  Check(Policy.Cap(100,5,18)==18&&Policy.Cap(100,16,18)==32&&Policy.Cap(12,5,18)==12);
  int accepted=0;float last=0;
  for(int i=1;i<=100;i++){
   float target=i*.04f;
   if(!Policy.Small((target-last)*(target-last))){accepted++;last=target;}
  }
  Check(accepted==25&&last==4);
  Console.WriteLine("Passed. Synthetic accepted "+accepted+"/100");
 }
}
