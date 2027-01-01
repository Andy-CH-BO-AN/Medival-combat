using System;
using System.Collections.Generic;
using System.Linq;
using MedievalCombat.App;
using MedievalCombat.Battles;
using MedievalCombat.Career;
using MedievalCombat.Combat;
using MedievalCombat.Modes;
using UnityEngine;
using Random = System.Random;

namespace MedievalCombat.Jobs
{
    /// <summary>
    /// Fights to nobody's death that he can have in every town: a trial of strength with those of the place, as many
    /// on each side and whoever he likes, and boxing for money behind the tavern. Both are <see cref="FriendlyBout"/>s.
    /// </summary>
    public static class Bouts
    {
        public const int MostAbreast = 5;
        /// <summary>What a trial of strength brings for each man on the other side: he comes for the practice.</summary>
        public const int PerRival = 12;

        /// <summary>Whom he can meet with bare hands, weakest first; he gets on to the next when he has beaten the one before.</summary>
        public sealed class Boxer
        {
            public string Id, Name, Says, Look;
            public DuelDifficulty Difficulty;
            /// <summary>For one coin staked he wins so many besides.</summary>
            public float Odds;
        }

        public static readonly Boxer[] Boxers =
        {
            new Boxer { Id = "brawl_1", Name = "喝醉的農夫", Says = "站都站不穩，但拳頭很重。", Look = "Soldier_NordicWarrior", Difficulty = DuelDifficulty.Easy, Odds = 0.8f },
            new Boxer { Id = "brawl_2", Name = "碼頭工人", Says = "搬了十年的貨，捱得住打。", Look = "Soldier_VikingSoldierB", Difficulty = DuelDifficulty.Easy, Odds = 1.2f },
            new Boxer { Id = "brawl_3", Name = "退伍老兵", Says = "他會踢人，也會等你先出手。", Look = "Soldier_VikingSoldierA", Difficulty = DuelDifficulty.Normal, Odds = 1.8f },
            new Boxer { Id = "brawl_4", Name = "拳王", Says = "三年沒輸過。上次跟他打的人還躺著。", Look = "Soldier_VikingChampion", Difficulty = DuelDifficulty.Hard, Odds = 3f },
        };

        /// <summary>Six of them, each against all the others; for whoever has beaten the last of them.</summary>
        public const string Free = "brawl_free";
        /// <summary>The fifth of them, whom nobody meets otherwise: he throws people out of the tavern.</summary>
        private const string AtTheDoor = "Soldier_Bandit";
        private const float FreeOdds = 4f;
        public static readonly int[] Stakes = { 10, 30, 60 };
        /// <summary>Whom he has beaten before, people no longer bet much against him.</summary>
        private const float Known = 0.5f;

        // ------------------------------------------------------------------ with the men of the place

        /// <summary>What they carry, by turns.</summary>
        private static readonly (string weapon, string shield)[] Arms = { ("W_ArmingSword", "S_Shield"), ("W_Spear_TwoHand", ""), ("W_ArmingSword", "S_EagleShield"), ("W_Longsword", ""), ("W_Mace", "S_Shield") };

        /// <summary>One of everybody whom he may meet or who may stand with him, but for the men of a town.</summary>
        public static IEnumerable<Foe> Each() => Arms.Select(arms => new Foe(CareerData.FirstSoldier, arms.weapon, arms.shield)).Concat(Boxers.Select(one => one.Look).Append(AtTheDoor).Select(look => new Foe(look, FriendlyBout.BareHands)));

        /// <summary>The soldiers one meets in this town: those who can be hired there.</summary>
        public static string[] MenOf(string scene) => TownBook.Shops.Where(shop => shop.Scene == scene && shop.Kind == Goods.Soldier).SelectMany(shop => shop.Ids).Distinct().ToArray();

