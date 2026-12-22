using System.Collections.Generic;
using System.Linq;
using System.Text;
using RimWorld;
using UnityEngine;
using Verse;

namespace TurboMegaMod
{
    public static class ColonyRankFormatting
    {
        public static string FormatRankBonuses(ColonyRank rank)
        {
            if (rank == null) return string.Empty;
            var lines = new List<string>();
            if (rank.stats != null)
            {
                for (int i = 0; i < rank.stats.Count; i++)
                {
                    StatModifier m = rank.stats[i];
                    if (m == null || m.stat == null) continue;
                    lines.Add("• " + m.stat.LabelCap + ": " + m.value.ToStringByStyle(m.stat.toStringStyle, ToStringNumberSense.Offset));
                }
            }
            if (rank.mood != 0)
            {
                string sign = rank.mood > 0 ? "+" : string.Empty;
                lines.Add("• " + "TMM.Ranks.MoodBonus".Translate(sign + rank.mood));
            }
            if (rank.aura != null)
            {
                lines.Add("• " + "TMM.Ranks.AuraHeader".Translate(rank.aura.radius.ToString("0")));
                if (rank.aura.mood != 0)
                {
                    string sign = rank.aura.mood > 0 ? "+" : string.Empty;
                    lines.Add("  - " + "TMM.Ranks.MoodBonus".Translate(sign + rank.aura.mood));
                }
                if (rank.aura.stats != null)
                {
                    for (int i = 0; i < rank.aura.stats.Count; i++)
                    {
                        StatModifier m = rank.aura.stats[i];
                        if (m == null || m.stat == null) continue;
                        lines.Add("  - " + m.stat.LabelCap + ": " + m.value.ToStringByStyle(m.stat.toStringStyle, ToStringNumberSense.Offset));
                    }
                }
            }
            return string.Join("\n", lines.ToArray());
        }

        public static string FormatRankRequirements(ColonyRoleDef role, ColonyRank rank, int rankIndex, Pawn pawn = null)
        {
            if (role == null || rank == null) return string.Empty;
            if (rankIndex == 0)
                return "TMM.Ranks.RankFirstHint".Translate().ToString();

            var parts = new List<string>();
            if (rank.skillMin > 0 && role.skill != null)
            {
                parts.Add(pawn != null
                    ? "TMM.Ranks.RequirementSkillProgress".Translate(role.skill.LabelCap, rank.skillMin, ColonyPromotion.SkillLevel(pawn, role)).ToString()
                    : "TMM.Ranks.RequirementSkillOnly".Translate(role.skill.LabelCap, rank.skillMin).ToString());
            }
            if (rank.record != null && rank.recordMin > 0)
            {
                parts.Add(pawn != null
                    ? "TMM.Ranks.RequirementRecordProgress".Translate(rank.record.LabelCap, rank.recordMin, (int)ColonyPromotion.RecordValue(pawn, rank.record)).ToString()
                    : "TMM.Ranks.RequirementSkillOnly".Translate(rank.record.LabelCap, rank.recordMin).ToString());
            }
            return parts.Count == 0 ? "TMM.Ranks.RankFirstHint".Translate().ToString() : string.Join(" | ", parts.ToArray());
        }

        public static string BuildRoleGizmoTooltip(Pawn pawn, ColonyRoleAssignment assignment)
        {
            if (assignment == null || assignment.role == null || assignment.Rank == null)
                return "TMM.Roles.GizmoDesc".Translate() + "\n\n" + "TMM.Ranks.NoRoleHint".Translate();

            var sb = new StringBuilder();
            string curHeader = assignment.role.LabelCap + " — " + assignment.Rank.label.CapitalizeFirst();
            sb.Append("TMM.Ranks.CurrentRoleBonuses".Translate(curHeader));
            string curBonuses = FormatRankBonuses(assignment.Rank);
            sb.AppendLine();
            sb.Append(string.IsNullOrEmpty(curBonuses) ? "TMM.Ranks.NoBonuses".Translate().ToString() : curBonuses);

            ColonyRank next = ColonyPromotion.NextRank(assignment);
            if (next != null)
            {
                sb.AppendLine().AppendLine();
                sb.Append("TMM.Roles.NextRank".Translate(next.label.CapitalizeFirst()));
                string nextBonuses = FormatRankBonuses(next);
                if (!string.IsNullOrEmpty(nextBonuses))
                    sb.AppendLine().Append(nextBonuses);
                string missing = ColonyPromotion.MissingFor(pawn, assignment);
                sb.AppendLine().Append(missing ?? "TMM.Ranks.ReadyNow".Translate().ToString());
            }
            return sb.ToString();
        }
    }

