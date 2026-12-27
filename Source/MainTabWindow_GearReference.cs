using System;
using System.Collections.Generic;
using System.Linq;
using RimWorld;
using UnityEngine;
using Verse;

namespace TurboMegaMod
{
    /// <summary>
    /// Вкладка-справочник оружия и одежды из загруженных Def базы, DLC и модов.
    /// Поддерживает двустороннюю сортировку, фильтры по параметрам и настройку видимости каждого столбца.
    /// </summary>
    public class MainTabWindow_GearReference : MainTabWindow
    {
        private enum GearCategory
        {
            Weapons,
            Apparel
        }

        private enum SourceFilter
        {
            All,
            CoreAndDlc,
            TurboMegaMod,
            OtherMods
        }

        private enum WeaponTypeFilter
        {
            All,
            Ranged,
            Melee
        }

        private enum CraftabilityFilter
        {
            All,
            Craftable,
            NonCraftable
        }

        private enum AvailabilityFilter
        {
            All,
            InColonyStock,
            CraftableNow,
            Researched
        }

        private enum SortColumnKind
        {
            Label,
            Source,
            Stat
        }

        private sealed class StatColumn
        {
            public string Key;
            public StatDef Stat;
            public bool IsEquippedOffset;
            public bool EvaluateWithoutExplicitBase;
            public Func<ThingDef, ThingDef, float?> ReadCustom;
            public string Header;
            public float Width;
        }

        private sealed class GearRow
        {
            public ThingDef Def;
            public ThingDef DefaultStuff;
            public string Label;
            public string SourceName;
            public SourceFilter SourceKind;
            public bool Craftable;
            public readonly Dictionary<StatColumn, float?> Values = new Dictionary<StatColumn, float?>();
            public readonly Dictionary<StatColumn, string> Formatted = new Dictionary<StatColumn, string>();
        }

        private sealed class ColumnToggleEntry
        {
            public string Key;
            public string Label;
        }

        private const string ColKeyIcon = "_icon";
        private const string ColKeyLabel = "_label";
        private const string ColKeySource = "_source";

        private static readonly HashSet<string> hiddenWeaponColumns = new HashSet<string>();
        private static readonly HashSet<string> hiddenApparelColumns = new HashSet<string>();

        private GearCategory activeCategory = GearCategory.Weapons;
        private SourceFilter sourceFilter = SourceFilter.All;
        private WeaponTypeFilter weaponTypeFilter = WeaponTypeFilter.All;
        private CraftabilityFilter craftFilter = CraftabilityFilter.All;
        private AvailabilityFilter availabilityFilter = AvailabilityFilter.All;
        private ThingDef compareA;
        private ThingDef compareB;
        private TechLevel? techLevelFilter = null;
        private ApparelLayerDef layerFilter = null;
        private BodyPartGroupDef bodyPartFilter = null;
        private StatColumn requiredStatFilter = null;
        private string searchQuery = string.Empty;

        private SortColumnKind sortKind = SortColumnKind.Label;
        private StatColumn sortStatColumn = null;
        private bool sortAscending = true;

        private Vector2 tableScroll = Vector2.zero;

        private readonly List<StatColumn> columns = new List<StatColumn>();
        private readonly List<GearRow> allRows = new List<GearRow>();
        private readonly List<GearRow> filteredRows = new List<GearRow>();
        private readonly List<TechLevel> availableTechLevels = new List<TechLevel>();
        private readonly List<ApparelLayerDef> availableLayers = new List<ApparelLayerDef>();
        private readonly List<BodyPartGroupDef> availableBodyParts = new List<BodyPartGroupDef>();
        private bool cacheDirty = true;
        private Map lastAvailabilityMap;
        private int lastAvailabilityRefreshTick = -1;
        private float lastAvailabilityRealtime = -10f;

        private const float TopBarHeight = 36f;
        private const float FilterBarHeight = 32f;
        private const float AttrBarHeight = 32f;
        private const float HeaderHeight = 34f;
        private const float RowHeight = 32f;
        private const float IconColWidth = 34f;
        private const float LabelColWidth = 235f;
        private const float SourceColWidth = 150f;
        private const float StatColMinWidth = 96f;

        public override Vector2 InitialSize
        {
            get { return new Vector2(Mathf.Min(1240f, UI.screenWidth - 40f), Mathf.Min(720f, UI.screenHeight - 80f)); }
        }

        public override void PreOpen()
        {
            base.PreOpen();
            cacheDirty = true;
            lastAvailabilityMap = null;
            lastAvailabilityRefreshTick = -1;
            lastAvailabilityRealtime = -10f;
            EnsureCache();
        }

        public override void DoWindowContents(Rect inRect)
        {
            GameFont prevFont = Text.Font;
            TextAnchor prevAnchor = Text.Anchor;
            Color prevColor = GUI.color;
            bool prevWrap = Text.WordWrap;
            try
            {
                EnsureCache();
                RefreshAvailabilityIfNeeded(false);
                Text.Font = GameFont.Small;

                float y = 0f;
                DrawTopBar(new Rect(0f, y, inRect.width, TopBarHeight));
                y += TopBarHeight + 6f;

                DrawFilterBar(new Rect(0f, y, inRect.width, FilterBarHeight));
                y += FilterBarHeight + 4f;

                DrawAttributeFilterBar(new Rect(0f, y, inRect.width, AttrBarHeight));
                y += AttrBarHeight + 8f;

                Rect tableRect = new Rect(0f, y, inRect.width, inRect.height - y);
                DrawTable(tableRect);
            }
            finally
            {
                Text.Font = prevFont;
                Text.Anchor = prevAnchor;
                GUI.color = prevColor;
                Text.WordWrap = prevWrap;
            }
        }

        private HashSet<string> ActiveHiddenColumns
        {
            get { return activeCategory == GearCategory.Weapons ? hiddenWeaponColumns : hiddenApparelColumns; }
        }

        private bool IsColumnVisible(string key)
        {
            return !ActiveHiddenColumns.Contains(key);
        }

        private List<ColumnToggleEntry> GetAllColumnEntries()
        {
            var entries = new List<ColumnToggleEntry>(columns.Count + 3);
            entries.Add(new ColumnToggleEntry { Key = ColKeyIcon, Label = "TMM_GearRef_ColIcon".Translate().ToString() });
            entries.Add(new ColumnToggleEntry { Key = ColKeyLabel, Label = "TMM_GearRef_ColName".Translate().ToString() });
            entries.Add(new ColumnToggleEntry { Key = ColKeySource, Label = "TMM_GearRef_ColSource".Translate().ToString() });
            for (int i = 0; i < columns.Count; i++)
            {
                entries.Add(new ColumnToggleEntry { Key = columns[i].Key, Label = columns[i].Header });
            }
            return entries;
        }

        private int CountVisibleColumns(List<ColumnToggleEntry> entries)
        {
            int visible = 0;
            for (int i = 0; i < entries.Count; i++)
            {
                if (IsColumnVisible(entries[i].Key)) visible++;
            }
            return visible;
        }

