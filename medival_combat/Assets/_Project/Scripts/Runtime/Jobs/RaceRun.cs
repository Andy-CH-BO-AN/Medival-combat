using System.Collections;
using System.Collections.Generic;
using System.Linq;
using MedievalCombat.AI;
using MedievalCombat.App;
using MedievalCombat.Career;
using MedievalCombat.Battles;
using MedievalCombat.Combat;
using MedievalCombat.Feedback;
using MedievalCombat.Mounts;
using UnityEngine;

namespace MedievalCombat.Jobs
{
    /// <summary>
    /// A race from the square far outside and back, from corner to corner of the <see cref="Country.Round"/>. At
    /// every corner a whole band of stragglers lies in wait for whoever comes by. In the town the road is closed for it: soldiers
    /// line it and nobody else sets foot on it (<see cref="Cordon"/>). Nobody may leave out a corner; whose mount is
    /// dead runs on, or takes one that has lost its rider. Prizes for the first three, and as always for what he strikes down.
    /// </summary>
    public sealed class RaceRun : Venture
    {
        /// <summary>He has been at a corner when he comes this near to it (m), and home.</summary>
        private const float There = 13f, Home = 8f;
        private const float CountsFrom = 3.5f;
        /// <summary>The stragglers mind only who comes this near to their corner (m).</summary>
        private const float Minds = 26f;
        private const int FewestStragglers = 20, MostStragglers = 30;
        /// <summary>They stand about it from so near to so far (m).</summary>
        private const float StandsFrom = 3f, StandsTo = 17f;
        /// <summary>Whoever is home clears the square: he goes to a place about so far behind it (m), and never this near.</summary>
        private const float HomeBehind = 16f, KeepsClear = 11f;
        /// <summary>A band keeps so far from the road that is lined (m), and two bands are never nearer to each other than this, or it is one.</summary>
        private const float FromTheRoad = StandsTo + 12f, BandsApart = StandsTo;
        /// <summary>The square is cleared this far round the start, and so far round everybody's place (m).</summary>
        private const float SquareClear = KeepsClear, PlaceClear = 1.5f;
        /// <summary>One of so many stragglers sits on a horse, where the others do.</summary>
        private const int OneRides = 5;
        /// <summary>What the first three get of what the race pays; whoever comes later gets nothing for his place.</summary>
        private static readonly float[] Prizes = { 1f, 0.5f, 0.25f };

        /// <summary>What they carry, by turns. Who they are and what they ride is anybody's guess.</summary>
        private static readonly (string weapon, string shield)[] Arms =
        {
            ("W_ArmingSword", "S_Shield"), ("W_Spear_OneHand", ""), ("W_HandAxe", ""), ("W_ArmingSword", ""), ("W_Mace", "S_Shield"),
        };

        /// <summary>One who runs against him.</summary>
        private sealed class Racer
        {
            public DuelistBrain Brain;
            public MeleeCombatant Man;
            /// <summary>The corner he makes for; as many as there are when he is home.</summary>
            public int Next;
        }

        private readonly List<Racer> _racers = new List<Racer>();
        private readonly List<Vector3> _corners = new List<Vector3>(), _homes = new List<Vector3>();
        private readonly List<List<Vector3>> _ways = new List<List<Vector3>>();
        private readonly FightSignals _signals = new FightSignals();
        private float _startsAt = float.PositiveInfinity;
        private bool _off;

        /// <summary>The corner the player makes for, and how many there are, home being the last.</summary>
        public int Next { get; private set; }
        protected override bool TellsSides => true;
        protected override bool HasRivals => true;
        public int Corners => _corners.Count;
        public Vector3 CornerAt(int number) => _corners[number];
        /// <summary>The road that is kept clear for it.</summary>
        public RaceLane Lane { get; private set; }
        /// <summary>The gong has gone.</summary>
        public bool IsOff => _off;
        /// <summary>His place as they are now, the first being 1.</summary>
        public int Place => 1 + _racers.Count(IsBefore);
        private float Clock => _off ? Time.time - _startsAt : 0f;

