using System.Collections;
using System.Collections.Generic;
using System.Linq;
using MedievalCombat.AI;
using MedievalCombat.App;
using MedievalCombat.Battles;
using MedievalCombat.Combat;
using MedievalCombat.Feedback;
using MedievalCombat.Sieges;
using UnityEngine;

namespace MedievalCombat.Jobs
{
    /// <summary>
    /// A merchant goes with his wagons from the square far outside, and the player sees them there. They go at their own
    /// pace, wait for him if he falls behind, and stand still while there are robbers about. Three times somebody lies in
    /// wait: on foot before them, with bows beside the road, or on horses from behind. Some of those do not fight: they
    /// make off with a crate, and whoever strikes them down has it back. It is won when the merchant gets there alive, and
    /// what is left of his goods decides how much of the pay there is.
    /// </summary>
    public sealed class EscortRun : Venture
    {
        private const int Wagons = 3, Guards = 10, Ambushes = 3;
        /// <summary>From one wagon to the next, and how fast they go (m, m/s), and how fast they get going (m/s²).</summary>
        private const float Gap = 10f, Pace = 3.4f, Gathers = 1.6f;
        /// <summary>The last of them stands so far before the player when they set out (m).</summary>
        private const float InFront = 7f;
        /// <summary>With robbers this near they stand still (m), and if none has come nearer than that for so long (s), they go on.</summary>
        private const float Danger = 40f, AtThem = 16f, WaitsAtMost = 25f;
        /// <summary>He may be so far from the nearest wagon (m), and the merchant so far from his own.</summary>
        private const float Waits = 45f, WaitsForHim = 18f;
        /// <summary>The first who lie in wait are so far along the way where there is no gate (m), and the last so far before its end.</summary>
        private const float FirstAt = 70f, LastBefore = 35f;
        /// <summary>A thief stands so near the boards (m), for so long (s), and is gone once he is so far away with it (m).</summary>
        private const float Reaches = 1.7f, Loads = 2.5f, Gone = 75f;
        /// <summary>The thieves let the others begin, and come so long after them (s).</summary>
        private const float LetsThemBegin = 5f;
        /// <summary>One blow takes no more than this part of the merchant's life: the player can still get to him.</summary>
        private const float SparesHim = 0.08f;
        /// <summary>With no robbers about he binds his wounds: this part of his life comes back in a second.</summary>
        private const float Recovers = 0.05f;
        /// <summary>A robber is told anew where the wagon is so often (s).</summary>
        private const float TellsEvery = 0.5f;
        /// <summary>Somebody in the way is waited for so long (s).</summary>
        private const float WaitsForSomebody = 3f;
        /// <summary>Whoever loses all goods but brings the merchant home still has this part of the pay.</summary>
        private const float ForHisLife = 0.4f;

        private static readonly Foe Trader = new Foe("Soldier_RomanStatesman", "W_ArmingSword");

        private enum Trap { OnFoot, Bows, Riders }

        /// <summary>One of those who lie in wait.</summary>
        private sealed class Robber
        {
            public DuelistBrain Brain;
            public MeleeCombatant Man;
            /// <summary>He is after the crates, and not after anybody's blood.</summary>
            public bool Steals;
            public Wagon Wagon;
            /// <summary>He has had his hands on the crates so long (s).</summary>
            public float Loading;
            /// <summary>What he has on his back.</summary>
            public GameObject Crate;
        }

        private sealed class Ambush
        {
            public Trap Kind;
            /// <summary>It lies beside the way here (m along it).</summary>
            public float At;
            public readonly List<Robber> Men = new List<Robber>();
            public bool Sprung;
            /// <summary>Then its thieves set out.</summary>
            public float ThievesAt;
        }

        private readonly List<Wagon> _wagons = new List<Wagon>();
        private readonly List<Ambush> _ambushes = new List<Ambush>();
        private readonly List<DuelistBrain> _guards = new List<DuelistBrain>();
        private readonly List<MeleeCombatant> _around = new List<MeleeCombatant>();
        private CartWay _way;
        private DuelistBrain _merchant;
        private float _speed, _closeAt = float.NegativeInfinity, _tellsAt, _mendsAt, _blockedSince = float.PositiveInfinity;
        private string _stands = string.Empty;

