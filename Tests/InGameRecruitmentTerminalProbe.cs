// Only installed in an isolated disposable game profile.
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using RimWorld;
using TurboMegaMod;
using Verse;

[StaticConstructorOnStartup]
public static class RecruitmentTerminalProbeLaunch
{
    static RecruitmentTerminalProbeLaunch()
    {
        if (Environment.GetCommandLineArgs().Contains("-tmm-recruit-term-reload"))
        {
            LongEventHandler.ExecuteWhenFinished(() => GameDataSaveLoader.LoadGame("TMM-RecruitOrder"));
        }
    }
}

public sealed class RecruitmentTerminalProbe : MapComponent
{
    private int stage;
    private int tick;
    private Building_RecruitmentTerminal terminal;
    private int expectedOrderedPawnId;
    private int expectedSilverAfterHire;
    private int reloadLettersAfter;
    private int waitArrivalTicks;
    private readonly List<string> checks = new List<string>();
    private readonly List<string> errors = new List<string>();

    public RecruitmentTerminalProbe(Map map) : base(map) { }

    public override void ExposeData()
    {
        base.ExposeData();
        Scribe_References.Look(ref terminal, "rt_terminal");
        Scribe_Values.Look(ref expectedOrderedPawnId, "rt_ordPawn");
        Scribe_Values.Look(ref expectedSilverAfterHire, "rt_silver");
    }

    private static bool Fresh() { return Environment.GetCommandLineArgs().Contains("-tmm-recruit-term-fresh"); }
    private static bool Reload() { return Environment.GetCommandLineArgs().Contains("-tmm-recruit-term-reload"); }

    private static int CountRecruitLetters()
    {
        if (Find.LetterStack == null) return 0;
        string targetTitle = "TMM_Recruit_ArrivedTitle".Translate().ToString();
        return Find.LetterStack.LettersListForReading.Count(l => l != null && l.Label.ToString() == targetTitle);
    }

    private void Assert(bool cond, string name, string detail)
    {
        checks.Add(name + "=" + cond + " (" + detail + ")");
        if (!cond) errors.Add(name + ": " + detail);
    }

