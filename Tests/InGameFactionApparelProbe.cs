using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Text;
using HarmonyLib;
using RimWorld;
using UnityEngine;
using Verse;

namespace TurboMegaMod
{
    /// <summary>
    /// In-game verification probe for all 32 faction apparel items &amp; 10 research projects:
    /// - Wears one item per faction and verifies armor + stat bonuses;
    /// - Verifies angel_only apparel blocks humans and fits TMM_Angel;
    /// - Verifies super_mutant_only apparel blocks humans and fits TMM_SuperMutant;
    /// - Verifies quest recipe gating (locked without flag, unlocked after SparkStory.SetFlag);
    /// - Verifies Power Armor uses layer TMM_PowerArmor and stacks over Shell + TMM_Backpack;
    /// - Verifies special effects (MoveSpeed +0.08 on nocturnal coat, -35% demon damage on angel raiment,
    ///   self-repair on living bioferrite carapace).
    /// Activated via -tmm-faction-apparel-probe.
    /// </summary>
    public sealed class InGameFactionApparelProbe : MapComponent
    {
        private sealed class CheckItem
        {
            public string name;
            public bool passed;
            public string expected;
            public string actual;
        }

        private static bool s_completed;
        private int m_ticksWaited;
        private List<CheckItem> m_checks = new List<CheckItem>();
        private List<string> m_errors = new List<string>();

        public InGameFactionApparelProbe(Map map) : base(map)
        {
        }

        private static bool ProbeEnabled
        {
            get
            {
                string[] args = Environment.GetCommandLineArgs();
                for (int i = 0; i < args.Length; i++)
                {
                    if (string.Equals(args[i], "-tmm-faction-apparel-probe", StringComparison.OrdinalIgnoreCase)) return true;
                }
                return false;
            }
        }

        public override void MapComponentTick()
        {
            if (s_completed || !ProbeEnabled) return;
            if (map != Find.AnyPlayerHomeMap) return;

            m_ticksWaited++;
            if (m_ticksWaited < 30) return;

            s_completed = true;
            Application.logMessageReceived += OnUnityLog;

            try
            {
                RunAllChecks();
            }
            catch (Exception ex)
            {
                m_errors.Add("Unhandled exception: " + ex.ToString());
            }
            finally
            {
                Application.logMessageReceived -= OnUnityLog;
                WriteReport("FactionApparelProbe.json");
                bool uiPassed = m_errors.Count == 0 && m_checks.Count > 0 && m_checks.TrueForAll(c => c.passed);
                System.IO.File.WriteAllText(System.IO.Path.Combine(GenFilePaths.SaveDataFolderPath, "FactionApparelUiProbe.json"), "{\"passed\":" + (uiPassed ? "true" : "false") + "}");
                // The test harness closes the game after its own reports.
            }
        }

        private void OnUnityLog(string condition, string stackTrace, LogType type)
        {
            if (type == LogType.Error || type == LogType.Exception)
            {
                m_errors.Add(type.ToString() + ": " + condition);
            }
        }

