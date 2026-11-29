using System;
using System.Collections.Generic;
using System.Linq;
using RimWorld;
using UnityEngine;
using Verse;
using Verse.Sound;

namespace TurboMegaMod
{
    public enum RoomBlueprintType
    {
        Kitchen,
        Workshop,
        Bedroom,
        Dormitory,
        Medbay
    }

    public enum RoomBlueprintKit
    {
        Simple,
        Standard
    }

    public sealed class RoomBlueprintItem
    {
        public string DefName;
        public IntVec2 Offset;
        public Rot4 Rot;
        public bool IsWallOrDoor;
    }

    public sealed class RoomLayoutTemplate
    {
        public RoomBlueprintType Type;
        public string LabelKey;
        public int MinDx;
        public int MaxDx;
        public int MinDz;
        public int MaxDz;
        public IntVec2 DoorOffset;
        public RoomBlueprintItem[] SimpleItems;
        public RoomBlueprintItem[] StandardItems;
    }

    public sealed class RoomPlacementPlan
    {
        public bool IsValid;
        public string FailureReason = string.Empty;
        public readonly List<PlannedBlueprint> Blueprints = new List<PlannedBlueprint>();
        public readonly List<IntVec3> MineCells = new List<IntVec3>();
        public readonly List<ThingDef> DeferredByRock = new List<ThingDef>();
        public readonly List<IntVec3> PreviewGoodCells = new List<IntVec3>();
        public readonly List<IntVec3> PreviewBadCells = new List<IntVec3>();
    }

    public struct PlannedBlueprint
    {
        public ThingDef Def;
        public IntVec3 Center;
        public Rot4 Rot;
        public ThingDef Stuff;
        public CellRect Occupied;
    }

    /// <summary>
    /// Единый инструмент «Планирование: Проекты комнат» для More Planning.
    /// Поддерживает Кухню (7x6), Мастерскую (7x7), Жилую комнату (5x5), Общежитие (7x9) и Медблок (7x7)
    /// в комплектациях Simple и Standard с групповым выбором материалов.
    /// </summary>
    public class Designator_RoomBlueprints : Designator
    {
        private static RoomBlueprintType selectedRoom = RoomBlueprintType.Kitchen;
        private static RoomBlueprintKit selectedKit = RoomBlueprintKit.Standard;
        private static bool buildWalls = true;
        private static ThingDef selectedWallStuff;
        private static ThingDef selectedFurnStuff;
        private static ThingDef selectedMetalStuff;
        private static Rot4 placingRot = Rot4.North;

        private static readonly List<Blueprint> LastPlacedBlueprints = new List<Blueprint>();
        private static readonly List<Designation> LastAddedMines = new List<Designation>();
        private static int lastMapId = -1;

        private static readonly Dictionary<RoomBlueprintType, RoomLayoutTemplate> Templates = BuildTemplates();

