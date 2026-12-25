using System;
using System.Collections.Generic;
using MedievalCombat.Career;
using MedievalCombat.Modes;

namespace MedievalCombat.Jobs
{
    /// <summary>Every job there is, in the order they are offered.</summary>
    public static class JobBook
    {
        public const string Captain = "captain";

        public static readonly Job[] All =
        {
            new Job
            {
                Id = "bounty_bandit", Title = "懸賞：荒道劫匪", Giver = Captain, Kind = JobKind.Duel, Field = DuelField.Grassland,
                Brief = new[] { "城外草地上有個劫匪，專搶落單的商人。", "他只有一個人，拿一把單手劍。去把他解決掉。" },
                Foe = new Foe("Soldier_Bandit", "W_ArmingSword"),
            },
            new Job
            {
                Id = "bounty_raider", Title = "懸賞：峽灣掠襲者", Giver = Captain, Kind = JobKind.Duel, Field = DuelField.Grassland,
                Brief = new[] { "一個北方來的掠襲者在草地紮營，手斧配盾。", "斧頭會勾開你的盾牌，別一直舉著。" },
                Foe = new Foe("Soldier_VikingSoldierA", "W_HandAxe", "S_BerserkerShield"), Completion = 90, After = "bounty_bandit",
            },
            new Job
            {
                Id = "bounty_warden", Title = "懸賞：暗影守望者", Giver = Captain, Kind = JobKind.Duel, Field = DuelField.MedievalTown,
                Brief = new[] { "有個拿長劍的逃兵混進城裡，沒人打得過他。", "你在廣場上跟他了結，我會把人清開。" },
                Foe = new Foe("Soldier_ShadowWarden", "W_Longsword"), Completion = 150, Survival = 40, After = "bounty_raider",
            },
            new Job
            {
                Id = "defend_town", Title = "守護小鎮", Giver = Captain, Kind = JobKind.Defence, Field = DuelField.MedievalTown,
                Raiders = 12, Guards = 8, Gates = new[] { 0, 1 },
                Brief = new[] { "探子說有一幫強盜今天要來，大約十二個人，從南邊兩道門進來。", "我大部分的人在外面，城裡連我只有八個。鐘一響就跟我們一起守。", "守衛全倒下，小鎮就沒了；殺到他們逃跑，或撐過六分鐘就算贏。" },
                Completion = 120, Survival = 40, After = "bounty_bandit",
            },
            new Job
            {
                Id = "defend_town_2", Title = "守護小鎮：大舉來襲", Giver = Captain, Kind = JobKind.Defence, Field = DuelField.MedievalTown,
                Raiders = 28, Guards = 14, Gates = new[] { 0, 1, 2, 3 },
                Brief = new[] { "上次逃掉的人找來了幫手，四道門都會有人。", "我這次留了十四個人，還是一個要打兩個。" },
                Completion = 260, Survival = 80, After = "defend_town",
            },
        };

        public static Job Find(string id) => Array.Find(All, job => job.Id == id);

        /// <summary>What this person has for him by now.</summary>
        public static List<Job> From(string giver, PlayerCareer career)
        {
            var jobs = new List<Job>();
            foreach (Job job in All)
            {
                if (job.Giver == giver && (job.After == null || career.HasDone(job.After)))
                {
                    jobs.Add(job);
                }
            }

            return jobs;
        }
    }
}
