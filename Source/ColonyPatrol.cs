using System;
using System.Collections.Generic;
using RimWorld;
using UnityEngine;
using Verse;
using Verse.AI;

namespace TurboMegaMod
{
    public enum PatrolThreatMode
    {
        Native = 0,
        Engage = 1,
        AlertAndRetreat = 2
    }

    [DefOf]
    public static class PatrolDefOf
    {
        public static WorkTypeDef TMM_Patrol;
        public static JobDef TMM_PatrolRoute;
        public static JobDef TMM_WatchtowerGuardPost;

        static PatrolDefOf()
        {
            DefOfHelper.EnsureInitializedInCtor(typeof(PatrolDefOf));
        }
    }

    public sealed class PatrolRouteData : IExposable
    {
        public int id;
        public string name;
        public List<IntVec3> waypoints = new List<IntVec3>();
        public int revision;

        public void ExposeData()
        {
            Scribe_Values.Look(ref id, "id", 0);
            Scribe_Values.Look(ref name, "name");
            Scribe_Collections.Look(ref waypoints, "waypoints", LookMode.Value);
            Scribe_Values.Look(ref revision, "revision", 0);
            if (Scribe.mode == LoadSaveMode.PostLoadInit && waypoints == null)
            {
                waypoints = new List<IntVec3>();
            }
        }
    }

    public sealed class PatrolAssignment : IExposable
    {
        public Pawn pawn;
        public int routeId;
        public int shiftStartHour = 0;
        public int shiftEndHour = 24;
        public bool allowDuringAnything = true;
        public PatrolThreatMode threatMode = PatrolThreatMode.Engage;

        public bool IsAllDay
        {
            get { return shiftStartHour == 0 && shiftEndHour == 24; }
        }

        public void NormalizeShift()
        {
            if (shiftStartHour == 0 && shiftEndHour == 24)
                return;

            if (shiftStartHour < 0) shiftStartHour = 0;
            else if (shiftStartHour > 23) shiftStartHour = 23;

            if (shiftEndHour < 0) shiftEndHour = 0;
            else if (shiftEndHour > 24) shiftEndHour = 24;

            if (shiftEndHour == 24 && shiftStartHour > 0)
                return;

            if (shiftStartHour == shiftEndHour)
            {
                shiftStartHour = 0;
                shiftEndHour = 24;
            }
        }

        public bool IsHourInShift(int hour)
        {
            hour = ((hour % 24) + 24) % 24;
            if (IsAllDay)
                return true;
            if (shiftStartHour < shiftEndHour)
                return hour >= shiftStartHour && hour < shiftEndHour;
            if (shiftStartHour > shiftEndHour)
                return hour >= shiftStartHour || hour < shiftEndHour;
            return true;
        }

        public bool IsOnShift()
        {
            if (pawn == null || pawn.Map == null) return false;
            var current = pawn.timetable == null ? null : pawn.timetable.CurrentAssignment;
            if (current == TimeAssignmentDefOf.Sleep || current == TimeAssignmentDefOf.Joy) return false;
            if (!allowDuringAnything && current != TimeAssignmentDefOf.Work) return false;
            return IsHourInShift(GenLocalDate.HourOfDay(pawn.Map));
        }

        public void CopyFrom(PatrolAssignment source)
        {
            if (source == null) return;
            shiftStartHour = source.shiftStartHour;
            shiftEndHour = source.shiftEndHour;
            allowDuringAnything = source.allowDuringAnything;
            threatMode = source.threatMode;
            NormalizeShift();
        }

        public int CountSleepHoursInShift(Pawn p)
        {
            if (p == null || p.timetable == null)
                return 0;
            int count = 0;
            for (int h = 0; h < 24; h++)
            {
                if (IsHourInShift(h) && p.timetable.GetAssignment(h) == TimeAssignmentDefOf.Sleep)
                    count++;
            }
            return count;
        }