        protected override IEnumerator Prepare()
        {
            Job job = Duty.Job;
            bool rides = !job.OnFoot;
            Vector3 start = PlaceOf(Player);
            foreach (Vector2 corner in Country.Round)
            {
                if (Country.TryPlace(Ground, corner, rides, out Vector3 place))
                {
                    _corners.Add(place);
                }
                else
                {
                    Debug.LogWarning($"[RaceRun] nobody gets to {corner} from the square of {Country.Name}");
                }
            }

            List<Vector3> places = Rank(job.Racers, rides, 0f);
            _homes.AddRange(BattleGround.Ranks(Ground, start - Ahead * HomeBehind, Ahead, start, job.Racers * 2, rides, new List<Vector3>()).Where(place => Apart(place, start) > KeepsClear));
            CloseTheRoad(start, places, rides);
            yield return gameObject.AddComponent<Cordon>().Draw(Lane, Ground, Player);
            yield return LieInWait(rides);
            _corners.Add(start);
            Squad field = Host.Raise(Sides.Townsfolk);
            Stock stock = Stock.Found;
            for (int i = 0; i < job.Racers; i++)
            {
                (string weapon, string shield) = Arms[i % Arms.Length];
                DuelistBrain brain = Raise(field, new Foe(stock.Soldiers.Id(Rng.Next(stock.Soldiers.Count)), weapon, shield, rides ? stock.Mounts.Id(Rng.Next(stock.Mounts.Count) + 1) : ""), places[i], Ahead, $"Racer_{i + 1}");
                brain.Hold(new Station { Place = places[i], Facing = Ahead, Leash = 0f });
                _racers.Add(new Racer { Brain = brain, Man = brain.GetComponent<MeleeCombatant>() });
                yield return null;
            }

            Host.gameObject.AddComponent<Thrift>().Watch(Mates.Concat(Enemies)); // there are as many as in a battle
        }

        /// <summary>The way all of them will take, from the square round all corners and back: out of the town and in again it is lined.</summary>
        private void CloseTheRoad(Vector3 start, List<Vector3> places, bool rides)
        {
            Lane = new RaceLane((from, way, far) => Ground.TryPlace(from, false, out Vector3 on, 1f) ? Ground.ClearFor(on, way, far, false) : 0f,
                at => Ground.TryPlace(at, false, out Vector3 on) ? on.y : at.y);
            for (int c = 0; c <= _corners.Count; c++)
            {
                Vector3 from = c > 0 ? _corners[c - 1] : start, to = c < _corners.Count ? _corners[c] : start;
                bool home = c == _corners.Count && c > 0;
                var way = new List<Vector3>();
                Ground.TryFindWay(home ? to : from, home ? from : to, rides, way); // from the square in either case
                way.Insert(0, home ? to : from);
                _ways.Add(way);
                if (c > 0 && !home)
                {
                    Lane.Close(way);
                }
                else if (!Lane.CloseThrough(way, Country.Gates) && Country.Gates.Length > 0)
                {
                    Debug.LogWarning($"[RaceRun] the way {(home ? "back into" : "out of")} {Country.Name} goes through no gate");
                }
            }

            Lane.CloseRound(start, SquareClear);
            places.Concat(_homes).ToList().ForEach(place => Lane.CloseRound(place, PlaceClear));
            Lane.LineUp();
        }

        /// <summary>
        /// Where the band of this corner lies in wait: at the corner, but where that is too near to the soldiers by the gate, further out on
        /// the way; null: there it would be on top of the next one.
        /// </summary>
        private Vector3? AmbushAt(int c)
        {
            bool first = c < _corners.Count - c - 1;
            List<Vector3> way = _ways[first ? c + 1 : c];
            for (float far = 0f; ; far += 1f)
            {
                Vector3? at = Along(way, far, backwards: !first);
                if (at == null || _corners.Where((_, other) => other != c).Any(other => far > 0f && Apart(other, at.Value) < BandsApart))
                {
                    return null;
                }

                if (Lane.Ends.All(end => Apart(end, at.Value) >= FromTheRoad))
                {
                    return far > 0f ? at : _corners[c];
                }
            }
        }

