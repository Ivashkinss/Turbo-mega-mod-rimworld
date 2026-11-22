using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using System.Runtime.CompilerServices;
using HarmonyLib;
using RimWorld;
using RimWorld.Planet;
using UnityEngine;
using Verse;
using Verse.AI.Group;

namespace TurboMegaMod
{
    [StaticConstructorOnStartup]
    public static class WorldTrafficInteraction
    {
        private static readonly FieldInfo TraderPawnField = AccessTools.Field(typeof(Pawn_TraderTracker), "pawn"); // CHECK API
        private static readonly HashSet<int> EngagedCaravanIds = new HashSet<int>();
        private static int lastWorldToken;

        private static Texture2D tradeIcon;
        private static Texture2D attackIcon;

        static WorldTrafficInteraction()
        {
            var harmony = new Harmony("colonyproject.integrated.traffic.interaction");

            PatchSafe(harmony,
                AccessTools.Method(typeof(Caravan), "GetGizmos"),
                null,
                new HarmonyMethod(typeof(WorldTrafficInteraction), "Caravan_GetGizmos_Postfix"),
                "Caravan.GetGizmos");

            PatchSafe(harmony,
                AccessTools.PropertyGetter(typeof(Pawn_TraderTracker), "CanTradeNow"), // CHECK API
                new HarmonyMethod(typeof(WorldTrafficInteraction), "TraderTracker_CanTradeNow_Prefix"),
                null,
                "Pawn_TraderTracker.get_CanTradeNow");

            PatchSafe(harmony,
                AccessTools.PropertyGetter(typeof(Pawn_TraderTracker), "Goods"), // CHECK API
                new HarmonyMethod(typeof(WorldTrafficInteraction), "TraderTracker_Goods_Prefix"),
                null,
                "Pawn_TraderTracker.get_Goods");

            PatchSafe(harmony,
                AccessTools.Method(typeof(Pawn_TraderTracker), "ColonyThingsWillingToBuy", new Type[] { typeof(Pawn) }), // CHECK API
                new HarmonyMethod(typeof(WorldTrafficInteraction), "TraderTracker_ColonyThingsWillingToBuy_Prefix"),
                null,
                "Pawn_TraderTracker.ColonyThingsWillingToBuy");

            PatchSafe(harmony,
                AccessTools.Method(typeof(Pawn_TraderTracker), "GiveSoldThingToTrader", new Type[] { typeof(Thing), typeof(int), typeof(Pawn) }), // CHECK API
                new HarmonyMethod(typeof(WorldTrafficInteraction), "TraderTracker_GiveSoldThingToTrader_Prefix"),
                null,
                "Pawn_TraderTracker.GiveSoldThingToTrader");

            PatchSafe(harmony,
                AccessTools.Method(typeof(Pawn_TraderTracker), "GiveSoldThingToPlayer", new Type[] { typeof(Thing), typeof(int), typeof(Pawn) }), // CHECK API
                new HarmonyMethod(typeof(WorldTrafficInteraction), "TraderTracker_GiveSoldThingToPlayer_Prefix"),
                null,
                "Pawn_TraderTracker.GiveSoldThingToPlayer");
        }

        private static void PatchSafe(Harmony harmony, MethodBase target, HarmonyMethod prefix, HarmonyMethod postfix, string label)
        {
            if (target == null)
            {
                Log.Warning("[Turbo mega mod] WorldTrafficInteraction could not find target method: " + label);
                return;
            }
            harmony.Patch(target, prefix, postfix);
        }

        private static void SyncWorldState()
        {
            World world = Find.World;
            int token = world == null ? 0 : RuntimeHelpers.GetHashCode(world);
            if (token != lastWorldToken)
            {
                lastWorldToken = token;
                EngagedCaravanIds.Clear();
            }
        }

        private static Texture2D GetTradeIcon()
        {
            if (tradeIcon == null)
            {
                tradeIcon = ContentFinder<Texture2D>.Get("UI/Commands/Trade", false);
                if (tradeIcon == null) tradeIcon = TexButton.Info;
            }
            return tradeIcon;
        }

