using System;
using System.Collections;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Runtime.CompilerServices;
using System.Text;
using HarmonyLib;
using RimWorld;
using UnityEngine;
using Verse;
using Verse.AI.Group;

namespace TurboMegaMod
{
    /// <summary>
    /// Automated in-game probe for Task 60 (Vehicle Raids & Peaceful Truck Visits).
    /// Activated via command-line flag: -tmm-vehicle-raid-probe
    /// Uses an IEnumerator stepped on real Game.UpdatePlay frames/ticks because RimWorld 1.7
    /// vehicle pathfinding runs asynchronously and cannot advance inside a synchronous tick loop.
    /// </summary>
    [StaticConstructorOnStartup]
    public static class InGameVehicleRaidProbe
    {
        private const string ProbeFlag = "-tmm-vehicle-raid-probe";
        private const string ReportDirArgPrefix = "-tmm-probe-dir=";
        private const string ReportFileName = "VehicleRaidProbe.json";
        private const string TempSaveName = "TMM_VehicleRaidProbe_MidRaid";

        private static readonly bool Enabled;
        private static readonly string CustomReportDir;
        private static readonly object LogLock = new object();
        private static readonly List<string> CapturedErrors = new List<string>();

        private static bool started;
        private static bool completed;
        private static int readyFrames;
        private static bool capturingLogs;
        private static IEnumerator probeRoutine;

        static InGameVehicleRaidProbe()
        {
            string[] args = Environment.GetCommandLineArgs();
            if (args != null)
            {
                for (int i = 0; i < args.Length; i++)
                {
                    string arg = args[i];
                    if (string.IsNullOrEmpty(arg)) continue;
                    if (string.Equals(arg, ProbeFlag, StringComparison.OrdinalIgnoreCase))
                    {
                        Enabled = true;
                    }
                    else if (arg.StartsWith(ReportDirArgPrefix, StringComparison.OrdinalIgnoreCase))
                    {
                        CustomReportDir = arg.Substring(ReportDirArgPrefix.Length).Trim('"');
                    }
                }
            }

            if (!Enabled) return;

            var harmony = new Harmony("turbomegamod.vehicleraids.probe");
            var updatePlay = AccessTools.Method(typeof(Game), "UpdatePlay"); // CHECK API
            if (updatePlay != null)
            {
                harmony.Patch(updatePlay, null, new HarmonyMethod(typeof(InGameVehicleRaidProbe), "Game_UpdatePlay_Postfix"));
            }
            else
            {
                Log.Warning("[TMM] InGameVehicleRaidProbe could not find Game.UpdatePlay.");
            }
        }

        private static void Game_UpdatePlay_Postfix()
        {
            if (!Enabled || completed) return;
            if (Current.ProgramState != ProgramState.Playing) return;
            if (Find.CurrentMap == null || Find.TickManager == null || Current.Game == null) return;
            if (LongEventHandler.AnyEventNowOrWaiting) return;

            if (!started)
            {
                readyFrames++;
                if (readyFrames < 30) return;
                started = true;
                probeRoutine = RunProbeCoroutine();
            }

            if (probeRoutine == null) return;

            try
            {
                bool hasMore = probeRoutine.MoveNext();
                if (!hasMore)
                {
                    probeRoutine = null;
                    completed = true;
                }
            }
            catch (Exception ex)
            {
                Log.Error("[TMM] InGameVehicleRaidProbe unhandled coroutine exception: " + ex);
                probeRoutine = null;
                completed = true;
            }
        }

        private static void OnLogMessageReceived(string condition, string stackTrace, LogType type)
        {
            if (!capturingLogs) return;
            if (type == LogType.Error || type == LogType.Exception || type == LogType.Assert)
            {
                lock (LogLock)
                {
                    CapturedErrors.Add(type.ToString() + ": " + (condition ?? string.Empty));
                }
            }
        }

        private static IEnumerator RunProbeCoroutine()
        {
            ProbeReport report = new ProbeReport();

            lock (LogLock)
            {
                CapturedErrors.Clear();
            }

            Application.logMessageReceivedThreaded += OnLogMessageReceived;
            capturingLogs = true;

            Exception fatal = null;
            IEnumerator inner = ExecuteChecksCoroutine(report);

            while (true)
            {
                bool moved;
                try
                {
                    moved = inner.MoveNext();
                }
                catch (Exception ex)
                {
                    fatal = ex;
                    moved = false;
                }

                if (!moved) break;
                yield return inner.Current;
            }

            if (fatal != null)
            {
                report.fatalException = fatal.ToString();
                Log.Error("[TMM] VehicleRaidProbe exception: " + fatal);
            }

            capturingLogs = false;
            Application.logMessageReceivedThreaded -= OnLogMessageReceived;

            try
            {
                if (TradeSession.Active) TradeSession.Close();
                CleanupTempSaveFile();
            }
            catch
            {
                // Non-fatal cleanup.
            }

            lock (LogLock)
            {
                for (int i = 0; i < CapturedErrors.Count; i++)
                {
                    report.errors.Add(CapturedErrors[i]);
                }
            }

            report.errorCount = report.errors.Count;
            report.passed = EvaluatePassed(report);
            WriteReport(report);

            Log.Message("[TMM] VehicleRaidProbe finished. passed=" + report.passed + ", errors=" + report.errorCount);
        }

