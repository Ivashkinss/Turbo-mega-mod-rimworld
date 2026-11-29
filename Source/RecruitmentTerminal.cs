using System;
using System.Collections.Generic;
using System.Linq;
using RimWorld;
using RimWorld.Planet;
using UnityEngine;
using Verse;

namespace TurboMegaMod
{
    public sealed class RecruitmentSkillFilter
    {
        public SkillDef Skill;
        public int Level = 8;
    }

    public sealed class RecruitmentFilterState
    {
        public Gender? Gender;
        public int? MinAge;
        public int? MaxAge;
        public XenotypeDef Xenotype;
        public HealthRequirement Health = HealthRequirement.Any;
        public ImplantRequirement Implants = ImplantRequirement.Any;
        public readonly RecruitmentSkillFilter[] Skills = new[]
        {
            new RecruitmentSkillFilter(),
            new RecruitmentSkillFilter(),
            new RecruitmentSkillFilter(),
            new RecruitmentSkillFilter()
        };

        public static XenotypePricingTier ClassifyXenotype(XenotypeDef def)
        {
            if (def == null || !ModsConfig.BiotechActive) return XenotypePricingTier.Any;
            switch (def.defName)
            {
                case "Baseliner":
                case "Genie":
                case "Dirtmole":
                case "Hussar":
                case "Neanderthal":
                case "Pigskin":
                case "Yttakin":
                case "Impid":
                    return XenotypePricingTier.Common;
                default:
                    return XenotypePricingTier.Rare;
            }
        }

        public RecruitmentPricingRequest ToPricingRequest()
        {
            var skills = new List<int>();
            var seen = new HashSet<SkillDef>();
            for (int i = 0; i < Skills.Length; i++)
            {
                SkillDef s = Skills[i].Skill;
                if (s != null && seen.Add(s))
                {
                    skills.Add(Mathf.Clamp(Skills[i].Level, RecruitmentPricing.MinSkillLevel, RecruitmentPricing.MaxSkillLevel));
                }
            }

            int? ageSpan = (MinAge.HasValue && MaxAge.HasValue)
                ? (int?)RecruitmentPricing.AgeSpanFromRange(Math.Min(MinAge.Value, MaxAge.Value), Math.Max(MinAge.Value, MaxAge.Value))
                : null;

            return new RecruitmentPricingRequest(
                skills,
                ageSpan,
                Gender.HasValue,
                ClassifyXenotype(Xenotype),
                Health,
                Implants);
        }
    }

    public sealed class PendingRecruitmentArrival : IExposable
    {
        public Pawn pawn;
        public MapParent mapParent;
        public int arrivalTick;

        public void ExposeData()
        {
            Scribe_References.Look(ref pawn, "pawn");
            Scribe_References.Look(ref mapParent, "mapParent");
            Scribe_Values.Look(ref arrivalTick, "arrivalTick");
        }
    }

    public sealed class WorldComponent_RecruitmentTerminal : WorldComponent
    {
        private const int ArrivalDelayTicks = 300;
        private Pawn candidateA;
        private Pawn candidateB;
        private int lockedHireFee;
        private List<PendingRecruitmentArrival> pendingArrivals = new List<PendingRecruitmentArrival>();

        public WorldComponent_RecruitmentTerminal(World world) : base(world) { }

        public Pawn CandidateA { get { return candidateA; } }
        public Pawn CandidateB { get { return candidateB; } }
        public int LockedHireFee { get { return lockedHireFee; } }
        public bool HasActivePair { get { return candidateA != null && candidateB != null && !candidateA.Dead && !candidateB.Dead && !candidateA.Destroyed && !candidateB.Destroyed; } }
        public int PendingArrivalCount { get { return pendingArrivals == null ? 0 : pendingArrivals.Count; } }

        public static WorldComponent_RecruitmentTerminal Instance
        {
            get { return Find.World == null ? null : Find.World.GetComponent<WorldComponent_RecruitmentTerminal>(); }
        }

        public static RecruitmentPriceQuote GetQuote(RecruitmentFilterState filter)
        {
            if (filter == null) filter = new RecruitmentFilterState();
            return RecruitmentPricing.Calculate(filter.ToPricingRequest());
        }

