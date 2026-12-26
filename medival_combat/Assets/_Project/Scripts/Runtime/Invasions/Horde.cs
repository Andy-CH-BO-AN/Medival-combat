using System.Collections;
using System.Collections.Generic;
using System.Linq;
using MedievalCombat.AI;
using MedievalCombat.App;
using MedievalCombat.Arena;
using MedievalCombat.Battles;
using MedievalCombat.Combat;
using MedievalCombat.Feedback;
using MedievalCombat.Lobby;
using MedievalCombat.Mounts;
using MedievalCombat.Sieges;
using UnityEngine;
using C = MedievalCombat.Arena.RomanCityLayout;
using L = MedievalCombat.Arena.ColosseumLayout;

namespace MedievalCombat.Invasions
{
    /// <summary>
    /// The Germans. The men on foot begin: some push a ram (<see cref="Ram"/>) up the road and batter the doors of the gate
    /// (<see cref="CityDoors"/>), while the others come along the outside of the wall with ladders and climb it beside the
    /// gate (<see cref="Escalade"/>). Until the doors give the riders, in bands of ten on the roads to the two gates, ride
    /// round and round out of a bow's shot; those with bows ride along the wall and shoot at whoever holds it. Then the
    /// few in armour charge in first, whoever stands there, and all the others after them; the archers come last.
    /// When nobody holds the wall any more the men on foot go in by the gate too.
    /// Once a band is in it goes for the nearest place where there is something for it, strikes down whom it meets on the
    /// way, and goes on from there to another. For every one who falls another comes the same way.
    /// The men of each road have a chief with a banner: when he falls they ride back out for a while.
    /// </summary>
    public sealed class Horde : MonoBehaviour
    {
        private const int BandSize = 10, PerFrame = 6;
        /// <summary>The foremost bands stand so far from their gate (m), beyond the bridge in the west, two abreast and so far apart.</summary>
        private const float FirstRow = 134f, Rows = 9.4f, Beside = 10.5f, LastRow = 184f;
        /// <summary>Before them the riders in armour, the men of the ram, and the ram itself, which goes so fast (m, m/s).</summary>
        private const float ArmourFrom = 126f, RamsMenFrom = 118f, RamFrom = 110f, RamPace = 2.4f;
        /// <summary>Of each road: there those in armour wait until the doors give, and there the round of the others begins, whose end is the same for both (m). On the western road that is beyond the bridge.</summary>
        private static readonly (float armour, float round)[] Waiting = { (71f, 102f), (112f, 143f) };
        private const float RoundEnds = 179f, RoundHalf = 11f;
        /// <summary>A band rides for a point so far ahead of it on its round (m), nearer if the next band is not so far before it.</summary>
        private const float RidesFor = 24f, KeepsBehindNext = 14f, Slowly = 9f;
        /// <summary>The ladders have got to the wall by then: the archers' round leads over the way they are carried (s).</summary>
        private const float LaddersAreUp = 50f;
        /// <summary>When the doors have given the others follow those in armour so much later, and the archers so much (s); and them no shield wall in the gate holds up any longer than this (s).</summary>
        private const float OthersFollow = 6f, ArchersFollow = 25f, ArchersWait = 120f;
        /// <summary>From so far off others come to the ram for those who fell at it (m).</summary>
        private const float HelpAtTheRam = 70f;
        /// <summary>In armour they go through the gate in a column, so many abreast.</summary>
        private const int InColumn = 2;
        /// <summary>The number of the band at the ram, where others have that of the flank they climb on.</summary>
        private const int AtTheRam = Escalade.Flanks;
        /// <summary>Those of them who have no hand on it stay so far behind it; and whoever comes has to be able to get here, so far out of the gate (m).</summary>
        private const float BehindTheRam = 8f, BeforeTheGate = 8f;
        /// <summary>So many have to be missing on a road, or for so long (s), before more come up it.</summary>
        private const int Enough = 6;
        private const float LongEnough = 12f;
        /// <summary>A band is where it wanted to be this near to it (m), and looks about there for so long (s); among houses, or while they still get off, longer.</summary>
        private const float There = 14f, LooksAbout = 1.5f, LooksThrough = 6f;
        /// <summary>Nearer than this to its goal it no longer gallops (m).</summary>
        private const float Reins = 30f;
        /// <summary>Horses without a rider that may be about for the player to catch.</summary>
        private const int LooseHorses = 12;
        /// <summary>So long do they stay away when their chief has fallen, and it takes as long as this until another leads them (s).</summary>
        public const float StayAway = 30f;
        private const float NextChief = 150f;
        /// <summary>On foot they go only so far out of the gate (m), and are waited for so much longer (s).</summary>
        private const float OutsideOnFoot = 20f, WaitsForThem = 45f;
        /// <summary>One of them near the player shouts this often (s), at most so far off (m); the roar is taken up again after so long, each time louder.</summary>
        private const float ShoutsEvery = 5f, Heard = 45f, RoarAgain = 2.8f;
        private const int Roars = 3;
        /// <summary>Storming a gate they mind only those so near to it or to themselves (m), and nobody so much higher; in the city anybody they see who is not so much higher than they are or are to go.</summary>
        private const float AtTheGate = 16f, Overhead = 3.5f;
        /// <summary>A shield wall that has kept a band out for so long (s) is fought on foot, by so many bands of a road at most.</summary>
        private const float KeptOut = 5f;
        private const int OnFootAtAGate = 2;
        /// <summary>As long as a gate is held against them so many bands press on into it at once. The others stand ready behind them, the first row so far from it and each so far behind the other (m), two abreast where the road is as broad as this to either side, so far apart.</summary>
        private const int AtOnce = 3;
        private const float FirstInLine = 18f, LinesApart = 11f, ForTwo = 16f, TwoAbreast = 8f;
        /// <summary>Whoever stands on the wall so near to the middle of a gate holds it (m). Nobody there, or somebody again, for so long (s): then it counts.</summary>
        private const float HoldsTheWall = 66f, Settled = 2f;
        /// <summary>A band goes this much further (m) rather than to where another is going already.</summary>
        private const float RatherAlone = 25f;
        /// <summary>Horses whose riders fight on foot before a gate run back so far from it (m), for so long at most (s).</summary>
        private const float RunsBack = 80f, RunsFor = 30f;
        /// <summary>No faster than this, or it would run down whoever is in its way (of its pace).</summary>
        private const float Trots = 0.5f;

        /// <summary>The riders of a road, or its men on foot: how many there are to be, and are.</summary>
        private sealed class Muster
        {
            public int Quota, Standing;
            public float ShortSince = float.PositiveInfinity;
        }

