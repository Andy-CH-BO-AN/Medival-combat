using System.Collections;
using System.Collections.Generic;
using System.Linq;
using MedievalCombat.AI;
using MedievalCombat.App;
using MedievalCombat.Arena;
using MedievalCombat.Battles;
using MedievalCombat.Combat;
using MedievalCombat.Feedback;
using MedievalCombat.Mounts;
using MedievalCombat.Sieges;
using UnityEngine;
using C = MedievalCombat.Arena.RomanCityLayout;
using L = MedievalCombat.Arena.ColosseumLayout;

namespace MedievalCombat.Jobs
{
    /// <summary>
    /// Three hundred Roman horse against an army of five hundred Germans. In the arena he, the officers and the heavy ones hear the
    /// senator and swear the oath; they ride out through the tunnel, the others fall in behind, and in four lanes
    /// they go down the street and out of the gate past a cheering crowd. Before the gate they draw up, ride to the
    /// enemy together, gather before him and charge. When nobody of his is left they lead home who is still alive.
    /// Who stands where is the <see cref="CampaignPlan"/>; the fight is in the other half of this class.
    /// </summary>
    public sealed partial class CampaignRun : Venture
    {
        /// <summary>How far it has come.</summary>
        public enum Stage { Speech, RidingOut, DrawnUp, Advancing, Charging, GoingHome }

        /// <summary>In the lanes one rides so long after the other (s), from the arena in pairs, and this fast (m/s).</summary>
        private const float PairsEvery = 0.7f, EachEvery = 0.6f, LanePace = 7.5f;
        /// <summary>On his way through the city nobody minds anybody further off than this (m).</summary>
        private const float MindsWithin = 10f;
        /// <summary>Those of the plaza fall in when everybody from the arena is as far as this from the sand (m), or after so long (s).</summary>
        private const float PastThePlaza = 56f, WaitsForThem = 40f;
        /// <summary>They are drawn up when so many of them are this near to their places (m), or so long after the last has set out (s).</summary>
        private const float NearlyAll = 0.92f, InPlace = 9f, LostAfter = 60f;
        /// <summary>Over land they ride in their ranks at this pace (m/s), one row so long after the other (s); and he comes to his place from behind (m).</summary>
        private const float TrotPace = 7.5f, AdvancePace = 8.5f, RowsEvery = 1.3f, FromBehind = 14f;
        /// <summary>He is before the gate when he is this far outside the wall, and home again this near to the middle of the street (m).</summary>
        private const float BeforeTheGate = 12f, IsHome = 16f, HomeD = 125f;
        /// <summary>This near to the wall those who follow him fall in behind each other (m).</summary>
        private const float NarrowsFrom = 45f;

        /// <summary>One of his three hundred.</summary>
        private sealed class Man
        {
            public DuelistBrain Brain;
            public CampaignPlan.Rider Plan;
            /// <summary>His way out of the city; null: he is out.</summary>
            public LaneRide Road;
            /// <summary>He looks about him until then before he rides on (s).</summary>
            public float FreeUntil;
            public bool Stands => Brain != null && IsStanding(Brain.Self);
            public bool Rides => Stands && Brain.Self.Ride != null;
            public Vector3 At => PlaceOf(Brain.Self);
        }

        /// <summary>Ten of them, with their squad.</summary>
        private sealed class Wing
        {
            public CampaignPlan.Band Plan;
            public Squad Squad;
            public readonly List<Man> Men = new List<Man>();
        }

        private readonly List<Wing> _wings = new List<Wing>();
        private readonly Dictionary<CampaignPlan.Rider, Man> _men = new Dictionary<CampaignPlan.Rider, Man>();
        private readonly List<Man> _onTheRoad = new List<Man>();
        /// <summary>Who is next to ride, from the arena and on each lane from the plaza.</summary>
        private int _nextPair;
        private readonly int[] _nextOnLane = new int[4];
        private float _sentAt, _rodeOutAt, _plazaSince = float.PositiveInfinity, _lastSent;
        private CampaignPlan _plan;
        private Sendoff _people;
        private SenatorsSpeech _speech;
        private Thrift _thrift;
        private PlayerOrders _orders;
        private bool _plazaIsFree, _streetIsFree;

        /// <summary>How far it has come.</summary>
        public Stage Now { get; private set; }
        /// <summary>Everybody on both sides is there.</summary>
        public override bool IsRaised => _isRaised;
        private bool _isRaised;