        public void ExposeData()
        {
            Scribe_References.Look(ref pawn, "pawn");
            Scribe_Values.Look(ref routeId, "routeId", 0);
            Scribe_Values.Look(ref shiftStartHour, "shiftStartHour", 0);
            Scribe_Values.Look(ref shiftEndHour, "shiftEndHour", 24);
            Scribe_Values.Look(ref allowDuringAnything, "allowDuringAnything", true);
            Scribe_Values.Look(ref threatMode, "threatMode", PatrolThreatMode.Engage);
            if (Scribe.mode == LoadSaveMode.PostLoadInit)
                NormalizeShift();
        }
    }

    public sealed class ColonyPatrolRoute : MapComponent
    {
        public const int MaxWaypoints = 16;

        private List<PatrolRouteData> routes = new List<PatrolRouteData>();
        private List<PatrolAssignment> assignments = new List<PatrolAssignment>();
        private int nextRouteId = 1;
        private int selectedRouteId;
        private int lastThreatAlertTick = -10000;

        // Legacy single-route migration fields.
        private List<IntVec3> legacyWaypoints;
        private int legacyRevision;
        private bool migratedLegacy;
        private bool pendingLegacyPawnAssignment;

        public ColonyPatrolRoute(Map map) : base(map) { }

        public IList<PatrolRouteData> Routes { get { return routes; } }
        public int SelectedRouteId { get { return selectedRouteId; } }
        public PatrolRouteData SelectedRoute { get { return GetRouteById(selectedRouteId); } }

        public int Revision
        {
            get
            {
                PatrolRouteData route = SelectedRoute;
                return route != null ? route.revision : 0;
            }
        }

        public int Count
        {
            get
            {
                PatrolRouteData route = SelectedRoute;
                return route != null ? route.waypoints.Count : 0;
            }
        }

        public IntVec3 this[int index]
        {
            get
            {
                PatrolRouteData route = SelectedRoute;
                return route != null ? route.waypoints[index] : IntVec3.Invalid;
            }
        }

        public override void ExposeData()
        {
            base.ExposeData();
            Scribe_Collections.Look(ref routes, "TMM_patrolRoutes", LookMode.Deep);
            Scribe_Collections.Look(ref assignments, "TMM_patrolAssignments", LookMode.Deep);
            Scribe_Values.Look(ref nextRouteId, "TMM_patrolNextRouteId", 1);
            Scribe_Values.Look(ref selectedRouteId, "TMM_patrolSelectedRouteId", 0);

            Scribe_Collections.Look(ref legacyWaypoints, "TMM_patrolWaypoints", LookMode.Value);
            Scribe_Values.Look(ref legacyRevision, "TMM_patrolRouteRevision", 0);
            Scribe_Values.Look(ref migratedLegacy, "TMM_patrolMigratedLegacy", false);

            if (Scribe.mode == LoadSaveMode.PostLoadInit)
            {
                if (routes == null) routes = new List<PatrolRouteData>();
                if (assignments == null) assignments = new List<PatrolAssignment>();
                if (nextRouteId < 1) nextRouteId = 1;

                routes.RemoveAll(r => r == null || r.id <= 0);
                for (int i = 0; i < routes.Count; i++)
                {
                    if (routes[i].id >= nextRouteId)
                        nextRouteId = routes[i].id + 1;
                    if (string.IsNullOrEmpty(routes[i].name))
                        routes[i].name = "TMM.Patrol.DefaultRouteName".Translate(routes[i].id);
                }

                if (!migratedLegacy && routes.Count == 0 && legacyWaypoints != null && legacyWaypoints.Count > 0)
                {
                    int id = nextRouteId++;
                    var migrated = new PatrolRouteData
                    {
                        id = id,
                        name = "TMM.Patrol.DefaultRouteName".Translate(id),
                        waypoints = new List<IntVec3>(legacyWaypoints),
                        revision = Math.Max(1, legacyRevision)
                    };
                    routes.Add(migrated);
                    selectedRouteId = id;
                    migratedLegacy = true;
                    pendingLegacyPawnAssignment = true;
                }
                else if (!migratedLegacy)
                {
                    migratedLegacy = true;
                }
                legacyWaypoints = null;

                CleanupAssignments();

                if (selectedRouteId != 0 && GetRouteById(selectedRouteId) == null)
                    selectedRouteId = routes.Count > 0 ? routes[0].id : 0;
                else if (selectedRouteId == 0 && routes.Count > 0)
                    selectedRouteId = routes[0].id;
            }
        }