        private void RunAllChecks()
        {
            IntVec3 origin = FindClearCenter();
            VerifyModernGear();

            // ---------------- 1. ALL 10 RESEARCH PROJECTS LOADED ----------------
            string[] researchIds = new string[]
            {
                "TMM_WastelandMilitaryGear",
                "TMM_VaultTecStandards",
                "TMM_RadSurvivalGear",
                "TMM_HuntersMilitiaCraft",
                "TMM_OccultTailoring",
                "TMM_SuperMutantArmor",
                "TMM_UndergroundElectronics",
                "TMM_BrotherhoodGear",
                "TMM_InstituteTextiles",
                "TMM_ClanBioferriteCraft"
            };
            int researchLoaded = 0;
            for (int i = 0; i < researchIds.Length; i++)
            {
                if (DefDatabase<ResearchProjectDef>.GetNamedSilentFail(researchIds[i]) != null) researchLoaded++;
            }
            AddCheck("Research_All10Loaded", researchLoaded == 10, "10", researchLoaded.ToString());

            // ---------------- 2. ONE ITEM PER FACTION: WEAR + ARMOR & STAT CHECK ----------------
            VerifyHumanApparelStat("Faction_Hell_Suit", "TMM_Apparel_demon_crossroads_suit", StatDefOf.SocialImpact, 0.15f, 0.15f, origin);
            VerifyHumanApparelStat("Faction_BoS_Scribe", "TMM_Apparel_bos_scribe_fatigues", StatDefOf.ResearchSpeed, 0.10f, 0.20f, origin);
            VerifyHumanApparelStat("Faction_Outcasts_Recon", "TMM_Apparel_outcast_recon_underarmor", StatDefOf.MoveSpeed, 0.08f, 0.30f, origin);
            VerifyHumanApparelStat("Faction_Enclave_Officer", "TMM_Apparel_enclave_officer_uniform", StatDefOf.SocialImpact, 0.12f, 0.25f, origin);
            VerifyHumanApparelStat("Faction_Institute_LabCoat", "TMM_Apparel_institute_lab_coat", StatDefOf.ResearchSpeed, 0.14f, 0.14f, origin);
            VerifyHumanApparelStat("Faction_Railroad_Coat", "TMM_Apparel_railroad_armored_coat", StatDefOf.MoveSpeed, 0.06f, 0.90f, origin);
            VerifyHumanApparelStat("Faction_Gunners_Combat", "TMM_Apparel_gunner_combat_armor", StatDefOf.AimingDelayFactor, -0.02f, 0.88f, origin, true);
            VerifyHumanApparelStat("Faction_VaultTec_Jumpsuit", "TMM_Apparel_vault_tec_jumpsuit", StatDefOf.WorkSpeedGlobal, 0.06f, 0.20f, origin);
            VerifyHumanApparelStat("Faction_Hunters_Duster", "TMM_Apparel_hunter_leather_duster", StatDefOf.MeleeDodgeChance, 0.04f, 0.50f, origin);
            VerifyHumanApparelStat("Faction_MoL_TweedSuit", "TMM_Apparel_mol_arcane_tweed_suit", StatDefOf.ResearchSpeed, 0.10f, 0.42f, origin);
            VerifyHumanApparelStat("Faction_Ghouls_Frockcoat", "TMM_Apparel_ghoul_revolutionary_frockcoat", StatDefOf.SocialImpact, 0.15f, 0.40f, origin);

            // Nocturnal Clan Velvet Coat: specifically verify Claude's MoveSpeed +0.08 balance rule
            Pawn clanTester = SpawnPawn(null, Faction.OfPlayer, origin);
            float baseMove = clanTester.GetStatValue(StatDefOf.MoveSpeed);
            Apparel nocturnalCoat = MakeApparel("TMM_Apparel_clan_nocturnal_aristocrat_coat");
            if (nocturnalCoat != null) clanTester.apparel.Wear(nocturnalCoat, false);
            float moveDelta = clanTester.GetStatValue(StatDefOf.MoveSpeed) - baseMove;
            AddCheck("Faction_MonsterClans_NocturnalCoatSpeed008",
                nocturnalCoat != null && clanTester.apparel.WornApparel.Contains(nocturnalCoat) && moveDelta >= 0.06f && moveDelta <= 0.11f,
                "delta ~ +0.08", string.Format("{0:+0.000;-0.000}", moveDelta));

            // ---------------- 3. RACE RESTRICTION: ANGEL ONLY ----------------
            Pawn human = SpawnPawn(null, Faction.OfPlayer, origin + new IntVec3(2, 0, 0));
            Pawn angel = SpawnPawn("TMM_Angel", Faction.OfPlayer, origin + new IntVec3(3, 0, 0));
            ThingDef angelCoatDef = DefDatabase<ThingDef>.GetNamedSilentFail("TMM_Apparel_angel_vessel_trenchcoat");
            Apparel angelCoat = MakeApparel("TMM_Apparel_angel_vessel_trenchcoat");

            bool humanCanHasParts = angelCoatDef != null && ApparelUtility.HasPartsToWear(human, angelCoatDef);
            string humanCantReason;
            bool humanCanEquip = angelCoat != null && EquipmentUtility.CanEquip(angelCoat, human, out humanCantReason); // CHECK API
            if (angelCoat != null) human.apparel.Wear(angelCoat, false);
            bool humanWoreIt = angelCoat != null && human.apparel.WornApparel.Contains(angelCoat);

            bool angelCanHasParts = angelCoatDef != null && angel != null && ApparelUtility.HasPartsToWear(angel, angelCoatDef);
            if (angel != null && angelCoat != null) angel.apparel.Wear(angelCoat, false);
            bool angelWoreIt = angel != null && angelCoat != null && angel.apparel.WornApparel.Contains(angelCoat);

            AddCheck("Race_AngelCoatBlockedOnHuman", !humanCanHasParts && !humanCanEquip && !humanWoreIt,
                "all false", string.Format("hasParts={0}, canEquip={1}, worn={2}", humanCanHasParts, humanCanEquip, humanWoreIt));
            AddCheck("Race_AngelCoatWornByAngel", angelCanHasParts && angelWoreIt,
                "hasParts=true, worn=true", string.Format("hasParts={0}, worn={1}", angelCanHasParts, angelWoreIt));

            // ---------------- 4. RACE RESTRICTION: SUPER MUTANT ONLY ----------------
            Pawn mutant = SpawnPawn("TMM_SuperMutant", Faction.OfPlayer, origin + new IntVec3(-2, 0, 0));
            ThingDef harnessDef = DefDatabase<ThingDef>.GetNamedSilentFail("TMM_Apparel_mutant_scrap_harness");
            Apparel harness = MakeApparel("TMM_Apparel_mutant_scrap_harness");
            Apparel cageHelmet = MakeApparel("TMM_Apparel_mutant_rebar_cage_helmet");

            bool humanCanMutantArmor = harnessDef != null && ApparelUtility.HasPartsToWear(human, harnessDef);
            if (harness != null) human.apparel.Wear(harness, false);
            bool humanWoreMutantArmor = harness != null && human.apparel.WornApparel.Contains(harness);

            bool mutantCanArmor = harnessDef != null && mutant != null && ApparelUtility.HasPartsToWear(mutant, harnessDef);
            if (mutant != null && harness != null) mutant.apparel.Wear(harness, false);
            if (mutant != null && cageHelmet != null) mutant.apparel.Wear(cageHelmet, false);
            bool mutantWoreBoth = mutant != null && harness != null && cageHelmet != null &&
                                  mutant.apparel.WornApparel.Contains(harness) &&
                                  mutant.apparel.WornApparel.Contains(cageHelmet);

            AddCheck("Race_MutantArmorBlockedOnHuman", !humanCanMutantArmor && !humanWoreMutantArmor,
                "both false", string.Format("hasParts={0}, worn={1}", humanCanMutantArmor, humanWoreMutantArmor));
            AddCheck("Race_MutantArmorWornBySuperMutant", mutantCanArmor && mutantWoreBoth,
                "both worn", string.Format("hasParts={0}, bothWorn={1}", mutantCanArmor, mutantWoreBoth));

            // ---------------- 5. QUEST RECIPE FLAG GATING ----------------
            SparkStory story = SparkStory.Instance;
            RecipeDef t60Recipe = DefDatabase<RecipeDef>.GetNamedSilentFail("TMM_Make_bos_t60_power_armor");
            RecipeDef coatRecipe = DefDatabase<RecipeDef>.GetNamedSilentFail("TMM_Make_demon_infernal_trenchcoat");
            if (story != null && t60Recipe != null && coatRecipe != null)
            {
                story.SetFlag("unlock.bos_t60_power_armor", "false"); // CHECK API
                story.SetFlag("unlock.bos_t60_armor", "false");
                if (!t60Recipe.researchPrerequisite.IsFinished)
                    Find.ResearchManager.FinishProject(t60Recipe.researchPrerequisite, false, null, false);
                bool lockedBefore = !t60Recipe.AvailableNow;
                story.SetFlag("unlock.bos_t60_power_armor", "true"); // CHECK API
                bool unlockedAfter = t60Recipe.AvailableNow;

                story.SetFlag("unlock.demon_infernal_trenchcoat", "false");
                story.SetFlag("unlock.hell_operative_coat", "false");
                if (!coatRecipe.researchPrerequisite.IsFinished)
                    Find.ResearchManager.FinishProject(coatRecipe.researchPrerequisite, false, null, false);
                bool coatLockedBefore = !coatRecipe.AvailableNow;
                story.SetFlag("unlock.demon_infernal_trenchcoat", "true");
                bool coatUnlockedAfter = coatRecipe.AvailableNow;

                AddCheck("QuestRecipe_LockedWithoutFlagAndUnlockedWithFlag",
                    lockedBefore && unlockedAfter && coatLockedBefore && coatUnlockedAfter,
                    "t60(lock->open) & coat(lock->open)",
                    string.Format("t60({0}->{1}), coat({2}->{3})", lockedBefore, unlockedAfter, coatLockedBefore, coatUnlockedAfter));
            }
            else
            {
                AddCheck("QuestRecipe_LockedWithoutFlagAndUnlockedWithFlag", false, "story & recipes exist",
                    string.Format("story={0}, t60={1}, coat={2}", story != null, t60Recipe != null, coatRecipe != null));
            }

            // ---------------- 6. POWER ARMOR LAYER TMM_PowerArmor & STACKING ----------------
            string[] paDefs = new string[]
            {
                "TMM_Apparel_bos_t60_power_armor",
                "TMM_Apparel_outcast_power_armor",
                "TMM_Apparel_enclave_x01_power_armor",
                "TMM_Apparel_clan_bioferrite_carapace"
            };
            bool allInPowerLayer = true;
            for (int i = 0; i < paDefs.Length; i++)
            {
                ThingDef d = DefDatabase<ThingDef>.GetNamedSilentFail(paDefs[i]);
                if (d == null || d.apparel == null || d.apparel.layers == null || !HasLayer(d.apparel.layers, "TMM_PowerArmor"))
                {
                    allInPowerLayer = false;
                }
            }

            Pawn paWearer = SpawnPawn(null, Faction.OfPlayer, origin + new IntVec3(0, 0, 3));
            Apparel duster = MakeApparel("TMM_Apparel_railroad_armored_coat");
            Apparel backpack = MakeApparel("TMM_Backpack_Canvas");
            Apparel t60 = MakeApparel("TMM_Apparel_bos_t60_power_armor");
            if (duster != null) paWearer.apparel.Wear(duster, false);
            if (backpack != null) paWearer.apparel.Wear(backpack, false);
            if (t60 != null) paWearer.apparel.Wear(t60, false);

            bool stackedCleanly = duster != null && t60 != null &&
                                  paWearer.apparel.WornApparel.Contains(duster) &&
                                  paWearer.apparel.WornApparel.Contains(t60) &&
                                  (backpack == null || paWearer.apparel.WornApparel.Contains(backpack));
            AddCheck("PowerArmor_LayerTMM_PowerArmorAndStacks", allInPowerLayer && stackedCleanly,
                "all 4 in TMM_PowerArmor & stacks over coat+backpack",
                string.Format("allLayer={0}, stacked={1}", allInPowerLayer, stackedCleanly));

            // ---------------- 7. SPECIAL EFFECTS: SELF-REPAIR CARAPACE & ANGEL DAMAGE REDUCTION ----------------
            Apparel carapace = MakeApparel("TMM_Apparel_clan_bioferrite_carapace");
            bool repaired = false;
            if (carapace != null)
            {
                carapace.HitPoints = Mathf.Max(1, carapace.MaxHitPoints - 25);
                int hpBefore = carapace.HitPoints;
                CompLivingCarapaceRepair rep = carapace.GetComp<CompLivingCarapaceRepair>();
                if (rep != null) rep.StepRepair(600);
                repaired = carapace.HitPoints > hpBefore;
            }
            AddCheck("Special_BioferriteCarapaceSelfRepair", repaired, "HP increased", repaired.ToString());

            Pawn demonAttacker = SpawnPawn("TMM_Demon", FindHostileFaction(), origin + new IntVec3(-4, 0, 2));
            Pawn bareAngel = SpawnPawn("TMM_Angel", Faction.OfPlayer, origin + new IntVec3(-3, 0, 2));
            Pawn armoredAngel = SpawnPawn("TMM_Angel", Faction.OfPlayer, origin + new IntVec3(-3, 0, 3));
            Apparel raiment = MakeApparel("TMM_Apparel_angel_celestial_raiment");
            if (armoredAngel != null && raiment != null) armoredAngel.apparel.Wear(raiment, false);

            Log.Message("[TMM probe] angel diag: demonXeno=" + (demonAttacker != null && demonAttacker.genes != null && demonAttacker.genes.Xenotype != null ? demonAttacker.genes.Xenotype.defName : "null") + " demonFaction=" + (demonAttacker != null && demonAttacker.Faction != null ? demonAttacker.Faction.def.defName : "null") + " isSuper=" + FactionApparelUtil.IsSupernaturalSource(new DamageInfo(DamageDefOf.Blunt, 20f, 2f, -1f, demonAttacker), true) + " worn=" + (armoredAngel != null && raiment != null && armoredAngel.apparel.WornApparel.Contains(raiment)));
            // Deterministic: run the raiment's damage prefix on the same demon hit for an armoured and a bare angel and
            // compare the damage amount it lets through (random hit location and armour rolls would add noise).
            DamageInfo bareHit = new DamageInfo(DamageDefOf.Cut, 20f, 0f, -1f, demonAttacker);
            DamageInfo armoredHit = new DamageInfo(DamageDefOf.Cut, 20f, 0f, -1f, demonAttacker);
            if (bareAngel != null) FactionApparelHarmony.Prefix_Thing_TakeDamage(bareAngel, ref bareHit);
            if (armoredAngel != null) FactionApparelHarmony.Prefix_Thing_TakeDamage(armoredAngel, ref armoredHit);
            float bareDmg = bareHit.Amount;
            float armoredDmg = armoredHit.Amount;
            AddCheck("Special_AngelRaimentReducesDemonDamage",
                armoredAngel != null && raiment != null && armoredAngel.apparel.WornApparel.Contains(raiment) && Mathf.Abs(bareDmg - 20f) < 0.01f && Mathf.Abs(armoredDmg - 13f) < 0.05f,
                "bare=20, armored=13 (-35%)",
                string.Format("armored={0:0.0}, bare={1:0.0}", armoredDmg, bareDmg));

            CheckModernMilitaryGear(origin);
        }

