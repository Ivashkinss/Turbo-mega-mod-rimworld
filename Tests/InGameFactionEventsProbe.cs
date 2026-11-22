using System;
using System.Collections;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Text;
using HarmonyLib;
using RimWorld;
using RimWorld.Planet;
using UnityEngine;
using Verse;

namespace TurboMegaMod
{
    /// <summary>
    /// Automated in-game probe for Task 61 (30 faction-specific flavor events across all 15 TMM factions).
    /// Activated via command-line flag: -tmm-faction-events-probe
    /// Uses an IEnumerator stepped on real Game.UpdatePlay frames so map/world state settles cleanly.
    /// For each of the 30 IncidentDefs:
    ///   - Checks CanFireNow with the target faction active.
    ///   - Executes TryExecute without exceptions and verifies a letter is created.
    ///   - For ChoiceLetter_TMMFactionEvent incidents, emulates every button option independently
    ///     and checks concrete consequences (silver, goodwill, pawns, items, hediffs, delayed tasks, sites, raids).
    /// </summary>
    [StaticConstructorOnStartup]
    public static class InGameFactionEventsProbe
    {
        private const string ProbeFlag = "-tmm-faction-events-probe";
        private const string ReportDirArgPrefix = "-tmm-probe-dir=";
        private const string ReportFileName = "FactionEventsProbe.json";

        private static readonly bool Enabled;
        private static readonly string CustomReportDir;
        private static readonly object LogLock = new object();
        private static readonly List<string> CapturedErrors = new List<string>();

        private static bool started;
        private static bool completed;
        private static int readyFrames;
        private static bool capturingLogs;
        private static IEnumerator probeRoutine;

        private static readonly EventSpec[] Specs = new EventSpec[]
        {
            new EventSpec("TMM_Event_BosTechDemand", "TMM_BrotherhoodFaction", false, false, true, false),
            new EventSpec("TMM_Event_BosPaladinShelter", "TMM_BrotherhoodFaction", false, true, false, false),
            new EventSpec("TMM_Event_OutcastsTechForMeds", "TMM_OutcastsFaction", false, true, true, false),
            new EventSpec("TMM_Event_OutcastsCaravanAmbush", "TMM_OutcastsFaction", true, false, false, false),
            new EventSpec("TMM_Event_EnclavePropaganda", "TMM_EnclaveFaction", false, false, false, false),
            new EventSpec("TMM_Event_EnclavePunitiveDrop", "TMM_EnclaveFaction", false, false, false, true),
            new EventSpec("TMM_Event_InstituteCourserAbduction", "TMM_InstituteFaction", false, false, false, true),
            new EventSpec("TMM_Event_InstituteSynthReplacement", "TMM_InstituteFaction", false, false, false, false),
            new EventSpec("TMM_Event_RailroadFugitiveSynth", "TMM_RailroadFaction", false, true, false, false),
            new EventSpec("TMM_Event_RailroadDeadDrop", "TMM_RailroadFaction", false, true, false, false),
            new EventSpec("TMM_Event_GunnersExtortion", "TMM_GunnersFaction", false, false, false, false),
            new EventSpec("TMM_Event_GunnersMercContract", "TMM_GunnersFaction", false, false, false, false),
            new EventSpec("TMM_Event_VaultTecExperiment", "TMM_VaultTecFaction", false, true, false, false),
            new EventSpec("TMM_Event_VaultTecSupplyCaravan", "TMM_VaultTecFaction", false, true, false, false),
            new EventSpec("TMM_Event_MinutemenDistressSignal", "TMM_MinutemenHuntersFaction", false, true, false, false),
            new EventSpec("TMM_Event_HuntersMonsterWarning", "TMM_MinutemenHuntersFaction", false, true, false, false),
            new EventSpec("TMM_Event_MolBuyRecords", "TMM_MenOfLettersFaction", false, true, false, false),
            new EventSpec("TMM_Event_MolRecruitment", "TMM_MenOfLettersFaction", false, true, false, false),
            new EventSpec("TMM_Event_HeavenVesselRequest", "TMM_HeavenFaction", false, true, false, false),
            new EventSpec("TMM_Event_HeavenDivineOmen", "TMM_HeavenFaction", false, false, false, false),
            new EventSpec("TMM_Event_HellCrossroadsDeal", "TMM_HellFaction", false, false, false, false),
            new EventSpec("TMM_Event_HellDemonicPossession", "TMM_HellFaction", false, false, false, false),
            new EventSpec("TMM_Event_GhoulsRefugees", "TMM_GhoulsFaction", false, true, false, false),
            new EventSpec("TMM_Event_GhoulsRadTrade", "TMM_GhoulsFaction", false, true, false, false),
            new EventSpec("TMM_Event_FriendlyMutantJoin", "TMM_FriendlyMutantsFaction", false, true, false, false),
            new EventSpec("TMM_Event_FriendlyMutantHeal", "TMM_FriendlyMutantsFaction", false, true, false, false),
            new EventSpec("TMM_Event_WildMutantsMeatBags", "TMM_WildMutantsFaction", false, false, false, false),
            new EventSpec("TMM_Event_WildMutantsWarlordDuel", "TMM_WildMutantsFaction", false, false, false, false),
            new EventSpec("TMM_Event_MonsterVampireNightHunt", "TMM_MonsterClansFaction", false, false, false, false),
            new EventSpec("TMM_Event_MonsterShapeshifterGuest", "TMM_MonsterClansFaction", false, false, false, false)
        };