        public override void FinalizeInit()
        {
            base.FinalizeInit();
            if (pendingLegacyPawnAssignment)
            {
                pendingLegacyPawnAssignment = false;
                PatrolRouteData target = routes.Count > 0 ? routes[0] : null;
                if (target != null && map != null && map.mapPawns != null)
                {
                    List<Pawn> colonists = map.mapPawns.FreeColonists;
                    for (int i = 0; i < colonists.Count; i++)
                    {
                        Pawn p = colonists[i];
                        if (p != null && !p.Dead && !p.Destroyed &&
                            p.workSettings != null &&
                            !p.WorkTypeIsDisabled(PatrolDefOf.TMM_Patrol) &&
                            p.workSettings.GetPriority(PatrolDefOf.TMM_Patrol) > 0 &&
                            GetAssignedRouteId(p) == 0)
                        {
                            AssignPawn(p, target.id);
                        }
                    }
                }
            }
            CleanupAssignments();
        }

        private void CleanupAssignments()
        {
            var seen = new HashSet<Pawn>();
            for (int i = assignments.Count - 1; i >= 0; i--)
            {
                PatrolAssignment a = assignments[i];
                if (a == null || a.pawn == null || a.pawn.Dead || a.pawn.Destroyed ||
                    GetRouteById(a.routeId) == null || !seen.Add(a.pawn))
                {
                    assignments.RemoveAt(i);
                }
            }
        }

        public PatrolRouteData GetRouteById(int routeId)
        {
            if (routeId <= 0) return null;
            for (int i = 0; i < routes.Count; i++)
            {
                if (routes[i].id == routeId) return routes[i];
            }
            return null;
        }

        public PatrolRouteData CreateRoute(string customName = null)
        {
            int id = nextRouteId++;
            string routeName = string.IsNullOrEmpty(customName)
                ? "TMM.Patrol.DefaultRouteName".Translate(id).ToString()
                : customName.Trim();
            var route = new PatrolRouteData
            {
                id = id,
                name = routeName,
                revision = 1
            };
            routes.Add(route);
            selectedRouteId = id;
            return route;
        }

        public void SelectRoute(int routeId)
        {
            if (GetRouteById(routeId) != null)
                selectedRouteId = routeId;
        }

        public void RenameRoute(int routeId, string newName)
        {
            PatrolRouteData route = GetRouteById(routeId);
            if (route == null) return;
            string trimmed = newName == null ? string.Empty : newName.Trim();
            if (trimmed.Length == 0) return;
            route.name = trimmed;
        }

        public bool DeleteRoute(int routeId)
        {
            PatrolRouteData route = GetRouteById(routeId);
            if (route == null) return false;
            routes.Remove(route);
            assignments.RemoveAll(a => a.routeId == routeId);
            if (selectedRouteId == routeId)
                selectedRouteId = routes.Count > 0 ? routes[0].id : 0;
            return true;
        }

        public PatrolAssignment GetAssignment(Pawn pawn)
        {
            if (pawn == null) return null;
            for (int i = 0; i < assignments.Count; i++)
            {
                if (assignments[i].pawn == pawn)
                    return assignments[i];
            }
            return null;
        }

        public int GetAssignedRouteId(Pawn pawn)
        {
            PatrolAssignment a = GetAssignment(pawn);
            return a != null ? a.routeId : 0;
        }

        public PatrolRouteData GetAssignedRoute(Pawn pawn)
        {
            return GetRouteById(GetAssignedRouteId(pawn));
        }

        public void AssignPawn(Pawn pawn, int routeId)
        {
            if (pawn == null) return;
            if (routeId <= 0 || GetRouteById(routeId) == null)
            {
                UnassignPawn(pawn);
                return;
            }
            PatrolAssignment existing = GetAssignment(pawn);
            if (existing != null)
            {
                existing.routeId = routeId;
                return;
            }
            assignments.Add(new PatrolAssignment { pawn = pawn, routeId = routeId });
        }

