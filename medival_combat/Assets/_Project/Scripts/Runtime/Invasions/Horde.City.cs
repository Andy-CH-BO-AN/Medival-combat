using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using MedievalCombat.AI;
using MedievalCombat.Arena;
using MedievalCombat.Combat;
using UnityEngine;
using C = MedievalCombat.Arena.RomanCityLayout;
using L = MedievalCombat.Arena.ColosseumLayout;

namespace MedievalCombat.Invasions
{
    /// <summary>
    /// The same from the gate on: there is no band any more, each goes for himself (<see cref="Errand"/>). Whoever is
    /// before the open gate rides in and on up the street without waiting for anybody; in the city he takes on whom he
    /// meets, and goes from one place to the next. On foot they run behind one of them (<see cref="Pack"/>), and only he
    /// looks for the next enemy. And how they get on, in a file for whoever wants to know.
    /// </summary>
    public sealed partial class Horde
    {
        /// <summary>From so far before an open gate each goes in for himself, and he keeps straight on until he is so far behind it (m).</summary>
        private const float GoesInFrom = 40f, OutOfTheWay = 32f;
        /// <summary>So far up the street lies the place they all make for through the gate (m from the wall).</summary>
        private const float UpTheStreet = 38f;
        /// <summary>He is where he wanted to be this near to it, in the saddle and on foot (m); no longer than this does he go for the same place (s).</summary>
        private const float IsThere = 15f, IsThereOnFoot = 5f, GivesItUp = 90f;
        /// <summary>One who has not got so far (m) in so long (s), and has nobody to fight within the second distance, stands about.</summary>
        private const float Moved = 1.5f, IsAtHim = 12f;
        public const float StandsAbout = 5f;

        /// <summary>The errand of one of them.</summary>
        private sealed class Way : Errand
        {
            public Goal Goal;
            /// <summary>On foot in the city it is one of the others he goes for; null for whoever runs behind another.</summary>
            public MeleeCombatant Prey;
            public float Since, ThereSince = float.PositiveInfinity;
            /// <summary>The road he comes in by, and how far to the right of its middle he rode when he set out (m).</summary>
            public Road Road;
            public float Aside;

            public override bool TryLead(Vector3 at, out Vector3 next)
            {
                next = Before;
                if (Road == null || Goal == null || !PushesOn || Road.Doors == null)
                {
                    return false;
                }

                float metres = InvasionRoads.MetresFrom(Road.Gate, at);
                C.Locate(at.x, at.z, out _, out float d);
                float beside = Mathf.Abs(InvasionRoads.AsideOf(Road.Gate, at));
                if (d < C.WallD - 3f || (metres < GoesInFrom && beside > OffTheRoad + metres * 0.6f))
                {
                    return false; // he is through, or beside the gate before the wall: he has to find his way to the road first
                }

                next = Road.LaneAt(metres - LooksAhead, Aside);
                return true;
            }
        }

        /// <summary>Where he was when he last got on or fought, and when that was (s).</summary>
        private sealed class Track
        {
            public Vector3 At;
            public float Since;
            public int Shots;
        }

        /// <summary>He makes for a point of his lane so far ahead (m).</summary>
        private const float LooksAhead = 12f;
        /// <summary>Close before the gate he is no longer on the road when he is so far beside it (m).</summary>
        private const float OffTheRoad = 4f;
        /// <summary>In the gate and where the road is no broader they ride two abreast, so far to either side of its middle (m); from the gate out each road opens by so much a metre, and to its edge they keep so far (m).</summary>
        private const float Abreast = 1.3f, StraightThrough = 10f, Opens = 0.25f, FromTheEdge = 1.8f;
        /// <summary>Those in armour have so long to form their wedge (s).</summary>
        private const float FormsUpWithin = 4f;
        /// <summary>Riding in they mind only whoever is this near (m).</summary>
        private const float SightOnTheRoad = 16f;

        private readonly Dictionary<DuelistBrain, Track> _tracks = new Dictionary<DuelistBrain, Track>();
        private readonly Dictionary<Goal, int> _boundFor = new Dictionary<Goal, int>();