        private void SetColumnHidden(string key, bool hidden)
        {
            List<ColumnToggleEntry> entries = GetAllColumnEntries();
            if (hidden)
            {
                if (CountVisibleColumns(entries) <= 1) return;
                ActiveHiddenColumns.Add(key);
                if (key == ColKeyLabel && sortKind == SortColumnKind.Label)
                {
                    ResetSortFallback();
                }
                else if (key == ColKeySource && sortKind == SortColumnKind.Source)
                {
                    ResetSortFallback();
                }
                else if (sortKind == SortColumnKind.Stat && sortStatColumn != null && sortStatColumn.Key == key)
                {
                    ResetSortFallback();
                }
            }
            else
            {
                ActiveHiddenColumns.Remove(key);
            }
        }

        private void ResetSortFallback()
        {
            if (IsColumnVisible(ColKeyLabel))
            {
                sortKind = SortColumnKind.Label;
                sortStatColumn = null;
                sortAscending = true;
            }
            else if (IsColumnVisible(ColKeySource))
            {
                sortKind = SortColumnKind.Source;
                sortStatColumn = null;
                sortAscending = true;
            }
            else
            {
                StatColumn firstVisible = columns.FirstOrDefault(c => IsColumnVisible(c.Key));
                if (firstVisible != null)
                {
                    sortKind = SortColumnKind.Stat;
                    sortStatColumn = firstVisible;
                    sortAscending = false;
                }
            }
            RebuildFilteredAndSorted();
        }

        private void ShowAllColumns()
        {
            ActiveHiddenColumns.Clear();
        }

        private void HideEmptyColumns()
        {
            for (int i = 0; i < columns.Count; i++)
            {
                StatColumn col = columns[i];
                bool anyValue = false;
                for (int r = 0; r < filteredRows.Count; r++)
                {
                    float? val;
                    if (filteredRows[r].Values.TryGetValue(col, out val) && val.HasValue)
                    {
                        anyValue = true;
                        break;
                    }
                }
                if (!anyValue)
                {
                    SetColumnHidden(col.Key, true);
                }
            }
        }

        private void ApplyEssentialColumnsPreset()
        {
            ActiveHiddenColumns.Clear();
            var keep = new HashSet<string>(StringComparer.Ordinal);
            if (activeCategory == GearCategory.Weapons)
            {
                keep.Add("BASE:MarketValue");
                keep.Add("BASE:Mass");
                keep.Add("BASE:MeleeWeapon_AverageDPS");
                keep.Add("BASE:MeleeWeapon_AverageArmorPenetration");
                keep.Add("BASE:RangedWeapon_Cooldown");
                keep.Add("CUSTOM:TMM_GearRef_RangedDamage");
                keep.Add("CUSTOM:TMM_GearRef_RangedRange");
                keep.Add("CUSTOM:TMM_GearRef_RangedBurst");
                keep.Add("CUSTOM:TMM_GearRef_RangedDps");
            }
            else
            {
                keep.Add("BASE:MarketValue");
                keep.Add("BASE:Mass");
                keep.Add("BASE:ArmorRating_Sharp");
                keep.Add("BASE:ArmorRating_Blunt");
                keep.Add("BASE:ArmorRating_Heat");
                keep.Add("BASE:Insulation_Cold");
                keep.Add("BASE:Insulation_Heat");
                keep.Add("OFF:CarryingCapacity");
                keep.Add("OFF:MoveSpeed");
            }

            for (int i = 0; i < columns.Count; i++)
            {
                if (!keep.Contains(columns[i].Key))
                {
                    SetColumnHidden(columns[i].Key, true);
                }
            }
        }

        private void DrawTopBar(Rect rect)
        {
            float btnW = 140f;
            Rect weaponsBtn = new Rect(rect.x, rect.y, btnW, 30f);
            Rect apparelBtn = new Rect(weaponsBtn.xMax + 8f, rect.y, btnW, 30f);

            if (DrawTabButton(weaponsBtn, "TMM_GearRef_TabWeapons".Translate(), activeCategory == GearCategory.Weapons))
            {
                SwitchCategory(GearCategory.Weapons);
            }

            if (DrawTabButton(apparelBtn, "TMM_GearRef_TabApparel".Translate(), activeCategory == GearCategory.Apparel))
            {
                SwitchCategory(GearCategory.Apparel);
            }

            List<ColumnToggleEntry> allCols = GetAllColumnEntries();
            int visibleCols = CountVisibleColumns(allCols);
            Rect colsBtn = new Rect(apparelBtn.xMax + 16f, rect.y, 160f, 30f);
            if (Widgets.ButtonText(colsBtn, "TMM_GearRef_ColumnsBtn".Translate(visibleCols, allCols.Count)))
            {
                OpenColumnsDialog();
            }

            bool hasActiveFilter = HasAnyFilter();
            Rect resetBtn = new Rect(colsBtn.xMax + 8f, rect.y, 110f, 30f);
            if (Widgets.ButtonText(resetBtn, "TMM_GearRef_ResetFilters".Translate(), true, true, hasActiveFilter))
            {
                ResetFilters();
            }

            int compareCount = (compareA != null ? 1 : 0) + (compareB != null ? 1 : 0);
            Rect compareBtn = new Rect(resetBtn.xMax + 8f, rect.y, 150f, 30f);
            if (Widgets.ButtonText(compareBtn, "TMM.GearUx.CompareBtn".Translate(compareCount)))
            {
                if (compareA != null && compareB != null)
                    Find.WindowStack.Add(new Dialog_GearCompare(compareA, compareB));
                else
                    Messages.Message("TMM.GearUx.CompareNeedTwo".Translate(), MessageTypeDefOf.NeutralEvent, false);
            }
            if (Event.current.type == EventType.MouseDown && Event.current.button == 1 && Mouse.IsOver(compareBtn))
            {
                Event.current.Use();
                compareA = null;
                compareB = null;
            }

            string countLabel = "TMM_GearRef_Count".Translate(filteredRows.Count, allRows.Count);
            Text.Anchor = TextAnchor.MiddleRight;
            GUI.color = new Color(0.8f, 0.8f, 0.8f);
            Widgets.Label(new Rect(compareBtn.xMax + 12f, rect.y, rect.width - (compareBtn.xMax + 12f), 30f), countLabel);
            GUI.color = Color.white;
            Text.Anchor = TextAnchor.UpperLeft;
        }

        private void SwitchCategory(GearCategory target)
        {
            if (activeCategory == target) return;
            activeCategory = target;
            sortKind = SortColumnKind.Label;
            sortStatColumn = null;
            sortAscending = true;
            weaponTypeFilter = WeaponTypeFilter.All;
            layerFilter = null;
            bodyPartFilter = null;
            requiredStatFilter = null;
            compareA = null;
            compareB = null;
            cacheDirty = true;
            tableScroll = Vector2.zero;
        }