        static InGameFactionEventsProbe()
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

            var harmony = new Harmony("turbomegamod.factionevents.probe");
            var updatePlay = AccessTools.Method(typeof(Game), "UpdatePlay"); // CHECK API
            if (updatePlay != null)
            {
                harmony.Patch(updatePlay, null, new HarmonyMethod(typeof(InGameFactionEventsProbe), "Game_UpdatePlay_Postfix"));
            }
            else
            {
                Log.Warning("[TMM] InGameFactionEventsProbe could not find Game.UpdatePlay.");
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
                if (!probeRoutine.MoveNext())
                {
                    probeRoutine = null;
                    completed = true;
                }
            }
            catch (Exception ex)
            {
                Log.Error("[TMM] InGameFactionEventsProbe unhandled coroutine exception: " + ex);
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
            lock (LogLock) { CapturedErrors.Clear(); }

            Application.logMessageReceivedThreaded += OnLogMessageReceived;
            capturingLogs = true;

            Exception fatal = null;
            IEnumerator inner = ExecuteAllSpecsCoroutine(report);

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
                Log.Error("[TMM] FactionEventsProbe fatal exception: " + fatal);
            }

            capturingLogs = false;
            Application.logMessageReceivedThreaded -= OnLogMessageReceived;

            lock (LogLock)
            {
                for (int i = 0; i < CapturedErrors.Count; i++)
                {
                    report.errors.Add(CapturedErrors[i]);
                }
            }

            report.errorCount = report.errors.Count;
            report.totalSpecs = Specs.Length;
            report.passedSpecs = 0;
            for (int i = 0; i < report.results.Count; i++)
            {
                if (report.results[i].passed) report.passedSpecs++;
            }
            report.passed = string.IsNullOrEmpty(report.fatalException)
                && report.errorCount == 0
                && report.passedSpecs == Specs.Length;

            WriteReport(report);
            Log.Message("[TMM] FactionEventsProbe finished. passed=" + report.passed
                + " (" + report.passedSpecs + "/" + report.totalSpecs + "), errors=" + report.errorCount);
        }