        public bool TrySearchCandidates(Map map, RecruitmentFilterState filter, out string errorMessage, Func<Pawn, bool> extraTestFilter = null)
        {
            errorMessage = null;
            if (map == null)
            {
                errorMessage = "No active map.";
                return false;
            }
            if (filter == null) filter = new RecruitmentFilterState();

            RecruitmentPriceQuote quote = GetQuote(filter);
            int available = StoryPayment.CountInColonyStockpiles(map, ThingDefOf.Silver);
            if (available < quote.ApplicationFee)
            {
                errorMessage = "TMM_Recruit_NoSilver".Translate(quote.ApplicationFee, available);
                return false;
            }

            Pawn first = null;
            Pawn second = null;
            for (int attempt = 0; attempt < 40; attempt++)
            {
                Pawn candidate = TryGenerateMatchingCandidate(filter, extraTestFilter);
                if (candidate == null) continue;

                if (first == null)
                {
                    first = candidate;
                }
                else if (candidate.thingIDNumber != first.thingIDNumber && candidate.Name.ToStringFull != first.Name.ToStringFull)
                {
                    second = candidate;
                    break;
                }
                else
                {
                    SaveHygiene.DiscardUnused(candidate);
                }
            }

            if (first == null || second == null)
            {
                if (first != null) SaveHygiene.DiscardUnused(first);
                if (second != null) SaveHygiene.DiscardUnused(second);
                errorMessage = "TMM_Recruit_SearchFailed".Translate();
                return false;
            }

            Pawn oldA = candidateA;
            Pawn oldB = candidateB;
            int deducted;
            bool paid = StoryPayment.TryDeductFromColonyStockpiles(map, ThingDefOf.Silver, quote.ApplicationFee, out deducted, delegate
            {
                Find.WorldPawns.PassToWorld(first, PawnDiscardDecideMode.KeepForever);
                Find.WorldPawns.PassToWorld(second, PawnDiscardDecideMode.KeepForever);
                candidateA = first;
                candidateB = second;
                lockedHireFee = quote.HireFee;
            });

            if (!paid)
            {
                SaveHygiene.DiscardUnused(first);
                SaveHygiene.DiscardUnused(second);
                errorMessage = "TMM_Recruit_NoSilver".Translate(quote.ApplicationFee, StoryPayment.CountInColonyStockpiles(map, ThingDefOf.Silver));
                return false;
            }

            if (oldA != null) SaveHygiene.DiscardUnused(oldA);
            if (oldB != null) SaveHygiene.DiscardUnused(oldB);
            return true;
        }

        public bool TryHireCandidate(Map map, Pawn chosen, out string errorMessage)
        {
            errorMessage = null;
            if (map == null || chosen == null || !HasActivePair || (chosen != candidateA && chosen != candidateB))
            {
                errorMessage = "Candidate is no longer available.";
                return false;
            }

            int fee = lockedHireFee;
            int available = StoryPayment.CountInColonyStockpiles(map, ThingDefOf.Silver);
            if (available < fee)
            {
                errorMessage = "TMM_Recruit_NoSilver".Translate(fee, available);
                return false;
            }

            Pawn other = chosen == candidateA ? candidateB : candidateA;
            int deducted;
            bool paid = StoryPayment.TryDeductFromColonyStockpiles(map, ThingDefOf.Silver, fee, out deducted, delegate
            {
                pendingArrivals.Add(new PendingRecruitmentArrival
                {
                    pawn = chosen,
                    mapParent = map.Parent,
                    arrivalTick = Find.TickManager.TicksGame + ArrivalDelayTicks
                });
                candidateA = null;
                candidateB = null;
                lockedHireFee = 0;
            });

            if (!paid)
            {
                errorMessage = "TMM_Recruit_NoSilver".Translate(fee, StoryPayment.CountInColonyStockpiles(map, ThingDefOf.Silver));
                return false;
            }

            if (other != null) SaveHygiene.DiscardUnused(other);
            return true;
        }

        private static Pawn TryGenerateMatchingCandidate(RecruitmentFilterState filter, Func<Pawn, bool> extraTestFilter)
        {
            int? minA = filter.MinAge;
            int? maxA = filter.MaxAge;
            float? fixedAge = (minA.HasValue && maxA.HasValue)
                ? (float?)Rand.Range((float)Math.Min(minA.Value, maxA.Value), (float)Math.Max(minA.Value, maxA.Value))
                : null;
            XenotypeDef forcedXeno = ModsConfig.BiotechActive ? filter.Xenotype : null;

            PawnGenerationRequest req = new PawnGenerationRequest(
                PawnKindDefOf.Colonist,
                null,
                PawnGenerationContext.NonPlayer,
                -1,
                forceGenerateNewPawn: true,
                allowDead: false,
                allowDowned: false,
                canGeneratePawnRelations: false,
                mustBeCapableOfViolence: false,
                colonistRelationChanceFactor: 0f,
                fixedBiologicalAge: fixedAge,
                fixedGender: filter.Gender,
                forcedXenotype: forcedXeno);

            Pawn pawn = PawnGenerator.GeneratePawn(req);
            if (pawn == null) return null;

            ApplyRequestedImplants(pawn, filter.Implants);

            if (!MatchesFilters(pawn, filter, extraTestFilter))
            {
                SaveHygiene.DiscardUnused(pawn);
                return null;
            }
            return pawn;
        }

