using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using RimWorld;
using TurboMegaMod;
using Verse;

[StaticConstructorOnStartup]
public static class NuclearReactorProbeLoad
{
    static NuclearReactorProbeLoad()
    {
        if (Environment.GetCommandLineArgs().Contains("-tmm-reactor-reload"))
            LongEventHandler.ExecuteWhenFinished(() => GameDataSaveLoader.LoadGame("TMM-Reactor"));
    }
}

public sealed class NuclearReactorProbe : MapComponent
{
    private readonly List<string> checks = new List<string>();
    private readonly bool reload = Environment.GetCommandLineArgs().Contains("-tmm-reactor-reload");
    private readonly bool fresh = Environment.GetCommandLineArgs().Contains("-tmm-reactor-fresh");
    private Building reactor;
    private Zone_Stockpile stock;
    private int thirdQuestId;
    private int age;
    private bool finished;

    public NuclearReactorProbe(Map map) : base(map) { }

    public override void ExposeData()
    {
        Scribe_References.Look(ref reactor, "reactor");
        Scribe_References.Look(ref stock, "stock");
        Scribe_Values.Look(ref thirdQuestId, "thirdQuestId");
    }

    public override void MapComponentTick()
    {
        if (finished || (!fresh && !reload)) return;
        try
        {
            age++;
            if (age == 10)
            {
                Find.TickManager.CurTimeSpeed = TimeSpeed.Ultrafast;
                if (fresh) SetUpConstruction();
            }

            if (age != 520) return;
            CompPowerPlant_Reactor plant = reactor.GetComp<CompPowerPlant_Reactor>();
            Check(plant != null && plant.PowerOn, "Generator operating");
            if (reload)
            {
                Check(plant.Level == 2 && plant.RatedOutput == 25200 && plant.PowerOutput == 25200f,
                    "Tier and 25200 W restored after reload");
                Check(plant.UpgradeQuest != null && plant.UpgradeQuest.id == thirdQuestId &&
                    plant.UpgradeQuest.State == QuestState.Ongoing, "Same accepted upgrade restored");
                Check(Find.QuestManager.QuestsListForReading.Count(q => q.id == thirdQuestId) == 1,
                    "Reload did not duplicate the active quest");
                Complete(plant, 36000, ThingDefOf.Gold, 60, ThingDefOf.ComponentSpacer, 10);
                Check(plant.Level == 3 && plant.UpgradeQuest == null, "All three upgrades finished");
            }
            else
            {
                Check(plant.Level == 0 && plant.RatedOutput == 10800 && plant.PowerOutput == 10800f,
                    "Base output is 10800 W");
                Accept(plant);
                Check(!plant.TryInstallUpgrade() && plant.Level == 0, "Insufficient supplies do not advance upgrade");
                Complete(plant, 18000, ThingDefOf.Steel, 160, ThingDefOf.ComponentIndustrial, 10);
                Accept(plant);
                Complete(plant, 25200, ThingDefOf.Plasteel, 120, ThingDefOf.ComponentSpacer, 5);
                Accept(plant);
                thirdQuestId = plant.UpgradeQuest.id;
                GameDataSaveLoader.SaveGame("TMM-Reactor");
                Check(File.Exists(GenFilePaths.FilePathForSavedGame("TMM-Reactor")), "Mid-chain save written");
            }
            Report(null);
        }
        catch (Exception ex) { Report(ex.ToString()); }
    }

    private AcceptanceReport Plan(ThingDef def, IntVec3 cell)
    {
        return GenConstruct.CanPlaceBlueprintAt(def, cell, Rot4.North, map, false);
    }

