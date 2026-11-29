using System.Collections.Generic;
using RimWorld;
using UnityEngine;
using Verse;

namespace TurboMegaMod
{
    public sealed class Designator_ColonyPatrolManager : Designator
    {
        public Designator_ColonyPatrolManager()
        {
            defaultLabel = "TMM.Patrol.ManageRoutes".Translate();
            defaultDesc = "TMM.Patrol.ManageRoutesDesc".Translate();
            icon = TexCommand.SquadAttack;
            soundSucceeded = SoundDefOf.Click;
        }

        public override AcceptanceReport CanDesignateCell(IntVec3 loc)
        {
            return false;
        }

        public override void ProcessInput(Event ev)
        {
            if (Find.CurrentMap == null) return;
            Find.WindowStack.Add(new Dialog_ColonyPatrolManager(Find.CurrentMap));
        }
    }

    public sealed class Dialog_ColonyPatrolManager : Window
    {
        private readonly Map map;
        private Vector2 routesScroll;
        private Vector2 pawnsScroll;
        private readonly Dictionary<int, string> nameBuffers = new Dictionary<int, string>();

        public Dialog_ColonyPatrolManager(Map map)
        {
            this.map = map;
            doCloseX = true;
            doCloseButton = true;
            forcePause = false;
            absorbInputAroundWindow = true;
            closeOnClickedOutside = false;
        }

        public override Vector2 InitialSize
        {
            get { return new Vector2(920f, 560f); }
        }

        public override void DoWindowContents(Rect inRect)
        {
            if (map == null)
            {
                Close();
                return;
            }

            ColonyPatrolRoute comp = map.GetComponent<ColonyPatrolRoute>();
            if (comp == null)
            {
                Close();
                return;
            }

            Text.Font = GameFont.Medium;
            Widgets.Label(new Rect(inRect.x, inRect.y, inRect.width, 34f), "TMM.Patrol.WindowTitle".Translate());
            Text.Font = GameFont.Small;

            float contentTop = inRect.y + 42f;
            float contentHeight = inRect.height - 92f;
            float leftWidth = 450f;
            float gap = 16f;
            Rect leftRect = new Rect(inRect.x, contentTop, leftWidth, contentHeight);
            Rect rightRect = new Rect(leftRect.xMax + gap, contentTop, inRect.width - leftWidth - gap, contentHeight);

            DrawRoutesPanel(leftRect, comp);
            DrawPawnsPanel(rightRect, comp);
        }

        private void DrawRoutesPanel(Rect rect, ColonyPatrolRoute comp)
        {
            Widgets.DrawMenuSection(rect);
            Rect inner = rect.ContractedBy(8f);

            Rect headerRect = new Rect(inner.x, inner.y, inner.width - 145f, 28f);
            Text.Font = GameFont.Small;
            Widgets.Label(headerRect, "TMM.Patrol.RoutesHeader".Translate());

            Rect createBtn = new Rect(inner.xMax - 140f, inner.y, 140f, 28f);
            if (Widgets.ButtonText(createBtn, "TMM.Patrol.CreateRoute".Translate()))
            {
                PatrolRouteData created = comp.CreateRoute();
                nameBuffers[created.id] = created.name;
            }

            Rect listOuter = new Rect(inner.x, inner.y + 36f, inner.width, inner.height - 36f);
            IList<PatrolRouteData> routes = comp.Routes;
            if (routes.Count == 0)
            {
                GUI.color = ColoredText.SubtleGrayColor;
                Widgets.Label(listOuter, "TMM.Patrol.EmptyRoutes".Translate());
                GUI.color = Color.white;
                return;
            }

            float rowHeight = 68f;
            Rect viewRect = new Rect(0f, 0f, listOuter.width - 16f, routes.Count * rowHeight);
            Widgets.BeginScrollView(listOuter, ref routesScroll, viewRect);

            float y = 0f;
            for (int i = 0; i < routes.Count; i++)
            {
                PatrolRouteData route = routes[i];
                bool selected = comp.SelectedRouteId == route.id;
                Rect row = new Rect(0f, y, viewRect.width, rowHeight - 4f);
                if (selected)
                    Widgets.DrawHighlightSelected(row);
                else if (i % 2 == 1)
                    Widgets.DrawAltRect(row);

                Rect rowInner = row.ContractedBy(4f);
                string buf;
                if (!nameBuffers.TryGetValue(route.id, out buf))
                {
                    buf = route.name;
                    nameBuffers[route.id] = buf;
                }

                Rect nameRect = new Rect(rowInner.x, rowInner.y, rowInner.width - 185f, 26f);
                string edited = Widgets.TextField(nameRect, buf);
                if (edited != buf)
                {
                    nameBuffers[route.id] = edited;
                    comp.RenameRoute(route.id, edited);
                }

                Rect selectBtn = new Rect(nameRect.xMax + 6f, rowInner.y, 92f, 26f);
                if (Widgets.ButtonText(selectBtn, selected ? "TMM.Patrol.Editing".Translate() : "TMM.Patrol.SelectRoute".Translate()))
                {
                    comp.SelectRoute(route.id);
                }

                Rect deleteBtn = new Rect(selectBtn.xMax + 4f, rowInner.y, 78f, 26f);
                if (Widgets.ButtonText(deleteBtn, "TMM.Patrol.Delete".Translate()))
                {
                    int routeId = route.id;
                    string routeName = route.name;
                    Find.WindowStack.Add(Dialog_MessageBox.CreateConfirmation(
                        "TMM.Patrol.DeleteConfirm".Translate(routeName),
                        delegate
                        {
                            comp.DeleteRoute(routeId);
                            nameBuffers.Remove(routeId);
                        },
                        destructive: true));
                }

                Rect infoRect = new Rect(rowInner.x, rowInner.y + 30f, rowInner.width - 125f, 24f);
                string countText = "TMM.Patrol.PointCount".Translate(route.waypoints.Count, ColonyPatrolRoute.MaxWaypoints);
                if (route.waypoints.Count < 2)
                {
                    GUI.color = new Color(1f, 0.72f, 0.35f);
                    Widgets.Label(infoRect, countText + " — " + "TMM.Patrol.TooFewPoints".Translate());
                    GUI.color = Color.white;
                }
                else
                {
                    Widgets.Label(infoRect, countText);
                }

                Rect placeBtn = new Rect(rowInner.xMax - 120f, rowInner.y + 30f, 120f, 24f);
                if (Widgets.ButtonText(placeBtn, "TMM.Patrol.MarkPoints".Translate()))
                {
                    comp.SelectRoute(route.id);
                    var sec = DefDatabase<DesignationCategoryDef>.GetNamed("Security", errorOnFail: false);
                    if (sec != null)
                    {
                        foreach (Designator d in sec.AllResolvedDesignators)
                        {
                            if (d is Designator_ColonyPatrol)
                            {
                                Find.DesignatorManager.Select(d);
                                break;
                            }
                        }
                    }
                    Close();
                }

                y += rowHeight;
            }

            Widgets.EndScrollView();
        }