        protected override bool TellsSides => true;

        // ------------------------------------------------------------------ who, and where

        protected override IEnumerator Prepare()
        {
            Mount.MeetsOnlyFighters = true; // there are too many horses to ask each what lies before it
            _plan = new CampaignPlan(Duty.Job.Mine - 1, Duty.Job.Theirs);
            _thrift = Host.gameObject.AddComponent<Thrift>();
            _people = Host.gameObject.AddComponent<Sendoff>();
            var city = FindAnyObjectByType<Colosseum>();
            if (city != null)
            {
                _people.Take(city, wanted => Ground.TryPlace(wanted, false, out Vector3 place, 0.5f) ? place : (Vector3?)null);
            }

            if (Player.Ride != null)
            {
                Player.Ride.Motor.Place(CampaignPlan.His + Vector3.up * 0.05f, 0f);
            }

            yield return null;
            Taken.Clear();
            Taken.Add(CampaignPlan.His);
            Taken.AddRange(_plan.FromTheArena.Select(rider => rider.Waits));
            Company hired = JoinsHim(Vector3.forward);
            foreach (CampaignPlan.Band band in _plan.Bands.Where(band => band.Arm == CampaignPlan.Arm.Heavy))
            {
                yield return Raise(band);
            }

            if (hired != null)
            {
                Wing wing = NewWing(_plan.Joins(hired.Men.ConvertAll(PlaceOf)), hired.Squad);
                for (int i = 0; i < hired.Men.Count; i++)
                {
                    FallIn(wing, wing.Plan.Riders[i], hired.Men[i].GetComponent<DuelistBrain>());
                }
            }
        }

        private void OnDestroy() => Mount.MeetsOnlyFighters = false;

        private Wing NewWing(CampaignPlan.Band band, Squad squad)
        {
            var wing = new Wing { Plan = band, Squad = squad };
            _wings.Add(wing);
            return wing;
        }

        private IEnumerator Raise(CampaignPlan.Band band)
        {
            Cavalry who = Cavalry.Romans;
            Foe[] kinds = band.Arm switch { CampaignPlan.Arm.Heavy => who.Heavy, CampaignPlan.Arm.Archers => who.Archers, _ => who.Melee };
            Wing wing = NewWing(band, Host.Raise(Sides.Townsfolk));
            for (int i = 0; i < band.Riders.Count; i++)
            {
                CampaignPlan.Rider rider = band.Riders[i];
                DuelistBrain brain = Raise(wing.Squad, rider.Leads ? who.Officer : kinds[i % kinds.Length], rider.Waits, rider.Facing);
                brain.Profile = DuelistProfile.Hard; // the best that Rome has
                FallIn(wing, rider, brain);
                yield return null;
            }
        }

        /// <summary>He waits in the saddle on the line he will ride.</summary>
        private void FallIn(Wing wing, CampaignPlan.Rider rider, DuelistBrain brain)
        {
            (rider.Outside, rider.Gathers) = (OnFreeGround(rider.Outside), OnFreeGround(rider.Gathers));
            var road = new LaneRide(rider.Line) { Pace = 0f, Sight = MindsWithin, PassesBy = Player };
            var man = new Man { Brain = brain, Plan = rider, Road = road };
            brain.Errand = road;
            wing.Men.Add(man);
            _men[rider] = man;
            _onTheRoad.Add(man);
            _thrift.Watch(new[] { brain.Self });
            wing.Squad.Obey(SquadOrder.Hold, wing.Men[0].Plan.Outside, CampaignPlan.Out, oneByOne: true);
        }

        /// <summary>Beside a tree, where he would stand in it.</summary>
        private Vector3 OnFreeGround(Vector3 wanted) => Ground.TryPlace(wanted, true, out Vector3 place, 4f) ? place : wanted;

        protected override void Begin()
        {
            _speech = gameObject.AddComponent<SenatorsSpeech>();
            _speech.Begin(_people, () => StartCoroutine(RaiseTheirArms()));
            SiegeSounds.Play(SoundId.Horn, Colosseum.Rostrum, 0.8f, CueTuning.HornOfOurs, matters: true);
            StartCoroutine(RaiseTheOthers());
        }