        protected override bool TellsSides => true;
        /// <summary>The horse of the first wagon is so far along the way (m).</summary>
        public float Head { get; private set; }
        public CartWay Way => _way;
        public IReadOnlyList<Wagon> Train => _wagons;
        public MeleeCombatant Merchant => _merchant != null ? _merchant.Self : null;
        public int Cargo => _wagons.Sum(wagon => wagon.Cargo);
        public int CargoAtFirst => Wagons * Wagon.Crates;
        /// <summary>How many of the places where somebody lay in wait are behind them.</summary>
        public int Sprung => _ambushes.Count(one => one.Sprung);
        /// <summary>Why they stand; empty: they go on.</summary>
        public string Stands => _stands;

        /// <summary>One of each with what they carry, for whoever wants to know that it is all there.</summary>
        public static IEnumerable<Foe> Each() => new[] { Trader };

        // ------------------------------------------------------------------ before they set out

        protected override IEnumerator Prepare()
        {
            List<Vector3> corners = FindTheWay(out float outside);
            _way = new CartWay(corners, (from, way, far) => Ground.TryPlace(from, true, out Vector3 on, 1f) ? Ground.ClearFor(on, way, far, true) : far,
                at => Ground.TryPlace(at, true, out Vector3 on, 3f) ? on.y : at.y);
            Head = InFront + (Wagons - 1) * Gap + Wagon.Shafts;
            Stock stock = Stock.Found;
            for (int i = 0; i < Wagons; i++)
            {
                _wagons.Add(Wagon.Make($"Wagon_{i + 1}", Host.transform, stock.Materials, stock.Mounts.Prefab(stock.Mounts.Find("Horse"))));
            }

            Roll(0f);
            yield return null;
            JoinsHim(hides: () => IsOver || Player.IsDead);
            Squad caravan = Host.Raise(Sides.Townsfolk);
            _merchant = Raise(caravan, Trader, Near(Hides(null)), Ahead, "Merchant");
            _merchant.Self.Health.MostAtOnce = SparesHim;
            _merchant.Hold(new Station { Place = _merchant.transform.position, Facing = Ahead, Leash = 1f });
            Cavalry ours = Cavalry.From(Duty.Job.Field);
            for (int i = 0; i < Guards; i++)
            {
                Foe one = i % 3 == 2 ? ours.Archers[i % ours.Archers.Length] : ours.Melee[i % ours.Melee.Length];
                DuelistBrain guard = Raise(caravan, new Foe(one.Look, one.Weapon, one.Shield), Near(PlaceOfGuard(i)), Ahead, $"Guard_{i + 1}");
                guard.Hold(new Station { Place = guard.transform.position, Facing = Ahead, Leash = 22f });
                _guards.Add(guard);
                yield return null;
            }

            yield return LieInWait(Mathf.Max(FirstAt, outside));
        }

        /// <summary>From the square round the first half of the country, corner by corner.</summary>
        /// <param name="outside">So far along it they are out of the gate (m); 0: there is none.</param>
        private List<Vector3> FindTheWay(out float outside)
        {
            Vector3 at = PlaceOf(Player);
            var way = new List<Vector3> { at };
            var leg = new List<Vector3>();
            outside = 0f;
            for (int i = 0; i <= Country.Round.Length / 2; i++)
            {
                if (!Country.TryPlace(Ground, Country.Round[i], true, out Vector3 corner) || !Ground.TryFindWay(at, corner, true, leg))
                {
                    Debug.LogWarning($"[EscortRun] no wagon gets to {Country.Round[i]} from the square of {Country.Name}");
                    continue;
                }

                way.AddRange(leg);
                at = corner;
                if (i == 0 && Country.Gates.Length > 0)
                {
                    for (int c = 1; c < way.Count; c++)
                    {
                        outside += Apart(way[c - 1], way[c]);
                    }
                }
            }

            return way;
        }

