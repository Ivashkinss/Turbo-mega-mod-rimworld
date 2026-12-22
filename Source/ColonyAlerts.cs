using System.Collections.Generic;
using System.Text;
using RimWorld;
using Verse;

namespace TurboMegaMod
{
    public sealed class Alert_TmmPromotionReady : Alert
    {
        private readonly List<Pawn> culprits = new List<Pawn>();

        public override AlertPriority Priority { get { return AlertPriority.Medium; } }

        public override string GetLabel()
        {
            return "TMM.Alert.PromotionLabel".Translate(culprits.Count);
        }

        public override TaggedString GetExplanation()
        {
            var sb = new StringBuilder();
            for (int i = 0; i < culprits.Count; i++)
            {
                Pawn p = culprits[i];
                ColonyRoleAssignment a = ColonyRoles.Instance != null ? ColonyRoles.Instance.For(p) : null;
                ColonyRank nextRank = ColonyPromotion.NextRank(a);
                string rankName = nextRank != null ? nextRank.label : string.Empty;
                if (sb.Length > 0) sb.AppendLine();
                sb.Append("- ").Append(p.LabelShortCap).Append(" -> ").Append(rankName);
            }
            return "TMM.Alert.PromotionDesc".Translate(sb.ToString());
        }

        public override AlertReport GetReport()
        {
            culprits.Clear();
            ColonyRoles roles = ColonyRoles.Instance;
            if (roles == null) return AlertReport.Inactive;
            foreach (ColonyRoleAssignment a in roles.All)
            {
                if (a != null && a.pawn != null && a.pawn.Spawned && !a.pawn.Dead &&
                    a.pawn.Faction == Faction.OfPlayer && ColonyPromotion.Ready(a.pawn, a))
                {
                    culprits.Add(a.pawn);
                }
            }
            return culprits.Count > 0 ? AlertReport.CulpritsAre(culprits) : AlertReport.Inactive;
        }
    }

    public sealed class Alert_TmmRansomPaidPending : Alert
    {
        private readonly List<Pawn> culprits = new List<Pawn>();

        public override AlertPriority Priority { get { return AlertPriority.Medium; } }

        public override string GetLabel()
        {
            return "TMM.Alert.RansomLabel".Translate(culprits.Count);
        }

        public override TaggedString GetExplanation()
        {
            var sb = new StringBuilder();
            for (int i = 0; i < culprits.Count; i++)
            {
                if (sb.Length > 0) sb.AppendLine();
                sb.Append("- ").Append(culprits[i].LabelShortCap);
            }
            return "TMM.Alert.RansomDesc".Translate(sb.ToString());
        }

        public override AlertReport GetReport()
        {
            culprits.Clear();
            FactionRansoms ransoms = Current.Game == null ? null : Current.Game.GetComponent<FactionRansoms>();
            if (ransoms == null) return AlertReport.Inactive;
            IReadOnlyList<FactionRansomEntry> entries = ransoms.Entries;
            for (int i = 0; i < entries.Count; i++)
            {
                FactionRansomEntry entry = entries[i];
                if (entry != null && entry.pawn != null && entry.pawn.Spawned && !entry.pawn.Dead &&
                    entry.pawn.IsPrisonerOfColony && entry.State == FactionRansomState.PaidPendingRelease)
                {
                    culprits.Add(entry.pawn);
                }
            }
            return culprits.Count > 0 ? AlertReport.CulpritsAre(culprits) : AlertReport.Inactive;
        }
    }

    public sealed class Alert_TmmUnmannedWatchtower : Alert
    {
        private readonly List<Thing> culprits = new List<Thing>();

        public override AlertPriority Priority { get { return AlertPriority.Medium; } }

        public override string GetLabel()
        {
            return "TMM.Alert.UnmannedTowerLabel".Translate(culprits.Count);
        }

        public override TaggedString GetExplanation()
        {
            var sb = new StringBuilder();
            for (int i = 0; i < culprits.Count; i++)
            {
                if (sb.Length > 0) sb.AppendLine();
                sb.Append("- ").Append(culprits[i].LabelCap);
            }
            return "TMM.Alert.UnmannedTowerDesc".Translate(sb.ToString());
        }

        public override AlertReport GetReport()
        {
            culprits.Clear();
            List<Map> maps = Find.Maps;
            if (maps == null) return AlertReport.Inactive;
            for (int m = 0; m < maps.Count; m++)
            {
                Map map = maps[m];
                if (map == null || !map.IsPlayerHome || map.listerBuildings == null) continue;
                WatchtowerRoster roster = map.GetComponent<WatchtowerRoster>();
                if (roster == null) continue;
                List<Building> buildings = map.listerBuildings.allBuildingsColonist;
                for (int i = 0; i < buildings.Count; i++)
                {
                    Building b = buildings[i];
                    if (b != null && b.Spawned && b.GetComp<CompWatchtower>() != null &&
                        roster.AssignedCount(b) > 0 && roster.ActiveShiftCount(b) == 0)
                    {
                        culprits.Add(b);
                    }
                }
            }
            return culprits.Count > 0 ? AlertReport.CulpritsAre(culprits) : AlertReport.Inactive;
        }
    }
}
