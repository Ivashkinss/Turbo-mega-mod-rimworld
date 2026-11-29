using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using HarmonyLib;
using RimWorld;
using Verse;
using Verse.AI;

namespace TurboMegaMod
{
    [StaticConstructorOnStartup]
    public static class InGameRoomRolesProbe
    {
        private const string ProbeFlag = "-tmm-room-roles-probe";
        private const string VisualFlag = "-tmm-bunk-bed-visual-probe";

        private static readonly int Mode; // 0 = off, 1 = room roles, 2 = 4-rotation visual
        private static bool started;
        private static bool completed;
        private static int readyFrames;
        private static int visualTicks;

        private static readonly List<Building_BunkBed> visualBunks = new List<Building_BunkBed>();
        private static readonly List<Pawn> visualPawns = new List<Pawn>();
        private static readonly List<string> lines = new List<string>();
        private static bool allOk = true;

        static InGameRoomRolesProbe()
        {
            string[] args = Environment.GetCommandLineArgs();
            if (args != null)
            {
                for (int i = 0; i < args.Length; i++)
                {
                    if (string.Equals(args[i], ProbeFlag, StringComparison.OrdinalIgnoreCase))
                    {
                        Mode = 1;
                    }
                    else if (string.Equals(args[i], VisualFlag, StringComparison.OrdinalIgnoreCase))
                    {
                        Mode = 2;
                    }
                }
            }
            if (Mode == 0) return;

            var harmony = new Harmony("colonyproject.integrated.barracks.roomroles.probe");
            var updatePlay = AccessTools.Method(typeof(Game), "UpdatePlay");
            if (updatePlay != null)
            {
                harmony.Patch(updatePlay, postfix: new HarmonyMethod(typeof(InGameRoomRolesProbe), "Game_UpdatePlay_Postfix"));
            }
        }

        private static void Game_UpdatePlay_Postfix()
        {
            if (Mode == 0 || completed) return;
            if (Current.ProgramState != ProgramState.Playing || Find.CurrentMap == null) return;
            if (LongEventHandler.AnyEventNowOrWaiting) return;

            readyFrames++;
            if (readyFrames < 30) return;

            if (Mode == 1)
            {
                if (started) return;
                started = true;
                RunRoomRolesProbe();
            }
            else if (Mode == 2)
            {
                RunVisualFourRotationProbe();
            }
        }

