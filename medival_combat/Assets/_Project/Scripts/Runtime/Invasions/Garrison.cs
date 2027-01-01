using System.Collections;
using System.Collections.Generic;
using System.Linq;
using MedievalCombat.AI;
using MedievalCombat.App;
using MedievalCombat.Arena;
using MedievalCombat.Battles;
using MedievalCombat.Combat;
using MedievalCombat.Feedback;
using MedievalCombat.Sieges;
using UnityEngine;
using C = MedievalCombat.Arena.RomanCityLayout;
using L = MedievalCombat.Arena.ColosseumLayout;
using Look = MedievalCombat.Arena.RomanStreetFolk.Look;

namespace MedievalCombat.Invasions
{
    /// <summary>
    /// Those who hold the city beside the player: at each of the five gates a shield wall in the passage,
    /// archers in the gatehouse and on its roof (Garrison.Gatehouse.cs) and swordsmen on the wall beside it, where the ladders come; two squads of picked men on the plaza, who go to
    /// the gate that breaks first, the reserve about them there, soldiers and citizens who have taken up swords, who go to the second (Garrison.Reserve.cs), those in the arena (Garrison.Arena.cs), the gladiators, who run to where it goes worst, and the player's own squad, which does as he
    /// says: archers if he holds the wall (<see cref="WallArchers"/>). Places are not filled again; if the plan says so (<see cref="InvasionPlan.MadeUp"/>) another comes out of the arena for every soldier and gladiator who falls, and goes for the nearest enemy (<see cref="Reinforcements"/>).
    /// Whoever has been let go goes for one enemy after the other. Only the shield walls and those on the wall
    /// keep to their places, the reserve until a second gate is broken, and the picked men until a first is; when a chief of the enemy falls before that these go out for a while too (<see cref="Sally"/>). A place that the enemy has to himself is lost, until there are more of theirs than of his again. The women make for the houses at the plaza when the horn is blown.
    /// </summary>
    public sealed partial class Garrison : MonoBehaviour
    {
        private const int WallOfShields = 17, Picked = 25, Gladiators = 10, HisSquad = 10, Women = 12, PerFrame = 6;
        /// <summary>
        /// On the wall, on either flank of a gate: before which gaps in the battlements those archers stand for whom there is no room in the gatehouse (Garrison.Gatehouse.cs), and before
        /// which the others, on both sides of the ladders (<see cref="Escalade.Gaps"/>), and behind which more of them, a step further in (m), where the climbers
        /// get off; fewer at a gate that has only one way through it. One stands behind the archers of the first flank.
        /// These go no further from there than this (m).
        /// </summary>
        private static readonly float[] ArchersGaps = { 8f, 9f, 10f };
        private static readonly (float[] before, float[] behind) GuardsOfABroadGate = (new[] { 1f, 3f, 5f, 7f, 12f }, new[] { 2f, 4f, 6f, 11f, 13f }), GuardsOfANarrowGate = (new[] { 1f, 3f, 5f, 12f }, new[] { 4f, 11f });
        private const float BehindTheArchers = 9f, StepIn = 1.1f, WallLeash = 12f;
        /// <summary>In each of the narrow ways beside the great one two stand abreast, so far to either side and so far in from the grating's slot (m).</summary>
        private const float BesideEachOther = 0.42f, BesideInABroadOne = 0.52f, BehindTheSlot = 1.6f, DoorLeash = 3f;
        /// <summary>The front rank stands so far out from the middle of the city wall (m): in the gate's passage, which it fills.</summary>
        private const float InThePassage = 0.5f;
        /// <summary>The picked men stand on the plaza, in the south-east and the south-west (degrees), so far out from the edge of the sand (m). For so long they go to the gate that has broken first (s), and then to where it goes worst.</summary>
        private static readonly float[] PickedAt = { 312f, 228f };
        private const float OnThePlaza = 51f, GetsThere = 60f;
        /// <summary>The player's own, if he is in the tunnel, stand so far out from its mouth and so far to the side (m).</summary>
        private const float BesideOut = 5f, BesideAway = 10f;
        /// <summary>Who holds the stairs of the Imperial box goes for nobody further from his place than this (m).</summary>
        private const float GuardsLeash = 9f;
        /// <summary>The gladiators look where they are needed this often (s): where so many of them are this near (m).</summary>
        private const float LooksEvery = 2f, Near = 22f;
        private const int Trouble = 3;
        /// <summary>Who counts at a place is this near to it (m), and on the same floor: those up on the wall are the affair of who stands there. With three enemies there and none of their own for so long it is lost (s); with no more enemies than so many, and so many of their own, it is theirs again.</summary>
        private const float Back = 14f, SameFloor = 3f, TakenFor = 3f;
        private const int Stragglers = 2, Holders = 3;
        /// <summary>The picked men and the reserve go for whoever is this near to their place (m), and stay behind their shields no longer than this (s).</summary>
        private const float PickedLeash = 25f, ClosedAtMost = 10f;
        /// <summary>With nobody left in the city they stand ready behind the gate where it goes worst: so far in from the wall, and squad behind squad (m).</summary>
        private const float ReadyFrom = 16f, ReadyApart = 5f;
        private const int ReadyRows = 5;