    public override void MapComponentTick()
    {
        if (!Fresh() && !Reload()) return;
        tick++;

        if (Fresh() && stage == 0 && tick == 10)
        {
            stage = 1;
            WorldComponent_RecruitmentTerminal state = WorldComponent_RecruitmentTerminal.Instance;
            Assert(state != null, "StateExists", "ok");

            IntVec3 pos = CellFinder.StandableCellNear(map.Center, map, 12);
            ThingDef termDef = DefDatabase<ThingDef>.GetNamed("TMM_RecruitmentTerminal");
            terminal = (Building_RecruitmentTerminal)ThingMaker.MakeThing(termDef);
            terminal.SetFaction(Faction.OfPlayer);
            GenSpawn.Spawn(terminal, pos, map, Rot4.South);

            // Clear any existing silver and create stockpile with 25000 silver
            foreach (Thing s in map.listerThings.ThingsOfDef(ThingDefOf.Silver).ToArray())
            {
                if (!s.Destroyed) s.Destroy();
            }
            IntVec3 stockCell = CellFinder.StandableCellNear(pos + new IntVec3(4, 0, 0), map, 8);
            Zone_Stockpile stock = new Zone_Stockpile(StorageSettingsPreset.DefaultStockpile, map.zoneManager);
            map.zoneManager.RegisterZone(stock);
            for (int dx = -4; dx <= 4; dx++)
                for (int dz = -4; dz <= 4; dz++)
                {
                    IntVec3 c = stockCell + new IntVec3(dx, 0, dz);
                    if (c.InBounds(map) && c.Standable(map) && map.zoneManager.ZoneAt(c) == null) stock.AddCell(c);
                }
            int remaining = 25000;
            while (remaining > 0)
            {
                int chunk = Math.Min(remaining, ThingDefOf.Silver.stackLimit);
                Thing silver = ThingMaker.MakeThing(ThingDefOf.Silver);
                silver.stackCount = chunk;
                GenPlace.TryPlaceThing(silver, stockCell, map, ThingPlaceMode.Near);
                remaining -= chunk;
            }

            // 1. Test 4 skills, free age range (22..29), xenotype (if Biotech), and independent FullyHealthy + Bionics
            var filter1 = new RecruitmentFilterState
            {
                Gender = Gender.Female,
                MinAge = 22,
                MaxAge = 29,
                Xenotype = ModsConfig.BiotechActive ? DefDatabase<XenotypeDef>.GetNamedSilentFail("Baseliner") : null,
                Health = HealthRequirement.FullyHealthy,
                Implants = ImplantRequirement.Bionics
            };
            filter1.Skills[0].Skill = SkillDefOf.Shooting; filter1.Skills[0].Level = 1;
            filter1.Skills[1].Skill = SkillDefOf.Melee; filter1.Skills[1].Level = 1;
            filter1.Skills[2].Skill = SkillDefOf.Construction; filter1.Skills[2].Level = 1;
            filter1.Skills[3].Skill = SkillDefOf.Medicine; filter1.Skills[3].Level = 1;

            RecruitmentPriceQuote q1 = WorldComponent_RecruitmentTerminal.GetQuote(filter1);
            int silver0 = StoryPayment.CountInColonyStockpiles(map, ThingDefOf.Silver);
            string err;
            bool ok1 = state.TrySearchCandidates(map, filter1, out err);
            int silver1 = StoryPayment.CountInColonyStockpiles(map, ThingDefOf.Silver);
            Assert(ok1 && state.HasActivePair && silver1 == silver0 - q1.ApplicationFee,
                "Search1_4SkillsBionicsHealthy", err ?? ("silver=" + silver1));
            Assert(state.HasActivePair && state.CandidateA.health.hediffSet.hediffs.Any(h => h.def.defName.IndexOf("Bionic", StringComparison.OrdinalIgnoreCase) >= 0),
                "CandidateHasBionicWhileFullyHealthy", "ok");

            // 2. Paid pair refresh (different filter) deducts 2nd search fee and replaces pair
            int prevA = state.HasActivePair ? state.CandidateA.thingIDNumber : -1;
            int prevB = state.HasActivePair ? state.CandidateB.thingIDNumber : -1;
            var filter2 = new RecruitmentFilterState
            {
                Gender = Gender.Male,
                MinAge = 25,
                MaxAge = 40,
                Health = HealthRequirement.NoChronicOrSevere,
                Implants = ImplantRequirement.None
            };
            RecruitmentPriceQuote q2 = WorldComponent_RecruitmentTerminal.GetQuote(filter2);
            bool ok2 = state.TrySearchCandidates(map, filter2, out err);
            int silver2 = StoryPayment.CountInColonyStockpiles(map, ThingDefOf.Silver);
            Assert(ok2 && state.HasActivePair && state.CandidateA.thingIDNumber != prevA && state.CandidateB.thingIDNumber != prevB && silver2 == silver1 - q2.ApplicationFee,
                "PaidPairRefreshReplacedPair", "silver=" + silver2);

            // 3. Failed repeat search preserves pair & silver
            int curA = state.CandidateA.thingIDNumber;
            bool failRepeat = !state.TrySearchCandidates(map, filter2, out err, _ => false);
            int silverAfterFail = StoryPayment.CountInColonyStockpiles(map, ThingDefOf.Silver);
            Assert(failRepeat && state.CandidateA.thingIDNumber == curA && silverAfterFail == silver2,
                "FailedRepeatPreservesPair", "silver=" + silverAfterFail);

            // 4. Hire candidate + repeated click check -> save paid order BEFORE arrival!
            Pawn chosen = state.CandidateA;
            int hireFee = state.LockedHireFee;
            bool hired = state.TryHireCandidate(map, chosen, out err);
            int silverAfterHire = StoryPayment.CountInColonyStockpiles(map, ThingDefOf.Silver);
            bool repeatHireBlocked = !state.TryHireCandidate(map, chosen, out err);
            int silverAfterRepeatHire = StoryPayment.CountInColonyStockpiles(map, ThingDefOf.Silver);
            Assert(hired && repeatHireBlocked && state.PendingArrivalCount == 1 && silverAfterHire == silver2 - hireFee && silverAfterRepeatHire == silverAfterHire,
                "HireAndRepeatClickSafe", "silver=" + silverAfterHire);

            expectedOrderedPawnId = chosen.thingIDNumber;
            expectedSilverAfterHire = silverAfterHire;
            GameDataSaveLoader.SaveGame("TMM-RecruitOrder");
            WriteReport("RecruitmentFreshProbe.json");
        }
        else if (Reload() && stage == 0 && tick == 10)
        {
            stage = 1;
            WorldComponent_RecruitmentTerminal state = WorldComponent_RecruitmentTerminal.Instance;
            Assert(state != null && state.PendingArrivalCount == 1, "ReloadPaidOrderPreserved", "pending=" + (state != null ? state.PendingArrivalCount : -1));

            // Demolish terminal before arrival
            if (terminal != null && !terminal.Destroyed) terminal.Destroy(DestroyMode.Deconstruct);

            int recruitLettersBefore = CountRecruitLetters();
            int rem = Find.TickManager.TicksGame % 30;
            if (rem != 0) Find.TickManager.DebugSetTicksGame(Find.TickManager.TicksGame + (30 - rem));
            Find.TickManager.DebugSetTicksGame(Find.TickManager.TicksGame + 360);
            state.WorldComponentTick();

            reloadLettersAfter = CountRecruitLetters();

            // Calling WorldComponentTick again must NOT duplicate spawn or letter
            Find.TickManager.DebugSetTicksGame(Find.TickManager.TicksGame + 30);
            state.WorldComponentTick();
            int recruitLettersRepeat = CountRecruitLetters();
            Assert(recruitLettersRepeat == reloadLettersAfter && recruitLettersRepeat == recruitLettersBefore + 1 && state.PendingArrivalCount == 0,
                "NoDuplicateSpawnOrLetter", "recruitLetters=" + (recruitLettersRepeat - recruitLettersBefore) + ",pending=" + state.PendingArrivalCount);

            stage = 2;
            waitArrivalTicks = 0;
            Find.TickManager.CurTimeSpeed = TimeSpeed.Ultrafast;
        }
        else if (Reload() && stage == 2)
        {
            waitArrivalTicks++;
            WorldComponent_RecruitmentTerminal state = WorldComponent_RecruitmentTerminal.Instance;
            Pawn arrived = map.mapPawns.FreeColonistsSpawned.FirstOrDefault(p => p.thingIDNumber == expectedOrderedPawnId);
            if (arrived != null && arrived.Spawned && arrived.Faction == Faction.OfPlayer)
            {
                int count = map.mapPawns.FreeColonistsSpawned.Count(p => p.thingIDNumber == expectedOrderedPawnId);
                int recruitLettersNow = CountRecruitLetters();
                Assert(count == 1 && (state == null || state.PendingArrivalCount == 0) && recruitLettersNow == reloadLettersAfter,
                    "ReloadOrderArrivedOnce", "arrived=True,count=" + count + ",recruitLetters=" + recruitLettersNow + "/" + reloadLettersAfter + ",ticks=" + waitArrivalTicks);
                WriteReport("RecruitmentReloadProbe.json");
                stage = 3;
            }
            else if (waitArrivalTicks > 2500)
            {
                Assert(false, "ReloadOrderArrivedOnce", "arrived=False,timeoutTicks=" + waitArrivalTicks);
                WriteReport("RecruitmentReloadProbe.json");
                stage = 3;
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
