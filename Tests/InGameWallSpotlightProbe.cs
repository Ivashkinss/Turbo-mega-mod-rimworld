using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Text;
using RimWorld;
using UnityEngine;
using Verse;
using Verse.AI;
using TurboMegaMod;

[StaticConstructorOnStartup]
public static class WallSpotlightProbeLaunch
{
    static WallSpotlightProbeLaunch()
    {
        if (Environment.GetCommandLineArgs().Contains("-tmm-wall-spotlight-reload"))
            LongEventHandler.ExecuteWhenFinished(() => GameDataSaveLoader.LoadGame("TMM-WallSpotlight"));
    }
}

public sealed class WallSpotlightProbe : MapComponent
{
    private const string TexturePath = "Things/Building/Security/TMM_WallSpotlight";
    private const string SaveName = "TMM-WallSpotlight";
    private static readonly IntVec3 Mount = new IntVec3(50, 0, 50);
    private static readonly IntVec3 SecondMount = new IntVec3(78, 0, 50);
    private static readonly IntVec3 BeamCell = new IntVec3(50, 0, 45);
    private static readonly IntVec3 RearCell = new IntVec3(50, 0, 56);
    private static readonly IntVec3 SecondBeamCell = new IntVec3(78, 0, 45);
    private static readonly MethodInfo OutdoorsAndDark = typeof(Thing).Assembly.GetType("DarknessCombatUtility")
        .GetMethod("IsOutdoorsAndDark", new[] { typeof(Thing) });

    private readonly List<string> checks = new List<string>();
    private readonly List<string> errors = new List<string>();
    private ThingWithComps lamp;
    private ThingWithComps switchedOffLamp;
    private Building support;
    private Building generator;
    private float baseline;
    private float secondBaseline;
    private int tick;
    private bool finished;
    private Pawn enemy, ally, neutral;
    private ThingWithComps ordinary;

    private void Cycle(ThingWithComps fixture)
    {
        var comp = fixture.GetComp<CompWallSpotlight>();
        string label = ("TMM.Spotlight." + comp.Mode).Translate().ToString();
        comp.CompGetGizmosExtra().OfType<Command_Action>().First(c => c.defaultLabel.Contains(label)).action();
    }

    private Pawn PlacePawn(Faction faction, IntVec3 cell)
    {
        var p = PawnGenerator.GeneratePawn(new PawnGenerationRequest(PawnKindDefOf.Colonist,
            faction, forceGenerateNewPawn: true, canGeneratePawnRelations: false,
            fixedBiologicalAge: 30, allowDowned: false, allowAddictions: false));
        p.equipment.DestroyAllEquipment();
        GenSpawn.Spawn(p, cell, map);
        p.jobs.StartJob(JobMaker.MakeJob(JobDefOf.Wait, 60000), JobCondition.InterruptForced);
        return p;
    }

    private int Effects(Pawn p)
    {
        return p.health.hediffSet.hediffs.Count(h => h.def.defName == "TMM_Hediff_SpotlightIlluminated");
    }

    public WallSpotlightProbe(Map map) : base(map) { }

    public override void ExposeData()
    {
        base.ExposeData();
        Scribe_References.Look(ref lamp, "wallSpotlight_lamp");
        Scribe_References.Look(ref switchedOffLamp, "wallSpotlight_offLamp");
        Scribe_References.Look(ref support, "wallSpotlight_support");
        Scribe_References.Look(ref generator, "wallSpotlight_generator");
        Scribe_Values.Look(ref baseline, "wallSpotlight_baseline");
        Scribe_Values.Look(ref secondBaseline, "wallSpotlight_secondBaseline");
    }

    public override void MapComponentTick()
    {
        if (finished || map != Find.CurrentMap) return;
        bool reload = Environment.GetCommandLineArgs().Contains("-tmm-wall-spotlight-reload");
        if (!reload && !Environment.GetCommandLineArgs().Contains("-tmm-wall-spotlight-fresh")) return;
        tick++;
        if (tick == 10) Find.TickManager.CurTimeSpeed = TimeSpeed.Fast;
        try
        {
            if (reload) Reload();
            else Fresh();
        }
        catch (Exception ex)
        {
            errors.Add(ex.ToString());
            WriteReport(reload);
        }
    }