        /// <summary>While he speaks: those who wait on the plaza, whom he cannot see from the sand, and then the enemy far outside.</summary>
        private IEnumerator RaiseTheOthers()
        {
            foreach (CampaignPlan.Band band in _plan.Bands.Where(band => band.Riders.Count > 0 && _wings.All(wing => wing.Plan != band)).ToList())
            {
                yield return Raise(band);
            }

            yield return DrawUpTheEnemy();
            _orders = Host.gameObject.AddComponent<PlayerOrders>();
            _orders.Take(Host, Player, Host.gameObject.AddComponent<Tactics>().Take(Host, Player, _ => true), _wings.Select(wing => wing.Squad).ToList());
            Host.gameObject.AddComponent<OrdersHud>().Show(_orders, () => IsOver || Player.IsDead, () => MenuInput.ListHeld);
            gameObject.AddComponent<FrameReadout>().Watch(() => new FrameReadout.Heads
            {
                Place = "Campaign", Mine = Mates.Count + 1, Theirs = Enemies.Count, MineLeft = MatesStanding + (Player.IsDead ? 0 : 1), TheirsLeft = EnemiesStanding, Over = IsOver,
            }, _thrift);
            _isRaised = true;
        }

        /// <summary>To the oath all who hear it lift their weapons, not quite as one.</summary>
        private IEnumerator RaiseTheirArms()
        {
            foreach (Man man in _plan.FromTheArena.Select(rider => _men[rider]).OrderBy(_ => Rng.Next()).ToList())
            {
                if (man.Stands)
                {
                    man.Brain.Self.TryStartAttack(SwingDirection.Up);
                }

                yield return Rng.Next(3) == 0 ? null : new WaitForSeconds(0.02f);
            }
        }

        // ------------------------------------------------------------------ out of the city

        protected override void Look()
        {
            _mine = Time.frameCount % 15 == 0 || _mine < 0 ? MatesStanding : _mine;
            _theirs = Time.frameCount % 15 == 0 || _theirs < 0 ? EnemiesStanding : _theirs;
            WatchTheEnemy();
            switch (Now)
            {
                case Stage.Speech:
                    Listen();
                    break;
                case Stage.RidingOut:
                    RideOut();
                    break;
                case Stage.DrawnUp:
                    WaitForHim();
                    break;
                case Stage.Advancing:
                    Advance();
                    break;
                case Stage.Charging:
                    Fight();
                    break;
                default:
                    GoHome();
                    break;
            }

            if (_orders != null && _orders.enabled)
            {
                // Whoever follows him comes through the gate and the street two by two.
                _orders.InColumn = CampaignPlan.Along(PlaceOf(Player)).d < C.WallD + NarrowsFrom;
            }

            FollowTheRoad();
        }

        private int _mine = -1, _theirs = -1;

        private void Listen()
        {
            Vector3 at = PlaceOf(Player);
            const float leaves = 0.8f;
            if (Player.IsDead || at.x * at.x / (L.ArenaA * L.ArenaA) + at.z * at.z / (L.ArenaB * L.ArenaB) > leaves)
            {
                _speech.Finish(); // he has ridden off in the middle of it
            }

            if (!_speech.IsOver)
            {
                return;
            }

            Now = Stage.RidingOut;
            _rodeOutAt = Time.time;
            _people.CheersInTheStreet = true;
            SiegeSounds.Play(SoundId.Horn, Colosseum.Rostrum, 1f, CueTuning.HornOfOurs, matters: true);
            Tell("出發！穿過門洞，走大街出東北門", 10f);
        }

        private void RideOut()
        {
            if (_isRoused)
            {
                Charge(); // he has woken them already: who is out goes for them, and the others follow
                return;
            }

            if (HaveAllSetOff() && (AreDrawnUp() || Time.time > _lastSent + LostAfter))
            {
                Now = Stage.DrawnUp;
                Tell("門外列好陣了，就等你", 12f);
            }
        }