        private void CheckModernMilitaryGear(IntVec3 origin)
        {
            string[] defNames = new string[]
            {
                "TMM_Bullet_545x39mm",
                "TMM_Gun_AK74M",
                "TMM_Bullet_556x45mm",
                "TMM_Gun_M4A1_Carbine",
                "TMM_Apparel_PlateCarrier",
                "TMM_Apparel_TacticalFastHelmet"
            };
            int loadedCount = 0;
            for (int i = 0; i < defNames.Length; i++)
            {
                if (DefDatabase<ThingDef>.GetNamedSilentFail(defNames[i]) != null) loadedCount++;
            }
            AddCheck("ModernMilitary_All6DefsLoaded", loadedCount == 6, "6", loadedCount.ToString());

            CheckModernWeapon("ModernMilitary_Gun_AK74M", "TMM_Gun_AK74M", "TMM_Bullet_545x39mm");
            CheckModernWeapon("ModernMilitary_Gun_M4A1", "TMM_Gun_M4A1_Carbine", "TMM_Bullet_556x45mm");

            Apparel carrier = MakeApparel("TMM_Apparel_PlateCarrier");
            Apparel helmet = MakeApparel("TMM_Apparel_TacticalFastHelmet");
            BodyTypeDef[] bodies = new BodyTypeDef[]
            {
                BodyTypeDefOf.Male,
                BodyTypeDefOf.Female,
                BodyTypeDefOf.Thin,
                BodyTypeDefOf.Hulk,
                BodyTypeDefOf.Fat
            };
            Rot4[] rots = new Rot4[] { Rot4.South, Rot4.North, Rot4.East };

            bool carrierIconOk = HasValidSingleTexture(carrier);
            bool carrierWornOk = carrier != null;
            if (carrierWornOk)
            {
                for (int b = 0; b < bodies.Length && carrierWornOk; b++)
                {
                    ApparelGraphicRecord rec;
                    if (!ApparelGraphicRecordGetter.TryGetGraphicApparel(carrier, bodies[b], false, out rec) || rec.graphic == null)
                    {
                        carrierWornOk = false;
                        break;
                    }
                    for (int r = 0; r < rots.Length; r++)
                    {
                        Material mat = rec.graphic.MatAt(rots[r]);
                        if (mat == null || mat.mainTexture == null || mat.mainTexture == BaseContent.BadTex)
                        {
                            carrierWornOk = false;
                            break;
                        }
                    }
                }
            }
            AddCheck("ModernMilitary_PlateCarrierTextures", carrierIconOk && carrierWornOk,
                "icon+5x3 worn textures", string.Format("icon={0}, worn5x3={1}", carrierIconOk, carrierWornOk));

            bool helmetIconOk = HasValidSingleTexture(helmet);
            bool helmetWornOk = helmet != null;
            if (helmetWornOk)
            {
                ApparelGraphicRecord rec;
                if (!ApparelGraphicRecordGetter.TryGetGraphicApparel(helmet, BodyTypeDefOf.Male, false, out rec) || rec.graphic == null)
                {
                    helmetWornOk = false;
                }
                else
                {
                    for (int r = 0; r < rots.Length; r++)
                    {
                        Material mat = rec.graphic.MatAt(rots[r]);
                        if (mat == null || mat.mainTexture == null || mat.mainTexture == BaseContent.BadTex)
                        {
                            helmetWornOk = false;
                            break;
                        }
                    }
                }
            }
            AddCheck("ModernMilitary_FastHelmetTextures", helmetIconOk && helmetWornOk,
                "icon+3 worn textures", string.Format("icon={0}, worn3={1}", helmetIconOk, helmetWornOk));

            Pawn soldier = SpawnPawn(null, Faction.OfPlayer, origin + new IntVec3(1, 0, 1));
            if (soldier != null && carrier != null) soldier.apparel.Wear(carrier, false);
            if (soldier != null && helmet != null) soldier.apparel.Wear(helmet, false);
            float carrierSharp = carrier != null ? carrier.GetStatValue(StatDefOf.ArmorRating_Sharp) : 0f;
            float helmetSharp = helmet != null ? helmet.GetStatValue(StatDefOf.ArmorRating_Sharp) : 0f;
            bool wornBoth = soldier != null && carrier != null && helmet != null
                && soldier.apparel.WornApparel.Contains(carrier) && soldier.apparel.WornApparel.Contains(helmet);
            AddCheck("ModernMilitary_EquipAndArmorStats",
                wornBoth && carrierSharp >= 1.05f && helmetSharp >= 0.90f,
                "wornBoth=true, carrier>=1.05, helmet>=0.90",
                string.Format("wornBoth={0}, carrier={1:0.00}, helmet={2:0.00}", wornBoth, carrierSharp, helmetSharp));

            // ---------------- Neon #81: Modern Arsenal Pack 2 ----------------
            string[] pack2Defs = new string[]
            {
                "TMM_Bullet_762x54mmR",
                "TMM_Bullet_9x19mm",
                "TMM_Bullet_12Gauge",
                "TMM_Gun_SVD_Dragunov",
                "TMM_Gun_PKM_MachineGun",
                "TMM_Gun_MP5_SubmachineGun",
                "TMM_Gun_BenelliMFour",
                "TMM_Apparel_RipstopDesertPants",
                "TMM_Apparel_TacticalSoftshell"
            };
            int pack2LoadedCount = 0;
            for (int i = 0; i < pack2Defs.Length; i++)
            {
                if (DefDatabase<ThingDef>.GetNamedSilentFail(pack2Defs[i]) != null) pack2LoadedCount++;
            }
            AddCheck("ModernArsenalTwo_All9DefsLoaded", pack2LoadedCount == 9, "9", pack2LoadedCount.ToString());

            CheckModernWeapon("ModernArsenalTwo_Gun_SVD", "TMM_Gun_SVD_Dragunov", "TMM_Bullet_762x54mmR");
            CheckModernWeapon("ModernArsenalTwo_Gun_PKM", "TMM_Gun_PKM_MachineGun", "TMM_Bullet_762x54mmR");
            CheckModernWeapon("ModernArsenalTwo_Gun_MP5", "TMM_Gun_MP5_SubmachineGun", "TMM_Bullet_9x19mm");
            CheckModernWeapon("ModernArsenalTwo_Gun_BenelliMFour", "TMM_Gun_BenelliMFour", "TMM_Bullet_12Gauge");

            Apparel desertPants = MakeApparel("TMM_Apparel_RipstopDesertPants");
            bool pantsTexOk = HasValidSingleTexture(desertPants);
            float pantsHeatInsul = desertPants != null ? desertPants.GetStatValue(StatDefOf.Insulation_Heat) : 0f;
            float pantsMoveDelta = desertPants != null ? StatWorker.StatOffsetFromGear(desertPants, StatDefOf.MoveSpeed) : 0f;
            AddCheck("ModernArsenalTwo_RipstopPantsTextureAndStats",
                desertPants != null && pantsTexOk && pantsHeatInsul >= 15f && pantsMoveDelta >= 0.04f,
                "texOk, heatInsul>=15, move>=+0.04",
                string.Format("texOk={0}, heat={1:0.0}, move={2:+0.00;-0.00}", pantsTexOk, pantsHeatInsul, pantsMoveDelta));

            Apparel softshell = MakeApparel("TMM_Apparel_TacticalSoftshell");
            bool softshellIconOk = HasValidSingleTexture(softshell);
            bool softshellWornOk = softshell != null;
            if (softshellWornOk)
            {
                for (int b = 0; b < bodies.Length && softshellWornOk; b++)
                {
                    ApparelGraphicRecord rec;
                    if (!ApparelGraphicRecordGetter.TryGetGraphicApparel(softshell, bodies[b], false, out rec) || rec.graphic == null)
                    {
                        softshellWornOk = false;
                        break;
                    }
                    for (int r = 0; r < rots.Length; r++)
                    {
                        Material mat = rec.graphic.MatAt(rots[r]);
                        if (mat == null || mat.mainTexture == null || mat.mainTexture == BaseContent.BadTex)
                        {
                            softshellWornOk = false;
                            break;
                        }
                    }
                }
            }
            AddCheck("ModernArsenalTwo_SoftshellTextures", softshellIconOk && softshellWornOk,
                "icon+5x3 worn textures", string.Format("icon={0}, worn5x3={1}", softshellIconOk, softshellWornOk));

            if (soldier != null && desertPants != null) soldier.apparel.Wear(desertPants, false);
            if (soldier != null && softshell != null) soldier.apparel.Wear(softshell, false);
            bool fullLayered = soldier != null && desertPants != null && softshell != null && carrier != null && helmet != null
                && soldier.apparel.WornApparel.Contains(desertPants)
                && soldier.apparel.WornApparel.Contains(carrier)
                && soldier.apparel.WornApparel.Contains(softshell)
                && soldier.apparel.WornApparel.Contains(helmet);
            AddCheck("ModernArsenalTwo_FullLayeredEquip", fullLayered,
                "pants+carrier+softshell+helmet worn together",
                string.Format("fullLayered={0}, count={1}", fullLayered, soldier != null ? soldier.apparel.WornApparel.Count : -1));

            // ---------------- Neon #82: World Military Gear & Sidearms ----------------
            string[] pack3Defs = new string[]
            {
                "TMM_Bullet_9x18mm",
                "TMM_Bullet_45ACP",
                "TMM_Bullet_50AE",
                "TMM_Gun_MakarovPistol",
                "TMM_Gun_GlockNineteen",
                "TMM_Gun_ColtM1911_Pistol",
                "TMM_Gun_DesertEagle",
                "TMM_Apparel_OfficerPeakedCap",
                "TMM_Apparel_SovietUshanka",
                "TMM_Apparel_SpecialForcesBeret",
                "TMM_Apparel_AltynAssaultHelmet",
                "TMM_Apparel_BduWoodlandPants",
                "TMM_Apparel_GorkaMountainPants"
            };
            int pack3LoadedCount = 0;
            for (int i = 0; i < pack3Defs.Length; i++)
            {
                if (DefDatabase<ThingDef>.GetNamedSilentFail(pack3Defs[i]) != null) pack3LoadedCount++;
            }
            AddCheck("WorldMilitary82_All13DefsLoaded", pack3LoadedCount == 13, "13", pack3LoadedCount.ToString());

            CheckModernWeapon("WorldMilitary82_Gun_Makarov", "TMM_Gun_MakarovPistol", "TMM_Bullet_9x18mm");
            CheckModernWeapon("WorldMilitary82_Gun_Glock19", "TMM_Gun_GlockNineteen", "TMM_Bullet_9x19mm");
            CheckModernWeapon("WorldMilitary82_Gun_ColtM1911", "TMM_Gun_ColtM1911_Pistol", "TMM_Bullet_45ACP");
            CheckModernWeapon("WorldMilitary82_Gun_DesertEagle", "TMM_Gun_DesertEagle", "TMM_Bullet_50AE");

            Apparel bduPants = MakeApparel("TMM_Apparel_BduWoodlandPants");
            Apparel gorkaPants = MakeApparel("TMM_Apparel_GorkaMountainPants");
            bool bduTexOk = HasValidSingleTexture(bduPants);
            bool gorkaTexOk = HasValidSingleTexture(gorkaPants);
            float bduStealth = bduPants != null ? StatWorker.StatOffsetFromGear(bduPants, StatDefOf.HuntingStealth) : 0f;
            float bduCarry = bduPants != null ? StatWorker.StatOffsetFromGear(bduPants, StatDefOf.CarryingCapacity) : 0f;
            float gorkaCold = gorkaPants != null ? gorkaPants.GetStatValue(StatDefOf.Insulation_Cold) : 0f;
            float gorkaSharp = gorkaPants != null ? gorkaPants.GetStatValue(StatDefOf.ArmorRating_Sharp) : 0f;
            AddCheck("WorldMilitary82_PantsTexturesAndStats",
                bduPants != null && gorkaPants != null && bduTexOk && gorkaTexOk
                && bduStealth >= 0.05f && bduCarry >= 5f && gorkaCold >= 12f && gorkaSharp >= 0.22f,
                "bdu(tex,stealth>=0.05,carry>=5), gorka(tex,cold>=12,sharp>=0.22)",
                string.Format("bdu({0},{1:0.00},{2:0}), gorka({3},{4:0.0},{5:0.00})",
                    bduTexOk, bduStealth, bduCarry, gorkaTexOk, gorkaCold, gorkaSharp));

            string[] headgear82 = new string[]
            {
                "TMM_Apparel_OfficerPeakedCap",
                "TMM_Apparel_SovietUshanka",
                "TMM_Apparel_SpecialForcesBeret",
                "TMM_Apparel_AltynAssaultHelmet"
            };
            bool allHeadgearTexOk = true;
            int headgearChecked = 0;
            for (int h = 0; h < headgear82.Length; h++)
            {
                Apparel hg = MakeApparel(headgear82[h]);
                if (!HasValidSingleTexture(hg))
                {
                    allHeadgearTexOk = false;
                    break;
                }
                ApparelGraphicRecord rec;
                if (!ApparelGraphicRecordGetter.TryGetGraphicApparel(hg, BodyTypeDefOf.Male, false, out rec) || rec.graphic == null)
                {
                    allHeadgearTexOk = false;
                    break;
                }
                for (int r = 0; r < rots.Length; r++)
                {
                    Material mat = rec.graphic.MatAt(rots[r]);
                    if (mat == null || mat.mainTexture == null || mat.mainTexture == BaseContent.BadTex)
                    {
                        allHeadgearTexOk = false;
                        break;
                    }
                }
                if (!allHeadgearTexOk) break;
                headgearChecked++;
            }
            AddCheck("WorldMilitary82_HeadgearTextures", allHeadgearTexOk && headgearChecked == 4,
                "4 icons + 4x3 worn textures", string.Format("ok={0}, checked={1}", allHeadgearTexOk, headgearChecked));

            Apparel altyn = MakeApparel("TMM_Apparel_AltynAssaultHelmet");
            Apparel peakedCap = MakeApparel("TMM_Apparel_OfficerPeakedCap");
            Apparel ushanka = MakeApparel("TMM_Apparel_SovietUshanka");
            Apparel beret = MakeApparel("TMM_Apparel_SpecialForcesBeret");
            Pawn wearer82 = SpawnPawn(null, Faction.OfPlayer, origin + new IntVec3(2, 0, 1));
            if (wearer82 != null && altyn != null) wearer82.apparel.Wear(altyn, false);
            bool altynWorn = wearer82 != null && altyn != null && wearer82.apparel.WornApparel.Contains(altyn);
            float altynSharp = altyn != null ? altyn.GetStatValue(StatDefOf.ArmorRating_Sharp) : 0f;
            float capSocial = peakedCap != null ? StatWorker.StatOffsetFromGear(peakedCap, StatDefOf.SocialImpact) : 0f;
            float ushankaCold = ushanka != null ? ushanka.GetStatValue(StatDefOf.Insulation_Cold) : 0f;
            float beretAim = beret != null ? StatWorker.StatOffsetFromGear(beret, StatDefOf.AimingDelayFactor) : 0f;
            if (wearer82 != null && peakedCap != null) wearer82.apparel.Wear(peakedCap, false);
            bool capWorn = wearer82 != null && peakedCap != null && wearer82.apparel.WornApparel.Contains(peakedCap);
            AddCheck("WorldMilitary82_EquipAndStats",
                altynWorn && capWorn && altynSharp >= 1.00f && capSocial >= 0.10f && ushankaCold >= 30f && beretAim <= -0.04f,
                "altyn>=1.00, capSocial>=0.10, ushankaCold>=30, beretAim<=-0.04",
                string.Format("altyn={0:0.00}(worn={1}), capSocial={2:+0.00;-0.00}(worn={3}), ushankaCold={4:0.0}, beretAim={5:+0.00;-0.00}",
                    altynSharp, altynWorn, capSocial, capWorn, ushankaCold, beretAim));

            // ---------------- Neon #84: Combat Shirt, PASGT, & Specialist Backpacks ----------------
            string[] pack4Defs = new string[]
            {
                "TMM_Apparel_CombatShirt",
                "TMM_Apparel_PasgtKevlarHelmet",
                "TMM_Backpack_MedicPack",
                "TMM_Backpack_SapperPack"
            };
            int pack4Loaded = 0;
            for (int i = 0; i < pack4Defs.Length; i++)
            {
                if (DefDatabase<ThingDef>.GetNamedSilentFail(pack4Defs[i]) != null) pack4Loaded++;
            }
            AddCheck("SpecialistMilitary84_All4DefsLoaded", pack4Loaded == 4, "4", pack4Loaded.ToString());

            Apparel combatShirt = MakeApparel("TMM_Apparel_CombatShirt");
            bool shirtIconOk = HasValidSingleTexture(combatShirt);
            bool shirtWornOk = combatShirt != null;
            if (shirtWornOk)
            {
                for (int b = 0; b < bodies.Length && shirtWornOk; b++)
                {
                    ApparelGraphicRecord rec;
                    if (!ApparelGraphicRecordGetter.TryGetGraphicApparel(combatShirt, bodies[b], false, out rec) || rec.graphic == null)
                    {
                        shirtWornOk = false;
                        break;
                    }
                    for (int r = 0; r < rots.Length; r++)
                    {
                        Material mat = rec.graphic.MatAt(rots[r]);
                        if (mat == null || mat.mainTexture == null || mat.mainTexture == BaseContent.BadTex)
                        {
                            shirtWornOk = false;
                            break;
                        }
                    }
                }
            }
            AddCheck("SpecialistMilitary84_CombatShirtTextures", shirtIconOk && shirtWornOk,
                "icon+5x3 worn textures", string.Format("icon={0}, worn5x3={1}", shirtIconOk, shirtWornOk));

            Apparel pasgt = MakeApparel("TMM_Apparel_PasgtKevlarHelmet");
            bool pasgtIconOk = HasValidSingleTexture(pasgt);
            bool pasgtWornOk = pasgt != null;
            if (pasgtWornOk)
            {
                ApparelGraphicRecord rec;
                if (!ApparelGraphicRecordGetter.TryGetGraphicApparel(pasgt, BodyTypeDefOf.Male, false, out rec) || rec.graphic == null)
                {
                    pasgtWornOk = false;
                }
                else
                {
                    for (int r = 0; r < rots.Length; r++)
                    {
                        Material mat = rec.graphic.MatAt(rots[r]);
                        if (mat == null || mat.mainTexture == null || mat.mainTexture == BaseContent.BadTex)
                        {
                            pasgtWornOk = false;
                            break;
                        }
                    }
                }
            }
            float pasgtSharp = pasgt != null ? pasgt.GetStatValue(StatDefOf.ArmorRating_Sharp) : 0f;
            AddCheck("SpecialistMilitary84_PasgtTextures", pasgtIconOk && pasgtWornOk && pasgtSharp >= 0.75f,
                "icon+3 worn textures, sharp>=0.75",
                string.Format("icon={0}, worn3={1}, sharp={2:0.00}", pasgtIconOk, pasgtWornOk, pasgtSharp));

            Apparel medicPack = MakeApparel("TMM_Backpack_MedicPack");
            Apparel sapperPack = MakeApparel("TMM_Backpack_SapperPack");
            bool packsTexOk = HasValidSingleTexture(medicPack) && HasValidSingleTexture(sapperPack);
            float medCarry = medicPack != null ? StatWorker.StatOffsetFromGear(medicPack, StatDefOf.CarryingCapacity) : 0f;
            float medQual = medicPack != null ? StatWorker.StatOffsetFromGear(medicPack, StatDefOf.MedicalTendQuality) : 0f;
            float medSpeed = medicPack != null ? StatWorker.StatOffsetFromGear(medicPack, StatDefOf.MedicalTendSpeed) : 0f;
            BackpackExtension medExt = medicPack != null ? medicPack.def.GetModExtension<BackpackExtension>() : null;
            float sapCarry = sapperPack != null ? StatWorker.StatOffsetFromGear(sapperPack, StatDefOf.CarryingCapacity) : 0f;
            float sapConstr = sapperPack != null ? StatWorker.StatOffsetFromGear(sapperPack, StatDefOf.ConstructionSpeed) : 0f;
            float sapWork = sapperPack != null ? StatWorker.StatOffsetFromGear(sapperPack, StatDefOf.WorkSpeedGlobal) : 0f;
            BackpackExtension sapExt = sapperPack != null ? sapperPack.def.GetModExtension<BackpackExtension>() : null;
            AddCheck("SpecialistMilitary84_BackpacksAndStats",
                packsTexOk && medCarry >= 25f && medQual >= 0.09f && medSpeed >= 0.14f && medExt != null && medExt.bonusCaravanKg >= 20f
                && sapCarry >= 45f && sapConstr >= 0.11f && sapWork >= 0.04f && sapExt != null && sapExt.bonusCaravanKg >= 35f,
                "medic(carry>=25,qual>=0.09,spd>=0.14,kg>=20) + sapper(carry>=45,constr>=0.11,work>=0.04,kg>=35)",
                string.Format("tex={0}, med({1:0},{2:0.00},{3:0.00},kg={4:0}), sap({5:0},{6:0.00},{7:0.00},kg={8:0})",
                    packsTexOk, medCarry, medQual, medSpeed, medExt != null ? medExt.bonusCaravanKg : -1f,
                    sapCarry, sapConstr, sapWork, sapExt != null ? sapExt.bonusCaravanKg : -1f));

            Pawn specWearer = SpawnPawn(null, Faction.OfPlayer, origin + new IntVec3(3, 0, 1));
            Apparel specCarrier = MakeApparel("TMM_Apparel_PlateCarrier");
            Apparel specSoftshell = MakeApparel("TMM_Apparel_TacticalSoftshell");
            if (specWearer != null && combatShirt != null) specWearer.apparel.Wear(combatShirt, false);
            if (specWearer != null && specCarrier != null) specWearer.apparel.Wear(specCarrier, false);
            if (specWearer != null && specSoftshell != null) specWearer.apparel.Wear(specSoftshell, false);
            if (specWearer != null && pasgt != null) specWearer.apparel.Wear(pasgt, false);
            if (specWearer != null && medicPack != null) specWearer.apparel.Wear(medicPack, false);
            bool fiveLayers = specWearer != null
                && combatShirt != null && specWearer.apparel.WornApparel.Contains(combatShirt)
                && specCarrier != null && specWearer.apparel.WornApparel.Contains(specCarrier)
                && specSoftshell != null && specWearer.apparel.WornApparel.Contains(specSoftshell)
                && pasgt != null && specWearer.apparel.WornApparel.Contains(pasgt)
                && medicPack != null && specWearer.apparel.WornApparel.Contains(medicPack);
            AddCheck("SpecialistMilitary84_FiveLayerStacking", fiveLayers,
                "shirt+carrier+softshell+pasgt+medicPack all worn",
                string.Format("fiveLayers={0}, wornCount={1}", fiveLayers, specWearer != null ? specWearer.apparel.WornApparel.Count : -1));

            // ---------------- Neon #85: Officer Dress Greatcoat & Elite Arsenal Three ----------------
            string[] elite85Defs = new string[]
            {
                "TMM_Apparel_OfficerGreatcoat",
                "TMM_Bullet_9x39mmSP",
                "TMM_Gun_VSS_Vintorez",
                "TMM_Bullet_57x28mm",
                "TMM_Gun_FN_P90_PDW",
                "TMM_Bullet_762x51mmNATO",
                "TMM_Gun_SCAR_Heavy",
                "TMM_Bullet_50BMG",
                "TMM_Gun_Barrett_AntiMateriel"
            };
            int elite85Loaded = 0;
            for (int i = 0; i < elite85Defs.Length; i++)
            {
                if (DefDatabase<ThingDef>.GetNamedSilentFail(elite85Defs[i]) != null) elite85Loaded++;
            }
            AddCheck("EliteArsenal85_All9DefsLoaded", elite85Loaded == 9, "9", elite85Loaded.ToString());

            CheckModernWeapon("EliteArsenal85_Gun_VSS_Vintorez", "TMM_Gun_VSS_Vintorez", "TMM_Bullet_9x39mmSP");
            CheckModernWeapon("EliteArsenal85_Gun_FN_P90", "TMM_Gun_FN_P90_PDW", "TMM_Bullet_57x28mm");
            CheckModernWeapon("EliteArsenal85_Gun_SCAR_Heavy", "TMM_Gun_SCAR_Heavy", "TMM_Bullet_762x51mmNATO");
            CheckModernWeapon("EliteArsenal85_Gun_Barrett", "TMM_Gun_Barrett_AntiMateriel", "TMM_Bullet_50BMG");

            Apparel greatcoat = MakeApparel("TMM_Apparel_OfficerGreatcoat");
            bool greatcoatIconOk = HasValidSingleTexture(greatcoat);
            bool greatcoatWornOk = greatcoat != null;
            if (greatcoatWornOk)
            {
                for (int b = 0; b < bodies.Length && greatcoatWornOk; b++)
                {
                    ApparelGraphicRecord rec;
                    if (!ApparelGraphicRecordGetter.TryGetGraphicApparel(greatcoat, bodies[b], false, out rec) || rec.graphic == null)
                    {
                        greatcoatWornOk = false;
                        break;
                    }
                    for (int r = 0; r < rots.Length; r++)
                    {
                        Material mat = rec.graphic.MatAt(rots[r]);
                        if (mat == null || mat.mainTexture == null || mat.mainTexture == BaseContent.BadTex)
                        {
                            greatcoatWornOk = false;
                            break;
                        }
                    }
                }
            }
            AddCheck("EliteArsenal85_OfficerGreatcoatTextures", greatcoatIconOk && greatcoatWornOk,
                "icon+5x3 worn textures", string.Format("icon={0}, worn5x3={1}", greatcoatIconOk, greatcoatWornOk));

            Pawn officerWearer = SpawnPawn(null, Faction.OfPlayer, origin + new IntVec3(4, 0, 1));
            Apparel officerShirt = MakeApparel("TMM_Apparel_CombatShirt");
            Apparel officerCap = MakeApparel("TMM_Apparel_OfficerPeakedCap");
            if (officerWearer != null && officerShirt != null) officerWearer.apparel.Wear(officerShirt, false);
            if (officerWearer != null && officerCap != null) officerWearer.apparel.Wear(officerCap, false);
            if (officerWearer != null && greatcoat != null) officerWearer.apparel.Wear(greatcoat, false);
            bool officerLayerOk = officerWearer != null && officerShirt != null && officerCap != null && greatcoat != null
                && officerWearer.apparel.WornApparel.Contains(officerShirt)
                && officerWearer.apparel.WornApparel.Contains(officerCap)
                && officerWearer.apparel.WornApparel.Contains(greatcoat);
            float coatSocial = greatcoat != null ? StatWorker.StatOffsetFromGear(greatcoat, StatDefOf.SocialImpact) : 0f;
            float coatNeg = greatcoat != null ? StatWorker.StatOffsetFromGear(greatcoat, StatDefOf.NegotiationAbility) : 0f;
            float coatCold = greatcoat != null ? greatcoat.GetStatValue(StatDefOf.Insulation_Cold) : 0f;
            float coatSharp = greatcoat != null ? greatcoat.GetStatValue(StatDefOf.ArmorRating_Sharp) : 0f;
            AddCheck("EliteArsenal85_OfficerGreatcoatEquipAndStats",
                officerLayerOk && coatSocial >= 0.10f && coatNeg >= 0.06f && coatCold >= 22f && coatSharp >= 0.40f,
                "worn3, social>=0.10, neg>=0.06, cold>=22, sharp>=0.40",
                string.Format("worn3={0}, social={1:0.00}, neg={2:0.00}, cold={3:0.0}, sharp={4:0.00}",
                    officerLayerOk, coatSocial, coatNeg, coatCold, coatSharp));

            // ---------------- Neon #86: Heavy EOD Armor & Heavy Support Four ----------------
            string[] heavy86Defs = new string[]
            {
                "TMM_Apparel_HeavyEodArmor",
                "TMM_Bullet_RPG7_Rocket",
                "TMM_Gun_RPG7_Launcher",
                "TMM_Bullet_556x45mm_SAW",
                "TMM_Gun_M249_SAW",
                "TMM_Bullet_12Gauge_Buckshot",
                "TMM_Gun_SPAS12_Shotgun",
                "TMM_Bullet_338Lapua",
                "TMM_Gun_AWM_Sniper"
            };
            int heavy86Loaded = 0;
            for (int i = 0; i < heavy86Defs.Length; i++)
            {
                if (DefDatabase<ThingDef>.GetNamedSilentFail(heavy86Defs[i]) != null) heavy86Loaded++;
            }
            AddCheck("HeavySupport86_All9DefsLoaded", heavy86Loaded == 9, "9", heavy86Loaded.ToString());

            CheckModernWeapon("HeavySupport86_Gun_RPG7", "TMM_Gun_RPG7_Launcher", "TMM_Bullet_RPG7_Rocket");
            CheckModernWeapon("HeavySupport86_Gun_M249_SAW", "TMM_Gun_M249_SAW", "TMM_Bullet_556x45mm_SAW");
            CheckModernWeapon("HeavySupport86_Gun_SPAS12", "TMM_Gun_SPAS12_Shotgun", "TMM_Bullet_12Gauge_Buckshot");
            CheckModernWeapon("HeavySupport86_Gun_AWM", "TMM_Gun_AWM_Sniper", "TMM_Bullet_338Lapua");

            Apparel eodArmor = MakeApparel("TMM_Apparel_HeavyEodArmor");
            bool eodIconOk = HasValidSingleTexture(eodArmor);
            bool eodWornOk = eodArmor != null;
            if (eodWornOk)
            {
                for (int b = 0; b < bodies.Length && eodWornOk; b++)
                {
                    ApparelGraphicRecord rec;
                    if (!ApparelGraphicRecordGetter.TryGetGraphicApparel(eodArmor, bodies[b], false, out rec) || rec.graphic == null)
                    {
                        eodWornOk = false;
                        break;
                    }
                    for (int r = 0; r < rots.Length; r++)
                    {
                        Material mat = rec.graphic.MatAt(rots[r]);
                        if (mat == null || mat.mainTexture == null || mat.mainTexture == BaseContent.BadTex)
                        {
                            eodWornOk = false;
                            break;
                        }
                    }
                }
            }
            AddCheck("HeavySupport86_HeavyEodArmorTextures", eodIconOk && eodWornOk,
                "icon+5x3 worn textures", string.Format("icon={0}, worn5x3={1}", eodIconOk, eodWornOk));

            Pawn eodWearer = SpawnPawn(null, Faction.OfPlayer, origin + new IntVec3(5, 0, 1));
            Apparel eodShirt = MakeApparel("TMM_Apparel_CombatShirt");
            Apparel eodCoat = MakeApparel("TMM_Apparel_OfficerGreatcoat");
            Apparel eodHelm = MakeApparel("TMM_Apparel_AltynAssaultHelmet");
            if (eodWearer != null && eodShirt != null) eodWearer.apparel.Wear(eodShirt, false);
            if (eodWearer != null && eodArmor != null) eodWearer.apparel.Wear(eodArmor, false);
            if (eodWearer != null && eodCoat != null) eodWearer.apparel.Wear(eodCoat, false);
            if (eodWearer != null && eodHelm != null) eodWearer.apparel.Wear(eodHelm, false);
            bool eodLayersOk = eodWearer != null && eodShirt != null && eodArmor != null && eodCoat != null && eodHelm != null
                && eodWearer.apparel.WornApparel.Contains(eodShirt)
                && eodWearer.apparel.WornApparel.Contains(eodArmor)
                && eodWearer.apparel.WornApparel.Contains(eodCoat)
                && eodWearer.apparel.WornApparel.Contains(eodHelm);
            float eodSharp = eodArmor != null ? eodArmor.GetStatValue(StatDefOf.ArmorRating_Sharp) : 0f;
            float eodBlunt = eodArmor != null ? eodArmor.GetStatValue(StatDefOf.ArmorRating_Blunt) : 0f;
            float eodMove = eodArmor != null ? StatWorker.StatOffsetFromGear(eodArmor, StatDefOf.MoveSpeed) : 0f;
            float eodFlame = eodArmor != null ? StatWorker.StatOffsetFromGear(eodArmor, StatDefOf.Flammability) : 0f;
            AddCheck("HeavySupport86_HeavyEodArmorEquipAndStats",
                eodLayersOk && eodSharp >= 1.05f && eodBlunt >= 0.50f && eodMove <= -0.20f && eodFlame <= -0.20f,
                "worn4, sharp>=1.05, blunt>=0.50, move<=-0.20, flame<=-0.20",
                string.Format("worn4={0}, sharp={1:0.00}, blunt={2:0.00}, move={3:0.00}, flame={4:0.00}",
                    eodLayersOk, eodSharp, eodBlunt, eodMove, eodFlame));

            // ---------------- Neon #87: Military Armory & Field Fortifications ----------------
            string[] armory87Defs = new string[]
            {
                "TMM_MilitaryWeaponRack",
                "TMM_ArmorStand",
                "TMM_MilitaryAmmoCrate",
                "TMM_FieldBriefingBoard",
                "TMM_ReinforcedBarricade"
            };
            int armory87Loaded = 0;
            for (int i = 0; i < armory87Defs.Length; i++)
            {
                if (DefDatabase<ThingDef>.GetNamedSilentFail(armory87Defs[i]) != null) armory87Loaded++;
            }
            AddCheck("MilitaryArmory87_All5DefsLoaded", armory87Loaded == 5, "5", armory87Loaded.ToString());

            bool armoryTexOk = true;
            Rot4[] allRots = new Rot4[] { Rot4.North, Rot4.South, Rot4.East, Rot4.West };
            for (int i = 0; i < armory87Defs.Length && armoryTexOk; i++)
            {
                ThingDef bd = DefDatabase<ThingDef>.GetNamedSilentFail(armory87Defs[i]);
                Thing b = bd != null ? ThingMaker.MakeThing(bd, bd.MadeFromStuff ? ThingDefOf.Steel : null) : null;
                if (b == null || b.Graphic == null)
                {
                    armoryTexOk = false;
                    break;
                }
                for (int r = 0; r < allRots.Length; r++)
                {
                    Material mat = b.Graphic.MatAt(allRots[r]);
                    if (mat == null || mat.mainTexture == null || mat.mainTexture == BaseContent.BadTex)
                    {
                        armoryTexOk = false;
                        break;
                    }
                }
            }
            AddCheck("MilitaryArmory87_MultiTexturesValid", armoryTexOk, "5x4 rot mats valid", armoryTexOk.ToString());

            ThingDef rackDef = DefDatabase<ThingDef>.GetNamedSilentFail("TMM_MilitaryWeaponRack");
            ThingDef standDef = DefDatabase<ThingDef>.GetNamedSilentFail("TMM_ArmorStand");
            ThingDef crateDef = DefDatabase<ThingDef>.GetNamedSilentFail("TMM_MilitaryAmmoCrate");
            ThingDef akDef = DefDatabase<ThingDef>.GetNamedSilentFail("TMM_Gun_AK74M");
            ThingDef eodDef = DefDatabase<ThingDef>.GetNamedSilentFail("TMM_Apparel_HeavyEodArmor");
            Thing akThing = akDef != null ? ThingMaker.MakeThing(akDef) : null;
            Thing eodThing = eodDef != null ? ThingMaker.MakeThing(eodDef) : null;
            Thing compThing = ThingMaker.MakeThing(ThingDefOf.ComponentIndustrial);
            bool rackAllowsAk = rackDef != null && rackDef.building != null && rackDef.building.fixedStorageSettings != null
                && akThing != null && rackDef.building.fixedStorageSettings.AllowedToAccept(akThing)
                && eodThing != null && !rackDef.building.fixedStorageSettings.AllowedToAccept(eodThing);
            bool standAllowsEod = standDef != null && standDef.building != null && standDef.building.fixedStorageSettings != null
                && eodThing != null && standDef.building.fixedStorageSettings.AllowedToAccept(eodThing)
                && akThing != null && !standDef.building.fixedStorageSettings.AllowedToAccept(akThing);
            bool crateAllowsComp = crateDef != null && crateDef.building != null && crateDef.building.fixedStorageSettings != null
                && crateDef.building.fixedStorageSettings.AllowedToAccept(compThing);
            AddCheck("MilitaryArmory87_StorageSettingsValid", rackAllowsAk && standAllowsEod && crateAllowsComp,
                "rack=weapons, stand=apparel, crate=manufactured",
                string.Format("rack={0}, stand={1}, crate={2}", rackAllowsAk, standAllowsEod, crateAllowsComp));

            ThingDef barricadeDef = DefDatabase<ThingDef>.GetNamedSilentFail("TMM_ReinforcedBarricade");
            ThingDef boardDef = DefDatabase<ThingDef>.GetNamedSilentFail("TMM_FieldBriefingBoard");
            ResearchProjectDef milGearRes = DefDatabase<ResearchProjectDef>.GetNamedSilentFail("TMM_WastelandMilitaryGear");
            bool barStatsOk = barricadeDef != null && barricadeDef.fillPercent >= 0.65f
                && barricadeDef.GetStatValueAbstract(StatDefOf.MaxHitPoints, ThingDefOf.Steel) >= 450f;
            bool boardStatsOk = boardDef != null && boardDef.GetStatValueAbstract(StatDefOf.Beauty) >= 8f
                && milGearRes != null && boardDef.researchPrerequisites != null && boardDef.researchPrerequisites.Contains(milGearRes);
            AddCheck("MilitaryArmory87_BarricadeAndBriefingStats", barStatsOk && boardStatsOk,
                "bar(fill>=0.65,hp>=450) & board(beauty>=8,res=MilGear)",
                string.Format("bar={0}, board={1}", barStatsOk, boardStatsOk));
        }

