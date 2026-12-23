using MedievalCombat.Environment;
using UnityEngine;

namespace MedievalCombat.App
{
    /// <summary>
    /// Esc (or the gamepad's Start) during play pauses: time stops and a short list opens:
    /// 繼續 (Esc again also resumes), the weather where there is any, 設定 and 回主選單. A mode can
    /// switch it off (e.g. the duel once it is decided, where Esc goes straight to the menu).
    /// </summary>
    public sealed class PauseMenu : MonoBehaviour
    {
        private const float Left = 90f, ListWidth = 700f, ShadeWidth = 1150f;

        private readonly MenuInput _input = new MenuInput();
        private MenuList _list;
        private SettingsPage _settings;
        private bool _inSettings;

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

        /// <summary>The list on show while paused: the menu's own or the settings'.</summary>
        public MenuList List => _inSettings ? _settings.List : _list;

        private void OnDisable()
        {
            if (GamePause.IsPaused)
            {
                GamePause.Reset();
            }
        }

        private void Update()
        {
            if (!_allowed)
            {
                return;
            }

            if (!GamePause.IsPaused)
            {
                if (MenuInput.PausePressed)
                {
                    Open();
                }

                return;
            }

            if (_list == null)
            {
                Build(); // paused by someone else
            }

            _input.Read();
            if (MenuInput.StartPressed || (!_inSettings && _input.Back))
            {
                GamePause.Resume();
            }
            else if (_inSettings)
            {
                _settings.Handle(_input);
            }
            else
            {
                _list.Handle(_input);
            }
        }

        private void Open()
        {
            Build();
            _input.Reset();
            GamePause.Pause();
        }

        private void Build()
        {
            _inSettings = false;
            _settings = new SettingsPage(() => _inSettings = false, studio: false);
            _list = new MenuList().Add(MenuRow.Do("繼續", GamePause.Resume));
            if (WeatherController.Active != null)
            {
                _list.Add(MenuRow.Choose("天氣", CurrentWeather, StepWeather, oneAtATime: true));
            }

            _list.Add(MenuRow.Do("設定", () => _inSettings = true))
                .Add(MenuRow.Do("回主選單", GameScenes.ToMainMenu, apart: true));
        }

        private static string CurrentWeather() =>
            WeatherController.Active != null ? WeatherSettings.Label(WeatherController.Active.Current) : string.Empty;

        private static void StepWeather(int way)
        {
            if (WeatherController.Active == null)
            {
                return;
            }

            int count = WeatherSettings.All.Length;
            int now = System.Array.IndexOf(WeatherSettings.All, WeatherController.Active.Current);
            WeatherSettings.Selected = WeatherSettings.All[((now + way) % count + count) % count];
        }

        private void OnGUI()
        {
            if (!GamePause.IsPaused || _list == null)
            {
                return;
            }

            GUI.depth = -10;
            MenuStyle.Fit();
            MenuStyle.ShadeLeft(ShadeWidth);
            float y = MenuStyle.Height * 0.3f;
            if (_inSettings)
            {
                _settings.Draw(Left, y, ListWidth);
                return;
            }

            MenuStyle.Word(new Rect(Left + 22f, y - 104f, ListWidth, 80f), "暫停", MenuStyle.Name);
            _list.Draw(Left, y, ListWidth);
        }
    }
}