        public void SetPawnShift(Pawn pawn, int startHour, int endHour, bool? allowDuringAnything = null)
        {
            PatrolAssignment a = GetAssignment(pawn);
            if (a == null) return;
            a.shiftStartHour = startHour;
            a.shiftEndHour = endHour;
            if (allowDuringAnything.HasValue)
                a.allowDuringAnything = allowDuringAnything.Value;
            a.NormalizeShift();
        }

        public void SetPawnAllowDuringAnything(Pawn pawn, bool allow)
        {
            PatrolAssignment a = GetAssignment(pawn);
            if (a == null) return;
            a.allowDuringAnything = allow;
        }

        public void SetPawnThreatMode(Pawn pawn, PatrolThreatMode mode)
        {
            PatrolAssignment a = GetAssignment(pawn);
            if (a == null) return;
            a.threatMode = mode;
        }

        public PatrolThreatMode GetPawnThreatMode(Pawn pawn)
        {
            PatrolAssignment a = GetAssignment(pawn);
            return a != null ? a.threatMode : PatrolThreatMode.Engage;
        }

        internal float GetThreatScanRadius(Pawn pawn)
        {
            float radius = 18f;
            if (pawn != null && pawn.equipment != null && pawn.equipment.PrimaryEq != null &&
                pawn.equipment.PrimaryEq.PrimaryVerb != null && !pawn.equipment.PrimaryEq.PrimaryVerb.IsMeleeAttack)
            {
                radius = Mathf.Clamp(Mathf.Max(radius, pawn.equipment.PrimaryEq.PrimaryVerb.EffectiveRange), 18f, 26f);
            }
            return radius;
        }

        internal Thing FindNearbyThreat(Pawn pawn)
        {
            if (pawn == null || !pawn.Spawned || pawn.Map == null || pawn.Dead || pawn.Downed)
                return null;
            float maxDist = GetThreatScanRadius(pawn);
            Map m = pawn.Map;
            TargetScanFlags flags = TargetScanFlags.NeedLOSToAll | TargetScanFlags.NeedThreat | TargetScanFlags.NeedAutoTargetable;
            IAttackTarget found = AttackTargetFinder.BestAttackTarget(
                pawn,
                flags,
                delegate(Thing t)
                {
                    if (t == null || t.Destroyed || !t.Spawned || t.Map != m || !t.HostileTo(pawn))
                        return false;
                    if (!t.Position.InBounds(m) || t.Position.Fogged(m))
                        return false;
                    Pawn tp = t as Pawn;
                    if (tp != null && (tp.Dead || tp.Downed))
                        return false;
                    return true;
                },
                0f,
                maxDist);
            return found != null ? found.Thing : null;
        }

        internal void NotifyThreatSpotted(Pawn pawn, Thing threat)
        {
            if (pawn == null || threat == null || Find.TickManager == null)
                return;
            int now = Find.TickManager.TicksGame;
            if (now - lastThreatAlertTick < 600)
                return;
            lastThreatAlertTick = now;
            Messages.Message(
                "TMM.Patrol.ThreatSpotted".Translate(pawn.LabelShortCap, threat.LabelShort),
                threat,
                MessageTypeDefOf.ThreatSmall,
                false);
        }

