// Only installed in an isolated disposable game profile.
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using HarmonyLib;
using RimWorld;
using TurboMegaMod;
using Verse;

[StaticConstructorOnStartup]
public static class PrisonerRestrictionsProbeLaunch
{
    static PrisonerRestrictionsProbeLaunch()
    {
        if (Environment.GetCommandLineArgs().Contains("-tmm-prison-restrict-reload"))
        {
            LongEventHandler.ExecuteWhenFinished(() => GameDataSaveLoader.LoadGame("TMM-PrisonRestrict"));
        }
    }
}

public sealed class PrisonerRestrictionsProbe : MapComponent
{
    private int stage;
    private int tick;
    private Pawn demonPrisoner;
    private readonly List<string> checks = new List<string>();
    private readonly List<string> errors = new List<string>();

    public PrisonerRestrictionsProbe(Map map) : base(map) { }

    public override void ExposeData()
    {
        base.ExposeData();
        Scribe_References.Look(ref demonPrisoner, "pr_demon");
    }

    private static bool HasArg(string f) { return Environment.GetCommandLineArgs().Contains(f); }

    private void Assert(bool cond, string name, string detail)
    {
        checks.Add(name + "=" + cond + " (" + detail + ")");
        if (!cond) errors.Add(name + ": " + detail);
    }

    private Pawn SpawnPrisoner(XenotypeDef xeno, string factionDefName, IntVec3 pos, bool ensureRecruitable = false)
    {
        Faction fac = factionDefName == null
            ? Find.FactionManager.AllFactionsListForReading.FirstOrDefault(f => !f.IsPlayer && f.def.humanlikeFaction
                && f.def.defName != "TMM_HeavenFaction" && f.def.defName != "TMM_HellFaction"
                && f.def.defName != "TMM_MonsterClansFaction" && f.def.defName != "TMM_GhoulsFaction")
            : Find.FactionManager.AllFactionsListForReading.FirstOrDefault(f => f.def.defName == factionDefName);
        if (fac == null) fac = Find.FactionManager.AllFactionsListForReading.FirstOrDefault(f => !f.IsPlayer);

        var req = new PawnGenerationRequest(
            PawnKindDefOf.Colonist,
            fac,
            PawnGenerationContext.NonPlayer,
            -1,
            forceGenerateNewPawn: true,
            allowDead: false,
            allowDowned: false,
            canGeneratePawnRelations: false,
            forcedXenotype: xeno);
        Pawn p = PawnGenerator.GeneratePawn(req);
        GenSpawn.Spawn(p, pos, map);
        p.guest.SetGuestStatus(Faction.OfPlayer, GuestStatus.Prisoner);
        if (ensureRecruitable && p.guest != null)
        {
            p.guest.Recruitable = true;
        }
        return p;
    }

    private void CheckBlocked(string label, Pawn p, string expectedReasonKey)
    {
        string reason;
        bool blocked = PrisonerRecruitmentRestrictions.IsBlocked(p, out reason);
        bool recruitable = p.guest.Recruitable;
        p.guest.SetExclusiveInteraction(PrisonerInteractionModeDefOf.AttemptRecruit);
        bool afterRecruit = p.guest.ExclusiveInteractionMode == PrisonerInteractionModeDefOf.MaintainOnly;
        p.guest.SetExclusiveInteraction(PrisonerInteractionModeDefOf.Enslave);
        bool afterEnslave = p.guest.ExclusiveInteractionMode == PrisonerInteractionModeDefOf.MaintainOnly;
        p.guest.SetExclusiveInteraction(PrisonerInteractionModeDefOf.Release);
        bool releaseOk = p.guest.ExclusiveInteractionMode == PrisonerInteractionModeDefOf.Release;
        p.guest.SetExclusiveInteraction(PrisonerInteractionModeDefOf.MaintainOnly);

        Pawn warden = map.mapPawns.FreeColonistsSpawned.FirstOrDefault();
        var chatWg = new WorkGiver_Warden_Chat();
        var enslaveWg = new WorkGiver_Warden_Enslave();
        Traverse.Create(p.guest).Field("exclusiveInteractionMode").SetValue(PrisonerInteractionModeDefOf.AttemptRecruit);
        bool chatBlocked = chatWg.JobOnThing(warden, p, true) == null && p.guest.ExclusiveInteractionMode == PrisonerInteractionModeDefOf.MaintainOnly;
        Traverse.Create(p.guest).Field("exclusiveInteractionMode").SetValue(PrisonerInteractionModeDefOf.Enslave);
        bool enslaveBlocked = enslaveWg.JobOnThing(warden, p, true) == null && p.guest.ExclusiveInteractionMode == PrisonerInteractionModeDefOf.MaintainOnly;

        Assert(blocked && reason == expectedReasonKey && !recruitable && afterRecruit && afterEnslave && releaseOk && chatBlocked && enslaveBlocked,
            label, "reason=" + reason + ",rec=" + recruitable + ",rel=" + releaseOk);
    }

    private void CheckAllowed(string label, Pawn p)
    {
        bool blocked = PrisonerRecruitmentRestrictions.IsBlocked(p);
        bool recruitable = p.guest.Recruitable;
        p.guest.SetExclusiveInteraction(PrisonerInteractionModeDefOf.AttemptRecruit);
        bool recruitOk = p.guest.ExclusiveInteractionMode == PrisonerInteractionModeDefOf.AttemptRecruit;
        Assert(!blocked && recruitable && recruitOk, label, "blocked=" + blocked + ",rec=" + recruitable);
    }

