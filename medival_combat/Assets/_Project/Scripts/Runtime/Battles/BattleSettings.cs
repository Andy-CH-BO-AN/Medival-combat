using System;
using MedievalCombat.App;
using MedievalCombat.Modes;
using UnityEngine;

namespace MedievalCombat.Battles
{
    /// <summary>What a man is armed as. The numbers are saved, so they never change.</summary>
    public enum TroopKind
    {
        Sword = 0,
        Spear = 1,
        Bow = 2,
        Rider = 3,
    }

    /// <summary>What was picked for the last battle: where, how many a side and of what. Difficulty and weather are those of the duel.</summary>
    public static class BattleSettings
    {
        private const string FieldKey = "settings.battle.field", SizeKey = "settings.battle.size", ShareKey = "settings.battle.share.",
            HardcoreKey = "settings.battle.hardcore";

        /// <summary>Men on each side, you among them.</summary>
        public static readonly int[] Sizes = { 5, 10, 25, 50, 100 };
        /// <summary>More than this a side may not run smoothly.</summary>
        public const int SmoothUpTo = 25;
        /// <summary>None, few, some, many.</summary>
        public const int MostShare = 3;
        /// <summary>There is room for no more riders than this a side in the colosseum.</summary>
        private const int ColosseumRiders = 5;

        public static readonly TroopKind[] Kinds = { TroopKind.Sword, TroopKind.Spear, TroopKind.Bow, TroopKind.Rider };

        /// <summary>The fields to pick from: those of the duel, without the fortress, where no army has a place to draw up yet.</summary>
        public static readonly DuelField[] Fields = Array.FindAll(DuelSettings.Fields, field => field != DuelField.Fortress);

        public static DuelField Field
        {
            get
            {
                var saved = (DuelField)PlayerPrefs.GetInt(FieldKey, (int)DuelField.Grassland);
                return Array.IndexOf(Fields, saved) >= 0 ? saved : DuelField.Grassland;
            }
            set => Save(FieldKey, (int)value);
        }

        public static int Size
        {
            get
            {
                int saved = PlayerPrefs.GetInt(SizeKey, 10);
                return Array.IndexOf(Sizes, saved) >= 0 ? saved : 10;
            }
            set => Save(SizeKey, value);
        }

        /// <summary>How much of an army this kind is, 0 to <see cref="MostShare"/>, against the other kinds.</summary>
        public static int Share(TroopKind kind) =>
            Mathf.Clamp(PlayerPrefs.GetInt(ShareKey + (int)kind, kind == TroopKind.Sword ? 2 : 1), 0, MostShare);

        public static void SetShare(TroopKind kind, int share) => Save(ShareKey + (int)kind, Mathf.Clamp(share, 0, MostShare));

        /// <summary>Nothing tells friend from foe but looking at them: <see cref="AllegianceLight"/> is off.</summary>
        public static bool Hardcore
        {
            get => PlayerPrefs.GetInt(HardcoreKey, 0) != 0;
            set => Save(HardcoreKey, value ? 1 : 0);
        }

        /// <summary>Riders a side on this field at most. Nobody rides in the towns.</summary>
        public static int MostRiders(DuelField field) => field switch
        {
            DuelField.Grassland => int.MaxValue,
            DuelField.Colosseum => ColosseumRiders,
            _ => 0,
        };

        /// <summary>The towns are fought in as they are walked about in: without the ring of the duel.</summary>
        public static string SceneOf(DuelField field) => field switch
        {
            DuelField.Colosseum => GameScenes.Duel,
            DuelField.MedievalTown => GameScenes.TownExplore,
            DuelField.VikingTown => GameScenes.ExploreVikingTown,
            _ => GameScenes.FieldDuel,
        };

        public static string Label(TroopKind kind) => kind switch
        {
            TroopKind.Spear => "長矛",
            TroopKind.Bow => "弓",
            TroopKind.Rider => "騎兵",
            _ => "劍盾",
        };

        public static string ShareLabel(int share) => share switch
        {
            0 => "不要",
            1 => "少",
            2 => "普通",
            _ => "多",
        };

        private static void Save(string key, int value)
        {
            PlayerPrefs.SetInt(key, value);
            PlayerPrefs.Save();
        }
    }
}
