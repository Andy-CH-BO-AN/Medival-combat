using System;
using MedievalCombat.AI;
using MedievalCombat.App;
using UnityEngine;

namespace MedievalCombat.Modes
{
    public enum DuelDifficulty
    {
        Easy = 0,
        Normal = 1,
        Hard = 2,
    }

    /// <summary>Where a duel is fought. The numbers are saved, so they never change (1 is kept for the grassland).</summary>
    public enum DuelField
    {
        Colosseum = 0,
        VikingTown = 2,
    }

    /// <summary>The field, the opponent difficulty and both fighters' bodies, weapons and shields picked in the main menu, remembered between runs.</summary>
    public static class DuelSettings
    {
        private const string PrefsKey = "settings.duel.difficulty";
        private const string FieldKey = "settings.duel.field";
        private const string PlayerWeaponKey = "settings.duel.playerWeapon";
        private const string OpponentWeaponKey = "settings.duel.opponentWeapon";
        private const string PlayerShieldKey = "settings.duel.playerShield";
        private const string OpponentShieldKey = "settings.duel.opponentShield";
        private const string OpponentRandomKey = "settings.duel.opponentRandom";
        private const string PlayerLookKey = "settings.duel.playerLook";
        private const string OpponentLookKey = "settings.duel.opponentLook";

        /// <summary>Index into the weapon catalog of the player's weapon.</summary>
        public static int PlayerWeapon
        {
            get => Mathf.Max(0, PlayerPrefs.GetInt(PlayerWeaponKey, 0));
            set => SaveInt(PlayerWeaponKey, value);
        }

        /// <summary>Index into the weapon catalog of the opponent's weapon.</summary>
        public static int OpponentWeapon
        {
            get => Mathf.Max(0, PlayerPrefs.GetInt(OpponentWeaponKey, 0));
            set => SaveInt(OpponentWeaponKey, value);
        }

        /// <summary>The number of the catalog's shield the player carries, 0 for none (a two-handed pick is then held in one hand).</summary>
        public static int PlayerShield
        {
            get => Mathf.Max(0, PlayerPrefs.GetInt(PlayerShieldKey, 0));
            set => SaveInt(PlayerShieldKey, value);
        }

        /// <summary>The number of the catalog's shield the opponent carries, 0 for none.</summary>
        public static int OpponentShield
        {
            get => Mathf.Max(0, PlayerPrefs.GetInt(OpponentShieldKey, 0));
            set => SaveInt(OpponentShieldKey, value);
        }

        /// <summary>The opponent draws a random weapon (and maybe a shield) each match.</summary>
        public static bool OpponentRandom
        {
            get => PlayerPrefs.GetInt(OpponentRandomKey, 0) != 0;
            set => SaveInt(OpponentRandomKey, value ? 1 : 0);
        }

        /// <summary>Index into the soldier roster of the player's body.</summary>
        public static int PlayerLook
        {
            get => Mathf.Max(0, PlayerPrefs.GetInt(PlayerLookKey, 0));
            set => SaveInt(PlayerLookKey, value);
        }

        /// <summary>Index into the soldier roster of the opponent's body, −1 for a random one each match.</summary>
        public static int OpponentLook
        {
            get => Mathf.Max(0, PlayerPrefs.GetInt(OpponentLookKey, 0)) - 1;
            set => SaveInt(OpponentLookKey, value + 1);
        }

        private static void SaveInt(string key, int value)
        {
            PlayerPrefs.SetInt(key, Mathf.Max(0, value));
            PlayerPrefs.Save();
        }

        public static DuelDifficulty Difficulty
        {
            get => (DuelDifficulty)Mathf.Clamp(PlayerPrefs.GetInt(PrefsKey, (int)DuelDifficulty.Normal), 0, 2);
            set
            {
                PlayerPrefs.SetInt(PrefsKey, (int)value);
                PlayerPrefs.Save();
            }
        }

        /// <summary>The fields to pick from, in the menu's order.</summary>
        public static readonly DuelField[] Fields = { DuelField.Colosseum, DuelField.VikingTown };

        public static DuelField Field
        {
            get
            {
                var saved = (DuelField)PlayerPrefs.GetInt(FieldKey, 0);
                return Array.IndexOf(Fields, saved) >= 0 ? saved : DuelField.Colosseum;
            }
            set => SaveInt(FieldKey, (int)value);
        }

        public static string Scene(DuelField field) => field == DuelField.VikingTown ? GameScenes.DuelVikingTown : GameScenes.Duel;

        public static string Label(DuelField field) => field == DuelField.VikingTown ? "維京城鎮" : "競技場";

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
