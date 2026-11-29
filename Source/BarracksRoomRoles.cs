using System;
using System.Collections.Generic;
using System.Reflection;
using System.Text;
using HarmonyLib;
using RimWorld;
using Verse;

namespace TurboMegaMod
{
    internal static class BarracksRoomRoleHelper
    {
        internal const string BunkBedDefName = "TMM_BunkBed";
        internal const string OfficerBedDefName = "TMM_OfficerBed";

        internal static bool IsGuestBed(Building_Bed bed)
        {
            if (bed == null) return false;
            return bed.GetType().FullName == "Hospitality.Building_GuestBed";
        }

        internal static bool IsBunkBed(Building_Bed bed)
        {
            return bed != null && bed.def != null && bed.def.defName == BunkBedDefName;
        }

        internal static bool IsOfficerBed(Building_Bed bed)
        {
            return bed != null && bed.def != null && bed.def.defName == OfficerBedDefName;
        }
    }

    public class RoomRoleWorker_MilitaryBarracks : RoomRoleWorker
    {
        public override float GetScore(Room room)
        {
            if (room == null) return 0f;

            int humanlikeBeds = 0;
            int nonMedicalBeds = 0;
            bool hasBunkBed = false;

            List<Thing> things = room.ContainedAndAdjacentThings;
            for (int i = 0; i < things.Count; i++)
            {
                Building_Bed bed = things[i] as Building_Bed;
                if (bed == null || bed.def == null || bed.def.building == null) continue;
                if (!bed.def.building.bed_humanlike) continue;
                if (bed.ForPrisoners) return 0f;
                if (BarracksRoomRoleHelper.IsGuestBed(bed)) return 0f;
                if (!bed.def.building.bed_countsForBedroomOrBarracks) continue;

                humanlikeBeds++;
                if (!bed.Medical) nonMedicalBeds++;
                if (BarracksRoomRoleHelper.IsBunkBed(bed)) hasBunkBed = true;
            }

            if (!hasBunkBed || humanlikeBeds == 0 || nonMedicalBeds == 0) return 0f;
            return nonMedicalBeds * 105000f;
        }
    }

    public class RoomRoleWorker_OfficerQuarters : RoomRoleWorker
    {
        public override float GetScore(Room room)
        {
            if (room == null) return 0f;

            int humanlikeBeds = 0;
            Building_Bed soleBed = null;

            List<Thing> things = room.ContainedAndAdjacentThings;
            for (int i = 0; i < things.Count; i++)
            {
                Building_Bed bed = things[i] as Building_Bed;
                if (bed == null || bed.def == null || bed.def.building == null) continue;
                if (!bed.def.building.bed_humanlike) continue;
                if (bed.ForPrisoners) return 0f;
                if (BarracksRoomRoleHelper.IsGuestBed(bed)) return 0f;
                if (!bed.def.building.bed_countsForBedroomOrBarracks) continue;

                humanlikeBeds++;
                soleBed = bed;
                if (humanlikeBeds > 1) return 0f;
            }

            if (humanlikeBeds != 1 || soleBed == null || soleBed.Medical) return 0f;
            if (!BarracksRoomRoleHelper.IsOfficerBed(soleBed)) return 0f;

            return 105000f;
        }
    }

    public class Building_OfficerBed : Building_Bed
    {
        public override IEnumerable<Gizmo> GetGizmos()
        {
            string guestLabel = "CommandBedSetAsGuestLabel".CanTranslate()
                ? "CommandBedSetAsGuestLabel".Translate().ToString()
                : null;

            foreach (Gizmo gizmo in base.GetGizmos())
            {
                Command_Toggle toggle = gizmo as Command_Toggle;
                if (guestLabel != null && toggle != null && toggle.defaultLabel == guestLabel)
                {
                    continue;
                }
                yield return gizmo;
            }
        }

        public override string GetInspectString()
        {
            var sb = new StringBuilder(base.GetInspectString());
            if (Spawned)
            {
                Room room = this.GetRoom();
                if (room != null && !room.PsychologicallyOutdoors)
                {
                    sb.AppendLine();
                    if (ForPrisoners || Medical || (room.Role != null && (room.Role.defName == "PrisonCell" || room.Role.defName == "PrisonBarracks" || room.Role.defName == "Hospital" || room.Role.defName == "GuestRoom")))
                    {
                        sb.Append("TMM_Room_OfficerInactiveService".Translate());
                    }
                    else if (room.Role != null && room.Role.defName == "TMM_OfficerQuarters")
                    {
                        sb.Append("TMM_Room_OfficerActive".Translate());
                    }
                    else
                    {
                        sb.Append("TMM_Room_OfficerInactiveOtherBeds".Translate());
                    }
                }
            }
            return sb.ToString().TrimEnd();
        }
    }

    [StaticConstructorOnStartup]
    public static class BarracksRoomRolesHarmony
    {
        static BarracksRoomRolesHarmony()
        {
            Type guestBedType = AccessTools.TypeByName("Hospitality.Building_GuestBed");
            if (guestBedType != null)
            {
                MethodInfo swapMethod = AccessTools.Method(guestBedType, "Swap", new[] { typeof(Building_Bed) });
                if (swapMethod != null)
                {
                    var harmony = new Harmony("colonyproject.integrated.barracks.roomroles");
                    harmony.Patch(swapMethod, prefix: new HarmonyMethod(typeof(BarracksRoomRolesHarmony), "GuestBed_Swap_Prefix"));
                }
            }
        }

        private static bool GuestBed_Swap_Prefix(Building_Bed bed)
        {
            return !(bed is Building_OfficerBed) && !BarracksRoomRoleHelper.IsBunkBed(bed);
        }
    }
}