        private static Dictionary<RoomBlueprintType, RoomLayoutTemplate> BuildTemplates()
        {
            var dict = new Dictionary<RoomBlueprintType, RoomLayoutTemplate>();

            dict[RoomBlueprintType.Kitchen] = new RoomLayoutTemplate
            {
                Type = RoomBlueprintType.Kitchen,
                LabelKey = "TMM_RoomBP_RoomKitchen",
                MinDx = -3, MaxDx = 3, MinDz = -2, MaxDz = 3,
                DoorOffset = new IntVec2(0, -2),
                SimpleItems = new[]
                {
                    new RoomBlueprintItem { DefName = "FueledStove", Offset = new IntVec2(-1, 2), Rot = Rot4.North },
                    new RoomBlueprintItem { DefName = "TableButcher", Offset = new IntVec2(-1, 0), Rot = Rot4.North },
                    new RoomBlueprintItem { DefName = "TorchLamp", Offset = new IntVec2(2, -1), Rot = Rot4.North }
                },
                StandardItems = new[]
                {
                    new RoomBlueprintItem { DefName = "ElectricStove", Offset = new IntVec2(-1, 2), Rot = Rot4.North },
                    new RoomBlueprintItem { DefName = "TableButcher", Offset = new IntVec2(-1, 0), Rot = Rot4.North },
                    new RoomBlueprintItem { DefName = "Shelf", Offset = new IntVec2(2, 1), Rot = Rot4.East },
                    new RoomBlueprintItem { DefName = "StandingLamp", Offset = new IntVec2(2, -1), Rot = Rot4.North }
                }
            };

            dict[RoomBlueprintType.Workshop] = new RoomLayoutTemplate
            {
                Type = RoomBlueprintType.Workshop,
                LabelKey = "TMM_RoomBP_RoomWorkshop",
                MinDx = -3, MaxDx = 3, MinDz = -3, MaxDz = 3,
                DoorOffset = new IntVec2(0, -3),
                SimpleItems = new[]
                {
                    new RoomBlueprintItem { DefName = "TableStonecutter", Offset = new IntVec2(0, 2), Rot = Rot4.North },
                    new RoomBlueprintItem { DefName = "HandTailoringBench", Offset = new IntVec2(-2, 0), Rot = Rot4.West },
                    new RoomBlueprintItem { DefName = "FueledSmithy", Offset = new IntVec2(2, 0), Rot = Rot4.East },
                    new RoomBlueprintItem { DefName = "Stool", Offset = new IntVec2(0, 1), Rot = Rot4.North },
                    new RoomBlueprintItem { DefName = "Stool", Offset = new IntVec2(-1, 0), Rot = Rot4.West },
                    new RoomBlueprintItem { DefName = "Stool", Offset = new IntVec2(1, 0), Rot = Rot4.East },
                    new RoomBlueprintItem { DefName = "TorchLamp", Offset = new IntVec2(-2, 2), Rot = Rot4.North },
                    new RoomBlueprintItem { DefName = "ShelfSmall", Offset = new IntVec2(2, 2), Rot = Rot4.North },
                    new RoomBlueprintItem { DefName = "Shelf", Offset = new IntVec2(-2, -2), Rot = Rot4.North }
                },
                StandardItems = new[]
                {
                    new RoomBlueprintItem { DefName = "TableMachining", Offset = new IntVec2(0, 2), Rot = Rot4.North },
                    new RoomBlueprintItem { DefName = "ElectricTailoringBench", Offset = new IntVec2(-2, 0), Rot = Rot4.West },
                    new RoomBlueprintItem { DefName = "ElectricSmithy", Offset = new IntVec2(2, 0), Rot = Rot4.East },
                    new RoomBlueprintItem { DefName = "DiningChair", Offset = new IntVec2(0, 1), Rot = Rot4.North },
                    new RoomBlueprintItem { DefName = "DiningChair", Offset = new IntVec2(-1, 0), Rot = Rot4.West },
                    new RoomBlueprintItem { DefName = "DiningChair", Offset = new IntVec2(1, 0), Rot = Rot4.East },
                    new RoomBlueprintItem { DefName = "StandingLamp", Offset = new IntVec2(-2, 2), Rot = Rot4.North },
                    new RoomBlueprintItem { DefName = "ShelfSmall", Offset = new IntVec2(2, 2), Rot = Rot4.North },
                    new RoomBlueprintItem { DefName = "ToolCabinet", Offset = new IntVec2(-2, -2), Rot = Rot4.North },
                    new RoomBlueprintItem { DefName = "ToolCabinet", Offset = new IntVec2(1, -2), Rot = Rot4.North }
                }
            };

            dict[RoomBlueprintType.Bedroom] = new RoomLayoutTemplate
            {
                Type = RoomBlueprintType.Bedroom,
                LabelKey = "TMM_RoomBP_RoomBedroom",
                MinDx = -2, MaxDx = 2, MinDz = -2, MaxDz = 2,
                DoorOffset = new IntVec2(0, -2),
                SimpleItems = new[]
                {
                    new RoomBlueprintItem { DefName = "Bed", Offset = new IntVec2(-1, 1), Rot = Rot4.South },
                    new RoomBlueprintItem { DefName = "TorchLamp", Offset = new IntVec2(-1, -1), Rot = Rot4.North }
                },
                StandardItems = new[]
                {
                    new RoomBlueprintItem { DefName = "Bed", Offset = new IntVec2(-1, 1), Rot = Rot4.South },
                    new RoomBlueprintItem { DefName = "EndTable", Offset = new IntVec2(0, 1), Rot = Rot4.South },
                    new RoomBlueprintItem { DefName = "Dresser", Offset = new IntVec2(1, 0), Rot = Rot4.West },
                    new RoomBlueprintItem { DefName = "StandingLamp", Offset = new IntVec2(-1, -1), Rot = Rot4.North },
                    new RoomBlueprintItem { DefName = "PlantPot", Offset = new IntVec2(1, -1), Rot = Rot4.North }
                }
            };

            dict[RoomBlueprintType.Dormitory] = new RoomLayoutTemplate
            {
                Type = RoomBlueprintType.Dormitory,
                LabelKey = "TMM_RoomBP_RoomDormitory",
                MinDx = -3, MaxDx = 3, MinDz = -4, MaxDz = 4,
                DoorOffset = new IntVec2(0, -4),
                SimpleItems = new[]
                {
                    new RoomBlueprintItem { DefName = "Bed", Offset = new IntVec2(-2, 2), Rot = Rot4.East },
                    new RoomBlueprintItem { DefName = "Bed", Offset = new IntVec2(2, 2), Rot = Rot4.West },
                    new RoomBlueprintItem { DefName = "Bed", Offset = new IntVec2(-2, 0), Rot = Rot4.East },
                    new RoomBlueprintItem { DefName = "Bed", Offset = new IntVec2(2, 0), Rot = Rot4.West },
                    new RoomBlueprintItem { DefName = "Bed", Offset = new IntVec2(-2, -2), Rot = Rot4.East },
                    new RoomBlueprintItem { DefName = "Bed", Offset = new IntVec2(2, -2), Rot = Rot4.West },
                    new RoomBlueprintItem { DefName = "TorchLamp", Offset = new IntVec2(0, 3), Rot = Rot4.South }
                },
                StandardItems = new[]
                {
                    new RoomBlueprintItem { DefName = "Bed", Offset = new IntVec2(-2, 2), Rot = Rot4.East },
                    new RoomBlueprintItem { DefName = "Bed", Offset = new IntVec2(2, 2), Rot = Rot4.West },
                    new RoomBlueprintItem { DefName = "Bed", Offset = new IntVec2(-2, 0), Rot = Rot4.East },
                    new RoomBlueprintItem { DefName = "Bed", Offset = new IntVec2(2, 0), Rot = Rot4.West },
                    new RoomBlueprintItem { DefName = "Bed", Offset = new IntVec2(-2, -2), Rot = Rot4.East },
                    new RoomBlueprintItem { DefName = "Bed", Offset = new IntVec2(2, -2), Rot = Rot4.West },
                    new RoomBlueprintItem { DefName = "EndTable", Offset = new IntVec2(-2, 1), Rot = Rot4.East },
                    new RoomBlueprintItem { DefName = "EndTable", Offset = new IntVec2(2, 1), Rot = Rot4.West },
                    new RoomBlueprintItem { DefName = "EndTable", Offset = new IntVec2(-2, -1), Rot = Rot4.East },
                    new RoomBlueprintItem { DefName = "EndTable", Offset = new IntVec2(2, -1), Rot = Rot4.West },
                    new RoomBlueprintItem { DefName = "Dresser", Offset = new IntVec2(-2, -3), Rot = Rot4.North },
                    new RoomBlueprintItem { DefName = "Dresser", Offset = new IntVec2(1, -3), Rot = Rot4.North },
                    new RoomBlueprintItem { DefName = "StandingLamp", Offset = new IntVec2(0, 3), Rot = Rot4.South },
                    new RoomBlueprintItem { DefName = "PlantPot", Offset = new IntVec2(-2, 3), Rot = Rot4.North },
                    new RoomBlueprintItem { DefName = "PlantPot", Offset = new IntVec2(2, 3), Rot = Rot4.North }
                }
            };

            dict[RoomBlueprintType.Medbay] = new RoomLayoutTemplate
            {
                Type = RoomBlueprintType.Medbay,
                LabelKey = "TMM_RoomBP_RoomMedbay",
                MinDx = -3, MaxDx = 3, MinDz = -3, MaxDz = 3,
                DoorOffset = new IntVec2(0, -3),
                SimpleItems = new[]
                {
                    new RoomBlueprintItem { DefName = "Bed", Offset = new IntVec2(-2, 2), Rot = Rot4.East },
                    new RoomBlueprintItem { DefName = "Bed", Offset = new IntVec2(2, 2), Rot = Rot4.West },
                    new RoomBlueprintItem { DefName = "Bed", Offset = new IntVec2(-2, 0), Rot = Rot4.East },
                    new RoomBlueprintItem { DefName = "Bed", Offset = new IntVec2(2, 0), Rot = Rot4.West },
                    new RoomBlueprintItem { DefName = "TorchLamp", Offset = new IntVec2(0, 2), Rot = Rot4.South },
                    new RoomBlueprintItem { DefName = "Shelf", Offset = new IntVec2(-2, -2), Rot = Rot4.North }
                },
                StandardItems = new[]
                {
                    new RoomBlueprintItem { DefName = "HospitalBed", Offset = new IntVec2(-2, 2), Rot = Rot4.East },
                    new RoomBlueprintItem { DefName = "HospitalBed", Offset = new IntVec2(2, 2), Rot = Rot4.West },
                    new RoomBlueprintItem { DefName = "HospitalBed", Offset = new IntVec2(-2, 0), Rot = Rot4.East },
                    new RoomBlueprintItem { DefName = "HospitalBed", Offset = new IntVec2(2, 0), Rot = Rot4.West },
                    new RoomBlueprintItem { DefName = "VitalsMonitor", Offset = new IntVec2(-2, 1), Rot = Rot4.East },
                    new RoomBlueprintItem { DefName = "VitalsMonitor", Offset = new IntVec2(2, 1), Rot = Rot4.West },
                    new RoomBlueprintItem { DefName = "StandingLamp", Offset = new IntVec2(0, 2), Rot = Rot4.South },
                    new RoomBlueprintItem { DefName = "Shelf", Offset = new IntVec2(-2, -2), Rot = Rot4.North },
                    new RoomBlueprintItem { DefName = "Dresser", Offset = new IntVec2(1, -2), Rot = Rot4.North }
                }
            };

            return dict;
        }

