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
public static class PatrolShiftsProbeLaunch
{
    static PatrolShiftsProbeLaunch()
    {
        var args = Environment.GetCommandLineArgs();
        if (args.Contains("-tmm-patrol-shifts-reload"))
        {
            LongEventHandler.ExecuteWhenFinished(() => GameDataSaveLoader.LoadGame("TMM-PatrolShifts"));
        }
    }
}

public sealed class PatrolShiftsProbe : MapComponent
{
    private static readonly IntVec3 A1 = new IntVec3(41, 0, 42);
    private static readonly IntVec3 A2 = new IntVec3(48, 0, 42);
    private static readonly IntVec3 A3 = new IntVec3(48, 0, 49);

    private Pawn pawnDay;
    private Pawn pawnNight;
    private int routeId;
    private int stage;
    private int tick;
    private int stageTick;
    private bool done;
    private readonly List<string> checks = new List<string>();
    private readonly List<string> errors = new List<string>();

    public PatrolShiftsProbe(Map map) : base(map) { }

    public override void ExposeData()
    {
        base.ExposeData();
        Scribe_References.Look(ref pawnDay, "ps_pawnDay");
        Scribe_References.Look(ref pawnNight, "ps_pawnNight");
        Scribe_Values.Look(ref routeId, "ps_routeId");
    }

    private static bool HasArg(string f) { return Environment.GetCommandLineArgs().Contains(f); }

    private void Assert(bool cond, string name, string detail)
    {
        checks.Add(name + "=" + cond + " (" + detail + ")");
        if (!cond) errors.Add(name + ": " + detail);
    }

