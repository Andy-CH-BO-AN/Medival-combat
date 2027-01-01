using System;
using System.Collections.Generic;
using System.Linq;
using MedievalCombat.AI;
using MedievalCombat.App;
using MedievalCombat.Battles;
using MedievalCombat.Career;
using MedievalCombat.Combat;
using MedievalCombat.Raids;
using MedievalCombat.Sieges;
using UnityEngine;

namespace MedievalCombat.Jobs
{
    /// <summary>
    /// Those whom the player has hired in a tavern. They go with him wherever others fight beside him, do as he tells them
    /// (<see cref="PlayerOrders"/>), and stay until they fall. Who they are is in his career
    /// (<see cref="CareerData.hired"/>); this knows what they cost, hires them, and puts them into the field.
    /// </summary>
    public sealed class Company : MonoBehaviour
    {
        /// <summary>So many at once.</summary>
        public const int Most = 2;
        /// <summary>Whoever has beaten one like him pays less.</summary>
        private const float ForAFriend = 0.8f;
        private const string Horse = "Horse";
        /// <summary>He is told how to order them about for so long (s).</summary>
        private const float TellSeconds = 12f;

        /// <summary>A kind of man to be had, and what he is good for.</summary>
        public sealed class Kind
        {
            /// <summary>What the save file calls it; it never changes.</summary>
            public string Id;
            public string Says;
            public string Scene;
            public Foe Body;
            /// <summary>Paid once.</summary>
            public int Fee;
        }

        public static readonly Kind[] Kinds =
        {
            new Kind { Id = "hunter", Says = "射得準，靠近就不行了", Scene = GameScenes.TownExplore, Fee = 100, Body = new Foe("Soldier_NordicWarrior", "W_HuntingBow") },
            new Kind { Id = "spearman", Says = "當過兵，長矛還拿得穩", Scene = GameScenes.TownExplore, Fee = 100, Body = new Foe("Soldier_RomanSoldierB", "W_Spear_TwoHand") },
            new Kind { Id = "veteran", Says = "打過三場仗，一次都沒跑", Scene = GameScenes.TownExplore, Fee = 200, Body = new Foe("Soldier_RomanInfantry", "W_ArmingSword", "S_Shield") },
            new Kind { Id = "knight", Says = "沒有領主的騎士，只認錢", Scene = GameScenes.TownExplore, Fee = 400, Body = new Foe("Soldier_DragonOathguard", "W_Longsword") },
            new Kind { Id = "archer_rome", Says = "軍團退下來的弓手", Scene = GameScenes.MainMenu, Fee = 100, Body = new Foe("Soldier_RomanSoldierA", "W_Bow") },
            new Kind { Id = "legionary", Says = "劍和大盾，站在你旁邊就不會動", Scene = GameScenes.MainMenu, Fee = 200, Body = new Foe("Soldier_RomanInfantry", "W_Gladius", "S_EagleShield") },
            new Kind { Id = "gladiator", Says = "贏到了自由，不想回去種田", Scene = GameScenes.MainMenu, Fee = 400, Body = new Foe("Soldier_RomanCenturion", "W_Gladius", "S_LaurelShield") },
        };

        private static readonly string[] Names = { "湯姆", "格雷", "羅蘭", "布魯諾", "盧卡", "奧托", "費恩", "馬庫斯", "席瓦", "哈拉爾", "雨果", "艾登", "提圖斯", "康拉德", "萊夫", "西蒙" };

        // ------------------------------------------------------------------ in the tavern

        public static Kind Of(HiredMan man) => Array.Find(Kinds, kind => kind.Id == man.kind);

        public static int Fee(Kind kind, PlayerCareer career) => career.HasBeaten(kind.Body.Look) ? Mathf.RoundToInt(kind.Fee * ForAFriend) : kind.Fee;

        /// <summary>The one of this kind who sits there today; when somebody has been hired, others do.</summary>
        public static string NameOf(Kind kind, PlayerCareer career) => Names[(career.HiredSoFar * 3 + Array.IndexOf(Kinds, kind) * 5) % Names.Length];

