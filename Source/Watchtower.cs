using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using System.Runtime.CompilerServices;
using HarmonyLib;
using RimWorld;
using UnityEngine;
using Verse;
using Verse.AI;

namespace TurboMegaMod
{
    public sealed class CompProperties_Watchtower : CompProperties
    {
        public int stories = 2;
        public int maxOccupants = 2;
        public float rangeBonus = 4f;
        public float coverBonus = 0.20f;
        public int maxOverlookedWalls = 2;
        public string elevationHediffDefName = "TMM_WatchtowerElevation_2Story";

        public CompProperties_Watchtower()
        {
            compClass = typeof(CompWatchtower);
        }
    }

    public sealed class HediffCompProperties_WatchtowerElevation : HediffCompProperties
    {
        public HediffCompProperties_WatchtowerElevation()
        {
            compClass = typeof(HediffComp_WatchtowerElevation);
        }
    }

    public sealed class HediffComp_WatchtowerElevation : HediffComp
    {
        public override bool CompShouldRemove
        {
            get
            {
                if (Pawn == null || !Pawn.Spawned || Pawn.Dead || Pawn.Downed || Pawn.Map == null)
                    return true;
                CompWatchtower wt = WatchtowerUtility.GetActiveWatchtower(Pawn);
                if (wt == null || wt.Props == null)
                    return true;
                return wt.Props.elevationHediffDefName != parent.def.defName;
            }
        }
    }

    public sealed class CompWatchtower : ThingComp
    {
        private readonly List<Pawn> occupantBuffer = new List<Pawn>();

        public CompProperties_Watchtower Props
        {
            get { return (CompProperties_Watchtower)props; }
        }

        public int ActiveOccupantCount
        {
            get
            {
                if (parent == null || !parent.Spawned || parent.Map == null || Props == null)
                    return 0;
                GetEligibleOccupants(parent.Map, occupantBuffer);
                return Math.Min(occupantBuffer.Count, Math.Max(0, Props.maxOccupants));
            }
        }

        public bool IsActiveOccupant(Pawn pawn)
        {
            if (pawn == null || parent == null || !parent.Spawned || parent.Map == null || Props == null)
                return false;
            if (!IsEligibleGunner(pawn) || pawn.Map != parent.Map)
                return false;
            if (!parent.OccupiedRect().Contains(pawn.Position))
                return false;

            GetEligibleOccupants(parent.Map, occupantBuffer);
            int cap = Math.Min(occupantBuffer.Count, Math.Max(0, Props.maxOccupants));
            for (int i = 0; i < cap; i++)
            {
                if (occupantBuffer[i] == pawn)
                    return true;
            }
            return false;
        }

        private static bool IsEligibleGunner(Pawn p)
        {
            return p != null && p.Spawned && !p.Dead && !p.Downed &&
                p.IsColonist && p.Faction == Faction.OfPlayer;
        }

        private void GetEligibleOccupants(Map map, List<Pawn> buffer)
        {
            buffer.Clear();
            if (parent == null || map == null) return;
            CellRect rect = parent.OccupiedRect();
            foreach (IntVec3 c in rect)
            {
                if (!c.InBounds(map)) continue;
                List<Thing> things = c.GetThingList(map);
                for (int i = 0; i < things.Count; i++)
                {
                    Pawn p = things[i] as Pawn;
                    if (IsEligibleGunner(p) && !buffer.Contains(p))
                        buffer.Add(p);
                }
            }
            buffer.Sort(ComparePawnId);
        }

        private static int ComparePawnId(Pawn a, Pawn b)
        {
            return a.thingIDNumber.CompareTo(b.thingIDNumber);
        }

        public override void CompTick()
        {
            base.CompTick();
            if (parent == null || !parent.Spawned || parent.Map == null)
                return;
            if (parent.IsHashIntervalTick(30))
            {
                SyncOccupantHediffs(parent.Map);
            }
        }

        private HediffDef cachedElevationHediff;
        private bool elevationHediffResolved;

