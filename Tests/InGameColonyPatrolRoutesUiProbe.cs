// Only installed in an isolated disposable game profile.
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Text;
using HarmonyLib;
using RimWorld;
using TurboMegaMod;
using UnityEngine;
using Verse;

[StaticConstructorOnStartup]
public static class ColonyPatrolRoutesUiProbeLaunch
{
    static ColonyPatrolRoutesUiProbeLaunch()
    {
        var args = Environment.GetCommandLineArgs();
        if (args.Contains("-tmm-patrol-ui-reload"))
        {
            LongEventHandler.ExecuteWhenFinished(() => GameDataSaveLoader.LoadGame("TMM-PatrolUiTest"));
        }
    }
}

public sealed class ColonyPatrolRoutesUiProbe : MapComponent
{
    private static readonly IntVec3 A1 = new IntVec3(41, 0, 42);
    private static readonly IntVec3 A2 = new IntVec3(48, 0, 42);
    private static readonly IntVec3 A3 = new IntVec3(48, 0, 49);

    private static readonly IntVec3 B1 = new IntVec3(56, 0, 42);
    private static readonly IntVec3 B2 = new IntVec3(62, 0, 42);
    private static readonly IntVec3 B3 = new IntVec3(62, 0, 49);

    private Pawn pawn1;
    private Pawn pawn2;
    private Pawn pawnOff;
    private Pawn assigned1;
    private Pawn assigned2;
    private int route1Id;
    private int route2Id;

    private int step;
    private int frameWait;
    private bool done;
    private bool screenshotPending;
    private string screenshotName;

    private readonly List<string> checks = new List<string>();
    private readonly List<string> errors = new List<string>();

    // Test-only IMGUI click/input injection state.
    private static Harmony uiHarmony;
    private static bool inPatrolDialog;
    private static string clickTargetLabel;
    private static int clickTargetOccurrence;
    private static int clickSeenCount;
    private static bool clickTriggered;
    private static int textTargetOccurrence;
    private static string textTargetValue;
    private static int textSeenCount;
    private static bool textTriggered;
    private static readonly List<string> drawnLabels = new List<string>();
    private static readonly List<Rect> drawnRects = new List<Rect>();

    public ColonyPatrolRoutesUiProbe(Map map) : base(map) { }

    public override void ExposeData()
    {
        base.ExposeData();
        Scribe_References.Look(ref pawn1, "prui_pawn1");
        Scribe_References.Look(ref pawn2, "prui_pawn2");
        Scribe_References.Look(ref pawnOff, "prui_pawnOff");
        Scribe_References.Look(ref assigned1, "prui_assigned1");
        Scribe_References.Look(ref assigned2, "prui_assigned2");
        Scribe_Values.Look(ref route1Id, "prui_route1Id");
        Scribe_Values.Look(ref route2Id, "prui_route2Id");
    }

    private static bool HasArg(string f) { return Environment.GetCommandLineArgs().Contains(f); }

    private void Assert(bool cond, string name, string detail)
    {
        checks.Add(name + "=" + cond + " (" + detail + ")");
        if (!cond) errors.Add(name + ": " + detail);
    }

    private static Pawn SpawnPatroller(Map map, IntVec3 near, bool patrolEnabled, string firstName)
    {
        for (int i = 0; i < 32; i++)
        {
            var c = PawnGenerator.GeneratePawn(new PawnGenerationRequest(PawnKindDefOf.Colonist,
                Faction.OfPlayer, forceGenerateNewPawn: true, canGeneratePawnRelations: false,
                fixedBiologicalAge: 30, allowDowned: false, allowAddictions: false));
            if (!c.WorkTagIsDisabled(WorkTags.Violent) &&
                !c.WorkTypeIsDisabled(PatrolDefOf.TMM_Patrol) &&
                c.health.capacities.CapableOf(PawnCapacityDefOf.Moving))
            {
                c.Name = new NameTriple(firstName, firstName, "Тестов");
                GenSpawn.Spawn(c, near, map);
                if (c.workSettings != null)
                {
                    c.workSettings.EnableAndInitialize();
                    c.workSettings.SetPriority(PatrolDefOf.TMM_Patrol, patrolEnabled ? 1 : 0);
                }
                return c;
            }
            c.Destroy();
        }
        return null;
    }