        private bool HasAnyFilter()
        {
            return !string.IsNullOrEmpty(searchQuery)
                || sourceFilter != SourceFilter.All
                || weaponTypeFilter != WeaponTypeFilter.All
                || craftFilter != CraftabilityFilter.All
                || availabilityFilter != AvailabilityFilter.All
                || techLevelFilter.HasValue
                || layerFilter != null
                || bodyPartFilter != null
                || requiredStatFilter != null;
        }

        private void ResetFilters()
        {
            searchQuery = string.Empty;
            sourceFilter = SourceFilter.All;
            weaponTypeFilter = WeaponTypeFilter.All;
            craftFilter = CraftabilityFilter.All;
            availabilityFilter = AvailabilityFilter.All;
            techLevelFilter = null;
            layerFilter = null;
            bodyPartFilter = null;
            requiredStatFilter = null;
            RebuildFilteredAndSorted();
        }

        private void OpenColumnsDialog()
        {
            var existing = Find.WindowStack.WindowOfType<Dialog_GearReferenceColumns>();
            if (existing != null)
            {
                existing.Close(false);
            }
            Find.WindowStack.Add(new Dialog_GearReferenceColumns(this));
        }

        private void DrawFilterBar(Rect rect)
        {
            float searchW = 240f;
            Rect searchRect = new Rect(rect.x, rect.y + 2f, searchW, 26f);
            string newQuery = Widgets.TextField(searchRect, searchQuery ?? string.Empty);
            if (newQuery != searchQuery)
            {
                searchQuery = newQuery;
                RebuildFilteredAndSorted();
            }

            if (string.IsNullOrEmpty(searchQuery))
            {
                GUI.color = new Color(0.6f, 0.6f, 0.6f);
                Text.Anchor = TextAnchor.MiddleLeft;
                Widgets.Label(new Rect(searchRect.x + 6f, searchRect.y, searchRect.width - 12f, searchRect.height), "TMM_GearRef_SearchHint".Translate());
                Text.Anchor = TextAnchor.UpperLeft;
                GUI.color = Color.white;
            }
            else
            {
                Rect clearBtn = new Rect(searchRect.xMax - 22f, searchRect.y + 3f, 20f, 20f);
                if (Widgets.ButtonText(clearBtn, "×"))
                {
                    searchQuery = string.Empty;
                    RebuildFilteredAndSorted();
                }
            }

            float x = searchRect.xMax + 12f;
            float filterBtnW = 132f;
            x = DrawSourceFilterButton(new Rect(x, rect.y + 2f, filterBtnW, 26f), "TMM_GearRef_SrcAll".Translate(), SourceFilter.All);
            x = DrawSourceFilterButton(new Rect(x + 6f, rect.y + 2f, filterBtnW, 26f), "TMM_GearRef_SrcCore".Translate(), SourceFilter.CoreAndDlc);
            x = DrawSourceFilterButton(new Rect(x + 6f, rect.y + 2f, filterBtnW + 16f, 26f), "TMM_GearRef_SrcMod".Translate(), SourceFilter.TurboMegaMod);
            x = DrawSourceFilterButton(new Rect(x + 6f, rect.y + 2f, filterBtnW, 26f), "TMM_GearRef_SrcOther".Translate(), SourceFilter.OtherMods);

            float availW = Mathf.Min(210f, Mathf.Max(140f, rect.xMax - (x + 10f)));
            string availLabel = AvailabilityLabel(availabilityFilter);
            if (Widgets.ButtonText(new Rect(x + 10f, rect.y + 2f, availW, 26f), availLabel.Truncate(availW - 12f)))
            {
                var opts = new List<FloatMenuOption>();
                foreach (AvailabilityFilter targetAvail in new[] { AvailabilityFilter.All, AvailabilityFilter.InColonyStock, AvailabilityFilter.CraftableNow, AvailabilityFilter.Researched })
                {
                    AvailabilityFilter chosen = targetAvail;
                    opts.Add(new FloatMenuOption(AvailabilityLabel(chosen), delegate
                    {
                        availabilityFilter = chosen;
                        RebuildFilteredAndSorted();
                    }));
                }
                Find.WindowStack.Add(new FloatMenu(opts));
            }
        }

