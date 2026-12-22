using System;
using System.IO;
using System.Linq;
using RimWorld;
using TurboMegaMod;
using Verse;

[StaticConstructorOnStartup]
public static class BuildingClimateProbeLoad
{
    static BuildingClimateProbeLoad()
    {
        if (Environment.GetCommandLineArgs().Contains("-tmm-building-climate-reload"))
            LongEventHandler.ExecuteWhenFinished(() => GameDataSaveLoader.LoadGame("TMM-BuildingClimate"));
    }
}

public sealed class BuildingClimateProbe : MapComponent
{
    private Building_ClimatePanel small, large;
    private readonly System.Collections.Generic.List<string> checks = new System.Collections.Generic.List<string>();
    private readonly bool reload = Environment.GetCommandLineArgs().Contains("-tmm-building-climate-reload");
    private readonly bool fresh = Environment.GetCommandLineArgs().Contains("-tmm-building-climate-fresh");
    private int age;
    private bool finished;
    public BuildingClimateProbe(Map map) : base(map) { }

    public override void ExposeData()
    {
        Scribe_References.Look(ref small, "small");
        Scribe_References.Look(ref large, "large");
    }

    private float SetTemperatureAndTick(Building_ClimatePanel panel, float temp, out float demand)
    {
        Room room = panel.ConditionedRoom;
        if (room == null) throw new InvalidOperationException("No enclosed room at " + panel.Position);
        room.Temperature = temp;
        panel.TickRare();
        demand = -panel.GetComp<CompPowerTrader>().PowerOutput;
        return room.Temperature;
    }

    public override void MapComponentTick()
    {
        if (finished || (!fresh && !reload)) return;
        try
        {
            age++;
            if (age == 10)
            {
                Find.TickManager.CurTimeSpeed = TimeSpeed.Ultrafast;
                Check("TMM.BuildingClimate.NeedsRoom".Translate().ToString() == (reload
                    ? "Requires an enclosed room." : "Нужно закрытое помещение."), "Localized room requirement");
                if (!reload)
                {
                    small = MakeRoom(map.Center - new IntVec3(14, 0, 0), 5, 5);
                    large = MakeRoom(map.Center + new IntVec3(3, 0, 0), 8, 8);
                }
            }
            if (age != 520 && (reload || age != 550)) return;
            Check(small != null && large != null && small.GetComp<CompPowerTrader>().PowerOn &&
                large.GetComp<CompPowerTrader>().PowerOn, "Panels powered");
            if (reload)
            {
                Check(Math.Abs(small.GetComp<CompTempControl>().TargetTemperature - 24f) < 0.1f &&
                    Math.Abs(large.GetComp<CompTempControl>().TargetTemperature - 17f) < 0.1f, "Both targets restored");
                float draw;
                Check(SetTemperatureAndTick(small, -10f, out draw) > -10f && draw > 0f, "Heating resumed after load");
            }
            else
            {
                float smallDemand, largeDemand, unused;
                Check(small.ConditionedRoom != large.ConditionedRoom &&
                    large.ConditionedRoom.CellCount > small.ConditionedRoom.CellCount, "Different enclosed room areas");
                float smallAfter = SetTemperatureAndTick(small, -40f, out smallDemand);
                float largeAfter = SetTemperatureAndTick(large, -40f, out largeDemand);
                Check(smallAfter > -40f && largeAfter > -40f, "Both panels heat in cold");
                Check(largeDemand > smallDemand * 1.8f, "Larger room draws more power");
                Check(SetTemperatureAndTick(small, 64f, out unused) < 64f, "Cooling in heat");
                Check(FarmingPowerBudget.Climate(36, 21f, 21f, 175f, 200f, -39f) >
                    FarmingPowerBudget.Climate(36, 21f, 21f, 175f, 200f, 1f), "Outdoor temperature gap changes demand");
                float glow = map.glowGrid.GroundGlowAt(small.Position, false, true);
                small.GetComp<CompFlickable>().SwitchIsOn = false;
                Check(SetTemperatureAndTick(small, -10f, out unused) == -10f && unused == 0f, "Flicked off panel does not heat");
                Check(small.GetComp<CompGlower>() == null && large.GetComp<CompGlower>() == null &&
                    Math.Abs(map.glowGrid.GroundGlowAt(small.Position, false, true) - glow) < 0.001f,
                    "No panel lighting at toggling");
                small.GetComp<CompFlickable>().SwitchIsOn = true;
                small.GetComp<CompTempControl>().TargetTemperature = 24f;
                large.GetComp<CompTempControl>().TargetTemperature = 17f;
                GameDataSaveLoader.SaveGame("TMM-BuildingClimate");
                Check(File.Exists(GenFilePaths.FilePathForSavedGame("TMM-BuildingClimate")), "Save written");
            }
            Report(null);
        }
        catch (Exception ex) { Report(ex.ToString()); }
    }

    private Building_ClimatePanel MakeRoom(IntVec3 origin, int width, int height)
    {
        map.fogGrid.ClearAllFog();
        var outer = new CellRect(origin.x, origin.z, width + 2, height + 2);
        foreach (var cell in outer.ExpandedBy(2))
        {
            foreach (Thing thing in cell.GetThingList(map).ToArray())
                if (!(thing is Pawn) && thing.def.destroyable) thing.Destroy(DestroyMode.Vanish);
            map.terrainGrid.SetTerrain(cell, TerrainDefOf.Soil);
        }
        foreach (var cell in outer)
        {
            if (cell.x == outer.minX || cell.x == outer.maxX || cell.z == outer.minZ || cell.z == outer.maxZ)
                GenSpawn.Spawn(ThingMaker.MakeThing(ThingDefOf.Wall, ThingDefOf.BlocksGranite), cell, map);
            else
                map.roofGrid.SetRoof(cell, RoofDefOf.RoofConstructed);
        }
        map.regionAndRoomUpdater.RebuildAllRegionsAndRooms();
        var p = (Building_ClimatePanel)ThingMaker.MakeThing(DefDatabase<ThingDef>.GetNamed("TMM_BuildingClimatePanel"));
        p.SetFaction(Faction.OfPlayer);
        GenSpawn.Spawn(p, origin + new IntVec3(2, 0, 2), map);
        p.GetComp<CompTempControl>().TargetTemperature = 21f;
        Thing gen = ThingMaker.MakeThing(DefDatabase<ThingDef>.GetNamed("VanometricPowerCell"));
        gen.SetFaction(Faction.OfPlayer);
        GenSpawn.Spawn(gen, origin + new IntVec3(2, 0, 3), map);
        return p;
    }

    private void Check(bool ok, string detail)
    {
        if (!ok) throw new InvalidOperationException(detail);
        checks.Add(detail);
    }

    private void Report(string issue)
    {
        finished = true;
        string data = "{\"passed\":" + (issue == null ? "true" : "false") +
            ",\"checks\":[\"" + string.Join("\",\"", checks.ToArray()) + "\"],\"errors\":[" +
            (issue == null ? "" : "\"" + issue.Replace("\\", "/").Replace("\"", "'").Replace("\r", "").Replace("\n", " ") + "\"") + "]}";
        File.WriteAllText(Path.Combine(GenFilePaths.SaveDataFolderPath,
            reload ? "BuildingClimateReloadProbe.json" : "BuildingClimateFreshProbe.json"), data);
    }
}