        private sealed class Road
        {
            public int Gate, Bands;
            public readonly Muster Riders = new Muster(), Archers = new Muster(), Climbers = new Muster();
            /// <summary>Where nobody comes on foot: null; and then the gate's doors stand open from the start.</summary>
            public Escalade Walls;
            public Ram Ram;
            public CityDoors Doors;
            public FallingGate Grating;
            /// <summary>Where riders ride round until the doors give, and the archers on either flank of the gate.</summary>
            public Round Round;
            public Round[] ArchersRounds;
            /// <summary>Who stands on the wall beside the gate, and whether that is anybody, once it has settled.</summary>
            public readonly List<MeleeCombatant> Above = new List<MeleeCombatant>();
            public bool WallHeld;
            public float OtherwiseSince = float.PositiveInfinity;
            /// <summary>Nobody gets through the gate.</summary>
            public bool IsBarred => !Doors.IsOpen || Grating.IsShut;
            /// <summary>Their men on foot climb: the wall is held, or nobody gets through the gate.</summary>
            public bool Climbs => WallHeld || IsBarred;
            public int Standing => Riders.Standing + Archers.Standing + Climbers.Standing;
            public MeleeCombatant Chief;
            public float ChiefFrom = float.NegativeInfinity;
            /// <summary>Until then its men are out of the city.</summary>
            public float AwayUntil = float.NegativeInfinity;
            public bool IsAway;
            /// <summary>Their chief fell before they had set out.</summary>
            public bool LostEarly;
        }

        private enum Kind
        {
            Common,
            /// <summary>In armour, on armoured horses. Others come for them who are not.</summary>
            Heavy,
            Archers,
            OnFoot,
        }

        /// <summary>A long round to ride: up one side, about, and down the other.</summary>
        private sealed class Round
        {
            private readonly System.Func<float, float, Vector3> _at;
            private readonly float _long, _half;

            /// <param name="at">The place so far along it and so far to the side of its middle line (m).</param>
            public Round(System.Func<float, float, Vector3> at, float @long, float half) => (_at, _long, _half) = (at, @long, half);

            /// <summary>Places on it so far apart (m), worked out once: they are asked for again and again.</summary>
            private const float Fine = 5f;
            private Vector3[] _places;

            public float Length => 2f * _long + 2f * Mathf.PI * _half;

            /// <summary>So far round (m).</summary>
            public Vector3 At(float metres)
            {
                float s = Mathf.Repeat(metres, Length), turn = Mathf.PI * _half;
                Vector3 place = s < _long ? _at(s, _half)
                    : s < _long + turn ? About(_long, (s - _long) / _half)
                    : s < 2f * _long + turn ? _at(2f * _long + turn - s, -_half)
                    : About(0f, Mathf.PI + (s - 2f * _long - turn) / _half);
                place.y = C.Height(place.x, place.z);
                return place;

                Vector3 About(float end, float angle) => _at(end + Mathf.Sin(angle) * _half, Mathf.Cos(angle) * _half);
            }

            /// <summary>How far round the place on it is that is nearest to this one (m).</summary>
            public float Nearest(Vector3 to)
            {
                _places ??= Enumerable.Range(0, Mathf.CeilToInt(Length / Fine)).Select(i => At(i * Fine)).ToArray();
                float best = 0f, least = float.PositiveInfinity;
                for (int i = 0; i < _places.Length; i++)
                {
                    float far = Flat(_places[i] - to).sqrMagnitude;
                    if (far < least)
                    {
                        (least, best) = (far, i * Fine);
                    }
                }

                return best;
            }
        }

        private sealed class Band
        {
            public Kind Kind;
            /// <summary>It rides about until it may go in, on this round; null: it waits in its place. And how far round it is (m).</summary>
            public bool Rides;
            public Round Round;
            public float Along;
            public Squad Squad;
            public Goal Goal;
            public Road Road;
            public float ThereSince = float.PositiveInfinity;
            /// <summary>The gate they come through, where they go from there if that is settled, and since when it has been held against them.</summary>
            public Goal Gate, Then;
            public float KeptOutSince = float.PositiveInfinity;
            /// <summary>Of men on foot: up on the wall, and on which flank of the gate, or at the ram; null: they are riders. Archers ride about before that flank.</summary>
            public Goal Climb;
            public int Flank;
            public bool IsOnFoot => Climb != null;
            /// <summary>There is no room for it at the gate yet: it stands ready behind the others.</summary>
            public bool InLine;
            /// <summary>In armour it charges the shields in the gate together once.</summary>
            public bool HasCharged;
            public bool Storms => Goal == Gate || (Climb != null && Goal == Climb);
        }

        /// <summary>A place they go for.</summary>
        private sealed class Goal
        {
            /// <summary>As far as they get in the saddle, and where they want to get to.</summary>
            public Vector3 Before, Place;
            /// <summary>No horse gets to it.</summary>
            public bool OnFoot;
            /// <summary>The senators who hide there; null: none.</summary>
            public Refuge Refuge;
            /// <summary>Whom they want there; the place is where he stands.</summary>
            public Squad Prey;
        }

        /// <summary>A horse on its way out of the press before a gate.</summary>
        private sealed class Loose
        {
            public Mount Horse;
            public Vector3 Home;
            public float Until;
        }

        private readonly List<Road> _roads = new List<Road>();
        private readonly List<Band> _bands = new List<Band>();
        private readonly List<MeleeCombatant> _men = new List<MeleeCombatant>();
        private Levy _levy;
        private GermanDress _dress;
        private InvasionPlan _plan;
        private Goal _his;
        private readonly List<Loose> _loose = new List<Loose>();
        private readonly List<Goal> _hunts = new List<Goal>(), _roams = new List<Goal>(), _climbs = new List<Goal>();
        private bool _charges, _coming, _leaves;
        private float _chargedAt;
        private float _nextLook, _nextShout;
        private int _made;

        /// <summary>Everyone who has come so far; the fallen are taken out as they are cleared away.</summary>
        public IReadOnlyList<MeleeCombatant> Men => _men;
        /// <summary>All who are on their feet or in the saddle.</summary>
        public int Standing => _roads.Sum(r => r.Standing);
        /// <summary>How many have come up the roads after the first charge.</summary>
        public int CameLater { get; private set; }

        /// <summary>The chiefs who are about, one to a road.</summary>
        public IEnumerable<MeleeCombatant> Chiefs => _roads.Where(r => r.Chief != null && !r.Chief.IsDead).Select(r => r.Chief);

        /// <summary>Where they stand out on the roads.</summary>
        public IEnumerable<Vector3> Roads
        {
            get
            {
                foreach (Road road in _roads)
                {
                    yield return InvasionRoads.From(road.Gate, FirstRow).at;
                }
            }
        }

        // ------------------------------------------------------------------ drawn up

        /// <summary>Of each road: whether anybody holds the wall beside its gate, and the ladders for it.</summary>
        public bool IsWallHeld(int gate) => _roads[gate].WallHeld;
        public Escalade WallsOf(int gate) => _roads[gate].Walls;
        /// <summary>The ram before a gate; null: nobody comes on foot. And the gate's doors.</summary>
        public Ram RamOf(int gate) => _roads[gate].Ram;
        public CityDoors DoorsOf(int gate) => _roads[gate].Doors;
        /// <summary>Its doors still hold.</summary>
        public bool IsShut(int gate) => gate < _roads.Count && !_roads[gate].Doors.IsOpen;