        /// <summary>
        /// On foot: so often he looks whether another is nearer now (s); one so much higher or lower counts as so many times as far, for the
        /// way there goes round by the stairs; for everybody who is after somebody already he is this much further (m), and he
        /// whom he is after himself so much nearer. Whom there is no way to he leaves alone for so long (s).
        /// </summary>
        private const float LooksRound = 3f, HigherIsFurther = 3f, OthersAreAfterHim = 1f, KeepsToHim = 6f, CannotGetAtHim = 20f;
        /// <summary>He joins another who leads if that one is so near (m); one who has lost the trail makes for the others as long as they are no further than this (m).</summary>
        private const float JoinsWithin = 10f, StaysWithin = 30f;
        private readonly List<Pack> _packs = new List<Pack>();
        private readonly List<Hunted> _prey = new List<Hunted>();
        private readonly Dictionary<MeleeCombatant, Hunted> _hunted = new Dictionary<MeleeCombatant, Hunted>();

        /// <summary>One of the others in the city, and how many are after him.</summary>
        private sealed class Hunted
        {
            public MeleeCombatant One;
            public Vector3 At;
            public int After;
        }

        /// <summary>How many stand about in a gate or close behind it, with nobody to fight.</summary>
        public int IdleInTheGate { get; private set; }

        private int _idleSoFar;

        /// <summary>Before the bands take their turns: who of the others is in the city, how many are after him or on their way to each place, and who holds the gates.</summary>
        private void LookRound()
        {
            _boundFor.Clear();
            _hunted.Clear();
            _prey.Clear();
            foreach (MeleeCombatant one in MeleeCombatant.All)
            {
                // Not the women in their houses, and nobody out before a gate: he would run out to him and in again.
                if (one.Side == Sides.First && !one.IsDead && (one == _levy.Player || one.Weapon == null || !one.Weapon.IsBareHanded) && (one.transform.position is var at) && (at.y > Overhead || Garrison.IsWithin(at)))
                {
                    var hunted = new Hunted { One = one, At = at };
                    _prey.Add(hunted);
                    _hunted[one] = hunted;
                }
            }

            foreach (Band band in _bands)
            {
                foreach (DuelistBrain man in band.Squad.Members)
                {
                    if (man != null && !man.Self.IsDead && man.Errand is Way { Goal: { } goal })
                    {
                        _boundFor[goal] = _boundFor.TryGetValue(goal, out int n) ? n + 1 : 1;
                    }
                    else if (man != null && !man.Self.IsDead && man.Errand is Way { Prey: { } prey } && _hunted.TryGetValue(prey, out Hunted hunted))
                    {
                        hunted.After += WhoComeWith(man);
                    }
                }
            }

            foreach (Road road in _roads)
            {
                (road.Shields, road.Counted) = (ShieldsIn(Posts.All[road.Gate].Place), 0);
            }

            _idleSoFar = 0;
        }

        /// <summary>Everybody of this band who is in the city, or about to ride in, gets his own errand; whoever is out again goes with his band.</summary>
        private void LetThemLoose(Band band)
        {
            bool isIn = band.Squad.Standing > 0;
            (band.Inside, band.Idle) = (0, 0);
            foreach (DuelistBrain man in band.Squad.Members)
            {
                if (man == null || man.Self.IsDead)
                {
                    continue;
                }

                Vector3 at = man.transform.position;
                C.Locate(at.x, at.z, out _, out float d);
                Send(band, man, at, d);
                isIn &= man.IsOnHisOwn;
                band.Inside += d < C.WallD - C.WallHalf ? 1 : 0;
                Follow(band, man, at, d);
            }

            band.IsIn = isIn;
        }

        /// <summary>When the last band has had its turn: what all of them have added to counts now.</summary>
        private void HaveCounted()
        {
            IdleInTheGate = _idleSoFar;
            foreach (Road road in _roads)
            {
                road.AtTheShields = road.Counted;
            }
        }

