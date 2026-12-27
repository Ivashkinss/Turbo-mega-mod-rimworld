using System;
using System.Collections.Generic;
using RimWorld;
using Verse;

namespace TurboMegaMod
{
    public static class GearCraftUtility
    {
        public const int MaxBenchBills = 15;

        public sealed class GearPreset
        {
            public readonly string Key;
            public readonly string[] DefNames;

            public GearPreset(string key, params string[] defNames)
            {
                Key = key;
                DefNames = defNames;
            }

            public List<ThingDef> ResolveDefs()
            {
                var list = new List<ThingDef>();
                if (DefNames == null) return list;
                for (int i = 0; i < DefNames.Length; i++)
                {
                    ThingDef d = DefDatabase<ThingDef>.GetNamedSilentFail(DefNames[i]);
                    if (d != null && !list.Contains(d))
                        list.Add(d);
                }
                return list;
            }
        }

        public static readonly GearPreset[] Presets = new[]
        {
            new GearPreset("TMM.GearUx.PresetAssault",
                "TMM_Apparel_CombatShirt", "TMM_Apparel_CombatTrousers", "TMM_Apparel_PlateCarrier", "TMM_Apparel_TacticalFastHelmet", "TMM_Gun_SCAR_Heavy"),
            new GearPreset("TMM.GearUx.PresetSniper",
                "TMM_Apparel_CombatShirt", "TMM_Apparel_RipstopDesertPants", "TMM_Apparel_TacticalSoftshell", "TMM_Apparel_SpecialForcesBeret", "TMM_Gun_AWM_Sniper"),
            new GearPreset("TMM.GearUx.PresetEod",
                "TMM_Apparel_MilitaryTunic", "TMM_Apparel_GorkaMountainPants", "TMM_Apparel_HeavyEodArmor", "TMM_Apparel_AltynAssaultHelmet", "TMM_Backpack_SapperPack", "TMM_Gun_M249_SAW"),
            new GearPreset("TMM.GearUx.PresetOfficer",
                "TMM_Apparel_MilitaryTunic", "TMM_Apparel_OfficerBreeches", "TMM_Apparel_OfficerGreatcoat", "TMM_Apparel_OfficerPeakedCap", "TMM_Gun_VSS_Vintorez"),
            new GearPreset("TMM.GearUx.PresetMedic",
                "TMM_Apparel_MilitaryTunic", "TMM_Apparel_CargoPants", "TMM_Apparel_PasgtKevlarHelmet", "TMM_Backpack_MedicPack", "TMM_Gun_FN_P90_PDW")
        };

        private static Dictionary<ThingDef, List<RecipeDef>> recipesByProduct;

        private static List<RecipeDef> RecipesFor(ThingDef def)
        {
            if (def == null) return null;
            if (recipesByProduct == null)
            {
                recipesByProduct = new Dictionary<ThingDef, List<RecipeDef>>();
                List<RecipeDef> all = DefDatabase<RecipeDef>.AllDefsListForReading;
                for (int i = 0; i < all.Count; i++)
                {
                    RecipeDef r = all[i];
                    if (r == null) continue;
                    ThingDef prod = r.ProducedThingDef;
                    if (prod == null) continue;
                    List<RecipeDef> list;
                    if (!recipesByProduct.TryGetValue(prod, out list))
                    {
                        list = new List<RecipeDef>();
                        recipesByProduct[prod] = list;
                    }
                    list.Add(r);
                }
            }
            List<RecipeDef> found;
            return recipesByProduct.TryGetValue(def, out found) ? found : null;
        }

        public static int CountInColonyStock(Map map, ThingDef def)
        {
            if (map == null || map.listerThings == null || def == null) return 0;
            List<Thing> things = map.listerThings.ThingsOfDef(def);
            if (things == null || things.Count == 0) return 0;
            int total = 0;
            for (int i = 0; i < things.Count; i++)
            {
                Thing t = things[i];
                if (t == null || t.Destroyed || !t.Spawned || t.IsForbidden(Faction.OfPlayer)) continue;
                total += t.stackCount;
            }
            return total;
        }

        public static HashSet<ThingDef> BuildInStockSet(Map map)
        {
            var result = new HashSet<ThingDef>();
            if (map == null || map.listerThings == null) return result;
            List<Thing> all = map.listerThings.AllThings;
            if (all == null) return result;
            Faction player = Faction.OfPlayer;
            for (int i = 0; i < all.Count; i++)
            {
                Thing t = all[i];
                if (t == null || t.Destroyed || !t.Spawned || t.def == null) continue;
                if (t.stackCount <= 0 || t.IsForbidden(player)) continue;
                result.Add(t.def);
            }
            return result;
        }

