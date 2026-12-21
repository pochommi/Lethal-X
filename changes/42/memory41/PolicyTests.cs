using System;
using System.Collections.Generic;
using System.Reflection;
namespace CelestiX.Memory {
 class PolicyTests {
  class A{} class B{} class C{} class D{} class E{}
  static int n;
  static void Assert(bool expected,string name){if(!expected)throw new Exception(name);n++;}
  static void Main(){
   var p=new ModelPolicy();
   var live=new HashSet<Type>{typeof(A)};
   var list=new List<MethodBase>();
   var keys=new List<MethodBase>();
   foreach(var type in new[]{typeof(A),typeof(B),typeof(C),typeof(D),typeof(E)})keys.Add(type.GetConstructors()[0]);
   ModelPolicy.Collect(keys,live,list);
   Assert(list.Count==4&&!list.Contains(keys[0]),"preserve live");
   Assert(!p.ShouldTrim(0,true,5,live,4),"start");
   Assert(!p.ShouldTrim(14,true,5,live,4),"debounce");
   Assert(!p.ShouldTrim(16,false,5,live,4),"not in orbit");
   Assert(!p.ShouldTrim(17,true,5,live,4),"wait after landing");
   live.Clear();live.Add(typeof(B));
   ModelPolicy.Collect(keys,live,list);
   Assert(list.Count==4&&!list.Contains(keys[1]),"swap same count");
   Assert(!p.ShouldTrim(35,true,5,live,4),"changed active");
   Assert(p.ShouldTrim(50,true,5,live,4),"idle");
   Assert(!p.ShouldTrim(139,true,5,live,4),"cooldown");
   Assert(p.ShouldTrim(140,true,5,live,4),"next");
   Assert(!p.ShouldTrim(240,true,4,live,3)&&!p.ShouldTrim(280,true,4,live,3),"too few");
   Assert(!p.ShouldTrim(281,true,6,live,5),"changed cache");
   Console.WriteLine("OK "+n+" policy checks");
  }
 }
}
