using System.Collections;
using System.Collections.Generic;
using System.Linq;
using MedievalCombat.AI;
using MedievalCombat.App;
using MedievalCombat.Battles;
using MedievalCombat.Combat;
using MedievalCombat.Feedback;
using MedievalCombat.Mounts;
using MedievalCombat.Sieges;
using UnityEngine;

namespace MedievalCombat.Jobs
{
    /// <summary>
    /// The player rides out from the square at the head of a troop, which he orders about, and hunts down the bands of
    /// riders who roam outside. Each band goes its round until it sees somebody. When only a few of one are left they make for
    /// the last band and bring it more men. It is won when nobody of any band is left.
    /// </summary>
    public class SweepRun : Venture
    {
        /// <summary>They see riders so far away (m), and hear a fight a little less far.</summary>
        private const float Sees = 75f;
        /// <summary>A band turns round this near to the end of its round (m), and goes this far from its corner.</summary>
        private const float Turns = 14f, Strays = 45f;
        /// <summary>With no more than this part of them left they are beaten, and run.</summary>
        private const float RunsAt = 0.34f;
        /// <summary>Whoever gets this near to the last band has told it (m); for each it gets so many more.</summary>
        private const float Told = 22f;
        private const int MoreForEach = 2;
        /// <summary>The fallen player's men have this long to end it without him (s).</summary>
        protected virtual float WithoutHim => 300f;

        /// <summary>One of the bands outside.</summary>
        protected sealed class Pack
        {
            public Squad Squad;
            public readonly List<DuelistBrain> Men = new List<DuelistBrain>();
            /// <summary>Between these it rides to and fro.</summary>
            public Vector3 Here, There;
            public bool GoesThere, Roused, Beaten;
            public int First;
            public int Standing => Men.Count(man => man != null && IsStanding(man.Self));
        }

        private readonly List<Pack> _packs = new List<Pack>();
        private readonly List<DuelistBrain> _runners = new List<DuelistBrain>();
        private PlayerOrders _orders;
        private Foe[] _foes;
        private float _fell = float.PositiveInfinity, _tellsUntil;
        private string _tells;

        protected override bool TellsSides => true;
        protected IReadOnlyList<Pack> Packs => _packs;
        protected PlayerOrders Orders => _orders;
        protected List<Squad> Troop { get; } = new List<Squad>();
        /// <summary>Those of them who are to break a line.</summary>
        protected List<Squad> Heavy { get; } = new List<Squad>();
        /// <summary>Where this man of his, by number, stands before they set out, and which way he looks. Null: with his squad, behind the one before it.</summary>
        protected virtual (Vector3 at, Vector3 facing)? StandsAt(int number) => null;
        /// <summary>He has come.</summary>
        protected virtual void Came(DuelistBrain man, Squad squad, int number)
        {
        }
        /// <summary>How many bands there are, and how many still have somebody.</summary>
        public int Bands => _packs.Count;
        public int BandsLeft => _packs.Count(pack => pack.Standing > 0);

        /// <summary>The last of the bands: the others run to it.</summary>
        private Pack Last => _packs[_packs.Count - 1];

        // ------------------------------------------------------------------ who, and where

        /// <summary>How a troop of so many is made up: men with him who close with the enemy, who shoot, and heavy ones.</summary>
        protected virtual (int melee, int archers, int heavy) Shares(int riders) => (riders - riders / 3, riders / 3, 0);

        /// <summary>So many bands for so many enemies.</summary>
        protected virtual int Split(int enemies) => Mathf.Clamp(Mathf.RoundToInt(enemies / 7f), 2, 4);

        /// <summary>Where the bands are, in the order in which they are met; the last is the one the others run to.</summary>
        protected virtual IEnumerable<Vector2> Places(int bands)
        {
            Vector2[] round = Country.Round;
            return Enumerable.Range(0, bands).Select(i => round[Mathf.RoundToInt((i + 0.5f) * (round.Length - 1) / bands)]); // not the last: it lies before the gate
        }

        /// <summary>They stay where they are until somebody comes, and do not ride to and fro; and they fight to the last man.</summary>
        protected virtual bool Camps => false;

