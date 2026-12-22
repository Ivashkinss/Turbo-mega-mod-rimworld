using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using RimWorld;
using TurboMegaMod;
using UnityEngine;
using Verse;

[StaticConstructorOnStartup]
public static class RoomFurnitureProbeLoad
{
    static RoomFurnitureProbeLoad()
    {
        if (Environment.GetCommandLineArgs().Contains("-tmm-room-furniture-reload"))
            LongEventHandler.ExecuteWhenFinished(() => GameDataSaveLoader.LoadGame("TMM-RoomFurniture"));
    }
}

public sealed class RoomFurnitureProbe : MapComponent
{
    private static readonly Dictionary<string, string> Rooms = new Dictionary<string, string>
    {
        { "TMM_RoomSquadStool", "TMM_RoomBarracks" },
        { "TMM_RoomSupplyLocker", "TMM_RoomBarracks" },
        { "TMM_RoomDutyBoard", "TMM_RoomBarracks" },
        { "TMM_RoomDutyLamp", "TMM_RoomBarracks" },
        { "TMM_RoomLoungeSofa", "TMM_RoomLiving" },
        { "TMM_RoomCoffeeTable", "TMM_RoomLiving" },
        { "TMM_RoomWovenRug", "TMM_RoomLiving" },
        { "TMM_RoomDisplayCabinet", "TMM_RoomLiving" },
        { "TMM_RoomAmberFloorLamp", "TMM_RoomLiving" },
        { "TMM_RoomBedsideTable", "TMM_RoomBedroom" },
        { "TMM_RoomClothingChest", "TMM_RoomBedroom" },
        { "TMM_RoomLandscapePanel", "TMM_RoomBedroom" },
        { "TMM_RoomVanityMirror", "TMM_RoomBedroom" },
        { "TMM_RoomReadingLamp", "TMM_RoomBedroom" }
    };
    private readonly List<string> checks = new List<string>();
    private readonly bool reload = Environment.GetCommandLineArgs().Contains("-tmm-room-furniture-reload");
    private readonly bool fresh = Environment.GetCommandLineArgs().Contains("-tmm-room-furniture-fresh");
    private Building_Bed linkedBed;
    private int age;
    private bool finished;

    public RoomFurnitureProbe(Map map) : base(map) { }

    public override void ExposeData()
    {
        Scribe_References.Look(ref linkedBed, "furnitureTestBed");
    }

    public override void MapComponentTick()
    {
        if (finished || (!fresh && !reload) || map != Find.CurrentMap) return;
        try
        {
            age++;
            if (age == 10)
            {
                Find.TickManager.CurTimeSpeed = TimeSpeed.Ultrafast;
                CheckGroups();
                if (fresh) SpawnCatalog();
            }
            if (age != 520) return;
            foreach (string defName in Rooms.Keys) CheckVisual(Spawned(defName));
            CheckEffects();
            if (fresh)
            {
                GameDataSaveLoader.SaveGame("TMM-RoomFurniture");
                Check(File.Exists(GenFilePaths.FilePathForSavedGame("TMM-RoomFurniture")), "Furniture test save written");
            }
            Report(null);
        }
        catch (Exception ex) { Report(ex.ToString()); }
    }

    private void CheckGroups()
    {
        var visible = new Dictionary<string, HashSet<BuildableDef>>();
        var labels = reload ? new[] { "barracks", "living room", "bedroom" } :
            new[] { "Казарма", "Гостиная", "Спальня" };
        var order = new[] { "TMM_RoomBarracks", "TMM_RoomLiving", "TMM_RoomBedroom" };
        for (int i = 0; i < order.Length; i++)
        {
            string key = order[i];
            var category = DefDatabase<DesignationCategoryDef>.GetNamed(key);
            visible[key] = new HashSet<BuildableDef>(category.AllResolvedDesignators
                .OfType<Designator_Build>().Select(d => d.PlacingDef));
            Check(string.Equals(category.label, labels[i], StringComparison.OrdinalIgnoreCase),
                "Localized room category " + key + ": " + category.label);
        }

        foreach (var item in Rooms)
        {
            var def = DefDatabase<ThingDef>.GetNamed(item.Key);
            Check(def.designationCategory.defName == item.Value && visible[item.Value].Contains(def),
                "Architect build entry " + item.Key + " in " + item.Value);
        }

        foreach (string oldItem in new[] { "TMM_BarracksFootlocker", "TMM_BarracksBench", "TMM_BarracksWeaponRack" })
            Check(visible["TMM_RoomBarracks"].Contains(DefDatabase<ThingDef>.GetNamed(oldItem)), "Original barracks item grouped " + oldItem);
        foreach (string oldItem in new[] { "TMM_OfficerNightstand", "TMM_OfficerWardrobe" })
            Check(visible["TMM_RoomBedroom"].Contains(DefDatabase<ThingDef>.GetNamed(oldItem)), "Original bedroom item grouped " + oldItem);
    }