        /// <summary>First those from the arena, pair by pair, then those who have waited on the plaza, in all four lanes at once.</summary>
        private bool HaveAllSetOff()
        {
            List<CampaignPlan.Rider> first = _plan.FromTheArena;
            if (_nextPair < first.Count)
            {
                if (Time.time >= _sentAt + PairsEvery)
                {
                    _sentAt = Time.time;
                    for (int i = 0; i < 2 && _nextPair < first.Count; i++)
                    {
                        SetOff(first[_nextPair++]);
                    }
                }

                return false;
            }

            if (float.IsPositiveInfinity(_plazaSince))
            {
                bool past = first.All(rider => !_men[rider].Stands || _men[rider].Road == null || CampaignPlan.Along(_men[rider].At).d > PastThePlaza);
                if (!past && Time.time < _sentAt + WaitsForThem)
                {
                    return false;
                }

                _plazaSince = _sentAt = Time.time;
                _people.CheersInTheArena = false;
            }

            bool waits = false;
            bool next = Time.time >= _sentAt + EachEvery;
            for (int lane = 0; lane < _nextOnLane.Length; lane++)
            {
                List<CampaignPlan.Rider> queue = _plan.FromThePlaza[lane];
                // Whoever is not there yet holds up those behind him for a moment.
                if (next && _nextOnLane[lane] < queue.Count && _men.ContainsKey(queue[_nextOnLane[lane]]))
                {
                    SetOff(queue[_nextOnLane[lane]++]);
                }

                waits |= _nextOnLane[lane] < queue.Count;
            }

            _sentAt = next ? Time.time : _sentAt;
            _lastSent = waits || !IsRaised ? Time.time : _lastSent;
            return !waits && IsRaised;
        }

        private void SetOff(CampaignPlan.Rider rider)
        {
            if (_men[rider].Road != null)
            {
                _men[rider].Road.Pace = LanePace;
            }
        }

        private bool AreDrawnUp()
        {
            int all = 0, there = 0;
            foreach (Man man in _men.Values)
            {
                if (man.Rides)
                {
                    all++;
                    there += man.Road == null && Apart(man.At, man.Plan.Outside) < InPlace ? 1 : 0;
                }
            }

            return there >= all * NearlyAll;
        }

        /// <summary>Whoever has come to the end of his lane outside the gate goes where the others are. The people get their street back behind the last.</summary>
        private void FollowTheRoad()
        {
            bool onThePlaza = false, inTheStreet = false;
            for (int i = _onTheRoad.Count - 1; i >= 0; i--)
            {
                Man man = _onTheRoad[i];
                if (!man.Rides || man.Brain.Errand != man.Road)
                {
                    LeaveTheRoad(i);
                    continue;
                }

                Vector3 at = man.At;
                float d = CampaignPlan.Along(at).d;
                onThePlaza |= d < C.PlazaD;
                inTheStreet |= d < C.WallD + BeforeTheGate;
                const float onTheSand = -5f;
                man.Road.IsInTheOpen = d < onTheSand; // there each turns out of his row round the others; from the tunnel on they wait for each other
                if (man.Road.Pace > 0f && Player.Ride != null && Apart(at, PlaceOf(Player)) < MindsWithin)
                {
                    man.Brain.Self.Ride.GoBy(Player.Ride.Health); // he stands in the gate, and they have to get out
                }

                const int nearlyThrough = 3;
                if (man.Road.Left <= nearlyThrough)
                {
                    LeaveTheRoad(i);
                    GoOn(man);
                }
            }

            if (Now == Stage.Speech || Now == Stage.GoingHome)
            {
                return;
            }

            if (!onThePlaza && !_plazaIsFree && _lastSent > 0f)
            {
                _plazaIsFree = true;
                _people.Clear(street: true);
            }

            if (!inTheStreet && _plazaIsFree && !_streetIsFree && CampaignPlan.Along(PlaceOf(Player)).d > C.WallD)
            {
                _streetIsFree = true;
                _people.Clear(street: false);
                _people.CheersInTheStreet = false;
            }
        }

        private void LeaveTheRoad(int i)
        {
            Man man = _onTheRoad[i];
            if (man.Brain != null && man.Brain.Errand == man.Road)
            {
                man.Brain.Errand = null;
            }

            man.Road = null;
            _onTheRoad.RemoveAt(i);
        }

        /// <summary>To his place among the others, as far as they have come.</summary>
        private void GoOn(Man man)
        {
            switch (Now)
            {
                case Stage.GoingHome:
                    RideTo(man, man.Plan.Outside, -CampaignPlan.Out, TrotPace + 2f, FromBehind); // from the field, and looking to the gate
                    break;
                case Stage.Advancing:
                    RideTo(man, man.Plan.Gathers, CampaignPlan.On, AdvancePace);
                    break;
                case Stage.Charging:
                    break; // he looks for somebody himself
                default:
                    RideTo(man, man.Plan.Outside, CampaignPlan.Out, TrotPace, FromBehind);
                    break;
            }
        }

