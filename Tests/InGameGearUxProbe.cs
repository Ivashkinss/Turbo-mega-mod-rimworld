using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using System.Reflection;
using HarmonyLib;
using RimWorld;
using UnityEngine;
using Verse;
using TurboMegaMod;

public sealed class GearUxProbe : MapComponent
{
    private readonly List<string> checks = new List<string>();
    private readonly List<string> errors = new List<string>();
    private int tick;
    private int stage;
    private bool finished;

    private Dialog_GearCompare weaponCompare;
    private Dialog_GearCompare armorCompare;
    private Dialog_UniformLoadout uniformWin;
    private Building_WorkTable testMachining;
    private Thing dynamicScar;
    private Thing spawnedCoatForPicker;
    private int pickerApplyCount;
    private ThingDef pickerAppliedDef;
    private Window replacement;
    private Thing comparisonCoat;

    public GearUxProbe(Map map) : base(map) { }

    private void Assert(bool cond, string name, string detail)
    {
        checks.Add(name + "=" + cond + " (" + detail + ")");
        if (!cond) errors.Add(name + ": " + detail);
    }

    private static void FinishResearch(string defName)
    {
        var proj = DefDatabase<ResearchProjectDef>.GetNamedSilentFail(defName);
        if (proj != null && !proj.IsFinished)
            Find.ResearchManager.FinishProject(proj, false, null, false);
    }

