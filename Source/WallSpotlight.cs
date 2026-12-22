using System;
using System.Collections.Generic;
using System.Reflection;
using HarmonyLib;
using RimWorld;
using Verse;

namespace TurboMegaMod
{
    public enum WallSpotlightMode { AlwaysOn, AutoNight, AlertOnly }

    public sealed class CompProperties_WallSpotlight : CompProperties_Glower
    {
        public CompProperties_WallSpotlight()
        {
            compClass = typeof(CompWallSpotlight);
        }
    }

    public sealed class CompWallSpotlight : CompGlower
    {
        private WallSpotlightMode mode = WallSpotlightMode.AlwaysOn;
        public WallSpotlightMode Mode { get { return mode; } }
        public bool IsProjectingNow { get { return registeredGrid != null; } }
        private string ModeLabel { get { return ("TMM.Spotlight." + mode).Translate(); } }

        public void SetMode(WallSpotlightMode newMode)
        {
            mode = newMode;
            UpdateLight();
        }

        public static List<Building> CollectPlayerSpotlights(Map map)
        {
            var result = new List<Building>();
            ThingDef def = DefDatabase<ThingDef>.GetNamedSilentFail("TMM_WallSpotlight");
            if (map == null || map.listerThings == null || def == null) return result;
            List<Thing> things = map.listerThings.ThingsOfDef(def);
            for (int i = 0; i < things.Count; i++)
            {
                var b = things[i] as Building;
                if (b != null && b.Spawned && b.Faction == Faction.OfPlayer && b.GetComp<CompWallSpotlight>() != null)
                    result.Add(b);
            }
            return result;
        }

        public static int SetModeForAllOnMap(Map map, WallSpotlightMode newMode)
        {
            List<Building> spotlights = CollectPlayerSpotlights(map);
            for (int i = 0; i < spotlights.Count; i++)
                spotlights[i].GetComp<CompWallSpotlight>().SetMode(newMode);
            return spotlights.Count;
        }

        public override void PostExposeData()
        {
            base.PostExposeData();
            Scribe_Values.Look(ref mode, "mode", WallSpotlightMode.AlwaysOn);
        }

        public override IEnumerable<Gizmo> CompGetGizmosExtra()
        {
            foreach (var gizmo in base.CompGetGizmosExtra()) yield return gizmo;
            if (parent.Faction != Faction.OfPlayer) yield break;
            yield return new Command_Action
            {
                defaultLabel = "TMM.Spotlight.Command".Translate(ModeLabel),
                defaultDesc = "TMM.Spotlight.Hint".Translate(),
                icon = parent.def.uiIcon,
                action = delegate
                {
                    mode = (WallSpotlightMode)(((int)mode + 1) % 3);
                    UpdateLight();
                }
            };
            yield return new Command_Action
            {
                defaultLabel = "TMM.Garrison.SpotlightAllGizmo".Translate(),
                defaultDesc = "TMM.Garrison.SpotlightAllDesc".Translate(),
                icon = parent.def.uiIcon,
                action = delegate
                {
                    var options = new List<FloatMenuOption>();
                    foreach (WallSpotlightMode targetMode in new[] { WallSpotlightMode.AlwaysOn, WallSpotlightMode.AutoNight, WallSpotlightMode.AlertOnly })
                    {
                        WallSpotlightMode chosen = targetMode;
                        string modeName = ("TMM.Spotlight." + chosen).Translate().ToString();
                        options.Add(new FloatMenuOption(modeName, delegate
                        {
                            int count = SetModeForAllOnMap(parent.Map, chosen);
                            Messages.Message("TMM.Garrison.SpotlightAllApplied".Translate(count, modeName), MessageTypeDefOf.NeutralEvent, false);
                        }));
                    }
                    Find.WindowStack.Add(new FloatMenu(options));
                }
            };
            yield return new Command_Action
            {
                defaultLabel = "TMM.Garrison.OpenGizmo".Translate(),
                defaultDesc = "TMM.Garrison.OpenDesc".Translate(),
                icon = TexCommand.SquadAttack,
                action = () => Find.WindowStack.Add(new Dialog_GarrisonConsole(parent.Map, GarrisonTab.Spotlights))
            };
        }

