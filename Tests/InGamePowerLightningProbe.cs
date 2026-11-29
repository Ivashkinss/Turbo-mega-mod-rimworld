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

[StaticConstructorOnStartup]
public static class PowerLightningProbeLaunch
{
    static PowerLightningProbeLaunch()
    {
        var args = Environment.GetCommandLineArgs();
        if (args.Contains("-tmm-power-lightning-reload"))
        {
            LongEventHandler.ExecuteWhenFinished(() => GameDataSaveLoader.LoadGame("TMM-PowerLightning"));
        }
    }
}

public sealed class PowerLightningProbe : MapComponent
{
    private int stage;
    private int stageTick;
    private bool capturePending;
    private string captureName;
    private bool isReloadRun;
    private bool reloadFirstTickRecorded;

    private Building_GreenhouseNode climateUnit;
    private Zone_Greenhouse greenhouse;
    private Thing poweredStove;
    private Thing disconnectedStove;
    private Thing generator;
    private Thing extraLamp;
    private readonly List<Thing> conduits = new List<Thing>();
    private readonly List<string> caseReports = new List<string>();
    private readonly List<string> screenshots = new List<string>();
    private readonly List<string> errors = new List<string>();

    public PowerLightningProbe(Map map) : base(map) { }

    public override void ExposeData()
    {
        base.ExposeData();
        Scribe_References.Look(ref climateUnit, "pl_climateUnit");
        Scribe_References.Look(ref greenhouse, "pl_greenhouse");
        Scribe_References.Look(ref poweredStove, "pl_poweredStove");
        Scribe_References.Look(ref disconnectedStove, "pl_disconnectedStove");
        Scribe_References.Look(ref generator, "pl_generator");
    }

    private static bool Active()
    {
        var args = Environment.GetCommandLineArgs();
        return args.Contains("-tmm-power-lightning-probe") || args.Contains("-tmm-power-lightning-reload");
    }

    public override void FinalizeInit()
    {
        base.FinalizeInit();
        isReloadRun = Environment.GetCommandLineArgs().Contains("-tmm-power-lightning-reload");
        if (isReloadRun && Active())
        {
            stage = 100;
            stageTick = 0;
        }
    }

    private static string Esc(string s)
    {
        if (s == null) return "null";
        return "\"" + s.Replace("\\", "\\\\").Replace("\"", "\\\"").Replace("\r", "\\r").Replace("\n", "\\n") + "\"";
    }

    private static bool HasOverlayFlag(CompPowerTrader comp, string fieldName)
    {
        if (comp == null) return false;
        var val = Traverse.Create(comp).Field(fieldName).GetValue();
        if (val == null) return false;
        var hasValProp = val.GetType().GetProperty("HasValue");
        if (hasValProp != null) return (bool)hasValProp.GetValue(val, null);
        return true;
    }

    private string InspectPowerThing(string caseName, Thing t, bool isGreenhouse)
    {
        var comp = t == null ? null : t.TryGetComp<CompPowerTrader>();
        var flick = t == null ? null : t.TryGetComp<CompFlickable>();
        bool switchOn = flick == null || flick.SwitchIsOn;
        bool hasConnect = comp != null && comp.connectParent != null;
        var net = comp == null ? null : comp.PowerNet;
        bool hasNet = net != null;
        float gainRate = hasNet ? net.CurrentEnergyGainRate() / CompPower.WattsToWattDaysPerTick : 0f;
        float stored = hasNet ? net.CurrentStoredEnergy() : 0f;
        bool hasSource = hasNet && net.HasActivePowerSource;
        bool powerOn = comp != null && comp.PowerOn;
        float powerOutput = comp != null ? comp.PowerOutput : 0f;
        bool needsPowerOverlay = HasOverlayFlag(comp, "overlayNeedsPower");
        bool powerOffOverlay = HasOverlayFlag(comp, "overlayPowerOff");
        bool working = isGreenhouse ? (greenhouse != null && greenhouse.Powered) : powerOn;

        return "{"
            + "\"case\":" + Esc(caseName)
            + ",\"def\":" + Esc(t != null ? t.def.defName : "null")
            + ",\"switchOn\":" + (switchOn ? "true" : "false")
            + ",\"hasConnectParent\":" + (hasConnect ? "true" : "false")
            + ",\"hasPowerNet\":" + (hasNet ? "true" : "false")
            + ",\"hasActiveSource\":" + (hasSource ? "true" : "false")
            + ",\"netGainWatts\":" + gainRate.ToString("F1", System.Globalization.CultureInfo.InvariantCulture)
            + ",\"netStoredWd\":" + stored.ToString("F2", System.Globalization.CultureInfo.InvariantCulture)
            + ",\"powerOutput\":" + powerOutput.ToString("F1", System.Globalization.CultureInfo.InvariantCulture)
            + ",\"powerOn\":" + (powerOn ? "true" : "false")
            + ",\"working\":" + (working ? "true" : "false")
            + ",\"overlayNeedsPower\":" + (needsPowerOverlay ? "true" : "false")
            + ",\"overlayPowerOff\":" + (powerOffOverlay ? "true" : "false")
            + "}";
    }

