// Only installed in an isolated disposable game profile.
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using RimWorld;
using TurboMegaMod;
using UnityEngine;
using Verse;
using Verse.AI;

[StaticConstructorOnStartup]
public static class DefenseTurretsProbeLaunch
{
    static DefenseTurretsProbeLaunch()
    {
        var args = Environment.GetCommandLineArgs();
        if (args.Contains("-tmm-defense-turrets-reload"))
        {
            LongEventHandler.ExecuteWhenFinished(() => GameDataSaveLoader.LoadGame("TMM-DefenseTurrets"));
        }
    }
}

public sealed class DefenseTurretsProbe : MapComponent
{
    private Building_TurretGun safeTurret;
    private Building_TurretGun wallTurret1;
    private Building watchtower2;
    private Building watchtower3;
    private Rot4 wallRot;
    private Pawn targetMech;
    private int stage;
    private int tick;
    private int stageTick;
    private bool done;
    private readonly List<string> checks = new List<string>();
    private readonly List<string> errors = new List<string>();

    public DefenseTurretsProbe(Map map) : base(map) { }

    public override void ExposeData()
    {
        base.ExposeData();
        Scribe_References.Look(ref safeTurret, "dt_safeTurret");
        Scribe_References.Look(ref wallTurret1, "dt_wallTurret1");
        Scribe_References.Look(ref watchtower2, "dt_watchtower2");
        Scribe_References.Look(ref watchtower3, "dt_watchtower3");
    }

    private static bool HasArg(string f) { return Environment.GetCommandLineArgs().Contains(f); }

    private void Assert(bool cond, string name, string detail)
    {
        checks.Add(name + "=" + cond + " (" + detail + ")");
        if (!cond) errors.Add(name + ": " + detail);
    }