        public static HashSet<ThingDef> BuildCraftableNowSet(Map map)
        {
            var result = new HashSet<ThingDef>();
            if (map == null || map.listerBuildings == null) return result;
            List<Building> buildings = map.listerBuildings.allBuildingsColonist;
            if (buildings == null) return result;
            for (int i = 0; i < buildings.Count; i++)
            {
                var bench = buildings[i] as Building_WorkTable;
                if (bench == null || bench.Destroyed || !bench.Spawned || bench.BillStack == null) continue;
                if (bench.BillStack.Count >= MaxBenchBills) continue;
                List<RecipeDef> recipes = bench.def == null ? null : bench.def.AllRecipes;
                if (recipes == null) continue;
                for (int r = 0; r < recipes.Count; r++)
                {
                    RecipeDef cand = recipes[r];
                    if (cand != null && cand.ProducedThingDef != null && cand.AvailableNow)
                        result.Add(cand.ProducedThingDef);
                }
            }
            return result;
        }

        public static int CountQueuedOnBenches(Map map, ThingDef def)
        {
            if (map == null || map.listerBuildings == null || def == null) return 0;
            List<Building> buildings = map.listerBuildings.allBuildingsColonist;
            int total = 0;
            for (int i = 0; i < buildings.Count; i++)
            {
                var bench = buildings[i] as Building_WorkTable;
                if (bench == null || bench.Destroyed || !bench.Spawned || bench.BillStack == null) continue;
                List<Bill> bills = bench.BillStack.Bills;
                if (bills == null) continue;
                for (int b = 0; b < bills.Count; b++)
                {
                    var prod = bills[b] as Bill_Production;
                    if (prod == null || prod.suspended || prod.recipe == null || prod.recipe.ProducedThingDef != def || !prod.recipe.AvailableNow) continue;
                    if (prod.repeatMode == BillRepeatModeDefOf.RepeatCount)
                    {
                        if (prod.repeatCount > 0) total += prod.repeatCount;
                    }
                    else if (prod.repeatMode == BillRepeatModeDefOf.TargetCount)
                    {
                        if (prod.Map == null) continue;
                        RecipeWorkerCounter counter = prod.recipe.WorkerCounter;
                        if (counter == null || !counter.CanCountProducts(prod)) continue;
                        int current = counter.CountProducts(prod);
                        bool effectivelyPaused = prod.paused;
                        if (prod.pauseWhenSatisfied && current >= prod.targetCount)
                            effectivelyPaused = true;
                        if (current <= prod.unpauseWhenYouHave || !prod.pauseWhenSatisfied)
                            effectivelyPaused = false;
                        if (!effectivelyPaused && current < prod.targetCount)
                            total += prod.targetCount - current;
                    }
                    else if (prod.repeatMode == BillRepeatModeDefOf.Forever)
                    {
                        total += 1;
                    }
                }
            }
            return total;
        }

        public static bool IsSatisfiedForLoadout(Map map, Pawn pawn, ThingDef def)
        {
            if (def == null) return false;
            if (pawn != null && PawnAlreadyHas(pawn, def)) return true;
            if (CountInColonyStock(map, def) > 0) return true;
            return CountQueuedOnBenches(map, def) > 0;
        }

        public static bool PawnAlreadyHas(Pawn pawn, ThingDef def)
        {
            if (pawn == null || def == null) return false;
            if (pawn.apparel != null)
            {
                List<Apparel> worn = pawn.apparel.WornApparel;
                for (int i = 0; i < worn.Count; i++)
                    if (worn[i] != null && worn[i].def == def) return true;
            }
            if (pawn.equipment != null)
            {
                List<ThingWithComps> eq = pawn.equipment.AllEquipmentListForReading;
                for (int i = 0; i < eq.Count; i++)
                    if (eq[i] != null && eq[i].def == def) return true;
            }
            if (pawn.inventory != null && pawn.inventory.innerContainer != null)
            {
                ThingOwner<Thing> inv = pawn.inventory.innerContainer;
                for (int i = 0; i < inv.Count; i++)
                    if (inv[i] != null && inv[i].def == def) return true;
            }
            return false;
        }

        private static bool RecipeResearchMet(RecipeDef recipe)
        {
            if (recipe == null) return false;
            if (recipe.researchPrerequisite != null && !recipe.researchPrerequisite.IsFinished) return false;
            if (recipe.researchPrerequisites != null)
            {
                for (int i = 0; i < recipe.researchPrerequisites.Count; i++)
                {
                    ResearchProjectDef rp = recipe.researchPrerequisites[i];
                    if (rp != null && !rp.IsFinished) return false;
                }
            }
            return true;
        }

        public static bool IsResearchedForCraft(ThingDef def)
        {
            if (def == null) return false;
            List<RecipeDef> list = RecipesFor(def);
            if (list != null)
            {
                for (int i = 0; i < list.Count; i++)
                    if (RecipeResearchMet(list[i])) return true;
            }
            if (def.recipeMaker != null)
            {
                if (def.recipeMaker.researchPrerequisite != null && !def.recipeMaker.researchPrerequisite.IsFinished) return false;
                if (def.recipeMaker.researchPrerequisites != null)
                {
                    for (int i = 0; i < def.recipeMaker.researchPrerequisites.Count; i++)
                    {
                        ResearchProjectDef rp = def.recipeMaker.researchPrerequisites[i];
                        if (rp != null && !rp.IsFinished) return false;
                    }
                }
                return true;
            }
            return false;
        }