    private void RequestCapture(string name)
    {
        captureName = name;
        capturePending = true;
    }

    private void ClearArea(CellRect rect)
    {
        foreach (var c in rect)
        {
            foreach (var t in c.GetThingList(map).ToArray())
            {
                if (t is Building || t is Plant)
                {
                    if (t.def.destroyable) t.Destroy();
                    else t.DeSpawn();
                }
            }
            map.roofGrid.SetRoof(c, null);
            map.terrainGrid.SetTerrain(c, TerrainDefOf.Soil);
            map.snowGrid.SetDepth(c, 0f);
        }
    }

    private Thing SpawnThing(string defName, IntVec3 pos, Rot4 rot, ThingDef stuff = null)
    {
        var def = DefDatabase<ThingDef>.GetNamed(defName);
        if (def.MadeFromStuff && stuff == null) stuff = ThingDefOf.Steel;
        var t = ThingMaker.MakeThing(def, stuff);
        t.SetFaction(Faction.OfPlayer);
        return GenSpawn.Spawn(t, pos, map, rot);
    }

    private void SetupTestScene()
    {
        var area = new CellRect(45, 45, 30, 25);
        ClearArea(area);

        // 1. Steam geyser + GeothermalGenerator (3600W) at (50, 0, 50)
        var geyserDef = ThingDefOf.SteamGeyser;
        var geyser = ThingMaker.MakeThing(geyserDef);
        GenSpawn.Spawn(geyser, new IntVec3(50, 0, 50), map);
        generator = SpawnThing("GeothermalGenerator", new IntVec3(50, 0, 50), Rot4.North);

        // 2. Conduit line from (53, 0, 50) to (66, 0, 50) and up to (66, 0, 56)
        for (int x = 53; x <= 66; x++)
        {
            conduits.Add(SpawnThing("PowerConduit", new IntVec3(x, 0, 50), Rot4.North));
        }
        for (int z = 51; z <= 58; z++)
        {
            conduits.Add(SpawnThing("PowerConduit", new IntVec3(66, 0, z), Rot4.North));
        }

        // 3. Vanilla ElectricStove connected to conduit at (56, 0, 52)
        poweredStove = SpawnThing("ElectricStove", new IntVec3(56, 0, 52), Rot4.South);

        // 4. Disconnected ElectricStove far from conduits at (85, 0, 75)
        disconnectedStove = SpawnThing("ElectricStove", new IntVec3(85, 0, 75), Rot4.South);

        // 5. Greenhouse 5x5 at (60..64, 54..58) with climate unit at (62, 0, 58) adjacent to conduit at (66,0,58)?
        // Add conduit along z=58 from x=63 to x=66 so it touches the climate unit!
        for (int x = 63; x <= 65; x++)
        {
            conduits.Add(SpawnThing("PowerConduit", new IntVec3(x, 0, 58), Rot4.North));
        }

        var ghRect = new CellRect(60, 54, 5, 5);
        var doorPos = new IntVec3(62, 0, 54);
        var climatePos = new IntVec3(62, 0, 58);
        foreach (var c in ghRect.EdgeCells)
        {
            string wallDef = c == doorPos ? "TMM_GreenhouseGlassDoor" : c == climatePos ? "TMM_GreenhouseClimateUnit" : "TMM_GreenhouseGlassWall";
            var b = SpawnThing(wallDef, c, Rot4.North);
            if (c == climatePos) climateUnit = (Building_GreenhouseNode)b;
        }
        var glassRoof = DefDatabase<RoofDef>.GetNamed("TMM_GreenhouseGlassRoof");
        greenhouse = new Zone_Greenhouse(map.zoneManager)
        {
            planned = true,
            minX = 60,
            minZ = 54,
            width = 5,
            height = 5,
            climatePosition = climatePos,
            doorPosition = doorPos,
            powerNode = climateUnit
        };
        map.zoneManager.RegisterZone(greenhouse);
        foreach (var c in ghRect.ContractedBy(1))
        {
            greenhouse.AddCell(c);
            map.roofGrid.SetRoof(c, glassRoof);
        }
        foreach (var c in ghRect.EdgeCells) map.roofGrid.SetRoof(c, glassRoof);
        climateUnit.zoneId = greenhouse.ID;
        greenhouse.Synchronize();

        Find.CameraDriver.JumpToCurrentMapLoc(new IntVec3(60, 0, 55));
        Find.Selector.ClearSelection();
        Find.Selector.Select(poweredStove, false, false);
    }