    public sealed class Dialog_ColonyRanks : Window
    {
        private readonly Pawn pawn;
        private readonly List<ColonyRoleDef> roles;
        private ColonyRoleDef selectedRole;
        private Vector2 rolesScroll;
        private Vector2 ranksScroll;

        public override Vector2 InitialSize { get { return new Vector2(940f, 600f); } }
        public ColonyRoleDef SelectedRole { get { return selectedRole; } }

        public Dialog_ColonyRanks(Pawn pawn = null)
        {
            this.pawn = pawn;
            doCloseX = true;
            doCloseButton = true;
            forcePause = false;
            absorbInputAroundWindow = true;
            closeOnClickedOutside = false;

            roles = DefDatabase<ColonyRoleDef>.AllDefsListForReading
                .OrderBy(r => r.Military)
                .ThenBy(r => r.label)
                .ToList();

            ColonyRoles cr = ColonyRoles.Instance;
            ColonyRoleAssignment assignment = pawn != null && cr != null ? cr.For(pawn) : null;
            selectedRole = assignment != null && assignment.role != null
                ? assignment.role
                : roles.FirstOrDefault();
        }

        public void SelectRole(ColonyRoleDef role)
        {
            if (role == null) return;
            selectedRole = role;
            ranksScroll = Vector2.zero;
        }

        public override void DoWindowContents(Rect inRect)
        {
            Text.Font = GameFont.Medium;
            Widgets.Label(new Rect(inRect.x, inRect.y, inRect.width - 40f, 34f), "TMM.Ranks.GuideTitle".Translate());
            Text.Font = GameFont.Small;

            float top = inRect.y + 42f;
            float height = inRect.height - 92f;
            Rect left = new Rect(inRect.x, top, 240f, height);
            Rect right = new Rect(left.xMax + 12f, top, inRect.width - 252f, height);

            DrawRolesList(left);
            DrawRoleDetails(right);
        }

        private void DrawRolesList(Rect rect)
        {
            Widgets.DrawMenuSection(rect);
            Rect inner = rect.ContractedBy(8f);
            Widgets.Label(new Rect(inner.x, inner.y, inner.width, 26f), "TMM.Ranks.RolesHeader".Translate());

            Rect listRect = new Rect(inner.x, inner.y + 30f, inner.width, inner.height - 30f);
            float rowH = 38f;
            Rect view = new Rect(0f, 0f, listRect.width - 16f, roles.Count * rowH);
            Widgets.BeginScrollView(listRect, ref rolesScroll, view);
            for (int i = 0; i < roles.Count; i++)
            {
                ColonyRoleDef role = roles[i];
                Rect row = new Rect(0f, i * rowH, view.width, rowH - 4f);
                bool active = role == selectedRole;
                if (active) Widgets.DrawHighlightSelected(row);
                else if (i % 2 == 1) Widgets.DrawAltRect(row);

                string tag = (role.Military ? "TMM.Roles.Military" : "TMM.Roles.Civil").Translate().ToString();
                if (Widgets.ButtonText(row, tag + ": " + role.LabelCap))
                    SelectRole(role);
            }
            Widgets.EndScrollView();
        }

