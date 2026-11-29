// Only installed in an isolated disposable game profile.
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using HarmonyLib;
using RimWorld;
using TurboMegaMod;
using UnityEngine;
using Verse;

[StaticConstructorOnStartup]
public static class UniformsAndEmpProbeLaunch
{
    static UniformsAndEmpProbeLaunch()
    {
        if (Environment.GetCommandLineArgs().Contains("-tmm-uniforms-emp-reload"))
        {
            LongEventHandler.ExecuteWhenFinished(() => GameDataSaveLoader.LoadGame("TMM-UniformsEmpTest"));
        }
    }
}

public sealed class UniformsAndEmpProbe : MapComponent
{
    private Pawn shooter;
    private ThingWithComps empRifle;
    private List<Pawn> mannequins = new List<Pawn>();
    private int step;
    private int screenshotDelay;
    private bool screenshotPending;
    private string screenshotName;
    private bool done;

    private readonly List<string> checks = new List<string>();
    private readonly List<string> errors = new List<string>();

    public UniformsAndEmpProbe(Map map) : base(map) { }

    public override void ExposeData()
    {
        base.ExposeData();
        Scribe_References.Look(ref shooter, "ue_shooter");
        Scribe_References.Look(ref empRifle, "ue_empRifle");
        Scribe_Collections.Look(ref mannequins, "ue_mannequins", LookMode.Reference);
    }

    private static bool HasArg(string f) { return Environment.GetCommandLineArgs().Contains(f); }

    private void Assert(bool cond, string name, string detail)
    {
        checks.Add(name + "=" + cond + " (" + detail + ")");
        if (!cond) errors.Add(name + ": " + detail);
    }

    private static void CaptureScreen(string name)
    {
        AccessTools.Method(AccessTools.TypeByName("UnityEngine.ScreenCapture"), "CaptureScreenshot", new[] { typeof(string) })
            .Invoke(null, new object[] { Path.Combine(GenFilePaths.SaveDataFolderPath, name) });
    }

    private static void ClearArea(Map map, CellRect rect)
    {
        foreach (var c in rect)
        {
            if (!c.InBounds(map)) continue;
            foreach (var t in c.GetThingList(map).ToArray())
            {
                if (t is Pawn) continue;
                if (t.def.destroyable) t.Destroy();
                else t.DeSpawn();
            }
            map.terrainGrid.SetTerrain(c, TerrainDefOf.Concrete);
            map.roofGrid.SetRoof(c, null);
        }
        map.regionAndRoomUpdater.RebuildAllRegionsAndRooms();
    }

    private static void CheckPortraitPixels(RenderTexture rt, out int opaque, out int magenta)
    {
        opaque = 0; magenta = 0;
        if (rt == null) return;
        RenderTexture prev = RenderTexture.active;
        RenderTexture.active = rt;
        Texture2D tex = new Texture2D(rt.width, rt.height, TextureFormat.ARGB32, false);
        tex.ReadPixels(new Rect(0, 0, rt.width, rt.height), 0, 0);
        tex.Apply();
        RenderTexture.active = prev;
        Color32[] px = tex.GetPixels32();
        for (int i = 0; i < px.Length; i++)
        {
            Color32 c = px[i];
            if (c.a > 128) opaque++;
            if (c.a > 128 && c.r > 110 && c.g < 30 && c.b > 60 && c.b < c.r) magenta++;
        }
        UnityEngine.Object.Destroy(tex);
    }