    private void ClearRect(CellRect rect)
    {
        foreach (var cell in rect)
        {
            if (!cell.InBounds(map)) continue;
            foreach (var thing in cell.GetThingList(map).ToArray())
            {
                if (thing is Pawn) continue;
                if (thing.def.destroyable) thing.Destroy();
                else thing.DeSpawn();
            }
            map.terrainGrid.SetTerrain(cell, TerrainDefOf.Soil);
            map.roofGrid.SetRoof(cell, null);
        }
        map.regionAndRoomUpdater.RebuildAllRegionsAndRooms();
    }

    private static void EnsureUiHooks()
    {
        if (uiHarmony != null) return;
        uiHarmony = new Harmony("turbomegamod.patrolui.probe");
        MethodInfo doWin = AccessTools.Method(typeof(Dialog_ColonyPatrolManager), "DoWindowContents");
        uiHarmony.Patch(doWin,
            prefix: new HarmonyMethod(AccessTools.Method(typeof(ColonyPatrolRoutesUiProbe), "DialogPrefix")),
            postfix: new HarmonyMethod(AccessTools.Method(typeof(ColonyPatrolRoutesUiProbe), "DialogPostfix")));

        MethodInfo btn = AccessTools.Method(typeof(Widgets), "ButtonText",
            new[] { typeof(Rect), typeof(string), typeof(bool), typeof(bool), typeof(bool), typeof(TextAnchor?) });
        MethodInfo btnPrefix = AccessTools.Method(typeof(ColonyPatrolRoutesUiProbe), "ButtonTextPrefix");
        uiHarmony.Patch(btn, prefix: new HarmonyMethod(btnPrefix));

        MethodInfo tf = AccessTools.Method(typeof(Widgets), "TextField", new[] { typeof(Rect), typeof(string) });
        MethodInfo tfPrefix = AccessTools.Method(typeof(ColonyPatrolRoutesUiProbe), "TextFieldPrefix");
        uiHarmony.Patch(tf, prefix: new HarmonyMethod(tfPrefix));
    }

    public static void DialogPrefix() { inPatrolDialog = true; }
    public static void DialogPostfix() { inPatrolDialog = false; }

    public static bool ButtonTextPrefix(Rect rect, string label, ref bool __result)
    {
        if (!inPatrolDialog) return true;
        if (Event.current != null && Event.current.type == EventType.Repaint)
        {
            drawnLabels.Add(label ?? string.Empty);
            drawnRects.Add(rect);
        }
        if (clickTargetLabel != null && !clickTriggered && label == clickTargetLabel &&
            Event.current != null && Event.current.type == EventType.Repaint)
        {
            if (clickSeenCount == clickTargetOccurrence)
            {
                clickTriggered = true;
                __result = true;
                return false;
            }
            clickSeenCount++;
        }
        return true;
    }

    public static bool TextFieldPrefix(string text, ref string __result)
    {
        if (!inPatrolDialog) return true;
        if (textTargetValue != null && !textTriggered && Event.current != null && Event.current.type == EventType.Repaint)
        {
            if (textSeenCount == textTargetOccurrence)
            {
                textTriggered = true;
                __result = textTargetValue;
                return false;
            }
            textSeenCount++;
        }
        return true;
    }

    private static void CaptureScreen(string name)
    {
        AccessTools.Method(AccessTools.TypeByName("UnityEngine.ScreenCapture"), "CaptureScreenshot", new[] { typeof(string) })
            .Invoke(null, new object[] { Path.Combine(GenFilePaths.SaveDataFolderPath, name) });
    }

    private static Designator_ColonyPatrolManager GetManagerDesignator()
    {
        var sec = DefDatabase<DesignationCategoryDef>.GetNamed("Security");
        return sec.AllResolvedDesignators.OfType<Designator_ColonyPatrolManager>().FirstOrDefault();
    }

    private static Designator_ColonyPatrol GetMarkerDesignator()
    {
        var sec = DefDatabase<DesignationCategoryDef>.GetNamed("Security");
        return sec.AllResolvedDesignators.OfType<Designator_ColonyPatrol>().FirstOrDefault();
    }