        /// <summary>A place that is held, and by whom.</summary>
        public sealed class Held
        {
            public readonly string Name;
            /// <summary>The middle of it, and where the enemy comes from.</summary>
            public readonly Vector3 Place, Facing;
            /// <summary>Where those who come to help stand: behind a gate, not in it.</summary>
            public Vector3 Rally;
            public readonly List<Squad> Squads = new List<Squad>();
            public int Quota;
            /// <summary>Of a gate: they stand in the passage so many abreast. 0: each has his own place.</summary>
            internal int Abreast;
            /// <summary>In a way to the sand or at the Imperial box: it is never given up, whoever falls, and its men stay in the arena.</summary>
            public bool InTheArena { get; internal set; }
            /// <summary>The enemy has it to himself.</summary>
            public bool Lost { get; internal set; }
            /// <summary>Its men have left it to fight, and do not come back to it.</summary>
            public bool Out { get; internal set; }
            /// <summary>Since when only enemies have been there (s).</summary>
            internal float TakenSince = float.PositiveInfinity;
            /// <summary>A great building: none are posted there, but the horn is blown when the enemy has it to himself.</summary>
            internal bool IsOpen => Squads.Count == 0;
            /// <summary>All but those on the wall; not of one that is open.</summary>
            internal Squad Men => Squads[0];

            public Held(string name, Vector3 place, Vector3 facing) => (Name, Place, Facing, Rally) = (name, place, facing, place);

            public int Standing => Squads.Sum(s => s.Standing);
        }

        private readonly List<Held> _held = new List<Held>();
        private readonly List<MeleeCombatant> _men = new List<MeleeCombatant>();
        private Levy _levy;
        private Horde _horde;
        private Citizens _citizens;
        private Squad _gladiators, _his, _hired;
        private Held _need;
        /// <summary>Who goes from one enemy to the next.</summary>
        private readonly List<Squad> _hunting = new List<Squad>();
        private readonly List<Held> _lost = new List<Held>();
        private Reinforcements _more;
        /// <summary>Gaps in the battlements that are not for the player's archers: where the gates' own stand, and where ladders come up.</summary>
        private readonly List<Vector3> _takenGaps = new List<Vector3>();
        private float _nextLook = float.PositiveInfinity; // until they are all there
        /// <summary>The picked men are out of their places until then (s).</summary>
        private float _backAt = float.PositiveInfinity;
        /// <summary>The picked men and where they stand at first; and the gate that broke first, to which they have gone, and when (s).</summary>
        private readonly List<(Squad squad, Vector3 place, Vector3 facing)> _picked = new List<(Squad squad, Vector3 place, Vector3 facing)>();
        private int? _wentTo;
        private float _wentAt;
        private int _made;

        public IReadOnlyList<Held> Places => _held;
        /// <summary>Everybody but the player; the fallen are taken out as they are cleared away.</summary>
        public IReadOnlyList<MeleeCombatant> Men => _men;
        public int Standing => _men.Count(m => m != null && !m.IsDead);
        /// <summary>How many there were at first.</summary>
        public int Raised { get; private set; }
        private readonly HashSet<MeleeCombatant> _women = new HashSet<MeleeCombatant>();
        /// <summary>Those who are on their feet and fight: all but the women.</summary>
        public IEnumerable<MeleeCombatant> Fighters => _men.Where(m => m != null && !m.IsDead && !_women.Contains(m));
        /// <summary>The player's own.</summary>
        public Squad His => _his;
        /// <summary>Those he has hired, who go with him; null: nobody.</summary>
        public Squad Hired => _hired;
        /// <summary>The picked men, two squads of them, and where each stands at first.</summary>
        public IReadOnlyList<(Squad squad, Vector3 place, Vector3 facing)> PickedMen => _picked;
        /// <summary>The gladiators; null when their bodies could not be made.</summary>
        public Squad Reserve => _gladiators;
        public PlayerOrders Orders { get; private set; }
        /// <summary>Those who come for the fallen; null before anybody has been drawn up.</summary>
        public Reinforcements More => _more;
        /// <summary>Raised when a place is given up, and when it is theirs again.</summary>
        public event System.Action<Held> LostOne, TookBack;