        private void DrawAttributeFilterBar(Rect rect)
        {
            float x = rect.x;
            float h = 26f;
            float y = rect.y + 2f;

            if (activeCategory == GearCategory.Weapons)
            {
                string typeLabel = weaponTypeFilter == WeaponTypeFilter.All
                    ? "TMM_GearRef_FilterWeaponAll".Translate().ToString()
                    : (weaponTypeFilter == WeaponTypeFilter.Ranged
                        ? "TMM_GearRef_FilterWeaponRanged".Translate().ToString()
                        : "TMM_GearRef_FilterWeaponMelee".Translate().ToString());
                if (Widgets.ButtonText(new Rect(x, y, 165f, h), typeLabel))
                {
                    var opts = new List<FloatMenuOption>
                    {
                        new FloatMenuOption("TMM_GearRef_FilterWeaponAll".Translate(), delegate { weaponTypeFilter = WeaponTypeFilter.All; RebuildFilteredAndSorted(); }),
                        new FloatMenuOption("TMM_GearRef_FilterWeaponRanged".Translate(), delegate { weaponTypeFilter = WeaponTypeFilter.Ranged; RebuildFilteredAndSorted(); }),
                        new FloatMenuOption("TMM_GearRef_FilterWeaponMelee".Translate(), delegate { weaponTypeFilter = WeaponTypeFilter.Melee; RebuildFilteredAndSorted(); })
                    };
                    Find.WindowStack.Add(new FloatMenu(opts));
                }
                x += 173f;
            }
            else
            {
                string layerText = layerFilter == null
                    ? "TMM_GearRef_FilterLayerAll".Translate().ToString()
                    : "TMM_GearRef_FilterLayerLabel".Translate(layerFilter.LabelCap).ToString();
                if (Widgets.ButtonText(new Rect(x, y, 185f, h), layerText.Truncate(173f)))
                {
                    var opts = new List<FloatMenuOption>
                    {
                        new FloatMenuOption("TMM_GearRef_FilterLayerAll".Translate(), delegate { layerFilter = null; RebuildFilteredAndSorted(); })
                    };
                    for (int i = 0; i < availableLayers.Count; i++)
                    {
                        ApparelLayerDef layer = availableLayers[i];
                        opts.Add(new FloatMenuOption(layer.LabelCap, delegate { layerFilter = layer; RebuildFilteredAndSorted(); }));
                    }
                    Find.WindowStack.Add(new FloatMenu(opts));
                }
                x += 193f;

                string partText = bodyPartFilter == null
                    ? "TMM_GearRef_FilterPartAll".Translate().ToString()
                    : "TMM_GearRef_FilterPartLabel".Translate(bodyPartFilter.LabelCap).ToString();
                if (Widgets.ButtonText(new Rect(x, y, 185f, h), partText.Truncate(173f)))
                {
                    var opts = new List<FloatMenuOption>
                    {
                        new FloatMenuOption("TMM_GearRef_FilterPartAll".Translate(), delegate { bodyPartFilter = null; RebuildFilteredAndSorted(); })
                    };
                    for (int i = 0; i < availableBodyParts.Count; i++)
                    {
                        BodyPartGroupDef part = availableBodyParts[i];
                        opts.Add(new FloatMenuOption(part.LabelCap, delegate { bodyPartFilter = part; RebuildFilteredAndSorted(); }));
                    }
                    Find.WindowStack.Add(new FloatMenu(opts));
                }
                x += 193f;
            }

            string techText = !techLevelFilter.HasValue
                ? "TMM_GearRef_FilterTechAll".Translate().ToString()
                : "TMM_GearRef_FilterTechLabel".Translate(techLevelFilter.Value.ToStringHuman().CapitalizeFirst()).ToString();
            if (Widgets.ButtonText(new Rect(x, y, 175f, h), techText.Truncate(163f)))
            {
                var opts = new List<FloatMenuOption>
                {
                    new FloatMenuOption("TMM_GearRef_FilterTechAll".Translate(), delegate { techLevelFilter = null; RebuildFilteredAndSorted(); })
                };
                for (int i = 0; i < availableTechLevels.Count; i++)
                {
                    TechLevel tl = availableTechLevels[i];
                    opts.Add(new FloatMenuOption(tl.ToStringHuman().CapitalizeFirst(), delegate { techLevelFilter = tl; RebuildFilteredAndSorted(); }));
                }
                Find.WindowStack.Add(new FloatMenu(opts));
            }
            x += 183f;

            string craftText = craftFilter == CraftabilityFilter.All
                ? "TMM_GearRef_FilterCraftAll".Translate().ToString()
                : (craftFilter == CraftabilityFilter.Craftable
                    ? "TMM_GearRef_FilterCraftable".Translate().ToString()
                    : "TMM_GearRef_FilterNonCraftable".Translate().ToString());
            if (Widgets.ButtonText(new Rect(x, y, 165f, h), craftText.Truncate(153f)))
            {
                var opts = new List<FloatMenuOption>
                {
                    new FloatMenuOption("TMM_GearRef_FilterCraftAll".Translate(), delegate { craftFilter = CraftabilityFilter.All; RebuildFilteredAndSorted(); }),
                    new FloatMenuOption("TMM_GearRef_FilterCraftable".Translate(), delegate { craftFilter = CraftabilityFilter.Craftable; RebuildFilteredAndSorted(); }),
                    new FloatMenuOption("TMM_GearRef_FilterNonCraftable".Translate(), delegate { craftFilter = CraftabilityFilter.NonCraftable; RebuildFilteredAndSorted(); })
                };
                Find.WindowStack.Add(new FloatMenu(opts));
            }
            x += 173f;

            string statText = requiredStatFilter == null
                ? "TMM_GearRef_FilterStatAll".Translate().ToString()
                : "TMM_GearRef_FilterStatLabel".Translate(requiredStatFilter.Header).ToString();
            float statBtnW = Mathf.Min(230f, Mathf.Max(150f, rect.xMax - x));
            if (Widgets.ButtonText(new Rect(x, y, statBtnW, h), statText.Truncate(statBtnW - 12f)))
            {
                var opts = new List<FloatMenuOption>
                {
                    new FloatMenuOption("TMM_GearRef_FilterStatAll".Translate(), delegate { requiredStatFilter = null; RebuildFilteredAndSorted(); })
                };
                for (int i = 0; i < columns.Count; i++)
                {
                    StatColumn col = columns[i];
                    opts.Add(new FloatMenuOption(col.Header, delegate { requiredStatFilter = col; RebuildFilteredAndSorted(); }));
                }
                Find.WindowStack.Add(new FloatMenu(opts));
            }
        }

        private float DrawSourceFilterButton(Rect rect, string label, SourceFilter target)
        {
            if (DrawTabButton(rect, label, sourceFilter == target))
            {
                if (sourceFilter != target)
                {
                    sourceFilter = target;
                    RebuildFilteredAndSorted();
                }
            }
            return rect.xMax;
        }

        private static bool DrawTabButton(Rect rect, string label, bool selected)
        {
            if (selected)
            {
                Widgets.DrawBoxSolid(rect, new Color(0.24f, 0.34f, 0.48f, 0.85f));
                Widgets.DrawBox(rect, 1);
            }
            return Widgets.ButtonText(rect, label, !selected, true, true);
        }

        private void DrawTable(Rect rect)
        {
            bool showIcon = IsColumnVisible(ColKeyIcon);
            bool showLabel = IsColumnVisible(ColKeyLabel);
            bool showSource = IsColumnVisible(ColKeySource);

            float totalWidth = (showIcon ? IconColWidth : 0f)
                + (showLabel ? LabelColWidth : 0f)
                + (showSource ? SourceColWidth : 0f);
            for (int i = 0; i < columns.Count; i++)
            {
                if (IsColumnVisible(columns[i].Key))
                {
                    totalWidth += columns[i].Width;
                }
            }
            totalWidth = Mathf.Max(totalWidth, rect.width - 16f);

            float contentHeight = HeaderHeight + filteredRows.Count * RowHeight + 8f;
            Rect viewRect = new Rect(0f, 0f, totalWidth, Mathf.Max(contentHeight, rect.height - 16f));

            Widgets.BeginScrollView(rect, ref tableScroll, viewRect);

            DrawHeaderRow(new Rect(0f, 0f, totalWidth, HeaderHeight), showIcon, showLabel, showSource);

            if (filteredRows.Count == 0)
            {
                Text.Anchor = TextAnchor.MiddleCenter;
                GUI.color = Color.gray;
                Widgets.Label(new Rect(0f, HeaderHeight + 16f, Mathf.Min(totalWidth, rect.width), 32f), "TMM_GearRef_Empty".Translate());
                GUI.color = Color.white;
                Text.Anchor = TextAnchor.UpperLeft;
            }
            else
            {
                float visibleTop = tableScroll.y;
                float visibleBottom = tableScroll.y + rect.height;
                for (int i = 0; i < filteredRows.Count; i++)
                {
                    float rowY = HeaderHeight + i * RowHeight;
                    if (rowY + RowHeight < visibleTop || rowY > visibleBottom) continue;
                    DrawDataRow(new Rect(0f, rowY, totalWidth, RowHeight), filteredRows[i], i, showIcon, showLabel, showSource);
                }
            }

            Widgets.EndScrollView();
        }