        private static Texture2D GetAttackIcon()
        {
            if (attackIcon == null)
            {
                attackIcon = ContentFinder<Texture2D>.Get("UI/Commands/AttackSettlement", false);
                if (attackIcon == null) attackIcon = ContentFinder<Texture2D>.Get("UI/Commands/Attack", false);
                if (attackIcon == null) attackIcon = TexButton.Info;
            }
            return attackIcon;
        }

        private static WorldTraffic GetTrafficComponent()
        {
            return Find.World == null ? null : Find.World.GetComponent<WorldTraffic>();
        }

        public static bool IsEngaged(Caravan trafficCaravan)
        {
            SyncWorldState();
            return trafficCaravan == null || EngagedCaravanIds.Contains(trafficCaravan.ID);
        }

        public static bool IsValidTrafficCaravan(Caravan trafficCaravan)
        {
            SyncWorldState();
            if (trafficCaravan == null || !trafficCaravan.Spawned || trafficCaravan.Destroyed) return false;
            if (trafficCaravan.Faction == null || trafficCaravan.Faction == Faction.OfPlayer) return false;
            if (EngagedCaravanIds.Contains(trafficCaravan.ID)) return false;

            WorldTraffic traffic = GetTrafficComponent();
            if (traffic == null || traffic.Route(trafficCaravan) == null) return false;

            return CountLivingMembers(trafficCaravan) > 0;
        }

        public static bool IsSameTilePlayerAndTraffic(Caravan playerCaravan, Caravan trafficCaravan)
        {
            if (playerCaravan == null || !playerCaravan.Spawned || playerCaravan.Destroyed) return false;
            if (playerCaravan.Faction != Faction.OfPlayer) return false;
            if (!IsValidTrafficCaravan(trafficCaravan)) return false;
            if (trafficCaravan == playerCaravan) return false;
            return playerCaravan.Tile.Valid && playerCaravan.Tile == trafficCaravan.Tile;
        }

        public static List<Caravan> GetInteractableTrafficCaravans(Caravan playerCaravan)
        {
            List<Caravan> result = new List<Caravan>();
            SyncWorldState();
            if (playerCaravan == null || !playerCaravan.Spawned || playerCaravan.Destroyed || playerCaravan.Faction != Faction.OfPlayer)
                return result;
            if (!playerCaravan.Tile.Valid || Find.WorldObjects == null)
                return result;

            WorldTraffic traffic = GetTrafficComponent();
            if (traffic == null || traffic.routes == null || traffic.routes.Count == 0)
                return result;

            List<WorldTrafficRoute> routes = traffic.routes;
            for (int i = 0; i < routes.Count; i++)
            {
                WorldTrafficRoute route = routes[i];
                if (route == null) continue;
                Caravan npc = route.caravan;
                if (IsSameTilePlayerAndTraffic(playerCaravan, npc) && !result.Contains(npc))
                    result.Add(npc);
            }
            return result;
        }

        public static int CountLivingMembers(Caravan caravan)
        {
            if (caravan == null || caravan.Destroyed) return 0;
            int count = 0;
            List<Pawn> pawns = caravan.PawnsListForReading;
            for (int i = 0; i < pawns.Count; i++)
            {
                Pawn p = pawns[i];
                if (p != null && !p.Destroyed && !p.Dead) count++;
            }
            return count;
        }

        public static int CountLivingHumanlikeMembers(Caravan caravan)
        {
            if (caravan == null || caravan.Destroyed) return 0;
            int count = 0;
            List<Pawn> pawns = caravan.PawnsListForReading;
            for (int i = 0; i < pawns.Count; i++)
            {
                Pawn p = pawns[i];
                if (p != null && !p.Destroyed && !p.Dead && p.RaceProps != null && p.RaceProps.Humanlike) count++;
            }
            return count;
        }