    public override void MapComponentTick()
    {
        if (finished || map != Find.CurrentMap) return;
        if (!Environment.GetCommandLineArgs().Contains("-tmm-gear-ux-fresh")) return;
        tick++;

        if (stage == 0 && tick == 10)
        {
            Find.TickManager.CurTimeSpeed = TimeSpeed.Fast;
            map.fogGrid.ClearAllFog();

            string[] keys = new[]
            {
                "TMM.GearUx.AvailAll", "TMM.GearUx.AvailStock", "TMM.GearUx.AvailCraftable",
                "TMM.GearUx.AvailResearched", "TMM.GearUx.CompareTitle",
                "TMM.GearUx.OrderOneOnBench", "TMM.GearUx.StockMissing", "TMM.GearUx.PresetsBtn",
                "TMM.GearUx.OrderMissingBtn", "TMM.GearUx.PresetAssault", "TMM.GearUx.PresetEod"
            };
            bool keysOk = true;
            foreach (string k in keys)
            {
                string val = k.Translate().ToString();
                if (string.IsNullOrEmpty(val) || val.Contains("TMM.") || val.Contains("{0"))
                {
                    keysOk = false;
                    errors.Add("Bad key: " + k + " -> " + val);
                }
            }
            string[] formattedChecks = new[]
            {
                "TMM.GearUx.CompareBtn".Translate(2).ToString(),
                "TMM.GearUx.OrderOneSuccess".Translate("SCAR", "Bench").ToString(),
                "TMM.GearUx.StockHave".Translate(3).ToString(),
                "TMM.GearUx.OrderMissingResult".Translate(1, 2, 3).ToString()
            };
            foreach (string fv in formattedChecks)
            {
                if (string.IsNullOrEmpty(fv) || fv.Contains("TMM.") || fv.Contains("{0") || fv.Contains("{1") || fv.Contains("{2"))
                {
                    keysOk = false;
                    errors.Add("Bad formatted key: " + fv);
                }
            }
            Assert(keysOk, "RussianGearUxKeysLoaded", "count=" + (keys.Length + formattedChecks.Length));

            bool presetsOk = GearCraftUtility.Presets.Length == 5 &&
                GearCraftUtility.Presets.All(p => p.ResolveDefs().Count >= 4);
            Assert(presetsOk, "AllFiveGearPresetsResolveDefs", "presets=" + GearCraftUtility.Presets.Length);

            stage = 1;
        }
        else if (stage == 1 && tick == 40)
        {
            ThingDef scar = DefDatabase<ThingDef>.GetNamed("TMM_Gun_SCAR_Heavy");
            ThingDef awm = DefDatabase<ThingDef>.GetNamed("TMM_Gun_AWM_Sniper");
            ThingDef plate = DefDatabase<ThingDef>.GetNamed("TMM_Apparel_PlateCarrier");
            ThingDef eod = DefDatabase<ThingDef>.GetNamed("TMM_Apparel_HeavyEodArmor");
            ThingDef greatcoat = DefDatabase<ThingDef>.GetNamed("TMM_Apparel_OfficerGreatcoat");
            ThingDef shirt = DefDatabase<ThingDef>.GetNamed("TMM_Apparel_CombatShirt");
            ThingDef tunic = DefDatabase<ThingDef>.GetNamed("TMM_Apparel_MilitaryTunic");

            FinishResearch("PrecisionRifling");
            Assert(!GearCraftUtility.IsResearchedForCraft(scar), "VanillaResearchAloneDoesNotUnlockPrecisionArsenal", scar.defName);
            FinishResearch("TMM_WastelandPrecisionArms");
            FinishResearch("TMM_WastelandMilitaryGear");
            CheckCraftingCoverage();

            testMachining = (Building_WorkTable)GenSpawn.Spawn(
                ThingMaker.MakeThing(DefDatabase<ThingDef>.GetNamed("TableMachining")),
                new IntVec3(50, 0, 50), map);
            testMachining.SetFaction(Faction.OfPlayer);

            Assert(GearCraftUtility.IsResearchedForCraft(scar) && GearCraftUtility.IsCraftableNow(map, scar),
                "ScarResearchedAndCraftableAtMachining", "ok");

            int stockBefore = GearCraftUtility.CountInColonyStock(map, scar);
            Thing spawnedScar = GenSpawn.Spawn(ThingMaker.MakeThing(scar), new IntVec3(48, 0, 50), map);
            int stockAfter = GearCraftUtility.CountInColonyStock(map, scar);
            Assert(stockBefore == 0 && stockAfter == 1, "CountInColonyStockTracksSpawnedItem", stockBefore + "->" + stockAfter);

            Building_WorkTable usedBench;
            bool ordered = GearCraftUtility.TryQueueCraftBill(map, scar, 1, out usedBench);
            Assert(ordered && usedBench == testMachining && testMachining.BillStack.Count == 1 && GearCraftUtility.CountQueuedOnBenches(map, scar) == 1,
                "TryQueueCraftBillAddsBillToMachining", "count=" + testMachining.BillStack.Count);

            Pawn colonist = map.mapPawns.FreeColonistsSpawned.FirstOrDefault();
            var bundle = new ThingDef[] { scar, plate, greatcoat };
            int queued, avail, unavail;
            GearCraftUtility.QueueMissingLoadoutBills(map, colonist, bundle, out queued, out avail, out unavail);
            Assert(avail == 1 && queued == 1 && testMachining.BillStack.Count == 2 && unavail == 1,
                "QueueMissingLoadoutBillsSplitsStockCraftableAndUnavailable",
                "queued=" + queued + ",avail=" + avail + ",unavail=" + unavail);

            int qRepeat, aRepeat, uRepeat;
            GearCraftUtility.QueueMissingLoadoutBills(map, colonist, new ThingDef[] { plate, greatcoat }, out qRepeat, out aRepeat, out uRepeat);
            Assert(qRepeat == 0 && aRepeat == 1 && uRepeat == 1 && testMachining.BillStack.Count == 2,
                "QueueMissingLoadoutBillsDeduplicatesQueuedBill",
                "q=" + qRepeat + ",a=" + aRepeat + ",u=" + uRepeat + ",bills=" + testMachining.BillStack.Count);

            spawnedScar.Destroy(DestroyMode.Vanish);
            testMachining.BillStack.Clear();

            // Slot-aware deduplication: 2 alternatives in same skin slot, one in stock -> 0 queued
            Thing spawnedShirt = GenSpawn.Spawn(ThingMaker.MakeThing(shirt), new IntVec3(48, 0, 50), map);
            BodyDef humanBody = colonist != null ? colonist.RaceProps.body : ThingDefOf.Human.race.body;
            int sq1, sa1, su1;
            GearCraftUtility.QueueMissingLoadoutSlots(map, null, new[] { new[] { shirt, tunic } }, humanBody, out sq1, out sa1, out su1);
            Assert(sa1 == 1 && sq1 == 0 && su1 == 0 && testMachining.BillStack.Count == 0,
                "SlotGroupSatisfiedByOneInStockAlternative",
                "q=" + sq1 + ",a=" + sa1 + ",u=" + su1 + ",bills=" + testMachining.BillStack.Count);
            spawnedShirt.Destroy(DestroyMode.Vanish);

            // Two missing alternatives in one slot -> queues 1 on first call, 0 on repeated call, explicit manual still adds
            int sq2, sa2, su2, sq3, sa3, su3;
            GearCraftUtility.QueueMissingLoadoutSlots(map, null, new[] { new[] { eod, plate } }, humanBody, out sq2, out sa2, out su2);
            GearCraftUtility.QueueMissingLoadoutSlots(map, null, new[] { new[] { eod, plate } }, humanBody, out sq3, out sa3, out su3);
            bool manualExtra = GearCraftUtility.TryQueueCraftBill(map, eod, 1, out usedBench);
            Assert(sq2 == 1 && sa2 == 0 && sq3 == 0 && sa3 == 1 && manualExtra && testMachining.BillStack.Count == 2,
                "SlotGroupQueuesOneAndDeduplicatesRepeatWhileManualAdds",
                "first=" + sq2 + "/" + sa2 + ",second=" + sq3 + "/" + sa3 + ",bills=" + testMachining.BillStack.Count);
            testMachining.BillStack.Clear();

            // TargetCount blocker checks:
            // 1) TargetCount satisfied by equipped weapon on Pawn A -> 0 needed -> Pawn B still needs craft
            RecipeDef scarRecipe;
            Building_WorkTable scarBench = GearCraftUtility.FindWorkbenchFor(map, scar, out scarRecipe);
            List<Pawn> freeColonists = map.mapPawns.FreeColonistsSpawned;
            Pawn pawnA = freeColonists[0];
            Pawn pawnB = freeColonists.Count > 1 ? freeColonists[1] : null;
            if (pawnA.equipment != null) pawnA.equipment.DestroyAllEquipment();
            if (pawnB != null && pawnB.equipment != null) pawnB.equipment.DestroyAllEquipment();
            ThingWithComps equippedScar = (ThingWithComps)ThingMaker.MakeThing(scar);
            pawnA.equipment.AddEquipment(equippedScar);

            var targetBill1 = BillUtility.MakeNewBill(scarRecipe) as Bill_Production;
            targetBill1.repeatMode = BillRepeatModeDefOf.TargetCount;
            targetBill1.targetCount = 1;
            targetBill1.includeEquipped = true;
            targetBill1.pauseWhenSatisfied = false;
            testMachining.BillStack.AddBill(targetBill1);

            int queuedWhileSatisfied = GearCraftUtility.CountQueuedOnBenches(map, scar);
            bool satisfiedForB = GearCraftUtility.IsSatisfiedForLoadout(map, pawnB, scar);
            int tq1, ta1, tu1;
            GearCraftUtility.QueueMissingLoadoutSlots(map, pawnB, new[] { new[] { scar } }, humanBody, out tq1, out ta1, out tu1);
            Assert(scarBench == testMachining && queuedWhileSatisfied == 0 && !satisfiedForB &&
                tq1 == 1 && ta1 == 0 && tu1 == 0 && testMachining.BillStack.Count == 2,
                "TargetCountEquippedByOtherPawnNotSatisfied",
                "queuedBefore=" + queuedWhileSatisfied + ",satB=" + satisfiedForB + ",tq1=" + tq1 + ",bills=" + testMachining.BillStack.Count);
            testMachining.BillStack.Clear();

            // 2) TargetCount paused until unpauseWhenYouHave threshold: paused at 1>0 (0 queued), unpaused when 0<=0 (3 queued)
            var targetBill2 = BillUtility.MakeNewBill(scarRecipe) as Bill_Production;
            targetBill2.repeatMode = BillRepeatModeDefOf.TargetCount;
            targetBill2.targetCount = 3;
            targetBill2.includeEquipped = true;
            targetBill2.pauseWhenSatisfied = true;
            targetBill2.unpauseWhenYouHave = 0;
            targetBill2.paused = true;
            testMachining.BillStack.AddBill(targetBill2);

            int queuedPaused = GearCraftUtility.CountQueuedOnBenches(map, scar);
            bool satPaused = GearCraftUtility.IsSatisfiedForLoadout(map, pawnB, scar);
            pawnA.equipment.DestroyAllEquipment();
            int queuedUnpaused = GearCraftUtility.CountQueuedOnBenches(map, scar);
            bool satUnpaused = GearCraftUtility.IsSatisfiedForLoadout(map, pawnB, scar);
            Assert(queuedPaused == 0 && !satPaused && queuedUnpaused == 3 && satUnpaused,
                "TargetCountPausedUntilUnpauseThreshold",
                "pausedQ=" + queuedPaused + ",pausedSat=" + satPaused + ",unpausedQ=" + queuedUnpaused + ",unpausedSat=" + satUnpaused);
            testMachining.BillStack.Clear();

            // 3) TargetCount restricted to a specific stockpile zone ignores stock outside zone and respects items inside zone
            IntVec3 zoneCell;
            bool foundZoneCell = CellFinder.TryFindRandomCellNear(new IntVec3(48, 0, 52), map, 6,
                c => c.Standable(map) && map.zoneManager.ZoneAt(c) == null && c.GetFirstBuilding(map) == null && c != new IntVec3(48, 0, 50),
                out zoneCell);
            var zone = new Zone_Stockpile(StorageSettingsPreset.DefaultStockpile, map.zoneManager);
            map.zoneManager.RegisterZone(zone);
            zone.AddCell(zoneCell);

            var targetBill3 = BillUtility.MakeNewBill(scarRecipe) as Bill_Production;
            targetBill3.repeatMode = BillRepeatModeDefOf.TargetCount;
            targetBill3.targetCount = 1;
            targetBill3.includeEquipped = false;
            targetBill3.pauseWhenSatisfied = false;
            targetBill3.SetIncludeGroup(zone.GetSlotGroup());
            testMachining.BillStack.AddBill(targetBill3);

            Thing scarOutside = GenSpawn.Spawn(ThingMaker.MakeThing(scar), new IntVec3(48, 0, 50), map);
            int stockOutside = GearCraftUtility.CountInColonyStock(map, scar);
            int queuedOutside = GearCraftUtility.CountQueuedOnBenches(map, scar);
            scarOutside.Destroy(DestroyMode.Vanish);

            Thing scarInZone = GenSpawn.Spawn(ThingMaker.MakeThing(scar), zoneCell, map);
            scarInZone.SetForbidden(true, false);
            int stockInZoneForbidden = GearCraftUtility.CountInColonyStock(map, scar);
            int queuedInZone = GearCraftUtility.CountQueuedOnBenches(map, scar);
            bool satInZone = GearCraftUtility.IsSatisfiedForLoadout(map, pawnB, scar);
            scarInZone.Destroy(DestroyMode.Vanish);
            zone.Delete();
            testMachining.BillStack.Clear();
            Assert(foundZoneCell && stockOutside == 1 && queuedOutside == 1 && stockInZoneForbidden == 0 && queuedInZone == 0 && !satInZone,
                "TargetCountRespectsSpecificStockpileZone",
                "outStock=" + stockOutside + ",outQ=" + queuedOutside + ",inStock=" + stockInZoneForbidden + ",inQ=" + queuedInZone + ",sat=" + satInZone);

            weaponCompare = new Dialog_GearCompare(scar, awm);
            Find.WindowStack.Add(weaponCompare);
            stage = 2;
        }
        else if (stage == 2 && tick == 50)
        {
            var win = Find.WindowStack.WindowOfType<Dialog_GearCompare>();
            Assert(win != null && win.RowCount >= 6, "WeaponCompareRendered", "rows=" + (win != null ? win.RowCount : 0));
            if (win != null) win.Close(false);

            ThingDef eod = DefDatabase<ThingDef>.GetNamed("TMM_Apparel_HeavyEodArmor");
            ThingDef greatcoat = DefDatabase<ThingDef>.GetNamed("TMM_Apparel_OfficerGreatcoat");
            armorCompare = new Dialog_GearCompare(eod, greatcoat);
            Find.WindowStack.Add(armorCompare);
            stage = 3;
        }
        else if (stage == 3 && tick == 60)
        {
            var win = Find.WindowStack.WindowOfType<Dialog_GearCompare>();
            float? mvA = null, mvB = null;
            string txtA = null, txtB = null, delta = null;
            bool hasMv = win != null && win.TryGetMetric("MoveSpeed", out mvA, out mvB, out txtA, out txtB, out delta);
            Assert(win != null && win.RowCount >= 5, "ArmorCompareRendered", "rows=" + (win != null ? win.RowCount : 0));
            Assert(hasMv && mvA.HasValue && mvB.HasValue &&
                Math.Abs(mvA.Value + 0.22f) < 0.01f && Math.Abs(mvB.Value) < 0.001f &&
                txtB == "0" && !string.IsNullOrEmpty(delta) && delta != "—" && delta.Contains("0.22"),
                "ArmorCompareMoveSpeedShowsZeroBaselineAndDelta",
                "has=" + hasMv + ",A=" + txtA + ",B=" + txtB + ",delta=" + delta);
            if (win != null) win.Close(false);

            MainButtonDef tabDef = DefDatabase<MainButtonDef>.GetNamed("TMM_GearReference");
            Find.MainTabsRoot.SetCurrentTab(tabDef, false);
            stage = 4;
        }
        else if (stage == 4 && tick == 70)
        {
            var win = Find.WindowStack.WindowOfType<MainTabWindow_GearReference>();
            int allCount = 0, craftCount = 0, resCount = 0;
            ThingDef scar = DefDatabase<ThingDef>.GetNamed("TMM_Gun_SCAR_Heavy");
            ThingDef awm = DefDatabase<ThingDef>.GetNamed("TMM_Gun_AWM_Sniper");
            bool stockAbsentBefore = true;
            if (win != null)
            {
                win.SetAvailabilityFilter(0);
                allCount = win.FilteredCount;
                win.SetAvailabilityFilter(2);
                craftCount = win.FilteredCount;
                win.SetAvailabilityFilter(3);
                resCount = win.FilteredCount;
                win.SetAvailabilityFilter(1);
                stockAbsentBefore = !win.ContainsFilteredDef(scar);
                win.SetCompareSlots(scar, awm);
            }
            Assert(win != null && allCount >= resCount && resCount >= craftCount && craftCount > 0 && stockAbsentBefore,
                "GearReferenceAvailabilityFiltersWork",
                "all=" + allCount + ",res=" + resCount + ",craft=" + craftCount + ",absent=" + stockAbsentBefore);

            dynamicScar = GenSpawn.Spawn(ThingMaker.MakeThing(scar), new IntVec3(48, 0, 50), map);
            stage = 5;
        }
        else if (stage == 5 && tick == 140)
        {
            var win = Find.WindowStack.WindowOfType<MainTabWindow_GearReference>();
            ThingDef scar = DefDatabase<ThingDef>.GetNamed("TMM_Gun_SCAR_Heavy");
            bool presentAfterSpawn = win != null && win.ContainsFilteredDef(scar);
            Assert(presentAfterSpawn, "GearReferenceStockFilterRefreshesOnSpawn", "present=" + presentAfterSpawn);
            if (dynamicScar != null && !dynamicScar.Destroyed)
                dynamicScar.Destroy(DestroyMode.Vanish);
            dynamicScar = null;
            stage = 6;
        }
        else if (stage == 6 && tick == 210)
        {
            var win = Find.WindowStack.WindowOfType<MainTabWindow_GearReference>();
            ThingDef scar = DefDatabase<ThingDef>.GetNamed("TMM_Gun_SCAR_Heavy");
            bool removedAfterDestroy = win != null && !win.ContainsFilteredDef(scar);
            bool craftBeforeFull = false;
            bool craftAfterFull = false;
            if (win != null)
            {
                win.SetAvailabilityFilter(2);
                craftBeforeFull = win.ContainsFilteredDef(scar);
                Building_WorkTable unusedBench;
                while (testMachining != null && testMachining.BillStack.Count < GearCraftUtility.MaxBenchBills)
                {
                    if (!GearCraftUtility.TryQueueCraftBill(map, scar, 1, out unusedBench)) break;
                }
                win.RefreshAvailabilityIfNeeded(true);
                craftAfterFull = win.ContainsFilteredDef(scar);
                Find.MainTabsRoot.EscapeCurrentTab(false);
            }
            Assert(removedAfterDestroy && craftBeforeFull && !craftAfterFull,
                "GearReferenceCraftableNowRefreshesWhenBenchFull",
                "removed=" + removedAfterDestroy + ",before=" + craftBeforeFull + ",after=" + craftAfterFull);

            if (testMachining != null) testMachining.BillStack.Clear();

            ColonyRoleDef anyRole = DefDatabase<ColonyRoleDef>.AllDefsListForReading
                .FirstOrDefault(r => r.ranks != null && r.ranks.Count > 0 && ColonyRankUniforms.EnsurePolicyFor(r, r.ranks[0]) != null);
            Pawn colonist = map.mapPawns.FreeColonistsSpawned.FirstOrDefault();
            if (anyRole != null)
            {
                ColonyRank r0 = anyRole.ranks[0];
                ApparelPolicy pol = ColonyRankUniforms.EnsurePolicyFor(anyRole, r0);
                uniformWin = Dialog_UniformLoadout.Create(anyRole, r0, pol, colonist);
                Find.WindowStack.Add(uniformWin);
            }
            Assert(anyRole != null, "UniformPolicyFoundForLoadoutWindow", "role=" + (anyRole != null ? anyRole.defName : "null"));
            stage = 7;
        }
        else if (stage == 7 && tick == 220)
        {
            var win = Find.WindowStack.WindowOfType<Dialog_UniformLoadout>();
            int uq1 = 0, ua1 = 0, uu1 = 0, uq2 = 0, ua2 = 0, uu2 = 0;
            if (win != null)
            {
                win.ApplyPreset(GearCraftUtility.Presets[0]);
                win.QueueMissingForMap(map, out uq1, out ua1, out uu1);
                win.QueueMissingForMap(map, out uq2, out ua2, out uu2);
                win.Close(false);
            }
            Assert(win != null && uq1 >= 1 && uq2 == 0,
                "UniformLoadoutOpenedPresetAppliedAndOrderMissingDeduped",
                "q1=" + uq1 + ",a1=" + ua1 + ",q2=" + uq2 + ",a2=" + ua2);
            try
            {
                var coat = DefDatabase<ThingDef>.GetNamed("TMM_Apparel_OfficerGreatcoat");
                var armor = DefDatabase<ThingDef>.GetNamed("TMM_Apparel_HeavyEodArmor");
                spawnedCoatForPicker = GenSpawn.Spawn(ThingMaker.MakeThing(coat, coat.MadeFromStuff ? GenStuff.DefaultStuffFor(coat) : null), new IntVec3(48, 0, 50), map);
                comparisonCoat = ThingMaker.MakeThing(coat, coat.MadeFromStuff ? GenStuff.DefaultStuffFor(coat) : null);
                pickerApplyCount = 0;
                pickerAppliedDef = null;
                AccessTools.Method(typeof(Dialog_UniformLoadout), "Pick").Invoke(null, new object[]
                {
                    "Replacement", new Func<ThingDef, bool>(def => def == armor || def == coat), true,
                    coat, comparisonCoat, new Action<ThingDef>(d => { pickerApplyCount++; pickerAppliedDef = d; })
                });
                replacement = Find.WindowStack.Windows.LastOrDefault(w => w.GetType().Name == "Dialog_UniformGearPicker");
                if (replacement != null)
                    AccessTools.Method(replacement.GetType(), "Select").Invoke(replacement, new object[] { armor });
            }
            catch (Exception ex) { Assert(false, "ReplacementPreviewOpened", ex.Message); }
            stage = 8;
        }
        else if (stage == 8 && tick == 235)
        {
            try
            {
                CheckReplacement();
                var scar = DefDatabase<ThingDef>.GetNamed("TMM_Gun_SCAR_Heavy");
                var coat = DefDatabase<ThingDef>.GetNamed("TMM_Apparel_OfficerGreatcoat");
                var armor = DefDatabase<ThingDef>.GetNamed("TMM_Apparel_HeavyEodArmor");
                var stockSet = GearCraftUtility.BuildInStockSet(map);
                var craftSet = GearCraftUtility.BuildCraftableNowSet(map);
                bool parityOk = stockSet.Contains(scar) == (GearCraftUtility.CountInColonyStock(map, scar) > 0) &&
                    craftSet.Contains(scar) == GearCraftUtility.IsCraftableNow(map, scar);
                Assert(parityOk, "GearCraftSetsMatchScalarHelpers",
                    "stock=" + stockSet.Contains(scar) + ",craft=" + craftSet.Contains(scar));

                if (replacement != null)
                {
                    var setFilter = AccessTools.Method(replacement.GetType(), "SetAvailabilityFilter");
                    var visProp = AccessTools.Property(replacement.GetType(), "VisibleCount");
                    var hasDef = AccessTools.Method(replacement.GetType(), "ContainsVisibleDef");
                    setFilter.Invoke(replacement, new object[] { 0 });
                    int allVis = (int)visProp.GetValue(replacement, null);
                    bool allOk = allVis == 2 && (bool)hasDef.Invoke(replacement, new object[] { coat }) && (bool)hasDef.Invoke(replacement, new object[] { armor });
                    setFilter.Invoke(replacement, new object[] { 1 });
                    int stockVis = (int)visProp.GetValue(replacement, null);
                    bool stockOk = stockVis == 1 && (bool)hasDef.Invoke(replacement, new object[] { coat }) && !(bool)hasDef.Invoke(replacement, new object[] { armor });
                    setFilter.Invoke(replacement, new object[] { 2 });
                    int craftVis = (int)visProp.GetValue(replacement, null);
                    bool craftOk = craftVis == 1 && !(bool)hasDef.Invoke(replacement, new object[] { coat }) && (bool)hasDef.Invoke(replacement, new object[] { armor });
                    Assert(allOk && stockOk && craftOk,
                        "PickerAvailabilityFiltersWork",
                        "all=" + allVis + ",stock=" + stockVis + ",craft=" + craftVis);

                    setFilter.Invoke(replacement, new object[] { 0 });
                    AccessTools.Method(replacement.GetType(), "SetScrollForTest").Invoke(replacement, new object[] { 12f });
                    AccessTools.Method(replacement.GetType(), "QueueTestDoubleClick").Invoke(replacement, new object[] { armor });
                }
            }
            catch (Exception ex) { Assert(false, "ReplacementPreview", ex.Message); }
            stage = 9;
        }
        else if (stage == 9 && tick == 245)
        {
            var armor = DefDatabase<ThingDef>.GetNamed("TMM_Apparel_HeavyEodArmor");
            bool pickerClosed = replacement == null || !Find.WindowStack.IsOpen(replacement);
            Assert(pickerClosed && pickerApplyCount == 1 && pickerAppliedDef == armor,
                "PickerDoubleClickAppliesOnceAfterEndScrollView",
                "closed=" + pickerClosed + ",count=" + pickerApplyCount + ",applied=" + (pickerAppliedDef != null ? pickerAppliedDef.defName : "null"));
            if (!pickerClosed) replacement.Close(false);
            if (comparisonCoat != null) comparisonCoat.Destroy(DestroyMode.Vanish);
            if (spawnedCoatForPicker != null && !spawnedCoatForPicker.Destroyed) spawnedCoatForPicker.Destroy(DestroyMode.Vanish);

            MainButtonDef chronBtn = DefDatabase<MainButtonDef>.GetNamedSilentFail("TMM_Chronicle");
            if (chronBtn != null) Find.MainTabsRoot.SetCurrentTab(chronBtn, false);
            stage = 10;
        }
        else if (stage == 10 && tick == 255)
        {
            var chron = Find.WindowStack.WindowOfType<MainTabWindow_Chronicle>();
            Assert(chron != null, "ChronicleTabOpenedAndRendered", "open=" + (chron != null));
            if (chron != null) Find.MainTabsRoot.EscapeCurrentTab(false);
            WriteReport();
            finished = true;
            Root.Shutdown();
        }
    }