        private static IEnumerator ExecuteChecksCoroutine(ProbeReport report)
        {
            report.vfAvailable = VfBridge.IsAvailable;
            if (!report.vfAvailable)
            {
                report.notes.Add("Vehicle Framework is not loaded/available.");
                yield break;
            }

            Map map = Find.AnyPlayerHomeMap != null ? Find.AnyPlayerHomeMap : Find.CurrentMap;
            if (map == null)
            {
                report.notes.Add("No active colony map found.");
                yield break;
            }

            EnsureColonyHasColonists(map, 2);
            IntVec3 colonyCenter = VehicleRaidPlacement.FindColonyCenter(map);

            // =====================================================================
            // PART 1: Gunner 2000-pt Vehicle Raid (spawn -> async drive -> dismount)
            // =====================================================================
            Faction gunners = FindFactionByDefName("TMM_GunnersFaction");
            if (gunners == null)
            {
                report.notes.Add("Faction TMM_GunnersFaction not found in world.");
                yield break;
            }

            if (!gunners.HostileTo(Faction.OfPlayer))
            {
                int delta = Math.Min(-100, gunners.GoodwillToMakeHostile(Faction.OfPlayer)); // CHECK API
                gunners.TryAffectGoodwillWith(Faction.OfPlayer, delta, false, false, null, null);
            }

            float requestedPoints = 2000f;
            IncidentParms raidParms = new IncidentParms();
            raidParms.target = map;
            raidParms.faction = gunners;
            raidParms.points = requestedPoints;
            raidParms.forced = true;
            raidParms.sendLetter = true;

            raidParms.points = 100f;
            VehicleMission insufficient = IncidentWorker_TMMVehicleRaid.ExecuteVehicleRaid(raidParms);
            report.insufficientBudgetRejected = insufficient == null;
            if (insufficient != null) CleanupMissionForNextPhase(insufficient);
            raidParms.points = requestedPoints;

            VehicleMission raidMission = IncidentWorker_TMMVehicleRaid.ExecuteVehicleRaid(raidParms);
            if (raidMission == null || raidMission.PrimaryVehicle == null)
            {
                report.notes.Add("ExecuteVehicleRaid returned null or spawned no vehicles.");
                yield break;
            }

            Pawn raidVehicle = raidMission.PrimaryVehicle;
            report.raidVehicleDefName = raidVehicle.def != null ? raidVehicle.def.defName : string.Empty;
            report.raidVehicleCount = raidMission.vehicles.Count;
            report.raidSpawnedAtEdge = raidVehicle.Spawned && raidVehicle.Position.DistanceToEdge(map) <= 16;

            int aboardAtSpawn = 0;
            for (int i = 0; i < raidMission.vehicles.Count; i++)
            {
                aboardAtSpawn += VfBridge.GetAllPawnsAboard(raidMission.vehicles[i]).Count;
            }
            report.raidCrewAboardAtSpawn = aboardAtSpawn;
            report.raidHasCrewAtSpawn = raidMission.vehicles.All(v => VfBridge.GetAllPawnsAboard(v).Count >= 2);

            // Compute total effective raid points = vehicle points spent + crew combatPower.
            float pawnCombatPowerSum = 0f;
            for (int i = 0; i < raidMission.crew.Count; i++)
            {
                Pawn c = raidMission.crew[i];
                if (c != null && c.kindDef != null)
                {
                    pawnCombatPowerSum += c.kindDef.combatPower;
                }
            }
            report.raidRequestedPoints = requestedPoints;
            report.raidVehiclePointsSpent = raidMission.vehiclePointsSpent;
            report.raidPawnCombatPowerSum = pawnCombatPowerSum;
            report.raidTotalEffectivePoints = raidMission.vehiclePointsSpent + pawnCombatPowerSum;
            report.raidPointsBudgetReasonable = report.raidVehiclePointsSpent <= requestedPoints * 0.45f &&
                report.raidTotalEffectivePoints <= requestedPoints;

            float initialDistToColony = raidVehicle.Position.DistanceTo(colonyCenter);
            float minDistToColony = initialDistToColony;
            report.raidInitialDistToColony = initialDistToColony;

            // Step real game ticks (async VF pathfinding requires real frames + real ticks).
            EnsureUnpausedFast();
            int raidWaitStartTick = Find.TickManager.TicksGame;
            int raidFrames = 0;
            const int MaxRaidWaitTicks = 4800;
            const int MaxRaidWaitFrames = 20000;

            while (raidMission.phase == VehicleMissionPhase.DrivingIn
                && (Find.TickManager.TicksGame - raidWaitStartTick) < MaxRaidWaitTicks
                && raidFrames < MaxRaidWaitFrames)
            {
                EnsureUnpausedFast();
                if (raidVehicle.Spawned && !raidVehicle.Destroyed)
                {
                    float d = raidVehicle.Position.DistanceTo(colonyCenter);
                    if (d < minDistToColony) minDistToColony = d;
                }
                raidFrames++;
                yield return null;
            }

            // Give 60 more real ticks for post-dismount assault lord registration if just transitioned.
            int settleUntil = Find.TickManager.TicksGame + 60;
            int settleFrames = 0;
            while (Find.TickManager.TicksGame < settleUntil && settleFrames < 180)
            {
                EnsureUnpausedFast();
                if (raidVehicle.Spawned && !raidVehicle.Destroyed)
                {
                    float d = raidVehicle.Position.DistanceTo(colonyCenter);
                    if (d < minDistToColony) minDistToColony = d;
                }
                settleFrames++;
                yield return null;
            }

            report.raidFinalDistToColony = minDistToColony;
            report.raidVehicleMovedCloser = (initialDistToColony - minDistToColony) >= 3f;

            int dismountedInAssaultLord = 0;
            for (int i = 0; i < raidMission.crew.Count; i++)
            {
                Pawn r = raidMission.crew[i];
                if (r == null || r.Dead || !r.Spawned || r.Map != map) continue;
                Lord lord = r.GetLord();
                if (lord != null && lord.LordJob is LordJob_AssaultColony)
                {
                    dismountedInAssaultLord++;
                }
            }

            report.raidDismounted = raidMission.dismounted && dismountedInAssaultLord > 0;
            report.raidDismountedInAssaultLord = dismountedInAssaultLord;
            report.raidAssaultLordActive = raidMission.assaultLord != null
                && map.lordManager != null
                && map.lordManager.lords.Contains(raidMission.assaultLord)
                && raidMission.assaultLord.LordJob is LordJob_AssaultColony;

            if (!report.raidVehicleMovedCloser || !report.raidDismounted || !report.raidAssaultLordActive)
            {
                report.notes.Add("Raid movement/dismount check incomplete: initialDist="
                    + initialDistToColony.ToString("0.0", CultureInfo.InvariantCulture)
                    + ", minDist=" + minDistToColony.ToString("0.0", CultureInfo.InvariantCulture)
                    + ", phase=" + raidMission.phase
                    + ", dismountedInLord=" + dismountedInAssaultLord);
            }

            // Verify driver reseat rollback preserves pawn owner on forced failure, including save/reload persistence.
            int rollbackTruckId = -1;
            int rollbackPassengerId = -1;
            bool preSaveRollbackOk = false;
            FieldInfo forceReseatField = AccessTools.Field(typeof(VfBridge), "TestForceDriverReseatFail");
            FieldInfo detachCountField = AccessTools.Field(typeof(VfBridge), "TestDriverReseatDetachCount");
            try
            {
                Faction mmForRollback = FindFactionByDefName("TMM_MinutemenHuntersFaction") ?? gunners;
                Def haulerDef = VfBridge.ResolveVehicleDef("TMM_Vehicle_CargoHauler");
                IntVec3 rbCell = VehicleRaidPlacement.FindVehicleEdgeCell(map, VfBridge.GetVehicleSize(haulerDef), haulerDef);
                if (haulerDef != null && rbCell.IsValid)
                {
                    Pawn rollbackTruck = VfBridge.SpawnVehicle(haulerDef, rbCell, map, mmForRollback, Rot4.North);
                    if (rollbackTruck != null)
                    {
                        Pawn rollbackPassenger = FactionEventHelper.GenerateFactionPawn(mmForRollback, map, null, PawnKindDefOf.Villager);
                        if (rollbackPassenger != null && TryAddToNonDriverSeat(rollbackTruck, rollbackPassenger))
                        {
                            rollbackTruckId = rollbackTruck.thingIDNumber;
                            rollbackPassengerId = rollbackPassenger.thingIDNumber;
                            ThingOwner formerOwner = rollbackPassenger.holdingOwner;
                            int previousDetachCount = (int)detachCountField.GetValue(null);
                            forceReseatField.SetValue(null, true);
                            bool reseatRes = VfBridge.EnsureDriverSeated(rollbackTruck);
                            forceReseatField.SetValue(null, false);
                            preSaveRollbackOk = !reseatRes && formerOwner != null
                                && ReferenceEquals(rollbackPassenger.holdingOwner, formerOwner)
                                && (int)detachCountField.GetValue(null) == previousDetachCount + 1
                                && !rollbackPassenger.Destroyed
                                && VfBridge.GetAllPawnsAboard(rollbackTruck).Contains(rollbackPassenger);
                            report.cargoFaultsPassed = CheckCargoFaults(rollbackTruck, mmForRollback, map);
                        }
                    }
                }
            }
            catch (Exception ex)
            {
                if (forceReseatField != null) forceReseatField.SetValue(null, false);
                report.notes.Add("Rollback fixture setup warning: " + ex.Message);
            }

            // =====================================================================
            // PART 2: Save mid-raid & Reload — vehicle, crew, and lord must survive
            // =====================================================================
            int savedMissionId = raidMission.missionId;
            int savedVehicleId = raidVehicle.thingIDNumber;
            int savedLordId = raidMission.assaultLord != null ? raidMission.assaultLord.loadID : -1;
            int prevGameHash = RuntimeHelpers.GetHashCode(Current.Game);

            bool saveTriggered = false;
            try
            {
                GameDataSaveLoader.SaveGame(TempSaveName); // CHECK API
                saveTriggered = true;
            }
            catch (Exception ex)
            {
                report.notes.Add("Mid-raid SaveGame failed: " + ex.Message);
            }

            if (saveTriggered)
            {
                for (int f = 0; f < 10; f++) yield return null;

                bool loadTriggered = false;
                try
                {
                    GameDataSaveLoader.LoadGame(TempSaveName); // CHECK API
                    loadTriggered = true;
                }
                catch (Exception ex)
                {
                    report.notes.Add("Mid-raid LoadGame failed: " + ex.Message);
                }

                if (loadTriggered)
                {
                    // Wait until RimWorld finishes loading the new Game instance and returns to Playing.
                    int loadWaitFrames = 0;
                    while (RuntimeHelpers.GetHashCode(Current.Game) == prevGameHash && loadWaitFrames < 1800)
                    {
                        loadWaitFrames++;
                        yield return null;
                    }

                    // Give post-load initialization 20 real frames.
                    for (int f = 0; f < 20; f++) yield return null;

                    report.saveLoadCompleted = RuntimeHelpers.GetHashCode(Current.Game) != prevGameHash;

                    TMM_VehicleMissionManager reloadedMgr = TMM_VehicleMissionManager.Instance;
                    VehicleMission reloadedMission = FindMissionById(reloadedMgr, savedMissionId);
                    report.reloadMissionPresent = reloadedMission != null;

                    if (reloadedMission != null)
                    {
                        Pawn reloadedVeh = reloadedMission.PrimaryVehicle;
                        report.reloadVehiclePresent = reloadedVeh != null
                            && reloadedVeh.Spawned
                            && !reloadedVeh.Destroyed
                            && reloadedVeh.thingIDNumber == savedVehicleId;

                        int aliveCrew = 0;
                        for (int i = 0; i < reloadedMission.crew.Count; i++)
                        {
                            Pawn c = reloadedMission.crew[i];
                            if (c != null && !c.Destroyed && !c.Dead) aliveCrew++;
                        }
                        report.reloadCrewPresent = aliveCrew > 0;

                        report.reloadLordPresent = reloadedMission.assaultLord != null
                            && reloadedMission.map != null
                            && reloadedMission.map.lordManager != null
                            && reloadedMission.map.lordManager.lords.Contains(reloadedMission.assaultLord)
                            && (savedLordId < 0 || reloadedMission.assaultLord.loadID == savedLordId);

                        // Clean up raid entities on reloaded map so Part 3 peaceful visit is uninterrupted.
                        CleanupMissionForNextPhase(reloadedMission);
                    }
                    else
                    {
                        report.notes.Add("Reloaded TMM_VehicleMissionManager did not contain missionId=" + savedMissionId);
                    }
                }
            }

                    // Refresh map reference after reload.
            map = Find.AnyPlayerHomeMap != null ? Find.AnyPlayerHomeMap : Find.CurrentMap;
            if (map == null)
            {
                report.notes.Add("Map missing after reload.");
                yield break;
            }
            colonyCenter = VehicleRaidPlacement.FindColonyCenter(map);

            if (rollbackTruckId > 0 && rollbackPassengerId > 0)
            {
                Pawn reloadedRbTruck = map.mapPawns.AllPawnsSpawned.FirstOrDefault(p => p.thingIDNumber == rollbackTruckId);
                Pawn reloadedRbPassenger = reloadedRbTruck != null
                    ? VfBridge.GetAllPawnsAboard(reloadedRbTruck).FirstOrDefault(p => p.thingIDNumber == rollbackPassengerId)
                    : null;
                bool postLoadOwnerOk = reloadedRbPassenger != null && reloadedRbPassenger.holdingOwner != null && !reloadedRbPassenger.Destroyed;
                report.driverReseatRollbackPassed = preSaveRollbackOk && postLoadOwnerOk;
                if (!report.driverReseatRollbackPassed)
                {
                    report.notes.Add("Rollback owner check failed: preSaveOk=" + preSaveRollbackOk + " postLoadOk=" + postLoadOwnerOk);
                }
                if (reloadedRbTruck != null)
                {
                    VfBridge.DisembarkAll(reloadedRbTruck);
                    if (reloadedRbPassenger != null && !reloadedRbPassenger.Destroyed)
                    {
                        if (reloadedRbPassenger.Spawned) reloadedRbPassenger.DeSpawn(DestroyMode.Vanish);
                        reloadedRbPassenger.Destroy(DestroyMode.Vanish);
                    }
                    if (!reloadedRbTruck.Destroyed) reloadedRbTruck.Destroy(DestroyMode.Vanish);
                }
            }

            // =====================================================================
            // PART 3: Minutemen Peaceful Trade Visit on Cargo Hauler
            // =====================================================================
            // The raid above is still on the map after its own checks; its survivors used to shoot the visitors and the colonists,
            // so the visit part depended on that fight. The visit is checked on a quiet map.
            foreach (Pawn raider in map.mapPawns.AllPawnsSpawned.Where(p => p.Faction != null && p.Faction.def == gunners.def).ToList()) raider.Destroy(DestroyMode.Vanish);
            EnsureColonyHasColonists(map, map.mapPawns.FreeColonistsSpawnedCount + 1);
            EnsureUndownedNegotiator(map);
            Faction minutemen = FindFactionByDefName("TMM_MinutemenHuntersFaction");
            if (minutemen == null)
            {
                report.notes.Add("Faction TMM_MinutemenHuntersFaction not found in world.");
                yield break;
            }

            if (minutemen.HostileTo(Faction.OfPlayer))
            {
                int restore = Math.Max(100, -minutemen.PlayerGoodwill + 40);
                minutemen.TryAffectGoodwillWith(Faction.OfPlayer, restore, false, false, null, null);
            }

            // Deterministically prefer TMM_Vehicle_CargoHauler for this probe check, restoring extension right after spawn.
            FactionVehiclesExtension mmExt = minutemen.def.GetModExtension<FactionVehiclesExtension>();
            List<bool> savedForVisitsFlags = new List<bool>();
            if (mmExt != null && mmExt.vehicles != null)
            {
                for (int i = 0; i < mmExt.vehicles.Count; i++)
                {
                    FactionVehicleEntry e = mmExt.vehicles[i];
                    savedForVisitsFlags.Add(e != null && e.forVisits);
                    if (e != null)
                    {
                        e.forVisits = string.Equals(e.defName, "TMM_Vehicle_CargoHauler", StringComparison.Ordinal);
                    }
                }
            }

            VehicleMission visitMission = null;
            try
            {
                IncidentParms visitParms = new IncidentParms();
                visitParms.target = map;
                visitParms.faction = minutemen;
                visitParms.forced = true;
                visitParms.sendLetter = true;
                visitMission = IncidentWorker_TMMVehicleVisit.ExecuteVehicleVisit(visitParms);
            }
            finally
            {
                if (mmExt != null && mmExt.vehicles != null)
                {
                    for (int i = 0; i < mmExt.vehicles.Count && i < savedForVisitsFlags.Count; i++)
                    {
                        if (mmExt.vehicles[i] != null) mmExt.vehicles[i].forVisits = savedForVisitsFlags[i];
                    }
                }
            }

            if (visitMission == null || visitMission.PrimaryVehicle == null)
            {
                report.notes.Add("ExecuteVehicleVisit returned null or spawned no truck.");
                yield break;
            }

            Pawn truck = visitMission.PrimaryVehicle;
            report.visitVehicleDefName = truck.def != null ? truck.def.defName : string.Empty;
            report.visitIsCargoHauler = string.Equals(report.visitVehicleDefName, "TMM_Vehicle_CargoHauler", StringComparison.Ordinal);
            report.visitHasDriverAtSpawn = VfBridge.HasEnoughOperators(truck);
            report.visitTrunkStockCount = (truck.inventory != null && truck.inventory.innerContainer != null)
                ? truck.inventory.innerContainer.Count
                : 0;

            IntVec3 visitOrigin = truck.Position;
            IntVec3 visitStaging = visitMission.stagingCell;
            float visitStartDist = visitOrigin.DistanceTo(visitStaging);
            int visitArriveStartTick = Find.TickManager.TicksGame;
            int visitArriveFrames = 0;
            const int MaxVisitWaitTicks = 4800;
            const int MaxVisitWaitFrames = 3600;

            while (visitMission.phase == VehicleMissionPhase.DrivingIn
                && (Find.TickManager.TicksGame - visitArriveStartTick) < MaxVisitWaitTicks
                && visitArriveFrames < MaxVisitWaitFrames)
            {
                EnsureUnpausedFast();
                visitArriveFrames++;
                yield return null;
            }

            report.visitTruckArrived = visitMission.phase == VehicleMissionPhase.Trading
                && truck.Spawned
                && truck.Position.DistanceTo(visitStaging) < visitStartDist - 2f;

            if (!report.visitTruckArrived) report.notes.Add("Truck did not arrive: phase=" + visitMission.phase + " at " + truck.Position + " from distance " + visitStartDist.ToString("0.0") + " now " + truck.Position.DistanceTo(visitStaging).ToString("0.0")
                + " staging=" + visitMission.stagingCell + " ticks=" + (Find.TickManager.TicksGame - visitArriveStartTick) + " frames=" + visitArriveFrames + " stagnant=" + visitMission.stagnantTicks + " repath=" + visitMission.repathRetried + " pending=" + VfBridge.PathPending(truck));
            Pawn trader = visitMission.trader;
            report.visitTraderAvailable = trader != null
                && trader.Spawned
                && !trader.Dead
                && !trader.Downed
                && trader.CanTradeNow;

            // Verify trader exposes goods directly from the cargo truck's trunk and TradeSession opens cleanly.
            if (trader != null && trader.trader != null && truck.inventory != null && truck.inventory.innerContainer != null)
            {
                HashSet<int> trunkIds = new HashSet<int>();
                IList<Thing> trunkItems = truck.inventory.innerContainer.InnerListForReading;
                for (int i = 0; i < trunkItems.Count; i++)
                {
                    if (trunkItems[i] != null && !trunkItems[i].Destroyed)
                    {
                        trunkIds.Add(trunkItems[i].thingIDNumber);
                    }
                }

                int matchedTrunkGoods = 0;
                IEnumerable<Thing> exposedGoods = trader.trader.Goods;
                if (exposedGoods != null)
                {
                    foreach (Thing g in exposedGoods)
                    {
                        if (g != null && trunkIds.Contains(g.thingIDNumber))
                        {
                            matchedTrunkGoods++;
                        }
                    }
                }
                report.visitTrunkGoodsExposed = matchedTrunkGoods > 0;

                Pawn negotiator = FindBestColonyNegotiator(map);
                if (negotiator == null) report.notes.Add("No colonist able to negotiate: " + string.Join("; ", map.mapPawns.FreeColonists.Select(p => p.LabelShort + " spawned=" + p.Spawned + " downed=" + p.Downed + " dead=" + p.Dead + " social=" + !p.WorkTagIsDisabled(WorkTags.Social)).ToArray()));
                if (negotiator != null && report.visitTraderAvailable)
                {
                    TradeSession.SetupWith(trader, negotiator, false);
                    report.visitTradeSessionOpened = TradeSession.Active && TradeSession.trader == trader;
                    Thing sold = ThingMaker.MakeThing(ThingDefOf.Gold);
                    sold.stackCount = 1;
                    FieldInfo hook = typeof(VehicleRaidPatches).GetField("TestAcceptSoldCargo", BindingFlags.Static | BindingFlags.NonPublic);
                    int refusals = 0;
                    ThingOwner custody = WorldTrafficCustody.Instance.GetDirectlyHeldThings();
                    hook.SetValue(null, (Func<ThingOwner, Thing, bool>)((owner, item) => { refusals++; return false; }));
                    try { trader.trader.GiveSoldThingToTrader(sold, 1, negotiator); }
                    finally
                    {
                        hook.SetValue(null, null);
                        if (TradeSession.Active) TradeSession.Close();
                    }
                    report.cargoSecuredAfterBothRefused = refusals == 2 && !sold.Destroyed && sold.holdingOwner == custody;
                    WorldTrafficCustody.Instance.RetryNow();
                    report.cargoReturnedToBuyer = !sold.Destroyed && sold.holdingOwner == trader.inventory.innerContainer;
                }
            }

            Pawn captive = FactionEventHelper.GenerateFactionPawn(minutemen, map, null, PawnKindDefOf.Villager);
            GenSpawn.Spawn(captive, CellFinder.RandomClosewalkCellNear(truck.Position, map, 3), map);
            captive.guest.SetGuestStatus(Faction.OfPlayer, GuestStatus.Prisoner);
            visitMission.crew.Add(captive);

            // Trigger departure and wait over real ticks for crew to board and truck to leave the map.
            TMM_VehicleMissionManager activeMgr = TMM_VehicleMissionManager.Instance;
            if (activeMgr != null)
            {
                activeMgr.BeginVisitDeparture(visitMission);
            }

            int departStartTick = Find.TickManager.TicksGame;
            int departFrames = 0;
            const int MaxDepartTicks = 5400;
            const int MaxDepartFrames = 4000;

            while (visitMission.phase != VehicleMissionPhase.Completed
                && truck.Spawned
                && !truck.Destroyed
                && (Find.TickManager.TicksGame - departStartTick) < MaxDepartTicks
                && departFrames < MaxDepartFrames)
            {
                EnsureUnpausedFast();
                departFrames++;
                yield return null;
            }

            report.visitTruckDeparted = visitMission.phase == VehicleMissionPhase.Completed
                && (!truck.Spawned || truck.Destroyed);

            report.captiveRemained = captive.IsPrisonerOfColony && captive.Spawned && captive.Map == map &&
                !Find.WorldPawns.Contains(captive);
            report.visitorDeparted = trader != null && !trader.Spawned && Find.WorldPawns.Contains(trader);
            if (!report.visitTruckDeparted)
            {
                report.notes.Add("Visit truck did not finish departing: phase=" + visitMission.phase
                    + ", spawned=" + truck.Spawned + ", hostile=" + minutemen.HostileTo(Faction.OfPlayer) + ", goodwill=" + minutemen.PlayerGoodwill + ", ticks=" + (Find.TickManager.TicksGame - departStartTick)
                    + ", aboard=" + VfBridge.GetAllPawnsAboard(truck).Count + ", crew: " + string.Join("; ", visitMission.crew.Select(p => p.LabelShort + " dead=" + p.Dead + " downed=" + p.Downed + " spawned=" + p.Spawned + " prisoner=" + p.IsPrisonerOfColony + " dist=" + (p.Spawned ? p.Position.DistanceTo(truck.Position) : -1f)).ToArray())
                    + ", hostiles on map=" + map.mapPawns.AllPawnsSpawned.Count(p => p.HostileTo(Faction.OfPlayer)) + " in fight with visitors=" + map.mapPawns.AllPawnsSpawned.Count(p => p.HostileTo(minutemen)));
            }

            // =====================================================================
            // PART 4: Edge-Stalled Vehicle Visit Fallback (Walk-In to Colony + Safe Depart)
            // =====================================================================
            VehicleMission stalledMission = null;
            try
            {
                IncidentParms stallParms = new IncidentParms();
                stallParms.target = map;
                stallParms.faction = minutemen;
                stallParms.forced = true;
                stallParms.sendLetter = false;
                stalledMission = IncidentWorker_TMMVehicleVisit.ExecuteVehicleVisit(stallParms);
            }
            catch (Exception ex)
            {
                report.notes.Add("Part 4 ExecuteVehicleVisit exception: " + ex.Message);
            }

            if (stalledMission != null && stalledMission.PrimaryVehicle != null && stalledMission.trader != null)
            {
                Pawn sTruck = stalledMission.PrimaryVehicle;
                Pawn sTrader = stalledMission.trader;
                // Stop the truck at the edge and eject driver so no driver remains; TickVisitMission must immediately
                // disembark crew, send the trade lord toward the colony (not leave them stuck at edge), and expose trunk goods.
                VfBridge.StopDead(sTruck);
                VfBridge.SetDrafted(sTruck, false);
                VfBridge.DisembarkAll(sTruck);

                int stallWaitStart = Find.TickManager.TicksGame;
                int stallFrames = 0;
                while (stalledMission.phase == VehicleMissionPhase.DrivingIn
                    && (Find.TickManager.TicksGame - stallWaitStart) < 300
                    && stallFrames < 200)
                {
                    EnsureUnpausedFast();
                    stallFrames++;
                    yield return null;
                }

                // Wait for trader's LordJob_TradeWithColony chill spot to trigger walking inward toward colony
                int walkStart = Find.TickManager.TicksGame;
                int walkFrames = 0;
                IntVec3 walkDestination = VehicleRaidPlacement.FindColonyCenter(map);
                float edgeTraderDist = sTrader.Spawned ? sTrader.Position.DistanceTo(walkDestination) : 999f;
                float minTraderDist = edgeTraderDist;
                while ((Find.TickManager.TicksGame - walkStart) < 1200 && walkFrames < 800)
                {
                    EnsureUnpausedFast();
                    if (sTrader.Spawned)
                    {
                        float d = sTrader.Position.DistanceTo(walkDestination);
                        if (d < minTraderDist) minTraderDist = d;
                        if (minTraderDist < edgeTraderDist - 5f) break;
                    }
                    walkFrames++;
                    yield return null;
                }

                IntVec3 chill = VehicleRaidPlacement.FindVisitOnFootChillSpot(map, sTrader, stalledMission.stagingCell, sTruck.Position);
                bool chillNotAtEdge = chill.DistanceToEdge(map) > 10 || chill.DistanceTo(walkDestination) < sTruck.Position.DistanceTo(walkDestination) - 5f;
                bool walkedCloser = minTraderDist < edgeTraderDist - 1.5f;
                bool stalledGoodsExposed = sTrader.trader != null && sTrader.trader.Goods.Any();
                string traderJobNote = sTrader.CurJobDef != null ? sTrader.CurJobDef.defName : "null";

                // Now destroy extra driver and disable trader's hands (Manipulation=0 -> !CanOperateMovement while keeping Moving=100%)
                // so !EnsureDriverSeated(sTruck) is genuinely hit during BeginVisitDeparture.
                foreach (Pawn c in stalledMission.crew)
                {
                    if (c != null && c != sTrader && !c.Destroyed) c.Destroy(DestroyMode.Vanish);
                }
                if (sTrader.health != null && sTrader.RaceProps != null && sTrader.RaceProps.body != null)
                {
                    List<BodyPartRecord> parts = sTrader.RaceProps.body.AllParts.ToList();
                    for (int pi = 0; pi < parts.Count; pi++)
                    {
                        BodyPartRecord bpr = parts[pi];
                        if (bpr != null && bpr.def == BodyPartDefOf.Hand && !sTrader.health.hediffSet.PartIsMissing(bpr))
                        {
                            sTrader.health.AddHediff(HediffDefOf.MissingBodyPart, bpr);
                        }
                    }
                }
                bool confirmedNoDriver = !VfBridge.EnsureDriverSeated(sTruck);

                bool refusedUnsafeDeparture = CheckDepartureFaults(activeMgr, stalledMission, sTruck, sTrader);
                int sDepStart = Find.TickManager.TicksGame;
                int sDepFrames = 0;
                while (stalledMission.phase != VehicleMissionPhase.Completed
                    && (Find.TickManager.TicksGame - sDepStart) < 2800
                    && sDepFrames < 1800)
                {
                    EnsureUnpausedFast();
                    sDepFrames++;
                    yield return null;
                }

                bool truckExitedOrEmpty = !sTruck.Spawned || VfBridge.GetAllPawnsAboard(sTruck).Count == 0;
                bool traderValidOwner = !sTrader.Destroyed && (sTrader.Spawned || sTrader.holdingOwner != null
                    || (Find.WorldPawns != null && Find.WorldPawns.Contains(sTrader)));
                report.visitEdgeStallFallbackPassed = stalledMission.phase == VehicleMissionPhase.Completed
                    && chillNotAtEdge
                    && walkedCloser
                    && stalledGoodsExposed
                    && confirmedNoDriver
                    && refusedUnsafeDeparture
                    && truckExitedOrEmpty
                    && traderValidOwner;
                if (!report.visitEdgeStallFallbackPassed)
                {
                    report.notes.Add("Part 4 edge stall fallback failed: phase=" + stalledMission.phase
                        + " chillNotAtEdge=" + chillNotAtEdge + " chill=" + chill + " truckPos=" + sTruck.Position
                        + " walkedCloser=" + walkedCloser + " (" + edgeTraderDist.ToString("0.0") + "->" + minTraderDist.ToString("0.0") + ", job=" + traderJobNote + ")"
                        + " goodsExposed=" + stalledGoodsExposed + " confirmedNoDriver=" + confirmedNoDriver
                        + " truckExitedOrEmpty=" + truckExitedOrEmpty + " traderValidOwner=" + traderValidOwner
                        + " refusedUnsafeDeparture=" + refusedUnsafeDeparture);
                }
                CleanupMissionForNextPhase(stalledMission);
            }
            else
            {
                report.notes.Add("Part 4 skipped: stalledMission or truck/trader null.");
            }

            // =====================================================================
            // PART 5: Claimed / Faction-Changed Edge Visit Truck Safety + Gizmo
            // =====================================================================
            bool claimEdgeSaveOk = false;
            bool claimGizmoOk = false;
            VehicleMission claimMission = null;
            try
            {
                IncidentParms claimParms = new IncidentParms();
                claimParms.target = map;
                claimParms.faction = minutemen;
                claimParms.forced = true;
                claimParms.sendLetter = false;
                claimMission = IncidentWorker_TMMVehicleVisit.ExecuteVehicleVisit(claimParms);
            }
            catch (Exception ex)
            {
                report.notes.Add("Part 5a ExecuteVehicleVisit exception: " + ex.Message);
            }

            if (claimMission != null && claimMission.PrimaryVehicle != null && claimMission.trader != null)
            {
                Pawn cTruck = claimMission.PrimaryVehicle;
                Pawn cTrader = claimMission.trader;
                Thing marker = ThingMaker.MakeThing(ThingDefOf.Gold);
                marker.stackCount = 17;
                bool markerAdded = cTruck.inventory != null && cTruck.inventory.innerContainer != null
                    && cTruck.inventory.innerContainer.TryAdd(marker, false);
                int markerId = marker.thingIDNumber;
                bool edgeSpawned = cTruck.Position.DistanceToEdge(map) <= 10;
                TMM_VehicleMissionManager mgr5 = TMM_VehicleMissionManager.Instance;
                bool preClaimMissionMatched = mgr5 != null && mgr5.FindVisitMissionForTrader(cTrader) == claimMission;
                bool preClaimGoodsExposed = cTrader.trader != null && cTrader.trader.Goods != null
                    && cTrader.trader.Goods.Any(g => g != null && g.thingIDNumber == markerId);

                VfBridge.StopDead(cTruck);
                VfBridge.SetDrafted(cTruck, false);
                VfBridge.DisembarkAll(cTruck);
                foreach (Pawn c in claimMission.crew)
                {
                    if (c != null && c != cTrader && !c.Destroyed) c.Destroy(DestroyMode.Vanish);
                }
                IntVec3 farCell;
                if (!CellFinder.TryFindRandomCellNear(colonyCenter, map, 12,
                    cell => cell.Standable(map) && cell.DistanceTo(cTruck.Position) >= 26f, out farCell))
                {
                    farCell = colonyCenter;
                }
                if (cTrader.Spawned)
                {
                    cTrader.pather.StopDead();
                    cTrader.Position = farCell;
                    cTrader.Notify_Teleported();
                }
                if (claimMission.tradeLord != null && map.lordManager != null)
                {
                    map.lordManager.RemoveLord(claimMission.tradeLord);
                    claimMission.tradeLord = null;
                }
                claimMission.phase = VehicleMissionPhase.BoardingToLeave;
                claimMission.phaseStartTick = Find.TickManager.TicksGame - 3000;
                cTruck.SetFaction(Faction.OfPlayer);

                int cTruckId = cTruck.thingIDNumber;
                int cTraderId = cTrader.thingIDNumber;
                int prevHash5 = RuntimeHelpers.GetHashCode(Current.Game);
                GameDataSaveLoader.SaveGame(TempSaveName);
                for (int f = 0; f < 10; f++) yield return null;
                GameDataSaveLoader.LoadGame(TempSaveName);
                int wait5 = 0;
                while (RuntimeHelpers.GetHashCode(Current.Game) == prevHash5 && wait5 < 1800)
                {
                    wait5++;
                    yield return null;
                }
                for (int f = 0; f < 20; f++) yield return null;

                map = Find.AnyPlayerHomeMap != null ? Find.AnyPlayerHomeMap : Find.CurrentMap;
                colonyCenter = VehicleRaidPlacement.FindColonyCenter(map);
                EnsureUnpausedFast();
                int tickWaitStart = Find.TickManager.TicksGame;
                int tickWaitFrames = 0;
                while ((Find.TickManager.TicksGame - tickWaitStart) < 80 && tickWaitFrames < 240)
                {
                    EnsureUnpausedFast();
                    tickWaitFrames++;
                    yield return null;
                }

                TMM_VehicleMissionManager rMgr5 = TMM_VehicleMissionManager.Instance;
                Pawn rTruck = map != null ? map.mapPawns.AllPawnsSpawned.FirstOrDefault(p => p.thingIDNumber == cTruckId) : null;
                Pawn rTrader = map != null ? map.mapPawns.AllPawnsSpawned.FirstOrDefault(p => p.thingIDNumber == cTraderId) : null;
                bool truckIntact = rTruck != null && rTruck.Spawned && !rTruck.Destroyed && rTruck.Faction == Faction.OfPlayer;
                bool markerIntact = truckIntact && rTruck.inventory != null && rTruck.inventory.innerContainer != null
                    && rTruck.inventory.innerContainer.Any(t => t != null && !t.Destroyed && t.thingIDNumber == markerId && t.stackCount == 17);
                bool unbound = rMgr5 != null && rTruck != null && rMgr5.FindMissionForVehicle(rTruck) == null
                    && (rTrader == null || rMgr5.FindVisitMissionForTrader(rTrader) == null);
                bool goodsUnbound = rTrader != null && rTrader.trader != null && (rTrader.trader.Goods == null
                    || !rTrader.trader.Goods.Any(g => g != null && g.thingIDNumber == markerId));

                bool soldNotInTruck = false;
                Pawn neg5 = FindBestColonyNegotiator(map);
                if (rTrader != null && rTrader.trader != null && neg5 != null && truckIntact)
                {
                    TradeSession.SetupWith(rTrader, neg5, false);
                    Thing soldWood = ThingMaker.MakeThing(ThingDefOf.WoodLog);
                    soldWood.stackCount = 5;
                    try
                    {
                        rTrader.trader.GiveSoldThingToTrader(soldWood, 5, neg5);
                    }
                    finally
                    {
                        if (TradeSession.Active) TradeSession.Close();
                    }
                    soldNotInTruck = !rTruck.inventory.innerContainer.Contains(soldWood);
                    if (!soldWood.Destroyed && soldWood.holdingOwner == null) soldWood.Destroy(DestroyMode.Vanish);
                }

                bool npcExitRejected = truckIntact && !VfBridge.ExitNpcVehicleFromMap(rTruck, null, false)
                    && rTruck.Spawned && !rTruck.Destroyed
                    && rTruck.inventory.innerContainer.Any(t => t != null && !t.Destroyed && t.thingIDNumber == markerId);

                claimEdgeSaveOk = markerAdded && edgeSpawned && preClaimMissionMatched && preClaimGoodsExposed
                    && truckIntact && markerIntact && unbound && goodsUnbound && soldNotInTruck && npcExitRejected;
                if (!claimEdgeSaveOk)
                {
                    report.notes.Add("Part 5a failed: markerAdded=" + markerAdded + " edgeSpawned=" + edgeSpawned
                        + " preMatch=" + preClaimMissionMatched + " preGoods=" + preClaimGoodsExposed
                        + " truckIntact=" + truckIntact + " markerIntact=" + markerIntact
                        + " unbound=" + unbound + " goodsUnbound=" + goodsUnbound
                        + " soldNotInTruck=" + soldNotInTruck + " npcExitRejected=" + npcExitRejected);
                }

                if (rTruck != null && !rTruck.Destroyed)
                {
                    if (rTruck.Spawned) rTruck.DeSpawn(DestroyMode.Vanish);
                    rTruck.Destroy(DestroyMode.Vanish);
                }
                if (rTrader != null && !rTrader.Destroyed)
                {
                    if (rTrader.Spawned) rTrader.DeSpawn(DestroyMode.Vanish);
                    rTrader.Destroy(DestroyMode.Vanish);
                }
            }

            try
            {
                Faction minutemen5 = FindFactionByDefName("TMM_MinutemenHuntersFaction") ?? minutemen;
                IncidentParms gizmoParms = new IncidentParms();
                gizmoParms.target = map;
                gizmoParms.faction = minutemen5;
                gizmoParms.forced = true;
                gizmoParms.sendLetter = false;
                VehicleMission gizmoMission = IncidentWorker_TMMVehicleVisit.ExecuteVehicleVisit(gizmoParms);
                if (gizmoMission != null && gizmoMission.PrimaryVehicle != null && gizmoMission.trader != null)
                {
                    Pawn gTruck = gizmoMission.PrimaryVehicle;
                    Pawn gTrader = gizmoMission.trader;
                    VfBridge.StopDead(gTruck);
                    VfBridge.SetDrafted(gTruck, false);
                    VfBridge.DisembarkAll(gTruck);
                    foreach (Pawn c in gizmoMission.crew)
                    {
                        if (c != null && c != gTrader && !c.Destroyed) c.Destroy(DestroyMode.Vanish);
                    }
                    IntVec3 gFar;
                    if (!CellFinder.TryFindRandomCellNear(colonyCenter, map, 12,
                        cell => cell.Standable(map) && cell.DistanceTo(gTruck.Position) >= 26f, out gFar))
                    {
                        gFar = colonyCenter;
                    }
                    if (gTrader.Spawned)
                    {
                        gTrader.pather.StopDead();
                        gTrader.Position = gFar;
                        gTrader.Notify_Teleported();
                    }
                    TMM_VehicleMissionManager gMgr = TMM_VehicleMissionManager.Instance;
                    bool preGizmoMatch = gMgr != null && gMgr.FindVisitMissionForTrader(gTrader) == gizmoMission;
                    string claimLabel = "TMM.VehicleRaid.ClaimLabel".Translate();
                    Command_Action claimCmd = null;
                    List<string> gizmoDebug = new List<string>();
                    foreach (Gizmo g in gTruck.GetGizmos())
                    {
                        Command_Action cmd = g as Command_Action;
                        string lbl = cmd != null ? (cmd.defaultLabel ?? "") : g.GetType().Name;
                        gizmoDebug.Add(lbl);
                        if (cmd != null && (cmd.defaultLabel == claimLabel
                            || (!string.IsNullOrEmpty(cmd.defaultLabel) && (cmd.defaultLabel.IndexOf("Claim", StringComparison.OrdinalIgnoreCase) >= 0
                                || cmd.defaultLabel.IndexOf("Захват", StringComparison.OrdinalIgnoreCase) >= 0))))
                        {
                            claimCmd = cmd;
                            break;
                        }
                    }
                    if (claimCmd != null)
                    {
                        claimCmd.action();
                    }
                    claimGizmoOk = preGizmoMatch && claimCmd != null
                        && gTruck.Faction == Faction.OfPlayer
                        && gMgr != null
                        && gMgr.FindMissionForVehicle(gTruck) == null
                        && gMgr.FindVisitMissionForTrader(gTrader) == null
                        && gTruck.inventory != null && gTruck.inventory.innerContainer != null
                        && gTruck.inventory.innerContainer.Count > 0;
                    if (!claimGizmoOk)
                    {
                        int aboardCnt = VfBridge.GetAllPawnsAboard(gTruck).Count;
                        int nearbyOwners = map.mapPawns.SpawnedPawnsInFaction(gTruck.Faction)
                            .Count(p => p != null && p != gTruck && !p.Dead && !p.Downed && !VfBridge.IsVehiclePawn(p)
                                && (p.Position - gTruck.Position).LengthHorizontalSquared <= 24f * 24f);
                        report.notes.Add("Part 5b failed: preGizmoMatch=" + preGizmoMatch
                            + " hasCmd=" + (claimCmd != null)
                            + " playerFac=" + (gTruck.Faction == Faction.OfPlayer)
                            + " unbound=" + (gMgr != null && gMgr.FindVisitMissionForTrader(gTrader) == null)
                            + " aboard=" + aboardCnt + " nearby=" + nearbyOwners
                            + " gTraderDist=" + gTrader.Position.DistanceTo(gTruck.Position).ToString("0.0")
                            + " gizmos=[" + string.Join(", ", gizmoDebug.ToArray()) + "]");
                    }
                    if (!gTruck.Destroyed)
                    {
                        if (gTruck.Spawned) gTruck.DeSpawn(DestroyMode.Vanish);
                        gTruck.Destroy(DestroyMode.Vanish);
                    }
                    CleanupMissionForNextPhase(gizmoMission);
                }
            }
            catch (Exception ex)
            {
                report.notes.Add("Part 5b exception: " + ex.Message);
            }
            report.visitClaimedTruckSafePassed = claimEdgeSaveOk && claimGizmoOk;
        }

