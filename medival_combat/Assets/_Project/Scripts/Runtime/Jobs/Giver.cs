using System;
using System.Collections.Generic;
using MedievalCombat.AI;
using MedievalCombat.App;
using MedievalCombat.Arena;
using MedievalCombat.Career;
using MedievalCombat.Characters;
using MedievalCombat.Combat;
using MedievalCombat.Invasions;
using MedievalCombat.Lobby;
using UnityEngine;

namespace MedievalCombat.Jobs
{
    /// <summary>Somebody who gives jobs: look at him and E talks to him. He is a man like any other, and can be killed.</summary>
    public sealed class Giver : Spot
    {
        /// <summary>Who he is, and where he is to be found.</summary>
        public sealed class Person
        {
            public string Id, Name, Scene;
            /// <summary>He has no jobs but boxing (<see cref="Bouts.Tavern"/>).</summary>
            public bool KeepsTavern;
            /// <summary>What he says first, a line each.</summary>
            public string[] Greeting;
            public Foe Body;
            public Vector3 At;
            public float Yaw;
        }

        private Person _person;
        private Action<Giver> _talk;
        private MeleeCombatant _self;
        private TownVillagerBrain _brain;

        public Person Who => _person;

        /// <summary>Puts him into a town as one of its guards: when it is attacked he fights for it.</summary>
        /// <param name="town">The town's own object, whose people stand by each other.</param>
        public static Giver Build(Person person, Transform town, Stock stock, Action<Giver> talk)
        {
            Quaternion facing = Quaternion.Euler(0f, person.Yaw, 0f);
            if (!FreeSpot.Find(person.At, facing, new Vector3(0.4f, 0.8f, 0.4f), out Vector3 at, Rounds.Here()))
            {
                Debug.LogWarning($"[Giver] no room for {person.Name}");
            }

            FighterPick pick = person.Body.Pick(stock.Soldiers, stock.Weapons, stock.Mounts);
            var go = new GameObject(person.Name);
            go.transform.SetParent(town, false);
            go.transform.SetPositionAndRotation(at + Vector3.up * 0.03f, facing);
            TownVillagerBrain brain = TownFighter.Build(go, stock.Soldiers.Prefabs[pick.Look], stock.Weapons.Get(pick.Weapon), stock.Weapons.Shield(pick.Shield));
            brain.Configure(town, 0, 1, 7001);
            brain.StandGuard();
            var lod = go.AddComponent<LODGroup>();
            lod.SetLODs(new[] { new LOD(0.01f, go.GetComponent<SoldierBody>().Model.GetComponentsInChildren<Renderer>()) });
            lod.RecalculateBounds();
            var giver = go.AddComponent<Giver>();
            giver._person = person;
            giver._talk = talk;
            giver._self = go.GetComponent<MeleeCombatant>();
            giver._brain = brain;
            return giver;
        }

        /// <summary>He is alive, and has nothing against the player.</summary>
        public bool Listens => _self != null && !_self.IsDead && _brain.enabled && !_brain.IsProvoked;

        public override Vector3 Point => transform.position + Vector3.up * 1.4f;
        public override float Size => 0.4f;
        public override float Reach => 7f;
        public override float NameHeight => 0.7f;
        public override bool NeedsSight => true;
        public override string Title => _person.Name;
        public override string Trait => _self.IsDead ? "死了" : _brain.IsProvoked ? "他現在不想跟你說話" : _person.KeepsTavern ? "有人打拳，也有人等工作" : "有工作給你";
        public override string MineVerb => Listens ? "談談" : null;
        public override void UseMine() => _talk(this);

        // ------------------------------------------------------------------ talking

        /// <summary>Shows a page: who speaks, what he says, the answers, and (small) what is only added to it.</summary>
        public delegate void Page(string title, string[] says, MenuList answers, string small = null);

