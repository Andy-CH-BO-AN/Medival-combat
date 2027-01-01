using System.Collections;
using System.Collections.Generic;
using System.Linq;
using MedievalCombat.AI;
using MedievalCombat.App;
using MedievalCombat.Arena;
using MedievalCombat.Battles;
using MedievalCombat.Feedback;
using MedievalCombat.Lobby;
using MedievalCombat.Modes;
using MedievalCombat.Sieges;
using UnityEngine;
using L = MedievalCombat.Arena.ColosseumLayout;

namespace MedievalCombat.Jobs
{
    /// <summary>
    /// The Roman cavalry rides out: from the plaza down the broad street, two abreast and past a cheering crowd, and out
    /// to the camps of the Germans far from the city, which he takes in any order. When they are all down he leads
    /// home whoever is left; it is done when he is in at the gate again.
    /// </summary>
    public sealed class MarchRun : SweepRun
    {
        /// <summary>They ride two abreast as far as this outside the wall (m).</summary>
        private const float Clear = 45f;
        /// <summary>The crowd stands so far from the houses, and one from the next (m).</summary>
        private const float FromTheHouses = 1.9f, Apiece = 2.4f;
        private const float CheersEvery = 3.2f, IsHome = 16f;
        private const int PerCamp = 15;
        /// <summary>He stands on the other side of the mouth of the street and sees them ride by: so far from its middle and from the sand (m).</summary>
        private const float HeBeside = 15f, HeD = 50f;

        /// <summary>Outside they draw up so many squads abreast, from the middle of one to the next, from one row to the next, and the first this far from the sand (m).</summary>
        private const int AbreastOutside = 3;
        private const float ApartOutside = 28f, RowsOutside = 15f, FrontD = 232f;
        /// <summary>In the column one pair stands so far behind the other (m), starts so long after it (s), and rides so fast (m/s).</summary>
        private const float Pairs = 5f, PairsEvery = 0.45f, Pace = 6.5f;
        /// <summary>The people of the city leave so much room to either side of the column (m).</summary>
        private const float KeepsClear = 3.5f;
        /// <summary>From here on each goes to his place in the line (m from the sand); and on the way he minds nobody further off than this (m).</summary>
        private const float FromTheGateD = RomanCityLayout.WallD + 12f, MindsWithin = 10f;

        /// <summary>Back in town he is once he is as near to the wall as this; and a squad stands where it is to when it is this close (m).</summary>
        private const float ComesBack = 15f, InPlace = 8f;

        /// <summary>Those who still wait on the plaza for their turn, with the place they keep, and those who are on their way or stand outside already.</summary>
        private readonly List<(Squad squad, Vector3 post)> _waiting = new List<(Squad, Vector3)>();
        private readonly List<(Squad squad, Vector3 post)> _outside = new List<(Squad, Vector3)>();
        /// <summary>He is at the gate this near to the wall (m); and for one who got lost on the way out they do not wait longer than this after the last has set out (s).</summary>
        private const float AtTheGate = 10f, LostAfter = 90f;
        /// <summary>Whoever is this near to a camp that fights already stays with it (m).</summary>
        private const float StaysWith = 150f;
        private Pack _camp;
        /// <summary>Those on their way to a camp; and how far beside the others each squad rides (m), worked out anew for every camp.</summary>
        private readonly List<(DuelistBrain man, Squad squad)> _going = new List<(DuelistBrain, Squad)>();
        private readonly Dictionary<Squad, float> _beside = new Dictionary<Squad, float>();
        private Pack _besideFor;
        /// <summary>The way each squad rides, from where it was when that was worked out to where the nearest enemy was then.</summary>
        private readonly Dictionary<Squad, (Vector3 from, DuelistBrain quarry, Vector3 to, List<Vector3> corners)> _ways = new Dictionary<Squad, (Vector3, DuelistBrain, Vector3, List<Vector3>)>();
        /// <summary>Where everybody of the camps is who still stands; some have strayed far from theirs.</summary>
        private readonly List<Vector3> _enemies = new List<Vector3>();
        /// <summary>From further off than this it needs another, and so it does when he has gone so far (m).</summary>
        private const float AnotherWay = 60f, HasGone = 40f;
        /// <summary>They gather this far from any enemy (m): a camp wakes at 75. Nearer than the second to one a charging rider no longer shoves, and at the end of his way, or when he has had somebody, he looks round for so long (m, s).</summary>
        private const float GathersAt = 115f, FightsFrom = 95f, IsAmongThem = 25f, LooksRound = 1f;
        /// <summary>The middle of the line before the camp, where those who have lost their horse wait as well, or they would wake it; null: there is none.</summary>
        private Vector3? _gather;
        private readonly Dictionary<DuelistBrain, Vector3> _slots = new Dictionary<DuelistBrain, Vector3>();
        private readonly Dictionary<DuelistBrain, float> _free = new Dictionary<DuelistBrain, float>();
        private float _firstThere, _halfThere;
        /// <summary>They have gathered before the camp, and ride at it.</summary>
        public bool AreCharging { get; private set; }
        /// <summary>Over land they ride this fast (m/s), one squad so far beside the other (m).</summary>
        private const float LandPace = 10f, SquadsApart = 10f;
        /// <summary>Those on their way back, and the place of their squad.</summary>
        private readonly List<(DuelistBrain man, Squad squad, Vector3 place)> _homing = new List<(DuelistBrain, Squad, Vector3)>();
        /// <summary>They ride back this fast (m/s), three abreast so far apart, and this near to his squad's place each looks for his own (m).</summary>
        private const float HomePace = 9f, HomeLanes = 2.4f, HomeFrom = 22f;
        private int _sent;
        private float _sentAt;
        /// <summary>Those who stand in the column yet, the foremost first; and all who have not got to the gate.</summary>
        private readonly List<(DuelistBrain man, Squad squad)> _column = new List<(DuelistBrain, Squad)>();
        private readonly List<(DuelistBrain man, Squad squad)> _riding = new List<(DuelistBrain, Squad)>();
        private bool _saidSo;
        private Onlookers _crowd;
        private RomanStreetFolk _folk;
        private float _nextCheer;
        private bool _inTown, _goesHome;