    private void Fresh()
    {
        if (tick == 1215 || tick == 1315)
        {
            int hour = tick == 1215 ? 12 : 0;
            int delta = (hour - GenLocalDate.HourOfDay(map) + 24) % 24;
            Find.TickManager.DebugSetTicksGame(Find.TickManager.TicksGame + delta * 2500);
            map.skyManager.ForceSetCurSkyGlow(hour == 12 ? 1f : 0.1f);
        }
        switch (tick)
        {
            case 10:
                Prepare();
                break;
            case 360:
                Assert(IsPowered(lamp) && IsOn(lamp) && Glow(BeamCell) > baseline + 0.4f,
                    "PoweredSpotlightLightsForwardCell", LightState(lamp, BeamCell));
                Assert(Glow(BeamCell) > Glow(RearCell) + 0.4f, "ProjectionFacesAwayFromWall",
                    "front=" + Glow(BeamCell) + ", rear=" + Glow(RearCell));
                Assert(!IsDarkAtNight(BeamCell) && IsDarkAtNight(RearCell),
                    "NightPenaltyClearedOnlyForLitTarget", "front=" + Glow(BeamCell) + ", rear=" + Glow(RearCell));
                lamp.GetComp<CompFlickable>().SwitchIsOn = false;
                break;
            case 415:
                Assert(!IsOn(lamp) && DarkAgain(BeamCell, baseline), "SwitchRemovesLight", LightState(lamp, BeamCell));
                Assert(IsDarkAtNight(BeamCell), "NightPenaltyReturnsWhenSwitchedOff", LightState(lamp, BeamCell));
                lamp.GetComp<CompFlickable>().SwitchIsOn = true;
                break;
            case 765:
                Assert(IsPowered(lamp) && Glow(BeamCell) > baseline + 0.4f,
                    "SwitchRestoresLight", LightState(lamp, BeamCell));
                generator.Destroy(DestroyMode.Vanish);
                break;
            case 865:
                Assert(IsOn(lamp) && !IsPowered(lamp) && DarkAgain(BeamCell, baseline),
                    "LossOfPowerRemovesLight", LightState(lamp, BeamCell));
                generator = SpawnPowerSource(Mount);
                switchedOffLamp.GetComp<CompFlickable>().SwitchIsOn = false;
                break;
            case 1215:
                // Quicktest may generate hostiles in ancient ruins revealed by ClearAllFog.
                var preexisting = map.attackTargetsCache.TargetsHostileToFaction(Faction.OfPlayer)
                    .Where(t => t.Thing.Spawned && !t.ThreatDisabled(null) && GenHostility.IsActiveThreatToPlayer(t)).ToArray();
                foreach (var t in preexisting) t.Thing.Destroy(DestroyMode.Vanish);
                Assert(!map.attackTargetsCache.TargetsHostileToFaction(Faction.OfPlayer).Any(t =>
                    t.Thing.Spawned && !t.ThreatDisabled(null) && GenHostility.IsActiveThreatToPlayer(t)),
                    "PeacefulFixture", "removed=" + string.Join(",", preexisting.Select(t => t.Thing.def.defName).ToArray()));
                Cycle(lamp);
                Cycle(switchedOffLamp);
                Cycle(switchedOffLamp);
                switchedOffLamp.GetComp<CompFlickable>().SwitchIsOn = true;
                ordinary = SpawnLamp(DefDatabase<ThingDef>.GetNamed("StandingLamp"), new IntVec3(87, 0, 55));
                break;
            case 1314:
                Assert(map.skyManager.CurSkyGlow >= 0.5f && lamp.GetComp<CompWallSpotlight>().Mode == WallSpotlightMode.AutoNight &&
                    Glow(BeamCell) == 0f && Mathf.Abs(lamp.GetComp<CompPowerTrader>().PowerOutput + 11f) < 0.1f,
                    "AutoNightDayStandby", LightState(lamp, BeamCell));
                break;
            case 1570:
                Assert(map.skyManager.CurSkyGlow < 0.5f && Glow(BeamCell) >= 0.5f && Mathf.Abs(lamp.GetComp<CompPowerTrader>().PowerOutput + 110f) < 0.1f,
                    "AutoNightDarkFullPower", LightState(lamp, BeamCell));
                Assert(IsPowered(switchedOffLamp) && DarkAgain(SecondBeamCell, secondBaseline),
                    "AlertQuiet", LightState(switchedOffLamp, SecondBeamCell));
                ally = PlacePawn(Faction.OfPlayer, SecondBeamCell + IntVec3.East);
                neutral = PlacePawn(Find.FactionManager.AllFactionsListForReading.First(f =>
                    !f.IsPlayer && !f.Hidden && !f.HostileTo(Faction.OfPlayer) && f.def.humanlikeFaction),
                    SecondBeamCell + IntVec3.West);
                enemy = PlacePawn(Find.FactionManager.FirstFactionOfDef(FactionDefOf.Pirate) ?? Faction.OfAncientsHostile, SecondBeamCell);
                break;
            case 1670:
                Assert(Glow(SecondBeamCell) >= 0.5f && Effects(enemy) == 1, "AlertLightsEnemyOnce", LightState(switchedOffLamp, SecondBeamCell));
                Assert(Effects(ally) == 0 && Effects(neutral) == 0, "FriendlyAndNeutralExcluded", neutral.Faction.Name);
                enemy.Position = ordinary.Position + IntVec3.North;
                enemy.Notify_Teleported();
                enemy.jobs.StartJob(JobMaker.MakeJob(JobDefOf.Wait, 60000), JobCondition.InterruptForced);
                break;
            case 1770:
                Assert(IsPowered(ordinary) && Glow(enemy.Position) > 0.35f && Effects(enemy) == 0,
                    "OrdinaryLampDoesNotMark", LightState(ordinary, enemy.Position));
                enemy.Position = SecondBeamCell;
                enemy.Notify_Teleported();
                enemy.jobs.StartJob(JobMaker.MakeJob(JobDefOf.Wait, 60000), JobCondition.InterruptForced);
                break;
            case 1840:
                Assert(Effects(enemy) == 1, "ReenterBeam", enemy.Position.ToString());
                switchedOffLamp.GetComp<CompFlickable>().SwitchIsOn = false;
                break;
            case 1920:
                Assert(Effects(enemy) == 0 && DarkAgain(SecondBeamCell, secondBaseline), "FlickClearsEffect", LightState(switchedOffLamp, SecondBeamCell));
                switchedOffLamp.GetComp<CompFlickable>().SwitchIsOn = true;
                break;
            case 2250:
                Assert(Effects(enemy) == 1, "AlertReactivated", LightState(switchedOffLamp, SecondBeamCell));
                enemy.Destroy(DestroyMode.Vanish);
                break;
            case 2350:
                Assert(IsPowered(switchedOffLamp) && DarkAgain(SecondBeamCell, secondBaseline), "AlertEnds", LightState(switchedOffLamp, SecondBeamCell));
                switchedOffLamp.GetComp<CompFlickable>().SwitchIsOn = false;
                break;
            case 2410:
                Assert(IsPowered(lamp) && IsOn(lamp) && Glow(BeamCell) > baseline + 0.4f &&
                    !IsOn(switchedOffLamp) && DarkAgain(SecondBeamCell, secondBaseline),
                    "SaveContainsLitAndSwitchedOffFixtures", LightState(lamp, BeamCell) + " / " + LightState(switchedOffLamp, SecondBeamCell));
                GameDataSaveLoader.SaveGame(SaveName);
                Assert(File.Exists(GenFilePaths.FilePathForSavedGame(SaveName)), "SavedFixture", SaveName);
                WriteReport(false);
                break;
        }
    }