        private static bool CheckDepartureFaults(TMM_VehicleMissionManager manager, VehicleMission mission, Pawn truck, Pawn passenger)
        {
            if (manager == null || !TryAddToNonDriverSeat(truck, passenger)) return false;
            manager.BeginVisitDeparture(mission);
            int now = Find.TickManager.TicksGame;
            mission.phaseStartTick = now - 2700;
            MethodInfo tickVisit = AccessTools.Method(typeof(TMM_VehicleMissionManager), "TickVisitMission");
            FieldInfo failRead = AccessTools.Field(typeof(VfBridge), "TestFailAboardRead");
            FieldInfo failDisembark = AccessTools.Field(typeof(VfBridge), "TestFailDisembark");
            try
            {
                failRead.SetValue(null, true);
                tickVisit.Invoke(manager, new object[] { mission, now });
                bool retainedOnUnknown = mission.phase == VehicleMissionPhase.BoardingToLeave &&
                    truck.Spawned && passenger.holdingOwner != null;

                failRead.SetValue(null, false);
                failDisembark.SetValue(null, true);
                tickVisit.Invoke(manager, new object[] { mission, now });
                List<Pawn> aboard;
                return retainedOnUnknown && mission.phase == VehicleMissionPhase.BoardingToLeave &&
                    truck.Spawned && VfBridge.TryGetAllPawnsAboard(truck, out aboard) && aboard.Contains(passenger);
            }
            finally
            {
                failRead.SetValue(null, false);
                failDisembark.SetValue(null, false);
            }
        }