        private static void ApplyRequestedImplants(Pawn pawn, ImplantRequirement req)
        {
            if (pawn == null || pawn.health == null || pawn.health.hediffSet == null) return;
            if (req == ImplantRequirement.SimpleProsthetics && !HasImplantTier(pawn, false))
            {
                HediffDef def = DefDatabase<HediffDef>.GetNamedSilentFail("SimpleProstheticArm");
                BodyPartRecord part = pawn.RaceProps.body.AllParts.FirstOrDefault(p => p.def == BodyPartDefOf.Shoulder);
                if (def != null && part != null) pawn.health.AddHediff(def, part);
            }
            else if (req == ImplantRequirement.Bionics && !HasImplantTier(pawn, true))
            {
                HediffDef def = DefDatabase<HediffDef>.GetNamedSilentFail("BionicEye");
                BodyPartRecord part = pawn.RaceProps.body.AllParts.FirstOrDefault(p => p.def == BodyPartDefOf.Eye);
                if (def != null && part != null) pawn.health.AddHediff(def, part);
            }
        }

        private static bool IsImplantHediff(Hediff h)
        {
            return h is Hediff_AddedPart || h is Hediff_Implant;
        }

        private static bool HasImplantTier(Pawn pawn, bool bionicOnly)
        {
            if (pawn == null || pawn.health == null || pawn.health.hediffSet == null) return false;
            List<Hediff> hediffs = pawn.health.hediffSet.hediffs;
            for (int i = 0; i < hediffs.Count; i++)
            {
                Hediff h = hediffs[i];
                if (h == null || !IsImplantHediff(h)) continue;
                if (!bionicOnly) return true;
                if (h.def != null && h.def.defName.IndexOf("Bionic", StringComparison.OrdinalIgnoreCase) >= 0) return true;
            }
            return false;
        }

        private static bool MatchesFilters(Pawn pawn, RecruitmentFilterState filter, Func<Pawn, bool> extraTestFilter)
        {
            if (filter.Gender.HasValue && pawn.gender != filter.Gender.Value) return false;
            if (filter.MinAge.HasValue && filter.MaxAge.HasValue)
            {
                int min = Math.Min(filter.MinAge.Value, filter.MaxAge.Value);
                int max = Math.Max(filter.MinAge.Value, filter.MaxAge.Value);
                int age = pawn.ageTracker.AgeBiologicalYears;
                if (age < min || age > max) return false;
            }
            if (ModsConfig.BiotechActive && filter.Xenotype != null && (pawn.genes == null || pawn.genes.Xenotype != filter.Xenotype))
            {
                return false;
            }

            if (pawn.skills != null)
            {
                for (int i = 0; i < filter.Skills.Length; i++)
                {
                    SkillDef sDef = filter.Skills[i].Skill;
                    if (sDef == null) continue;
                    SkillRecord rec = pawn.skills.GetSkill(sDef);
                    if (rec == null || rec.TotallyDisabled || rec.Level < filter.Skills[i].Level) return false;
                }
            }

            if (filter.Implants == ImplantRequirement.None && HasImplantTier(pawn, false)) return false;
            if (filter.Implants == ImplantRequirement.SimpleProsthetics && !HasImplantTier(pawn, false)) return false;
            if (filter.Implants == ImplantRequirement.Bionics && !HasImplantTier(pawn, true)) return false;

            if (filter.Health != HealthRequirement.Any && pawn.health != null && pawn.health.hediffSet != null)
            {
                List<Hediff> hediffs = pawn.health.hediffSet.hediffs;
                for (int i = 0; i < hediffs.Count; i++)
                {
                    Hediff h = hediffs[i];
                    if (h == null) continue;
                    // Healthy implants are independent from health requirements.
                    if (IsImplantHediff(h) && !h.def.chronic && !h.def.isBad) continue;
                    if (filter.Health == HealthRequirement.FullyHealthy) return false;
                    if (filter.Health == HealthRequirement.NoChronicOrSevere && (h.def.chronic || h.def.isBad || h is Hediff_MissingPart || h is Hediff_Addiction))
                    {
                        return false;
                    }
                }
            }

            if (extraTestFilter != null && !extraTestFilter(pawn)) return false;
            return true;
        }