    private static Dialog_ColonyPatrolManager GetOpenManager()
    {
        return Find.WindowStack.Windows.OfType<Dialog_ColonyPatrolManager>().FirstOrDefault();
    }

    private static void QueueClick(string label, int occurrence = 0)
    {
        clickTargetLabel = label;
        clickTargetOccurrence = occurrence;
        clickSeenCount = 0;
        clickTriggered = false;
    }

    private static void ClearClick()
    {
        clickTargetLabel = null;
        clickTriggered = false;
    }

    private static void QueueText(int occurrence, string value)
    {
        textTargetOccurrence = occurrence;
        textTargetValue = value;
        textSeenCount = 0;
        textTriggered = false;
    }

    private static void ClearText()
    {
        textTargetValue = null;
        textTriggered = false;
    }

    public override void MapComponentOnGUI()
    {
        if (done || Find.CurrentMap != map) return;
        bool isFresh = HasArg("-tmm-patrol-ui-fresh");
        bool isReload = HasArg("-tmm-patrol-ui-reload");
        if (!isFresh && !isReload) return;

        EnsureUiHooks();

        if (Event.current != null && Event.current.type == EventType.Repaint)
        {
            drawnLabels.Clear();
            drawnRects.Clear();
        }

        if (screenshotPending && Event.current != null && Event.current.type == EventType.Repaint)
        {
            CaptureScreen(screenshotName);
            screenshotPending = false;
            frameWait = 6;
            return;
        }

        if (frameWait > 0)
        {
            if (Event.current != null && Event.current.type == EventType.Repaint)
                frameWait--;
            return;
        }

        try
        {
            if (isFresh) StepFresh();
            else StepReload();
        }
        catch (Exception ex)
        {
            errors.Add("Exception at step " + step + ": " + ex);
            WriteReport(isReload ? "PatrolRoutesUiReloadProbe.json" : "PatrolRoutesUiFreshProbe.json");
            done = true;
        }
    }

