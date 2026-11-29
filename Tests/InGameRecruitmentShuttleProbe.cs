// Only installed in an isolated disposable game profile.
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using RimWorld;
using TurboMegaMod;
using Verse;

[StaticConstructorOnStartup]
public static class RecruitmentShuttleProbeLaunch
{
    static RecruitmentShuttleProbeLaunch()
    {
        var args = Environment.GetCommandLineArgs();
        if (args.Contains("-tmm-recruit-shuttle-reload-pending"))
        {
            LongEventHandler.ExecuteWhenFinished(() => GameDataSaveLoader.LoadGame("TMM-RecruitShuttlePending"));
        }
        else if (args.Contains("-tmm-recruit-shuttle-reload-flight"))
        {
            LongEventHandler.ExecuteWhenFinished(() => GameDataSaveLoader.LoadGame("TMM-RecruitShuttleInFlight"));
        }
        else if (args.Contains("-tmm-recruit-shuttle-blocked-reload"))
        {
            LongEventHandler.ExecuteWhenFinished(() => GameDataSaveLoader.LoadGame("TMM-RecruitShuttleBlocked"));
        }
        else if (args.Contains("-tmm-recruit-safelanding-roof-reload"))
        {
            LongEventHandler.ExecuteWhenFinished(() => GameDataSaveLoader.LoadGame("TMM-RecruitSafeRoof"));
        }
    }
}

public sealed class RecruitmentShuttleProbe : MapComponent
{
    private int stage;
    private int tick;
    private Building_RecruitmentTerminal terminal;
    private int orderedPawnId;
    private int expectedSilverAfterHire;
    private int lettersBeforeArrival;
    private readonly List<string> checks = new List<string>();
    private readonly List<string> errors = new List<string>();

    public RecruitmentShuttleProbe(Map map) : base(map) { }

    public override void ExposeData()
    {
        base.ExposeData();
        Scribe_References.Look(ref terminal, "rs_terminal");
        Scribe_Values.Look(ref orderedPawnId, "rs_pawnId");
        Scribe_Values.Look(ref expectedSilverAfterHire, "rs_silverAfterHire");
    }

    private static bool HasArg(string f) { return Environment.GetCommandLineArgs().Contains(f); }

    private void Assert(bool cond, string name, string detail)
    {
        checks.Add(name + "=" + cond + " (" + detail + ")");
        if (!cond) errors.Add(name + ": " + detail);
    }

    private static void SetupSilverAndHire(Map map, out Building_RecruitmentTerminal term, out Pawn chosen)
    {
        IntVec3 pos = CellFinder.StandableCellNear(map.Center, map, 12);
        term = (Building_RecruitmentTerminal)ThingMaker.MakeThing(DefDatabase<ThingDef>.GetNamed("TMM_RecruitmentTerminal"));
        term.SetFaction(Faction.OfPlayer);
        GenSpawn.Spawn(term, pos, map, Rot4.South);

        IntVec3 stockCell = CellFinder.StandableCellNear(pos + new IntVec3(4, 0, 0), map, 8);
        Zone_Stockpile stock = new Zone_Stockpile(StorageSettingsPreset.DefaultStockpile, map.zoneManager);
        map.zoneManager.RegisterZone(stock);
        for (int dx = -3; dx <= 3; dx++)
            for (int dz = -3; dz <= 3; dz++)
            {
                IntVec3 c = stockCell + new IntVec3(dx, 0, dz);
                if (c.InBounds(map) && c.Standable(map) && map.zoneManager.ZoneAt(c) == null) stock.AddCell(c);
            }
        for (int i = 0; i < 20; i++)
        {
            Thing silver = ThingMaker.MakeThing(ThingDefOf.Silver);
            silver.stackCount = 500;
            GenPlace.TryPlaceThing(silver, stockCell, map, ThingPlaceMode.Near);
        }

        var state = WorldComponent_RecruitmentTerminal.Instance;
        string err;
        state.TrySearchCandidates(map, new RecruitmentFilterState(), out err);
        chosen = state.CandidateA;
        state.TryHireCandidate(map, chosen, out err);
    }

    private Pawn FindColonistById(int id)
    {
        return map.mapPawns.FreeColonistsSpawned.FirstOrDefault(p => p.thingIDNumber == id);
    }