        public Designator_RoomBlueprints()
        {
            defaultLabel = "TMM_RoomBP_Title".Translate();
            defaultDesc = "TMM_RoomBP_Desc".Translate();
            soundDragSustain = SoundDefOf.Designate_DragStandard;
            soundDragChanged = SoundDefOf.Designate_DragStandard_Changed;
            useMouseIcon = true;
        }

        public override DrawStyleCategoryDef DrawStyleCategory
        {
            get { return DrawStyleCategoryDefOf.Orders; }
        }

        public static RoomBlueprintType SelectedRoom
        {
            get { return selectedRoom; }
            set { selectedRoom = value; }
        }

        public static RoomBlueprintKit SelectedKit
        {
            get { return selectedKit; }
            set { selectedKit = value; }
        }

        public static bool BuildWalls
        {
            get { return buildWalls; }
            set { buildWalls = value; }
        }

        public static ThingDef SelectedWallStuff
        {
            get { EnsureDefaultStuffs(); return selectedWallStuff; }
            set { selectedWallStuff = value; }
        }

        public static ThingDef SelectedFurnStuff
        {
            get { EnsureDefaultStuffs(); return selectedFurnStuff; }
            set { selectedFurnStuff = value; }
        }

        public static ThingDef SelectedMetalStuff
        {
            get { EnsureDefaultStuffs(); return selectedMetalStuff; }
            set { selectedMetalStuff = value; }
        }

        public static Rot4 PlacingRot
        {
            get { return placingRot; }
            set { placingRot = value; }
        }

        public static RoomLayoutTemplate GetTemplate(RoomBlueprintType type)
        {
            return Templates[type];
        }

        public override void Selected()
        {
            base.Selected();
            EnsureDefaultStuffs();
        }

        public static void EnsureDefaultStuffs()
        {
            List<ThingDef> wallStuffs = GetValidWallStuffs();
            if (selectedWallStuff == null || !wallStuffs.Contains(selectedWallStuff))
            {
                selectedWallStuff = wallStuffs.Contains(ThingDefOf.WoodLog)
                    ? ThingDefOf.WoodLog
                    : (wallStuffs.Count > 0 ? wallStuffs[0] : null);
            }

            List<ThingDef> furnStuffs = GetValidFurnitureStuffs(selectedRoom, selectedKit);
            if (selectedFurnStuff == null || !furnStuffs.Contains(selectedFurnStuff))
            {
                selectedFurnStuff = furnStuffs.Contains(ThingDefOf.WoodLog)
                    ? ThingDefOf.WoodLog
                    : (furnStuffs.Contains(ThingDefOf.Steel) ? ThingDefOf.Steel : (furnStuffs.Count > 0 ? furnStuffs[0] : null));
            }

            List<ThingDef> metalStuffs = GetValidMetalStuffs(selectedRoom, selectedKit);
            if (selectedMetalStuff == null || !metalStuffs.Contains(selectedMetalStuff))
            {
                selectedMetalStuff = metalStuffs.Contains(ThingDefOf.Steel)
                    ? ThingDefOf.Steel
                    : (metalStuffs.Count > 0 ? metalStuffs[0] : null);
            }
        }

        public static List<ThingDef> GetValidWallStuffs()
        {
            ThingDef wall = ThingDefOf.Wall;
            ThingDef door = ThingDefOf.Door;
            return DefDatabase<ThingDef>.AllDefsListForReading
                .Where(d => d != null && d.IsStuff && d.stuffProps != null
                    && (wall == null || d.stuffProps.CanMake(wall))
                    && (door == null || d.stuffProps.CanMake(door)))
                .OrderBy(d => d.label ?? d.defName, StringComparer.CurrentCultureIgnoreCase)
                .ToList();
        }

        /// <summary>
        /// Допустимые материалы для основной группы мебели (принимаются хотя бы одним MadeFromStuff-элементом шаблона;
        /// для несовместимых элементов вроде HospitalBed автоматически используется SelectedMetalStuff).
        /// </summary>
        public static List<ThingDef> GetValidFurnitureStuffs(RoomBlueprintType room, RoomBlueprintKit kit)
        {
            List<ThingDef> stuffable = GetStuffableFurnitureDefs(room, kit);
            if (stuffable.Count == 0) return new List<ThingDef>();

            // Если существует общее пересечение, но оно узкое (напр. только Metallic из-за HospitalBed),
            // разрешаем любой материал, подходящий хотя бы для одного элемента, а несовместимые берут MetalStuff.
            return DefDatabase<ThingDef>.AllDefsListForReading
                .Where(s => s != null && s.IsStuff && s.stuffProps != null && stuffable.Any(f => s.stuffProps.CanMake(f)))
                .OrderBy(s => s.label ?? s.defName, StringComparer.CurrentCultureIgnoreCase)
                .ToList();
        }

        public static List<ThingDef> GetValidMetalStuffs(RoomBlueprintType room, RoomBlueprintKit kit)
        {
            List<ThingDef> stuffable = GetStuffableFurnitureDefs(room, kit);
            return DefDatabase<ThingDef>.AllDefsListForReading
                .Where(s => s != null && s.IsStuff && s.stuffProps != null
                    && s.stuffProps.categories != null
                    && s.stuffProps.categories.Contains(StuffCategoryDefOf.Metallic)
                    && (stuffable.Count == 0 || stuffable.Any(f => s.stuffProps.CanMake(f))))
                .OrderBy(s => s.label ?? s.defName, StringComparer.CurrentCultureIgnoreCase)
                .ToList();
        }

