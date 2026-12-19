// CelestiX compatibility patch for the legacy interior rules shipped with Wesley's Interiors.
// Source assemblies stay untouched on disk. Never redirect a different plugin or engine revision.
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Security.Cryptography;
using BepInEx;
using BepInEx.Logging;
using Mono.Cecil;

namespace CelestiX.Wesley
{
    public static class InteriorBridge
    {
        private const string Rule = "DunGen.TileConnectionRule";
        private const string KnownDunGen = "D62BBC63EAE39EF388797194796ED9CF5A3E7C857FE31F7E5B7310ED78262DB6";
        private const string KnownFixer = "3D574523D8BF2F7EEE63EB339E8641F120CCFFC26051A720778703FA50B19580";
        private const string KnownInteriors = "67BD403ADAF18F19C12E362B7EB43E0012F6E3BA101681F44CD0926A8F543F53";

        public static IEnumerable<string> TargetDLLs { get { yield return "Assembly-CSharp.dll"; } }

        public static void Patch(AssemblyDefinition asm)
        {
            var log=Logger.CreateLogSource("CelestiX.Wesley");
            try
            {
                string plugin=Path.Combine(Paths.PluginPath,"Magic_Wesley-WesleysInteriors","WesleysInteriorShenanigans.dll");
                if (!File.Exists(plugin)) return;
                string fixer=Path.Combine(Paths.BepInExRootPath,"patchers","baconya-BaconFixer","BaconFixer.Preloader.dll");
                string dungeon=Path.Combine(Paths.ManagedPath,"DunGen.dll");
                log.LogInfo(Apply(asm,plugin,fixer,dungeon));
            }
            catch(Exception e) { log.LogWarning("Skipping Wesley's Interiors bridge: "+e.Message); }
        }

        private static bool Match(string file,string expected)
        {
            if (!File.Exists(file)) return false;
            using (var stream=File.OpenRead(file))
            using (var sha=SHA256.Create())
                return BitConverter.ToString(sha.ComputeHash(stream)).Replace("-","")==expected;
        }

        internal static string Apply(AssemblyDefinition asm,string plugin,string fixer,string dungeon)
        {
            var module=asm.MainModule;
            if (asm.Name.Name!="Assembly-CSharp" || module.GetType(Rule)!=null ||
                module.ExportedTypes.Any(x => x.FullName==Rule)) return "No bridge required";
            var target=module.AssemblyReferences.FirstOrDefault(x=>x.Name=="DunGen");
            if (target==null || !Match(plugin,KnownInteriors) || !Match(fixer,KnownFixer) ||
                !Match(dungeon,KnownDunGen)) return "Unexpected versions. The compatibility bridge was skipped.";

            // This known BaconFixer build forwards the other public DunGen types but skips this one.
            // The installed DunGen version still dispatches the four-argument connection delegate.
            // Forwarding the enclosing type also resolves the nested delegate and result enum.
            module.ExportedTypes.Add(new ExportedType("DunGen","TileConnectionRule",module,target)
                { IsForwarder=true });
            return "Forwarded legacy Wesley's Interiors tile rules to DunGen.dll";
        }
    }
}
