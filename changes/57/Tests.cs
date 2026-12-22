using System;
class Tests {
 static void Main(){
  int count=0;
  for(int n=0;n<8;n++){
   bool accepted=VisionSkin.Eligible((n&1)!=0,(n&2)!=0,(n&4)!=0);
   if(accepted!=(n==2))throw new Exception("candidate "+n);
   count++;
  }
  Console.WriteLine("Passed "+count+" candidate states");
 }
}