        /// <summary>All who went out by themselves stand in their ranks before the gate.</summary>
        public bool AreDrawnUp => _waiting.Count == 0 && _outside.Count > 0 && _outside.All(s => !Keeps(s)
            || (Apart(s.squad.Centre, s.post) < InPlace + s.squad.Depth * 0.5f && RidersOf(s.squad).All(man => FarOf(PlaceOf(man.Self)) > RomanCityLayout.WallD)));

        /// <summary>He has come to the gate, and they ride from camp to camp by themselves.</summary>
        public bool HasSetOut { get; private set; }

        /// <summary>The camp they all go for; null: none is left.</summary>
        public Vector3? GoesFor => _camp != null && _camp.Standing > 0 ? _camp.Squad.Centre : (Vector3?)null;

        /// <summary>Just outside the gate.</summary>
        public Vector3 Gate => Country.On(InTheStreet(RomanCityLayout.WallD + 8f));

        /// <summary>Within the gate, where the crowd waits for them.</summary>
        public Vector3 Home => Country.On(InTheStreet(125f));

        private static Vector2 InTheStreet(float metres)
        {
            Vector3 p = L.Point(RomanCityLayout.MainStreets[WayOut.Street].Theta, metres);
            return new Vector2(p.x, p.z);
        }

        // ------------------------------------------------------------------ who, and where

        protected override (int melee, int archers, int heavy) Shares(int riders)
        {
            int archers = riders / 3, heavy = Mathf.RoundToInt(riders / 6f);
            return (riders - archers - heavy, archers, heavy);
        }

        protected override int Split(int enemies) => Mathf.Clamp(Mathf.RoundToInt((float)enemies / PerCamp), 3, 5);

        /// <summary>All round the city, the last and farthest in the south-west.</summary>
        protected override IEnumerable<Vector2> Places(int bands)
        {
            IReadOnlyList<Vector2[]> roads = RomanCityLayout.Roads;
            Vector2[] camps = { roads[0][4], roads[4][4], new Vector2(590f, 60f), roads[3][3] };
            return camps.Take(bands - 1).Append(roads[2][4]);
        }

        protected override bool Camps => true;

        /// <summary>In pairs on the line they will ride along, round the arena, the first before the street.</summary>
        protected override (Vector3 at, Vector3 facing)? StandsAt(int number)
        {
            (Vector3 at, Vector3 facing) = WayOut.Behind(number / 2 * Pairs, number % 2 == 0 ? -WayOut.Lane : WayOut.Lane);
            if (!Ground.TryPlace(Country.On(new Vector2(at.x, at.z)), true, out Vector3 place, 2f))
            {
                Debug.LogWarning($"[{GetType().Name}] nobody can stand in the column at {at}");
                place = Country.On(new Vector2(at.x, at.z));
            }

            return (place, facing);
        }