        /// <summary>The place so many metres along this way, or from its end; null: it is not that long.</summary>
        private static Vector3? Along(List<Vector3> way, float metres, bool backwards)
        {
            for (int i = 1; i < way.Count; i++)
            {
                Vector3 from = way[backwards ? way.Count - i : i - 1], to = way[backwards ? way.Count - i - 1 : i];
                float length = Vector3.Distance(from, to);
                if (metres <= length)
                {
                    return Vector3.Lerp(from, to, length > 0f ? metres / length : 0f);
                }

                metres -= length;
            }

            return null;
        }

        /// <summary>At every corner outside, on foot most of them.</summary>
        private IEnumerator LieInWait(bool rides)
        {
            Foe[] kinds = Stragglers(Country);
            for (int c = 0; c < _corners.Count; c++)
            {
                if (AmbushAt(c) is not Vector3 middle)
                {
                    continue;
                }

                Squad band = Host.Raise(Sides.Raiders);
                int count = Rng.Next(FewestStragglers, MostStragglers + 1);
                float turn = (float)Rng.NextDouble() * 360f;
                Vector3 from = c > 0 ? _corners[c - 1] : PlaceOf(Player);
                for (int i = 0; i < count; i++)
                {
                    Foe kind = kinds[Rng.Next(kinds.Length)];
                    bool mounted = rides && Rng.Next(OneRides) == 0;
                    // Evenly all over the ground about it, as the seeds lie in a sunflower.
                    float far = Mathf.Lerp(StandsFrom, StandsTo, Mathf.Sqrt((i + 0.5f) / count));
                    Vector3 wanted = middle + Quaternion.Euler(0f, turn + i * 137.5f, 0f) * Vector3.forward * far;
                    if (!Ground.TryPlace(wanted, mounted, out Vector3 place))
                    {
                        continue;
                    }

                    Raise(band, mounted ? new Foe(kind.Look, kind.Weapon, kind.Shield, "Horse") : kind, place, Flat(from - place).normalized, $"Straggler_{Enemies.Count + 1:00}")
                        .Hold(new Station { Place = place, Facing = Flat(from - place).normalized, Leash = Mathf.Min(Minds, FromTheLined(place)) });
                    yield return null;
                }
            }
        }

        /// <summary>How far this is from where the soldiers stand: whoever runs there is safe.</summary>
        private float FromTheLined(Vector3 place) => Lane.Ends.Count > 0 ? Lane.Ends.Min(end => Apart(end, place)) : Minds;

        private static readonly Foe[] Robbers =
        {
            new Foe("Soldier_Bandit", "W_ArmingSword"), new Foe("Soldier_Bandit", "W_Spear_TwoHand"), new Foe("Soldier_Bandit", "W_HuntingBow"), new Foe("Soldier_Bandit", "W_HandAxe", "S_BerserkerShield"),
        };

        private static readonly Foe[] Barbarians =
        {
            new Foe("Soldier_NordicWarrior", "W_Spear_TwoHand"), new Foe("Soldier_VikingSoldierA", "W_HandAxe", "S_DragonShield"), new Foe("Soldier_NordicWarrior", "W_HuntingBow"), new Foe("Soldier_VikingSoldierA", "W_ArmingSword", "S_DragonShield"),
        };

        /// <summary>One of each with everything they ride and carry.</summary>
        public static IEnumerable<Foe> Each() => Arms.Select(arms => new Foe("Soldier_Bandit", arms.weapon, arms.shield, "Horse")).Concat(Robbers).Concat(Barbarians);

