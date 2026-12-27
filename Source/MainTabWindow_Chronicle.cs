using System.Collections.Generic;
using System.Linq;
using RimWorld;
using UnityEngine;
using Verse;

namespace TurboMegaMod
{
    /// «Хроника Искры»: current act, faction storylines, open and offered quests, decision log.
    public class MainTabWindow_Chronicle : MainTabWindow
    {
        private sealed class ArcProgress
        {
            public string FactionName;
            public int Done;
            public int Total;
        }

        private Vector2 scroll;
        private float viewHeight = 600f;
        private int activeTab; // 0 = All, 1 = Active/Offered, 2 = Factions, 3 = History
        private int cachedAct = 1;
        private int cachedHolodisk;
        private bool hasStory;
        private int lastRefreshTick = -1;
        private readonly List<string> cachedActive = new List<string>();
        private readonly List<string> cachedOffered = new List<string>();
        private readonly List<ArcProgress> cachedArcs = new List<ArcProgress>();
        private readonly List<string> cachedHistory = new List<string>();

        public override Vector2 InitialSize { get { return new Vector2(820f, 660f); } }

        public override void PreOpen()
        {
            base.PreOpen();
            RebuildCache();
        }

        private void RebuildCache()
        {
            cachedActive.Clear();
            cachedOffered.Clear();
            cachedArcs.Clear();
            cachedHistory.Clear();
            SparkStory s = SparkStory.Instance;
            lastRefreshTick = Find.TickManager != null ? Find.TickManager.TicksGame : -1;
            hasStory = s != null;
            if (s == null) return;

            cachedAct = Mathf.Max(1, s.GetInt("act"));
            cachedHolodisk = s.GetInt("holodisk");

            foreach (StoryQuestRun r in s.Runs)
            {
                if (r == null || r.Def == null) continue;
                if (r.status == StoryQuestStatus.Active)
                {
                    StoryQuestDef d = r.Def;
                    StoryContext ctx = s.Context(r);
                    string obj = r.stage >= 0 && r.stage < d.stages.Count ? d.stages[r.stage].Objective(ctx) : "";
                    cachedActive.Add(d.LabelCap + " — " + StoryUtil.GiverName(d) + (obj.NullOrEmpty() ? "" : ": " + obj));
                }
                else if (r.status == StoryQuestStatus.Offered)
                {
                    cachedOffered.Add(r.Def.LabelCap + " — " + StoryUtil.GiverName(r.Def));
                }
            }

            var arcs = DefDatabase<StoryQuestDef>.AllDefsListForReading
                .Where(d => d != null && !d.faction.NullOrEmpty() && !d.main)
                .GroupBy(d => d.faction)
                .OrderBy(x => x.Key);
            foreach (var g in arcs)
            {
                Faction f = StoryUtil.FactionOf(g.Key);
                if (f == null) continue;
                int done = 0;
                int total = 0;
                foreach (StoryQuestDef d in g)
                {
                    total++;
                    if (s.IsDone(d.defName)) done++;
                }
                cachedArcs.Add(new ArcProgress { FactionName = f.Name, Done = done, Total = total });
            }

            foreach (StoryQuestRun r in s.Runs
                .Where(x => x != null && (x.status == StoryQuestStatus.Completed || x.status == StoryQuestStatus.Failed) && x.Def != null)
                .OrderByDescending(x => x.finishedTick))
            {
                cachedHistory.Add(r.Def.LabelCap + " → " + DecisionLabel(s, r));
            }
        }

        /// Lines the window shows; public so the probe can check the model without drawing.
        public static List<string> BuildLines(SparkStory s)
        {
            var lines = new List<string>();
            if (s == null) { lines.Add("TMM.Story.NoStory".Translate()); return lines; }
            lines.Add("## " + "TMM.Story.ActHeader".Translate(Mathf.Max(1, s.GetInt("act"))));
            lines.Add("TMM.Story.Holodisk".Translate(s.GetInt("holodisk"), 4));

            var active = s.Runs.Where(r => r.status == StoryQuestStatus.Active && r.Def != null).ToList();
            lines.Add("## " + "TMM.Story.ActiveHeader".Translate(active.Count));
            foreach (StoryQuestRun r in active)
            {
                StoryQuestDef d = r.Def;
                StoryContext ctx = s.Context(r);
                string obj = r.stage >= 0 && r.stage < d.stages.Count ? d.stages[r.stage].Objective(ctx) : "";
                lines.Add("• " + d.LabelCap + " — " + StoryUtil.GiverName(d) + (obj.NullOrEmpty() ? "" : ": " + obj));
            }

            var offered = s.Runs.Where(r => r.status == StoryQuestStatus.Offered && r.Def != null).ToList();
            if (offered.Count > 0)
            {
                lines.Add("## " + "TMM.Story.OfferedHeader".Translate());
                foreach (StoryQuestRun r in offered) lines.Add("• " + r.Def.LabelCap + " — " + StoryUtil.GiverName(r.Def));
            }

            var arcs = DefDatabase<StoryQuestDef>.AllDefs.Where(d => !d.faction.NullOrEmpty() && !d.main)
                .GroupBy(d => d.faction).ToList();
            if (arcs.Count > 0)
            {
                lines.Add("## " + "TMM.Story.ArcsHeader".Translate());
                foreach (var g in arcs.OrderBy(x => x.Key))
                {
                    Faction f = StoryUtil.FactionOf(g.Key);
                    if (f == null) continue;
                    int done = g.Count(d => s.IsDone(d.defName));
                    lines.Add("• " + f.Name + ": " + done + " / " + g.Count());
                }
            }

            var finished = s.Runs.Where(r => (r.status == StoryQuestStatus.Completed || r.status == StoryQuestStatus.Failed) && r.Def != null)
                .OrderByDescending(r => r.finishedTick).ToList();
            lines.Add("## " + "TMM.Story.LogHeader".Translate(finished.Count));
            foreach (StoryQuestRun r in finished)
                lines.Add("• " + r.Def.LabelCap + " → " + DecisionLabel(s, r));
            return lines;
        }

