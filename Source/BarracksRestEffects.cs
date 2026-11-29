using System.Collections.Generic;
using RimWorld;
using TurboMegaMod.Barracks;
using Verse;

namespace TurboMegaMod
{
    internal static class BarracksRoleResolver
    {
        internal static SleeperRole GetSleeperRole(Pawn pawn)
        {
            if (pawn == null || Current.Game == null) return SleeperRole.Civilian;
            ColonyRoles roles = Current.Game.GetComponent<ColonyRoles>();
            if (roles == null) return SleeperRole.Civilian;
            ColonyRoleAssignment assignment = roles.For(pawn);
            if (assignment == null || assignment.role == null || assignment.role.defName != "TMM_Role_trooper")
            {
                return SleeperRole.Civilian;
            }
            ColonyRank rank = assignment.Rank;
            if (rank != null && rank.aura != null)
            {
                return SleeperRole.Officer;
            }
            return SleeperRole.ServiceMember;
        }

        internal static SleepingRoom GetRoomKind(Room room)
        {
            if (room == null || room.Role == null) return SleepingRoom.Other;
            if (room.Role.defName == "TMM_MilitaryBarracks") return SleepingRoom.MilitaryBarracks;
            if (room.Role.defName == "TMM_OfficerQuarters") return SleepingRoom.OfficerQuarters;
            return SleepingRoom.Other;
        }
    }

    public class ThoughtWorker_CivilianInBarracks : ThoughtWorker
    {
        protected override ThoughtState CurrentStateInternal(Pawn p)
        {
            if (p == null || !p.Spawned || p.ownership == null) return ThoughtState.Inactive;
            Building_Bed ownedBed = p.ownership.OwnedBed;
            if (ownedBed == null || !ownedBed.Spawned) return ThoughtState.Inactive;

            SleeperRole role = BarracksRoleResolver.GetSleeperRole(p);
            SleepingRoom room = BarracksRoleResolver.GetRoomKind(ownedBed.GetRoom());
            return BarracksRestPolicy.HasCivilianAssignmentPenalty(role, room)
                ? ThoughtState.ActiveAtStage(0)
                : ThoughtState.Inactive;
        }
    }

    public class ThoughtWorker_BarracksComfort : ThoughtWorker
    {
        protected override ThoughtState CurrentStateInternal(Pawn p)
        {
            if (p == null || !p.Spawned || p.ownership == null) return ThoughtState.Inactive;
            if (BarracksRoleResolver.GetSleeperRole(p) == SleeperRole.Civilian) return ThoughtState.Inactive;

            Building_Bed bed = p.CurrentBed() ?? p.ownership.OwnedBed;
            if (bed == null || !bed.Spawned) return ThoughtState.Inactive;
            Room room = bed.GetRoom();
            if (BarracksRoleResolver.GetRoomKind(room) != SleepingRoom.MilitaryBarracks) return ThoughtState.Inactive;

            float impressiveness = room.GetStat(RoomStatDefOf.Impressiveness);
            if (impressiveness >= 85f) return ThoughtState.ActiveAtStage(3);
            if (impressiveness >= 65f) return ThoughtState.ActiveAtStage(2);
            if (impressiveness >= 45f) return ThoughtState.ActiveAtStage(1);
            if (impressiveness >= 30f) return ThoughtState.ActiveAtStage(0);
            return ThoughtState.Inactive;
        }
    }

    public sealed class BarracksSleepTracker : GameComponent
    {
        private const int PollInterval = 50;
        private Dictionary<Pawn, int> sleptTicks = new Dictionary<Pawn, int>();
        private readonly Dictionary<Pawn, SleepingRoom> lastRooms = new Dictionary<Pawn, SleepingRoom>();
        private readonly List<Pawn> tmpClean = new List<Pawn>();
        private List<Pawn> scribeKeys;
        private List<int> scribeValues;

        public BarracksSleepTracker(Game game) { }

        public int GetSleptTicks(Pawn pawn)
        {
            if (pawn == null) return 0;
            int ticks;
            return sleptTicks.TryGetValue(pawn, out ticks) ? ticks : 0;
        }