        /// <summary>Where the one who arranges it has it fought: in his own town, but the old drill master out on the grass.</summary>
        private static DuelField FieldOf(string scene, bool onTheGrass) => onTheGrass ? DuelField.Grassland : scene switch
        {
            GameScenes.ExploreVikingTown => DuelField.VikingTown,
            GameScenes.ExploreFortress => DuelField.Fortress,
            GameScenes.TownExplore => DuelField.MedievalTown,
            _ => DuelField.Colosseum,
        };

        /// <summary>The page on which he picks how many, and who.</summary>
        /// <param name="first">He whom he has spoken to is the first of the others; null: nobody in particular.</param>
        public static void Ask(string title, string scene, bool onTheGrass, Foe first, Giver.Page show, Action leave)
        {
            string[] looks = MenOf(scene);
            SoldierRoster soldiers = Stock.Found.Soldiers;
            int many = 1, mate = -1, rival = -1;
            string Name(int one) => one < 0 ? "都有" : soldiers.Name(soldiers.Find(looks[one]));
            int Turn(int one, int way) => (one + 1 + way + looks.Length + 1) % (looks.Length + 1) - 1;
            Job Made() => Spar(FieldOf(scene, onTheGrass), many, mate < 0 ? null : looks[mate], rival < 0 ? null : looks[rival], looks, first, new Random());
            var answers = new MenuList()
                .Add(MenuRow.Choose("人數", () => $"{many} 對 {many}", way => many = Mathf.Clamp(many + way, 1, MostAbreast)))
                .Add(MenuRow.Choose("跟你一起的", () => many == 1 ? "只有你" : Name(mate), way => mate = Turn(mate, way)))
                .Add(MenuRow.Choose("對手", () => first != null && many == 1 ? "就是他" : Name(rival), way => rival = Turn(rival, way)))
                .Add(MenuRow.Do("開始", () =>
                {
                    leave();
                    Duty.Accept(Made());
                }, apart: true))
                .Add(MenuRow.Do("下次吧", leave));
            answers.Select(3);
            show(title, new[] { "點到為止，倒下就算輸，沒有人會死。", "想要幾個人一起上都可以，誰跟你一隊、誰當對手，你來挑。" }, answers,
                $"左右鍵更改。贏了每個對手 {PerRival} 枚，打中和擋下都會練技能。你打贏過的人，以後雇他比較便宜。");
        }

        /// <summary>A trial of strength of so many against so many.</summary>
        /// <param name="mate">All of those beside him are this one, or null: some of each; the same for the others.</param>
        public static Job Spar(DuelField field, int many, string mate, string rival, string[] looks, Foe first, Random rng)
        {
            Foe Man(string look, int i)
            {
                (string weapon, string shield) = Arms[(i + rng.Next(Arms.Length)) % Arms.Length];
                return new Foe(look ?? looks[rng.Next(looks.Length)], weapon, shield);
            }

            Foe[] rivals = Enumerable.Range(0, many).Select(i => i == 0 && first != null ? first : Man(rival, i)).ToArray();
            return new Job
            {
                Id = "spar", Title = "切磋", Kind = JobKind.Bout, Field = field, Completion = PerRival * many, Survival = 0,
                Bout = new FriendlyBout { Mates = Enumerable.Range(0, many - 1).Select(i => Man(mate, i)).ToArray(), Rivals = rivals, Centre = FriendlyBout.Place },
            };
        }

        // ------------------------------------------------------------------ behind the tavern

        /// <summary>Before the tavern of the medieval town; in Rome they fight on the sand, with the seats full.</summary>
        private static readonly Vector3 BeforeTheTavern = new Vector3(6.5f, 0f, -20.5f);

        /// <summary>Everybody he may challenge: those he has beaten, and the next one.</summary>
        public static List<Boxer> Open(PlayerCareer career)
        {
            var open = new List<Boxer>();
            foreach (Boxer boxer in Boxers)
            {
                open.Add(boxer);
                if (!career.HasDone(boxer.Id))
                {
                    break;
                }
            }

            return open;
        }