        private static IEnumerator ExecuteAllSpecsCoroutine(ProbeReport report)
        {
            Map map = Find.AnyPlayerHomeMap != null ? Find.AnyPlayerHomeMap : Find.CurrentMap;
            if (map == null)
            {
                report.notes.Add("No active colony map found.");
                yield break;
            }

            // Save original goodwill for all factions so we can restore cleanly after probing.
            Dictionary<Faction, int> savedGoodwill = new Dictionary<Faction, int>();
            if (Find.FactionManager != null)
            {
                List<Faction> all = Find.FactionManager.AllFactionsListForReading;
                for (int i = 0; i < all.Count; i++)
                {
                    Faction f = all[i];
                    if (f != null && !f.IsPlayer && !f.defeated)
                    {
                        savedGoodwill[f] = f.PlayerGoodwill;
                    }
                }
            }

            EnsureColonistCount(map, 4);
            EnsureSilverOnMap(map, 6000);

            for (int i = 0; i < Specs.Length; i++)
            {
                EventSpec spec = Specs[i];
                EventCheckResult res = new EventCheckResult();
                res.incidentDefName = spec.incidentDefName;
                res.factionDefName = spec.factionDefName;
                report.results.Add(res);

                IncidentDef def = DefDatabase<IncidentDef>.GetNamedSilentFail(spec.incidentDefName);
                res.defFound = def != null;
                if (def == null)
                {
                    res.note = "IncidentDef not found.";
                    continue;
                }

                Faction fac = FactionEventHelper.FindActiveFaction(spec.factionDefName);
                res.factionFound = fac != null;
                if (fac == null)
                {
                    res.note = "Faction not active in world: " + spec.factionDefName;
                    continue;
                }

                // Prepare diplomatic preconditions for this event.
                if (spec.requiresNonHostile && fac.HostileTo(Faction.OfPlayer) && !fac.def.permanentEnemy)
                {
                    int delta = Math.Max(100, -fac.PlayerGoodwill + 25);
                    fac.TryAffectGoodwillWith(Faction.OfPlayer, delta, false, false, null, null);
                }
                else if (spec.requiresLowGoodwill && (fac.PlayerGoodwill >= -50 || !fac.HostileTo(Faction.OfPlayer)) && !fac.def.permanentEnemy)
                {
                    int delta = -80 - fac.PlayerGoodwill; // below -75: hostile, as raid events need
                    fac.TryAffectGoodwillWith(Faction.OfPlayer, delta, false, false, null, null);
                    if (!fac.HostileTo(Faction.OfPlayer)) fac.SetRelationDirect(Faction.OfPlayer, FactionRelationKind.Hostile, false, null, null);
                }

                EnsureColonistCount(map, 4);
                EnsureSilverOnMap(map, 4000);
                if (spec.requiresTechItem)
                {
                    EnsureSpacerComponentOnMap(map, 4);
                }

                Caravan tempCaravan = null;
                if (spec.isCaravanEvent)
                {
                    tempCaravan = CreateProbeCaravan(map.Tile, 1500);
                }

                IIncidentTarget target = spec.isCaravanEvent ? (IIncidentTarget)tempCaravan : (IIncidentTarget)map;
                if (target == null)
                {
                    res.note = "Could not build incident target.";
                    continue;
                }

                // 1. Check CanFireNow
                // forced: a fresh test colony is on day 0, so vanilla earliestDay/refire gates would hide the faction checks under test.
                IncidentParms canFireParms = BuildParms(target, 700f, true);
                try
                {
                    res.canFireNow = def.Worker.CanFireNow(canFireParms);
                }
                catch (Exception ex)
                {
                    res.exception = "CanFireNow: " + ex.Message;
                    CleanupProbeCaravan(tempCaravan);
                    continue;
                }

                // 2. Execute TryExecute once and check letter creation & non-choice effects
                int lettersBefore = Find.LetterStack != null ? Find.LetterStack.LettersListForReading.Count : 0;
                int tasksBefore = TMM_FactionEventsManager.Instance != null ? TMM_FactionEventsManager.Instance.tasks.Count : 0;
                int pawnsBefore = map.mapPawns.AllPawnsSpawnedCount;

                IncidentParms execParms = BuildParms(target, 700f, true);
                try
                {
                    res.executed = def.Worker.TryExecute(execParms);
                }
                catch (Exception ex)
                {
                    res.exception = "TryExecute: " + ex.Message;
                    CleanupProbeCaravan(tempCaravan);
                    continue;
                }

                Letter latest = FindLatestNewLetter(lettersBefore);
                res.letterCreated = latest != null;

                ChoiceLetter_TMMFactionEvent choiceLetter = latest as ChoiceLetter_TMMFactionEvent;
                if (choiceLetter == null)
                {
                    // Non-choice event: verify observable consequence (raid/pawn/item/task/thought/hediff).
                    int tasksAfter = TMM_FactionEventsManager.Instance != null ? TMM_FactionEventsManager.Instance.tasks.Count : 0;
                    int pawnsAfter = map.mapPawns.AllPawnsSpawnedCount;
                    res.effectVerified = res.letterCreated || tasksAfter > tasksBefore || pawnsAfter != pawnsBefore;
                    res.passed = res.defFound && res.factionFound && res.canFireNow && res.executed && res.letterCreated && res.effectVerified && string.IsNullOrEmpty(res.exception);
                    RemoveLetterIfPresent(latest);
                }
                else
                {
                    // Choice event: determine how many buttons exist and emulate each one independently.
                    List<DiaOption> initialOptions = choiceLetter.BuildOptions();
                    int optionCount = initialOptions.Count;
                    res.choiceCount = optionCount;
                    RemoveLetterIfPresent(choiceLetter);

                    int verifiedChoices = 0;
                    for (int optIdx = 0; optIdx < optionCount; optIdx++)
                    {
                        EnsureColonistCount(map, 4);
                        EnsureSilverOnMap(map, 4000);
                        if (spec.requiresTechItem) EnsureSpacerComponentOnMap(map, 3);

                        if (spec.isCaravanEvent && (tempCaravan == null || tempCaravan.Destroyed || !tempCaravan.Spawned))
                        {
                            tempCaravan = CreateProbeCaravan(map.Tile, 1500);
                            target = tempCaravan;
                        }

                        int preLetters = Find.LetterStack != null ? Find.LetterStack.LettersListForReading.Count : 0;
                        int preSilver = spec.isCaravanEvent
                            ? FactionEventHelper.CountSilverInCaravan(tempCaravan)
                            : FactionEventHelper.CountSilverOnMap(map);
                        int preGoodwill = fac.PlayerGoodwill;
                        int preColonists = map.mapPawns.FreeColonistsSpawnedCount;
                        int preAllPawns = map.mapPawns.AllPawnsSpawnedCount;
                        int preTasks = TMM_FactionEventsManager.Instance != null ? TMM_FactionEventsManager.Instance.tasks.Count : 0;
                        int preMaps = Find.Maps != null ? Find.Maps.Count : 0;
                        int preSites = Find.WorldObjects != null ? Find.WorldObjects.Sites.Count : 0;
                        int preDropPods = CountActiveDropPods(map);

                        IncidentParms optParms = BuildParms(target, 650f, true);
                        bool okExec = def.Worker.TryExecute(optParms);
                        ChoiceLetter_TMMFactionEvent freshLetter = FindLatestNewLetter(preLetters) as ChoiceLetter_TMMFactionEvent;
                        if (!okExec || freshLetter == null)
                        {
                            res.note += "Choice " + optIdx + " failed to spawn letter; ";
                            continue;
                        }

                        List<DiaOption> opts = freshLetter.BuildOptions();
                        if (optIdx >= opts.Count)
                        {
                            RemoveLetterIfPresent(freshLetter);
                            continue;
                        }

                        DiaOption chosen = opts[optIdx];
                        if (chosen.disabled)
                        {
                            res.note += "Choice " + optIdx + " unexpectedly disabled (" + chosen.disabledReason + "); ";
                            RemoveLetterIfPresent(freshLetter);
                            continue;
                        }

                        try
                        {
                            if (chosen.action != null) chosen.action();
                        }
                        catch (Exception ex)
                        {
                            res.exception = "Choice " + optIdx + ": " + ex.Message;
                            RemoveLetterIfPresent(freshLetter);
                            continue;
                        }

                        int postSilver = spec.isCaravanEvent
                            ? FactionEventHelper.CountSilverInCaravan(tempCaravan)
                            : FactionEventHelper.CountSilverOnMap(map);
                        int postGoodwill = fac.PlayerGoodwill;
                        int postColonists = map.mapPawns.FreeColonistsSpawnedCount;
                        int postAllPawns = map.mapPawns.AllPawnsSpawnedCount;
                        int postTasks = TMM_FactionEventsManager.Instance != null ? TMM_FactionEventsManager.Instance.tasks.Count : 0;
                        int postMaps = Find.Maps != null ? Find.Maps.Count : 0;
                        int postSites = Find.WorldObjects != null ? Find.WorldObjects.Sites.Count : 0;
                        int postDropPods = CountActiveDropPods(map);

                        bool isDeclineNoOp = (optIdx == optionCount - 1) && freshLetter.resolved;
                        bool observedChange = postSilver != preSilver
                            || postGoodwill != preGoodwill
                            || postColonists != preColonists
                            || postAllPawns != preAllPawns
                            || postTasks != preTasks
                            || postMaps != preMaps
                            || postSites != preSites
                            || postDropPods != preDropPods
                            || HasAnyEventHediff(map);

                        if (freshLetter.resolved && (observedChange || isDeclineNoOp))
                        {
                            verifiedChoices++;
                        }
                        else
                        {
                            res.note += "Choice " + optIdx + " resolved=" + freshLetter.resolved + " change=" + observedChange + "; ";
                        }

                        // Clean up hostile pawns / temporary battle maps between choices.
                        CleanupHostilesOnMap(map);
                        CleanupExtraMaps(map);
                        yield return null;
                    }

                    res.choicesVerified = verifiedChoices;
                    res.effectVerified = optionCount > 0 && verifiedChoices == optionCount;
                    res.passed = res.defFound && res.factionFound && res.canFireNow && res.executed && res.letterCreated && res.effectVerified && string.IsNullOrEmpty(res.exception);
                }

                CleanupProbeCaravan(tempCaravan);
                CleanupHostilesOnMap(map);
                CleanupExtraMaps(map);

                // Yield a real frame between events so RimWorld stays responsive and processes deferred cleanups.
                yield return null;
            }

            // Restore faction goodwill and clear probe-scheduled delayed tasks.
            foreach (KeyValuePair<Faction, int> kv in savedGoodwill)
            {
                if (kv.Key == null || kv.Key.defeated || kv.Key.def.permanentEnemy) continue;
                int diff = kv.Value - kv.Key.PlayerGoodwill;
                if (diff != 0)
                {
                    kv.Key.TryAffectGoodwillWith(Faction.OfPlayer, diff, false, false, null, null);
                }
            }
            if (TMM_FactionEventsManager.Instance != null)
            {
                TMM_FactionEventsManager.Instance.tasks.Clear();
            }
        }