        private string StatusSuffix()
        {
            Map map = parent.Map;
            CompPowerTrader power = parent.GetComp<CompPowerTrader>();
            if (map == null || !HasSupport(map) || power == null || !power.PowerOn || !FlickUtility.WantsToBeOn(parent))
                return "TMM.Spotlight.StateOff".Translate();
            return (ShouldProject(map) ? "TMM.Spotlight.StateActive" : "TMM.Spotlight.StateStandby").Translate();
        }

        public override string CompInspectStringExtra()
        {
            return "TMM.Spotlight.InspectWithState".Translate(ModeLabel, StatusSuffix());
        }

        private bool ShouldProject(Map map)
        {
            if (mode == WallSpotlightMode.AutoNight) return map.skyManager.CurSkyGlow < 0.5f;
            if (mode != WallSpotlightMode.AlertOnly) return true;
            foreach (var target in map.attackTargetsCache.TargetsHostileToFaction(Faction.OfPlayer))
                if (target.Thing.Spawned && !target.ThreatDisabled(null) &&
                    GenHostility.IsActiveThreatToPlayer(target)) return true;
            return false;
        }

        private void IlluminateHostiles(Map map)
        {
            foreach (var target in map.attackTargetsCache.TargetsHostileToFaction(Faction.OfPlayer))
            {
                var pawn = target.Thing as Pawn;
                if (pawn == null || pawn.Map != map || pawn.Dead || !pawn.HostileTo(Faction.OfPlayer) ||
                    !LightsCell(map, pawn.Position)) continue;
                var def = DefDatabase<HediffDef>.GetNamed("TMM_Hediff_SpotlightIlluminated");
                var effect = pawn.health.hediffSet.GetFirstHediffOfDef(def) ?? pawn.health.AddHediff(def);
                // Refresh a single short lease, even where multiple beams overlap.
                if (effect != null) effect.TryGetComp<HediffComp_Disappears>().ticksToDisappear = 45;
            }
        }

        private const int ThrowDistance = 5;
        private const float BeamRadius = 6f;
        private static readonly ColorInt BeamColor = new ColorInt(250, 229, 178, 0);

        // The build uses 1.6 references. Resolve the 1.7 glow API once, then call it directly.
        private delegate int RegisterLight(GlowGrid grid, IntVec3 cell, float radius, ColorInt color,
            float overlightRadius, bool isCavePlant);
        private static readonly RegisterLight RegisterProjectedLight;
        private static readonly Action<GlowGrid, int> UnregisterProjectedLight;

        static CompWallSpotlight()
        {
            Type grid = typeof(GlowGrid);
            MethodInfo register = grid.GetMethod("RegisterCustomGlower",
                new[] { typeof(IntVec3), typeof(float), typeof(ColorInt), typeof(float), typeof(bool) });
            MethodInfo unregister = grid.GetMethod("DeregisterCustomGlower", new[] { typeof(int) });
            if (register != null && unregister != null && register.ReturnType == typeof(int) &&
                unregister.ReturnType == typeof(void))
            {
                RegisterProjectedLight = (RegisterLight)Delegate.CreateDelegate(typeof(RegisterLight), register, false);
                UnregisterProjectedLight = (Action<GlowGrid, int>)Delegate.CreateDelegate(typeof(Action<GlowGrid, int>), unregister, false);
            }
        }

        private static bool UsesProjection
        {
            get { return RegisterProjectedLight != null && UnregisterProjectedLight != null; }
        }

        protected override bool ShouldBeLitNow
        {
            get { return !UsesProjection && base.ShouldBeLitNow && HasSupport(parent.Map) && ShouldProject(parent.Map); }
        }

        private GlowGrid registeredGrid;
        private IntVec3 registeredCell = IntVec3.Invalid;
        private int lightHandle;

        public override void PostMapInit()
        {
            base.PostMapInit();
            UpdateLight();
        }

        public override void PostSpawnSetup(bool respawningAfterLoad)
        {
            base.PostSpawnSetup(respawningAfterLoad);
            if (!respawningAfterLoad) UpdateLight();
        }

        public override void ReceiveCompSignal(string signal)
        {
            base.ReceiveCompSignal(signal);
            if (signal == "PowerTurnedOn" || signal == "PowerTurnedOff" ||
                signal == "FlickedOn" || signal == "FlickedOff")
                UpdateLight();
        }