        /// <summary>All he has to offer.</summary>
        public static void Offer(Person person, Page show, Action leave)
        {
            List<Job> jobs = JobBook.From(person.Id, PlayerCareer.Current);
            var answers = new MenuList();
            List<Job> races = jobs.FindAll(job => job.Kind == JobKind.Race);
            jobs.RemoveAll(races.Contains);
            void List(MenuList under, IEnumerable<Job> which, Action back)
            {
                foreach (Job job in which)
                {
                    Job one = job;
                    string done = PlayerCareer.Current.HasDone(job.Id) ? "（做過）" : "", from = job.Kind == JobKind.Race ? "第一名 " : "", on = job.Kind == JobKind.Race ? "" : "起";
                    int pays = job.Kind == JobKind.Invasion ? job.Completion : job.Completion + job.Survival;
                    under.Add(MenuRow.Do($"{job.Title}　{from}{pays} 枚{on}{done}", () => Explain(person, one, show, back, leave)));
                }
            }

            List(answers, jobs, () => Offer(person, show, leave));
            if (races.Count > 0)
            {
                void Races()
                {
                    var which = new MenuList();
                    List(which, races, Races);
                    which.Add(MenuRow.Do("回上一頁", () => Offer(person, show, leave), apart: true));
                    show("比賽", new[] { "從廣場跑到城外很遠的地方，再跑回來。路上不太平。" }, which);
                }

                answers.Add(MenuRow.Do("比賽　騎坐騎，或自己跑", Races));
            }

            if (person.KeepsTavern)
            {
                answers.Add(MenuRow.Do("拳賽　赤手空拳，下注", () => Bouts.Tavern(person, show, leave)));
                answers.Add(MenuRow.Do($"雇人　跟你一起出任務（{PlayerCareer.Current.Hired.Count} / {Company.Most}）", () => Company.Ask(person, show, () => Offer(person, show, leave), leave)));
            }
            else
            {
                bool grass = person.Id == JobBook.Drill;
                answers.Add(MenuRow.Do($"{(grass ? "到草地上切磋" : "切磋")}　不傷性命，可以多對多", () => Bouts.Ask("切磋", person.Scene, grass, null, show, leave)));
            }

            answers.Add(MenuRow.Do("先不用", leave, apart: true));
            string[] says = jobs.Count > 0 || person.KeepsTavern ? person.Greeting : new[] { "目前沒有工作給你，過陣子再來。" };
            for (int i = 0; i < jobs.Count; i++) // the one he has not done yet
            {
                if (!PlayerCareer.Current.HasDone(jobs[i].Id))
                {
                    answers.Select(i);
                    break;
                }
            }

            show(person.Name, says, answers);
        }

        private static void Explain(Person person, Job job, Page show, Action back, Action leave)
        {
            var says = new List<string>(job.Brief);
            string small = null;
            if (job.Kind == JobKind.Lesson)
            {
                says.Add($"學會了給 {job.Completion} 枚。");
            }
            else if (job.Kind == JobKind.Invasion)
            {
                small = $"守住 {job.Completion} 枚，殺敵和保住元老另計。"; // the rest is on the page of the result
            }
            else if (job.Kind == JobKind.Race)
            {
                says.Add($"第一名 {job.Completion} 枚，第二名一半，第三名四分之一；每殺一人 {Payslip.PerKill} 枚，沒跑完也照給。");
                float? best = PlayerCareer.Current.BestTime(job.Id);
                small = best.HasValue ? $"你在這裡最快 {RaceRun.Written(best.Value)}。" : null;
            }
            else if (job.Kind == JobKind.Butts)
            {
                small = $"第一名 {job.Completion} 枚，第二名一半，第三名四分之一。";
            }
            else if (job.PaysForEach)
            {
                small = $"四場全贏 {job.Completion} 枚，中途輸了照贏的場數給。";
            }
            else
            {
                says.Add($"完成 {job.Completion} 枚，活著回來再加 {job.Survival} 枚；每 {Payslip.DamagePerCoin:0} 點傷害 1 枚，每殺一人 {Payslip.PerKill} 枚。");
                says.Add("就算失敗，傷害和殺敵的錢照給。");
                if (job.HasMates)
                {
                    small = $"完成時，友軍活得越多、隊友打得越好，報酬越高：最多再加 {Mathf.FloorToInt(job.Completion * (1f + Payslip.OfCompletion))} 枚。";
                }
            }

            show(job.Title, says.ToArray(), new MenuList()
                .Add(MenuRow.Do(job.Yes, () =>
                {
                    if (job.Kind == JobKind.Invasion)
                    {
                        ChoosePost(person, job, false, show, leave);
                        return;
                    }

                    if (job.Kind == JobKind.Scouts)
                    {
                        ChooseTroop(job, 10, 20, 5, show, () => Explain(person, job, show, back, leave), leave);
                        return;
                    }

                    if (job.Kind == JobKind.March)
                    {
                        ChooseTroop(job, 30, 90, 15, show, () => Explain(person, job, show, back, leave), leave);
                        return;
                    }

                    leave();
                    Duty.Accept(job);
                }))
                .Add(MenuRow.Do(job.No, back)), small);
        }