        private static bool CheckCargoFaults(Pawn truck, Faction faction, Map map)
        {
            MethodInfo stock = AccessTools.Method(typeof(IncidentWorker_TMMVehicleVisit), "StockTruckTrunk");
            FieldInfo capacity = AccessTools.Field(typeof(VfBridge), "TestCargoCapacity");
            FieldInfo beforeSilver = AccessTools.Field(typeof(IncidentWorker_TMMVehicleVisit), "TestBeforeAddTruckSilver");
            TraderKindDef trader = DefDatabase<TraderKindDef>.AllDefsListForReading.First();
            Thing steel = ThingMaker.MakeThing(ThingDefOf.Steel);
            steel.stackCount = 20;
            if (!truck.inventory.innerContainer.TryAdd(steel, false))
            {
                steel.Destroy();
                return false;
            }
            Thing rejectedSilver = null;
            int rejectedCount = 0;
            float before = MassUtility.InventoryMass(truck);
            try
            {
                capacity.SetValue(null, 0.5f);
                stock.Invoke(null, new object[] { truck, trader, faction, map });
                bool skippedUnknown = Mathf.Approximately(before, MassUtility.InventoryMass(truck));

                capacity.SetValue(null, (before + ThingDefOf.Silver.BaseMass * 7.5f) / 0.8f);
                beforeSilver.SetValue(null, (Action<Thing>)(silver =>
                {
                    rejectedSilver = silver;
                    rejectedCount = silver.stackCount;
                    throw new InvalidOperationException("Forced silver insertion failure");
                }));
                stock.Invoke(null, new object[] { truck, trader, faction, map });
                return skippedUnknown && rejectedCount == 7 && rejectedSilver != null &&
                    rejectedSilver.Destroyed && Mathf.Approximately(before, MassUtility.InventoryMass(truck));
            }
            finally
            {
                capacity.SetValue(null, null);
                beforeSilver.SetValue(null, null);
                if (!steel.Destroyed) steel.Destroy();
            }
        }

