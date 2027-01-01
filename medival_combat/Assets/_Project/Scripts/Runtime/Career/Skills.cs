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
    /// Levels of the skills and what they are good for. At the top he hits and lasts some two and a half times as much as
    /// a common soldier, enough for three to five of them at once. Neither the moment for a parry nor what a blow to a
    /// bare head does ever changes.
    /// </summary>
    public static class Skills
    {
        public const int Count = 5, Highest = 30;
        /// <summary>Levels at which something more is learnt.</summary>
        public const int First = 5, Second = 10, Unshaken = 20;

        /// <summary>One point is one hit point taken from an enemy; a blow caught on the shield is worth this many.</summary>
        public const int PerBlock = 25;

        /// <summary>In all, from the beginning, up to this level.</summary>
        public static int PointsFor(int level) => 30 * (level - 1) * (level - 1);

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

        /// <summary>His body has no practice of its own: it is as good as the best of his skills.</summary>
        /// <param name="level">The level of each skill.</param>
        public static int Body(Func<Skill, int> level)
        {
            int best = 1;
            for (int i = 0; i < Count; i++)
            {
                best = Math.Max(best, level((Skill)i));
            }

            return best;
        }

        /// <summary>What the body has become at this level, in one line.</summary>
        public static string BodyEffect(int level)
        {
            int up = level - 1;
            string more = level >= Unshaken ? "輕傷不會打斷動作" : $"{Unshaken} 級：輕傷不會打斷動作";
            return $"血量 +{up * 5}%，耐力 +{up * 3.5f:0.#}%，站得穩 +{up * 4.5f:0.#}%・{more}";
        }

        /// <summary>What the levels up to this one have brought, in one line.</summary>
        public static string Effect(Skill skill, int level)
        {
            int up = level - 1;
            (string steady, string first, string second) = skill switch
            {
                Skill.OneHanded => ($"傷害 +{up * 5}%，更難擋", "假動作省力", "踢擊省力"),
                Skill.TwoHanded => ($"傷害 +{up * 5}%，更難擋，格擋省力 {up * 1.5f:0.#}%", "格擋更省力", "被破防時恢復較快"),
                Skill.Bow => ($"傷害 +{up * 4}%，手穩 {up * 2.5f:0.#}%", "拉滿後撐更久", "拉弓時走得較快"),
                Skill.Shield => ($"舉盾省力 {up * 2}%", "盾擊省力", "被破防時恢復較快"),
                _ => ($"馬上傷害 +{up * 1.5f:0.#}%", "起跑較快", "全速較快"),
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
            _ => weapon == null || weapon.IsBareHanded ? null : weapon.IsBow ? Skill.Bow : weapon.IsTwoHanded ? Skill.TwoHanded : Skill.OneHanded,
        };

        /// <param name="level">The level of each skill.</param>
        public static Practice At(Func<Skill, int> level)
        {
            int one = level(Skill.OneHanded), two = level(Skill.TwoHanded), bow = level(Skill.Bow), shield = level(Skill.Shield), riding = level(Skill.Riding);
            int body = Body(level);
            return new Practice
            {
                OneHanded = 1f + 0.05f * (one - 1),
                TwoHanded = 1f + 0.05f * (two - 1),
                Bow = 1f + 0.04f * (bow - 1),
                Riding = 1f + 0.015f * (riding - 1), // on top of that of his hand
                ShieldCost = 1f - 0.02f * (shield - 1),
                Sway = 1f - 0.025f * (bow - 1),
                FeintCost = one >= First ? 0.75f : 1f,
                KickCost = one >= Second ? 0.75f : 1f,
                ParryCost = (1f - 0.015f * (two - 1)) * (two >= First ? 0.85f : 1f),
                HoldCost = bow >= First ? 0.7f : 1f,
                DrawnWalk = bow >= Second ? 1.2f : 1f,
                BashCost = shield >= First ? 0.75f : 1f,
                GuardBreak = shield >= Second || two >= Second ? 0.8f : 1f,
                Spur = riding >= First ? 1.15f : 1f,
                TopSpeed = riding >= Second ? 1.05f : 1f,
                Health = 1f + 0.05f * (body - 1),
                Stamina = 1f + 0.035f * (body - 1),
                Steady = 1f + 0.045f * (body - 1),
                Unshaken = body >= Unshaken,
            };
        }
    }
}
