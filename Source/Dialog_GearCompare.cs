using System;
using System.Collections.Generic;
using System.Linq;
using RimWorld;
using UnityEngine;
using Verse;

namespace TurboMegaMod
{
    public sealed class Dialog_GearCompare : Window
    {
        private sealed class CompareMetric
        {
            public string StatDefName;
            public string Label;
            public float? ValA;
            public float? ValB;
            public string TextA;
            public string TextB;
            public string Delta;
            public bool LowerIsBetter;
        }

        private readonly ThingDef itemA;
        private readonly ThingDef itemB;
        private readonly ThingDef stuffA;
        private readonly ThingDef stuffB;
        private readonly Thing wornB;
        private readonly List<CompareMetric> rows = new List<CompareMetric>();
        private Vector2 scroll;

        public override Vector2 InitialSize { get { return new Vector2(860f, 560f); } }
        public int RowCount { get { return rows.Count; } }

        public bool TryGetMetric(string statDefName, out float? valA, out float? valB, out string textA, out string textB, out string delta)
        {
            for (int i = 0; i < rows.Count; i++)
            {
                CompareMetric m = rows[i];
                if (m.StatDefName == statDefName)
                {
                    valA = m.ValA;
                    valB = m.ValB;
                    textA = m.TextA;
                    textB = m.TextB;
                    delta = m.Delta;
                    return true;
                }
            }
            valA = null;
            valB = null;
            textA = null;
            textB = null;
            delta = null;
            return false;
        }

        public Dialog_GearCompare(ThingDef itemA, ThingDef itemB) : this(itemA, itemB, null)
        {
        }

        internal Dialog_GearCompare(ThingDef itemA, ThingDef itemB, Thing wornB)
        {
            this.itemA = itemA;
            this.itemB = itemB;
            this.wornB = wornB;
            stuffA = itemA != null && itemA.MadeFromStuff ? GenStuff.DefaultStuffFor(itemA) : null;
            stuffB = wornB != null ? wornB.Stuff : itemB != null && itemB.MadeFromStuff ? GenStuff.DefaultStuffFor(itemB) : null;
            doCloseX = true;
            doCloseButton = true;
            forcePause = false;
            absorbInputAroundWindow = true;
            closeOnClickedOutside = false;
            BuildMetrics();
        }

        private void BuildMetrics()
        {
            rows.Clear();
            if (itemA == null) return;

            bool bothWeapons = itemA.IsWeapon || (itemB != null && itemB.IsWeapon);
            if (bothWeapons)
            {
                AddCustomMetric("TMM_GearRef_RangedDamage".Translate().ToString(),
                    ReadRanged(itemA, v => v.defaultProjectile.projectile.GetDamageAmount(itemA, stuffA, null)),
                    ReadRanged(itemB, v => wornB != null ? v.defaultProjectile.projectile.GetDamageAmount(wornB, null)
                        : v.defaultProjectile.projectile.GetDamageAmount(itemB, stuffB, null)), false);
                AddCustomMetric("TMM_GearRef_RangedRange".Translate().ToString(),
                    ReadRanged(itemA, v => v.range),
                    ReadRanged(itemB, v => v.range), false);
                AddCustomMetric("TMM_GearRef_RangedBurst".Translate().ToString(),
                    ReadRanged(itemA, v => v.burstShotCount),
                    ReadRanged(itemB, v => v.burstShotCount), false);
                AddStatMetric(StatDefOf.RangedWeapon_Cooldown, false, true);
                AddCustomMetric("TMM_GearRef_RangedDps".Translate().ToString(),
                    ReadRangedDps(itemA, null), ReadRangedDps(itemB, wornB), false);
                AddStatMetric(StatDefOf.MeleeWeapon_AverageDPS, false, false);
                AddStatMetric(DefDatabase<StatDef>.GetNamedSilentFail("MeleeWeapon_AverageArmorPenetration"), false, false);
            }
            else
            {
                AddStatMetric(StatDefOf.ArmorRating_Sharp, false, false);
                AddStatMetric(StatDefOf.ArmorRating_Blunt, false, false);
                AddStatMetric(StatDefOf.ArmorRating_Heat, false, false);
                AddStatMetric(StatDefOf.Insulation_Cold, false, false);
                AddStatMetric(StatDefOf.Insulation_Heat, false, false);
                AddStatMetric(StatDefOf.MoveSpeed, true, false);
                AddStatMetric(StatDefOf.WorkSpeedGlobal, true, false);
                AddStatMetric(StatDefOf.CarryingCapacity, true, false);
            }

            AddStatMetric(StatDefOf.Mass, false, true);
            AddStatMetric(StatDefOf.MarketValue, false, false);
        }

