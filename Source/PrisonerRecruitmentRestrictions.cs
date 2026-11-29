using System;
using System.Collections.Generic;
using System.Reflection;
using HarmonyLib;
using RimWorld;
using UnityEngine;
using Verse;
using Verse.AI;

namespace TurboMegaMod
{
    public static class PrisonerRecruitmentRestrictions
    {
        public static bool IsAngel(Pawn pawn)
        {
            if (pawn == null) return false;
            if (SignatureGearUtil.IsAngel(pawn)) return true;
            if (pawn.Faction != null && pawn.Faction.def != null && pawn.Faction.def.defName == "TMM_HeavenFaction") return true;
            if (pawn.kindDef != null && pawn.kindDef.defName != null &&
                (pawn.kindDef.defName.IndexOf("Angel", StringComparison.OrdinalIgnoreCase) >= 0 ||
                 pawn.kindDef.defName.IndexOf("Heaven", StringComparison.OrdinalIgnoreCase) >= 0))
            {
                return true;
            }
            return false;
        }

        public static bool IsDemon(Pawn pawn)
        {
            if (pawn == null) return false;
            if (SignatureGearUtil.IsDemon(pawn)) return true;
            if (pawn.Faction != null && pawn.Faction.def != null && pawn.Faction.def.defName == "TMM_HellFaction") return true;
            if (pawn.kindDef != null && pawn.kindDef.defName != null &&
                (pawn.kindDef.defName.IndexOf("Demon", StringComparison.OrdinalIgnoreCase) >= 0 ||
                 pawn.kindDef.defName.IndexOf("Hell", StringComparison.OrdinalIgnoreCase) >= 0))
            {
                return true;
            }
            return false;
        }

        public static bool IsLeviathan(Pawn pawn)
        {
            if (pawn == null) return false;
            if (LegendaryUtil.IsLeviathan(pawn)) return true;
            if (pawn.kindDef != null && pawn.kindDef.defName != null &&
                pawn.kindDef.defName.IndexOf("Leviathan", StringComparison.OrdinalIgnoreCase) >= 0)
            {
                return true;
            }
            return false;
        }

        public static bool IsFeralGhoul(Pawn pawn)
        {
            if (pawn == null) return false;
            if (pawn.MentalStateDef != null && pawn.MentalStateDef.defName == "TMM_MentalState_FeralGhoul") return true;
            if (pawn.MentalState is MentalState_FeralGhoul) return true;

            bool isGhoul = SupernaturalGeneUtil.IsGhoul(pawn)
                || (pawn.kindDef != null && pawn.kindDef.defName != null && pawn.kindDef.defName.IndexOf("Ghoul", StringComparison.OrdinalIgnoreCase) >= 0);
            if (!isGhoul) return false;

            if (pawn.IsWildMan()) return true;
            if (pawn.kindDef != null && pawn.kindDef.defName != null &&
                pawn.kindDef.defName.IndexOf("Feral", StringComparison.OrdinalIgnoreCase) >= 0)
            {
                return true;
            }
            return false;
        }

        public static bool IsBlocked(Pawn pawn, out string reasonKey)
        {
            if (IsAngel(pawn))
            {
                reasonKey = "TMM_Prison_BlockedAngel";
                return true;
            }
            if (IsDemon(pawn))
            {
                reasonKey = "TMM_Prison_BlockedDemon";
                return true;
            }
            if (IsLeviathan(pawn))
            {
                reasonKey = "TMM_Prison_BlockedLeviathan";
                return true;
            }
            if (IsFeralGhoul(pawn))
            {
                reasonKey = "TMM_Prison_BlockedFeralGhoul";
                return true;
            }
            reasonKey = null;
            return false;
        }

        public static bool IsBlocked(Pawn pawn)
        {
            string unused;
            return IsBlocked(pawn, out unused);
        }

        public static bool IsRestrictedMode(PrisonerInteractionModeDef mode)
        {
            if (mode == null) return false;
            return mode == PrisonerInteractionModeDefOf.AttemptRecruit
                || mode == PrisonerInteractionModeDefOf.Enslave
                || mode == PrisonerInteractionModeDefOf.ReduceWill;
        }

        internal static void SanitizeGuestMode(Pawn_GuestTracker guest, Pawn pawn)
        {
            if (guest == null || pawn == null) return;
            if (!IsBlocked(pawn)) return;
            if (IsRestrictedMode(guest.ExclusiveInteractionMode))
            {
                guest.SetExclusiveInteraction(PrisonerInteractionModeDefOf.MaintainOnly);
            }
        }
    }

