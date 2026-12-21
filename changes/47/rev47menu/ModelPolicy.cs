using System;
using System.Collections.Generic;
using System.Reflection;

namespace CelestiX.Memory {
 internal sealed class ModelPolicy {
  readonly HashSet<Type> lastActive=new HashSet<Type>();
  int previous=-1;
  float unchanged,next;
  internal bool ShouldTrim(float time,bool idle,int cached,HashSet<Type> active,int unused){
   if(!idle||previous!=cached||!lastActive.SetEquals(active)){
    lastActive.Clear();lastActive.UnionWith(active);
    previous=cached;unchanged=time;
    return false;
   }
   if(unused<4||time-unchanged<15f||time<next)return false;
   next=time+90f;
   return true;
  }
  // An entry retains the asset prefab, not the live instance. Never destroy
  // instances and never evict a type that backs any active replacement.
  internal static void Collect(IEnumerable<MethodBase> keys,HashSet<Type> active,List<MethodBase> candidates){
   candidates.Clear();
   foreach(var key in keys)if(key.DeclaringType!=null&&!active.Contains(key.DeclaringType))candidates.Add(key);
  }
 }
}
