using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;
using Verse;

namespace TurboMegaMod
{
    internal sealed class Dialog_UniformGearPicker : Window
    {
        private readonly string slotLabel;
        private readonly ThingDef baseline;
        private readonly Thing worn;
        private readonly List<ThingDef> options;
        private readonly List<ThingDef> visible = new List<ThingDef>();
        private readonly Dictionary<ThingDef, int> stockCounts = new Dictionary<ThingDef, int>();
        private readonly HashSet<ThingDef> inStockDefs;
        private readonly HashSet<ThingDef> craftableDefs;
        private readonly Action<ThingDef> apply;
        private ThingDef selected;
        private Dialog_GearCompare compare;
        private string query = string.Empty;
        private int availabilityFilter; // 0 = All, 1 = InStock, 2 = CraftableNow
        private Vector2 scroll;
        private float lastClickTime = -1f;
        private ThingDef lastClickDef;
        private ThingDef pendingTestDoubleClick;

        internal int VisibleCount { get { return visible.Count; } }
        internal bool ContainsVisibleDef(ThingDef def) { return def != null && visible.Contains(def); }
        internal void SetScrollForTest(float y) { scroll.y = y; }
        internal void QueueTestDoubleClick(ThingDef def) { pendingTestDoubleClick = def; }

        internal Dialog_UniformGearPicker(string slotLabel, ThingDef current, Thing worn,
            IEnumerable<ThingDef> options, Action<ThingDef> apply)
        {
            this.slotLabel = slotLabel;
            this.worn = worn;
            baseline = worn == null ? current : worn.def;
            this.options = options.ToList();
            this.apply = apply;
            Map map = Find.CurrentMap;
            inStockDefs = GearCraftUtility.BuildInStockSet(map);
            craftableDefs = GearCraftUtility.BuildCraftableNowSet(map);
            for (int i = 0; i < this.options.Count; i++)
            {
                ThingDef d = this.options[i];
                if (d != null && inStockDefs.Contains(d))
                    stockCounts[d] = GearCraftUtility.CountInColonyStock(map, d);
            }
            RebuildVisible();
            Select(current ?? baseline ?? this.options.FirstOrDefault());
            doCloseX = true;
            absorbInputAroundWindow = true;
        }

        internal void SetAvailabilityFilter(int mode)
        {
            availabilityFilter = Mathf.Clamp(mode, 0, 2);
            scroll.y = 0f;
            RebuildVisible();
        }

        private void RebuildVisible()
        {
            visible.Clear();
            string q = (query ?? string.Empty).Trim();
            for (int i = 0; i < options.Count; i++)
            {
                ThingDef d = options[i];
                if (d == null) continue;
                if (availabilityFilter == 1 && !inStockDefs.Contains(d)) continue;
                if (availabilityFilter == 2 && !craftableDefs.Contains(d)) continue;
                if (q.Length > 0 && d.label.IndexOf(q, StringComparison.CurrentCultureIgnoreCase) < 0 &&
                    d.defName.IndexOf(q, StringComparison.OrdinalIgnoreCase) < 0) continue;
                visible.Add(d);
            }
        }

        internal void Select(ThingDef def)
        {
            selected = def;
            compare = selected == null ? null : new Dialog_GearCompare(selected, baseline, worn);
        }

        public override Vector2 InitialSize { get { return new Vector2(840f, 560f); } }