        private void CheckModernWeapon(string checkName, string gunDefName, string bulletDefName)
        {
            ThingDef gunDef = DefDatabase<ThingDef>.GetNamedSilentFail(gunDefName);
            ThingDef bulletDef = DefDatabase<ThingDef>.GetNamedSilentFail(bulletDefName);
            Thing gun = gunDef != null ? ThingMaker.MakeThing(gunDef) : null;
            bool texOk = HasValidSingleTexture(gun);
            bool projOk = gunDef != null && bulletDef != null && gunDef.Verbs != null && gunDef.Verbs.Count > 0
                && gunDef.Verbs[0].defaultProjectile == bulletDef;
            bool labelOk = gunDef != null && !gunDef.label.NullOrEmpty();
            AddCheck(checkName, gun != null && texOk && projOk && labelOk,
                "spawned, texOk, proj=" + bulletDefName,
                string.Format("texOk={0}, projOk={1}, label={2}", texOk, projOk, gunDef != null ? gunDef.label : "null"));
        }

        private static bool HasValidSingleTexture(Thing thing)
        {
            if (thing == null || thing.Graphic == null) return false;
            Material mat = thing.Graphic.MatSingle;
            return mat != null && mat.mainTexture != null && mat.mainTexture != BaseContent.BadTex;
        }

