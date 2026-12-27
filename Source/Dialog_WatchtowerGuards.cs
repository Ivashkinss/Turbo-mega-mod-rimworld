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
        private readonly List<Pawn> cachedPawns = new List<Pawn>();
        private Map cachedMap;
        private int cachedAtTick = -1000;
        private bool dirty = true;
        public override Vector2 InitialSize { get { return new Vector2(960f, 560f); } }

        public Dialog_WatchtowerGuards(Building tower)
        {
            this.tower = tower;
            doCloseX = true;
            doCloseButton = true;
            closeOnClickedOutside = true;
            absorbInputAroundWindow = true;
        }

        private static int GetShootingLevel(Pawn pawn)
        {
            if (pawn == null || pawn.skills == null) return -1;
            var rec = pawn.skills.GetSkill(SkillDefOf.Shooting);
            if (rec == null || rec.TotallyDisabled) return -1;
            return rec.Level;
        }

        private void EnsurePawnsCached(WatchtowerRoster roster)
        {
            int now = Find.TickManager != null ? Find.TickManager.TicksGame : 0;
            if (!dirty && cachedMap == tower.Map && now >= cachedAtTick && now - cachedAtTick < 60) return;

            dirty = false;
            cachedMap = tower.Map;
            cachedAtTick = now;
            cachedPawns.Clear();
            var list = tower.Map.mapPawns.FreeColonistsSpawned;
            for (int i = 0; i < list.Count; i++)
            {
                if (ColonyPatrolRoute.IsEligiblePatroller(list[i])) cachedPawns.Add(list[i]);
            }
            cachedPawns.Sort((a, b) =>
            {
                var da = roster.For(a);
                var db = roster.For(b);
                bool aHere = da != null && da.tower == tower;
                bool bHere = db != null && db.tower == tower;
                if (aHere != bHere) return aHere ? -1 : 1;
                int shootCmp = GetShootingLevel(b).CompareTo(GetShootingLevel(a));
                if (shootCmp != 0) return shootCmp;
                return string.Compare(a.LabelShort, b.LabelShort, System.StringComparison.OrdinalIgnoreCase);
            });
        }

        private static void DrawPrimaryWeaponBadge(Rect rect, Pawn pawn)
        {
            ThingWithComps weapon = pawn.equipment != null ? pawn.equipment.Primary : null;
            if (weapon == null)
            {
                GUI.color = Color.gray;
                Widgets.Label(rect, "TMM.UiPolish.WatchtowerUnarmed".Translate());
                GUI.color = Color.white;
                return;
            }
            Widgets.ThingIcon(new Rect(rect.x, rect.y + 1f, 20f, 20f), weapon);
            string label = weapon.LabelCap.ToString();
            Widgets.Label(new Rect(rect.x + 24f, rect.y, rect.width - 24f, rect.height), label);
            TooltipHandler.TipRegion(rect, label);
        }

        public override void DoWindowContents(Rect rect)
        {
            if (!tower.Spawned || tower.Faction != Faction.OfPlayer || tower.Map != Find.CurrentMap)
            {
                Close();
                return;
            }
            GameFont prevFont = Text.Font;
            TextAnchor prevAnchor = Text.Anchor;
            Color prevColor = GUI.color;
            try
            {
                var roster = tower.Map.GetComponent<WatchtowerRoster>();
                EnsurePawnsCached(roster);

                Text.Font = GameFont.Medium;
                Widgets.Label(new Rect(0, 0, rect.width - 400, 35), "TMM.Watchtower.GuardsGizmo".Translate());
                Text.Font = GameFont.Small;
                if (Widgets.ButtonText(new Rect(rect.width - 392f, 2f, 152f, 30f), "TMM.Garrison.ShiftAllBtn".Translate()))
                {
                    Find.WindowStack.Add(new FloatMenu(Dialog_GarrisonConsole.ShiftPresetOptions((start, end) =>
                    {
                        int count = roster.SetShiftForTower(tower, start, end);
                        dirty = true;
                        Messages.Message(Dialog_GarrisonConsole.FormatShiftAppliedMessage(start, end, count), MessageTypeDefOf.NeutralEvent, false);
                    })));
                }
                if (Widgets.ButtonText(new Rect(rect.width - 232f, 2f, 190f, 30f), "TMM.Garrison.OpenGizmo".Translate()))
                    Find.WindowStack.Add(new Dialog_GarrisonConsole(tower.Map, GarrisonTab.Watchtowers));
                Widgets.Label(new Rect(0, 40, rect.width, 30), roster.Status(tower));

                var view = new Rect(0, 76, rect.width, rect.height - 132);
                if (cachedPawns.Count == 0)
                {
                    Widgets.Label(view, "TMM.Patrol.NoEligiblePawns".Translate());
                    return;
                }
                Rect list = new Rect(0, 0, view.width - 18, cachedPawns.Count * 66);
                Widgets.BeginScrollView(view, ref scroll, list);
                for (int i = 0; i < cachedPawns.Count; i++)
                {
                    var pawn = cachedPawns[i];
                    var duty = roster.For(pawn);
                    bool here = duty != null && duty.tower == tower;
                    float y = i * 66;
                    if (i % 2 == 0) Widgets.DrawLightHighlight(new Rect(0, y, list.width, 64));

                    Widgets.Label(new Rect(6, y + 5, 138, 25), pawn.LabelShortCap);
                    int shoot = GetShootingLevel(pawn);
                    Color rowPrevColor = GUI.color;
                    GUI.color = shoot < 0 ? Color.gray : (shoot >= 10 ? new Color(0.45f, 0.95f, 0.55f) : (shoot >= 5 ? Color.white : new Color(0.95f, 0.72f, 0.35f)));
                    string shootText = shoot < 0 ? "—" : "TMM.UiPolish.WatchtowerShoot".Translate(shoot).ToString();
                    Text.Font = GameFont.Tiny;
                    Widgets.Label(new Rect(146, y + 8, 66, 22), shootText);
                    Text.Font = GameFont.Small;
                    GUI.color = rowPrevColor;

                    if (pawn.workSettings == null || pawn.workSettings.GetPriority(PatrolDefOf.TMM_Patrol) == 0)
                        Widgets.Label(new Rect(6, y + 34, 206, 24), "TMM.Patrol.WorkOffHint".Translate().Colorize(Color.yellow));
                    else if (duty != null)
                        DrawPrimaryWeaponBadge(new Rect(6, y + 34, 206, 24), pawn);

                    string action = here ? "TMM.Watchtower.Remove" : duty == null ? "TMM.Watchtower.Assign" : "TMM.Watchtower.Transfer";
                    if (Widgets.ButtonText(new Rect(list.width - 128, y + 14, 125, 34), action.Translate()))
                    {
                        roster.Assign(pawn, here ? null : tower);
                        dirty = true;
                    }

                    if (!here)
                    {
                        Rect infoRect = new Rect(218, y + 18, list.width - 356, 26);
                        if (duty != null)
                        {
                            GUI.color = new Color(0.85f, 0.85f, 0.65f);
                            Widgets.Label(infoRect, "TMM.UiPolish.WatchtowerOtherTower".Translate());
                            GUI.color = Color.white;
                        }
                        else
                        {
                            DrawPrimaryWeaponBadge(infoRect, pawn);
                        }
                        continue;
                    }

                    var shift = duty.shift;
                    string hours = shift.IsAllDay ? "TMM.Patrol.ShiftBadgeAllDay".Translate().ToString()
                        : string.Format("{0:00}:00–{1:00}:00", shift.shiftStartHour, shift.shiftEndHour % 24);
                    if (Widgets.ButtonText(new Rect(218, y + 4, 138, 32), hours))
                    {
                        Find.WindowStack.Add(new FloatMenu(Dialog_GarrisonConsole.ShiftPresetOptions((start, end) =>
                        {
                            shift.shiftStartHour = start;
                            shift.shiftEndHour = end;
                            shift.NormalizeShift();
                        })));
                    }
                    string schedule = shift.allowDuringAnything ? "TMM.Patrol.ShiftModeAnything" : "TMM.Patrol.ShiftModeWorkOnly";
                    if (Widgets.ButtonText(new Rect(362, y + 4, 184, 32), schedule.Translate()))
                        shift.allowDuringAnything = !shift.allowDuringAnything;
                    string mode = shift.threatMode == PatrolThreatMode.Engage ? "TMM.Watchtower.Engage" :
                        shift.threatMode == PatrolThreatMode.Native ? "TMM.Patrol.ThreatNative" : "TMM.Patrol.ThreatRetreat";
                    if (Widgets.ButtonText(new Rect(552, y + 4, list.width - 688, 32), mode.Translate()))
                        Find.WindowStack.Add(new FloatMenu(new List<FloatMenuOption>
                        {
                            new FloatMenuOption("TMM.Watchtower.Engage".Translate(), () => shift.threatMode = PatrolThreatMode.Engage),
                            new FloatMenuOption("TMM.Patrol.ThreatRetreat".Translate(), () => shift.threatMode = PatrolThreatMode.AlertAndRetreat),
                            new FloatMenuOption("TMM.Patrol.ThreatNative".Translate(), () => shift.threatMode = PatrolThreatMode.Native)
                        }));
                    int sleep = shift.CountSleepHoursInShift(pawn);
                    if (sleep > 0)
                        Widgets.Label(new Rect(218, y + 38, list.width - 356, 24), "TMM.Watchtower.Sleep".Translate(sleep).Colorize(Color.yellow));
                }
                Widgets.EndScrollView();
            }
            finally
            {
                Text.Font = prevFont;
                Text.Anchor = prevAnchor;
                GUI.color = prevColor;
            }
        }
    }
}
