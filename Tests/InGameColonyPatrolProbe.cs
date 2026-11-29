using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using RimWorld;
using TurboMegaMod;
using Verse;
using Verse.AI;

[StaticConstructorOnStartup]
public static class ColonyPatrolProbeLaunch
{
    static ColonyPatrolProbeLaunch()
    {
        if (Environment.GetCommandLineArgs().Contains("-tmm-patrol-reload"))
            LongEventHandler.ExecuteWhenFinished(() => GameDataSaveLoader.LoadGame("TMM-ColonyPatrol"));
    }
}

public sealed class ColonyPatrolProbe : MapComponent
{
    private static readonly IntVec3 First = new IntVec3(41, 0, 42);
    private static readonly IntVec3 Second = new IntVec3(48, 0, 42);
    private static readonly IntVec3 Third = new IntVec3(48, 0, 49);

    private Pawn worker;
    private int stage;
    private int startTick;
    private bool complete;
    private Job completedLap;
    private Fire emergency;
    private int interruptedAt;
    private readonly List<string> checks = new List<string>();

    public ColonyPatrolProbe(Map map) : base(map) { }

    public override void ExposeData()
    {
        base.ExposeData();
        Scribe_References.Look(ref worker, "tmmPatrolProbeWorker");
    }

    private ColonyPatrolRoute Route { get { return map.GetComponent<ColonyPatrolRoute>(); } }
    private bool Patrolling { get { return worker.CurJobDef == PatrolDefOf.TMM_PatrolRoute; } }

    private void Check(bool pass, string name)
    {
        if (!pass)
            throw new InvalidOperationException(name);
        checks.Add(name);
    }

    private void Schedule(TimeAssignmentDef assignment)
    {
        for (int hour = 0; hour < 24; hour++)
            worker.timetable.SetAssignment(hour, assignment);
    }

    private void Setup()
    {
        var security = DefDatabase<DesignationCategoryDef>.GetNamed("Security");
        var designator = security.AllResolvedDesignators.OfType<Designator_ColonyPatrol>().Single();
        Check(designator.Label == "Маршрут патруля", "Security shows the translated patrol command");
        Check(Route.Count == 0, "a new map starts without a route");
        map.fogGrid.ClearAllFog();
        foreach (var cell in new CellRect(38, 38, 16, 16))
        {
            foreach (var thing in cell.GetThingList(map).ToArray())
            {
                if (!(thing is Building) && !(thing is Plant))
                    continue;
                if (thing.def.destroyable)
                    thing.Destroy();
                else
                    thing.DeSpawn();
            }
            map.terrainGrid.SetTerrain(cell, TerrainDefOf.Soil);
            map.roofGrid.SetRoof(cell, null);
        }
        map.regionAndRoomUpdater.RebuildAllRegionsAndRooms();

        foreach (var cell in new[] { First, Third, Third, Second, Third })
        {
            Check(designator.CanDesignateCell(cell).Accepted, "designator accepts a walkable cell or removes its waypoint");
            designator.DesignateSingleCell(cell);
        }
        Check(Route.Count == 3 && Route[0] == First && Route[1] == Second && Route[2] == Third,
            "designator stores insertion order after toggling a waypoint");
        Check(!designator.CanDesignateCell(IntVec3.Invalid).Accepted, "invalid cells are rejected");

        for (int i = 0; i < 32 && worker == null; i++)
        {
            var candidate = PawnGenerator.GeneratePawn(new PawnGenerationRequest(PawnKindDefOf.Colonist,
                Faction.OfPlayer, forceGenerateNewPawn: true, canGeneratePawnRelations: false,
                fixedBiologicalAge: 30, allowDowned: false, allowAddictions: false));
            if (!candidate.WorkTypeIsDisabled(PatrolDefOf.TMM_Patrol) &&
                !candidate.WorkTypeIsDisabled(WorkTypeDefOf.Firefighter) &&
                candidate.needs.rest != null && candidate.health.capacities.CapableOf(PawnCapacityDefOf.Moving))
                worker = candidate;
            else
                candidate.Destroy();
        }
        Check(worker != null, "created a colonist who can patrol");
        GenSpawn.Spawn(worker, First + new IntVec3(-2, 0, 0), map);
        foreach (Pawn colonist in map.mapPawns.FreeColonistsSpawned)
            if (colonist != worker)
                colonist.jobs.StartJob(JobMaker.MakeJob(JobDefOf.Wait, 6000), JobCondition.InterruptForced);
        Find.PlaySettings.useWorkPriorities = true;
        foreach (var type in DefDatabase<WorkTypeDef>.AllDefsListForReading)
            worker.workSettings.SetPriority(type, 0);
        Schedule(TimeAssignmentDefOf.Work);
        var giver = new WorkGiver_ColonyPatrol();
        Check(giver.NonScanJob(worker) == null, "patrol requires a nonzero work priority");

        worker.workSettings.SetPriority(PatrolDefOf.TMM_Patrol, 1);
        Area_Allowed area;
        Check(map.areaManager.TryMakeNewAllowed(out area), "test area created");
        area[worker.Position] = true;
        area[First] = true;
        worker.playerSettings.AreaRestrictionInPawnCurrentMap = area;
        Check(giver.NonScanJob(worker) == null, "one reachable authorized waypoint does not start a patrol");
        area[Second] = true;
        var allowedJob = giver.NonScanJob(worker);
        Check(allowedJob != null && allowedJob.targetQueueA.All(t => t.Cell != Third),
            "the work giver leaves out points outside the allowed area");
        worker.playerSettings.AreaRestrictionInPawnCurrentMap = null;
        Schedule(TimeAssignmentDefOf.Sleep);
        Check(giver.NonScanJob(worker) == null, "sleep schedule blocks new patrols");
        Schedule(TimeAssignmentDefOf.Work);
        worker.needs.food.CurLevelPercentage = 1;
        if (worker.needs.rest != null)
            worker.needs.rest.CurLevelPercentage = 1;
        Find.TickManager.CurTimeSpeed = TimeSpeed.Fast;
        stage = 1;
    }