        internal Job TryBuildThreatResponseJob(Pawn pawn, PatrolAssignment assignment)
        {
            if (pawn == null || assignment == null || assignment.threatMode == PatrolThreatMode.Native)
                return null;
            if (pawn.playerSettings != null && pawn.playerSettings.hostilityResponse == HostilityResponseMode.Ignore)
                return null;

            Thing threat = FindNearbyThreat(pawn);
            if (threat == null)
                return null;

            NotifyThreatSpotted(pawn, threat);

            if (assignment.threatMode == PatrolThreatMode.AlertAndRetreat)
            {
                Job flee = FleeUtility.FleeJob(pawn, threat, 16);
                if (flee != null)
                {
                    flee.expiryInterval = 240;
                    flee.checkOverrideOnExpire = true;
                    return flee;
                }
                return null;
            }

            Verb ranged = pawn.equipment != null && pawn.equipment.PrimaryEq != null
                ? pawn.equipment.PrimaryEq.PrimaryVerb
                : null;
            if (ranged != null && !ranged.IsMeleeAttack && ranged.CanHitTarget(threat))
            {
                Job shoot = JobMaker.MakeJob(JobDefOf.AttackStatic, threat);
                shoot.expiryInterval = 240;
                shoot.checkOverrideOnExpire = true;
                shoot.endIfCantShootTargetFromCurPos = true;
                return shoot;
            }

            if (pawn.CanReach(threat, PathEndMode.Touch, Danger.Deadly))
            {
                Job melee = JobMaker.MakeJob(JobDefOf.AttackMelee, threat);
                melee.expiryInterval = 240;
                melee.checkOverrideOnExpire = true;
                melee.maxNumMeleeAttacks = 3;
                return melee;
            }

            return null;
        }

        public bool IsWithinShift(Pawn pawn)
        {
            if (pawn == null || pawn.Map == null)
                return false;
            PatrolAssignment a = GetAssignment(pawn);
            return a != null && a.IsOnShift();
        }

        public int AssignedCountForRoute(int routeId)
        {
            int count = 0;
            for (int i = 0; i < assignments.Count; i++)
            {
                PatrolAssignment a = assignments[i];
                if (a != null && a.routeId == routeId)
                    count++;
            }
            return count;
        }

        public int ActiveShiftCountForRoute(int routeId)
        {
            int count = 0;
            for (int i = 0; i < assignments.Count; i++)
            {
                PatrolAssignment a = assignments[i];
                if (a != null && a.routeId == routeId && a.IsOnShift())
                    count++;
            }
            return count;
        }

        public int SetShiftForRoute(int routeId, int startHour, int endHour)
        {
            if (routeId <= 0) return 0;
            int updated = 0;
            for (int i = 0; i < assignments.Count; i++)
            {
                PatrolAssignment a = assignments[i];
                if (a == null || a.routeId != routeId) continue;
                a.shiftStartHour = startHour;
                a.shiftEndHour = endHour;
                a.NormalizeShift();
                updated++;
            }
            return updated;
        }

        public int CopyShiftToRoute(int routeId, PatrolAssignment source)
        {
            if (routeId <= 0 || source == null) return 0;
            int updated = 0;
            for (int i = 0; i < assignments.Count; i++)
            {
                PatrolAssignment a = assignments[i];
                if (a == null || a.routeId != routeId) continue;
                a.CopyFrom(source);
                updated++;
            }
            return updated;
        }

        public void UnassignPawn(Pawn pawn)
        {
            if (pawn == null) return;
            assignments.RemoveAll(a => a.pawn == pawn);
        }

        public AcceptanceReport CanToggle(IntVec3 cell)
        {
            PatrolRouteData route = SelectedRoute;
            if (route == null)
                return "TMM.Patrol.NoRouteSelected".Translate();
            return CanToggle(route, cell);
        }

        public AcceptanceReport CanToggle(PatrolRouteData route, IntVec3 cell)
        {
            if (route == null)
                return "TMM.Patrol.NoRouteSelected".Translate();
            if (route.waypoints.Contains(cell))
                return true;
            if (!cell.InBounds(map) || cell.Fogged(map) || !cell.Standable(map))
                return "TMM.Patrol.InvalidCell".Translate();
            if (route.waypoints.Count >= MaxWaypoints)
                return "TMM.Patrol.FullRoute".Translate(MaxWaypoints);
            return true;
        }

        public void Toggle(IntVec3 cell)
        {
            Toggle(SelectedRoute, cell);
        }

        public void Toggle(PatrolRouteData route, IntVec3 cell)
        {
            if (!CanToggle(route, cell).Accepted)
                return;
            if (!route.waypoints.Remove(cell))
                route.waypoints.Add(cell);
            route.revision++;
        }