        private void DrawHeaderRow(Rect rect, bool showIcon, bool showLabel, bool showSource)
        {
            Widgets.DrawBoxSolid(rect, new Color(0.16f, 0.18f, 0.22f, 0.95f));
            float x = 0f;

            if (showIcon)
            {
                Rect iconHdr = new Rect(x, rect.y, IconColWidth, rect.height);
                HandleHeaderRightClick(iconHdr, ColKeyIcon, "TMM_GearRef_ColIcon".Translate().ToString());
                x += IconColWidth;
            }

            if (showLabel)
            {
                string lbl = "TMM_GearRef_ColName".Translate().ToString();
                Rect r = new Rect(x, rect.y, LabelColWidth, rect.height);
                DrawSortHeader(r, lbl, SortColumnKind.Label, null, ColKeyLabel);
                x += LabelColWidth;
            }

            if (showSource)
            {
                string src = "TMM_GearRef_ColSource".Translate().ToString();
                Rect r = new Rect(x, rect.y, SourceColWidth, rect.height);
                DrawSortHeader(r, src, SortColumnKind.Source, null, ColKeySource);
                x += SourceColWidth;
            }

            for (int i = 0; i < columns.Count; i++)
            {
                StatColumn col = columns[i];
                if (!IsColumnVisible(col.Key)) continue;
                DrawSortHeader(new Rect(x, rect.y, col.Width, rect.height), col.Header, SortColumnKind.Stat, col, col.Key);
                x += col.Width;
            }
        }

        private void HandleHeaderRightClick(Rect rect, string colKey, string colLabel)
        {
            if (Event.current.type == EventType.MouseDown && Event.current.button == 1 && rect.Contains(Event.current.mousePosition))
            {
                Event.current.Use();
                var opts = new List<FloatMenuOption>();
                if (CountVisibleColumns(GetAllColumnEntries()) > 1)
                {
                    opts.Add(new FloatMenuOption("TMM_GearRef_HideColumn".Translate(colLabel), delegate { SetColumnHidden(colKey, true); }));
                }
                opts.Add(new FloatMenuOption("TMM_GearRef_OpenColumns".Translate(), delegate { OpenColumnsDialog(); }));
                Find.WindowStack.Add(new FloatMenu(opts));
            }
        }

        private void DrawSortHeader(Rect rect, string label, SortColumnKind kind, StatColumn statCol, string colKey)
        {
            bool isSorted = sortKind == kind && (kind != SortColumnKind.Stat || ReferenceEquals(sortStatColumn, statCol));
            string arrow = isSorted ? (sortAscending ? " ▲" : " ▼") : string.Empty;

            if (Mouse.IsOver(rect))
            {
                Widgets.DrawHighlight(rect);
            }

            Text.Font = GameFont.Tiny;
            Text.Anchor = TextAnchor.MiddleCenter;
            Widgets.Label(rect.ContractedBy(2f), label + arrow);
            Text.Anchor = TextAnchor.UpperLeft;
            Text.Font = GameFont.Small;

            if (statCol != null && statCol.Stat != null && !string.IsNullOrEmpty(statCol.Stat.description))
            {
                TooltipHandler.TipRegion(rect, statCol.Stat.LabelCap + "\n\n" + statCol.Stat.description);
            }

            HandleHeaderRightClick(rect, colKey, label);

            if (Widgets.ButtonInvisible(rect))
            {
                if (isSorted)
                {
                    sortAscending = !sortAscending;
                }
                else
                {
                    sortKind = kind;
                    sortStatColumn = statCol;
                    sortAscending = kind == SortColumnKind.Label || kind == SortColumnKind.Source;
                }
                RebuildFilteredAndSorted();
            }
        }

        private void DrawDataRow(Rect rect, GearRow row, int index, bool showIcon, bool showLabel, bool showSource)
        {
            if (index % 2 == 1)
            {
                Widgets.DrawAltRect(rect);
            }
            if (Mouse.IsOver(rect))
            {
                Widgets.DrawHighlight(rect);
            }

            float x = 0f;
            if (showIcon)
            {
                Rect iconRect = new Rect(x + 3f, rect.y + 3f, RowHeight - 6f, RowHeight - 6f);
                Widgets.ThingIcon(iconRect, row.Def, row.DefaultStuff);
                x += IconColWidth;
            }

            if (showLabel)
            {
                Text.Font = GameFont.Small;
                Text.Anchor = TextAnchor.MiddleLeft;
                string prefix = row.Def == compareA ? "[A] " : (row.Def == compareB ? "[B] " : string.Empty);
                Rect labelRect = new Rect(x + 4f, rect.y, LabelColWidth - 8f, rect.height);
                if (!string.IsNullOrEmpty(prefix))
                {
                    GUI.color = new Color(0.65f, 0.92f, 1f);
                }
                Widgets.Label(labelRect, (prefix + row.Label).Truncate(LabelColWidth - 8f));
                GUI.color = Color.white;
                x += LabelColWidth;
            }

            if (showSource)
            {
                Text.Font = GameFont.Tiny;
                Text.Anchor = TextAnchor.MiddleLeft;
                GUI.color = new Color(0.78f, 0.78f, 0.78f);
                Rect srcRect = new Rect(x + 4f, rect.y, SourceColWidth - 8f, rect.height);
                Widgets.Label(srcRect, row.SourceName);
                GUI.color = Color.white;
                x += SourceColWidth;
            }

            Text.Font = GameFont.Tiny;
            Text.Anchor = TextAnchor.MiddleRight;
            for (int i = 0; i < columns.Count; i++)
            {
                StatColumn col = columns[i];
                if (!IsColumnVisible(col.Key)) continue;
                Rect cellRect = new Rect(x + 4f, rect.y, col.Width - 10f, rect.height);
                string text;
                if (row.Formatted.TryGetValue(col, out text))
                {
                    Widgets.Label(cellRect, text);
                }
                else
                {
                    GUI.color = new Color(0.55f, 0.55f, 0.55f);
                    Widgets.Label(cellRect, "—");
                    GUI.color = Color.white;
                }
                x += col.Width;
            }

            Text.Anchor = TextAnchor.UpperLeft;
            Text.Font = GameFont.Small;

            if (Event.current.type == EventType.MouseDown && Event.current.button == 1 && rect.Contains(Event.current.mousePosition))
            {
                Event.current.Use();
                OpenRowContextMenu(row);
            }

            if (Widgets.ButtonInvisible(rect))
            {
                Find.WindowStack.Add(new Dialog_InfoCard(row.Def, row.DefaultStuff));
            }
        }

        private static string AvailabilityLabel(AvailabilityFilter filter)
        {
            switch (filter)
            {
                case AvailabilityFilter.InColonyStock:
                    return "TMM.GearUx.AvailStock".Translate().ToString();
                case AvailabilityFilter.CraftableNow:
                    return "TMM.GearUx.AvailCraftable".Translate().ToString();
                case AvailabilityFilter.Researched:
                    return "TMM.GearUx.AvailResearched".Translate().ToString();
                default:
                    return "TMM.GearUx.AvailAll".Translate().ToString();
            }
        }

