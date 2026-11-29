// Only installed in an isolated disposable game profile.
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Text;
using HarmonyLib;
using RimWorld;
using TurboMegaMod;
using Verse;

[StaticConstructorOnStartup]
public static class SaveCompatProbeLaunch
{
    static SaveCompatProbeLaunch()
    {
        if (Environment.GetCommandLineArgs().Contains("-tmm-save-compat-reload"))
        {
            LongEventHandler.ExecuteWhenFinished(() => GameDataSaveLoader.LoadGame("TMM-SaveCompat"));
        }
    }
}

public sealed class SaveCompatProbe : MapComponent
{
    private int stage;
    private int tick;
    private readonly List<string> errors = new List<string>();

    public SaveCompatProbe(Map map) : base(map) { }

    private static bool Fresh() { return Environment.GetCommandLineArgs().Contains("-tmm-save-compat-fresh"); }
    private static bool Reload() { return Environment.GetCommandLineArgs().Contains("-tmm-save-compat-reload"); }

    private void Check(bool cond, string msg)
    {
        if (!cond) errors.Add(msg);
    }

    private int CountGuestBedPrefixes()
    {
        MethodInfo m = AccessTools.Method(typeof(ThoughtUtility), "RemovePositiveBedroomThoughts", new[] { typeof(Pawn) });
        if (m == null) return -1;
        Patches info = Harmony.GetPatchInfo(m);
        if (info == null || info.Prefixes == null) return 0;
        return info.Prefixes.Count(p => p.owner == "colonyproject.integrated.guestbedloadorder");
    }

    public override void MapComponentTick()
    {
        if (!Fresh() && !Reload()) return;
        tick++;

        if (Fresh() && stage == 0 && tick == 10)
        {
            stage = 1;
            int prefixCount = CountGuestBedPrefixes();
            Check(prefixCount == 1, "Expected 1 guestbedloadorder prefix, got " + prefixCount);

            PendingGuestBedroomThoughts pending = Current.Game.GetComponent<PendingGuestBedroomThoughts>();
            Check(pending != null, "PendingGuestBedroomThoughts component missing");

            ColonyRoleDef role = DefDatabase<ColonyRoleDef>.AllDefsListForReading.FirstOrDefault(r => r != null && r.ranks != null && r.ranks.Count > 0);
            Check(role != null, "No ColonyRoleDef with ranks found");
            ThingDef rifle = DefDatabase<ThingDef>.GetNamedSilentFail("Gun_AssaultRifle");
            Check(rifle != null, "Gun_AssaultRifle missing");

            if (role != null && rifle != null)
            {
                ColonyRank rank = role.ranks[0];
                MethodInfo saveMethod = AccessTools.Method(typeof(RankWeaponPreferences), "Save");
                Check(saveMethod != null, "RankWeaponPreferences.Save missing");
                if (saveMethod != null)
                {
                    saveMethod.Invoke(null, new object[] { role, rank, new List<ThingDef> { rifle } });
                }
                MethodInfo getMethod = AccessTools.Method(typeof(RankWeaponPreferences), "Get");
                ColonyRankUniform u = getMethod == null ? null : getMethod.Invoke(null, new object[] { role, rank }) as ColonyRankUniform;
                Check(u != null && u.weapons != null && u.weapons.Contains(rifle), "RankWeaponPreferences did not store Gun_AssaultRifle");
            }

            GameDataSaveLoader.SaveGame("TMM-SaveCompat");
            WriteReport("SaveCompatFreshProbe.json", prefixCount);
        }
        else if (Reload() && stage == 0 && tick == 10)
        {
            stage = 1;
            int prefixCount = CountGuestBedPrefixes();
            Check(prefixCount == 1, "Expected 1 guestbedloadorder prefix after reload, got " + prefixCount);

            PendingGuestBedroomThoughts pending = Current.Game.GetComponent<PendingGuestBedroomThoughts>();
            Check(pending != null, "PendingGuestBedroomThoughts component missing after reload");

            ColonyRoleDef role = DefDatabase<ColonyRoleDef>.AllDefsListForReading.FirstOrDefault(r => r != null && r.ranks != null && r.ranks.Count > 0);
            ThingDef rifle = DefDatabase<ThingDef>.GetNamedSilentFail("Gun_AssaultRifle");
            bool weaponRestored = false;
            if (role != null && rifle != null)
            {
                MethodInfo getMethod = AccessTools.Method(typeof(RankWeaponPreferences), "Get");
                ColonyRankUniform u = getMethod == null ? null : getMethod.Invoke(null, new object[] { role, role.ranks[0] }) as ColonyRankUniform;
                weaponRestored = u != null && u.weapons != null && u.weapons.Contains(rifle);
            }
            Check(weaponRestored, "RankWeaponPreferences did not restore Gun_AssaultRifle after reload");
            WriteReport("SaveCompatReloadProbe.json", prefixCount);
        }
    }

    private void WriteReport(string fileName, int prefixCount)
    {
        bool passed = errors.Count == 0;
        var sb = new StringBuilder();
        sb.Append("{");
        sb.Append("\"passed\":").Append(passed ? "true" : "false").Append(",");
        sb.Append("\"guestBedPrefixCount\":").Append(prefixCount).Append(",");
        sb.Append("\"errors\":[").Append(string.Join(",", errors.Select(e => "\"" + e.Replace("\"", "\\\"") + "\"").ToArray())).Append("]");
        sb.Append("}");
        File.WriteAllText(Path.Combine(GenFilePaths.SaveDataFolderPath, fileName), sb.ToString(), Encoding.UTF8);
    }
}