        public static bool NeedsMetalGroupSelector(RoomBlueprintType room, RoomBlueprintKit kit, ThingDef furnStuff)
        {
            if (furnStuff == null || furnStuff.stuffProps == null) return false;
            List<ThingDef> stuffable = GetStuffableFurnitureDefs(room, kit);
            for (int i = 0; i < stuffable.Count; i++)
            {
                if (!furnStuff.stuffProps.CanMake(stuffable[i])) return true;
            }
            return false;
        }

        private static List<ThingDef> GetStuffableFurnitureDefs(RoomBlueprintType room, RoomBlueprintKit kit)
        {
            RoomLayoutTemplate tpl = Templates[room];
            RoomBlueprintItem[] items = kit == RoomBlueprintKit.Simple ? tpl.SimpleItems : tpl.StandardItems;
            var res = new List<ThingDef>();
            for (int i = 0; i < items.Length; i++)
            {
                ThingDef d = DefDatabase<ThingDef>.GetNamedSilentFail(items[i].DefName);
                if (d != null && d.MadeFromStuff && !res.Contains(d)) res.Add(d);
            }
            return res;
        }

        public static ThingDef ResolveItemStuff(ThingDef def, bool isWallOrDoor, ThingDef wallStuff, ThingDef furnStuff, ThingDef metalStuff)
        {
            if (def == null || !def.MadeFromStuff) return null;
            if (isWallOrDoor)
            {
                if (wallStuff != null && wallStuff.stuffProps != null && wallStuff.stuffProps.CanMake(def)) return wallStuff;
                return GenStuff.DefaultStuffFor(def);
            }
            if (furnStuff != null && furnStuff.stuffProps != null && furnStuff.stuffProps.CanMake(def)) return furnStuff;
            if (metalStuff != null && metalStuff.stuffProps != null && metalStuff.stuffProps.CanMake(def)) return metalStuff;
            return GenStuff.DefaultStuffFor(def);
        }

        private static List<RoomBlueprintItem> GetTemplateItems(RoomBlueprintType room, RoomBlueprintKit kit)
        {
            RoomLayoutTemplate tpl = Templates[room];
            var all = new List<RoomBlueprintItem>();

            for (int x = tpl.MinDx; x <= tpl.MaxDx; x++)
            {
                bool isBottomDoor = x == tpl.DoorOffset.x && tpl.MinDz == tpl.DoorOffset.z;
                all.Add(new RoomBlueprintItem
                {
                    DefName = isBottomDoor ? "Door" : "Wall",
                    Offset = new IntVec2(x, tpl.MinDz),
                    Rot = Rot4.North,
                    IsWallOrDoor = true
                });
                all.Add(new RoomBlueprintItem
                {
                    DefName = "Wall",
                    Offset = new IntVec2(x, tpl.MaxDz),
                    Rot = Rot4.North,
                    IsWallOrDoor = true
                });
            }
            for (int z = tpl.MinDz + 1; z <= tpl.MaxDz - 1; z++)
            {
                all.Add(new RoomBlueprintItem { DefName = "Wall", Offset = new IntVec2(tpl.MinDx, z), Rot = Rot4.North, IsWallOrDoor = true });
                all.Add(new RoomBlueprintItem { DefName = "Wall", Offset = new IntVec2(tpl.MaxDx, z), Rot = Rot4.North, IsWallOrDoor = true });
            }

            all.AddRange(kit == RoomBlueprintKit.Simple ? tpl.SimpleItems : tpl.StandardItems);
            return all;
        }

        public sealed class ResourceCostRow
        {
            public ThingDef Def;
            public int Needed;
            public int Available;
        }

        public static List<ResourceCostRow> ComputeCostBreakdown(Map map, RoomBlueprintType room, RoomBlueprintKit kit, bool withWalls, ThingDef wallStuff, ThingDef furnStuff, ThingDef metalStuff)
        {
            var totals = new Dictionary<ThingDef, int>();
            List<RoomBlueprintItem> items = GetTemplateItems(room, kit);

            for (int i = 0; i < items.Count; i++)
            {
                RoomBlueprintItem item = items[i];
                if (!withWalls && item.IsWallOrDoor) continue;
                ThingDef def = DefDatabase<ThingDef>.GetNamedSilentFail(item.DefName);
                if (def == null) continue;

                ThingDef stuff = ResolveItemStuff(def, item.IsWallOrDoor, wallStuff, furnStuff, metalStuff);
                if (def.MadeFromStuff && stuff == null) continue;

                List<ThingDefCountClass> costs = def.CostListAdjusted(stuff, false);
                if (costs == null) continue;
                for (int c = 0; c < costs.Count; c++)
                {
                    ThingDefCountClass entry = costs[c];
                    if (entry == null || entry.thingDef == null || entry.count <= 0) continue;
                    int cur;
                    totals.TryGetValue(entry.thingDef, out cur);
                    totals[entry.thingDef] = cur + entry.count;
                }
            }

            var rows = new List<ResourceCostRow>(totals.Count);
            foreach (var kv in totals.OrderByDescending(k => k.Value))
            {
                int avail = (map != null && map.resourceCounter != null) ? map.resourceCounter.GetCount(kv.Key) : 0;
                rows.Add(new ResourceCostRow { Def = kv.Key, Needed = kv.Value, Available = avail });
            }
            return rows;
        }

        public static string ComputeCostSummary(RoomBlueprintType room, RoomBlueprintKit kit, bool withWalls, ThingDef wallStuff, ThingDef furnStuff, ThingDef metalStuff)
        {
            List<ResourceCostRow> rows = ComputeCostBreakdown(Find.CurrentMap, room, kit, withWalls, wallStuff, furnStuff, metalStuff);
            if (rows.Count == 0) return "TMM_RoomBP_CostEmpty".Translate();
            return string.Join(" · ", rows.Select(r => string.Format("{0} {1}/{2}", r.Def.LabelCap, r.Needed, r.Available)).ToArray());
        }

        public static List<ThingDef> SortStuffsByAvailability(Map map, List<ThingDef> stuffs)
        {
            if (map == null || map.resourceCounter == null) return stuffs;
            return stuffs
                .OrderByDescending(s => map.resourceCounter.GetCount(s) > 0 ? 1 : 0)
                .ThenByDescending(s => map.resourceCounter.GetCount(s))
                .ThenBy(s => s.label ?? s.defName, StringComparer.CurrentCultureIgnoreCase)
                .ToList();
        }

        public static string FormatStuffLabelWithCount(Map map, ThingDef stuff)
        {
            if (stuff == null) return "—";
            if (map == null || map.resourceCounter == null) return stuff.LabelCap.ToString();
            return string.Format("{0} ({1})", stuff.LabelCap, map.resourceCounter.GetCount(stuff));
        }