        private void Send(Band band, DuelistBrain man, Vector3 at, float d)
        {
            Road road = band.Road;
            var way = man.Errand as Way;
            bool inside = way != null && way.Goal != band.Gate ? d < C.WallD + 6f : (d < C.WallD - 3f && at.y < Overhead) || (man.Self.Ride == null && !road.WallHeld && at.y > Overhead && d < C.WallD + 6f && man.Self.OnLadder == null); // up on the wall, and nobody holds it
            Vector3 gate = band.Gate.Place;
            float left = Flat(at - gate).magnitude;
            bool rides = man.Self.Ride != null;
            if (inside && _leaves)
            {
                if (way == null || !way.Leaves)
                {
                    man.Pack?.Leave(man);
                    man.Errand = way = new Way { Leaves = true };
                }

                way.Before = way.Place = band.Goal.Before;
                way.PushesOn = left < OutOfTheWay;
                return;
            }

            if (!inside)
            {
                // From wherever before the wall they are: nobody waits for his band.
                bool near = at.y < Overhead || (rides && left > GoesInFrom);
                bool charges = band.Kind == Kind.Heavy && !band.HasCharged && road.Shields != null && InvasionRoads.NarrowOf(road.Gate).to <= 0f && left > RoomToCharge && Time.time < road.Doors.OpenedAt + FormsUpWithin;
                bool goesIn = !_leaves && band.Goal == band.Gate && !road.Grating.IsShut && MayGoIn(band) && !band.Shoots && !charges
                    && d > C.WallD - 3f && near && man.Self.OnLadder == null && man.Station == null
                    && !(man.InWedge && band.Squad.Wedge.Now is Wedge.Phase.Closing or Wedge.Phase.Charge);
                if (!goesIn)
                {
                    man.Errand = null;
                    return;
                }

                if (way?.Goal != band.Gate)
                {
                    man.Pack?.Leave(man);
                    man.Errand = way = new Way { Goal = band.Gate, Since = Time.time, Before = band.Gate.Before, Place = band.Gate.Before, PushesOn = true, Road = rides ? road : null, Aside = InvasionRoads.AsideOf(road.Gate, at), Sight = SightOnTheRoad };
                }

                way.Road = rides ? road : null;
                way.MeetsShields = road.Shields != null;
                road.Counted += left < RoomToCharge && man.Self.Ride != null ? 1 : 0;
                return;
            }

            if (!rides)
            {
                Hunt(band, man, way, at);
                return;
            }

            if (way?.Goal == null || way.Leaves || way.Goal == band.Gate || IsDoneWith(way, man, at))
            {
                bool isFirst = way?.Goal == null || way.Goal == band.Gate;
                Goal goal = isFirst && band.Then != null && IsWorthIt(band.Then, band) ? band.Then : Next(band, at, way?.Goal);
                man.Errand = way = new Way { Goal = goal, Since = Time.time, OnFoot = goal.OnFoot };
                _boundFor[goal] = _boundFor.TryGetValue(goal, out int n) ? n + 1 : 1;
            }

            (way.Before, way.Place) = (way.Goal.Before, way.Goal.Place);
            way.PushesOn = left < OutOfTheWay;
        }

        /// <summary>
        /// On foot in the city he runs behind another; if there is nobody, or he is the one who leads, he goes for whoever
        /// is nearest, by the shortest way, and when that one has fallen or cannot be got at for the next.
        /// </summary>
        private void Hunt(Band band, DuelistBrain man, Way way, Vector3 at)
        {
            if (way == null || way.Goal != null || way.Leaves)
            {
                man.Errand = way = new Way { OnFoot = true, Since = float.NegativeInfinity, Before = at, Place = at };
            }

            DuelistBrain leader = PackOf(band, man, at).Leader;
            if (leader != man)
            {
                way.Prey = null;
                way.Before = way.Place = leader.transform.position;
                return;
            }

            MeleeCombatant prey = way.Prey;
            if (prey != null && man.HasNoWay)
            {
                man.LeaveAlone(prey, CannotGetAtHim);
                prey = null;
            }

            if (prey == null || prey.IsDead || Time.time > way.Since + LooksRound)
            {
                float least = float.PositiveInfinity;
                int his = WhoComeWith(man);
                Hunted next = null;
                foreach (Hunted one in _prey)
                {
                    Vector3 to = one.At - at;
                    bool isAfterHim = ReferenceEquals(one.One, prey);
                    int others = one.After - (isAfterHim ? his : 0); // or he would run from one to the other because of his own men
                    float cost = Flat(to).magnitude + Mathf.Abs(to.y) * HigherIsFurther + others * OthersAreAfterHim - (isAfterHim ? KeepsToHim : 0f);
                    if (cost < least && !one.One.IsDead && !man.LeavesAlone(one.One))
                    {
                        (least, next) = (cost, one);
                    }
                }

                if (next == null || way.Prey != next.One)
                {
                    man.Errand = way = new Way { Prey = next?.One, OnFoot = true };
                    if (next != null)
                    {
                        next.After += his;
                    }
                }

                (prey, way.Since) = (next?.One, Time.time);
            }

            way.Before = way.Place = prey != null ? prey.transform.position : at;
        }