        public override void CompTick()
        {
            if (!parent.IsHashIntervalTick(30)) return;
            Map map = parent.Map;
            if (map == null) return;
            if (!HasSupport(map))
            {
                parent.Destroy(DestroyMode.Vanish);
                return;
            }
            UpdateLight();
        }

        public override void PostDeSpawn(Map map, DestroyMode mode)
        {
            RemoveLight();
            base.PostDeSpawn(map, mode);
        }

        public override void PreSwapMap()
        {
            RemoveLight();
            base.PreSwapMap();
        }

        public override void PostSwapMap()
        {
            base.PostSwapMap();
            UpdateLight();
        }

        private bool HasSupport(Map map)
        {
            if (map == null) return false;
            IntVec3 cell = parent.Position + GenAdj.CardinalDirections[parent.Rotation.AsInt];
            if (!cell.InBounds(map)) return false;
            Building wall = cell.GetEdifice(map);
            return wall != null && wall.def.Fillage == FillCategory.Full &&
                wall.def.building.supportsWallAttachments;
        }

        private void UpdateLight()
        {
            Map map = parent.Map;
            CompPowerTrader power = parent.GetComp<CompPowerTrader>();
            if (map == null || power == null) return;
            bool active = ShouldProject(map);
            power.PowerOutput = -power.Props.PowerConsumption * (active ? 1f : 0.1f);
            if (!UsesProjection)
            {
                UpdateLit(map);
                return;
            }
            if (!active || !power.PowerOn ||
                !FlickUtility.WantsToBeOn(parent) || !HasSupport(map))
            {
                RemoveLight();
                return;
            }

            IntVec3 towardWall = GenAdj.CardinalDirections[parent.Rotation.AsInt];
            IntVec3 center = parent.Position;
            for (int step = 0; step < ThrowDistance; step++)
            {
                IntVec3 next = center - towardWall;
                if (!next.InBounds(map) || !next.CanBeSeenOverFast(map)) break;
                center = next;
            }

            GlowGrid grid = map.glowGrid;
            if (registeredGrid != grid || registeredCell != center)
            {
                RemoveLight();
                lightHandle = RegisterProjectedLight(grid, center, BeamRadius, BeamColor, 0f, false);
                registeredGrid = grid;
                registeredCell = center;
            }
            IlluminateHostiles(map);
        }

        private void RemoveLight()
        {
            if (registeredGrid == null) return;
            UnregisterProjectedLight(registeredGrid, lightHandle);
            registeredGrid = null;
            registeredCell = IntVec3.Invalid;
        }

        internal bool LightsCell(Map map, IntVec3 cell)
        {
            return registeredGrid == map.glowGrid &&
                registeredCell.DistanceToSquared(cell) < BeamRadius * BeamRadius &&
                GenSight.LineOfSight(registeredCell, cell, map);
        }
    }

    [StaticConstructorOnStartup]
    internal static class WallSpotlightDarkness
    {
        private static readonly ThingDef Spotlight = DefDatabase<ThingDef>.GetNamedSilentFail("TMM_WallSpotlight");

        static WallSpotlightDarkness()
        {
            if (Spotlight == null) return;
            Type utility = AccessTools.TypeByName("DarknessCombatUtility");
            if (utility == null) return;
            MethodInfo target = AccessTools.Method(utility, "IsOutdoorsAndDark", new[] { typeof(Thing) });
            if (target != null && target.ReturnType == typeof(bool))
            {
                new Harmony("turbomegamod.wallspotlight").Patch(target,
                    postfix: new HarmonyMethod(typeof(WallSpotlightDarkness), "Postfix"));
            }
        }

        // Vanilla outdoor darkness uses skylight alone. Keep real local glow relevant
        // for spots lit by the wall spotlight, without changing ordinary outdoor lamps.
        private static void Postfix(Thing __0, ref bool __result)
        {
            if (!__result) return;
            Map map = __0.Map;
            IntVec3 cell = __0.Position;
            if (map == null || !cell.InBounds(map) || map.glowGrid.GroundGlowAt(cell, false, true) < 0.35f)
                return;

            var spotlights = map.listerThings.ThingsOfDef(Spotlight);
            for (int i = 0; i < spotlights.Count; i++)
            {
                CompWallSpotlight light = ((ThingWithComps)spotlights[i]).GetComp<CompWallSpotlight>();
                if (light != null && light.LightsCell(map, cell))
                {
                    __result = false;
                    return;
                }
            }
        }
    }
}