    private void Reload()
    {
        switch (tick)
        {
            case 360:
                Assert(lamp.GetComp<CompWallSpotlight>().Mode == WallSpotlightMode.AutoNight &&
                    switchedOffLamp.GetComp<CompWallSpotlight>().Mode == WallSpotlightMode.AlertOnly,
                    "BothModesRestored", lamp.GetComp<CompWallSpotlight>().CompInspectStringExtra());
                Cycle(switchedOffLamp);
                Assert(lamp != null && lamp.Spawned && support != null && support.Spawned &&
                    generator != null && generator.Spawned && IsPowered(lamp) && IsOn(lamp) &&
                    Glow(BeamCell) > baseline + 0.4f, "PoweredLightRestoredAfterLoad", LightState(lamp, BeamCell));
                Assert(switchedOffLamp != null && switchedOffLamp.Spawned && !IsOn(switchedOffLamp) &&
                    DarkAgain(SecondBeamCell, secondBaseline), "OffStateRestoredAfterLoad", LightState(switchedOffLamp, SecondBeamCell));
                switchedOffLamp.GetComp<CompFlickable>().SwitchIsOn = true;
                break;
            case 710:
                Assert(IsPowered(switchedOffLamp) && Glow(SecondBeamCell) > secondBaseline + 0.4f,
                    "RestoredSwitchCanTurnLightOn", LightState(switchedOffLamp, SecondBeamCell));
                support.Destroy(DestroyMode.Deconstruct);
                Assert(!lamp.Spawned, "WallDeconstructionRemovesSpotlightImmediately", "destroyed=" + lamp.Destroyed);
                break;
            case 765:
                Assert(DarkAgain(BeamCell, baseline), "WallDeconstructionClearsLight", "glow=" + Glow(BeamCell));
                Building secondSupport = (SecondMount + GenAdj.CardinalDirections[0]).GetEdifice(map);
                secondSupport.Destroy(DestroyMode.KillFinalize);
                break;
            case 820:
                Assert(!switchedOffLamp.Spawned && DarkAgain(SecondBeamCell, secondBaseline),
                    "WallDestructionRemovesSpotlightAndLight", "spawned=" + switchedOffLamp.Spawned + ", glow=" + Glow(SecondBeamCell));
                WriteReport(true);
                break;
        }
    }

