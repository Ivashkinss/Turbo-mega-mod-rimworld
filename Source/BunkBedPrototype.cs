using System;
using System.Collections.Generic;
using System.Text;
using HarmonyLib;
using RimWorld;
using Verse;

namespace TurboMegaMod
{
    public class Building_BunkBed : Building_Bed
    {
        private Pawn lowerTierPawn;
        private Pawn upperTierPawn;
        private int pendingAssignTier = -1;

        public Pawn LowerTierPawn { get { return lowerTierPawn; } }
        public Pawn UpperTierPawn { get { return upperTierPawn; } }

        public int GetTierOf(Pawn pawn)
        {
            if (pawn == null) return -1;
            if (lowerTierPawn == pawn) return 0;
            if (upperTierPawn == pawn) return 1;
            return -1;
        }

        public Pawn GetPawnAtTier(int tier)
        {
            if (tier == 0) return lowerTierPawn;
            if (tier == 1) return upperTierPawn;
            return null;
        }

        public bool CanAssignPawnToTier(Pawn pawn)
        {
            if (pawn == null || pawn.Destroyed || pawn.Dead) return false;
            if (pawn.ownership == null) return false;
            if (ForPrisoners || Medical) return false;
            if (!RestUtility.CanUseBedEver(pawn, def)) return false;
            if (pawn.RaceProps == null || !pawn.RaceProps.Humanlike) return false;
            if (Faction != null && pawn.Faction != Faction) return false;
            if (CompAssignableToPawn == null || !CompAssignableToPawn.CanAssignTo(pawn).Accepted) return false;
            if (CompAssignableToPawn.IdeoligionForbids(pawn)) return false;
            return true;
        }

        public bool AssignToTier(Pawn pawn, int tier)
        {
            if (tier != 0 && tier != 1) return false;
            if (!CanAssignPawnToTier(pawn)) return false;

            Pawn existingOnTarget = GetPawnAtTier(tier);
            if (existingOnTarget == pawn)
            {
                return pawn.ownership.OwnedBed == this
                    && CompAssignableToPawn.AssignedPawnsForReading.Contains(pawn);
            }

            int oldTierOfPawn = GetTierOf(pawn);
            if (oldTierOfPawn >= 0 && pawn.ownership.OwnedBed == this)
            {
                if (existingOnTarget != null && existingOnTarget.ownership != null && existingOnTarget.ownership.OwnedBed == this)
                {
                    existingOnTarget.ownership.UnclaimBed();
                }

                if (oldTierOfPawn == 0) lowerTierPawn = null;
                else upperTierPawn = null;

                if (tier == 0) lowerTierPawn = pawn;
                else upperTierPawn = pawn;

                return GetTierOf(pawn) == tier
                    && pawn.ownership.OwnedBed == this
                    && CompAssignableToPawn.AssignedPawnsForReading.Contains(pawn);
            }

            Pawn prevTarget = existingOnTarget;
            Building_Bed prevPawnBed = pawn.ownership.OwnedBed;
            Building_BunkBed prevBunk = prevPawnBed as Building_BunkBed;
            int prevPawnTier = prevBunk != null ? prevBunk.GetTierOf(pawn) : -1;

            if (prevTarget != null && prevTarget.ownership != null && prevTarget.ownership.OwnedBed == this)
            {
                prevTarget.ownership.UnclaimBed();
            }

            pendingAssignTier = tier;
            bool claimed = false;
            try
            {
                claimed = pawn.ownership.ClaimBedIfNonMedical(this);
            }
            finally
            {
                pendingAssignTier = -1;
            }

            if (claimed)
            {
                if (tier == 0) lowerTierPawn = pawn;
                else upperTierPawn = pawn;
            }

            bool ok = claimed
                && GetTierOf(pawn) == tier
                && pawn.ownership.OwnedBed == this
                && CompAssignableToPawn.AssignedPawnsForReading.Contains(pawn);

            if (!ok)
            {
                if (pawn.ownership.OwnedBed == this)
                {
                    pawn.ownership.UnclaimBed();
                }
                if (prevPawnBed != null && prevPawnBed != this && prevPawnBed.Spawned)
                {
                    if (prevBunk != null && prevPawnTier >= 0)
                    {
                        prevBunk.AssignToTier(pawn, prevPawnTier);
                    }
                    else
                    {
                        pawn.ownership.ClaimBedIfNonMedical(prevPawnBed);
                    }
                }
                if (prevTarget != null && prevTarget.ownership != null && prevTarget.ownership.OwnedBed != this)
                {
                    pendingAssignTier = tier;
                    try
                    {
                        if (prevTarget.ownership.ClaimBedIfNonMedical(this))
                        {
                            if (tier == 0) lowerTierPawn = prevTarget;
                            else upperTierPawn = prevTarget;
                        }
                    }
                    finally
                    {
                        pendingAssignTier = -1;
                    }
                }
                return false;
            }

            return true;
        }