    private static Pawn SpawnPatroller(Map map, IntVec3 near, string firstName)
    {
        for (int i = 0; i < 32; i++)
        {
            var c = PawnGenerator.GeneratePawn(new PawnGenerationRequest(PawnKindDefOf.Colonist,
                Faction.OfPlayer, forceGenerateNewPawn: true, canGeneratePawnRelations: false,
                fixedBiologicalAge: 30, allowDowned: false, allowAddictions: false));
            if (!c.WorkTagIsDisabled(WorkTags.Violent) &&
                !c.WorkTypeIsDisabled(PatrolDefOf.TMM_Patrol) &&
                c.needs != null && c.needs.rest != null &&
                c.health != null && c.health.capacities.CapableOf(PawnCapacityDefOf.Moving))
            {
                c.Name = new NameTriple(firstName, firstName, "Тестов");
                GenSpawn.Spawn(c, near, map);
                if (c.workSettings != null)
                {
                    c.workSettings.EnableAndInitialize();
                    foreach (var wt in DefDatabase<WorkTypeDef>.AllDefsListForReading)
                        c.workSettings.SetPriority(wt, 0);
                    c.workSettings.SetPriority(PatrolDefOf.TMM_Patrol, 1);
                }
                if (c.timetable != null)
                {
                    for (int h = 0; h < 24; h++)
                        c.timetable.SetAssignment(h, TimeAssignmentDefOf.Anything);
                }
                if (c.needs.food != null) c.needs.food.CurLevelPercentage = 1f;
                c.needs.rest.CurLevelPercentage = 1f;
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

    private void SetMapHour(int targetHour)
    {
        int cur = GenLocalDate.HourOfDay(map);
        int delta = (targetHour - cur + 24) % 24;
        if (delta > 0)
        {
            Find.TickManager.DebugSetTicksGame(Find.TickManager.TicksGame + delta * 2500);
        }
    }

    private static void KeepNeedsFull(Pawn p)
    {
        if (p == null || p.needs == null) return;
        if (p.needs.food != null) p.needs.food.CurLevelPercentage = 1f;
        if (p.needs.rest != null) p.needs.rest.CurLevelPercentage = 1f;
        if (p.needs.joy != null) p.needs.joy.CurLevelPercentage = 1f;
    }

    public override void MapComponentTick()
    {
        if (done) return;
        tick++;
        stageTick++;

        if (HasArg("-tmm-patrol-shifts-fresh"))
        {
            if (stage == 0 && tick == 10)
            {
                map.fogGrid.ClearAllFog();
                ClearRect(new CellRect(38, 38, 16, 16));
                Find.PlaySettings.useWorkPriorities = true;

                var comp = map.GetComponent<ColonyPatrolRoute>();
                PatrolRouteData route = comp.CreateRoute("Сменный пост");
                routeId = route.id;
                comp.Toggle(route, A1);
                comp.Toggle(route, A2);
                comp.Toggle(route, A3);

                pawnDay = SpawnPatroller(map, A1 + new IntVec3(-2, 0, 0), "Дневной");
                pawnNight = SpawnPatroller(map, A1 + new IntVec3(-2, 0, 2), "Ночной");
                foreach (Pawn col in map.mapPawns.FreeColonistsSpawned)
                {
                    if (col != pawnDay && col != pawnNight)
                        col.jobs.StartJob(JobMaker.MakeJob(JobDefOf.Wait, 60000), JobCondition.InterruptForced);
                }

                comp.AssignPawn(pawnDay, routeId);
                comp.AssignPawn(pawnNight, routeId);
                comp.SetPawnShift(pawnDay, 6, 18, true);
                comp.SetPawnShift(pawnNight, 18, 6, true);

                SetMapHour(10);
                Assert(GenLocalDate.HourOfDay(map) == 10, "SetHourTo10", "hour=" + GenLocalDate.HourOfDay(map));

                var giver = new WorkGiver_ColonyPatrol();
                Assert(comp.IsWithinShift(pawnDay) && !comp.IsWithinShift(pawnNight) && giver.NonScanJob(pawnNight) == null,
                    "DayShiftActiveNightOffAt10",
                    "day=" + comp.IsWithinShift(pawnDay) + ",night=" + comp.IsWithinShift(pawnNight));

                Find.TickManager.CurTimeSpeed = TimeSpeed.Fast;
                stage = 1;
                stageTick = 0;
            }
            else if (stage == 1)
            {
                KeepNeedsFull(pawnDay);
                KeepNeedsFull(pawnNight);
                if (pawnDay.CurJobDef == PatrolDefOf.TMM_PatrolRoute && pawnNight.CurJobDef != PatrolDefOf.TMM_PatrolRoute)
                {
                    Assert(true, "DayPawnPatrolsAt10NightIdle",
                        "dayJob=" + pawnDay.CurJobDef.defName + ",nightJob=" + (pawnNight.CurJobDef != null ? pawnNight.CurJobDef.defName : "null"));

                    SetMapHour(20);
                    Assert(GenLocalDate.HourOfDay(map) == 20, "SetHourTo20", "hour=" + GenLocalDate.HourOfDay(map));
                    stage = 2;
                    stageTick = 0;
                }
            }
            else if (stage == 2)
            {
                KeepNeedsFull(pawnDay);
                KeepNeedsFull(pawnNight);
                if (pawnDay.CurJobDef != PatrolDefOf.TMM_PatrolRoute && pawnNight.CurJobDef == PatrolDefOf.TMM_PatrolRoute)
                {
                    Assert(true, "ShiftHandoffAt20",
                        "dayJob=" + (pawnDay.CurJobDef != null ? pawnDay.CurJobDef.defName : "null") + ",nightJob=" + pawnNight.CurJobDef.defName);

                    var comp = map.GetComponent<ColonyPatrolRoute>();
                    comp.SetPawnAllowDuringAnything(pawnNight, false);
                    stage = 3;
                    stageTick = 0;
                }
            }
            else if (stage == 3)
            {
                KeepNeedsFull(pawnDay);
                KeepNeedsFull(pawnNight);
                if (pawnNight.CurJobDef != PatrolDefOf.TMM_PatrolRoute)
                {
                    Assert(true, "WorkOnlyBlocksDuringAnything",
                        "nightJob=" + (pawnNight.CurJobDef != null ? pawnNight.CurJobDef.defName : "null"));

                    for (int h = 18; h < 24; h++)
                        pawnNight.timetable.SetAssignment(h, TimeAssignmentDefOf.Work);
                    pawnNight.jobs.EndCurrentJob(JobCondition.InterruptForced);
                    stage = 4;
                    stageTick = 0;
                }
            }
            else if (stage == 4)
            {
                KeepNeedsFull(pawnDay);
                KeepNeedsFull(pawnNight);
                if (pawnNight.CurJobDef == PatrolDefOf.TMM_PatrolRoute)
                {
                    Assert(true, "WorkOnlyResumesDuringWorkHour", "nightJob=" + pawnNight.CurJobDef.defName);

                    var comp = map.GetComponent<ColonyPatrolRoute>();
                    for (int h = 0; h < 24; h++)
                        pawnNight.timetable.SetAssignment(h, TimeAssignmentDefOf.Sleep);
                    int sleepHours = comp.GetAssignment(pawnNight).CountSleepHoursInShift(pawnNight);
                    Assert(sleepHours == 12, "SleepConflictHelperCounts12Hours", "sleepHours=" + sleepHours);
                    if (pawnNight.needs.rest != null) pawnNight.needs.rest.CurLevelPercentage = 0.25f;
                    stage = 5;
                    stageTick = 0;
                }
            }
            else if (stage == 5)
            {
                if (pawnNight.CurJobDef == JobDefOf.LayDown)
                {
                    Assert(true, "SleepSchedulePreemptsPatrol", "nightJob=" + pawnNight.CurJobDef.defName);

                    for (int h = 0; h < 24; h++)
                        pawnNight.timetable.SetAssignment(h, TimeAssignmentDefOf.Work);
                    KeepNeedsFull(pawnNight);
                    stage = 6;
                    stageTick = 0;
                }
            }
            else if (stage == 6)
            {
                KeepNeedsFull(pawnDay);
                KeepNeedsFull(pawnNight);
                if (pawnNight.CurJobDef == PatrolDefOf.TMM_PatrolRoute)
                {
                    var keys = new[]
                    {
                        "TMM.Patrol.ShiftBadgeAllDay",
                        "TMM.Patrol.ShiftBadgeWorkOnly",
                        "TMM.Patrol.ShiftBadgeWorkMark",
                        "TMM.Patrol.ShiftPresetAllDay",
                        "TMM.Patrol.ShiftPresetDay",
                        "TMM.Patrol.ShiftPresetNight",
                        "TMM.Patrol.ShiftPresetMorning",
                        "TMM.Patrol.ShiftPresetEvening",
                        "TMM.Patrol.ShiftSetWorkOnly",
                        "TMM.Patrol.ShiftSetAllowAnything",
                        "TMM.Patrol.ShiftModeAnything",
                        "TMM.Patrol.ShiftModeWorkOnly"
                    };
                    bool allLocalized = true;
                    foreach (string k in keys)
                    {
                        string val = k.Translate().ToString();
                        if (string.IsNullOrEmpty(val) || val.Contains("TMM.Patrol."))
                        {
                            allLocalized = false;
                            errors.Add("MissingTranslation: " + k + " -> " + val);
                        }
                    }
                    Assert(allLocalized, "RussianShiftKeysLoaded", "count=" + keys.Length);

                    GameDataSaveLoader.SaveGame("TMM-PatrolShifts");
                    Assert(File.Exists(GenFilePaths.FilePathForSavedGame("TMM-PatrolShifts")), "SavedPatrolShiftsGame", "saved=True");
                    WriteReport("PatrolShiftsFreshProbe.json");
                    done = true;
                }
            }

            if (!done && stageTick > 1500)
            {
                Assert(false, "FreshTimeout", "stage=" + stage + ",hour=" + GenLocalDate.HourOfDay(map) +
                    ",dayJob=" + (pawnDay != null && pawnDay.CurJobDef != null ? pawnDay.CurJobDef.defName : "null") +
                    ",nightJob=" + (pawnNight != null && pawnNight.CurJobDef != null ? pawnNight.CurJobDef.defName : "null"));
                WriteReport("PatrolShiftsFreshProbe.json");
                done = true;
            }
        }
        else if (HasArg("-tmm-patrol-shifts-reload"))
        {
            if (stage == 0 && tick == 10)
            {
                var comp = map.GetComponent<ColonyPatrolRoute>();
                PatrolAssignment aDay = comp.GetAssignment(pawnDay);
                PatrolAssignment aNight = comp.GetAssignment(pawnNight);
                Assert(aDay != null && aDay.shiftStartHour == 6 && aDay.shiftEndHour == 18 && aDay.allowDuringAnything,
                    "ReloadPreservesDayShift",
                    aDay != null ? (aDay.shiftStartHour + "-" + aDay.shiftEndHour + ",any=" + aDay.allowDuringAnything) : "null");
                Assert(aNight != null && aNight.shiftStartHour == 18 && aNight.shiftEndHour == 6 && !aNight.allowDuringAnything,
                    "ReloadPreservesNightShiftAndWorkMode",
                    aNight != null ? (aNight.shiftStartHour + "-" + aNight.shiftEndHour + ",any=" + aNight.allowDuringAnything) : "null");

                int hour = GenLocalDate.HourOfDay(map);
                Assert(hour == 20, "ReloadPreservesHour20", "hour=" + hour);
                Find.TickManager.CurTimeSpeed = TimeSpeed.Fast;
                stage = 1;
                stageTick = 0;
            }
            else if (stage == 1)
            {
                KeepNeedsFull(pawnDay);
                KeepNeedsFull(pawnNight);
                if (pawnNight.CurJobDef == PatrolDefOf.TMM_PatrolRoute && pawnDay.CurJobDef != PatrolDefOf.TMM_PatrolRoute)
                {
                    Assert(true, "ReloadNightPatrolActiveDayIdle",
                        "dayJob=" + (pawnDay.CurJobDef != null ? pawnDay.CurJobDef.defName : "null") + ",nightJob=" + pawnNight.CurJobDef.defName);
                    WriteReport("PatrolShiftsReloadProbe.json");
                    done = true;
                }
                else if (stageTick > 1000)
                {
                    Assert(false, "ReloadTimeout", "hour=" + GenLocalDate.HourOfDay(map) +
                        ",dayJob=" + (pawnDay != null && pawnDay.CurJobDef != null ? pawnDay.CurJobDef.defName : "null") +
                        ",nightJob=" + (pawnNight != null && pawnNight.CurJobDef != null ? pawnNight.CurJobDef.defName : "null"));
                    WriteReport("PatrolShiftsReloadProbe.json");
                    done = true;
                }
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