        private void SyncOccupantHediffs(Map map)
        {
            if (Props == null || parent == null || map == null) return;
            if (!elevationHediffResolved)
            {
                cachedElevationHediff = DefDatabase<HediffDef>.GetNamedSilentFail(Props.elevationHediffDefName);
                elevationHediffResolved = true;
            }
            HediffDef targetDef = cachedElevationHediff;
            if (targetDef == null) return;

            GetEligibleOccupants(map, occupantBuffer);
            int cap = Math.Max(0, Props.maxOccupants);
            for (int i = 0; i < occupantBuffer.Count; i++)
            {
                Pawn p = occupantBuffer[i];
                if (i < cap && parent.Faction == Faction.OfPlayer)
                {
                    StripOtherElevationHediffs(p, targetDef);
                    if (p.health != null && p.health.hediffSet != null &&
                        p.health.hediffSet.GetFirstHediffOfDef(targetDef) == null)
                    {
                        p.health.AddHediff(targetDef);
                    }
                }
                else
                {
                    RemoveHediffOfDef(p, targetDef);
                }
            }
        }

        private void ClearAllOccupantHediffs(Map map)
        {
            if (parent == null || map == null || Props == null) return;
            HediffDef targetDef = DefDatabase<HediffDef>.GetNamedSilentFail(Props.elevationHediffDefName);
            CellRect rect = parent.OccupiedRect();
            foreach (IntVec3 c in rect)
            {
                if (!c.InBounds(map)) continue;
                List<Thing> things = c.GetThingList(map);
                for (int i = 0; i < things.Count; i++)
                {
                    Pawn p = things[i] as Pawn;
                    if (p != null && targetDef != null)
                        RemoveHediffOfDef(p, targetDef);
                }
            }
        }

        private static void StripOtherElevationHediffs(Pawn p, HediffDef keepDef)
        {
            if (p == null || p.health == null || p.health.hediffSet == null) return;
            List<Hediff> hediffs = p.health.hediffSet.hediffs;
            for (int i = hediffs.Count - 1; i >= 0; i--)
            {
                Hediff h = hediffs[i];
                if (h != null && h.def != null && h.def != keepDef &&
                    h.def.defName.StartsWith("TMM_WatchtowerElevation_", StringComparison.Ordinal))
                {
                    p.health.RemoveHediff(h);
                }
            }
        }

        private static void RemoveHediffOfDef(Pawn p, HediffDef def)
        {
            if (p == null || p.health == null || p.health.hediffSet == null || def == null) return;
            Hediff existing = p.health.hediffSet.GetFirstHediffOfDef(def);
            if (existing != null)
                p.health.RemoveHediff(existing);
        }

        public override void PostDeSpawn(Map map, DestroyMode mode = DestroyMode.Vanish)
        {
            map.GetComponent<WatchtowerRoster>().RemoveTower(parent);
            ClearAllOccupantHediffs(map);
            base.PostDeSpawn(map, mode);
        }

        public override void PostDestroy(DestroyMode mode, Map previousMap)
        {
            if (previousMap != null) previousMap.GetComponent<WatchtowerRoster>().RemoveTower(parent);
            ClearAllOccupantHediffs(previousMap);
            base.PostDestroy(mode, previousMap);
        }

        public override IEnumerable<Gizmo> CompGetGizmosExtra()
        {
            if (!parent.Spawned || parent.Faction != Faction.OfPlayer) yield break;
            yield return new Command_Action
            {
                defaultLabel = "TMM.Watchtower.GuardsGizmo".Translate(),
                defaultDesc = "TMM.Watchtower.GuardsDesc".Translate(),
                icon = TexCommand.Draft,
                action = () => Find.WindowStack.Add(new Dialog_WatchtowerGuards((Building)parent))
            };
            yield return new Command_Action
            {
                defaultLabel = "TMM.Garrison.OpenGizmo".Translate(),
                defaultDesc = "TMM.Garrison.OpenDesc".Translate(),
                icon = TexCommand.SquadAttack,
                action = () => Find.WindowStack.Add(new Dialog_GarrisonConsole(parent.Map, GarrisonTab.Watchtowers))
            };
        }

        public override string CompInspectStringExtra()
        {
            if (Props == null) return null;
            string info = "TMM.Watchtower.Inspect".Translate(
                Props.stories,
                ActiveOccupantCount,
                Props.maxOccupants,
                Props.rangeBonus.ToString("0"));
            if (!parent.Spawned || parent.Faction != Faction.OfPlayer) return info;
            return info + "\n" + parent.Map.GetComponent<WatchtowerRoster>().Status((Building)parent);
        }