        private void VerifyHumanApparelStat(string checkName, string defName, StatDef stat, float minDelta, float minSharpArmor, IntVec3 origin, bool lowerIsBetter = false)
        {
            Pawn p = SpawnPawn(null, Faction.OfPlayer, origin);
            Apparel ap = MakeApparel(defName);
            if (p == null || ap == null)
            {
                AddCheck(checkName, false, "pawn & apparel", "null");
                return;
            }

            p.apparel.Wear(ap, false);
            bool worn = p.apparel.WornApparel.Contains(ap);
            // The pawn's final stat is scaled and clamped by skills (a clumsy pawn keeps 0 dodge), so check the bonus the
            // garment itself gives, which is what the item defines.
            float delta = StatWorker.StatOffsetFromGear(ap, stat);
            float sharp = ap.GetStatValue(StatDefOf.ArmorRating_Sharp);

            bool statOk = lowerIsBetter ? (delta <= minDelta) : (delta >= minDelta);
            bool armorOk = sharp >= minSharpArmor;
            AddCheck(checkName, worn && statOk && armorOk,
                string.Format("worn, sharp>={0:0.00}, delta{1}{2:0.00}", minSharpArmor, lowerIsBetter ? "<=" : ">=", minDelta),
                string.Format("worn={0}, sharp={1:0.00}, delta={2:+0.00;-0.00}", worn, sharp, delta));
        }