        /// <summary>Who roams about outside this place, on foot.</summary>
        internal static Foe[] Stragglers(Country country) => country.Field == Modes.DuelField.Colosseum ? Barbarians : Robbers;

        protected override void Begin()
        {
            Hold(true); // until the gong
            _startsAt = Time.time + CountsFrom;
        }

        protected override void Look()
        {
            if (!_off)
            {
                _signals.CountDown(Mathf.Max(0f, _startsAt - Time.time), PlaceOf(Player));
                if (Time.time < _startsAt)
                {
                    return;
                }

                _off = true;
                Hold(false);
                _racers.ForEach(Send);
            }

            foreach (Racer one in _racers)
            {
                if (IsStanding(one.Man) && one.Next < Corners && IsAt(one.Man, one.Next))
                {
                    one.Next++;
                    Send(one);
                }
            }

            if (!Player.IsDead && IsAt(Player, Next) && ++Next >= Corners)
            {
                Finish();
            }
        }

        private bool IsAt(MeleeCombatant man, int corner) => Apart(PlaceOf(man), _corners[corner]) < (corner == Corners - 1 ? Home : There);

        /// <summary>On to the next corner; whoever is home makes room for those who come after him.</summary>
        private void Send(Racer one)
        {
            bool home = one.Next >= Corners;
            Vector3 from = PlaceOf(one.Man), goal = home ? _homes.Count > 0 ? _homes[_racers.IndexOf(one) % _homes.Count] : from : _corners[one.Next];
            one.Brain.Hold(new Station { Place = goal, Facing = Apart(goal, from) > 1f ? Flat(goal - from).normalized : Ahead, Leash = 0f, Races = !home });
        }

        private bool IsBefore(Racer one) => IsStanding(one.Man)
            && (one.Next > Next || (one.Next == Next && Next < Corners && Apart(PlaceOf(one.Man), _corners[Next]) < Apart(PlaceOf(Player), _corners[Next])));

        private void Finish()
        {
            int place = 1 + _racers.Count(one => one.Next >= Corners);
            float time = Clock;
            Duty.Score.Share = place <= Prizes.Length ? Prizes[place - 1] : 0f;
            bool best = PlayerCareer.Current.RememberTime(Duty.Job.Id, time);
            string says = place <= Prizes.Length ? $"{Written(time)} 跑回廣場" : $"{Written(time)} 跑回廣場。前三名才有獎金";
            End(true, $"第 {place} 名", says + (best ? "。這是你在這裡最快的一次" : ""));
        }

        protected override void Lose() => End(false, "你沒跑完", $"倒在第 {Next + 1} 個檢查點之前。路上殺敵的錢照給");

        /// <summary>Minutes and seconds.</summary>
        public static string Written(float seconds) => $"{Mathf.FloorToInt(seconds / 60f)} 分 {Mathf.FloorToInt(seconds % 60f):00} 秒";

        protected override string Says(List<Vector3> goals)
        {
            goals.Add(_corners[Mathf.Min(Next, Corners - 1)]);
            if (!_off)
            {
                return Duty.Job.OnFoot ? "鑼聲一響就跑" : "鑼聲一響就出發";
            }

            string to = Next >= Corners - 1 ? "回到廣場" : $"檢查點 {Next} / {Corners - 1}";
            string lost = !Duty.Job.OnFoot && Player.Ride == null ? "　　用跑的，或找一匹沒人騎的" : "";
            return $"第 {Place} / {_racers.Count(one => IsStanding(one.Man)) + 1} 名　　{to}　　{Written(Clock)}{lost}";
        }

        protected override void Draw(GUIStyle line)
        {
            if (!_off)
            {
                MenuStyle.Word(new Rect(0f, MenuStyle.Height * 0.3f, MenuStyle.Width, 60f), Mathf.CeilToInt(_startsAt - Time.time).ToString(), line, MenuStyle.Gold);
            }
        }
    }
}