        private void OpenRowContextMenu(GearRow row)
        {
            if (row == null || row.Def == null) return;
            var opts = new List<FloatMenuOption>
            {
                new FloatMenuOption("TMM.GearUx.CompareSetA".Translate(), delegate { compareA = row.Def; }),
                new FloatMenuOption("TMM.GearUx.CompareSetB".Translate(), delegate { compareB = row.Def; })
            };
            if (compareA != null && compareB != null)
            {
                opts.Add(new FloatMenuOption("TMM.GearUx.CompareOpenNow".Translate(),
                    delegate { Find.WindowStack.Add(new Dialog_GearCompare(compareA, compareB)); }));
            }
            Map curMap = Find.CurrentMap;
            if (curMap != null && GearCraftUtility.IsCraftableNow(curMap, row.Def))
            {
                ThingDef targetDef = row.Def;
                opts.Add(new FloatMenuOption("TMM.GearUx.OrderOneOnBench".Translate(), delegate
                {
                    Building_WorkTable bench;
                    bool ok = GearCraftUtility.TryQueueCraftBill(curMap, targetDef, 1, out bench);
                    if (ok) RefreshAvailabilityIfNeeded(true);
                    Messages.Message(ok
                        ? "TMM.GearUx.OrderOneSuccess".Translate(targetDef.LabelCap, bench.LabelCap)
                        : "TMM.GearUx.OrderOneFail".Translate(targetDef.LabelCap), MessageTypeDefOf.NeutralEvent, false);
                }));
            }
            opts.Add(new FloatMenuOption("TMM.GearUx.CompareInfoCard".Translate(),
                delegate { Find.WindowStack.Add(new Dialog_InfoCard(row.Def, row.DefaultStuff)); }));
            Find.WindowStack.Add(new FloatMenu(opts));
        }

        public int FilteredCount { get { return filteredRows.Count; } }

        public bool ContainsFilteredDef(ThingDef def)
        {
            if (def == null) return false;
            for (int i = 0; i < filteredRows.Count; i++)
            {
                if (filteredRows[i] != null && filteredRows[i].Def == def) return true;
            }
            return false;
        }

        public void RefreshAvailabilityIfNeeded(bool force = false)
        {
            if (availabilityFilter == AvailabilityFilter.All) return;
            EnsureCache();
            Map curMap = Find.CurrentMap;
            int curTick = Find.TickManager != null ? Find.TickManager.TicksGame : -1;
            float now = Time.realtimeSinceStartup;
            if (force || curMap != lastAvailabilityMap || lastAvailabilityRefreshTick < 0 ||
                curTick < lastAvailabilityRefreshTick || curTick - lastAvailabilityRefreshTick >= 60 ||
                now - lastAvailabilityRealtime >= 1.0f)
            {
                RebuildFilteredAndSorted();
            }
        }

        public void SetAvailabilityFilter(int mode)
        {
            EnsureCache();
            availabilityFilter = (AvailabilityFilter)Mathf.Clamp(mode, 0, 3);
            RebuildFilteredAndSorted();
        }

        public void SetCompareSlots(ThingDef a, ThingDef b)
        {
            compareA = a;
            compareB = b;
        }

        private void EnsureCache()
        {
            if (!cacheDirty) return;
            cacheDirty = false;

            string sortKey = sortStatColumn == null ? null : sortStatColumn.Key;
            string filterKey = requiredStatFilter == null ? null : requiredStatFilter.Key;
            columns.Clear();
            allRows.Clear();
            availableTechLevels.Clear();
            availableLayers.Clear();
            availableBodyParts.Clear();

            List<ThingDef> defs = DefDatabase<ThingDef>.AllDefsListForReading
                .Where(d => IsMatchingCategory(d, activeCategory))
                .ToList();

            var statMap = new Dictionary<string, StatColumn>();
            var techSet = new HashSet<TechLevel>();
            var layerSet = new HashSet<ApparelLayerDef>();
            var partSet = new HashSet<BodyPartGroupDef>();

            for (int i = 0; i < defs.Count; i++)
            {
                ThingDef def = defs[i];
                techSet.Add(def.techLevel);
                if (activeCategory == GearCategory.Apparel && def.apparel != null)
                {
                    if (def.apparel.layers != null)
                    {
                        for (int l = 0; l < def.apparel.layers.Count; l++)
                        {
                            if (def.apparel.layers[l] != null) layerSet.Add(def.apparel.layers[l]);
                        }
                    }
                    if (def.apparel.bodyPartGroups != null)
                    {
                        for (int b = 0; b < def.apparel.bodyPartGroups.Count; b++)
                        {
                            if (def.apparel.bodyPartGroups[b] != null) partSet.Add(def.apparel.bodyPartGroups[b]);
                        }
                    }
                }

                CollectStatColumns(def.statBases, false, statMap);
                if (activeCategory == GearCategory.Apparel)
                {
                    CollectStatColumns(def.equippedStatOffsets, true, statMap);
                }
            }

            availableTechLevels.AddRange(techSet.OrderBy(t => (int)t));
            availableLayers.AddRange(layerSet.OrderBy(l => l.drawOrder).ThenBy(l => l.label ?? l.defName));
            availableBodyParts.AddRange(partSet.OrderBy(p => p.listOrder).ThenBy(p => p.label ?? p.defName));

            EnsureCoreStatColumn(StatDefOf.MarketValue, false, statMap);
            EnsureCoreStatColumn(StatDefOf.Mass, false, statMap);
            string[] calculatedStats = activeCategory == GearCategory.Weapons
                ? new[] { "MeleeWeapon_AverageDPS", "MeleeWeapon_AverageArmorPenetration", "RangedWeapon_Cooldown" }
                : new[] { "ArmorRating_Sharp", "ArmorRating_Blunt", "ArmorRating_Heat", "Insulation_Cold", "Insulation_Heat" };
            foreach (string name in calculatedStats)
            {
                StatDef stat = DefDatabase<StatDef>.GetNamedSilentFail(name);
                if (stat == null) continue;
                EnsureCoreStatColumn(stat, false, statMap);
                statMap["BASE:" + name].EvaluateWithoutExplicitBase = true;
            }

            columns.AddRange(
                statMap.Values
                    .OrderBy(c => c.IsEquippedOffset ? 1 : 0)
                    .ThenBy(c => c.Stat.category != null ? c.Stat.category.displayOrder : 9999)
                    .ThenByDescending(c => c.Stat.displayPriorityInCategory)
                    .ThenBy(c => c.Stat.label ?? c.Stat.defName, StringComparer.CurrentCultureIgnoreCase));
            if (activeCategory == GearCategory.Weapons)
            {
                AddRangedColumn("TMM_GearRef_RangedDamage", (d, s, v) => v.defaultProjectile.projectile.GetDamageAmount(d, s, null));
                AddRangedColumn("TMM_GearRef_RangedRange", (d, s, v) => v.range * d.GetStatValueAbstract(StatDefOf.RangedWeapon_RangeMultiplier, s));
                AddRangedColumn("TMM_GearRef_RangedWarmup", (d, s, v) => v.warmupTime * d.GetStatValueAbstract(StatDefOf.RangedWeapon_WarmupMultiplier, s));
                AddRangedColumn("TMM_GearRef_RangedBurst", (d, s, v) => Mathf.Max(1, v.burstShotCount));
                AddRangedColumn("TMM_GearRef_RangedDps", (d, s, v) => EquipmentLoadoutStats.RangedDps(new EquipmentLoadoutEntry(d), null));
            }
            sortStatColumn = columns.Find(c => c.Key == sortKey);
            requiredStatFilter = columns.Find(c => c.Key == filterKey);
            if (sortKind == SortColumnKind.Stat && sortStatColumn == null)
            {
                sortKind = SortColumnKind.Label;
                sortAscending = true;
            }

            for (int i = 0; i < defs.Count; i++)
            {
                ThingDef def = defs[i];
                ThingDef stuff = GenStuff.DefaultStuffFor(def);
                GearRow row = new GearRow
                {
                    Def = def,
                    DefaultStuff = stuff,
                    Label = def.LabelCap.ToString(),
                    SourceName = ResolveSourceName(def),
                    SourceKind = ResolveSourceFilter(def),
                    Craftable = def.recipeMaker != null
                };

                for (int c = 0; c < columns.Count; c++)
                {
                    StatColumn col = columns[c];
                    float? val = col.ReadCustom == null ? TryGetStatValue(def, stuff, col) : col.ReadCustom(def, stuff);
                    if (!IsUsableStat(val)) val = null;
                    row.Values[col] = val;
                    if (val.HasValue)
                    {
                        ToStringNumberSense sense = col.IsEquippedOffset ? ToStringNumberSense.Offset : ToStringNumberSense.Absolute;
                        row.Formatted[col] = col.Stat == null ? val.Value.ToString("0.##", System.Globalization.CultureInfo.CurrentCulture)
                            : col.Stat.ValueToString(val.Value, sense, true);
                    }
                }

                allRows.Add(row);
            }

            RebuildFilteredAndSorted();
        }

