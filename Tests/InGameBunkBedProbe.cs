using System;
using System.Collections.Generic;
using System.IO;
using HarmonyLib;
using RimWorld;
using Verse;
using Verse.AI;

namespace TurboMegaMod
{
    [StaticConstructorOnStartup]
    public static class InGameBunkBedProbe
    {
        private const string Phase1Flag = "-tmm-bunk-bed-probe-phase1";
        private const string LegacyPhase1Flag = "-tmm-bunk-bed-probe";
        private const string Phase2Flag = "-tmm-bunk-bed-probe-phase2";
        private const string SaveName = "TMM_BunkBedProbeSave";

        private static readonly int Mode; // 0 = off, 1 = phase1, 2 = phase2
        private static bool phase1SetupDone;
        private static bool phase2TriggeredLoad;
        private static bool completed;
        private static int readyFrames;
        private static int sleepTicks;

        private static Building_BunkBed mainBunk;
        private static Building_BunkBed upperOnlyBunk;
        private static Building_Bed controlBed;
        private static Pawn p1;
        private static Pawn p2;
        private static Pawn p3;
        private static readonly List<string> lines = new List<string>();
        private static bool allOk = true;

        static InGameBunkBedProbe()
        {
            string[] args = Environment.GetCommandLineArgs();
            if (args != null)
            {
                for (int i = 0; i < args.Length; i++)
                {
                    if (string.Equals(args[i], Phase1Flag, StringComparison.OrdinalIgnoreCase)
                        || string.Equals(args[i], LegacyPhase1Flag, StringComparison.OrdinalIgnoreCase))
                    {
                        Mode = 1;
                    }
                    else if (string.Equals(args[i], Phase2Flag, StringComparison.OrdinalIgnoreCase))
                    {
                        Mode = 2;
                    }
                }
            }
            if (Mode == 0) return;

            var harmony = new Harmony("colonyproject.integrated.bunkbed.probe");
            var updatePlay = AccessTools.Method(typeof(Game), "UpdatePlay");
            if (updatePlay != null)
            {
                harmony.Patch(updatePlay, postfix: new HarmonyMethod(typeof(InGameBunkBedProbe), "Game_UpdatePlay_Postfix"));
            }

            if (Mode == 2)
            {
                var rootEntryUpdate = AccessTools.Method(typeof(Root_Entry), "Update");
                if (rootEntryUpdate != null)
                {
                    harmony.Patch(rootEntryUpdate, postfix: new HarmonyMethod(typeof(InGameBunkBedProbe), "RootEntry_Update_Postfix"));
                }
            }
        }

        private static void RootEntry_Update_Postfix()
        {
            if (Mode != 2 || phase2TriggeredLoad || completed) return;
            if (Current.ProgramState != ProgramState.Entry || LongEventHandler.AnyEventNowOrWaiting) return;

            phase2TriggeredLoad = true;
            LongEventHandler.QueueLongEvent(delegate
            {
                GameDataSaveLoader.LoadGame(SaveName);
            }, "LoadingLongEvent", true, null);
        }

        private static void Game_UpdatePlay_Postfix()
        {
            if (Mode == 0 || completed) return;
            if (Current.ProgramState != ProgramState.Playing || Find.CurrentMap == null) return;
            if (LongEventHandler.AnyEventNowOrWaiting) return;

            readyFrames++;
            if (readyFrames < 30) return;

            if (Mode == 1)
            {
                RunPhase1();
            }
            else if (Mode == 2)
            {
                RunPhase2();
            }
        }

