namespace TurboMegaMod.Barracks
{
    public enum SleeperRole
    {
        Civilian = 0,
        ServiceMember = 1,
        Officer = 2
    }

    public enum SleepingRoom
    {
        Other = 0,
        MilitaryBarracks = 1,
        OfficerQuarters = 2
    }

    public enum SleepReward
    {
        None = 0,
        BarracksRest = 1,
        OfficerRest = 2
    }

    public static class BarracksRestPolicy
    {
        // Временный порог длительности сна для прототипа.
        public const int MinimumSleepTicksForReward = 7500;

        public static bool HasCivilianAssignmentPenalty(SleeperRole role, SleepingRoom assignedRoom)
        {
            return role == SleeperRole.Civilian && assignedRoom == SleepingRoom.MilitaryBarracks;
        }

        public static SleepReward GetSleepReward(SleeperRole role, SleepingRoom actualRoom, int sleptTicks)
        {
            if (sleptTicks < MinimumSleepTicksForReward)
            {
                return SleepReward.None;
            }

            if (role == SleeperRole.ServiceMember && actualRoom == SleepingRoom.MilitaryBarracks)
            {
                return SleepReward.BarracksRest;
            }

            if (role == SleeperRole.Officer && actualRoom == SleepingRoom.OfficerQuarters)
            {
                return SleepReward.OfficerRest;
            }

            return SleepReward.None;
        }
    }
}
