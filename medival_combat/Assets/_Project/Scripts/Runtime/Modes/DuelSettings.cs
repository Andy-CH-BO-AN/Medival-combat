using MedievalCombat.AI;
using UnityEngine;

namespace MedievalCombat.Modes
{
    public enum DuelDifficulty
    {
        Easy = 0,
        Normal = 1,
        Hard = 2,
    }

    /// <summary>The opponent difficulty picked in the main menu, remembered between runs.</summary>
    public static class DuelSettings
    {
        private const string PrefsKey = "settings.duel.difficulty";

        public static DuelDifficulty Difficulty
        {
            get => (DuelDifficulty)Mathf.Clamp(PlayerPrefs.GetInt(PrefsKey, (int)DuelDifficulty.Normal), 0, 2);
            set
            {
                PlayerPrefs.SetInt(PrefsKey, (int)value);
                PlayerPrefs.Save();
            }
        }

        public static DuelistProfile Profile(DuelDifficulty difficulty) => difficulty switch
        {
            DuelDifficulty.Easy => DuelistProfile.Easy,
            DuelDifficulty.Hard => DuelistProfile.Hard,
            _ => DuelistProfile.Normal,
        };

        public static string Label(DuelDifficulty difficulty) => difficulty switch
        {
            DuelDifficulty.Easy => "簡單",
            DuelDifficulty.Hard => "困難",
            _ => "普通",
        };
    }
}