        private static void RunRoomRolesProbe()
        {
            Map map = Find.CurrentMap;

            try
            {
                ThingDef bunkDef = DefDatabase<ThingDef>.GetNamed("TMM_BunkBed", errorOnFail: false);
                ThingDef officerDef = DefDatabase<ThingDef>.GetNamed("TMM_OfficerBed", errorOnFail: false);
                ThingDef regularDef = DefDatabase<ThingDef>.GetNamed("Bed", errorOnFail: false);
                if (bunkDef == null || officerDef == null || regularDef == null)
                {
                    throw new InvalidOperationException("Missing required bed defs (TMM_BunkBed, TMM_OfficerBed, or Bed).");
                }

                // Check for duplicate Harmony prefixes on Hospitality.Building_GuestBed.Swap.
                Type guestBedType = AccessTools.TypeByName("Hospitality.Building_GuestBed");
                if (guestBedType != null)
                {
                    MethodInfo swapMethod = AccessTools.Method(guestBedType, "Swap", new[] { typeof(Building_Bed) });
                    if (swapMethod != null)
                    {
                        Patches patchInfo = Harmony.GetPatchInfo(swapMethod);
                        int prefixCount = patchInfo != null && patchInfo.Prefixes != null ? patchInfo.Prefixes.Count : 0;
                        bool noDupSwapPrefix = prefixCount == 1;
                        lines.Add("[harmony:guestBedSwap] prefixCount=" + prefixCount + " ok=" + noDupSwapPrefix);
                        allOk &= noDupSwapPrefix;
                    }
                }
                else
                {
                    lines.Add("[harmony:guestBedSwap] Hospitality not loaded");
                }

                IntVec3 origin = CellFinder.StandableCellNear(map.Center, map, 16);
                Room room = BuildEnclosedRoom(map, origin, 9, 9);
                if (room == null) throw new InvalidOperationException("Failed to build test room.");

                // 1. Single OfficerBed -> TMM_OfficerQuarters
                Building_Bed officer1 = SpawnBed(map, officerDef, origin + new IntVec3(2, 0, 2));
                room.Notify_RoomShapeChanged();
                string r1 = room.Role != null ? room.Role.defName : "null";
                bool ok1 = r1 == "TMM_OfficerQuarters";
                lines.Add("[case1:singleOfficer] role=" + r1 + " ok=" + ok1);
                allOk &= ok1;

                // 2. OfficerBed + Regular Bed (empty) -> Barracks
                Building_Bed reg1 = SpawnBed(map, regularDef, origin + new IntVec3(4, 0, 2));
                room.Notify_RoomShapeChanged();
                string r2 = room.Role != null ? room.Role.defName : "null";
                bool ok2 = r2 == "Barracks";
                lines.Add("[case2:officerPlusRegular] role=" + r2 + " ok=" + ok2);
                allOk &= ok2;

                // 2b. OfficerBed + Regular Bed (assigned) -> Barracks
                Pawn pA = map.mapPawns.FreeColonistsSpawned.FirstOrDefault();
                Pawn pB = map.mapPawns.FreeColonistsSpawned.Skip(1).FirstOrDefault();
                if (pA != null && pB != null)
                {
                    pA.ownership.ClaimBedIfNonMedical(officer1);
                    pB.ownership.ClaimBedIfNonMedical(reg1);
                    room.Notify_RoomShapeChanged();
                    string r2b = room.Role != null ? room.Role.defName : "null";
                    bool ok2b = r2b == "Barracks";
                    lines.Add("[case2b:officerPlusRegularAssigned] role=" + r2b + " ok=" + ok2b);
                    allOk &= ok2b;
                }

                // 3. Two OfficerBeds (empty) -> Barracks
                if (pB != null) pB.ownership.UnclaimBed();
                reg1.DeSpawn(DestroyMode.Deconstruct);
                Building_Bed officer2 = SpawnBed(map, officerDef, origin + new IntVec3(4, 0, 2));
                room.Notify_RoomShapeChanged();
                string r3 = room.Role != null ? room.Role.defName : "null";
                bool ok3 = r3 == "Barracks";
                lines.Add("[case3:twoOfficers] role=" + r3 + " ok=" + ok3);
                allOk &= ok3;

                // 3b. Two OfficerBeds (assigned) -> Barracks
                if (pA != null && pB != null)
                {
                    pB.ownership.ClaimBedIfNonMedical(officer2);
                    room.Notify_RoomShapeChanged();
                    string r3b = room.Role != null ? room.Role.defName : "null";
                    bool ok3b = r3b == "Barracks";
                    lines.Add("[case3b:twoOfficersAssigned] role=" + r3b + " ok=" + ok3b);
                    allOk &= ok3b;
                    pA.ownership.UnclaimBed();
                    pB.ownership.UnclaimBed();
                }

                // Gizmo check: neither OfficerBed nor BunkBed exposes CommandBedSetAsGuestLabel
                string guestGizmoLabel = "CommandBedSetAsGuestLabel".CanTranslate()
                    ? "CommandBedSetAsGuestLabel".Translate().ToString()
                    : null;
                bool officerNoGuestGizmo = guestGizmoLabel == null || !officer1.GetGizmos().OfType<Command_Toggle>().Any(g => g.defaultLabel == guestGizmoLabel);
                lines.Add("[gizmo:officerNoGuest] ok=" + officerNoGuestGizmo);
                allOk &= officerNoGuestGizmo;

                // 4. Single Regular Bed -> Bedroom
                officer1.DeSpawn(DestroyMode.Deconstruct);
                officer2.DeSpawn(DestroyMode.Deconstruct);
                Building_Bed regSolo = SpawnBed(map, regularDef, origin + new IntVec3(2, 0, 2));
                room.Notify_RoomShapeChanged();
                string r4 = room.Role != null ? room.Role.defName : "null";
                bool ok4 = r4 == "Bedroom";
                lines.Add("[case4:singleRegular] role=" + r4 + " ok=" + ok4);
                allOk &= ok4;

                // 5. Medical Regular Bed -> Hospital
                regSolo.Medical = true;
                room.Notify_RoomShapeChanged();
                string r5 = room.Role != null ? room.Role.defName : "null";
                bool ok5 = r5 == "Hospital";
                lines.Add("[case5:medical] role=" + r5 + " ok=" + ok5);
                allOk &= ok5;

                // 6. Prisoner Regular Bed -> PrisonCell
                regSolo.Medical = false;
                regSolo.ForPrisoners = true;
                room.Notify_RoomShapeChanged();
                string r6 = room.Role != null ? room.Role.defName : "null";
                bool ok6 = r6 == "PrisonCell";
                lines.Add("[case6:prisonCell] role=" + r6 + " ok=" + ok6);
                allOk &= ok6;

                // 7. Single TMM_BunkBed -> TMM_MilitaryBarracks
                regSolo.DeSpawn(DestroyMode.Deconstruct);
                Building_Bed bunk = SpawnBed(map, bunkDef, origin + new IntVec3(2, 0, 2));
                room.Notify_RoomShapeChanged();
                string r7 = room.Role != null ? room.Role.defName : "null";
                bool ok7 = r7 == "TMM_MilitaryBarracks";
                lines.Add("[case7:singleBunk] role=" + r7 + " ok=" + ok7);
                allOk &= ok7;

                // 8. TMM_BunkBed + Regular Bed -> TMM_MilitaryBarracks
                Building_Bed regMix = SpawnBed(map, regularDef, origin + new IntVec3(4, 0, 2));
                room.Notify_RoomShapeChanged();
                string r8 = room.Role != null ? room.Role.defName : "null";
                bool ok8 = r8 == "TMM_MilitaryBarracks";
                lines.Add("[case8:bunkPlusRegular] role=" + r8 + " ok=" + ok8);
                allOk &= ok8;

                // 9. TMM_BunkBed + TMM_OfficerBed -> TMM_MilitaryBarracks
                regMix.DeSpawn(DestroyMode.Deconstruct);
                Building_Bed officerMix = SpawnBed(map, officerDef, origin + new IntVec3(4, 0, 2));
                room.Notify_RoomShapeChanged();
                string r9 = room.Role != null ? room.Role.defName : "null";
                bool ok9 = r9 == "TMM_MilitaryBarracks";
                lines.Add("[case9:bunkPlusOfficer] role=" + r9 + " ok=" + ok9);
                allOk &= ok9;

                // 10. TMM_BunkBed + Prisoner Bed -> PrisonBarracks
                officerMix.ForPrisoners = true;
                room.Notify_RoomShapeChanged();
                string r10 = room.Role != null ? room.Role.defName : "null";
                bool ok10 = r10 == "PrisonBarracks";
                lines.Add("[case10:bunkPlusPrisoner] role=" + r10 + " ok=" + ok10);
                allOk &= ok10;

                // 11. GuestRoom priority in a separate clean room (no prison state)
                officerMix.DeSpawn(DestroyMode.Deconstruct);
                if (guestBedType != null)
                {
                    string guestGizmoLabelBunk = "CommandBedSetAsGuestLabel".CanTranslate()
                        ? "CommandBedSetAsGuestLabel".Translate().ToString()
                        : null;
                    Building_Bed bunkForGizmo = room.ContainedBeds.FirstOrDefault(b => b.def == bunkDef);
                    bool bunkNoGuestGizmo = bunkForGizmo != null && (guestGizmoLabelBunk == null || !bunkForGizmo.GetGizmos().OfType<Command_Toggle>().Any(g => g.defaultLabel == guestGizmoLabelBunk));
                    lines.Add("[gizmo:bunkNoGuest] ok=" + bunkNoGuestGizmo);
                    allOk &= bunkNoGuestGizmo;

                    IntVec3 guestOrigin = CellFinder.StandableCellNear(origin + new IntVec3(12, 0, 0), map, 12);
                    Room guestRoom = BuildEnclosedRoom(map, guestOrigin, 7, 7);
                    if (guestRoom == null) throw new InvalidOperationException("Failed to build clean guest test room.");
                    IntVec3 guestBedPos = guestOrigin + new IntVec3(3, 0, 2);
                    Building_Bed regForGuest = SpawnBed(map, regularDef, guestBedPos);
                    Find.Selector.ClearSelection();
                    MethodInfo swapMethod = AccessTools.Method(guestBedType, "Swap", new[] { typeof(Building_Bed) });
                    if (swapMethod != null)
                    {
                        swapMethod.Invoke(null, new object[] { regForGuest });
                        guestRoom.Notify_RoomShapeChanged();
                        Building_Bed swapped = guestBedPos.GetThingList(map).OfType<Building_Bed>().FirstOrDefault(b => b.GetType().FullName == "Hospitality.Building_GuestBed" && !b.Destroyed && b.Spawned);
                        string r11 = guestRoom.Role != null ? guestRoom.Role.defName : "null";
                        bool ok11 = swapped != null && r11 == "GuestRoom";
                        lines.Add("[case11:guestRoom] role=" + r11 + " liveGuestBed=" + (swapped != null) + " ok=" + ok11);
                        allOk &= ok11;
                    }
                }
            }
            catch (Exception ex)
            {
                allOk = false;
                lines.Add("[error] " + ex);
            }

            Finish("RoomRolesProbeReport.txt");
        }