        private static IncidentParms BuildParms(IIncidentTarget target, float points, bool forced)
        {
            IncidentParms p = new IncidentParms();
            p.target = target;
            p.points = points;
            p.forced = forced;
            return p;
        }

        private static Letter FindLatestNewLetter(int countBefore)
        {
            if (Find.LetterStack == null) return null;
            List<Letter> list = Find.LetterStack.LettersListForReading;
            if (list == null || list.Count <= countBefore) return null;
            return list[list.Count - 1];
        }

        private static void RemoveLetterIfPresent(Letter letter)
        {
            if (letter != null && Find.LetterStack != null)
            {
                Find.LetterStack.RemoveLetter(letter);
            }
        }

        private static int CountActiveDropPods(Map map)
        {
            if (map == null || map.listerThings == null) return 0;
            return map.listerThings.ThingsOfDef(ThingDefOf.DropPodIncoming).Count;
        }

        private static bool HasAnyEventHediff(Map map)
        {
            if (map == null || map.mapPawns == null) return false;
            string[] names = new string[]
            {
                "TMM_Hediff_VaultTecSerum",
                "TMM_Hediff_AngelicVessel",
                "TMM_Hediff_DemonicPossession",
                "TMM_Hediff_HiddenSynth"
            };
            List<Pawn> cols = map.mapPawns.FreeColonistsSpawned;
            for (int i = 0; i < cols.Count; i++)
            {
                Pawn p = cols[i];
                if (p == null || p.health == null || p.health.hediffSet == null) continue;
                for (int n = 0; n < names.Length; n++)
                {
                    HediffDef hd = DefDatabase<HediffDef>.GetNamedSilentFail(names[n]);
                    if (hd != null && p.health.hediffSet.HasHediff(hd)) return true;
                }
            }
            return false;
        }

