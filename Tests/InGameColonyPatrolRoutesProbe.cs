// Only installed in an isolated disposable game profile.
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using RimWorld;
using TurboMegaMod;
using Verse;
using Verse.AI;

[StaticConstructorOnStartup]
public static class ColonyPatrolRoutesProbeLaunch
{
    static ColonyPatrolRoutesProbeLaunch()
    {
        var args = Environment.GetCommandLineArgs();
        if (args.Contains("-tmm-patrol-routes-reload"))
        {
            LongEventHandler.ExecuteWhenFinished(() => GameDataSaveLoader.LoadGame("TMM-PatrolRoutes"));
        }
        else if (args.Contains("-tmm-patrol-routes-migrate"))
        {
            LongEventHandler.ExecuteWhenFinished(() => GameDataSaveLoader.LoadGame("TMM-ColonyPatrol"));
        }
        else if (args.Contains("-tmm-patrol-routes-migrate-reload"))
        {
            LongEventHandler.ExecuteWhenFinished(() => GameDataSaveLoader.LoadGame("TMM-PatrolMigrated"));
        }
    }
}

public sealed class ColonyPatrolRoutesProbe : MapComponent
{
    private static readonly IntVec3 A1 = new IntVec3(41, 0, 42);
    private static readonly IntVec3 A2 = new IntVec3(48, 0, 42);
    private static readonly IntVec3 A3 = new IntVec3(48, 0, 49);

    private static readonly IntVec3 B1 = new IntVec3(56, 0, 42);
    private static readonly IntVec3 B2 = new IntVec3(62, 0, 42);
    private static readonly IntVec3 B3 = new IntVec3(62, 0, 49);
    private static readonly IntVec3 B4 = new IntVec3(56, 0, 49);

    private Pawn pawn1;
    private Pawn pawn2;
    private int route1Id;
    private int route2Id;
    private Job pawn1JobBeforeRename;
    private Job pawn2JobBeforeEdit;
    private Fire testFire;
    private int stage;
    private int tick;
    private readonly List<string> checks = new List<string>();
    private readonly List<string> errors = new List<string>();

    public ColonyPatrolRoutesProbe(Map map) : base(map) { }

    public override void ExposeData()
    {
        base.ExposeData();
        Scribe_References.Look(ref pawn1, "pr_pawn1");
        Scribe_References.Look(ref pawn2, "pr_pawn2");
        Scribe_Values.Look(ref route1Id, "pr_route1Id");
        Scribe_Values.Look(ref route2Id, "pr_route2Id");
    }

    private static bool HasArg(string f) { return Environment.GetCommandLineArgs().Contains(f); }

    private void Assert(bool cond, string name, string detail)
    {
        checks.Add(name + "=" + cond + " (" + detail + ")");
        if (!cond) errors.Add(name + ": " + detail);
    }

    private static Pawn SpawnPatroller(Map map, IntVec3 near)
    {
        for (int i = 0; i < 32; i++)
        {
            var c = PawnGenerator.GeneratePawn(new PawnGenerationRequest(PawnKindDefOf.Colonist,
                Faction.OfPlayer, forceGenerateNewPawn: true, canGeneratePawnRelations: false,
                fixedBiologicalAge: 30, allowDowned: false, allowAddictions: false));
            if (!c.WorkTypeIsDisabled(PatrolDefOf.TMM_Patrol) &&
                !c.WorkTypeIsDisabled(WorkTypeDefOf.Firefighter) &&
                c.needs.rest != null && c.health.capacities.CapableOf(PawnCapacityDefOf.Moving))
            {
                GenSpawn.Spawn(c, near, map);
                return c;
            }
            c.Destroy();
        }
        return null;
    }

    private void ClearRect(CellRect rect)
    {
        foreach (var cell in rect)
        {
            if (!cell.InBounds(map)) continue;
            foreach (var thing in cell.GetThingList(map).ToArray())
            {
                if (thing is Pawn) continue;
                if (thing.def.destroyable) thing.Destroy();
                else thing.DeSpawn();
            }
            map.terrainGrid.SetTerrain(cell, TerrainDefOf.Soil);
            map.roofGrid.SetRoof(cell, null);
        }
        map.regionAndRoomUpdater.RebuildAllRegionsAndRooms();
    }

