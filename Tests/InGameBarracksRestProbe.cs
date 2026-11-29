// Only installed in an isolated disposable game profile.
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using HarmonyLib;
using RimWorld;
using TurboMegaMod;
using TurboMegaMod.Barracks;
using Verse;
using Verse.AI;

[StaticConstructorOnStartup]
public static class BarracksRestProbeLaunch
{
    static BarracksRestProbeLaunch()
    {
        if (Environment.GetCommandLineArgs().Contains("-tmm-barracks-rest-reload"))
        {
            LongEventHandler.ExecuteWhenFinished(() => GameDataSaveLoader.LoadGame("TMM-BarracksRest"));
        }
    }
}

public sealed class BarracksRestProbe : MapComponent
{
    private int stage;
    private int tick;
    private Pawn civilian;
    private Pawn soldier;
    private Pawn officer;
    private Building_Bed bunkBed;
    private Building_Bed officerBed;
    private Room barracksRoom;
    private Room officerRoom;
    private readonly List<string> errors = new List<string>();
    private readonly List<string> checks = new List<string>();

    public BarracksRestProbe(Map map) : base(map) { }

    public override void ExposeData()
    {
        base.ExposeData();
        Scribe_References.Look(ref civilian, "br_civilian");
        Scribe_References.Look(ref soldier, "br_soldier");
        Scribe_References.Look(ref officer, "br_officer");
        Scribe_References.Look(ref bunkBed, "br_bunkBed");
        Scribe_References.Look(ref officerBed, "br_officerBed");
    }

    private static bool Fresh() { return Environment.GetCommandLineArgs().Contains("-tmm-barracks-rest-fresh"); }
    private static bool Reload() { return Environment.GetCommandLineArgs().Contains("-tmm-barracks-rest-reload"); }

    private void Assert(bool cond, string name, string detail)
    {
        checks.Add(name + "=" + cond + " (" + detail + ")");
        if (!cond) errors.Add(name + ": " + detail);
    }

    private static Room BuildRoom(Map map, IntVec3 origin, int w, int h)
    {
        ThingDef wall = ThingDefOf.Wall;
        ThingDef door = ThingDefOf.Door;
        for (int x = 0; x < w; x++)
        {
            for (int z = 0; z < h; z++)
            {
                IntVec3 c = origin + new IntVec3(x, 0, z);
                foreach (Thing t in c.GetThingList(map).ToArray())
                {
                    if (t is Building || t is Plant) { if (t.def.destroyable) t.Destroy(); else t.DeSpawn(); }
                }
                map.roofGrid.SetRoof(c, RoofDefOf.RoofConstructed);
                if (x == 0 || z == 0 || x == w - 1 || z == h - 1)
                {
                    ThingDef td = (x == w / 2 && z == 0) ? door : wall;
                    Thing b = ThingMaker.MakeThing(td, ThingDefOf.BlocksGranite);
                    b.SetFaction(Faction.OfPlayer);
                    GenSpawn.Spawn(b, c, map);
                }
            }
        }
        return (origin + new IntVec3(w / 2, 0, h / 2)).GetRoom(map);
    }

    private static void SimulateSleepInBed(BarracksSleepTracker tracker, Pawn p, Building_Bed bed, int totalTicks)
    {
        IntVec3 slotPos = bed.GetSleepingSlotPos(0);
        if (p.Position != slotPos)
        {
            p.Position = slotPos;
            p.Notify_Teleported(true, false);
        }
        Job layJob = JobMaker.MakeJob(JobDefOf.LayDown, bed);
        p.jobs.StartJob(layJob, JobCondition.InterruptForced);
        p.jobs.JobTrackerTick();
        if (p.jobs.curDriver != null) p.jobs.curDriver.asleep = true;

        int rem = Find.TickManager.TicksGame % 50;
        if (rem != 0) Find.TickManager.DebugSetTicksGame(Find.TickManager.TicksGame + (50 - rem));

        int steps = totalTicks / 50;
        for (int i = 0; i < steps; i++)
        {
            Find.TickManager.DebugSetTicksGame(Find.TickManager.TicksGame + 50);
            if (p.jobs.curDriver != null) p.jobs.curDriver.asleep = true;
            tracker.GameComponentTick();
        }
    }