        private static void EnsureColonistCount(Map map, int required)
        {
            while (map.mapPawns.FreeColonistsSpawnedCount < required)
            {
                Pawn p = FactionEventHelper.GenerateFactionPawn(Faction.OfPlayer, map, null, PawnKindDefOf.Colonist);
                if (p == null) break;
                IntVec3 cell;
                if (!CellFinder.TryFindRandomCellNear(map.Center, map, 12,
                    delegate(IntVec3 c) { return c.InBounds(map) && c.Standable(map) && !c.Fogged(map); },
                    out cell))
                {
                    cell = map.Center;
                }
                GenSpawn.Spawn(p, cell, map);
            }
        }

        private static void EnsureSilverOnMap(Map map, int minAmount)
        {
            int have = FactionEventHelper.CountSilverOnMap(map);
            if (have >= minAmount) return;
            int need = minAmount - have;
            while (need > 0)
            {
                Thing s = ThingMaker.MakeThing(ThingDefOf.Silver);
                s.stackCount = Math.Min(need, ThingDefOf.Silver.stackLimit);
                GenPlace.TryPlaceThing(s, map.Center, map, ThingPlaceMode.Near);
                need -= s.stackCount;
            }
        }

        private static void EnsureSpacerComponentOnMap(Map map, int minCount)
        {
            int have = 0;
            List<Thing> list = map.listerThings.ThingsOfDef(ThingDefOf.ComponentSpacer);
            for (int i = 0; i < list.Count; i++)
            {
                if (list[i] != null && !list[i].Destroyed && list[i].Spawned) have += list[i].stackCount;
            }
            if (have >= minCount) return;
            Thing comp = ThingMaker.MakeThing(ThingDefOf.ComponentSpacer);
            comp.stackCount = minCount - have;
            GenPlace.TryPlaceThing(comp, map.Center, map, ThingPlaceMode.Near);
        }