    private void CheckCraftingCoverage()
    {
        var all = DefDatabase<ThingDef>.AllDefsListForReading;
        var turretParts = new HashSet<ThingDef>(all.Where(d => d.building != null && d.building.turretGunDef != null)
            .Select(d => d.building.turretGunDef));
        var products = DefDatabase<RecipeDef>.AllDefsListForReading.Where(r => r.ProducedThingDef != null)
            .ToLookup(r => r.ProducedThingDef);
        var equipment = all.Where(d => d.defName.StartsWith("TMM_") && (d.IsApparel || d.IsWeapon) && !turretParts.Contains(d))
            .ToList();
        var massGear = equipment.Where(d => !d.defName.StartsWith("TMM_Legendary_") &&
            !d.defName.StartsWith("TMM_Sig_")).ToList();
        var missing = massGear.Where(d => !products[d].Any(r =>
            r.AllRecipeUsers.Any() && (IsModResearch(r.researchPrerequisite) ||
                (r.researchPrerequisites != null && r.researchPrerequisites.Any(IsModResearch))))).Select(d => d.defName).ToArray();
        Assert(massGear.Count >= 70 && missing.Length == 0, "MassEquipmentCraftsAtResearchBench",
            "items=" + massGear.Count + ",missing=" + string.Join(",", missing));
        var legendary = equipment.Where(d => d.defName.StartsWith("TMM_Legendary_")).ToList();
        Assert(legendary.Count == 15 && legendary.All(d => !products[d].Any()),
            "LegendaryGearRemainsNoncraftable", "items=" + legendary.Count);
    }

