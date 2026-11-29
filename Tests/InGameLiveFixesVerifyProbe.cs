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

public sealed class LiveFixesVerifyProbe : MapComponent
{
    private int step;
    private int frameWait;
    private bool done;
    private bool screenshotPending;
    private int screenshotDelay;
    private string screenshotName;

    private readonly List<string> checks = new List<string>();
    private readonly List<string> errors = new List<string>();

    public LiveFixesVerifyProbe(Map map) : base(map) { }

    private static bool HasArg(string f) { return Environment.GetCommandLineArgs().Contains(f); }

    private void Assert(bool cond, string name, string detail)
    {
        checks.Add(name + "=" + cond + " (" + detail + ")");
        if (!cond) errors.Add(name + ": " + detail);
    }

    private static void CaptureScreen(string name)
    {
        AccessTools.Method(AccessTools.TypeByName("UnityEngine.ScreenCapture"), "CaptureScreenshot", new[] { typeof(string) })
            .Invoke(null, new object[] { Path.Combine(GenFilePaths.SaveDataFolderPath, name) });
    }

    private void SetupBarracksRoom()
    {
        map.fogGrid.ClearAllFog();
        IntVec3 origin = new IntVec3(map.Center.x - 4, 0, map.Center.z - 4);
        CellRect room = new CellRect(origin.x, origin.z, 9, 8);
        foreach (var c in room)
        {
            foreach (var t in c.GetThingList(map).ToArray())
            {
                if (t is Pawn) continue;
                if (t.def.destroyable) t.Destroy();
                else t.DeSpawn();
            }
            map.terrainGrid.SetTerrain(c, TerrainDefOf.WoodPlankFloor);
            map.roofGrid.SetRoof(c, RoofDefOf.RoofConstructed);
        }
        foreach (var c in room.EdgeCells)
        {
            ThingDef wallDef = ThingDefOf.Wall;
            if (c.x == origin.x + 4 && c.z == origin.z)
            {
                var door = ThingMaker.MakeThing(ThingDefOf.Door, ThingDefOf.WoodLog);
                door.SetFaction(Faction.OfPlayer);
                GenSpawn.Spawn(door, c, map);
            }
            else
            {
                var wall = ThingMaker.MakeThing(wallDef, ThingDefOf.WoodLog);
                wall.SetFaction(Faction.OfPlayer);
                GenSpawn.Spawn(wall, c, map);
            }
        }
        map.regionAndRoomUpdater.RebuildAllRegionsAndRooms();

        SpawnFurniture("TMM_BunkBed", new IntVec3(origin.x + 2, 0, origin.z + 5), ThingDefOf.Steel, Rot4.South);
        SpawnFurniture("TMM_OfficerBed", new IntVec3(origin.x + 4, 0, origin.z + 5), ThingDefOf.Steel, Rot4.South);
        SpawnFurniture("TMM_BarracksWeaponRack", new IntVec3(origin.x + 6, 0, origin.z + 6), ThingDefOf.Steel, Rot4.South);
        SpawnFurniture("TMM_BarracksFootlocker", new IntVec3(origin.x + 2, 0, origin.z + 3), ThingDefOf.Steel, Rot4.South);
        SpawnFurniture("TMM_BarracksBench", new IntVec3(origin.x + 6, 0, origin.z + 3), ThingDefOf.WoodLog, Rot4.South);
        SpawnFurniture("TMM_BarracksWeaponRack", new IntVec3(origin.x + 7, 0, origin.z + 4), ThingDefOf.Steel, Rot4.West);
        var torch = ThingMaker.MakeThing(ThingDefOf.TorchLamp);
        torch.SetFaction(Faction.OfPlayer);
        GenSpawn.Spawn(torch, new IntVec3(origin.x + 4, 0, origin.z + 3), map);

        var p = map.mapPawns.FreeColonistsSpawned.FirstOrDefault();
        if (p != null)
        {
            p.Position = new IntVec3(origin.x + 4, 0, origin.z + 2);
            p.Notify_Teleported(true, false);
        }

        Find.CameraDriver.SetRootPosAndSize(new Vector3(origin.x + 4.5f, 15f, origin.z + 4.5f), 10f);
        Traverse.Create(Find.CameraDriver).Field("desiredSize").SetValue(10f);
    }

    private void SpawnFurniture(string defName, IntVec3 pos, ThingDef stuff, Rot4 rot)
    {
        ThingDef def = DefDatabase<ThingDef>.GetNamed(defName);
        Thing t = ThingMaker.MakeThing(def, stuff);
        t.SetFaction(Faction.OfPlayer);
        GenSpawn.Spawn(t, pos, map, rot);
    }