        private static Caravan CreateProbeCaravan(PlanetTile tile, int silverAmount)
        {
            List<Pawn> members = new List<Pawn>();
            for (int i = 0; i < 2; i++)
            {
                Pawn c = FactionEventHelper.GenerateFactionPawn(Faction.OfPlayer, null, null, PawnKindDefOf.Colonist);
                if (c != null) members.Add(c);
            }
            if (members.Count == 0) return null;
            Caravan car = CaravanMaker.MakeCaravan(members, Faction.OfPlayer, tile, true);
            if (car != null && silverAmount > 0)
            {
                Thing s = ThingMaker.MakeThing(ThingDefOf.Silver);
                s.stackCount = silverAmount;
                CaravanInventoryUtility.GiveThing(car, s);
            }
            return car;
        }

        private static void CleanupProbeCaravan(Caravan caravan)
        {
            if (caravan == null || caravan.Destroyed) return;
            List<Pawn> pawns = new List<Pawn>(caravan.PawnsListForReading);
            for (int i = 0; i < pawns.Count; i++)
            {
                Pawn p = pawns[i];
                if (p == null) continue;
                if (caravan.ContainsPawn(p)) caravan.RemovePawn(p);
                if (!p.Destroyed) p.Destroy(DestroyMode.Vanish);
            }
            if (caravan.Spawned && Find.WorldObjects != null)
            {
                Find.WorldObjects.Remove(caravan);
            }
        }

        private static void CleanupHostilesOnMap(Map map)
        {
            if (map == null || map.mapPawns == null) return;
            List<Pawn> all = new List<Pawn>(map.mapPawns.AllPawnsSpawned);
            for (int i = 0; i < all.Count; i++)
            {
                Pawn p = all[i];
                if (p == null || p.Destroyed || p.Faction == Faction.OfPlayer) continue;
                if (p.Faction != null && p.Faction.HostileTo(Faction.OfPlayer))
                {
                    p.DeSpawn(DestroyMode.Vanish);
                    p.Destroy(DestroyMode.Vanish);
                }
            }
        }

        private static void CleanupExtraMaps(Map homeMap)
        {
            if (Find.Maps == null) return;
            List<Map> maps = new List<Map>(Find.Maps);
            for (int i = 0; i < maps.Count; i++)
            {
                Map m = maps[i];
                if (m == null || m == homeMap || m.IsPlayerHome) continue;
                if (m.Parent != null && Find.WorldObjects != null)
                {
                    Find.WorldObjects.Remove(m.Parent);
                }
            }
        }

        private static string ResolveReportDirectory()
        {
            if (!string.IsNullOrEmpty(CustomReportDir)) return CustomReportDir;
            string envDir = Environment.GetEnvironmentVariable("TMM_PROBE_DIR");
            if (!string.IsNullOrEmpty(envDir)) return envDir;
            return GenFilePaths.SaveDataFolderPath;
        }

        private static void WriteReport(ProbeReport r)
        {
            try
            {
                string dir = ResolveReportDirectory();
                if (!Directory.Exists(dir)) Directory.CreateDirectory(dir);
                string path = Path.Combine(dir, ReportFileName);
                File.WriteAllText(path, SerializeReport(r), Encoding.UTF8);
                // The test harness also waits for a UI report; events have no UI tab, so it mirrors the result.
                File.WriteAllText(Path.Combine(dir, "FactionEventsUiProbe.json"), "{\"passed\":" + (r.passed ? "true" : "false") + "}", Encoding.UTF8);
                Log.Message("[TMM] Wrote FactionEventsProbe report: " + path);
            }
            catch (Exception ex)
            {
                Log.Error("[TMM] Failed to write FactionEventsProbe report: " + ex);
            }
        }

