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
using Verse.AI;

[StaticConstructorOnStartup]
public static class WatchtowerProbeLaunch
{
    static WatchtowerProbeLaunch()
    {
        var args = Environment.GetCommandLineArgs();
        if (args.Contains("-tmm-watchtower-fresh") || args.Contains("-tmm-watchtower-reload"))
        {
            var impact = AccessTools.DeclaredMethod(typeof(Bullet), "Impact", new[] { typeof(Thing), typeof(bool) });
            new Harmony("tmm.watchtower.probe").Patch(impact,
                prefix: new HarmonyMethod(typeof(WatchtowerProbeLaunch), "ObserveImpact"));
        }
        if (args.Contains("-tmm-watchtower-reload"))
        {
            LongEventHandler.ExecuteWhenFinished(() => GameDataSaveLoader.LoadGame("TMM-Watchtower"));
        }
    }

    private static void ObserveImpact(Bullet __instance, Thing __0)
    {
        if (__instance.Map != null)
            __instance.Map.GetComponent<WatchtowerProbe>().ObserveImpact(__instance, __0);
    }
}

public sealed class WatchtowerProbe : MapComponent
{
    private const int ReloadWallX = 54;
    private Building wt2;
    private Building wt3;
    private Building wtDisposable;
    private Pawn p1;
    private Pawn p2;
    private Pawn p3;
    private Pawn pMenu;
    private Pawn groundShooter;
    private Pawn targetEnemy;
    private Pawn reloadTargetEnemy;
    private Thing centerWall;
    private int centerWallHpBefore;
    private int reloadWallHpBefore;
    private float reloadTargetHpBefore;
    private Projectile trackedProjectile;
    private Thing trackedImpactTarget;
    private int trackedImpactX;
    private int savedProjectileId;
    private float furthestFlightX;
    private float baseRange;
    private float baseAcc;
    private float baseAim;
    private float baseCover;
    private List<Thing> wallSegments = new List<Thing>();
    private int wallTotalHpBefore;
    private float targetHpBefore;
    private int stage;
    private int tick;
    private int stageTick;
    private bool done;
    private readonly List<string> checks = new List<string>();
    private readonly List<string> errors = new List<string>();

    public WatchtowerProbe(Map map) : base(map) { }

