using System.Collections.Generic;
using System.Linq;
using HarmonyLib;
using RimWorld;
using RimWorld.Planet;
using UnityEngine;
using Verse;

namespace TurboMegaMod
{
    public sealed class PlaceWorker_UniqueReactor : PlaceWorker
    {
        internal const string ReactorDefName = "TMM_NuclearReactor";

        public override AcceptanceReport AllowsPlacing(BuildableDef checkingDef, IntVec3 loc, Rot4 rot,
            Map map, Thing thingToIgnore = null, Thing thing = null)
        {
            return Exists(checkingDef as ThingDef, thingToIgnore, thing)
                ? (AcceptanceReport)"TMM.Reactor.OnePerColony".Translate().ToString()
                : (AcceptanceReport)true;
        }

        internal static bool Exists(ThingDef reactor, Thing ignored, Thing otherIgnored = null)
        {
            if (reactor == null) return false;
            foreach (Map map in Find.Maps)
            {
                if (ExistsOnMap(map, reactor, ignored, otherIgnored) ||
                    ExistsOnMap(map, reactor.blueprintDef, ignored, otherIgnored) ||
                    ExistsOnMap(map, reactor.frameDef, ignored, otherIgnored))
                    return true;
            }
            return false;
        }

        private static bool ExistsOnMap(Map map, ThingDef def, Thing ignored, Thing otherIgnored)
        {
            return def != null && map.listerThings.ThingsOfDef(def)
                .Any(t => t != ignored && t != otherIgnored && t.Faction == Faction.OfPlayer);
        }
    }

    [HarmonyPatch(typeof(Frame), "CompleteConstruction")]
    internal static class ReactorConstructionGuard
    {
        static bool Prefix(Frame __instance)
        {
            var def = __instance.def.entityDefToBuild as ThingDef;
            if (def == null || def.defName != PlaceWorker_UniqueReactor.ReactorDefName ||
                __instance.Faction != Faction.OfPlayer || !PlaceWorker_UniqueReactor.Exists(def, __instance))
                return true;

            Messages.Message("TMM.Reactor.OnePerColony".Translate(), __instance,
                MessageTypeDefOf.RejectInput, false);
            return false;
        }
    }

    public sealed class CompPowerPlant_Reactor : CompPowerPlant
    {
        private static readonly int[] UpgradedPower = { 18000, 25200, 36000 };
        private int level;
        private int questId = -1;

        public int Level { get { return level; } }
        public int RatedOutput { get { return level == 0 ? (int)-Props.PowerConsumption : UpgradedPower[level - 1]; } }
        public Quest UpgradeQuest { get { return QuestJournal.FindQuest(questId); } }
        protected override float DesiredPowerOutput { get { return RatedOutput; } }

        public override void CompTick()
        {
            base.CompTick();
            if (level < UpgradedPower.Length && parent.IsHashIntervalTick(250))
                OfferUpgrade();
        }

        private void OfferUpgrade()
        {
            if (!parent.Spawned || parent.Faction != Faction.OfPlayer ||
                level >= UpgradedPower.Length || UpgradeQuest != null) return;

            var costs = Requirements(level);
            var title = ("TMM.Reactor.Upgrade" + (level + 1)).Translate();
            var description = "TMM.Reactor.UpgradeDescription".Translate(
                CostText(costs), UpgradedPower[level]);
            Quest entry = QuestJournal.Create(title, description,
                new QuestPart_ReactorUpgrade { reactor = parent });
            if (entry == null) return;
            questId = entry.id;
            Find.LetterStack.ReceiveLetter(title, description, LetterDefOf.PositiveEvent,
                new LookTargets(parent), quest: entry);
        }

        public AcceptanceReport CanInstallUpgrade()
        {
            Quest entry = UpgradeQuest;
            if (!parent.Spawned || parent.Faction != Faction.OfPlayer || level >= UpgradedPower.Length ||
                entry == null || entry.State != QuestState.Ongoing)
                return "TMM.Reactor.AcceptFirst".Translate().ToString();

            if (!PowerOn || PowerOutput <= 0f)
                return "TMM.Reactor.PowerFirst".Translate().ToString();

            var costs = Requirements(level);
            foreach (var cost in costs)
                if (StoryPayment.CountInColonyStockpiles(parent.Map, cost.def) < cost.count)
                    return "TMM.Reactor.NeedsStock".Translate(CostText(costs)).ToString();
            return true;
        }