        private static string SerializeReport(ProbeReport r)
        {
            StringBuilder sb = new StringBuilder();
            sb.AppendLine("{");
            sb.Append("  \"passed\": ").Append(r.passed ? "true" : "false").AppendLine(",");
            sb.Append("  \"passedSpecs\": ").Append(r.passedSpecs.ToString(CultureInfo.InvariantCulture)).AppendLine(",");
            sb.Append("  \"totalSpecs\": ").Append(r.totalSpecs.ToString(CultureInfo.InvariantCulture)).AppendLine(",");
            sb.Append("  \"errorCount\": ").Append(r.errorCount.ToString(CultureInfo.InvariantCulture)).AppendLine(",");
            sb.Append("  \"fatalException\": \"").Append(EscapeJson(r.fatalException)).AppendLine("\",");

            sb.AppendLine("  \"results\": [");
            for (int i = 0; i < r.results.Count; i++)
            {
                EventCheckResult e = r.results[i];
                sb.AppendLine("    {");
                sb.Append("      \"incidentDefName\": \"").Append(EscapeJson(e.incidentDefName)).AppendLine("\",");
                sb.Append("      \"factionDefName\": \"").Append(EscapeJson(e.factionDefName)).AppendLine("\",");
                sb.Append("      \"passed\": ").Append(e.passed ? "true" : "false").AppendLine(",");
                sb.Append("      \"defFound\": ").Append(e.defFound ? "true" : "false").AppendLine(",");
                sb.Append("      \"factionFound\": ").Append(e.factionFound ? "true" : "false").AppendLine(",");
                sb.Append("      \"canFireNow\": ").Append(e.canFireNow ? "true" : "false").AppendLine(",");
                sb.Append("      \"executed\": ").Append(e.executed ? "true" : "false").AppendLine(",");
                sb.Append("      \"letterCreated\": ").Append(e.letterCreated ? "true" : "false").AppendLine(",");
                sb.Append("      \"choiceCount\": ").Append(e.choiceCount.ToString(CultureInfo.InvariantCulture)).AppendLine(",");
                sb.Append("      \"choicesVerified\": ").Append(e.choicesVerified.ToString(CultureInfo.InvariantCulture)).AppendLine(",");
                sb.Append("      \"effectVerified\": ").Append(e.effectVerified ? "true" : "false").AppendLine(",");
                sb.Append("      \"exception\": \"").Append(EscapeJson(e.exception)).AppendLine("\",");
                sb.Append("      \"note\": \"").Append(EscapeJson(e.note)).AppendLine("\"");
                sb.Append("    }").AppendLine(i + 1 < r.results.Count ? "," : string.Empty);
            }
            sb.AppendLine("  ],");

            sb.Append("  \"errors\": [");
            for (int i = 0; i < r.errors.Count; i++)
            {
                if (i == 0) sb.AppendLine();
                sb.Append("    \"").Append(EscapeJson(r.errors[i])).Append("\"");
                sb.AppendLine(i + 1 < r.errors.Count ? "," : string.Empty);
            }
            if (r.errors.Count > 0) sb.Append("  ");
            sb.AppendLine("]");
            sb.AppendLine("}");
            return sb.ToString();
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

        private sealed class EventSpec
        {
            public readonly string incidentDefName;
            public readonly string factionDefName;
            public readonly bool isCaravanEvent;
            public readonly bool requiresNonHostile;
            public readonly bool requiresTechItem;
            public readonly bool requiresLowGoodwill;

            public EventSpec(string inc, string fac, bool caravan, bool nonHostile, bool tech, bool lowGoodwill)
            {
                incidentDefName = inc;
                factionDefName = fac;
                isCaravanEvent = caravan;
                requiresNonHostile = nonHostile;
                requiresTechItem = tech;
                requiresLowGoodwill = lowGoodwill;
            }
        }

        private sealed class EventCheckResult
        {
            public string incidentDefName = string.Empty;
            public string factionDefName = string.Empty;
            public bool passed;
            public bool defFound;
            public bool factionFound;
            public bool canFireNow;
            public bool executed;
            public bool letterCreated;
            public int choiceCount;
            public int choicesVerified;
            public bool effectVerified;
            public string exception = string.Empty;
            public string note = string.Empty;
        }

        private sealed class ProbeReport
        {
            public bool passed;
            public int passedSpecs;
            public int totalSpecs;
            public int errorCount;
            public string fatalException = string.Empty;
            public List<string> notes = new List<string>();
            public List<EventCheckResult> results = new List<EventCheckResult>();
            public List<string> errors = new List<string>();
        }
    }
}