        private void DrawRoleDetails(Rect rect)
        {
            Widgets.DrawMenuSection(rect);
            Rect inner = rect.ContractedBy(10f);
            if (selectedRole == null) return;

            string groupTag = (selectedRole.Military ? "TMM.Roles.Military" : "TMM.Roles.Civil").Translate().ToString();
            string skillName = selectedRole.skill != null ? selectedRole.skill.LabelCap.ToString() : "—";
            string workNames = selectedRole.workTypes != null && selectedRole.workTypes.Count > 0
                ? string.Join(", ", selectedRole.workTypes.Where(w => w != null).Select(w => w.labelShort.CapitalizeFirst()).ToArray())
                : "—";

            Text.Font = GameFont.Medium;
            Widgets.Label(new Rect(inner.x, inner.y, inner.width - 190f, 30f), selectedRole.LabelCap);
            Text.Font = GameFont.Small;

            if (pawn != null && !pawn.Dead && !pawn.Destroyed && pawn.IsFreeColonist &&
                Widgets.ButtonText(new Rect(inner.xMax - 180f, inner.y, 180f, 30f), "TMM.Ranks.AssignThisRoleBtn".Translate()))
            {
                Close();
                ColonyRoleGizmo.AssignRoleWithUniformDialog(pawn, selectedRole);
                return;
            }

            Widgets.Label(new Rect(inner.x, inner.y + 32f, inner.width, 22f), "TMM.Ranks.RoleMeta".Translate(groupTag, skillName));
            Widgets.Label(new Rect(inner.x, inner.y + 54f, inner.width, 22f), "TMM.Ranks.WorkTypesLabel".Translate(workNames));

            Rect ranksOuter = new Rect(inner.x, inner.y + 84f, inner.width, inner.height - 84f);
            ColonyRoles cr = ColonyRoles.Instance;
            ColonyRoleAssignment assignment = pawn != null && cr != null ? cr.For(pawn) : null;
            int currentRank = assignment != null && assignment.role == selectedRole ? assignment.rank : -1;

            float totalH = 0f;
            var cardHeights = new float[selectedRole.ranks.Count];
            var bonusTexts = new string[selectedRole.ranks.Count];
            var reqTexts = new string[selectedRole.ranks.Count];
            for (int i = 0; i < selectedRole.ranks.Count; i++)
            {
                ColonyRank rank = selectedRole.ranks[i];
                string bonusRaw = ColonyRankFormatting.FormatRankBonuses(rank);
                bonusTexts[i] = string.IsNullOrEmpty(bonusRaw) ? "TMM.Ranks.NoBonuses".Translate().ToString() : bonusRaw;
                reqTexts[i] = "TMM.Ranks.RequirementsHeader".Translate() + " " +
                    ColonyRankFormatting.FormatRankRequirements(selectedRole, rank, i, pawn);

                float w = ranksOuter.width - 36f;
                float descH = Text.CalcHeight(rank.description ?? string.Empty, w);
                float bonusH = Text.CalcHeight(bonusTexts[i], w);
                float reqH = Text.CalcHeight(reqTexts[i], w);
                cardHeights[i] = 34f + descH + bonusH + reqH + 18f;
                totalH += cardHeights[i] + 8f;
            }

            Rect view = new Rect(0f, 0f, ranksOuter.width - 16f, totalH);
            Widgets.BeginScrollView(ranksOuter, ref ranksScroll, view);
            float y = 0f;
            for (int i = 0; i < selectedRole.ranks.Count; i++)
            {
                ColonyRank rank = selectedRole.ranks[i];
                float h = cardHeights[i];
                Rect card = new Rect(0f, y, view.width, h);
                if (i == currentRank)
                {
                    Color prev = GUI.color;
                    GUI.color = new Color(0.55f, 0.9f, 0.62f);
                    Widgets.DrawBox(card, 2);
                    GUI.color = prev;
                }
                else
                {
                    Widgets.DrawLightHighlight(card);
                }

                Rect ci = card.ContractedBy(8f);
                string header = "TMM.Ranks.RankHeader".Translate(i + 1, rank.label.CapitalizeFirst()).ToString();
                if (i == currentRank) header += " " + "TMM.Ranks.CurrentRankBadge".Translate();
                Widgets.Label(new Rect(ci.x, ci.y, ci.width, 24f), header.Colorize(i == currentRank ? Color.green : Color.white));

                float cy = ci.y + 26f;
                if (!string.IsNullOrEmpty(rank.description))
                {
                    float dh = Text.CalcHeight(rank.description, ci.width);
                    GUI.color = ColoredText.SubtleGrayColor;
                    Widgets.Label(new Rect(ci.x, cy, ci.width, dh), rank.description);
                    GUI.color = Color.white;
                    cy += dh + 4f;
                }

                float bh = Text.CalcHeight(bonusTexts[i], ci.width);
                Widgets.Label(new Rect(ci.x, cy, ci.width, bh), bonusTexts[i]);
                cy += bh + 4f;

                float rh = Text.CalcHeight(reqTexts[i], ci.width);
                GUI.color = new Color(1f, 0.92f, 0.65f);
                Widgets.Label(new Rect(ci.x, cy, ci.width, rh), reqTexts[i]);
                GUI.color = Color.white;

                y += h + 8f;
            }
            Widgets.EndScrollView();
        }
    }
}