        /// <param name="refuges">Where those hide whom they have come for.</param>
        /// <param name="gratings">Of each gate that is attacked.</param>
        /// <param name="doors">The same. They are shut where there is a ram to break them.</param>
        public IEnumerator DrawUp(Levy levy, IReadOnlyList<Refuge> refuges, IReadOnlyList<FallingGate> gratings, IReadOnlyList<CityDoors> doors, GermanDress dress, PropMaterials materials)
        {
            InvasionPlan plan = levy.Plan;
            (_levy, _plan, _dress) = (levy, plan, dress);
            Choose(refuges);
            const int gates = InvasionRoads.Gates;
            var taken = new List<Vector3>();
            for (int gate = 0; gate < gates; gate++)
            {
                int Share(int all) => all * (gate + 1) / gates - all * gate / gates;
                var road = new Road { Gate = gate, Grating = gratings[gate], Doors = doors[gate] };
                int heavies = Share(plan.Heavies);
                road.Archers.Quota = Share(plan.HorseArchers);
                road.Riders.Quota = Share(plan.Riders) - road.Archers.Quota;
                road.Climbers.Quota = Share(plan.Climbers);
                _roads.Add(road);
                road.Doors.Broke += () => ComeIn(road);
                LayRound(road);
                if (heavies > 0)
                {
                    yield return Raise(road, OnTheRoad(gate, ArmourFrom, 0f), heavies, taken, PerFrame, Kind.Heavy);
                }

                int common = road.Riders.Quota - heavies, archersFrom = Bands(common), bands = archersFrom + Bands(road.Archers.Quota);
                for (int b = 0; b < bands; b++)
                {
                    bool alone = b == bands - 1 && b % 2 == 0, shoot = b >= archersFrom;
                    yield return Raise(road, OnTheRoad(gate, FirstRow + b / 2 * Rows, alone ? 0f : b % 2 == 0 ? -Beside : Beside),
                        shoot ? OfBand(road.Archers.Quota, b - archersFrom) : OfBand(common, b), taken, PerFrame, shoot ? Kind.Archers : Kind.Common);
                }

                if (road.Climbers.Quota == 0)
                {
                    continue;
                }

                Escalade walls = road.Walls = Escalade.Build(transform, gate, materials);
                road.ArchersRounds = new Round[Escalade.Flanks];
                for (int i = 0; i < Escalade.Flanks; i++)
                {
                    int side = i;
                    road.ArchersRounds[i] = new Round((along, outwards) => walls.ArchersRound(side, along, outwards), Escalade.RoundLong, Escalade.RoundHalf);
                }

                int onFoot = Bands(road.Climbers.Quota);
                for (int b = 0; b < onFoot; b++)
                {
                    // The last of them have the ram.
                    bool rams = b > 0 && b == onFoot - 1;
                    int flank = rams ? AtTheRam : b % Escalade.Flanks;
                    yield return Raise(road, rams ? OnTheRoad(gate, RamsMenFrom, 0f) : road.Walls.Muster(flank, b / Escalade.Flanks), OfBand(road.Climbers.Quota, b), taken, PerFrame, Kind.OnFoot, flank);
                    if (rams)
                    {
                        road.Ram = BuildRam(road, materials);
                        road.Doors.Shut();
                    }
                }
            }
        }

        private static int Bands(int men) => Mathf.CeilToInt(men / (float)BandSize);

        /// <summary>How many of so many are in the band with this number.</summary>
        private static int OfBand(int men, int band) => men * (band + 1) / Bands(men) - men * band / Bands(men);

        /// <summary>On the road, out of a bow's shot.</summary>
        private static void LayRound(Road road)
        {
            Vector3 near = InvasionRoads.From(road.Gate, Waiting[road.Gate].round).at, far = InvasionRoads.From(road.Gate, RoundEnds).at, way = Flat(far - near);
            float metres = way.magnitude;
            way /= metres;
            Vector3 right = Vector3.Cross(Vector3.up, way);
            road.Round = new Round((along, aside) => near + way * along + right * aside, metres, RoundHalf);
        }

        /// <summary>
        /// Up the middle of the road, and the last of it straight at the great way of the gate. When that is broken it is
        /// drawn back to the side of the road, on the right hand of whoever rides in.
        /// </summary>
        private Ram BuildRam(Road road, PropMaterials materials)
        {
            const float straight = 6f, bent = 22f, drawnBack = 15f, turns = 12f, aside = 9.5f; // more than its own length straight, so that no part of it leaps when it begins to go aside
            Vector3 face = Colosseum.FaceOf(road.Gate), outward = road.Doors.Outward, right = Vector3.Cross(Vector3.up, -outward);
            float begins = Flat(face - InvasionRoads.Middle(road.Gate, 0f)).magnitude; // the road is measured from within the gate
            Vector3 Way(float o) => Vector3.Lerp(face + outward * o, InvasionRoads.Middle(road.Gate, o + begins), Mathf.SmoothStep(0f, 1f, (o - straight) / (bent - straight)));
            Vector3 Aside(float o)
            {
                float t = Mathf.SmoothStep(0f, 1f, (o - straight) / turns);
                return face + outward * Mathf.Lerp(o, 0.8f * o, t) + right * (aside * t);
            }

            return Ram.Build(RamModel.Build(transform, materials), road.Doors, Way, LandAt, -outward, RamFrom, RamPace, Aside, drawnBack);
        }

        /// <summary>How high the road lies here; the bridge over the river is higher than the land under it.</summary>
        private static float LandAt(Vector3 at)
        {
            (Vector2 middle, Vector2 way) = C.Crossing;
            Vector2 off = new Vector2(at.x, at.z) - middle;
            bool onTheBridge = Mathf.Abs(Vector2.Dot(off, way)) < C.BridgeLength * 0.5f && Mathf.Abs(off.x * way.y - off.y * way.x) < C.BridgeHalf;
            return onTheBridge ? C.BridgeEnd + C.BridgeRise : C.Height(at.x, at.z);
        }

        /// <summary>So far from the gate and so much to the side (m), and the way inwards from there.</summary>
        private static (Vector3 at, Vector3 inward) OnTheRoad(int gate, float metres, float aside)
        {
            (Vector3 at, Vector3 inward) = InvasionRoads.From(gate, metres);
            return (at + Vector3.Cross(Vector3.up, inward) * aside, inward);
        }

        /// <summary>Where there is something for them in the city: the player's post, where the senators hide, and else the squares and the sand.</summary>
        private void Choose(IReadOnlyList<Refuge> refuges)
        {
            Post post = _plan.Post;
            _his = new Goal { Before = post.Before, Place = post.Place, OnFoot = post.OnFoot };
            foreach (Refuge refuge in refuges)
            {
                _hunts.Add(new Goal { Before = refuge.Before, Place = refuge.Place, OnFoot = true, Refuge = refuge });
            }

            foreach (Vector3 open in new[] { Vector3.zero, new Vector3(0f, 0f, 84f), L.Point(L.ExitTunnelDegrees[1] * Mathf.Deg2Rad, L.OuterD + 6f), L.Point(C.MainStreets[3].Theta, 56f) }) // the southern street, before the market
            {
                _roams.Add(new Goal { Before = open, Place = open });
            }
        }