        protected override void Came(DuelistBrain man, Squad squad, int number) => FallIn(man, squad, number);

        private void FallIn(DuelistBrain man, Squad squad, int number)
        {
            man.Errand = new WayOut(number % 2 == 0 ? -WayOut.Lane : WayOut.Lane) { Before = Gate, Place = Gate, Pace = 0f, Sight = MindsWithin, Winds = true, PushesOn = true, PassesBy = Player };
            _column.Add((man, squad));
            _riding.Add((man, squad));
        }

        /// <summary>From one camp to the next is a long way.</summary>
        protected override float WithoutHim => 900f;

        protected override IEnumerator Prepare()
        {
            _folk = FindAnyObjectByType<Colosseum>()?.Folk;
            if (_folk != null)
            {
                _folk.Cleared = at => WayOut.IsOnIt(at, KeepsClear);
            }

            if (Player.Ride != null)
            {
                float beside = RomanCityLayout.Step(RomanCityLayout.MainStreets[WayOut.Street].Theta, HeBeside, HeD);
                Vector3 at = L.Point(beside, HeD), to = -L.Tangent(beside);
                Player.Ride.Motor.Place(Country.On(new Vector2(at.x, at.z)) + Vector3.up * 0.05f, Mathf.Atan2(to.x, to.z) * Mathf.Rad2Deg);
            }

            yield return base.Prepare();
            Stock stock = Stock.Found;
            int[] looks = Bouts.MenOf(Country.Town).Select(stock.Soldiers.Find).ToArray();
            _crowd = gameObject.AddComponent<Onlookers>();
            float aside = RomanCityLayout.MainStreets[WayOut.Street].Width * 0.5f - FromTheHouses;
            _crowd.Line(Ground, Country.On(InTheStreet(RomanCityLayout.PlazaD + 2f)), Country.On(InTheStreet(RomanCityLayout.OuterD)), aside, Apiece, stock.Soldiers, looks, stock.Materials.Shadow);
        }

        protected override void Begin()
        {
            RideInColumn(true);
            Orders.enabled = true;
            foreach (Squad squad in Troop)
            {
                if (squad.Order != SquadOrder.Hold)
                {
                    squad.Obey(SquadOrder.Hold, squad.Centre, Ahead); // whom he has hired: from beside him they close the column
                    int number = 0;
                    foreach (DuelistBrain man in RidersOf(squad).ToList())
                    {
                        FallIn(man, squad, number++);
                    }
                }

                squad.WayTo = other => GoesAt(squad, other) ? Around(squad.Centre, other == _camp?.Squad && !AreCharging && _gather != null ? _gather.Value : other.Centre) : (Vector3?)null; // whenever they see to it themselves
                _waiting.Add((squad, squad.Post));
            }

            SiegeSounds.Play(SoundId.Horn, PlaceOf(Player) + Vector3.up * 3f, 1f, CueTuning.HornOfOurs, matters: true);
            Tell("各隊自己走大街出東北門，在門外列陣，等你到門口就出征", 14f);
        }

        // ------------------------------------------------------------------ while it goes on

        protected override void Look()
        {
            Vector3 at = PlaceOf(Player);
            RomanCityLayout.Locate(at.x, at.z, out _, out float far);
            SendOut();
            LeadThemselves(far);
            RideToTheCamp();
            RideHome();
            if (!Player.IsDead && (_inTown ? far > RomanCityLayout.WallD + Clear && AreAllOut() : far < RomanCityLayout.WallD + ComesBack))
            {
                RideInColumn(!_inTown);
            }

            if (_inTown && far < RomanCityLayout.WallD && far > RomanCityLayout.PlazaD - 10f && Time.time > _nextCheer)
            {
                _nextCheer = Time.time + CheersEvery;
                _crowd.Shout(1f);
            }

            base.Look();
        }

        /// <summary>He still does as he was told when they set out, and nothing else since.</summary>
        private static bool Keeps((Squad squad, Vector3 post) his) =>
            his.squad.Standing > 0 && his.squad.Order == SquadOrder.Hold && Flat(his.squad.Post - his.post).sqrMagnitude < 1f;

        private static float FarOf(Vector3 place)
        {
            RomanCityLayout.Locate(place.x, place.z, out _, out float far);
            return far;
        }

        private static IEnumerable<DuelistBrain> RidersOf(Squad squad) => squad.Members.Where(man => man != null && IsStanding(man.Self));