    public override void MapComponentTick()
    {
        tick++;

        if (HasArg("-tmm-recruit-shuttle-fresh"))
        {
            if (stage == 0 && tick == 10)
            {
                stage = 1;
                Pawn chosen;
                SetupSilverAndHire(map, out terminal, out chosen);
                orderedPawnId = chosen.thingIDNumber;

                var state = WorldComponent_RecruitmentTerminal.Instance;
                string err;
                bool repeatBlocked = !state.TryHireCandidate(map, chosen, out err);
                Assert(repeatBlocked && state.PendingArrivalCount == 1, "HireAndRepeatBlocked", "pending=" + state.PendingArrivalCount);

                if (terminal != null && !terminal.Destroyed) terminal.Destroy(DestroyMode.Deconstruct);
                GameDataSaveLoader.SaveGame("TMM-RecruitShuttlePending");

                // Trigger shuttle launch
                int rem = Find.TickManager.TicksGame % 30;
                if (rem != 0) Find.TickManager.DebugSetTicksGame(Find.TickManager.TicksGame + (30 - rem));
                Find.TickManager.DebugSetTicksGame(Find.TickManager.TicksGame + 330);
                state.WorldComponentTick();

                bool inShip = !Find.WorldPawns.Contains(chosen)
                    && Find.TransportShipManager.AllTransportShips.Any(s => s.TransporterComp != null && s.TransporterComp.innerContainer.Contains(chosen));
                Assert(inShip && state.PendingArrivalCount == 0, "ShuttleLaunchedSoleOwner", "inShip=" + inShip + ",pending=" + state.PendingArrivalCount);

                GameDataSaveLoader.SaveGame("TMM-RecruitShuttleInFlight");
                WriteReport("ShuttleFreshProbe.json");
            }
        }
        else if (HasArg("-tmm-recruit-shuttle-reload-pending"))
        {
            if (stage == 0 && tick == 10)
            {
                stage = 1;
                var state = WorldComponent_RecruitmentTerminal.Instance;
                Assert(state.PendingArrivalCount == 1, "ReloadPendingOrderPresent", "pending=" + state.PendingArrivalCount);
            }
            if (stage == 1 && (FindColonistById(orderedPawnId) != null || tick > 1500))
            {
                stage = 2;
                Pawn p = FindColonistById(orderedPawnId);
                Assert(p != null && p.Spawned && p.Faction == Faction.OfPlayer, "ReloadPendingLandedAndUnloaded", "arrived=" + (p != null) + ",ticks=" + tick);
                WriteReport("ShuttleReloadPendingProbe.json");
            }
        }
        else if (HasArg("-tmm-recruit-shuttle-reload-flight"))
        {
            if (stage == 0 && (FindColonistById(orderedPawnId) != null || tick > 1500))
            {
                stage = 1;
                Pawn p = FindColonistById(orderedPawnId);
                int dupes = map.mapPawns.FreeColonistsSpawned.Count(c => c.thingIDNumber == orderedPawnId);
                Assert(p != null && p.Spawned && dupes == 1 && WorldComponent_RecruitmentTerminal.Instance.PendingArrivalCount == 0,
                    "ReloadInFlightLandedOnce", "arrived=" + (p != null) + ",dupes=" + dupes + ",ticks=" + tick);
                WriteReport("ShuttleReloadFlightProbe.json");
            }
        }
        else if (HasArg("-tmm-recruit-shuttle-nodlc"))
        {
            if (stage == 0 && tick == 10)
            {
                stage = 1;
                Pawn chosen;
                SetupSilverAndHire(map, out terminal, out chosen);
                orderedPawnId = chosen != null ? chosen.thingIDNumber : -1;
                Assert(chosen != null && WorldComponent_RecruitmentTerminal.Instance.PendingArrivalCount == 1,
                    "NoDlcHired", "pending=" + WorldComponent_RecruitmentTerminal.Instance.PendingArrivalCount);
            }
            if (stage == 1 && (FindColonistById(orderedPawnId) != null || tick > 1200))
            {
                stage = 2;
                Pawn p = FindColonistById(orderedPawnId);
                Assert(p != null && p.Spawned && p.Faction == Faction.OfPlayer && WorldComponent_RecruitmentTerminal.Instance.PendingArrivalCount == 0,
                    "NoDlcWalkInFallback", "arrived=" + (p != null) + ",ticks=" + tick);
                WriteReport("ShuttleNoDlcProbe.json");
            }
        }
        else if (HasArg("-tmm-recruit-shuttle-blocked-fresh"))
        {
            if (stage == 0 && tick == 10)
            {
                stage = 1;
                // Cover entire map with thick mountain roof so GetBestShuttleLandingSpot fails while walk-in edges remain passable.
                foreach (IntVec3 c in map.AllCells)
                {
                    map.roofGrid.SetRoof(c, RoofDefOf.RoofRockThick);
                }
                Thing blocking;
                IntVec3 spot = DropCellFinder.GetBestShuttleLandingSpot(map, Faction.OfPlayer, out blocking);
                bool landingBlocked = !spot.IsValid || blocking != null;
                Assert(landingBlocked, "ShuttleLandingConfirmedBlocked", "spotValid=" + spot.IsValid + ",blocking=" + (blocking != null));

                Pawn chosen;
                SetupSilverAndHire(map, out terminal, out chosen);
                orderedPawnId = chosen != null ? chosen.thingIDNumber : -1;
                expectedSilverAfterHire = StoryPayment.CountInColonyStockpiles(map, ThingDefOf.Silver);
                if (terminal != null && !terminal.Destroyed) terminal.Destroy(DestroyMode.Deconstruct);

                Assert(chosen != null && WorldComponent_RecruitmentTerminal.Instance.PendingArrivalCount == 1,
                    "BlockedLandingHired", "pending=" + WorldComponent_RecruitmentTerminal.Instance.PendingArrivalCount + ",silver=" + expectedSilverAfterHire);

                GameDataSaveLoader.SaveGame("TMM-RecruitShuttleBlocked");
                lettersBeforeArrival = Find.LetterStack.LettersListForReading.Count;

                int rem = Find.TickManager.TicksGame % 30;
                if (rem != 0) Find.TickManager.DebugSetTicksGame(Find.TickManager.TicksGame + (30 - rem));
                Find.TickManager.DebugSetTicksGame(Find.TickManager.TicksGame + 330);
                WorldComponent_RecruitmentTerminal.Instance.WorldComponentTick();

                Pawn p = FindColonistById(orderedPawnId);
                int shipCount = Find.TransportShipManager.AllTransportShips.Count;
                int lettersAfter = Find.LetterStack.LettersListForReading.Count;
                Assert(p != null && p.Spawned && p.Faction == Faction.OfPlayer && shipCount == 0 && WorldComponent_RecruitmentTerminal.Instance.PendingArrivalCount == 0 && lettersAfter == lettersBeforeArrival + 1,
                    "BlockedLandingWalkInOnce", "arrived=" + (p != null) + ",ships=" + shipCount + ",letters=" + (lettersAfter - lettersBeforeArrival));

                Find.TickManager.DebugSetTicksGame(Find.TickManager.TicksGame + 30);
                WorldComponent_RecruitmentTerminal.Instance.WorldComponentTick();
                int dupes = map.mapPawns.FreeColonistsSpawned.Count(c => c.thingIDNumber == orderedPawnId);
                Assert(dupes == 1 && Find.LetterStack.LettersListForReading.Count == lettersAfter,
                    "BlockedLandingNoDuplicate", "dupes=" + dupes);

                WriteReport("ShuttleBlockedFreshProbe.json");
            }
        }
        else if (HasArg("-tmm-recruit-shuttle-blocked-reload"))
        {
            if (stage == 0 && tick == 10)
            {
                stage = 1;
                var state = WorldComponent_RecruitmentTerminal.Instance;
                int silverReload = StoryPayment.CountInColonyStockpiles(map, ThingDefOf.Silver);
                Assert(state.PendingArrivalCount == 1 && silverReload == expectedSilverAfterHire,
                    "BlockedReloadPendingAndSilverIntact", "pending=" + state.PendingArrivalCount + ",silver=" + silverReload);
                lettersBeforeArrival = Find.LetterStack.LettersListForReading.Count;

                int rem = Find.TickManager.TicksGame % 30;
                if (rem != 0) Find.TickManager.DebugSetTicksGame(Find.TickManager.TicksGame + (30 - rem));
                Find.TickManager.DebugSetTicksGame(Find.TickManager.TicksGame + 330);
                state.WorldComponentTick();

                Pawn p = FindColonistById(orderedPawnId);
                int shipCount = Find.TransportShipManager.AllTransportShips.Count;
                int lettersAfter = Find.LetterStack.LettersListForReading.Count;
                int silverAfter = StoryPayment.CountInColonyStockpiles(map, ThingDefOf.Silver);
                Assert(p != null && p.Spawned && shipCount == 0 && state.PendingArrivalCount == 0 && lettersAfter == lettersBeforeArrival + 1 && silverAfter == expectedSilverAfterHire,
                    "BlockedReloadArrivedOnFootNoDoubleCharge", "arrived=" + (p != null) + ",ships=" + shipCount + ",silver=" + silverAfter);

                WriteReport("ShuttleBlockedReloadProbe.json");
            }
        }
        else if (HasArg("-tmm-recruit-safelanding-roof"))
        {
            if (stage == 0 && tick == 10)
            {
                stage = 1;
                foreach (IntVec3 c in map.AllCells)
                {
                    map.roofGrid.SetRoof(c, RoofDefOf.RoofRockThick);
                }

                TransportShipDef shipDef = DefDatabase<TransportShipDef>.GetNamedSilentFail("Ship_Shuttle");
                IntVec3 safeSpot;
                bool foundSafe = WorldComponent_RecruitmentTerminal.TryFindSafeShuttleLandingSpot(map, shipDef, out safeSpot);
                Assert(!foundSafe && !safeSpot.IsValid, "RoofMapNoSafeShuttleSpot", "foundSafe=" + foundSafe + ",spot=" + safeSpot);

                Pawn chosen;
                SetupSilverAndHire(map, out terminal, out chosen);
                orderedPawnId = chosen != null ? chosen.thingIDNumber : -1;
                expectedSilverAfterHire = StoryPayment.CountInColonyStockpiles(map, ThingDefOf.Silver);
                if (terminal != null && !terminal.Destroyed) terminal.Destroy(DestroyMode.Deconstruct);

                Assert(chosen != null && WorldComponent_RecruitmentTerminal.Instance.PendingArrivalCount == 1,
                    "RoofHired", "pending=" + WorldComponent_RecruitmentTerminal.Instance.PendingArrivalCount + ",silver=" + expectedSilverAfterHire);

                GameDataSaveLoader.SaveGame("TMM-RecruitSafeRoof");
                lettersBeforeArrival = Find.LetterStack.LettersListForReading.Count;

                int rem = Find.TickManager.TicksGame % 30;
                if (rem != 0) Find.TickManager.DebugSetTicksGame(Find.TickManager.TicksGame + (30 - rem));
                Find.TickManager.DebugSetTicksGame(Find.TickManager.TicksGame + 330);
                WorldComponent_RecruitmentTerminal.Instance.WorldComponentTick();

                Pawn p = FindColonistById(orderedPawnId);
                int shipCount = Find.TransportShipManager.AllTransportShips.Count;
                int lettersAfter = Find.LetterStack.LettersListForReading.Count;
                Assert(p != null && p.Spawned && p.Faction == Faction.OfPlayer && shipCount == 0 && WorldComponent_RecruitmentTerminal.Instance.PendingArrivalCount == 0 && lettersAfter == lettersBeforeArrival + 1,
                    "RoofWalkInArrived", "arrived=" + (p != null) + ",ships=" + shipCount + ",letters=" + (lettersAfter - lettersBeforeArrival));

                Find.TickManager.DebugSetTicksGame(Find.TickManager.TicksGame + 30);
                WorldComponent_RecruitmentTerminal.Instance.WorldComponentTick();
                int dupes = map.mapPawns.FreeColonistsSpawned.Count(c => c.thingIDNumber == orderedPawnId);
                Assert(dupes == 1 && Find.LetterStack.LettersListForReading.Count == lettersAfter,
                    "RoofNoDuplicate", "dupes=" + dupes);

                WriteReport("SafeLandingRoofProbe.json");
            }
        }
        else if (HasArg("-tmm-recruit-safelanding-roof-reload"))
        {
            if (stage == 0 && tick == 10)
            {
                stage = 1;
                var state = WorldComponent_RecruitmentTerminal.Instance;
                int silverReload = StoryPayment.CountInColonyStockpiles(map, ThingDefOf.Silver);
                Assert(state.PendingArrivalCount == 1 && silverReload == expectedSilverAfterHire,
                    "RoofReloadPendingAndSilverIntact", "pending=" + state.PendingArrivalCount + ",silver=" + silverReload);
                lettersBeforeArrival = Find.LetterStack.LettersListForReading.Count;

                int rem = Find.TickManager.TicksGame % 30;
                if (rem != 0) Find.TickManager.DebugSetTicksGame(Find.TickManager.TicksGame + (30 - rem));
                Find.TickManager.DebugSetTicksGame(Find.TickManager.TicksGame + 330);
                state.WorldComponentTick();

                Pawn p = FindColonistById(orderedPawnId);
                int shipCount = Find.TransportShipManager.AllTransportShips.Count;
                int lettersAfter = Find.LetterStack.LettersListForReading.Count;
                int silverAfter = StoryPayment.CountInColonyStockpiles(map, ThingDefOf.Silver);
                Assert(p != null && p.Spawned && p.Faction == Faction.OfPlayer && shipCount == 0 && state.PendingArrivalCount == 0 && lettersAfter == lettersBeforeArrival + 1 && silverAfter == expectedSilverAfterHire,
                    "RoofReloadWalkInNoDoubleCharge", "arrived=" + (p != null) + ",ships=" + shipCount + ",letters=" + (lettersAfter - lettersBeforeArrival) + ",silver=" + silverAfter);

                Find.TickManager.DebugSetTicksGame(Find.TickManager.TicksGame + 30);
                state.WorldComponentTick();
                int dupes = map.mapPawns.FreeColonistsSpawned.Count(c => c.thingIDNumber == orderedPawnId);
                Assert(dupes == 1 && Find.LetterStack.LettersListForReading.Count == lettersAfter && StoryPayment.CountInColonyStockpiles(map, ThingDefOf.Silver) == expectedSilverAfterHire,
                    "RoofReloadNoDuplicate", "dupes=" + dupes);

                WriteReport("SafeLandingRoofReloadProbe.json");
            }
        }
        else if (HasArg("-tmm-recruit-safelanding-open"))
        {
            if (stage == 0 && tick == 10)
            {
                stage = 1;
                TransportShipDef shipDef = DefDatabase<TransportShipDef>.GetNamedSilentFail("Ship_Shuttle");
                IntVec3 safeSpot;
                bool foundSafe = WorldComponent_RecruitmentTerminal.TryFindSafeShuttleLandingSpot(map, shipDef, out safeSpot);
                Assert(foundSafe && safeSpot.IsValid && WorldComponent_RecruitmentTerminal.IsShuttleFootprintSafe(safeSpot, map, shipDef),
                    "OpenPadSafeSpotFound", "found=" + foundSafe + ",spot=" + safeSpot);

                Pawn chosen;
                SetupSilverAndHire(map, out terminal, out chosen);
                orderedPawnId = chosen != null ? chosen.thingIDNumber : -1;
                lettersBeforeArrival = Find.LetterStack.LettersListForReading.Count;

                int rem = Find.TickManager.TicksGame % 30;
                if (rem != 0) Find.TickManager.DebugSetTicksGame(Find.TickManager.TicksGame + (30 - rem));
                Find.TickManager.DebugSetTicksGame(Find.TickManager.TicksGame + 330);
                WorldComponent_RecruitmentTerminal.Instance.WorldComponentTick();

                bool inShip = !Find.WorldPawns.Contains(chosen)
                    && Find.TransportShipManager.AllTransportShips.Any(s => s.TransporterComp != null && s.TransporterComp.innerContainer.Contains(chosen));
                int lettersAfter = Find.LetterStack.LettersListForReading.Count;
                Assert(inShip && WorldComponent_RecruitmentTerminal.Instance.PendingArrivalCount == 0 && lettersAfter == lettersBeforeArrival + 1,
                    "OpenPadShuttleLaunched", "inShip=" + inShip + ",letters=" + (lettersAfter - lettersBeforeArrival));
            }
            if (stage == 1 && (FindColonistById(orderedPawnId) != null || tick > 1500))
            {
                stage = 2;
                Pawn p = FindColonistById(orderedPawnId);
                int dupes = map.mapPawns.FreeColonistsSpawned.Count(c => c.thingIDNumber == orderedPawnId);
                Assert(p != null && p.Spawned && p.Faction == Faction.OfPlayer && dupes == 1 && WorldComponent_RecruitmentTerminal.Instance.PendingArrivalCount == 0,
                    "OpenPadDisembarkedOnMap", "arrived=" + (p != null) + ",dupes=" + dupes + ",ticks=" + tick);
                WriteReport("SafeLandingOpenProbe.json");
            }
        }
        else if (HasArg("-tmm-recruit-safelanding-partial"))
        {
            if (stage == 0 && tick == 10)
            {
                stage = 1;
                foreach (IntVec3 c in map.AllCells)
                {
                    map.roofGrid.SetRoof(c, RoofDefOf.RoofRockThick);
                }

                IntVec3 padCenter = CellFinder.StandableCellNear(map.Center, map, 15);
                CellRect padRect = GenAdj.OccupiedRect(padCenter, ThingDefOf.Shuttle.defaultPlacingRot, ThingDefOf.Shuttle.Size);
                foreach (IntVec3 c in padRect)
                {
                    if (!c.InBounds(map)) continue;
                    map.roofGrid.SetRoof(c, null);
                    map.terrainGrid.SetTerrain(c, TerrainDefOf.Concrete);
                    var things = c.GetThingList(map).ToList();
                    for (int i = 0; i < things.Count; i++)
                    {
                        if (!(things[i] is Pawn) && things[i].def.destroyable)
                        {
                            things[i].Destroy(DestroyMode.Vanish);
                        }
                    }
                }

                // Place a partial obstacle inside the shuttle footprint while leaving padCenter empty.
                IntVec3 obstacleCell = padCenter + new IntVec3(1, 0, 0);
                Thing wall = ThingMaker.MakeThing(ThingDefOf.Wall, ThingDefOf.BlocksGranite);
                GenSpawn.Spawn(wall, obstacleCell, map, Rot4.North);

                TransportShipDef shipDef = DefDatabase<TransportShipDef>.GetNamedSilentFail("Ship_Shuttle");
                bool centerSafe = WorldComponent_RecruitmentTerminal.IsShuttleFootprintSafe(padCenter, map, shipDef);
                IntVec3 safeSpot;
                bool foundSafe = WorldComponent_RecruitmentTerminal.TryFindSafeShuttleLandingSpot(map, shipDef, out safeSpot);
                Assert(!centerSafe && !foundSafe && !safeSpot.IsValid,
                    "PartialObstacleRejected", "centerSafe=" + centerSafe + ",foundSafe=" + foundSafe + ",spot=" + safeSpot);

                Pawn chosen;
                SetupSilverAndHire(map, out terminal, out chosen);
                orderedPawnId = chosen != null ? chosen.thingIDNumber : -1;
                lettersBeforeArrival = Find.LetterStack.LettersListForReading.Count;

                int rem = Find.TickManager.TicksGame % 30;
                if (rem != 0) Find.TickManager.DebugSetTicksGame(Find.TickManager.TicksGame + (30 - rem));
                Find.TickManager.DebugSetTicksGame(Find.TickManager.TicksGame + 330);
                WorldComponent_RecruitmentTerminal.Instance.WorldComponentTick();

                Pawn p = FindColonistById(orderedPawnId);
                int shipCount = Find.TransportShipManager.AllTransportShips.Count;
                int lettersAfter = Find.LetterStack.LettersListForReading.Count;
                Assert(p != null && p.Spawned && p.Faction == Faction.OfPlayer && shipCount == 0 && WorldComponent_RecruitmentTerminal.Instance.PendingArrivalCount == 0 && lettersAfter == lettersBeforeArrival + 1,
                    "PartialObstacleWalkInFallback", "arrived=" + (p != null) + ",ships=" + shipCount + ",letters=" + (lettersAfter - lettersBeforeArrival));

                WriteReport("SafeLandingPartialProbe.json");
            }
        }
    }

    private void WriteReport(string fileName)
    {
        bool passed = errors.Count == 0;
        var sb = new StringBuilder();
        sb.Append("{");
        sb.Append("\"passed\":").Append(passed ? "true" : "false").Append(",");
        sb.Append("\"checks\":[").Append(string.Join(",", checks.Select(c => "\"" + c.Replace("\"", "\\\"") + "\"").ToArray())).Append("],");
        sb.Append("\"errors\":[").Append(string.Join(",", errors.Select(e => "\"" + e.Replace("\"", "\\\"") + "\"").ToArray())).Append("]");
        sb.Append("}");
        File.WriteAllText(Path.Combine(GenFilePaths.SaveDataFolderPath, fileName), sb.ToString(), Encoding.UTF8);
    }
}
