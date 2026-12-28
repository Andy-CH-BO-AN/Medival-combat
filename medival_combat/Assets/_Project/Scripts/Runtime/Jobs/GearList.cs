using System;
using System.Collections.Generic;
using MedievalCombat.App;
using MedievalCombat.Career;
using MedievalCombat.Combat;

namespace MedievalCombat.Jobs
{
    /// <summary>The page of what the player takes along: left and right go through what he owns.</summary>
    public sealed class GearList
    {
        /// <param name="skills">Shows the page of what he has learnt.</param>
        public MenuList Build(Action skills, Action close) => new MenuList()
            .Add(Row("角色", Goods.Soldier, () => Outfit.Now.Look))
            .Add(Row("武器", Goods.Weapon, () => Outfit.Now.Weapon))
            .Add(MenuRow.Choose("第二把", () => Outfit.Second < 0 ? "沒有" : Outfit.Name(Goods.Weapon, Outfit.Second), StepSecond))
            .Add(MenuRow.Choose("盾牌", () => Outfit.HasHandForShield ? Outfit.Name(Goods.Shield, Outfit.Now.Shield) : "武器要用雙手", way => Step(Goods.Shield, Outfit.Now.Shield, way)))
            .Add(MenuRow.Choose("箭矢", Arrows, _ => { })) // only to be seen: there is nothing to choose, he takes them all
            .Add(Row("坐騎", Goods.Mount, () => Outfit.Now.Mount))
            .Add(MenuRow.Do("技能", skills, apart: true))
            .Add(MenuRow.Do("好了", close));

        private static string Arrows()
        {
            var each = new string[ArrowRules.Kinds];
            for (int i = 0; i < each.Length; i++)
            {
                each[i] = $"{ArrowRules.Name((ArrowKind)i)} {PlayerCareer.Current.Arrows((ArrowKind)i)}";
            }

            return string.Join("・", each);
        }

        /// <summary>A skill each: what it is, and on the line under it what it does.</summary>
        public static string[] SkillLines()
        {
            var lines = new string[Skills.Count + 1];
            for (int i = 0; i < Skills.Count; i++)
            {
                var skill = (Skill)i;
                int level = PlayerCareer.Current.Level(skill), points = PlayerCareer.Current.Points(skill);
                string next = level < Skills.Highest ? $"（再 {Skills.PointsFor(level + 1) - points} 點升級）" : "";
                lines[i] = $"{Skills.Name(skill)}　{level} 級{next}\n{Skills.Effect(skill, level)}";
            }

            int body = Skills.Body(PlayerCareer.Current.Level);
            lines[Skills.Count] = $"體魄　{body} 級（跟最高的技能一樣）\n{Skills.BodyEffect(body)}";
            return lines;
        }

        private static MenuRow Row(string label, Goods kind, Func<int> now) =>
            MenuRow.Choose(label, () => Outfit.Name(kind, now()), way => Step(kind, now(), way));

        private static void Step(Goods kind, int now, int way)
        {
            List<int> owned = Outfit.Owned(kind);
            int next = Next(owned, now, way);
            if (next == now)
            {
                return;
            }

            if (kind != Goods.Weapon)
            {
                Outfit.Wear(kind, next);
                return;
            }

            // Here each hand is picked for itself: the second one stays, unless it is the same thing.
            int second = Outfit.Second;
            if (Outfit.Wear(kind, next))
            {
                Outfit.WearSecond(Outfit.IsSame(second, next) ? -1 : second);
            }
        }

        private static void StepSecond(int way)
        {
            var others = new List<int> { -1 };
            int first = Outfit.Now.Weapon;
            others.AddRange(Outfit.Owned(Goods.Weapon).FindAll(one => !Outfit.IsSame(one, first)));
            Outfit.WearSecond(Next(others, Outfit.Second, way));
        }

        private static int Next(List<int> all, int now, int way)
        {
            int at = all.IndexOf(now);
            return all.Count == 0 ? now : all[((at + way) % all.Count + all.Count) % all.Count];
        }
    }
}