        public static float ComputeCargoMass(Caravan caravan)
        {
            if (caravan == null || caravan.Destroyed) return 0f;
            float totalMass = 0f;
            List<Pawn> pawns = caravan.PawnsListForReading;
            for (int i = 0; i < pawns.Count; i++)
            {
                Pawn p = pawns[i];
                if (p == null || p.Destroyed || p.Dead || p.inventory == null || p.inventory.innerContainer == null) continue;
                IList<Thing> items = p.inventory.innerContainer.InnerListForReading;
                for (int j = 0; j < items.Count; j++)
                {
                    Thing item = items[j];
                    if (item == null || item.Destroyed) continue;
                    totalMass += item.GetStatValue(StatDefOf.Mass) * item.stackCount;
                }
            }
            return totalMass;
        }

        public static Pawn FindBestNegotiator(Caravan playerCaravan)
        {
            if (playerCaravan == null || !playerCaravan.Spawned || playerCaravan.Destroyed) return null;
            Pawn best = null;
            int bestSocial = -1;
            float bestPrice = -1f;

            List<Pawn> pawns = playerCaravan.PawnsListForReading;
            for (int i = 0; i < pawns.Count; i++)
            {
                Pawn p = pawns[i];
                if (p == null || p.Destroyed || p.Dead || p.Downed || !p.IsFreeColonist) continue;
                if (p.skills == null || p.WorkTagIsDisabled(WorkTags.Social)) continue;
                if (p.health == null || p.health.capacities == null || !p.health.capacities.CapableOf(PawnCapacityDefOf.Talking)) continue;

                SkillRecord socialSkill = p.skills.GetSkill(SkillDefOf.Social);
                int level = socialSkill != null ? socialSkill.Level : 0;
                float price = p.GetStatValue(StatDefOf.TradePriceImprovement);
                if (best == null || level > bestSocial || (level == bestSocial && price > bestPrice))
                {
                    best = p;
                    bestSocial = level;
                    bestPrice = price;
                }
            }
            return best;
        }

        public static TraderKindDef ResolveTraderKind(Caravan trafficCaravan)
        {
            if (trafficCaravan == null || trafficCaravan.Faction == null) return null;
            FactionDef fdef = trafficCaravan.Faction.def;
            List<Thing> currentGoods = GetRealCaravanGoods(trafficCaravan);

            TraderKindDef best = PickBestTraderKind(fdef != null ? fdef.caravanTraderKinds : null, currentGoods);
            if (best != null) return best;

            best = PickBestTraderKind(fdef != null ? fdef.baseTraderKinds : null, currentGoods);
            if (best != null) return best;

            List<TraderKindDef> allKinds = DefDatabase<TraderKindDef>.AllDefsListForReading;
            for (int i = 0; i < allKinds.Count; i++)
            {
                TraderKindDef kind = allKinds[i];
                if (kind != null && !kind.orbital) return kind;
            }
            return null;
        }

        private static TraderKindDef PickBestTraderKind(List<TraderKindDef> candidates, List<Thing> goods)
        {
            if (candidates == null || candidates.Count == 0) return null;
            TraderKindDef best = null;
            int bestScore = -1;
            for (int i = 0; i < candidates.Count; i++)
            {
                TraderKindDef kind = candidates[i];
                if (kind == null) continue;
                int score = 0;
                if (goods != null)
                {
                    for (int j = 0; j < goods.Count; j++)
                    {
                        Thing item = goods[j];
                        if (item != null && !item.Destroyed && item.def != ThingDefOf.Silver && kind.WillTrade(item.def))
                            score++;
                    }
                }
                if (best == null || score > bestScore)
                {
                    best = kind;
                    bestScore = score;
                }
            }
            return best;
        }

