using System;
using MedievalCombat.Environment;
using UnityEngine;

namespace MedievalCombat.App
{
    /// <summary>
    /// Esc (or the gamepad's Start) during play pauses: time stops and a short list opens:
    /// 繼續 (Esc again also resumes), the weather where there is any, 設定 and a way out: back to
    /// the arena the game starts in, or, there, out of the game (<see cref="LeaveBy"/>). A mode can
    /// switch it off (e.g. the duel once it is decided).
    /// </summary>
    public sealed class PauseMenu : MonoBehaviour
    {
        private const float Left = 90f, ListWidth = 700f, ShadeWidth = 1150f;

        private readonly MenuInput _input = new MenuInput();
        private MenuList _list;
        private SettingsPage _settings;
        private bool _inSettings;
        private string _leave = "回到場上";
        private Action _onLeave = GameScenes.ToMainMenu;
        private Func<string> _warns;
        /// <summary>What leaving now would mean, and whether he wants it all the same; null: not asked.</summary>
        private MenuList _sure;
        private string _warning;
        private bool _studio;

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
        public MenuList List => _inSettings ? _settings.List : _sure ?? _list;

        /// <summary>
        /// What the last row says and does, and whether the settings offer the animation studio
        /// (where leaving loses nothing).
        /// </summary>
        /// <param name="warns">What leaving at this moment would mean: he is told, and asked once more. Null: he goes at once.</param>
        public void LeaveBy(string label, Action leave, bool studio, Func<string> warns = null)
        {
            _warns = warns;
            _leave = label;
            _onLeave = leave;
            _studio = studio;
        }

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
                if (MenuInput.PausePressed && MenuInput.Free)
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
            if (MenuInput.StartPressed || (!_inSettings && _sure == null && _input.Back))
            {
                Resume();
            }
            else if (_sure != null && _input.Back)
            {
                _sure = null;
            }
            else if (_inSettings)
            {
                _settings.Handle(_input);
            }
            else
            {
                List.Handle(_input);
            }
        }

        private static void Resume()
        {
            MenuInput.Take();
            GamePause.Resume();
        }

        private void Open()
        {
            MenuInput.Take();
            Build();
            _input.Reset();
            GamePause.Pause();
        }

        private void Build()
        {
            _inSettings = false;
            _sure = null;
            _settings = new SettingsPage(() => _inSettings = false, _studio);
            _list = new MenuList().Add(MenuRow.Do("繼續", Resume));
            if (WeatherController.Active != null)
            {
                _list.Add(MenuRow.Choose("天氣", CurrentWeather, StepWeather, oneAtATime: true));
            }

            _list.Add(MenuRow.Do("設定", () => _inSettings = true))
                .Add(MenuRow.Do(_leave, Leave, apart: true));
        }

        private void Leave()
        {
            if (_warns == null)
            {
                _onLeave();
                return;
            }

            _warning = _warns();
            _sure = new MenuList().Add(MenuRow.Do("留下來", () => _sure = null)).Add(MenuRow.Do("離開", _onLeave));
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
            int now = Array.IndexOf(WeatherSettings.All, WeatherController.Active.Current);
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
            if (_sure != null)
            {
                MenuPage.Draw("現在就走？", new[] { _warning }, null, _sure);
                return;
            }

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
