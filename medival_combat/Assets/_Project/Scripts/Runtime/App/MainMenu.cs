using MedievalCombat.Combat;
using MedievalCombat.Modes;
using UnityEngine;
using UnityEngine.InputSystem;

namespace MedievalCombat.App
{
    /// <summary>
    /// Title screen: 1 vs 1 duel (with the opponent's difficulty and both fighters' weapons), the
    /// training ground, the animation studio, and quit. The sound switch is in the top right corner.
    /// Drawn with IMGUI over a slowly turning camera.
    /// </summary>
    public sealed class MainMenu : MonoBehaviour
    {
        [Tooltip("Turns this transform (the camera rig) slowly for a living backdrop.")]
        [SerializeField] private Transform orbit;
        [SerializeField] private float orbitDegreesPerSecond = 3f;
        [Tooltip("Weapons to pick from for the duel.")]
        [SerializeField] private WeaponCatalog weapons;
        [SerializeField] private SoldierRoster soldiers;

        private void Start()
        {
            GamePause.Reset();
            Cursor.lockState = CursorLockMode.None;
            Cursor.visible = true;
        }

        private void Update()
        {
            if (orbit != null)
            {
                orbit.Rotate(0f, orbitDegreesPerSecond * Time.unscaledDeltaTime, 0f, Space.World);
            }

            Keyboard keyboard = Keyboard.current;
            if (keyboard != null && (keyboard.enterKey.wasPressedThisFrame || keyboard.numpadEnterKey.wasPressedThisFrame))
            {
                GameScenes.Load(GameScenes.Duel);
            }
        }

        private void OnGUI()
        {
            // A low window: everything shrinks to fit.
            float scale = Mathf.Min(1f, Screen.height / 1060f);
            GUI.matrix = Matrix4x4.Scale(new Vector3(scale, scale, 1f));
            float w = Screen.width / scale, h = Screen.height / scale;
            if (MenuStyle.Toggle(new Rect(w - 170f, 20f, 150f, 40f), SoundSettings.Label, SoundSettings.Enabled))
            {
                SoundSettings.Enabled = !SoundSettings.Enabled;
            }

            const float panelWidth = 680f;
            float x = (w - panelWidth) * 0.5f;

            bool pickWeapons = weapons != null && weapons.Count > 1;
            float pickHeight = pickWeapons
                ? 20f + 2f * 34f + (Rows(weapons.Count) + Rows(weapons.Count + 1)) * RowHeight
                : 0f;
            bool pickLooks = soldiers != null && soldiers.Count > 1;
            float panelHeight = 650f + pickHeight + (pickLooks ? LookRowHeight : 0f);
            float y = Mathf.Max(30f, Mathf.Min(h * 0.16f, (h - panelHeight) * 0.5f + 20f));
            MenuStyle.Panel(new Rect(x - 30f, y - 20f, panelWidth + 60f, panelHeight));
            GUI.Label(new Rect(x, y, panelWidth, 70f), "中世紀決鬥", MenuStyle.Title);
            GUI.Label(new Rect(x, y + 68f, panelWidth, 30f), "MEDIEVAL COMBAT", MenuStyle.Subtitle);

            y += 130f;
            if (GUI.Button(new Rect(x, y, panelWidth, 64f), "1 vs 1  單挑", MenuStyle.Button))
            {
                GameScenes.Load(GameScenes.Duel);
            }

            y += 74f;
            GUI.Label(new Rect(x, y, panelWidth, 24f), "對手難度", MenuStyle.Text);
            y += 28f;
            DuelDifficulty current = DuelSettings.Difficulty;
            float third = (panelWidth - 20f) / 3f;
            for (int i = 0; i < 3; i++)
            {
                var difficulty = (DuelDifficulty)i;
                if (MenuStyle.Toggle(new Rect(x + i * (third + 10f), y, third, 40f), DuelSettings.Label(difficulty), difficulty == current))
                {
                    DuelSettings.Difficulty = difficulty;
                }
            }

            if (pickLooks)
            {
                y += 50f;
                float half = (panelWidth - 20f) * 0.5f;
                int me = Mathf.Min(DuelSettings.PlayerLook, soldiers.Count - 1);
                if (LookPicker(new Rect(x, y, half, 40f), "你", ref me, 0))
                {
                    DuelSettings.PlayerLook = me;
                }

                int them = Mathf.Min(DuelSettings.OpponentLook, soldiers.Count - 1);
                if (LookPicker(new Rect(x + half + 20f, y, half, 40f), "對手", ref them, -1))
                {
                    DuelSettings.OpponentLook = them;
                }

                y += LookRowHeight - 50f;
            }

            if (pickWeapons)
            {
                y += 50f;
                int mine = DuelSettings.PlayerWeapon;
                int myShield = DuelSettings.PlayerShield;
                bool noRandom = false;
                if (WeaponRow(x, ref y, panelWidth, "你的武器", ref mine, ref myShield, false, ref noRandom))
                {
                    DuelSettings.PlayerWeapon = mine;
                    DuelSettings.PlayerShield = myShield;
                }

                int theirs = DuelSettings.OpponentWeapon;
                int theirShield = DuelSettings.OpponentShield;
                bool random = DuelSettings.OpponentRandom;
                if (WeaponRow(x, ref y, panelWidth, "對手武器", ref theirs, ref theirShield, true, ref random))
                {
                    DuelSettings.OpponentWeapon = theirs;
                    DuelSettings.OpponentShield = theirShield;
                    DuelSettings.OpponentRandom = random;
                }
                y -= 30f;
            }

            y += 64f;
            if (GUI.Button(new Rect(x, y, panelWidth, 56f), "訓練場", MenuStyle.Button))
            {
                GameScenes.Load(GameScenes.Training);
            }

            y += 66f;
            if (GUI.Button(new Rect(x, y, panelWidth, 56f), "動畫檢視室", MenuStyle.Button))
            {
                GameScenes.Load(GameScenes.Studio);
            }

            y += 66f;
            if (GUI.Button(new Rect(x, y, panelWidth, 56f), "離開", MenuStyle.Button))
            {
                GameScenes.Quit();
            }

            y += 76f;
            GUI.Label(new Rect(x - 20f, y, panelWidth + 40f, 74f),
                "滑鼠移動選方向、左鍵揮砍、右鍵格擋（剛好擋下是 parry）\nQ 刺擊、R 盾擊、V 踢、F 換握法、滾輪換武器、Esc 暫停\n弓：按住左鍵或 Q 拉弓、放開射箭、右鍵放下", MenuStyle.Text);
        }