        /// <summary>The page on which he hires men, sends them away and buys them horses.</summary>
        public static void Ask(Giver.Person keeper, Giver.Page show, Action back, Action leave)
        {
            PlayerCareer career = PlayerCareer.Current;
            var answers = new MenuList();
            void Again() => Ask(keeper, show, back, leave);
            foreach (HiredMan man in career.Hired)
            {
                HiredMan one = man;
                answers.Add(MenuRow.Do($"{one.name}　跟著你{(one.mount.Length > 0 ? "，有自己的馬" : "")}", () => Speak(one, show, Again)));
            }

            bool full = career.Hired.Count >= Most;
            foreach (Kind kind in Kinds)
            {
                Kind one = kind;
                if (one.Scene != keeper.Scene || full)
                {
                    continue;
                }

                string name = NameOf(one, career);
                int fee = Fee(one, career);
                answers.Add(MenuRow.Do($"雇 {name}　{fee} 枚　{one.Says}", () =>
                {
                    if (career.TryHire(one.Id, name, fee))
                    {
                        Again();
                        return;
                    }

                    show(keeper.Name, new[] { $"{name}要先拿到錢。你還差 {fee - career.Money} 枚。" }, new MenuList().Add(MenuRow.Do("好吧", Again)));
                }));
            }

            answers.Add(MenuRow.Do("回上一頁", back, apart: true));
            show("雇人", new[] { full ? "兩個夠你管了。再多，我怕你自己先被搶。" : "付一次錢，他們就跟你跟到死。真的死了，錢也不退。" }, answers,
                $"你有 {career.Money} 枚。最多雇 {Most} 個。有別人跟你一起打的任務他們都會去，攻城和守城也會；單挑、錦標賽和比賽不會。切磋贏過的人打八折。");
        }

        private static void Speak(HiredMan man, Giver.Page show, Action back)
        {
            PlayerCareer career = PlayerCareer.Current;
            int price = Prices.Of(Goods.Mount, Horse, null);
            var answers = new MenuList();
            if (man.mount.Length == 0)
            {
                answers.Add(MenuRow.Do($"給他買一匹馬　{price} 枚", () =>
                {
                    if (career.TryMount(man, Horse, price))
                    {
                        back();
                        return;
                    }

                    show(man.name, new[] { $"馬販不賒帳。你還差 {price - career.Money} 枚。" }, new MenuList().Add(MenuRow.Do("好吧", () => Speak(man, show, back))));
                }));
            }

            answers.Add(MenuRow.Do("叫他走，錢不退", () =>
            {
                career.Part(man);
                back();
            }));
            answers.Add(MenuRow.Do("回上一頁", back, apart: true));
            show(man.name, new[] { man.mount.Length > 0 ? "馬我餵得好好的。什麼時候出發？" : "我走路。你騎馬的話，別騎太快。" }, answers, "有馬的人在草地會戰會騎馬，攻城和守城都用走的。要騎馬的任務，沒有馬的人會借到一匹。");
        }

        // ------------------------------------------------------------------ in the field

        private PlayerOrders _orders;
        private MeleeCombatant _player;
        private float _since;
        private GUIStyle _line;
        private Func<bool> _hides;

        /// <summary>Those who came along; the fallen too.</summary>
        public Squad Squad { get; private set; }
        public List<MeleeCombatant> Men { get; } = new List<MeleeCombatant>();

        /// <summary>How this one goes into the field.</summary>
        /// <param name="rides">It is a job for riders: whoever has no horse is lent one. Null: he rides if he has one.</param>
        public static Foe Dressed(HiredMan man, bool? rides)
        {
            Foe body = Of(man)?.Body ?? Kinds[0].Body;
            string mount = rides == false ? "" : man.mount.Length > 0 ? man.mount : rides == true ? Horse : "";
            return new Foe(body.Look, body.Weapon, body.Shield, mount);
        }

        /// <summary>This one is there in the flesh: whether he comes back is seen at the end (<see cref="CountTheFallen"/>).</summary>
        public static void Came(HiredMan man, MeleeCombatant body) => Duty.Score.Hired.Add((man, body));