        public override IEnumerable<FloatMenuOption> CompFloatMenuOptions(Pawn selPawn)
        {
            if (parent == null || parent.Destroyed || !parent.Spawned || parent.Map == null ||
                parent.Faction != Faction.OfPlayer || Props == null)
                yield break;

            if (selPawn == null || !selPawn.IsColonistPlayerControlled || selPawn.Dead || selPawn.Downed)
                yield break;

            if (parent.OccupiedRect().Contains(selPawn.Position))
            {
                yield return new FloatMenuOption("TMM.Watchtower.AlreadyStationed".Translate(), null);
                yield break;
            }

            int active = ActiveOccupantCount;
            if (active >= Props.maxOccupants)
            {
                yield return new FloatMenuOption("TMM.Watchtower.FullOption".Translate(Props.maxOccupants), null);
                yield break;
            }

            IntVec3 bestCell = FindFreeReachableCell(selPawn);
            if (!bestCell.IsValid)
                yield break;

            Building towerBuilding = parent as Building;
            Map map = parent.Map;
            yield return new FloatMenuOption(
                "TMM.Watchtower.BoardOption".Translate(parent.LabelShort, active, Props.maxOccupants),
                delegate
                {
                    if (towerBuilding == null || towerBuilding.Destroyed || !towerBuilding.Spawned ||
                        towerBuilding.Map != map || towerBuilding.Faction != Faction.OfPlayer)
                        return;
                    if (!selPawn.IsColonistPlayerControlled || selPawn.Dead || selPawn.Downed || selPawn.Map != map)
                        return;
                    if (ActiveOccupantCount >= Props.maxOccupants)
                        return;
                    IntVec3 dest = FindFreeReachableCell(selPawn);
                    if (!dest.IsValid)
                        return;
                    Job job = JobMaker.MakeJob(JobDefOf.Goto, dest);
                    selPawn.jobs.TryTakeOrderedJob(job, JobTag.Misc);
                });
        }

        private IntVec3 FindFreeReachableCell(Pawn selPawn)
        {
            if (parent == null || !parent.Spawned || parent.Map == null || selPawn == null)
                return IntVec3.Invalid;
            Map map = parent.Map;
            IntVec3 best = IntVec3.Invalid;
            int bestDist = int.MaxValue;
            foreach (IntVec3 c in parent.OccupiedRect())
            {
                if (!c.InBounds(map) || !c.Standable(map)) continue;
                bool occupied = false;
                List<Thing> things = c.GetThingList(map);
                for (int i = 0; i < things.Count; i++)
                {
                    Pawn other = things[i] as Pawn;
                    if (other != null && other != selPawn && IsEligibleGunner(other))
                    {
                        occupied = true;
                        break;
                    }
                }
                if (occupied) continue;
                if (!selPawn.CanReach(c, PathEndMode.OnCell, Danger.Deadly)) continue;
                int dist = c.DistanceToSquared(selPawn.Position);
                if (dist < bestDist)
                {
                    bestDist = dist;
                    best = c;
                }
            }
            return best;
        }
    }

    public static class WatchtowerUtility
    {
        public static CompWatchtower GetActiveWatchtower(Pawn pawn)
        {
            if (pawn == null || !pawn.Spawned || pawn.Map == null || pawn.Dead || pawn.Downed)
                return null;
            if (!pawn.IsColonist || pawn.Faction != Faction.OfPlayer)
                return null;

            List<Thing> things = pawn.Position.GetThingList(pawn.Map);
            for (int i = 0; i < things.Count; i++)
            {
                Building b = things[i] as Building;
                if (b == null || b.Faction != Faction.OfPlayer) continue;
                CompWatchtower wt = b.GetComp<CompWatchtower>();
                if (wt != null && wt.IsActiveOccupant(pawn))
                    return wt;
            }
            return null;
        }

        public static float GetRangeBonus(Pawn pawn)
        {
            CompWatchtower wt = GetActiveWatchtower(pawn);
            return wt != null && wt.Props != null ? wt.Props.rangeBonus : 0f;
        }