        private void AddCustomMetric(string label, float? valA, float? valB, bool lowerIsBetter)
        {
            if (!valA.HasValue && !valB.HasValue) return;
            rows.Add(new CompareMetric
            {
                Label = label,
                ValA = valA,
                ValB = valB,
                TextA = valA.HasValue ? valA.Value.ToString("0.##") : "—",
                TextB = valB.HasValue ? valB.Value.ToString("0.##") : "—",
                Delta = FormatDelta(valA, valB, null, false),
                LowerIsBetter = lowerIsBetter
            });
        }

        private void AddStatMetric(StatDef stat, bool isEquippedOffset, bool lowerIsBetter)
        {
            if (stat == null) return;
            float? va = ReadStat(itemA, stuffA, stat, isEquippedOffset);
            float? vb = ReadStat(itemB, stuffB, stat, isEquippedOffset, wornB);
            if (!va.HasValue && !vb.HasValue) return;
            if (isEquippedOffset)
            {
                if (!va.HasValue) va = 0f;
                if (!vb.HasValue) vb = 0f;
            }
            ToStringNumberSense sense = isEquippedOffset ? ToStringNumberSense.Offset : ToStringNumberSense.Absolute;
            rows.Add(new CompareMetric
            {
                StatDefName = stat.defName,
                Label = (isEquippedOffset ? "+" : string.Empty) + stat.LabelCap,
                ValA = va,
                ValB = vb,
                TextA = FormatStatText(stat, va, sense, isEquippedOffset),
                TextB = FormatStatText(stat, vb, sense, isEquippedOffset),
                Delta = FormatDelta(va, vb, stat, isEquippedOffset),
                LowerIsBetter = lowerIsBetter
            });
        }

        private static string FormatStatText(StatDef stat, float? val, ToStringNumberSense sense, bool isEquippedOffset)
        {
            if (!val.HasValue) return "—";
            if (isEquippedOffset && Mathf.Abs(val.Value) < 0.0005f) return "0";
            return stat.ValueToString(val.Value, sense, true);
        }

        private static string FormatDelta(float? a, float? b, StatDef stat, bool offset)
        {
            if (!a.HasValue || !b.HasValue) return "—";
            float diff = a.Value - b.Value;
            if (Mathf.Abs(diff) < 0.0005f) return "0";
            if (stat != null)
                return stat.ValueToString(diff, ToStringNumberSense.Offset, true);
            return (diff > 0f ? "+" : string.Empty) + diff.ToString("0.##");
        }

        private static float? ReadRanged(ThingDef def, Func<VerbProperties, float> reader)
        {
            if (def == null || !def.IsRangedWeapon || def.Verbs == null) return null;
            VerbProperties verb = def.Verbs.FirstOrDefault(v => !v.IsMeleeAttack && v.LaunchesProjectile &&
                v.defaultProjectile != null && v.defaultProjectile.projectile != null);
            return verb == null ? (float?)null : reader(verb);
        }

        private static float? ReadRangedDps(ThingDef def, Thing item)
        {
            if (def == null || !def.IsRangedWeapon || def.Verbs == null) return null;
            float dps = EquipmentLoadoutStats.RangedDps(item == null
                ? new EquipmentLoadoutEntry(def) : new EquipmentLoadoutEntry(item), null);
            return dps > 0f ? (float?)dps : null;
        }

        private static float? ReadStat(ThingDef def, ThingDef stuff, StatDef stat, bool isEquippedOffset, Thing item = null)
        {
            if (def == null || stat == null) return null;
            if (isEquippedOffset)
            {
                if (item != null) return StatWorker.StatOffsetFromGear(item, stat);
                if (def.equippedStatOffsets == null) return null;
                StatModifier mod = def.equippedStatOffsets.FirstOrDefault(m => m != null && m.stat == stat);
                return mod == null ? (float?)null : mod.value;
            }
            if (stat.Worker != null && !stat.Worker.ShouldShowFor(item == null
                ? StatRequest.For(def, stuff) : StatRequest.For(item))) return null;
            float val = item == null ? def.GetStatValueAbstract(stat, stuff) : item.GetStatValue(stat);
            return float.IsNaN(val) || float.IsInfinity(val) ? (float?)null : val;
        }

