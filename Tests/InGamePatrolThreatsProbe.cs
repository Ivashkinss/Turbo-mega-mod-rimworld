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
public static class PatrolThreatsProbeLaunch
{
    static PatrolThreatsProbeLaunch()
    {
        var args = Environment.GetCommandLineArgs();
        if (args.Contains("-tmm-patrol-threats-reload"))
        {
            LongEventHandler.ExecuteWhenFinished(() => GameDataSaveLoader.LoadGame("TMM-PatrolThreats"));
        }
    }
}

public sealed class PatrolThreatsProbe : MapComponent
{
    private static readonly IntVec3 A1 = new IntVec3(42, 0, 46);
    private static readonly IntVec3 A2 = new IntVec3(48, 0, 46);
    private static readonly IntVec3 A3 = new IntVec3(48, 0, 52);

    private Pawn pEngage;
    private Pawn pRetreat;
    private Pawn enemy1;
    private Pawn enemy2;
    private int routeId;
    private float enemy1HpBefore;
    private int stage;
    private int tick;
    private int stageTick;
    private bool done;
    private readonly List<string> checks = new List<string>();
    private readonly List<string> errors = new List<string>();

    public PatrolThreatsProbe(Map map) : base(map) { }

    public override void ExposeData()
    {
        base.ExposeData();
        Scribe_References.Look(ref pEngage, "pt_pEngage");
        Scribe_References.Look(ref pRetreat, "pt_pRetreat");
        Scribe_Values.Look(ref routeId, "pt_routeId");
    }

    private static bool HasArg(string f) { return Environment.GetCommandLineArgs().Contains(f); }

    private void Assert(bool cond, string name, string detail)
    {
        checks.Add(name + "=" + cond + " (" + detail + ")");
        if (!cond) errors.Add(name + ": " + detail);
    }

    private void ClearRect(CellRect rect)
    {
        foreach (var cell in rect)
        {
            if (!cell.InBounds(map)) continue;
            foreach (var thing in cell.GetThingList(map).ToArray())
            {
                Pawn p = thing as Pawn;
                if (p != null)
                {
                    if (p.Faction != Faction.OfPlayer)
                    {
                        if (p.Spawned) p.DeSpawn();
                        if (!p.Destroyed) p.Destroy(DestroyMode.Vanish);
                    }
                    continue;
                }
                if (thing.def.destroyable) thing.Destroy();
                else thing.DeSpawn();
            }
            map.terrainGrid.SetTerrain(cell, TerrainDefOf.Soil);
            map.roofGrid.SetRoof(cell, null);
        }
        map.regionAndRoomUpdater.RebuildAllRegionsAndRooms();
    }