        /// <summary>A band of this road, set out there, looking that way.</summary>
        /// <param name="flank">Of men on foot: they climb the wall on that flank of the gate, or have the ram.</param>
        private IEnumerator Raise(Road road, (Vector3 at, Vector3 inward) from, int count, List<Vector3> taken, int perFrame, Kind kind, int flank = 0)
        {
            (Vector3 at, Vector3 inward) = from;
            bool rides = kind != Kind.OnFoot;
            Muster muster = kind == Kind.Archers ? road.Archers : rides ? road.Riders : road.Climbers;
            List<Vector3> places = BattleGround.Ranks(_levy.Ground, at, inward, InvasionRoads.From(road.Gate, BeforeTheGate).at, count, rides, taken); // the gate may be shut
            Squad squad = _levy.Host.Raise(Sides.Second);
            squad.WayTo = _ => null; // each fights whom he meets, but they go where they are sent
            squad.Waits = at; // until all of it is there
            squad.Restless = true;
            muster.Standing += count;
            foreach (Vector3 place in places)
            {
                bool leads = kind == Kind.Common && road.Chief == null && Time.time >= road.ChiefFrom;
                Germans.Look look = leads ? Germans.Chief : kind == Kind.Heavy ? Germans.Heavy(_levy.Random) : kind == Kind.Archers ? Germans.HorseArcher(_levy.Random)
                    : rides ? Germans.Rider(_levy.Random) : Germans.Climber(_levy.Random);
                MeleeCombatant man = look.Man.Pick(_plan.Soldiers, _plan.Weapons, _plan.Mounts)
                    .Stand(_plan.FighterPrefab, _plan.Soldiers, _plan.Weapons, transform, place + Vector3.up * 0.05f, Quaternion.LookRotation(inward), _plan.Mounts);
                _dress.Put(man, look);
                if (leads)
                {
                    road.Chief = man;
                    Banner.Give(man, _dress);
                    man.Health.Died += (_, _) => LoseChief(road);
                }

                _levy.Enlist(man, squad);
                man.Health.Died += (_, _) => muster.Standing--;
                _men.Add(man);
                if (++_made % perFrame == 0)
                {
                    yield return null;
                }
            }

            // Every other band on the player's road goes for his post, once it is through the gate.
            Vector3 inside = Posts.All[road.Gate].Place;
            if (kind == Kind.Archers)
            {
                int OnThis(int side) => _bands.Where(b => b.Kind == Kind.Archers && b.Road == road && b.Flank == side).Sum(b => b.Squad.Standing);
                flank = OnThis(1) < OnThis(0) ? 1 : 0;
            }

            var band = new Band { Kind = kind, Squad = squad, Road = road, Gate = new Goal { Before = inside, Place = inside }, Climb = rides ? null : new Goal { Before = inside, Place = inside }, Flank = flank };
            band.Then = kind == Kind.Common && road.Gate == _plan.Post.Gate && road.Bands++ % 2 == 0 ? _his : null;
            squad.Ignores = place => IsNoneOfTheirs(band, place);
            Send(band, band.Gate);
            _bands.Add(band);
            if (_charges)
            {
                SetOff(squad);
            }

            if (_leaves || road.IsAway)
            {
                SendAway(band); // the last of them were just coming up when it was over, or their chief fell
            }
        }

        // ------------------------------------------------------------------ the charge

        /// <summary>How many of them are on their feet so near to a place (m), and no more than so much above or below it.</summary>
        /// <param name="inside">Only those who are in the city.</param>
        public int Near(Vector3 place, float within, float above = float.PositiveInfinity, bool inside = false)
        {
            int near = 0;
            foreach (MeleeCombatant man in _men)
            {
                near += man != null && !man.IsDead && (man.transform.position - place).sqrMagnitude < within * within && Mathf.Abs(man.transform.position.y - place.y) < above
                    && (!inside || Garrison.IsWithin(man.transform.position)) ? 1 : 0;
            }

            return near;
        }

        /// <summary>He has hurt one of them, or come so near that they do not wait for the end of the horn.</summary>
        public bool IsRousedBy(MeleeCombatant man)
        {
            const float near = 45f;
            foreach (MeleeCombatant rider in _men)
            {
                if (rider != null && (rider.IsDead || rider.Health.HasLastHit || (rider.transform.position - man.transform.position).sqrMagnitude < near * near))
                {
                    return true;
                }
            }

            return false;
        }

        public void Charge()
        {
            (_charges, _chargedAt) = (true, Time.time);
            foreach (Road road in _roads)
            {
                LookUp(road);
                road.WallHeld = road.Above.Count > 0; // from now on it takes a while to settle
                SetLadders(road);
            }

            foreach (Band band in _bands)
            {
                Lead(band);
                SetOff(band.Squad);
            }

            StartCoroutine(Roar());
            foreach (Road road in _roads)
            {
                if (road.LostEarly)
                {
                    RideOut(road);
                }
            }
        }

        /// <summary>The roar they were feared for, again and again, and louder each time.</summary>
        private IEnumerator Roar()
        {
            for (int i = 0; i < Roars; i++)
            {
                // Hundreds of throats carry across the city, a sound in the game some forty metres: it is heard near him, from where they come.
                Vector3 him = _levy.Player.transform.position, from = InvasionRoads.From(_plan.Post.Gate, FirstRow).at - him;
                from.y = 0f;
                SiegeSounds.Play(SoundId.MobRoar, him + Vector3.up * 2f + from.normalized * (10f - 3f * i), 1f, CueTuning.WarRoar, matters: true);
                yield return new WaitForSeconds(RoarAgain);
            }
        }

        /// <summary>Now and then one of those who are near is heard.</summary>
        private void Shout()
        {
            _nextShout = Time.time + ShoutsEvery * (0.6f + 0.8f * (float)_levy.Random.NextDouble());
            Vector3 him = _levy.Player.transform.position;
            if (IsShut(_plan.Post.Gate) && _levy.Random.NextDouble() < 0.5)
            {
                // Those who wait out on the road for the gate to give: hundreds of them, far off.
                Vector3 from = Flat(InvasionRoads.From(_plan.Post.Gate, FirstRow).at - him);
                SiegeSounds.Play(SoundId.MobRoar, him + Vector3.up * 2f + from.normalized * 24f, 0.6f, CueTuning.WarRoar);
                return;
            }

            List<MeleeCombatant> near = _men.FindAll(m => m != null && !m.IsDead && (m.transform.position - him).sqrMagnitude < Heard * Heard);
            if (near.Count > 0)
            {
                SiegeSounds.Play(SoundId.Shout, near[_levy.Random.Next(near.Count)].transform.position + Vector3.up * 2f, 0.9f, CueTuning.WarShout * (0.93f + 0.14f * (float)_levy.Random.NextDouble()));
            }
        }