        public static Pawn GetOrPrepareTraderLeader(Caravan trafficCaravan)
        {
            if (!IsValidTrafficCaravan(trafficCaravan)) return null;

            Pawn leader = null;
            List<Pawn> pawns = trafficCaravan.PawnsListForReading;
            for (int i = 0; i < pawns.Count; i++)
            {
                Pawn p = pawns[i];
                if (p == null || p.Destroyed || p.Dead || p.Downed) continue;
                if (p.trader != null && p.trader.traderKind != null)
                {
                    leader = p;
                    break;
                }
            }

            if (leader == null)
            {
                for (int i = 0; i < pawns.Count; i++)
                {
                    Pawn p = pawns[i];
                    if (p != null && !p.Destroyed && !p.Dead && !p.Downed && p.RaceProps != null && p.RaceProps.Humanlike)
                    {
                        leader = p;
                        break;
                    }
                }
            }

            if (leader == null)
            {
                for (int i = 0; i < pawns.Count; i++)
                {
                    Pawn p = pawns[i];
                    if (p != null && !p.Destroyed && !p.Dead && !p.Downed)
                    {
                        leader = p;
                        break;
                    }
                }
            }

            if (leader == null) return null;

            if (leader.trader == null)
                leader.trader = new Pawn_TraderTracker(leader);

            if (leader.trader.traderKind == null)
                leader.trader.traderKind = ResolveTraderKind(trafficCaravan);

            return leader;
        }

        public static List<Thing> GetRealCaravanGoods(Caravan trafficCaravan)
        {
            List<Thing> goods = new List<Thing>();
            if (trafficCaravan == null || trafficCaravan.Destroyed) return goods;

            List<Pawn> pawns = trafficCaravan.PawnsListForReading;
            for (int i = 0; i < pawns.Count; i++)
            {
                Pawn p = pawns[i];
                if (p == null || p.Destroyed || p.Dead || p.inventory == null || p.inventory.innerContainer == null) continue;
                IList<Thing> items = p.inventory.innerContainer.InnerListForReading;
                for (int j = 0; j < items.Count; j++)
                {
                    Thing item = items[j];
                    if (item == null || item.Destroyed || item.stackCount <= 0) continue;
                    if (item.def == null || item.def.tradeability == Tradeability.None) continue;
                    goods.Add(item);
                }
            }
            return goods;
        }

        public static bool CanTradeWith(Caravan playerCaravan, Caravan trafficCaravan)
        {
            if (!IsSameTilePlayerAndTraffic(playerCaravan, trafficCaravan)) return false;
            if (trafficCaravan.Faction.HostileTo(Faction.OfPlayer)) return false;
            if (FindBestNegotiator(playerCaravan) == null) return false;
            Pawn leader = GetOrPrepareTraderLeader(trafficCaravan);
            return leader != null && leader.trader != null && leader.trader.traderKind != null;
        }

        public static bool CanAttack(Caravan playerCaravan, Caravan trafficCaravan)
        {
            return IsSameTilePlayerAndTraffic(playerCaravan, trafficCaravan);
        }

        public static bool SetupTradeSession(Caravan playerCaravan, Caravan trafficCaravan)
        {
            if (!IsSameTilePlayerAndTraffic(playerCaravan, trafficCaravan)) return false;
            if (trafficCaravan.Faction.HostileTo(Faction.OfPlayer)) return false;

            Pawn negotiator = FindBestNegotiator(playerCaravan);
            if (negotiator == null) return false;

            Pawn trader = GetOrPrepareTraderLeader(trafficCaravan);
            if (trader == null || trader.trader == null || trader.trader.traderKind == null) return false;

            TradeSession.SetupWith(trader, negotiator, false);
            return TradeSession.Active && TradeSession.trader == trader && TradeSession.playerNegotiator == negotiator;
        }

        public static bool OpenTrade(Caravan playerCaravan, Caravan trafficCaravan)
        {
            if (!SetupTradeSession(playerCaravan, trafficCaravan)) return false;
            Pawn trader = TradeSession.trader as Pawn;
            Pawn negotiator = TradeSession.playerNegotiator;
            if (trader == null || negotiator == null) return false;

            if (Find.WindowStack != null)
            {
                Find.WindowStack.Add(new Dialog_Trade(negotiator, trader, false));
            }
            return true;
        }

