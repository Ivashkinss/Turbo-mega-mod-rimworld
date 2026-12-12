using System;
using System.Collections.Generic;
using System.Linq;
using System.IO;
using System.Text;
using HarmonyLib;
using RimWorld;
using TurboMegaMod;
using Verse;
using Verse.AI;

[StaticConstructorOnStartup]
public static class GuardProbeLaunch
{
    static GuardProbeLaunch()
    {
        if (Environment.GetCommandLineArgs().Contains("-tmm-watchtowerguard-reload"))
            LongEventHandler.ExecuteWhenFinished(() => GameDataSaveLoader.LoadGame("TMM-WatchtowerGuard"));
        if (!Environment.GetCommandLineArgs().Contains("-tmm-watchtowerguard-fresh")) return;
        new Harmony("tmm.guard.probe").Patch(AccessTools.DeclaredMethod(typeof(Bullet), "Impact",
            new[] { typeof(Thing), typeof(bool) }), prefix: new HarmonyMethod(typeof(GuardProbeLaunch), "Observe"));
    }

    private static void Observe(Bullet __instance, Thing __0)
    {
        if (__instance.Map != null)
            __instance.Map.GetComponent<GuardProbe>().ObserveHit(__instance.Launcher, __0);
    }
}

public sealed class GuardProbe : MapComponent
{
    private Building tower;
    private Pawn day, night, second, third, target;
    private IntVec3 savedCell, firingCell;
    private bool hit, done;
    private int tick, stage, started;
    private float health;
    private readonly List<string> checks = new List<string>();
    private readonly bool reload = Environment.GetCommandLineArgs().Contains("-tmm-watchtowerguard-reload");
    private readonly bool fresh = Environment.GetCommandLineArgs().Contains("-tmm-watchtowerguard-fresh");
    private WatchtowerRoster Roster { get { return map.GetComponent<WatchtowerRoster>(); } }

    public GuardProbe(Map map) : base(map) { }

    public override void ExposeData()
    {
        base.ExposeData();
        Scribe_References.Look(ref tower, "guardTower");
        Scribe_References.Look(ref day, "guardDay");
        Scribe_References.Look(ref night, "guardNight");
        Scribe_Values.Look(ref savedCell, "guardCell");
    }

    public void ObserveHit(Thing shooter, Thing victim)
    {
        if (stage == 2 && shooter == day && victim == target) hit = true;
    }