        /// <summary>So many come to whomever he goes for: all who run behind him too, so that not every pack makes for the same man.</summary>
        private static int WhoComeWith(DuelistBrain man) => man.Pack != null && man.Pack.Leader == man ? man.Pack.Men.Count : 1;

        /// <summary>
        /// Those he runs with. Whoever has nobody goes with the first of his own ten, if he gets on to where that one has
        /// run, or else with another who leads close by; and if there is none he leads himself, so that nobody is
        /// left standing. Nobody is taken away from a fight.
        /// </summary>
        private Pack PackOf(Band band, DuelistBrain man, Vector3 at)
        {
            Pack pack = man.Pack;
            bool leads = pack != null && pack.Leader == man;
            if (pack != null && (pack.Fights || (leads ? pack.Men.Count > 1 : man.IsOnTheTrail)))
            {
                return pack;
            }

            Pack his = band.Squad.Leader != null ? band.Squad.Leader.Pack : null;
            if (his != null && his != pack && his.TryTake(man))
            {
                return his;
            }

            Pack nearest = null;
            float least = JoinsWithin * JoinsWithin;
            foreach (Pack other in _packs)
            {
                float far = other == pack || other.Leader == null ? float.PositiveInfinity : (other.Leader.transform.position - at).sqrMagnitude;
                (least, nearest) = far < least ? (far, other) : (least, nearest);
            }

            if (nearest != null && nearest.TryTake(man))
            {
                return nearest;
            }

            if (leads || (pack != null && !man.HasNoWay && (pack.Leader.transform.position - at).sqrMagnitude < StaysWithin * StaysWithin))
            {
                return pack;
            }

            _packs.Add(pack = new Pack(man));
            return pack;
        }

        /// <summary>There is nobody left there to look for, he has looked about there, or he does not get there.</summary>
        private static bool IsDoneWith(Way way, DuelistBrain man, Vector3 at)
        {
            Goal goal = way.Goal;
            if (Time.time > way.Since + GivesItUp || goal.Refuge is { Left: 0 })
            {
                return true;
            }

            bool there = goal.OnFoot ? man.Self.Ride == null && (goal.Place - at).sqrMagnitude < IsThereOnFoot * IsThereOnFoot : Flat(goal.Before - at).sqrMagnitude < IsThere * IsThere;
            way.ThereSince = there ? Mathf.Min(way.ThereSince, Time.time) : float.PositiveInfinity;
            return there && (!goal.OnFoot || Time.time > way.ThereSince + LooksThrough);
        }

        /// <summary>Whether he gets on, or has somebody to fight.</summary>
        private void Follow(Band band, DuelistBrain man, Vector3 at, float d)
        {
            if (!_tracks.TryGetValue(man, out Track track))
            {
                _tracks[man] = track = new Track { At = at, Since = Time.time };
            }

            bool shoots = man.ShotsLoosed != track.Shots;
            bool fights = shoots || (man.Opponent != null && (man.Opponent.transform.position - at).sqrMagnitude < IsAtHim * IsAtHim);
            track.Shots = man.ShotsLoosed;
            if (fights || (at - track.At).sqrMagnitude > Moved * Moved)
            {
                (track.At, track.Since) = (at, Time.time);
            }
            else if (Time.time > track.Since + StandsAbout)
            {
                band.Idle++;
                _idleSoFar += d < C.WallD + C.WallHalf && at.y < Overhead && Flat(at - band.Gate.Place).sqrMagnitude < 30f * 30f ? 1 : 0;
            }
        }

        private void Forget()
        {
            foreach (DuelistBrain man in _tracks.Keys.Where(m => m == null || m.Self.IsDead).ToList())
            {
                _tracks.Remove(man);
                _tookPlaceAt.Remove(man);
            }
        }

        // ------------------------------------------------------------------ how they get on

        private const string FileName = "invasion-bands.csv";
        private const string Heading = "seconds,gate,kind,standing,riding,goal,metres,inside,fighting,idle,halted,why,doors_open_for,first_metres,first_speed,first_held_by,held_by_men,held_by_horses,queueing,no_way,asking,ways,part_ways,following,leading,packs_fighting";
        private const float WritesEvery = 5f;
        private float _nextWrite;
        private bool _hasFile;

        /// <summary>Beside the frame times; it begins anew with every invasion.</summary>
        public static string FilePath => Path.Combine(Folder ?? Application.persistentDataPath, FileName);
        /// <summary>Elsewhere, for the tests: they are not to write over what was last played. Null: where it belongs.</summary>
        public static string Folder { get; set; }