        public void UnassignTier(int tier)
        {
            Pawn existing = GetPawnAtTier(tier);
            if (tier == 0) lowerTierPawn = null;
            else if (tier == 1) upperTierPawn = null;

            if (existing != null && existing.ownership != null && existing.ownership.OwnedBed == this)
            {
                existing.ownership.UnclaimBed();
            }
        }

        internal void OnPawnForceAdded(Pawn pawn)
        {
            if (pawn == null || GetTierOf(pawn) >= 0) return;
            if (pendingAssignTier == 0 && lowerTierPawn == null)
            {
                lowerTierPawn = pawn;
                return;
            }
            if (pendingAssignTier == 1 && upperTierPawn == null)
            {
                upperTierPawn = pawn;
                return;
            }
            if (lowerTierPawn == null) lowerTierPawn = pawn;
            else if (upperTierPawn == null) upperTierPawn = pawn;
        }

        internal void OnPawnForceRemoved(Pawn pawn)
        {
            if (pawn == null) return;
            if (lowerTierPawn == pawn) lowerTierPawn = null;
            if (upperTierPawn == pawn) upperTierPawn = null;
        }

        public override void ExposeData()
        {
            base.ExposeData();
            Scribe_References.Look(ref lowerTierPawn, "TMM_lowerTierPawn");
            Scribe_References.Look(ref upperTierPawn, "TMM_upperTierPawn");

            if (Scribe.mode == LoadSaveMode.PostLoadInit)
            {
                ReconcileTierOwners();
            }
        }

        public void ReconcileTierOwners()
        {
            if (lowerTierPawn != null && (lowerTierPawn.Destroyed || lowerTierPawn.Dead || lowerTierPawn.ownership == null || lowerTierPawn.ownership.OwnedBed != this))
            {
                lowerTierPawn = null;
            }
            if (upperTierPawn != null && (upperTierPawn.Destroyed || upperTierPawn.Dead || upperTierPawn.ownership == null || upperTierPawn.ownership.OwnedBed != this))
            {
                upperTierPawn = null;
            }

            CompAssignableToPawn comp = CompAssignableToPawn;
            List<Pawn> assigned = comp != null ? comp.AssignedPawnsForReading : null;
            if (assigned == null) return;
            for (int i = 0; i < assigned.Count; i++)
            {
                OnPawnForceAdded(assigned[i]);
            }
        }

        public override void DeSpawn(DestroyMode mode = DestroyMode.Vanish)
        {
            if (mode != DestroyMode.Vanish)
            {
                lowerTierPawn = null;
                upperTierPawn = null;
            }
            base.DeSpawn(mode);
        }

        public override string GetInspectString()
        {
            var sb = new StringBuilder(base.GetInspectString());
            string lowerName = lowerTierPawn != null ? lowerTierPawn.LabelShortCap : "Unowned".Translate().ToString();
            string upperName = upperTierPawn != null ? upperTierPawn.LabelShortCap : "Unowned".Translate().ToString();
            sb.AppendLine();
            sb.Append("Lower bunk: ").Append(lowerName).Append(" | Upper bunk: ").Append(upperName);
            return sb.ToString().TrimEnd();
        }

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