        public override void WorldComponentTick()
        {
            if (pendingArrivals == null || pendingArrivals.Count == 0) return;
            if (Find.TickManager.TicksGame % 30 != 0) return;

            for (int i = pendingArrivals.Count - 1; i >= 0; i--)
            {
                PendingRecruitmentArrival entry = pendingArrivals[i];
                if (entry == null || entry.pawn == null || entry.pawn.Dead || entry.pawn.Destroyed)
                {
                    pendingArrivals.RemoveAt(i);
                    continue;
                }
                Pawn pawn = entry.pawn;
                if (pawn.Spawned)
                {
                    pendingArrivals.RemoveAt(i);
                    continue;
                }
                if (Find.TickManager.TicksGame < entry.arrivalTick) continue;

                Map targetMap = (entry.mapParent != null && entry.mapParent.HasMap)
                    ? entry.mapParent.Map
                    : Find.AnyPlayerHomeMap;
                if (targetMap == null) continue;

                if (TryDeliverByShuttle(pawn, targetMap))
                {
                    pendingArrivals.RemoveAt(i);
                    Find.LetterStack.ReceiveLetter(
                        "TMM_Recruit_ArrivedTitle".Translate(),
                        "TMM_Recruit_ArrivedShuttleText".Translate(pawn.LabelShortCap),
                        LetterDefOf.PositiveEvent,
                        new LookTargets(targetMap.Center, targetMap));
                    continue;
                }

                if (TryDeliverOnFoot(pawn, targetMap))
                {
                    pendingArrivals.RemoveAt(i);
                    Find.LetterStack.ReceiveLetter(
                        "TMM_Recruit_ArrivedTitle".Translate(),
                        "TMM_Recruit_ArrivedText".Translate(pawn.LabelShortCap),
                        LetterDefOf.PositiveEvent,
                        pawn);
                }
            }
        }

        private static bool TryDeliverByShuttle(Pawn pawn, Map targetMap)
        {
            if (pawn == null || targetMap == null || targetMap.Parent == null) return false;
            if (!ModsConfig.RoyaltyActive && !ModsConfig.BiotechActive && !ModsConfig.OdysseyActive) return false;

            TransportShipDef shipDef = DefDatabase<TransportShipDef>.GetNamedSilentFail("Ship_Shuttle");
            if (shipDef == null || ThingDefOf.Shuttle == null || ShipJobDefOf.Unload == null || ShipJobDefOf.FlyAway == null) return false;

            IntVec3 spot;
            if (!TryFindSafeShuttleLandingSpot(targetMap, shipDef, out spot)) return false;

            bool wasInWorld = Find.WorldPawns.Contains(pawn);
            Faction prevFaction = pawn.Faction;
            TransportShip ship = null;
            try
            {
                if (wasInWorld) Find.WorldPawns.RemovePawn(pawn);
                if (pawn.Faction != Faction.OfPlayer) pawn.SetFaction(Faction.OfPlayer);

                Thing shuttleThing = ThingMaker.MakeThing(ThingDefOf.Shuttle);
                ship = TransportShipMaker.MakeTransportShip(shipDef, new Thing[] { pawn }, shuttleThing);
                ship.ArriveAt(spot, targetMap.Parent);
                ship.AddJob(ShipJobDefOf.Unload);
                ship.AddJob(ShipJobDefOf.FlyAway);

                if (ship.TransporterComp != null && ship.TransporterComp.innerContainer != null && ship.TransporterComp.innerContainer.Contains(pawn))
                {
                    return true;
                }
            }
            catch (Exception ex)
            {
                Log.Warning("[TMM] Recruitment shuttle delivery failed, falling back: " + ex.Message);
            }

            // Rollback ownership cleanly if shuttle setup did not complete.
            if (ship != null && ship.TransporterComp != null && ship.TransporterComp.innerContainer != null && ship.TransporterComp.innerContainer.Contains(pawn))
            {
                ship.TransporterComp.innerContainer.Remove(pawn);
            }
            if (pawn.Faction != prevFaction) pawn.SetFaction(prevFaction);
            if (!pawn.Spawned && !Find.WorldPawns.Contains(pawn))
            {
                Find.WorldPawns.PassToWorld(pawn, PawnDiscardDecideMode.KeepForever);
            }
            return false;
        }

