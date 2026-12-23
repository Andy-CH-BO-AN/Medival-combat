using MedievalCombat.Environment;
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
            WeatherController weather = WeatherController.Active;
            bool hasWeather = weather != null;
            const float width = 420f;
            float panelHeight = hasWeather ? 520f : 396f;
            float x = (MenuStyle.Width - width) * 0.5f;
            float y = (MenuStyle.Height - panelHeight) * 0.5f + 20f;
            MenuStyle.Panel(new Rect(x - 30f, y - 20f, width + 60f, panelHeight));
            GUI.Label(new Rect(x, y, width, 60f), "暫停", MenuStyle.Title);
            if (!string.IsNullOrEmpty(hint))
            {
                GUI.Label(new Rect(x - 20f, y + 60f, width + 40f, 30f), hint, MenuStyle.Text);
            }

            float cursor = y + 98f;
            if (GUI.Button(new Rect(x, cursor, width, 52f), "繼續", MenuStyle.Button))
            {
                GamePause.Resume();
            }

            cursor += 64f;
            const float toggleGap = 8f;
            const float toggleH = 46f;
            float half = (width - toggleGap) * 0.5f;
            if (MenuStyle.Toggle(new Rect(x, cursor, half, toggleH), SoundSettings.Label, SoundSettings.Enabled))
            {
                SoundSettings.Enabled = !SoundSettings.Enabled;
            }

            if (MenuStyle.Toggle(new Rect(x + half + toggleGap, cursor, half, toggleH), EffectSettings.BloodLabel, EffectSettings.Blood))
            {
                EffectSettings.Blood = !EffectSettings.Blood;
            }

            cursor += toggleH + toggleGap;
            if (MenuStyle.Toggle(new Rect(x, cursor, half, toggleH), EffectSettings.MotionBlurLabel, EffectSettings.MotionBlur))
            {
                EffectSettings.MotionBlur = !EffectSettings.MotionBlur;
            }

            if (MenuStyle.Toggle(new Rect(x + half + toggleGap, cursor, half, toggleH), EffectSettings.DepthOfFieldLabel, EffectSettings.DepthOfField))
            {
                EffectSettings.DepthOfField = !EffectSettings.DepthOfField;
            }

            cursor += toggleH + 14f;
            if (hasWeather)
            {
                GUI.Label(new Rect(x, cursor, width, 26f), $"天氣：{WeatherSettings.Label(weather.Current)}", MenuStyle.Text);
                cursor += 28f;
                const int cols = 4;
                const float gap = 6f;
                const float cellH = 36f;
                float cellW = (width - gap * (cols - 1)) / cols;
                for (int i = 0; i < WeatherSettings.All.Length; i++)
                {
                    WeatherKind kind = WeatherSettings.All[i];
                    var rect = new Rect(x + (i % cols) * (cellW + gap), cursor + (i / cols) * (cellH + gap), cellW, cellH);
                    if (MenuStyle.Toggle(rect, WeatherSettings.Label(kind), weather.Current == kind))
                    {
                        WeatherSettings.Selected = kind;
                    }
                }

                cursor += 2f * (cellH + gap) + 10f;
            }

            if (GUI.Button(new Rect(x, cursor, width, 52f), "回主選單", MenuStyle.Button))
            {
                GameScenes.ToMainMenu();
            }
        }
    }
}
