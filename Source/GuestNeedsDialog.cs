using System;
using System.Collections.Generic;
using System.Linq;
using RimWorld;
using UnityEngine;
using Verse;

namespace TurboMegaMod
{
    public sealed class Dialog_GuestNeeds : Window
    {
        private sealed class GuestCardEntry
        {
            public Pawn pawn;
            public readonly List<Need> visibleNeeds = new List<Need>();
            public bool hasProblem;
            public string outdoorStatus;
            public string deathrestStatus;
            public string hemogenStatus;
            public string geneticStatus;
            public float cardHeight;
        }

        private readonly Building_ComplexDesk desk;
        private Vector2 scroll;
        private bool problemsOnly;
        private readonly List<GuestCardEntry> cachedEntries = new List<GuestCardEntry>();
        private readonly List<GuestCardEntry> displayEntries = new List<GuestCardEntry>();
        private int problemCount;
        private int lastRefreshTick = -1000;
        private Map cachedMap;
        private bool dirty = true;
        private static Texture2D barBgTex;
        private static Texture2D barRedTex;
        private static Texture2D barAmberTex;
        private static Texture2D barGreenTex;

        public Dialog_GuestNeeds(Building_ComplexDesk desk)
        {
            this.desk = desk;
            forcePause = true;
            doCloseX = true;
            doCloseButton = true;
            absorbInputAroundWindow = true;
        }

        public override Vector2 InitialSize { get { return new Vector2(920f, 760f); } }

        private static void EnsureBarTextures()
        {
            if (barBgTex != null) return;
            barBgTex = SolidColorMaterials.NewSolidColorTexture(new Color(0.14f, 0.14f, 0.16f, 0.9f));
            barRedTex = SolidColorMaterials.NewSolidColorTexture(new Color(0.78f, 0.25f, 0.25f, 0.95f));
            barAmberTex = SolidColorMaterials.NewSolidColorTexture(new Color(0.85f, 0.65f, 0.22f, 0.95f));
            barGreenTex = SolidColorMaterials.NewSolidColorTexture(new Color(0.32f, 0.72f, 0.42f, 0.95f));
        }

        private void RebuildCacheIfNeeded(Map map)
        {
            int now = Find.TickManager != null ? Find.TickManager.TicksGame : 0;
            if (!dirty && cachedMap == map && now >= lastRefreshTick && now - lastRefreshTick < 60) return;

            dirty = false;
            cachedMap = map;
            lastRefreshTick = now;
            cachedEntries.Clear();
            problemCount = 0;

            var clinic = map.GetComponent<ClinicGuests>();
            IEnumerable<Pawn> clinicPawns = (clinic != null && clinic.visits != null)
                ? clinic.visits.Where(v => v != null && v.pawn != null && v.pawn.MapHeld == map).Select(v => v.pawn)
                : Enumerable.Empty<Pawn>();

            List<Pawn> pawns = map.mapPawns.AllPawnsSpawned
                .Where(GuestDossiers.Arrived)
                .Concat(clinicPawns)
                .Distinct()
                .Where(p => p != null && p.needs != null)
                .OrderBy(p => p.LabelShortCap.ToString())
                .ToList();

            for (int i = 0; i < pawns.Count; i++)
            {
                Pawn p = pawns[i];
                var entry = new GuestCardEntry { pawn = p };
                List<Need> allNeeds = p.needs.AllNeeds;
                for (int n = 0; n < allNeeds.Count; n++)
                {
                    Need need = allNeeds[n];
                    if (need != null && need.def != null && need.def.showOnNeedList)
                    {
                        entry.visibleNeeds.Add(need);
                        if (need.CurLevelPercentage < 0.35f)
                        {
                            entry.hasProblem = true;
                            problemCount++;
                        }
                    }
                }
                entry.visibleNeeds.Sort((a, b) => b.def.listPriority.CompareTo(a.def.listPriority));
                entry.outdoorStatus = GuestOutdoor.Status(p);
                entry.deathrestStatus = GuestDeathrest.Status(p);
                entry.hemogenStatus = GuestHemogen.Status(p);
                entry.geneticStatus = GuestGeneticSupply.Status(p);

                int needRows = (entry.visibleNeeds.Count + 2) / 3;
                int statusLines = 0;
                if (!string.IsNullOrEmpty(entry.outdoorStatus)) statusLines++;
                if (!string.IsNullOrEmpty(entry.deathrestStatus)) statusLines++;
                if (!string.IsNullOrEmpty(entry.hemogenStatus)) statusLines++;
                if (!string.IsNullOrEmpty(entry.geneticStatus)) statusLines++;

                entry.cardHeight = 16f + 28f + needRows * 24f + (statusLines > 0 ? (6f + statusLines * 24f) : 0f);
                cachedEntries.Add(entry);
            }

            RebuildDisplayList();
        }

        private void RebuildDisplayList()
        {
            displayEntries.Clear();
            for (int i = 0; i < cachedEntries.Count; i++)
            {
                if (!problemsOnly || cachedEntries[i].hasProblem) displayEntries.Add(cachedEntries[i]);
            }
        }

