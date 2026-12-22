using System;
using System.Collections.Generic;
using System.Linq;
using RimWorld;
using UnityEngine;
using Verse;

namespace TurboMegaMod
{
    public enum GarrisonTab { Watchtowers, Patrols, Spotlights }

    public sealed class Dialog_GarrisonConsole : Window
    {
        private readonly Map map;
        private GarrisonTab activeTab;
        private Vector2 scrollPos;

        public override Vector2 InitialSize { get { return new Vector2(960f, 600f); } }
        public GarrisonTab ActiveTab { get { return activeTab; } }

        public Dialog_GarrisonConsole(Map map, GarrisonTab initialTab = GarrisonTab.Watchtowers)
        {
            this.map = map;
            this.activeTab = initialTab;
            doCloseX = true;
            doCloseButton = true;
            forcePause = false;
            absorbInputAroundWindow = true;
            closeOnClickedOutside = false;
        }

        public void SelectTab(GarrisonTab tab)
        {
            activeTab = tab;
            scrollPos = Vector2.zero;
        }

        public static string FormatShiftWindow(int startHour, int endHour)
        {
            if (startHour == 0 && endHour == 24)
                return "TMM.Patrol.ShiftPresetAllDay".Translate().ToString();
            return string.Format("{0:00}:00–{1:00}:00", startHour, endHour % 24);
        }

        public static string FormatShiftAppliedMessage(int startHour, int endHour, int count)
        {
            return "TMM.Garrison.ShiftAllApplied".Translate(FormatShiftWindow(startHour, endHour), count).ToString();
        }

        public static List<FloatMenuOption> ShiftPresetOptions(Action<int, int> onSelect)
        {
            return new List<FloatMenuOption>
            {
                new FloatMenuOption("TMM.Patrol.ShiftPresetAllDay".Translate(), () => onSelect(0, 24)),
                new FloatMenuOption("TMM.Patrol.ShiftPresetDay".Translate(), () => onSelect(6, 18)),
                new FloatMenuOption("TMM.Patrol.ShiftPresetNight".Translate(), () => onSelect(18, 6)),
                new FloatMenuOption("TMM.Patrol.ShiftPresetMorning".Translate(), () => onSelect(6, 14)),
                new FloatMenuOption("TMM.Patrol.ShiftPresetEvening".Translate(), () => onSelect(14, 22))
            };
        }

        public override void DoWindowContents(Rect inRect)
        {
            if (map == null || Find.CurrentMap != map)
            {
                Close();
                return;
            }

            List<Building> towers = CollectBuildingsWithComp<CompWatchtower>();
            List<Building> spotlights = CompWallSpotlight.CollectPlayerSpotlights(map)
                .OrderBy(b => b.LabelCap.ToString()).ThenBy(b => b.thingIDNumber).ToList();
            ColonyPatrolRoute patrol = map.GetComponent<ColonyPatrolRoute>();
            int patrolCount = patrol != null ? patrol.Routes.Count : 0;

            Text.Font = GameFont.Medium;
            Widgets.Label(new Rect(inRect.x, inRect.y, inRect.width - 196f, 34f), "TMM.Garrison.Title".Translate());
            Text.Font = GameFont.Small;
            if (Widgets.ButtonText(new Rect(inRect.xMax - 185f, inRect.y + 2f, 185f, 28f), "TMM.Ranks.OpenGuideBtn".Translate()))
                Find.WindowStack.Add(new Dialog_ColonyRanks(null));

            float tabY = inRect.y + 40f;
            float tabW = (inRect.width - 16f) / 3f;
            DrawTabButton(new Rect(inRect.x, tabY, tabW, 30f), GarrisonTab.Watchtowers, "TMM.Garrison.TabWatchtowers".Translate(towers.Count));
            DrawTabButton(new Rect(inRect.x + tabW + 8f, tabY, tabW, 30f), GarrisonTab.Patrols, "TMM.Garrison.TabPatrols".Translate(patrolCount));
            DrawTabButton(new Rect(inRect.x + (tabW + 8f) * 2f, tabY, tabW, 30f), GarrisonTab.Spotlights, "TMM.Garrison.TabSpotlights".Translate(spotlights.Count));

            Rect body = new Rect(inRect.x, tabY + 38f, inRect.width, inRect.height - (tabY - inRect.y) - 88f);
            Widgets.DrawMenuSection(body);
            Rect inner = body.ContractedBy(8f);

            if (activeTab == GarrisonTab.Watchtowers)
                DrawWatchtowersTab(inner, towers);
            else if (activeTab == GarrisonTab.Patrols)
                DrawPatrolsTab(inner, patrol);
            else
                DrawSpotlightsTab(inner, spotlights);
        }