        public static RoomPlacementPlan EvaluatePlacement(Map map, IntVec3 center, Rot4 rot, RoomBlueprintType room, RoomBlueprintKit kit, bool withWalls, ThingDef wallStuff, ThingDef furnStuff, ThingDef metalStuff)
        {
            var plan = new RoomPlacementPlan { IsValid = true };
            if (map == null)
            {
                plan.IsValid = false;
                plan.FailureReason = "No active map";
                return plan;
            }

            RoomLayoutTemplate tpl = Templates[room];
            var occupiedCells = new HashSet<IntVec3>();
            var mineSet = new HashSet<IntVec3>();
            var deferredSet = new HashSet<ThingDef>();
            List<RoomBlueprintItem> items = GetTemplateItems(room, kit);

            if (!withWalls)
            {
                for (int dx = tpl.MinDx + 1; dx <= tpl.MaxDx - 1; dx++)
                {
                    for (int dz = tpl.MinDz + 1; dz <= tpl.MaxDz - 1; dz++)
                    {
                        IntVec3 cell = center + new IntVec3(dx, 0, dz).RotatedBy(rot);
                        if (!cell.InBounds(map))
                        {
                            plan.IsValid = false;
                            plan.FailureReason = "TMM_RoomBP_ErrOutOfBounds".Translate();
                            plan.PreviewBadCells.Add(cell);
                            continue;
                        }
                        if (HasMineableRock(map, cell) && map.designationManager.DesignationAt(cell, DesignationDefOf.Mine) == null)
                        {
                            mineSet.Add(cell);
                        }
                    }
                }
            }

            for (int i = 0; i < items.Count; i++)
            {
                RoomBlueprintItem item = items[i];
                if (!withWalls && item.IsWallOrDoor) continue;

                ThingDef def = DefDatabase<ThingDef>.GetNamedSilentFail(item.DefName);
                if (def == null) continue;

                IntVec3 itemCenter = center + item.Offset.ToIntVec3.RotatedBy(rot);
                Rot4 itemRot = new Rot4((item.Rot.AsInt + rot.AsInt) % 4);
                CellRect occ = GenAdj.OccupiedRect(itemCenter, itemRot, def.Size);

                bool outOfBounds = false;
                bool overlap = false;
                bool hasRock = false;

                foreach (IntVec3 c in occ)
                {
                    if (!c.InBounds(map))
                    {
                        outOfBounds = true;
                        plan.PreviewBadCells.Add(c);
                        continue;
                    }
                    if (!occupiedCells.Add(c))
                    {
                        overlap = true;
                        plan.PreviewBadCells.Add(c);
                    }
                    if (HasMineableRock(map, c))
                    {
                        hasRock = true;
                    }
                }

                if (outOfBounds)
                {
                    plan.IsValid = false;
                    if (string.IsNullOrEmpty(plan.FailureReason))
                        plan.FailureReason = "TMM_RoomBP_ErrOutOfBounds".Translate();
                    continue;
                }

                if (overlap)
                {
                    plan.IsValid = false;
                    if (string.IsNullOrEmpty(plan.FailureReason))
                        plan.FailureReason = "TMM_RoomBP_ErrOverlap".Translate();
                    continue;
                }

                if (!def.IsResearchFinished)
                {
                    plan.IsValid = false;
                    if (string.IsNullOrEmpty(plan.FailureReason))
                        plan.FailureReason = "TMM_RoomBP_ErrResearch".Translate(def.LabelCap);
                    foreach (IntVec3 c in occ) plan.PreviewBadCells.Add(c);
                    continue;
                }

                ThingDef stuff = ResolveItemStuff(def, item.IsWallOrDoor, wallStuff, furnStuff, metalStuff);
                AcceptanceReport report = GenConstruct.CanPlaceBlueprintAt(def, itemCenter, itemRot, map, false, null, null, stuff);

                if (!report.Accepted)
                {
                    if (!withWalls && hasRock)
                    {
                        if (deferredSet.Add(def)) plan.DeferredByRock.Add(def);
                        foreach (IntVec3 c in occ)
                        {
                            if (HasMineableRock(map, c) && map.designationManager.DesignationAt(c, DesignationDefOf.Mine) == null)
                            {
                                mineSet.Add(c);
                            }
                            else
                            {
                                plan.PreviewBadCells.Add(c);
                            }
                        }
                        continue;
                    }

                    plan.IsValid = false;
                    if (string.IsNullOrEmpty(plan.FailureReason))
                    {
                        string reason = string.IsNullOrEmpty(report.Reason) ? def.LabelCap.ToString() : (def.LabelCap.ToString() + ": " + report.Reason);
                        plan.FailureReason = "TMM_RoomBP_ErrBlocked".Translate(reason);
                    }
                    foreach (IntVec3 c in occ) plan.PreviewBadCells.Add(c);
                    continue;
                }

                plan.Blueprints.Add(new PlannedBlueprint
                {
                    Def = def,
                    Center = itemCenter,
                    Rot = itemRot,
                    Stuff = stuff,
                    Occupied = occ
                });
                foreach (IntVec3 c in occ) plan.PreviewGoodCells.Add(c);
            }

            plan.MineCells.AddRange(mineSet);
            return plan;
        }

        private static bool HasMineableRock(Map map, IntVec3 cell)
        {
            if (map == null || !cell.InBounds(map)) return false;
            Building edifice = cell.GetEdifice(map);
            return edifice != null && edifice.def != null && edifice.def.mineable;
        }

        public static bool ExecutePlacement(Map map, RoomPlacementPlan plan)
        {
            if (map == null || plan == null || !plan.IsValid) return false;

            LastPlacedBlueprints.Clear();
            LastAddedMines.Clear();
            lastMapId = map.uniqueID;

            for (int i = 0; i < plan.MineCells.Count; i++)
            {
                IntVec3 cell = plan.MineCells[i];
                if (map.designationManager.DesignationAt(cell, DesignationDefOf.Mine) == null)
                {
                    Designation des = new Designation(cell, DesignationDefOf.Mine);
                    map.designationManager.AddDesignation(des);
                    LastAddedMines.Add(des);
                }
            }

            for (int i = 0; i < plan.Blueprints.Count; i++)
            {
                PlannedBlueprint pb = plan.Blueprints[i];
                Blueprint bp = GenConstruct.PlaceBlueprintForBuild(pb.Def, pb.Center, map, pb.Rot, Faction.OfPlayer, pb.Stuff);
                if (bp != null) LastPlacedBlueprints.Add(bp);
            }

            return true;
        }