        public override void DoWindowContents(Rect rect)
        {
            if (desk == null || !desk.Spawned) { Close(); return; }
            GameFont prevFont = Text.Font;
            TextAnchor prevAnchor = Text.Anchor;
            Color prevColor = GUI.color;
            try
            {
                EnsureBarTextures();
                RebuildCacheIfNeeded(desk.Map);

                Text.Font = GameFont.Medium;
                Widgets.Label(new Rect(0f, 0f, rect.width, 34f), "TMM.Outdoor.NeedsTitle".Translate());
                Text.Font = GameFont.Small;

                float helpHeight = 46f;
                Widgets.Label(new Rect(0f, 36f, rect.width, helpHeight), "TMM.Outdoor.NeedsHelp".Translate());

                // Compact toolbar
                float barY = 86f;
                Widgets.Label(new Rect(0f, barY + 4f, 340f, 24f), "TMM.UiPolish.GuestNeedsSummary".Translate(cachedEntries.Count, problemCount));

                Color btnPrevColor = GUI.color;
                if (problemsOnly) GUI.color = new Color(0.95f, 0.72f, 0.35f);
                if (Widgets.ButtonText(new Rect(rect.width - 286f, barY, 170f, 28f), "TMM.UiPolish.GuestNeedsProblemsOnly".Translate()))
                {
                    problemsOnly = !problemsOnly;
                    RebuildDisplayList();
                }
                GUI.color = btnPrevColor;

                if (Widgets.ButtonText(new Rect(rect.width - 110f, barY, 110f, 28f), "TMM.UiPolish.OutpostRefresh".Translate()))
                {
                    dirty = true;
                    RebuildCacheIfNeeded(desk.Map);
                }

                float totalHeight = 0f;
                for (int i = 0; i < displayEntries.Count; i++) totalHeight += displayEntries[i].cardHeight + 8f;

                Rect view = new Rect(0f, 124f, rect.width, rect.height - 170f);
                Rect content = new Rect(0f, 0f, view.width - 18f, Mathf.Max(view.height, totalHeight));
                Widgets.BeginScrollView(view, ref scroll, content);

                float y = 0f;
                for (int i = 0; i < displayEntries.Count; i++)
                {
                    GuestCardEntry entry = displayEntries[i];
                    Rect cardRect = new Rect(0f, y, content.width, entry.cardHeight);
                    Widgets.DrawMenuSection(cardRect);
                    Rect inner = cardRect.ContractedBy(8f);
                    float cy = inner.y;

                    // Header row
                    GUI.color = entry.hasProblem ? new Color(1f, 0.80f, 0.45f) : Color.white;
                    Widgets.Label(new Rect(inner.x, cy + 2f, inner.width - 120f, 24f), entry.pawn.LabelShortCap);
                    GUI.color = Color.white;
                    if (Widgets.ButtonText(new Rect(inner.xMax - 110f, cy, 110f, 24f), "TMM.Dossier.Focus".Translate()))
                    {
                        CameraJumper.TryJump(entry.pawn);
                    }
                    cy += 28f;

                    // Needs mini-bars (3 columns)
                    if (entry.visibleNeeds.Count > 0)
                    {
                        float colW = (inner.width - 12f) / 3f;
                        Text.Font = GameFont.Tiny;
                        for (int n = 0; n < entry.visibleNeeds.Count; n++)
                        {
                            Need need = entry.visibleNeeds[n];
                            float pct = Mathf.Clamp01(need.CurLevelPercentage);
                            int col = n % 3;
                            int row = n / 3;
                            Rect barRect = new Rect(inner.x + col * (colW + 6f), cy + row * 24f, colW, 20f);
                            Texture2D fill = pct < 0.20f ? barRedTex : (pct < 0.45f ? barAmberTex : barGreenTex);
                            Widgets.FillableBar(barRect, pct, fill, barBgTex, true);
                            string barText = need.def.LabelCap + ": " + (pct * 100f).ToString("0") + "%";
                            Text.Anchor = TextAnchor.MiddleCenter;
                            Widgets.Label(barRect, barText);
                            Text.Anchor = TextAnchor.UpperLeft;
                            TooltipHandler.TipRegion(barRect, barText);
                        }
                        Text.Font = GameFont.Small;
                        int needRows = (entry.visibleNeeds.Count + 2) / 3;
                        cy += needRows * 24f + 6f;
                    }

                    // Only render non-empty status lines
                    DrawStatusLine(inner, ref cy, entry.outdoorStatus);
                    DrawStatusLine(inner, ref cy, entry.deathrestStatus);
                    DrawStatusLine(inner, ref cy, entry.hemogenStatus);
                    DrawStatusLine(inner, ref cy, entry.geneticStatus);

                    y += entry.cardHeight + 8f;
                }

                if (displayEntries.Count == 0)
                {
                    string emptyKey = (problemsOnly && cachedEntries.Count > 0) ? "TMM.UiPolish.GuestNeedsNoProblems" : "TMM.Outdoor.NoGuests";
                    Widgets.Label(new Rect(8f, 8f, content.width - 16f, 40f), emptyKey.Translate());
                }

                Widgets.EndScrollView();
            }
            finally
            {
                Text.Font = prevFont;
                Text.Anchor = prevAnchor;
                GUI.color = prevColor;
            }
        }

        private static void DrawStatusLine(Rect inner, ref float cy, string text)
        {
            if (string.IsNullOrEmpty(text)) return;
            Text.Font = GameFont.Tiny;
            GUI.color = new Color(0.85f, 0.88f, 0.92f);
            Widgets.Label(new Rect(inner.x, cy, inner.width, 22f), text);
            GUI.color = Color.white;
            Text.Font = GameFont.Small;
            cy += 24f;
        }
    }
}