        protected override IEnumerator Prepare()
        {
            Job job = Duty.Job;
            Cavalry ours = Cavalry.From(job.Field), theirs = job.Against ?? Cavalry.Outside(job.Field);
            List<Vector2> places = Places(Split(job.Theirs)).ToList();
            for (int i = 0; i < places.Count; i++)
            {
                if (!Country.TryPlace(Ground, places[i], true, out Vector3 at))
                {
                    Debug.LogWarning($"[{GetType().Name}] nobody rides to {places[i]} from the square of {Country.Name}");
                    continue;
                }

                yield return Settle(at, theirs, job.Theirs * (i + 1) / places.Count - job.Theirs * i / places.Count, i % 2 == 1, i == places.Count - 1);
            }

            if (_packs.Count == 0)
            {
                Debug.LogError($"[{GetType().Name}] there is nowhere to ride to");
                yield break;
            }

            yield return DrawUp(job.Mine - 1, ours);
        }

        /// <summary>One band: all of them close with the enemy, or most of them shoot.</summary>
        private IEnumerator Settle(Vector3 at, Cavalry who, int count, bool shoots, bool last)
        {
            Vector3 home = PlaceOf(Player), towards = Flat(home - at).normalized;
            var pack = new Pack { Squad = Host.Raise(Sides.Raiders), Here = at, There = at, First = count };
            Vector3 aside = Quaternion.Euler(0f, Rng.Next(2) == 0 ? 90f : -90f, 0f) * towards;
            if (!Camps && Ground.TryPlace(Country.On(new Vector2(at.x + aside.x * Strays, at.z + aside.z * Strays)), true, out Vector3 there, 12f) && Ground.IsReachable(at, there, true))
            {
                pack.There = there;
            }

            List<Vector3> places = BattleGround.Ranks(Ground, at, towards, at, count, true, new List<Vector3>());
            for (int i = 0; i < count; i++)
            {
                Foe[] kinds = shoots && i % 3 != 0 ? who.Archers : who.Melee;
                Join(pack, last && i == 0 && who.Chief != null ? who.Chief : kinds[i % kinds.Length], places[i], towards);
                yield return null;
            }

            pack.Squad.Obey(SquadOrder.Hold, at, towards);
            _foes = who.Melee;
            _packs.Add(pack);
        }

        private void Join(Pack pack, Foe who, Vector3 place, Vector3 facing) => pack.Men.Add(Raise(pack.Squad, who, place, facing, $"Rider_{Enemies.Count + 1:00}"));

        /// <summary>His own, in squads of their kind behind him; whom he has hired come first.</summary>
        private IEnumerator DrawUp(int men, Cavalry who)
        {
            Company hired = JoinsHim();
            if (hired != null)
            {
                Troop.Add(hired.Squad);
            }

            (int melee, int archers, int heavy) = Shares(men);
            float back = 6f;
            int number = 0;
            foreach ((int count, Foe[] kinds) in new[] { (heavy, who.Heavy), (melee, who.Melee), (archers, who.Archers) })
            {
                int squads = Mathf.CeilToInt(count / 10f);
                for (int s = 0; s < squads; s++)
                {
                    int from = count * s / squads, size = count * (s + 1) / squads - from;
                    Squad squad = Host.Raise(Sides.Townsfolk);
                    (Vector3 at, Vector3 facing)? first = StandsAt(number);
                    List<Vector3> places = first == null ? Rank(size, true, back) : null;
                    for (int i = 0; i < size; i++)
                    {
                        (Vector3 at, Vector3 facing) = StandsAt(number) ?? (places[i], Ahead);
                        Came(Raise(squad, kinds[(from + i) % kinds.Length], at, facing), squad, number++);
                        yield return null;
                    }

                    squad.Obey(SquadOrder.Hold, first?.at ?? places[0], first?.facing ?? Ahead);
                    Troop.Add(squad);
                    if (kinds == who.Heavy)
                    {
                        Heavy.Add(squad);
                    }

                    back += 10f;
                }
            }

            _orders = Host.gameObject.AddComponent<PlayerOrders>();
            _orders.Take(Host, Player, Host.gameObject.AddComponent<Tactics>().Take(Host, Player, _ => true), Troop);
            Host.gameObject.AddComponent<OrdersHud>().Show(_orders, () => IsOver || Player.IsDead, () => MenuInput.ListHeld);
        }

        protected override void Begin()
        {
            _orders.enabled = true;
            _orders.Give(PlayerOrders.Command.Follow);
            Tell("他們跟著你　　1 跟我走　2 守準心指的地方　3 進攻　Tab 換一群人", 14f);
        }

        /// <summary>A line under the first one, for so long (s).</summary>
        protected void Tell(string what, float seconds) => (_tells, _tellsUntil) = (what, Time.time + seconds);

        // ------------------------------------------------------------------ while it goes on