        private static string DecisionLabel(SparkStory story, StoryQuestRun run)
        {
            if (!run.outcome.NullOrEmpty() && run.history != null)
            {
                // Match the recorded stage as well as the outcome. Different choices may reuse an outcome ID.
                string suffix = ":" + run.outcome;
                for (int i = run.history.Count - 1; i >= 0; i--)
                {
                    string entry = run.history[i];
                    if (entry.NullOrEmpty() || !entry.EndsWith(suffix, System.StringComparison.Ordinal)) continue;
                    int stageIndex;
                    if (!int.TryParse(entry.Substring(0, entry.Length - suffix.Length), out stageIndex) ||
                        stageIndex < 0 || stageIndex >= run.Def.stages.Count) continue;
                    var stageWithChoices = run.Def.stages[stageIndex] as StoryStage_Choice;
                    if (stageWithChoices == null || stageWithChoices.choices == null) continue;
                    StoryChoice choice = stageWithChoices.choices.FirstOrDefault(c => c != null && c.outcome == run.outcome);
                    if (choice != null && !choice.label.NullOrEmpty())
                        return StoryUtil.Format(choice.label, story.Context(run));
                }
            }

            return run.status == StoryQuestStatus.Failed ? "TMM.Story.Failed".Translate() : "TMM.Story.Completed".Translate();
        }