        private void AddRangedColumn(string key, Func<ThingDef, ThingDef, VerbProperties, float> read)
        {
            string label = key.Translate();
            columns.Add(new StatColumn
            {
                Key = "CUSTOM:" + key,
                Header = label,
                Width = Mathf.Max(StatColMinWidth, Mathf.Min(150f, Text.CalcSize(label).x + 28f)),
                ReadCustom = (def, stuff) =>
                {
                    VerbProperties verb = def.IsRangedWeapon && def.Verbs != null
                        ? def.Verbs.FirstOrDefault(v => !v.IsMeleeAttack && v.LaunchesProjectile && v.defaultProjectile != null && v.defaultProjectile.projectile != null)
                        : null;
                    return verb == null ? (float?)null : read(def, stuff, verb);
                }
            });
        }

        private static bool IsMatchingCategory(ThingDef def, GearCategory category)
        {
            if (def == null) return false;
            if (category == GearCategory.Weapons)
            {
                return def.IsWeapon && (def.IsRangedWeapon || def.IsMeleeWeapon);
            }
            return def.IsApparel;
        }

        private static void CollectStatColumns(List<StatModifier> list, bool isOffset, Dictionary<string, StatColumn> map)
        {
            if (list == null) return;
            for (int i = 0; i < list.Count; i++)
            {
                StatModifier mod = list[i];
                StatDef stat = mod != null ? mod.stat : null;
                if (stat == null || stat.alwaysHide) continue;
                EnsureCoreStatColumn(stat, isOffset, map);
            }
        }

        private static void EnsureCoreStatColumn(StatDef stat, bool isOffset, Dictionary<string, StatColumn> map)
        {
            if (stat == null) return;
            string key = (isOffset ? "OFF:" : "BASE:") + stat.defName;
            if (map.ContainsKey(key)) return;

            string label = stat.LabelCap.ToString();
            if (isOffset)
            {
                label = "+" + label;
            }
            float w = Mathf.Max(StatColMinWidth, Mathf.Min(150f, Text.CalcSize(label).x + 28f));
            map[key] = new StatColumn
            {
                Key = key,
                Stat = stat,
                IsEquippedOffset = isOffset,
                Header = label,
                Width = w
            };
        }

        private static float? TryGetStatValue(ThingDef def, ThingDef stuff, StatColumn col)
        {
            StatDef stat = col.Stat;
            if (stat.defName == "RangedWeapon_Cooldown" && !def.IsRangedWeapon) return null;
            if ((stat.defName == "MeleeWeapon_AverageDPS" || stat.defName == "MeleeWeapon_AverageArmorPenetration")
                && (def.tools == null || def.tools.Count == 0)) return null;
            if (stat.Worker != null && !stat.Worker.ShouldShowFor(StatRequest.For(def, stuff)))
            {
                return null;
            }

            if (col.IsEquippedOffset)
            {
                if (!StatUtility.StatListContains(def.equippedStatOffsets, stat))
                {
                    return null;
                }
                return def.equippedStatOffsets.GetStatOffsetFromList(stat);
            }

            bool hasExplicit = StatUtility.StatListContains(def.statBases, stat)
                || stat == StatDefOf.MarketValue
                || stat == StatDefOf.Mass;
            if (!hasExplicit && !col.EvaluateWithoutExplicitBase)
            {
                return null;
            }

            return def.GetStatValueAbstract(stat, stuff);
        }

        private static string ResolveSourceName(ThingDef def)
        {
            if (def.modContentPack == null) return "RimWorld";
            return def.modContentPack.Name ?? def.modContentPack.PackageIdPlayerFacing ?? "RimWorld";
        }

        private static SourceFilter ResolveSourceFilter(ThingDef def)
        {
            if (def.modContentPack == null || def.modContentPack.IsOfficialMod)
            {
                return SourceFilter.CoreAndDlc;
            }
            string pkg = def.modContentPack.PackageId;
            if (!string.IsNullOrEmpty(pkg) && pkg.Equals("colonyproject.integrated", StringComparison.OrdinalIgnoreCase))
            {
                return SourceFilter.TurboMegaMod;
            }
            return SourceFilter.OtherMods;
        }

