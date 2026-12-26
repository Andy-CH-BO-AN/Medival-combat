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
    /// The Germans. The riders, drawn up in bands of ten on the roads to the two gates, all charge at once, each band for
    /// the gate at the end of its road and whoever holds it. The men on foot come along the outside of the wall with
    /// ladders and climb it beside the gate (<see cref="Escalade"/>); when nobody holds the wall any more they go in by the gate too.
    /// Once a band is in it goes for the nearest place where there is something for it, strikes down whom it meets on the
    /// way, and goes on from there to another. For every one who falls another comes the same way.
    /// The men of each road have a chief with a banner: when he falls they ride back out for a while.
    /// </summary>
    public sealed class Horde : MonoBehaviour
    {
        private const int BandSize = 10, PerFrame = 6;
        /// <summary>The foremost bands stand so far from their gate (m), beyond the bridge in the west, two abreast and so far apart.</summary>
        private const float FirstRow = 134f, Rows = 9.4f, Beside = 10.5f, LastRow = 184f;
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
        /// <summary>From here on the road leads straight at the gate, and a band closes up for its charge (m from it); nearer than that there is no room for one.</summary>
        private const float ChargesFrom = 75f, RoomToCharge = 24f;
        /// <summary>
        /// While nobody gets through a gate the riders stand drawn up on the road, looking at it, the first rows out of a
        /// bow's shot (m from the gate), and leave a lane between them. Where the road is too narrow for two bands they
        /// stand one behind the other, two by two, so far apart (m). The nearest few press on to the gate.
        /// </summary>
        private const float DrawnUpFrom = 70f, InFiles = 22f;
        private const int AtOnce = 3, TwoByTwo = 2;
        /// <summary>Over the bridge they follow each other so far apart, from middle to middle (m).</summary>
        private const float Follows = 22f;
        /// <summary>A band that is to go somewhere and has not got this far (m) in so long (s) is stuck.</summary>
        private const float Headway = 3f, StuckAfter = 10f;
        /// <summary>Whoever stands on the wall so near to the middle of a gate holds it (m). Nobody there, or somebody again, for so long (s): then it counts.</summary>
        private const float HoldsTheWall = 66f, Settled = 2f;
        /// <summary>A band goes this much further (m) rather than to where another is going already.</summary>
        private const float RatherAlone = 25f;

        /// <summary>The riders of a road, or its men on foot: how many there are to be, and are.</summary>
        private sealed class Muster
        {
            public int Quota, Standing;
            public float ShortSince = float.PositiveInfinity;
        }

        private sealed class Road
        {
            public int Gate, Bands;
            public readonly Muster Riders = new Muster(), Climbers = new Muster();
            /// <summary>Where nobody comes on foot: null.</summary>
            public Escalade Walls;
            public FallingGate Grating;
            /// <summary>Who stands on the wall beside the gate, and whether that is anybody, once it has settled.</summary>
            public readonly List<MeleeCombatant> Above = new List<MeleeCombatant>();
            public bool WallHeld;
            public float OtherwiseSince = float.PositiveInfinity;
            /// <summary>Their men on foot climb: the wall is held, or nobody gets through the gate.</summary>
            public bool Climbs => WallHeld || Grating.IsShut;
            public int Standing => Riders.Standing + Climbers.Standing;
            public MeleeCombatant Chief;
            public float ChiefFrom = float.NegativeInfinity;
            /// <summary>Until then its men are out of the city.</summary>
            public float AwayUntil = float.NegativeInfinity;
            public bool IsAway;
            /// <summary>Their chief fell before they had set out.</summary>
            public bool LostEarly;
        }

        private sealed class Band
        {
            public Squad Squad;
            public Goal Goal;
            public Road Road;
            public float ThereSince = float.PositiveInfinity;
            /// <summary>The gate they come through, and where they go from there if that is settled.</summary>
            public Goal Gate, Then;
            /// <summary>Of men on foot: up on the wall, and on which flank of the gate; null: they are riders.</summary>
            public Goal Climb;
            public int Flank;
            public bool IsOnFoot => Climb != null;
            /// <summary>It charges the shields in the gate together once.</summary>
            public bool HasCharged;
            /// <summary>Nobody gets through the gate yet: how many stand before it in the line, and whether it is drawn up on the road, for only the first few press on; less than 0: it is not in the line.</summary>
            public int Rank = -1;
            public bool InLine;
            /// <summary>It is to go over the bridge before this gate, or is on it, and which way; less than 0: over none.</summary>
            public int Crosses = -1;
            public bool Inwards;
            /// <summary>Where it was when it last got on, and when that was (s).</summary>
            public Vector3 GotTo;
            public float GotThere;
            public bool IsStuck;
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
        private readonly List<Goal> _hunts = new List<Goal>(), _roams = new List<Goal>(), _climbs = new List<Goal>();
        private bool _charges, _coming, _leaves;
        private float _nextLook, _nextShout;
        private int _made;

        /// <summary>Everyone who has come so far; the fallen are taken out as they are cleared away.</summary>
        public IReadOnlyList<MeleeCombatant> Men => _men;
        /// <summary>All who are on their feet or in the saddle.</summary>
        public int Standing => _roads.Sum(r => r.Standing);
        /// <summary>How many bands are to go somewhere and do not get on.</summary>
        public int Stuck => _bands.Count(b => b.IsStuck);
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

        /// <param name="refuges">Where those hide whom they have come for.</param>
        /// <param name="gratings">Of each gate that is attacked.</param>
        public IEnumerator DrawUp(Levy levy, IReadOnlyList<Refuge> refuges, IReadOnlyList<FallingGate> gratings, GermanDress dress, PropMaterials materials)
        {
            InvasionPlan plan = levy.Plan;
            (_levy, _plan, _dress) = (levy, plan, dress);
            Choose(refuges);
            const int gates = InvasionRoads.Gates;
            var taken = new List<Vector3>();
            for (int gate = 0; gate < gates; gate++)
            {
                var road = new Road { Gate = gate, Grating = gratings[gate] };
                road.Riders.Quota = plan.Riders * (gate + 1) / gates - plan.Riders * gate / gates;
                road.Climbers.Quota = plan.Climbers * (gate + 1) / gates - plan.Climbers * gate / gates;
                _roads.Add(road);
                int bands = Bands(road.Riders);
                for (int b = 0; b < bands; b++)
                {
                    bool alone = b == bands - 1 && b % 2 == 0;
                    yield return Raise(road, OnTheRoad(gate, FirstRow + b / 2 * Rows, alone ? 0f : b % 2 == 0 ? -Beside : Beside), OfBand(road.Riders, b), taken, PerFrame);
                }

                if (road.Climbers.Quota == 0)
                {
                    continue;
                }

                road.Walls = Escalade.Build(transform, gate, materials);
                for (int b = 0; b < Bands(road.Climbers); b++)
                {
                    int flank = b % Escalade.Flanks;
                    yield return Raise(road, road.Walls.Muster(flank, b / Escalade.Flanks), OfBand(road.Climbers, b), taken, PerFrame, flank);
                }
            }
        }

        private static int Bands(Muster men) => Mathf.CeilToInt(men.Quota / (float)BandSize);

        /// <summary>How many of them are in the band with this number.</summary>
        private static int OfBand(Muster men, int band) => men.Quota * (band + 1) / Bands(men) - men.Quota * band / Bands(men);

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
        /// <param name="flank">On foot, to climb the wall on that flank of the gate; less than 0: riders.</param>
        private IEnumerator Raise(Road road, (Vector3 at, Vector3 inward) from, int count, List<Vector3> taken, int perFrame, int flank = -1)
        {
            (Vector3 at, Vector3 inward) = from;
            bool rides = flank < 0;
            Muster muster = rides ? road.Riders : road.Climbers;
            List<Vector3> places = BattleGround.Ranks(_levy.Ground, at, inward, Posts.All[road.Gate].Place, count, rides, taken);
            Squad squad = _levy.Host.Raise(Sides.Second);
            squad.WayTo = _ => null; // each fights whom he meets, but they go where they are sent
            squad.Waits = at; // until all of it is there
            squad.Restless = true;
            muster.Standing += count;
            foreach (Vector3 place in places)
            {
                bool leads = rides && road.Chief == null && Time.time >= road.ChiefFrom;
                Germans.Look look = leads ? Germans.Chief : rides ? Germans.Rider(_levy.Random) : Germans.Climber(_levy.Random);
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
            var band = new Band { Squad = squad, Road = road, Gate = new Goal { Before = inside, Place = inside }, Climb = rides ? null : new Goal { Before = inside, Place = inside }, Flank = Mathf.Max(0, flank) };
            band.Then = rides && road.Gate == _plan.Post.Gate && road.Bands++ % 2 == 0 ? _his : null;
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
        public int Near(Vector3 place, float within, float above = float.PositiveInfinity)
        {
            int near = 0;
            foreach (MeleeCombatant man in _men)
            {
                near += man != null && !man.IsDead && (man.transform.position - place).sqrMagnitude < within * within && Mathf.Abs(man.transform.position.y - place.y) < above ? 1 : 0;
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
            _charges = true;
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

        /// <summary>Through it they go on at once. At a wall of shields they charge band after band, one at the tip and the others two by two, for no more get through a gate abreast: with their weight and that of those behind them they push it in.</summary>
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

            Squad shields = ShieldsIn(band.Gate.Place);
            float left = InvasionRoads.Along(band.Road.Gate, band.Squad.Centre);
            if (shields != null && !band.HasCharged && band.Squad.Riding && band.Squad.Wedge == null && !band.Road.Grating.IsShut && left < ChargesFrom && left > RoomToCharge
                && !_bands.Exists(b => b != band && b.Road == band.Road && b.Storms && b.HasCharged && b.Squad.Riding && b.Squad.Wedge == null && Flat(b.Squad.Centre - band.Gate.Place).sqrMagnitude < RoomToCharge * RoomToCharge))
            {
                band.HasCharged = band.Squad.ChargeInWedge(shields, once: true, file: true); // else it would run into the backs of those who are at it: it presses on as it is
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

            Goal goal = road.Climbs && road.Walls != null ? band.Climb : band.Gate;
            if (band.Goal != goal)
            {
                Send(band, goal);
            }

            if (goal == band.Climb)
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
            if (road.Walls != null)
            {
                road.Walls.Climb(road.Climbs && !road.IsAway && !_leaves, flank => _bands.Where(b => b.Road == road && b.IsOnFoot && b.Flank == flank && b.Storms).SelectMany(b => b.Squad.Members));
            }
        }

        /// <summary>Nobody gets through the gate: only the nearest go right up to it, and the others stand drawn up.</summary>
        /// <param name="place">Where it goes: into the gate, or to its place on the road.</param>
        private bool HasRoom(Band band, out Vector3 place)
        {
            place = band.Gate.Place;
            if (!band.Road.Grating.IsShut)
            {
                return true;
            }

            LineUp(band.Road);
            if (band.Rank < AtOnce)
            {
                return true;
            }

            DrawUp(band, out place);
            return false;
        }

        /// <summary>Whoever is nearer to the gate stands further in front, and when one of them is gone those behind it move up: so nobody rides back through the others.</summary>
        private void LineUp(Road road)
        {
            const float behindThem = 10000f;
            int rank = 0;
            foreach (Band band in _bands.Where(b => b.Road == road && !b.IsOnFoot && b.Storms && b.Squad.Riding && b.Squad.Standing > 0)
                .OrderBy(b => b.Rank >= 0 ? b.Rank : behindThem + Metres(road.Gate, b.Squad.Centre)).ToList())
            {
                band.Rank = rank++;
            }
        }

        /// <summary>To its place on the road, by how many are before it.</summary>
        private static void DrawUp(Band band, out Vector3 place)
        {
            int gate = band.Road.Gate, left = band.Rank - AtOnce;
            float metres = DrawnUpFrom;
            for (; metres < LastRow; metres += InvasionRoads.IsNarrow(gate, metres) ? InFiles : Rows)
            {
                bool narrow = InvasionRoads.IsNarrow(gate, metres);
                if (left < (narrow ? 1 : 2))
                {
                    band.Squad.FilesAtMost = narrow ? TwoByTwo : 6;
                    break;
                }

                left -= narrow ? 1 : 2;
            }

            Vector3 inward;
            (place, inward) = OnTheRoad(gate, metres, InvasionRoads.IsNarrow(gate, metres) ? 0f : left == 0 ? -Beside : Beside);
            band.Squad.WaitsFacing = inward;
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
            (band.Squad.WaitsFacing, band.Squad.FilesAtMost) = (null, 6);
            band.InLine = rides && !band.IsOnFoot && band.Goal == band.Gate && !HasRoom(band, out goal);
            band.Rank = band.Storms && band.Road.Grating.IsShut ? band.Rank : -1;
            band.Crosses = -1;
            if (rides && !band.IsOnFoot)
            {
                MindTheBridge(band, ref goal);
            }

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
            float left = Flat(goal - band.Squad.Centre).magnitude;
            band.Squad.Gallops = left > Reins;
            Watch(band, _charges && left > There && band.Goal != band.Climb); // at the foot of a ladder they wait for each other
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
            int by = band.Road.Gate;
            float least = float.PositiveInfinity;
            foreach (Road road in _leaves ? _roads : new List<Road> { band.Road })
            {
                Vector3 end = band.IsOnFoot && road.Walls != null ? _leaves ? road.Walls.Arrival(band.Flank).at : road.Walls.Rest(band.Flank)
                    : InvasionRoads.From(road.Gate, _leaves ? LastRow : band.Squad.Riding || band.Squad.Standing == 0 ? FirstRow : OutsideOnFoot).at;
                if ((end - from).sqrMagnitude < least)
                {
                    (least, away, by) = ((end - from).sqrMagnitude, end, road.Gate);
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

                foreach (Muster muster in new[] { road.Riders, road.Climbers })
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
                    if (muster == road.Riders)
                    {
                        if (!IsOutOfSight(InvasionRoads.From(road.Gate, LastRow).at))
                        {
                            continue; // as long as he stands out there
                        }

                        muster.ShortSince = float.PositiveInfinity;
                        CameLater += count;
                        yield return Raise(road, OnTheRoad(road.Gate, LastRow, 0f), count, taken, 1);
                    }
                    else if (TryFindFlank(road, out int flank))
                    {
                        muster.ShortSince = float.PositiveInfinity;
                        CameLater += count;
                        yield return Raise(road, road.Walls.Arrival(flank), count, taken, 1, flank);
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
            var left = new int[Escalade.Flanks];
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