        /// <summary>
        /// One squad after the other rides down the street two by two and out at the gate, without him, and draws up there. Each of them
        /// keeps to his lane (<see cref="WayOut"/>): in ranks they would push each other into the arch. Whoever gets another order from him does that instead.
        /// </summary>
        private void SendOut()
        {
            _waiting.RemoveAll(s => !Keeps(s));
            _column.RemoveAll(c => c.man == null || !IsStanding(c.man.Self) || c.man.Errand == null);
            if (_column.Count > 0 && Time.time >= _sentAt + PairsEvery)
            {
                _sentAt = Time.time;
                int pair = Mathf.Min(2, _column.Count);
                _column.GetRange(0, pair).ForEach(c => c.man.Errand.Pace = Pace);
                _column.RemoveRange(0, pair);
            }

            foreach ((Squad squad, Vector3 post) his in _waiting.Where(s => _column.All(c => c.squad != s.squad)).ToList())
            {
                _waiting.Remove(his);
                (Vector3 place, Vector3 facing) = Outside(_sent++);
                his.squad.Obey(SquadOrder.Hold, place, facing, oneByOne: true);
                _outside.Add((his.squad, place));
            }

            _riding.RemoveAll(r =>
            {
                bool rides = r.man != null && IsStanding(r.man.Self);
                bool told = r.squad.Order == SquadOrder.Follow || (r.squad.Order == SquadOrder.Hold && !_waiting.Concat(_outside).Any(s => s.squad == r.squad && Keeps(s)));
                if (rides && !told && FarOf(PlaceOf(r.man.Self)) < FromTheGateD)
                {
                    if (Player.Ride != null && r.man.Self.Ride != null && Apart(PlaceOf(r.man.Self), PlaceOf(Player)) < MindsWithin)
                    {
                        r.man.Self.Ride.GoBy(Player.Ride.Health); // he stands in the gate, and they have to get out
                    }

                    return false;
                }

                if (rides)
                {
                    r.man.Errand = null; // he goes to his place among the others
                }

                return true;
            });

            if (_riding.Count == 0 && _folk != null)
            {
                _folk.Cleared = null; // the street is theirs again
            }

            if (!_saidSo && !HasSetOut && AreDrawnUp)
            {
                _saidSo = true;
                Tell("門外列好陣了，你到門口他們就出征", 18f);
            }
        }

        /// <summary>
        /// Once he is at the gate and they stand in line they go for the nearest camp, all of them together, and when that is down for
        /// the next, the one with the chief last. Whoever gets an order from him does that, until he is told to attack again.
        /// </summary>
        private void LeadThemselves(float far)
        {
            if (!HasSetOut && _waiting.Count == 0 && (AreDrawnUp || Time.time > _sentAt + LostAfter) && far > RomanCityLayout.WallD - AtTheGate && !Player.IsDead)
            {
                HasSetOut = true;
                _camp = null; // the nearest from here, not from the plaza
                ChooseCamp();
                Troop.ForEach(squad => squad.EachForHimself = true);
                _outside.Where(Keeps).ToList().ForEach(his => LetGo(his.squad));
                SiegeSounds.Play(SoundId.Horn, PlaceOf(Player) + Vector3.up * 3f, 1f, CueTuning.HornOfOurs, matters: true);
                Tell("出征！他們自己一個一個營地打　　1 跟我走　2 守準心指的地方　3 讓他們自己打　4 楔形陣　Tab 換一群人", 18f);
            }

            if (_camp != null && _camp.Standing > 0)
            {
                _camp = HaveRunInto() ?? _camp;
                return;
            }

            bool hadOne = _camp != null;
            ChooseCamp();
            if (hadOne && HasSetOut && _camp != null && Troop.Any(LeadsItself))
            {
                Tell(_camp == Packs[^1] ? "這個營地清掉了，他們往最後一個去，頭子在那裡" : "這個營地清掉了，他們往下一個去", 8f);
            }
        }

        private static void LetGo(Squad squad)
        {
            squad.Gallops = true; // it is a long way
            squad.Formed = Forming.Loose; // to close up they would wait for each other
            squad.Release();
        }

        /// <summary>The last few of a camp have run to another: then that one is what they are up against, and it comes first. Null: they have not.</summary>
        private Pack HaveRunInto()
        {
            const int few = 3;
            const float wakes = 75f;
            List<DuelistBrain> left = _camp.Men.FindAll(man => man != null && IsStanding(man.Self));
            return left.Count > few ? null : Packs.FirstOrDefault(pack => pack != _camp && pack.Standing > few && left.All(man => Apart(PlaceOf(man.Self), pack.Squad.Centre) < wakes));
        }