            if (Faction == Faction.OfPlayer && !ForPrisoners)
            {
                yield return BuildTierGizmo(0, "Assign lower bunk");
                yield return BuildTierGizmo(1, "Assign upper bunk");
            }
        }

        private Command_Action BuildTierGizmo(int tier, string label)
        {
            Pawn current = GetPawnAtTier(tier);
            return new Command_Action
            {
                defaultLabel = current != null ? (label + ": " + current.LabelShort) : label,
                defaultDesc = "Assign a colonist to this bunk tier.",
                action = delegate
                {
                    var options = new List<FloatMenuOption>();
                    if (current != null)
                    {
                        options.Add(new FloatMenuOption("Unassign " + current.LabelShort, delegate { UnassignTier(tier); }));
                    }
                    if (Map != null)
                    {
                        foreach (Pawn p in Map.mapPawns.FreeColonistsSpawned)
                        {
                            if (p == current) continue;
                            if (!CanAssignPawnToTier(p)) continue;
                            Pawn candidate = p;
                            options.Add(new FloatMenuOption(candidate.LabelShortCap, delegate { AssignToTier(candidate, tier); }));
                        }
                    }
                    if (options.Count == 0)
                    {
                        options.Add(new FloatMenuOption("No available colonists", null));
                    }
                    Find.WindowStack.Add(new FloatMenu(options));
                }
            };
        }
    }

    [StaticConstructorOnStartup]
    public static class BunkBedHarmonyPatches
    {
        static BunkBedHarmonyPatches()
        {
            var harmony = new Harmony("colonyproject.integrated.bunkbed.prototype");

            harmony.Patch(
                AccessTools.PropertyGetter(typeof(Building_Bed), "SleepingSlotsCount"),
                postfix: new HarmonyMethod(typeof(BunkBedHarmonyPatches), "SleepingSlotsCount_Postfix"));

            harmony.Patch(
                AccessTools.Method(typeof(Building_Bed), "GetSleepingSlotPos", new[] { typeof(int) }),
                prefix: new HarmonyMethod(typeof(BunkBedHarmonyPatches), "GetSleepingSlotPos_Prefix"));

            harmony.Patch(
                AccessTools.Method(typeof(Building_Bed), "GetFootSlotPos", new[] { typeof(int) }),
                prefix: new HarmonyMethod(typeof(BunkBedHarmonyPatches), "GetFootSlotPos_Prefix"));

            harmony.Patch(
                AccessTools.Method(typeof(Building_Bed), "IsOwner", new[] { typeof(Pawn), typeof(int?).MakeByRefType() }),
                prefix: new HarmonyMethod(typeof(BunkBedHarmonyPatches), "IsOwner_Prefix"));

            harmony.Patch(
                AccessTools.PropertyGetter(typeof(CompAssignableToPawn), "MaxAssignedPawnsCount"),
                postfix: new HarmonyMethod(typeof(BunkBedHarmonyPatches), "MaxAssignedPawnsCount_Postfix"));

            harmony.Patch(
                AccessTools.Method(typeof(CompAssignableToPawn_Bed), "CanAssignTo", new[] { typeof(Pawn) }),
                prefix: new HarmonyMethod(typeof(BunkBedHarmonyPatches), "CanAssignTo_Prefix"));

            harmony.Patch(
                AccessTools.Method(typeof(CompAssignableToPawn), "ForceAddPawn"),
                postfix: new HarmonyMethod(typeof(BunkBedHarmonyPatches), "ForceAddPawn_Postfix"));

            harmony.Patch(
                AccessTools.Method(typeof(CompAssignableToPawn), "ForceRemovePawn"),
                postfix: new HarmonyMethod(typeof(BunkBedHarmonyPatches), "ForceRemovePawn_Postfix"));

            harmony.Patch(
                AccessTools.Method(typeof(CompAssignableToPawn_Bed), "IdeoligionForbids"),
                prefix: new HarmonyMethod(typeof(BunkBedHarmonyPatches), "IdeoligionForbids_Prefix"));

            harmony.Patch(
                AccessTools.Method(typeof(LovePartnerRelationUtility), "GetMostDislikedNonPartnerBedOwner"),
                prefix: new HarmonyMethod(typeof(BunkBedHarmonyPatches), "GetMostDislikedNonPartnerBedOwner_Prefix"));

            harmony.Patch(
                AccessTools.Method(typeof(ThoughtWorker_SharedBed), "CurrentStateInternal"),
                prefix: new HarmonyMethod(typeof(BunkBedHarmonyPatches), "SharedBed_CurrentStateInternal_Prefix"));
        }

        private static bool IsBunkBed(Pawn p)
        {
            return p != null && p.ownership != null && p.ownership.OwnedBed is Building_BunkBed;
        }

        private static void SleepingSlotsCount_Postfix(Building_Bed __instance, ref int __result)
        {
            if (__instance is Building_BunkBed)
            {
                __result = 2;
            }
        }

        private static bool GetSleepingSlotPos_Prefix(Building_Bed __instance, int index, ref IntVec3 __result)
        {
            if (!(__instance is Building_BunkBed)) return true;

            if (index == 1)
            {
                __result = BedUtility.GetFeetSlotPos(0, __instance.Position, __instance.Rotation, __instance.def.size);
            }
            else
            {
                __result = BedUtility.GetSleepingSlotPos(0, __instance.Position, __instance.Rotation, __instance.def.size);
            }
            return false;
        }

        private static bool GetFootSlotPos_Prefix(Building_Bed __instance, int index, ref IntVec3 __result)
        {
            if (!(__instance is Building_BunkBed)) return true;

            __result = BedUtility.GetFeetSlotPos(0, __instance.Position, __instance.Rotation, __instance.def.size);
            return false;
        }

        private static bool IsOwner_Prefix(Building_Bed __instance, Pawn p, ref int? assignedSleepingSlot, ref bool __result)
        {
            Building_BunkBed bunk = __instance as Building_BunkBed;
            if (bunk == null) return true;

            int tier = bunk.GetTierOf(p);
            if (tier >= 0)
            {
                assignedSleepingSlot = tier;
                __result = true;
                return false;
            }

            assignedSleepingSlot = null;
            __result = false;
            return false;
        }

        private static void MaxAssignedPawnsCount_Postfix(CompAssignableToPawn __instance, ref int __result)
        {
            if (__instance.parent is Building_BunkBed)
            {
                __result = 2;
            }
        }

        private static bool CanAssignTo_Prefix(CompAssignableToPawn_Bed __instance, Pawn pawn, ref AcceptanceReport __result)
        {
            Building_BunkBed bunk = __instance.parent as Building_BunkBed;
            if (bunk == null) return true;

            if (pawn == null || pawn.RaceProps == null || !pawn.RaceProps.Humanlike || !RestUtility.CanUseBedEver(pawn, bunk.def))
            {
                __result = AcceptanceReport.WasRejected;
                return false;
            }
            return true;
        }

        private static void ForceAddPawn_Postfix(CompAssignableToPawn __instance, Pawn pawn)
        {
            Building_BunkBed bunk = __instance.parent as Building_BunkBed;
            if (bunk != null)
            {
                bunk.OnPawnForceAdded(pawn);
            }
        }

        private static void ForceRemovePawn_Postfix(CompAssignableToPawn __instance, Pawn pawn)
        {
            Building_BunkBed bunk = __instance.parent as Building_BunkBed;
            if (bunk != null)
            {
                bunk.OnPawnForceRemoved(pawn);
            }
        }

        private static bool IdeoligionForbids_Prefix(CompAssignableToPawn_Bed __instance, ref bool __result)
        {
            if (!(__instance.parent is Building_BunkBed)) return true;
            __result = false;
            return false;
        }

        private static bool GetMostDislikedNonPartnerBedOwner_Prefix(Pawn p, ref Pawn __result)
        {
            if (IsBunkBed(p))
            {
                __result = null;
                return false;
            }
            return true;
        }

        private static bool SharedBed_CurrentStateInternal_Prefix(Pawn p, ref ThoughtState __result)
        {
            if (IsBunkBed(p))
            {
                __result = ThoughtState.Inactive;
                return false;
            }
            return true;
        }
    }
}