        // ------------------------------------------------------------------ drawn up

        public IEnumerator DrawUp(Levy levy, Horde horde, Citizens citizens)
        {
            (_levy, _horde, _citizens) = (levy, horde, citizens);
            _more = gameObject.AddComponent<Reinforcements>().Take(levy, horde, _men.Add, Hunt);
            var taken = new List<Vector3>();
            for (int gate = 0; gate < InvasionRoads.Gates; gate++)
            {
                yield return HoldGate(gate);
            }

            _his = levy.Host.Raise(Sides.First);
            _more.TakeHis(_his);
            Post post = levy.Plan.Post;
            taken.Add(post.Place);
            taken.AddRange(_takenGaps);
            bool onTheWall = post.Id == "wall";
            yield return Fill(_his, onTheWall ? BesideHim(post.Place) : levy.Places(HisSquadsPlace, post.Facing, HisSquad, 1.5f, taken), post.Facing, 0f, onTheWall ? _ => Romans.Archer(levy.Random) : (System.Func<int, Jobs.Foe>)null);
            if (onTheWall)
            {
                _his.WayTo = WayToThem;
                gameObject.AddComponent<WallArchers>().Take(_his, levy, _takenGaps);
                _his.HoldsFire = true;
            }

            CallTheHired(onTheWall ? post.Place : HisSquadsPlace, post, taken);

            foreach (Post one in Posts.All)
            {
                if (!one.IsGate && one.Id != "wall" && one.Id != "arena")
                {
                    Take(one.Name, one.Place, one.Facing);
                }
            }

            foreach (float degrees in PickedAt)
            {
                yield return DrawUpPicked(degrees * Mathf.Deg2Rad, taken);
            }

            yield return DrawUpTheReserve(taken);
            yield return HoldTheArena(taken);
            yield return CallTheGladiators();
            yield return CallTheWomen();

            // Whom he orders about are his own; there is room to close up for anybody here.
            var tactics = gameObject.AddComponent<Tactics>().Take(levy.Host, levy.Player, squad => squad.Side == Sides.First);
            Orders = gameObject.AddComponent<PlayerOrders>();
            Orders.Take(levy.Host, levy.Player, tactics, _hired != null ? new[] { _his, _hired } : new[] { _his });
            gameObject.AddComponent<OrdersHud>().Show(Orders, asks: () => MenuInput.ListHeld);
            Raised = _men.Count;
        }

        /// <summary>Those he has hired, near him. Nobody comes for them when they fall.</summary>
        private void CallTheHired(Vector3 about, Post post, List<Vector3> taken)
        {
            Jobs.Foe[] men = _levy.Plan.Hired;
            if (men == null || men.Length == 0)
            {
                return;
            }

            _hired = _levy.Host.Raise(Sides.First);
            List<Vector3> places = _levy.Places(about, post.Facing, men.Length, 1.5f, taken);
            for (int i = 0; i < men.Length; i++)
            {
                MeleeCombatant man = _levy.Stand(men[i], _hired, i < places.Count ? places[i] : about, post.Facing, transform).Self;
                _men.Add(man);
                _levy.Plan.HiredCame?.Invoke(i, man);
            }
        }

        /// <summary>Where the player's own stand at first: about him, but not in a tunnel, which others have to come through.</summary>
        private Vector3 HisSquadsPlace
        {
            get
            {
                Post post = _levy.Plan.Post;
                float theta = L.ExitTunnelDegrees[0] * Mathf.Deg2Rad;
                return post.Id == "arena" ? L.Point(theta, L.OuterD + BesideOut) + L.Tangent(theta) * BesideAway : post.Place;
            }
        }

