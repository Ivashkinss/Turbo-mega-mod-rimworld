using System.Collections.Generic;
using RimWorld;
using UnityEngine;
using Verse;

namespace TurboMegaMod
{
    public sealed class CompProperties_TurretModGizmo : CompProperties
    {
        public CompProperties_TurretModGizmo()
        {
            compClass = typeof(CompTurretModGizmo);
        }
    }

    public sealed class CompTurretModGizmo : ThingComp
    {
        private bool IsTurretValidForMenu()
        {
            return parent != null && !parent.Destroyed && parent.Spawned &&
                parent.Map != null && parent.Faction == Faction.OfPlayer;
        }

        public override IEnumerable<Gizmo> CompGetGizmosExtra()
        {
            foreach (Gizmo g in base.CompGetGizmosExtra())
                yield return g;

            if (!IsTurretValidForMenu())
                yield break;

            CompWeaponMods mods = parent.GetComp<CompWeaponMods>();
            if (mods == null || mods.MaxSlots <= 0)
                yield break;

            yield return new Command_Action
            {
                defaultLabel = "TMM.Turret.ModsGizmo".Translate(),
                defaultDesc = "TMM.Turret.ModsGizmoDesc".Translate(),
                icon = ContentFinder<Texture2D>.Get("Things/Item/TMM/TMM_Mod_EmpModule", false) ?? TexCommand.Attack,
                action = delegate { OpenModsMenu(); }
            };
        }

        private void OpenModsMenu()
        {
            if (!IsTurretValidForMenu())
                return;

            CompWeaponMods mods = parent.GetComp<CompWeaponMods>();
            if (mods == null)
                return;

            var options = new List<FloatMenuOption>();

            if (mods.HasFreeSlot)
            {
                var seenDefs = new HashSet<string>();
                List<Thing> things = parent.Map.listerThings.ThingsInGroup(ThingRequestGroup.HaulableEver);
                for (int i = 0; i < things.Count; i++)
                {
                    Thing t = things[i];
                    if (t == null || t.Destroyed || !t.Spawned || t.IsForbidden(Faction.OfPlayer))
                        continue;
                    if (t.def == null || seenDefs.Contains(t.def.defName))
                        continue;
                    string failReason;
                    if (!mods.CanInstall(t, out failReason))
                        continue;

                    seenDefs.Add(t.def.defName);
                    Thing candidate = t;
                    options.Add(new FloatMenuOption(
                        "TMM.Turret.InstallModOption".Translate(candidate.LabelCapNoCount),
                        delegate
                        {
                            if (!IsTurretValidForMenu()) return;
                            CompWeaponMods currentMods = parent.GetComp<CompWeaponMods>();
                            if (currentMods == null) return;
                            if (candidate == null || candidate.Destroyed || !candidate.Spawned ||
                                candidate.Map != parent.Map || candidate.IsForbidden(Faction.OfPlayer))
                                return;
                            currentMods.InstallMod(candidate);
                        }));
                }
            }

            for (int i = 0; i < mods.InstalledMods.Count; i++)
            {
                InstalledModEntry capturedEntry = mods.InstalledMods[i];
                if (capturedEntry == null) continue;
                options.Add(new FloatMenuOption(
                    "TMM.Turret.RemoveModOption".Translate(capturedEntry.DisplayLabel()),
                    delegate
                    {
                        if (!IsTurretValidForMenu()) return;
                        CompWeaponMods currentMods = parent.GetComp<CompWeaponMods>();
                        if (currentMods == null) return;
                        int currentIdx = currentMods.InstalledMods.IndexOf(capturedEntry);
                        if (currentIdx >= 0)
                            currentMods.RemoveMod(currentIdx, parent.Map, parent.Position);
                    }));
            }

            if (options.Count == 0)
                options.Add(new FloatMenuOption("TMM.Turret.NoAvailableMods".Translate(), null));

            Find.WindowStack.Add(new FloatMenu(options));
        }

        public override void PostDestroy(DestroyMode mode, Map previousMap)
        {
            base.PostDestroy(mode, previousMap);
            if (mode == DestroyMode.Deconstruct && parent != null)
            {
                CompWeaponMods mods = parent.GetComp<CompWeaponMods>();
                if (mods != null)
                {
                    for (int i = mods.InstalledMods.Count - 1; i >= 0; i--)
                    {
                        mods.RemoveMod(i, previousMap, parent.Position, null, allowLimboFallback: true);
                    }
                }
            }
        }
    }
}