        private void DrawPawnsPanel(Rect rect, ColonyPatrolRoute comp)
        {
            Widgets.DrawMenuSection(rect);
            Rect inner = rect.ContractedBy(8f);

            Widgets.Label(new Rect(inner.x, inner.y, inner.width, 28f), "TMM.Patrol.PawnsHeader".Translate());
            Rect listOuter = new Rect(inner.x, inner.y + 36f, inner.width, inner.height - 36f);

            List<Pawn> eligible = new List<Pawn>();
            List<Pawn> colonists = map.mapPawns.FreeColonists;
            for (int i = 0; i < colonists.Count; i++)
            {
                if (ColonyPatrolRoute.IsEligiblePatroller(colonists[i]))
                    eligible.Add(colonists[i]);
            }

            if (eligible.Count == 0)
            {
                GUI.color = ColoredText.SubtleGrayColor;
                Widgets.Label(listOuter, "TMM.Patrol.NoEligiblePawns".Translate());
                GUI.color = Color.white;
                return;
            }

            float rowHeight = 36f;
            Rect viewRect = new Rect(0f, 0f, listOuter.width - 16f, eligible.Count * rowHeight);
            Widgets.BeginScrollView(listOuter, ref pawnsScroll, viewRect);

            float y = 0f;
            for (int i = 0; i < eligible.Count; i++)
            {
                Pawn pawn = eligible[i];
                Rect row = new Rect(0f, y, viewRect.width, rowHeight - 4f);
                if (i % 2 == 1)
                    Widgets.DrawAltRect(row);

                bool workEnabled = pawn.workSettings != null && pawn.workSettings.GetPriority(PatrolDefOf.TMM_Patrol) > 0;
                string fullLabel = workEnabled
                    ? pawn.LabelShortCap.ToString()
                    : (pawn.LabelShortCap + " (" + "TMM.Patrol.WorkOffHint".Translate() + ")").ToString();
                Rect labelRect = new Rect(row.x + 4f, row.y + 4f, row.width - 166f, 24f);
                string shownLabel = fullLabel.Truncate(labelRect.width);
                Widgets.Label(labelRect, shownLabel);
                if (shownLabel != fullLabel)
                    TooltipHandler.TipRegion(labelRect, fullLabel);

                PatrolRouteData assigned = comp.GetAssignedRoute(pawn);
                string fullBtnLabel = assigned != null ? assigned.name : "TMM.Patrol.Unassigned".Translate().ToString();
                Rect assignBtnRect = new Rect(row.xMax - 158f, row.y + 2f, 154f, 28f);
                string shownBtnLabel = fullBtnLabel.Truncate(assignBtnRect.width - 12f);
                if (shownBtnLabel != fullBtnLabel)
                    TooltipHandler.TipRegion(assignBtnRect, fullBtnLabel);
                if (Widgets.ButtonText(assignBtnRect, shownBtnLabel))
                {
                    Pawn targetPawn = pawn;
                    var options = new List<FloatMenuOption>();
                    options.Add(new FloatMenuOption("TMM.Patrol.Unassigned".Translate(), delegate
                    {
                        comp.UnassignPawn(targetPawn);
                    }));
                    IList<PatrolRouteData> routes = comp.Routes;
                    for (int r = 0; r < routes.Count; r++)
                    {
                        PatrolRouteData route = routes[r];
                        int routeId = route.id;
                        options.Add(new FloatMenuOption(route.name, delegate
                        {
                            comp.AssignPawn(targetPawn, routeId);
                        }));
                    }
                    Find.WindowStack.Add(new FloatMenu(options));
                }

                y += rowHeight;
            }

            Widgets.EndScrollView();
        }
    }
}
