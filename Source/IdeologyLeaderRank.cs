using System;
using System.Collections.Generic;
using HarmonyLib;
using RimWorld;
using Verse;

namespace TurboMegaMod
{
    /// <summary>
    /// Автоматическое повышение ранга действующего лидера поселения (Ideology)
    /// и пересчёт ранга при потере лидерства.
    /// </summary>
    [StaticConstructorOnStartup]
    public static class IdeologyLeaderRank
    {
        static IdeologyLeaderRank()
        {
            var harmony = new Harmony("colonyproject.integrated.ideologyleaderrank");
            harmony.Patch(
                AccessTools.Method(typeof(ColonyRoles), "Assign"),
                postfix: new HarmonyMethod(typeof(IdeologyLeaderRank), "PostColonyRoleAssign"));
            harmony.Patch(
                AccessTools.Method(typeof(ColonyRoles), "LoadedGame"),
                postfix: new HarmonyMethod(typeof(IdeologyLeaderRank), "PostLoadedGame"));
            harmony.Patch(
                AccessTools.Method(typeof(Precept_Role), "Notify_PawnAssigned"),
                postfix: new HarmonyMethod(typeof(IdeologyLeaderRank), "PostIdeoRoleAssigned"));
            harmony.Patch(
                AccessTools.Method(typeof(Precept_Role), "Notify_PawnUnassigned"),
                postfix: new HarmonyMethod(typeof(IdeologyLeaderRank), "PostIdeoRoleUnassigned"));
        }

        public static bool IsLeaderRole(Precept_Role role)
        {
            return ModsConfig.IdeologyActive
                && role != null
                && PreceptDefOf.IdeoRole_Leader != null
                && role.def == PreceptDefOf.IdeoRole_Leader;
        }

        public static bool IsColonyLeader(Pawn pawn)
        {
            if (!ModsConfig.IdeologyActive || pawn == null || pawn.Dead) return false;
            if (Faction.OfPlayer == null || pawn.Faction != Faction.OfPlayer) return false;
            if (pawn.Ideo == null || PreceptDefOf.IdeoRole_Leader == null) return false;

            Precept_Role role = pawn.Ideo.GetRole(pawn);
            return role != null && role.def == PreceptDefOf.IdeoRole_Leader;
        }

        public static void ApplyMaxRankForLeader(Pawn pawn)
        {
            if (!IsColonyLeader(pawn)) return;
            ColonyRoles roles = ColonyRoles.Instance;
            if (roles == null) return;

            ColonyRoleAssignment assignment = roles.For(pawn);
            if (assignment == null || assignment.role == null || assignment.role.ranks.NullOrEmpty()) return;

            int maxRank = assignment.role.ranks.Count - 1;
            if (assignment.rank == maxRank) return;

            ColonyRank previousRank = assignment.Rank;
            assignment.rank = maxRank;
            assignment.readyNotifiedFor = -1;

            if (assignment.Rank != null)
            {
                ColonyRankUniforms.ApplyUniformPolicy(pawn, assignment.role, assignment.Rank, previousRank);
            }
        }

        public static void RecalculateRankOnLeadershipLoss(Pawn pawn)
        {
            if (pawn == null || IsColonyLeader(pawn)) return;
            ColonyRoles roles = ColonyRoles.Instance;
            if (roles == null) return;

            ColonyRoleAssignment assignment = roles.For(pawn);
            if (assignment == null || assignment.role == null || assignment.role.ranks.NullOrEmpty()) return;

            int targetRank = ComputeHighestEligibleRank(pawn, assignment.role);
            if (assignment.rank == targetRank) return;

            ColonyRank previousRank = assignment.Rank;
            assignment.rank = targetRank;
            assignment.readyNotifiedFor = -1;

            if (assignment.Rank != null)
            {
                ColonyRankUniforms.ApplyUniformPolicy(pawn, assignment.role, assignment.Rank, previousRank);
            }
        }

        /// <summary>
        /// Вычисляет наивысший ранг по обычным критериям (навык + запись).
        /// Если расчёт нельзя надёжно выполнить (нет skills или нужных records), возвращает 0 (первый ранг).
        /// </summary>
        public static int ComputeHighestEligibleRank(Pawn pawn, ColonyRoleDef role)
        {
            if (pawn == null || role == null || role.ranks.NullOrEmpty()) return 0;
            if (pawn.skills == null || role.skill == null) return 0;

            for (int i = 0; i < role.ranks.Count; i++)
            {
                if (role.ranks[i].record != null && pawn.records == null)
                {
                    return 0;
                }
            }

            int skill = ColonyPromotion.SkillLevel(pawn, role);
            int highest = 0;
            for (int i = 1; i < role.ranks.Count; i++)
            {
                ColonyRank r = role.ranks[i];
                if (skill < r.skillMin) break;
                if (r.record != null && ColonyPromotion.RecordValue(pawn, r.record) < r.recordMin) break;
                highest = i;
            }
            return highest;
        }

        private static void PostColonyRoleAssign(Pawn p, ColonyRoleDef role)
        {
            if (role == null) return;
            ApplyMaxRankForLeader(p);
        }

        private static void PostLoadedGame(ColonyRoles __instance)
        {
            if (!ModsConfig.IdeologyActive || __instance == null) return;
            foreach (ColonyRoleAssignment assignment in __instance.All)
            {
                if (assignment != null && assignment.pawn != null && IsColonyLeader(assignment.pawn))
                {
                    ApplyMaxRankForLeader(assignment.pawn);
                }
            }
        }

        private static void PostIdeoRoleAssigned(Precept_Role __instance, Pawn newPawn)
        {
            if (!IsLeaderRole(__instance)) return;
            ApplyMaxRankForLeader(newPawn);
        }

        private static void PostIdeoRoleUnassigned(Precept_Role __instance, Pawn oldPawn)
        {
            if (!IsLeaderRole(__instance)) return;
            RecalculateRankOnLeadershipLoss(oldPawn);
        }
    }
}