        /// <summary>How many ride with him, and out on the grass against whom.</summary>
        private static void ChooseTroop(Job job, int fewest, int most, int step, Page show, Action back, Action leave)
        {
            Cavalry[] others = { Cavalry.Bandits, Cavalry.Germans, Cavalry.Scouts, Cavalry.Vikings, Cavalry.Romans };
            int riders = job.Mine, against = 0;
            bool picks = job.Field == Modes.DuelField.Grassland;
            Job Made() => job.With(riders, picks ? others[against] : null);
            var answers = new MenuList().Add(MenuRow.Choose("連你一共", () => $"{riders} 騎", way => riders = Mathf.Clamp(riders + way * step, fewest, most)));
            if (picks)
            {
                answers.Add(MenuRow.Choose("對手", () => others[against].Name, way => against = (against + way + others.Length) % others.Length));
            }

            answers.Add(MenuRow.Choose("敵人", () => $"大約 {Made().Theirs} 騎", _ => { }));
            answers.Add(MenuRow.Choose("完成", () => $"{Made().Completion} 枚", _ => { }));
            answers.Add(MenuRow.Do("出發", () =>
            {
                leave();
                Duty.Accept(Made());
            }, apart: true)).Add(MenuRow.Do("再想想", back));
            answers.Select(answers.Rows.Count - 2);
            show(job.Title, new[] { "你要帶多少人？帶得多，外面的人也會多，錢也多。" }, answers, "左右鍵更改。每個人都有馬，你沒有坐騎的話也借你一匹。");
        }

        /// <summary>Which place in the city he wants to hold; the gates are on a page of their own.</summary>
        private static void ChoosePost(Person person, Job job, bool gates, Page show, Action leave)
        {
            var answers = new MenuList();
            if (!gates)
            {
                answers.Add(MenuRow.Do("城門　站在路中間，正面擋住他們", () => ChoosePost(person, job, true, show, leave)));
            }

            foreach (Post post in Posts.All)
            {
                Post one = post;
                if (one.IsGate == gates)
                {
                    answers.Add(MenuRow.Do($"{one.Name}　{one.Says}", () =>
                    {
                        leave();
                        Duty.Accept(job, one);
                    }));
                }
            }

            answers.Add(MenuRow.Do("再想想", () =>
            {
                if (gates)
                {
                    ChoosePost(person, job, false, show, leave);
                }
                else
                {
                    Explain(person, job, show, () => Offer(person, show, leave), leave);
                }
            }, apart: true));
            show(gates ? "守哪一道門？" : "你要守哪裡？", new[] { $"他們{JobBook.Spoken(InvasionRoads.Gates)}座門一起攻，每一座都一樣多人。" }, answers);
        }
    }
}