        public bool TryInstallUpgrade()
        {
            if (!CanInstallUpgrade().Accepted) return false;
            Quest entry = UpgradeQuest;
            if (!StoryPayment.TryDeductMultipleFromColonyStockpiles(parent.Map, Requirements(level), () => level++))
                return false;

            questId = -1;
            UpdateDesiredPowerOutput();
            entry.End(QuestEndOutcome.Success, true);
            OfferUpgrade();
            return true;
        }

        private static List<StoryPayment.ResourceRequirement> Requirements(int index)
        {
            switch (index)
            {
                case 0:
                    return new List<StoryPayment.ResourceRequirement>
                    {
                        new StoryPayment.ResourceRequirement(ThingDefOf.Steel, 160),
                        new StoryPayment.ResourceRequirement(ThingDefOf.ComponentIndustrial, 10)
                    };
                case 1:
                    return new List<StoryPayment.ResourceRequirement>
                    {
                        new StoryPayment.ResourceRequirement(ThingDefOf.Plasteel, 120),
                        new StoryPayment.ResourceRequirement(ThingDefOf.ComponentSpacer, 5)
                    };
                default:
                    return new List<StoryPayment.ResourceRequirement>
                    {
                        new StoryPayment.ResourceRequirement(ThingDefOf.Gold, 60),
                        new StoryPayment.ResourceRequirement(ThingDefOf.ComponentSpacer, 10)
                    };
            }
        }

        private static string CostText(IEnumerable<StoryPayment.ResourceRequirement> costs)
        {
            return string.Join(", ", costs.Select(cost => cost.count + " × " + cost.def.label).ToArray());
        }

        public override IEnumerable<Gizmo> CompGetGizmosExtra()
        {
            foreach (Gizmo gizmo in base.CompGetGizmosExtra()) yield return gizmo;
            if (parent.Faction != Faction.OfPlayer || level >= UpgradedPower.Length) yield break;

            var command = new Command_Action
            {
                defaultLabel = "TMM.Reactor.Install".Translate(),
                defaultDesc = "TMM.Reactor.InstallDesc".Translate(CostText(Requirements(level))),
                icon = parent.def.uiIcon,
                action = delegate
                {
                    if (!TryInstallUpgrade())
                        Messages.Message("TMM.Reactor.PaymentChanged".Translate(), parent,
                            MessageTypeDefOf.RejectInput, false);
                }
            };
            AcceptanceReport canInstall = CanInstallUpgrade();
            if (!canInstall.Accepted) command.Disable(canInstall.Reason);
            yield return command;
        }

        public override string CompInspectStringExtra()
        {
            return base.CompInspectStringExtra() + "\n" +
                "TMM.Reactor.LevelPower".Translate(level + 1, UpgradedPower.Length + 1, RatedOutput);
        }

        public override void PostDestroy(DestroyMode mode, Map previousMap)
        {
            base.PostDestroy(mode, previousMap);
            Quest entry = UpgradeQuest;
            if (entry != null && !entry.Historical)
                entry.End(QuestEndOutcome.Fail, true);
        }

        public override void PostExposeData()
        {
            base.PostExposeData();
            Scribe_Values.Look(ref level, "tmmReactorLevel", 0);
            Scribe_Values.Look(ref questId, "tmmReactorQuest", -1);
            if (Scribe.mode == LoadSaveMode.PostLoadInit)
                level = Mathf.Clamp(level, 0, UpgradedPower.Length);
        }
    }

    public sealed class QuestPart_ReactorUpgrade : QuestPart
    {
        public ThingWithComps reactor;

        public override IEnumerable<GlobalTargetInfo> QuestLookTargets
        {
            get
            {
                if (reactor != null && reactor.Spawned) yield return new GlobalTargetInfo(reactor);
            }
        }

        public override void Cleanup()
        {
            base.Cleanup();
            reactor = null;
        }

        public override void ExposeData()
        {
            base.ExposeData();
            Scribe_References.Look(ref reactor, "reactor");
        }
    }
}