        private static Apparel MakeApparel(string defName)
        {
            ThingDef def = DefDatabase<ThingDef>.GetNamedSilentFail(defName);
            if (def == null) return null;
            ThingDef stuff = null;
            if (def.MadeFromStuff)
            {
                if (def.stuffCategories != null && def.stuffCategories.Contains(StuffCategoryDefOf.Leathery))
                {
                    stuff = ThingDefOf.Leather_Plain;
                }
                else
                {
                    stuff = GenStuff.DefaultStuffFor(def);
                }
            }
            return ThingMaker.MakeThing(def, stuff) as Apparel;
        }

        private static bool HasLayer(List<ApparelLayerDef> layers, string defName)
        {
            for (int i = 0; i < layers.Count; i++)
            {
                if (layers[i] != null && layers[i].defName == defName) return true;
            }
            return false;
        }

        private static float ApplyTorsoDamageFrom(Pawn victim, Pawn attacker, DamageDef dmgDef, float amount)
        {
            if (victim == null || victim.Dead || dmgDef == null) return 0f;
            BodyPartRecord torso = null;
            List<BodyPartRecord> parts = victim.RaceProps.body.AllParts;
            for (int i = 0; i < parts.Count; i++)
            {
                if (parts[i].def == BodyPartDefOf.Torso)
                {
                    torso = parts[i];
                    break;
                }
            }
            DamageWorker.DamageResult res = victim.TakeDamage(new DamageInfo(dmgDef, amount, 2.0f, -1f, attacker, torso)); // CHECK API
            return res != null ? res.totalDamageDealt : 0f;
        }