    private static int CountMemories(Pawn p, string defName)
    {
        ThoughtDef def = DefDatabase<ThoughtDef>.GetNamedSilentFail(defName);
        if (def == null || p.needs == null || p.needs.mood == null) return 0;
        return p.needs.mood.thoughts.memories.Memories.Count(m => m.def == def);
    }

    private static bool IsSituationalActive(Pawn p, string defName)
    {
        ThoughtDef def = DefDatabase<ThoughtDef>.GetNamedSilentFail(defName);
        if (def == null || def.Worker == null) return false;
        return def.Worker.CurrentState(p).Active;
    }

    public override void MapComponentTick()
    {
        if (!Fresh() && !Reload()) return;
        tick++;

        if (Fresh() && stage == 0 && tick == 10)
        {
            stage = 1;
            BarracksSleepTracker tracker = Current.Game.GetComponent<BarracksSleepTracker>();
            Assert(tracker != null, "TrackerExists", "tracker=" + (tracker != null));

            IntVec3 origin = CellFinder.StandableCellNear(map.Center, map, 16);
            barracksRoom = BuildRoom(map, origin, 7, 7);
            officerRoom = BuildRoom(map, origin + new IntVec3(9, 0, 0), 5, 5);

            bunkBed = (Building_Bed)ThingMaker.MakeThing(DefDatabase<ThingDef>.GetNamed("TMM_BunkBed"), ThingDefOf.WoodLog);
            bunkBed.SetFaction(Faction.OfPlayer);
            GenSpawn.Spawn(bunkBed, origin + new IntVec3(3, 0, 3), map, Rot4.South);

            officerBed = (Building_Bed)ThingMaker.MakeThing(DefDatabase<ThingDef>.GetNamed("TMM_OfficerBed"), ThingDefOf.WoodLog);
            officerBed.SetFaction(Faction.OfPlayer);
            GenSpawn.Spawn(officerBed, origin + new IntVec3(11, 0, 2), map, Rot4.South);

            barracksRoom.Notify_RoomShapeChanged();
            officerRoom.Notify_RoomShapeChanged();
            Assert(barracksRoom.Role.defName == "TMM_MilitaryBarracks", "BarracksRole", barracksRoom.Role.defName);
            Assert(officerRoom.Role.defName == "TMM_OfficerQuarters", "OfficerRole", officerRoom.Role.defName);

            List<Pawn> cols = map.mapPawns.FreeColonistsSpawned.ToList();
            civilian = cols[0];
            soldier = cols[1];
            officer = cols[2];

            ColonyRoles roles = Current.Game.GetComponent<ColonyRoles>();
            ColonyRoleDef trooper = DefDatabase<ColonyRoleDef>.GetNamed("TMM_Role_trooper");
            roles.Assign(soldier, trooper);
            roles.Assign(officer, trooper);
            ColonyRank officerRank = trooper.ranks.FirstOrDefault(r => r.aura != null);
            Assert(officerRank != null, "OfficerRankExists", officerRank != null ? officerRank.label : "null");
            int officerIdx = trooper.ranks.IndexOf(officerRank);
            var assignOfficer = roles.For(officer);
            assignOfficer.rank = officerIdx;

            // 1. Civilian assigned to bunk bed BEFORE sleep -> penalty active, then clears on unassign
            civilian.ownership.ClaimBedIfNonMedical(bunkBed);
            Assert(IsSituationalActive(civilian, "TMM_Barracks_CivilianAssigned"), "CivilianPenaltyBeforeSleep", "active");
            civilian.ownership.UnclaimBed();
            Assert(!IsSituationalActive(civilian, "TMM_Barracks_CivilianAssigned"), "CivilianPenaltyClearedOnLeave", "inactive");

            // 2. Soldier short sleep (1000 ticks) -> no bonus, then sufficient sleep (7500 ticks) -> bonus + MoveSpeed +0.15
            HediffDef restedDef = DefDatabase<HediffDef>.GetNamed("TMM_Barracks_ServiceRested");
            soldier.ownership.ClaimBedIfNonMedical(bunkBed);
            SimulateSleepInBed(tracker, soldier, bunkBed, 1000);
            Assert(CountMemories(soldier, "TMM_Barracks_ServiceRest") == 0 && soldier.health.hediffSet.GetFirstHediffOfDef(restedDef) == null,
                "SoldierShortSleepNoBonus", "count=" + CountMemories(soldier, "TMM_Barracks_ServiceRest"));
            SimulateSleepInBed(tracker, soldier, bunkBed, 6500);
            float soldierBuffedSpeed = soldier.GetStatValue(StatDefOf.MoveSpeed, true, 0);
            int restedCount = soldier.health.hediffSet.hediffs.Count(h => h.def == restedDef);
            Assert(CountMemories(soldier, "TMM_Barracks_ServiceRest") == 1 && restedCount == 1,
                "SoldierFullSleepBonusAndHediff", "count=" + restedCount + ",speed=" + soldierBuffedSpeed.ToString("0.00"));

            // Repeat sleep -> refreshed, not stacked
            Hediff existingRested = soldier.health.hediffSet.GetFirstHediffOfDef(restedDef);
            HediffComp_Disappears disp = existingRested.TryGetComp<HediffComp_Disappears>();
            disp.ticksToDisappear = 5000;
            soldier.jobs.EndCurrentJob(JobCondition.InterruptForced);
            tracker.GameComponentTick();
            SimulateSleepInBed(tracker, soldier, bunkBed, 7500);
            restedCount = soldier.health.hediffSet.hediffs.Count(h => h.def == restedDef);
            Assert(CountMemories(soldier, "TMM_Barracks_ServiceRest") == 1 && restedCount == 1 && disp.ticksToDisappear == 60000,
                "SoldierRepeatRefreshesNoStack", "ticks=" + disp.ticksToDisappear + ",count=" + restedCount);

            // Expiration check: ticking disappears removes hediff and lowers MoveSpeed by 0.15, then re-grant before save
            Find.TickManager.DebugSetTicksGame(Find.TickManager.TicksGame + 150);
            float speedBeforeExpire = soldier.GetStatValue(StatDefOf.MoveSpeed, true, 0);
            disp.ticksToDisappear = 1;
            soldier.health.HealthTick();
            Find.TickManager.DebugSetTicksGame(Find.TickManager.TicksGame + 150);
            float soldierExpiredSpeed = soldier.GetStatValue(StatDefOf.MoveSpeed, true, 0);
            bool hediffGone = soldier.health.hediffSet.GetFirstHediffOfDef(restedDef) == null;
            Assert(hediffGone && speedBeforeExpire > soldierExpiredSpeed + 0.10f,
                "SoldierBonusExpiresAndRestoresStat", "gone=" + hediffGone + "," + speedBeforeExpire.ToString("0.00") + "->" + soldierExpiredSpeed.ToString("0.00"));
            soldier.jobs.EndCurrentJob(JobCondition.InterruptForced);
            tracker.GameComponentTick();
            SimulateSleepInBed(tracker, soldier, bunkBed, 7500);

            // 3. Officer & Civilian in barracks -> NO barracks bonus and NO ServiceRested hediff
            officer.ownership.ClaimBedIfNonMedical(bunkBed);
            SimulateSleepInBed(tracker, officer, bunkBed, 7500);
            Assert(CountMemories(officer, "TMM_Barracks_ServiceRest") == 0 && CountMemories(officer, "TMM_Barracks_OfficerRest") == 0 && officer.health.hediffSet.GetFirstHediffOfDef(restedDef) == null,
                "OfficerInBarracksNoBonus", "ok");
            Assert(civilian.health.hediffSet.GetFirstHediffOfDef(restedDef) == null, "CivilianNoRestedBonus", "ok");

            // Furniture check: Footlocker, Bench, WeaponRack increase barracks Beauty
            float beautyBefore = barracksRoom.GetStat(RoomStatDefOf.Beauty);
            Thing fl = ThingMaker.MakeThing(DefDatabase<ThingDef>.GetNamed("TMM_BarracksFootlocker"), ThingDefOf.Steel);
            Thing bn = ThingMaker.MakeThing(DefDatabase<ThingDef>.GetNamed("TMM_BarracksBench"), ThingDefOf.WoodLog);
            Thing wr = ThingMaker.MakeThing(DefDatabase<ThingDef>.GetNamed("TMM_BarracksWeaponRack"), ThingDefOf.Steel);
            fl.SetFaction(Faction.OfPlayer); bn.SetFaction(Faction.OfPlayer); wr.SetFaction(Faction.OfPlayer);
            GenSpawn.Spawn(fl, origin + new IntVec3(1, 0, 1), map);
            GenSpawn.Spawn(bn, origin + new IntVec3(2, 0, 1), map);
            GenSpawn.Spawn(wr, origin + new IntVec3(4, 0, 1), map);
            barracksRoom.Notify_RoomShapeChanged();
            float beautyAfter = barracksRoom.GetStat(RoomStatDefOf.Beauty);
            Assert(beautyAfter > beautyBefore, "BarracksFurnitureImprovesBeauty", beautyBefore.ToString("0.0") + "->" + beautyAfter.ToString("0.0"));

            // 4. Officer in OfficerQuarters: short sleep (1000) -> no bonus; full sleep (7500) -> OfficerRest
            officer.ownership.ClaimBedIfNonMedical(officerBed);
            officer.jobs.EndCurrentJob(JobCondition.InterruptForced);
            tracker.GameComponentTick();
            SimulateSleepInBed(tracker, officer, officerBed, 1000);
            Assert(CountMemories(officer, "TMM_Barracks_OfficerRest") == 0, "OfficerShortSleepNoBonus", "count=" + CountMemories(officer, "TMM_Barracks_OfficerRest"));
            SimulateSleepInBed(tracker, officer, officerBed, 6500);
            Assert(CountMemories(officer, "TMM_Barracks_OfficerRest") == 1, "OfficerFullSleepBonus", "count=" + CountMemories(officer, "TMM_Barracks_OfficerRest"));

            GameDataSaveLoader.SaveGame("TMM-BarracksRest");
            WriteReport("BarracksRestFreshProbe.json");
        }
        else if (Reload() && stage == 0 && tick == 10)
        {
            stage = 1;
            BarracksSleepTracker tracker = Current.Game.GetComponent<BarracksSleepTracker>();
            Assert(tracker != null, "ReloadTrackerExists", "ok");
            HediffDef restedDefReload = DefDatabase<HediffDef>.GetNamed("TMM_Barracks_ServiceRested");
            Assert(CountMemories(soldier, "TMM_Barracks_ServiceRest") == 1 && soldier.health.hediffSet.GetFirstHediffOfDef(restedDefReload) != null,
                "ReloadSoldierBonusAndHediffPreserved", "count=" + CountMemories(soldier, "TMM_Barracks_ServiceRest"));
            Assert(CountMemories(officer, "TMM_Barracks_OfficerRest") == 1, "ReloadOfficerBonusPreserved", "count=" + CountMemories(officer, "TMM_Barracks_OfficerRest"));
            WriteReport("BarracksRestReloadProbe.json");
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
