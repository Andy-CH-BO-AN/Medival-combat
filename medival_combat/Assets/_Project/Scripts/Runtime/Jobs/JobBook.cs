using System;
using System.Collections.Generic;
using MedievalCombat.Career;
using MedievalCombat.Modes;

namespace MedievalCombat.Jobs
{
    /// <summary>Every job there is, in the order they are offered.</summary>
    public static class JobBook
    {
        public const string Captain = "captain", Drill = "drill", Jarl = "jarl", Castellan = "castellan";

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

            Lesson(0, "sword", "新兵訓練：刀劍", 60, "去訓練場把木樁砍倒。百夫長會教你怎麼揮。"),
            Lesson(1, "bow", "新兵訓練：弓箭", 60, "去訓練場射中一個靶。弓在架上，借你用。"),
            Lesson(2, "lance", "新兵訓練：騎槍", 80, "騎上馬，放平長槍撞倒一個草人。馬和長槍都借你。"),
            Lesson(3, "mounted_bow", "新兵訓練：騎射", 80, "在馬上射中一個靶。能做到的人不多。"),
            Lesson(4, "ring", "新兵訓練：繩圈對打", 100, "到繩圈打贏一個教官。他們不會手下留情。"),

            new Job
            {
                Id = "viking_bounty", Title = "懸賞：霜海劫掠者", Giver = Jarl, Kind = JobKind.Duel, Field = DuelField.VikingTown,
                Brief = new[] { "這人欠了我三條船，還敢回來。", "他用雙手矛，會跟你保持距離。貼上去打。" },
                Foe = new Foe("Soldier_VikingSoldierB", "W_Spear_TwoHand"), Completion = 90,
            },
            new Job
            {
                Id = "viking_champion", Title = "懸賞：英靈殿鬥士", Giver = Jarl, Kind = JobKind.Duel, Field = DuelField.VikingTown,
                Brief = new[] { "他說整個峽灣沒人打得過他的大斧。", "我不喜歡聽人吹牛。" },
                Foe = new Foe("Soldier_VikingChampion", "W_GreatAxe"), Completion = 220, Survival = 60, After = "viking_bounty",
            },
            new Job
            {
                Id = "defend_viking", Title = "守護維京城鎮", Giver = Jarl, Kind = JobKind.Defence, Field = DuelField.VikingTown,
                Raiders = 24, Guards = 14, Gates = new[] { 0, 1 },
                Brief = new[] { "林子裡有煙，不是我們的人生的火。大約二十四個。", "船都出海了，我手上只有十四個人。跟我守住寨門。" },
                Completion = 220, Survival = 70, After = "viking_bounty",
            },

            new Job
            {
                Id = "fortress_bounty", Title = "懸賞：無面鐵衛", Giver = Castellan, Kind = JobKind.Duel, Field = DuelField.Fortress,
                Brief = new[] { "一個不肯報名字的人在城裡向我的騎士挑戰，已經倒了三個。", "他從頭到腳都是鐵。找縫隙，或者砸他。" },
                Foe = new Foe("Soldier_MaskedRoman", "W_ArmingSword", "S_EagleShield"), Completion = 160, Survival = 40,
            },
            new Job
            {
                Id = "fortress_rider", Title = "懸賞：拜占庭鐵騎", Giver = Castellan, Kind = JobKind.Duel, Field = DuelField.Grassland,
                Brief = new[] { "有個騎士在草地上攔路，騎著重裝馬，拿軍旗槍。", "沒有馬也能打：等他衝過來閃開，砍馬腿。" },
                Foe = new Foe("Soldier_ByzantineCataphract", "W_BannerLance", "", "ArmouredHorse"), Completion = 300, Survival = 80, After = "fortress_bounty",
            },
        };

        private static Job Lesson(int number, string id, string title, int pays, string brief) => new Job
        {
            Id = "lesson_" + id, Title = title, Giver = Drill, Kind = JobKind.Lesson, Lesson = number, Once = true,
            Brief = new[] { brief }, Completion = pays, Survival = 0,
        };

        public static Job Find(string id) => Array.Find(All, job => job.Id == id);

        /// <summary>What this person has for him by now.</summary>
        public static List<Job> From(string giver, PlayerCareer career)
        {
            var jobs = new List<Job>();
            foreach (Job job in All)
            {
                if (job.Giver == giver && !(job.Once && career.HasDone(job.Id)) && (job.After == null || career.HasDone(job.After)))
                {
                    jobs.Add(job);
                }
            }

            return jobs;
        }
    }
}