    private void StepFresh()
    {
        var comp = map.GetComponent<ColonyPatrolRoute>();
        if (step == 0)
        {
            // Wait until map is loaded and prepare pawns and cleared patrol area.
            map.fogGrid.ClearAllFog();
            ClearRect(new CellRect(38, 38, 30, 16));
            Find.PlaySettings.useWorkPriorities = true;

            pawn1 = SpawnPatroller(map, A1 + new IntVec3(-2, 0, 0), true, "Иван");
            pawn2 = SpawnPatroller(map, B1 + new IntVec3(-2, 0, 0), true, "Мария");
            pawnOff = SpawnPatroller(map, A1 + new IntVec3(-3, 0, 0), false, "Александр");
            Assert(pawn1 != null && pawn2 != null && pawnOff != null, "SpawnedUiTestPawns",
                "p1=" + (pawn1 != null) + ",p2=" + (pawn2 != null) + ",pOff=" + (pawnOff != null));

            // Open Architect -> Security tab, verify Russian designators and click Manage patrols.
            MainButtonDefOf.Architect.Worker.Activate();
            var arch = MainButtonDefOf.Architect.TabWindow as MainTabWindow_Architect;
            var sec = DefDatabase<DesignationCategoryDef>.GetNamed("Security");
            if (arch != null)
            {
                var panels = Traverse.Create(arch).Field("desPanels").GetValue<List<ArchitectCategoryTab>>();
                if (panels != null)
                {
                    var panel = panels.FirstOrDefault(p => p.def == sec);
                    if (panel != null) arch.selectedDesPanel = panel;
                }
            }
            var mgr = GetManagerDesignator();
            var marker = GetMarkerDesignator();
            Assert(mgr != null && marker != null && mgr.Label == "Управление патрулями" && marker.Label == "Маршрут патруля",
                "ArchitectSecurityDesignatorsRu", "mgr=" + (mgr != null ? mgr.Label : "null") + ",marker=" + (marker != null ? marker.Label : "null"));

            // Check GUI state preservation on direct DoWindowContents call.
            var probeWin = new Dialog_ColonyPatrolManager(map);
            var font = Text.Font; var anchor = Text.Anchor; var color = GUI.color; var wrap = Text.WordWrap;
            probeWin.DoWindowContents(new Rect(0, 0, 784f, 504f));
            Assert(Text.Font == font && Text.Anchor == anchor && GUI.color == color && Text.WordWrap == wrap,
                "DialogPreservesGuiState", "ok");

            // Invoke designator as in real Architect click.
            mgr.ProcessInput(null);
            Assert(GetOpenManager() != null, "ManagerDialogOpened", "open=" + (GetOpenManager() != null));
            screenshotName = "PatrolUi_1_Empty.png";
            screenshotPending = true;
            step = 1;
            return;
        }

        if (step == 1 && Event.current != null && Event.current.type == EventType.Repaint)
        {
            if (clickTargetLabel == null)
            {
                QueueClick("+ Новый маршрут", 0);
                return;
            }
        }
        if (step == 1 && clickTriggered)
        {
            ClearClick();
            Assert(comp.Routes.Count == 1, "UiCreateFirstRoute", "count=" + comp.Routes.Count);
            if (comp.Routes.Count >= 1) route1Id = comp.Routes[0].id;
            step = 2;
            frameWait = 3;
            return;
        }

        if (step == 2 && Event.current != null && Event.current.type == EventType.Repaint)
        {
            if (clickTargetLabel == null)
            {
                QueueClick("+ Новый маршрут", 0);
                return;
            }
        }
        if (step == 2 && clickTriggered)
        {
            ClearClick();
            Assert(comp.Routes.Count == 2, "UiCreateSecondRoute", "count=" + comp.Routes.Count);
            if (comp.Routes.Count >= 2) route2Id = comp.Routes[1].id;
            step = 3;
            frameWait = 3;
            return;
        }

        if (step == 3 && Event.current != null && Event.current.type == EventType.Repaint)
        {
            if (textTargetValue == null)
            {
                QueueText(0, "Северные ворота");
                return;
            }
        }
        if (step == 3 && textTriggered)
        {
            ClearText();
            var r1 = comp.GetRouteById(route1Id);
            Assert(r1 != null && r1.name == "Северные ворота", "UiRenameFirstRoute", "name=" + (r1 != null ? r1.name : "null"));
            screenshotName = "PatrolUi_1b_TwoRoutesZeroPoints.png";
            screenshotPending = true;
            step = 4;
            return;
        }

        if (step == 4 && Event.current != null && Event.current.type == EventType.Repaint)
        {
            if (clickTargetLabel == null)
            {
                // Click "Разметить" on Route 1 (occurrence 0).
                QueueClick("Разметить", 0);
                return;
            }
        }
        if (step == 4 && clickTriggered)
        {
            ClearClick();
            Assert(GetOpenManager() == null, "MarkPointsClosesDialog", "open=" + (GetOpenManager() != null));
            Assert(Find.DesignatorManager.SelectedDesignator is Designator_ColonyPatrol, "MarkPointsSelectsMarkerDesignator",
                "selected=" + (Find.DesignatorManager.SelectedDesignator != null ? Find.DesignatorManager.SelectedDesignator.GetType().Name : "null"));
            Assert(comp.SelectedRouteId == route1Id, "MarkPointsSelectsRoute1", "selectedId=" + comp.SelectedRouteId);

            // Designate 3 waypoints on Route 1 using the selected designator.
            var des = Find.DesignatorManager.SelectedDesignator;
            foreach (var c in new[] { A1, A2, A3 })
            {
                if (des.CanDesignateCell(c).Accepted)
                    des.DesignateSingleCell(c);
            }
            Assert(comp.GetRouteById(route1Id).waypoints.Count == 3, "DesignatorMarkedRoute1Points",
                "points=" + comp.GetRouteById(route1Id).waypoints.Count);

            // Reopen manager dialog to select Route 2 and mark its points.
            GetManagerDesignator().ProcessInput(null);
            step = 5;
            frameWait = 3;
            return;
        }

        if (step == 5 && Event.current != null && Event.current.type == EventType.Repaint)
        {
            if (clickTargetLabel == null)
            {
                // Route 1 is currently selected ("Выбран"), Route 2 has "Выбрать" (occurrence 0).
                QueueClick("Выбрать", 0);
                return;
            }
        }
        if (step == 5 && clickTriggered)
        {
            ClearClick();
            Assert(comp.SelectedRouteId == route2Id, "UiSelectRoute2", "selectedId=" + comp.SelectedRouteId);
            step = 6;
            frameWait = 3;
            return;
        }

        if (step == 6 && Event.current != null && Event.current.type == EventType.Repaint)
        {
            if (clickTargetLabel == null)
            {
                // Click "Разметить" on Route 2 (occurrence 1).
                QueueClick("Разметить", 1);
                return;
            }
        }
        if (step == 6 && clickTriggered)
        {
            ClearClick();
            Assert(comp.SelectedRouteId == route2Id, "MarkPointsSelectsRoute2", "selectedId=" + comp.SelectedRouteId);
            var des = Find.DesignatorManager.SelectedDesignator;
            foreach (var c in new[] { B1, B2, B3 })
            {
                if (des != null && des.CanDesignateCell(c).Accepted)
                    des.DesignateSingleCell(c);
            }
            Assert(comp.GetRouteById(route2Id).waypoints.Count == 3, "DesignatorMarkedRoute2Points",
                "points=" + comp.GetRouteById(route2Id).waypoints.Count);
            GetManagerDesignator().ProcessInput(null);
            step = 7;
            frameWait = 3;
            return;
        }

        if (step == 7 && Event.current != null && Event.current.type == EventType.Repaint)
        {
            if (clickTargetLabel == null)
            {
                // Assign first eligible pawn (find index among FreeColonists order).
                QueueClick("Не назначен", 0);
                return;
            }
        }
        if (step == 7 && clickTriggered)
        {
            ClearClick();
            var fm = Find.WindowStack.Windows.OfType<FloatMenu>().FirstOrDefault();
            Assert(fm != null, "PawnDropdownOpensFloatMenu", "open=" + (fm != null));
            if (fm != null)
            {
                var options = Traverse.Create(fm).Field("options").GetValue<List<FloatMenuOption>>();
                var opt = options != null ? options.FirstOrDefault(o => o.Label == "Северные ворота") : null;
                Assert(opt != null, "FloatMenuHasRenamedRoute1", "opts=" + (options != null ? string.Join(",", options.Select(o => o.Label).ToArray()) : "null"));
                if (opt != null) opt.action();
                fm.Close(false);
            }
            step = 8;
            frameWait = 3;
            return;
        }

        if (step == 8 && Event.current != null && Event.current.type == EventType.Repaint)
        {
            if (clickTargetLabel == null)
            {
                // Next unassigned pawn button ("Не назначен", occurrence 0 since first pawn is now "Северные ворота").
                QueueClick("Не назначен", 0);
                return;
            }
        }
        if (step == 8 && clickTriggered)
        {
            ClearClick();
            var fm = Find.WindowStack.Windows.OfType<FloatMenu>().FirstOrDefault();
            if (fm != null)
            {
                var options = Traverse.Create(fm).Field("options").GetValue<List<FloatMenuOption>>();
                var opt = options != null ? options.FirstOrDefault(o => o.Label == "Маршрут 2") : null;
                Assert(opt != null, "FloatMenuHasRoute2", "opts=" + (options != null ? string.Join(",", options.Select(o => o.Label).ToArray()) : "null"));
                if (opt != null) opt.action();
                fm.Close(false);
            }
            screenshotName = "PatrolUi_2_TwoRoutesAssigned.png";
            screenshotPending = true;
            step = 9;
            return;
        }

        if (step == 9 && Event.current != null && Event.current.type == EventType.Repaint)
        {
            if (clickTargetLabel == null)
            {
                // Delete Route 2 (occurrence 1).
                QueueClick("Удалить", 1);
                return;
            }
        }
        if (step == 9 && clickTriggered)
        {
            ClearClick();
            var msg = Find.WindowStack.Windows.OfType<Dialog_MessageBox>().FirstOrDefault();
            Assert(msg != null, "DeleteOpensConfirmDialog", "open=" + (msg != null));
            screenshotName = "PatrolUi_3_DeleteConfirm.png";
            screenshotPending = true;
            step = 10;
            return;
        }

        if (step == 10 && Event.current != null && Event.current.type == EventType.Repaint)
        {
            var msg = Find.WindowStack.Windows.OfType<Dialog_MessageBox>().FirstOrDefault();
            if (msg != null && msg.buttonAAction != null)
            {
                msg.buttonAAction();
                msg.Close(false);
            }
            var eligible = map.mapPawns.FreeColonists.Where(p => p != null && !p.Dead && !p.Destroyed &&
                p.IsColonist && p.Faction == Faction.OfPlayer && !p.IsPrisoner &&
                !p.WorkTagIsDisabled(WorkTags.Violent) && !p.WorkTypeIsDisabled(PatrolDefOf.TMM_Patrol)).ToList();
            assigned1 = eligible.Count > 0 ? eligible[0] : null;
            assigned2 = eligible.Count > 1 ? eligible[1] : null;
            Assert(comp.Routes.Count == 1 && comp.GetRouteById(route2Id) == null, "DeleteConfirmRemovesRoute2",
                "routes=" + comp.Routes.Count);
            Assert(assigned1 != null && comp.GetAssignedRouteId(assigned1) == route1Id &&
                (assigned2 == null || comp.GetAssignedRouteId(assigned2) == 0),
                "Route1AssignmentKeptAfterDelete",
                "a1=" + (assigned1 != null ? comp.GetAssignedRouteId(assigned1) : -1) +
                ",a2=" + (assigned2 != null ? comp.GetAssignedRouteId(assigned2) : -1));
            var open = GetOpenManager();
            if (open != null) open.Close(false);
            GameDataSaveLoader.SaveGame("TMM-PatrolUiTest");
            Assert(File.Exists(GenFilePaths.FilePathForSavedGame("TMM-PatrolUiTest")), "SavedUiTestGame", "saved=True");
            WriteReport("PatrolRoutesUiFreshProbe.json");
            done = true;
        }
    }