        public static bool TryFindSafeShuttleLandingSpot(Map targetMap, TransportShipDef shipDef, out IntVec3 spot)
        {
            spot = IntVec3.Invalid;
            if (targetMap == null || ThingDefOf.Shuttle == null) return false;

            Thing blocking;
            if (DropCellFinder.TryFindShipLandingArea(targetMap, out spot, out blocking) &&
                blocking == null &&
                IsShuttleFootprintSafe(spot, targetMap, shipDef))
            {
                return true;
            }

            spot = DropCellFinder.TryFindSafeLandingSpotCloseToColony(targetMap, ThingDefOf.Shuttle.Size, Faction.OfPlayer, 2);
            if (spot.IsValid && IsShuttleFootprintSafe(spot, targetMap, shipDef))
            {
                return true;
            }

            if (DropCellFinder.FindSafeLandingSpot(
                out spot,
                Faction.OfPlayer,
                targetMap,
                distToHostiles: 35,
                distToFires: 15,
                distToEdge: 25,
                size: ThingDefOf.Shuttle.Size + new IntVec2(2, 2)) &&
                IsShuttleFootprintSafe(spot, targetMap, shipDef))
            {
                return true;
            }

            spot = IntVec3.Invalid;
            return false;
        }

        public static bool IsShuttleFootprintSafe(IntVec3 spot, Map map, TransportShipDef shipDef)
        {
            if (!spot.IsValid || map == null || ThingDefOf.Shuttle == null) return false;

            if (!IsRectSafeForShuttle(spot, map, ThingDefOf.Shuttle.defaultPlacingRot, ThingDefOf.Shuttle.Size))
            {
                return false;
            }

            if (shipDef != null && shipDef.arrivingSkyfaller != null)
            {
                if (!IsRectSafeForShuttle(spot, map, shipDef.arrivingSkyfaller.defaultPlacingRot, shipDef.arrivingSkyfaller.Size))
                {
                    return false;
                }
            }

            return true;
        }

        private static bool IsRectSafeForShuttle(IntVec3 spot, Map map, Rot4 rot, IntVec2 size)
        {
            CellRect rect = GenAdj.OccupiedRect(spot, rot, size);
            if (!rect.InBounds(map)) return false;

            foreach (IntVec3 c in rect)
            {
                if (!c.InBounds(map)) return false;
                if (c.Roofed(map) || c.Fogged(map)) return false;
                if (!c.Standable(map) || !c.Walkable(map)) return false;
                if (!c.SupportsStructureType(map, TerrainAffordanceDefOf.Light)) return false;

                TerrainDef terrain = c.GetTerrain(map);
                if (terrain == null || terrain.IsWater || terrain.exposesToVacuum) return false;

                Room room = c.GetRoom(map);
                if (room != null && !room.PsychologicallyOutdoors) return false;

                if (!DropCellFinder.IsGoodDropSpot(c, map, allowFogged: false, canRoofPunch: false, allowIndoors: false))
                {
                    return false;
                }

                List<Thing> things = c.GetThingList(map);
                for (int i = 0; i < things.Count; i++)
                {
                    Thing t = things[i];
                    if (t == null || t is Pawn) continue;
                    if (t is IActiveTransporter || t is Skyfaller) return false;
                    if (t.def.preventSkyfallersLandingOn || t.def.IsEdifice()) return false;
                    if (t.def.passability == Traversability.Impassable) return false;
                }
            }

            return true;
        }

        private static bool TryDeliverOnFoot(Pawn pawn, Map targetMap)
        {
            IntVec3 entryCell;
            if (!CellFinder.TryFindRandomEdgeCellWith(
                c => c.Standable(targetMap) && !c.Fogged(targetMap) && targetMap.reachability.CanReachColony(c),
                targetMap,
                CellFinder.EdgeRoadChance_Friendly,
                out entryCell))
            {
                // No available cell: keep WorldPawns ownership and pendingArrivals entry intact for retry.
                return false;
            }

            bool wasInWorld = Find.WorldPawns.Contains(pawn);
            Faction prevFaction = pawn.Faction;
            try
            {
                if (wasInWorld) Find.WorldPawns.RemovePawn(pawn);
                if (pawn.Faction != Faction.OfPlayer) pawn.SetFaction(Faction.OfPlayer);
                GenSpawn.Spawn(pawn, entryCell, targetMap, Rot4.Random);
            }
            catch (Exception ex)
            {
                Log.Warning("[TMM] Recruitment arrival spawn deferred: " + ex.Message);
            }

            if (!pawn.Spawned)
            {
                if (pawn.Faction != prevFaction) pawn.SetFaction(prevFaction);
                if (wasInWorld && !Find.WorldPawns.Contains(pawn))
                {
                    Find.WorldPawns.PassToWorld(pawn, PawnDiscardDecideMode.KeepForever);
                }
                return false;
            }
            return true;
        }