    private void SetUpConstruction()
    {
        map.fogGrid.ClearAllFog();
        ThingDef def = DefDatabase<ThingDef>.GetNamed("TMM_NuclearReactor");
        IntVec3 first = map.Center - new IntVec3(14, 0, 0);
        IntVec3 second = first + new IntVec3(0, 0, 9);
        Clear(CellRect.CenteredOn(first, 3));
        Clear(CellRect.CenteredOn(second, 3));

        Check(Plan(def, first).Accepted && Plan(def, second).Accepted, "First reactor may be placed");
        Thing blueprint = GenConstruct.PlaceBlueprintForBuild(def, first, map, Rot4.North,
            Faction.OfPlayer, null, null, null, false);
        Check(blueprint != null && blueprint.Spawned && !Plan(def, second).Accepted,
            "Blueprint blocks a second reactor");
        blueprint.Destroy(DestroyMode.Cancel);

        var frame = (Frame)ThingMaker.MakeThing(def.frameDef);
        frame.SetFaction(Faction.OfPlayer);
        GenSpawn.Spawn(frame, first, map, Rot4.North);
        Check(!Plan(def, second).Accepted, "Unfinished frame blocks a second reactor");
        frame.Destroy(DestroyMode.Cancel);

        reactor = (Building)ThingMaker.MakeThing(def);
        reactor.SetFaction(Faction.OfPlayer);
        GenSpawn.Spawn(reactor, first, map, Rot4.North);
        Check(!Plan(def, second).Accepted, "Existing reactor blocks a second reactor");
        Check(reactor.Graphic != null && reactor.Graphic.MatSingle != null &&
            reactor.Graphic.MatSingle.mainTexture != null && reactor.Graphic.MatSingle.mainTexture.width == 384,
            "Reactor texture loaded");

        var duplicate = (Frame)ThingMaker.MakeThing(def.frameDef);
        duplicate.SetFaction(Faction.OfPlayer);
        GenSpawn.Spawn(duplicate, second, map, Rot4.North);
        duplicate.CompleteConstruction(map.mapPawns.FreeColonistsSpawned.First());
        Check(duplicate.Spawned && map.listerThings.ThingsOfDef(def).Count == 1,
            "Construction recheck rejects an existing duplicate frame");
        duplicate.Destroy(DestroyMode.Cancel);

        stock = new Zone_Stockpile(StorageSettingsPreset.DefaultStockpile, map.zoneManager);
        map.zoneManager.RegisterZone(stock);
        CellRect stockArea = CellRect.CenteredOn(first - new IntVec3(8, 0, 0), 2);
        Clear(stockArea);
        foreach (IntVec3 cell in stockArea) stock.AddCell(cell);
    }

    private void Clear(CellRect area)
    {
        foreach (IntVec3 cell in area)
        {
            foreach (Thing thing in cell.GetThingList(map).ToArray())
                if (!(thing is Pawn) && thing.def.destroyable)
                    thing.Destroy(DestroyMode.Vanish);
            map.terrainGrid.SetTerrain(cell, TerrainDefOf.Soil);
        }
    }

    private void Accept(CompPowerPlant_Reactor plant)
    {
        Quest entry = plant.UpgradeQuest;
        Check(entry != null && Find.QuestManager.QuestsListForReading.Contains(entry) &&
            entry.State == QuestState.NotYetAccepted, "Upgrade " + (plant.Level + 1) + " offered in Quests");
        Check(Find.LetterStack.LettersListForReading.OfType<ChoiceLetter>().Any(l => l.quest == entry),
            "Upgrade " + (plant.Level + 1) + " letter linked to Quests");
        Check(!plant.TryInstallUpgrade(), "Upgrade " + (plant.Level + 1) + " requires acceptance");
        entry.Accept(null);
        Check(entry.State == QuestState.Ongoing, "Upgrade " + (plant.Level + 1) + " accepted");
    }

    private void Complete(CompPowerPlant_Reactor plant, int output,
        ThingDef material, int amount, ThingDef component, int componentCount)
    {
        AddStock(material, amount);
        AddStock(component, componentCount);
        Quest entry = plant.UpgradeQuest;
        Check(plant.TryInstallUpgrade(), "Materials submitted for " + output + " W");
        Check(entry.State == QuestState.EndedSuccess && plant.RatedOutput == output &&
            plant.PowerOutput == output, "Quest completed and output increased to " + output + " W");
        Check(StoryPayment.CountInColonyStockpiles(map, material) == 0 &&
            StoryPayment.CountInColonyStockpiles(map, component) == 0, "Supplies consumed once for " + output + " W");
    }

    private void AddStock(ThingDef def, int remaining)
    {
        foreach (IntVec3 cell in stock.Cells)
        {
            if (remaining <= 0) return;
            if (cell.GetThingList(map).Any(t => t.def.category == ThingCategory.Item)) continue;
            Thing stack = ThingMaker.MakeThing(def);
            stack.stackCount = Math.Min(remaining, def.stackLimit);
            GenSpawn.Spawn(stack, cell, map);
            stack.SetForbidden(false, false);
            remaining -= stack.stackCount;
        }
        if (remaining > 0) throw new InvalidOperationException("Not enough test stockpile space");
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
        string name = reload ? "ReactorReloadProbe.json" : "ReactorFreshProbe.json";
        File.WriteAllText(Path.Combine(GenFilePaths.SaveDataFolderPath, name), data);
    }
}
