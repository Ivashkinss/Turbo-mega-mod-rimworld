using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using HarmonyLib;
using RimWorld;
using UnityEngine;
using Verse;

namespace TurboMegaMod
{
    public sealed class Dialog_UniformLoadout : Window
    {
        private static readonly string[] LeftSlots = { "head", "eyes", "legs" };
        private static readonly string[] RightSlots = { "backpack", "belt", "other" };
        private readonly Pawn pawn;
        private readonly ColonyRoleDef role;
        private readonly ColonyRank rank;
        private readonly ApparelPolicy policy;
        private readonly List<ThingDef> apparel;
        private readonly List<ThingDef> weapons;
        private readonly BodyDef body;
        private readonly Dictionary<string, ThingDef> slotFirstItem = new Dictionary<string, ThingDef>();
        private readonly Dictionary<string, int> slotItemCount = new Dictionary<string, int>();
        private readonly Dictionary<ThingDef, int> cachedStock = new Dictionary<ThingDef, int>();
        private Map lastStockMap;
        private int lastStockRefreshTick = -1;
        private EquipmentLoadoutStats stats;
        private string torsoLayer = "shell";

        public static Dialog_UniformLoadout Create(ColonyRoleDef role, ColonyRank rank, ApparelPolicy policy, Pawn pawn = null)
        {
            return new Dialog_UniformLoadout(role, rank, policy, pawn);
        }

        internal Dialog_UniformLoadout(ColonyRoleDef role, ColonyRank rank, ApparelPolicy policy, Pawn pawn = null)
        {
            this.role = role;
            this.rank = rank;
            this.policy = policy;
            this.pawn = pawn;
            body = (pawn == null ? ThingDefOf.Human.race : pawn.RaceProps).body;
            apparel = DefDatabase<ThingDef>.AllDefsListForReading
                .Where(def => def.IsApparel && policy.filter.Allows(def))
                .OrderBy(def => rank.uniform.apparel.Contains(def) ? 0 : 1).ThenBy(def => def.label).ToList();
            weapons = RankWeaponPreferences.Get(role, rank).GetWeapons();
            doCloseX = true;
            absorbInputAroundWindow = true;
            RefreshStats();
        }

        public override Vector2 InitialSize { get { return new Vector2(750f, 560f); } }

