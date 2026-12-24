using System;
internal static class Curve67 {
 internal static int Quota=>1+Math.Max(0,TimeOfDay.Instance?.timesFulfilledQuota??0);
 internal static float Rate(int q,string risk){
  float x=Math.Min(1,Math.Max(0,q-1)/14f);
  float bias=0;
  switch((risk??"").Trim().ToUpperInvariant()){
   case "D":case "E":case "F":bias=-.16f;break;
   case "C":bias=-.08f;break;
   case "A":bias=.08f;break;
   case "S":bias=.16f;break;
   case "S+":case "S++":case "S+++":bias=.24f;break;
  }
  return .1f+.9f*x*(1+bias*(1-x));
 }
 internal static float CR(int q)=>q<4?0:Math.Min(1,(q-3)/12f);
 internal static float Roll(int seed,string key){
  uint h=unchecked((uint)seed);
  foreach(char c in key)h=unchecked((h^c)*16777619u);
  h^=h>>16;h=unchecked(h*0x7feb352du);h^=h>>15;
  return (h%10000)/10000f;
 }
}