        public override void DoWindowContents(Rect inRect)
        {
            int curTick = Find.TickManager != null ? Find.TickManager.TicksGame : -1;
            if (lastRefreshTick < 0 || curTick < lastRefreshTick || curTick - lastRefreshTick >= 60)
                RebuildCache();

            Text.Font = GameFont.Medium;
            Widgets.Label(new Rect(inRect.x, inRect.y, inRect.width - 230f, 34f), "TMM.Story.Title".Translate());
            Text.Font = GameFont.Small;
            MainButtonDef questsTab = MainButtonDefOf.Quests;
            if (questsTab != null && Widgets.ButtonText(new Rect(inRect.xMax - 224f, inRect.y + 2f, 110f, 28f), "TMM.UiPolish.ChronicleOpenQuests".Translate()))
                Find.MainTabsRoot.SetCurrentTab(questsTab, true);
            if (Widgets.ButtonText(new Rect(inRect.xMax - 108f, inRect.y + 2f, 108f, 28f), "TMM.UiPolish.ChronicleRefresh".Translate()))
                RebuildCache();

            if (!hasStory)
            {
                Widgets.Label(new Rect(inRect.x, inRect.y + 48f, inRect.width, 40f), "TMM.Story.NoStory".Translate());
                return;
            }

            Rect summary = new Rect(inRect.x, inRect.y + 38f, inRect.width, 34f);
            Widgets.DrawBoxSolid(summary, new Color(0.14f, 0.17f, 0.21f, 0.90f));
            GUI.color = new Color(0.95f, 0.80f, 0.45f);
            Widgets.Label(new Rect(summary.x + 10f, summary.y + 6f, 220f, 22f), "TMM.Story.ActHeader".Translate(cachedAct));
            GUI.color = Color.white;
            Rect diskBar = new Rect(summary.x + 240f, summary.y + 7f, summary.width - 252f, 20f);
            Widgets.FillableBar(diskBar, Mathf.Clamp01(cachedHolodisk / 4f));
            Text.Anchor = TextAnchor.MiddleCenter;
            Text.Font = GameFont.Tiny;
            Widgets.Label(diskBar, "TMM.Story.Holodisk".Translate(cachedHolodisk, 4));
            Text.Anchor = TextAnchor.UpperLeft;
            Text.Font = GameFont.Small;

            string[] tabs = { "TMM.UiPolish.ChronicleAll", "TMM.UiPolish.ChronicleActive", "TMM.UiPolish.ChronicleFactions", "TMM.UiPolish.ChronicleHistory" };
            float tabY = summary.yMax + 8f;
            float tabW = (inRect.width - 12f) / tabs.Length;
            for (int i = 0; i < tabs.Length; i++)
            {
                Rect tb = new Rect(inRect.x + i * (tabW + 4f), tabY, tabW, 28f);
                Color prev = GUI.color;
                if (activeTab == i) GUI.color = new Color(0.45f, 0.85f, 0.72f);
                if (Widgets.ButtonText(tb, tabs[i].Translate())) { activeTab = i; scroll.y = 0f; }
                GUI.color = prev;
            }

            Rect outRect = new Rect(inRect.x, tabY + 36f, inRect.width, inRect.height - (tabY + 36f - inRect.y));
            Rect view = new Rect(0f, 0f, outRect.width - 18f, viewHeight);
            Widgets.BeginScrollView(outRect, ref scroll, view);
            float y = 0f;
            bool drewAny = false;

            if (activeTab == 0 || activeTab == 1)
            {
                DrawSection(view.width, ref y, "TMM.Story.ActiveHeader".Translate(cachedActive.Count), cachedActive, new Color(0.55f, 0.92f, 0.65f));
                if (cachedActive.Count > 0) drewAny = true;
                if (cachedOffered.Count > 0)
                {
                    DrawSection(view.width, ref y, "TMM.Story.OfferedHeader".Translate(), cachedOffered, new Color(0.95f, 0.82f, 0.45f));
                    drewAny = true;
                }
            }
            if ((activeTab == 0 || activeTab == 2) && cachedArcs.Count > 0)
            {
                drewAny = true;
                DrawSectionHeader(view.width, ref y, "TMM.Story.ArcsHeader".Translate());
                for (int i = 0; i < cachedArcs.Count; i++)
                {
                    ArcProgress arc = cachedArcs[i];
                    Rect row = new Rect(4f, y, view.width - 8f, 24f);
                    if (i % 2 == 1) Widgets.DrawAltRect(row);
                    Widgets.Label(new Rect(row.x + 6f, row.y + 2f, row.width * 0.56f, 20f), arc.FactionName.Truncate(row.width * 0.55f));
                    Rect bar = new Rect(row.x + row.width * 0.58f, row.y + 4f, row.width * 0.40f, 16f);
                    Widgets.FillableBar(bar, arc.Total > 0 ? (float)arc.Done / arc.Total : 0f);
                    Text.Anchor = TextAnchor.MiddleCenter;
                    Text.Font = GameFont.Tiny;
                    Widgets.Label(bar, arc.Done + " / " + arc.Total);
                    Text.Anchor = TextAnchor.UpperLeft;
                    Text.Font = GameFont.Small;
                    y += 26f;
                }
                y += 8f;
            }
            if (activeTab == 0 || activeTab == 3)
            {
                DrawSection(view.width, ref y, "TMM.Story.LogHeader".Translate(cachedHistory.Count), cachedHistory, new Color(0.75f, 0.82f, 0.90f));
                if (cachedHistory.Count > 0) drewAny = true;
            }
            if (!drewAny)
            {
                GUI.color = new Color(0.70f, 0.74f, 0.78f);
                Widgets.Label(new Rect(8f, y + 6f, view.width - 16f, 28f), "TMM.UiPolish.ChronicleEmpty".Translate());
                GUI.color = Color.white;
                y += 38f;
            }
            viewHeight = Mathf.Max(y + 10f, outRect.height);
            Widgets.EndScrollView();
        }

        private static void DrawSectionHeader(float width, ref float y, string title)
        {
            Rect hdr = new Rect(0f, y, width, 26f);
            Widgets.DrawBoxSolid(hdr, new Color(0.18f, 0.22f, 0.28f, 0.70f));
            GUI.color = new Color(0.95f, 0.80f, 0.45f);
            Text.Anchor = TextAnchor.MiddleLeft;
            Widgets.Label(new Rect(hdr.x + 8f, hdr.y, hdr.width - 16f, hdr.height), title);
            Text.Anchor = TextAnchor.UpperLeft;
            GUI.color = Color.white;
            y += 30f;
        }

        private static void DrawSection(float width, ref float y, string title, List<string> items, Color bulletColor)
        {
            DrawSectionHeader(width, ref y, title);
            for (int i = 0; i < items.Count; i++)
            {
                string line = items[i];
                float h = Mathf.Max(22f, Text.CalcHeight(line, width - 26f));
                Rect row = new Rect(4f, y, width - 8f, h);
                if (i % 2 == 1) Widgets.DrawAltRect(row);
                Widgets.DrawBoxSolid(new Rect(row.x + 4f, row.y + 7f, 6f, 6f), bulletColor);
                Widgets.Label(new Rect(row.x + 16f, row.y + 1f, row.width - 20f, h), line);
                y += h + 3f;
            }
            y += 6f;
        }
    }
}
