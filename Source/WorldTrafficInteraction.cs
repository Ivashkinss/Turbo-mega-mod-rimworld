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

            PatchSafe(harmony,
                AccessTools.Method(typeof(TradeDeal), "TryExecute"),
                new HarmonyMethod(typeof(WorldTrafficInteraction), "TradeDeal_TryExecute_Prefix"),
                null,
                "TradeDeal.TryExecute");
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
            return IsSameTilePlayerAndTraffic(playerCaravan, trafficCaravan) && AttackBlockReason(playerCaravan, trafficCaravan) == null;
        }

        private const int AttackGoodwillDelta = -80;

        /// <summary>Test-only (TestMode): makes the battle-map step throw so the rollback path can be checked.</summary>
        public static bool TestFailAttackMap;

        /// <summary>Wilderness tile for the battle: the shared tile, or a free passable neighbour. Invalid when none exists.</summary>
        public static PlanetTile FindBattleTile(Caravan playerCaravan)
        {
            PlanetTile tile = playerCaravan.Tile;
            if (Find.WorldObjects == null || Find.WorldGrid == null) return PlanetTile.Invalid;
            if (Find.WorldObjects.MapParentAt(tile) == null) return tile;
            List<PlanetTile> neighbors = new List<PlanetTile>();
            Find.WorldGrid.GetTileNeighbors(tile, neighbors);
            for (int n = 0; n < neighbors.Count; n++)
            {
                PlanetTile nt = neighbors[n];
                if (nt.Valid && Find.WorldObjects.MapParentAt(nt) == null && !Find.World.Impassable(nt))
                    return nt;
            }
            return PlanetTile.Invalid;
        }

        /// <summary>Null when an attack may start; otherwise the reason shown on the disabled button. Changes nothing.</summary>
        public static string AttackBlockReason(Caravan playerCaravan, Caravan trafficCaravan)
        {
            if (!IsSameTilePlayerAndTraffic(playerCaravan, trafficCaravan)) return "TMM_TrafficAttackBlockedGone".Translate();
            Faction enemy = trafficCaravan.Faction;
            StoryRelationRestorer restorer = StoryRelationRestorer.Instance;
            if (restorer != null && restorer.HasPendingBackupForFaction(enemy))
                return "TMM_TrafficAttackBlockedTruce".Translate(enemy.Name);
            if (!enemy.HostileTo(Faction.OfPlayer))
            {
                if (!enemy.HasGoodwill) return "TMM_TrafficAttackBlockedDiplomacy".Translate(enemy.Name);
                int delta = HostileGoodwillDelta(enemy);
                if (delta >= 0 || !enemy.CanChangeGoodwillFor(Faction.OfPlayer, delta))
                    return "TMM_TrafficAttackBlockedDiplomacy".Translate(enemy.Name);
            }
            if (!FindBattleTile(playerCaravan).Valid) return "TMM_TrafficAttackBlockedNoTile".Translate();
            return null;
        }

        private static int HostileGoodwillDelta(Faction enemy)
        {
            int delta = AttackGoodwillDelta;
            int toHostile = enemy.GoodwillToMakeHostile(Faction.OfPlayer);
            if (toHostile < delta) delta = toHostile;
            return delta;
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
            // Phase 0: every check happens before anything changes.
            if (!IsSameTilePlayerAndTraffic(playerCaravan, trafficCaravan)) return null;
            string blocked = AttackBlockReason(playerCaravan, trafficCaravan);
            if (blocked != null)
            {
                Messages.Message(blocked, MessageTypeDefOf.RejectInput, false);
                return null;
            }

            WorldTraffic traffic = GetTrafficComponent();
            if (traffic == null) return null;
            WorldTrafficRoute route = traffic.Route(trafficCaravan);
            if (route == null) return null;

            Faction enemyFaction = trafficCaravan.Faction;
            PlanetTile originalPlayerTile = playerCaravan.Tile;
            PlanetTile trafficTile = trafficCaravan.Tile;
            PlanetTile battleTile = FindBattleTile(playerCaravan);
            if (!battleTile.Valid) return null;

            List<Pawn> enemies = new List<Pawn>();
            List<Pawn> members = trafficCaravan.PawnsListForReading;
            for (int i = 0; i < members.Count; i++)
            {
                Pawn p = members[i];
                if (p != null && !p.Destroyed && !p.Dead) enemies.Add(p);
            }
            if (enemies.Count == 0) return null;

            // Mark to prevent duplicate clicks or re-entrant triggers while the battle is prepared.
            EngagedCaravanIds.Add(trafficCaravan.ID);

            // Phase 1: diplomacy. The battle exists only if the faction really is hostile afterwards.
            if (!enemyFaction.HostileTo(Faction.OfPlayer))
            {
                HistoryEventDef reason = DefDatabase<HistoryEventDef>.GetNamedSilentFail("AttackedCaravan");
                if (reason == null) reason = HistoryEventDefOf.AttackedMember;
                enemyFaction.TryAffectGoodwillWith(Faction.OfPlayer, HostileGoodwillDelta(enemyFaction), true, true, reason, new GlobalTargetInfo(battleTile));
                if (!enemyFaction.HostileTo(Faction.OfPlayer))
                {
                    EngagedCaravanIds.Remove(trafficCaravan.ID);
                    Messages.Message("TMM_TrafficAttackBlockedDiplomacy".Translate(enemyFaction.Name), MessageTypeDefOf.RejectInput, false);
                    return null;
                }
            }

            // Phase 2: detach the pawns (cargo stays on them as loot) and build the battle map.
            playerCaravan.Tile = battleTile;
            for (int i = 0; i < enemies.Count; i++)
            {
                Pawn p = enemies[i];
                if (trafficCaravan.ContainsPawn(p)) trafficCaravan.RemovePawn(p);
            }

            Map battleMap = null;
            try
            {
                if (TestMode.Enabled && TestFailAttackMap) throw new InvalidOperationException("probe: forced attack map failure");
                battleMap = CaravanIncidentUtility.SetupCaravanAttackMap(playerCaravan, enemies, true);
            }
            catch (Exception ex)
            {
                Log.Warning("[Turbo mega mod] WorldTrafficInteraction attack map failed, restoring traffic caravan: " + ex);
                battleMap = null;
            }

            int spawnedEnemies = 0;
            if (battleMap != null)
            {
                for (int i = 0; i < enemies.Count; i++)
                    if (enemies[i].Spawned && enemies[i].Map == battleMap) spawnedEnemies++;
            }

            if (battleMap == null || spawnedEnemies == 0)
            {
                RestoreAfterFailedAttack(traffic, route, trafficCaravan, enemies, enemyFaction, trafficTile, playerCaravan, originalPlayerTile);
                return null;
            }

            // Phase 3: any living pawn the generator left unspawned joins the fight beside the others.
            Pawn anchor = null;
            for (int i = 0; i < enemies.Count; i++)
                if (enemies[i].Spawned && enemies[i].Map == battleMap) { anchor = enemies[i]; break; }
            for (int i = 0; i < enemies.Count; i++)
            {
                Pawn p = enemies[i];
                if (p.Spawned || p.Dead || p.Destroyed) continue;
                if (p.holdingOwner != null) p.holdingOwner.Remove(p);
                IntVec3 cell = CellFinder.RandomClosewalkCellNear(anchor.Position, battleMap, 6);
                GenSpawn.Spawn(p, cell, battleMap);
            }

            // Phase 4: only now retire the traffic record; the pawns are on the map.
            traffic.BeforeRemoval(trafficCaravan);
            traffic.routes.Remove(route);
            if (trafficCaravan.Spawned && !trafficCaravan.Destroyed && Find.WorldObjects != null)
                Find.WorldObjects.Remove(trafficCaravan);

            List<Pawn> unlorded = new List<Pawn>();
            for (int i = 0; i < enemies.Count; i++)
            {
                Pawn p = enemies[i];
                if (p != null && p.Spawned && p.Map == battleMap && !p.Dead && p.GetLord() == null)
                    unlorded.Add(p);
            }
            if (unlorded.Count > 0)
                LordMaker.MakeNewLord(enemyFaction, new LordJob_AssaultColony(enemyFaction), battleMap, unlorded);

            if (switchCamera)
            {
                if (anchor != null && anchor.Spawned && anchor.Map == battleMap)
                    CameraJumper.TryJump(new TargetInfo(anchor.Position, battleMap));
                else if (Current.Game != null)
                    Current.Game.CurrentMap = battleMap;
            }
            return battleMap;
        }

        /// <summary>
        /// The battle could not be created: put every unspawned traffic pawn back into a traffic caravan on its
        /// original tile, keep the route, and return the player caravan to where it stood, so the attack can be retried.
        /// </summary>
        private static void RestoreAfterFailedAttack(WorldTraffic traffic, WorldTrafficRoute route, Caravan trafficCaravan,
            List<Pawn> enemies, Faction faction, PlanetTile trafficTile, Caravan playerCaravan, PlanetTile originalPlayerTile)
        {
            List<Pawn> back = new List<Pawn>();
            for (int i = 0; i < enemies.Count; i++)
            {
                Pawn p = enemies[i];
                if (p != null && !p.Spawned && !p.Destroyed && !p.Dead) back.Add(p);
            }

            Caravan holder = trafficCaravan;
            if (holder == null || holder.Destroyed || !holder.Spawned)
            {
                holder = back.Count > 0 ? CaravanMaker.MakeCaravan(back, faction, trafficTile, true) : null;
                if (holder != null) route.caravan = holder;
            }
            else
            {
                for (int i = 0; i < back.Count; i++)
                    if (!holder.ContainsPawn(back[i])) holder.AddPawn(back[i], true);
            }

            if (holder == null) traffic.routes.Remove(route);
            if (playerCaravan != null && playerCaravan.Spawned && !playerCaravan.Destroyed) playerCaravan.Tile = originalPlayerTile;
            if (trafficCaravan != null) EngagedCaravanIds.Remove(trafficCaravan.ID);
            if (holder != null) EngagedCaravanIds.Remove(holder.ID);
            Messages.Message("TMM_TrafficAttackFailed".Translate(), MessageTypeDefOf.RejectInput, false);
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
                string attackBlocked = AttackBlockReason(playerCaravan, attackTarget);
                if (attackBlocked != null) attackCmd.Disable(attackBlocked);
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
                    if (item != null && !item.Destroyed && item.stackCount > 0 && !IsReservedForMission(item))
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

        public static bool IsReservedForMission(Thing t)
        {
            return t != null && OutpostCaravanManager.IsMissionSilverThing(t);
        }

        /// <summary>Puts a split-off stack into the first inventory that accepts it. True only if it is now held (or merged).</summary>
        private static bool TryStoreInInventories(Thing thing, List<Pawn> candidates, Pawn preferred)
        {
            if (preferred != null && !preferred.Dead && !preferred.Destroyed && preferred.inventory != null && preferred.inventory.innerContainer != null)
            {
                if (preferred.inventory.innerContainer.TryAdd(thing, true)) return true;
            }
            for (int i = 0; i < candidates.Count; i++)
            {
                Pawn p = candidates[i];
                if (p == null || p == preferred || p.Dead || p.Destroyed || p.inventory == null || p.inventory.innerContainer == null) continue;
                if (p.inventory.innerContainer.TryAdd(thing, true)) return true;
            }
            return false;
        }

        /// <summary>A transfer was refused: return the stack to the container it came from, never leave it ownerless.</summary>
        private static void ReturnToOrigin(Thing thing, ThingOwner origin, string side)
        {
            if (thing == null || thing.Destroyed || thing.holdingOwner != null) return;
            if (origin != null && origin.TryAdd(thing, true)) 
            {
                Log.Warning("[Turbo mega mod] WorldTrafficInteraction: " + side + " transfer refused, " + thing.LabelCap + " returned to its owner.");
                return;
            }
            Log.Warning("[Turbo mega mod] WorldTrafficInteraction: " + side + " transfer refused and origin rejected " + thing.LabelCap + ".");
        }

        private static bool TraderTracker_GiveSoldThingToTrader_Prefix(Pawn_TraderTracker __instance, Thing toGive, int countToGive, Pawn playerNegotiator)
        {
            Pawn traderPawn;
            Caravan trafficCaravan = FindTrafficCaravanForTrader(__instance, out traderPawn);
            if (trafficCaravan == null) return true;

            if (toGive == null || toGive.Destroyed || countToGive <= 0) return false;
            if (IsReservedForMission(toGive)) return false;

            Caravan playerCaravan = playerNegotiator == null ? null : playerNegotiator.GetCaravan();
            Pawn soldPawn = toGive as Pawn;
            if (soldPawn != null)
            {
                Faction previousFaction = soldPawn.Faction;
                soldPawn.PreTraded(TradeAction.PlayerSells, playerNegotiator, traderPawn);
                if (soldPawn.Destroyed) return false;
                if (playerCaravan != null && playerCaravan.ContainsPawn(soldPawn))
                    playerCaravan.RemovePawn(soldPawn);
                if (!trafficCaravan.ContainsPawn(soldPawn))
                    trafficCaravan.AddPawn(soldPawn, true);
                if (!trafficCaravan.ContainsPawn(soldPawn))
                {
                    // Roll back: the pawn stays with the player under its previous faction.
                    if (soldPawn.Faction != previousFaction) soldPawn.SetFaction(previousFaction);
                    if (playerCaravan != null && !playerCaravan.ContainsPawn(soldPawn)) playerCaravan.AddPawn(soldPawn, true);
                    Log.Warning("[Turbo mega mod] WorldTrafficInteraction: traffic caravan refused sold pawn " + soldPawn.LabelShort + ", rolled back.");
                }
                return false;
            }

            ThingOwner origin = toGive.holdingOwner;
            Thing thing = toGive.SplitOff(countToGive);
            if (thing.holdingOwner != null) thing.holdingOwner.Remove(thing);

            thing.PreTraded(TradeAction.PlayerSells, playerNegotiator, traderPawn);
            if (thing.Destroyed) return false;
            Pawn carrier = FindBestTrafficCarrier(trafficCaravan, traderPawn, thing);
            if (TryStoreInInventories(thing, trafficCaravan.PawnsListForReading, carrier))
                return false;
            ReturnToOrigin(thing, origin, "sale");
            return false;
        }

        private static bool TraderTracker_GiveSoldThingToPlayer_Prefix(Pawn_TraderTracker __instance, Thing toGive, int countToGive, Pawn playerNegotiator)
        {
            Pawn traderPawn;
            Caravan trafficCaravan = FindTrafficCaravanForTrader(__instance, out traderPawn);
            if (trafficCaravan == null) return true;

            if (toGive == null || toGive.Destroyed || countToGive <= 0) return false;

            Caravan playerCaravan = playerNegotiator == null ? null : playerNegotiator.GetCaravan();
            if (playerCaravan == null) return false; // nothing moves without a receiving caravan

            Pawn boughtPawn = toGive as Pawn;
            if (boughtPawn != null)
            {
                Faction previousFaction = boughtPawn.Faction;
                boughtPawn.PreTraded(TradeAction.PlayerBuys, playerNegotiator, traderPawn);
                if (boughtPawn.Destroyed) return false;
                if (trafficCaravan.ContainsPawn(boughtPawn))
                    trafficCaravan.RemovePawn(boughtPawn);
                if (!playerCaravan.ContainsPawn(boughtPawn))
                    playerCaravan.AddPawn(boughtPawn, true);
                if (!playerCaravan.ContainsPawn(boughtPawn))
                {
                    if (boughtPawn.Faction != previousFaction) boughtPawn.SetFaction(previousFaction);
                    if (!trafficCaravan.ContainsPawn(boughtPawn)) trafficCaravan.AddPawn(boughtPawn, true);
                    Log.Warning("[Turbo mega mod] WorldTrafficInteraction: player caravan refused bought pawn " + boughtPawn.LabelShort + ", rolled back.");
                }
                return false;
            }

            ThingOwner origin = toGive.holdingOwner;
            Thing thing = toGive.SplitOff(countToGive);
            if (thing.holdingOwner != null) thing.holdingOwner.Remove(thing);

            thing.PreTraded(TradeAction.PlayerBuys, playerNegotiator, traderPawn);
            if (thing.Destroyed) return false;
            // Vanilla CaravanInventoryUtility.GiveThing destroys the item when no carrier accepts it; never use it here.
            List<Pawn> playerPawns = playerCaravan.PawnsListForReading;
            Pawn carrier = CaravanInventoryUtility.FindPawnToMoveInventoryTo(thing, playerPawns, null, null);
            if (TryStoreInInventories(thing, playerPawns, carrier != null ? carrier : playerNegotiator))
                return false;
            ReturnToOrigin(thing, origin, "purchase");
            return false;
        }

        /// <summary>
        /// Before a traffic deal executes, re-check that both caravans still share a tile and that every stack in the
        /// deal is still held by the side that offered it and is not mission silver. A stale session executes nothing.
        /// </summary>
        private static bool TradeDeal_TryExecute_Prefix(TradeDeal __instance, ref bool actuallyTraded, ref bool __result)
        {
            Pawn traderPawn = TradeSession.trader as Pawn;
            if (traderPawn == null || traderPawn.trader == null) return true;
            Caravan trafficCaravan = traderPawn.GetCaravan();
            if (trafficCaravan == null || traffic_RouteMissing(trafficCaravan)) return true;

            Pawn negotiator = TradeSession.playerNegotiator;
            Caravan playerCaravan = negotiator == null ? null : negotiator.GetCaravan();
            string problem = null;
            if (!IsSameTilePlayerAndTraffic(playerCaravan, trafficCaravan)) problem = "TMM_TrafficTradeStale";
            else if (trafficCaravan.Faction.HostileTo(Faction.OfPlayer)) problem = "TMM_TrafficTradeStale";
            else
            {
                List<Tradeable> all = __instance.AllTradeables;
                for (int i = 0; i < all.Count && problem == null; i++)
                {
                    Tradeable t = all[i];
                    if (t == null || t.CountToTransfer == 0) continue;
                    // Whatever the direction, every stack the deal lists must still be held by the side that offered it.
                    if (!StacksHeldBy(t.thingsColony, playerCaravan, true) || !StacksHeldBy(t.thingsTrader, trafficCaravan, false))
                        problem = "TMM_TrafficTradeStale";
                }
            }
            if (problem == null) return true;

            actuallyTraded = false;
            __result = false;
            Messages.Message(problem.Translate(), MessageTypeDefOf.RejectInput, false);
            return false;
        }

        private static bool traffic_RouteMissing(Caravan caravan)
        {
            WorldTraffic traffic = GetTrafficComponent();
            return traffic == null || traffic.Route(caravan) == null;
        }

        private static bool StacksHeldBy(List<Thing> things, Caravan caravan, bool playerSide)
        {
            if (things == null) return true;
            for (int i = 0; i < things.Count; i++)
            {
                Thing th = things[i];
                if (th == null || th.Destroyed) return false;
                if (playerSide && IsReservedForMission(th)) return false;
                Pawn asPawn = th as Pawn;
                if (asPawn != null) { if (!caravan.ContainsPawn(asPawn)) return false; continue; }
                Pawn owner = CaravanInventoryUtility.GetOwnerOf(caravan, th);
                if (owner == null) return false;
            }
            return true;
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