        /// <summary>Three bands beside the way, each of another kind and never twice in the same order.</summary>
        private IEnumerator LieInWait(float from)
        {
            Trap[] kinds = new[] { Trap.OnFoot, Trap.Bows, Trap.Riders }.OrderBy(_ => Rng.Next()).ToArray();
            float to = _way.Length - LastBefore, each = (to - from) / Ambushes;
            for (int i = 0; i < Ambushes; i++)
            {
                var ambush = new Ambush { Kind = kinds[i % kinds.Length], At = from + each * (i + 0.3f + (float)Rng.NextDouble() * 0.4f) };
                _ambushes.Add(ambush);
                Squad band = Host.Raise(Sides.Raiders);
                Foe[] foot = RaceRun.Stragglers(Country).Where(foe => !foe.Weapon.Contains("Bow")).ToArray(), bows = RaceRun.Stragglers(Country).Where(foe => foe.Weapon.Contains("Bow")).ToArray();
                Foe[] riders = Cavalry.Outside(Duty.Job.Field).Melee;
                int count = Duty.Job.Raiders / Ambushes;
                for (int m = 0; m < count; m++)
                {
                    bool steals = m % 3 == 2;
                    bool shoots = ambush.Kind == Trap.Bows && m % 2 == 0, rides = ambush.Kind == Trap.Riders && !steals;
                    Foe who = rides ? riders[m % riders.Length] : shoots ? bows[m % bows.Length] : foot[m % foot.Length];
                    if (!TryHide(ambush, m, count, shoots, rides, out Vector3 place))
                    {
                        continue;
                    }

                    Vector3 road = Flat(_way.At(ambush.At) - place).normalized;
                    DuelistBrain brain = Raise(band, who, place, road, $"Robber_{Enemies.Count + 1:00}");
                    brain.Hold(new Station { Place = place, Facing = road, Leash = 8f });
                    ambush.Men.Add(new Robber { Brain = brain, Man = brain.Self, Steals = steals && !rides });
                    yield return null;
                }
            }
        }

        /// <summary>Beside the way, out of the wagons' sight as far as the land allows: those on foot a little ahead, riders far off and behind.</summary>
        private bool TryHide(Ambush ambush, int number, int count, bool shoots, bool rides, out Vector3 place)
        {
            float off = rides ? 48f : shoots ? 27f : 16f, along = rides ? -18f : 14f;
            float side = number % 2 == 0 ? 1f : -1f;
            for (int i = 0; i < 6; i++)
            {
                float far = Mathf.Max(5f, off - i / 2 * off * 0.3f) + number / 2 % 3 * 2.2f;
                Vector3 on = _way.At(ambush.At + along + (number - count * 0.5f) * (rides ? 2.6f : 1.5f));
                Vector3 wanted = on + CartWay.Right(_way.Ahead(ambush.At + along)) * (far * (i % 2 == 0 ? side : -side));
                if (Ground.TryPlace(Country.On(new Vector2(wanted.x, wanted.z)), rides, out place, 5f) && Ground.IsReachable(place, on, rides))
                {
                    return true;
                }
            }

            place = default;
            return false;
        }

        protected override void Begin()
        {
            Tell("商隊出發了，跟好他們　　離太遠他們會停下來等你", 9f);
            SiegeSounds.Play(SoundId.Horn, _wagons[0].transform.position, 0.8f, 1.1f, matters: true);
        }

        // ------------------------------------------------------------------ where everybody belongs

        private Vector3 Near(Vector3 place) => Ground.TryPlace(place, false, out Vector3 on, 4f) ? on : place;

        private Vector3 PlaceOfGuard(int number)
        {
            Wagon wagon = _wagons[number / 2 % _wagons.Count];
            return wagon.Beside(number % 2 == 0 ? 2.5f : -2.5f, number < _wagons.Count * 2 ? 1.2f : -1.6f);
        }

        /// <summary>Beside his wagon on the way; in a fight with the wagon between him and this one.</summary>
        private Vector3 Hides(MeleeCombatant from)
        {
            Wagon wagon = _wagons[0];
            float side = from == null || wagon.transform.InverseTransformPoint(PlaceOf(from)).x <= 0f ? 1f : -1f;
            return wagon.Beside(side * 1.9f, from == null ? 1.8f : 0f);
        }