        private static void RunPhase1()
        {
            Map map = Find.CurrentMap;

            if (!phase1SetupDone)
            {
                phase1SetupDone = true;
                try
                {
                    ThingDef bunkDef = DefDatabase<ThingDef>.GetNamed("TMM_BunkBed", errorOnFail: false);
                    ThingDef regularBedDef = DefDatabase<ThingDef>.GetNamed("Bed", errorOnFail: false);
                    if (bunkDef == null) throw new InvalidOperationException("TMM_BunkBed def not found.");

                    IntVec3 center = map.Center;
                    map.fogGrid.ClearAllFog();
                    foreach (IntVec3 c in new CellRect(center.x - 8, center.z - 8, 17, 17))
                    {
                        if (!c.InBounds(map)) continue;
                        foreach (Thing t in c.GetThingList(map).ToArray())
                        {
                            if (t is Pawn) continue;
                            if (t.def.destroyable) t.Destroy();
                            else t.DeSpawn();
                        }
                        map.terrainGrid.SetTerrain(c, TerrainDefOf.Soil);
                        map.roofGrid.SetRoof(c, null);
                    }
                    map.regionAndRoomUpdater.RebuildAllRegionsAndRooms();

                    IntVec3 bunkPos = center;
                    IntVec3 upperPos = center + new IntVec3(4, 0, 0);
                    IntVec3 regPos = center + new IntVec3(-4, 0, 0);

                    mainBunk = (Building_BunkBed)ThingMaker.MakeThing(bunkDef, ThingDefOf.WoodLog);
                    mainBunk.SetFaction(Faction.OfPlayer);
                    GenSpawn.Spawn(mainBunk, bunkPos, map, Rot4.South);

                    upperOnlyBunk = (Building_BunkBed)ThingMaker.MakeThing(bunkDef, ThingDefOf.WoodLog);
                    upperOnlyBunk.SetFaction(Faction.OfPlayer);
                    GenSpawn.Spawn(upperOnlyBunk, upperPos, map, Rot4.South);

                    controlBed = (Building_Bed)ThingMaker.MakeThing(regularBedDef, ThingDefOf.WoodLog);
                    controlBed.SetFaction(Faction.OfPlayer);
                    GenSpawn.Spawn(controlBed, regPos, map, Rot4.South);

                    bool regSlotsOk = controlBed.SleepingSlotsCount == 1;
                    bool bunkSlotsOk = mainBunk.SleepingSlotsCount == 2;
                    IntVec3 slot0 = mainBunk.GetSleepingSlotPos(0);
                    IntVec3 slot1 = mainBunk.GetSleepingSlotPos(1);
                    bool distinctCellsOk = slot0 != slot1 && mainBunk.OccupiedRect().Contains(slot0) && mainBunk.OccupiedRect().Contains(slot1);
                    bool notMedicalOk = !mainBunk.def.building.bed_canBeMedical && !mainBunk.Medical;
                    lines.Add(string.Format("[phase1:slots] reg1x2={0} bunk={1} distinct={2} notMedical={3}", regSlotsOk, bunkSlotsOk, distinctCellsOk, notMedicalOk));
                    allOk &= regSlotsOk && bunkSlotsOk && distinctCellsOk && notMedicalOk;

                    p1 = GenerateSleeper();
                    p2 = GenerateSleeper();
                    p3 = GenerateSleeper();
                    GenSpawn.Spawn(p1, bunkPos + new IntVec3(-2, 0, 0), map);
                    GenSpawn.Spawn(p2, bunkPos + new IntVec3(2, 0, 0), map);
                    GenSpawn.Spawn(p3, upperPos + new IntVec3(2, 0, 0), map);

                    // Explicit assignment BEFORE sleep, logged individually.
                    bool assign1 = mainBunk.AssignToTier(p1, 0);
                    bool assign2 = mainBunk.AssignToTier(p2, 1);
                    bool assign3 = upperOnlyBunk.AssignToTier(p3, 1);

                    int? s1;
                    int? s2;
                    int? s3;
                    bool ownersBeforeFailTest = assign1 && assign2 && assign3
                        && mainBunk.OwnersForReading.Count == 2
                        && mainBunk.IsOwner(p1, out s1) && s1 == 0 && p1.ownership.OwnedBed == mainBunk
                        && mainBunk.IsOwner(p2, out s2) && s2 == 1 && p2.ownership.OwnedBed == mainBunk
                        && upperOnlyBunk.LowerTierPawn == null && upperOnlyBunk.IsOwner(p3, out s3) && s3 == 1 && p3.ownership.OwnedBed == upperOnlyBunk;

                    lines.Add(string.Format(
                        "[phase1:assignBeforeSleep] assign1={0} assign2={1} assign3={2} ownersOk={3} mainCount={4} mainLower={5} mainUpper={6} upperOnlyLower={7} upperOnlyUpper={8}",
                        assign1, assign2, assign3, ownersBeforeFailTest,
                        mainBunk.OwnersForReading.Count,
                        mainBunk.LowerTierPawn != null ? mainBunk.LowerTierPawn.LabelShort : "null",
                        mainBunk.UpperTierPawn != null ? mainBunk.UpperTierPawn.LabelShort : "null",
                        upperOnlyBunk.LowerTierPawn != null ? upperOnlyBunk.LowerTierPawn.LabelShort : "null",
                        upperOnlyBunk.UpperTierPawn != null ? upperOnlyBunk.UpperTierPawn.LabelShort : "null"));
                    allOk &= ownersBeforeFailTest;

                    // Failure-safety test: null and animal must be rejected without mutating existing owners.
                    Pawn beforeLower = mainBunk.LowerTierPawn;
                    Pawn beforeUpper = mainBunk.UpperTierPawn;
                    Building_Bed beforeOwned = p1.ownership.OwnedBed;
                    int beforeCount = mainBunk.OwnersForReading.Count;

                    bool nullAttempt = mainBunk.AssignToTier(null, 0);
                    PawnKindDef animalKind = DefDatabase<PawnKindDef>.GetNamed("Muffalo", errorOnFail: false);
                    Pawn disallowed = animalKind != null ? PawnGenerator.GeneratePawn(animalKind, Faction.OfPlayer) : null;
                    bool animalAttempt = disallowed != null && mainBunk.AssignToTier(disallowed, 0);

                    bool failSafeOk = !nullAttempt && !animalAttempt
                        && mainBunk.LowerTierPawn == beforeLower
                        && mainBunk.UpperTierPawn == beforeUpper
                        && p1.ownership.OwnedBed == beforeOwned
                        && mainBunk.OwnersForReading.Count == beforeCount
                        && mainBunk.OwnersForReading.Contains(p1)
                        && mainBunk.OwnersForReading.Contains(p2);

                    lines.Add(string.Format(
                        "[phase1:failSafe] nullAttempt={0} animalAttempt={1} failSafeOk={2} afterCount={3} afterLower={4} afterUpper={5} p1Owned={6}",
                        nullAttempt, animalAttempt, failSafeOk,
                        mainBunk.OwnersForReading.Count,
                        mainBunk.LowerTierPawn != null ? mainBunk.LowerTierPawn.LabelShort : "null",
                        mainBunk.UpperTierPawn != null ? mainBunk.UpperTierPawn.LabelShort : "null",
                        p1.ownership.OwnedBed == mainBunk));
                    allOk &= failSafeOk;

                    bool ideoOk = !mainBunk.CompAssignableToPawn.IdeoligionForbids(p1) && !mainBunk.CompAssignableToPawn.IdeoligionForbids(p2);
                    ThoughtDef sharedBedDef = DefDatabase<ThoughtDef>.GetNamed("SharedBed", errorOnFail: false);
                    bool sharedThoughtOk = (sharedBedDef == null || sharedBedDef.Worker == null || !sharedBedDef.Worker.CurrentState(p1).Active)
                        && (sharedBedDef == null || sharedBedDef.Worker == null || !sharedBedDef.Worker.CurrentState(p2).Active);
                    lines.Add(string.Format("[phase1:ideoAndThought] ideo={0} sharedThoughtInactive={1}", ideoOk, sharedThoughtOk));
                    allOk &= ideoOk && sharedThoughtOk;

                    if (p1.needs != null && p1.needs.rest != null) p1.needs.rest.CurLevel = 0.25f;
                    if (p2.needs != null && p2.needs.rest != null) p2.needs.rest.CurLevel = 0.25f;
                    Find.TickManager.CurTimeSpeed = TimeSpeed.Fast;

                    bool j1Ok = p1.jobs.TryTakeOrderedJob(JobMaker.MakeJob(JobDefOf.LayDown, mainBunk), JobTag.Misc);
                    bool j2Ok = p2.jobs.TryTakeOrderedJob(JobMaker.MakeJob(JobDefOf.LayDown, mainBunk), JobTag.Misc);
                    lines.Add(string.Format("[phase1:jobsAccepted] p1={0} p2={1} canRes1={2} canRes2={3}",
                        j1Ok, j2Ok, p1.CanReserve(mainBunk, mainBunk.SleepingSlotsCount, 0), p2.CanReserve(mainBunk, mainBunk.SleepingSlotsCount, 0)));
                    allOk &= j1Ok && j2Ok;
                }
                catch (Exception ex)
                {
                    allOk = false;
                    lines.Add("[phase1:error] " + ex);
                    FinishProbe("BunkBedProbe_Phase1.txt");
                }
                return;
            }

            sleepTicks++;
            IntVec3 expected0 = mainBunk.GetSleepingSlotPos(0);
            IntVec3 expected1 = mainBunk.GetSleepingSlotPos(1);
            bool p1Sleeping = p1.Position == expected0 && RestUtility.InBed(p1) && RestUtility.CurrentBed(p1) == mainBunk;
            bool p2Sleeping = p2.Position == expected1 && RestUtility.InBed(p2) && RestUtility.CurrentBed(p2) == mainBunk;

            if (p1Sleeping && p2Sleeping)
            {
                bool occOk = mainBunk.GetCurOccupant(0) == p1
                    && mainBunk.GetCurOccupant(1) == p2
                    && mainBunk.GetCurOccupantSlotIndex(p1) == 0
                    && mainBunk.GetCurOccupantSlotIndex(p2) == 1;
                bool resOk = map.reservationManager.ReservedBy(mainBunk, p1)
                    && map.reservationManager.ReservedBy(mainBunk, p2);
                bool ownersUnchangedAfterSleep = mainBunk.LowerTierPawn == p1
                    && mainBunk.UpperTierPawn == p2
                    && mainBunk.OwnersForReading.Count == 2;
                bool regControlOk = controlBed.OwnersForReading.Count == 0;

                lines.Add(string.Format(
                    "[phase1:runtimeSleep] ticks={0} occOk={1} resOk={2} ownersUnchangedAfterSleep={3} regControlOk={4}",
                    sleepTicks, occOk, resOk, ownersUnchangedAfterSleep, regControlOk));
                allOk &= occOk && resOk && ownersUnchangedAfterSleep && regControlOk;

                GameDataSaveLoader.SaveGame(SaveName);
                lines.Add("[phase1:save] saved=" + SaveName);
                FinishProbe("BunkBedProbe_Phase1.txt");
            }
            else if (sleepTicks >= 900)
            {
                allOk = false;
                lines.Add(string.Format("[phase1:timeout] ticks={0} p1Pos={1} p1InBed={2} p2Pos={3} p2InBed={4}",
                    sleepTicks, p1.Position, RestUtility.InBed(p1), p2.Position, RestUtility.InBed(p2)));
                FinishProbe("BunkBedProbe_Phase1.txt");
            }
        }