        /// <summary>For his archers on the wall: the gaps in the battlements nearest to him that nobody else has.</summary>
        private List<Vector3> BesideHim(Vector3 him)
        {
            const float along = 45f, hisRoom = 1.5f, theirs = 1f;
            var places = new List<Vector3>();
            foreach ((Vector3 at, _) in Colosseum.GapsNear(him, along))
            {
                if (places.Count < HisSquad && (at - him).sqrMagnitude > hisRoom * hisRoom && !_takenGaps.Exists(t => (t - at).sqrMagnitude < theirs * theirs)
                    && _levy.Ground.TryPlace(at, false, out Vector3 stand, 0.8f))
                {
                    places.Add(stand);
                }
            }

            return places;
        }

        private Held Take(string name, Vector3 place, Vector3 facing)
        {
            var held = new Held(name, place, facing);
            _held.Add(held);
            return held;
        }

        private IEnumerator HoldGate(int gate)
        {
            float theta = C.MainStreets[gate].Theta;
            Vector3 outward = L.Normal(theta), place = L.Point(theta, C.WallD + InThePassage);
            Held held = Take(Posts.All[gate].Name, place, outward);
            (held.Rally, held.Abreast) = (L.Point(theta, C.WallD - 8f), Colosseum.WaysOf(gate).Max(w => w.Wide) > 6f ? 8 : 6); // nobody gets past them at the sides
            Squad wall = _levy.Host.Raise(Sides.First);
            held.Squads.Add(wall);
            int moreAtTheDoors = NarrowWays(gate).Sum(way => InADoor(way) - 2); // they come from the wall: a gate has as many men however broad its ways are
            yield return Fill(wall, _levy.Places(place - outward * 1f, outward, WallOfShields - moreAtTheDoors, 1.1f), outward, 0f);
            HoldTheDoors(gate, wall);
            Set(held);

            Squad above = _levy.Host.Raise(Sides.First);
            held.Squads.Add(above);
            above.HoldsFire = true; // the enemy draws up within bowshot: hit, he would not wait for the end of the horn
            bool broad = Colosseum.WaysOf(gate).Skip(1).Any();
            yield return PostTheArchers(gate, above, broad ? ArchersOfABroadGate : ArchersOfANarrowGate);
            (float[] before, float[] behind) = broad ? GuardsOfABroadGate : GuardsOfANarrowGate;
            for (int flank = 0; flank < Escalade.Flanks; flank++)
            {
                foreach (float gap in before)
                {
                    PostOnTheWall(above, Colosseum.BesideGate(gate, flank, gap), false);
                }

                foreach (float gap in flank == 0 ? behind.Append(BehindTheArchers) : behind)
                {
                    (Vector3 at, Vector3 facing) = Colosseum.BesideGate(gate, flank, gap);
                    PostOnTheWall(above, (at - facing * StepIn, facing), false);
                }

                foreach (float gap in Escalade.Gaps)
                {
                    _takenGaps.Add(Colosseum.BesideGate(gate, flank, gap).at);
                }

                yield return null;
            }

            (above.WayTo, above.Waits, above.Formed) = (_ => null, held.Rally, Forming.Loose); // up there is no room for a shield wall
            held.Quota = wall.Members.Count + above.Members.Count;
        }

        private static IEnumerable<Colosseum.GateWay> NarrowWays(int gate)
        {
            float widest = Colosseum.WaysOf(gate).Max(w => w.Wide);
            return Colosseum.WaysOf(gate).Where(w => w.Wide < widest - 1f);
        }

        /// <summary>So many stand abreast in one of them: two, and where riders fit through three.</summary>
        private static int InADoor(Colosseum.GateWay way) => way.Wide > 3f ? 3 : 2;

        /// <summary>Men in each of the narrow ways beside the great one, side by side. They belong to the shield wall, but do not stand in it.</summary>
        private void HoldTheDoors(int gate, Squad wall)
        {
            foreach (Colosseum.GateWay way in NarrowWays(gate))
            {
                int men = InADoor(way);
                Vector3 beside = Vector3.Cross(Vector3.up, way.Outward) * (men == 2 ? BesideEachOther : BesideInABroadOne);
                for (float side = 1 - men; side < men; side += 2f)
                {
                    if (_levy.Ground.TryPlace(way.Foot - way.Outward * BehindTheSlot + beside * side, false, out Vector3 stand, 0.5f))
                    {
                        Post(wall, new Station { Place = stand, Facing = way.Outward, Leash = DoorLeash, Rooted = true }, OneOfThem);
                    }
                }
            }
        }