        private void DrawTabButton(Rect rect, GarrisonTab tab, string label)
        {
            Color prev = GUI.color;
            if (activeTab == tab)
                GUI.color = new Color(0.82f, 0.94f, 1f);
            if (Widgets.ButtonText(rect, label))
                SelectTab(tab);
            GUI.color = prev;
        }

        private List<Building> CollectBuildingsWithComp<T>() where T : ThingComp
        {
            var result = new List<Building>();
            if (map == null || map.listerBuildings == null) return result;
            List<Building> all = map.listerBuildings.allBuildingsColonist;
            for (int i = 0; i < all.Count; i++)
            {
                Building b = all[i];
                if (b != null && b.Spawned && b.GetComp<T>() != null)
                    result.Add(b);
            }
            return result.OrderBy(b => b.LabelCap.ToString()).ThenBy(b => b.thingIDNumber).ToList();
        }

        private void DrawWatchtowersTab(Rect inner, List<Building> towers)
        {
            if (towers.Count == 0)
            {
                DrawEmptyHint(inner, "TMM.Garrison.EmptyWatchtowers".Translate());
                return;
            }
            WatchtowerRoster roster = map.GetComponent<WatchtowerRoster>();
            float rowH = 62f;
            Rect view = new Rect(0f, 0f, inner.width - 16f, towers.Count * rowH);
            Widgets.BeginScrollView(inner, ref scrollPos, view);
            for (int i = 0; i < towers.Count; i++)
            {
                Building tower = towers[i];
                CompWatchtower comp = tower.GetComp<CompWatchtower>();
                int assigned = roster != null ? roster.AssignedCount(tower) : 0;
                int active = roster != null ? roster.ActiveShiftCount(tower) : 0;
                int max = comp != null && comp.Props != null ? comp.Props.maxOccupants : 1;
                int stories = comp != null && comp.Props != null ? comp.Props.stories : 2;
                bool gap = assigned > 0 && active == 0;

                Rect row = BeginRow(view.width, i, rowH);
                string summary = "TMM.Garrison.TowerSummary".Translate(tower.LabelCap, stories, assigned, active, max);
                DrawSummaryColumn(row, summary, gap ? "TMM.Garrison.ShiftGapHint".Translate().ToString() : null, row.width - 372f);

                Rect jumpRect = new Rect(row.xMax - 364f, row.y + 11f, 110f, 34f);
                Rect shiftRect = new Rect(row.xMax - 246f, row.y + 11f, 126f, 34f);
                Rect guardsRect = new Rect(row.xMax - 112f, row.y + 11f, 110f, 34f);

                if (Widgets.ButtonText(jumpRect, "TMM.Garrison.JumpBtn".Translate()))
                    CameraJumper.TryJumpAndSelect(tower);
                if (roster != null && Widgets.ButtonText(shiftRect, "TMM.Garrison.ShiftAllBtn".Translate()))
                {
                    Building targetTower = tower;
                    Find.WindowStack.Add(new FloatMenu(ShiftPresetOptions((start, end) =>
                    {
                        int count = roster.SetShiftForTower(targetTower, start, end);
                        Messages.Message(FormatShiftAppliedMessage(start, end, count), MessageTypeDefOf.NeutralEvent, false);
                    })));
                }
                if (Widgets.ButtonText(guardsRect, "TMM.Garrison.GuardsBtn".Translate()))
                    Find.WindowStack.Add(new Dialog_WatchtowerGuards(tower));
            }
            Widgets.EndScrollView();
        }

        private void DrawPatrolsTab(Rect inner, ColonyPatrolRoute patrol)
        {
            IList<PatrolRouteData> routes = patrol != null ? patrol.Routes : null;
            if (routes == null || routes.Count == 0)
            {
                DrawEmptyHint(inner, "TMM.Garrison.EmptyPatrols".Translate());
                return;
            }
            float rowH = 62f;
            Rect view = new Rect(0f, 0f, inner.width - 16f, routes.Count * rowH);
            Widgets.BeginScrollView(inner, ref scrollPos, view);
            for (int i = 0; i < routes.Count; i++)
            {
                PatrolRouteData route = routes[i];
                int assigned = patrol.AssignedCountForRoute(route.id);
                int active = patrol.ActiveShiftCountForRoute(route.id);
                string warn = route.waypoints.Count < 2
                    ? "TMM.Garrison.TooFewPointsHint".Translate().ToString()
                    : (assigned > 0 && active == 0 ? "TMM.Garrison.ShiftGapHint".Translate().ToString() : null);

                Rect row = BeginRow(view.width, i, rowH);
                string summary = "TMM.Garrison.PatrolSummary".Translate(route.name, route.waypoints.Count, assigned, active);
                DrawSummaryColumn(row, summary, warn, row.width - 372f);

                Rect jumpRect = new Rect(row.xMax - 364f, row.y + 11f, 110f, 34f);
                Rect shiftRect = new Rect(row.xMax - 246f, row.y + 11f, 126f, 34f);
                Rect routesRect = new Rect(row.xMax - 112f, row.y + 11f, 110f, 34f);

                if (route.waypoints.Count > 0 && Widgets.ButtonText(jumpRect, "TMM.Garrison.JumpBtn".Translate()))
                    CameraJumper.TryJump(route.waypoints[0], map);
                if (Widgets.ButtonText(shiftRect, "TMM.Garrison.ShiftAllBtn".Translate()))
                {
                    int routeId = route.id;
                    Find.WindowStack.Add(new FloatMenu(ShiftPresetOptions((start, end) =>
                    {
                        int count = patrol.SetShiftForRoute(routeId, start, end);
                        Messages.Message(FormatShiftAppliedMessage(start, end, count), MessageTypeDefOf.NeutralEvent, false);
                    })));
                }
                if (Widgets.ButtonText(routesRect, "TMM.Garrison.RoutesBtn".Translate()))
                    Find.WindowStack.Add(new Dialog_ColonyPatrolManager(map));
            }
            Widgets.EndScrollView();
        }