        private Wagon NearestTo(Vector3 at) => _wagons.OrderBy(wagon => wagon.FarFrom(at)).First();

        private float FarFromAll(Vector3 at) => _wagons.Min(wagon => wagon.FarFrom(at));

        // ------------------------------------------------------------------ while it goes on

        protected override void Look()
        {
            if (!IsStanding(Merchant))
            {
                End(false, "商人死了", $"車隊停在離目的地 {Left:0} 公尺的地方。殺敵的錢照給");
                return;
            }

            Spring();
            MeleeCombatant nearest = See(out float near);
            _stands = WhyTheyStand(near);
            _speed = Mathf.MoveTowards(_speed, _stands.Length > 0 ? 0f : Pace, Gathers * (_stands.Length > 0 ? 3f : 1f) * Time.deltaTime);
            float gone = Mathf.Min(_speed * Time.deltaTime, Left);
            Head += gone;
            Roll(gone);
            if (near >= Danger && Time.time >= _mendsAt)
            {
                _mendsAt = Time.time + 1f;
                Merchant.Health.Mend(Merchant.Health.Max * Recovers);
            }

            Keep(nearest != null && near < Danger ? nearest : null);
            if (Left <= 0.05f)
            {
                Arrive();
            }
        }

        /// <summary>How far they still have to go (m).</summary>
        public float Left => Mathf.Max(0f, _way.Length - Head);

        private void Roll(float gone)
        {
            for (int i = 0; i < _wagons.Count; i++)
            {
                _wagons[i].Follow(_way, Head - i * Gap, gone, _speed, Time.deltaTime);
            }
        }

        private string WhyTheyStand(float near)
        {
            if (near < AtThem)
            {
                _closeAt = Time.time;
            }

            if (near < Danger && Time.time < _closeAt + WaitsAtMost)
            {
                return "有強盜！車隊停下來了";
            }

            if (!Player.IsDead && FarFromAll(PlaceOf(Player)) > Waits)
            {
                return "商人在等你";
            }

            if (_wagons[0].FarFrom(Merchant.transform.position) > WaitsForHim)
            {
                return "車隊在等商人";
            }

            if (!IsSomebodyInTheWay())
            {
                _blockedSince = float.PositiveInfinity;
                return string.Empty;
            }

            _blockedSince = Mathf.Min(_blockedSince, Time.time);
            return Time.time < _blockedSince + WaitsForSomebody ? "前面有人擋路" : string.Empty;
        }

        /// <summary>Before one of the horses.</summary>
        private bool IsSomebodyInTheWay()
        {
            const float before = 3.4f, close = 1.8f, aside = 1.1f, tall = 2f;
            foreach (Wagon wagon in _wagons)
            {
                Transform horse = wagon.Horse;
                Crowd.Near(horse.position, before + 1f, _around);
                foreach (MeleeCombatant one in _around)
                {
                    Vector3 own = horse.InverseTransformPoint(PlaceOf(one));
                    float from = _guards.Exists(guard => guard != null && guard.Self == one) ? close : before; // his own men are on their way past
                    if (!one.IsDead && own.z > 0.8f && own.z < from && Mathf.Abs(own.x) < aside && Mathf.Abs(own.y) < tall) // not on the gate above
                    {
                        return true;
                    }
                }
            }

            return false;
        }

        // ------------------------------------------------------------------ the robbers