        public static int UndoLastPlacement(Map map)
        {
            if (map == null || map.uniqueID != lastMapId) return 0;

            int removed = 0;
            for (int i = 0; i < LastPlacedBlueprints.Count; i++)
            {
                Blueprint bp = LastPlacedBlueprints[i];
                if (bp != null && !bp.Destroyed && bp.Spawned && bp.Map == map)
                {
                    bp.Destroy(DestroyMode.Cancel);
                    removed++;
                }
            }

            for (int i = 0; i < LastAddedMines.Count; i++)
            {
                Designation des = LastAddedMines[i];
                if (des != null && map.designationManager.AllDesignations.Contains(des))
                {
                    map.designationManager.RemoveDesignation(des);
                    removed++;
                }
            }

            LastPlacedBlueprints.Clear();
            LastAddedMines.Clear();
            return removed;
        }

        public static int CountUndoable(Map map)
        {
            if (map == null || map.uniqueID != lastMapId) return 0;
            int count = 0;
            for (int i = 0; i < LastPlacedBlueprints.Count; i++)
            {
                Blueprint bp = LastPlacedBlueprints[i];
                if (bp != null && !bp.Destroyed && bp.Spawned && bp.Map == map) count++;
            }
            for (int i = 0; i < LastAddedMines.Count; i++)
            {
                Designation des = LastAddedMines[i];
                if (des != null && map.designationManager.AllDesignations.Contains(des)) count++;
            }
            return count;
        }

        public override void SelectedUpdate()
        {
            HandleRotation();
            if (Map == null) return;
            EnsureDefaultStuffs();

            RoomPlacementPlan plan = EvaluatePlacement(Map, UI.MouseCell(), placingRot, selectedRoom, selectedKit, buildWalls, selectedWallStuff, selectedFurnStuff, selectedMetalStuff);
            if (plan.PreviewGoodCells.Count > 0) GenDraw.DrawFieldEdges(plan.PreviewGoodCells, new Color(0.35f, 0.85f, 0.45f, 0.7f));
            if (plan.MineCells.Count > 0) GenDraw.DrawFieldEdges(plan.MineCells, new Color(0.95f, 0.8f, 0.2f, 0.75f));
            if (plan.PreviewBadCells.Count > 0) GenDraw.DrawFieldEdges(plan.PreviewBadCells, new Color(0.92f, 0.25f, 0.25f, 0.75f));
        }

        public override AcceptanceReport CanDesignateCell(IntVec3 loc)
        {
            if (Map == null) return false;
            EnsureDefaultStuffs();
            RoomPlacementPlan plan = EvaluatePlacement(Map, loc, placingRot, selectedRoom, selectedKit, buildWalls, selectedWallStuff, selectedFurnStuff, selectedMetalStuff);
            return plan.IsValid ? AcceptanceReport.WasAccepted : new AcceptanceReport(plan.FailureReason);
        }

        public override void DesignateSingleCell(IntVec3 c)
        {
            if (Map == null) return;
            EnsureDefaultStuffs();
            RoomPlacementPlan plan = EvaluatePlacement(Map, c, placingRot, selectedRoom, selectedKit, buildWalls, selectedWallStuff, selectedFurnStuff, selectedMetalStuff);
            if (!plan.IsValid)
            {
                Messages.Message("TMM_RoomBP_PlaceBlocked".Translate(plan.FailureReason), MessageTypeDefOf.RejectInput, false);
                return;
            }

            ExecutePlacement(Map, plan);
            if (plan.DeferredByRock.Count > 0)
            {
                Messages.Message(
                    "TMM_RoomBP_PlacedRockMsg".Translate(plan.Blueprints.Count, plan.MineCells.Count, plan.DeferredByRock.Count),
                    MessageTypeDefOf.CautionInput,
                    false);
            }
            SoundDefOf.Designate_PlaceBuilding.PlayOneShotOnCamera();
        }

        private static string RotLabel(Rot4 rot)
        {
            if (rot == Rot4.North) return "TMM_RoomBP_RotNorth".Translate();
            if (rot == Rot4.East) return "TMM_RoomBP_RotEast".Translate();
            if (rot == Rot4.South) return "TMM_RoomBP_RotSouth".Translate();
            return "TMM_RoomBP_RotWest".Translate();
        }

        public static string GetPrimaryHint(Map map, RoomPlacementPlan preview, RoomBlueprintType room, RoomBlueprintKit kit, bool withWalls, out Color hintColor)
        {
            if (preview != null && !preview.IsValid)
            {
                hintColor = new Color(1f, 0.45f, 0.45f);
                return preview.FailureReason;
            }
            if (preview != null && !withWalls && (preview.MineCells.Count > 0 || preview.DeferredByRock.Count > 0))
            {
                hintColor = new Color(1f, 0.85f, 0.35f);
                if (preview.Blueprints.Count == 0)
                {
                    return "TMM_RoomBP_StatusOnlyRock".Translate(preview.MineCells.Count, preview.DeferredByRock.Count);
                }
                return "TMM_RoomBP_StatusRock".Translate(preview.MineCells.Count, preview.Blueprints.Count, preview.DeferredByRock.Count);
            }
            if (room == RoomBlueprintType.Medbay)
            {
                hintColor = new Color(0.75f, 0.88f, 1f);
                return (kit == RoomBlueprintKit.Simple ? "TMM_RoomBP_MedbaySimpleNote" : "TMM_RoomBP_MedbayStdNote").Translate();
            }
            hintColor = new Color(0.55f, 0.95f, 0.6f);
            int bpCount = preview != null ? preview.Blueprints.Count : 0;
            return "TMM_RoomBP_StatusReady".Translate(bpCount);
        }