        public override void ExposeData()
        {
            base.ExposeData();
            Scribe_References.Look(ref candidateA, "TMM_recruitCandidateA");
            Scribe_References.Look(ref candidateB, "TMM_recruitCandidateB");
            Scribe_Values.Look(ref lockedHireFee, "TMM_recruitLockedHireFee", 0);
            Scribe_Collections.Look(ref pendingArrivals, "TMM_recruitPendingArrivals", LookMode.Deep);
            if (Scribe.mode == LoadSaveMode.PostLoadInit)
            {
                if (pendingArrivals == null) pendingArrivals = new List<PendingRecruitmentArrival>();
                pendingArrivals.RemoveAll(e => e == null || e.pawn == null || e.pawn.Dead || e.pawn.Destroyed);
                if (candidateA == null || candidateB == null) lockedHireFee = 0;
            }
        }
    }

    public sealed class Building_RecruitmentTerminal : Building
    {
        public override IEnumerable<Gizmo> GetGizmos()
        {
            foreach (Gizmo g in base.GetGizmos()) yield return g;

            CompPowerTrader power = GetComp<CompPowerTrader>();
            bool powered = power == null || power.PowerOn;
            var cmd = new Command_Action
            {
                defaultLabel = "TMM_Recruit_OpenBtn".Translate(),
                defaultDesc = "TMM_Recruit_OpenDesc".Translate(),
                icon = ContentFinder<Texture2D>.Get("UI/Commands/LaunchReport", false) ?? TexCommand.Install,
                action = delegate { Find.WindowStack.Add(new Dialog_RecruitmentTerminal(this)); }
            };
            if (!powered) cmd.Disable("TMM_Recruit_NeedPower".Translate());
            yield return cmd;
        }
    }

    public sealed class Dialog_RecruitmentTerminal : Window
    {
        private readonly Building_RecruitmentTerminal terminal;
        private readonly RecruitmentFilterState filter = new RecruitmentFilterState();
        private string statusMessage;

        public override Vector2 InitialSize { get { return new Vector2(720f, 620f); } }

        public Dialog_RecruitmentTerminal(Building_RecruitmentTerminal terminal)
        {
            this.terminal = terminal;
            doCloseX = true;
            closeOnClickedOutside = false;
            absorbInputAroundWindow = true;
        }

        public override void DoWindowContents(Rect inRect)
        {
            WorldComponent_RecruitmentTerminal state = WorldComponent_RecruitmentTerminal.Instance;
            Map map = terminal != null && terminal.Spawned ? terminal.Map : Find.CurrentMap;
            if (state == null || map == null) return;

            float y = 0f;
            Text.Font = GameFont.Medium;
            Widgets.Label(new Rect(0f, y, inRect.width, 32f), "TMM_Recruit_Title".Translate());
            y += 36f;

            Text.Font = GameFont.Small;
            int silver = StoryPayment.CountInColonyStockpiles(map, ThingDefOf.Silver);
            Widgets.Label(new Rect(0f, y, inRect.width * 0.55f, 24f), "TMM_Recruit_ColonySilver".Translate(silver));
            Widgets.Label(new Rect(inRect.width * 0.55f, y, inRect.width * 0.45f, 24f), "TMM_Recruit_PendingCount".Translate(state.PendingArrivalCount));
            y += 28f;

            DrawFilters(ref y, inRect.width);
            y += 6f;

            RecruitmentPriceQuote quote = WorldComponent_RecruitmentTerminal.GetQuote(filter);
            Widgets.Label(new Rect(0f, y, inRect.width, 24f), "TMM_Recruit_Quote".Translate(quote.ApplicationFee, quote.HireFee));
            y += 26f;

            if (Widgets.ButtonText(new Rect(0f, y, 220f, 30f), "TMM_Recruit_SearchBtn".Translate(quote.ApplicationFee)))
            {
                string err;
                statusMessage = state.TrySearchCandidates(map, filter, out err) ? null : err;
            }
            y += 36f;

            if (!string.IsNullOrEmpty(statusMessage))
            {
                GUI.color = Color.yellow;
                Widgets.Label(new Rect(0f, y, inRect.width, 24f), statusMessage);
                GUI.color = Color.white;
                y += 26f;
            }

            if (state.HasActivePair)
            {
                Widgets.Label(new Rect(0f, y, inRect.width, 24f), "TMM_Recruit_CurrentPair".Translate(state.LockedHireFee));
                y += 26f;
                float cardW = (inRect.width - 12f) * 0.5f;
                DrawCandidateCard(new Rect(0f, y, cardW, 180f), state, map, state.CandidateA);
                DrawCandidateCard(new Rect(cardW + 12f, y, cardW, 180f), state, map, state.CandidateB);
            }
            else
            {
                Widgets.Label(new Rect(0f, y, inRect.width, 24f), "TMM_Recruit_NoPair".Translate());
            }

            Text.Font = GameFont.Tiny;
            GUI.color = Color.gray;
            Widgets.Label(new Rect(0f, inRect.height - 22f, inRect.width, 20f), "TMM_Recruit_V1Note".Translate());
            GUI.color = Color.white;
            Text.Font = GameFont.Small;
        }