        /// <returns>Null: there is no room, or the player stands there.</returns>
        private DuelistBrain PostOnTheWall(Squad squad, (Vector3 at, Vector3 facing) gap, bool shoots)
        {
            const float hisRoom = 1.5f;
            if ((gap.at - _levy.Plan.Post.Place).sqrMagnitude > hisRoom * hisRoom && _levy.Ground.TryPlace(gap.at, false, out Vector3 stand, 0.8f)) // not where the player stands
            {
                _takenGaps.Add(stand);
                return Post(squad, new Station { Place = stand, Facing = gap.facing, Leash = WallLeash, Rooted = shoots }, shoots ? () => Romans.Archer(_levy.Random) : (System.Func<Jobs.Foe>)OneOfThem);
            }

            return null;
        }

        /// <summary>A common soldier, not the one who leads.</summary>
        private Jobs.Foe OneOfThem() => Romans.Soldier(_levy.Random.Next(1, 100), _levy.Random);

        /// <summary>One man who has his own place in what is held.</summary>
        private DuelistBrain Post(Squad squad, Station station, System.Func<Jobs.Foe> who) =>
            Put(squad, station, (where, way, with) => _levy.Stand(who(), with, where, way, transform), station.Place, station.Facing);

        /// <summary>The picked men: in open ranks, and behind their shields as soon as riders come at them.</summary>
        private IEnumerator DrawUpPicked(float theta, List<Vector3> taken)
        {
            Vector3 place = L.Point(theta, OnThePlaza), facing = L.Normal(theta);
            Squad squad = _levy.Host.Raise(Sides.First);
            (squad.KnowsTheCharge, squad.ClosedAtMost, squad.Leash) = (true, ClosedAtMost, PickedLeash);
            yield return Fill(squad, _levy.Places(place, facing, Picked, 1.7f, taken), facing, 0f, _ => Romans.Picked);
            squad.Obey(SquadOrder.Hold, place, facing);
            _picked.Add((squad, place, facing));
        }

        /// <summary>What the men of a gate do as long as it is theirs.</summary>
        private static void Set(Held held)
        {
            Squad men = held.Men;
            (men.Ignores, men.WayTo, men.Waits, men.Restless) = (null, _ => null, held.Rally, false);
            men.Abreast = held.Abreast;
            men.Formed = held.Abreast > 0 ? Forming.Close : Forming.AsItSees;
            if (held.Abreast > 0)
            {
                men.Obey(SquadOrder.Hold, held.Place, held.Facing);
            }
        }

        /// <param name="leash">He has his own place there and goes no further from it (m); 0: he goes with his squad.</param>
        /// <param name="who">Who the one with this number is; null: a common soldier.</param>
        private IEnumerator Fill(Squad squad, List<Vector3> places, Vector3 facing, float leash, System.Func<int, Jobs.Foe> who = null)
        {
            who ??= number => Romans.Soldier(number, _levy.Random);
            for (int i = 0; i < places.Count; i++)
            {
                int number = i;
                Put(squad, leash > 0f ? new Station { Place = places[i], Facing = facing, Leash = leash } : null,
                    (where, way, with) => _levy.Stand(who(number), with, where, way, transform), places[i], facing);
                if (++_made % PerFrame == 0)
                {
                    yield return null;
                }
            }
        }

        /// <summary>One of them, where he belongs at first. When he falls another like him comes out of the arena.</summary>
        /// <param name="station">His own place; null: he goes with his squad.</param>
        private DuelistBrain Put(Squad squad, Station station, System.Func<Vector3, Vector3, Squad, DuelistBrain> stand, Vector3 place, Vector3 facing)
        {
            DuelistBrain man = stand(place, facing, squad);
            if (man == null)
            {
                return null;
            }

            if (station != null)
            {
                man.Hold(station);
            }

            _more.Give(new Reinforcements.Part { IsHis = squad == _his, Stand = stand }, man);
            _men.Add(man.Self);
            return man;
        }

        private IEnumerator CallTheGladiators()
        {
            C.Block school = C.Blocks.FirstOrDefault(b => b.Kind == C.BlockKind.Ludus);
            if (school == null)
            {
                yield break;
            }

            // They come out on to the plaza before their school.
            Vector3 door = Door(school, -4f), facing = (Vector3.zero - door).normalized;
            Squad squad = _levy.Host.Raise(Sides.First);
            foreach (Vector3 place in _levy.Places(door, facing, Gladiators, 1.6f))
            {
                Put(squad, null, (where, way, with) => _citizens.Stand(Look.Fighter, Romans.GladiatorsWeapon, Romans.GladiatorsShield, with, where, way, transform), place, facing);
                yield return null;
            }

            _gladiators = squad;
            Hunt(squad);
            squad.Waits = door;
        }