        // ------------------------------------------------------------------ the chiefs

        /// <summary>Their horn, low and twice: everybody of that road rides back out, and comes again after a while.</summary>
        private void LoseChief(Road road)
        {
            (road.Chief, road.ChiefFrom) = (null, Time.time + NextChief);
            if (!_charges)
            {
                road.LostEarly = true; // as soon as the others set out
            }
            else if (!_leaves)
            {
                RideOut(road);
            }
        }

        private void RideOut(Road road)
        {
            (road.IsAway, road.AwayUntil) = (true, Time.time + StayAway);
            StartCoroutine(BlowTheirHorn(InvasionRoads.From(road.Gate, FirstRow).at));
            foreach (Band band in _bands)
            {
                if (band.Road == road)
                {
                    SendAway(band);
                }
            }
        }

        private static IEnumerator BlowTheirHorn(Vector3 from)
        {
            for (int i = 0; i < 2; i++)
            {
                SiegeSounds.Play(SoundId.Horn, from, 1f, CueTuning.HornOfTheirs * 0.9f, matters: true);
                yield return new WaitForSeconds(CueTuning.HornAgain);
            }
        }

        private static bool IsOutside(Band band)
        {
            C.Locate(band.Squad.Centre.x, band.Squad.Centre.z, out _, out float d);
            return band.Squad.Standing == 0 || d > C.WallD + 4f;
        }

        private void BringBack(Road road)
        {
            road.IsAway = false;
            foreach (Band band in _bands)
            {
                if (band.Road == road)
                {
                    band.Squad.Ignores = at => IsNoneOfTheirs(band, at);
                    Send(band, IsOutside(band) ? band.Gate : Next(band));
                }
            }
        }

        private static void SetOff(Squad squad)
        {
            foreach (DuelistBrain man in squad.Members)
            {
                if (man != null && !man.Self.IsDead)
                {
                    man.enabled = true;
                }
            }
        }

        private void Update()
        {
            using FrameCosts.Span cost = FrameCosts.Of(FrameCosts.Part.Squads);
            RunHome();
            if (!_charges || Time.time < _nextLook)
            {
                return;
            }

            _nextLook = Time.time + 1f;
            foreach (Road road in _roads)
            {
                LookUp(road);
                SetLadders(road);
                if (road.IsAway && !_leaves && Time.time >= road.AwayUntil && (Time.time >= road.AwayUntil + WaitsForThem || _bands.TrueForAll(b => b.Road != road || IsOutside(b))))
                {
                    BringBack(road);
                }
            }

            if (!_leaves && Time.time >= _nextShout)
            {
                Shout();
            }

            for (int i = _bands.Count - 1; i >= 0; i--)
            {
                Band band = _bands[i];
                if (band.Squad.Members.All(m => m == null || m.Self.IsDead))
                {
                    _levy.Host.Dismiss(band.Squad);
                    _bands.RemoveAt(i);
                }
                else
                {
                    Lead(band);
                }
            }

            _men.RemoveAll(m => m == null);
            ClearLooseHorses();
            if (!_coming && !_leaves)
            {
                StartCoroutine(MakeUp());
            }
        }

        /// <summary>The nearest place where senators are left, or the player's post, rather one where not everybody else is going; not again the one it has just looked about at.</summary>
        private Goal Next(Band band)
        {
            Goal climb = _climbs.Find(c => c.Prey.Standing > 0);
            if (climb != null && _levy.Random.NextDouble() < 0.2)
            {
                return climb;
            }

            Vector3 from = band.Squad.Standing > 0 ? band.Squad.Centre : band.Gate.Place;
            Goal best = null;
            float least = float.PositiveInfinity;
            foreach (Goal goal in _hunts.Where(h => h.Refuge.Left > 0).Append(_his).Where(g => IsWorthIt(g, band)))
            {
                float cost = Vector3.Distance(from, goal.Before) + RatherAlone * _bands.Count(b => b != band && b.Goal == goal && b.Squad.Standing > 0);
                if (goal != band.Goal && cost < least)
                {
                    (least, best) = (cost, goal);
                }
            }

            return best ?? _roams[_levy.Random.Next(_roams.Count)];
        }

        /// <summary>Not the player's post when that is the very gate this band has come through, unless he is there: they would only stand in the way of the others.</summary>
        private bool IsWorthIt(Goal goal, Band band)
        {
            const float there = 25f;
            Post post = _plan.Post;
            return goal != _his || !post.IsGate || post.Gate != band.Road.Gate || (!_levy.Player.IsDead && (_levy.Player.transform.position - post.Place).sqrMagnitude < there * there);
        }

        /// <summary>Whoever is there is no business of this band, unless he comes at them: they have a gate to storm, or he is up where they do not get to.</summary>
        private static bool IsNoneOfTheirs(Band band, Vector3 at)
        {
            if (!band.Storms)
            {
                return at.y > Mathf.Max(band.Squad.Centre.y, band.Goal.Place.y) + Overhead;
            }

            return (band.Goal == band.Gate && at.y > band.Gate.Place.y + Overhead)
                || (Flat(at - band.Squad.Centre).sqrMagnitude > AtTheGate * AtTheGate && (band.InLine || Flat(at - band.Goal.Place).sqrMagnitude > AtTheGate * AtTheGate));
        }

        private static Vector3 Flat(Vector3 v) => new Vector3(v.x, 0f, v.z);

        /// <summary>Half of it are in the city.</summary>
        private static bool IsThrough(Band band)
        {
            int inside = 0;
            foreach (DuelistBrain man in band.Squad.Members)
            {
                if (man != null && !man.Self.IsDead)
                {
                    C.Locate(man.transform.position.x, man.transform.position.z, out _, out float d);
                    inside += d < C.WallD - 3f ? 1 : 0;
                }
            }

            return inside > 0 && inside * 2 >= band.Squad.Standing;
        }

        // ------------------------------------------------------------------ at the gate

        /// <summary>The doors have given: a great shout, and those in armour ride.</summary>
        private void ComeIn(Road road)
        {
            Vector3 at = road.Doors.Place + Vector3.up * 2f;
            SiegeSounds.Play(SoundId.WoodCrash, at, 1f, 0.75f, matters: true);
            SiegeSounds.Play(SoundId.MobRoar, at + road.Doors.Outward * 6f, 1f, CueTuning.WarRoar, matters: true);
            _nextLook = 0f;
        }

        /// <summary>It rides about before the gate: until the doors give, and a little longer if others go in before it.</summary>
        private bool HasToWait(Band band)
        {
            Road road = band.Road;
            if (band.IsOnFoot || band.Goal != band.Gate || road.Ram == null || (!band.Rides && IsThrough(band)))
            {
                return false;
            }

            float since = Time.time - road.Doors.OpenedAt;
            return !road.Doors.IsOpen || band.Kind switch
            {
                Kind.Heavy => false,
                Kind.Archers => since < ArchersFollow || (since < ArchersWait && (road.Grating.IsShut || ShieldsIn(band.Gate.Place) != null)),
                _ => since < OthersFollow,
            };
        }