    private void StepReload()
    {
        var comp = map.GetComponent<ColonyPatrolRoute>();
        if (step == 0)
        {
            Assert(comp.Routes.Count == 1 && comp.GetRouteById(route1Id) != null && comp.GetRouteById(route1Id).name == "Северные ворота",
                "ReloadRestoresRenamedRoute", "routes=" + comp.Routes.Count);
            Assert(comp.GetRouteById(route1Id) != null && comp.GetRouteById(route1Id).waypoints.Count == 3,
                "ReloadRestoresWaypoints", "points=" + (comp.GetRouteById(route1Id) != null ? comp.GetRouteById(route1Id).waypoints.Count : -1));
            Assert(assigned1 != null && comp.GetAssignedRouteId(assigned1) == route1Id,
                "ReloadRestoresPawnAssignment", "a1=" + (assigned1 != null ? comp.GetAssignedRouteId(assigned1) : -1));
            GetManagerDesignator().ProcessInput(null);
            Assert(GetOpenManager() != null, "ReloadReopensManagerDialog", "open=" + (GetOpenManager() != null));
            screenshotName = "PatrolUi_4_Reloaded.png";
            screenshotPending = true;
            step = 1;
            return;
        }
        if (step == 1 && Event.current != null && Event.current.type == EventType.Repaint)
        {
            var open = GetOpenManager();
            if (open != null) open.Close(false);
            WriteReport("PatrolRoutesUiReloadProbe.json");
            done = true;
        }
    }

    private void WriteReport(string fileName)
    {
        bool passed = errors.Count == 0;
        var sb = new StringBuilder();
        sb.Append("{");
        sb.Append("\"passed\":").Append(passed ? "true" : "false").Append(",");
        sb.Append("\"checks\":[").Append(string.Join(",", checks.Select(c => "\"" + c.Replace("\"", "\\\"") + "\"").ToArray())).Append("],");
        sb.Append("\"errors\":[").Append(string.Join(",", errors.Select(e => "\"" + e.Replace("\"", "\\\"") + "\"").ToArray())).Append("]");
        sb.Append("}");
        File.WriteAllText(Path.Combine(GenFilePaths.SaveDataFolderPath, fileName), sb.ToString(), Encoding.UTF8);
    }
}