        private void RebuildFilteredAndSorted()
        {
            filteredRows.Clear();
            string q = (searchQuery ?? string.Empty).Trim();
            Map curMap = Find.CurrentMap;
            lastAvailabilityMap = curMap;
            lastAvailabilityRefreshTick = Find.TickManager != null ? Find.TickManager.TicksGame : -1;
            lastAvailabilityRealtime = Time.realtimeSinceStartup;
            HashSet<ThingDef> inStockSet = availabilityFilter == AvailabilityFilter.InColonyStock
                ? GearCraftUtility.BuildInStockSet(curMap) : null;
            HashSet<ThingDef> craftableSet = availabilityFilter == AvailabilityFilter.CraftableNow
                ? GearCraftUtility.BuildCraftableNowSet(curMap) : null;

            for (int i = 0; i < allRows.Count; i++)
            {
                GearRow row = allRows[i];
                if (sourceFilter != SourceFilter.All && row.SourceKind != sourceFilter)
                {
                    continue;
                }
                if (techLevelFilter.HasValue && row.Def.techLevel != techLevelFilter.Value)
                {
                    continue;
                }
                if (craftFilter == CraftabilityFilter.Craftable && !row.Craftable)
                {
                    continue;
                }
                if (craftFilter == CraftabilityFilter.NonCraftable && row.Craftable)
                {
                    continue;
                }
                if (inStockSet != null && !inStockSet.Contains(row.Def))
                {
                    continue;
                }
                if (craftableSet != null && !craftableSet.Contains(row.Def))
                {
                    continue;
                }
                if (availabilityFilter == AvailabilityFilter.Researched && !GearCraftUtility.IsResearchedForCraft(row.Def))
                {
                    continue;
                }
                if (activeCategory == GearCategory.Weapons)
                {
                    if (weaponTypeFilter == WeaponTypeFilter.Ranged && !row.Def.IsRangedWeapon) continue;
                    if (weaponTypeFilter == WeaponTypeFilter.Melee && (!row.Def.IsMeleeWeapon || row.Def.IsRangedWeapon)) continue;
                }
                else
                {
                    if (layerFilter != null && (row.Def.apparel == null || row.Def.apparel.layers == null || !row.Def.apparel.layers.Contains(layerFilter)))
                    {
                        continue;
                    }
                    if (bodyPartFilter != null && (row.Def.apparel == null || row.Def.apparel.bodyPartGroups == null || !row.Def.apparel.bodyPartGroups.Contains(bodyPartFilter)))
                    {
                        continue;
                    }
                }
                if (requiredStatFilter != null)
                {
                    float? val;
                    if (!row.Values.TryGetValue(requiredStatFilter, out val) || !IsUsableStat(val))
                    {
                        continue;
                    }
                }
                if (!string.IsNullOrEmpty(q))
                {
                    bool matchLabel = row.Label.IndexOf(q, StringComparison.CurrentCultureIgnoreCase) >= 0;
                    bool matchDef = row.Def.defName.IndexOf(q, StringComparison.OrdinalIgnoreCase) >= 0;
                    if (!matchLabel && !matchDef) continue;
                }
                filteredRows.Add(row);
            }

            filteredRows.Sort(CompareRows);
        }

        private int CompareRows(GearRow a, GearRow b)
        {
            if (sortKind == SortColumnKind.Label)
            {
                int cmp = CompareLabels(a, b);
                return sortAscending ? cmp : -cmp;
            }

            if (sortKind == SortColumnKind.Source)
            {
                int cmp = string.Compare(a.SourceName, b.SourceName, StringComparison.CurrentCultureIgnoreCase);
                if (cmp == 0) cmp = CompareLabels(a, b);
                return sortAscending ? cmp : -cmp;
            }

            if (sortStatColumn != null)
            {
                float? va;
                float? vb;
                a.Values.TryGetValue(sortStatColumn, out va);
                b.Values.TryGetValue(sortStatColumn, out vb);

                bool hasA = IsUsableStat(va);
                bool hasB = IsUsableStat(vb);
                if (hasA != hasB) return hasA ? -1 : 1;
                if (hasA)
                {
                    int cmp = va.Value.CompareTo(vb.Value);
                    if (cmp != 0) return sortAscending ? cmp : -cmp;
                }
            }

            return CompareLabels(a, b);
        }

        private static bool IsUsableStat(float? value)
        {
            return value.HasValue && !float.IsNaN(value.Value) && !float.IsInfinity(value.Value);
        }

        private static int CompareLabels(GearRow a, GearRow b)
        {
            int cmp = string.Compare(a.Label, b.Label, StringComparison.CurrentCultureIgnoreCase);
            return cmp != 0 ? cmp : string.CompareOrdinal(a.Def.defName, b.Def.defName);
        }

        private sealed class Dialog_GearReferenceColumns : Window
        {
            private readonly MainTabWindow_GearReference owner;
            private Vector2 scroll = Vector2.zero;

            public Dialog_GearReferenceColumns(MainTabWindow_GearReference owner)
            {
                this.owner = owner;
                doCloseX = true;
                doCloseButton = true;
                draggable = true;
                forcePause = false;
                absorbInputAroundWindow = false;
                closeOnClickedOutside = true;
            }

            public override Vector2 InitialSize
            {
                get { return new Vector2(400f, 540f); }
            }

            public override void DoWindowContents(Rect inRect)
            {
                Text.Font = GameFont.Medium;
                Widgets.Label(new Rect(0f, 0f, inRect.width, 30f), "TMM_GearRef_ColumnsTitle".Translate());
                Text.Font = GameFont.Small;

                float btnY = 36f;
                float btnW = (inRect.width - 12f) / 3f;
                if (Widgets.ButtonText(new Rect(0f, btnY, btnW, 26f), "TMM_GearRef_ShowAllCols".Translate()))
                {
                    owner.ShowAllColumns();
                }
                if (Widgets.ButtonText(new Rect(btnW + 6f, btnY, btnW, 26f), "TMM_GearRef_HideEmptyCols".Translate()))
                {
                    owner.HideEmptyColumns();
                }
                if (Widgets.ButtonText(new Rect((btnW + 6f) * 2f, btnY, btnW, 26f), "TMM_GearRef_BasicCols".Translate()))
                {
                    owner.ApplyEssentialColumnsPreset();
                }

                List<ColumnToggleEntry> entries = owner.GetAllColumnEntries();
                Rect listOuter = new Rect(0f, btnY + 34f, inRect.width, inRect.height - (btnY + 34f) - 48f);
                float rowH = 26f;
                Rect viewRect = new Rect(0f, 0f, listOuter.width - 16f, entries.Count * rowH);
                Widgets.BeginScrollView(listOuter, ref scroll, viewRect);

                int visibleCount = owner.CountVisibleColumns(entries);
                for (int i = 0; i < entries.Count; i++)
                {
                    ColumnToggleEntry entry = entries[i];
                    bool visible = owner.IsColumnVisible(entry.Key);
                    bool next = visible;
                    Rect rowRect = new Rect(4f, i * rowH, viewRect.width - 8f, rowH - 2f);
                    if (i % 2 == 1) Widgets.DrawAltRect(rowRect);
                    Widgets.CheckboxLabeled(rowRect, entry.Label.Truncate(rowRect.width - 32f), ref next);
                    if (next != visible)
                    {
                        if (!next && visibleCount <= 1) continue;
                        owner.SetColumnHidden(entry.Key, !next);
                    }
                }

                Widgets.EndScrollView();
            }
        }
    }
}
