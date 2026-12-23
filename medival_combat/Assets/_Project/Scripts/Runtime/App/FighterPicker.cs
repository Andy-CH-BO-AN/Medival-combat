using MedievalCombat.Combat;
using MedievalCombat.Mounts;
using UnityEngine;

namespace MedievalCombat.App
{
    /// <summary>The panel to pick a fighter on: every body, weapon, shield and mount as a button, all in view.</summary>
    public static class FighterPicker
    {
        public const float Width = 440f;
        private const float Pad = 16f;
        private const int PerRow = 3;
        private const int MountsPerRow = 4;
        private const float Gap = 8f;
        private const float Cell = 38f;
        private const float Heading = 34f;

        public static float Height(SoldierRoster soldiers, WeaponCatalog weapons, MountRoster mounts, bool allowRandom)
        {
            int extra = allowRandom ? 1 : 0;
            return Pad + 44f + 4f * Heading + Pad - Gap
                + (Rows(soldiers.Count + extra) + Rows(weapons.Count + extra) + Rows(weapons.Shields.Count + 1) + Rows(mounts.Count + 1, MountsPerRow)) * (Cell + Gap);
        }

        /// <summary>Draws the panel with its top left corner here. Returns whether the pick changed.</summary>
        public static bool Draw(float x, float y, string title, ref FighterPick pick, SoldierRoster soldiers, WeaponCatalog weapons,
            MountRoster mounts, bool allowRandom)
        {
            bool changed = false;
            MenuStyle.Panel(new Rect(x, y, Width, Height(soldiers, weapons, mounts, allowRandom)));
            x += Pad;
            y += Pad;
            GUI.Label(new Rect(x, y, Width - 2f * Pad, 36f), title, MenuStyle.Heading);
            y += 44f;

            Label(x, ref y, "角色");
            for (int i = 0; i < soldiers.Count + (allowRandom ? 1 : 0); i++)
            {
                int look = i < soldiers.Count ? i : FighterPick.Random;
                if (Button(x, y, i, look < 0 ? "隨機" : soldiers.Name(look), pick.Look == look))
                {
                    pick.Look = look;
                    changed = true;
                }
            }

            y += Rows(soldiers.Count + (allowRandom ? 1 : 0)) * (Cell + Gap);
            Label(x, ref y, "武器");
            for (int i = 0; i < weapons.Count; i++)
            {
                if (Button(x, y, i, weapons.Get(i).DisplayName, !pick.RandomGear && pick.Weapon == i))
                {
                    pick.TakeWeapon(weapons, i);
                    changed = true;
                }
            }

            if (allowRandom && Button(x, y, weapons.Count, "隨機", pick.RandomGear))
            {
                pick.RandomGear = true;
                changed = true;
            }

            y += Rows(weapons.Count + (allowRandom ? 1 : 0)) * (Cell + Gap);
            bool free = !pick.RandomGear && FighterPick.CanCarryShield(weapons, pick.Weapon);
            Label(x, ref y, pick.RandomGear ? "盾牌（跟武器一起隨機）" : free ? "盾牌" : "盾牌（這把武器要用雙手）");
            bool was = GUI.enabled;
            GUI.enabled = was && free;
            for (int i = 0; i <= weapons.Shields.Count; i++)
            {
                if (Button(x, y, i, i == 0 ? "不拿盾" : weapons.Shield(i).DisplayName, !pick.RandomGear && pick.Shield == i))
                {
                    pick.TakeShield(weapons, i);
                    changed = true;
                }
            }

            GUI.enabled = was;
            y += Rows(weapons.Shields.Count + 1) * (Cell + Gap);
            Label(x, ref y, "坐騎");
            for (int i = 0; i <= mounts.Count; i++)
            {
                if (Button(x, y, i, i == 0 ? "步行" : mounts.Name(i), pick.Mount == i, MountsPerRow))
                {
                    pick.Mount = i;
                    changed = true;
                }
            }

            return changed;
        }

        private static int Rows(int buttons, int perRow = PerRow) => (buttons + perRow - 1) / perRow;

        private static void Label(float x, ref float y, string text)
        {
            GUI.Label(new Rect(x, y, Width - 2f * Pad, Heading - 6f), text, MenuStyle.Section);
            y += Heading;
        }

        /// <summary>The button at this place in the grid; true when clicked and not the one already on.</summary>
        private static bool Button(float x, float y, int place, string text, bool on, int perRow = PerRow)
        {
            float width = (Width - 2f * Pad - Gap * (perRow - 1)) / perRow;
            var rect = new Rect(x + place % perRow * (width + Gap), y + place / perRow * (Cell + Gap), width, Cell);
            return MenuStyle.Toggle(rect, text, on) && !on;
        }
    }
}