        internal static bool IsEligiblePatroller(Pawn pawn)
        {
            return pawn != null && !pawn.Dead && !pawn.Destroyed &&
                pawn.IsColonist && pawn.Faction == Faction.OfPlayer && !pawn.IsPrisoner &&
                !pawn.WorkTagIsDisabled(WorkTags.Violent) &&
                !pawn.WorkTypeIsDisabled(PatrolDefOf.TMM_Patrol);
        }

        internal static bool CanPatrolIgnoringSchedule(Pawn pawn)
        {
            if (pawn == null || pawn.Map == null)
                return false;
            return IsEligiblePatroller(pawn) &&
                !pawn.Drafted && !pawn.Downed && !pawn.InMentalState &&
                pawn.workSettings != null &&
                pawn.workSettings.GetPriority(PatrolDefOf.TMM_Patrol) > 0;
        }

        internal static bool CanPatrol(Pawn pawn)
        {
            if (!CanPatrolIgnoringSchedule(pawn))
                return false;
            var shift = pawn.timetable == null ? null : pawn.timetable.CurrentAssignment;
            return shift != TimeAssignmentDefOf.Sleep && shift != TimeAssignmentDefOf.Joy;
        }

        internal static bool Usable(Pawn pawn, IntVec3 cell)
        {
            Map map = pawn.Map;
            return map != null && cell.InBounds(map) && !cell.Fogged(map) &&
                cell.Standable(map) && ForbidUtility.InAllowedArea(cell, pawn) &&
                cell.GetDangerFor(pawn, map) <= Danger.Some;
        }
    }

    public sealed class Designator_ColonyPatrol : Designator
    {
        public Designator_ColonyPatrol()
        {
            defaultLabel = "TMM.Patrol.Route".Translate();
            defaultDesc = "TMM.Patrol.RouteDesc".Translate(ColonyPatrolRoute.MaxWaypoints);
            icon = TexCommand.Draft;
            soundSucceeded = SoundDefOf.Designate_ZoneAdd;
        }

        public override AcceptanceReport CanDesignateCell(IntVec3 cell)
        {
            return Map.GetComponent<ColonyPatrolRoute>().CanToggle(cell);
        }

        public override void DesignateSingleCell(IntVec3 cell)
        {
            Map.GetComponent<ColonyPatrolRoute>().Toggle(cell);
        }

        public override void SelectedUpdate()
        {
            base.SelectedUpdate();
            var routeComp = Map.GetComponent<ColonyPatrolRoute>();
            PatrolRouteData route = routeComp.SelectedRoute;
            if (route == null || route.waypoints.Count == 0)
                return;

            var points = new List<IntVec3>(route.waypoints.Count);
            for (int i = 0; i < route.waypoints.Count; i++)
            {
                points.Add(route.waypoints[i]);
                if (i > 0)
                    GenDraw.DrawLineBetween(route.waypoints[i - 1].ToVector3Shifted(), route.waypoints[i].ToVector3Shifted(), SimpleColor.Cyan);
            }
            if (route.waypoints.Count > 2)
                GenDraw.DrawLineBetween(route.waypoints[route.waypoints.Count - 1].ToVector3Shifted(), route.waypoints[0].ToVector3Shifted(), SimpleColor.White);
            GenDraw.DrawFieldEdges(points, Color.cyan);
        }
    }

    public sealed class WorkGiver_ColonyPatrol : WorkGiver
    {
        internal static bool IsJobForRoute(Job job, PatrolRouteData route)
        {
            if (job == null || route == null) return false;
            if (job.count != route.revision) return false;
            if (job.countQueue != null && job.countQueue.Count > 0)
                return job.countQueue[0] == route.id;
            return true;
        }