        /// <summary>Round and round, all of them the same way; those in armour stand ready before the others.</summary>
        private void RideAbout(Band band)
        {
            Road road = band.Road;
            Squad squad = band.Squad;
            if (!band.Rides)
            {
                (band.Rides, band.InLine) = (true, true); // whom they meet on the way there is the affair of those on foot
                (squad.Presses, squad.GetsOff, squad.GetsOffToFight) = (false, null, false);
            }

            if (squad.Standing == 0)
            {
                return;
            }

            Round round = null;
            if (band.Kind == Kind.Archers)
            {
                bool shoots = Time.time > _chargedAt + LaddersAreUp || road.Walls.IsUp(band.Flank);
                round = shoots ? road.ArchersRounds[band.Flank] : road.Round;
                (squad.Skirmishes, squad.FilesAtMost) = (shoots, shoots ? 2 : 6);
            }
            else if (band.Kind == Kind.Common)
            {
                round = road.Round;
            }

            if (round == null)
            {
                squad.Waits = OnTheRoad(road.Gate, Waiting[road.Gate].armour, 0f).at;
                squad.Gallops = Flat(squad.Waits.Value - squad.Centre).sqrMagnitude > Reins * Reins;
                return;
            }

            (band.Round, band.Along) = (round, round.Nearest(squad.Centre));
            float room = round.Length;
            foreach (Band other in _bands)
            {
                if (other != band && other.Rides && other.Round == round && other.Squad.Standing > 0)
                {
                    float ahead = Mathf.Repeat(other.Along - band.Along, round.Length);
                    room = ahead > 1f ? Mathf.Min(room, ahead) : room;
                }
            }

            squad.Waits = round.At(band.Along + (room < KeepsBehindNext ? Slowly : RidesFor));
            squad.Gallops = Flat(round.At(band.Along) - squad.Centre).sqrMagnitude > Reins * Reins;
        }

        /// <summary>The way in is free for it.</summary>
        private void RideIn(Band band)
        {
            (band.Rides, band.Round, band.Squad.Skirmishes, band.Squad.FilesAtMost) = (false, null, false, 6);
            Send(band, band.Gate);
        }

        /// <summary>In a column, so close and so fast that a wall of shields breaks under them.</summary>
        private void ChargeInArmour(Band band)
        {
            Squad shields = ShieldsIn(band.Gate.Place);
            if (band.Squad.Wedge != null)
            {
                if (band.Squad.Wedge.IsOver || band.Squad.Wedge.NeedsTarget)
                {
                    band.Squad.EndWedge();
                }
            }
            else if (shields != null && !band.HasCharged && band.Goal == band.Gate && !band.Road.IsBarred)
            {
                band.HasCharged = band.Squad.ChargeInWedge(shields, once: true, InColumn);
            }
        }

        /// <summary>Whoever is free takes hold of the ram, those who came with it first.</summary>
        private void ManTheRam(Road road)
        {
            if (road.Ram == null)
            {
                return;
            }

            road.Ram.Goes = !road.IsAway && !_leaves;
            if (!road.Ram.Goes)
            {
                road.Ram.DismissCrew();
            }

            IEnumerable<DuelistBrain> OnFoot(bool its) => _bands.Where(b => b.Road == road && b.IsOnFoot && b.Storms && b.Flank == AtTheRam == its).SelectMany(b => b.Squad.Members);
            while (road.Ram.NeedsCrew && road.Ram.Crew < road.Ram.Places)
            {
                Vector3 at = road.Ram.transform.position;
                DuelistBrain next = Escalade.Nearest(at, OnFoot(its: true)) ?? Escalade.Nearest(at, OnFoot(its: false), HelpAtTheRam);
                if (next == null)
                {
                    break;
                }

                road.Ram.TakeOn(next);
            }
        }

        /// <summary>Through it they go on at once. Kept out by a wall of shields, which no horse goes at, the foremost get off and go at it with their axes.</summary>
        private void Storm(Band band)
        {
            if (IsThrough(band))
            {
                Send(band, band.Then != null && IsWorthIt(band.Then, band) ? band.Then : Next(band));
                band.Then = null;
                return;
            }

            if (band.IsOnFoot)
            {
                StormTheWall(band);
                return;
            }

            bool held = band.Squad.Riding && Flat(band.Squad.Centre - band.Gate.Place).sqrMagnitude < 26f * 26f && IsShut(band.Gate.Place);
            band.KeptOutSince = held ? Mathf.Min(band.KeptOutSince, Time.time) : float.PositiveInfinity;
            if (band.Kind != Kind.Common || Time.time < band.KeptOutSince + KeptOut || _bands.Count(b => b.Road == band.Road && b.Storms && b.Squad.GetsOffToFight) >= OnFootAtAGate)
            {
                return;
            }

            (band.Squad.GetsOff, band.Squad.GetsOffToFight) = (band.Gate.Place, true); // those who are too far back still press on until they are near enough
            InvasionRoads.Stage stage = InvasionRoads.At(band.Road.Gate, RunsBack);
            foreach (DuelistBrain man in band.Squad.Members)
            {
                if (man != null && !man.Self.IsDead && man.Self.Ride != null)
                {
                    // To the edge of the road, or where there is no room on it (the western bridge), along the wall.
                    float side = Mathf.Sign(Vector3.Dot(man.transform.position - band.Gate.Place, L.Tangent(C.MainStreets[band.Road.Gate].Theta)));
                    Vector3 home = stage.Half >= ForTwo
                        ? OnTheRoad(band.Road.Gate, RunsBack, 0f).at + L.Tangent(C.MainStreets[band.Road.Gate].Theta) * (side * (stage.Half - 4f))
                        : Escalade.UnderTheWall(band.Road.Gate, side > 0f ? 0 : 1);
                    _loose.Add(new Loose { Horse = man.Self.Ride, Home = home });
                }
            }
        }

        /// <summary>
        /// Up the ladders as long as anybody holds the wall, or the gate is shut; else through the gate like the others.
        /// Whoever is up when nobody holds it any more goes down into the city.
        /// </summary>
        private void StormTheWall(Band band)
        {
            Road road = band.Road;
            if (!road.WallHeld && IsUp(band))
            {
                Send(band, Next(band));
                return;
            }

            bool rams = band.Flank == AtTheRam;
            Goal goal = (rams ? !road.Doors.IsOpen : road.Climbs) && road.Walls != null ? band.Climb : band.Gate;
            if (band.Goal != goal)
            {
                Send(band, goal);
            }

            if (goal == band.Climb && rams)
            {
                goal.Before = goal.Place = road.Ram.Place(road.Ram.Out + BehindTheRam); // ready to take the place of the next who falls
            }
            else if (goal == band.Climb)
            {
                Vector3 top = road.Walls.Rally(band.Flank);
                goal.Before = goal.Place = road.Walls.IsUp(band.Flank) ? FarthestAbove(road, band.Flank, top) : top;
            }
        }