        public override void DoWindowContents(Rect rect)
        {
            Text.Font = GameFont.Medium;
            Widgets.Label(new Rect(rect.x, rect.y, rect.width, 34f), "TMM_Loadout_UniformTitle".Translate(policy.label));
            RefreshStockCacheIfNeeded();
            const float size = 68f;
            const float step = 73f;
            float sideWidth = Mathf.Min(168f, rect.width * 0.26f);
            Text.Font = GameFont.Tiny;
            GUI.color = new Color(0.70f, 0.78f, 0.84f);
            Widgets.Label(new Rect(rect.x, rect.y + 42f, sideWidth, 18f), "TMM.UiPolish.SlotGroupGear".Translate());
            Widgets.Label(new Rect(rect.xMax - sideWidth, rect.y + 42f, sideWidth, 18f), "TMM.UiPolish.SlotGroupUtility".Translate());
            Widgets.Label(new Rect(rect.x, rect.y + 294f, sideWidth, 18f), "TMM.UiPolish.SlotGroupWeapons".Translate());
            Widgets.Label(new Rect(rect.xMax - sideWidth, rect.y + 294f, sideWidth, 18f), "TMM.UiPolish.SlotGroupWeapons".Translate());
            GUI.color = Color.white;
            Text.Font = GameFont.Small;
            for (int i = 0; i < LeftSlots.Length; i++)
                DrawApparelSlot(new Rect(rect.x, rect.y + 62f + i * step, sideWidth, size), LeftSlots[i]);
            for (int i = 0; i < RightSlots.Length; i++)
                DrawApparelSlot(new Rect(rect.xMax - sideWidth, rect.y + 62f + i * step, sideWidth, size), RightSlots[i]);

            float centerWidth = rect.width - sideWidth * 2f - 18f;
            float centerX = rect.x + sideWidth + 9f;
            EquipmentPaperDoll.DrawPortrait(new Rect(centerX, rect.y + 39f, centerWidth, 148f), pawn);
            torsoLayer = EquipmentPaperDoll.DrawLayers(new Rect(centerX, rect.y + 191f, centerWidth, 32f), torsoLayer,
                slot =>
                {
                    ThingDef d;
                    return slotFirstItem.TryGetValue(slot, out d) && d != null ? d.LabelCap.ToString() : null;
                });
            DrawApparelSlot(new Rect(centerX + 6f, rect.y + 230f, centerWidth - 12f, size), torsoLayer);
            Rect center = new Rect(centerX, rect.y + 303f, centerWidth, 140f);
            Widgets.DrawBoxSolid(center, new Color(0.14f, 0.15f, 0.17f, 0.9f));
            stats.Draw(center.ContractedBy(10f));
            Text.Font = GameFont.Tiny;
            Widgets.Label(new Rect(center.x + 10f, center.y + 101f, center.width - 20f, 36f), "TMM_Loadout_TemplateStats".Translate());
            Text.Font = GameFont.Small;

            DrawWeaponSlot(new Rect(rect.x, rect.y + 314f, sideWidth, size), true);
            DrawWeaponSlot(new Rect(rect.xMax - sideWidth, rect.y + 314f, sideWidth, size), false);

            if (Widgets.ButtonText(new Rect(rect.x, rect.yMax - 38f, 125f, 34f), "TMM.GearUx.PresetsBtn".Translate()))
            {
                var opts = new List<FloatMenuOption>();
                foreach (GearCraftUtility.GearPreset p in GearCraftUtility.Presets)
                {
                    GearCraftUtility.GearPreset preset = p;
                    string label = preset.Key.Translate().ToString();
                    opts.Add(new FloatMenuOption(label, delegate
                    {
                        ApplyPreset(preset);
                        Messages.Message("TMM.GearUx.PresetApplied".Translate(label), MessageTypeDefOf.NeutralEvent, false);
                    }));
                }
                Find.WindowStack.Add(new FloatMenu(opts));
            }
            if (Find.CurrentMap != null && Widgets.ButtonText(new Rect(rect.x + 133f, rect.yMax - 38f, 195f, 34f), "TMM.GearUx.OrderMissingBtn".Translate()))
            {
                int queued, avail, unavail;
                QueueMissingForMap(Find.CurrentMap, out queued, out avail, out unavail);
                Messages.Message("TMM.GearUx.OrderMissingResult".Translate(queued, avail, unavail), MessageTypeDefOf.NeutralEvent, false);
            }

            string apply = (pawn == null ? "TMM_Loadout_Save" : "TMM_Loadout_Assign").Translate();
            if (Widgets.ButtonText(new Rect(rect.xMax - 220f, rect.yMax - 38f, 220f, 34f), apply))
            {
                Save();
                Close();
            }
        }

        private void DrawApparelSlot(Rect rect, string slot)
        {
            Func<ThingDef, bool> matches = def => Matches(def, slot);
            ThingDef current;
            slotFirstItem.TryGetValue(slot, out current);
            int count;
            slotItemCount.TryGetValue(slot, out count);
            string label = EquipmentPaperDoll.SlotLabel(slot);
            DrawSlot(rect, label, current, count, delegate
            {
                Thing worn = pawn == null || pawn.apparel == null ? null :
                    pawn.apparel.WornApparel.FirstOrDefault(a => matches(a.def));
                Pick(label, matches, true, current, worn, choice => ChangeApparel(matches, choice));
            });
        }

        private void DrawWeaponSlot(Rect rect, bool ranged)
        {
            Func<ThingDef, bool> matches = def => ranged ? def.IsRangedWeapon : def.IsMeleeWeapon;
            string slotKey = ranged ? "_ranged" : "_melee";
            string label = (ranged ? "TMM.GearLayers.MainRanged" : "TMM.GearLayers.BackupMelee").Translate();
            ThingDef current;
            slotFirstItem.TryGetValue(slotKey, out current);
            int count;
            slotItemCount.TryGetValue(slotKey, out count);
            DrawSlot(rect, label, current, count, delegate
            {
                Thing equipped = pawn == null || pawn.equipment == null ? null : pawn.equipment.Primary;
                Thing worn = equipped != null && matches(equipped.def) ? equipped : null;
                if (!ranged && pawn != null)
                    worn = EquipmentUtil.GetSidearms(pawn).FirstOrDefault(w => matches(w.def)) ?? worn;

                Pick(label, matches, false, current, worn, choice =>
                {
                    weapons.RemoveAll(def => matches(def));
                    if (choice != null)
                    {
                        if (ranged) weapons.Insert(0, choice);
                        else weapons.Add(choice);
                    }
                    RefreshStats();
                });
            });
        }