        /// <summary>They come out when the wagons are there, or when somebody has found them.</summary>
        private void Spring()
        {
            // One band at a time: with the last one still at the wagons, a stray arrow does not call the next. They defend themselves where they are.
            bool fights = _ambushes.Any(ambush => ambush.Sprung && ambush.Men.Any(one => one.Crate == null && IsStanding(one.Man) && FarFromAll(PlaceOf(one.Man)) < Danger));
            foreach (Ambush ambush in _ambushes)
            {
                if (ambush.Sprung || (Head < ambush.At && (fights || !ambush.Men.Any(IsFound))))
                {
                    continue;
                }

                ambush.Sprung = true;
                ambush.ThievesAt = Time.time + LetsThemBegin;
                _closeAt = Time.time;
                foreach (Robber one in ambush.Men.Where(one => IsStanding(one.Man)))
                {
                    one.Wagon = one.Steals ? _wagons[Rng.Next(_wagons.Count)] : NearestTo(PlaceOf(one.Man));
                    if (!one.Steals)
                    {
                        one.Brain.Hold(null);
                        Send(one);
                    }
                }

                SiegeSounds.Play(SoundId.Horn, _way.At(ambush.At), 1f, CueTuning.HornOfTheirs, matters: true);
                Tell(ambush.Kind == Trap.Riders ? "後面有人騎馬追上來！" : ambush.Kind == Trap.Bows ? "路邊有弓手！" : "有埋伏！", 5f);
            }
        }

        /// <summary>The player has come upon him, or has hit him. What a guard does far from the wagons gives nobody away.</summary>
        private bool IsFound(Robber one)
        {
            const float sees = 18f;
            return (one.Man != null && one.Man.Health.HasLastHit && one.Man.Health.LastHit.Attacker == Player.gameObject)
                || (IsStanding(one.Man) && !Player.IsDead && Apart(PlaceOf(one.Man), PlaceOf(Player)) < sees);
        }

        private void Send(Robber one)
        {
            Vector3 place = one.Crate != null ? RunsTo(one) : one.Steals ? one.Wagon.Tail : one.Wagon.Beside(one.Wagon.transform.InverseTransformPoint(PlaceOf(one.Man)).x > 0f ? 3f : -3f, 1f);
            place = Ground.TryPlace(place, one.Man.Ride != null, out Vector3 on, 6f) ? on : place;
            if (one.Brain.Errand != null && one.Brain.Errand.Leaves == one.Steals)
            {
                (one.Brain.Errand.Before, one.Brain.Errand.Place) = (place, place);
            }
            else
            {
                one.Brain.Errand = new Errand { Before = place, Place = place, Leaves = one.Steals };
            }
        }

        /// <summary>Away from the wagons, on over the land as long as it goes on.</summary>
        private Vector3 RunsTo(Robber one)
        {
            Vector3 at = PlaceOf(one.Man), away = Flat(at - one.Wagon.transform.position).normalized;
            away = away.sqrMagnitude > 0.01f ? away : -_wagons[0].transform.forward;
            foreach (float turn in new[] { 0f, 35f, -35f, 75f, -75f, 120f, -120f })
            {
                Vector3 to = at + Quaternion.Euler(0f, turn, 0f) * away * 28f;
                if (Ground.TryPlace(Country.On(new Vector2(to.x, to.z)), false, out Vector3 place, 6f) && Ground.IsReachable(at, place, false))
                {
                    return place;
                }
            }

            return at;
        }

        /// <summary>What they are all doing; who is the nearest of them to the wagons, but for those who are running away.</summary>
        private MeleeCombatant See(out float near)
        {
            MeleeCombatant nearest = null;
            near = float.PositiveInfinity;
            bool tells = Time.time >= _tellsAt;
            _tellsAt = tells ? Time.time + TellsEvery : _tellsAt;
            foreach ((Ambush ambush, Robber one) in _ambushes.Where(ambush => ambush.Sprung).SelectMany(ambush => ambush.Men, (ambush, one) => (ambush, one)))
            {
                if (!IsStanding(one.Man))
                {
                    BringBack(one);
                    continue;
                }

                bool waits = one.Steals && Time.time < ambush.ThievesAt;
                if (one.Steals && !waits)
                {
                    Steal(one);
                }

                if (one.Man == null)
                {
                    continue; // he has got away with it
                }

                if (tells && !waits)
                {
                    if (one.Brain.Station != null)
                    {
                        one.Brain.Hold(null);
                    }

                    Send(one);
                }

                float far = FarFromAll(PlaceOf(one.Man));
                if (one.Crate == null && far < near)
                {
                    (near, nearest) = (far, one.Man);
                }
            }

            return nearest;
        }