        public static bool IsArtificialOverlookableWall(IntVec3 c, Map map)
        {
            if (map == null || !c.InBounds(map)) return false;
            Building ed = c.GetEdifice(map);
            return ed != null && ed.def != null && ed.def.building != null &&
                !ed.def.building.isNaturalRock && ed.def.Fillage == FillCategory.Full;
        }

        internal static bool TryCollectOverlookedWalls(CompWatchtower wt, Map map, IntVec3 sourceSq, IntVec3 targetLoc,
            IntVec3 explicitTargetCell, HashSet<IntVec3> outWalls)
        {
            if (wt == null || wt.Props == null || wt.parent == null || map == null) return false;
            if (!sourceSq.InBounds(map) || !targetLoc.InBounds(map)) return false;
            if (sourceSq.Roofed(map) || targetLoc.Roofed(map)) return false;
            if (!wt.parent.OccupiedRect().ExpandedBy(1).Contains(sourceSq)) return false;

            int wallsCrossed = 0;
            foreach (IntVec3 c in GenSight.PointsOnLineOfSight(sourceSq, targetLoc))
            {
                if (c == sourceSq || c == targetLoc) continue;
                if (c.Roofed(map)) return false;
                if (c.CanBeSeenOverFast(map)) continue;
                if (explicitTargetCell.IsValid && c == explicitTargetCell) return false;
                if (!IsArtificialOverlookableWall(c, map)) return false;
                wallsCrossed++;
                if (wallsCrossed > wt.Props.maxOverlookedWalls) return false;
                if (outWalls != null) outWalls.Add(c);
            }
            return wallsCrossed > 0;
        }

        public static bool HasElevatedLineOfSight(Pawn shooter, IntVec3 sourceSq, IntVec3 targetLoc)
        {
            if (shooter == null || shooter.Map == null) return false;
            CompWatchtower wt = GetActiveWatchtower(shooter);
            return TryCollectOverlookedWalls(wt, shooter.Map, sourceSq, targetLoc, IntVec3.Invalid, null);
        }
    }

    [StaticConstructorOnStartup]
    public static class WatchtowerHarmonyBootstrap
    {
        public sealed class ElevatedFlightContext : IExposable
        {
            public HashSet<IntVec3> allowedWallCells;
            private List<IntVec3> savedWallCells;
            public Thing intendedThing;
            public IntVec3 intendedCell = IntVec3.Invalid;

            public ElevatedFlightContext()
            {
                allowedWallCells = new HashSet<IntVec3>();
            }

            public ElevatedFlightContext(HashSet<IntVec3> cells, Thing intendedThing, IntVec3 intendedCell)
            {
                this.allowedWallCells = cells ?? new HashSet<IntVec3>();
                this.intendedThing = intendedThing;
                this.intendedCell = intendedCell;
            }

            public void ExposeData()
            {
                if (Scribe.mode == LoadSaveMode.Saving)
                {
                    savedWallCells = allowedWallCells != null ? allowedWallCells.ToList() : new List<IntVec3>();
                }
                Scribe_Collections.Look(ref savedWallCells, "allowedWallCells", LookMode.Value);
                Scribe_References.Look(ref intendedThing, "intendedThing");
                Scribe_Values.Look(ref intendedCell, "intendedCell", IntVec3.Invalid);
                if (Scribe.mode == LoadSaveMode.PostLoadInit)
                {
                    allowedWallCells = savedWallCells != null ? new HashSet<IntVec3>(savedWallCells) : new HashSet<IntVec3>();
                }
            }
        }

        private static readonly FieldInfo s_destinationField = AccessTools.Field(typeof(Projectile), "destination");

        private static readonly ConditionalWeakTable<Projectile, ElevatedFlightContext> s_flightContexts =
            new ConditionalWeakTable<Projectile, ElevatedFlightContext>();

        public static bool HasElevatedFlight(Projectile p)
        {
            ElevatedFlightContext dummy;
            return p != null && s_flightContexts.TryGetValue(p, out dummy);
        }