    private static bool FireSingleHit(Pawn attacker, ThingWithComps weapon, Pawn target)
    {
        Verb verb = weapon.GetComp<CompEquippable>().PrimaryVerb;
        if (verb == null) return false;
        verb.caster = attacker;
        // Try firing directly; if shot misses, retry up to 8 times with shooting 20.
        float hpBefore = target.health.summaryHealth.SummaryHealthPercent;
        bool stunnedBefore = target.stances != null && target.stances.stunner != null && target.stances.stunner.Stunned;
        for (int i = 0; i < 8; i++)
        {
            ThingDef projDef = verb.GetProjectile();
            Projectile proj = (Projectile)GenSpawn.Spawn(projDef, attacker.Position, attacker.Map);
            proj.Launch(attacker, attacker.DrawPos, target, target, ProjectileHitFlags.IntendedTarget, false, weapon);
            // Force immediate impact on target to exercise real Projectile.Impact + Pawn.PostApplyDamage deterministically.
            AccessTools.Method(typeof(Projectile), "Impact", new[] { typeof(Thing), typeof(bool) })
                .Invoke(proj, new object[] { target, false });
            if (target.health.summaryHealth.SummaryHealthPercent < hpBefore ||
                (target.stances != null && target.stances.stunner != null && target.stances.stunner.Stunned != stunnedBefore))
                return true;
        }
        return false;
    }

    private Faction FindHostileMechFaction()
    {
        return Find.FactionManager.FirstFactionOfDef(FactionDefOf.Mechanoid)
            ?? Find.FactionManager.AllFactionsListForReading.FirstOrDefault(f => f.HostileTo(Faction.OfPlayer));
    }

    private Faction FindHostileHumanFaction()
    {
        return Find.FactionManager.AllFactionsListForReading
            .FirstOrDefault(f => f.HostileTo(Faction.OfPlayer) && f.def.humanlikeFaction);
    }

    public override void MapComponentOnGUI()
    {
        if (done || Find.CurrentMap != map) return;
        bool isFresh = HasArg("-tmm-uniforms-emp-fresh");
        bool isReload = HasArg("-tmm-uniforms-emp-reload");
        if (!isFresh && !isReload) return;

        if (screenshotPending && Event.current != null && Event.current.type == EventType.Repaint)
        {
            if (screenshotDelay > 0)
            {
                screenshotDelay--;
                return;
            }
            CaptureScreen(screenshotName);
            screenshotPending = false;
            return;
        }

        try
        {
            if (isFresh && step == 0)
            {
                RunFresh();
                step = 1;
                return;
            }
            if (isFresh && step == 1 && !screenshotPending)
            {
                GameDataSaveLoader.SaveGame("TMM-UniformsEmpTest");
                Assert(File.Exists(GenFilePaths.FilePathForSavedGame("TMM-UniformsEmpTest")), "SavedUniformsEmpGame", "saved=True");
                WriteReport("UniformsAndEmpFreshProbe.json");
                done = true;
                return;
            }
            if (isReload && step == 0)
            {
                RunReload();
                step = 1;
                return;
            }
        }
        catch (Exception ex)
        {
            errors.Add("Exception: " + ex);
            WriteReport(isReload ? "UniformsAndEmpReloadProbe.json" : "UniformsAndEmpFreshProbe.json");
            done = true;
        }
    }