        /// <summary>Along the wall from where the ladder comes up to the last of those who hold it on this flank, so that there is room behind the first who get up; where there is none on this flank, to the nearest on the other.</summary>
        private static Vector3 FarthestAbove(Road road, int flank, Vector3 top)
        {
            Vector3 gate = L.Point(C.MainStreets[road.Gate].Theta, C.WallD), along = L.Tangent(C.MainStreets[road.Gate].Theta) * (flank == 0 ? 1f : -1f);
            Vector3 best = top;
            float most = float.NegativeInfinity;
            foreach (MeleeCombatant one in road.Above)
            {
                if (one == null || one.IsDead)
                {
                    continue;
                }

                float far = Flat(one.transform.position - top).magnitude;
                bool here = Vector3.Dot(one.transform.position - gate, along) > 0f;
                float worth = here ? far : -1000f - far;
                if (worth > most)
                {
                    (most, best) = (worth, one.transform.position);
                }
            }

            return best;
        }

        /// <summary>Half of it are up on the wall.</summary>
        private static bool IsUp(Band band)
        {
            int up = 0;
            foreach (DuelistBrain man in band.Squad.Members)
            {
                up += man != null && !man.Self.IsDead && Colosseum.IsOnTheWalk(man.transform.position) ? 1 : 0;
            }

            return up > 0 && up * 2 >= band.Squad.Standing;
        }

        /// <summary>Who of the others stands on the wall beside this road's gate: soldiers, the player's squad or he himself.</summary>
        private static void LookUp(Road road)
        {
            road.Above.Clear();
            Vector3 gate = L.Point(C.MainStreets[road.Gate].Theta, C.WallD);
            foreach (MeleeCombatant one in MeleeCombatant.All)
            {
                if (!one.IsDead && one.Side == Sides.First && one.transform.position.y > Overhead && Flat(one.transform.position - gate).sqrMagnitude < HoldsTheWall * HoldsTheWall && Colosseum.IsOnTheWalk(one.transform.position))
                {
                    road.Above.Add(one);
                }
            }

            bool held = road.Above.Count > 0;
            road.OtherwiseSince = held == road.WallHeld ? float.PositiveInfinity : Mathf.Min(road.OtherwiseSince, Time.time);
            if (Time.time >= road.OtherwiseSince + Settled)
            {
                (road.WallHeld, road.OtherwiseSince) = (held, float.PositiveInfinity);
            }
        }

        private void SetLadders(Road road)
        {
            ManTheRam(road);
            if (road.Walls != null)
            {
                road.Walls.Climb(road.Climbs && !road.IsAway && !_leaves, flank => _bands.Where(b => b.Road == road && b.IsOnFoot && b.Flank == flank && b.Storms).SelectMany(b => b.Squad.Members));
            }
        }

        /// <summary>As long as the gate is held against them only the foremost press on into it; the others stand ready in rows on the road.</summary>
        /// <param name="place">Where it goes: into the gate, or its place in line.</param>
        private bool HasRoom(Band band, out Vector3 place)
        {
            Vector3 gate = place = band.Gate.Place;
            if (!band.Road.Grating.IsShut && !IsShut(gate))
            {
                return true;
            }

            float his = Flat(band.Squad.Centre - gate).sqrMagnitude;
            int before = _bands.Count(b => b != band && b.Road == band.Road && !b.IsOnFoot && b.Storms && b.Squad.Standing > 0 && Flat(b.Squad.Centre - gate).sqrMagnitude < his);
            if (before < AtOnce)
            {
                return true;
            }

            before -= AtOnce;
            float metres = FirstInLine;
            int abreast = Abreast(band.Road.Gate, metres);
            while (before >= abreast && metres < LastRow)
            {
                before -= abreast;
                metres += LinesApart;
                abreast = Abreast(band.Road.Gate, metres);
            }

            place = OnTheRoad(band.Road.Gate, metres, abreast == 1 ? 0f : before == 0 ? -TwoAbreast : TwoAbreast).at;
            return false;
        }

        private static int Abreast(int gate, float metres) => InvasionRoads.At(gate, metres).Half >= ForTwo ? 2 : 1;

        /// <summary>A wall of shields stands in this gate.</summary>
        private bool IsShut(Vector3 gate) => ShieldsIn(gate) != null;

        private Squad ShieldsIn(Vector3 gate)
        {
            foreach (Squad squad in _levy.Host.Squads)
            {
                if (squad.Side == Sides.First && squad.Shell != null && Flat(squad.Centre - gate).sqrMagnitude < AtTheGate * AtTheGate)
                {
                    return squad;
                }
            }

            return null;
        }

        /// <summary>The horses of those who got off make room for the others.</summary>
        private void RunHome()
        {
            for (int i = _loose.Count - 1; i >= 0; i--)
            {
                Loose one = _loose[i];
                if (one.Horse == null || one.Horse.IsDead)
                {
                    _loose.RemoveAt(i);
                    continue;
                }

                if (one.Horse.Rider != null)
                {
                    if (one.Until > 0f || one.Horse.Rider.TryGetComponent(out DuelistBrain man) && man.Squad is { GetsOffToFight: false })
                    {
                        _loose.RemoveAt(i); // somebody has caught it, or its rider stays on
                    }

                    continue;
                }

                one.Until = one.Until > 0f ? one.Until : Time.time + RunsFor;
                Vector3 way = Flat(one.Home - one.Horse.transform.position);
                if (Time.time > one.Until || way.sqrMagnitude < 8f * 8f)
                {
                    one.Horse.Motor.Steer(0f, 0f, false);
                    _loose.RemoveAt(i);
                    continue;
                }

                float bearing = Vector3.SignedAngle(one.Horse.transform.forward, way, Vector3.up);
                one.Horse.Motor.Steer(Mathf.Abs(bearing) > 60f ? 0.3f : Trots, Mathf.Clamp(bearing / 25f, -1f, 1f), false);
            }
        }

        /// <summary>The way up to these is free now: some of them get off here and go for them.</summary>
        public void GoUpTo(Squad prey, Vector3 before) => _climbs.Add(new Goal { Before = before, Place = before, OnFoot = true, Prey = prey });

        /// <summary>The way up to them is held again: whoever was after them goes elsewhere.</summary>
        public void LeaveBe(Squad prey)
        {
            _climbs.RemoveAll(c => c.Prey == prey);
            foreach (Band band in _bands)
            {
                if (band.Goal.Prey == prey)
                {
                    Send(band, Next(band));
                }
            }
        }

        private static void Send(Band band, Goal goal)
        {
            (band.Goal, band.ThereSince) = (goal, float.PositiveInfinity);
            (band.Rides, band.Round, band.Squad.Skirmishes, band.Squad.FilesAtMost) = (false, null, false, 6);
            band.KeptOutSince = float.PositiveInfinity;
            (band.Squad.GetsOff, band.Squad.GetsOffToFight) = (goal.OnFoot ? goal.Before : (Vector3?)null, false);
            band.Squad.Presses = band.Storms;
        }