        /// <summary>All of them as they go into a fight that somebody else draws up, and who is to be told when one of them, by number, stands there.</summary>
        /// <param name="rides">See <see cref="Dressed"/>.</param>
        public static (Foe[] men, Action<int, MeleeCombatant> came) Called(bool? rides)
        {
            HiredMan[] hired = PlayerCareer.Current.Hired.ToArray();
            return (hired.Select(man => Dressed(man, rides)).ToArray(), (i, body) =>
            {
                body.name = hired[i].name;
                Came(hired[i], body);
            });
        }

        /// <summary>Who has fallen is no longer his. In words, who; null: nobody.</summary>
        public static string CountTheFallen()
        {
            var fallen = new List<string>();
            foreach ((HiredMan man, MeleeCombatant body) in Duty.Score.Hired)
            {
                if (body == null || body.IsDead)
                {
                    PlayerCareer.Current.Part(man);
                    fallen.Add(man.name);
                }
            }

            Duty.Score.Hired.Clear();
            return fallen.Count > 0 ? string.Join("和", fallen) + "倒下了，不會再回來" : null;
        }

        /// <summary>Puts all of them behind him, in a squad of their own that follows him until he says otherwise. Null when he has hired nobody.</summary>
        /// <param name="hides">Something else is on the screen. Null: somebody else sees to it that they get his orders.</param>
        public static Company Muster(Host host, NavGround ground, MeleeCombatant player, bool rides, Vector3 facing, List<Vector3> taken, Fallen fallen, System.Random rng, Func<bool> hides)
        {
            IReadOnlyList<HiredMan> hired = PlayerCareer.Current.Hired;
            if (hired.Count == 0)
            {
                return null;
            }

            Vector3 at = player.Ride != null ? player.Ride.transform.position : player.transform.position;
            List<Vector3> places = BattleGround.Ranks(ground, at - facing * (rides ? 5f : 2.5f), facing, at, hired.Count, rides, taken);
            Squad squad = host.Raise(player.Side);
            var company = host.gameObject.AddComponent<Company>();
            for (int i = 0; i < hired.Count; i++)
            {
                DuelistBrain brain = Recruit.Stand(Dressed(hired[i], rides), hired[i].name, host, squad, places[i], facing, fallen, rng);
                company.Men.Add(brain.Self);
                Came(hired[i], brain.Self);
            }

            company.Squad = squad;
            if (hides != null)
            {
                company.Obey(host, player, squad, hides);
            }

            return company;
        }

        private void Obey(Host host, MeleeCombatant player, Squad squad, Func<bool> hides)
        {
            (_player, _hides, _since) = (player, hides, Time.time);
            _orders = gameObject.AddComponent<PlayerOrders>();
            _orders.Take(host, player, gameObject.AddComponent<Tactics>().Take(host, player, _ => false), new[] { squad });
            _orders.enabled = true;
            _orders.Give(PlayerOrders.Command.Follow);
            gameObject.AddComponent<OrdersHud>().Show(_orders, hides, () => MenuInput.ListHeld);
        }

        private void Update()
        {
            if (_orders != null && _orders.enabled && _player.IsDead)
            {
                _orders.Dismiss(); // they fight as they see fit
            }
        }

        private void OnGUI()
        {
            if (_orders == null || Time.time > _since + TellSeconds || MenuInput.UsingPad || _hides() || GamePause.IsPaused || Event.current.type != EventType.Repaint)
            {
                return;
            }

            MenuStyle.Fit();
            _line ??= new GUIStyle(MenuStyle.Row) { fontSize = 22, alignment = TextAnchor.MiddleCenter };
            MenuStyle.Word(new Rect(0f, 78f, MenuStyle.Width, 32f), $"{string.Join("、", Men.Where(man => man != null && !man.IsDead).Select(man => man.name))}聽你的　　1 跟我走　2 守準心指的地方　3 進攻", _line, 0.7f);
        }
    }
}