        public override void DoWindowContents(Rect rect)
        {
            Text.Font = GameFont.Medium;
            Widgets.Label(new Rect(rect.x, rect.y, rect.width - 42f, 32f), slotLabel);
            Text.Font = GameFont.Small;

            float listWidth = Mathf.Min(295f, rect.width * 0.40f);
            Rect filterBar = new Rect(rect.x, rect.y + 36f, listWidth, 24f);
            string[] filterKeys = { "TMM.UiPolish.PickerAll", "TMM.UiPolish.PickerStock", "TMM.UiPolish.PickerCraft" };
            float fw = filterBar.width / filterKeys.Length;
            Text.Font = GameFont.Tiny;
            for (int i = 0; i < filterKeys.Length; i++)
            {
                Rect fb = new Rect(filterBar.x + i * fw, filterBar.y, fw - 2f, filterBar.height);
                Color prev = GUI.color;
                if (availabilityFilter == i) GUI.color = new Color(0.45f, 0.85f, 0.72f);
                if (Widgets.ButtonText(fb, filterKeys[i].Translate())) SetAvailabilityFilter(i);
                GUI.color = prev;
            }
            Text.Font = GameFont.Small;

            Rect search = new Rect(rect.x, filterBar.yMax + 5f, listWidth, 28f);
            string changed = Widgets.TextField(search, query);
            if (changed != query)
            {
                query = changed;
                scroll.y = 0f;
                RebuildVisible();
            }
            if (string.IsNullOrEmpty(query))
            {
                Color prev = GUI.color;
                GUI.color = new Color(0.65f, 0.68f, 0.72f, 0.7f);
                Text.Font = GameFont.Tiny;
                Widgets.Label(new Rect(search.x + 6f, search.y + 5f, search.width - 12f, 20f), "TMM.GearLayers.Search".Translate());
                Text.Font = GameFont.Small;
                GUI.color = prev;
            }

            Rect list = new Rect(rect.x, search.yMax + 6f, listWidth, rect.yMax - search.yMax - 50f);
            Widgets.DrawBoxSolid(list, new Color(0.11f, 0.13f, 0.15f, 0.7f));
            Rect view = new Rect(0f, 0f, list.width - 18f, (visible.Count + 1) * 32f);
            ThingDef doubleClicked = null;
            Widgets.BeginScrollView(list, ref scroll, view);
            if (Widgets.ButtonText(new Rect(0f, 0f, view.width, 30f), "TMM_Loadout_EmptySlot".Translate())) Select(null);
            for (int i = 0; i < visible.Count; i++)
            {
                ThingDef def = visible[i];
                Rect row = new Rect(0f, (i + 1) * 32f, view.width, 30f);
                if (i % 2 == 1) Widgets.DrawAltRect(row);
                if (def == selected) Widgets.DrawHighlightSelected(row);
                else Widgets.DrawHighlightIfMouseover(row);
                Widgets.DefIcon(new Rect(row.x + 3f, row.y + 2f, 26f, 26f), def);
                int count;
                bool hasStock = stockCounts.TryGetValue(def, out count) && count > 0;
                float badgeW = hasStock ? 38f : 0f;
                Widgets.Label(new Rect(row.x + 34f, row.y + 4f, row.width - 36f - badgeW, 24f),
                    def.LabelCap.ToString().Truncate(row.width - 38f - badgeW));
                if (hasStock)
                {
                    Color prev = GUI.color;
                    GUI.color = new Color(0.50f, 0.95f, 0.62f);
                    Text.Font = GameFont.Tiny;
                    Text.Anchor = TextAnchor.MiddleRight;
                    Widgets.Label(new Rect(row.xMax - badgeW - 2f, row.y + 4f, badgeW, 22f), "×" + count);
                    Text.Anchor = TextAnchor.UpperLeft;
                    Text.Font = GameFont.Small;
                    GUI.color = prev;
                }
                if (pendingTestDoubleClick == def)
                {
                    pendingTestDoubleClick = null;
                    Select(def);
                    doubleClicked = def;
                    break;
                }
                if (Widgets.ButtonInvisible(row))
                {
                    float now = Time.realtimeSinceStartup;
                    if (lastClickDef == def && now - lastClickTime <= 0.35f)
                    {
                        doubleClicked = def;
                        break;
                    }
                    lastClickDef = def;
                    lastClickTime = now;
                    Select(def);
                }
            }
            Widgets.EndScrollView();
            if (doubleClicked != null)
            {
                apply(doubleClicked);
                Close();
                return;
            }

            Rect preview = new Rect(list.xMax + 14f, filterBar.y, rect.xMax - list.xMax - 14f, rect.yMax - filterBar.y - 46f);
            Widgets.DrawBoxSolid(preview, new Color(0.11f, 0.13f, 0.16f, 0.72f));
            Rect pIn = preview.ContractedBy(10f);
            string current = worn != null ? worn.LabelCap.ToString() : baseline != null
                ? baseline.LabelCap.ToString() : "TMM_Loadout_EmptySlot".Translate().ToString();
            Text.Font = GameFont.Tiny;
            GUI.color = new Color(0.75f, 0.80f, 0.86f);
            Widgets.Label(new Rect(pIn.x, pIn.y, pIn.width, 22f), "TMM.GearLayers.Current".Translate(current));
            GUI.color = Color.white;
            Text.Font = GameFont.Small;
            if (compare != null)
            {
                Text.Font = GameFont.Medium;
                Widgets.Label(new Rect(pIn.x, pIn.y + 22f, pIn.width, 28f), selected.LabelCap);
                Text.Font = GameFont.Small;
                compare.DrawDeltas(new Rect(pIn.x, pIn.y + 56f, pIn.width, pIn.height - 56f));
            }

            if (Widgets.ButtonText(new Rect(rect.xMax - 165f, rect.yMax - 34f, 165f, 32f), "TMM.GearLayers.UseItem".Translate()))
            {
                apply(selected);
                Close();
            }
        }
    }
}