        private Pawn SpawnPawn(string xenotypeDefName, Faction fac, IntVec3 nearCell)
        {
            XenotypeDef xeno = (ModsConfig.BiotechActive && !xenotypeDefName.NullOrEmpty())
                ? DefDatabase<XenotypeDef>.GetNamedSilentFail(xenotypeDefName)
                : (ModsConfig.BiotechActive ? XenotypeDefOf.Baseliner : null);

            PawnGenerationRequest req = new PawnGenerationRequest(
                PawnKindDefOf.Colonist,
                fac ?? Faction.OfPlayer,
                PawnGenerationContext.NonPlayer,
                -1,
                true, false, false, true, false, 1f, false, true, false, false, false,
                false, false, false, false, 0f, 0f, null, 1f, null, null, null, null, null,
                25f, 25f, null, null, null, null, null,
                false, false, false, false, null, null, xeno, null, null, 0f, DevelopmentalStage.Adult); // CHECK API

            Pawn p = PawnGenerator.GeneratePawn(req);
            if (p == null) return null;
            if (p.apparel != null) p.apparel.DestroyAll();

            IntVec3 cell;
            if (!CellFinder.TryFindRandomCellNear(nearCell, map, 6, delegate(IntVec3 c)
            {
                return c.InBounds(map) && c.Standable(map) && !c.Fogged(map);
            }, out cell))
            {
                cell = map.Center;
            }
            GenSpawn.Spawn(p, cell, map, WipeMode.Vanish);
            return p;
        }

        private void VerifyModernGear()
        {
            string[] weapons = { "AK74M", "M4A1_Carbine", "SVD_Dragunov", "PKM_MachineGun", "MP5_SubmachineGun",
                "BenelliMFour", "MakarovPistol", "GlockNineteen", "ColtM1911_Pistol", "DesertEagle" };
            string[] clothing = { "PlateCarrier", "TacticalFastHelmet", "RipstopDesertPants", "TacticalSoftshell",
                "OfficerPeakedCap", "SovietUshanka", "SpecialForcesBeret", "AltynAssaultHelmet", "BduWoodlandPants", "GorkaMountainPants" };
            ThingDef[] guns = weapons.Select(name => DefDatabase<ThingDef>.GetNamed("TMM_Gun_" + name)).ToArray();
            ThingDef[] apparel = clothing.Select(name => DefDatabase<ThingDef>.GetNamed("TMM_Apparel_" + name)).ToArray();
            ThingDef[] gear = guns.Concat(apparel).ToArray();
            foreach (string traderName in new[] { "Caravan_Outlander_CombatSupplier", "Orbital_CombatSupplier" })
            {
                var trader = DefDatabase<TraderKindDef>.GetNamed(traderName);
                var tradeTag = AccessTools.Field(typeof(StockGenerator_Tag), "tradeTag");
                var generators = trader.stockGenerators.OfType<StockGenerator_Tag>()
                    .Where(g => ((string)tradeTag.GetValue(g) ?? string.Empty).StartsWith("TMM_Modern", StringComparison.Ordinal))
                    .ToArray();
                var found = new HashSet<ThingDef>();
                object tile = typeof(Map).GetProperty("Tile").GetValue(map, null);
                Rand.PushState(737);
                try
                {
                    for (int i = 0; i < 80 && found.Count < gear.Length; i++)
                    {
                        foreach (StockGenerator_Tag generator in generators)
                        {
                            foreach (Thing item in (IEnumerable)AccessTools.Method(generator.GetType(), "GenerateThings")
                                .Invoke(generator, new[] { tile, null }))
                            {
                                if (gear.Contains(item.def)) found.Add(item.def);
                                item.Destroy(DestroyMode.Vanish);
                            }
                        }
                    }
                }
                finally { Rand.PopState(); }
                AddCheck("ModernGear_Stock_" + traderName, gear.All(found.Contains), "all 20 generated",
                    found.Count + " found, missing " + string.Join(",", gear.Where(d => !found.Contains(d)).Select(d => d.defName).ToArray()));
            }

            var allKinds = DefDatabase<PawnKindDef>.AllDefsListForReading;
            var allowed = allKinds.Where(k => k.defaultFactionDef != null && k.defaultFactionDef.techLevel >= TechLevel.Industrial
                && (k.defName.StartsWith("Mercenary_", StringComparison.Ordinal) ||
                    k.defName.StartsWith("TMM_Hunters", StringComparison.Ordinal) || k.defName == "Town_Guard" || k.defName == "PirateBoss")).ToArray();
            var lowTech = DefDatabase<FactionDef>.AllDefsListForReading
                .Where(f => f.techLevel > TechLevel.Undefined && f.techLevel < TechLevel.Industrial && f.pawnGroupMakers != null)
                .SelectMany(f => f.pawnGroupMakers)
                .SelectMany(g => (g.options ?? new List<PawnGenOption>())
                    .Concat(g.traders ?? new List<PawnGenOption>()).Concat(g.guards ?? new List<PawnGenOption>()))
                .Select(o => o.kind).Where(k => k != null).Distinct().ToArray();
            foreach (ThingDef def in gear)
            {
                var eligible = allowed.Where(kind => MatchesGearTags(def, kind) &&
                    (def.IsWeapon ? kind.weaponMoney.max : kind.apparelMoney.max) >= def.BaseMarketValue).ToArray();
                var leaks = lowTech.Where(kind => MatchesGearTags(def, kind)).ToArray();
                AddCheck("ModernGear_PawnPool_" + def.defName, eligible.Length > 0 && leaks.Length == 0,
                    "eligible industrial military kind only", "eligible=" + string.Join(",", eligible.Select(k => k.defName).ToArray()) +
                    ", lowTech=" + string.Join(",", leaks.Select(k => k.defName).ToArray()));
            }
            VerifyReferenceTable("Weapons", guns);
            VerifyReferenceTable("Apparel", apparel);
        }