        private void DrawFilters(ref float y, float width)
        {
            string genderLabel = !filter.Gender.HasValue ? "TMM_Recruit_GenderAny".Translate().ToString() : filter.Gender.Value.GetLabel();
            Widgets.Label(new Rect(0f, y, 70f, 24f), "TMM_Recruit_Gender".Translate());
            if (Widgets.ButtonText(new Rect(74f, y, 110f, 24f), genderLabel))
            {
                if (!filter.Gender.HasValue) filter.Gender = Gender.Male;
                else if (filter.Gender.Value == Gender.Male) filter.Gender = Gender.Female;
                else filter.Gender = null;
            }

            Widgets.Label(new Rect(198f, y, 72f, 24f), "TMM_Recruit_Age".Translate());
            string ageLabel = !filter.MinAge.HasValue ? "TMM_Recruit_AgeAny".Translate().ToString() : (filter.MinAge.Value + "-" + filter.MaxAge.Value);
            if (Widgets.ButtonText(new Rect(272f, y, 90f, 24f), ageLabel))
            {
                if (!filter.MinAge.HasValue) { filter.MinAge = 20; filter.MaxAge = 45; }
                else { filter.MinAge = null; filter.MaxAge = null; }
            }
            if (filter.MinAge.HasValue)
            {
                if (Widgets.ButtonText(new Rect(366f, y, 24f, 24f), "-")) filter.MinAge = Math.Max(18, filter.MinAge.Value - 5);
                if (Widgets.ButtonText(new Rect(392f, y, 24f, 24f), "+")) filter.MinAge = Math.Min(filter.MaxAge.Value, filter.MinAge.Value + 5);
                if (Widgets.ButtonText(new Rect(420f, y, 24f, 24f), "-")) filter.MaxAge = Math.Max(filter.MinAge.Value, filter.MaxAge.Value - 5);
                if (Widgets.ButtonText(new Rect(446f, y, 24f, 24f), "+")) filter.MaxAge = Math.Min(80, filter.MaxAge.Value + 5);
            }
            y += 28f;

            string healthLabel = filter.Health == HealthRequirement.Any ? "TMM_Recruit_HealthAny".Translate().ToString()
                : filter.Health == HealthRequirement.NoChronicOrSevere ? "TMM_Recruit_HealthNoChronic".Translate().ToString()
                : "TMM_Recruit_HealthFull".Translate().ToString();
            Widgets.Label(new Rect(0f, y, 74f, 24f), "TMM_Recruit_Health".Translate());
            if (Widgets.ButtonText(new Rect(74f, y, 180f, 24f), healthLabel))
            {
                filter.Health = (HealthRequirement)(((int)filter.Health + 1) % 3);
            }

            string impLabel = filter.Implants == ImplantRequirement.Any ? "TMM_Recruit_ImplantsAny".Translate().ToString()
                : filter.Implants == ImplantRequirement.None ? "TMM_Recruit_ImplantsNone".Translate().ToString()
                : filter.Implants == ImplantRequirement.SimpleProsthetics ? "TMM_Recruit_ImplantsSimple".Translate().ToString()
                : "TMM_Recruit_ImplantsBionics".Translate().ToString();
            Widgets.Label(new Rect(268f, y, 76f, 24f), "TMM_Recruit_Implants".Translate());
            if (Widgets.ButtonText(new Rect(346f, y, 150f, 24f), impLabel))
            {
                filter.Implants = (ImplantRequirement)(((int)filter.Implants + 1) % 4);
            }
            y += 28f;

            if (ModsConfig.BiotechActive)
            {
                string xenoLabel = filter.Xenotype == null ? "TMM_Recruit_XenotypeAny".Translate().ToString() : filter.Xenotype.LabelCap.ToString();
                Widgets.Label(new Rect(0f, y, 80f, 24f), "TMM_Recruit_Xenotype".Translate());
                if (Widgets.ButtonText(new Rect(84f, y, 200f, 24f), xenoLabel))
                {
                    CycleXenotype(ref filter.Xenotype);
                }
                y += 28f;
            }

            for (int i = 0; i < filter.Skills.Length; i++)
            {
                int col = i % 2;
                float x = col * (width * 0.5f);
                Widgets.Label(new Rect(x, y, 68f, 24f), "TMM_Recruit_SkillSlot".Translate(i + 1));
                string sLabel = filter.Skills[i].Skill == null ? "TMM_Recruit_SkillNone".Translate().ToString() : (filter.Skills[i].Skill.LabelCap + " >= " + filter.Skills[i].Level);
                if (Widgets.ButtonText(new Rect(x + 70f, y, 175f, 24f), sLabel))
                {
                    CycleSkill(filter.Skills[i]);
                }
                if (filter.Skills[i].Skill != null)
                {
                    if (Widgets.ButtonText(new Rect(x + 248f, y, 22f, 24f), "-")) filter.Skills[i].Level = Math.Max(1, filter.Skills[i].Level - 1);
                    if (Widgets.ButtonText(new Rect(x + 272f, y, 22f, 24f), "+")) filter.Skills[i].Level = Math.Min(20, filter.Skills[i].Level + 1);
                }
                if (col == 1) y += 28f;
            }
        }

