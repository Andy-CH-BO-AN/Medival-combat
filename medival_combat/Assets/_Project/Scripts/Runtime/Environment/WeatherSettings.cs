using System;
using UnityEngine;

namespace MedievalCombat.Environment
{
    /// <summary>
    /// The weather chosen in the menus, remembered between runs in PlayerPrefs. When <see cref="Random"/>
    /// is enabled, each match or training session rolls one of the seven presets via <see cref="Resolve"/>.
    /// </summary>
    public static class WeatherSettings
    {
        private const string WeatherKey = "settings.weather.kind";
        private const string RandomKey = "settings.weather.random";

        public static readonly WeatherKind[] All =
        {
            WeatherKind.Clear,
            WeatherKind.Cloudy,
            WeatherKind.Rain,
            WeatherKind.Snow,
            WeatherKind.Dusk,
            WeatherKind.Dawn,
            WeatherKind.Night,
        };

        /// <summary>Raised whenever the chosen weather or random mode changes.</summary>
        public static event Action<WeatherKind> Changed;

        public static WeatherKind Selected
        {
            get => (WeatherKind)Mathf.Clamp(PlayerPrefs.GetInt(WeatherKey, (int)WeatherKind.Clear), 0, All.Length - 1);
            set
            {
                WeatherKind clamped = (WeatherKind)Mathf.Clamp((int)value, 0, All.Length - 1);
                PlayerPrefs.SetInt(WeatherKey, (int)clamped);
                PlayerPrefs.SetInt(RandomKey, 0);
                PlayerPrefs.Save();
                Changed?.Invoke(clamped);
            }
        }

        public static bool Random
        {
            get => PlayerPrefs.GetInt(RandomKey, 0) != 0;
            set
            {
                PlayerPrefs.SetInt(RandomKey, value ? 1 : 0);
                PlayerPrefs.Save();
                Changed?.Invoke(Resolve());
            }
        }

        /// <summary>Returns the concrete weather for a match: either <see cref="Selected"/> or a random preset.</summary>
        public static WeatherKind Resolve(System.Random rng = null)
        {
            if (!Random)
            {
                return Selected;
            }

            int index = rng != null ? rng.Next(All.Length) : UnityEngine.Random.Range(0, All.Length);
            return All[index];
        }

        public static string Label(WeatherKind weather) => weather switch
        {
            WeatherKind.Cloudy => "多雲",
            WeatherKind.Rain => "下雨",
            WeatherKind.Snow => "下雪",
            WeatherKind.Dusk => "黃昏",
            WeatherKind.Dawn => "黎明",
            WeatherKind.Night => "晚上",
            _ => "晴朗",
        };
    }
}
