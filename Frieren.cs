// CelestiX Frieren compatibility layer. The Thunderstore 0.1.9 archive reports 0.1.8 in BepInEx.
// Match the actual assembly MVID to leave unknown versions alone.
using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using System.Reflection.Emit;
using BepInEx;
using BepInEx.Bootstrap;
using HarmonyLib;
using UnityEngine;

namespace CelestiX.Frieren
{
    [BepInPlugin("celestix.frieren","Frieren FIXED","1.0.0")]
    [BepInDependency("dtopaz.frieren")]
    public sealed class Cloth : BaseUnityPlugin
    {
        private void Awake()
        {
            var asm=Chainloader.PluginInfos["dtopaz.frieren"].Instance.GetType().Assembly;
            if (asm.ManifestModule.ModuleVersionId!=new Guid("69892e15-f8f8-4ca3-8e28-00f25ad5ed22"))
            {
                Logger.LogWarning("Unknown Frieren assembly. Keeping original solver.");
                return;
            }
            var type=asm.GetType("FrierenMod.ClothSurface",true);
            var harmony=new Harmony("celestix.frieren");
            try
            {
                harmony.Patch(AccessTools.DeclaredMethod(type,"VertexPose"),transpiler:new HarmonyMethod(typeof(Cloth),nameof(VertexPose)));
                harmony.Patch(AccessTools.DeclaredMethod(type,"Deform"),transpiler:new HarmonyMethod(typeof(Cloth),nameof(Deform)));
                Logger.LogInfo("Cloth solver ready");
            }
            catch(Exception e) { Logger.LogWarning(e.Message); }
        }

        // All channels, bone order, arithmetic order and vertex indices are preserved.
        // Skip replacing the method if another mod has already changed it.
        internal static IEnumerable<CodeInstruction> VertexPose(IEnumerable<CodeInstruction> instructions, MethodBase original)
        {
            var input=instructions.ToList();
            var t=original.DeclaringType;
            var weights=t.GetField("weights",BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance);
            var skin=t.GetField("skin",BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance);
            if (weights?.FieldType!=typeof(BoneWeight[]) || skin?.FieldType!=typeof(Matrix4x4[]) ||
                input.Count!=73 || input.Count(x=>x.opcode==OpCodes.Ldfld && Equals(x.operand,skin))!=4)
                return input;
            return new [] { new CodeInstruction(OpCodes.Ldarg_0),new CodeInstruction(OpCodes.Ldfld,weights),
                new CodeInstruction(OpCodes.Ldarg_0),new CodeInstruction(OpCodes.Ldfld,skin),
                new CodeInstruction(OpCodes.Ldarg_1),new CodeInstruction(OpCodes.Call,typeof(Solver).GetMethod(nameof(Solver.Blend))),
                new CodeInstruction(OpCodes.Ret) };
        }

        // Capture avatar axes and hip after UpdatePose and before the vertex loop. No state persists across frames.
        internal static IEnumerable<CodeInstruction> Deform(IEnumerable<CodeInstruction> instructions, ILGenerator generator)
        {
            var body=instructions.ToList();
            if(body.Count!=275 || (body[1].operand as MethodInfo)?.Name!="UpdatePose") return body;
            var reads=new List<Tuple<int,int,string>>();
            for(int i=4; i<body.Count; ++i)
            {
                var m=body[i].operand as MethodInfo;
                if(m?.DeclaringType!=typeof(Transform)) continue;
                if ((m.Name=="get_right"||m.Name=="get_forward") && body[i-2].opcode==OpCodes.Ldarg_0 &&
                    (body[i-1].operand as FieldInfo)?.Name=="avatar")
                    reads.Add(Tuple.Create(i-2,i,m.Name));
                if (m.Name=="get_position" && body[i-4].opcode==OpCodes.Ldarg_0 &&
                    (body[i-3].operand as FieldInfo)?.Name=="joint" && body[i-2].opcode==OpCodes.Ldc_I4_S &&
                    Convert.ToInt32(body[i-2].operand)==12 && body[i-1].opcode==OpCodes.Ldelem_Ref)
                    reads.Add(Tuple.Create(i-4,i,"hip"));
            }
            if(reads.Count!=4 || reads.Select(x=>x.Item3).Distinct().Count()!=3) return body;
            var locals=new Dictionary<string,LocalBuilder>();
            var init=new List<CodeInstruction>();
            foreach(var read in reads)
            {
                if(!locals.TryGetValue(read.Item3,out var slot))
                {
                    slot=generator.DeclareLocal(typeof(Vector3));
                    locals.Add(read.Item3,slot);
                    for(int i=read.Item1;i<=read.Item2;i++) init.Add(new CodeInstruction(body[i].opcode,body[i].operand));
                    init.Add(new CodeInstruction(OpCodes.Stloc,slot));
                }
                // Preserve all labels and exception boundaries on the original instructions.
                for (int i=read.Item1;i<read.Item2;i++){body[i].opcode=OpCodes.Nop; body[i].operand=null;}
                body[read.Item2].opcode=OpCodes.Ldloc;
                body[read.Item2].operand=slot;
            }
            body.InsertRange(2,init);
            return body;
        }
    }

    public static class Solver
    {
        public static Matrix4x4 Blend(BoneWeight[] weights,Matrix4x4[] skin,int i)
        {
            var w=weights[i];
            ref var a=ref skin[w.boneIndex0];
            ref var b=ref skin[w.boneIndex1];
            ref var c=ref skin[w.boneIndex2];
            ref var d=ref skin[w.boneIndex3];
            float x=w.weight0,y=w.weight1,z=w.weight2,u=w.weight3;
            Matrix4x4 r;
            r.m00=a.m00*x+b.m00*y+c.m00*z+d.m00*u;
            r.m10=a.m10*x+b.m10*y+c.m10*z+d.m10*u;
            r.m20=a.m20*x+b.m20*y+c.m20*z+d.m20*u;
            r.m30=a.m30*x+b.m30*y+c.m30*z+d.m30*u;
            r.m01=a.m01*x+b.m01*y+c.m01*z+d.m01*u;
            r.m11=a.m11*x+b.m11*y+c.m11*z+d.m11*u;
            r.m21=a.m21*x+b.m21*y+c.m21*z+d.m21*u;
            r.m31=a.m31*x+b.m31*y+c.m31*z+d.m31*u;
            r.m02=a.m02*x+b.m02*y+c.m02*z+d.m02*u;
            r.m12=a.m12*x+b.m12*y+c.m12*z+d.m12*u;
            r.m22=a.m22*x+b.m22*y+c.m22*z+d.m22*u;
            r.m32=a.m32*x+b.m32*y+c.m32*z+d.m32*u;
            r.m03=a.m03*x+b.m03*y+c.m03*z+d.m03*u;
            r.m13=a.m13*x+b.m13*y+c.m13*z+d.m13*u;
            r.m23=a.m23*x+b.m23*y+c.m23*z+d.m23*u;
            r.m33=a.m33*x+b.m33*y+c.m33*z+d.m33*u;
            return r;
        }
    }
}