        private static void RunVisualFourRotationProbe()
        {
            Map map = Find.CurrentMap;
            if (!started)
            {
                started = true;
                try
                {
                    ThingDef bunkDef = DefDatabase<ThingDef>.GetNamed("TMM_BunkBed", errorOnFail: false);
                    if (bunkDef == null) throw new InvalidOperationException("TMM_BunkBed def not found.");

                    IntVec3 center = CellFinder.StandableCellNear(map.Center, map, 16);
                    Rot4[] rots = { Rot4.North, Rot4.East, Rot4.South, Rot4.West };
                    IntVec3[] offsets = {
                        new IntVec3(-4, 0, 3),
                        new IntVec3(4, 0, 3),
                        new IntVec3(-4, 0, -3),
                        new IntVec3(4, 0, -3)
                    };

                    for (int i = 0; i < rots.Length; i++)
                    {
                        var bunk = (Building_BunkBed)ThingMaker.MakeThing(bunkDef, ThingDefOf.WoodLog);
                        bunk.SetFaction(Faction.OfPlayer);
                        IntVec3 pos = center + offsets[i];
                        GenSpawn.Spawn(bunk, pos, map, rots[i]);
                        visualBunks.Add(bunk);

                        Pawn lower = PawnGenerator.GeneratePawn(PawnKindDefOf.Colonist, Faction.OfPlayer);
                        Pawn upper = PawnGenerator.GeneratePawn(PawnKindDefOf.Colonist, Faction.OfPlayer);
                        GenSpawn.Spawn(lower, pos + new IntVec3(0, 0, 1), map);
                        GenSpawn.Spawn(upper, pos + new IntVec3(0, 0, -1), map);
                        bunk.AssignToTier(lower, 0);
                        bunk.AssignToTier(upper, 1);

                        if (lower.needs != null && lower.needs.rest != null) lower.needs.rest.CurLevel = 0.25f;
                        if (upper.needs != null && upper.needs.rest != null) upper.needs.rest.CurLevel = 0.25f;

                        lower.jobs.TryTakeOrderedJob(JobMaker.MakeJob(JobDefOf.LayDown, bunk), JobTag.Misc);
                        upper.jobs.TryTakeOrderedJob(JobMaker.MakeJob(JobDefOf.LayDown, bunk), JobTag.Misc);
                        visualPawns.Add(lower);
                        visualPawns.Add(upper);
                    }
                }
                catch (Exception ex)
                {
                    allOk = false;
                    lines.Add("[visual:error] " + ex);
                    Finish("BunkBedVisual4Rotations.txt");
                }
                return;
            }

            visualTicks++;
            int sleepingCount = 0;
            for (int i = 0; i < visualPawns.Count; i++)
            {
                if (RestUtility.InBed(visualPawns[i])) sleepingCount++;
            }

            if (sleepingCount == visualPawns.Count || visualTicks >= 900)
            {
                bool allSleeping = sleepingCount == visualPawns.Count;
                lines.Add(string.Format("[visual:4rot] ticks={0} sleeping={1}/{2}", visualTicks, sleepingCount, visualPawns.Count));
                for (int i = 0; i < visualBunks.Count; i++)
                {
                    Building_BunkBed b = visualBunks[i];
                    IntVec3 s0 = b.GetSleepingSlotPos(0);
                    IntVec3 s1 = b.GetSleepingSlotPos(1);
                    lines.Add(string.Format("[rot:{0}] slot0={1} occ0={2} slot1={3} occ1={4}",
                        b.Rotation.ToStringHuman(), s0, b.GetCurOccupant(0) != null, s1, b.GetCurOccupant(1) != null));
                }
                allOk &= allSleeping;
                Finish("BunkBedVisual4Rotations.txt");
            }
        }

