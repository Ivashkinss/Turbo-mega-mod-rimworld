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
        private readonly Action<ThingDef> apply;
        private ThingDef selected;
        private Dialog_GearCompare compare;
        private string query = string.Empty;
        private Vector2 scroll;

        internal Dialog_UniformGearPicker(string slotLabel, ThingDef current, Thing worn,
            IEnumerable<ThingDef> options, Action<ThingDef> apply)
        {
            this.slotLabel = slotLabel;
            this.worn = worn;
            baseline = worn == null ? current : worn.def;
            this.options = options.ToList();
            this.apply = apply;
            Select(current ?? baseline ?? this.options.FirstOrDefault());
            doCloseX = true;
            absorbInputAroundWindow = true;
        }

        internal void Select(ThingDef def)
        {
            selected = def;
            compare = selected == null ? null : new Dialog_GearCompare(selected, baseline, worn);
        }

        public override Vector2 InitialSize { get { return new Vector2(820f, 535f); } }

        public override void DoWindowContents(Rect rect)
        {
            Text.Font = GameFont.Medium;
            Widgets.Label(new Rect(rect.x, rect.y, rect.width - 42f, 32f), slotLabel);
            Text.Font = GameFont.Small;
            float listWidth = Mathf.Min(270f, rect.width * 0.38f);
            Rect search = new Rect(rect.x, rect.y + 38f, listWidth, 28f);
            string changed = Widgets.TextField(search, query);
            if (changed != query)
            {
                query = changed;
                scroll.y = 0f;
            }
            TooltipHandler.TipRegion(search, "TMM.GearLayers.Search".Translate());

            List<ThingDef> visible = string.IsNullOrWhiteSpace(query) ? options : options
                .Where(d => d.label.IndexOf(query.Trim(), StringComparison.CurrentCultureIgnoreCase) >= 0).ToList();
            Rect list = new Rect(rect.x, search.yMax + 6f, listWidth, rect.yMax - search.yMax - 52f);
            Rect view = new Rect(0f, 0f, list.width - 18f, (visible.Count + 1) * 32f);
            Widgets.BeginScrollView(list, ref scroll, view);
            if (Widgets.ButtonText(new Rect(0f, 0f, view.width, 30f), "TMM_Loadout_EmptySlot".Translate())) Select(null);
            for (int i = 0; i < visible.Count; i++)
            {
                ThingDef def = visible[i];
                Rect row = new Rect(0f, (i + 1) * 32f, view.width, 30f);
                if (def == selected) Widgets.DrawHighlightSelected(row);
                else Widgets.DrawHighlightIfMouseover(row);
                Widgets.DefIcon(new Rect(row.x + 3f, row.y + 2f, 26f, 26f), def);
                Widgets.Label(new Rect(row.x + 34f, row.y + 3f, row.width - 36f, 24f),
                    def.LabelCap.ToString().Truncate(row.width - 37f));
                if (Widgets.ButtonInvisible(row)) Select(def);
            }
            Widgets.EndScrollView();

            Rect preview = new Rect(list.xMax + 14f, search.y, rect.xMax - list.xMax - 14f, rect.yMax - search.y - 46f);
            string current = worn != null ? worn.LabelCap.ToString() : baseline != null
                ? baseline.LabelCap.ToString() : "TMM_Loadout_EmptySlot".Translate().ToString();
            Widgets.Label(new Rect(preview.x, preview.y, preview.width, 28f),
                "TMM.GearLayers.Current".Translate(current));
            if (compare != null)
            {
                Widgets.Label(new Rect(preview.x, preview.y + 27f, preview.width, 27f), selected.LabelCap);
                compare.DrawDeltas(new Rect(preview.x, preview.y + 57f, preview.width, preview.height - 57f));
            }

            if (Widgets.ButtonText(new Rect(rect.xMax - 165f, rect.yMax - 34f, 165f, 32f), "TMM.GearLayers.UseItem".Translate()))
            {
                apply(selected);
                Close();
            }
        }
    }
}