    private static bool IsValidTexture(ThingDef def)
    {
        if (def == null) return false;
        if (def.uiIcon == null || def.uiIcon == BaseContent.BadTex) return false;
        if (def.graphic == null || def.graphic.MatSingle == null || def.graphic.MatSingle.mainTexture == null) return false;
        return def.graphic.MatSingle.mainTexture != BaseContent.BadTex;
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

    private static void SetDaylightHour(Map m, int targetHour)
    {
        int cur = GenLocalDate.HourOfDay(m);
        int delta = (targetHour - cur + 24) % 24;
        if (delta > 0)
            Find.TickManager.DebugSetTicksGame(Find.TickManager.TicksGame + delta * 2500);
    }

    public override void MapComponentTick()
    {
        if (done) return;
        tick++;
        stageTick++;

        if (HasArg("-tmm-defense-turrets-fresh"))
        {
            if (stage == 0 && tick == 10)
            {
                ThingDef safeDef = DefDatabase<ThingDef>.GetNamedSilentFail("TMM_Turret_SafeAutogun");
                ThingDef safeGunDef = DefDatabase<ThingDef>.GetNamedSilentFail("TMM_Gun_SafeAutogun");
                ThingDef wallDef = DefDatabase<ThingDef>.GetNamedSilentFail("TMM_Turret_WallMount");
                ThingDef wallGunDef = DefDatabase<ThingDef>.GetNamedSilentFail("TMM_Gun_WallMount");
                ThingDef wt2Def = DefDatabase<ThingDef>.GetNamedSilentFail("TMM_Watchtower_2Story");
                ThingDef wt3Def = DefDatabase<ThingDef>.GetNamedSilentFail("TMM_Watchtower_3Story");
                ResearchProjectDef resDef = DefDatabase<ResearchProjectDef>.GetNamedSilentFail("TMM_DefenseFortifications");

                Assert(safeDef != null && wallDef != null && wt2Def != null && wt3Def != null && resDef != null,
                    "AllDefenseDefsLoaded",
                    "safe=" + (safeDef != null) + ",wall=" + (wallDef != null) + ",wt2=" + (wt2Def != null) + ",wt3=" + (wt3Def != null) + ",res=" + (resDef != null));

                bool labelsRu = safeDef != null && safeDef.label.Contains("невзрывная") &&
                    wallDef != null && wallDef.label.Contains("настенная") &&
                    wt2Def != null && wt2Def.label.Contains("2 яруса") &&
                    wt3Def != null && wt3Def.label.Contains("3 яруса") &&
                    resDef != null && resDef.label.Contains("оборонительные");
                Assert(labelsRu, "RussianDefenseLabelsLoaded",
                    "safe=" + (safeDef != null ? safeDef.label : "null") + ",res=" + (resDef != null ? resDef.label : "null"));

                bool texOk = IsValidTexture(safeDef) && IsValidTexture(safeGunDef) &&
                    IsValidTexture(wallDef) && IsValidTexture(wallGunDef) &&
                    IsValidTexture(wt2Def) && IsValidTexture(wt3Def);
                Assert(texOk, "AllDefenseTexturesValid", "texOk=" + texOk);

                bool noExplosive = safeDef != null && wallDef != null &&
                    safeDef.GetCompProperties<CompProperties_Explosive>() == null &&
                    wallDef.GetCompProperties<CompProperties_Explosive>() == null;
                Assert(noExplosive, "TurretsHaveNoCompExplosive", "noExplosive=" + noExplosive);

                map.fogGrid.ClearAllFog();
                ClearRect(new CellRect(34, 40, 30, 28));
                map.weatherManager.TransitionTo(WeatherDefOf.Clear);
                SetDaylightHour(map, 12);

                foreach (Pawn col in map.mapPawns.FreeColonistsSpawned)
                    col.jobs.StartJob(JobMaker.MakeJob(JobDefOf.Wait, 60000), JobCondition.InterruptForced);

                // 1. Wall-mount placement checks.
                for (int x = 48; x <= 54; x++)
                {
                    Thing w = ThingMaker.MakeThing(ThingDefOf.Wall, ThingDefOf.BlocksGranite);
                    w.SetFaction(Faction.OfPlayer);
                    GenSpawn.Spawn(w, new IntVec3(x, 0, 50), map);
                }

                AcceptanceReport openAir = GenConstruct.CanPlaceBlueprintAt(wallDef, new IntVec3(45, 0, 45), Rot4.North, map);
                bool anyWallRotAccepted = false;
                Rot4 validWallRot = Rot4.North;
                foreach (Rot4 r in new[] { Rot4.North, Rot4.South, Rot4.East, Rot4.West })
                {
                    if (GenConstruct.CanPlaceBlueprintAt(wallDef, new IntVec3(50, 0, 49), r, map).Accepted)
                    {
                        anyWallRotAccepted = true;
                        validWallRot = r;
                        break;
                    }
                }
                Assert(!openAir.Accepted && anyWallRotAccepted, "WallMountRequiresAdjacentWall",
                    "openAir=" + openAir.Accepted + ",wallAccepted=" + anyWallRotAccepted + ",rot=" + validWallRot);
                wallRot = validWallRot;

                wallTurret1 = (Building_TurretGun)ThingMaker.MakeThing(wallDef);
                wallTurret1.SetFaction(Faction.OfPlayer);
                GenSpawn.Spawn(wallTurret1, new IntVec3(50, 0, 49), map, validWallRot);

                var wallTurret2 = (Building_TurretGun)ThingMaker.MakeThing(wallDef);
                wallTurret2.SetFaction(Faction.OfPlayer);
                GenSpawn.Spawn(wallTurret2, new IntVec3(51, 0, 49), map, validWallRot);
                Assert(wallTurret1.Spawned && wallTurret2.Spawned && new IntVec3(50, 0, 49).Standable(map),
                    "DenseWallMountPlacementStandable", "w1=" + wallTurret1.Spawned + ",w2=" + wallTurret2.Spawned);

                // 2. Non-explosive destruction check.
                Thing adjWall = ThingMaker.MakeThing(ThingDefOf.Wall, ThingDefOf.BlocksGranite);
                adjWall.SetFaction(Faction.OfPlayer);
                GenSpawn.Spawn(adjWall, new IntVec3(40, 0, 44), map);
                int adjWallHpBefore = adjWall.HitPoints;

                Pawn bystander = PawnGenerator.GeneratePawn(new PawnGenerationRequest(PawnKindDefOf.Colonist,
                    Faction.OfPlayer, forceGenerateNewPawn: true, canGeneratePawnRelations: false, fixedBiologicalAge: 30));
                GenSpawn.Spawn(bystander, new IntVec3(42, 0, 44), map);
                bystander.jobs.StartJob(JobMaker.MakeJob(JobDefOf.Wait, 60000), JobCondition.InterruptForced);
                float bystanderHealthBefore = bystander.health.summaryHealth.SummaryHealthPercent;

                Thing doomedTurret = ThingMaker.MakeThing(safeDef);
                doomedTurret.SetFaction(Faction.OfPlayer);
                GenSpawn.Spawn(doomedTurret, new IntVec3(41, 0, 44), map);
                doomedTurret.TakeDamage(new DamageInfo(DamageDefOf.Bullet, 5000f));
                Assert(doomedTurret.Destroyed && adjWall.HitPoints == adjWallHpBefore &&
                    Mathf.Approximately(bystander.health.summaryHealth.SummaryHealthPercent, bystanderHealthBefore),
                    "SafeTurretDestroysWithoutExplosion",
                    "destroyed=" + doomedTurret.Destroyed + ",wallHp=" + adjWall.HitPoints + "/" + adjWallHpBefore);

                // 3. Deconstruct refund check on wallTurret2.
                ThingDef empDef = DefDatabase<ThingDef>.GetNamed("TMM_Mod_EmpModule");
                Thing empForRefund = ThingMaker.MakeThing(empDef);
                GenSpawn.Spawn(empForRefund, new IntVec3(52, 0, 48), map);
                CompWeaponMods wmRefund = wallTurret2.GetComp<CompWeaponMods>();
                bool installedRefund = wmRefund != null && wmRefund.InstallMod(empForRefund);
                int beforeEmpCount = map.listerThings.ThingsOfDef(empDef).Count;
                wallTurret2.Destroy(DestroyMode.Deconstruct);
                int afterEmpCount = map.listerThings.ThingsOfDef(empDef).Count;
                Assert(installedRefund && afterEmpCount == beforeEmpCount + 1,
                    "DeconstructRefundsTurretMod",
                    "installed=" + installedRefund + ",empCount=" + beforeEmpCount + "->" + afterEmpCount);

                // 4. Spawn watchtowers 2 & 3 story.
                watchtower2 = (Building)ThingMaker.MakeThing(wt2Def);
                watchtower2.SetFaction(Faction.OfPlayer);
                GenSpawn.Spawn(watchtower2, new IntVec3(38, 0, 56), map);
                watchtower3 = (Building)ThingMaker.MakeThing(wt3Def);
                watchtower3.SetFaction(Faction.OfPlayer);
                GenSpawn.Spawn(watchtower3, new IntVec3(38, 0, 62), map);
                Assert(watchtower2.Spawned && watchtower3.Spawned, "WatchtowersSpawned",
                    "wt2=" + watchtower2.Spawned + ",wt3=" + watchtower3.Spawned);

                // 5. Powered safeTurret + EMP mod + hostile mechanoid.
                ThingDef powerDef = DefDatabase<ThingDef>.GetNamedSilentFail("VanometricPowerCell") ?? ThingDefOf.SolarGenerator;
                Thing powerGen = ThingMaker.MakeThing(powerDef);
                powerGen.SetFaction(Faction.OfPlayer);
                GenSpawn.Spawn(powerGen, new IntVec3(44, 0, 58), map);
                for (int z = 55; z <= 58; z++)
                {
                    Thing conduit = ThingMaker.MakeThing(ThingDefOf.PowerConduit);
                    conduit.SetFaction(Faction.OfPlayer);
                    GenSpawn.Spawn(conduit, new IntVec3(45, 0, z), map);
                }

                safeTurret = (Building_TurretGun)ThingMaker.MakeThing(safeDef);
                safeTurret.SetFaction(Faction.OfPlayer);
                GenSpawn.Spawn(safeTurret, new IntVec3(45, 0, 55), map);

                Thing empItem = ThingMaker.MakeThing(empDef);
                GenSpawn.Spawn(empItem, new IntVec3(46, 0, 55), map);
                CompWeaponMods safeMods = safeTurret.GetComp<CompWeaponMods>();
                bool empInstalled = safeMods != null && safeMods.InstallMod(empItem);
                string inspect = safeMods != null ? safeMods.CompInspectStringExtra() : "";
                Assert(empInstalled && empItem.Destroyed && safeMods.InstalledMods.Count == 1 && !string.IsNullOrEmpty(inspect),
                    "TurretEmpModInstalled", "installed=" + empInstalled + ",inspect=" + inspect);

                PawnKindDef mechKind = DefDatabase<PawnKindDef>.GetNamedSilentFail("Mech_Scyther") ??
                    DefDatabase<PawnKindDef>.AllDefsListForReading.FirstOrDefault(
                        k => k.RaceProps != null && k.RaceProps.IsMechanoid && k.combatPower > 0f);
                targetMech = PawnGenerator.GeneratePawn(new PawnGenerationRequest(mechKind,
                    Faction.OfMechanoids, forceGenerateNewPawn: true, canGeneratePawnRelations: false));
                GenSpawn.Spawn(targetMech, new IntVec3(55, 0, 55), map);
                targetMech.jobs.StartJob(JobMaker.MakeJob(JobDefOf.Wait, 60000), JobCondition.InterruptForced);

                Find.TickManager.CurTimeSpeed = TimeSpeed.Fast;
                stage = 1;
                stageTick = 0;
            }
            else if (stage == 1)
            {
                if (targetMech != null && targetMech.stances != null && targetMech.stances.stunner != null &&
                    targetMech.stances.stunner.Stunned)
                {
                    Assert(true, "TurretEmpModStunsMechanoid", "stunned=True");
                    targetMech.stances.CancelBusyStanceHard();
                    if (targetMech.Spawned) targetMech.DeSpawn();
                    targetMech.Destroy(DestroyMode.Vanish);
                    if (!targetMech.Discarded) targetMech.Discard(true);

                    // 6. Blocked-map and no-map deconstruction fallback to StoryPaymentLimbo.
                    StoryPaymentLimbo limbo = Find.World.GetComponent<StoryPaymentLimbo>();
                    ThingDef wallDef = DefDatabase<ThingDef>.GetNamed("TMM_Turret_WallMount");
                    ThingDef safeDef = DefDatabase<ThingDef>.GetNamed("TMM_Turret_SafeAutogun");
                    ThingDef empDef = DefDatabase<ThingDef>.GetNamed("TMM_Mod_EmpModule");
                    ThingDef silverDef = DefDatabase<ThingDef>.GetNamed("TMM_Mod_SilverEngraving");

                    var blockedTurret = (Building_TurretGun)ThingMaker.MakeThing(wallDef);
                    blockedTurret.SetFaction(Faction.OfPlayer);
                    GenSpawn.Spawn(blockedTurret, new IntVec3(53, 0, 49), map, wallRot);
                    Thing empBlocked = ThingMaker.MakeThing(empDef);
                    empBlocked.HitPoints = 42;
                    GenSpawn.Spawn(empBlocked, new IntVec3(53, 0, 48), map);
                    CompWeaponMods blockedMods = blockedTurret.GetComp<CompWeaponMods>();
                    bool blockedInstalled = blockedMods != null && blockedMods.InstallMod(empBlocked);

                    Thing failedManual = null;
                    int countBeforeBlocked = limbo != null ? limbo.HeldCount : -1;
                    int countAfterBlocked = -1;
                    try
                    {
                        CompWeaponMods.TestPlaceModOverride = delegate { return false; };
                        failedManual = blockedMods != null ? blockedMods.RemoveMod(0, map, blockedTurret.Position, null, false) : null;
                        Assert(blockedInstalled && failedManual == null && blockedMods.InstalledMods.Count == 1,
                            "BlockedRemoveWithoutLimboPreservesSlot",
                            "installed=" + blockedInstalled + ",slots=" + (blockedMods != null ? blockedMods.InstalledMods.Count : -1));
                        blockedTurret.Destroy(DestroyMode.Deconstruct);
                        countAfterBlocked = limbo != null ? limbo.HeldCount : -1;
                    }
                    finally
                    {
                        CompWeaponMods.TestPlaceModOverride = null;
                    }
                    Assert(blockedMods != null && blockedMods.InstalledMods.Count == 0 && countAfterBlocked == countBeforeBlocked + 1,
                        "BlockedDeconstructMovesModToLimbo",
                        "slots=" + (blockedMods != null ? blockedMods.InstalledMods.Count : -1) + ",held=" + countBeforeBlocked + "->" + countAfterBlocked);

                    var unspawnedTurret = (Building_TurretGun)ThingMaker.MakeThing(safeDef);
                    unspawnedTurret.SetFaction(Faction.OfPlayer);
                    Thing silverNoMap = ThingMaker.MakeThing(silverDef);
                    silverNoMap.HitPoints = 37;
                    GenSpawn.Spawn(silverNoMap, new IntVec3(47, 0, 55), map);
                    CompWeaponMods noMapMods = unspawnedTurret.GetComp<CompWeaponMods>();
                    bool noMapInstalled = noMapMods != null && noMapMods.InstallMod(silverNoMap);
                    int countBeforeNoMap = limbo != null ? limbo.HeldCount : -1;
                    unspawnedTurret.Destroy(DestroyMode.Deconstruct);
                    int countAfterNoMap = limbo != null ? limbo.HeldCount : -1;
                    Assert(noMapInstalled && noMapMods.InstalledMods.Count == 0 && countAfterNoMap == countBeforeNoMap + 1,
                        "NoMapDeconstructMovesModToLimbo",
                        "installed=" + noMapInstalled + ",slots=" + noMapMods.InstalledMods.Count + ",held=" + countBeforeNoMap + "->" + countAfterNoMap);

                    GameDataSaveLoader.SaveGame("TMM-DefenseTurrets");
                    Assert(File.Exists(GenFilePaths.FilePathForSavedGame("TMM-DefenseTurrets")), "SavedDefenseTurretsGame", "saved=True");
                    WriteReport("DefenseTurretsFreshProbe.json");
                    done = true;
                }
                else if (stageTick > 1800)
                {
                    var pwr = safeTurret != null ? safeTurret.GetComp<CompPowerTrader>() : null;
                    Assert(false, "FreshCombatTimeout",
                        "powerOn=" + (pwr != null && pwr.PowerOn) +
                        ",mechDead=" + (targetMech == null || targetMech.Dead) +
                        ",mechHp=" + (targetMech != null ? targetMech.health.summaryHealth.SummaryHealthPercent : -1f));
                    WriteReport("DefenseTurretsFreshProbe.json");
                    done = true;
                }
            }
        }
        else if (HasArg("-tmm-defense-turrets-reload"))
        {
            if (stage == 0 && tick == 10)
            {
                CompWeaponMods mods = safeTurret != null ? safeTurret.GetComp<CompWeaponMods>() : null;
                Assert(safeTurret != null && safeTurret.Spawned && mods != null && mods.InstalledMods.Count == 1 &&
                    mods.InstalledMods[0].modDefName == "TMM_Mod_EmpModule",
                    "ReloadPreservesTurretAndEmpMod",
                    "safe=" + (safeTurret != null && safeTurret.Spawned) + ",mods=" + (mods != null ? mods.InstalledMods.Count : -1));
                Assert(wallTurret1 != null && wallTurret1.Spawned && watchtower2 != null && watchtower2.Spawned &&
                    watchtower3 != null && watchtower3.Spawned,
                    "ReloadPreservesWallTurretAndWatchtowers",
                    "wall=" + (wallTurret1 != null && wallTurret1.Spawned) +
                    ",wt2=" + (watchtower2 != null && watchtower2.Spawned) +
                    ",wt3=" + (watchtower3 != null && watchtower3.Spawned));

                StoryPaymentLimbo limbo = Find.World.GetComponent<StoryPaymentLimbo>();
                int heldBeforeDrop = limbo != null ? limbo.HeldCount : -1;
                if (limbo != null)
                    limbo.TryDropAllHeldToMap(map, new IntVec3(46, 0, 56));
                int heldAfterDrop = limbo != null ? limbo.HeldCount : -1;
                ThingDef empDef = DefDatabase<ThingDef>.GetNamed("TMM_Mod_EmpModule");
                ThingDef silverDef = DefDatabase<ThingDef>.GetNamed("TMM_Mod_SilverEngraving");
                bool empRecovered = map.listerThings.ThingsOfDef(empDef).Any(t => t.Spawned && t.HitPoints == 42);
                bool silverRecovered = map.listerThings.ThingsOfDef(silverDef).Any(t => t.Spawned && t.HitPoints == 37);
                Assert(heldBeforeDrop == 2 && heldAfterDrop == 0 && empRecovered && silverRecovered,
                    "ReloadLimboRetainsAndDropsModsWithHitPoints",
                    "held=" + heldBeforeDrop + "->" + heldAfterDrop + ",emp42=" + empRecovered + ",silver37=" + silverRecovered);

                WriteReport("DefenseTurretsReloadProbe.json");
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
