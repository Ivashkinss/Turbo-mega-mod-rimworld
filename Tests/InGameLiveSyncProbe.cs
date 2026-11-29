// Only installed in an isolated disposable game profile.
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using HarmonyLib;
using RimWorld;
using TurboMegaMod;
using UnityEngine;
using Verse;

public sealed class LiveSyncProbe : MapComponent
{
    private int stage;
    private int stageTick;
    private bool capturePending;
    private string captureName;
    private readonly List<string> screenshots = new List<string>();
    private readonly List<string> errors = new List<string>();
    private bool gearRefOpened;
    private bool roomMenuOpened;
    private bool harmonyLoaded;
    private bool permanentModulesOk;

    public LiveSyncProbe(Map map) : base(map) { }

    private static bool Active()
    {
        return Environment.GetCommandLineArgs().Contains("-tmm-live-sync-probe");
    }

    private static string Esc(string s)
    {
        if (s == null) return "null";
        return "\"" + s.Replace("\\", "\\\\").Replace("\"", "\\\"").Replace("\r", "\\r").Replace("\n", "\\n") + "\"";
    }

    private void Check(bool cond, string msg)
    {
        if (!cond) errors.Add(msg);
    }

    public override void MapComponentTick()
    {
        if (!Active()) return;
        stageTick++;

        if (stage == 0 && stageTick == 15)
        {
            harmonyLoaded = Harmony.HasAnyPatches("colonyproject.integrated.equipment")
                && Harmony.HasAnyPatches("colonyproject.integrated.ideologyleaderrank");
            Check(harmonyLoaded, "Harmony patches missing for equipment.slots or ideology.leader.rank");

            var borax = DefDatabase<ThingDef>.GetNamedSilentFail("TMM_Mod_BoraxTank");
            var holy = DefDatabase<ThingDef>.GetNamedSilentFail("TMM_Mod_HolyWaterTank");
            var salt = DefDatabase<ThingDef>.GetNamedSilentFail("TMM_Mod_RockSaltPack");
            Check(borax != null && holy != null && salt != null, "Missing weapon mod defs");
            if (borax != null && holy != null && salt != null)
            {
                var bp = borax.GetCompProperties<CompProperties_EquipmentMod>();
                var hp = holy.GetCompProperties<CompProperties_EquipmentMod>();
                var sp = salt.GetCompProperties<CompProperties_EquipmentMod>();
                permanentModulesOk = bp != null && bp.maxCharges == 0 && bp.rangedOnly
                    && hp != null && hp.maxCharges == 0
                    && sp != null && sp.maxCharges == 0;
                Check(permanentModulesOk, "Permanent module properties mismatch");
            }

            var btn = DefDatabase<MainButtonDef>.GetNamedSilentFail("TMM_GearReference");
            Check(btn != null, "TMM_GearReference MainButtonDef missing");
            if (btn != null)
            {
                Find.MainTabsRoot.SetCurrentTab(btn, false);
            }
            stage = 1;
            stageTick = 0;
        }
        else if (stage == 1 && stageTick == 10)
        {
            gearRefOpened = Find.WindowStack.IsOpen<MainTabWindow_GearReference>();
            Check(gearRefOpened, "MainTabWindow_GearReference did not open");
            captureName = "gear_reference.png";
            capturePending = true;
            stage = 2;
            stageTick = 0;
        }
        else if (stage == 2 && stageTick == 10 && !capturePending)
        {
            Find.MainTabsRoot.EscapeCurrentTab(false);
            Find.WindowStack.Add(new Dialog_RoomBlueprintConfig());
            stage = 3;
            stageTick = 0;
        }
        else if (stage == 3 && stageTick == 10)
        {
            roomMenuOpened = Find.WindowStack.IsOpen<Dialog_RoomBlueprintConfig>();
            Check(roomMenuOpened, "Dialog_RoomBlueprintConfig did not open");
            captureName = "room_blueprints.png";
            capturePending = true;
            stage = 4;
            stageTick = 0;
        }
        else if (stage == 4 && stageTick == 10 && !capturePending)
        {
            Find.WindowStack.TryRemove(typeof(Dialog_RoomBlueprintConfig), false);
            WriteReport();
            stage = 5;
        }
    }

    public override void MapComponentOnGUI()
    {
        if (!Active() || !capturePending) return;
        capturePending = false;
        string dir = Path.Combine(GenFilePaths.SaveDataFolderPath, "Screenshots");
        Directory.CreateDirectory(dir);
        string path = Path.Combine(dir, captureName);
        var cap = AccessTools.Method(AccessTools.TypeByName("UnityEngine.ScreenCapture"), "CaptureScreenshot", new[] { typeof(string) });
        if (cap != null) cap.Invoke(null, new object[] { path });
        screenshots.Add(path);
    }

    private void WriteReport()
    {
        bool passed = errors.Count == 0 && gearRefOpened && roomMenuOpened && harmonyLoaded && permanentModulesOk;
        var sb = new StringBuilder();
        sb.Append("{");
        sb.Append("\"passed\":").Append(passed ? "true" : "false").Append(",");
        sb.Append("\"harmonyLoaded\":").Append(harmonyLoaded ? "true" : "false").Append(",");
        sb.Append("\"permanentModulesOk\":").Append(permanentModulesOk ? "true" : "false").Append(",");
        sb.Append("\"gearRefOpened\":").Append(gearRefOpened ? "true" : "false").Append(",");
        sb.Append("\"roomMenuOpened\":").Append(roomMenuOpened ? "true" : "false").Append(",");
        sb.Append("\"screenshots\":[").Append(string.Join(",", screenshots.Select(Esc).ToArray())).Append("],");
        sb.Append("\"errors\":[").Append(string.Join(",", errors.Select(Esc).ToArray())).Append("]");
        sb.Append("}");
        File.WriteAllText(Path.Combine(GenFilePaths.SaveDataFolderPath, "LiveSyncProbe.json"), sb.ToString(), Encoding.UTF8);
    }
}
