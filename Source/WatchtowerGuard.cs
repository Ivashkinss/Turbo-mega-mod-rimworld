using System.Collections.Generic;
using System.Linq;
using RimWorld;
using UnityEngine;
using Verse;
using Verse.AI;

namespace TurboMegaMod
{
    public sealed class GuardDuty : IExposable
    {
        public Building tower;
        public PatrolAssignment shift = new PatrolAssignment();
        public int retreatUntil;

        public void ExposeData()
        {
            Scribe_References.Look(ref tower, "tower");
            Scribe_Deep.Look(ref shift, "shift");
            Scribe_Values.Look(ref retreatUntil, "retreatUntil");
        }

        public bool Available(Pawn pawn)
        {
            return tower != null && tower.Spawned && tower.Faction == Faction.OfPlayer &&
                pawn.Map == tower.Map && shift.pawn == pawn && shift.IsOnShift() &&
                Find.TickManager.TicksGame >= retreatUntil && ColonyPatrolRoute.CanPatrolIgnoringSchedule(pawn) &&
                !tower.IsForbidden(pawn) && !pawn.health.hediffSet.HasTendableHediff() &&
                !pawn.health.hediffSet.hediffs.Any(h => h is Hediff_Injury && !h.IsPermanent()) &&
                (pawn.needs.food == null || pawn.needs.food.CurLevelPercentage > 0.25f) &&
                (pawn.needs.rest == null || pawn.needs.rest.CurLevelPercentage > 0.2f);
        }
    }

    public sealed class WatchtowerRoster : MapComponent
    {
        private List<GuardDuty> duties = new List<GuardDuty>();

        public WatchtowerRoster(Map map) : base(map) { }

        public override void ExposeData()
        {
            base.ExposeData();
            if (Scribe.mode == LoadSaveMode.Saving) Cleanup();
            Scribe_Collections.Look(ref duties, "TMM_watchtowerGuards", LookMode.Deep);
            if (Scribe.mode == LoadSaveMode.PostLoadInit)
            {
                if (duties == null) duties = new List<GuardDuty>();
                // Scribe resolves references before the map respawns its things.
                Cleanup(false);
            }
        }

        public override void FinalizeInit()
        {
            base.FinalizeInit();
            Cleanup();
        }

        private void Cleanup(bool checkMap = true)
        {
            var seen = new HashSet<Pawn>();
            duties.RemoveAll(d => d == null || d.tower == null || d.tower.Destroyed ||
                (checkMap && d.tower.Map != map) || d.tower.Faction != Faction.OfPlayer || d.shift == null ||
                d.shift.pawn == null || d.shift.pawn.Dead || d.shift.pawn.Destroyed ||
                (checkMap && d.shift.pawn.MapHeld != map) || !d.shift.pawn.IsColonist ||
                d.shift.pawn.Faction != Faction.OfPlayer || d.shift.pawn.IsPrisoner || !seen.Add(d.shift.pawn));
        }

        public override void MapComponentTick()
        {
            if (duties.Count > 0 && Find.TickManager.TicksGame % 250 == 0) Cleanup();
        }

        public GuardDuty For(Pawn pawn)
        {
            foreach (var duty in duties)
                if (duty.shift.pawn == pawn) return duty;
            return null;
        }

        public GuardDuty Assign(Pawn pawn, Building tower)
        {
            var duty = For(pawn);
            if (tower == null)
            {
                if (duty != null) duties.Remove(duty);
                return null;
            }
            if (!tower.Spawned || tower.Map != map || tower.Faction != Faction.OfPlayer ||
                tower.GetComp<CompWatchtower>() == null || !ColonyPatrolRoute.IsEligiblePatroller(pawn) ||
                pawn.Map != map) return null;
            if (duty == null)
            {
                duty = new GuardDuty();
                duty.shift.pawn = pawn;
                duties.Add(duty);
            }
            duty.tower = tower;
            return duty;
        }

        public void RemoveTower(Thing tower)
        {
            duties.RemoveAll(d => d.tower == tower);
        }

        public IReadOnlyList<GuardDuty> Duties { get { return duties; } }

        public int AssignedCount(Building tower)
        {
            if (tower == null) return 0;
            int assigned = 0;
            foreach (var duty in duties)
                if (duty.tower == tower) assigned++;
            return assigned;
        }

        public int ActiveShiftCount(Building tower)
        {
            if (tower == null) return 0;
            int active = 0;
            foreach (var duty in duties)
                if (duty.tower == tower && duty.shift.IsOnShift()) active++;
            return active;
        }

        public int SetShiftForTower(Building tower, int startHour, int endHour)
        {
            if (tower == null) return 0;
            int updated = 0;
            foreach (var duty in duties)
            {
                if (duty.tower != tower) continue;
                duty.shift.shiftStartHour = startHour;
                duty.shift.shiftEndHour = endHour;
                duty.shift.NormalizeShift();
                updated++;
            }
            return updated;
        }

        public int CopyShiftToTower(Building tower, PatrolAssignment source)
        {
            if (tower == null || source == null) return 0;
            int updated = 0;
            foreach (var duty in duties)
            {
                if (duty.tower != tower) continue;
                duty.shift.CopyFrom(source);
                updated++;
            }
            return updated;
        }

        public string Status(Building tower)
        {
            return "TMM.Watchtower.GuardStatus".Translate(
                AssignedCount(tower),
                ActiveShiftCount(tower),
                tower.GetComp<CompWatchtower>().Props.maxOccupants);
        }