    private static Pawn SpawnPatroller(Map map, IntVec3 near, string firstName, bool equipRifle)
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
                if (c.skills != null) c.skills.GetSkill(SkillDefOf.Shooting).Level = 15;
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
                        c.timetable.SetAssignment(h, TimeAssignmentDefOf.Work);
                }
                if (c.playerSettings != null)
                    c.playerSettings.hostilityResponse = HostilityResponseMode.Attack;
                if (equipRifle)
                {
                    ThingDef rifleDef = DefDatabase<ThingDef>.GetNamedSilentFail("Gun_AssaultRifle") ??
                        DefDatabase<ThingDef>.GetNamed("Gun_BoltActionRifle");
                    c.equipment.AddEquipment((ThingWithComps)ThingMaker.MakeThing(rifleDef));
                }
                return c;
            }
            c.Destroy();
        }
        return null;
    }

    private static Pawn SpawnHostile(Map map, IntVec3 near)
    {
        PawnKindDef enemyKind = DefDatabase<PawnKindDef>.AllDefsListForReading.FirstOrDefault(
            k => k.RaceProps != null && k.RaceProps.Humanlike && k.combatPower > 0f && k.defaultFactionDef != FactionDefOf.PlayerColony)
            ?? PawnKindDefOf.Colonist;
        Faction enemyFac = Find.FactionManager.FirstFactionOfDef(FactionDefOf.Pirate) ?? Faction.OfAncientsHostile;
        if (!enemyFac.HostileTo(Faction.OfPlayer))
            enemyFac.SetRelationDirect(Faction.OfPlayer, FactionRelationKind.Hostile, false);
        Pawn enemy = PawnGenerator.GeneratePawn(new PawnGenerationRequest(enemyKind,
            enemyFac, forceGenerateNewPawn: true, canGeneratePawnRelations: false, fixedBiologicalAge: 30));
        GenSpawn.Spawn(enemy, near, map);
        enemy.jobs.StartJob(JobMaker.MakeJob(JobDefOf.Wait, 60000), JobCondition.InterruptForced);
        return enemy;
    }

    private static void CleanUpEnemy(Pawn enemy)
    {
        if (enemy == null) return;
        if (enemy.stances != null) enemy.stances.CancelBusyStanceHard();
        if (enemy.Spawned) enemy.DeSpawn();
        if (!enemy.Destroyed) enemy.Destroy(DestroyMode.Vanish);
        if (!enemy.Discarded) enemy.Discard(true);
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

        if (HasArg("-tmm-patrol-threats-fresh"))
        {
            if (stage == 0 && tick == 10)
            {
                var keys = new[]
                {
                    "TMM.Patrol.ThreatSpotted",
                    "TMM.Patrol.ThreatTooltipLine",
                    "TMM.Patrol.ThreatEngage",
                    "TMM.Patrol.ThreatRetreat",
                    "TMM.Patrol.ThreatNative",
                    "TMM.Patrol.ThreatOptionEngage",
                    "TMM.Patrol.ThreatOptionRetreat",
                    "TMM.Patrol.ThreatOptionNative"
                };
                bool ruOk = keys.All(k =>
                {
                    string v = k.Translate("Иван", "Рейдер").ToString();
                    return !string.IsNullOrEmpty(v) && !v.Contains("TMM.Patrol.");
                });
                Assert(ruOk, "RussianThreatKeysLoaded", "count=" + keys.Length);

                map.fogGrid.ClearAllFog();
                ClearRect(new CellRect(36, 38, 30, 24));
                map.weatherManager.TransitionTo(WeatherDefOf.Clear);
                Find.PlaySettings.useWorkPriorities = true;

                var comp = map.GetComponent<ColonyPatrolRoute>();
                PatrolRouteData route = comp.CreateRoute("Боевой дозор");
                routeId = route.id;
                comp.Toggle(route, A1);
                comp.Toggle(route, A2);
                comp.Toggle(route, A3);
                Assert(route.waypoints.Count == 3, "RouteHasThreeWaypoints", "count=" + route.waypoints.Count);

                pEngage = SpawnPatroller(map, A1, "Боец", true);
                pRetreat = SpawnPatroller(map, new IntVec3(38, 0, 42), "Дозорный", false);
                foreach (Pawn col in map.mapPawns.FreeColonistsSpawned)
                {
                    if (col != pEngage && col != pRetreat)
                        col.jobs.StartJob(JobMaker.MakeJob(JobDefOf.Wait, 60000), JobCondition.InterruptForced);
                }
                pRetreat.jobs.StartJob(JobMaker.MakeJob(JobDefOf.Wait, 60000), JobCondition.InterruptForced);

                comp.AssignPawn(pEngage, routeId);
                comp.SetPawnThreatMode(pEngage, PatrolThreatMode.Engage);
                KeepNeedsFull(pEngage);
                KeepNeedsFull(pRetreat);
                pEngage.jobs.EndCurrentJob(JobCondition.InterruptForced);

                Find.TickManager.CurTimeSpeed = TimeSpeed.Fast;
                stage = 1;
                stageTick = 0;
            }
            else if (stage == 1)
            {
                KeepNeedsFull(pEngage);
                KeepNeedsFull(pRetreat);
                if (pEngage.CurJobDef == PatrolDefOf.TMM_PatrolRoute)
                {
                    enemy1 = SpawnHostile(map, A1 + new IntVec3(8, 0, 0));
                    enemy1HpBefore = enemy1.health.summaryHealth.SummaryHealthPercent;
                    stage = 2;
                    stageTick = 0;
                }
            }
            else if (stage == 2)
            {
                KeepNeedsFull(pEngage);
                KeepNeedsFull(pRetreat);
                bool engaged = pEngage.CurJobDef == JobDefOf.AttackStatic || pEngage.CurJobDef == JobDefOf.AttackMelee;
                bool damaged = enemy1 != null && (enemy1.Dead || enemy1.health.summaryHealth.SummaryHealthPercent < enemy1HpBefore);
                if (engaged || damaged)
                {
                    Assert(true, "EngageModeInterruptsPatrolOnThreat",
                        "job=" + (pEngage.CurJobDef != null ? pEngage.CurJobDef.defName : "null") + ",damaged=" + damaged);
                    stage = 3;
                    stageTick = 0;
                }
            }
            else if (stage == 3)
            {
                KeepNeedsFull(pEngage);
                KeepNeedsFull(pRetreat);
                bool damaged = enemy1 != null && (enemy1.Dead || enemy1.health.summaryHealth.SummaryHealthPercent < enemy1HpBefore);
                if (damaged)
                {
                    Assert(true, "EngageModeDamagesHostile", "hp=" + enemy1.health.summaryHealth.SummaryHealthPercent);
                    CleanUpEnemy(enemy1);
                    enemy1 = null;
                    stage = 4;
                    stageTick = 0;
                }
            }
            else if (stage == 4)
            {
                KeepNeedsFull(pEngage);
                KeepNeedsFull(pRetreat);
                if (pEngage.CurJobDef == PatrolDefOf.TMM_PatrolRoute)
                {
                    Assert(true, "PatrollerReturnsToRouteAfterThreatCleared", "job=" + pEngage.CurJobDef.defName);

                    // Park pEngage off patrol and test AlertAndRetreat on pRetreat.
                    var comp = map.GetComponent<ColonyPatrolRoute>();
                    comp.UnassignPawn(pEngage);
                    pEngage.jobs.StartJob(JobMaker.MakeJob(JobDefOf.Wait, 60000), JobCondition.InterruptForced);

                    pRetreat.Position = A1;
                    comp.AssignPawn(pRetreat, routeId);
                    comp.SetPawnThreatMode(pRetreat, PatrolThreatMode.AlertAndRetreat);
                    pRetreat.jobs.EndCurrentJob(JobCondition.InterruptForced);
                    stage = 5;
                    stageTick = 0;
                }
            }
            else if (stage == 5)
            {
                KeepNeedsFull(pRetreat);
                if (pRetreat.CurJobDef == PatrolDefOf.TMM_PatrolRoute)
                {
                    enemy2 = SpawnHostile(map, A1 + new IntVec3(8, 0, 0));
                    stage = 6;
                    stageTick = 0;
                }
            }
            else if (stage == 6)
            {
                KeepNeedsFull(pRetreat);
                if (pRetreat.CurJobDef == JobDefOf.Flee)
                {
                    Assert(true, "AlertAndRetreatFleesOnThreat", "job=" + pRetreat.CurJobDef.defName);

                    // Verify Ignore and Native modes do not build threat response jobs.
                    var comp = map.GetComponent<ColonyPatrolRoute>();
                    var giver = new WorkGiver_ColonyPatrol();
                    pRetreat.playerSettings.hostilityResponse = HostilityResponseMode.Ignore;
                    Job jIgnore = giver.NonScanJob(pRetreat);
                    bool ignoreSkips = jIgnore == null || jIgnore.def == PatrolDefOf.TMM_PatrolRoute;
                    pRetreat.playerSettings.hostilityResponse = HostilityResponseMode.Attack;
                    comp.SetPawnThreatMode(pRetreat, PatrolThreatMode.Native);
                    Job jNative = giver.NonScanJob(pRetreat);
                    bool nativeSkips = jNative == null || jNative.def == PatrolDefOf.TMM_PatrolRoute;
                    Assert(ignoreSkips && nativeSkips, "IgnoreAndNativeSkipCustomThreatJob",
                        "ignore=" + ignoreSkips + ",native=" + nativeSkips);

                    CleanUpEnemy(enemy2);
                    enemy2 = null;

                    // Restore both assignments & threat modes and save for reload check.
                    comp.SetPawnThreatMode(pRetreat, PatrolThreatMode.AlertAndRetreat);
                    comp.AssignPawn(pEngage, routeId);
                    comp.SetPawnThreatMode(pEngage, PatrolThreatMode.Engage);
                    pEngage.Position = A1;
                    pEngage.jobs.EndCurrentJob(JobCondition.InterruptForced);

                    GameDataSaveLoader.SaveGame("TMM-PatrolThreats");
                    Assert(File.Exists(GenFilePaths.FilePathForSavedGame("TMM-PatrolThreats")), "SavedPatrolThreatsGame", "saved=True");
                    WriteReport("PatrolThreatsFreshProbe.json");
                    done = true;
                }
            }

            if (!done && stageTick > 1500)
            {
                var comp = map.GetComponent<ColonyPatrolRoute>();
                PatrolRouteData r = comp != null ? comp.GetRouteById(routeId) : null;
                Job nscan = pEngage != null ? new WorkGiver_ColonyPatrol().NonScanJob(pEngage) : null;
                Assert(false, "FreshTimeout", "stage=" + stage +
                    ",engageJob=" + (pEngage != null && pEngage.CurJobDef != null ? pEngage.CurJobDef.defName : "null") +
                    ",retreatJob=" + (pRetreat != null && pRetreat.CurJobDef != null ? pRetreat.CurJobDef.defName : "null") +
                    ",withinShift=" + (comp != null && pEngage != null && comp.IsWithinShift(pEngage)) +
                    ",waypoints=" + (r != null ? r.waypoints.Count : -1) +
                    ",nonScan=" + (nscan != null && nscan.def != null ? nscan.def.defName : "null") +
                    ",dangerA1=" + (pEngage != null ? A1.GetDangerFor(pEngage, map).ToString() : "null") +
                    ",temp=" + map.mapTemperature.OutdoorTemp.ToString("0.0"));
                WriteReport("PatrolThreatsFreshProbe.json");
                done = true;
            }
        }
        else if (HasArg("-tmm-patrol-threats-reload"))
        {
            if (stage == 0 && tick == 10)
            {
                var comp = map.GetComponent<ColonyPatrolRoute>();
                PatrolThreatMode mEngage = comp.GetPawnThreatMode(pEngage);
                PatrolThreatMode mRetreat = comp.GetPawnThreatMode(pRetreat);
                Assert(mEngage == PatrolThreatMode.Engage && mRetreat == PatrolThreatMode.AlertAndRetreat,
                    "ReloadPreservesThreatModes",
                    "engage=" + mEngage + ",retreat=" + mRetreat);
                Find.TickManager.CurTimeSpeed = TimeSpeed.Fast;
                stage = 1;
                stageTick = 0;
            }
            else if (stage == 1)
            {
                KeepNeedsFull(pEngage);
                if (pEngage.CurJobDef == PatrolDefOf.TMM_PatrolRoute)
                {
                    Assert(true, "ReloadPatrolResumesCleanly", "job=" + pEngage.CurJobDef.defName);
                    WriteReport("PatrolThreatsReloadProbe.json");
                    done = true;
                }
                else if (stageTick > 1000)
                {
                    Assert(false, "ReloadTimeout", "job=" + (pEngage != null && pEngage.CurJobDef != null ? pEngage.CurJobDef.defName : "null"));
                    WriteReport("PatrolThreatsReloadProbe.json");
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
