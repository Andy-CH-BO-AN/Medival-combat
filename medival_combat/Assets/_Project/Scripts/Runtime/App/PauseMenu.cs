using UnityEngine;
using UnityEngine.InputSystem;

namespace MedievalCombat.App
{
    /// <summary>
    /// Esc during play pauses: time stops, the cursor is freed, and a panel offers
    /// 繼續 (Esc again also resumes), the sound, blood, motion blur and depth of field switches and 回主選單. A mode can switch it off (e.g. the duel
    /// once it is decided, where Esc goes straight to the menu).
    /// </summary>
    public sealed class PauseMenu : MonoBehaviour
    {
        [Tooltip("Extra line under the title, e.g. the controls.")]
        [SerializeField, TextArea] private string hint = "";

        /// <summary>When false Esc does nothing here (and an open pause is closed).</summary>
        public bool Allowed
        {
            get => _allowed;
            set
            {
                _allowed = value;
                if (!value && GamePause.IsPaused)
                {
                    GamePause.Reset();
                }
            }
        }

        private bool _allowed = true;

        private void OnDisable()
        {
            if (GamePause.IsPaused)
            {
                GamePause.Reset();
            }
        }

        private void Update()
        {
            Keyboard keyboard = Keyboard.current;
            if (!_allowed || keyboard == null || !keyboard.escapeKey.wasPressedThisFrame)
            {
                return;
            }

            if (GamePause.IsPaused)
            {
                GamePause.Resume();
            }
            else
            {
                GamePause.Pause();
            }
        }

        private void OnGUI()
        {
            if (!GamePause.IsPaused)
            {
                return;
            }

            GUI.depth = -10;
            MenuStyle.Fit();
            MenuStyle.Shade(0.45f);
            const float width = 380f;
            float x = (MenuStyle.Width - width) * 0.5f;
            float y = MenuStyle.Height * 0.3f;
            MenuStyle.Panel(new Rect(x - 30f, y - 20f, width + 60f, 580f));
            GUI.Label(new Rect(x, y, width, 60f), "暫停", MenuStyle.Title);
            if (!string.IsNullOrEmpty(hint))
            {
                GUI.Label(new Rect(x - 20f, y + 60f, width + 40f, 30f), hint, MenuStyle.Text);
            }

            if (GUI.Button(new Rect(x, y + 100f, width, 56f), "繼續", MenuStyle.Button))
            {
                GamePause.Resume();
            }

            if (GUI.Button(new Rect(x, y + 170f, width, 56f), SoundSettings.Label, MenuStyle.Button))
            {
                SoundSettings.Enabled = !SoundSettings.Enabled;
            }

            if (GUI.Button(new Rect(x, y + 240f, width, 56f), EffectSettings.BloodLabel, MenuStyle.Button))
            {
                EffectSettings.Blood = !EffectSettings.Blood;
            }

            if (GUI.Button(new Rect(x, y + 310f, width, 56f), EffectSettings.MotionBlurLabel, MenuStyle.Button))
            {
                EffectSettings.MotionBlur = !EffectSettings.MotionBlur;
            }

            if (GUI.Button(new Rect(x, y + 380f, width, 56f), EffectSettings.DepthOfFieldLabel, MenuStyle.Button))
            {
                EffectSettings.DepthOfField = !EffectSettings.DepthOfField;
            }

            if (GUI.Button(new Rect(x, y + 450f, width, 56f), "回主選單", MenuStyle.Button))
            {
                GameScenes.ToMainMenu();
            }
        }
    }
}