        private void ChooseCamp()
        {
            Vector3 from = Middle();
            _camp = Packs.Where(pack => pack.Standing > 0).OrderBy(pack => pack == Packs[^1] ? 1 : 0).ThenBy(pack => Apart(pack.Squad.Centre, from)).FirstOrDefault();
        }

        /// <summary>From one place outside to another: where to ride first, so that they keep round the city and do not go in at one gate and out at another.</summary>
        private Vector3 Around(Vector3 from, Vector3 to)
        {
            const int looks = 16;
            const float keepsOff = 10f, roundD = RomanCityLayout.WallD + 22f, step = 27f, north = 90f; // on the road that goes round the wall, which has none in the north: there is the river
            if (FarOf(from) < RomanCityLayout.WallD)
            {
                return Gate;
            }

            bool crosses = false;
            for (int i = 1; i < looks && !crosses; i++)
            {
                crosses = FarOf(Vector3.Lerp(from, to, (float)i / looks)) < RomanCityLayout.WallD + keepsOff;
            }

            if (!crosses || FarOf(to) < RomanCityLayout.WallD)
            {
                return to;
            }

            RomanCityLayout.Locate(from.x, from.z, out float here, out _);
            RomanCityLayout.Locate(to.x, to.z, out float there, out _);
            float left = Mathf.Repeat(there * Mathf.Rad2Deg - north, 360f) - Mathf.Repeat(here * Mathf.Rad2Deg - north, 360f);
            for (float turn = step; turn < Mathf.Abs(left); turn += step * 0.5f)
            {
                Vector3 at = L.Point(here + Mathf.Sign(left) * turn * Mathf.Deg2Rad, roundD);
                if (Country.TryPlace(Ground, new Vector2(at.x, at.z), true, out Vector3 place))
                {
                    return place;
                }
            }

            return to;
        }