    public override void MapComponentOnGUI()
    {
        if (done || Find.CurrentMap != map || !HasArg("-tmm-live-fixes-verify")) return;

        if (screenshotPending && Event.current != null && Event.current.type == EventType.Repaint)
        {
            if (screenshotDelay > 0)
            {
                screenshotDelay--;
                return;
            }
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
            if (step == 0)
            {
                // 1. Verify Russian translations & furniture drawSizes.
                var bunk = DefDatabase<ThingDef>.GetNamed("TMM_BunkBed");
                Assert(bunk != null && bunk.LabelCap.ToString() == "Двухъярусная койка", "BunkBedRussianLabel",
                    "label=" + (bunk != null ? bunk.LabelCap.ToString() : "null"));
                Assert(bunk != null && !bunk.description.Contains("two-tier bunk bed"), "BunkBedRussianDesc",
                    "desc=" + (bunk != null ? bunk.description : "null"));

                var vRaid = DefDatabase<IncidentDef>.GetNamed("TMM_VehicleRaid");
                var mSite = DefDatabase<SitePartDef>.GetNamed("TMM_MinutemenOutpostSitePart");
                Assert(vRaid != null && vRaid.LabelCap.ToString() == "Механизированный рейд", "VehicleRaidRussian",
                    "label=" + (vRaid != null ? vRaid.LabelCap.ToString() : "null"));
                Assert(mSite != null && mSite.LabelCap.ToString() == "Пост прослушки минитменов", "MinutemenSiteRussian",
                    "label=" + (mSite != null ? mSite.LabelCap.ToString() : "null"));

                // 2. Verify all 4 MilitaryPants Defs, Russian labels, and non-error icons.
                string[] pants = { "TMM_Apparel_CargoPants", "TMM_Apparel_CombatTrousers", "TMM_Apparel_InsulatedFieldPants", "TMM_Apparel_OfficerBreeches" };
                foreach (string pd in pants)
                {
                    var d = DefDatabase<ThingDef>.GetNamedSilentFail(pd);
                    bool ok = d != null && d.uiIcon != null && d.uiIcon != BaseContent.BadTex && d.LabelCap.ToString() != d.defName;
                    Assert(ok, "PantsDefLoaded_" + pd, "label=" + (d != null ? d.LabelCap.ToString() : "null"));
                }

                // 3. Build room and capture furniture scale screenshot.
                if (LanguageDatabase.activeLanguage != null && LanguageDatabase.activeLanguage.loadErrors != null)
                {
                    File.WriteAllLines(Path.Combine(GenFilePaths.SaveDataFolderPath, "RuLoadErrors.txt"),
                        LanguageDatabase.activeLanguage.loadErrors.ToArray(), Encoding.UTF8);
                }
                SetupBarracksRoom();
                map.mapDrawer.RegenerateEverythingNow();
                screenshotName = "BarracksFurnitureScale.png";
                screenshotDelay = 12;
                screenshotPending = true;
                step = 1;
                return;
            }

            if (step == 1 && Event.current != null && Event.current.type == EventType.Repaint)
            {
                // 4. Open GearReference, test Apparel tab, filters, and column toggles.
                var tabDef = DefDatabase<MainButtonDef>.GetNamed("TMM_GearReference");
                tabDef.Worker.Activate();
                var tab = tabDef.TabWindow as MainTabWindow_GearReference;
                Assert(tab != null, "GearRefWindowOpened", "open=" + (tab != null));

                var t = Traverse.Create(tab);
                t.Method("SwitchCategory", Enum.ToObject(typeof(MainTabWindow_GearReference).GetNestedType("GearCategory", BindingFlags.NonPublic), 1)).GetValue();
                t.Method("EnsureCache").GetValue();
                var allRows = t.Field("allRows").GetValue<System.Collections.IList>();
                Assert(allRows != null && allRows.Count > 20, "GearRefApparelPopulated", "all=" + (allRows != null ? allRows.Count : -1));

                // Apply Legs bodyPartFilter + Craftable filter + TurboMegaMod sourceFilter.
                t.Field("sourceFilter").SetValue(Enum.ToObject(typeof(MainTabWindow_GearReference).GetNestedType("SourceFilter", BindingFlags.NonPublic), 2));
                t.Field("craftFilter").SetValue(Enum.ToObject(typeof(MainTabWindow_GearReference).GetNestedType("CraftabilityFilter", BindingFlags.NonPublic), 1));
                t.Field("bodyPartFilter").SetValue(DefDatabase<BodyPartGroupDef>.GetNamed("Legs"));
                t.Method("RebuildFilteredAndSorted").GetValue();
                var filtered = t.Field("filteredRows").GetValue<System.Collections.IList>();
                int filteredCount = filtered != null ? filtered.Count : 0;
                Assert(filteredCount >= 4, "GearRefPantsFilteredCount", "filtered=" + filteredCount);

                // Test hiding columns (_source and MarketValue) and Essential preset.
                t.Method("ApplyEssentialColumnsPreset").GetValue();
                t.Method("SetColumnHidden", "_source", true).GetValue();
                bool srcHidden = !(bool)t.Method("IsColumnVisible", "_source").GetValue();
                Assert(srcHidden, "GearRefCanHideSourceColumn", "srcHidden=" + srcHidden);

                // Check GUI state preservation.
                var font = Text.Font; var anchor = Text.Anchor; var color = GUI.color; var wrap = Text.WordWrap;
                tab.DoWindowContents(new Rect(0, 0, 1200f, 640f));
                Assert(Text.Font == font && Text.Anchor == anchor && GUI.color == color && Text.WordWrap == wrap,
                    "GearRefPreservesGuiState", "ok");

                // Open Columns dialog too for screenshot.
                t.Method("OpenColumnsDialog").GetValue();
                screenshotName = "GearRef_FiltersAndColumns.png";
                screenshotDelay = 4;
                screenshotPending = true;
                step = 2;
                return;
            }

            if (step == 2 && Event.current != null && Event.current.type == EventType.Repaint)
            {
                var tabDef = DefDatabase<MainButtonDef>.GetNamed("TMM_GearReference");
                var tab = tabDef.TabWindow as MainTabWindow_GearReference;
                if (tab != null)
                {
                    var t = Traverse.Create(tab);
                    t.Method("ShowAllColumns").GetValue();
                    t.Method("ResetFilters").GetValue();
                    tab.Close(false);
                }
                WriteReport("LiveFixesVerifyProbe.json");
                done = true;
            }
        }
        catch (Exception ex)
        {
            errors.Add("Exception at step " + step + ": " + ex);
            WriteReport("LiveFixesVerifyProbe.json");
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