        /// <summary>Over open land, and there he stands in his rank.</summary>
        private static void RideTo(Man man, Vector3 place, Vector3 facing, float pace, float fromBehind = 0f)
        {
            var corners = fromBehind > 0f ? new[] { place - facing * fromBehind, place } : new[] { place };
            man.Brain.Errand = new LongRide(corners, 0f, 0) { Pace = pace, Sight = MindsWithin, PushesOn = true, IsInTheOpen = true, Facing = facing };
        }

        /// <summary>They go on without him if he has fallen.</summary>
        private void WaitForHim()
        {
            if (!Player.IsDead && CampaignPlan.Along(PlaceOf(Player)).d < C.WallD + BeforeTheGate && !_isRoused)
            {
                return;
            }

            if (_isRoused)
            {
                Charge();
                return;
            }

            Now = Stage.Advancing;
            _advancedAt = Time.time;
            SiegeSounds.Play(SoundId.Horn, InFront() + Vector3.up * 3f, 1f, CueTuning.HornOfOurs, matters: true);
            Tell("全軍前進！到敵人面前集合，再一起衝", 12f);
            StartCoroutine(AdvanceRowByRow());
        }

        private IEnumerator AdvanceRowByRow()
        {
            foreach (IGrouping<int, Wing> row in _wings.GroupBy(wing => wing.Plan.Row).OrderBy(row => row.Key))
            {
                if (Now != Stage.Advancing)
                {
                    yield break;
                }

                foreach (Man man in row.SelectMany(wing => wing.Men).Where(man => man.Rides && man.Road == null))
                {
                    GoOn(man);
                }

                yield return new WaitForSeconds(RowsEvery);
            }
        }

        // ------------------------------------------------------------------ home

        /// <summary>Where he has to be for it to be done.</summary>
        public static Vector3 Home => CampaignPlan.InTheStreet(HomeD);
        /// <summary>Just outside the gate, where they wait for him, and where they gather before the enemy.</summary>
        public static Vector3 Gate => CampaignPlan.InTheStreet(C.WallD + BeforeTheGate + 4f);
        public static Vector3 Gathering => CampaignPlan.Gathering;

        private void TurnHome()
        {
            Now = Stage.GoingHome;
            _people.Clear(street: true);
            _people.CheersInTheStreet = true;
            foreach (Wing wing in _wings.Where(LeadsItself))
            {
                wing.Squad.Obey(SquadOrder.Hold, wing.Men[0].Plan.Outside, -CampaignPlan.Out, oneByOne: true);
                foreach (Man man in wing.Men.Where(man => man.Rides))
                {
                    GoOn(man);
                }
            }

            SiegeSounds.Play(SoundId.Horn, InFront() + Vector3.up * 3f, 1f, CueTuning.HornOfOurs, matters: true);
            Tell("打贏了！帶大家回城，全城的人都在大街上等你", 14f);
        }

        private void GoHome()
        {
            if (Player.IsDead)
            {
                End(true, "日耳曼人被打垮了", $"你倒下了，但你的人把他們打完了，{MatesStanding} 騎回到羅馬");
            }
            else if (Apart(PlaceOf(Player), Home) < IsHome)
            {
                End(true, "凱旋", $"{Enemies.Count} 個日耳曼人都倒下了，{MatesStanding + 1} 騎回到羅馬。元老院說，凱旋門上會刻你們的名字");
            }
        }

        protected override void Lose() => End(false, "任務失敗", MatesStanding == 0 ? "三百騎都倒下了" : "沒有你，剩下的人撤了回去");

        protected override string Says(List<Vector3> goals)
        {
            string mates = $"同伴 {_mine} / {Mates.Count}";
            switch (Now)
            {
                case Stage.Speech:
                    return string.Empty; // he is to listen
                case Stage.RidingOut:
                    goals.Add(Gate);
                    return "跟大家一起騎出東北門";
                case Stage.DrawnUp:
                    goals.Add(Gate);
                    return "騎出城門，大家就出發";
                case Stage.Advancing:
                    goals.Add(Gathering);
                    return $"前進，在敵人面前集合　　{mates}";
                case Stage.Charging:
                    if (NearestEnemy() is Vector3 there)
                    {
                        goals.Add(there);
                    }

                    return $"敵人 {_theirs} / {Enemies.Count}　　{mates}";
                default:
                    goals.Add(Home);
                    return $"回城裡去　　{mates}";
            }
        }
    }
}