        /// <summary>On the city's side of its wall: nobody runs out through the shields in a gate.</summary>
        internal static bool IsWithin(Vector3 at)
        {
            // Mostly this much is enough to tell: whoever is within this ellipse is within the wall, which bulges out a little more.
            float x = at.x / (L.ArenaA + C.WallD - 3f), z = at.z / (L.ArenaB + C.WallD - 3f);
            if (x * x + z * z < 1f)
            {
                return true;
            }

            C.Locate(at.x, at.z, out _, out float d);
            return d < C.WallD - 3f;
        }

        /// <summary>He is in the city, or in a gate that nobody holds any more.</summary>
        private bool IsTheirs(Vector3 at)
        {
            if (IsWithin(at))
            {
                return true;
            }

            for (int i = 0; i < _held.Count; i++)
            {
                Held held = _held[i]; // the gates come first
                if (held.Abreast > 0 && !_horde.IsShut(i) && held.Men.Shell == null && Flat(at - held.Place).sqrMagnitude < Back * Back && at.y < SameFloor)
                {
                    return true;
                }
            }

            return false;
        }

        /// <summary>From now on they go for one enemy after the other wherever in the city he is, and stand ready behind a gate when there is none.</summary>
        private void Hunt(Squad squad)
        {
            GoFor(squad, IsTheirs);
            if (!_hunting.Contains(squad))
            {
                _hunting.Add(squad);
            }
        }

        private static void LeaveTheirPlaces(Squad squad)
        {
            foreach (DuelistBrain man in squad.Members)
            {
                if (man != null && !man.Self.IsDead && man.Station != null)
                {
                    man.Hold(null);
                }
            }
        }

        /// <summary>The middle of the side of a block that looks at the plaza, so much further in (m).</summary>
        private static Vector3 Door(C.Block block, float inside)
        {
            Vector3 front = (block.Corners[0] + block.Corners[1]) * 0.5f;
            return front + Flat(block.Middle - front).normalized * inside;
        }

        private IEnumerator CallTheWomen()
        {
            // The women are on the plaza still, and run into the houses there.
            var doors = C.Blocks.Where(b => b.Kind == C.BlockKind.Ludus || b.Index == C.VillaBlock || b.Index == C.TavernBlock).ToList();
            for (int i = 0; i < doors.Count; i++)
            {
                int women = Women * (i + 1) / doors.Count - Women * i / doors.Count;
                Vector3 before = Door(doors[i], -11f), inside = Door(doors[i], 8f), out_ = Flat(before - inside).normalized;
                List<Vector3> shelter = _levy.Places(inside, out_, women, 1.1f), stand = _levy.Places(before, out_, women, 1.8f);
                Squad squad = _levy.Host.Raise(Sides.First);
                (squad.WayTo, squad.Waits) = (_ => null, inside);
                for (int k = 0; k < Mathf.Min(shelter.Count, stand.Count); k++)
                {
                    DuelistBrain one = _citizens.Stand(Look.Woman, Romans.Fists, "", squad, stand[k], -out_, transform);
                    _women.Add(one.Self);
                    Settle(one, shelter[k], out_);
                    yield return null;
                }
            }
        }

        private void Settle(DuelistBrain one, Vector3 place, Vector3 facing)
        {
            if (one != null)
            {
                one.Hold(new Station { Place = place, Facing = facing, Leash = 0f });
                _men.Add(one.Self);
            }
        }

        // ------------------------------------------------------------------ the fight

        /// <summary>The horn is blown: they take their places.</summary>
        public void Rouse()
        {
            if (_levy == null)
            {
                return; // nobody has been drawn up
            }

            foreach (MeleeCombatant man in _men)
            {
                man.GetComponent<DuelistBrain>().enabled = true;
            }

            _his.Obey(SquadOrder.Hold, HisSquadsPlace, _levy.Plan.Post.Facing);
            _hired?.Obey(SquadOrder.Follow, _hired.Centre, _levy.Plan.Post.Facing); // from now on he is followed
            Orders.enabled = true;
            if (_levy.Plan.MadeUp)
            {
                _more.Begin();
            }

            _nextLook = Time.time + LooksEvery;
        }