        /// <summary>
        /// Whoever leads himself and has nobody to fight rides to the camp on a way of his squad's own, beside the others, and waits for
        /// nobody. Out of sight of it each takes his place in one long line; once they have come they all charge, each for himself.
        /// </summary>
        private void RideToTheCamp()
        {
            _enemies.Clear();
            _enemies.AddRange(Packs.SelectMany(pack => pack.Men).Where(man => man != null && IsStanding(man.Self)).Select(man => PlaceOf(man.Self)));
            bool goes = HasSetOut && _camp != null && _camp.Standing > 0, anew = false;
            if (goes && _camp != _besideFor)
            {
                _besideFor = _camp;
                SideBySide();
                _gather = FindGathering();
                AreCharging = _gather == null;
                (_firstThere, _halfThere) = (float.PositiveInfinity, float.PositiveInfinity);
                _slots.Clear();
                _ways.Clear();
                anew = true;
            }
            else if (goes && !AreCharging && MayCharge())
            {
                AreCharging = true;
                _ways.Clear();
                anew = true;
                SiegeSounds.Play(SoundId.Horn, _gather.Value + Vector3.up * 3f, 1f, CueTuning.HornOfOurs, matters: true);
                Tell("他們集合好了，衝鋒！", 5f);
            }

            var turns = new List<(DuelistBrain man, Squad squad)>(); // they keep the old way until they have the new one
            _going.RemoveAll(g =>
            {
                if (g.man == null || !IsStanding(g.man.Self))
                {
                    return true;
                }

                bool rides = goes && g.man.Self.Ride != null && LeadsItself(g.squad), fights = HasSomebody(g.man);
                if (rides && !fights && !anew && !(AreCharging && Apart(PlaceOf(g.man.Self), g.man.Errand.Place) < IsAmongThem))
                {
                    return false;
                }

                if (rides && !fights && anew)
                {
                    turns.Add(g);
                    return true;
                }

                g.man.Errand = null;
                _free[g.man] = Time.time + LooksRound;
                return true;
            });

            if (!goes)
            {
                return;
            }

            List<DuelistBrain> there = _camp.Men.FindAll(man => man != null && IsStanding(man.Self));
            foreach (Squad squad in Troop.FindAll(LeadsItself))
            {
                if (AreCharging && _ways.TryGetValue(squad, out (Vector3 from, DuelistBrain quarry, Vector3 to, List<Vector3> corners) way) && !there.Exists(one => Apart(PlaceOf(one.Self), way.to) < HasGone))
                {
                    // Nobody is there any more, and they would all crowd together round nothing.
                    _ways[squad] = (Vector3.positiveInfinity, way.quarry, way.to, way.corners);
                    turns.AddRange(_going.Where(g => g.squad == squad));
                    _going.RemoveAll(g => g.squad == squad);
                }

                List<DuelistBrain> idle = RidersOf(squad).Where(man => turns.Exists(g => g.man == man)
                    || (man.Self.Ride != null && man.Errand == null && !HasSomebody(man) && !(_free.TryGetValue(man, out float until) && Time.time < until))).ToList();
                if (idle.Count == 0)
                {
                    continue;
                }

                Vector3 from = idle.Aggregate(Vector3.zero, (sum, man) => sum + PlaceOf(man.Self)) / idle.Count;
                if (!_ways.TryGetValue(squad, out way) || Apart(from, way.from) > AnotherWay)
                {
                    // The last few flee: they stay after the same one, or they would ride to and fro between them.
                    const int few = 3;
                    DuelistBrain quarry = there.Count <= few && there.Contains(way.quarry) ? way.quarry : there.OrderBy(one => Apart(PlaceOf(one.Self), from)).First();
                    Vector3 to = AreCharging ? PlaceOf(quarry.Self) : _gather.Value;
                    _ways[squad] = way = (from, quarry, to, CornersBeside(from, to, _beside.TryGetValue(squad, out float beside) ? beside : 0f));
                }

                // At once, all of them: who waits for it turns back to his place in the ranks. Whoever is in front stays in front.
                int rank = 0;
                foreach (DuelistBrain man in idle.OrderBy(man => Apart(PlaceOf(man.Self), way.corners[0])))
                {
                    if (AreCharging)
                    {
                        man.Errand = new LongRide(way.corners, (rank % 3 - 1) * HomeLanes, rank++) { Pace = LandPace, PushesOn = !IsNearAnEnemy(PlaceOf(man.Self), FightsFrom), IsInTheOpen = true };
                    }
                    else
                    {
                        if (!_slots.TryGetValue(man, out Vector3 slot))
                        {
                            _slots[man] = slot = SlotOf(squad);
                        }

                        var corners = new List<Vector3>(way.corners) { [way.corners.Count - 1] = slot };
                        man.Errand = new LongRide(corners, (rank % 3 - 1) * HomeLanes, rank++) { Pace = LandPace, Sight = MindsWithin, PushesOn = true, IsInTheOpen = true, Facing = Flat(_camp.Squad.Centre - _gather.Value).normalized };
                    }

                    _going.Add((man, squad));
                }
            }
        }

        private static bool HasSomebody(DuelistBrain man) => man.Opponent != null && !man.Opponent.IsDead;

        private bool IsNearAnEnemy(Vector3 at, float near) => _enemies.Exists(one => Apart(one, at) < near);

        /// <summary>On the way to the camp, the last place out of sight of everybody there. Null: they are too near already, and go for them as they are.</summary>
        private Vector3? FindGathering()
        {
            const float step = 4f, offTheWall = 15f;
            Vector3 from = FarOf(Middle()) < RomanCityLayout.WallD ? Gate : Middle();
            List<Vector3> way = CornersBeside(from, _camp.Squad.Centre, 0f);
            way.Insert(0, from);
            for (int i = way.Count - 1; i > 0; i--)
            {
                float length = Apart(way[i], way[i - 1]);
                for (float back = 0f; back < length; back += step)
                {
                    Vector3 at = Vector3.Lerp(way[i], way[i - 1], back / length);
                    if (!IsNearAnEnemy(at, GathersAt) && FarOf(at) > RomanCityLayout.WallD + offTheWall && Ground.TryPlace(at, true, out Vector3 place))
                    {
                        return place;
                    }
                }
            }

            return null;
        }

        /// <summary>The next free place of this squad in the line before the camp: four abreast, the squads side by side.</summary>
        private Vector3 SlotOf(Squad squad)
        {
            const int files = 4;
            const float beside = 3.2f, behind = 5.5f, apart = 16f;
            int number = _slots.Keys.Count(man => squad.Members.Contains(man));
            Vector3 on = Flat(_camp.Squad.Centre - _gather.Value).normalized, right = Vector3.Cross(Vector3.up, on);
            float aside = (_beside.TryGetValue(squad, out float his) ? his / SquadsApart * apart : 0f) + (number % files - (files - 1) * 0.5f) * beside;
            Vector3 wanted = _gather.Value + right * aside - on * (number / files * behind);
            return Ground.TryPlace(wanted, true, out Vector3 place) && Ground.IsReachable(_gather.Value, place, true) ? place : _gather.Value;
        }