        private void Steal(Robber one)
        {
            Vector3 at = one.Man.transform.position;
            if (one.Crate != null)
            {
                if (FarFromAll(at) > Gone)
                {
                    FighterPick.Remove(one.Man);
                    (one.Man, one.Crate) = (null, null);
                    Tell($"一箱貨被搬走了，還剩 {Cargo} 箱", 5f);
                }

                return;
            }

            if (one.Wagon.Cargo == 0)
            {
                Wagon other = _wagons.Where(wagon => wagon.Cargo > 0).OrderBy(wagon => wagon.FarFrom(at)).FirstOrDefault();
                if (other == null)
                {
                    one.Steals = false; // there is nothing left: he fights like the others
                    return;
                }

                one.Wagon = other;
            }

            one.Loading = one.Wagon.FarFrom(at) < Reaches && one.Brain.Opponent == null ? one.Loading + Time.deltaTime : 0f;
            if (one.Loading < Loads || !one.Wagon.Take())
            {
                return;
            }

            one.Crate = Wagon.MakeCrate(one.Man.transform, Stock.Found.Materials, one.Man.name.Length);
            one.Crate.transform.localPosition = new Vector3(0f, 1.02f, -0.44f);
            SiegeSounds.Play(SoundId.HitWood, at + Vector3.up, 0.9f, 0.8f, matters: true);
            Tell("有人扛走一箱貨！打倒他就拿得回來", 5f);
            Send(one);
        }

        /// <summary>He has fallen with a crate on his back.</summary>
        private void BringBack(Robber one)
        {
            if (one.Crate == null)
            {
                return;
            }

            Destroy(one.Crate);
            one.Crate = null;
            (_wagons.FirstOrDefault(wagon => wagon == one.Wagon && wagon.Cargo < Wagon.Crates) ?? _wagons.First(wagon => wagon.Cargo < Wagon.Crates)).GiveBack();
            Tell($"搶回一箱貨，車上有 {Cargo} 箱", 4f);
        }

        // ------------------------------------------------------------------ his own

        /// <summary>The merchant and the guards go along with the wagons.</summary>
        private void Keep(MeleeCombatant enemy)
        {
            Vector3 ahead = _wagons[0].transform.forward;
            Put(_merchant, Hides(enemy), ahead);
            for (int i = 0; i < _guards.Count; i++)
            {
                if (_guards[i] != null && IsStanding(_guards[i].Self))
                {
                    Put(_guards[i], PlaceOfGuard(i), ahead);
                }
            }
        }

        private void Put(DuelistBrain man, Vector3 place, Vector3 facing)
        {
            if (Ground.TryPlace(place, false, out Vector3 on, 2f))
            {
                (man.Station.Place, man.Station.Facing) = (on, facing);
            }
        }

        private void Arrive()
        {
            int lost = CargoAtFirst - Cargo;
            Duty.Score.Share = Share(Cargo, CargoAtFirst);
            End(true, "商隊平安到了", lost == 0 ? "一箱貨都沒少。商人數了兩遍，笑著把錢袋交給你" : $"商人還活著，{CargoAtFirst} 箱貨剩 {Cargo} 箱。少了的從你的酬勞裡扣");
        }

        /// <summary>How much of the pay there is with so many crates left.</summary>
        public static float Share(int cargo, int atFirst) => ForHisLife + (1f - ForHisLife) * cargo / atFirst;

        protected override void Lose() => End(false, "商隊沒到", "護衛全倒下了。殺敵的錢照給");

        protected override string Says(List<Vector3> goals)
        {
            goals.Add(Player.IsDead || FarFromAll(PlaceOf(Player)) < Waits * 0.6f ? _way.At(_way.Length) : _wagons[0].transform.position + Vector3.up);
            foreach (Robber one in _ambushes.SelectMany(ambush => ambush.Men))
            {
                if (one.Crate != null && IsStanding(one.Man))
                {
                    goals.Add(one.Man.transform.position);
                }
            }

            return $"貨 {Cargo} / {CargoAtFirst} 箱　　離目的地 {Left:0} 公尺" + (_stands.Length > 0 ? $"　　{_stands}" : "");
        }
    }
}