        /// <summary>The enemy comes: the archers on the wall may shoot.</summary>
        public void LetFly()
        {
            foreach (Squad squad in _held.SelectMany(h => h.Squads).Append(_his).Where(s => s != null))
            {
                squad.HoldsFire = false;
            }
        }

        /// <summary>He has fallen and does not come back: his squad goes for the enemy as it sees fit.</summary>
        public void LoseLeader() => Orders.Dismiss();

        /// <summary>It is over: his squad does as it sees fit.</summary>
        public void Leave()
        {
            StopAllCoroutines();
            _nextLook = float.PositiveInfinity; // no more horns
            if (_more != null)
            {
                _more.End();
            }

            if (Orders != null)
            {
                Orders.Dismiss();
            }
        }

        private void Update()
        {
            using FrameCosts.Span cost = FrameCosts.Of(FrameCosts.Part.Squads);
            if (Time.time < _nextLook)
            {
                return;
            }

            _nextLook = Time.time + LooksEvery;
            _men.RemoveAll(m => m == null);
            if (Time.time >= _backAt)
            {
                CallBack();
            }

            for (int i = 0; i < _held.Count; i++)
            {
                Held held = _held[i];
                if (held.InTheArena && !held.Out && held.Men.BrokeAt > 0f)
                {
                    held.Out = true;
                    LeaveTheirPlaces(held.Men);
                    GoForInTheArena(held.Men, IsInTheArena);
                    held.Men.Waits = held.Rally;
                }

                if (held.InTheArena || (held.Quota == 0 && !held.IsOpen))
                {
                    continue;
                }

                int foes = _horde.Near(held.Place, Back, SameFloor, inside: held.Abreast > 0 && _horde.IsShut(i)), ours = OursNear(held.Place);
                held.TakenSince = foes >= Trouble && ours == 0 ? Mathf.Min(held.TakenSince, Time.time) : float.PositiveInfinity;
                if (held.Lost)
                {
                    if (foes <= Stragglers && ours >= Holders)
                    {
                        TakeBack(held);
                    }
                }
                else if (Time.time >= held.TakenSince + TakenFor)
                {
                    Lose(held);
                }
                else if (!held.Out && !held.IsOpen && held.Men.BrokeAt > 0f)
                {
                    LetGo(held);
                }
            }

            SendTheArchers();
            if (_wentTo == null)
            {
                SendThePicked();
            }
            else
            {
                SendTheReserve();
            }

            for (int i = _hunting.Count - 1; i >= 0; i--)
            {
                if (_hunting[i].Standing == 0)
                {
                    _levy.Host.Dismiss(_hunting[i]);
                    _hunting.RemoveAt(i);
                }
            }

            _lost.Clear();
            _lost.AddRange(_held.Where(h => h.Lost));
            _need = Worst();
            int busiest = _hunting.Count > 0 ? Busiest() : 0;
            for (int i = 0; i < _hunting.Count; i++)
            {
                _hunting[i].Waits = Ready(i, busiest);
            }
        }

        /// <summary>How many of their own are at a place, the player among them.</summary>
        private int OursNear(Vector3 place)
        {
            int near = 0;
            foreach (MeleeCombatant one in _men)
            {
                near += IsAt(one, place) ? 1 : 0;
            }

            return near + (IsAt(_levy.Player, place) ? 1 : 0);
        }

        private static bool IsAt(MeleeCombatant one, Vector3 place) =>
            one != null && !one.IsDead && Flat(one.transform.position - place).sqrMagnitude < Back * Back && Mathf.Abs(one.transform.position.y - place.y) < SameFloor;

        /// <summary>The gate where most of the enemy are.</summary>
        private int Busiest()
        {
            int gate = 0;
            float most = float.NegativeInfinity;
            for (int i = 0; i < InvasionRoads.Gates && i < _held.Count; i++)
            {
                float worth = _horde.Near(_held[i].Place, Near);
                if (worth > most)
                {
                    (most, gate) = (worth, i);
                }
            }

            return gate;
        }

