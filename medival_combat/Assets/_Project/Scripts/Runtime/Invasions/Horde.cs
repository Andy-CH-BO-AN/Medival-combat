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
    /// The Germans. Archers run ahead and shoot at whoever holds the wall by the gate (Horde.OnFoot.cs); others push a ram (<see cref="Ram"/>)
    /// up the road, batter the doors of the gate (<see cref="CityDoors"/>) and wait close behind it under their shields to rush in,
    /// while the rest come along the outside of the wall with ladders and climb it beside the
    /// gate (<see cref="Escalade"/>). When nobody holds the wall any more they all go in by the gate.
    /// If there are riders, they stand drawn up on the roads to the gates until the doors give, in
    /// bands of ten, and over the bridge behind the ram; those with bows stand before the wall and shoot too. Then the
    /// few in armour charge in first, whoever stands there, and all the others after them; the archers come last.
    /// Before the open gate the band ends: each goes in for himself, makes for the nearest place where there is something
    /// for him, strikes down whom he meets on the way, and goes on from there to another. If the plan says so, another comes the same way for every one who falls.
    /// The men of each road have a chief with a banner: when he falls the defenders take heart.
    /// </summary>
    public sealed partial class Horde : MonoBehaviour
    {
        private const int BandSize = 10, PerFrame = 6;
        /// <summary>The foremost bands stand so far from their gate (m), beyond the bridge in the west, two abreast and so far apart.</summary>
        private const float FirstRow = 134f, Rows = 9.4f, Beside = 10.5f, LastRow = 184f;
        /// <summary>Before them the men of the ram, and the ram itself, which goes so fast (m, m/s). On the bridge the riders stay so far behind it, and nobody gets past it before it is so far beyond (m).</summary>
        private const float RamsMenFrom = 118f, RamFrom = 110f, RamPace = 2.4f, BehindIt = 18f, ClearOfTheBridge = 10f;
        /// <summary>The ladders have got to the wall by then: the archers' place is where they are carried (s).</summary>
        private const float LaddersAreUp = 50f;
        /// <summary>When the doors have given the others follow those in armour so much later, and the archers so much (s); and them no shield wall in the gate holds up any longer than this (s).</summary>
        private const float OthersFollow = 1.5f, ArchersFollow = 25f, ArchersWait = 120f;
        /// <summary>From so far off others come to the ram for those who fell at it (m).</summary>
        private const float HelpAtTheRam = 70f;
        /// <summary>The number of the band at the ram, where others have that of the flank they climb on.</summary>
        private const int AtTheRam = Escalade.Flanks;
        /// <summary>Those of them who have no hand on it stay so far behind its front; and whoever comes has to be able to get here, so far out of the gate (m).</summary>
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
        /// <summary>When their chief has fallen it takes as long as this until another leads them (s).</summary>
        private const float NextChief = 150f;
        /// <summary>One of them near the player shouts this often (s), at most so far off (m); the roar is taken up again after so long, each time louder.</summary>
        private const float ShoutsEvery = 5f, Heard = 45f, RoarAgain = 2.8f;
        private const int Roars = 3;
        /// <summary>Storming a gate they mind only those so near to it or to themselves (m), and nobody so much higher; in the city anybody they see who is not so much higher than they are or are to go.</summary>
        private const float AtTheGate = 16f, Overhead = 3.5f;
        /// <summary>From here on the road leads straight at the gate, and a band closes up for its charge (m from it); nearer than that there is no room for one.</summary>
        private const float ChargesFrom = 75f, RoomToCharge = 24f;
        /// <summary>So many riders at the shields already leave no room for a wedge.</summary>
        private const int InTheWay = 5;
        /// <summary>
        /// While nobody gets through a gate the riders stand drawn up on the road, looking at it, the first of them so far
        /// from it and row behind row (m), and leave a lane for the ram between them. Where the road is too narrow for two
        /// bands they stand one behind the other, two by two, so far apart (m). Behind a grating the nearest few press on to it.
        /// </summary>
        private const float DrawnUpFrom = 70f, DrawnUpRows = 12f, InFiles = 22f;
        private const int AtOnce = 3, TwoByTwo = 2, DrawnUpAbreast = 4;
        /// <summary>On a broad road a band charges in a wedge, and closes up behind its tip so far before the gate (m).</summary>
        private const float ClosesUpAt = 40f;
        /// <summary>Over the bridge they follow each other so far apart, from middle to middle (m).</summary>
        private const float Follows = 22f;
        /// <summary>A band that is to go somewhere and has not got this far (m) in so long (s) is stuck.</summary>
        private const float Headway = 3f, StuckAfter = 10f;
        /// <summary>Whoever stands on the wall so near to the middle of a gate holds it (m). Nobody there, or somebody again, for so long (s): then it counts.</summary>
        private const float HoldsTheWall = 66f, Settled = 2f;
        /// <summary>A band goes this much further (m) rather than to where another is going already.</summary>
        private const float RatherAlone = 25f;

        /// <summary>The men of one kind on a road: how many there are to be, and are.</summary>
        private sealed class Muster
        {
            public int Quota, Standing;
            public float ShortSince = float.PositiveInfinity;
        }

        private sealed class Road
        {
            public int Gate, Bands;
            public readonly Muster Riders = new Muster(), Archers = new Muster(), Climbers = new Muster(), Stormers = new Muster(), Bowmen = new Muster();
            public IEnumerable<Muster> Musters => new[] { Riders, Archers, Stormers, Bowmen, Climbers };
            public Muster MusterOf(Kind kind) => kind switch
            {
                Kind.Archers => Archers, Kind.Climbers => Climbers, Kind.Bowmen => Bowmen,
                Kind.Stormers => Stormers.Quota > 0 ? Stormers : Climbers, // without any the last of those who climb have the ram
                _ => Riders,
            };

            /// <summary>The places before the wall where archers on foot stand, the first to be taken first.</summary>
            public readonly List<Vector3> BowPlaces = new List<Vector3>();
            /// <summary>Where nobody comes on foot: null; and then the gate's doors stand open from the start.</summary>
            public Escalade Walls;
            public Ram Ram;
            public CityDoors Doors;
            public FallingGate Grating;
            /// <summary>Those who stand in the gate as a wall of shields, and how many are at them already, or at the gate.</summary>
            public Squad Shields;
            public int AtTheShields;
            /// <summary>The same, as far as they have been counted this round.</summary>
            public int Counted;
            /// <summary>Who stands on the wall beside the gate, and whether that is anybody, once it has settled.</summary>
            public readonly List<MeleeCombatant> Above = new List<MeleeCombatant>();
            public bool WallHeld;
            public float OtherwiseSince = float.PositiveInfinity;
            /// <summary>So far from the gate (m; less than 0: behind it) the point a rider makes for who set out so far to the right of the middle: as far to the side as there is room, and where there is little two abreast.</summary>
            public Vector3 LaneAt(float metres, float aside)
            {
                const float gate = 14f; // nearer than that it is the passage, straight through
                if (metres < gate)
                {
                    Vector3 outward = Doors.Outward, face = Colosseum.FaceOf(Gate);
                    return face + outward * Mathf.Min(metres, 0f) - outward * StraightThrough + Vector3.Cross(Vector3.up, -outward) * (Mathf.Sign(aside) * Abreast);
                }

                (Vector3 at, Vector3 inward) = InvasionRoads.From(Gate, metres);
                float room = Mathf.Min(InvasionRoads.At(Gate, metres).Half - FromTheEdge, Abreast + (metres - gate) * Opens);
                at = InvasionRoads.Middle(Gate, metres);
                at += Vector3.Cross(Vector3.up, inward) * (Mathf.Sign(aside) * (InvasionRoads.IsNarrow(Gate, metres) ? Abreast : Mathf.Clamp(Mathf.Abs(aside), Abreast, Mathf.Max(Abreast, room))));
                at.y = LandAt(at);
                return at;
            }

            /// <summary>Nobody gets through the gate.</summary>
            public bool IsBarred => !Doors.IsOpen || Grating.IsShut;
            /// <summary>Their men on foot climb: the wall is held, or nobody gets through the gate.</summary>
            public bool Climbs => WallHeld || IsBarred;
            public int Standing => Musters.Sum(m => m.Standing);
            public MeleeCombatant Chief;
            public float ChiefFrom = float.NegativeInfinity;
        }

        private enum Kind
        {
            Common,
            /// <summary>In armour, on armoured horses. Others come for them who are not.</summary>
            Heavy,
            Archers,
            /// <summary>On foot: up the ladders; with the ram, and the first through the broken gate; and with bows.</summary>
            Climbers,
            Stormers,
            Bowmen,
        }

        private sealed class Band
        {
            public Kind Kind;
            public Squad Squad;
            public Goal Goal;
            public Road Road;
            public float ThereSince = float.PositiveInfinity;
            /// <summary>The gate they come through, and where they go from there if that is settled.</summary>
            public Goal Gate, Then;
            /// <summary>Of men on foot: up on the wall, and on which flank of the gate, or behind the ram; null: they are riders. Archers shoot from before that flank.</summary>
            public Goal Climb;
            public int Flank;
            public bool IsOnFoot => Climb != null;
            /// <summary>It charges the shields in the gate together once.</summary>
            public bool HasCharged;
            /// <summary>Nobody gets through the gate yet: how many stand before it in the line, and whether it is drawn up on the road, for only the first few press on; less than 0: it is not in the line.</summary>
            public int Rank = -1;
            public bool InLine;
            /// <summary>Of archers: they stand before the wall and shoot at whoever is on it.</summary>
            public bool Shoots;
            /// <summary>It is to go over the bridge before this gate, or is on it, and which way; less than 0: over none.</summary>
            public int Crosses = -1;
            public bool Inwards;
            /// <summary>Where it was when it last got on, and when that was (s).</summary>
            public Vector3 GotTo;
            public float GotThere;
            public bool IsStuck;
            /// <summary>Each of them goes for himself by now: there is nothing left to lead.</summary>
            public bool IsIn;
            /// <summary>How many of them are in the city, how many stand about, and what the band is waiting for or doing.</summary>
            public int Inside, Idle;
            public string Why = string.Empty;
            public bool WaitsForTheBridge;
            public bool Storms => !IsIn && (Goal == Gate || (Climb != null && Goal == Climb));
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
            /// <summary>It lies out on the road before this gate; null: in the city, or in the gate they come through.</summary>
            public int? Outside;
        }

        private readonly List<Road> _roads = new List<Road>();
        private readonly List<Band> _bands = new List<Band>();
        private readonly List<MeleeCombatant> _men = new List<MeleeCombatant>();
        private Levy _levy;
        private GermanDress _dress;
        private InvasionPlan _plan;
        private Goal _his;
        private readonly List<Goal> _hunts = new List<Goal>(), _roams = new List<Goal>();
        private bool _charges, _coming, _leaves;
        /// <summary>A chief fell before they had set out.</summary>
        private bool _lostOneEarly;
        private float _chargedAt;
        private float _nextLook, _nextShout;
        /// <summary>
        /// So often everybody is gone through (s), band by band in turn, so that no single frame has all of it to bear;
        /// and so fast when a gate has just given.
        /// </summary>
        private const float RoundTakes = 1f, HastyRound = 0.25f;
        /// <summary>The bands whose turn has not come yet, and how many of them are due by now.</summary>
        private readonly Queue<Band> _turns = new Queue<Band>();
        private float _due, _turnsASecond;
        private bool _hurries;
        private int _made;

        /// <summary>Everyone who has come so far; the fallen are taken out as they are cleared away.</summary>
        public IReadOnlyList<MeleeCombatant> Men => _men;
        /// <summary>All who are on their feet or in the saddle.</summary>
        public int Standing => _roads.Sum(r => r.Standing);
        /// <summary>So few are no danger any more once none of them has got on or fought for so long (s): somebody who is stuck somewhere does not keep it from ending.</summary>
        private const int Handful = 10;
        private const float Lost = 60f;
        /// <summary>Nobody is left of them, or only a few who do not get anywhere.</summary>
        public bool IsBeaten => _charges && !_plan.MadeUp && (Standing == 0 || (Standing <= Handful && _bands.All(b => b.Squad.Members.All(m =>
            m == null || m.Self.IsDead || (m.Station == null && _tracks.TryGetValue(m, out Track track) && Time.time > track.Since + Lost)))));
        /// <summary>How many bands are to go somewhere and do not get on.</summary>
        public int Stuck => _bands.Count(b => b.IsStuck);
        /// <summary>How many have come up the roads after the first charge.</summary>
        public int CameLater { get; private set; }

        /// <summary>The chiefs who are about, one to a road.</summary>
        public IEnumerable<MeleeCombatant> Chiefs => _roads.Where(r => r.Chief != null && !r.Chief.IsDead).Select(r => r.Chief);

        /// <summary>One of the chiefs has fallen; if that was before they set out, it is raised when they do.</summary>
        public event System.Action ChiefFell;

        /// <summary>Where they stand out on the roads.</summary>
        public IEnumerable<Vector3> Roads
        {
            get
            {
                foreach (Road road in _roads.Where(r => r.Standing > 0))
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

        /// <summary>Nobody gets through it, in or out.</summary>
        public bool IsBarred(int gate) => gate >= _roads.Count || _roads[gate].IsBarred;

        /// <param name="refuges">Where those hide whom they have come for.</param>
        /// <param name="gratings">Of each gate that is attacked.</param>
        /// <param name="doors">The same. They are shut where there is a ram to break them.</param>
        public IEnumerator DrawUp(Levy levy, IReadOnlyList<Refuge> refuges, IReadOnlyList<FallingGate> gratings, IReadOnlyList<CityDoors> doors, GermanDress dress, PropMaterials materials)
        {
            InvasionPlan plan = levy.Plan;
            (_levy, _plan, _dress) = (levy, plan, dress);
            Choose(refuges);
            int gates = plan.Gates;
            var taken = new List<Vector3>();
            for (int gate = 0; gate < InvasionRoads.Gates; gate++)
            {
                int Share(int all) => gate < gates ? all * (gate + 1) / gates - all * gate / gates : 0;
                var road = new Road { Gate = gate, Grating = gratings[gate], Doors = doors[gate] };
                int heavies = Share(plan.Heavies);
                road.Archers.Quota = Share(plan.HorseArchers);
                road.Riders.Quota = Share(plan.Riders) - road.Archers.Quota;
                (road.Climbers.Quota, road.Stormers.Quota, road.Bowmen.Quota) = (Share(plan.Climbers), Share(plan.Stormers), Share(plan.Bowmen));
                _roads.Add(road);
                road.Doors.Broke += () => ComeIn(road);
                if (gate >= gates)
                {
                    road.Doors.Shut();
                    continue;
                }

                // In front the archers, who have to get to the wall first, then those in armour.
                int common = road.Riders.Quota - heavies;
                var bands = new List<(Kind kind, int men)>();
                bands.AddRange(Enumerable.Range(0, Bands(road.Archers.Quota)).Select(b => (Kind.Archers, OfBand(road.Archers.Quota, b))));
                bands.AddRange(Enumerable.Range(0, Bands(heavies)).Select(b => (Kind.Heavy, OfBand(heavies, b))));
                bands.AddRange(Enumerable.Range(0, Bands(common)).Select(b => (Kind.Common, OfBand(common, b))));
                for (int b = 0; b < bands.Count; b++)
                {
                    bool alone = b == bands.Count - 1 && b % 2 == 0;
                    yield return Raise(road, OnTheRoad(gate, FirstRow + b / 2 * Rows, alone ? 0f : b % 2 == 0 ? -Beside : Beside), bands[b].men, taken, PerFrame, bands[b].kind);
                }

                if (road.Climbers.Quota + road.Stormers.Quota == 0)
                {
                    continue;
                }

                road.Walls = Escalade.Build(transform, gate, materials);
                for (int b = 0; b < Bands(road.Bowmen.Quota); b++)
                {
                    yield return Raise(road, OnTheRoad(gate, BowmenFrom + b * BandsOnFoot, 0f), OfBand(road.Bowmen.Quota, b), taken, PerFrame, Kind.Bowmen, b % Escalade.Flanks);
                }

                for (int b = 0; b < Bands(road.Stormers.Quota); b++)
                {
                    yield return Raise(road, OnTheRoad(gate, RamsMenFrom + b * BandsOnFoot, 0f), OfBand(road.Stormers.Quota, b), taken, PerFrame, Kind.Stormers, AtTheRam);
                }

                int climb = Bands(road.Climbers.Quota);
                bool lastHasTheRam = road.Stormers.Quota == 0 && climb > 1;
                for (int b = 0; b < climb; b++)
                {
                    bool rams = lastHasTheRam && b == climb - 1;
                    int flank = rams ? AtTheRam : b % Escalade.Flanks;
                    yield return Raise(road, rams ? OnTheRoad(gate, RamsMenFrom, 0f) : road.Walls.Muster(flank, b / Escalade.Flanks), OfBand(road.Climbers.Quota, b), taken, PerFrame, rams ? Kind.Stormers : Kind.Climbers, flank);
                }

                if (road.Stormers.Quota > 0 || lastHasTheRam)
                {
                    road.Ram = BuildRam(road, materials);
                    road.Doors.Shut();
                }

                FindBowPlaces(road);
            }
        }

        private static int Bands(int men) => Mathf.CeilToInt(men / (float)BandSize);

        /// <summary>How many of so many are in the band with this number.</summary>
        private static int OfBand(int men, int band) => men * (band + 1) / Bands(men) - men * band / Bands(men);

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
            bool rides = kind is Kind.Common or Kind.Heavy or Kind.Archers;
            Muster muster = road.MusterOf(kind);
            List<Vector3> places = BattleGround.Ranks(_levy.Ground, at, inward, InvasionRoads.From(road.Gate, BeforeTheGate).at, count, rides, taken); // the gate may be shut
            Squad squad = _levy.Host.Raise(Sides.Second);
            squad.WayTo = _ => null; // each fights whom he meets, but they go where they are sent
            squad.Waits = at; // until all of it is there
            squad.Restless = true;
            muster.Standing += count;
            foreach (Vector3 place in places)
            {
                bool leads = (kind == Kind.Common || (kind == Kind.Stormers && _plan.Riders == 0)) && road.Chief == null && Time.time >= road.ChiefFrom;
                Germans.Look look = leads ? rides ? Germans.Chief : Germans.ChiefOnFoot : kind switch
                {
                    Kind.Heavy => Germans.Heavy(_levy.Random), Kind.Archers => Germans.HorseArcher(_levy.Random), Kind.Common => Germans.Rider(_levy.Random),
                    Kind.Bowmen => Germans.Bowman(_levy.Random), _ => Germans.OnFoot(_levy.Random),
                };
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
            Vector3 inside = Posts.All[road.Gate].Place, street = L.Point(C.MainStreets[road.Gate].Theta, C.WallD - UpTheStreet);
            if (kind is Kind.Archers or Kind.Bowmen)
            {
                int OnThis(int side) => _bands.Where(b => b.Kind == kind && b.Road == road && b.Flank == side).Sum(b => b.Squad.Standing);
                flank = OnThis(1) < OnThis(0) ? 1 : 0;
            }

            var band = new Band { Kind = kind, Squad = squad, Road = road, Gate = new Goal { Before = street, Place = inside }, Climb = rides ? null : new Goal { Before = inside, Place = inside }, Flank = flank };
            band.Then = kind is Kind.Common or Kind.Stormers && road.Gate == _plan.Post.Gate && road.Bands++ % 2 == 0 ? _his : null;
            squad.Ignores = place => IsNoneOfTheirs(band, place);
            Send(band, band.Gate);
            _bands.Add(band);
            if (_charges)
            {
                SetOff(squad);
            }

            if (_leaves)
            {
                SendAway(band); // the last of them were just coming up when it was over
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
                near += man != null && !man.IsDead && man.transform.position is var at && (at - place).sqrMagnitude < within * within && Mathf.Abs(at.y - place.y) < above
                    && (!inside || Garrison.IsWithin(at)) ? 1 : 0;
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
            if (_lostOneEarly)
            {
                ChiefFell?.Invoke();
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
            Vector3 him = _levy.Ears;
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

        /// <summary>The others fight on; it is the defenders who take heart from it.</summary>
        private void LoseChief(Road road)
        {
            (road.Chief, road.ChiefFrom) = (null, Time.time + NextChief);
            if (!_charges)
            {
                _lostOneEarly = true;
            }
            else if (!_leaves)
            {
                ChiefFell?.Invoke();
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
            if (!_charges)
            {
                return;
            }

            _packs.RemoveAll(p => !p.Tick());
            if (_hurries || (_turns.Count == 0 && Time.time >= _nextLook))
            {
                BeginRound();
            }

            for (_due += Time.deltaTime * _turnsASecond; _due >= 1f && _turns.Count > 0; _due -= 1f)
            {
                TakeTurn(_turns.Dequeue());
                if (_turns.Count == 0)
                {
                    EndRound();
                }
            }
        }

        private void BeginRound()
        {
            float takes = _hurries ? HastyRound : RoundTakes;
            (_nextLook, _hurries) = (Time.time + takes, false);
            foreach (Road road in _roads)
            {
                LookUp(road);
                SetLadders(road);
            }

            if (!_leaves && Time.time >= _nextShout)
            {
                Shout();
            }

            LookRound();
            _turns.Clear();
            foreach (Band band in _bands)
            {
                _turns.Enqueue(band);
            }

            // The first at once, and the last a little before the next round.
            (_due, _turnsASecond) = (1f, _turns.Count / (takes * 0.9f));
            if (_turns.Count == 0)
            {
                EndRound();
            }
        }

        private void TakeTurn(Band band)
        {
            if (band.Squad.Members.All(m => m == null || m.Self.IsDead))
            {
                _levy.Host.Dismiss(band.Squad);
                _bands.Remove(band);
                return;
            }

            LetThemLoose(band);
            Lead(band);
        }

        private void EndRound()
        {
            HaveCounted();
            _men.RemoveAll(m => m == null);
            ClearLooseHorses();
            Forget();
            WriteDown();
            if (_plan.MadeUp && !_coming && !_leaves)
            {
                StartCoroutine(MakeUp());
            }
        }

        /// <summary>The nearest place where senators are left, or the player's post, rather one where not everybody else is going; not again the one it has just looked about at.</summary>
        private Goal Next(Band band) => Next(band, band.Squad.Standing > 0 ? band.Squad.Centre : band.Gate.Place, band.Goal);

        /// <param name="from">Where he or they are.</param>
        /// <param name="last">Where they have just been.</param>
        private Goal Next(Band band, Vector3 from, Goal last)
        {
            Goal best = null;
            float least = float.PositiveInfinity;
            foreach (Goal goal in _hunts.Where(h => h.Refuge.Left > 0).Append(_his).Where(g => IsWorthIt(g, band)))
            {
                float cost = Vector3.Distance(from, goal.Before) + RatherAlone / BandSize * (_boundFor.TryGetValue(goal, out int others) ? others : 0);
                if (goal != last && cost < least)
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
            if (goal == _his && _levy.Player.IsDead && !_plan.MadeUp)
            {
                return false; // he does not come back
            }

            Post post = _plan.Post;
            return goal != _his || !post.IsGate || post.Gate != band.Road.Gate || (!_levy.Player.IsDead && (_levy.Player.transform.position - post.Place).sqrMagnitude < there * there);
        }

        /// <summary>Whoever is there is no business of this band, unless he comes at them: they have a gate to storm, or he is up where they do not get to.</summary>
        private static bool IsNoneOfTheirs(Band band, Vector3 at)
        {
            if (band.Kind == Kind.Stormers && band.Goal == band.Climb)
            {
                C.Locate(at.x, at.z, out _, out float d);
                return d < C.WallD + BehindTheWall; // the ram has to break the gate first: they do not run off to a ladder for whoever stands behind it
            }

            if (!band.Storms)
            {
                return at.y > Mathf.Max(band.Squad.Centre.y, band.Goal.Place.y) + Overhead;
            }

            return (band.Goal == band.Gate && at.y > band.Gate.Place.y + Overhead)
                || (Flat(at - band.Squad.Centre).sqrMagnitude > AtTheGate * AtTheGate && (band.InLine || Flat(at - band.Goal.Place).sqrMagnitude > AtTheGate * AtTheGate));
        }

        private static Vector3 Flat(Vector3 v) => new Vector3(v.x, 0f, v.z);

        // ------------------------------------------------------------------ at the gate

        /// <summary>The doors have given: a great shout, and the first rush in.</summary>
        private void ComeIn(Road road)
        {
            Vector3 at = road.Doors.Place + Vector3.up * 2f;
            SiegeSounds.Play(SoundId.WoodCrash, at, 1f, 0.75f, matters: true);
            SiegeSounds.Play(SoundId.MobRoar, at + road.Doors.Outward * 6f, 1f, CueTuning.WarRoar, matters: true);
            _hurries = true;
        }

        /// <summary>It is its turn to go into the gate: once the doors have given, and those in armour or behind the ram a moment before the others.</summary>
        private static bool MayGoIn(Band band)
        {
            Road road = band.Road;
            return road.Doors.IsOpen && (road.Ram == null || band.Kind is Kind.Heavy or Kind.Stormers || Time.time >= road.Doors.OpenedAt + OthersFollow);
        }

        /// <summary>
        /// Of archers: once the ladders are at the wall they shoot from before it, as long as the gate holds and a good while after,
        /// for they come in last. Those who are behind others on the road stay there.
        /// </summary>
        private bool ShootsAtTheWall(Band band)
        {
            Road road = band.Road;
            if (band.Kind != Kind.Archers || band.Goal != band.Gate || road.Ram == null || !band.Squad.Riding)
            {
                return false;
            }

            float since = Time.time - road.Doors.OpenedAt;
            bool goesIn = road.Doors.IsOpen && since >= ArchersFollow && (since >= ArchersWait || (!road.Grating.IsShut && ShieldsIn(band.Gate.Place) == null));
            float bridgeEnds = InvasionRoads.NarrowOf(road.Gate).from;
            bool isRamInTheWay = !road.Doors.IsOpen && bridgeEnds > 0f && road.Ram.Out > bridgeEnds - ClearOfTheBridge;
            return !goesIn && (band.Shoots || ((Time.time > _chargedAt + LaddersAreUp || road.Walls.IsUp(band.Flank)) && band.Rank >= 0 && !isRamInTheWay
                && !_bands.Exists(b => b.Road == road && b.Kind != Kind.Archers && b.InLine && b.Rank < band.Rank && b.Squad.Standing > 0)));
        }

        /// <summary>Whoever is free takes hold of the ram, those who came with it first.</summary>
        private void ManTheRam(Road road)
        {
            if (road.Ram == null)
            {
                return;
            }

            road.Ram.Goes = !_leaves;
            if (!road.Ram.Goes)
            {
                road.Ram.DismissCrew();
            }

            IEnumerable<DuelistBrain> OnFoot(bool its) => _bands.Where(b => b.Road == road && b.IsOnFoot && b.Storms && LendsAHand(b) && b.Flank == AtTheRam == its)
                .SelectMany(b => b.Squad.Members).Where(m => m != null && (m.Self != road.Chief || AreAllThatIsLeft(road)));
            float helps = _plan.MadeUp || road.Stormers.Standing > 0 ? HelpAtTheRam : float.PositiveInfinity; // nobody else comes for it
            while (road.Ram.NeedsCrew && road.Ram.Crew < road.Ram.Places)
            {
                Vector3 at = road.Ram.transform.position;
                DuelistBrain next = Escalade.Nearest(at, OnFoot(its: true)) ?? Escalade.Nearest(at, OnFoot(its: false), helps);
                if (next == null)
                {
                    break;
                }

                road.Ram.TakeOn(next);
            }
        }

        /// <summary>At a wall of shields they charge band after band, in a wedge where the road is broad, and behind its tip two by two before the gate, for no more get through that abreast: with their weight and that of those behind them they push it in.</summary>
        private void Storm(Band band)
        {
            if (!band.IsOnFoot && !band.Squad.Riding && band.Squad.Standing > 0 && band.Road.Ram != null && !band.Road.Doors.IsOpen)
            {
                // Without their horses they go up the ladders with the others; whoever still has one gets off there.
                band.Flank = band.Flank % Escalade.Flanks;
                Vector3 there = band.Road.Walls.Rally(band.Flank);
                band.Climb = new Goal { Before = there, Place = there, OnFoot = true };
            }

            if (band.IsOnFoot)
            {
                StormTheWall(band);
                return;
            }

            Squad shields = ShieldsIn(band.Gate.Place);
            float left = InvasionRoads.Along(band.Road.Gate, band.Squad.Centre);
            if (shields != null && !band.HasCharged && band.Squad.Riding && band.Squad.Wedge == null && !band.Road.Grating.IsShut && MayGoIn(band) && left < ChargesFrom && left > RoomToCharge
                && band.Road.AtTheShields < InTheWay)
            {
                band.HasCharged = band.Squad.ChargeInWedge(shields, once: true, InvasionRoads.NarrowOf(band.Road.Gate).to > 0f ? float.PositiveInfinity : ClosesUpAt); // else it would run into the backs of those who are at it: it presses on as it is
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
            Goal goal = (rams || band.Kind == Kind.Bowmen ? !road.Doors.IsOpen : road.Climbs) && road.Walls != null ? band.Climb : band.Gate;
            if (band.Goal != goal)
            {
                Send(band, goal);
            }

            if (goal == band.Climb && rams)
            {
                goal.Before = goal.Place = BehindRam(road, InFront(band)); // ready to take the place of the next who falls, and to rush in
            }
            else if (goal == band.Climb && FollowsTheRam(band))
            {
                int before = _bands.Count(b => b.Road == road && b.Kind == Kind.Stormers && b.Squad.Standing > 0) + _bands.TakeWhile(b => b != band).Count(b => b.Road == road && b.Squad.Standing > 0 && FollowsTheRam(b));
                goal.Before = goal.Place = BehindRam(road, before);
            }
            else if (goal == band.Climb)
            {
                Vector3 top = road.Walls.Rally(band.Flank, InFront(band));
                goal.Before = goal.Place = road.Walls.IsUp(band.Flank) ? FarthestAbove(road, band.Flank, top) : top;
            }
        }

        /// <summary>Along the wall from where the ladder comes up to the last of those who hold it on this flank, so that there is room behind the first who get up; where there is none on this flank, to the nearest in the gatehouse or on its roof, and then on the other.</summary>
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
                float worth = Colosseum.IsAtTheGatehouse(road.Gate, one.transform.position) ? -500f - far : here ? far : -1000f - far;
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
                road.Walls.Climb(road.Climbs && !_leaves, flank => _bands.Where(b => b.Road == road && b.IsOnFoot && LendsAHand(b) && b.Flank == flank && b.Storms).SelectMany(b => b.Squad.Members));
            }
        }

        /// <summary>Nobody gets through the gate: they stand drawn up on the road, and only the nearest go right up to a grating.</summary>
        /// <param name="place">Where it goes: into the gate, or to its place on the road.</param>
        private bool HasRoom(Band band, out Vector3 place)
        {
            place = band.Road.Grating.IsShut ? band.Gate.Place : band.Gate.Before;
            bool goes = MayGoIn(band);
            if (goes && !band.Road.Grating.IsShut)
            {
                return true;
            }

            LineUp(band.Road);
            int press = goes ? AtOnce : 0;
            if (band.Rank < press)
            {
                return true;
            }

            DrawUp(band, band.Rank - press, out place);
            return false;
        }

        /// <summary>Whoever is nearer to the gate stands further in front, but the archers first and then those in armour as long as the doors hold; and when one of them is gone those behind it move up: so nobody rides back through the others.</summary>
        private void LineUp(Road road)
        {
            const float behindThem = 10000f;
            int rank = 0;
            foreach (Band band in _bands.Where(b => b.Road == road && !b.IsOnFoot && b.Storms && !b.Shoots && b.Squad.Riding && b.Squad.Standing > 0)
                .OrderBy(b => b.Rank >= 0 ? b.Rank : behindThem * (road.Doors.IsOpen ? 1f : b.Kind == Kind.Archers ? 1f : b.Kind == Kind.Heavy ? 2f : 3f) + Metres(road.Gate, b.Squad.Centre)).ToList())
            {
                band.Rank = rank++;
            }
        }

        /// <summary>To its place on the road, by how many are before it. Over the bridge they go behind the ram; those for whom there is no room yet stay where they are.</summary>
        private static void DrawUp(Band band, int before, out Vector3 place)
        {
            Road road = band.Road;
            int gate = road.Gate, left = before;
            float metres = DrawnUpFrom;
            if (road.Ram != null && !road.Doors.IsOpen && InvasionRoads.NarrowOf(gate).to > 0f)
            {
                metres = Mathf.Max(metres, road.Ram.Out + BehindIt);
            }

            for (; metres < LastRow; metres += InvasionRoads.IsNarrow(gate, metres) ? InFiles : DrawnUpRows)
            {
                bool narrow = InvasionRoads.IsNarrow(gate, metres);
                if (left < (narrow ? 1 : 2))
                {
                    Vector3 inward;
                    (place, inward) = OnTheRoad(gate, metres, narrow ? 0f : left == 0 ? -Beside : Beside);
                    (band.Squad.WaitsFacing, band.Squad.FilesAtMost) = (inward, narrow ? TwoByTwo : DrawnUpAbreast);
                    return;
                }

                left -= narrow ? 1 : 2;
            }

            place = band.Squad.Waits ?? band.Squad.Centre;
        }

        /// <summary>Before the wall on its flank, beside the ladders, one band beside the other.</summary>
        private void ToTheWall(Band band, out Vector3 place)
        {
            int beside = _bands.TakeWhile(b => b != band).Count(b => b.Road == band.Road && b.Shoots && b.Flank == band.Flank && b.Squad.Standing > 0);
            Vector3 facing;
            (place, facing) = band.Road.Walls.ArchersPlace(band.Flank, beside);
            (band.Squad.WaitsFacing, band.Squad.FilesAtMost) = (facing, DrawnUpAbreast);
        }

        // ------------------------------------------------------------------ over the bridge

        /// <summary>
        /// Where the road is narrow they ride two by two, and one band after the other: whoever has another that goes the same way
        /// close before it stands where it is until that is far enough ahead. Side by side they would only get stuck between the parapets.
        /// </summary>
        /// <param name="goal">Where it wants to go; if it has to wait, where it stands.</param>
        private void MindTheBridge(Band band, ref Vector3 goal)
        {
            int gate = band.Goal.Outside ?? band.Road.Gate;
            (float from, float to) = InvasionRoads.NarrowOf(gate);
            if (to <= 0f || band.Squad.Standing == 0)
            {
                return;
            }

            const float clear = 14f, inPlace = 6f, comesOut = 32f; // the last of a file is so far behind its middle; in the city they do not wait for each other yet
            float at = Metres(gate, band.Squad.Centre), there = Metres(gate, goal);
            bool inwards = at > there - (band.InLine ? inPlace : 0f);
            if (inwards ? there > to || at < from - clear : there < from || at > to + clear || at < from - comesOut)
            {
                return; // it does not go over it, has not come near it, or all of it is over it
            }

            (band.Crosses, band.Inwards) = (gate, inwards);
            float on = IsOn(band);
            int his = _bands.IndexOf(band);
            if (on < 0f && _bands.Exists(b => b != band && b.Crosses == gate && b.Squad.Riding && b.Squad.Standing > 0 && IsInItsWay(b)))
            {
                bool stands = band.Squad.Waits is Vector3 last && Metres(gate, last) >= to == inwards && Flat(last - band.Squad.Centre).sqrMagnitude < There * There;
                goal = stands ? band.Squad.Waits.Value : band.Squad.Centre;
                band.WaitsForTheBridge = true;
                return;
            }

            band.Squad.FilesAtMost = TwoByTwo;

            // How far its middle is on to the bridge, from whichever end it comes (m); less than 0: not yet.
            float IsOn(Band one)
            {
                float metres = Metres(gate, one.Squad.Centre);
                return one.Inwards ? to - metres : metres - from;
            }

            bool IsInItsWay(Band other)
            {
                float ahead = IsOn(other) - on;
                return other.Inwards != inwards ? IsOn(other) >= 0f : ahead < Follows && (ahead > 0f || (ahead == 0f && _bands.IndexOf(other) < his));
            }
        }

        /// <summary>How far it is from this gate (m); less than 0: so far inside it.</summary>
        private static float Metres(int gate, Vector3 at)
        {
            C.Locate(at.x, at.z, out _, out float d);
            return d < C.WallD ? -Flat(at - Posts.All[gate].Place).magnitude : InvasionRoads.Along(gate, at);
        }

        /// <summary>Whether it gets on. Whoever does not is counted, and told of once in the log.</summary>
        private static void Watch(Band band, bool wantsOn)
        {
            Vector3 at = band.Squad.Centre;
            if (!wantsOn || band.Squad.Engaged || band.Squad.Standing == 0 || Flat(at - band.GotTo).sqrMagnitude > Headway * Headway)
            {
                (band.GotTo, band.GotThere, band.IsStuck) = (at, Time.time, false);
            }
            else if (!band.IsStuck && Time.time > band.GotThere + StuckAfter)
            {
                band.IsStuck = true;
                Debug.Log($"[Horde] {(band.IsOnFoot ? "on foot" : band.Squad.Riding ? "riders" : "dismounted")}, {band.Squad.Standing} of them, road {band.Road.Gate}, {InvasionRoads.Along(band.Road.Gate, at):0} m from the gate: no headway for {StuckAfter:0} s at {at}, bound for {band.Squad.Waits}");
            }
        }

        /// <summary>Those who stand in this gate as a wall of shields; null: nobody does.</summary>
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

        private static void Send(Band band, Goal goal)
        {
            (band.Goal, band.ThereSince) = (goal, float.PositiveInfinity);
            band.Squad.GetsOff = goal.OnFoot ? goal.Before : (Vector3?)null;
            band.Squad.Presses = band.Storms;
        }

        /// <summary>On to where it wants to go, and once it has found nothing there to the next place.</summary>
        private void Lead(Band band)
        {
            if (band.Squad.Wedge != null && (band.Squad.Wedge.IsOver || band.Squad.Wedge.NeedsTarget))
            {
                band.Squad.EndWedge(); // now each fights for himself
                band.HasCharged = Flat(band.Squad.Centre - band.Gate.Place).sqrMagnitude < RoomToCharge * RoomToCharge; // or it did not get there: once more
            }

            band.WaitsForTheBridge = false;
            if (band.IsIn)
            {
                (band.Rank, band.Crosses, band.InLine, band.Shoots) = (-1, -1, false, false);
                (band.Squad.Skirmishes, band.Squad.Presses) = (false, false);
                Watch(band, band.Inside * 2 < band.Squad.Standing); // on the road they can still jam
                band.Why = WhyOf(band);
                return;
            }

            if (band.Storms)
            {
                Storm(band);
            }

            if (KeepsTheWallUnderFire(band))
            {
                band.Why = WhyOf(band);
                return;
            }

            bool rides = band.Squad.Riding || band.Squad.Standing == 0; // on foot they go all the way
            Vector3 goal = rides || band.Goal == band.Gate ? band.Goal.Before : band.Goal.Place;
            (band.Squad.WaitsFacing, band.Squad.FilesAtMost) = (null, 6);
            band.Squad.UnderShields = false;
            if (band.Kind == Kind.Stormers && band.Goal == band.Climb)
            {
                (band.Squad.WaitsFacing, band.Squad.FilesAtMost) = (-band.Road.Doors.Outward, FilesBehindTheRam);
                band.Squad.UnderShields = band.Road.WallHeld && InvasionRoads.Along(band.Road.Gate, band.Squad.Centre) < UnderArrows;
            }

            band.Shoots = ShootsAtTheWall(band);
            (band.Squad.Skirmishes, band.Squad.Presses) = (band.Shoots, band.Storms && !band.Shoots);
            if (band.Shoots)
            {
                ToTheWall(band, out goal);
                band.InLine = true; // whom they meet on the way there is the affair of those on foot
            }
            else
            {
                band.InLine = rides && !band.IsOnFoot && band.Goal == band.Gate && !HasRoom(band, out goal);
            }

            band.Rank = band.Storms && !band.Shoots && (band.InLine || band.Road.Grating.IsShut) ? band.Rank : -1;
            band.Crosses = -1;
            if (rides && !band.IsOnFoot)
            {
                MindTheBridge(band, ref goal);
            }

            Vector3 off = goal - band.Squad.Centre;
            bool upThere = Mathf.Abs(off.y) < 2f;
            off.y = 0f;
            float far = band.Squad.Standing > 0 ? off.magnitude : float.PositiveInfinity;
            if (far > There || !upThere || band.Squad.Engaged || band.Storms || _leaves)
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

            band.Squad.Waits = goal;
            float left = Flat(goal - band.Squad.Centre).magnitude;
            band.Squad.Gallops = left > Reins;
            Watch(band, _charges && left > There && band.Goal != band.Climb); // at the foot of a ladder they wait for each other
            band.Why = WhyOf(band);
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
            Vector3 from = band.Squad.Standing > 0 ? band.Squad.Centre : _levy.Player.transform.position, away = from;
            int by = band.Road.Gate;
            float least = float.PositiveInfinity;
            bool within = Garrison.IsWithin(from) && _roads.Exists(r => !r.IsBarred);
            foreach (Road road in _roads)
            {
                if (within && road.IsBarred)
                {
                    continue; // nobody gets out there
                }

                Vector3 end = band.Kind == Kind.Climbers && road.Walls != null ? road.Walls.Arrival(band.Flank).at : InvasionRoads.From(road.Gate, LastRow).at;
                if ((end - from).sqrMagnitude < least)
                {
                    (least, away, by) = ((end - from).sqrMagnitude, end, road.Gate);
                }
            }

            (band.Squad.UnderShields, band.Shoots) = (false, false);
            foreach (DuelistBrain man in band.Squad.Members)
            {
                if (band.Kind == Kind.Bowmen && man != null && man.Station != null)
                {
                    man.Hold(null);
                }
            }

            Send(band, new Goal { Before = away, Place = away, Outside = by });
            band.Squad.Ignores = _ => true;
            band.Squad.EndWedge();
            band.HasCharged = false;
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

                foreach (Muster muster in road.Musters)
                {
                    if (_leaves)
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
                        yield return Raise(road, OnTheRoad(road.Gate, LastRow, 0f), count, taken, 1, muster == road.Archers ? Kind.Archers : muster == road.Stormers ? Kind.Stormers : muster == road.Bowmen ? Kind.Bowmen : Kind.Common, muster == road.Stormers ? AtTheRam : 0);
                    }
                    else if (road.Stormers.Quota == 0 && road.Ram != null && !road.Doors.IsOpen && _bands.Where(b => b.Road == road && b.Flank == AtTheRam).Sum(b => b.Squad.Standing) < road.Ram.Places && IsOutOfSight(InvasionRoads.From(road.Gate, LastRow).at))
                    {
                        // To the ram, up the road.
                        muster.ShortSince = float.PositiveInfinity;
                        CameLater += count;
                        yield return Raise(road, OnTheRoad(road.Gate, LastRow, 0f), count, taken, 1, Kind.Stormers, AtTheRam);
                    }
                    else if (TryFindFlank(road, out int flank))
                    {
                        muster.ShortSince = float.PositiveInfinity;
                        CameLater += count;
                        yield return Raise(road, road.Walls.Arrival(flank), count, taken, 1, Kind.Climbers, flank);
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
                left[band.Flank] += band.Road == road && band.Kind == Kind.Climbers ? band.Squad.Standing : 0;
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
