using System;
using System.Collections.Generic;
using MedievalCombat.Combat;

namespace MedievalCombat.Career
{
    /// <summary>What a sellsword gets better at by doing it. The numbers are those in the save file: they never change.</summary>
    public enum Skill
    {
        OneHanded = 0,
        TwoHanded = 1,
        Bow = 2,
        Shield = 3,
        Riding = 4,
    }

    /// <summary>
    /// Levels of the skills and what they are good for. Small on purpose: a duel is won by the player, and neither the
    /// moment for a parry nor what a blow to the head does ever changes.
    /// </summary>
    public static class Skills
    {
        public const int Count = 5, Highest = 10;
        /// <summary>Levels at which something more is learnt.</summary>
        public const int First = 5, Second = 10;

        /// <summary>One point is one hit point taken from an enemy; a blow caught on the shield is worth this many.</summary>
        public const int PerBlock = 25;

        /// <summary>In all, from the beginning, up to this level.</summary>
        public static int PointsFor(int level) => 100 * (level - 1) * (level - 1);

        public static int LevelAt(int points)
        {
            int level = 1;
            while (level < Highest && points >= PointsFor(level + 1))
            {
                level++;
            }

            return level;
        }

        public static string Name(Skill skill) => skill switch
        {
            Skill.OneHanded => "單手",
            Skill.TwoHanded => "雙手",
            Skill.Bow => "弓",
            Skill.Shield => "盾",
            _ => "騎馬",
        };

        /// <summary>What the levels up to this one have brought, in one line.</summary>
        public static string Effect(Skill skill, int level)
        {
            int up = level - 1;
            (string steady, string first, string second) = skill switch
            {
                Skill.OneHanded => ($"傷害 +{up}%", "假動作省力", "踢擊省力"),
                Skill.TwoHanded => ($"傷害 +{up}%", "格擋省力", "被破防時恢復較快"),
                Skill.Bow => ($"傷害 +{up}%，手穩 {up * 3}%", "拉滿後撐更久", "拉弓時走得較快"),
                Skill.Shield => ($"舉盾省力 {up * 1.5f:0.#}%", "盾擊省力", "被破防時恢復較快"),
                _ => ($"馬上傷害 +{up}%", "起跑較快", "全速較快"),
            };
            var words = new List<string> { steady };
            words.Add(level >= First ? first : $"{First} 級：{first}");
            words.Add(level >= Second ? second : $"{Second} 級：{second}");
            return string.Join("・", words);
        }

        /// <summary>Which skill a blow with this weapon belongs to; null for none.</summary>
        public static Skill? Of(WeaponDefinition weapon, AttackKind kind) => kind switch
        {
            AttackKind.Bash => Skill.Shield,
            AttackKind.Lance or AttackKind.Trample => Skill.Riding,
            AttackKind.Kick or AttackKind.Fall => null,
            _ => weapon == null ? null : weapon.IsBow ? Skill.Bow : weapon.IsTwoHanded ? Skill.TwoHanded : Skill.OneHanded,
        };

        /// <param name="level">The level of each skill.</param>
        public static Practice At(Func<Skill, int> level)
        {
            int one = level(Skill.OneHanded), two = level(Skill.TwoHanded), bow = level(Skill.Bow), shield = level(Skill.Shield), riding = level(Skill.Riding);
            return new Practice
            {
                OneHanded = 1f + 0.01f * (one - 1),
                TwoHanded = 1f + 0.01f * (two - 1),
                Bow = 1f + 0.01f * (bow - 1),
                Riding = 1f + 0.01f * (riding - 1),
                ShieldCost = 1f - 0.015f * (shield - 1),
                Sway = 1f - 0.03f * (bow - 1),
                FeintCost = one >= First ? 0.75f : 1f,
                KickCost = one >= Second ? 0.75f : 1f,
                ParryCost = two >= First ? 0.85f : 1f,
                HoldCost = bow >= First ? 0.7f : 1f,
                DrawnWalk = bow >= Second ? 1.2f : 1f,
                BashCost = shield >= First ? 0.75f : 1f,
                GuardBreak = shield >= Second || two >= Second ? 0.8f : 1f,
                Spur = riding >= First ? 1.15f : 1f,
                TopSpeed = riding >= Second ? 1.05f : 1f,
            };
        }
    }
}
