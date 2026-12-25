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
            HardcoreKey = "settings.battle.hardcore", AttackersKey = "settings.siege.attackers", DefendersKey = "settings.siege.defenders",
            CiviliansKey = "settings.siege.civilians", AttackKey = "settings.siege.attack";

        /// <summary>Men on each side, you among them.</summary>
        public static readonly int[] Sizes = { 5, 10, 25, 50, 100 };
        /// <summary>More than this a side may not run smoothly.</summary>
        public const int SmoothUpTo = 25;
        /// <summary>The storming of the fortress: men on each side, you among them, and those who live there.</summary>
        public static readonly int[] AttackerNumbers = { 25, 50, 100, 150, 230, 300 }, DefenderNumbers = { 10, 25, 50, 100, 150 }, CivilianNumbers = { 10, 20, 30, 50 };
        /// <summary>None, few, some, many.</summary>
        public const int MostShare = 3;
        /// <summary>There is room for no more riders than this a side in the colosseum.</summary>
        private const int ColosseumRiders = 5;

        public static readonly TroopKind[] Kinds = { TroopKind.Sword, TroopKind.Spear, TroopKind.Bow, TroopKind.Rider };

        /// <summary>The fields to pick from: those of the duel.</summary>
        public static DuelField[] Fields => DuelSettings.Fields;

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
            get => OneOf(Sizes, SizeKey, 10);
            set => Save(SizeKey, value);
        }

        /// <summary>Here one side storms a fortress and the other holds it.</summary>
        public static bool IsSiege(DuelField field) => field == DuelField.Fortress;

        public static int Attackers
        {
            get => OneOf(AttackerNumbers, AttackersKey, 230);
            set => Save(AttackersKey, value);
        }

        public static int Defenders
        {
            get => OneOf(DefenderNumbers, DefendersKey, 100);
            set => Save(DefendersKey, value);
        }

        public static int Civilians
        {
            get => OneOf(CivilianNumbers, CiviliansKey, 30);
            set => Save(CiviliansKey, value);
        }

        /// <summary>You are one of those who storm the fortress, not of those who hold it.</summary>
        public static bool PlayerAttacks
        {
            get => PlayerPrefs.GetInt(AttackKey, 0) != 0;
            set => Save(AttackKey, value ? 1 : 0);
        }

        private static int OneOf(int[] all, string key, int otherwise)
        {
            int saved = PlayerPrefs.GetInt(key, otherwise);
            return Array.IndexOf(all, saved) >= 0 ? saved : otherwise;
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

        /// <summary>Riders a side on this field at most.</summary>
        public static int MostRiders(DuelField field) => field switch
        {
            DuelField.Colosseum => ColosseumRiders,
            DuelField.Fortress => 0, // nobody rides up a wall or through a gate that is shut
            _ => int.MaxValue,
        };

        /// <summary>The towns and the fortress are fought in as they are walked about in: without the ring of the duel.</summary>
        public static string SceneOf(DuelField field) => field switch
        {
            DuelField.Colosseum => GameScenes.Duel,
            DuelField.MedievalTown => GameScenes.TownExplore,
            DuelField.VikingTown => GameScenes.ExploreVikingTown,
            DuelField.Fortress => GameScenes.ExploreFortress,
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