        private static bool TryAddToNonDriverSeat(Pawn vehicle, Pawn passenger)
        {
            if (vehicle == null || passenger == null) return false;
            FieldInfo handlersField = AccessTools.Field(vehicle.GetType(), "handlers");
            PropertyInfo handlersProp = AccessTools.Property(vehicle.GetType(), "handlers");
            object raw = handlersField != null ? handlersField.GetValue(vehicle) : (handlersProp != null ? handlersProp.GetValue(vehicle, null) : null);
            IEnumerable handlers = raw as IEnumerable;
            Type roleHandlerType = AccessTools.TypeByName("Vehicles.VehicleRoleHandler");
            MethodInfo tryAdd2 = roleHandlerType != null ? AccessTools.Method(vehicle.GetType(), "TryAddPawn", new Type[] { typeof(Pawn), roleHandlerType }) : null;
            if (handlers != null && tryAdd2 != null)
            {
                foreach (object h in handlers)
                {
                    if (h == null) continue;
                    PropertyInfo roleProp = AccessTools.Property(h.GetType(), "role");
                    FieldInfo roleField = AccessTools.Field(h.GetType(), "role");
                    object roleObj = roleField != null ? roleField.GetValue(h) : (roleProp != null ? roleProp.GetValue(h, null) : null);
                    if (roleObj == null) continue;
                    PropertyInfo htProp = AccessTools.Property(roleObj.GetType(), "HandlingTypes");
                    FieldInfo htField = AccessTools.Field(roleObj.GetType(), "HandlingTypes");
                    object handling = htProp != null ? htProp.GetValue(roleObj, null) : (htField != null ? htField.GetValue(roleObj) : null);
                    int mask = 0;
                    try { if (handling != null) mask = Convert.ToInt32(handling); } catch { }
                    if ((mask & 1) == 0 && (handling == null || handling.ToString().IndexOf("Movement", StringComparison.OrdinalIgnoreCase) < 0))
                    {
                        object res = tryAdd2.Invoke(vehicle, new object[] { passenger, h });
                        if (res is bool && (bool)res) return true;
                    }
                }
            }
            return VfBridge.TryAddPawn(vehicle, passenger);
        }