        private void DrawSpotlightsTab(Rect inner, List<Building> spotlights)
        {
            int active = 0;
            for (int i = 0; i < spotlights.Count; i++)
            {
                CompWallSpotlight c = spotlights[i].GetComp<CompWallSpotlight>();
                if (c != null && c.IsProjectingNow) active++;
            }

            Rect topBar = new Rect(inner.x, inner.y, inner.width, 34f);
            Widgets.Label(new Rect(topBar.x, topBar.y + 5f, 360f, 26f),
                "TMM.Garrison.SpotlightsBar".Translate(spotlights.Count, active, spotlights.Count - active));

            float btnW = 165f;
            float btnX = topBar.xMax - btnW * 3f - 16f;
            foreach (WallSpotlightMode mode in new[] { WallSpotlightMode.AlwaysOn, WallSpotlightMode.AutoNight, WallSpotlightMode.AlertOnly })
            {
                string modeName = ("TMM.Spotlight." + mode).Translate().ToString();
                if (Widgets.ButtonText(new Rect(btnX, topBar.y, btnW, 30f), "TMM.Garrison.SetAllPrefix".Translate(modeName)))
                {
                    int count = CompWallSpotlight.SetModeForAllOnMap(map, mode);
                    Messages.Message("TMM.Garrison.SpotlightAllApplied".Translate(count, modeName), MessageTypeDefOf.NeutralEvent, false);
                }
                btnX += btnW + 8f;
            }

            Rect listRect = new Rect(inner.x, topBar.yMax + 8f, inner.width, inner.height - 42f);
            if (spotlights.Count == 0)
            {
                DrawEmptyHint(listRect, "TMM.Garrison.EmptySpotlights".Translate());
                return;
            }

            float rowH = 50f;
            Rect view = new Rect(0f, 0f, listRect.width - 16f, spotlights.Count * rowH);
            Widgets.BeginScrollView(listRect, ref scrollPos, view);
            for (int i = 0; i < spotlights.Count; i++)
            {
                Building b = spotlights[i];
                CompWallSpotlight comp = b.GetComp<CompWallSpotlight>();
                Rect row = BeginRow(view.width, i, rowH);
                string text = comp != null ? comp.CompInspectStringExtra() : string.Empty;
                Widgets.Label(new Rect(row.x + 6f, row.y + 11f, row.width - 252f, 26f), b.LabelCap + " — " + text);

                if (Widgets.ButtonText(new Rect(row.xMax - 240f, row.y + 6f, 110f, 34f), "TMM.Garrison.JumpBtn".Translate()))
                    CameraJumper.TryJumpAndSelect(b);
                if (comp != null && Widgets.ButtonText(new Rect(row.xMax - 122f, row.y + 6f, 120f, 34f), "TMM.Garrison.CycleBtn".Translate()))
                    comp.SetMode((WallSpotlightMode)(((int)comp.Mode + 1) % 3));
            }
            Widgets.EndScrollView();
        }

        private static Rect BeginRow(float width, int index, float rowH)
        {
            Rect row = new Rect(0f, index * rowH, width, rowH - 4f);
            if (index % 2 == 0) Widgets.DrawLightHighlight(row);
            return row;
        }

        private static void DrawSummaryColumn(Rect row, string mainText, string warnText, float textWidth)
        {
            Widgets.Label(new Rect(row.x + 6f, row.y + 4f, textWidth, 26f), mainText);
            if (!string.IsNullOrEmpty(warnText))
                Widgets.Label(new Rect(row.x + 6f, row.y + 30f, textWidth, 24f), warnText.Colorize(Color.yellow));
        }

        private static void DrawEmptyHint(Rect rect, string message)
        {
            GUI.color = ColoredText.SubtleGrayColor;
            Widgets.Label(rect, message);
            GUI.color = Color.white;
        }
    }
}