        public static Map ExecuteAttack(Caravan playerCaravan, Caravan trafficCaravan, bool switchCamera)
        {
            if (!IsSameTilePlayerAndTraffic(playerCaravan, trafficCaravan)) return null;

            WorldTraffic traffic = GetTrafficComponent();
            if (traffic == null) return null;
            WorldTrafficRoute route = traffic.Route(trafficCaravan);
            if (route == null) return null;

            // Mark immediately to prevent duplicate clicks or re-entrant triggers.
            EngagedCaravanIds.Add(trafficCaravan.ID);

            Faction enemyFaction = trafficCaravan.Faction;
            PlanetTile encounterTile = playerCaravan.Tile;

            // If the encounter tile has an existing MapParent (e.g. an NPC settlement),
            // shift the ambush battlefield to an adjacent wilderness tile so CaravanIncidentUtility
            // generates an Ambush battlefield rather than loading the permanent settlement map.
            if (Find.WorldObjects != null && Find.WorldObjects.MapParentAt(encounterTile) != null && Find.WorldGrid != null)
            {
                List<PlanetTile> neighbors = new List<PlanetTile>();
                Find.WorldGrid.GetTileNeighbors(encounterTile, neighbors);
                for (int n = 0; n < neighbors.Count; n++)
                {
                    PlanetTile nt = neighbors[n];
                    if (Find.WorldObjects.MapParentAt(nt) == null && !Find.World.Impassable(nt))
                    {
                        encounterTile = nt;
                        playerCaravan.Tile = nt;
                        break;
                    }
                }
            }

            List<Pawn> allMembers = new List<Pawn>(trafficCaravan.PawnsListForReading);
            List<Pawn> enemies = new List<Pawn>();

            // Step 1: Detach all pawns from the traffic caravan BEFORE BeforeRemoval so their cargo stays on them as loot.
            for (int i = 0; i < allMembers.Count; i++)
            {
                Pawn p = allMembers[i];
                if (p == null) continue;
                if (trafficCaravan.ContainsPawn(p))
                    trafficCaravan.RemovePawn(p);
                if (p.Spawned)
                    p.DeSpawn();
                if (!p.Destroyed && !p.Dead && !enemies.Contains(p))
                    enemies.Add(p);
            }

            // Step 2: Cleanly finalize the now-empty traffic caravan and remove its route.
            traffic.BeforeRemoval(trafficCaravan);
            traffic.routes.Remove(route);
            if (trafficCaravan.Spawned && !trafficCaravan.Destroyed && Find.WorldObjects != null)
                Find.WorldObjects.Remove(trafficCaravan);

            if (enemies.Count == 0) return null;

            // Step 3: Apply diplomatic penalty and ensure hostility.
            if (enemyFaction != null && !enemyFaction.IsPlayer)
            {
                int goodwillDelta = -80;
                int toHostile = enemyFaction.GoodwillToMakeHostile(Faction.OfPlayer); // CHECK API
                if (toHostile < goodwillDelta) goodwillDelta = toHostile;

                if (goodwillDelta < 0)
                {
                    HistoryEventDef reason = DefDatabase<HistoryEventDef>.GetNamedSilentFail("AttackedCaravan"); // CHECK API
                    if (reason == null) reason = HistoryEventDefOf.AttackedMember; // CHECK API
                    enemyFaction.TryAffectGoodwillWith(
                        Faction.OfPlayer,
                        goodwillDelta,
                        true,
                        true,
                        reason,
                        new GlobalTargetInfo(encounterTile));
                }
            }

            // Step 4: Setup vanilla caravan attack battle map with the exact traffic pawns (keeping their inventories).
            Map battleMap = CaravanIncidentUtility.SetupCaravanAttackMap(playerCaravan, enemies, true); // CHECK API

            if (battleMap != null && enemyFaction != null)
            {
                List<Pawn> unlorded = new List<Pawn>();
                for (int i = 0; i < enemies.Count; i++)
                {
                    Pawn p = enemies[i];
                    if (p != null && p.Spawned && p.Map == battleMap && !p.Dead && p.GetLord() == null)
                        unlorded.Add(p);
                }
                if (unlorded.Count > 0)
                {
                    LordMaker.MakeNewLord(enemyFaction, new LordJob_AssaultColony(enemyFaction), battleMap, unlorded);
                }

                if (switchCamera)
                {
                    Pawn focus = unlorded.Count > 0 ? unlorded[0] : enemies[0];
                    if (focus != null && focus.Spawned && focus.Map == battleMap)
                    {
                        CameraJumper.TryJump(new TargetInfo(focus.Position, battleMap));
                    }
                    else if (Current.Game != null)
                    {
                        Current.Game.CurrentMap = battleMap;
                    }
                }
            }

            return battleMap;
        }