    private void Fresh()
    {
        if (stage == 0)
            Setup();
        else if (stage == 1 && Patrolling && worker.CurJob.targetA.Cell == First && worker.Position == First)
        {
            Check(worker.CurJob.targetQueueA.Select(t => t.Cell).SequenceEqual(new[] { Second, Third, First }),
                "the native Work AI reached the first point with the expected remaining queue");
            stage = 2;
        }
        else if (stage == 2 && Patrolling && worker.CurJob.targetA.Cell == Second)
        {
            Check(worker.Position != Second, "saved while moving to the second point");
            GameDataSaveLoader.SaveGame("TMM-ColonyPatrol");
            Check(File.Exists(GenFilePaths.FilePathForSavedGame("TMM-ColonyPatrol")), "patrol save written");
            Finish(false, null);
        }
    }

    private void Reload()
    {
        if (stage == 0)
        {
            Check(Route.Count == 3 && Route[0] == First && Route[1] == Second && Route[2] == Third,
                "waypoints and their order survive restart");
            Check(worker != null, "the assigned colonist survives restart");
            int priority = worker.workSettings.GetPriority(PatrolDefOf.TMM_Patrol);
            Check(priority == 1, "the Work priority survives restart (actual: " + priority + ")");
            Check(Patrolling && worker.CurJob.targetA.Cell == Second &&
                worker.CurJob.targetQueueA.Select(t => t.Cell).SequenceEqual(new[] { Third, First }),
                "saved job still targets the second point and retains the remaining queue");
            Find.TickManager.CurTimeSpeed = TimeSpeed.Fast;
            stage = 1;
        }
        else if (stage == 1 && Patrolling && worker.CurJob.targetA.Cell == Second && worker.Position == Second)
        {
            checks.Add("reached the second point after restart");
            stage = 2;
        }
        else if (stage == 2 && Patrolling && worker.CurJob.targetA.Cell == Third && worker.Position == Third)
        {
            checks.Add("reached the third point in order");
            stage = 3;
        }
        else if (stage == 3 && Patrolling && worker.CurJob.targetA.Cell == First && worker.Position == First)
        {
            checks.Add("completed a lap by returning to the first point");
            completedLap = worker.CurJob;
            Route.Toggle(Second);
            stage = 4;
        }
        else if (stage == 4 && Patrolling && worker.CurJob != completedLap)
        {
            Check(Route.Count == 2 && Route[0] == First && Route[1] == Third, "editing removed the waypoint");
            Check(worker.CurJob.targetA.Cell != Second && worker.CurJob.targetQueueA.All(t => t.Cell != Second),
                "the edited route replaces the running job and leaves out the removed point");
            var fireCell = new IntVec3(43, 0, 47);
            map.areaManager.Home[fireCell] = true;
            emergency = (Fire)ThingMaker.MakeThing(ThingDefOf.Fire);
            emergency.fireSize = 0.4f;
            GenSpawn.Spawn(emergency, fireCell, map);
            worker.workSettings.SetPriority(WorkTypeDefOf.Firefighter, 1);
            interruptedAt = Find.TickManager.TicksGame;
            stage = 5;
        }
        else if (stage == 5 && worker.CurJobDef == JobDefOf.BeatFire)
        {
            Check(Find.TickManager.TicksGame - interruptedAt <= 110, "firefighting preempts an active patrol");
            if (emergency.Spawned)
                emergency.Destroy();
            worker.workSettings.SetPriority(WorkTypeDefOf.Firefighter, 0);
            stage = 6;
        }
        else if (stage == 6 && Patrolling)
        {
            Schedule(TimeAssignmentDefOf.Anything);
            worker.needs.rest.CurLevel = 0.2f;
            interruptedAt = Find.TickManager.TicksGame;
            stage = 7;
        }
        else if (stage == 7 && worker.CurJobDef == JobDefOf.LayDown)
        {
            Check(Find.TickManager.TicksGame - interruptedAt <= 110, "a tired colonist interrupts patrol to rest in Anything");
            Finish(true, null);
        }
        else if ((stage == 5 || stage == 7) && Find.TickManager.TicksGame - interruptedAt > 110)
        {
            throw new InvalidOperationException("Patrol did not yield at stage " + stage + ", job=" + worker.CurJobDef);
        }
    }

    public override void MapComponentUpdate()
    {
        if (complete || Find.CurrentMap != map)
            return;
        var args = Environment.GetCommandLineArgs();
        bool reload = args.Contains("-tmm-patrol-reload");
        if (!reload && !args.Contains("-tmm-patrol-fresh"))
            return;
        try
        {
            if (stage == 0)
                startTick = Find.TickManager.TicksGame;
            if (Find.TickManager.TicksGame - startTick > 3500)
                throw new InvalidOperationException("Timed out at stage " + stage + ", job=" + worker.CurJobDef);
            if (reload)
                Reload();
            else
                Fresh();
        }
        catch (Exception error)
        {
            Finish(reload, error);
        }
    }

    private void Finish(bool reload, Exception error)
    {
        complete = true;
        var lines = new List<string> { error == null ? "PASS" : "FAIL" };
        lines.AddRange(checks);
        if (error != null)
            lines.Add(error.ToString());
        File.WriteAllLines(Path.Combine(GenFilePaths.SaveDataFolderPath,
            reload ? "PatrolReload.txt" : "PatrolFresh.txt"), lines.ToArray());
    }
}