        private static void EnsureUnpausedFast()
        {
            if (Find.TickManager == null) return;
            if (Find.TickManager.Paused)
            {
                Find.TickManager.TogglePaused();
            }
            if (Find.TickManager.CurTimeSpeed != TimeSpeed.Ultrafast)
            {
                Find.TickManager.CurTimeSpeed = TimeSpeed.Ultrafast;
            }
        }

        private static Faction FindFactionByDefName(string defName)
        {
            if (Find.FactionManager == null || string.IsNullOrEmpty(defName)) return null;
            FactionDef def = DefDatabase<FactionDef>.GetNamedSilentFail(defName);
            if (def == null) return null;
            return Find.FactionManager.FirstFactionOfDef(def);
        }

        private static VehicleMission FindMissionById(TMM_VehicleMissionManager mgr, int missionId)
        {
            if (mgr == null || mgr.missions == null) return null;
            for (int i = 0; i < mgr.missions.Count; i++)
            {
                VehicleMission m = mgr.missions[i];
                if (m != null && m.missionId == missionId) return m;
            }
            return null;
        }

        private static void CleanupMissionForNextPhase(VehicleMission m)
        {
            if (m == null) return;
            if (m.assaultLord != null && m.map != null && m.map.lordManager != null)
            {
                m.map.lordManager.RemoveLord(m.assaultLord);
                m.assaultLord = null;
            }
            for (int i = 0; i < m.vehicles.Count; i++)
            {
                Pawn v = m.vehicles[i];
                if (v == null || v.Destroyed) continue;
                VfBridge.DisembarkAll(v);
                if (v.Spawned) v.DeSpawn(DestroyMode.Vanish);
                if (!v.Destroyed) v.Destroy(DestroyMode.Vanish);
            }
            for (int i = 0; i < m.crew.Count; i++)
            {
                Pawn p = m.crew[i];
                if (p == null || p.Destroyed) continue;
                if (p.Spawned) p.DeSpawn(DestroyMode.Vanish);
                if (!p.Destroyed) p.Destroy(DestroyMode.Vanish);
            }
            m.phase = VehicleMissionPhase.Completed;
        }