        private static void CycleXenotype(ref XenotypeDef xeno)
        {
            List<XenotypeDef> all = DefDatabase<XenotypeDef>.AllDefsListForReading;
            if (all.NullOrEmpty()) { xeno = null; return; }
            if (xeno == null) { xeno = all[0]; return; }
            int idx = all.IndexOf(xeno);
            xeno = (idx < 0 || idx + 1 >= all.Count) ? null : all[idx + 1];
        }

        private static void CycleSkill(RecruitmentSkillFilter slot)
        {
            List<SkillDef> all = DefDatabase<SkillDef>.AllDefsListForReading;
            if (all.NullOrEmpty()) return;
            if (slot.Skill == null) { slot.Skill = all[0]; return; }
            int idx = all.IndexOf(slot.Skill);
            slot.Skill = (idx < 0 || idx + 1 >= all.Count) ? null : all[idx + 1];
        }

        private void DrawCandidateCard(Rect rect, WorldComponent_RecruitmentTerminal state, Map map, Pawn pawn)
        {
            Widgets.DrawMenuSection(rect);
            Rect inner = rect.ContractedBy(8f);
            float cy = inner.y;
            Widgets.Label(new Rect(inner.x, cy, inner.width, 22f), pawn.LabelShortCap + " (" + pawn.ageTracker.AgeBiologicalYears + ", " + pawn.gender.GetLabel() + ")");
            cy += 24f;
            if (pawn.skills != null)
            {
                string topSkills = string.Join(", ", pawn.skills.skills.Where(s => !s.TotallyDisabled).OrderByDescending(s => s.Level).Take(3).Select(s => s.def.LabelCap + " " + s.Level).ToArray());
                Widgets.Label(new Rect(inner.x, cy, inner.width, 44f), topSkills);
                cy += 48f;
            }
            if (pawn.story != null && pawn.story.traits != null)
            {
                string traits = string.Join(", ", pawn.story.traits.allTraits.Take(3).Select(t => t.LabelCap).ToArray());
                Widgets.Label(new Rect(inner.x, cy, inner.width, 44f), traits);
            }
            if (Widgets.ButtonText(new Rect(inner.x, inner.yMax - 30f, inner.width, 28f), "TMM_Recruit_HireBtn".Translate(state.LockedHireFee)))
            {
                string err;
                statusMessage = state.TryHireCandidate(map, pawn, out err) ? null : err;
            }
        }
    }
}