        public override void DoExtraGuiControls(float leftX, float bottomY)
        {
            EnsureDefaultStuffs();
            float w = 380f;
            float h = 112f;
            Rect box = new Rect(leftX, bottomY - h, w, h);
            Find.WindowStack.ImmediateWindow(7482914, box, WindowLayer.GameUI, delegate
            {
                Rect inner = new Rect(8f, 6f, w - 16f, h - 12f);
                Text.Font = GameFont.Tiny;
                string roomText = Templates[selectedRoom].LabelKey.Translate();
                string kitText = (selectedKit == RoomBlueprintKit.Simple ? "TMM_RoomBP_KitSimpleShort" : "TMM_RoomBP_KitStandardShort").Translate();
                string header = "TMM_RoomBP_HudHeader".Translate(roomText, kitText);
                if (!buildWalls) header += "TMM_RoomBP_HudNoWallsSuffix".Translate();

                Widgets.Label(new Rect(inner.x, inner.y, inner.width - 96f, 20f), header);
                if (Widgets.ButtonText(new Rect(inner.xMax - 92f, inner.y, 92f, 20f), "TMM_RoomBP_ConfigureBtn".Translate()))
                {
                    Find.WindowStack.Add(new Dialog_RoomBlueprintConfig());
                }

                string rotStr = "TMM_RoomBP_RotHint".Translate(RotLabel(placingRot));
                Widgets.Label(new Rect(inner.x, inner.y + 22f, inner.width - 135f, 20f), rotStr);

                int undoable = CountUndoable(Map);
                if (undoable > 0 && Widgets.ButtonText(new Rect(inner.xMax - 130f, inner.y + 22f, 130f, 20f), "TMM_RoomBP_UndoBtn".Translate(undoable)))
                {
                    int removed = UndoLastPlacement(Map);
                    if (removed > 0) Messages.Message("TMM_RoomBP_UndoneMsg".Translate(removed), MessageTypeDefOf.NeutralEvent, false);
                }

                RoomPlacementPlan preview = Map != null
                    ? EvaluatePlacement(Map, UI.MouseCell(), placingRot, selectedRoom, selectedKit, buildWalls, selectedWallStuff, selectedFurnStuff, selectedMetalStuff)
                    : null;
                Color hintColor;
                string hint = GetPrimaryHint(Map, preview, selectedRoom, selectedKit, buildWalls, out hintColor);
                GUI.color = hintColor;
                Widgets.Label(new Rect(inner.x, inner.y + 46f, inner.width, 26f), hint);
                GUI.color = Color.white;

                string costStr = ComputeCostSummary(selectedRoom, selectedKit, buildWalls, selectedWallStuff, selectedFurnStuff, selectedMetalStuff);
                GUI.color = new Color(0.85f, 0.85f, 0.85f);
                Widgets.Label(new Rect(inner.x, inner.y + 74f, inner.width, 26f), costStr);
                GUI.color = Color.white;
                Text.Font = GameFont.Small;
            });
        }

        public override IEnumerable<FloatMenuOption> RightClickFloatMenuOptions
        {
            get
            {
                yield return new FloatMenuOption("TMM_RoomBP_ConfigureBtn".Translate(), delegate
                {
                    Find.WindowStack.Add(new Dialog_RoomBlueprintConfig());
                });
                int undoable = CountUndoable(Map);
                if (undoable > 0)
                {
                    yield return new FloatMenuOption("TMM_RoomBP_UndoBtn".Translate(undoable), delegate
                    {
                        UndoLastPlacement(Map);
                    });
                }
            }
        }

        private void HandleRotation()
        {
            if (KeyBindingDefOf.Designator_RotateLeft.KeyDownEvent)
            {
                placingRot.Rotate(RotationDirection.Counterclockwise);
                SoundDefOf.DragSlider.PlayOneShotOnCamera();
            }
            if (KeyBindingDefOf.Designator_RotateRight.KeyDownEvent)
            {
                placingRot.Rotate(RotationDirection.Clockwise);
                SoundDefOf.DragSlider.PlayOneShotOnCamera();
            }
        }
    }

    public sealed class Dialog_RoomBlueprintConfig : Window
    {
        public override Vector2 InitialSize
        {
            get { return new Vector2(470f, 470f); }
        }

        public Dialog_RoomBlueprintConfig()
        {
            doCloseX = true;
            closeOnClickedOutside = true;
            absorbInputAroundWindow = false;
            draggable = true;
        }