    private void RunFresh()
    {
        map.fogGrid.ClearAllFog();
        IntVec3 origin = map.Center;
        ClearArea(map, new CellRect(origin.x - 8, origin.z - 6, 17, 13));

        // 1. Check all 3 uniform defs + EMP module def.
        var tunicDef = DefDatabase<ThingDef>.GetNamedSilentFail("TMM_Apparel_MilitaryTunic");
        var coatDef = DefDatabase<ThingDef>.GetNamedSilentFail("TMM_Apparel_FieldPeaCoat");
        var helmDef = DefDatabase<ThingDef>.GetNamedSilentFail("TMM_Apparel_SteelCombatHelmet");
        var cargoDef = DefDatabase<ThingDef>.GetNamedSilentFail("TMM_Apparel_CargoPants");
        var empDef = DefDatabase<ThingDef>.GetNamedSilentFail("TMM_Mod_EmpModule");

        Assert(tunicDef != null && coatDef != null && helmDef != null && empDef != null, "AllDefsLoaded",
            string.Format("tunic={0},coat={1},helm={2},emp={3}", tunicDef != null, coatDef != null, helmDef != null, empDef != null));
        Assert(tunicDef.LabelCap.ToString() == "Армейский полевой китель" &&
               coatDef.LabelCap.ToString() == "Армейский утеплённый бушлат" &&
               helmDef.LabelCap.ToString() == "Армейская стальная каска" &&
               empDef.LabelCap.ToString() == "ЭМИ-модуль оружия",
            "RussianLabelsLoaded",
            string.Format("{0} | {1} | {2} | {3}", tunicDef.LabelCap, coatDef.LabelCap, helmDef.LabelCap, empDef.LabelCap));
        Assert(tunicDef.uiIcon != BaseContent.BadTex && coatDef.uiIcon != BaseContent.BadTex &&
               helmDef.uiIcon != BaseContent.BadTex && empDef.uiIcon != BaseContent.BadTex,
            "AllIconsValid", "ok");

        // 2. Spawn 5 colonists across all 5 body types and dress them in MilitaryUniforms + CargoPants.
        string[] bodyDefs = { "Male", "Female", "Thin", "Hulk", "Fat" };
        for (int i = 0; i < bodyDefs.Length; i++)
        {
            BodyTypeDef btd = DefDatabase<BodyTypeDef>.GetNamed(bodyDefs[i]);
            Gender g = bodyDefs[i] == "Female" ? Gender.Female : Gender.Male;
            Pawn p = PawnGenerator.GeneratePawn(new PawnGenerationRequest(PawnKindDefOf.Colonist, Faction.OfPlayer,
                forceGenerateNewPawn: true, canGeneratePawnRelations: false, fixedGender: g, fixedBiologicalAge: 28,
                allowDowned: false, allowAddictions: false));
            p.story.bodyType = btd;
            GenSpawn.Spawn(p, origin + new IntVec3(-4 + i * 2, 0, -2), map, Rot4.South);
            p.apparel.DestroyAll();
            p.apparel.Wear((Apparel)ThingMaker.MakeThing(cargoDef), false);
            p.apparel.Wear((Apparel)ThingMaker.MakeThing(tunicDef), false);
            // Put PeaCoat on 3 of them and leave 2 showing the Tunic directly!
            if (i % 2 == 0) p.apparel.Wear((Apparel)ThingMaker.MakeThing(coatDef), false);
            p.apparel.Wear((Apparel)ThingMaker.MakeThing(helmDef), false);
            p.Drawer.renderer.SetAllGraphicsDirty();
            RenderTexture rt = PortraitsCache.Get(p, new Vector2(192f, 192f), Rot4.South, default(Vector3), 1f, true, true, true, true);
            int opaque, magenta;
            CheckPortraitPixels(rt, out opaque, out magenta);
            bool treeOk = p.Drawer.renderer.renderTree != null && p.Drawer.renderer.renderTree.Resolved;
            Assert(treeOk && opaque > 1500 && magenta == 0 && p.apparel.WornApparelCount >= 3,
                "UniformRender_" + bodyDefs[i],
                string.Format("tree={0},worn={1},opaque={2},magenta={3}", treeOk, p.apparel.WornApparelCount, opaque, magenta));
            mannequins.Add(p);
        }

        // 3. Install TMM_Mod_EmpModule into Assault Rifle and test against suitable (Mechanoid) and unsuitable (Human) targets.
        shooter = PawnGenerator.GeneratePawn(new PawnGenerationRequest(PawnKindDefOf.Colonist, Faction.OfPlayer,
            forceGenerateNewPawn: true, canGeneratePawnRelations: false, fixedBiologicalAge: 30));
        shooter.skills.GetSkill(SkillDefOf.Shooting).Level = 20;
        GenSpawn.Spawn(shooter, origin + new IntVec3(-5, 0, 3), map);
        empRifle = (ThingWithComps)ThingMaker.MakeThing(ThingDef.Named("Gun_AssaultRifle"));
        var mods = empRifle.GetComp<CompWeaponMods>();
        Thing empItem = ThingMaker.MakeThing(empDef);
        bool installed = mods != null && mods.InstallMod(empItem);
        Assert(installed && mods.InstalledMods.Count == 1 && mods.InstalledMods[0].maxCharges == 0 && mods.InstalledMods[0].CanTrigger,
            "EmpModuleInstalledPermanent", "installed=" + installed);
        shooter.equipment.DestroyAllEquipment();
        shooter.equipment.AddEquipment(empRifle);

        // Suitable target: Mechanoid (Scyther) -> must be stunned by EMP.
        PawnKindDef mechKind = DefDatabase<PawnKindDef>.GetNamed("Mech_Scyther");
        Pawn mech = PawnGenerator.GeneratePawn(mechKind, FindHostileMechFaction());
        GenSpawn.Spawn(mech, origin + new IntVec3(1, 0, 3), map);
        bool hitMech = FireSingleHit(shooter, empRifle, mech);
        bool mechStunned = mech.stances != null && mech.stances.stunner != null && mech.stances.stunner.Stunned;
        Assert(hitMech && mechStunned, "EmpStunsMechanoid", "hit=" + hitMech + ",stunned=" + mechStunned);

        // Unsuitable target: unshielded human -> must NOT be stunned by EMP, and module remains permanent (charges=0, CanTrigger=true).
        Pawn human = PawnGenerator.GeneratePawn(new PawnGenerationRequest(PawnKindDefOf.SpaceRefugee, FindHostileHumanFaction(),
            forceGenerateNewPawn: true, canGeneratePawnRelations: false, fixedBiologicalAge: 28));
        if (human.apparel != null) human.apparel.DestroyAll();
        GenSpawn.Spawn(human, origin + new IntVec3(3, 0, 3), map);
        bool hitHuman = FireSingleHit(shooter, empRifle, human);
        bool humanNotStunned = human.stances == null || human.stances.stunner == null || !human.stances.stunner.Stunned;
        Assert(hitHuman && humanNotStunned && mods.InstalledMods[0].CanTrigger && mods.InstalledMods[0].charges == 0,
            "EmpDoesNotStunUnshieldedHumanAndStaysPermanent",
            string.Format("hit={0},notStunned={1},canTrigger={2}", hitHuman, humanNotStunned, mods.InstalledMods[0].CanTrigger));

        // Clean combat targets before camera screenshot of the 5 uniformed pawns.
        if (!mech.Destroyed) mech.Destroy();
        if (!human.Destroyed) human.Destroy();

        Find.CameraDriver.SetRootPosAndSize(new Vector3(origin.x + 0.5f, 15f, origin.z - 1.5f), 8.5f);
        Traverse.Create(Find.CameraDriver).Field("desiredSize").SetValue(8.5f);
        screenshotName = "Uniforms_5BodyTypes.png";
        screenshotDelay = 10;
        screenshotPending = true;
    }