    public override void ExposeData()
    {
        base.ExposeData();
        Scribe_References.Look(ref wt2, "wt_wt2");
        Scribe_References.Look(ref wt3, "wt_wt3");
        Scribe_References.Look(ref p1, "wt_p1");
        Scribe_References.Look(ref p2, "wt_p2");
        Scribe_References.Look(ref p3, "wt_p3");
        Scribe_References.Look(ref reloadTargetEnemy, "wt_reloadTargetEnemy");
        Scribe_Collections.Look(ref wallSegments, "wt_wallSegments", LookMode.Reference);
        Scribe_Values.Look(ref reloadWallHpBefore, "wt_reloadWallHpBefore");
        Scribe_Values.Look(ref reloadTargetHpBefore, "wt_reloadTargetHpBefore");
        Scribe_Values.Look(ref savedProjectileId, "wt_savedProjectileId");
        if (Scribe.mode == LoadSaveMode.PostLoadInit && wallSegments == null) wallSegments = new List<Thing>();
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
                Pawn pawn = thing as Pawn;
                if (pawn != null)
                {
                    if (pawn.def.defName == "Trispike")
                    {
                        if (pawn.stances != null) pawn.stances.CancelBusyStanceHard();
                        pawn.Destroy(DestroyMode.Vanish);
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

    private static Pawn SpawnGunner(Map map, IntVec3 pos, bool equipRifle)
    {
        for (int i = 0; i < 32; i++)
        {
            var c = PawnGenerator.GeneratePawn(new PawnGenerationRequest(PawnKindDefOf.Colonist,
                Faction.OfPlayer, forceGenerateNewPawn: true, canGeneratePawnRelations: false,
                fixedBiologicalAge: 30, allowDowned: false, allowAddictions: false));
            if (!c.WorkTagIsDisabled(WorkTags.Violent) &&
                c.health != null && c.health.capacities.CapableOf(PawnCapacityDefOf.Moving))
            {
                if (c.story != null && c.story.traits != null) c.story.traits.allTraits.Clear();
                if (c.skills != null) c.skills.GetSkill(SkillDefOf.Shooting).Level = 5;
                GenSpawn.Spawn(c, pos, map);
                if (c.drafter != null) c.drafter.FireAtWill = false;
                if (equipRifle)
                {
                    ThingDef rifleDef = DefDatabase<ThingDef>.GetNamedSilentFail("Gun_BoltActionRifle") ??
                        DefDatabase<ThingDef>.GetNamed("Gun_AssaultRifle");
                    ThingWithComps rifle = (ThingWithComps)ThingMaker.MakeThing(rifleDef);
                    c.equipment.AddEquipment(rifle);
                }
                return c;
            }
            c.Destroy();
        }
        return null;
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

    private Projectile LaunchTrackedShot(Thing target)
    {
        trackedImpactTarget = null;
        trackedImpactX = 0;
        ThingWithComps weapon = p1.equipment.Primary;
        ThingDef projectileDef = weapon.GetComp<CompEquippable>().PrimaryVerb.GetProjectile();
        Projectile projectile = (Projectile)GenSpawn.Spawn(projectileDef, p1.Position, map);
        // Fix usedTarget at launch. Everything after launch, including wall interception, runs normally.
        projectile.Launch(p1, p1.Position.ToVector3Shifted(), target, target, ProjectileHitFlags.All, false, weapon);
        return projectile;
    }

    private void ObserveTrackedFlight()
    {
        if (trackedProjectile != null && trackedProjectile.Spawned)
            furthestFlightX = Mathf.Max(furthestFlightX, trackedProjectile.DrawPos.x);
    }

    internal void ObserveImpact(Projectile projectile, Thing target)
    {
        if (projectile != trackedProjectile) return;
        trackedImpactTarget = target;
        trackedImpactX = target != null ? target.Position.x : projectile.Position.x;
    }

    private static void HoldAllOtherColonists(Map map, params Pawn[] active)
    {
        foreach (Pawn col in map.mapPawns.FreeColonistsSpawned)
        {
            if (!active.Contains(col))
                col.jobs.StartJob(JobMaker.MakeJob(JobDefOf.Wait, 60000), JobCondition.InterruptForced);
        }
    }

    public override void MapComponentTick()
    {
        if (done) return;
        tick++;
        stageTick++;

        if (HasArg("-tmm-watchtower-fresh"))
        {
            if (stage == 0 && tick == 10)
            {
                HediffDef h2 = DefDatabase<HediffDef>.GetNamedSilentFail("TMM_WatchtowerElevation_2Story");
                HediffDef h3 = DefDatabase<HediffDef>.GetNamedSilentFail("TMM_WatchtowerElevation_3Story");
                bool ruOk = h2 != null && h3 != null &&
                    h2.label.Contains("2 ярус") && h3.label.Contains("3 ярус") &&
                    !"TMM.Watchtower.Inspect".Translate(2, 1, 2, 4).ToString().Contains("TMM.Watchtower.");
                Assert(h2 != null && h3 != null && ruOk, "WatchtowerHediffsAndRuKeysLoaded",
                    "h2=" + (h2 != null ? h2.label : "null") + ",h3=" + (h3 != null ? h3.label : "null"));

                map.fogGrid.ClearAllFog();
                ClearRect(new CellRect(36, 36, 36, 32));

                ThingDef wt2Def = DefDatabase<ThingDef>.GetNamed("TMM_Watchtower_2Story");
                ThingDef wt3Def = DefDatabase<ThingDef>.GetNamed("TMM_Watchtower_3Story");
                wt2 = (Building)ThingMaker.MakeThing(wt2Def);
                wt2.SetFaction(Faction.OfPlayer);
                GenSpawn.Spawn(wt2, new IntVec3(42, 0, 50), map);

                wt3 = (Building)ThingMaker.MakeThing(wt3Def);
                wt3.SetFaction(Faction.OfPlayer);
                GenSpawn.Spawn(wt3, new IntVec3(42, 0, 58), map);

                var wt2Cells = wt2.OccupiedRect().Cells.ToList();
                IntVec3 groundCell = new IntVec3(38, 0, 50);
                p1 = SpawnGunner(map, groundCell, true);
                baseRange = p1.equipment.PrimaryEq.PrimaryVerb.EffectiveRange;
                baseAcc = p1.GetStatValue(StatDefOf.ShootingAccuracyPawn);
                baseAim = p1.GetStatValue(StatDefOf.AimingDelayFactor);
                baseCover = CoverUtility.CalculateOverallBlockChance(p1, groundCell + new IntVec3(13, 0, 0), map);
                p1.Position = wt2Cells[0];
                p2 = SpawnGunner(map, wt2Cells[1], false);
                p3 = SpawnGunner(map, wt2Cells[2], true);
                HoldAllOtherColonists(map, p1, p2, p3);
                foreach (var p in new[] { p1, p2, p3 })
                {
                    if (p.playerSettings != null) p.playerSettings.hostilityResponse = HostilityResponseMode.Ignore;
                    HoldPosition(p);
                }

                Find.TickManager.CurTimeSpeed = TimeSpeed.Fast;
                stage = 1;
                stageTick = 0;
            }
            else if (stage == 1 && stageTick >= 40)
            {
                HediffDef h2 = DefDatabase<HediffDef>.GetNamed("TMM_WatchtowerElevation_2Story");
                int countH2 = new[] { p1, p2, p3 }.Count(p => p.health.hediffSet.GetFirstHediffOfDef(h2) != null);
                Assert(countH2 == 2 && wt2.GetComp<CompWatchtower>().ActiveOccupantCount == 2,
                    "TwoStoryCapsAtTwoOccupants", "countH2=" + countH2);

                // Move p1, p2, p3 onto 3-story watchtower and verify cap = 3.
                var wt3Cells = wt3.OccupiedRect().Cells.ToList();
                p1.Position = wt3Cells[0];
                p2.Position = wt3Cells[1];
                p3.Position = wt3Cells[2];
                stage = 2;
                stageTick = 0;
            }
            else if (stage == 2 && stageTick >= 40)
            {
                HediffDef h3 = DefDatabase<HediffDef>.GetNamed("TMM_WatchtowerElevation_3Story");
                int countH3 = new[] { p1, p2, p3 }.Count(p => p.health.hediffSet.GetFirstHediffOfDef(h3) != null);
                Assert(countH3 == 3 && wt3.GetComp<CompWatchtower>().ActiveOccupantCount == 3,
                    "ThreeStoryAllowsThreeOccupants", "countH3=" + countH3);

                float rangeOn3 = p1.equipment.PrimaryEq.PrimaryVerb.EffectiveRange;
                float accOn3 = p1.GetStatValue(StatDefOf.ShootingAccuracyPawn);
                float aimOn3 = p1.GetStatValue(StatDefOf.AimingDelayFactor);
                float coverOn3 = CoverUtility.CalculateOverallBlockChance(p1, new IntVec3(55, 0, 58), map);

                // Move p1 to 2-story watchtower (wt2 has 0 occupants now).
                p1.Position = wt2.OccupiedRect().Cells.First();
                stage = 3;
                stageTick = 0;

                // Record 3-story metrics in inspect string via checks.
                checks.Add(string.Format("ThreeStoryMetrics=True (range={0:0.0},acc={1:0.00},aim={2:0.00},cover={3:0.00})",
                    rangeOn3, accOn3, aimOn3, coverOn3));
            }
            else if (stage == 3 && stageTick >= 40)
            {
                float rangeOn2 = p1.equipment.PrimaryEq.PrimaryVerb.EffectiveRange;
                float accOn2 = p1.GetStatValue(StatDefOf.ShootingAccuracyPawn);
                float aimOn2 = p1.GetStatValue(StatDefOf.AimingDelayFactor);
                float coverOn2 = CoverUtility.CalculateOverallBlockChance(p1, new IntVec3(55, 0, 50), map);

                // Use a separate ground pawn only to verify line of sight.
                groundShooter = SpawnGunner(map, new IntVec3(42, 0, 48), true);
                if (groundShooter.playerSettings != null) groundShooter.playerSettings.hostilityResponse = HostilityResponseMode.Ignore;
                HoldPosition(groundShooter);

                Assert(Mathf.Approximately(rangeOn2 - baseRange, 4f), "TwoStoryAddsFourRange",
                    "base=" + baseRange + ",on2=" + rangeOn2);
                Assert(accOn2 > baseAcc && aimOn2 < baseAim && coverOn2 > baseCover,
                    "WatchtowerImprovesAccuracyAimAndCover",
                    string.Format("acc={0:0.00}>{1:0.00},aim={2:0.00}<{3:0.00},cover={4:0.00}>{5:0.00}",
                        accOn2, baseAcc, aimOn2, baseAim, coverOn2, baseCover));

                // Build granite perimeter wall at x=46, z=47..53 and spawn hostile target at (52, 0, 50).
                for (int z = 47; z <= 53; z++)
                {
                    Thing w = ThingMaker.MakeThing(ThingDefOf.Wall, ThingDefOf.BlocksGranite);
                    w.SetFaction(Faction.OfPlayer);
                    GenSpawn.Spawn(w, new IntVec3(46, 0, z), map);
                    wallSegments.Add(w);
                    wallTotalHpBefore += w.HitPoints;
                    if (z == 50)
                    {
                        centerWall = w;
                        centerWallHpBefore = w.HitPoints;
                    }
                }

                targetEnemy = SpawnUnarmedTarget(new IntVec3(52, 0, 50));
                targetHpBefore = targetEnemy.health.summaryHealth.SummaryHealthPercent;

                bool groundCanHit = groundShooter.equipment.PrimaryEq.PrimaryVerb.CanHitTarget(targetEnemy);
                bool towerCanHit = p1.equipment.PrimaryEq.PrimaryVerb.CanHitTarget(targetEnemy);
                Assert(!groundCanHit && towerCanHit, "TowerCanShootOverWallWhileGroundBlocked",
                    "ground=" + groundCanHit + ",tower=" + towerCanHit);

                // Boundary 1: roofed intermediate wall blocks elevated LOS.
                for (int z = 49; z <= 51; z++)
                    map.roofGrid.SetRoof(new IntVec3(46, 0, z), RoofDefOf.RoofConstructed);
                bool roofedBlocked = !p1.equipment.PrimaryEq.PrimaryVerb.CanHitTarget(targetEnemy);
                for (int z = 49; z <= 51; z++)
                    map.roofGrid.SetRoof(new IntVec3(46, 0, z), null);
                Assert(roofedBlocked, "RoofedWallBlocksElevatedLos", "blocked=" + roofedBlocked);

                // Boundary 2: natural rock blocks elevated LOS.
                ThingDef rockDef = DefDatabase<ThingDef>.AllDefsListForReading.FirstOrDefault(
                    d => d.building != null && d.building.isNaturalRock && d.Fillage == FillCategory.Full);
                centerWall.DeSpawn();
                Thing rock = ThingMaker.MakeThing(rockDef);
                GenSpawn.Spawn(rock, new IntVec3(46, 0, 50), map);
                bool rockBlocked = !p1.equipment.PrimaryEq.PrimaryVerb.CanHitTarget(targetEnemy);
                rock.Destroy();
                GenSpawn.Spawn(centerWall, new IntVec3(46, 0, 50), map);
                Assert(rockBlocked, "NaturalRockBlocksElevatedLos", "blocked=" + rockBlocked);

                // Boundary 3: exceeding maxOverlookedWalls (2 for 2-story) blocks elevated LOS.
                Thing extraW1 = ThingMaker.MakeThing(ThingDefOf.Wall, ThingDefOf.BlocksGranite);
                extraW1.SetFaction(Faction.OfPlayer);
                GenSpawn.Spawn(extraW1, new IntVec3(47, 0, 50), map);
                Thing extraW2 = ThingMaker.MakeThing(ThingDefOf.Wall, ThingDefOf.BlocksGranite);
                extraW2.SetFaction(Faction.OfPlayer);
                GenSpawn.Spawn(extraW2, new IntVec3(48, 0, 50), map);
                bool capBlocked = !p1.equipment.PrimaryEq.PrimaryVerb.CanHitTarget(targetEnemy);
                extraW1.Destroy();
                extraW2.Destroy();
                Assert(capBlocked, "ExceedingMaxWallsBlocksElevatedLos", "blocked=" + capBlocked);

                // Boundary 4: cover > 0.75 is never downgraded.
                float highCover = 0.85f;
                WatchtowerHarmonyBootstrap.Postfix_CoverUtility_CalculateBlockChance(p3, new IntVec3(55, 0, 58), map, ref highCover);
                Assert(Mathf.Approximately(highCover, 0.85f), "HighCoverNotClampedDown", "highCover=" + highCover);

                // Verify 3-story range bonus (+7) via p3 still stationed on wt3.
                float rangeOn3 = p3.equipment.PrimaryEq.PrimaryVerb.EffectiveRange;
                Assert(Mathf.Approximately(rangeOn3 - baseRange, 7f), "ThreeStoryAddsSevenRange",
                    "base=" + baseRange + ",on3=" + rangeOn3);

                trackedProjectile = LaunchTrackedShot(targetEnemy);
                ObserveTrackedFlight();
                bool elevatedAtLaunch = WatchtowerHarmonyBootstrap.HasElevatedFlight(trackedProjectile);
                Assert(elevatedAtLaunch && furthestFlightX < 46f, "TrackedShotLaunchedBeforeWall",
                    "elevated=" + elevatedAtLaunch + ",x=" + furthestFlightX.ToString("0.00"));
                p1.Position = new IntVec3(38, 0, 50);
                stage = 4;
                stageTick = 0;
            }
            else if (stage == 4)
            {
                ObserveTrackedFlight();
                bool hitTarget = targetEnemy != null &&
                    (targetEnemy.Dead || targetEnemy.health.summaryHealth.SummaryHealthPercent < targetHpBefore);
                if (trackedProjectile.Destroyed && hitTarget)
                {
                    int wallHpAfter = wallSegments.Sum(w => w.Destroyed ? 0 : w.HitPoints);
                    Assert(trackedImpactTarget == targetEnemy && trackedImpactX > 46 && wallHpAfter == wallTotalHpBefore,
                        "LiveFireAndMidFlightStepOffLeavesWallIntact",
                        "impactX=" + trackedImpactX + ",wallHp=" + wallHpAfter + "/" + wallTotalHpBefore);

                    if (targetEnemy.stances != null) targetEnemy.stances.CancelBusyStanceHard();
                    if (targetEnemy.Spawned) targetEnemy.DeSpawn();
                    if (!targetEnemy.Destroyed) targetEnemy.Destroy(DestroyMode.Vanish);
                    if (!targetEnemy.Discarded) targetEnemy.Discard(true);
                    if (groundShooter.stances != null) groundShooter.stances.CancelBusyStanceHard();
                    if (groundShooter.Spawned) groundShooter.DeSpawn();
                    if (!groundShooter.Destroyed) groundShooter.Destroy(DestroyMode.Vanish);
                    if (!groundShooter.Discarded) groundShooter.Discard(true);

                    // Put p1 back on wt2 and verify explicit attack on wall hits the wall normally.
                    p1.Position = wt2.OccupiedRect().Cells.First();
                    stage = 41;
                    stageTick = 0;
                }
                else if (trackedProjectile.Destroyed || stageTick > 600)
                {
                    Assert(false, "LiveFireImpactFailed", "hitTarget=" + hitTarget +
                        ",x=" + furthestFlightX.ToString("0.00") + ",destroyed=" + trackedProjectile.Destroyed);
                    WriteReport("WatchtowerFreshProbe.json");
                    done = true;
                }
            }
            else if (stage == 41 && stageTick >= 35)
            {
                centerWallHpBefore = centerWall.HitPoints;
                trackedProjectile = LaunchTrackedShot(centerWall);
                stage = 42;
                stageTick = 0;
            }
            else if (stage == 42)
            {
                if (trackedProjectile.Destroyed && trackedImpactTarget == centerWall &&
                    (centerWall.Destroyed || centerWall.HitPoints < centerWallHpBefore))
                {
                    Assert(true, "ExplicitWallTargetStillHitsWall",
                        "wallHp=" + (centerWall.Destroyed ? 0 : centerWall.HitPoints) + "/" + centerWallHpBefore);

                    // Step-off cleanup check on p1.
                    p1.jobs.StartJob(JobMaker.MakeJob(JobDefOf.Wait, 60000), JobCondition.InterruptForced);
                    p1.Position = new IntVec3(38, 0, 50);

                    // Destroy cleanup check on wtDisposable + p2.
                    ThingDef wt2Def = DefDatabase<ThingDef>.GetNamed("TMM_Watchtower_2Story");
                    wtDisposable = (Building)ThingMaker.MakeThing(wt2Def);
                    wtDisposable.SetFaction(Faction.OfPlayer);
                    GenSpawn.Spawn(wtDisposable, new IntVec3(38, 0, 44), map);
                    p2.Position = wtDisposable.OccupiedRect().Cells.First();
                    HoldPosition(p2);
                    stage = 5;
                    stageTick = 0;
                }
                else if (stageTick > 1200)
                {
                    Assert(false, "ExplicitWallAttackTimeout", "wallHp=" + centerWall.HitPoints);
                    WriteReport("WatchtowerFreshProbe.json");
                    done = true;
                }
            }
            else if (stage == 5 && stageTick >= 40)
            {
                HediffDef h2 = DefDatabase<HediffDef>.GetNamed("TMM_WatchtowerElevation_2Story");
                bool p1Cleared = p1.health.hediffSet.GetFirstHediffOfDef(h2) == null;
                bool p2HadBeforeDestroy = p2.health.hediffSet.GetFirstHediffOfDef(h2) != null;
                wtDisposable.Destroy(DestroyMode.Deconstruct);
                bool p2ClearedAfterDestroy = !p2.Dead && p2.health.hediffSet.GetFirstHediffOfDef(h2) == null;
                Assert(p1Cleared && p2HadBeforeDestroy && p2ClearedAfterDestroy,
                    "StepOffAndDestroyStripElevationHediff",
                    "p1Cleared=" + p1Cleared + ",p2Had=" + p2HadBeforeDestroy + ",p2Cleared=" + p2ClearedAfterDestroy);

                // Menu boarding E2E test: pMenu clicks FloatMenuOption on wt2 (and check wt3 option exists).
                p2.Position = new IntVec3(38, 0, 52);
                pMenu = SpawnGunner(map, new IntVec3(39, 0, 50), false);
                var wt3Opt = wt3.GetComp<CompWatchtower>().CompFloatMenuOptions(pMenu)
                    .FirstOrDefault(o => o.Label.Contains("Занять вышку") && o.action != null);
                var wt2Opt = wt2.GetComp<CompWatchtower>().CompFloatMenuOptions(pMenu)
                    .FirstOrDefault(o => o.Label.Contains("Занять вышку") && o.action != null);
                Assert(wt3Opt != null && wt2Opt != null, "MenuBoardingOptionsPresent",
                    "wt2Opt=" + (wt2Opt != null) + ",wt3Opt=" + (wt3Opt != null));
                if (wt2Opt != null) wt2Opt.action();
                stage = 6;
                stageTick = 0;
            }
            else if (stage == 6)
            {
                HediffDef h2 = DefDatabase<HediffDef>.GetNamed("TMM_WatchtowerElevation_2Story");
                if (pMenu != null && wt2.OccupiedRect().Contains(pMenu.Position) &&
                    pMenu.health.hediffSet.GetFirstHediffOfDef(h2) != null)
                {
                    Assert(true, "MenuBoardingArrivesAndGrantsHediff", "pos=" + pMenu.Position);
                    pMenu.jobs.StartJob(JobMaker.MakeJob(JobDefOf.Wait, 60000), JobCondition.InterruptForced);
                    pMenu.Position = new IntVec3(38, 0, 52);

                    // Stage mid-flight elevated shot across wall to save BEFORE projectile reaches wall.
                    if (centerWall == null || centerWall.Destroyed)
                    {
                        centerWall = ThingMaker.MakeThing(ThingDefOf.Wall, ThingDefOf.BlocksGranite);
                        centerWall.SetFaction(Faction.OfPlayer);
                        GenSpawn.Spawn(centerWall, new IntVec3(46, 0, 50), map);
                        wallSegments.Add(centerWall);
                    }
                    centerWall.HitPoints = centerWall.MaxHitPoints;
                    // Leave enough flight time to save after movement and before the first obstruction.
                    wallSegments.RemoveAll(w => w == null || w.Destroyed);
                    foreach (Thing wall in wallSegments)
                    {
                        IntVec3 cell = new IntVec3(ReloadWallX, 0, wall.Position.z);
                        wall.DeSpawn();
                        GenSpawn.Spawn(wall, cell, map);
                    }
                    reloadWallHpBefore = wallSegments.Sum(w => w.HitPoints);

                    reloadTargetEnemy = SpawnUnarmedTarget(new IntVec3(64, 0, 50));
                    reloadTargetHpBefore = reloadTargetEnemy.health.summaryHealth.SummaryHealthPercent;

                    p1.Position = wt2.OccupiedRect().Cells.First();
                    p1.jobs.StartJob(JobMaker.MakeJob(JobDefOf.Wait, 60000), JobCondition.InterruptForced);
                    stage = 7;
                    stageTick = 0;
                }
                else if (stageTick > 900)
                {
                    Assert(false, "MenuBoardingTimeout",
                        "pos=" + (pMenu != null ? pMenu.Position.ToString() : "null") +
                        ",job=" + (pMenu != null && pMenu.CurJobDef != null ? pMenu.CurJobDef.defName : "null"));
                    WriteReport("WatchtowerFreshProbe.json");
                    done = true;
                }
            }
            else if (stage == 7 && stageTick >= 35)
            {
                trackedProjectile = LaunchTrackedShot(reloadTargetEnemy);
                savedProjectileId = trackedProjectile.thingIDNumber;
                stage = 8;
                stageTick = 0;
            }
            else if (stage == 8)
            {
                float projectileX = trackedProjectile.DrawPos.x;
                if (trackedProjectile.Spawned && projectileX <= p1.Position.x + 0.6f && stageTick < 60) return;
                bool beforeWall = trackedProjectile.Spawned && projectileX > p1.Position.x + 0.6f &&
                    projectileX < ReloadWallX && WatchtowerHarmonyBootstrap.HasElevatedFlight(trackedProjectile);
                p1.Position = new IntVec3(38, 0, 50);
                GameDataSaveLoader.SaveGame("TMM-Watchtower");
                Assert(beforeWall && File.Exists(GenFilePaths.FilePathForSavedGame("TMM-Watchtower")),
                    "SavedWatchtowerMidFlightGame", "id=" + savedProjectileId + ",x=" + projectileX.ToString("0.00"));
                WriteReport("WatchtowerFreshProbe.json");
                done = true;
            }
        }
        else if (HasArg("-tmm-watchtower-reload"))
        {
            if (tick == 1)
            {
                trackedProjectile = map.listerThings.ThingsInGroup(ThingRequestGroup.Projectile)
                    .OfType<Projectile>()
                    .SingleOrDefault(pr => pr.thingIDNumber == savedProjectileId);
                bool restored = p1 != null && p1.Spawned && WatchtowerUtility.GetActiveWatchtower(p1) == null &&
                    trackedProjectile != null && trackedProjectile.Launcher == p1 &&
                    trackedProjectile.DrawPos.x < ReloadWallX && WatchtowerHarmonyBootstrap.HasElevatedFlight(trackedProjectile);
                Assert(restored, "ReloadRestoresInFlightProjectileContext", "id=" + savedProjectileId);
                Find.TickManager.CurTimeSpeed = TimeSpeed.Fast;
            }
            ObserveTrackedFlight();
            if (tick == 10)
            {
                HediffDef h3 = DefDatabase<HediffDef>.GetNamed("TMM_WatchtowerElevation_3Story");
                bool ok = wt3 != null && wt3.Spawned && p3 != null && p3.Spawned &&
                    wt3.OccupiedRect().Contains(p3.Position) &&
                    p3.health.hediffSet.GetFirstHediffOfDef(h3) != null;
                float range = p3 != null && p3.equipment != null && p3.equipment.PrimaryEq != null
                    ? p3.equipment.PrimaryEq.PrimaryVerb.EffectiveRange : 0f;
                float defRange = p3 != null && p3.equipment != null && p3.equipment.Primary != null
                    ? p3.equipment.Primary.def.Verbs[0].range : 0f;
                Assert(ok && Mathf.Approximately(range - defRange, 7f),
                    "ReloadPreservesThreeStoryStationAndRange",
                    "ok=" + ok + ",range=" + range + ",defRange=" + defRange);
            }
            if (tick >= 10 && (trackedProjectile == null || trackedProjectile.Destroyed || tick > 600))
            {
                int wallHpAfter = wallSegments.Sum(w => w == null || w.Destroyed ? 0 : w.HitPoints);
                bool flightCompleted = trackedProjectile != null && trackedProjectile.Destroyed;
                Assert(flightCompleted && (furthestFlightX > ReloadWallX + 0.5f || trackedImpactX > ReloadWallX) &&
                    wallHpAfter == reloadWallHpBefore,
                    "ReloadedProjectileCrossesWallIntact", "x=" + furthestFlightX.ToString("0.00") +
                    ",impactX=" + trackedImpactX + ",wallHp=" + wallHpAfter + "/" + reloadWallHpBefore + ",resolved=" + flightCompleted);
                bool hitTarget = flightCompleted && reloadTargetEnemy != null && trackedImpactTarget == reloadTargetEnemy &&
                    (reloadTargetEnemy.Dead || reloadTargetEnemy.health.summaryHealth.SummaryHealthPercent < reloadTargetHpBefore);
                Assert(hitTarget, "ReloadedProjectileHitsIntentionalTarget", "targetHp=" +
                    (reloadTargetEnemy == null ? "missing" : reloadTargetEnemy.health.summaryHealth.SummaryHealthPercent.ToString("0.00")));
                WriteReport("WatchtowerReloadProbe.json");
                done = true;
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
