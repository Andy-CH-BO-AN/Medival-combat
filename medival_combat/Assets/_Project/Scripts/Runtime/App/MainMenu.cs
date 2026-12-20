using MedievalCombat.Combat;
using MedievalCombat.Modes;
using UnityEngine;
using UnityEngine.InputSystem;

namespace MedievalCombat.App
{
    /// <summary>
    /// Title screen: 1 vs 1 duel (with the opponent's difficulty and both fighters' weapons), the
    /// training ground, and quit.
    /// Drawn with IMGUI over a slowly turning camera.
    /// </summary>
    public sealed class MainMenu : MonoBehaviour
    {
        [Tooltip("Turns this transform (the camera rig) slowly for a living backdrop.")]
        [SerializeField] private Transform orbit;
        [SerializeField] private float orbitDegreesPerSecond = 3f;
        [Tooltip("Weapons to pick from for the duel.")]
        [SerializeField] private WeaponCatalog weapons;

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
            float w = Screen.width, h = Screen.height;
            const float panelWidth = 460f;
            float x = (w - panelWidth) * 0.5f;
            float y = h * 0.16f;

            bool pickWeapons = weapons != null && weapons.Count > 1;
            MenuStyle.Panel(new Rect(x - 30f, y - 20f, panelWidth + 60f, pickWeapons ? 740f : 560f));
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

            if (pickWeapons)
            {
                y += 50f;
                int mine = WeaponRow(x, ref y, panelWidth, "你的武器", DuelSettings.PlayerWeapon);
                if (mine != DuelSettings.PlayerWeapon)
                {
                    DuelSettings.PlayerWeapon = mine;
                }

                int theirs = WeaponRow(x, ref y, panelWidth, "對手武器", DuelSettings.OpponentWeapon);
                if (theirs != DuelSettings.OpponentWeapon)
                {
                    DuelSettings.OpponentWeapon = theirs;
                }
                y -= 30f;
            }

            y += 64f;
            if (GUI.Button(new Rect(x, y, panelWidth, 56f), "訓練場", MenuStyle.Button))
            {
                GameScenes.Load(GameScenes.Training);
            }

            y += 66f;
            if (GUI.Button(new Rect(x, y, panelWidth, 56f), "離開", MenuStyle.Button))
            {
                GameScenes.Quit();
            }

            y += 76f;
            GUI.Label(new Rect(x - 20f, y, panelWidth + 40f, 50f),
                "滑鼠移動選方向、左鍵揮砍、右鍵格擋（剛好擋下是 parry）\nQ 刺擊、F 換握法、滾輪換武器、Esc 暫停", MenuStyle.Text);
        }

        /// <summary>A labelled row of toggles, one per catalog weapon; returns the picked index.</summary>
        private int WeaponRow(float x, ref float y, float width, string label, int picked)
        {
            int count = weapons.Count;
            picked = Mathf.Clamp(picked, 0, count - 1);
            GUI.Label(new Rect(x, y, width, 24f), label, MenuStyle.Text);
            y += 28f;
            float cell = (width - 10f * (count - 1)) / count;
            for (int i = 0; i < count; i++)
            {
                WeaponDefinition weapon = weapons.Get(i);
                if (MenuStyle.Toggle(new Rect(x + i * (cell + 10f), y, cell, 40f), weapon.DisplayName, i == picked) && i != picked)
                {
                    picked = i;
                }
            }

            y += 52f;
            return picked;
        }
    }
}