        static WatchtowerHarmonyBootstrap()
        {
            var harmony = new Harmony("turbomegamod.watchtower");

            MethodInfo rangeGetter = AccessTools.PropertyGetter(typeof(Verb_LaunchProjectile), "EffectiveRange");
            if (rangeGetter != null)
            {
                harmony.Patch(rangeGetter, postfix: new HarmonyMethod(typeof(WatchtowerHarmonyBootstrap), "Postfix_Verb_EffectiveRange"));
            }

            MethodInfo canHitCell = AccessTools.Method(typeof(Verb), "CanHitCellFromCellIgnoringRange",
                new[] { typeof(IntVec3), typeof(IntVec3), typeof(bool) });
            if (canHitCell != null)
            {
                harmony.Patch(canHitCell, postfix: new HarmonyMethod(typeof(WatchtowerHarmonyBootstrap), "Postfix_Verb_CanHitCell"));
            }

            MethodInfo launchMethod = AccessTools.Method(typeof(Projectile), "Launch",
                new[]
                {
                    typeof(Thing), typeof(Vector3), typeof(LocalTargetInfo), typeof(LocalTargetInfo),
                    typeof(ProjectileHitFlags), typeof(bool), typeof(Thing), typeof(ThingDef)
                });
            if (launchMethod != null)
            {
                harmony.Patch(launchMethod, postfix: new HarmonyMethod(typeof(WatchtowerHarmonyBootstrap), "Postfix_Projectile_Launch"));
            }

            MethodInfo canHitThing = AccessTools.Method(typeof(Projectile), "CanHit", new[] { typeof(Thing) });
            if (canHitThing != null)
            {
                harmony.Patch(canHitThing, postfix: new HarmonyMethod(typeof(WatchtowerHarmonyBootstrap), "Postfix_Projectile_CanHit"));
            }

            MethodInfo exposeProjectile = AccessTools.Method(typeof(Projectile), "ExposeData");
            if (exposeProjectile != null)
            {
                harmony.Patch(exposeProjectile, postfix: new HarmonyMethod(typeof(WatchtowerHarmonyBootstrap), "Postfix_Projectile_ExposeData"));
            }

            MethodInfo coverChance = AccessTools.Method(typeof(CoverUtility), "CalculateOverallBlockChance",
                new[] { typeof(LocalTargetInfo), typeof(IntVec3), typeof(Map) });
            if (coverChance != null)
            {
                harmony.Patch(coverChance, postfix: new HarmonyMethod(typeof(WatchtowerHarmonyBootstrap), "Postfix_CoverUtility_CalculateBlockChance"));
            }
        }

        public static void Postfix_Verb_EffectiveRange(Verb __instance, ref float __result)
        {
            if (__instance == null || __instance.IsMeleeAttack || __instance.verbProps == null || __instance.verbProps.range <= 1.5f)
                return;
            Pawn caster = __instance.CasterPawn;
            if (caster == null) return;
            float bonus = WatchtowerUtility.GetRangeBonus(caster);
            if (bonus > 0f)
                __result += bonus;
        }

        public static void Postfix_Verb_CanHitCell(Verb __instance, IntVec3 sourceSq, IntVec3 targetLoc, ref bool __result)
        {
            if (__result || __instance == null || __instance.IsMeleeAttack ||
                __instance.verbProps == null || __instance.verbProps.range <= 1.5f)
                return;
            Pawn caster = __instance.CasterPawn;
            if (caster == null) return;
            if (WatchtowerUtility.HasElevatedLineOfSight(caster, sourceSq, targetLoc))
                __result = true;
        }