        private const float LookRowHeight = 52f;

        /// <summary>「‹ name ›」: steps through the roster, from <paramref name="first"/> (−1: a random one) round to the last.</summary>
        private bool LookPicker(Rect rect, string label, ref int look, int first)
        {
            const float arrow = 44f;
            int step = 0;
            if (MenuStyle.Toggle(new Rect(rect.x, rect.y, arrow, rect.height), "‹", false))
            {
                step = -1;
            }

            string name = look < 0 ? "隨機" : soldiers.Name(look);
            if (MenuStyle.Toggle(new Rect(rect.x + arrow + 6f, rect.y, rect.width - 2f * (arrow + 6f), rect.height), $"{label}：{name}", false))
            {
                step = 1;
            }

            if (MenuStyle.Toggle(new Rect(rect.xMax - arrow, rect.y, arrow, rect.height), "›", false))
            {
                step = 1;
            }

            if (step == 0)
            {
                return false;
            }

            int choices = soldiers.Count - first;
            look = first + (look - first + step + choices) % choices;
            return true;
        }

        private const int PerRow = 6;
        private const float RowHeight = 48f;

        private static float Rows(int toggles) => Mathf.Ceil(toggles / (float)PerRow);

        /// <summary>
        /// A labelled row of toggles, one per catalog weapon (plus 「隨機」 when allowed), with
        /// the shields beside the label. A shield and a two-handed grip exclude each other:
        /// picking one swaps the other to the one-handed grip or drops the shield. A random pick
        /// draws its own shield, so the shield toggles hide. Returns true when something changed.
        /// </summary>
        private bool WeaponRow(float x, ref float y, float width, string label, ref int picked, ref int shield,
            bool allowRandom, ref bool random)
        {
            int count = weapons.Count;
            int start = Mathf.Clamp(picked, 0, count - 1);
            int startShield = weapons.Shield(shield) != null ? shield : 0;
            bool startRandom = allowRandom && random;
            picked = start;
            shield = startShield;
            random = startRandom;
            const float labelWidth = 84f;
            int shields = weapons.Shields.Count;
            bool pickShield = shields > 0 && !random;
            GUI.Label(new Rect(x, y - 4f, pickShield ? labelWidth : width, 24f), label, MenuStyle.Text);
            if (pickShield)
            {
                float each = (width - labelWidth) / (shields + 1);
                for (int i = 0; i <= shields; i++)
                {
                    string name = i == 0 ? "不拿盾" : weapons.Shield(i).DisplayName.TrimEnd('盾'); // narrow buttons
                    if (MenuStyle.Toggle(new Rect(x + labelWidth + i * each + 6f, y - 8f, each - 6f, 32f), name, i == shield) && i != shield)
                    {
                        shield = i;
                        WeaponDefinition current = weapons.Get(picked);
                        if (shield > 0 && current.IsTwoHanded && current.AlternateGrip != null && weapons.IndexOf(current.AlternateGrip) >= 0)
                        {
                            picked = weapons.IndexOf(current.AlternateGrip);
                        }
                    }
                }
            }

            y += 30f;
            int toggles = count + (allowRandom ? 1 : 0);
            int perRow = Mathf.Min(toggles, PerRow);
            float cell = (width - 10f * (perRow - 1)) / perRow;
            for (int i = 0; i < toggles; i++)
            {
                var rect = new Rect(x + i % perRow * (cell + 10f), y + i / perRow * RowHeight, cell, 40f);
                if (i == count)
                {
                    if (MenuStyle.Toggle(rect, "隨機", random))
                    {
                        random = true;
                    }

                    continue;
                }

                WeaponDefinition weapon = weapons.Get(i);
                if (MenuStyle.Toggle(rect, weapon.DisplayName, !random && i == picked) && (random || i != picked))
                {
                    picked = i;
                    random = false;
                    shield = weapon.IsTwoHanded ? 0 : shield;
                }
            }

            y += Rows(toggles) * RowHeight + 4f;
            return picked != start || shield != startShield || random != startRandom;
        }
    }
}