        public override Job NonScanJob(Pawn pawn)
        {
            if (!ColonyPatrolRoute.CanPatrol(pawn))
                return null;
            var comp = pawn.Map.GetComponent<ColonyPatrolRoute>();
            if (comp == null || !comp.IsWithinShift(pawn))
                return null;
            PatrolRouteData route = comp.GetAssignedRoute(pawn);
            if (route == null || route.waypoints.Count < 2)
                return null;

            PatrolAssignment assignment = comp.GetAssignment(pawn);
            Job threatJob = comp.TryBuildThreatResponseJob(pawn, assignment);
            if (threatJob != null)
                return threatJob;

            // A work recheck should keep this lap if patrol still wins the think tree.
            Job current = pawn.CurJob;
            if (current != null && current.def == PatrolDefOf.TMM_PatrolRoute &&
                IsJobForRoute(current, route) && ColonyPatrolRoute.Usable(pawn, current.targetA.Cell))
            {
                Job continuation = JobMaker.MakeJob(current.def, current.targetA);
                continuation.count = route.revision;
                continuation.countQueue = new List<int> { route.id };
                return continuation;
            }

            var targets = new List<LocalTargetInfo>(route.waypoints.Count + 1);
            for (int i = 0; i < route.waypoints.Count; i++)
            {
                IntVec3 cell = route.waypoints[i];
                if (ColonyPatrolRoute.Usable(pawn, cell) && pawn.CanReach(cell, PathEndMode.OnCell, Danger.Some))
                    targets.Add(cell);
            }
            if (targets.Count < 2)
                return null;

            targets.Add(targets[0]);
            if (targets[0].Cell == pawn.Position)
                targets.RemoveAt(0);
            Job job = JobMaker.MakeJob(PatrolDefOf.TMM_PatrolRoute, targets[0]);
            targets.RemoveAt(0);
            job.targetQueueA = targets;
            job.count = route.revision;
            job.countQueue = new List<int> { route.id };
            job.locomotionUrgency = LocomotionUrgency.Walk;
            return job;
        }
    }

    public sealed class JobDriver_ColonyPatrol : JobDriver
    {
        public override bool TryMakePreToilReservations(bool errorOnFailed)
        {
            return true;
        }

        protected override IEnumerable<Toil> MakeNewToils()
        {
            AddEndCondition(() =>
            {
                if (!ColonyPatrolRoute.CanPatrolIgnoringSchedule(pawn))
                    return JobCondition.Incompletable;
                var comp = pawn.Map.GetComponent<ColonyPatrolRoute>();
                if (comp == null)
                    return JobCondition.Incompletable;
                PatrolRouteData assigned = comp.GetAssignedRoute(pawn);
                if (assigned == null || !WorkGiver_ColonyPatrol.IsJobForRoute(job, assigned))
                    return JobCondition.Incompletable;
                if (!comp.IsWithinShift(pawn))
                    return JobCondition.Succeeded;
                if (!ColonyPatrolRoute.Usable(pawn, job.GetTarget(TargetIndex.A).Cell))
                    return JobCondition.Incompletable;
                return JobCondition.Ongoing;
            });

            Toil walk = Toils_Goto.GotoCell(TargetIndex.A, PathEndMode.OnCell);
            walk.AddPreTickAction(RecheckWork);
            walk.AddPreTickAction(CheckPatrolThreats);
            yield return walk;
            Toil wait = Toils_General.Wait(120);
            wait.AddPreTickAction(RecheckWork);
            wait.AddPreTickAction(CheckPatrolThreats);
            yield return wait;
            Toil finish = Toils_General.Do(delegate { });
            yield return Toils_Jump.JumpIf(finish, () => job.targetQueueA == null || job.targetQueueA.Count == 0);
            yield return Toils_JobTransforms.ExtractNextTargetFromQueue(TargetIndex.A);
            yield return Toils_Jump.Jump(walk);
            yield return finish;
        }

        private void RecheckWork()
        {
            if (pawn.IsHashIntervalTick(90))
                pawn.jobs.CheckForJobOverride();
        }

        private void CheckPatrolThreats()
        {
            if (!pawn.IsHashIntervalTick(45) || pawn.Map == null)
                return;
            var comp = pawn.Map.GetComponent<ColonyPatrolRoute>();
            PatrolAssignment a = comp != null ? comp.GetAssignment(pawn) : null;
            if (a == null || a.threatMode == PatrolThreatMode.Native)
                return;
            if (pawn.playerSettings != null && pawn.playerSettings.hostilityResponse == HostilityResponseMode.Ignore)
                return;
            if (comp.FindNearbyThreat(pawn) != null)
                pawn.jobs.CheckForJobOverride();
        }
    }
}