        /// <summary>Every few seconds a line for each band.</summary>
        private void WriteDown()
        {
            if (Time.time < _nextWrite)
            {
                return;
            }

            _nextWrite = Time.time + WritesEvery;
            var text = new StringBuilder();
            if (!_hasFile)
            {
                text.Append(Heading).Append('\n');
            }

            foreach (Band band in _bands)
            {
                int standing = 0, riding = 0, fighting = 0, men = 0, horses = 0, queues = 0, noWay = 0, follow = 0, lead = 0, inFight = 0;
                DuelistBrain first = null;
                float nearest = float.PositiveInfinity;
                foreach (DuelistBrain man in band.Squad.Members)
                {
                    if (man != null && !man.Self.IsDead)
                    {
                        standing++;
                        riding += man.Self.Ride != null ? 1 : 0;
                        fighting += man.Opponent != null ? 1 : 0;
                        noWay += man.HasNoWay ? 1 : 0;
                        lead += man.Pack != null && man.Pack.Leader == man ? 1 : 0;
                        follow += man.Pack != null && man.Pack.Leader != man && !man.Pack.Fights ? 1 : 0;
                        inFight += man.Pack != null && man.Pack.Fights ? 1 : 0;
                        string by = man.HeldUpBy;
                        men += by is "a man" or "shields" ? 1 : 0;
                        horses += by is "a horse" or "a loose horse" ? 1 : 0;
                        queues += by == "a friend before him" ? 1 : 0;
                        float far = Metres(band.Road.Gate, man.transform.position);
                        (nearest, first) = far < nearest ? (far, man) : (nearest, first);
                    }
                }

                text.Append(FormattableString.Invariant($"{Time.time - _chargedAt:0},{band.Road.Gate},{band.Kind},{standing},{riding},{NameOf(band)},{Metres(band.Road.Gate, band.Squad.Centre):0},"))
                    .Append(FormattableString.Invariant($"{band.Inside},{fighting},{band.Idle},{(!band.IsIn && band.Squad.Halts ? 1 : 0)},{band.Why},"))
                    .Append(FormattableString.Invariant($"{(band.Road.Doors.IsOpen ? Mathf.Min(9999f, Time.time - band.Road.Doors.OpenedAt) : -1f):0},{(first != null ? nearest : 0f):0},"))
                    .Append(FormattableString.Invariant($"{(first != null ? first.Speed : 0f):0.0},{(first != null ? first.HeldUpBy : string.Empty)},{men},{horses},{queues},{noWay},{_levy.Host.Asking},{_levy.Host.Ways},{_levy.Host.PartWays},{follow},{lead},{inFight}")).Append('\n');
            }

            try
            {
                if (_hasFile)
                {
                    File.AppendAllText(FilePath, text.ToString());
                }
                else
                {
                    File.WriteAllText(FilePath, text.ToString());
                    Debug.Log($"[Horde] how the bands get on is written to {FilePath}");
                }

                _hasFile = true;
            }
            catch (Exception problem) when (problem is IOException or UnauthorizedAccessException)
            {
                _nextWrite = float.PositiveInfinity;
                Debug.LogWarning($"[Horde] {FilePath} not written: {problem.Message}");
            }
        }

        private string NameOf(Band band)
        {
            Goal goal = band.Goal;
            return band.IsIn ? band.Inside > 0 ? "city" : "gate" : goal == band.Gate ? "gate" : goal == band.Climb ? "ladder" : goal == _his ? "post" : goal.Refuge != null ? "senators" : goal.Outside != null ? "away" : "square";
        }

        private string WhyOf(Band band)
        {
            Road road = band.Road;
            return band.IsIn ? "each for himself"
                : band.Squad.Wedge != null ? "wedge " + band.Squad.Wedge.Now
                : band.Shoots ? "shoots at the wall"
                : band.Kind == Kind.Stormers && band.Goal == band.Climb ? "behind the ram"
                : band.WaitsForTheBridge ? "waits before the bridge"
                : band.InLine ? !road.Doors.IsOpen ? "doors shut" : road.Grating.IsShut ? "grating down" : "lets those in armour go first"
                : band.Goal == band.Climb ? "climbs or carries"
                : band.Squad.Engaged ? "fights"
                : road.Shields != null && band.Goal == band.Gate ? "shields in the gate"
                : "on its way";
        }
    }
}