        protected override void Look()
        {
            if (Player.IsDead && _orders.enabled)
            {
                _orders.Dismiss(); // they go on by themselves
                _fell = Time.time;
            }

            foreach (Pack pack in _packs)
            {
                See(pack);
            }

            Run();
            if (EnemiesStanding == 0)
            {
                AllDown();
            }
            else if (Player.IsDead && Time.time > _fell + WithoutHim)
            {
                Lose();
            }
        }

        private void See(Pack pack)
        {
            int standing = pack.Standing;
            if (standing == 0 || pack.Beaten)
            {
                return;
            }

            if (!pack.Roused)
            {
                Vector3 at = pack.Squad.Centre;
                bool seen = Apart(at, PlaceOf(Player)) < Sees && !Player.IsDead || standing < pack.Men.Count || Mates.Any(man => IsStanding(man) && Apart(at, man.transform.position) < Sees);
                if (seen)
                {
                    pack.Roused = true;
                    pack.Squad.Gallops = true;
                    pack.Squad.Release();
                    SiegeSounds.Play(SoundId.Horn, at, 1f, CueTuning.HornOfTheirs, matters: true);
                    return;
                }

                Vector3 end = pack.GoesThere ? pack.There : pack.Here;
                if (!Camps && Apart(at, end) < Turns)
                {
                    pack.GoesThere = !pack.GoesThere;
                    Vector3 next = pack.GoesThere ? pack.There : pack.Here;
                    pack.Squad.Obey(SquadOrder.Hold, next, Flat(next - end).sqrMagnitude > 1f ? Flat(next - end).normalized : Ahead);
                }

                return;
            }

            if (!Camps && pack != Last && Last.Standing > 0 && standing <= pack.First * RunsAt)
            {
                pack.Beaten = true;
                Tell("剩下的逃去報信了！追上他們，不然下一隊會有更多人", 6f);
                foreach (DuelistBrain man in pack.Men.Where(man => man != null && IsStanding(man.Self)))
                {
                    man.Hold(new Station { Place = Last.Here, Facing = Ahead, Leash = 0f, Races = true });
                    _runners.Add(man);
                }
            }
        }

        /// <summary>Those who are on their way to the last band. Whoever gets there stays with it, and others come.</summary>
        private void Run()
        {
            for (int i = _runners.Count - 1; i >= 0; i--)
            {
                DuelistBrain man = _runners[i];
                if (man == null || !IsStanding(man.Self))
                {
                    _runners.RemoveAt(i);
                    continue;
                }

                if (Last.Standing > 0 && Apart(PlaceOf(man.Self), Last.Here) > Told)
                {
                    continue;
                }

                _runners.RemoveAt(i);
                man.Hold(null);
                if (Last.Standing == 0)
                {
                    continue; // nobody is left to tell: he turns and fights
                }

                Last.Squad.Add(man);
                Last.Men.Add(man);
                Last.First++;
                Vector3 away = Flat(Last.Here - PlaceOf(Player)).normalized;
                List<Vector3> places = BattleGround.Ranks(Ground, Last.Here + away * 30f, -away, Last.Here, MoreForEach, true, new List<Vector3>());
                for (int k = 0; k < MoreForEach; k++)
                {
                    Join(Last, _foes[k % _foes.Length], places[k], -away);
                    Last.First++;
                }

                Tell($"有人逃到最後一隊了，他們多了 {MoreForEach} 個人", 6f);
            }
        }

        /// <summary>Nobody is left of them.</summary>
        protected virtual void AllDown() =>
            End(true, "外面清乾淨了", Player.IsDead ? "你倒下了，但你的人把他們追完了" : $"{Bands} 隊都解決了，還有 {MatesStanding} 個人跟你騎回來");

        protected override void Lose() => End(false, "任務失敗", MatesStanding == 0 ? "你們都倒下了" : "沒有你，剩下的人撤了回去");

        protected override string Says(List<Vector3> goals)
        {
            foreach (Pack pack in _packs)
            {
                if (pack.Standing > 0 && !pack.Beaten)
                {
                    goals.Add(pack.Squad.Centre);
                }
            }

            foreach (DuelistBrain man in _runners)
            {
                goals.Add(PlaceOf(man.Self));
            }

            return $"敵人 {EnemiesStanding} 人，{BandsLeft} / {Bands} 隊　　同伴 {MatesStanding} / {Mates.Count}";
        }

        protected override void Draw(GUIStyle line)
        {
            if (Time.time < _tellsUntil)
            {
                MenuStyle.Word(new Rect(0f, 78f, MenuStyle.Width, 32f), _tells, line, 0.75f);
            }
        }
    }
}