    private void RunReload()
    {
        Assert(shooter != null && empRifle != null, "ReloadRestoredShooterAndRifle", "ok");
        var mods = empRifle.GetComp<CompWeaponMods>();
        Assert(mods != null && mods.InstalledMods.Count == 1 && mods.InstalledMods[0].modDefName == "TMM_Mod_EmpModule" && mods.InstalledMods[0].CanTrigger,
            "ReloadPreservedEmpModule", "count=" + (mods != null ? mods.InstalledMods.Count : -1));

        // Verify EMP module still stuns a mechanoid after save/load!
        IntVec3 origin = map.Center;
        Pawn mech = PawnGenerator.GeneratePawn(DefDatabase<PawnKindDef>.GetNamed("Mech_Scyther"), FindHostileMechFaction());
        GenSpawn.Spawn(mech, origin + new IntVec3(1, 0, 3), map);
        bool hitMech = FireSingleHit(shooter, empRifle, mech);
        bool mechStunned = mech.stances != null && mech.stances.stunner != null && mech.stances.stunner.Stunned;
        Assert(hitMech && mechStunned, "ReloadEmpStillStunsMechanoid", "hit=" + hitMech + ",stunned=" + mechStunned);

        // Verify all 5 mannequins survived reload with resolved render trees.
        Assert(mannequins != null && mannequins.Count == 5 && mannequins.All(m => m != null && m.Drawer.renderer.renderTree.Resolved),
            "ReloadMannequinsResolved", "count=" + (mannequins != null ? mannequins.Count : -1));

        WriteReport("UniformsAndEmpReloadProbe.json");
        done = true;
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
