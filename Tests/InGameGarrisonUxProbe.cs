using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using RimWorld;
using UnityEngine;
using Verse;
using Verse.AI;
using TurboMegaMod;

public sealed class GarrisonUxProbe : MapComponent
{
    private readonly List<string> checks = new List<string>();
    private readonly List<string> errors = new List<string>();
    private int tick;
    private int stage;
    private bool finished;

    private ThingWithComps lamp1;
    private ThingWithComps lamp2;
    private Building tower;
    private Pawn guard;
    private int routeId;
    private Dialog_GarrisonConsole openedConsole;

    public GarrisonUxProbe(Map map) : base(map) { }

    private void Assert(bool cond, string name, string detail)
    {
        checks.Add(name + "=" + cond + " (" + detail + ")");
        if (!cond) errors.Add(name + ": " + detail);
    }

    private void ClearCell(IntVec3 c)
    {
        if (!c.InBounds(map)) return;
        foreach (Thing t in c.GetThingList(map).ToArray())
        {
            if (t is Pawn) continue;
            if (t.def.destroyable) t.Destroy();
            else t.DeSpawn();
        }
        map.terrainGrid.SetTerrain(c, TerrainDefOf.Soil);
        map.roofGrid.SetRoof(c, null);
    }

    private void PlacePoweredWallLamp(IntVec3 mount, ThingDef wallDef, ThingDef lampDef, out ThingWithComps lamp)
    {
        for (int dx = -1; dx <= 11; dx++)
            for (int dz = -6; dz <= 4; dz++)
                ClearCell(mount + new IntVec3(dx, 0, dz));

        var wall = (Building)GenSpawn.Spawn(ThingMaker.MakeThing(wallDef, ThingDefOf.BlocksGranite), mount + GenAdj.CardinalDirections[0], map);
        wall.SetFaction(Faction.OfPlayer);

        ThingDef vanometricDef = DefDatabase<ThingDef>.GetNamed("VanometricPowerCell");
        var gen = (Building)GenSpawn.Spawn(ThingMaker.MakeThing(vanometricDef), mount + new IntVec3(10, 0, 0), map);
        gen.SetFaction(Faction.OfPlayer);
        for (int dx = 1; dx < 10; dx++)
        {
            var cond = GenSpawn.Spawn(ThingMaker.MakeThing(ThingDefOf.PowerConduit), mount + new IntVec3(dx, 0, 0), map);
            cond.SetFaction(Faction.OfPlayer);
        }

        lamp = (ThingWithComps)GenSpawn.Spawn(ThingMaker.MakeThing(lampDef), mount, map, Rot4.North);
        lamp.SetFaction(Faction.OfPlayer);
    }

    private static Pawn SpawnColonist(Map map, IntVec3 near)
    {
        for (int i = 0; i < 32; i++)
        {
            Pawn p = PawnGenerator.GeneratePawn(new PawnGenerationRequest(PawnKindDefOf.Colonist,
                Faction.OfPlayer, forceGenerateNewPawn: true, canGeneratePawnRelations: false,
                fixedBiologicalAge: 30, allowDowned: false, allowAddictions: false));
            if (!p.WorkTagIsDisabled(WorkTags.Violent) &&
                !p.WorkTypeIsDisabled(PatrolDefOf.TMM_Patrol) &&
                p.health != null && p.health.capacities.CapableOf(PawnCapacityDefOf.Moving))
            {
                GenSpawn.Spawn(p, near, map);
                if (p.workSettings != null)
                {
                    p.workSettings.EnableAndInitialize();
                    foreach (var wt in DefDatabase<WorkTypeDef>.AllDefsListForReading)
                        p.workSettings.SetPriority(wt, 0);
                    p.workSettings.SetPriority(PatrolDefOf.TMM_Patrol, 1);
                }
                if (p.timetable != null)
                {
                    for (int h = 0; h < 24; h++)
                        p.timetable.SetAssignment(h, TimeAssignmentDefOf.Anything);
                }
                return p;
            }
            p.Destroy();
        }
        return null;
    }