    private static bool IsModResearch(ResearchProjectDef project)
    {
        return project != null && project.tab != null && project.tab.defName == "TMM_Wasteland";
    }

    private void CheckReplacement()
    {
        Assert(replacement != null, "ReplacementPreviewOpened", "window=" + (replacement != null));
        if (replacement == null) return;
        var preview = (Dialog_GearCompare)AccessTools.Field(replacement.GetType(), "compare").GetValue(replacement);
        float? proposed, actual;
        string proposedText, actualText, delta;
        bool armor = preview.TryGetMetric("ArmorRating_Sharp", out proposed, out actual, out proposedText, out actualText, out delta);
        Assert(armor && actual.HasValue && Math.Abs(actual.Value - comparisonCoat.GetStatValue(StatDefOf.ArmorRating_Sharp)) < 0.001f,
            "ReplacementComparesAgainstActualWornItem", "armor=" + actual);
        var rows = (System.Collections.IEnumerable)AccessTools.Field(typeof(Dialog_GearCompare), "rows").GetValue(preview);
        MethodInfo colorFor = AccessTools.Method(typeof(Dialog_GearCompare), "DeltaColor");
        Dictionary<string, Color> colors = rows.Cast<object>()
            .Where(r => AccessTools.Field(r.GetType(), "StatDefName").GetValue(r) != null)
            .ToDictionary(r => (string)AccessTools.Field(r.GetType(), "StatDefName").GetValue(r),
                r => (Color)colorFor.Invoke(null, new object[] { r }));
        Color improve = colors["ArmorRating_Sharp"];
        Color degrade = colors["MoveSpeed"];
        Assert(improve.g > improve.r && degrade.r > degrade.g, "ReplacementPreviewColorsImprovementAndLoss", "green and red");
    }

    private void WriteReport()
    {
        var sb = new StringBuilder();
        sb.Append('{');
        sb.Append("\"passed\":").Append(errors.Count == 0 ? "true" : "false").Append(',');
        sb.Append("\"checks\":[");
        for (int i = 0; i < checks.Count; i++)
        {
            if (i > 0) sb.Append(',');
            sb.Append('"').Append(Esc(checks[i])).Append('"');
        }
        sb.Append("],\"errors\":[");
        for (int i = 0; i < errors.Count; i++)
        {
            if (i > 0) sb.Append(',');
            sb.Append('"').Append(Esc(errors[i])).Append('"');
        }
        sb.Append("]}");
        File.WriteAllText(Path.Combine(GenFilePaths.SaveDataFolderPath, "GearUxProbe.json"), sb.ToString(), Encoding.UTF8);
    }

    private static string Esc(string s)
    {
        return (s ?? string.Empty).Replace("\\", "\\\\").Replace("\"", "\\\"").Replace("\r", "").Replace("\n", "\\n");
    }
}