        /// <summary>On to where it wants to go, and once it has found nothing there to the next place.</summary>
        private void Lead(Band band)
        {
            if (HasToWait(band))
            {
                RideAbout(band);
                return;
            }

            if (band.Rides)
            {
                RideIn(band);
            }

            if (band.Kind == Kind.Heavy)
            {
                ChargeInArmour(band);
            }

            if (band.Storms)
            {
                Storm(band);
            }

            if (band.Goal.Prey?.Leader != null)
            {
                band.Goal.Place = band.Goal.Prey.Leader.transform.position;
            }

            bool rides = band.Squad.Riding || band.Squad.Standing == 0; // on foot they go all the way
            Vector3 goal = rides ? band.Goal.Before : band.Goal.Place;
            band.InLine = rides && !band.IsOnFoot && band.Goal == band.Gate && !HasRoom(band, out goal);
            Vector3 off = goal - band.Squad.Centre;
            bool upThere = Mathf.Abs(off.y) < 2f;
            off.y = 0f;
            float far = band.Squad.Standing > 0 ? off.magnitude : float.PositiveInfinity;
            if (far > There || !upThere || band.Squad.Engaged || band.Storms || _leaves || band.Road.IsAway)
            {
                band.ThereSince = float.PositiveInfinity;
            }
            else if (float.IsPositiveInfinity(band.ThereSince))
            {
                band.ThereSince = Time.time;
            }
            else if (Time.time > band.ThereSince + (band.Goal.OnFoot ? LooksThrough : LooksAbout))
            {
                Send(band, Next(band));
            }

            if (band.Road.IsAway && !rides)
            {
                band.Squad.OpenUp(rush: true); // they run
            }

            band.Squad.Waits = goal;
            band.Squad.Gallops = far > Reins;
        }

        /// <summary>They have what they came for: they ride off again by the nearest road, and leave everybody alone who lets them.</summary>
        public void Leave()
        {
            _leaves = true;
            foreach (Band band in _bands)
            {
                SendAway(band);
            }
        }

        private void SendAway(Band band)
        {
            // Off for good by the nearest road; without their chief back up their own.
            Vector3 from = band.Squad.Standing > 0 ? band.Squad.Centre : _levy.Player.transform.position, away = from;
            float least = float.PositiveInfinity;
            foreach (Road road in _leaves ? _roads : new List<Road> { band.Road })
            {
                Vector3 end = band.IsOnFoot && road.Walls != null ? _leaves ? road.Walls.Arrival(band.Flank % Escalade.Flanks).at : road.Walls.Rest(band.Flank % Escalade.Flanks)
                    : InvasionRoads.From(road.Gate, _leaves ? LastRow : band.Squad.Riding || band.Squad.Standing == 0 ? FirstRow : OutsideOnFoot).at;
                if ((end - from).sqrMagnitude < least)
                {
                    (least, away) = ((end - from).sqrMagnitude, end);
                }
            }

            Send(band, new Goal { Before = away, Place = away });
            band.Squad.Ignores = _ => true;
            band.Squad.EndWedge();
            Lead(band);
        }

        /// <summary>One band at a time comes up a road on which enough have fallen, or along the wall.</summary>
        private IEnumerator MakeUp()
        {
            _coming = true;
            foreach (Road road in _roads)
            {
                if (_leaves)
                {
                    break;
                }

                foreach (Muster muster in new[] { road.Riders, road.Archers, road.Climbers })
                {
                    if (road.IsAway || _leaves)
                    {
                        break;
                    }

                    int missing = muster.Quota - muster.Standing;
                    muster.ShortSince = missing <= 0 ? float.PositiveInfinity : Mathf.Min(muster.ShortSince, Time.time);
                    if (missing <= 0 || (missing < Enough && Time.time < muster.ShortSince + LongEnough))
                    {
                        continue;
                    }

                    int count = Mathf.Min(missing, BandSize);
                    var taken = _men.Where(m => m != null && !m.IsDead).Select(m => m.transform.position).ToList();
                    if (muster != road.Climbers)
                    {
                        if (!IsOutOfSight(InvasionRoads.From(road.Gate, LastRow).at))
                        {
                            continue; // as long as he stands out there
                        }

                        muster.ShortSince = float.PositiveInfinity;
                        CameLater += count;
                        yield return Raise(road, OnTheRoad(road.Gate, LastRow, 0f), count, taken, 1, muster == road.Archers ? Kind.Archers : Kind.Common);
                    }
                    else if (road.Ram != null && !road.Doors.IsOpen && _bands.Where(b => b.Road == road && b.Flank == AtTheRam).Sum(b => b.Squad.Standing) < road.Ram.Places && IsOutOfSight(InvasionRoads.From(road.Gate, LastRow).at))
                    {
                        // To the ram, up the road.
                        muster.ShortSince = float.PositiveInfinity;
                        CameLater += count;
                        yield return Raise(road, OnTheRoad(road.Gate, LastRow, 0f), count, taken, 1, Kind.OnFoot, AtTheRam);
                    }
                    else if (TryFindFlank(road, out int flank))
                    {
                        muster.ShortSince = float.PositiveInfinity;
                        CameLater += count;
                        yield return Raise(road, road.Walls.Arrival(flank), count, taken, 1, Kind.OnFoot, flank);
                    }
                }
            }

            _coming = false;
        }

        /// <summary>He does not stand so near to it that he would see them come out of thin air.</summary>
        private bool IsOutOfSight(Vector3 at) => (at - _levy.Player.transform.position).sqrMagnitude > 90f * 90f;

        /// <summary>The flank with the fewer of them left where he does not see them come.</summary>
        private bool TryFindFlank(Road road, out int flank)
        {
            var left = new int[Escalade.Flanks + 1];
            foreach (Band band in _bands)
            {
                left[band.Flank] += band.Road == road && band.IsOnFoot ? band.Squad.Standing : 0;
            }

            flank = left[1] < left[0] ? 1 : 0;
            if (!IsOutOfSight(road.Walls.Arrival(flank).at))
            {
                flank = 1 - flank;
            }

            return IsOutOfSight(road.Walls.Arrival(flank).at);
        }

        /// <summary>One of too many horses without a rider goes, where nobody sees it.</summary>
        private void ClearLooseHorses()
        {
            Camera view = Camera.main;
            if (view == null)
            {
                return;
            }

            int loose = 0;
            Mount farthest = null;
            float most = 40f * 40f;
            foreach (Mount mount in Mount.All)
            {
                if (mount.Rider != null || mount.IsDead)
                {
                    continue;
                }

                loose++;
                Vector3 off = mount.transform.position - view.transform.position;
                if (off.sqrMagnitude > most && (Vector3.Dot(off, view.transform.forward) < 0f || off.sqrMagnitude > 90f * 90f))
                {
                    (most, farthest) = (off.sqrMagnitude, mount);
                }
            }

            if (loose > LooseHorses && farthest != null)
            {
                Destroy(farthest.gameObject);
            }
        }
    }
}