        private static Pawn GenerateSleeper()
        {
            for (int i = 0; i < 16; i++)
            {
                Pawn p = PawnGenerator.GeneratePawn(new PawnGenerationRequest(PawnKindDefOf.Colonist, Faction.OfPlayer,
                    forceGenerateNewPawn: true, canGeneratePawnRelations: false, fixedBiologicalAge: 28,
                    allowDowned: false, allowAddictions: false));
                if (p.needs != null && p.needs.rest != null && !p.Deathresting)
                    return p;
                p.Destroy();
            }
            return PawnGenerator.GeneratePawn(PawnKindDefOf.Colonist, Faction.OfPlayer);
        }

        private static void RunPhase2()
        {
            Map map = Find.CurrentMap;
            try
            {
                ThingDef bunkDef = DefDatabase<ThingDef>.GetNamed("TMM_BunkBed", errorOnFail: false);
                List<Thing> bunks = map.listerThings.ThingsOfDef(bunkDef);

                Building_BunkBed loadedTwo = null;
                Building_BunkBed loadedUpperOnly = null;
                for (int i = 0; i < bunks.Count; i++)
                {
                    var b = bunks[i] as Building_BunkBed;
                    if (b == null) continue;
                    if (b.OwnersForReading.Count == 2) loadedTwo = b;
                    else if (b.OwnersForReading.Count == 1) loadedUpperOnly = b;
                }

                bool foundLoaded = loadedTwo != null && loadedUpperOnly != null;
                lines.Add("[phase2:loaded] foundTwoAndUpperOnly=" + foundLoaded);
                allOk &= foundLoaded;

                if (foundLoaded)
                {
                    int? sLower;
                    int? sUpper;
                    bool twoOk = loadedTwo.LowerTierPawn != null && loadedTwo.UpperTierPawn != null
                        && loadedTwo.IsOwner(loadedTwo.LowerTierPawn, out sLower) && sLower == 0
                        && loadedTwo.IsOwner(loadedTwo.UpperTierPawn, out sUpper) && sUpper == 1
                        && loadedTwo.LowerTierPawn.ownership.OwnedBed == loadedTwo
                        && loadedTwo.UpperTierPawn.ownership.OwnedBed == loadedTwo;

                    int? sUpperOnly;
                    bool upperOnlyOk = loadedUpperOnly.LowerTierPawn == null
                        && loadedUpperOnly.UpperTierPawn != null
                        && loadedUpperOnly.IsOwner(loadedUpperOnly.UpperTierPawn, out sUpperOnly) && sUpperOnly == 1
                        && loadedUpperOnly.GetSleepingSlotPos(0) != loadedUpperOnly.GetSleepingSlotPos(1);

                    Pawn movedColonist = loadedTwo.LowerTierPawn;
                    Pawn remainingUpper = loadedUpperOnly.UpperTierPawn;
                    bool reassignOk = loadedUpperOnly.AssignToTier(movedColonist, 0)
                        && loadedUpperOnly.OwnersForReading.Count == 2
                        && loadedUpperOnly.LowerTierPawn == movedColonist
                        && loadedUpperOnly.UpperTierPawn == remainingUpper
                        && movedColonist.ownership.OwnedBed == loadedUpperOnly
                        && loadedTwo.LowerTierPawn == null
                        && loadedTwo.OwnersForReading.Count == 1;

                    Pawn oldTwoUpper = loadedTwo.UpperTierPawn;
                    loadedTwo.DeSpawn(DestroyMode.Deconstruct);
                    loadedUpperOnly.DeSpawn(DestroyMode.Deconstruct);
                    bool deconstructOk = loadedTwo.OwnersForReading.Count == 0
                        && loadedUpperOnly.OwnersForReading.Count == 0
                        && oldTwoUpper.ownership.OwnedBed == null
                        && movedColonist.ownership.OwnedBed == null
                        && remainingUpper.ownership.OwnedBed == null;

                    lines.Add(string.Format("[phase2:verify] twoOk={0} upperOnlyOk={1} reassignOk={2} deconstructOk={3}", twoOk, upperOnlyOk, reassignOk, deconstructOk));
                    allOk &= twoOk && upperOnlyOk && reassignOk && deconstructOk;
                }
            }
            catch (Exception ex)
            {
                allOk = false;
                lines.Add("[phase2:error] " + ex);
            }

            FinishProbe("BunkBedProbe_Phase2.txt");
        }

        private static void FinishProbe(string fileName)
        {
            completed = true;
            string reportPath = Path.Combine(GenFilePaths.ConfigFolderPath, fileName);
            File.WriteAllText(reportPath, string.Join(Environment.NewLine, lines.ToArray()) + Environment.NewLine + "RESULT=" + (allOk ? "PASS" : "FAIL"));
            Log.Message("[TMM_BunkBedProbe] RESULT=" + (allOk ? "PASS" : "FAIL") + " | " + string.Join(" ; ", lines.ToArray()));
            Root.Shutdown();
        }
    }
}