        /// <summary>They have come, or nearly all and the rest take too long; or somebody has seen them.</summary>
        private bool MayCharge()
        {
            const float nearlyAll = 0.85f, hisPlace = 10f, waitsForHalf = 20f, waitsAtMost = 60f, isSeen = 75f;
            int all = _going.Count + _riding.Count, there = _going.Count(g => g.man != null && _slots.TryGetValue(g.man, out Vector3 slot) && Apart(PlaceOf(g.man.Self), slot) < hisPlace);
            _firstThere = there > 0 ? Mathf.Min(_firstThere, Time.time) : _firstThere;
            _halfThere = there * 2 >= all && there > 0 ? Mathf.Min(_halfThere, Time.time) : _halfThere;
            return (there > 0 && there >= all * nearlyAll) || Time.time > _halfThere + waitsForHalf || Time.time > _firstThere + waitsAtMost || _camp.Roused
                || _going.Exists(g => g.man != null && (HasSomebody(g.man) || _camp.Men.Exists(one => one != null && IsStanding(one.Self) && Apart(PlaceOf(one.Self), PlaceOf(g.man.Self)) < isSeen)));
        }

        /// <summary>Who is on the left now rides on the left, so that no squad crosses the way of another.</summary>
        private void SideBySide()
        {
            _beside.Clear();
            Vector3 middle = Middle(), right = Vector3.Cross(Vector3.up, Flat(Around(middle, _camp.Here) - middle).normalized);
            List<Squad> squads = Troop.FindAll(squad => squad.Standing > 0).OrderBy(squad => Vector3.Dot(squad.Centre, right)).ToList(); // some are still on their way out
            for (int i = 0; i < squads.Count; i++)
            {
                _beside[squads[i]] = (i - (squads.Count - 1) * 0.5f) * SquadsApart;
            }
        }

        /// <summary>The way to a camp round the city, so far to the right of where the middle of them rides (m); on the road round the wall they all keep outside it.</summary>
        private List<Vector3> CornersBeside(Vector3 from, Vector3 goal, float beside)
        {
            const int legs = 16;
            var corners = new List<Vector3>();
            var way = new List<Vector3>();
            Vector3 at = from, middle = from;
            for (int i = 0; i < legs; i++)
            {
                Vector3 next = Around(middle, goal), right = Vector3.Cross(Vector3.up, Flat(next - middle).normalized);
                bool last = Apart(next, goal) < 1f;
                float outwards = last ? 0f : Mathf.Sign(Vector3.Dot(next, right)) * (Troop.Count - 1) * 0.5f * SquadsApart; // the arena is where all is counted from
                if (!Ground.TryPlace(next + right * (beside + outwards), true, out Vector3 place) || !Ground.TryFindWay(at, place, true, way, out bool whole) || !whole)
                {
                    place = next;
                    Ground.TryFindWay(at, place, true, way);
                }

                corners.AddRange(way);
                (at, middle) = (place, next);
                if (last)
                {
                    break;
                }
            }

            if (corners.Count == 0)
            {
                corners.Add(goal);
            }

            return corners;
        }

        /// <summary>When all is done they ride back to their places before the gate, each for himself along the way of his squad.</summary>
        private void SendHome()
        {
            int number = 0;
            foreach (Squad squad in Troop.FindAll(LeadsItself))
            {
                (Vector3 place, Vector3 facing) = Outside(number++);
                List<Vector3> corners = CornersTo(squad.Centre, place);
                squad.Obey(SquadOrder.Hold, place, facing, oneByOne: true);
                int rank = 0;
                foreach (DuelistBrain man in RidersOf(squad).Where(man => man.Self.Ride != null))
                {
                    man.Errand = new LongRide(corners, (rank % 3 - 1) * HomeLanes, rank++) { Pace = HomePace, Sight = MindsWithin, PushesOn = true, IsInTheOpen = true }; // past the horses that are left without a rider
                    _homing.Add((man, squad, place));
                }
            }
        }