        /// <summary>At a place that is lost, or else behind the busiest gate, each squad in another row across the street.</summary>
        private Vector3 Ready(int number, int gate)
        {
            int picked = _picked.FindIndex(p => p.squad == _hunting[number]);
            if (picked >= 0 && _wentTo is int broken && Time.time < _wentAt + GetsThere)
            {
                return L.Point(C.MainStreets[broken].Theta, C.WallD - ReadyFrom - picked * ReadyApart);
            }

            if (_need != null && _hunting[number] == _gladiators)
            {
                return _need.Rally;
            }

            if (number < _lost.Count)
            {
                return _lost[number].Rally; // the smoke goes out when they are there
            }

            // Every third squad behind the next gate: it may go worse there in a moment.
            gate = number % 3 == 2 ? (gate + 1) % InvasionRoads.Gates : gate;
            return L.Point(C.MainStreets[gate].Theta, C.WallD - ReadyFrom - number % ReadyRows * ReadyApart);
        }

        // ------------------------------------------------------------------ lost, and won again

        /// <summary>Its shields are broken, or it is lost: its men leave their places and go for them.</summary>
        private void LetGo(Held held)
        {
            held.Out = true;
            if (!held.IsOpen && held.Men.Standing > 0)
            {
                LeaveTheirPlaces(held.Men);
                Hunt(held.Men);
            }
        }

        /// <summary>To the gate by which the enemy comes in first, through it or down from the wall beside it; from then on they too go for one enemy after the other.</summary>
        private void SendThePicked()
        {
            const float down = 45f; // to the foot of the stairs from the wall, and some way into the streets
            for (int gate = 0; gate < InvasionRoads.Gates; gate++)
            {
                bool shut = _horde.IsShut(gate);
                if (_horde.Near(_held[gate].Place, shut ? down : Near, SameFloor, inside: shut) >= Trouble)
                {
                    (_wentTo, _wentAt, _backAt) = (gate, Time.time, float.PositiveInfinity);
                    LetThePickedOut();
                    return;
                }
            }
        }

        private void LetThePickedOut()
        {
            foreach ((Squad squad, _, _) in _picked)
            {
                if (squad.Standing > 0 && !_hunting.Contains(squad))
                {
                    squad.KnowsTheCharge = false; // they do not wait behind their shields now
                    Hunt(squad);
                }
            }
        }

        /// <summary>For so long (s) the picked men too go for one enemy after the other, and then back to their places on the plaza, if no gate has been broken. Told again meanwhile, that long begins anew.</summary>
        public void Sally(float seconds)
        {
            if (_wentTo == null)
            {
                _backAt = Time.time + seconds;
                LetThePickedOut();
            }
        }

        /// <summary>They walk back; whoever comes at them on the way they fight first.</summary>
        private void CallBack()
        {
            _backAt = float.PositiveInfinity;
            foreach ((Squad squad, Vector3 place, Vector3 facing) in _picked)
            {
                if (_hunting.Remove(squad))
                {
                    (squad.Ignores, squad.WayTo, squad.Waits, squad.Restless, squad.KnowsTheCharge) = (null, null, null, false, true);
                    squad.Obey(SquadOrder.Hold, place, facing);
                }
            }
        }

        /// <summary>A high horn from there, twice.</summary>
        private void Lose(Held held)
        {
            held.Lost = true;
            StartCoroutine(BlowTheHorn(held.Place, 2));
            LostOne?.Invoke(held);
            LetGo(held);
        }

        /// <summary>The same horn once.</summary>
        private void TakeBack(Held held)
        {
            held.Lost = false;
            StartCoroutine(BlowTheHorn(held.Place, 1));
            TookBack?.Invoke(held);
        }

        private static IEnumerator BlowTheHorn(Vector3 from, int times)
        {
            for (int i = 0; i < times; i++)
            {
                SiegeSounds.Play(SoundId.Horn, from + Vector3.up * 3f, 1f, CueTuning.HornOfRetreat, matters: true);
                yield return new WaitForSeconds(CueTuning.HornAgain);
            }
        }

        /// <summary>Of the places that are not lost yet the one that has the most enemies to every man there; where they are already, they rather stay.</summary>
        private Held Worst()
        {
            Held worst = null;
            float most = 0f;
            foreach (Held held in _held)
            {
                if (held.Lost || held.InTheArena)
                {
                    continue;
                }

                int foes = _horde.Near(held.Place, Near), left = OursNear(held.Place);
                float need = foes / (float)Mathf.Max(1, left) * (held == _need ? 1.5f : 1f);
                if (foes >= Trouble && need > most)
                {
                    (most, worst) = (need, held);
                }
            }

            return worst;
        }

        private static Vector3 Flat(Vector3 v) => new Vector3(v.x, 0f, v.z);
    }
}