        private void DrawSlot(Rect rect, string label, ThingDef item, int options, Action choose)
        {
            Widgets.DrawHighlightIfMouseover(rect);
            Rect icon = new Rect(rect.x, rect.y, 62f, 62f);
            ITab_TMM_Equipment.DrawSlotFrame(icon, item != null);
            if (item != null) Widgets.DefIcon(icon.ContractedBy(6f), item, item.MadeFromStuff ? GenStuff.DefaultStuffFor(item) : null);
            Rect content = new Rect(icon.xMax + 5f, rect.y + 3f, rect.width - icon.width - 6f, rect.height - 4f);
            Text.Font = GameFont.Tiny;
            Widgets.Label(new Rect(content.x, content.y, content.width, 18f), label);
            if (item != null)
            {
                string name = options > 1 ? "TMM_Loadout_Alternatives".Translate(item.LabelCap, options - 1).ToString() : item.LabelCap.ToString();
                Widgets.Label(new Rect(content.x, content.y + 18f, content.width, 28f), name.Truncate(content.width));
                if (Find.CurrentMap != null)
                {
                    int stock;
                    cachedStock.TryGetValue(item, out stock);
                    GUI.color = stock > 0 ? new Color(0.55f, 0.95f, 0.62f) : new Color(0.95f, 0.84f, 0.45f);
                    Widgets.Label(new Rect(content.x, content.y + 46f, content.width, 18f),
                        stock > 0 ? "TMM.GearUx.StockHave".Translate(stock) : "TMM.GearUx.StockMissing".Translate());
                    GUI.color = Color.white;
                }
                TooltipHandler.TipRegion(rect, name);
            }
            Text.Font = GameFont.Small;
            if (Widgets.ButtonInvisible(rect)) choose();
        }

        public void ApplyPreset(GearCraftUtility.GearPreset preset)
        {
            if (preset == null) return;
            foreach (ThingDef def in preset.ResolveDefs())
            {
                if (def.IsWeapon)
                {
                    weapons.RemoveAll(w => w != null && w.IsRangedWeapon == def.IsRangedWeapon);
                    if (def.IsRangedWeapon) weapons.Insert(0, def);
                    else weapons.Add(def);
                }
                else if (def.IsApparel)
                {
                    string slot = ITab_TMM_Equipment.ApparelSlot(def);
                    apparel.RemoveAll(a => ITab_TMM_Equipment.ApparelSlot(a) == slot || !ApparelUtility.CanWearTogether(a, def, body));
                    apparel.Insert(0, def);
                }
            }
            RefreshStats();
        }

        private static void Pick(string label, Func<ThingDef, bool> matches, bool clothing,
            ThingDef current, Thing worn, Action<ThingDef> choose)
        {
            var options = DefDatabase<ThingDef>.AllDefsListForReading
                .Where(def => def.IsApparel == clothing && (clothing || def.IsWeapon) && matches(def)).OrderBy(def => def.label);
            Find.WindowStack.Add(new Dialog_UniformGearPicker(label, current, worn, options, choose));
        }

        private void ChangeApparel(Func<ThingDef, bool> matches, ThingDef selected)
        {
            apparel.RemoveAll(def => matches(def) || (selected != null && !ApparelUtility.CanWearTogether(def, selected, body)));
            if (selected != null) apparel.Insert(0, selected);
            RefreshStats();
        }

        private void RefreshStats()
        {
            var compatible = new List<ThingDef>();
            foreach (ThingDef def in apparel)
                if (compatible.All(other => ApparelUtility.CanWearTogether(def, other, body))) compatible.Add(def);
            stats = EquipmentLoadoutStats.Planned(pawn, compatible, weapons);
            RefreshSlotCache();
        }

        private void RefreshSlotCache()
        {
            slotFirstItem.Clear();
            slotItemCount.Clear();
            for (int i = 0; i < apparel.Count; i++)
            {
                ThingDef d = apparel[i];
                if (d == null) continue;
                string s = ITab_TMM_Equipment.ApparelSlot(d);
                if (!slotFirstItem.ContainsKey(s)) slotFirstItem[s] = d;
                int c;
                slotItemCount.TryGetValue(s, out c);
                slotItemCount[s] = c + 1;
            }
            for (int i = 0; i < weapons.Count; i++)
            {
                ThingDef w = weapons[i];
                if (w == null) continue;
                if (w.IsRangedWeapon)
                {
                    if (!slotFirstItem.ContainsKey("_ranged")) slotFirstItem["_ranged"] = w;
                    int c;
                    slotItemCount.TryGetValue("_ranged", out c);
                    slotItemCount["_ranged"] = c + 1;
                }
                if (w.IsMeleeWeapon)
                {
                    if (!slotFirstItem.ContainsKey("_melee")) slotFirstItem["_melee"] = w;
                    int c;
                    slotItemCount.TryGetValue("_melee", out c);
                    slotItemCount["_melee"] = c + 1;
                }
            }
            RefreshStockCache(Find.CurrentMap);
        }