    [StaticConstructorOnStartup]
    public static class PrisonerRestrictionsHarmony
    {
        static PrisonerRestrictionsHarmony()
        {
            var harmony = new Harmony("colonyproject.integrated.prisonerrestrictions");

            PropertyInfo recruitableProp = AccessTools.Property(typeof(Pawn_GuestTracker), "Recruitable");
            if (recruitableProp != null && recruitableProp.GetGetMethod() != null)
            {
                harmony.Patch(recruitableProp.GetGetMethod(), postfix: new HarmonyMethod(typeof(PrisonerRestrictionsHarmony), "Postfix_Recruitable"));
            }

            MethodInfo setExcl = AccessTools.Method(typeof(Pawn_GuestTracker), "SetExclusiveInteraction", new[] { typeof(PrisonerInteractionModeDef) });
            if (setExcl != null)
            {
                harmony.Patch(setExcl, prefix: new HarmonyMethod(typeof(PrisonerRestrictionsHarmony), "Prefix_SetExclusiveInteraction"));
            }

            MethodInfo expose = AccessTools.Method(typeof(Pawn_GuestTracker), "ExposeData");
            if (expose != null)
            {
                harmony.Patch(expose, postfix: new HarmonyMethod(typeof(PrisonerRestrictionsHarmony), "Postfix_GuestExposeData"));
            }

            MethodInfo chatJob = AccessTools.Method(typeof(WorkGiver_Warden_Chat), "JobOnThing", new[] { typeof(Pawn), typeof(Thing), typeof(bool) });
            if (chatJob != null)
            {
                harmony.Patch(chatJob, prefix: new HarmonyMethod(typeof(PrisonerRestrictionsHarmony), "Prefix_WardenChatOrEnslave"));
            }

            MethodInfo enslaveJob = AccessTools.Method(typeof(WorkGiver_Warden_Enslave), "JobOnThing", new[] { typeof(Pawn), typeof(Thing), typeof(bool) });
            if (enslaveJob != null)
            {
                harmony.Patch(enslaveJob, prefix: new HarmonyMethod(typeof(PrisonerRestrictionsHarmony), "Prefix_WardenChatOrEnslave"));
            }

            MethodInfo interacted = AccessTools.Method(typeof(InteractionWorker_RecruitAttempt), "Interacted");
            if (interacted != null)
            {
                harmony.Patch(interacted, prefix: new HarmonyMethod(typeof(PrisonerRestrictionsHarmony), "Prefix_RecruitInteracted"));
            }

            MethodInfo doPrisonerTab = AccessTools.Method(typeof(ITab_Pawn_Visitor), "DoPrisonerTab", new[] { typeof(bool), typeof(Listing_Standard) });
            if (doPrisonerTab != null)
            {
                harmony.Patch(doPrisonerTab, postfix: new HarmonyMethod(typeof(PrisonerRestrictionsHarmony), "Postfix_DoPrisonerTab"));
            }

            MethodInfo modeChanged = AccessTools.Method(typeof(ITab_Pawn_Visitor), "InteractionModeChanged", new[] { typeof(PrisonerInteractionModeDef) });
            if (modeChanged != null)
            {
                harmony.Patch(modeChanged, prefix: new HarmonyMethod(typeof(PrisonerRestrictionsHarmony), "Prefix_InteractionModeChanged"));
            }
        }

        private static Pawn GetGuestPawn(Pawn_GuestTracker guest)
        {
            return guest == null ? null : Traverse.Create(guest).Field("pawn").GetValue<Pawn>();
        }

        private static void Postfix_Recruitable(Pawn_GuestTracker __instance, ref bool __result)
        {
            if (!__result) return;
            Pawn pawn = GetGuestPawn(__instance);
            if (PrisonerRecruitmentRestrictions.IsBlocked(pawn))
            {
                __result = false;
            }
        }

        private static void Prefix_SetExclusiveInteraction(Pawn_GuestTracker __instance, ref PrisonerInteractionModeDef def)
        {
            if (!PrisonerRecruitmentRestrictions.IsRestrictedMode(def)) return;
            Pawn pawn = GetGuestPawn(__instance);
            if (PrisonerRecruitmentRestrictions.IsBlocked(pawn))
            {
                def = PrisonerInteractionModeDefOf.MaintainOnly;
            }
        }

        private static void Postfix_GuestExposeData(Pawn_GuestTracker __instance)
        {
            if (Scribe.mode != LoadSaveMode.PostLoadInit) return;
            Pawn pawn = GetGuestPawn(__instance);
            PrisonerRecruitmentRestrictions.SanitizeGuestMode(__instance, pawn);
        }

        private static bool Prefix_WardenChatOrEnslave(Thing t, ref Job __result)
        {
            Pawn prisoner = t as Pawn;
            if (prisoner == null || !prisoner.IsPrisonerOfColony) return true;
            if (!PrisonerRecruitmentRestrictions.IsBlocked(prisoner)) return true;

            if (prisoner.guest != null && PrisonerRecruitmentRestrictions.IsRestrictedMode(prisoner.guest.ExclusiveInteractionMode))
            {
                prisoner.guest.SetExclusiveInteraction(PrisonerInteractionModeDefOf.MaintainOnly);
                __result = null;
                return false;
            }
            return true;
        }

        private static bool Prefix_RecruitInteracted(Pawn recipient)
        {
            if (recipient != null && recipient.IsPrisonerOfColony && PrisonerRecruitmentRestrictions.IsBlocked(recipient))
            {
                return false;
            }
            return true;
        }

        private static void Postfix_DoPrisonerTab(ITab_Pawn_Visitor __instance, Listing_Standard listing)
        {
            if (__instance == null || listing == null) return;
            Pawn selPawn = Traverse.Create(__instance).Property("SelPawn").GetValue<Pawn>();
            string reasonKey;
            if (PrisonerRecruitmentRestrictions.IsBlocked(selPawn, out reasonKey))
            {
                GUI.color = new Color(1f, 0.8f, 0.3f);
                listing.Label(reasonKey.Translate());
                GUI.color = Color.white;
            }
        }

        private static bool Prefix_InteractionModeChanged(ITab_Pawn_Visitor __instance, PrisonerInteractionModeDef newMode)
        {
            if (__instance == null || !PrisonerRecruitmentRestrictions.IsRestrictedMode(newMode)) return true;
            Pawn selPawn = Traverse.Create(__instance).Property("SelPawn").GetValue<Pawn>();
            string reasonKey;
            if (PrisonerRecruitmentRestrictions.IsBlocked(selPawn, out reasonKey))
            {
                Messages.Message(reasonKey.Translate(), selPawn, MessageTypeDefOf.RejectInput, false);
                return false;
            }
            return true;
        }
    }
}
