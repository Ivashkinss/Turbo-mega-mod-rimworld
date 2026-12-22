using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using RimWorld;
using TurboMegaMod;
using Verse;
using Verse.AI.Group;

public sealed class PromotionArrivalProbe : MapComponent
{
    private Pawn honoree, officiant;
    private ColonyRoleAssignment assignment;
    private IntVec3 origin, ceremonyCell, arrivedAt;
    private int age, arrivedOn;
    private bool finished;
    private bool walked;
    private readonly bool enabled = Environment.GetCommandLineArgs().Contains("-tmm-promotion-arrival-fresh");

    public PromotionArrivalProbe(Map map) : base(map) { }

    public override void MapComponentTick()
    {
        if (!enabled || finished || Find.CurrentMap != map) return;
        try
        {
            age++;
            if (age < 12) return;
            if (age == 12) StartRitual();
            if (honoree.CurJobDef == JobDefOf.Goto && honoree.Position != origin) walked = true;
            KeepReady(honoree);
            KeepReady(officiant);
            if (assignment.rank == 0 && honoree.Position != origin &&
                honoree.Position.DistanceToSquared(ceremonyCell) <= 9 && arrivedOn == 0 &&
                honoree.GetLord() != null && honoree.GetLord().LordJob is LordJob_Ritual)
            {
                arrivedOn = age;
                arrivedAt = honoree.Position;
            }
            if (assignment.rank > 0)
            {
                if (!walked || arrivedOn == 0) throw new InvalidOperationException("Promoted before arrival at " + ceremonyCell +
                    " from " + origin + ", at " + honoree.Position);
                Report(true, "Walked " + origin + " -> " + arrivedAt + " at tick " + arrivedOn +
                    ", promoted at tick " + age);
            }
            else if (age > 6000 || honoree.GetLord() == null)
            {
                var duty = honoree.mindState.duty;
                throw new InvalidOperationException("Ceremony did not finish, pawn at " + honoree.Position +
                    ", job " + honoree.CurJobDef + ", duty " + (duty == null ? "null" : duty.ToString()) +
                    ", age " + age + ", walked " + walked + ", arrival " + arrivedOn);
            }
        }
        catch (Exception ex) { Report(false, ex.ToString()); }
    }

    private void StartRitual()
    {
        if (!ModsConfig.IdeologyActive || Find.IdeoManager.classicMode)
            throw new InvalidOperationException("Need Ideology in the test profile.");
        ceremonyCell = map.Center;
        origin = ceremonyCell + new IntVec3(16, 0, 0);
        foreach (var cell in new CellRect(ceremonyCell.x - 6, ceremonyCell.z - 6, 27, 13))
        {
            foreach (Thing thing in cell.GetThingList(map).ToArray())
                if (!(thing is Pawn) && thing.def.destroyable) thing.Destroy(DestroyMode.Vanish);
            map.terrainGrid.SetTerrain(cell, TerrainDefOf.Soil);
        }
        map.fogGrid.ClearAllFog();
        foreach (var hostile in map.attackTargetsCache.TargetsHostileToFaction(Faction.OfPlayer).ToArray())
            if (hostile.Thing.Spawned && hostile.Thing.def.destroyable)
                hostile.Thing.Destroy(DestroyMode.Vanish);
        map.regionAndRoomUpdater.RebuildAllRegionsAndRooms();
        Building spot = (Building)ThingMaker.MakeThing(ThingDefOf.RitualSpot);
        spot.SetFaction(Faction.OfPlayer);
        GenSpawn.Spawn(spot, ceremonyCell, map);
        honoree = Spawn(origin);
        officiant = Spawn(ceremonyCell + new IntVec3(4, 0, 3));
        var role = DefDatabase<ColonyRoleDef>.GetNamed("TMM_Role_trooper");
        var roles = ColonyRoles.Instance;
        roles.Assign(honoree, role);
        roles.Assign(officiant, role);
        roles.For(officiant).rank = 2;
        assignment = roles.For(honoree);
        ColonyRank next = role.ranks[1];
        honoree.skills.GetSkill(role.skill).Level = next.skillMin;
        if (next.record != null) honoree.records.AddTo(next.record, next.recordMin + 1);
        ColonyRankCeremony.EnsurePlayerIdeoPrecept(honoree.Ideo);
        var ritual = ColonyRankCeremony.FindPromotionRitual(honoree);
        var target = new TargetInfo(spot);
        var forced = new Dictionary<string, Pawn>
        {
            { ColonyRankCeremony.HonoreeRoleId, honoree }
        };
        string reason = ritual.behavior.CanStartRitualNow(target, ritual, honoree, forced);
        if (reason != null) throw new InvalidOperationException(reason);
        var assignments = new RitualRoleAssignments(ritual, target);
        assignments.Setup(new List<Pawn> { honoree, officiant }, new List<Pawn>(),
            forced, new List<Pawn>(), honoree);
        PsychicRitualRoleDef.Reason assignReason;
        if (!assignments.TryAssign(officiant, assignments.GetRole(ColonyRankCeremony.OfficiantRoleId), out assignReason))
            throw new InvalidOperationException("The selected officiant could not be assigned: " + assignReason);
        ritual.behavior.TryExecuteOn(target, officiant, ritual, null, assignments, true);
        if (honoree.GetLord() == null || !(honoree.GetLord().LordJob is LordJob_Ritual))
            throw new InvalidOperationException("The ritual did not start.");
        Find.TickManager.CurTimeSpeed = TimeSpeed.Ultrafast;
    }

    private Pawn Spawn(IntVec3 position)
    {
        for (int i = 0; i < 30; i++)
        {
            var pawn = PawnGenerator.GeneratePawn(new PawnGenerationRequest(PawnKindDefOf.Colonist,
                Faction.OfPlayer, forceGenerateNewPawn: true, canGeneratePawnRelations: false,
                fixedBiologicalAge: 30, allowDowned: false));
            if (ColonyRankCeremony.CanSpeakAtCeremony(pawn) &&
                !pawn.WorkTagIsDisabled(WorkTags.Violent) &&
                !pawn.skills.GetSkill(SkillDefOf.Shooting).TotallyDisabled &&
                pawn.health.capacities.CapableOf(PawnCapacityDefOf.Moving))
            {
                GenSpawn.Spawn(pawn, position, map);
                return pawn;
            }
            pawn.Destroy();
        }
        throw new InvalidOperationException("No fit test participant.");
    }

    private static void KeepReady(Pawn pawn)
    {
        if (pawn.needs.food != null) pawn.needs.food.CurLevelPercentage = 1f;
        if (pawn.needs.rest != null) pawn.needs.rest.CurLevelPercentage = 1f;
        if (pawn.needs.mood != null) pawn.needs.mood.CurLevelPercentage = 1f;
    }

    private void Report(bool passed, string detail)
    {
        finished = true;
        detail = detail.Replace("\\", "/").Replace("\"", "'").Replace("\r", "").Replace("\n", " ");
        File.WriteAllText(Path.Combine(GenFilePaths.SaveDataFolderPath, "PromotionArrivalProbe.json"),
            "{\"passed\":" + (passed ? "true" : "false") + ",\"detail\":\"" + detail + "\"}");
    }
}
