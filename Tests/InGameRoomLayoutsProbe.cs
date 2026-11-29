using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using HarmonyLib;
using RimWorld;
using Verse;

namespace TurboMegaMod
{
    /// <summary>
    /// Игровая проба для всех 5 комнат (Кухня, Мастерская, Жилая, Общежитие, Медблок)
    /// в обеих комплектациях, на 4 поворотах и с групповым выбором материалов.
    /// Флаг запуска: -tmm-room-layouts-probe
    /// </summary>
    [StaticConstructorOnStartup]
    public static class InGameRoomLayoutsProbe
    {
        private const string ProbeFlag = "-tmm-room-layouts-probe";
        private static readonly bool Enabled;
        private static bool started;
        private static bool completed;
        private static int readyFrames;

        static InGameRoomLayoutsProbe()
        {
            string[] args = Environment.GetCommandLineArgs();
            if (args != null)
            {
                for (int i = 0; i < args.Length; i++)
                {
                    if (string.Equals(args[i], ProbeFlag, StringComparison.OrdinalIgnoreCase)) Enabled = true;
                }
            }
            if (!Enabled) return;

            var harmony = new Harmony("colonyproject.integrated.room.layouts.probe");
            var m = AccessTools.Method(typeof(Game), "UpdatePlay");
            if (m != null)
            {
                harmony.Patch(m, null, new HarmonyMethod(typeof(InGameRoomLayoutsProbe), "Game_UpdatePlay_Postfix"));
            }
        }

        private static void Game_UpdatePlay_Postfix()
        {
            if (!Enabled || started || completed) return;
            if (Current.ProgramState != ProgramState.Playing || Find.CurrentMap == null) return;
            if (LongEventHandler.AnyEventNowOrWaiting) return;

            readyFrames++;
            if (readyFrames < 30) return;
            started = true;

            Map map = Find.CurrentMap;
            var checks = new List<string>();
            bool allOk = true;

            try
            {
                // Разблокируем все исследования для проверки Standard-комплектаций
                foreach (ResearchProjectDef rp in DefDatabase<ResearchProjectDef>.AllDefsListForReading)
                {
                    if (!rp.IsFinished) Find.ResearchManager.FinishProject(rp, false, null, false);
                }

                IntVec3 center = CellFinder.StandableCellNear(map.Center, map, 30);
                // Очистим площадку 11x11 от случайных камней/растений
                for (int dx = -5; dx <= 5; dx++)
                {
                    for (int dz = -5; dz <= 5; dz++)
                    {
                        IntVec3 c = center + new IntVec3(dx, 0, dz);
                        if (!c.InBounds(map)) continue;
                        List<Thing> list = c.GetThingList(map).ToList();
                        for (int i = 0; i < list.Count; i++)
                        {
                            if (!(list[i] is Pawn) && !list[i].Destroyed) list[i].Destroy();
                        }
                    }
                }

                ThingDef wallStuff = ThingDefOf.Steel;
                ThingDef furnStuff = ThingDefOf.WoodLog;
                ThingDef metalStuff = ThingDefOf.Steel;

                // 1. Все 5 комнат x 2 комплектации x 4 поворота = 40 комбинаций
                int validCount = 0;
                foreach (RoomBlueprintType rt in Enum.GetValues(typeof(RoomBlueprintType)))
                {
                    foreach (RoomBlueprintKit kit in Enum.GetValues(typeof(RoomBlueprintKit)))
                    {
                        foreach (Rot4 rot in new[] { Rot4.North, Rot4.East, Rot4.South, Rot4.West })
                        {
                            RoomPlacementPlan plan = Designator_RoomBlueprints.EvaluatePlacement(map, center, rot, rt, kit, true, wallStuff, furnStuff, metalStuff);
                            if (plan.IsValid) validCount++;
                            else checks.Add("FAIL_" + rt + "_" + kit + "_" + rot + ":" + plan.FailureReason);
                        }
                    }
                }
                bool all40Valid = validCount == 40;
                allOk &= all40Valid;
                checks.Add("All40LayoutsValid=" + validCount + "/40");

                // 2. Групповой выбор материала в Standard Medbay: HospitalBed=Steel, Shelf/Dresser=WoodLog
                bool needsMetal = Designator_RoomBlueprints.NeedsMetalGroupSelector(RoomBlueprintType.Medbay, RoomBlueprintKit.Standard, furnStuff);
                RoomPlacementPlan medPlan = Designator_RoomBlueprints.EvaluatePlacement(map, center, Rot4.North, RoomBlueprintType.Medbay, RoomBlueprintKit.Standard, true, wallStuff, furnStuff, metalStuff);
                bool medPlaced = Designator_RoomBlueprints.ExecutePlacement(map, medPlan);
                bool hasSteelBedBp = medPlan.Blueprints.Any(b => b.Def.defName == "HospitalBed" && b.Stuff == ThingDefOf.Steel);
                bool hasWoodShelfBp = medPlan.Blueprints.Any(b => b.Def.defName == "Shelf" && b.Stuff == ThingDefOf.WoodLog);
                int undone = Designator_RoomBlueprints.UndoLastPlacement(map);
                bool groupStuffOk = needsMetal && medPlaced && hasSteelBedBp && hasWoodShelfBp && undone > 0;
                allOk &= groupStuffOk;
                checks.Add("GroupedStuffMedbay=" + groupStuffOk);

                // 3. Край карты и препятствие
                RoomPlacementPlan edgePlan = Designator_RoomBlueprints.EvaluatePlacement(map, new IntVec3(1, 0, 1), Rot4.North, RoomBlueprintType.Dormitory, RoomBlueprintKit.Standard, true, wallStuff, furnStuff, metalStuff);
                allOk &= !edgePlan.IsValid;
                checks.Add("EdgeBlocked=" + (!edgePlan.IsValid));
            }
            catch (Exception ex)
            {
                allOk = false;
                checks.Add("Exception=" + ex.Message);
            }

            completed = true;
            File.WriteAllText(Path.Combine(GenFilePaths.SaveDataFolderPath, "RoomLayoutsProbe.json"),
                "{\"passed\":" + (allOk ? "true" : "false") + ",\"checks\":\"" + string.Join("; ", checks.ToArray()).Replace("\"", "'") + "\"}");
        }
    }
}