        public IntVec3 FindPost(Pawn pawn, Building tower)
        {
            var comp = tower.GetComp<CompWatchtower>();
            int taken = comp.ActiveOccupantCount;
            if (comp.IsActiveOccupant(pawn)) taken--;
            // Count inbound guards too, before they enter the footprint.
            foreach (var duty in duties)
            {
                Pawn other = duty.shift.pawn;
                if (other != pawn && duty.tower == tower && other.CurJobDef == PatrolDefOf.TMM_WatchtowerGuardPost &&
                    other.CurJob.targetB.Thing == tower && !comp.IsActiveOccupant(other)) taken++;
            }
            if (taken >= comp.Props.maxOccupants) return IntVec3.Invalid;
            foreach (var cell in tower.OccupiedRect().OrderBy(c => c.DistanceToSquared(pawn.Position)))
            {
                if (!ColonyPatrolRoute.Usable(pawn, cell)) continue;
                if (cell.GetThingList(map).Any(t => t is Pawn && t != pawn)) continue;
                if (pawn.CanReserveAndReach(cell, PathEndMode.OnCell, Danger.Some)) return cell;
            }
            return IntVec3.Invalid;
        }
    }

    public sealed class WorkGiver_WatchtowerGuard : WorkGiver
    {
        public override Job NonScanJob(Pawn pawn)
        {
            if (pawn == null || !pawn.Spawned) return null;
            var roster = pawn.Map.GetComponent<WatchtowerRoster>();
            var duty = roster.For(pawn);
            if (duty == null || !duty.Available(pawn)) return null;
            var current = pawn.CurJob;
            IntVec3 cell = current != null && current.def == PatrolDefOf.TMM_WatchtowerGuardPost &&
                current.targetB.Thing == duty.tower ? current.targetA.Cell : roster.FindPost(pawn, duty.tower);
            return cell.IsValid ? JobMaker.MakeJob(PatrolDefOf.TMM_WatchtowerGuardPost, cell, duty.tower) : null;
        }
    }

    public sealed class JobDriver_WatchtowerGuard : JobDriver
    {
        public override bool TryMakePreToilReservations(bool errorOnFailed)
        {
            return pawn.Reserve(job.targetA, job, 1, -1, null, errorOnFailed);
        }

        protected override IEnumerable<Toil> MakeNewToils()
        {
            AddEndCondition(delegate
            {
                if (!pawn.Spawned) return JobCondition.Incompletable;
                var duty = pawn.Map.GetComponent<WatchtowerRoster>().For(pawn);
                if (duty == null || duty.tower != job.targetB.Thing || !duty.Available(pawn) ||
                    !duty.tower.OccupiedRect().Contains(job.targetA.Cell) ||
                    !ColonyPatrolRoute.Usable(pawn, job.targetA.Cell)) return JobCondition.Succeeded;
                return JobCondition.Ongoing;
            });
            var walk = Toils_Goto.GotoCell(TargetIndex.A, PathEndMode.OnCell);
            walk.AddPreTickAction(Recheck);
            yield return walk;
            var stand = new Toil { defaultCompleteMode = ToilCompleteMode.Never };
            stand.tickAction = delegate
            {
                if (pawn.Position != job.targetA.Cell)
                {
                    EndJobWith(JobCondition.InterruptForced);
                    return;
                }
                Recheck();
                if (pawn.CurJob != job || !pawn.IsHashIntervalTick(30) || pawn.stances.FullBodyBusy) return;
                var duty = pawn.Map.GetComponent<WatchtowerRoster>().For(pawn);
                if (duty == null || duty.shift.threatMode == PatrolThreatMode.Native ||
                    !duty.tower.GetComp<CompWatchtower>().IsActiveOccupant(pawn)) return;
                CheckThreats(duty);
            };
            yield return stand;
        }

        private void Recheck()
        {
            if (pawn.IsHashIntervalTick(90)) pawn.jobs.CheckForJobOverride();
        }

        private void CheckThreats(GuardDuty duty)
        {
            var equipment = pawn.equipment == null ? null : pawn.equipment.PrimaryEq;
            Verb verb = equipment == null ? null : equipment.PrimaryVerb;
            bool ranged = verb != null && !verb.IsMeleeAttack && verb.Available();
            float radius = ranged ? verb.EffectiveRange : 18f;
            Thing closest = null;
            float best = radius * radius;
            foreach (var target in pawn.Map.attackTargetsCache.TargetsHostileToFaction(pawn.Faction))
            {
                Thing t = target.Thing;
                if (t == null || !t.Spawned || t.Map != pawn.Map || !t.HostileTo(pawn) ||
                    t.Position.Fogged(pawn.Map) || target.ThreatDisabled(pawn) || !GenHostility.IsActiveThreatToPlayer(target)) continue;
                float distance = pawn.Position.DistanceToSquared(t.Position);
                if (distance > best) continue;
                if (ranged ? !verb.CanHitTarget(t) :
                    !GenSight.LineOfSight(pawn.Position, t.Position, pawn.Map) &&
                    !WatchtowerUtility.HasElevatedLineOfSight(pawn, pawn.Position, t.Position)) continue;
                closest = t;
                best = distance;
            }
            if (closest == null) return;
            if (ranged && duty.shift.threatMode == PatrolThreatMode.Engage)
            {
                pawn.rotationTracker.FaceCell(closest.Position);
                verb.TryStartCastOn(closest, preventFriendlyFire: true);
                return;
            }
            pawn.Map.GetComponent<ColonyPatrolRoute>().NotifyThreatSpotted(pawn, closest);
            var flee = FleeUtility.FleeJob(pawn, closest, 16);
            if (flee == null) return;
            duty.retreatUntil = Find.TickManager.TicksGame + 600;
            pawn.jobs.StartJob(flee, JobCondition.InterruptForced);
        }
    }
}
