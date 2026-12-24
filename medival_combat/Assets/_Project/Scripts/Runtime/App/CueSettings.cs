using System;
using UnityEngine;

namespace MedievalCombat.App
{
    /// <summary>How a fight tells the player what goes on in it. The numbers are saved, so they never change.</summary>
    public enum CueStyle
    {
        /// <summary>By the fight itself: blades, wounds, breath and sound. No words, no bars.</summary>
        Body = 0,
        /// <summary>By a few small signs beside the crosshair, told apart by their shape. No words.</summary>
        Signs = 1,
        /// <summary>By words, numbers and bars.</summary>
        Words = 2,
    }

    /// <summary>Which of them the player has chosen, remembered between runs.</summary>
    public static class CueSettings
    {
        private const string StyleKey = "settings.combatCues";
        private static readonly int Count = Enum.GetValues(typeof(CueStyle)).Length;

        public static CueStyle Style
        {
            get => (CueStyle)Mathf.Clamp(PlayerPrefs.GetInt(StyleKey, (int)CueStyle.Body), 0, Count - 1);
            set
            {
                PlayerPrefs.SetInt(StyleKey, (int)value);
                PlayerPrefs.Save();
            }
        }

        public static bool Words => Style == CueStyle.Words;

        /// <summary>What it is called in the settings.</summary>
        public static string Label => Style switch
        {
            CueStyle.Words => "文字",
            CueStyle.Signs => "圖示",
            _ => "沉浸",
        };

        /// <summary>The next (+1) or the one before (−1), round and round.</summary>
        public static void Step(int way) => Style = (CueStyle)(((int)Style + way + Count) % Count);
    }
}