        private static Color DeltaColor(CompareMetric row)
        {
            if (!row.ValA.HasValue || !row.ValB.HasValue) return Color.white;
            float diff = row.ValA.Value - row.ValB.Value;
            if (Mathf.Abs(diff) < 0.0005f) return Color.white;
            bool better = row.LowerIsBetter ? diff < 0f : diff > 0f;
            return better ? new Color(0.55f, 0.95f, 0.62f) : new Color(0.95f, 0.62f, 0.58f);
        }

        internal void DrawDeltas(Rect rect)
        {
            const float rowHeight = 24f;
            float width = rect.width - 18f;
            float metricWidth = width * 0.51f;
            float valueWidth = (width - metricWidth) / 3f;
            GameFont oldFont = Text.Font;
            Color oldColor = GUI.color;
            Text.Font = GameFont.Tiny;
            Widgets.Label(new Rect(rect.x + metricWidth, rect.y, valueWidth, rowHeight), "TMM.GearLayers.New".Translate());
            Widgets.Label(new Rect(rect.x + metricWidth + valueWidth, rect.y, valueWidth, rowHeight), "TMM.GearLayers.Before".Translate());
            Widgets.Label(new Rect(rect.x + metricWidth + valueWidth * 2f, rect.y, valueWidth, rowHeight), "+ / −");
            Rect body = new Rect(rect.x, rect.y + rowHeight, rect.width, rect.height - rowHeight);
            Widgets.BeginScrollView(body, ref scroll, new Rect(0f, 0f, width, rows.Count * rowHeight));
            for (int i = 0; i < rows.Count; i++)
            {
                CompareMetric row = rows[i];
                float y = i * rowHeight;
                if (i % 2 == 1) Widgets.DrawAltRect(new Rect(0f, y, width, rowHeight));
                Widgets.Label(new Rect(4f, y + 3f, metricWidth - 8f, rowHeight - 3f), row.Label.Truncate(metricWidth - 8f));
                Widgets.Label(new Rect(metricWidth, y + 3f, valueWidth, rowHeight - 3f), row.TextA);
                Widgets.Label(new Rect(metricWidth + valueWidth, y + 3f, valueWidth, rowHeight - 3f), row.TextB);
                GUI.color = DeltaColor(row);
                Widgets.Label(new Rect(metricWidth + valueWidth * 2f, y + 3f, valueWidth, rowHeight - 3f), row.Delta);
                GUI.color = oldColor;
            }
            Widgets.EndScrollView();
            Text.Font = oldFont;
        }

