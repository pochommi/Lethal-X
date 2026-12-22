using System;
namespace CelestiX.Memory {
 internal static class Policy {
  internal static bool Small(float deltaSquared)=>deltaSquared<0.0225f;
  internal static bool Far(float remaining,float stop)=>remaining>Math.Max(5f,stop+2f)&&remaining<float.PositiveInfinity;
  internal static float Cap(float current,float range,float limit)=>Math.Min(current,Math.Max(limit,range*2f));
 }
}