        private static void Caravan_GetGizmos_Postfix(Caravan __instance, ref IEnumerable<Gizmo> __result)
        {
            if (__instance == null || !__instance.Spawned || __instance.Destroyed || __instance.Faction != Faction.OfPlayer)
                return;

            List<Caravan> targets = GetInteractableTrafficCaravans(__instance);
            if (targets.Count == 0) return;

            string legacyTradeLabel = "TMM.WorldTraffic.Trade".Translate().RawText;
            List<Gizmo> gizmos = new List<Gizmo>();
            if (__result != null)
            {
                foreach (Gizmo g in __result)
                {
                    Command_Action existing = g as Command_Action;
                    if (existing != null && string.Equals(existing.defaultLabel, legacyTradeLabel, StringComparison.Ordinal))
                        continue;
                    gizmos.Add(g);
                }
            }

            Caravan playerCaravan = __instance;
            Pawn negotiator = FindBestNegotiator(playerCaravan);

            for (int i = 0; i < targets.Count; i++)
            {
                Caravan npc = targets[i];
                string factionName = npc.Faction != null ? npc.Faction.Name : "TMM.WorldTraffic.Unknown".Translate().RawText;
                int peopleCount = CountLivingHumanlikeMembers(npc);
                if (peopleCount <= 0) peopleCount = CountLivingMembers(npc);
                float cargoMass = ComputeCargoMass(npc);
                string summary = "TMM_TrafficTooltip".Translate(factionName, peopleCount, cargoMass.ToString("0.#"));

                if (npc.Faction != null && !npc.Faction.HostileTo(Faction.OfPlayer))
                {
                    Caravan tradeTarget = npc;
                    Command_Action tradeCmd = new Command_Action();
                    tradeCmd.defaultLabel = "TMM_TrafficTrade".Translate(factionName);
                    tradeCmd.defaultDesc = "TMM_TrafficTradeDesc".Translate(summary);
                    tradeCmd.icon = GetTradeIcon();
                    tradeCmd.action = delegate
                    {
                        OpenTrade(playerCaravan, tradeTarget);
                    };

                    if (negotiator == null)
                    {
                        tradeCmd.Disable("TMM_TrafficNoNegotiator".Translate());
                    }
                    else if (ResolveTraderKind(tradeTarget) == null)
                    {
                        tradeCmd.Disable("TMM_TrafficNoTraderKind".Translate());
                    }

                    gizmos.Add(tradeCmd);
                }

                Caravan attackTarget = npc;
                string confirmFactionName = factionName;
                Command_Action attackCmd = new Command_Action();
                attackCmd.defaultLabel = "TMM_TrafficAttack".Translate(factionName);
                attackCmd.defaultDesc = "TMM_TrafficAttackDesc".Translate(summary);
                attackCmd.icon = GetAttackIcon();
                attackCmd.action = delegate
                {
                    if (!CanAttack(playerCaravan, attackTarget)) return;
                    string confirmText = "TMM_TrafficAttackConfirm".Translate(confirmFactionName);
                    string confirmTitle = "TMM_TrafficAttackConfirmTitle".Translate();
                    Dialog_MessageBox dialog = Dialog_MessageBox.CreateConfirmation(
                        confirmText,
                        delegate
                        {
                            ExecuteAttack(playerCaravan, attackTarget, true);
                        },
                        true,
                        confirmTitle);
                    if (Find.WindowStack != null)
                        Find.WindowStack.Add(dialog);
                };
                gizmos.Add(attackCmd);
            }

            __result = gizmos;
        }