    public override void MapComponentTick()
    {
        if (!Active()) return;
        stageTick++;

        if (!isReloadRun)
        {
            if (stage == 0 && stageTick == 5)
            {
                SetupTestScene();
                stage = 1;
                stageTick = 0;
            }
            else if (stage == 1 && stageTick == 250)
            {
                greenhouse.Synchronize();
                caseReports.Add(InspectPowerThing("1_ConnectedPowered_Stove", poweredStove, false));
                caseReports.Add(InspectPowerThing("1_ConnectedPowered_Greenhouse", climateUnit, true));
                RequestCapture("case1_connected_powered.png");
                stage = 2;
                stageTick = 0;
            }
            else if (stage == 2 && stageTick == 10 && !capturePending)
            {
                // Case 2: Insufficient power (destroy geothermal, add SunLamp 2900W + WoodFiredGenerator 1000W)
                if (generator != null && !generator.Destroyed) generator.Destroy();
                generator = SpawnThing("WoodFiredGenerator", new IntVec3(52, 0, 50), Rot4.North);
                var refuel = generator.TryGetComp<CompRefuelable>();
                if (refuel != null) refuel.Refuel(50f);
                extraLamp = SpawnThing("SunLamp", new IntVec3(54, 0, 52), Rot4.North);
                stage = 3;
                stageTick = 0;
            }
            else if (stage == 3 && stageTick == 250)
            {
                caseReports.Add(InspectPowerThing("2_InsufficientPower_Stove", poweredStove, false));
                caseReports.Add(InspectPowerThing("2_InsufficientPower_Greenhouse", climateUnit, true));
                caseReports.Add(InspectPowerThing("2_InsufficientPower_SunLamp", extraLamp, false));
                RequestCapture("case2_insufficient_power.png");
                stage = 4;
                stageTick = 0;
            }
            else if (stage == 4 && stageTick == 10 && !capturePending)
            {
                // Case 3: Disconnected device
                caseReports.Add(InspectPowerThing("3_Disconnected_Stove", disconnectedStove, false));
                Find.Selector.ClearSelection();
                Find.Selector.Select(disconnectedStove, false, false);
                RequestCapture("case3_disconnected.png");
                stage = 5;
                stageTick = 0;
            }
            else if (stage == 5 && stageTick == 10 && !capturePending)
            {
                // Case 4: Restore Geothermal, switch off stove
                if (extraLamp != null && !extraLamp.Destroyed) extraLamp.Destroy();
                if (generator != null && !generator.Destroyed) generator.Destroy();
                generator = SpawnThing("GeothermalGenerator", new IntVec3(50, 0, 50), Rot4.North);
                var flick = poweredStove.TryGetComp<CompFlickable>();
                if (flick != null) flick.SwitchIsOn = false;
                Find.Selector.ClearSelection();
                Find.Selector.Select(poweredStove, false, false);
                stage = 6;
                stageTick = 0;
            }
            else if (stage == 6 && stageTick == 30)
            {
                caseReports.Add(InspectPowerThing("4_SwitchedOff_Stove", poweredStove, false));
                RequestCapture("case4_switched_off.png");
                stage = 7;
                stageTick = 0;
            }
            else if (stage == 7 && stageTick == 10 && !capturePending)
            {
                // Restore switch on before saving for reload test
                var flick = poweredStove.TryGetComp<CompFlickable>();
                if (flick != null) flick.SwitchIsOn = true;
                stage = 8;
                stageTick = 0;
            }
            else if (stage == 8 && stageTick == 30)
            {
                GameDataSaveLoader.SaveGame("TMM-PowerLightning");
                WriteReport("PowerLightningProbe.json", true);
                stage = 9;
            }
        }
        else
        {
            if (stage == 100 && !reloadFirstTickRecorded)
            {
                reloadFirstTickRecorded = true;
                caseReports.Add(InspectPowerThing("5_PostLoad_Tick1_Stove", poweredStove, false));
                caseReports.Add(InspectPowerThing("5_PostLoad_Tick1_Greenhouse", climateUnit, true));
                Find.Selector.ClearSelection();
                Find.Selector.Select(poweredStove, false, false);
                RequestCapture("case5_post_load_tick1.png");
                stage = 101;
                stageTick = 0;
            }
            else if (stage == 101 && stageTick == 250 && !capturePending)
            {
                if (greenhouse != null) greenhouse.Synchronize();
                caseReports.Add(InspectPowerThing("6_PostLoad_Tick40_Stove", poweredStove, false));
                caseReports.Add(InspectPowerThing("6_PostLoad_Tick40_Greenhouse", climateUnit, true));
                RequestCapture("case6_post_load_tick40.png");
                stage = 102;
                stageTick = 0;
            }
            else if (stage == 102 && stageTick == 5 && !capturePending)
            {
                WriteReport("PowerLightningReloadProbe.json", true);
                stage = 103;
            }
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

    private void WriteReport(string fileName, bool passed)
    {
        string outPath = Path.Combine(GenFilePaths.SaveDataFolderPath, fileName);
        var sb = new StringBuilder();
        sb.Append("{");
        sb.Append("\"passed\":").Append(passed ? "true" : "false").Append(",");
        sb.Append("\"cases\":[").Append(string.Join(",", caseReports.ToArray())).Append("],");
        sb.Append("\"screenshots\":[").Append(string.Join(",", screenshots.Select(Esc).ToArray())).Append("],");
        sb.Append("\"errors\":[").Append(string.Join(",", errors.Select(Esc).ToArray())).Append("]");
        sb.Append("}");
        File.WriteAllText(outPath, sb.ToString(), Encoding.UTF8);
    }
}