        public static Building_WorkTable FindWorkbenchFor(Map map, ThingDef def, out RecipeDef recipe)
        {
            recipe = null;
            if (map == null || map.listerBuildings == null || def == null) return null;
            List<Building> buildings = map.listerBuildings.allBuildingsColonist;
            for (int i = 0; i < buildings.Count; i++)
            {
                var bench = buildings[i] as Building_WorkTable;
                if (bench == null || bench.Destroyed || !bench.Spawned || bench.BillStack == null) continue;
                if (bench.BillStack.Count >= MaxBenchBills) continue;
                List<RecipeDef> recipes = bench.def == null ? null : bench.def.AllRecipes;
                if (recipes == null) continue;
                for (int r = 0; r < recipes.Count; r++)
                {
                    RecipeDef cand = recipes[r];
                    if (cand != null && cand.ProducedThingDef == def && cand.AvailableNow)
                    {
                        recipe = cand;
                        return bench;
                    }
                }
            }
            return null;
        }

        public static bool IsCraftableNow(Map map, ThingDef def)
        {
            RecipeDef unused;
            return FindWorkbenchFor(map, def, out unused) != null;
        }

        public static bool TryQueueCraftBill(Map map, ThingDef def, int count, out Building_WorkTable bench)
        {
            bench = null;
            if (map == null || def == null || count <= 0) return false;
            RecipeDef recipe;
            bench = FindWorkbenchFor(map, def, out recipe);
            if (bench == null || recipe == null) return false;
            var bill = BillUtility.MakeNewBill(recipe) as Bill_Production;
            if (bill == null) return false;
            bill.repeatMode = BillRepeatModeDefOf.RepeatCount;
            bill.repeatCount = count;
            bench.BillStack.AddBill(bill);
            return true;
        }

        public static void QueueMissingLoadoutBills(Map map, Pawn pawn, IEnumerable<ThingDef> defs,
            out int queued, out int alreadyAvailable, out int unavailable)
        {
            queued = 0;
            alreadyAvailable = 0;
            unavailable = 0;
            if (defs == null) return;
            var seen = new HashSet<ThingDef>();
            foreach (ThingDef def in defs)
            {
                if (def == null || !seen.Add(def)) continue;
                if (IsSatisfiedForLoadout(map, pawn, def))
                {
                    alreadyAvailable++;
                    continue;
                }
                Building_WorkTable bench;
                if (TryQueueCraftBill(map, def, 1, out bench))
                    queued++;
                else
                    unavailable++;
            }
        }

        public static void QueueMissingLoadoutSlots(Map map, Pawn pawn, IEnumerable<IEnumerable<ThingDef>> slotGroups,
            BodyDef body, out int queued, out int alreadyAvailable, out int unavailable)
        {
            queued = 0;
            alreadyAvailable = 0;
            unavailable = 0;
            if (slotGroups == null) return;

            var chosenApparel = new List<ThingDef>();
            foreach (IEnumerable<ThingDef> group in slotGroups)
            {
                if (group == null) continue;
                var candidates = new List<ThingDef>();
                var seen = new HashSet<ThingDef>();
                foreach (ThingDef d in group)
                {
                    if (d != null && seen.Add(d))
                        candidates.Add(d);
                }
                if (candidates.Count == 0) continue;

                bool isApparelGroup = candidates[0].IsApparel;
                if (isApparelGroup && body != null && chosenApparel.Count > 0)
                {
                    var compatible = new List<ThingDef>();
                    for (int i = 0; i < candidates.Count; i++)
                    {
                        ThingDef cand = candidates[i];
                        bool ok = true;
                        for (int j = 0; j < chosenApparel.Count; j++)
                        {
                            if (!ApparelUtility.CanWearTogether(cand, chosenApparel[j], body))
                            {
                                ok = false;
                                break;
                            }
                        }
                        if (ok) compatible.Add(cand);
                    }
                    candidates = compatible;
                    if (candidates.Count == 0) continue;
                }

                ThingDef satisfied = null;
                for (int i = 0; i < candidates.Count; i++)
                {
                    if (IsSatisfiedForLoadout(map, pawn, candidates[i]))
                    {
                        satisfied = candidates[i];
                        break;
                    }
                }
                if (satisfied != null)
                {
                    alreadyAvailable++;
                    if (satisfied.IsApparel) chosenApparel.Add(satisfied);
                    continue;
                }

                ThingDef crafted = null;
                for (int i = 0; i < candidates.Count; i++)
                {
                    Building_WorkTable bench;
                    if (TryQueueCraftBill(map, candidates[i], 1, out bench))
                    {
                        crafted = candidates[i];
                        break;
                    }
                }
                if (crafted != null)
                {
                    queued++;
                    if (crafted.IsApparel) chosenApparel.Add(crafted);
                }
                else
                {
                    unavailable++;
                    if (candidates[0].IsApparel) chosenApparel.Add(candidates[0]);
                }
            }
        }
    }
}