    public override void MapComponentTick()
    {
        tick++;

        if (HasArg("-tmm-prison-restrict-fresh") && stage == 0 && tick == 10)
        {
            stage = 1;
            IntVec3 basePos = CellFinder.StandableCellNear(map.Center, map, 10);

            Pawn angel = SpawnPrisoner(DefDatabase<XenotypeDef>.GetNamed("TMM_Angel"), "TMM_HeavenFaction", basePos);
            CheckBlocked("AngelBlocked", angel, "TMM_Prison_BlockedAngel");

            demonPrisoner = SpawnPrisoner(DefDatabase<XenotypeDef>.GetNamed("TMM_Demon"), "TMM_HellFaction", basePos + new IntVec3(1, 0, 0));
            CheckBlocked("DemonBlocked", demonPrisoner, "TMM_Prison_BlockedDemon");

            Pawn leviathan = SpawnPrisoner(DefDatabase<XenotypeDef>.GetNamed("TMM_Leviathan"), "TMM_MonsterClansFaction", basePos + new IntVec3(2, 0, 0));
            CheckBlocked("LeviathanBlocked", leviathan, "TMM_Prison_BlockedLeviathan");

            Pawn regularGhoul = SpawnPrisoner(DefDatabase<XenotypeDef>.GetNamed("TMM_Ghoul"), "TMM_GhoulsFaction", basePos + new IntVec3(3, 0, 0), true);
            CheckAllowed("RegularGhoulAllowed", regularGhoul);

            Pawn feralGhoul = SpawnPrisoner(DefDatabase<XenotypeDef>.GetNamed("TMM_Ghoul"), "TMM_GhoulsFaction", basePos + new IntVec3(4, 0, 0));
            feralGhoul.mindState.mentalStateHandler.TryStartMentalState(DefDatabase<MentalStateDef>.GetNamed("TMM_MentalState_FeralGhoul"), null, true);
            CheckBlocked("FeralGhoulBlocked", feralGhoul, "TMM_Prison_BlockedFeralGhoul");

            Pawn normalHuman = SpawnPrisoner(DefDatabase<XenotypeDef>.GetNamed("Baseliner"), null, basePos + new IntVec3(5, 0, 0), true);
            CheckAllowed("NormalPrisonerAllowed", normalHuman);

            // Simulate legacy save with pre-assigned AttemptRecruit on Demon
            Traverse.Create(demonPrisoner.guest).Field("exclusiveInteractionMode").SetValue(PrisonerInteractionModeDefOf.AttemptRecruit);
            GameDataSaveLoader.SaveGame("TMM-PrisonRestrict");
            WriteReport("PrisonRestrictFreshProbe.json");
        }
        else if (HasArg("-tmm-prison-restrict-reload") && stage == 0 && tick == 10)
        {
            stage = 1;
            bool sanitized = demonPrisoner != null && demonPrisoner.guest != null
                && demonPrisoner.guest.ExclusiveInteractionMode == PrisonerInteractionModeDefOf.MaintainOnly
                && !demonPrisoner.guest.Recruitable;
            Assert(sanitized, "ReloadSanitizedLegacyAttemptRecruit",
                "mode=" + (demonPrisoner != null ? demonPrisoner.guest.ExclusiveInteractionMode.defName : "null"));
            WriteReport("PrisonRestrictReloadProbe.json");
        }
        else if (HasArg("-tmm-prison-restrict-nodlc") && stage == 0 && tick == 10)
        {
            stage = 1;
            IntVec3 basePos = CellFinder.StandableCellNear(map.Center, map, 10);
            Pawn angelNoDlc = SpawnPrisoner(null, "TMM_HeavenFaction", basePos);
            CheckBlocked("NoDlcAngelFactionBlocked", angelNoDlc, "TMM_Prison_BlockedAngel");

            Pawn demonNoDlc = SpawnPrisoner(null, "TMM_HellFaction", basePos + new IntVec3(1, 0, 0));
            CheckBlocked("NoDlcDemonFactionBlocked", demonNoDlc, "TMM_Prison_BlockedDemon");

            Pawn humanNoDlc = SpawnPrisoner(null, null, basePos + new IntVec3(2, 0, 0), true);
            CheckAllowed("NoDlcNormalPrisonerAllowed", humanNoDlc);
            WriteReport("PrisonRestrictNoDlcProbe.json");
        }
    }

    private void WriteReport(string fileName)
    {
        bool passed = errors.Count == 0;
        var sb = new StringBuilder();
        sb.Append("{");
        sb.Append("\"passed\":").Append(passed ? "true" : "false").Append(",");
        sb.Append("\"checks\":[").Append(string.Join(",", checks.Select(c => "\"" + c.Replace("\"", "\\\"") + "\"").ToArray())).Append("],");
        sb.Append("\"errors\":[").Append(string.Join(",", errors.Select(e => "\"" + e.Replace("\"", "\\\"") + "\"").ToArray())).Append("]");
        sb.Append("}");
        File.WriteAllText(Path.Combine(GenFilePaths.SaveDataFolderPath, fileName), sb.ToString(), Encoding.UTF8);
    }
}