        public override void GameComponentTick()
        {
            if (Find.TickManager == null || Find.TickManager.TicksGame % PollInterval != 0) return;

            List<Map> maps = Find.Maps;
            if (maps == null) return;

            for (int m = 0; m < maps.Count; m++)
            {
                Map map = maps[m];
                if (map == null || map.mapPawns == null) continue;
                List<Pawn> colonists = map.mapPawns.FreeColonistsSpawned;
                for (int i = 0; i < colonists.Count; i++)
                {
                    ProcessPawn(colonists[i]);
                }
            }
        }

        private void ProcessPawn(Pawn pawn)
        {
            if (pawn == null || pawn.Dead || pawn.Destroyed) return;

            bool asleepInBed = pawn.InBed() && pawn.jobs != null && pawn.jobs.curDriver != null && pawn.jobs.curDriver.asleep;
            if (!asleepInBed)
            {
                sleptTicks.Remove(pawn);
                lastRooms.Remove(pawn);
                return;
            }

            Building_Bed bed = pawn.CurrentBed();
            SleepingRoom room = bed == null ? SleepingRoom.Other : BarracksRoleResolver.GetRoomKind(bed.GetRoom());
            if (room == SleepingRoom.Other)
            {
                sleptTicks.Remove(pawn);
                lastRooms.Remove(pawn);
                return;
            }

            SleepingRoom prevRoom;
            int current = 0;
            if (lastRooms.TryGetValue(pawn, out prevRoom) && prevRoom == room)
            {
                sleptTicks.TryGetValue(pawn, out current);
            }
            current += PollInterval;
            sleptTicks[pawn] = current;
            lastRooms[pawn] = room;

            SleeperRole role = BarracksRoleResolver.GetSleeperRole(pawn);
            SleepReward reward = BarracksRestPolicy.GetSleepReward(role, room, current);
            if (reward == SleepReward.BarracksRest)
            {
                RefreshMemory(pawn, "TMM_Barracks_ServiceRest");
                RefreshRestHediff(pawn, "TMM_Barracks_ServiceRested");
            }
            else if (reward == SleepReward.OfficerRest)
            {
                RefreshMemory(pawn, "TMM_Barracks_OfficerRest");
            }
        }

        private static void RefreshRestHediff(Pawn pawn, string hediffDefName)
        {
            if (pawn.health == null || pawn.health.hediffSet == null) return;
            HediffDef def = DefDatabase<HediffDef>.GetNamedSilentFail(hediffDefName);
            if (def == null) return;

            Hediff existing = pawn.health.hediffSet.GetFirstHediffOfDef(def);
            if (existing != null)
            {
                HediffComp_Disappears disp = existing.TryGetComp<HediffComp_Disappears>();
                if (disp != null) disp.ticksToDisappear = disp.Props.disappearsAfterTicks.max;
                return;
            }
            pawn.health.AddHediff(def);
        }

        private static void RefreshMemory(Pawn pawn, string thoughtDefName)
        {
            if (pawn.needs == null || pawn.needs.mood == null || pawn.needs.mood.thoughts == null || pawn.needs.mood.thoughts.memories == null)
            {
                return;
            }
            ThoughtDef def = DefDatabase<ThoughtDef>.GetNamedSilentFail(thoughtDefName);
            if (def == null) return;

            MemoryThoughtHandler memories = pawn.needs.mood.thoughts.memories;
            Thought_Memory existing = memories.GetFirstMemoryOfDef(def);
            if (existing != null)
            {
                existing.age = 0;
                return;
            }
            memories.TryGainMemory(def);
        }

        public override void ExposeData()
        {
            base.ExposeData();
            if (Scribe.mode == LoadSaveMode.Saving)
            {
                tmpClean.Clear();
                foreach (KeyValuePair<Pawn, int> kv in sleptTicks)
                {
                    if (kv.Key == null || kv.Key.Destroyed || kv.Key.Dead) tmpClean.Add(kv.Key);
                }
                for (int i = 0; i < tmpClean.Count; i++) sleptTicks.Remove(tmpClean[i]);
            }

            Scribe_Collections.Look(ref sleptTicks, "TMM_barracksSleptTicks", LookMode.Reference, LookMode.Value, ref scribeKeys, ref scribeValues);
            if (Scribe.mode == LoadSaveMode.PostLoadInit && sleptTicks == null)
            {
                sleptTicks = new Dictionary<Pawn, int>();
            }
        }
    }
}
