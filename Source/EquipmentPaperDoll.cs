using System;
using RimWorld;
using UnityEngine;
using Verse;

namespace TurboMegaMod
{
    internal static class EquipmentPaperDoll
    {
        internal static readonly string[] TorsoSlots = { "skin", "middle", "shell", "powerarmor" };
        private static readonly string[] LayerKeys =
            { "TMM.GearLayers.Skin", "TMM.GearLayers.Middle", "TMM.GearLayers.Shell", "TMM.GearLayers.Power" };
        private static readonly Color Panel = new Color(0.105f, 0.145f, 0.16f);
        private static readonly Color Accent = new Color(0.39f, 0.76f, 0.69f);
        private static readonly Color FilledDot = new Color(0.45f, 0.95f, 0.65f);
        private static readonly Color EmptyDot = new Color(0.35f, 0.38f, 0.42f, 0.70f);

        internal static string DrawLayers(Rect rect, string selected, Func<string, string> slotItemLabel = null)
        {
            Widgets.DrawBoxSolid(rect, new Color(0.10f, 0.12f, 0.14f, 0.85f));
            float width = rect.width / TorsoSlots.Length;
            GameFont oldFont = Text.Font;
            Color oldColor = GUI.color;
            Text.Font = GameFont.Tiny;
            for (int i = 0; i < TorsoSlots.Length; i++)
            {
                string slot = TorsoSlots[i];
                string equipped = slotItemLabel != null ? slotItemLabel(slot) : null;
                Rect button = new Rect(rect.x + i * width + 1f, rect.y + 1f, width - 3f, rect.height - 2f);
                GUI.color = slot == selected ? Accent : Color.white;
                if (Widgets.ButtonText(button, LayerKeys[i].Translate()))
                    selected = slot;
                if (slotItemLabel != null)
                {
                    GUI.color = Color.white;
                    Widgets.DrawBoxSolid(new Rect(button.xMax - 8f, button.y + 3f, 5f, 5f),
                        string.IsNullOrEmpty(equipped) ? EmptyDot : FilledDot);
                }
                string tip = SlotLabel(slot);
                if (slotItemLabel != null)
                    tip += "\n" + (string.IsNullOrEmpty(equipped)
                        ? "TMM.UiPolish.LayerEmpty".Translate().ToString()
                        : equipped);
                TooltipHandler.TipRegion(button, tip);
            }
            GUI.color = oldColor;
            Text.Font = oldFont;
            return selected;
        }

        internal static string SlotLabel(string slot)
        {
            return (slot == "powerarmor" ? "TMM_Slot_PowerArmor" : slot == "other" ? "TMM_Loadout_OtherSlot"
                : "TMM_Slot_" + slot.CapitalizeFirst()).Translate();
        }

        internal static void DrawPortrait(Rect rect, Pawn pawn)
        {
            Widgets.DrawBoxSolid(rect, Panel);
            Widgets.DrawBoxSolid(new Rect(rect.x + 5f, rect.y + 5f, 3f, 16f), Accent);
            Widgets.DrawBoxSolid(new Rect(rect.xMax - 8f, rect.yMax - 21f, 3f, 16f), Accent);
            if (pawn != null)
            {
                RenderTexture portrait = PortraitsCache.Get(pawn, rect.size, Rot4.South, default(Vector3), 1.15f);
                if (portrait != null)
                {
                    GUI.DrawTexture(rect.ContractedBy(5f), portrait, ScaleMode.ScaleToFit);
                    return;
                }
            }

            // Mannequin for a policy that is being edited without a pawn.
            float scale = Mathf.Min(rect.height / 136f, rect.width / 100f);
            float x = rect.center.x;
            float y = rect.center.y - 60f * scale;
            Color figure = new Color(0.31f, 0.44f, 0.46f);
            Piece(x, y, -13f, 0f, 26f, 28f, scale, figure);
            Piece(x, y, -6f, 28f, 12f, 7f, scale, figure);
            Piece(x, y, -21f, 35f, 42f, 44f, scale, figure);
            Piece(x, y, -33f, 39f, 9f, 44f, scale, figure);
            Piece(x, y, 24f, 39f, 9f, 44f, scale, figure);
            Piece(x, y, -17f, 79f, 14f, 41f, scale, figure);
            Piece(x, y, 3f, 79f, 14f, 41f, scale, figure);
        }

        private static void Piece(float x, float y, float dx, float dy, float width, float height, float scale, Color color)
        {
            Widgets.DrawBoxSolid(new Rect(x + dx * scale, y + dy * scale, width * scale, height * scale), color);
        }
    }
}