    private static Pawn SpawnPatroller(Map map, IntVec3 near, string firstName)
    {
        for (int i = 0; i < 32; i++)
        {
            var c = PawnGenerator.GeneratePawn(new PawnGenerationRequest(PawnKindDefOf.Colonist,
                Faction.OfPlayer, forceGenerateNewPawn: true, canGeneratePawnRelations: false,
                fixedBiologicalAge: 30, allowDowned: false, allowAddictions: false));
            if (!c.health.hediffSet.hediffs.Any(h => h is Hediff_Injury) && !c.WorkTagIsDisabled(WorkTags.Violent) &&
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
                else continue;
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


    private Pawn SpawnUnarmedTarget(IntVec3 cell)
    {
        Faction faction = Find.FactionManager.FirstFactionOfDef(FactionDefOf.Pirate) ?? Faction.OfAncientsHostile;
        if (!faction.HostileTo(Faction.OfPlayer)) faction.SetRelationDirect(Faction.OfPlayer, FactionRelationKind.Hostile, false);
        Pawn pawn = PawnGenerator.GeneratePawn(new PawnGenerationRequest(PawnKindDefOf.Colonist,
            faction, forceGenerateNewPawn: true, canGeneratePawnRelations: false, fixedBiologicalAge: 30,
            allowDowned: false, allowAddictions: false, forcedXenotype: ModsConfig.BiotechActive ? XenotypeDefOf.Baseliner : null));
        pawn.equipment.DestroyAllEquipment();
        pawn.apparel.DestroyAll();
        GenSpawn.Spawn(pawn, cell, map);
        HoldPosition(pawn);
        return pawn;
    }

    private static void HoldPosition(Pawn pawn)
    {
        if (pawn.stances != null) pawn.stances.CancelBusyStanceHard();
        pawn.jobs.StartJob(JobMaker.MakeJob(JobDefOf.Wait, 60000), JobCondition.InterruptForced);
    }



    private void Check(bool ok, string description)
    {
        if (!ok) throw new InvalidOperationException(description);
        checks.Add(description);
    }

    private void Report(string error)
    {
        done = true;
        string file = reload ? "WatchtowerGuardReloadProbe.json" : "WatchtowerGuardFreshProbe.json";
        string json = "{\"passed\":" + (error == null ? "true" : "false") +
            ",\"checks\":[\"" + string.Join("\",\"", checks.ToArray()) + "\"],\"errors\":[" +
            (error == null ? "" : "\"" + error.Replace("\\", "/").Replace("\"", "'").Replace("\r", "").Replace("\n", " ") + "\"") + "]}";
        File.WriteAllText(Path.Combine(GenFilePaths.SaveDataFolderPath, file), json, Encoding.UTF8);
    }

    private bool AtPost(Pawn p)
    {
        return p.CurJobDef == PatrolDefOf.TMM_WatchtowerGuardPost && p.CurJob.targetB.Thing == tower &&
            p.Position == p.CurJob.targetA.Cell && WatchtowerUtility.GetActiveWatchtower(p) != null &&
            p.health.hediffSet.HasHediff(DefDatabase<HediffDef>.GetNamed("TMM_WatchtowerElevation_2Story"));
    }

    private void Assign(Pawn p, int start, int end)
    {
        PatrolAssignment a = Roster.Assign(p, tower).shift;
        a.shiftStartHour = start;
        a.shiftEndHour = end;
        p.jobs.StopAll();
    }

    private void Advance()
    {
        stage++;
        started = tick;
    }

    private void CheckLanguage()
    {
        var giver = DefDatabase<WorkGiverDef>.GetNamed("TMM_WatchtowerGuard");
        Check(giver.workType == PatrolDefOf.TMM_Patrol && giver.priorityInType == 110 &&
            giver.label == (reload ? "guard a watchtower" : "караул на вышке") &&
            PatrolDefOf.TMM_WatchtowerGuardPost.reportString == (reload ? "Standing guard on a watchtower." : "Несёт караул на вышке."),
            "Localized guard job and priority");
        Check("TMM.Watchtower.GuardsGizmo".Translate().ToString() == (reload ? "Watchtower guards" : "Часовые вышки"),
            "Localized guard command");
    }

    private void Setup()
    {
        CheckLanguage();
        map.fogGrid.ClearAllFog();
        ClearRect(new CellRect(34, 40, 30, 21));
        Find.PlaySettings.useWorkPriorities = true;
        tower = (Building)ThingMaker.MakeThing(DefDatabase<ThingDef>.GetNamed("TMM_Watchtower_2Story"));
        tower.SetFaction(Faction.OfPlayer);
        GenSpawn.Spawn(tower, new IntVec3(42, 0, 50), map);
        day = SpawnPatroller(map, new IntVec3(39, 0, 50), "Day");
        night = SpawnPatroller(map, new IntVec3(39, 0, 51), "Night");
        second = SpawnPatroller(map, new IntVec3(38, 0, 49), "Second");
        third = SpawnPatroller(map, new IntVec3(38, 0, 52), "Third");
        day.equipment.DestroyAllEquipment();
        day.equipment.AddEquipment((ThingWithComps)ThingMaker.MakeThing(DefDatabase<ThingDef>.GetNamed("Gun_AssaultRifle")));
        day.skills.GetSkill(SkillDefOf.Shooting).Level = 20;
        SetMapHour(10);
        Assign(day, 6, 18);
        Assign(night, 18, 6);
        Check(GenLocalDate.HourOfDay(map) == 10 && new WorkGiver_WatchtowerGuard().NonScanJob(night) == null,
            "Night guard off at 10");
        var command = tower.GetGizmos().OfType<Command_Action>().First(c => c.defaultLabel == "TMM.Watchtower.GuardsGizmo".Translate().ToString());
        command.action();
        Find.TickManager.CurTimeSpeed = TimeSpeed.Fast;
        Advance();
    }

    private void FreshTick()
    {
        if (stage == 0)
        {
            if (tick == 10) Setup();
            return;
        }
        foreach (var p in new[] { day, night, second, third }) KeepNeedsFull(p);
        if (stage == 1 && tick - started >= 40 && AtPost(day))
        {
            var dialog = Find.WindowStack.WindowOfType<Dialog_WatchtowerGuards>();
            Check(dialog != null, "Guard dialog opened");
            dialog.Close();
            Check(GenLocalDate.HourOfDay(map) == 10, "Day guard elevated at 10");
            firingCell = day.Position;
            for (int z = 46; z <= 55; z++)
            {
                var wall = ThingMaker.MakeThing(ThingDefOf.Wall, ThingDefOf.BlocksGranite);
                wall.SetFaction(Faction.OfPlayer);
                GenSpawn.Spawn(wall, new IntVec3(46, 0, z), map);
            }
            target = SpawnUnarmedTarget(new IntVec3(52, 0, firingCell.z));
            health = target.health.summaryHealth.SummaryHealthPercent;
            Check(!GenSight.LineOfSight(firingCell, target.Position, map) &&
                WatchtowerUtility.HasElevatedLineOfSight(day, firingCell, target.Position), "Wall blocks ground sight");
            Advance();
        }
        else if (stage == 2)
        {
            if (day.Position != firingCell || !AtPost(day)) throw new Exception("Guard left firing cell");
            if (!hit || (!target.Dead && target.health.summaryHealth.SummaryHealthPercent >= health)) return;
            Check(true, "Automatic hit and damage across wall without moving");
            if (!target.Destroyed) target.Destroy(DestroyMode.Vanish);
            Assign(second, 6, 18);
            Assign(third, 6, 18);
            Advance();
        }
        else if (stage == 3)
        {
            var guards = new[] { day, second, third };
            int working = guards.Count(p => p.CurJobDef == PatrolDefOf.TMM_WatchtowerGuardPost);
            if (working > 2) throw new Exception("Overbooked tower");
            if (guards.Count(AtPost) != 2 || tick - started < 180) return;
            Check(guards.Count(p => tower.OccupiedRect().Contains(p.Position)) == 2, "Two distinct posts for three assignments");
            Roster.Assign(second, null);
            Roster.Assign(third, null);
            for (int h = 0; h < 24; h++) day.timetable.SetAssignment(h, TimeAssignmentDefOf.Sleep);
            Advance();
        }
        else if (stage == 4 && day.CurJobDef != PatrolDefOf.TMM_WatchtowerGuardPost)
        {
            Check(new WorkGiver_WatchtowerGuard().NonScanJob(day) == null && Roster.For(day).shift.CountSleepHoursInShift(day) == 12,
                "Sleep interrupts guard duty");
            SetMapHour(20);
            night.jobs.StopAll();
            Advance();
        }
        else if (stage == 5 && AtPost(night))
        {
            Check(GenLocalDate.HourOfDay(map) == 20 && !Roster.For(day).shift.IsHourInShift(20), "Night guard elevated at 20");
            savedCell = night.Position;
            GameDataSaveLoader.SaveGame("TMM-WatchtowerGuard");
            Check(File.Exists(GenFilePaths.FilePathForSavedGame("TMM-WatchtowerGuard")), "Night save written");
            Report(null);
        }
    }

    private void ReloadTick()
    {
        if (tick == 1)
        {
            CheckLanguage();
            Find.TickManager.CurTimeSpeed = TimeSpeed.Fast;
            var a = Roster.For(day);
            var b = Roster.For(night);
            Check(a != null && b != null && a.tower == tower && b.tower == tower &&
                a.shift.shiftStartHour == 6 && a.shift.shiftEndHour == 18 &&
                b.shift.shiftStartHour == 18 && b.shift.shiftEndHour == 6 && b.shift.IsOnShift(),
                "Both shifts restored");
            Check(night.Position == savedCell, "Saved post restored");
        }
        if (tick == 120)
        {
            Check(AtPost(night) && night.Position == savedCell, "Night duty continues after reload");
            tower.Destroy(DestroyMode.Deconstruct);
        }
        if (tick == 160)
        {
            Check(Roster.For(day) == null && Roster.For(night) == null &&
                night.CurJobDef != PatrolDefOf.TMM_WatchtowerGuardPost &&
                !night.health.hediffSet.HasHediff(DefDatabase<HediffDef>.GetNamed("TMM_WatchtowerElevation_2Story")),
                "Demolition clears assignments, job and elevation");
            Report(null);
        }
    }

    public override void MapComponentTick()
    {
        if (done || (!fresh && !reload)) return;
        try
        {
            tick++;
            if (tick - started > 2400) throw new Exception("Timeout at stage " + stage + " day=" +
                day.CurJobDef + " night=" + night.CurJobDef + " hour=" + GenLocalDate.HourOfDay(map));
            if (reload) ReloadTick();
            else FreshTick();
        }
        catch (Exception ex) { Report(ex.ToString()); }
    }
}