    private void SetHour(int targetHour)
    {
        int cur = GenLocalDate.HourOfDay(map);
        int delta = (targetHour - cur + 24) % 24;
        if (delta > 0)
            Find.TickManager.DebugSetTicksGame(Find.TickManager.TicksGame + delta * 2500);
    }

    public override void MapComponentTick()
    {
        if (finished || map != Find.CurrentMap) return;
        if (!Environment.GetCommandLineArgs().Contains("-tmm-garrison-ux-fresh")) return;
        tick++;

        if (stage == 0 && tick == 10)
        {
            Find.TickManager.CurTimeSpeed = TimeSpeed.Fast;
            map.fogGrid.ClearAllFog();
            SetHour(10);
            map.skyManager.ForceSetCurSkyGlow(1f);

            string[] keys = new[]
            {
                "TMM.Spotlight.StateOff", "TMM.Spotlight.StateActive", "TMM.Spotlight.StateStandby",
                "TMM.Spotlight.InspectWithState", "TMM.Garrison.OpenGizmo", "TMM.Garrison.SpotlightAllGizmo",
                "TMM.Garrison.Title", "TMM.Garrison.TabWatchtowers", "TMM.Garrison.TabPatrols",
                "TMM.Garrison.TabSpotlights", "TMM.Alert.PromotionLabel", "TMM.Alert.RansomLabel",
                "TMM.Alert.UnmannedTowerLabel"
            };
            bool keysOk = true;
            foreach (string k in keys)
            {
                string val = k.Translate().ToString();
                if (string.IsNullOrEmpty(val) || val.Contains("TMM."))
                {
                    keysOk = false;
                    errors.Add("Missing key: " + k);
                }
            }
            Assert(keysOk, "RussianKeysLoaded", "count=" + keys.Length);

            var anchorTex = ContentFinder<Texture2D>.Get("Things/Item/Equipment/TMM/TMM_Sig_swan_anchor_club", false);
            Assert(anchorTex != null, "SwanAnchorTextureLoaded", "ok=" + (anchorTex != null));

            var wallDef = ThingDefOf.Wall;
            var lampDef = DefDatabase<ThingDef>.GetNamed("TMM_WallSpotlight");
            PlacePoweredWallLamp(new IntVec3(44, 0, 50), wallDef, lampDef, out lamp1);
            PlacePoweredWallLamp(new IntVec3(68, 0, 50), wallDef, lampDef, out lamp2);

            var towerDef = DefDatabase<ThingDef>.GetNamed("TMM_Watchtower_2Story");
            ClearCell(new IntVec3(42, 0, 42));
            ClearCell(new IntVec3(43, 0, 42));
            ClearCell(new IntVec3(42, 0, 43));
            ClearCell(new IntVec3(43, 0, 43));
            tower = (Building)GenSpawn.Spawn(ThingMaker.MakeThing(towerDef), new IntVec3(42, 0, 42), map);
            tower.SetFaction(Faction.OfPlayer);
            guard = SpawnColonist(map, new IntVec3(40, 0, 40));

            var patrol = map.GetComponent<ColonyPatrolRoute>();
            PatrolRouteData route = patrol.CreateRoute("UX Sector");
            routeId = route.id;
            patrol.Toggle(route, new IntVec3(40, 0, 44));
            patrol.Toggle(route, new IntVec3(40, 0, 48));
            patrol.AssignPawn(guard, routeId);

            stage = 1;
        }
        else if (stage == 1 && tick == 320)
        {
            var c1 = lamp1.GetComp<CompWallSpotlight>();
            var c2 = lamp2.GetComp<CompWallSpotlight>();
            string inspect1 = c1.CompInspectStringExtra();
            var gizmos = c1.CompGetGizmosExtra().OfType<Command_Action>().ToList();
            string modeLabel = ("TMM.Spotlight." + c1.Mode).Translate().ToString();
            Assert(gizmos.Count >= 3 && gizmos[0].defaultLabel.Contains(modeLabel), "SingleModeGizmoStaysFirst", "first=" + gizmos[0].defaultLabel);
            Assert(gizmos.Any(g => g.defaultLabel == "TMM.Garrison.SpotlightAllGizmo".Translate().ToString()), "SpotlightAllGizmoPresent", "ok");
            Assert(gizmos.Any(g => g.defaultLabel == "TMM.Garrison.OpenGizmo".Translate().ToString()), "SpotlightGarrisonGizmoPresent", "ok");
            Assert(inspect1.Contains("TMM.Spotlight.StateActive".Translate().ToString()), "SpotlightInspectShowsActive", inspect1);

            int updated = CompWallSpotlight.SetModeForAllOnMap(map, WallSpotlightMode.AutoNight);
            Assert(updated >= 2 && c1.Mode == WallSpotlightMode.AutoNight && c2.Mode == WallSpotlightMode.AutoNight,
                "MassSpotlightSetsAutoNight", "updated=" + updated + ",c1=" + c1.Mode + ",c2=" + c2.Mode);
            string standbyText = c1.CompInspectStringExtra();
            Assert(standbyText.Contains("TMM.Spotlight.StateStandby".Translate().ToString()),
                "SpotlightInspectShowsStandbyAtDay", standbyText);

            CompWallSpotlight.SetModeForAllOnMap(map, WallSpotlightMode.AlertOnly);
            Assert(c1.Mode == WallSpotlightMode.AlertOnly && c2.Mode == WallSpotlightMode.AlertOnly,
                "MassSpotlightSetsAlertOnly", "c1=" + c1.Mode + ",c2=" + c2.Mode);
            CompWallSpotlight.SetModeForAllOnMap(map, WallSpotlightMode.AlwaysOn);
            Assert(c1.Mode == WallSpotlightMode.AlwaysOn && c2.Mode == WallSpotlightMode.AlwaysOn,
                "MassSpotlightRestoresAlwaysOn", "c1=" + c1.Mode + ",c2=" + c2.Mode);

            var wtComp = tower.GetComp<CompWatchtower>();
            var wtGizmos = wtComp.CompGetGizmosExtra().OfType<Command_Action>().ToList();
            Assert(wtGizmos.Any(g => g.defaultLabel == "TMM.Garrison.OpenGizmo".Translate().ToString()),
                "WatchtowerHasGarrisonGizmo", "count=" + wtGizmos.Count);

            var roster = map.GetComponent<WatchtowerRoster>();
            roster.Assign(guard, tower);
            int wtUpd = roster.SetShiftForTower(tower, 18, 6);
            var alertTower = new Alert_TmmUnmannedWatchtower();
            AlertReport repNightAtDay = alertTower.GetReport();
            Assert(wtUpd == 1 && repNightAtDay.active, "UnmannedWatchtowerAlertActiveDuringOffShift",
                "upd=" + wtUpd + ",active=" + repNightAtDay.active);

            string allDayMsg = Dialog_GarrisonConsole.FormatShiftAppliedMessage(0, 24, 2);
            string dayMsg = Dialog_GarrisonConsole.FormatShiftAppliedMessage(6, 18, 1);
            string allDayPresetLabel = "TMM.Patrol.ShiftPresetAllDay".Translate().ToString();
            bool msgsOk = !string.IsNullOrEmpty(allDayMsg) && !string.IsNullOrEmpty(dayMsg) &&
                allDayMsg.Contains(allDayPresetLabel) && allDayMsg.Contains("2") &&
                dayMsg.Contains("06:00–18:00") && dayMsg.Contains("1") &&
                !allDayMsg.Contains("{0") && !allDayMsg.Contains("{1") &&
                !dayMsg.Contains("{0") && !dayMsg.Contains("{1");
            string presetCbMsg = null;
            var presetOpts = Dialog_GarrisonConsole.ShiftPresetOptions((s, e) =>
            {
                int upd = roster.SetShiftForTower(tower, s, e);
                presetCbMsg = Dialog_GarrisonConsole.FormatShiftAppliedMessage(s, e, upd);
            });
            presetOpts[1].action();
            Assert(msgsOk && presetCbMsg != null && presetCbMsg.Contains("06:00–18:00") && roster.ActiveShiftCount(tower) == 1,
                "ShiftAppliedMessageFormatsCleanlyViaPreset", "allDay=" + allDayMsg + " | day=" + presetCbMsg);
            AlertReport repDayAtDay = alertTower.GetReport();
            Assert(!repDayAtDay.active && roster.ActiveShiftCount(tower) == 1,
                "UnmannedWatchtowerAlertClearsOnDayShift", "active=" + repDayAtDay.active);

            var copySrc = new PatrolAssignment { shiftStartHour = 14, shiftEndHour = 22, allowDuringAnything = false, threatMode = PatrolThreatMode.AlertAndRetreat };
            roster.CopyShiftToTower(tower, copySrc);
            var duty = roster.For(guard);
            Assert(duty != null && duty.shift.shiftStartHour == 14 && duty.shift.shiftEndHour == 22 &&
                !duty.shift.allowDuringAnything && duty.shift.threatMode == PatrolThreatMode.AlertAndRetreat,
                "RosterCopyShiftCopiesAllFields", "ok");

            var patrol = map.GetComponent<ColonyPatrolRoute>();
            int pNight = patrol.SetShiftForRoute(routeId, 18, 6);
            int activeNight = patrol.ActiveShiftCountForRoute(routeId);
            int pDay = patrol.SetShiftForRoute(routeId, 6, 18);
            int activeDay = patrol.ActiveShiftCountForRoute(routeId);
            patrol.CopyShiftToRoute(routeId, copySrc);
            PatrolAssignment pa = patrol.GetAssignment(guard);
            Assert(pNight == 1 && activeNight == 0 && pDay == 1 && activeDay == 1 &&
                pa != null && !pa.allowDuringAnything && pa.threatMode == PatrolThreatMode.AlertAndRetreat,
                "PatrolBatchShiftAndCopyWork", "pNight=" + pNight + ",pDay=" + pDay);

            // Check promotion alert + exact boundary equivalence + rich rank bonus tooltips
            var roles = ColonyRoles.Instance;
            ColonyRoleDef anyRole = DefDatabase<ColonyRoleDef>.AllDefsListForReading
                .FirstOrDefault(r => r.ranks != null && r.ranks.Count > 1 && r.ranks[1].stats != null && r.ranks[1].stats.Count > 0 &&
                    (r.skill == null || (guard.skills != null && !guard.skills.GetSkill(r.skill).TotallyDisabled)));
            Assert(roles != null && anyRole != null, "RoleDefAvailableForAlertTest", "role=" + (anyRole != null ? anyRole.defName : "null"));
            if (roles != null && anyRole != null)
            {
                roles.Assign(guard, anyRole);
                ColonyRoleAssignment assignment = roles.For(guard);
                ColonyRank next = anyRole.ranks[1];

                bool belowSkillParity = true;
                if (anyRole.skill != null && guard.skills != null && next.skillMin > 0)
                {
                    guard.skills.GetSkill(anyRole.skill).Level = next.skillMin - 1;
                    belowSkillParity = !ColonyPromotion.Ready(guard, assignment) &&
                        ColonyPromotion.Ready(guard, assignment) == (ColonyPromotion.MissingFor(guard, assignment) == null);
                }

                if (anyRole.skill != null && guard.skills != null)
                    guard.skills.GetSkill(anyRole.skill).Level = Math.Max(guard.skills.GetSkill(anyRole.skill).Level, next.skillMin);

                bool belowRecParity = true;
                if (next.record != null && next.recordMin > 0 && guard.records != null && guard.records.GetValue(next.record) < next.recordMin)
                {
                    belowRecParity = !ColonyPromotion.Ready(guard, assignment) &&
                        ColonyPromotion.Ready(guard, assignment) == (ColonyPromotion.MissingFor(guard, assignment) == null);
                }

                if (next.record != null && guard.records != null)
                {
                    float curRec = guard.records.GetValue(next.record);
                    if (curRec < next.recordMin)
                        guard.records.AddTo(next.record, next.recordMin - curRec);
                }

                bool exactAtParity = ColonyPromotion.Ready(guard, assignment) &&
                    ColonyPromotion.Ready(guard, assignment) == (ColonyPromotion.MissingFor(guard, assignment) == null);
                Assert(belowSkillParity && belowRecParity && exactAtParity, "PromotionReadyAndMissingBoundaryParity",
                    "skillBelow=" + belowSkillParity + ",recBelow=" + belowRecParity + ",exact=" + exactAtParity);

                var alertPromo = new Alert_TmmPromotionReady();
                AlertReport promoRep = alertPromo.GetReport();
                string missing = ColonyPromotion.MissingFor(guard, assignment) ?? "ready";
                Assert(promoRep.active && !string.IsNullOrEmpty(alertPromo.GetLabel()),
                    "PromotionReadyAlertDetectsEligibleColonist", "label=" + alertPromo.GetLabel() + ",missing=" + missing);

                string expectedNextBonuses = ColonyRankFormatting.FormatRankBonuses(next);
                var gizmosForPawn = guard.GetGizmos().OfType<Command_Action>().ToList();
                var roleGizmo = gizmosForPawn.FirstOrDefault(g => g.defaultLabel != null && g.defaultLabel.Contains(anyRole.LabelCap));
                var promoteGizmo = ColonyPromotion.PromoteGizmo(guard, assignment) as Command_Action;
                Assert(roleGizmo != null && promoteGizmo != null && !string.IsNullOrEmpty(expectedNextBonuses) &&
                    roleGizmo.defaultDesc.Contains(expectedNextBonuses) &&
                    promoteGizmo.defaultDesc.Contains("TMM.Ranks.NextBonusesHeader".Translate().ToString()) &&
                    promoteGizmo.defaultDesc.Contains(expectedNextBonuses),
                    "RoleAndPromoteTooltipsIncludeConcreteRankBonuses", "bonusLen=" + expectedNextBonuses.Length);
            }

            // Check ransom paid-pending alert
            var ransoms = Current.Game.GetComponent<FactionRansoms>();
            var alertRansom = new Alert_TmmRansomPaidPending();
            bool cleanInactive = !alertRansom.GetReport().active;
            Faction prisonerFaction = Find.FactionManager.AllFactionsListForReading
                .FirstOrDefault(f => f != null && !f.IsPlayer && f.def.humanlikeFaction);
            Pawn prisoner = PawnGenerator.GeneratePawn(new PawnGenerationRequest(PawnKindDefOf.Colonist,
                prisonerFaction ?? Faction.OfAncientsHostile, forceGenerateNewPawn: true, canGeneratePawnRelations: false,
                fixedBiologicalAge: 28, allowDowned: false, allowAddictions: false));
            prisoner.guest.SetGuestStatus(Faction.OfPlayer, GuestStatus.Prisoner);
            GenSpawn.Spawn(prisoner, new IntVec3(38, 0, 40), map);
            var tempEntry = new FactionRansomEntry
            {
                pawn = prisoner,
                map = map,
                targetAmount = 100,
                placedAmount = 100,
                offered = true,
                agreed = true
            };
            ransoms.entries.Add(tempEntry);
            AlertReport ransomActiveRep = alertRansom.GetReport();
            Assert(cleanInactive && ransomActiveRep.active && !string.IsNullOrEmpty(alertRansom.GetLabel()),
                "RansomPaidPendingAlertDetectsReadyPrisoner", "clean=" + cleanInactive + ",active=" + ransomActiveRep.active);
            ransoms.entries.Remove(tempEntry);

            // Verify arrested/prisoner pawn cannot be assigned civil doctor role or have work priorities altered
            ColonyRoleDef docRole = DefDatabase<ColonyRoleDef>.GetNamed("TMM_Role_doctor");
            string initialRankLabel = ColonyRankFormatting.FormatRankRequirements(docRole, docRole.ranks[0], 0, guard);
            Assert(initialRankLabel == "TMM.Ranks.RankFirstHint".Translate().ToString(), "InitialRankShowsImmediateHint", initialRankLabel);

            int beforeDocPrio = (prisoner.workSettings != null && prisoner.workSettings.EverWork)
                ? prisoner.workSettings.GetPriority(WorkTypeDefOf.Doctor)
                : -1;
            ColonyRoleGizmo.AssignRoleWithUniformDialog(prisoner, docRole);
            int afterDocPrio = (prisoner.workSettings != null && prisoner.workSettings.EverWork)
                ? prisoner.workSettings.GetPriority(WorkTypeDefOf.Doctor)
                : -1;
            Assert(roles != null && roles.For(prisoner) == null && beforeDocPrio == afterDocPrio,
                "ArrestedPawnBlockedFromRoleAssign", "roleNull=" + (roles != null && roles.For(prisoner) == null) + ",prio=" + beforeDocPrio + "->" + afterDocPrio);

            if (!prisoner.Destroyed) prisoner.Destroy(DestroyMode.Vanish);

            openedConsole = new Dialog_GarrisonConsole(map, GarrisonTab.Watchtowers);
            Find.WindowStack.Add(openedConsole);
            stage = 2;
        }
        else if (stage == 2 && tick == 330)
        {
            var win = Find.WindowStack.WindowOfType<Dialog_GarrisonConsole>();
            Assert(win != null && win.ActiveTab == GarrisonTab.Watchtowers, "ConsoleOpenedWatchtowers", "ok");
            if (win != null) win.SelectTab(GarrisonTab.Patrols);
            stage = 3;
        }
        else if (stage == 3 && tick == 340)
        {
            var win = Find.WindowStack.WindowOfType<Dialog_GarrisonConsole>();
            Assert(win != null && win.ActiveTab == GarrisonTab.Patrols, "ConsoleSwitchedPatrols", "ok");
            if (win != null) win.SelectTab(GarrisonTab.Spotlights);
            stage = 4;
        }
        else if (stage == 4 && tick == 350)
        {
            var win = Find.WindowStack.WindowOfType<Dialog_GarrisonConsole>();
            Assert(win != null && win.ActiveTab == GarrisonTab.Spotlights, "ConsoleSwitchedSpotlights", "ok");
            if (win != null) win.Close(false);
            Find.WindowStack.Add(new Dialog_ColonyRanks(guard));
            stage = 5;
        }
        else if (stage == 5 && tick == 360)
        {
            var rWin = Find.WindowStack.WindowOfType<Dialog_ColonyRanks>();
            ColonyRoleDef other = DefDatabase<ColonyRoleDef>.AllDefsListForReading.LastOrDefault();
            Assert(rWin != null && rWin.SelectedRole != null, "RanksGuideOpenedWithSelectedRole",
                rWin != null && rWin.SelectedRole != null ? rWin.SelectedRole.defName : "null");
            if (rWin != null && other != null) rWin.SelectRole(other);
            stage = 6;
        }
        else if (stage == 6 && tick == 370)
        {
            var rWin = Find.WindowStack.WindowOfType<Dialog_ColonyRanks>();
            ColonyRoleDef other = DefDatabase<ColonyRoleDef>.AllDefsListForReading.LastOrDefault();
            Assert(rWin != null && rWin.SelectedRole == other, "RanksGuideSwitchedRoleAndRendered",
                rWin != null && rWin.SelectedRole != null ? rWin.SelectedRole.defName : "null");
            if (rWin != null) rWin.Close(false);
            if (ColonyRoles.Instance != null) ColonyRoles.Instance.Assign(guard, null);
            WriteReport();
            finished = true;
            Root.Shutdown();
        }
    }

    private void WriteReport()
    {
        var sb = new StringBuilder();
        sb.Append('{');
        sb.Append("\"passed\":").Append(errors.Count == 0 ? "true" : "false").Append(',');
        sb.Append("\"checks\":[");
        for (int i = 0; i < checks.Count; i++)
        {
            if (i > 0) sb.Append(',');
            sb.Append('"').Append(Esc(checks[i])).Append('"');
        }
        sb.Append("],\"errors\":[");
        for (int i = 0; i < errors.Count; i++)
        {
            if (i > 0) sb.Append(',');
            sb.Append('"').Append(Esc(errors[i])).Append('"');
        }
        sb.Append("]}");
        File.WriteAllText(Path.Combine(GenFilePaths.SaveDataFolderPath, "GarrisonUxProbe.json"), sb.ToString(), Encoding.UTF8);
    }

    private static string Esc(string s)
    {
        return (s ?? string.Empty).Replace("\\", "\\\\").Replace("\"", "\\\"").Replace("\r", "").Replace("\n", "\\n");
    }
}