    private void Prepare()
    {
        map.fogGrid.ClearAllFog();
        foreach (IntVec3 cell in new CellRect(37, 39, 54, 25))
        {
            foreach (Thing thing in cell.GetThingList(map).ToArray())
            {
                if (thing is Pawn || !thing.Spawned) continue;
                if (thing.def.destroyable) thing.Destroy(DestroyMode.Vanish);
                else thing.DeSpawn();
            }
            map.terrainGrid.SetTerrain(cell, TerrainDefOf.Soil);
            map.roofGrid.SetRoof(cell, null);
        }
        map.regionAndRoomUpdater.RebuildAllRegionsAndRooms();
        baseline = Glow(BeamCell);
        secondBaseline = Glow(SecondBeamCell);

        ThingDef def = DefDatabase<ThingDef>.GetNamed("TMM_WallSpotlight");
        Assert(def.label == "\u043d\u0430\u0441\u0442\u0435\u043d\u043d\u044b\u0439 \u043f\u0440\u043e\u0436\u0435\u043a\u0442\u043e\u0440" &&
            def.description.StartsWith("\u0423\u0441\u0438\u043b\u0435\u043d\u043d\u044b\u0439", StringComparison.Ordinal),
            "RussianDefInjectedLoaded", def.label);
        string[] directions = { "north", "east", "south", "west", "Icon" };
        Assert(directions.All(direction =>
        {
            Texture2D texture = ContentFinder<Texture2D>.Get(TexturePath + "_" + direction, false);
            return texture != null && texture.width == 256 && texture.height == 256;
        }), "AllFiveSpotlightTexturesLoaded", string.Join(",", directions));

        IntVec3 wallCell = new IntVec3(63, 0, 55);
        Building temporaryWall = SpawnWall(wallCell);
        for (int i = 0; i < 4; i++)
        {
            Rot4 rot = new Rot4(i);
            IntVec3 position = wallCell - GenAdj.CardinalDirections[i];
            bool wallAccepted = GenConstruct.CanPlaceBlueprintAt(def, position, rot, map).Accepted;
            bool emptyRejected = !GenConstruct.CanPlaceBlueprintAt(def, new IntVec3(63, 0, 60), rot, map).Accepted;
            Assert(wallAccepted && emptyRejected, "PlacementRotation" + i, "wall=" + wallAccepted + ", open=" + !emptyRejected);
        }
        temporaryWall.Destroy(DestroyMode.Vanish);

        support = SpawnWall(Mount + GenAdj.CardinalDirections[0]);
        SpawnWall(SecondMount + GenAdj.CardinalDirections[0]);
        ConnectPowerLine(Mount);
        ConnectPowerLine(SecondMount);
        generator = SpawnPowerSource(Mount);
        SpawnPowerSource(SecondMount);
        lamp = SpawnLamp(def, Mount);
        switchedOffLamp = SpawnLamp(def, SecondMount);
        Assert(Mount.Standable(map) && Mount.GetEdifice(map) == null, "AttachmentLeavesFloorOpen", Mount.ToString());
    }

