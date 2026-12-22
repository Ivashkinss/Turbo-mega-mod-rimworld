using System.Collections.Generic;
using System.Linq;
using RimWorld;
using UnityEngine;
using Verse;

namespace TurboMegaMod
{
    public sealed class Dialog_WatchtowerGuards : Window
    {
        private readonly Building tower;
        private Vector2 scroll;
        public override Vector2 InitialSize { get { return new Vector2(940f, 550f); } }

        public Dialog_WatchtowerGuards(Building tower)
        {
            this.tower = tower;
            doCloseX = true;
            doCloseButton = true;
            closeOnClickedOutside = true;
            absorbInputAroundWindow = true;
        }

        public override void DoWindowContents(Rect rect)
        {
            if (!tower.Spawned || tower.Faction != Faction.OfPlayer || tower.Map != Find.CurrentMap)
            {
                Close();
                return;
            }
            var roster = tower.Map.GetComponent<WatchtowerRoster>();
            Text.Font = GameFont.Medium;
            Widgets.Label(new Rect(0, 0, rect.width - 400, 35), "TMM.Watchtower.GuardsGizmo".Translate());
            Text.Font = GameFont.Small;
            if (Widgets.ButtonText(new Rect(rect.width - 392f, 2f, 152f, 30f), "TMM.Garrison.ShiftAllBtn".Translate()))
            {
                Find.WindowStack.Add(new FloatMenu(Dialog_GarrisonConsole.ShiftPresetOptions((start, end) =>
                {
                    int count = roster.SetShiftForTower(tower, start, end);
                    Messages.Message(Dialog_GarrisonConsole.FormatShiftAppliedMessage(start, end, count), MessageTypeDefOf.NeutralEvent, false);
                })));
            }
            if (Widgets.ButtonText(new Rect(rect.width - 232f, 2f, 190f, 30f), "TMM.Garrison.OpenGizmo".Translate()))
                Find.WindowStack.Add(new Dialog_GarrisonConsole(tower.Map, GarrisonTab.Watchtowers));
            Widgets.Label(new Rect(0, 40, rect.width, 30), roster.Status(tower));
            var pawns = tower.Map.mapPawns.FreeColonistsSpawned.Where(ColonyPatrolRoute.IsEligiblePatroller)
                .OrderBy(p => p.LabelShort).ToList();
            var view = new Rect(0, 76, rect.width, rect.height - 132);
            if (pawns.Count == 0)
            {
                Widgets.Label(view, "TMM.Patrol.NoEligiblePawns".Translate());
                return;
            }
            Rect list = new Rect(0, 0, view.width - 18, pawns.Count * 64);
            Widgets.BeginScrollView(view, ref scroll, list);
            for (int i = 0; i < pawns.Count; i++)
            {
                var pawn = pawns[i];
                var duty = roster.For(pawn);
                bool here = duty != null && duty.tower == tower;
                float y = i * 64;
                if (i % 2 == 0) Widgets.DrawLightHighlight(new Rect(0, y, list.width, 62));
                Widgets.Label(new Rect(6, y + 6, 185, 27), pawn.LabelShortCap);
                if (pawn.workSettings == null || pawn.workSettings.GetPriority(PatrolDefOf.TMM_Patrol) == 0)
                    Widgets.Label(new Rect(6, y + 31, 185, 26), "TMM.Patrol.WorkOffHint".Translate().Colorize(Color.yellow));
                string action = here ? "TMM.Watchtower.Remove" : duty == null ? "TMM.Watchtower.Assign" : "TMM.Watchtower.Transfer";
                if (Widgets.ButtonText(new Rect(list.width - 128, y + 12, 125, 34), action.Translate()))
                    roster.Assign(pawn, here ? null : tower);
                if (!here) continue;
                var shift = duty.shift;
                string hours = shift.IsAllDay ? "TMM.Patrol.ShiftBadgeAllDay".Translate().ToString()
                    : string.Format("{0:00}:00–{1:00}:00", shift.shiftStartHour, shift.shiftEndHour % 24);
                if (Widgets.ButtonText(new Rect(195, y + 3, 140, 32), hours))
                {
                    Find.WindowStack.Add(new FloatMenu(Dialog_GarrisonConsole.ShiftPresetOptions((start, end) =>
                    {
                        shift.shiftStartHour = start;
                        shift.shiftEndHour = end;
                        shift.NormalizeShift();
                    })));
                }
                string schedule = shift.allowDuringAnything ? "TMM.Patrol.ShiftModeAnything" : "TMM.Patrol.ShiftModeWorkOnly";
                if (Widgets.ButtonText(new Rect(340, y + 3, 190, 32), schedule.Translate()))
                    shift.allowDuringAnything = !shift.allowDuringAnything;
                string mode = shift.threatMode == PatrolThreatMode.Engage ? "TMM.Watchtower.Engage" :
                    shift.threatMode == PatrolThreatMode.Native ? "TMM.Patrol.ThreatNative" : "TMM.Patrol.ThreatRetreat";
                if (Widgets.ButtonText(new Rect(535, y + 3, list.width - 670, 32), mode.Translate()))
                    Find.WindowStack.Add(new FloatMenu(new List<FloatMenuOption>
                    {
                        new FloatMenuOption("TMM.Watchtower.Engage".Translate(), () => shift.threatMode = PatrolThreatMode.Engage),
                        new FloatMenuOption("TMM.Patrol.ThreatRetreat".Translate(), () => shift.threatMode = PatrolThreatMode.AlertAndRetreat),
                        new FloatMenuOption("TMM.Patrol.ThreatNative".Translate(), () => shift.threatMode = PatrolThreatMode.Native)
                    }));
                int sleep = shift.CountSleepHoursInShift(pawn);
                if (sleep > 0)
                    Widgets.Label(new Rect(195, y + 36, list.width - 335, 26), "TMM.Watchtower.Sleep".Translate(sleep).Colorize(Color.yellow));
            }
            Widgets.EndScrollView();
        }
    }
}