        private static bool MatchesGearTags(ThingDef def, PawnKindDef kind)
        {
            List<string> itemTags = def.IsWeapon ? def.weaponTags : def.apparel.tags;
            List<string> kindTags = def.IsWeapon ? kind.weaponTags : kind.apparelTags;
            return itemTags != null && kindTags != null && itemTags.Any(kindTags.Contains);
        }

        private void VerifyReferenceTable(string category, ThingDef[] gear)
        {
            var tab = new MainTabWindow_GearReference();
            Type type = tab.GetType();
            FieldInfo currentCategory = AccessTools.Field(type, "activeCategory");
            currentCategory.SetValue(tab, Enum.Parse(currentCategory.FieldType, category));
            tab.PreOpen();
            var rows = (IList)AccessTools.Field(type, "filteredRows").GetValue(tab);
            var columns = (IList)AccessTools.Field(type, "columns").GetValue(tab);
            Type rowType = rows[0].GetType();
            FieldInfo rowDef = AccessTools.Field(rowType, "Def");
            FieldInfo rowLabel = AccessTools.Field(rowType, "Label");
            FieldInfo rowValues = AccessTools.Field(rowType, "Values");
            var rowsByDef = rows.Cast<object>().ToDictionary(row => (ThingDef)rowDef.GetValue(row));
            var missing = gear.Where(def => !rowsByDef.ContainsKey(def) ||
                (string)rowLabel.GetValue(rowsByDef[def]) != def.LabelCap.ToString()).ToArray();
            AddCheck("GearReference_" + category + "_LocalizedRows", missing.Length == 0,
                gear.Length + " loaded labels", string.Join(",", missing.Select(d => d.defName).ToArray()));
            object massColumn = columns.Cast<object>().Single(c =>
                (string)AccessTools.Field(c.GetType(), "Key").GetValue(c) == "BASE:Mass");
            ThingDef[] wrongMass = gear.Where(def =>
            {
                object row;
                if (!rowsByDef.TryGetValue(def, out row)) return true;
                float? value = ((IDictionary)rowValues.GetValue(row))[massColumn] as float?;
                ThingDef stuff = (ThingDef)AccessTools.Field(rowType, "DefaultStuff").GetValue(row);
                return !value.HasValue || Mathf.Abs(value.Value - def.GetStatValueAbstract(StatDefOf.Mass, stuff)) > 0.0001f;
            }).ToArray();
            AddCheck("GearReference_" + category + "_ReportedMass", wrongMass.Length == 0,
                "all new rows use the game's mass stat", string.Join(",", wrongMass.Select(d => d.defName).ToArray()));

            FieldInfo sortKind = AccessTools.Field(type, "sortKind");
            FieldInfo sortColumn = AccessTools.Field(type, "sortStatColumn");
            FieldInfo sortAscending = AccessTools.Field(type, "sortAscending");
            MethodInfo rebuild = AccessTools.Method(type, "RebuildFilteredAndSorted");
            foreach (string kind in new[] { "Label", "Source", "Stat" })
            {
                sortKind.SetValue(tab, Enum.Parse(sortKind.FieldType, kind));
                object[] candidates = kind == "Stat" ? columns.Cast<object>().ToArray() : new object[] { null };
                foreach (object column in candidates)
                {
                    sortColumn.SetValue(tab, column);
                    object nullRow = rows[0], nanRow = rows[1], absentRow = rows[2];
                    if (column != null)
                    {
                        ((IDictionary)rowValues.GetValue(nullRow))[column] = null;
                        ((IDictionary)rowValues.GetValue(nanRow))[column] = float.NaN;
                        ((IDictionary)rowValues.GetValue(absentRow)).Remove(column);
                    }
                    string key = column == null ? kind : (string)AccessTools.Field(column.GetType(), "Key").GetValue(column);
                    FieldInfo textField = kind == "Label" ? rowLabel : AccessTools.Field(rowType, "SourceName");
                    foreach (bool ascending in new[] { true, false })
                    {
                        sortAscending.SetValue(tab, ascending);
                        rebuild.Invoke(tab, null);
                        bool ordered = true;
                        for (int i = 1; i < rows.Count && ordered; i++)
                        {
                            if (column == null)
                            {
                                int cmp = string.Compare((string)textField.GetValue(rows[i - 1]),
                                    (string)textField.GetValue(rows[i]), StringComparison.CurrentCultureIgnoreCase);
                                ordered = ascending ? cmp <= 0 : cmp >= 0;
                                continue;
                            }
                            float? a = ((IDictionary)rowValues.GetValue(rows[i - 1]))[column] as float?;
                            float? b = ((IDictionary)rowValues.GetValue(rows[i]))[column] as float?;
                            bool hasA = a.HasValue && !float.IsNaN(a.Value);
                            bool hasB = b.HasValue && !float.IsNaN(b.Value);
                            ordered = !hasB || (hasA && (ascending ? a.Value <= b.Value : a.Value >= b.Value));
                        }
                        AddCheck("GearReference_" + category + "_" + key + "_" + ascending, ordered,
                            "ordered with missing values last", rows.Count + " rows");
                    }
                }
            }
            object previous = sortColumn.GetValue(tab);
            var filter = AccessTools.Field(type, "requiredStatFilter");
            filter.SetValue(tab, previous);
            tab.PreOpen();
            object rebound = sortColumn.GetValue(tab);
            AddCheck("GearReference_" + category + "_ReopenKeepsColumn",
                rebound != null && rebound != previous && rebound == filter.GetValue(tab) && columns.Contains(rebound),
                "current sort and filter columns rebound", rebound == null ? "missing" : "column retained");
        }

        private static Faction FindHostileFaction()
        {
            List<Faction> all = Find.FactionManager.AllFactionsListForReading;
            for (int i = 0; i < all.Count; i++)
            {
                if (all[i] != null && !all[i].IsPlayer && !all[i].defeated && all[i].HostileTo(Faction.OfPlayer))
                {
                    return all[i];
                }
            }
            return Faction.OfPirates;
        }

        private IntVec3 FindClearCenter()
        {
            IntVec3 found;
            if (CellFinder.TryFindRandomCellNear(map.Center, map, 10, delegate(IntVec3 c)
            {
                return c.InBounds(map) && c.Standable(map) && !c.Fogged(map);
            }, out found))
            {
                return found;
            }
            return map.Center;
        }

        private void AddCheck(string name, bool passed, string expected, string actual)
        {
            CheckItem item = new CheckItem();
            item.name = name;
            item.passed = passed;
            item.expected = expected ?? string.Empty;
            item.actual = actual ?? string.Empty;
            m_checks.Add(item);
        }

        private void WriteReport(string fileName)
        {
            bool allPassed = m_errors.Count == 0 && m_checks.Count > 0;
            for (int i = 0; i < m_checks.Count; i++)
            {
                if (!m_checks[i].passed)
                {
                    allPassed = false;
                    break;
                }
            }

            StringBuilder sb = new StringBuilder();
            sb.Append("{\"passed\":");
            sb.Append(allPassed ? "true" : "false");
            sb.Append(",\"checksCount\":");
            sb.Append(m_checks.Count);
            sb.Append(",\"checks\":[");
            for (int i = 0; i < m_checks.Count; i++)
            {
                if (i > 0) sb.Append(',');
                CheckItem c = m_checks[i];
                sb.Append("{\"name\":\"");
                sb.Append(EscapeJson(c.name));
                sb.Append("\",\"passed\":");
                sb.Append(c.passed ? "true" : "false");
                sb.Append(",\"expected\":\"");
                sb.Append(EscapeJson(c.expected));
                sb.Append("\",\"actual\":\"");
                sb.Append(EscapeJson(c.actual));
                sb.Append("\"}");
            }
            sb.Append("],\"errors\":[");
            for (int i = 0; i < m_errors.Count; i++)
            {
                if (i > 0) sb.Append(',');
                sb.Append('"');
                sb.Append(EscapeJson(m_errors[i]));
                sb.Append('"');
            }
            sb.Append("]}");

            string path = Path.Combine(GenFilePaths.SaveDataFolderPath, fileName);
            File.WriteAllText(path, sb.ToString(), Encoding.UTF8);
        }

        private static string EscapeJson(string s)
        {
            if (s == null) return string.Empty;
            return s.Replace("\\", "\\\\")
                    .Replace("\"", "\\\"")
                    .Replace("\r", "\\r")
                    .Replace("\n", "\\n")
                    .Replace("\t", "\\t");
        }
    }
}