        private static Pawn GetTrackedPawn(Pawn_TraderTracker tracker)
        {
            if (tracker == null || TraderPawnField == null) return null;
            return TraderPawnField.GetValue(tracker) as Pawn;
        }

        private static Caravan FindTrafficCaravanForTrader(Pawn_TraderTracker tracker, out Pawn traderPawn)
        {
            traderPawn = GetTrackedPawn(tracker);
            if (traderPawn == null || traderPawn.Spawned || traderPawn.Destroyed) return null;

            Caravan caravan = traderPawn.GetCaravan();
            if (!IsValidTrafficCaravan(caravan)) return null;
            return caravan;
        }

        private static bool TraderTracker_CanTradeNow_Prefix(Pawn_TraderTracker __instance, ref bool __result)
        {
            Pawn traderPawn;
            Caravan trafficCaravan = FindTrafficCaravanForTrader(__instance, out traderPawn);
            if (trafficCaravan == null) return true;

            __result = !traderPawn.Dead
                && !traderPawn.Downed
                && !traderPawn.Destroyed
                && trafficCaravan.Spawned
                && !trafficCaravan.Destroyed
                && trafficCaravan.Faction != null
                && !trafficCaravan.Faction.HostileTo(Faction.OfPlayer)
                && __instance.traderKind != null;
            return false;
        }

        private static bool TraderTracker_Goods_Prefix(Pawn_TraderTracker __instance, ref IEnumerable<Thing> __result)
        {
            Pawn traderPawn;
            Caravan trafficCaravan = FindTrafficCaravanForTrader(__instance, out traderPawn);
            if (trafficCaravan == null) return true;

            __result = GetRealCaravanGoods(trafficCaravan);
            return false;
        }

        private static bool TraderTracker_ColonyThingsWillingToBuy_Prefix(Pawn_TraderTracker __instance, Pawn playerNegotiator, ref IEnumerable<Thing> __result)
        {
            Pawn traderPawn;
            Caravan trafficCaravan = FindTrafficCaravanForTrader(__instance, out traderPawn);
            if (trafficCaravan == null) return true;

            List<Thing> sellables = new List<Thing>();
            Caravan playerCaravan = playerNegotiator == null ? null : playerNegotiator.GetCaravan();
            if (playerCaravan != null && playerCaravan.Spawned && !playerCaravan.Destroyed)
            {
                List<Thing> invItems = CaravanInventoryUtility.AllInventoryItems(playerCaravan);
                for (int i = 0; i < invItems.Count; i++)
                {
                    Thing item = invItems[i];
                    if (item != null && !item.Destroyed && item.stackCount > 0)
                        sellables.Add(item);
                }

                List<Pawn> pawns = playerCaravan.PawnsListForReading;
                for (int j = 0; j < pawns.Count; j++)
                {
                    Pawn p = pawns[j];
                    if (p != null && !p.Destroyed && !playerCaravan.IsOwner(p))
                        sellables.Add(p);
                }
            }

            __result = sellables;
            return false;
        }