    private void SpawnCatalog()
    {
        map.fogGrid.ClearAllFog();
        IntVec3 origin = map.Center - new IntVec3(14, 0, 10);
        var area = new CellRect(origin.x - 4, origin.z - 4, 30, 25);
        foreach (IntVec3 cell in area)
        {
            foreach (Thing thing in cell.GetThingList(map).ToArray())
                if (!(thing is Pawn) && thing.def.destroyable)
                    thing.Destroy(DestroyMode.Vanish);
            map.terrainGrid.SetTerrain(cell, TerrainDefOf.Soil);
        }

        int index = 0;
        foreach (string id in Rooms.Keys)
        {
            ThingDef def = DefDatabase<ThingDef>.GetNamed(id);
            IntVec3 cell = origin + new IntVec3(index % 5 * 5, 0, index / 5 * 6);
            if (id == "TMM_RoomBedsideTable")
            {
                linkedBed = (Building_Bed)Spawn(ThingDefOf.Bed, cell, Rot4.North);
                cell = linkedBed.GetSleepingSlotPos(0) + IntVec3.East;
            }
            var thing = Spawn(def, cell, def.rotatable ? Rot4.South : Rot4.North);
            if (thing.GetComp<CompGlower>() != null)
                Spawn(DefDatabase<ThingDef>.GetNamed("VanometricPowerCell"), cell + IntVec3.West, Rot4.North);
            index++;
        }
    }

    private Building Spawn(ThingDef def, IntVec3 cell, Rot4 rot)
    {
        var building = (Building)ThingMaker.MakeThing(def, def.MadeFromStuff ? GenStuff.DefaultStuffFor(def) : null);
        building.SetFaction(Faction.OfPlayer);
        GenSpawn.Spawn(building, cell, map, rot);
        return building;
    }

    private Building Spawned(string defName)
    {
        var def = DefDatabase<ThingDef>.GetNamed(defName);
        var things = map.listerThings.ThingsOfDef(def);
        Check(things.Count == 1 && things[0].Spawned, (reload ? "Reloaded " : "Spawned ") + defName);
        return (Building)things[0];
    }

    private void CheckVisual(Building furniture)
    {
        bool multi = furniture.def.graphicData.graphicClass == typeof(Graphic_Multi);
        var rotations = multi ? new[] { Rot4.North, Rot4.East, Rot4.South, Rot4.West } : new[] { Rot4.North };
        foreach (Rot4 rot in rotations)
        {
            Material material = furniture.Graphic.MatAt(rot, furniture);
            Check(material != null && material.mainTexture != null && material.mainTexture.width == 256,
                "Loaded furniture texture " + furniture.def.defName + " " + rot);
        }
    }

    private void CheckEffects()
    {
        var stool = Spawned("TMM_RoomSquadStool");
        var sofa = Spawned("TMM_RoomLoungeSofa");
        Check(stool.def.building.isSittable && sofa.def.building.isSittable &&
            sofa.GetStatValue(StatDefOf.Comfort) > stool.GetStatValue(StatDefOf.Comfort), "Comfort seating");
        Check(Spawned("TMM_RoomCoffeeTable").def.surfaceType == SurfaceType.Eat, "Coffee table is an eating surface");
        var rug = Spawned("TMM_RoomWovenRug");
        Check(rug.def.passability == Traversability.Standable && rug.GetStatValue(StatDefOf.Beauty) > 0f, "Walkable decorative rug");

        var cabinet = (Building_Storage)Spawned("TMM_RoomSupplyLocker");
        var chest = (Building_Storage)Spawned("TMM_RoomClothingChest");
        var parka = DefDatabase<ThingDef>.GetNamed("Apparel_Parka");
        Check(cabinet.def.building.maxItemsInCell == 2 && cabinet.GetStoreSettings().filter.Allows(ThingDefOf.MedicineIndustrial) &&
            cabinet.GetStoreSettings().filter.Allows(parka), "Supply cabinet filters");
        Check(chest.def.building.maxItemsInCell == 2 && chest.GetStoreSettings().filter.Allows(parka) &&
            !chest.GetStoreSettings().filter.Allows(ThingDefOf.MedicineIndustrial), "Clothing-only storage");

        foreach (string lamp in new[] { "TMM_RoomDutyLamp", "TMM_RoomAmberFloorLamp", "TMM_RoomReadingLamp" })
        {
            Building building = Spawned(lamp);
            Check(building.GetComp<CompGlower>() != null && building.GetComp<CompPowerTrader>().PowerOn,
                "Powered light " + lamp);
        }

        var table = Spawned("TMM_RoomBedsideTable");
        Check(linkedBed != null && linkedBed.GetComp<CompAffectedByFacilities>().LinkedFacilitiesListForReading.Contains(table),
            "Bedside comfort facility linked");
    }

    private void Check(bool ok, string detail)
    {
        if (!ok) throw new InvalidOperationException(detail);
        checks.Add(detail);
    }

    private void Report(string issue)
    {
        finished = true;
        string data = "{\"passed\":" + (issue == null ? "true" : "false") +
            ",\"checks\":[\"" + string.Join("\",\"", checks.ToArray()) + "\"],\"errors\":[" +
            (issue == null ? "" : "\"" + issue.Replace("\\", "/").Replace("\"", "'")
                .Replace("\r", "").Replace("\n", " ") + "\"") + "]}";
        string name = reload ? "RoomFurnitureReloadProbe.json" : "RoomFurnitureFreshProbe.json";
        File.WriteAllText(Path.Combine(GenFilePaths.SaveDataFolderPath, name), data);
    }
}
