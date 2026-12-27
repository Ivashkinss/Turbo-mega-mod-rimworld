using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Reflection.Emit;
using HarmonyLib;
using Verse;

namespace TurboMegaMod
{
    internal static class VisualModsCompatibility
    {
        private static string riversRoot;
        private static string wavesRoot;
        private static string quietWondersRoot;
        private static bool quietWondersEmbedded;
        private static readonly Harmony Harmony = new Harmony("turbomegamod.visualmods.compat");

        internal static void Apply()
        {
            ModContentPack pack = LoadedModManager.RunningModsListForReading.Find(m => m.PackageId == "colonyproject.integrated");
            if (pack == null) return;

            ApplyLivingWaters(pack);
            ApplyWaves(pack);
            ApplyQuietWonders(pack);
            ApplyWeatherReimagined(pack);
        }

        private static bool IsInsideDir(string assemblyPath, string dirPath)
        {
            if (string.IsNullOrEmpty(assemblyPath) || string.IsNullOrEmpty(dirPath)) return false;
            string fullAsm = Path.GetFullPath(assemblyPath);
            string fullDir = Path.GetFullPath(dirPath);
            if (!fullDir.EndsWith(Path.DirectorySeparatorChar.ToString(), StringComparison.Ordinal))
                fullDir += Path.DirectorySeparatorChar;
            return fullAsm.StartsWith(fullDir, StringComparison.OrdinalIgnoreCase);
        }

        private static void ApplyLivingWaters(ModContentPack pack)
        {
            Type targetType = AccessTools.TypeByName("RimWorldRivers.RiverMaterials");
            if (targetType == null) return;
            Assembly targetAsm = targetType.Assembly;
            string component = Path.Combine(pack.RootDir, "Components", "LivingWaters");
            if (!IsInsideDir(targetAsm.Location, component)) return;
            MethodInfo loadMethod = AccessTools.Method(targetType, "Load");
            if (!IsMethodInAssembly(loadMethod, targetAsm)) return;
            riversRoot = component;
            Harmony.Patch(loadMethod, transpiler: new HarmonyMethod(typeof(VisualModsCompatibility), "RedirectRiversRoot"));
        }

        private static void ApplyWaves(ModContentPack pack)
        {
            Type targetType = AccessTools.TypeByName("RimWorldWaves.WaveMaterials");
            if (targetType == null) return;
            Assembly targetAsm = targetType.Assembly;
            string component = Path.Combine(pack.RootDir, "Components", "Waves");
            if (!IsInsideDir(targetAsm.Location, component)) return;
            MethodInfo loadMethod = AccessTools.Method(targetType, "Load");
            if (!IsMethodInAssembly(loadMethod, targetAsm)) return;
            wavesRoot = component;
            Harmony.Patch(loadMethod, transpiler: new HarmonyMethod(typeof(VisualModsCompatibility), "RedirectWavesRoot"));
        }

        private static void ApplyQuietWonders(ModContentPack pack)
        {
            Type previewType = AccessTools.TypeByName("QuietWonders.QWPreview");
            if (previewType == null) return;
            Assembly targetAsm = previewType.Assembly;
            string component = Path.Combine(pack.RootDir, "Components", "QuietWonders");
            if (!IsInsideDir(targetAsm.Location, component)) return;
            quietWondersRoot = component;
            quietWondersEmbedded = true;
            MethodInfo dirGetter = AccessTools.PropertyGetter(previewType, "Dir");
            if (IsMethodInAssembly(dirGetter, targetAsm))
                Harmony.Patch(dirGetter, postfix: new HarmonyMethod(typeof(VisualModsCompatibility), "QuietWondersPreviewDir"));
        }

        private static void ApplyWeatherReimagined(ModContentPack pack)
        {
            Type fremdwetter = AccessTools.TypeByName("WeatherReimagined.Fremdwetter");
            if (fremdwetter == null) return;
            Assembly wrAssembly = fremdwetter.Assembly;
            string component = Path.Combine(pack.RootDir, "Components", "WeatherReimagined");
            if (!IsInsideDir(wrAssembly.Location, component)) return;

            MethodInfo setup = AccessTools.Method(fremdwetter, "Einrichten");
            if (IsMethodInAssembly(setup, wrAssembly))
                Harmony.Patch(setup, transpiler: new HarmonyMethod(typeof(VisualModsCompatibility), "RedirectEmbeddedModLookup"));

            Type newsType = wrAssembly.GetType("WeatherReimagined.Neuigkeiten", false);
            MethodInfo newsCheck = newsType == null ? null : AccessTools.Method(newsType, "Pruefen");
            if (IsMethodInAssembly(newsCheck, wrAssembly))
                Harmony.Patch(newsCheck, prefix: new HarmonyMethod(typeof(VisualModsCompatibility), "SuppressPopup"));

            Type firstStartType = wrAssembly.GetType("WeatherReimagined.Erststart", false);
            MethodInfo firstStartCheck = firstStartType == null ? null : AccessTools.Method(firstStartType, "Pruefen");
            if (IsMethodInAssembly(firstStartCheck, wrAssembly))
                Harmony.Patch(firstStartCheck, prefix: new HarmonyMethod(typeof(VisualModsCompatibility), "SuppressFirstStartInTests"));
        }