        private static bool TraderTracker_GiveSoldThingToTrader_Prefix(Pawn_TraderTracker __instance, Thing toGive, int countToGive, Pawn playerNegotiator)
        {
            Pawn traderPawn;
            Caravan trafficCaravan = FindTrafficCaravanForTrader(__instance, out traderPawn);
            if (trafficCaravan == null) return true;

            if (toGive == null || toGive.Destroyed || countToGive <= 0) return false;

            Thing thing = toGive.SplitOff(countToGive);
            thing.PreTraded(TradeAction.PlayerSells, playerNegotiator, traderPawn);
            if (thing.Destroyed) return false;

            Pawn soldPawn = thing as Pawn;
            if (soldPawn != null)
            {
                Caravan playerCaravan = playerNegotiator == null ? null : playerNegotiator.GetCaravan();
                if (playerCaravan != null && playerCaravan.ContainsPawn(soldPawn))
                    playerCaravan.RemovePawn(soldPawn);
                if (!trafficCaravan.ContainsPawn(soldPawn))
                    trafficCaravan.AddPawn(soldPawn, true);
                return false;
            }

            if (thing.holdingOwner != null)
                thing.holdingOwner.Remove(thing);

            Pawn carrier = FindBestTrafficCarrier(trafficCaravan, traderPawn, thing);
            if (carrier != null && carrier.inventory != null && carrier.inventory.innerContainer != null)
            {
                if (carrier.inventory.innerContainer.TryAdd(thing, true))
                    return false;
            }

            List<Pawn> members = trafficCaravan.PawnsListForReading;
            for (int i = 0; i < members.Count; i++)
            {
                Pawn p = members[i];
                if (p != null && !p.Dead && !p.Destroyed && p.inventory != null && p.inventory.innerContainer != null)
                {
                    if (p.inventory.innerContainer.TryAdd(thing, true))
                        return false;
                }
            }

            Log.Warning("[Turbo mega mod] WorldTrafficInteraction failed to store sold item in traffic caravan: " + thing.LabelCap);
            return false;
        }

        private static bool TraderTracker_GiveSoldThingToPlayer_Prefix(Pawn_TraderTracker __instance, Thing toGive, int countToGive, Pawn playerNegotiator)
        {
            Pawn traderPawn;
            Caravan trafficCaravan = FindTrafficCaravanForTrader(__instance, out traderPawn);
            if (trafficCaravan == null) return true;

            if (toGive == null || toGive.Destroyed || countToGive <= 0) return false;

            Caravan playerCaravan = playerNegotiator == null ? null : playerNegotiator.GetCaravan();
            Thing thing = toGive.SplitOff(countToGive);
            thing.PreTraded(TradeAction.PlayerBuys, playerNegotiator, traderPawn);
            if (thing.Destroyed) return false;

            Pawn boughtPawn = thing as Pawn;
            if (boughtPawn != null)
            {
                if (trafficCaravan.ContainsPawn(boughtPawn))
                    trafficCaravan.RemovePawn(boughtPawn);
                if (playerCaravan != null && !playerCaravan.ContainsPawn(boughtPawn))
                    playerCaravan.AddPawn(boughtPawn, true);
                return false;
            }

            if (thing.holdingOwner != null)
                thing.holdingOwner.Remove(thing);

            if (playerCaravan != null)
            {
                CaravanInventoryUtility.GiveThing(playerCaravan, thing);
                if (thing.holdingOwner != null || thing.Destroyed || thing.stackCount <= 0)
                    return false;
            }

            if (playerNegotiator != null && playerNegotiator.inventory != null && playerNegotiator.inventory.innerContainer != null)
            {
                playerNegotiator.inventory.innerContainer.TryAdd(thing, true);
            }
            return false;
        }

        private static Pawn FindBestTrafficCarrier(Caravan trafficCaravan, Pawn fallbackLeader, Thing item)
        {
            if (trafficCaravan == null) return fallbackLeader;
            Pawn best = null;
            float bestFree = float.NegativeInfinity;
            List<Pawn> members = trafficCaravan.PawnsListForReading;
            for (int i = 0; i < members.Count; i++)
            {
                Pawn p = members[i];
                if (p == null || p.Dead || p.Destroyed || p.inventory == null || p.inventory.innerContainer == null) continue;
                float free = MassUtility.FreeSpace(p);
                if (best == null || free > bestFree)
                {
                    best = p;
                    bestFree = free;
                }
            }
            return best != null ? best : fallbackLeader;
        }
    }
}