        /// <summary>What he gets besides his stake.</summary>
        public static int Winnings(int stake, float odds, bool known) => Mathf.RoundToInt(stake * odds * (known ? Known : 1f));

        public static void Tavern(Giver.Person keeper, Giver.Page show, Action leave)
        {
            PlayerCareer career = PlayerCareer.Current;
            int stake = 0;
            var answers = new MenuList();
            answers.Add(MenuRow.Choose("押多少", () => $"{Stakes[stake]} 枚", way => stake = Mathf.Clamp(stake + way, 0, Stakes.Length - 1)));
            foreach (Boxer boxer in Open(career))
            {
                Boxer one = boxer;
                bool known = career.HasDone(one.Id);
                answers.Add(MenuRow.Choose(string.Empty, () => $"{one.Name}　贏 {Winnings(Stakes[stake], one.Odds, known)} 枚{(known ? "（贏過）" : "")}", way => stake = Mathf.Clamp(stake + way, 0, Stakes.Length - 1),
                    () => Fight(keeper, Brawl(keeper.Scene, one, Stakes[stake], known), show, leave)));
            }

            if (career.HasDone(Boxers[Boxers.Length - 1].Id))
            {
                bool known = career.HasDone(Free);
                answers.Add(MenuRow.Choose(string.Empty, () => $"六個人的大亂鬥，各打各的　贏 {Winnings(Stakes[stake], FreeOdds, known)} 枚{(known ? "（贏過）" : "")}", way => stake = Mathf.Clamp(stake + way, 0, Stakes.Length - 1),
                    () => Fight(keeper, Brawl(keeper.Scene, null, Stakes[stake], known), show, leave)));
            }

            answers.Add(MenuRow.Do("喝一杯就走", leave, apart: true));
            answers.Select(answers.Rows.Count - 2);
            show(keeper.Name, new[] { "規矩只有一條：武器放我這裡，只准用拳腳。", Open(career)[Open(career).Count - 1].Says }, answers, $"你有 {career.Money} 枚。左右鍵改賭注。輸了賭注就沒了，贏了拿回來再加彩金。拳賽不練技能。");
        }

        private static void Fight(Giver.Person keeper, Job job, Giver.Page show, Action leave)
        {
            if (!PlayerCareer.Current.TryPay(job.Stake))
            {
                show(keeper.Name, new[] { "你連賭注都拿不出來。先去賺點錢，或者押少一點。" }, new MenuList().Add(MenuRow.Do("好吧", () => Tavern(keeper, show, leave))));
                return;
            }

            leave();
            Duty.Accept(job);
        }

        /// <param name="boxer">Null: he and five others, everybody against everybody.</param>
        public static Job Brawl(string scene, Boxer boxer, int stake, bool known)
        {
            DuelField field = scene == GameScenes.TownExplore ? DuelField.MedievalTown : DuelField.Colosseum;
            Foe Bare(Boxer one) => new Foe(one.Look, FriendlyBout.BareHands);
            return new Job
            {
                Id = boxer?.Id ?? Free, Title = boxer != null ? "拳賽：" + boxer.Name : "拳賽：大亂鬥", Kind = JobKind.Bout, Field = field, Stake = stake,
                Completion = stake + Winnings(stake, boxer?.Odds ?? FreeOdds, known), Survival = 0,
                Bout = new FriendlyBout
                {
                    Fists = true, FreeForAll = boxer == null, Apart = boxer == null ? 4f : 3f, Difficulty = boxer?.Difficulty ?? DuelDifficulty.Normal,
                    Rivals = boxer != null ? new[] { Bare(boxer) } : Boxers.Select(Bare).Append(new Foe(AtTheDoor, FriendlyBout.BareHands)).ToArray(),
                    Centre = field == DuelField.MedievalTown ? BeforeTheTavern : FriendlyBout.Place, Facing = field == DuelField.MedievalTown ? Vector3.left : Vector3.forward,
                },
            };
        }
    }
}