        private static bool IsMethodInAssembly(MethodInfo method, Assembly expectedAssembly)
        {
            return method != null && expectedAssembly != null && method.DeclaringType != null && method.DeclaringType.Assembly == expectedAssembly;
        }

        private static string RiversRoot(ModContentPack pack)
        {
            if (pack == null) return riversRoot ?? string.Empty;
            if (pack.PackageId == "colonyproject.integrated" && riversRoot != null) return riversRoot;
            return pack.RootDir;
        }

        private static string WavesRoot(ModContentPack pack)
        {
            if (pack == null) return wavesRoot ?? string.Empty;
            if (pack.PackageId == "colonyproject.integrated" && wavesRoot != null) return wavesRoot;
            return pack.RootDir;
        }

        private static void QuietWondersPreviewDir(ref string __result)
        {
            if (quietWondersRoot != null) __result = Path.Combine(quietWondersRoot, "Previews");
        }

        private static ModMetaData ResolveEmbeddedMod(string identifier, bool ignorePostfix)
        {
            if (quietWondersEmbedded
                && string.Equals(identifier, "choco.quietwonders", StringComparison.OrdinalIgnoreCase)
                && AccessTools.TypeByName("QuietWonders.QuietWondersMod") != null)
            {
                ModMetaData host = ModLister.GetActiveModWithIdentifier("colonyproject.integrated", true);
                if (host != null) return host;
            }
            return ModLister.GetActiveModWithIdentifier(identifier, ignorePostfix);
        }

        private static bool SuppressPopup()
        {
            return false;
        }

        private static bool SuppressFirstStartInTests()
        {
            string[] args = Environment.GetCommandLineArgs();
            for (int i = 0; i < args.Length; i++)
            {
                string arg = args[i];
                if (string.Equals(arg, "-quicktest", StringComparison.OrdinalIgnoreCase)
                    || arg.StartsWith("-tmm-", StringComparison.OrdinalIgnoreCase))
                {
                    return false;
                }
            }
            return true;
        }

        private static IEnumerable<CodeInstruction> RedirectRiversRoot(IEnumerable<CodeInstruction> instructions)
        {
            int replaced = 0;
            MethodInfo getter = AccessTools.PropertyGetter(typeof(ModContentPack), "RootDir");
            MethodInfo replacement = AccessTools.Method(typeof(VisualModsCompatibility), "RiversRoot");
            foreach (CodeInstruction ins in instructions)
            {
                if (ins.Calls(getter))
                {
                    ins.opcode = OpCodes.Call;
                    ins.operand = replacement;
                    replaced++;
                }
                yield return ins;
            }
            if (replaced < 1) throw new InvalidOperationException("Living Waters RiverMaterials.Load RootDir lookup changed: " + replaced);
        }

        private static IEnumerable<CodeInstruction> RedirectWavesRoot(IEnumerable<CodeInstruction> instructions)
        {
            int replaced = 0;
            MethodInfo getter = AccessTools.PropertyGetter(typeof(ModContentPack), "RootDir");
            MethodInfo replacement = AccessTools.Method(typeof(VisualModsCompatibility), "WavesRoot");
            foreach (CodeInstruction ins in instructions)
            {
                if (ins.Calls(getter))
                {
                    ins.opcode = OpCodes.Call;
                    ins.operand = replacement;
                    replaced++;
                }
                yield return ins;
            }
            if (replaced < 1) throw new InvalidOperationException("Waves WaveMaterials.Load RootDir lookup changed: " + replaced);
        }

        private static IEnumerable<CodeInstruction> RedirectEmbeddedModLookup(IEnumerable<CodeInstruction> instructions)
        {
            int replaced = 0;
            MethodInfo target = AccessTools.Method(typeof(ModLister), "GetActiveModWithIdentifier", new[] { typeof(string), typeof(bool) });
            MethodInfo replacement = AccessTools.Method(typeof(VisualModsCompatibility), "ResolveEmbeddedMod", new[] { typeof(string), typeof(bool) });
            foreach (CodeInstruction ins in instructions)
            {
                if (ins.Calls(target))
                {
                    ins.opcode = OpCodes.Call;
                    ins.operand = replacement;
                    replaced++;
                }
                yield return ins;
            }
            if (replaced < 1) throw new InvalidOperationException("Weather Reimagined Fremdwetter.Einrichten lookup changed: " + replaced);
        }
    }
}