        private static Room BuildEnclosedRoom(Map map, IntVec3 origin, int width, int height)
        {
            ThingDef wallDef = ThingDefOf.Wall;
            ThingDef doorDef = ThingDefOf.Door;
            for (int x = 0; x < width; x++)
            {
                for (int z = 0; z < height; z++)
                {
                    IntVec3 c = origin + new IntVec3(x, 0, z);
                    bool edge = x == 0 || z == 0 || x == width - 1 || z == height - 1;
                    if (!edge) continue;
                    Thing existing = c.GetEdifice(map);
                    if (existing != null) existing.DeSpawn();
                    ThingDef td = (x == width / 2 && z == 0) ? doorDef : wallDef;
                    Thing wall = ThingMaker.MakeThing(td, ThingDefOf.BlocksGranite);
                    wall.SetFaction(Faction.OfPlayer);
                    GenSpawn.Spawn(wall, c, map);
                }
            }
            IntVec3 interior = origin + new IntVec3(width / 2, 0, height / 2);
            return interior.GetRoom(map);
        }

        private static Building_Bed SpawnBed(Map map, ThingDef bedDef, IntVec3 pos)
        {
            var bed = (Building_Bed)ThingMaker.MakeThing(bedDef, ThingDefOf.WoodLog);
            bed.SetFaction(Faction.OfPlayer);
            GenSpawn.Spawn(bed, pos, map, Rot4.South);
            return bed;
        }

        private static void Finish(string fileName)
        {
            completed = true;
            string reportPath = Path.Combine(GenFilePaths.ConfigFolderPath, fileName);
            File.WriteAllText(reportPath, string.Join(Environment.NewLine, lines.ToArray()) + Environment.NewLine + "RESULT=" + (allOk ? "PASS" : "FAIL"));
            Log.Message("[TMM_RoomRolesProbe] RESULT=" + (allOk ? "PASS" : "FAIL") + " | " + string.Join(" ; ", lines.ToArray()));
            Root.Shutdown();
        }
    }
}