        /// <summary>All the corners of the way there, round the city.</summary>
        private List<Vector3> CornersTo(Vector3 from, Vector3 place)
        {
            const int legs = 16;
            var corners = new List<Vector3>();
            var way = new List<Vector3>();
            for (int i = 0; i < legs; i++)
            {
                Vector3 next = Around(from, place);
                if (Ground.TryFindWay(from, next, true, way))
                {
                    corners.AddRange(way);
                }

                from = next;
                if (Apart(next, place) < 1f)
                {
                    break;
                }
            }

            corners.Add(place);
            return corners;
        }

        private void RideHome() => _homing.RemoveAll(h =>
        {
            bool rides = h.man != null && IsStanding(h.man.Self);
            if (rides && Keeps((h.squad, h.place)) && Apart(PlaceOf(h.man.Self), h.place) > HomeFrom)
            {
                return false;
            }

            if (rides)
            {
                h.man.Errand = null; // he takes his place among the others, or does as he has been told
            }

            return true;
        });

        private static bool LeadsItself(Squad squad) => squad.Standing > 0 && squad.Order == SquadOrder.None;

        /// <summary>The middle of those who lead themselves, or before they do of all.</summary>
        private Vector3 Middle()
        {
            List<Squad> squads = Troop.FindAll(LeadsItself);
            squads = squads.Count > 0 ? squads : Troop.FindAll(squad => squad.Standing > 0);
            return squads.Count == 0 ? PlaceOf(Player) : squads.Aggregate(Vector3.zero, (sum, squad) => sum + squad.Centre) / squads.Count;
        }

        /// <summary>It goes for the camp they all go for, or for one that it has to do with already.</summary>
        private bool GoesAt(Squad squad, Squad other) =>
            (_camp != null && other == _camp.Squad) || Packs.Any(pack => pack.Squad == other && pack.Roused && !pack.Beaten && Apart(squad.Centre, other.Centre) < StaysWith);

        /// <summary>The place of this squad, by number, in the line before the gate: the first in the middle of the front, then right and left of it, then the next row.</summary>
        private (Vector3 place, Vector3 facing) Outside(int number)
        {
            Vector2 gate = InTheStreet(RomanCityLayout.WallD), front = InTheStreet(FrontD), on = (front - gate).normalized;
            int place = number % AbreastOutside;
            float aside = (place + 1) / 2 * (place % 2 == 0 ? -1f : 1f) * ApartOutside;
            Vector2 wanted = front - on * (number / AbreastOutside * RowsOutside) + new Vector2(on.y, -on.x) * aside;
            if (!Country.TryPlace(Ground, wanted, true, out Vector3 at))
            {
                Debug.LogWarning($"[{GetType().Name}] no squad can stand at {wanted} before the gate");
                at = Country.On(front);
            }

            return (at, new Vector3(on.x, 0f, on.y));
        }

        /// <summary>Nobody who follows him or is on his way out is still in the street or the gate.</summary>
        private bool AreAllOut() => _waiting.Count == 0 && Troop.All(squad =>
            squad.Standing == 0 || (squad.Order != SquadOrder.Follow && !_outside.Any(s => s.squad == squad && Keeps(s))) || FarOf(squad.Centre) > RomanCityLayout.WallD + squad.DepthIn(2));

        /// <summary>Through the street and the gate two by two; outside they spread, and the heavy ones close up in a wedge.</summary>
        private void RideInColumn(bool column)
        {
            _inTown = column;
            Orders.InColumn = column;
            foreach (Squad squad in Heavy.Where(squad => squad.Order != SquadOrder.None)) // the others see for themselves
            {
                squad.Formed = column ? Forming.Loose : Forming.Close;
            }
        }

        protected override void AllDown()
        {
            if (Player.IsDead)
            {
                End(true, "日耳曼人被趕走了", $"你倒下了，但你的人把他們打完了，{MatesStanding} 騎回到羅馬");
            }
            else if (Apart(PlaceOf(Player), Home) < IsHome)
            {
                _crowd.Shout(1f);
                End(true, "凱旋", $"{Bands} 個營地都清掉了，{MatesStanding + 1} 騎回到羅馬，全城的人都在喊你的名字");
            }
            else if (!_goesHome)
            {
                _goesHome = true;
                SendHome();
                Tell("都打完了，他們自己騎回東北門。你也回城裡，讓大家看看你們", 12f);
            }
        }

        protected override string Says(List<Vector3> goals)
        {
            if (!_goesHome)
            {
                return base.Says(goals);
            }

            goals.Add(Home);
            return $"回城裡去　　同伴 {MatesStanding} / {Mates.Count}";
        }
    }
}
