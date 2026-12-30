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

    /// <summary>What was picked for the last battle: where, and for each side how many and of what. Difficulty and weather are those of the duel.</summary>
    public static class BattleSettings
    {
        private const string FieldKey = "settings.battle.field", SizeKey = "settings.battle.size", ShareKey = "settings.battle.share.",
            TheirSizeKey = "settings.battle.theirs.size", TheirShareKey = "settings.battle.theirs.share.",
            HardcoreKey = "settings.battle.hardcore", AttackersKey = "settings.siege.attackers", DefendersKey = "settings.siege.defenders",
            CiviliansKey = "settings.siege.civilians", AttackKey = "settings.siege.attack";

        /// <summary>Men on a side, on yours you among them.</summary>
        public static readonly int[] Sizes = { 5, 10, 25, 50, 100 };
        /// <summary>More than this a side may not run smoothly.</summary>
        public const int SmoothUpTo = 25;
        /// <summary>The storming of the fortress: men on each side, you among them, and those who live there.</summary>
        public static readonly int[] AttackerNumbers = { 25, 50, 100, 150, 230, 300 }, DefenderNumbers = { 10, 25, 50, 100, 150 }, CivilianNumbers = { 10, 20, 30, 50 };
        /// <summary>The siege as it is meant to be: what is picked in the menu until something else is, and what the jobs are. So many storm every place there is.</summary>
        public const int FullAttackers = 230, FullDefenders = 100, FullCivilians = 30;
        /// <summary>So many of the knights before the door of the keep come over and above those who hold the fortress, and at most so many more out of their number.</summary>
        private const int ExtraKnights = 10, MostFromGarrison = 10;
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

        /// <summary>How many men this side has. The enemy has as many as you, and of the same kinds, until anything is picked for him.</summary>
        public static int Size(bool mine) => mine || !TheirsArePicked ? OneOf(Sizes, SizeKey, 10) : OneOf(Sizes, TheirSizeKey, 10);

        public static void SetSize(bool mine, int men)
        {
            PickTheirsToo(mine);
            Save(mine ? SizeKey : TheirSizeKey, men);
        }

        /// <summary>The enemy's army is picked by itself, and no longer goes by yours.</summary>
        public static bool TheirsArePicked => PlayerPrefs.HasKey(TheirSizeKey);

        /// <summary>The enemy has the same army as you again, whatever you pick.</summary>
        public static void MatchTheirsToMine()
        {
            PlayerPrefs.DeleteKey(TheirSizeKey);
            foreach (TroopKind kind in Kinds)
            {
                PlayerPrefs.DeleteKey(TheirShareKey + (int)kind);
            }

            PlayerPrefs.Save();
        }

        /// <summary>From the first thing picked for the enemy on, nothing picked for you changes his army.</summary>
        private static void PickTheirsToo(bool mine)
        {
            if (mine || TheirsArePicked)
            {
                return;
            }

            foreach (TroopKind kind in Kinds)
            {
                PlayerPrefs.SetInt(TheirShareKey + (int)kind, Share(true, kind));
            }

            PlayerPrefs.SetInt(TheirSizeKey, Size(true));
        }

        /// <summary>Here one side storms a fortress and the other holds it.</summary>
        public static bool IsSiege(DuelField field) => field == DuelField.Fortress;

        public static int Attackers
        {
            get => OneOf(AttackerNumbers, AttackersKey, FullAttackers);
            set => Save(AttackersKey, value);
        }

        public static int Defenders
        {
            get => OneOf(DefenderNumbers, DefendersKey, FullDefenders);
            set => Save(DefendersKey, value);
        }

        public static int Civilians
        {
            get => OneOf(CivilianNumbers, CiviliansKey, FullCivilians);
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

        /// <summary>How much of this side's army this kind is, 0 to <see cref="MostShare"/>, against the other kinds.</summary>
        public static int Share(bool mine, TroopKind kind) =>
            Mathf.Clamp(PlayerPrefs.GetInt((mine || !TheirsArePicked ? ShareKey : TheirShareKey) + (int)kind, kind == TroopKind.Sword ? 2 : 1), 0, MostShare);

        public static void SetShare(bool mine, TroopKind kind, int share)
        {
            PickTheirsToo(mine);
            Save((mine ? ShareKey : TheirShareKey) + (int)kind, Mathf.Clamp(share, 0, MostShare));
        }

        /// <summary>All the shares of this side as they count on this field: where nobody rides there are no riders, or they would come as swordsmen nobody asked for.</summary>
        public static int[] Shares(bool mine, DuelField field)
        {
            var shares = new int[Kinds.Length];
            foreach (TroopKind kind in Kinds)
            {
                shares[(int)kind] = kind == TroopKind.Rider && MostRiders(field) == 0 ? 0 : Share(mine, kind);
            }

            return shares;
        }

        /// <summary>The knights before the door of the keep, when so many hold the fortress: every tenth of those is one.</summary>
        public static int KeepGuards(int defenders) => ExtraKnights + Mathf.Min(MostFromGarrison, defenders / 10);

        /// <summary>So many of these knights are counted among those who hold the fortress.</summary>
        public static int FromGarrison(int keepGuards) => Mathf.Max(0, keepGuards - ExtraKnights);

        /// <summary>How many men this side has on this field.</summary>
        public static int Men(bool mine, DuelField field) => !IsSiege(field) ? Size(mine) : mine == PlayerAttacks ? Attackers : Defenders;

        /// <summary>Nothing tells friend from foe but looking at them: <see cref="AllegianceLight"/> is off.</summary>
        public static bool Hardcore
        {
            get => PlayerPrefs.GetInt(HardcoreKey, 0) != 0;
            set => Save(HardcoreKey, value ? 1 : 0);
        }

        /// <summary>Riders a side on this field at most. Where the fortress is stormed everybody is on foot.</summary>
        public static int MostRiders(DuelField field) => field switch
        {
            DuelField.Colosseum => ColosseumRiders,
            DuelField.Fortress => 0,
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

        /// <summary>In one word, where several stand in a row.</summary>
        public static string ShortLabel(TroopKind kind) => kind switch
        {
            TroopKind.Spear => "矛",
            TroopKind.Bow => "弓",
            TroopKind.Rider => "騎",
            _ => "劍",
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