        public override void DoWindowContents(Rect inRect)
        {
            Designator_RoomBlueprints.EnsureDefaultStuffs();
            Map map = Find.CurrentMap;

            Text.Font = GameFont.Medium;
            Widgets.Label(new Rect(0f, 0f, inRect.width - 30f, 28f), "TMM_RoomBP_ConfigTitle".Translate());
            Text.Font = GameFont.Small;

            // 5 комнат в 2 ряда кнопок
            float y = 34f;
            float btnW = (inRect.width - 12f) / 3f;
            RoomBlueprintType[] roomOrder = new[]
            {
                RoomBlueprintType.Kitchen, RoomBlueprintType.Workshop, RoomBlueprintType.Bedroom,
                RoomBlueprintType.Dormitory, RoomBlueprintType.Medbay
            };
            for (int i = 0; i < roomOrder.Length; i++)
            {
                RoomBlueprintType rt = roomOrder[i];
                int row = i / 3;
                int col = i % 3;
                Rect rBtn = new Rect(col * (btnW + 6f), y + row * 28f, btnW, 24f);
                bool sel = Designator_RoomBlueprints.SelectedRoom == rt;
                if (sel) Widgets.DrawBoxSolid(rBtn, new Color(0.24f, 0.34f, 0.48f, 0.85f));
                if (Widgets.ButtonText(rBtn, Designator_RoomBlueprints.GetTemplate(rt).LabelKey.Translate(), !sel, true, true))
                {
                    Designator_RoomBlueprints.SelectedRoom = rt;
                    Designator_RoomBlueprints.EnsureDefaultStuffs();
                }
            }
            y += 62f;

            // Комплектация + подсказка о качестве
            Widgets.Label(new Rect(0f, y, 110f, 24f), "TMM_RoomBP_KitLabel".Translate());
            if (Widgets.RadioButtonLabeled(new Rect(115f, y, 130f, 24f), "TMM_RoomBP_KitSimple".Translate(), Designator_RoomBlueprints.SelectedKit == RoomBlueprintKit.Simple))
            {
                Designator_RoomBlueprints.SelectedKit = RoomBlueprintKit.Simple;
                Designator_RoomBlueprints.EnsureDefaultStuffs();
            }
            if (Widgets.RadioButtonLabeled(new Rect(255f, y, 160f, 24f), "TMM_RoomBP_KitStandard".Translate(), Designator_RoomBlueprints.SelectedKit == RoomBlueprintKit.Standard))
            {
                Designator_RoomBlueprints.SelectedKit = RoomBlueprintKit.Standard;
                Designator_RoomBlueprints.EnsureDefaultStuffs();
            }
            y += 24f;

            Text.Font = GameFont.Tiny;
            GUI.color = new Color(0.75f, 0.78f, 0.82f);
            Widgets.Label(new Rect(0f, y, inRect.width, 18f), "TMM_RoomBP_KitQualityHint".Translate());
            GUI.color = Color.white;
            Text.Font = GameFont.Small;
            y += 24f;

            // Режим без стен
            bool noWalls = !Designator_RoomBlueprints.BuildWalls;
            Widgets.CheckboxLabeled(new Rect(0f, y, inRect.width, 24f), "TMM_RoomBP_BuildWalls".Translate(), ref noWalls);
            Designator_RoomBlueprints.BuildWalls = !noWalls;
            y += 28f;

            // Селекторы материалов (стены скрыты при noWalls)
            if (Designator_RoomBlueprints.BuildWalls)
            {
                Widgets.Label(new Rect(0f, y, 170f, 24f), "TMM_RoomBP_WallStuff".Translate());
                string wallLabel = Designator_RoomBlueprints.FormatStuffLabelWithCount(map, Designator_RoomBlueprints.SelectedWallStuff);
                if (Widgets.ButtonText(new Rect(176f, y, inRect.width - 176f, 24f), wallLabel))
                {
                    var opts = new List<FloatMenuOption>();
                    List<ThingDef> stuffs = Designator_RoomBlueprints.SortStuffsByAvailability(map, Designator_RoomBlueprints.GetValidWallStuffs());
                    for (int i = 0; i < stuffs.Count; i++)
                    {
                        ThingDef s = stuffs[i];
                        opts.Add(new FloatMenuOption(Designator_RoomBlueprints.FormatStuffLabelWithCount(map, s), delegate { Designator_RoomBlueprints.SelectedWallStuff = s; }));
                    }
                    if (opts.Count > 0) Find.WindowStack.Add(new FloatMenu(opts));
                }
                y += 28f;
            }

            Widgets.Label(new Rect(0f, y, 170f, 24f), "TMM_RoomBP_FurnStuff".Translate());
            string furnLabel = Designator_RoomBlueprints.FormatStuffLabelWithCount(map, Designator_RoomBlueprints.SelectedFurnStuff);
            if (Widgets.ButtonText(new Rect(176f, y, inRect.width - 176f, 24f), furnLabel))
            {
                var opts = new List<FloatMenuOption>();
                List<ThingDef> stuffs = Designator_RoomBlueprints.SortStuffsByAvailability(map, Designator_RoomBlueprints.GetValidFurnitureStuffs(Designator_RoomBlueprints.SelectedRoom, Designator_RoomBlueprints.SelectedKit));
                for (int i = 0; i < stuffs.Count; i++)
                {
                    ThingDef s = stuffs[i];
                    opts.Add(new FloatMenuOption(Designator_RoomBlueprints.FormatStuffLabelWithCount(map, s), delegate { Designator_RoomBlueprints.SelectedFurnStuff = s; }));
                }
                if (opts.Count > 0) Find.WindowStack.Add(new FloatMenu(opts));
            }
            y += 28f;

            if (Designator_RoomBlueprints.NeedsMetalGroupSelector(Designator_RoomBlueprints.SelectedRoom, Designator_RoomBlueprints.SelectedKit, Designator_RoomBlueprints.SelectedFurnStuff))
            {
                Widgets.Label(new Rect(0f, y, 170f, 24f), "TMM_RoomBP_MetalStuff".Translate());
                string metalLabel = Designator_RoomBlueprints.FormatStuffLabelWithCount(map, Designator_RoomBlueprints.SelectedMetalStuff);
                if (Widgets.ButtonText(new Rect(176f, y, inRect.width - 176f, 24f), metalLabel))
                {
                    var opts = new List<FloatMenuOption>();
                    List<ThingDef> stuffs = Designator_RoomBlueprints.SortStuffsByAvailability(map, Designator_RoomBlueprints.GetValidMetalStuffs(Designator_RoomBlueprints.SelectedRoom, Designator_RoomBlueprints.SelectedKit));
                    for (int i = 0; i < stuffs.Count; i++)
                    {
                        ThingDef s = stuffs[i];
                        opts.Add(new FloatMenuOption(Designator_RoomBlueprints.FormatStuffLabelWithCount(map, s), delegate { Designator_RoomBlueprints.SelectedMetalStuff = s; }));
                    }
                    if (opts.Count > 0) Find.WindowStack.Add(new FloatMenu(opts));
                }
                y += 28f;
            }

            // Расход ресурсов с цветовой индикацией
            y += 4f;
            Widgets.Label(new Rect(0f, y, inRect.width, 20f), "TMM_RoomBP_CostHeader".Translate());
            y += 22f;
            List<Designator_RoomBlueprints.ResourceCostRow> rows = Designator_RoomBlueprints.ComputeCostBreakdown(
                map,
                Designator_RoomBlueprints.SelectedRoom,
                Designator_RoomBlueprints.SelectedKit,
                Designator_RoomBlueprints.BuildWalls,
                Designator_RoomBlueprints.SelectedWallStuff,
                Designator_RoomBlueprints.SelectedFurnStuff,
                Designator_RoomBlueprints.SelectedMetalStuff);

            Text.Font = GameFont.Tiny;
            float rx = 0f;
            for (int i = 0; i < rows.Count; i++)
            {
                Designator_RoomBlueprints.ResourceCostRow row = rows[i];
                string token = row.Available >= row.Needed
                    ? string.Format("{0} {1}/{2}", row.Def.LabelCap, row.Needed, row.Available)
                    : string.Format("{0} {1}/{2} (!)", row.Def.LabelCap, row.Needed, row.Available);
                float tw = Text.CalcSize(token).x + 14f;
                if (rx + tw > inRect.width && rx > 0f)
                {
                    rx = 0f;
                    y += 18f;
                }
                GUI.color = row.Available >= row.Needed
                    ? Color.white
                    : (row.Available > 0 ? new Color(1f, 0.85f, 0.35f) : new Color(1f, 0.48f, 0.48f));
                Widgets.Label(new Rect(rx, y, tw, 18f), token);
                GUI.color = Color.white;
                rx += tw;
            }
            y += 22f;

            if (Designator_RoomBlueprints.SelectedRoom == RoomBlueprintType.Medbay)
            {
                GUI.color = new Color(0.75f, 0.88f, 1f);
                string medNote = (Designator_RoomBlueprints.SelectedKit == RoomBlueprintKit.Simple
                    ? "TMM_RoomBP_MedbaySimpleNote"
                    : "TMM_RoomBP_MedbayStdNote").Translate();
                Widgets.Label(new Rect(0f, y, inRect.width, 28f), medNote);
                GUI.color = Color.white;
            }
            Text.Font = GameFont.Small;

            float bottomBtnY = inRect.height - 30f;
            int undoable = Designator_RoomBlueprints.CountUndoable(map);
            if (undoable > 0 && Widgets.ButtonText(new Rect(0f, bottomBtnY, 190f, 28f), "TMM_RoomBP_UndoLastBtn".Translate(undoable)))
            {
                int removed = Designator_RoomBlueprints.UndoLastPlacement(map);
                if (removed > 0) Messages.Message("TMM_RoomBP_UndoneMsg".Translate(removed), MessageTypeDefOf.NeutralEvent, false);
            }

            if (Widgets.ButtonText(new Rect(inRect.width - 150f, bottomBtnY, 150f, 28f), "TMM_RoomBP_PlaceBtn".Translate()))
            {
                Close();
            }
        }
    }
}