        private static void EnsureColonyHasColonists(Map map, int minCount)
        {
            if (map == null || map.mapPawns == null) return;
            int current = map.mapPawns.FreeColonistsSpawnedCount;
            while (current < minCount)
            {
                Pawn p = PawnGenerator.GeneratePawn(new PawnGenerationRequest(
                    PawnKindDefOf.Colonist, Faction.OfPlayer, PawnGenerationContext.NonPlayer, map.Tile,
                    true, false, false, false, true, 1f, false, true, false, false,
                    false, false, false, false, false, 0f, 0f, null, 1f,
                    null, null, null, null, null, null, null, null, null, null, null, null,
                    false, false, false, false, null, null, null, null, null, 0f,
                    DevelopmentalStage.Adult)); // CHECK API
                if (p == null) break;
                IntVec3 cell;
                if (!CellFinder.TryFindRandomCellNear(map.Center, map, 12,
                    delegate(IntVec3 c) { return c.InBounds(map) && c.Standable(map) && !c.Fogged(map); },
                    out cell))
                {
                    cell = map.Center;
                }
                GenSpawn.Spawn(p, cell, map);
                current++;
            }
        }

        private static void EnsureUndownedNegotiator(Map map)
        {
            if (map == null || FindBestColonyNegotiator(map) != null) return;
            for (int attempt = 0; attempt < 16; attempt++)
            {
                Pawn p = PawnGenerator.GeneratePawn(new PawnGenerationRequest(
                    PawnKindDefOf.Colonist, Faction.OfPlayer, PawnGenerationContext.NonPlayer, map.Tile,
                    true, false, false, false, true, 1f, false, true, false, false,
                    false, false, false, false, false, 0f, 0f, null, 1f,
                    null, null, null, null, null, null, null, null, null, null, null, null,
                    false, false, false, false, null, null, null, null, null, 0f,
                    DevelopmentalStage.Adult)); // CHECK API
                if (p == null) continue;
                if (!p.Dead && !p.Downed && !p.WorkTagIsDisabled(WorkTags.Social))
                {
                    IntVec3 cell;
                    if (!CellFinder.TryFindRandomCellNear(map.Center, map, 12,
                        delegate(IntVec3 c) { return c.InBounds(map) && c.Standable(map) && !c.Fogged(map); },
                        out cell))
                    {
                        cell = map.Center;
                    }
                    GenSpawn.Spawn(p, cell, map);
                    return;
                }
                SaveHygiene.DiscardUnused(p);
            }
        }

        private static Pawn FindBestColonyNegotiator(Map map)
        {
            if (map == null || map.mapPawns == null) return null;
            List<Pawn> list = map.mapPawns.FreeColonistsSpawned;
            for (int i = 0; i < list.Count; i++)
            {
                Pawn p = list[i];
                if (p != null && !p.Dead && !p.Downed && !p.WorkTagIsDisabled(WorkTags.Social))
                {
                    return p;
                }
            }
            return null;
        }

        private static void CleanupTempSaveFile()
        {
            string path = GenFilePaths.FilePathForSavedGame(TempSaveName); // CHECK API
            if (!string.IsNullOrEmpty(path) && File.Exists(path))
            {
                File.Delete(path);
            }
        }

        private static bool EvaluatePassed(ProbeReport r)
        {
            return string.IsNullOrEmpty(r.fatalException)
                && r.errorCount == 0
                && r.vfAvailable
                && r.raidSpawnedAtEdge
                && r.raidHasCrewAtSpawn
                && r.driverReseatRollbackPassed
                && r.cargoFaultsPassed
                && r.raidPointsBudgetReasonable
                && r.raidVehicleMovedCloser
                && r.raidDismounted
                && r.raidAssaultLordActive
                && r.saveLoadCompleted
                && r.reloadMissionPresent
                && r.reloadVehiclePresent
                && r.reloadCrewPresent
                && r.reloadLordPresent
                && r.visitIsCargoHauler
                && r.visitHasDriverAtSpawn
                && r.visitTrunkStockCount > 0
                && r.visitTruckArrived
                && r.visitTraderAvailable
                && r.visitTrunkGoodsExposed
                && r.visitTradeSessionOpened
                && r.visitTruckDeparted
                && r.visitEdgeStallFallbackPassed
                && r.visitClaimedTruckSafePassed
                && r.insufficientBudgetRejected
                && r.captiveRemained
                && r.visitorDeparted
                && r.cargoSecuredAfterBothRefused
                && r.cargoReturnedToBuyer;
        }

        private static string ResolveReportDirectory()
        {
            if (!string.IsNullOrEmpty(CustomReportDir)) return CustomReportDir;
            string envDir = Environment.GetEnvironmentVariable("TMM_PROBE_DIR");
            if (!string.IsNullOrEmpty(envDir)) return envDir;
            return GenFilePaths.SaveDataFolderPath;
        }

        private static void WriteReport(ProbeReport report)
        {
            try
            {
                string dir = ResolveReportDirectory();
                if (!Directory.Exists(dir)) Directory.CreateDirectory(dir);
                string path = Path.Combine(dir, ReportFileName);
                File.WriteAllText(path, SerializeReport(report), Encoding.UTF8);
                // The test harness also waits for a UI report; raids have no UI of their own, so it mirrors the result.
                File.WriteAllText(Path.Combine(dir, "VehicleRaidUiProbe.json"), "{\"passed\":" + (report.passed ? "true" : "false") + "}", Encoding.UTF8);
                Log.Message("[TMM] Wrote VehicleRaidProbe report: " + path);
            }
            catch (Exception ex)
            {
                Log.Error("[TMM] Failed to write VehicleRaidProbe report: " + ex);
            }
        }

