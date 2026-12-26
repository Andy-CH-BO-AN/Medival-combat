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

    /// <summary>Where a duel is fought. The numbers are saved, so they never change.</summary>
    public enum DuelField
    {
        Colosseum = 0,
        Grassland = 1,
        VikingTown = 2,
        MedievalTown = 3,
        Fortress = 4,
    }

    /// <summary>Where the duel is fought, the opponent difficulty and both fighters' bodies, weapons and shields picked before a fight, remembered between runs.</summary>
    public static class DuelSettings
    {
        private const string PrefsKey = "settings.duel.difficulty", SkillsKey = "settings.duel.skills";
        private const string FieldKey = "settings.duel.field";
        private const string PlayerWeaponKey = "settings.duel.playerWeapon";
        private const string OpponentWeaponKey = "settings.duel.opponentWeapon";
        private const string PlayerShieldKey = "settings.duel.playerShield";
        private const string OpponentShieldKey = "settings.duel.opponentShield";
        private const string OpponentRandomKey = "settings.duel.opponentRandom";
        private const string PlayerLookKey = "settings.duel.playerLook";
        private const string OpponentLookKey = "settings.duel.opponentLook";
        private const string PlayerMountKey = "settings.duel.playerMount";
        private const string OpponentMountKey = "settings.duel.opponentMount";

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

        /// <summary>The number of the player's mount in the mount roster, 0 on foot.</summary>
        public static int PlayerMount
        {
            get => Mathf.Max(0, PlayerPrefs.GetInt(PlayerMountKey, 0));
            set => SaveInt(PlayerMountKey, value);
        }

        /// <summary>The number of the opponent's mount, 0 on foot.</summary>
        public static int OpponentMount
        {
            get => Mathf.Max(0, PlayerPrefs.GetInt(OpponentMountKey, 0));
            set => SaveInt(OpponentMountKey, value);
        }

        /// <summary>Someone rides: the duel then takes the whole of the field.</summary>
        public static bool AnyMounted => PlayerKit.Rides || PlayerKit.TheyRide;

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

        /// <summary>The fields to pick from, in the order they are listed.</summary>
        public static readonly DuelField[] Fields = { DuelField.Colosseum, DuelField.Grassland, DuelField.MedievalTown, DuelField.VikingTown, DuelField.Fortress };

        /// <summary>Where the duel is fought.</summary>
        public static DuelField Field
        {
            get
            {
                var saved = (DuelField)PlayerPrefs.GetInt(FieldKey, (int)DuelField.Colosseum);
                return System.Array.IndexOf(Fields, saved) >= 0 ? saved : DuelField.Colosseum;
            }
            set => SaveInt(FieldKey, (int)value);
        }

        /// <summary>In the arena too the player fights with the skills he has learnt on his jobs. His opponent has none.</summary>
        public static bool UseSkills
        {
            get => PlayerPrefs.GetInt(SkillsKey, 0) != 0;
            set => SaveInt(SkillsKey, value ? 1 : 0);
        }

        /// <summary>The scene of the duel on the field picked.</summary>
        public static string Scene => SceneOf(Field);

        public static string SceneOf(DuelField field) => field switch
        {
            DuelField.Grassland => GameScenes.FieldDuel,
            DuelField.MedievalTown => GameScenes.DuelTown,
            DuelField.VikingTown => GameScenes.DuelVikingTown,
            DuelField.Fortress => GameScenes.DuelFortress,
            _ => GameScenes.Duel,
        };

        /// <summary>Where the player trains: the grassland training ground, on foot or mounted.</summary>
        public static string TrainingScene => GameScenes.FieldTraining;

        public static string Label(DuelField field) => field switch
        {
            DuelField.Grassland => "草地",
            DuelField.MedievalTown => "中古城鎮",
            DuelField.VikingTown => "維京城鎮",
            DuelField.Fortress => "中古堡壘",
            _ => "競技場",
        };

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