        public override void DoWindowContents(Rect rect)
        {
            if (itemA == null || itemB == null)
            {
                Close();
                return;
            }

            Text.Font = GameFont.Medium;
            Widgets.Label(new Rect(rect.x, rect.y, rect.width - 40f, 34f), "TMM.GearUx.CompareTitle".Translate());
            Text.Font = GameFont.Small;

            float colMetricW = 240f;
            float colValW = 190f;
            float colDeltaW = rect.width - colMetricW - colValW * 2f - 18f;
            float colAx = rect.x + colMetricW;
            float colBx = colAx + colValW;

            Map map = Find.CurrentMap;
            DrawItemHeader(new Rect(colAx, rect.y + 40f, colValW - 6f, 82f), itemA, stuffA, map, "A");
            DrawItemHeader(new Rect(colBx, rect.y + 40f, colValW - 6f, 82f), itemB, stuffB, map, "B");

            float hdrY = rect.y + 128f;
            Widgets.DrawBoxSolid(new Rect(rect.x, hdrY, rect.width, 28f), new Color(0.16f, 0.18f, 0.22f, 0.95f));
            Text.Font = GameFont.Tiny;
            Widgets.Label(new Rect(rect.x + 6f, hdrY + 4f, colMetricW - 8f, 22f), "TMM.GearUx.CompareColMetric".Translate());
            Widgets.Label(new Rect(colAx + 6f, hdrY + 4f, colValW - 8f, 22f), "A: " + itemA.LabelCap.ToString().Truncate(colValW - 28f));
            Widgets.Label(new Rect(colBx + 6f, hdrY + 4f, colValW - 8f, 22f), "B: " + itemB.LabelCap.ToString().Truncate(colValW - 28f));
            Widgets.Label(new Rect(colBx + colValW + 6f, hdrY + 4f, colDeltaW - 8f, 22f), "TMM.GearUx.CompareColDelta".Translate());
            Text.Font = GameFont.Small;

            Rect body = new Rect(rect.x, hdrY + 32f, rect.width, rect.height - (hdrY + 32f - rect.y) - 44f);
            if (rows.Count == 0)
            {
                Widgets.Label(body, "TMM.GearUx.CompareNoRows".Translate());
                return;
            }

            float rowH = 30f;
            Rect view = new Rect(0f, 0f, body.width - 16f, rows.Count * rowH);
            Widgets.BeginScrollView(body, ref scroll, view);
            for (int i = 0; i < rows.Count; i++)
            {
                CompareMetric row = rows[i];
                Rect r = new Rect(0f, i * rowH, view.width, rowH - 2f);
                if (i % 2 == 1) Widgets.DrawAltRect(r);

                Color colA = Color.white;
                Color colB = Color.white;
                if (row.ValA.HasValue && row.ValB.HasValue && Mathf.Abs(row.ValA.Value - row.ValB.Value) > 0.0005f)
                {
                    bool aBetter = row.LowerIsBetter ? row.ValA.Value < row.ValB.Value : row.ValA.Value > row.ValB.Value;
                    Color win = new Color(0.55f, 0.95f, 0.62f);
                    Color lose = new Color(0.95f, 0.62f, 0.58f);
                    colA = aBetter ? win : lose;
                    colB = aBetter ? lose : win;
                }

                Widgets.Label(new Rect(6f, r.y + 4f, colMetricW - 10f, 24f), row.Label);
                GUI.color = colA;
                Widgets.Label(new Rect(colAx - rect.x + 6f, r.y + 4f, colValW - 10f, 24f), row.TextA);
                GUI.color = colB;
                Widgets.Label(new Rect(colBx - rect.x + 6f, r.y + 4f, colValW - 10f, 24f), row.TextB);
                GUI.color = new Color(0.82f, 0.85f, 0.92f);
                Widgets.Label(new Rect(colBx - rect.x + colValW + 6f, r.y + 4f, colDeltaW - 10f, 24f), row.Delta);
                GUI.color = Color.white;
            }
            Widgets.EndScrollView();
        }

        private static void DrawItemHeader(Rect rect, ThingDef def, ThingDef stuff, Map map, string slotTag)
        {
            Widgets.DrawLightHighlight(rect);
            Widgets.ThingIcon(new Rect(rect.x + 4f, rect.y + 4f, 40f, 40f), def, stuff);
            Text.Font = GameFont.Tiny;
            Widgets.Label(new Rect(rect.x + 48f, rect.y + 4f, rect.width - 52f, 20f), (slotTag + ": " + def.LabelCap).Truncate(rect.width - 54f));
            int stock = GearCraftUtility.CountInColonyStock(map, def);
            GUI.color = stock > 0 ? new Color(0.55f, 0.95f, 0.62f) : new Color(0.95f, 0.84f, 0.45f);
            Widgets.Label(new Rect(rect.x + 48f, rect.y + 24f, rect.width - 52f, 18f),
                stock > 0 ? "TMM.GearUx.StockHave".Translate(stock) : "TMM.GearUx.StockMissing".Translate());
            GUI.color = Color.white;

            if (Widgets.ButtonText(new Rect(rect.x + 4f, rect.y + 50f, 70f, 26f), "TMM.GearUx.CompareCardBtn".Translate()))
                Find.WindowStack.Add(new Dialog_InfoCard(def, stuff));

            bool canCraft = GearCraftUtility.IsCraftableNow(map, def);
            if (canCraft && Widgets.ButtonText(new Rect(rect.x + 78f, rect.y + 50f, rect.width - 82f, 26f), "TMM.GearUx.OrderOneShort".Translate()))
            {
                Building_WorkTable bench;
                bool ok = GearCraftUtility.TryQueueCraftBill(map, def, 1, out bench);
                if (ok)
                {
                    var gearTab = Find.WindowStack.WindowOfType<MainTabWindow_GearReference>();
                    if (gearTab != null) gearTab.RefreshAvailabilityIfNeeded(true);
                }
                Messages.Message(ok
                    ? "TMM.GearUx.OrderOneSuccess".Translate(def.LabelCap, bench.LabelCap)
                    : "TMM.GearUx.OrderOneFail".Translate(def.LabelCap), MessageTypeDefOf.NeutralEvent, false);
            }
            Text.Font = GameFont.Small;
        }
    }
}