    public override void MapComponentTick()
    {
        tick++;

        if (HasArg("-tmm-patrol-routes-fresh"))
        {
            if (stage == 0 && tick == 10)
            {
                var comp = map.GetComponent<ColonyPatrolRoute>();
                var security = DefDatabase<DesignationCategoryDef>.GetNamed("Security");
                var mgr = security.AllResolvedDesignators.OfType<Designator_ColonyPatrolManager>().FirstOrDefault();
                var marker = security.AllResolvedDesignators.OfType<Designator_ColonyPatrol>().FirstOrDefault();
                string ruMgr = mgr != null ? mgr.Label : "";
                string ruMarker = marker != null ? marker.Label : "";
                Assert(mgr != null && marker != null && ruMgr == "Управление патрулями" && ruMarker == "Маршрут патруля" &&
                    !"TMM.Patrol.EmptyRoutes".Translate().ToString().Contains("TMM.Patrol."),
                    "RussianUiDesignatorsPresent", "mgr=" + ruMgr + ",marker=" + ruMarker);

                Assert(comp.Routes.Count == 0, "EmptyMapStartsWithZeroRoutes", "count=" + comp.Routes.Count);

                map.fogGrid.ClearAllFog();
                ClearRect(new CellRect(38, 38, 30, 16));

                PatrolRouteData r1 = comp.CreateRoute();
                PatrolRouteData r2 = comp.CreateRoute();
                route1Id = r1.id;
                route2Id = r2.id;

                comp.Toggle(r1, A1);
                comp.Toggle(r1, A2);
                comp.Toggle(r1, A3);

                comp.Toggle(r2, B1);
                comp.Toggle(r2, B2);
                comp.Toggle(r2, B3);

                pawn1 = SpawnPatroller(map, A1 + new IntVec3(-2, 0, 0));
                pawn2 = SpawnPatroller(map, B1 + new IntVec3(-2, 0, 0));
                foreach (Pawn col in map.mapPawns.FreeColonistsSpawned)
                    if (col != pawn1 && col != pawn2)
                        col.jobs.StartJob(JobMaker.MakeJob(JobDefOf.Wait, 6000), JobCondition.InterruptForced);

                Find.PlaySettings.useWorkPriorities = true;
                foreach (var p in new[] { pawn1, pawn2 })
                {
                    foreach (var wt in DefDatabase<WorkTypeDef>.AllDefsListForReading)
                        p.workSettings.SetPriority(wt, 0);
                    p.workSettings.SetPriority(PatrolDefOf.TMM_Patrol, 1);
                    for (int h = 0; h < 24; h++) p.timetable.SetAssignment(h, TimeAssignmentDefOf.Work);
                    p.needs.food.CurLevelPercentage = 1f;
                    if (p.needs.rest != null) p.needs.rest.CurLevelPercentage = 1f;
                }

                var giver = new WorkGiver_ColonyPatrol();
                Assert(giver.NonScanJob(pawn1) == null && giver.NonScanJob(pawn2) == null,
                    "UnassignedPawnDoesNotPatrol", "p1=" + (giver.NonScanJob(pawn1) == null));

                comp.AssignPawn(pawn1, route1Id);
                comp.AssignPawn(pawn2, route2Id);
                Find.TickManager.CurTimeSpeed = TimeSpeed.Fast;
                stage = 1;
            }
            else if (stage == 1 && pawn1.CurJobDef == PatrolDefOf.TMM_PatrolRoute && pawn2.CurJobDef == PatrolDefOf.TMM_PatrolRoute)
            {
                bool r1Targets = new[] { A1, A2, A3 }.Contains(pawn1.CurJob.targetA.Cell);
                bool r2Targets = new[] { B1, B2, B3 }.Contains(pawn2.CurJob.targetA.Cell);
                Assert(r1Targets && r2Targets, "TwoPawnsPatrolTwoRoutes",
                    "p1=" + pawn1.CurJob.targetA.Cell + ",p2=" + pawn2.CurJob.targetA.Cell);

                pawn1JobBeforeRename = pawn1.CurJob;
                pawn2JobBeforeEdit = pawn2.CurJob;
                var comp = map.GetComponent<ColonyPatrolRoute>();
                comp.RenameRoute(route1Id, "Северные ворота");
                comp.Toggle(comp.GetRouteById(route2Id), B4);
                stage = 2;
            }
            else if (stage == 2 && pawn2.CurJobDef == PatrolDefOf.TMM_PatrolRoute && pawn2.CurJob != pawn2JobBeforeEdit)
            {
                var comp = map.GetComponent<ColonyPatrolRoute>();
                Assert(comp.GetRouteById(route1Id).name == "Северные ворота" && comp.GetAssignedRouteId(pawn1) == route1Id,
                    "RenameKeepsAssignment", "name=" + comp.GetRouteById(route1Id).name);
                Assert(pawn1.CurJob == pawn1JobBeforeRename, "EditOtherRouteDoesNotInterruptFirst",
                    "sameJob=" + (pawn1.CurJob == pawn1JobBeforeRename));
                Assert(pawn2.CurJob.targetQueueA.Any(t => t.Cell == B4) || pawn2.CurJob.targetA.Cell == B4,
                    "EditedRouteRestartsWithNewWaypoint", "hasB4=True");

                GameDataSaveLoader.SaveGame("TMM-PatrolRoutes");
                Assert(File.Exists(GenFilePaths.FilePathForSavedGame("TMM-PatrolRoutes")), "SavedRoutesGame", "saved=True");
                WriteReport("PatrolRoutesFreshProbe.json");
                stage = 3;
            }
            else if (stage < 3 && tick > 1500)
            {
                Assert(false, "FreshTimeout", "stage=" + stage + ",p1Job=" + (pawn1 != null ? pawn1.CurJobDef : null) + ",p2Job=" + (pawn2 != null ? pawn2.CurJobDef : null));
                WriteReport("PatrolRoutesFreshProbe.json");
                stage = 3;
            }
        }
        else if (HasArg("-tmm-patrol-routes-reload"))
        {
            if (stage == 0 && tick == 10)
            {
                var comp = map.GetComponent<ColonyPatrolRoute>();
                Assert(comp.Routes.Count == 2 && comp.GetRouteById(route1Id).name == "Северные ворота" &&
                    comp.GetAssignedRouteId(pawn1) == route1Id && comp.GetAssignedRouteId(pawn2) == route2Id,
                    "ReloadPreservesRoutesAndAssignments", "routes=" + comp.Routes.Count);
                Assert(pawn1.CurJobDef == PatrolDefOf.TMM_PatrolRoute && pawn2.CurJobDef == PatrolDefOf.TMM_PatrolRoute,
                    "ReloadPreservesActivePatrols", "p1=" + pawn1.CurJobDef + ",p2=" + pawn2.CurJobDef);

                comp.DeleteRoute(route2Id);
                Assert(comp.GetAssignedRouteId(pawn2) == 0 && comp.Routes.Count == 1,
                    "DeleteRouteClearsAssignment", "p2Route=" + comp.GetAssignedRouteId(pawn2));

                Find.TickManager.CurTimeSpeed = TimeSpeed.Fast;
                stage = 1;
            }
            else if (stage == 1 && pawn2.CurJobDef != PatrolDefOf.TMM_PatrolRoute)
            {
                Assert(true, "DeletedRouteStopsPawn2Patrol", "p2Job=" + pawn2.CurJobDef);
                var fireCell = new IntVec3(43, 0, 47);
                map.weatherManager.TransitionTo(WeatherDefOf.Clear);
                map.terrainGrid.SetTerrain(fireCell, TerrainDefOf.WoodPlankFloor);
                map.areaManager.Home[fireCell] = true;
                testFire = (Fire)ThingMaker.MakeThing(ThingDefOf.Fire);
                testFire.fireSize = 0.8f;
                GenSpawn.Spawn(testFire, fireCell, map);
                pawn1.workSettings.SetPriority(WorkTypeDefOf.Firefighter, 1);
                stage = 2;
            }
            else if (stage == 2 && pawn1.CurJobDef == JobDefOf.BeatFire)
            {
                Assert(true, "FirePreemptsPatrol", "p1Job=" + pawn1.CurJobDef);
                if (testFire != null && !testFire.Destroyed) testFire.Destroy();
                pawn1.workSettings.SetPriority(WorkTypeDefOf.Firefighter, 0);
                for (int h = 0; h < 24; h++) pawn1.timetable.SetAssignment(h, TimeAssignmentDefOf.Sleep);
                if (pawn1.needs.rest != null) pawn1.needs.rest.CurLevelPercentage = 0.25f;
                stage = 3;
            }
            else if (stage == 3 && pawn1.CurJobDef == JobDefOf.LayDown)
            {
                Assert(true, "SleepScheduleTransitionsToRest", "p1Job=" + pawn1.CurJobDef);
                WriteReport("PatrolRoutesReloadProbe.json");
                stage = 4;
            }
            else if (stage < 4 && tick > 1800)
            {
                Assert(false, "ReloadTimeout", "stage=" + stage + ",p1Job=" + (pawn1 != null ? pawn1.CurJobDef : null) + ",p2Job=" + (pawn2 != null ? pawn2.CurJobDef : null));
                WriteReport("PatrolRoutesReloadProbe.json");
                stage = 4;
            }
        }
        else if (HasArg("-tmm-patrol-routes-migrate"))
        {
            if (stage == 0 && tick == 1)
            {
                var comp = map.GetComponent<ColonyPatrolRoute>();
                Assert(comp.Routes.Count == 1, "MigratedSingleLegacyRoute", "routes=" + comp.Routes.Count);
                PatrolRouteData r = comp.Routes[0];
                Assert(r.waypoints.SequenceEqual(new[] { A1, A2, A3 }),
                    "MigratedWaypointsOrderPreserved", "count=" + r.waypoints.Count);

                Pawn patroller = map.mapPawns.FreeColonistsSpawned.FirstOrDefault(p => p.CurJobDef == PatrolDefOf.TMM_PatrolRoute)
                    ?? map.mapPawns.FreeColonistsSpawned.FirstOrDefault(p => p.workSettings != null && p.workSettings.GetPriority(PatrolDefOf.TMM_Patrol) > 0 && p.CurJobDef != JobDefOf.Wait)
                    ?? map.mapPawns.FreeColonistsSpawned.FirstOrDefault(p => p.workSettings != null && p.workSettings.GetPriority(PatrolDefOf.TMM_Patrol) > 0);
                Assert(patroller != null && comp.GetAssignedRouteId(patroller) == r.id,
                    "MigratedPawnAssignedAutomatically", "assigned=" + (patroller != null ? comp.GetAssignedRouteId(patroller) : -1));
                pawn1 = patroller;
                Find.TickManager.CurTimeSpeed = TimeSpeed.Fast;
                stage = 1;
            }
            else if (stage == 1 && (pawn1.CurJobDef == PatrolDefOf.TMM_PatrolRoute || tick > 300))
            {
                Assert(pawn1 != null && pawn1.CurJobDef == PatrolDefOf.TMM_PatrolRoute,
                    "MigratedActiveJobContinuesOrRetakes", "job=" + (pawn1 != null && pawn1.CurJobDef != null ? pawn1.CurJobDef.defName : "null") + ",ticks=" + tick);

                GameDataSaveLoader.SaveGame("TMM-PatrolMigrated");
                WriteReport("PatrolRoutesMigrateProbe.json");
                stage = 2;
            }
        }
        else if (HasArg("-tmm-patrol-routes-migrate-reload"))
        {
            if (stage == 0 && tick == 10)
            {
                var comp = map.GetComponent<ColonyPatrolRoute>();
                Pawn patroller = map.mapPawns.FreeColonistsSpawned.FirstOrDefault(p => p.CurJobDef == PatrolDefOf.TMM_PatrolRoute)
                    ?? map.mapPawns.FreeColonistsSpawned.FirstOrDefault(p => p.workSettings != null && p.workSettings.GetPriority(PatrolDefOf.TMM_Patrol) > 0 && p.CurJobDef != JobDefOf.Wait)
                    ?? map.mapPawns.FreeColonistsSpawned.FirstOrDefault(p => p.workSettings != null && p.workSettings.GetPriority(PatrolDefOf.TMM_Patrol) > 0);
                Assert(comp.Routes.Count == 1 && patroller != null && comp.GetAssignedRouteId(patroller) == comp.Routes[0].id,
                    "MigrateReloadNoDuplicateRoutesOrAssignments", "routes=" + comp.Routes.Count);
                WriteReport("PatrolRoutesMigrateReloadProbe.json");
                stage = 1;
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