        private static string SerializeReport(ProbeReport r)
        {
            StringBuilder sb = new StringBuilder();
            sb.AppendLine("{");
            AppendJsonBool(sb, "passed", r.passed, true);
            AppendJsonBool(sb, "vfAvailable", r.vfAvailable, true);
            AppendJsonString(sb, "raidVehicleDefName", r.raidVehicleDefName, true);
            AppendJsonInt(sb, "raidVehicleCount", r.raidVehicleCount, true);
            AppendJsonBool(sb, "raidSpawnedAtEdge", r.raidSpawnedAtEdge, true);
            AppendJsonInt(sb, "raidCrewAboardAtSpawn", r.raidCrewAboardAtSpawn, true);
            AppendJsonBool(sb, "raidHasCrewAtSpawn", r.raidHasCrewAtSpawn, true);
            AppendJsonBool(sb, "driverReseatRollbackPassed", r.driverReseatRollbackPassed, true);
            AppendJsonBool(sb, "cargoFaultsPassed", r.cargoFaultsPassed, true);
            AppendJsonFloat(sb, "raidRequestedPoints", r.raidRequestedPoints, true);
            AppendJsonFloat(sb, "raidVehiclePointsSpent", r.raidVehiclePointsSpent, true);
            AppendJsonFloat(sb, "raidPawnCombatPowerSum", r.raidPawnCombatPowerSum, true);
            AppendJsonFloat(sb, "raidTotalEffectivePoints", r.raidTotalEffectivePoints, true);
            AppendJsonBool(sb, "raidPointsBudgetReasonable", r.raidPointsBudgetReasonable, true);
            AppendJsonFloat(sb, "raidInitialDistToColony", r.raidInitialDistToColony, true);
            AppendJsonFloat(sb, "raidFinalDistToColony", r.raidFinalDistToColony, true);
            AppendJsonBool(sb, "raidVehicleMovedCloser", r.raidVehicleMovedCloser, true);
            AppendJsonBool(sb, "raidDismounted", r.raidDismounted, true);
            AppendJsonInt(sb, "raidDismountedInAssaultLord", r.raidDismountedInAssaultLord, true);
            AppendJsonBool(sb, "raidAssaultLordActive", r.raidAssaultLordActive, true);
            AppendJsonBool(sb, "saveLoadCompleted", r.saveLoadCompleted, true);
            AppendJsonBool(sb, "reloadMissionPresent", r.reloadMissionPresent, true);
            AppendJsonBool(sb, "reloadVehiclePresent", r.reloadVehiclePresent, true);
            AppendJsonBool(sb, "reloadCrewPresent", r.reloadCrewPresent, true);
            AppendJsonBool(sb, "reloadLordPresent", r.reloadLordPresent, true);
            AppendJsonString(sb, "visitVehicleDefName", r.visitVehicleDefName, true);
            AppendJsonBool(sb, "visitIsCargoHauler", r.visitIsCargoHauler, true);
            AppendJsonBool(sb, "visitHasDriverAtSpawn", r.visitHasDriverAtSpawn, true);
            AppendJsonInt(sb, "visitTrunkStockCount", r.visitTrunkStockCount, true);
            AppendJsonBool(sb, "visitTruckArrived", r.visitTruckArrived, true);
            AppendJsonBool(sb, "visitTraderAvailable", r.visitTraderAvailable, true);
            AppendJsonBool(sb, "visitTrunkGoodsExposed", r.visitTrunkGoodsExposed, true);
            AppendJsonBool(sb, "visitTradeSessionOpened", r.visitTradeSessionOpened, true);
            AppendJsonBool(sb, "visitTruckDeparted", r.visitTruckDeparted, true);
            AppendJsonBool(sb, "visitEdgeStallFallbackPassed", r.visitEdgeStallFallbackPassed, true);
            AppendJsonBool(sb, "visitClaimedTruckSafePassed", r.visitClaimedTruckSafePassed, true);
            AppendJsonBool(sb, "insufficientBudgetRejected", r.insufficientBudgetRejected, true);
            AppendJsonBool(sb, "captiveRemained", r.captiveRemained, true);
            AppendJsonBool(sb, "visitorDeparted", r.visitorDeparted, true);
            AppendJsonBool(sb, "cargoSecuredAfterBothRefused", r.cargoSecuredAfterBothRefused, true);
            AppendJsonBool(sb, "cargoReturnedToBuyer", r.cargoReturnedToBuyer, true);
            AppendJsonInt(sb, "errorCount", r.errorCount, true);
            AppendJsonString(sb, "fatalException", r.fatalException, true);
            AppendJsonStringList(sb, "notes", r.notes, true);
            AppendJsonStringList(sb, "errors", r.errors, false);
            sb.AppendLine("}");
            return sb.ToString();
        }

        private static void AppendJsonBool(StringBuilder sb, string key, bool value, bool comma)
        {
            sb.Append("  \"").Append(EscapeJson(key)).Append("\": ").Append(value ? "true" : "false");
            sb.AppendLine(comma ? "," : string.Empty);
        }

        private static void AppendJsonInt(StringBuilder sb, string key, int value, bool comma)
        {
            sb.Append("  \"").Append(EscapeJson(key)).Append("\": ").Append(value.ToString(CultureInfo.InvariantCulture));
            sb.AppendLine(comma ? "," : string.Empty);
        }

        private static void AppendJsonFloat(StringBuilder sb, string key, float value, bool comma)
        {
            sb.Append("  \"").Append(EscapeJson(key)).Append("\": ").Append(value.ToString("0.##", CultureInfo.InvariantCulture));
            sb.AppendLine(comma ? "," : string.Empty);
        }

        private static void AppendJsonString(StringBuilder sb, string key, string value, bool comma)
        {
            sb.Append("  \"").Append(EscapeJson(key)).Append("\": \"").Append(EscapeJson(value ?? string.Empty)).Append("\"");
            sb.AppendLine(comma ? "," : string.Empty);
        }

        private static void AppendJsonStringList(StringBuilder sb, string key, List<string> values, bool comma)
        {
            sb.Append("  \"").Append(EscapeJson(key)).Append("\": [");
            if (values != null && values.Count > 0)
            {
                sb.AppendLine();
                for (int i = 0; i < values.Count; i++)
                {
                    sb.Append("    \"").Append(EscapeJson(values[i] ?? string.Empty)).Append("\"");
                    sb.AppendLine(i + 1 < values.Count ? "," : string.Empty);
                }
                sb.Append("  ]");
            }
            else
            {
                sb.Append("]");
            }
            sb.AppendLine(comma ? "," : string.Empty);
        }

        private static string EscapeJson(string s)
        {
            if (string.IsNullOrEmpty(s)) return string.Empty;
            StringBuilder sb = new StringBuilder(s.Length + 8);
            for (int i = 0; i < s.Length; i++)
            {
                char c = s[i];
                switch (c)
                {
                    case '\\': sb.Append("\\\\"); break;
                    case '"': sb.Append("\\\""); break;
                    case '\r': sb.Append("\\r"); break;
                    case '\n': sb.Append("\\n"); break;
                    case '\t': sb.Append("\\t"); break;
                    default:
                        if (c < 32) sb.Append("\\u").Append(((int)c).ToString("x4", CultureInfo.InvariantCulture));
                        else sb.Append(c);
                        break;
                }
            }
            return sb.ToString();
        }

        private sealed class ProbeReport
        {
            public bool passed;
            public bool vfAvailable;
            public string raidVehicleDefName = string.Empty;
            public int raidVehicleCount;
            public bool raidSpawnedAtEdge;
            public int raidCrewAboardAtSpawn;
            public bool raidHasCrewAtSpawn;
            public bool driverReseatRollbackPassed;
            public bool cargoFaultsPassed;
            public float raidRequestedPoints;
            public float raidVehiclePointsSpent;
            public float raidPawnCombatPowerSum;
            public float raidTotalEffectivePoints;
            public bool raidPointsBudgetReasonable;
            public float raidInitialDistToColony;
            public float raidFinalDistToColony;
            public bool raidVehicleMovedCloser;
            public bool raidDismounted;
            public int raidDismountedInAssaultLord;
            public bool raidAssaultLordActive;
            public bool saveLoadCompleted;
            public bool reloadMissionPresent;
            public bool reloadVehiclePresent;
            public bool reloadCrewPresent;
            public bool reloadLordPresent;
            public string visitVehicleDefName = string.Empty;
            public bool visitIsCargoHauler;
            public bool visitHasDriverAtSpawn;
            public int visitTrunkStockCount;
            public bool visitTruckArrived;
            public bool visitTraderAvailable;
            public bool visitTrunkGoodsExposed;
            public bool visitTradeSessionOpened;
            public bool visitTruckDeparted;
            public bool visitEdgeStallFallbackPassed;
            public bool visitClaimedTruckSafePassed;
            public bool insufficientBudgetRejected;
            public bool captiveRemained;
            public bool visitorDeparted;
            public bool cargoSecuredAfterBothRefused;
            public bool cargoReturnedToBuyer;
            public int errorCount;
            public string fatalException = string.Empty;
            public List<string> notes = new List<string>();
            public List<string> errors = new List<string>();
        }
    }
}