    private Building SpawnWall(IntVec3 cell)
    {
        return (Building)GenSpawn.Spawn(ThingMaker.MakeThing(ThingDefOf.Wall, ThingDefOf.BlocksGranite), cell, map);
    }

    private ThingWithComps SpawnLamp(ThingDef def, IntVec3 cell)
    {
        Thing thing = ThingMaker.MakeThing(def);
        thing.SetFaction(Faction.OfPlayer);
        return (ThingWithComps)GenSpawn.Spawn(thing, cell, map, Rot4.North);
    }

    private Building SpawnPowerSource(IntVec3 mount)
    {
        Thing source = ThingMaker.MakeThing(DefDatabase<ThingDef>.GetNamed("VanometricPowerCell"));
        source.SetFaction(Faction.OfPlayer);
        return (Building)GenSpawn.Spawn(source, mount + new IntVec3(10, 0, 0), map);
    }

    private void ConnectPowerLine(IntVec3 mount)
    {
        ThingDef conduitDef = DefDatabase<ThingDef>.GetNamed("PowerConduit");
        for (int x = 1; x < 10; x++)
        {
            Thing conduit = ThingMaker.MakeThing(conduitDef);
            conduit.SetFaction(Faction.OfPlayer);
            GenSpawn.Spawn(conduit, mount + new IntVec3(x, 0, 0), map);
        }
    }

    private bool IsDarkAtNight(IntVec3 cell)
    {
        Thing target = GenSpawn.Spawn(ThingMaker.MakeThing(ThingDefOf.Steel), cell, map);
        float formerSkyGlow = map.skyManager.CurSkyGlow;
        try
        {
            map.skyManager.ForceSetCurSkyGlow(0.1f);
            return (bool)OutdoorsAndDark.Invoke(null, new object[] { target });
        }
        finally
        {
            map.skyManager.ForceSetCurSkyGlow(formerSkyGlow);
            target.Destroy(DestroyMode.Vanish);
        }
    }

    private float Glow(IntVec3 cell)
    {
        return map.glowGrid.GroundGlowAt(cell, false, true);
    }

    private bool DarkAgain(IntVec3 cell, float expected)
    {
        return Mathf.Abs(Glow(cell) - expected) < 0.04f;
    }

    private static bool IsPowered(ThingWithComps thing)
    {
        return thing != null && thing.GetComp<CompPowerTrader>().PowerOn;
    }

    private static bool IsOn(ThingWithComps thing)
    {
        return thing != null && thing.GetComp<CompFlickable>().SwitchIsOn;
    }

    private string LightState(ThingWithComps thing, IntVec3 cell)
    {
        CompPowerTrader power = thing == null ? null : thing.GetComp<CompPowerTrader>();
        return "sky=" + map.skyManager.CurSkyGlow + ", power=" + IsPowered(thing) + ", switch=" + IsOn(thing) +
            ", net=" + (power != null && power.PowerNet != null) + ", glow=" + Glow(cell);
    }

    private void Assert(bool passed, string name, string detail)
    {
        string result = name + "=" + passed + " (" + detail + ")";
        checks.Add(result);
        if (!passed) errors.Add(result);
    }

    private void WriteReport(bool reload)
    {
        finished = true;
        string file = Path.Combine(GenFilePaths.SaveDataFolderPath,
            reload ? "WallSpotlightReloadProbe.json" : "WallSpotlightFreshProbe.json");
        string json = "{\"passed\":" + (errors.Count == 0 ? "true" : "false") +
            ",\"checks\":[" + string.Join(",", checks.Select(Quote).ToArray()) +
            "],\"errors\":[" + string.Join(",", errors.Select(Quote).ToArray()) + "]}";
        File.WriteAllText(file + ".tmp", json, Encoding.UTF8);
        File.Move(file + ".tmp", file);
    }

    private static string Quote(string value)
    {
        return "\"" + value.Replace("\\", "\\\\").Replace("\"", "\\\"").Replace("\r", "\\r").Replace("\n", "\\n") + "\"";
    }
}