        public static void Postfix_Projectile_Launch(Projectile __instance, Thing launcher, Vector3 origin,
            LocalTargetInfo usedTarget, LocalTargetInfo intendedTarget)
        {
            if (__instance == null || __instance.Map == null)
                return;
            Pawn shooter = launcher as Pawn;
            if (shooter == null)
                return;
            CompWatchtower wt = WatchtowerUtility.GetActiveWatchtower(shooter);
            if (wt == null)
                return;
            if (!intendedTarget.IsValid || !usedTarget.IsValid)
                return;

            Map map = __instance.Map;
            IntVec3 originCell = origin.ToIntVec3();
            IntVec3 destCell = usedTarget.Cell;
            if (!originCell.InBounds(map) || !destCell.InBounds(map) || !intendedTarget.Cell.InBounds(map))
                return;
            if (originCell.Roofed(map) || destCell.Roofed(map) || intendedTarget.Cell.Roofed(map))
                return;
            if (!wt.parent.OccupiedRect().ExpandedBy(1).Contains(originCell))
                return;

            Vector3 dest = s_destinationField != null
                ? (Vector3)s_destinationField.GetValue(__instance)
                : destCell.ToVector3Shifted();

            var rayCells = new List<IntVec3>();
            var seenCells = new HashSet<IntVec3>();
            Vector3 diff = dest - origin;
            float dist = diff.MagnitudeHorizontal();
            int steps = Mathf.Max(1, Mathf.CeilToInt(dist / 0.2f));
            Vector3 stepVec = diff / steps;
            Vector3 cur = origin;
            for (int i = 0; i <= steps; i++)
            {
                IntVec3 c = cur.ToIntVec3();
                if (c != originCell && c != destCell && seenCells.Add(c))
                    rayCells.Add(c);
                cur += stepVec;
            }
            foreach (IntVec3 c in GenSight.PointsOnLineOfSight(originCell, destCell))
            {
                if (c != originCell && c != destCell && seenCells.Add(c))
                    rayCells.Add(c);
            }

            var allowedWalls = new HashSet<IntVec3>();
            for (int i = 0; i < rayCells.Count; i++)
            {
                IntVec3 c = rayCells[i];
                if (!c.InBounds(map) || c.Roofed(map))
                    return;
                if (c.CanBeSeenOverFast(map))
                    continue;
                if (c == intendedTarget.Cell)
                    return;
                if (!WatchtowerUtility.IsArtificialOverlookableWall(c, map))
                    return;
                allowedWalls.Add(c);
                if (allowedWalls.Count > wt.Props.maxOverlookedWalls)
                    return;
            }

            if (allowedWalls.Count > 0)
            {
                s_flightContexts.Remove(__instance);
                s_flightContexts.Add(__instance, new ElevatedFlightContext(allowedWalls, intendedTarget.Thing, intendedTarget.Cell));
            }
        }

        public static void Postfix_Projectile_CanHit(Projectile __instance, Thing thing, ref bool __result)
        {
            if (!__result || __instance == null || thing == null)
                return;
            Building b = thing as Building;
            if (b == null || b.def == null || b.def.Fillage != FillCategory.Full ||
                b.def.building == null || b.def.building.isNaturalRock)
                return;

            ElevatedFlightContext ctx;
            if (!s_flightContexts.TryGetValue(__instance, out ctx) || ctx == null)
                return;

            if (thing == ctx.intendedThing || (ctx.intendedCell.IsValid && b.Position == ctx.intendedCell))
                return;

            if (ctx.allowedWallCells.Contains(b.Position))
            {
                __result = false;
            }
        }

        public static void Postfix_Projectile_ExposeData(Projectile __instance)
        {
            if (__instance == null) return;
            if (Scribe.mode == LoadSaveMode.Saving)
            {
                ElevatedFlightContext ctx;
                if (s_flightContexts.TryGetValue(__instance, out ctx) && ctx != null && ctx.allowedWallCells != null && ctx.allowedWallCells.Count > 0)
                {
                    Scribe_Deep.Look(ref ctx, "TMM_wtFlight");
                }
            }
            else if (Scribe.mode == LoadSaveMode.LoadingVars)
            {
                ElevatedFlightContext loaded = null;
                Scribe_Deep.Look(ref loaded, "TMM_wtFlight");
                if (loaded != null)
                {
                    s_flightContexts.Remove(__instance);
                    s_flightContexts.Add(__instance, loaded);
                }
            }
        }

        public static void Postfix_CoverUtility_CalculateBlockChance(LocalTargetInfo target, IntVec3 shooterLoc, Map map, ref float __result)
        {
            Pawn p = target.Thing as Pawn;
            if (p == null || map == null || p.Map != map || shooterLoc.DistanceToSquared(p.Position) <= 2)
                return;
            if (__result >= 0.75f)
                return;
            CompWatchtower wt = WatchtowerUtility.GetActiveWatchtower(p);
            if (wt != null && wt.Props != null && wt.Props.coverBonus > 0f)
            {
                __result = Mathf.Min(__result + wt.Props.coverBonus, 0.75f);
            }
        }
    }
}