        private void RefreshStockCacheIfNeeded()
        {
            Map curMap = Find.CurrentMap;
            int curTick = Find.TickManager != null ? Find.TickManager.TicksGame : -1;
            if (curMap != lastStockMap || lastStockRefreshTick < 0 || curTick < lastStockRefreshTick || curTick - lastStockRefreshTick >= 60)
                RefreshStockCache(curMap);
        }

        private void RefreshStockCache(Map map)
        {
            cachedStock.Clear();
            lastStockMap = map;
            lastStockRefreshTick = Find.TickManager != null ? Find.TickManager.TicksGame : -1;
            if (map == null) return;
            foreach (ThingDef def in slotFirstItem.Values)
            {
                if (def != null && !cachedStock.ContainsKey(def))
                    cachedStock[def] = GearCraftUtility.CountInColonyStock(map, def);
            }
        }

        private void Save()
        {
            foreach (ThingDef def in DefDatabase<ThingDef>.AllDefsListForReading)
                if (def.IsApparel && policy.filter.Allows(def) != apparel.Contains(def))
                    policy.filter.SetAllow(def, apparel.Contains(def));
            RankWeaponPreferences.Save(role, rank, weapons);
            if (pawn == null || pawn.Dead || !pawn.IsFreeColonist) return;
            ColonyRoles.Instance.Assign(pawn, role);
            if (pawn.outfits != null) pawn.outfits.CurrentApparelPolicy = policy;
        }

        private List<List<ThingDef>> BuildMissingSlotGroups()
        {
            var groups = new List<List<ThingDef>>();
            foreach (string slot in LeftSlots.Concat(EquipmentPaperDoll.TorsoSlots).Concat(RightSlots))
            {
                List<ThingDef> slotDefs = apparel.Where(def => Matches(def, slot)).ToList();
                if (slotDefs.Count > 0)
                    groups.Add(slotDefs);
            }
            List<ThingDef> ranged = weapons.Where(w => w != null && w.IsRangedWeapon).ToList();
            if (ranged.Count > 0)
                groups.Add(ranged);
            List<ThingDef> melee = weapons.Where(w => w != null && w.IsMeleeWeapon && !w.IsRangedWeapon).ToList();
            if (melee.Count > 0)
                groups.Add(melee);
            return groups;
        }

        public void QueueMissingForMap(Map map, out int queued, out int avail, out int unavail)
        {
            GearCraftUtility.QueueMissingLoadoutSlots(map, pawn, BuildMissingSlotGroups(), body, out queued, out avail, out unavail);
        }

        private static bool Matches(ThingDef def, string slot)
        {
            return ITab_TMM_Equipment.ApparelSlot(def) == slot;
        }

    }

    [StaticConstructorOnStartup]
    internal static class UniformPolicyEditorButton
    {
        private static readonly MethodInfo SelectedPolicy = AccessTools.PropertyGetter(typeof(Dialog_ManageApparelPolicies), "SelectedPolicy");

        static UniformPolicyEditorButton()
        {
            MethodInfo contents = AccessTools.Method(typeof(Dialog_ManageApparelPolicies), "DoContentsRect", new[] { typeof(Rect) });
            if (contents != null && SelectedPolicy != null)
                new Harmony("colonyproject.integrated.uniformeditor").Patch(contents,
                    prefix: new HarmonyMethod(typeof(UniformPolicyEditorButton), "AddEditorButton"));
        }

        private static void AddEditorButton(Dialog_ManageApparelPolicies __instance, ref Rect rect)
        {
            var policy = SelectedPolicy.Invoke(__instance, null) as ApparelPolicy;
            ColonyRoleDef role;
            ColonyRank rank;
            if (!ColonyRankUniforms.TryGetManagedRank(policy, out role, out rank)) return;
            if (Widgets.ButtonText(new Rect(rect.x, rect.y, 230f, 30f), "TMM_Loadout_EditUniform".Translate()))
                Find.WindowStack.Add(new Dialog_UniformLoadout(role, rank, policy));
            rect.yMin += 36f;
        }
    }
}
