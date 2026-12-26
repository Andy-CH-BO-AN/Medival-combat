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
    /// Those who hold the city beside the player: at each of the two gates that are attacked a shield wall in the passage,
    /// and archers and swordsmen on the wall above, where the ladders come; a few men in every great building, twenty-five picked men before each of the arena's two tunnels, the gladiators, who
    /// run to where it goes worst, the citizens who have taken up swords, and the player's own squad, which does as he
    /// says: archers if he holds the wall (<see cref="WallArchers"/>). For every soldier and gladiator who falls another comes out of the arena (<see cref="Reinforcements"/>).
    /// A place where too few are left is given up; its men gather on the sand, and once they are enough again they go
    /// out and take it back. The women make for the houses at the plaza when the horn is blown.
    /// </summary>
    public sealed class Garrison : MonoBehaviour
    {
        private const int WallOfShields = 17, InABuilding = 6, BeforeATunnel = 25, Gladiators = 10, HisSquad = 10, Women = 12, PerFrame = 6;
        /// <summary>
        /// On the wall, on either flank of a gate: before which gaps in the battlements the archers stand, and before
        /// which the others, on both sides of each ladder (<see cref="Escalade.Gaps"/>). These go no further from there than this (m).
        /// </summary>
        private static readonly float[] ArchersGaps = { 8f, 9f, 10f }, GuardsGaps = { 1f, 3f, 5f, 7f };
        private const float WallLeash = 12f;
        /// <summary>In each of the narrow ways beside the great one two stand abreast, so far to either side and so far in from the grating's slot (m).</summary>
        private const float BesideEachOther = 0.42f, BehindTheSlot = 1.6f, DoorLeash = 3f;
        /// <summary>The front rank stands so far out from the middle of the city wall (m): in the gate's passage, which it fills.</summary>
        private const float InThePassage = 0.5f;
        /// <summary>The front rank of the picked men stands so far from the mouth of their tunnel (m): there is room to walk round behind them. The player's own, if he is in the tunnel, stand beside them, so far out and so far to the side.</summary>
        private const float BeforeTheTunnel = 10f, BesideOut = 5f, BesideAway = 10f;
        /// <summary>Who holds a building goes for nobody further from his place than this (m), and a citizen from his.</summary>
        private const float GuardsLeash = 9f, CitizensLeash = 13f;
        /// <summary>The gladiators look where they are needed this often (s): where so many of them are this near (m).</summary>
        private const float LooksEvery = 2f, Near = 22f;
        private const int Trouble = 3;
        /// <summary>With no more than this part of them left, and an enemy there, a place is given up.</summary>
        private const float TooFew = 0.25f;
        /// <summary>When this part of them is on the sand again they go out to take it back. It is theirs when they are this near to it (m), and no more than so many enemies are on the same floor: those up on the wall are the affair of who stands there.</summary>
        private const float Enough = 0.8f, Back = 14f, SameFloor = 3f;
        private const int Stragglers = 2;
        /// <summary>On the sand they go for whoever is on it too, or in a tunnel's mouth (m from its edge).</summary>
        private const float Edge = 3f;
        /// <summary>Where they are sent they go for whoever is this near to the place (m).</summary>
        private const float Goes = 26f;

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
            /// <summary>Before one of the two tunnels: it is never given up, whoever falls.</summary>
            public bool IsLastLine { get; internal set; }
            /// <summary>Too few were left, and they have fallen back.</summary>
            public bool Lost { get; internal set; }
            /// <summary>It is lost, and they are on their way to take it back.</summary>
            public bool Strikes { get; internal set; }
            /// <summary>Those who fall back when it is lost: all but those on the wall.</summary>
            internal Squad Men => Squads[0];
            /// <summary>How many of those there should be.</summary>
            internal int MensQuota;
            /// <summary>Where they gather when it is lost.</summary>
            internal Vector3 OnTheSand;

            public Held(string name, Vector3 place, Vector3 facing) => (Name, Place, Facing, Rally) = (name, place, facing, place);

            public int Standing => Squads.Sum(s => s.Standing);
        }

        private readonly List<Held> _held = new List<Held>();
        private readonly List<MeleeCombatant> _men = new List<MeleeCombatant>();
        private Levy _levy;
        private Horde _horde;
        private Citizens _citizens;
        private Squad _gladiators, _his;
        private Held _need;
        private Vector3 _home;
        private Reinforcements _more;
        /// <summary>Gaps in the battlements that are not for the player's archers: where the gates' own stand, and where ladders come up.</summary>
        private readonly List<Vector3> _takenGaps = new List<Vector3>();
        private float _nextLook = float.PositiveInfinity; // until they are all there
        private int _made;

        public IReadOnlyList<Held> Places => _held;
        /// <summary>Everybody but the player; the fallen are taken out as they are cleared away.</summary>
        public IReadOnlyList<MeleeCombatant> Men => _men;
        public int Standing => _men.Count(m => m != null && !m.IsDead);
        /// <summary>How many there were at first.</summary>
        public int Raised { get; private set; }
        /// <summary>The player's own.</summary>
        public Squad His => _his;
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
            _more = gameObject.AddComponent<Reinforcements>().Take(levy, horde, _men.Add);
            var taken = new List<Vector3>();
            for (int gate = 0; gate < InvasionRoads.Gates; gate++)
            {
                yield return HoldGate(gate);
            }

            _his = levy.Host.Raise(Sides.First);
            Post post = levy.Plan.Post;
            taken.Add(post.Place);
            taken.AddRange(_takenGaps);
            bool onTheWall = post.Id == "wall";
            yield return Fill(_his, null, levy.Places(HisSquadsPlace, post.Facing, HisSquad, 1.5f, taken), post.Facing, 0f, onTheWall ? _ => Romans.Archer(levy.Random) : (System.Func<int, Jobs.Foe>)null);
            if (onTheWall)
            {
                // Told to go for the enemy they do not run out through a gate to him, but come back up when there is nobody left.
                _his.Waits = post.Place;
                _his.WayTo = enemy => IsWithin(enemy.Centre) ? enemy.Centre : (Vector3?)null;
                gameObject.AddComponent<WallArchers>().Take(_his, levy, _takenGaps);
            }

            foreach (Post one in Posts.All)
            {
                if (!one.IsGate && one.Id != "wall" && one.Id != "arena")
                {
                    yield return HoldPlace(one.Name, one.Place, one.Facing, taken);
                }
            }

            for (int i = 0; i < L.ExitTunnelDegrees.Length; i++)
            {
                float theta = L.ExitTunnelDegrees[i] * Mathf.Deg2Rad;
                yield return HoldTunnel(i == 0 ? "東隧道" : "西隧道", L.Point(theta, L.OuterD + BeforeTheTunnel), L.Normal(theta), taken);
            }

            yield return CallTheGladiators();
            yield return CallTheCitizens();

            // Whom he orders about are his own; there is room to close up for anybody here.
            var tactics = gameObject.AddComponent<Tactics>().Take(levy.Host, levy.Player, squad => squad.Side == Sides.First);
            Orders = gameObject.AddComponent<PlayerOrders>();
            Orders.Take(levy.Host, levy.Player, tactics, new[] { _his });
            gameObject.AddComponent<OrdersHud>().Show(Orders, asks: () => MenuInput.ListHeld);
            Raised = _men.Count;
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

        private Held Take(string name, Vector3 place, Vector3 facing)
        {
            // Before one tunnel and the other in turn: three abreast, and as many behind them.
            int number = _held.Count / 2;
            float theta = L.ExitTunnelDegrees[_held.Count % 2] * Mathf.Deg2Rad;
            var held = new Held(name, place, facing) { OnTheSand = L.Point(theta, 0f) * (0.6f - 0.25f * (number / 3)) + L.Tangent(theta) * ((number % 3 - 1) * 8f) };
            _held.Add(held);
            return held;
        }

        private IEnumerator HoldGate(int gate)
        {
            float theta = C.MainStreets[gate].Theta;
            Vector3 outward = L.Normal(theta), place = L.Point(theta, C.WallD + InThePassage);
            Held held = Take(Posts.All[gate].Name, place, outward);
            (held.Rally, held.Abreast) = (L.Point(theta, C.WallD - 8f), 6);
            Squad wall = _levy.Host.Raise(Sides.First);
            held.Squads.Add(wall);
            yield return Fill(wall, held, _levy.Places(place - outward * 1f, outward, WallOfShields, 1.1f), outward, 0f);
            HoldTheDoors(gate, wall, held);
            held.MensQuota = wall.Members.Count;
            Set(held);

            Squad above = _levy.Host.Raise(Sides.First);
            held.Squads.Add(above);
            for (int flank = 0; flank < Escalade.Flanks; flank++)
            {
                foreach (float gap in ArchersGaps)
                {
                    PostOnTheWall(above, held, Colosseum.BesideGate(gate, flank, gap), true);
                }

                foreach (float gap in GuardsGaps)
                {
                    PostOnTheWall(above, held, Colosseum.BesideGate(gate, flank, gap), false);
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

        /// <summary>Two men in each of the narrow ways beside the great one. They belong to the shield wall and fall back with it, but do not stand in it.</summary>
        private void HoldTheDoors(int gate, Squad wall, Held held)
        {
            float widest = Colosseum.WaysOf(gate).Max(w => w.Wide);
            foreach (Colosseum.GateWay way in Colosseum.WaysOf(gate).Where(w => w.Wide < widest - 1f))
            {
                Vector3 beside = Vector3.Cross(Vector3.up, way.Outward) * BesideEachOther;
                foreach (float side in new[] { -1f, 1f })
                {
                    if (_levy.Ground.TryPlace(way.Foot - way.Outward * BehindTheSlot + beside * side, false, out Vector3 stand, 0.5f))
                    {
                        Post(wall, held, new Station { Place = stand, Facing = way.Outward, Leash = DoorLeash, Rooted = true }, OneOfThem);
                    }
                }
            }
        }

        private void PostOnTheWall(Squad squad, Held held, (Vector3 at, Vector3 facing) gap, bool shoots)
        {
            if (_levy.Ground.TryPlace(gap.at, false, out Vector3 stand, 0.8f))
            {
                _takenGaps.Add(stand);
                Post(squad, held, new Station { Place = stand, Facing = gap.facing, Leash = WallLeash, Rooted = shoots }, shoots ? () => Romans.Archer(_levy.Random) : (System.Func<Jobs.Foe>)OneOfThem);
            }
        }

        /// <summary>A common soldier, not the one who leads.</summary>
        private Jobs.Foe OneOfThem() => Romans.Soldier(_levy.Random.Next(1, 100), _levy.Random);

        /// <summary>One man who has his own place in what is held.</summary>
        private void Post(Squad squad, Held held, Station station, System.Func<Jobs.Foe> who) => Put(new Reinforcements.Part
        {
            Home = squad, Held = held, Station = station, Stand = (where, way, with) => _levy.Stand(who(), with, where, way, transform),
        }, station.Place, station.Facing);

        /// <summary>A few men who keep to a building.</summary>
        private IEnumerator HoldPlace(string name, Vector3 place, Vector3 facing, List<Vector3> taken)
        {
            Held held = Take(name, place, facing);
            Squad squad = _levy.Host.Raise(Sides.First);
            held.Squads.Add(squad);
            Set(held);
            yield return Fill(squad, held, _levy.Places(place, facing, InABuilding, 1.4f, taken), facing, GuardsLeash);
            held.Quota = held.MensQuota = squad.Members.Count;
        }

        /// <summary>The picked men: in open ranks, and behind their shields as soon as riders come at them.</summary>
        private IEnumerator HoldTunnel(string name, Vector3 place, Vector3 facing, List<Vector3> taken)
        {
            Held held = Take(name, place, facing);
            held.IsLastLine = true;
            Squad squad = _levy.Host.Raise(Sides.First);
            held.Squads.Add(squad);
            squad.KnowsTheCharge = true;
            yield return Fill(squad, held, _levy.Places(place, facing, BeforeATunnel, 1.7f, taken), facing, 0f, _ => Romans.Picked);
            squad.Obey(SquadOrder.Hold, place, facing);
            held.Quota = held.MensQuota = squad.Members.Count;
        }

        /// <summary>What the men of a gate or a building do as long as it is theirs.</summary>
        private static void Set(Held held)
        {
            Squad men = held.Men;
            (men.Ignores, men.WayTo, men.Waits) = (null, _ => null, held.Rally);
            men.Abreast = held.Abreast;
            men.Formed = held.Abreast > 0 ? Forming.Close : Forming.AsItSees;
            if (held.Abreast > 0)
            {
                men.Obey(SquadOrder.Hold, held.Place, held.Facing);
            }
        }

        /// <param name="held">What they hold; null: they go with their squad.</param>
        /// <param name="leash">He has his own place there and goes no further from it (m); 0: he goes with his squad.</param>
        /// <param name="who">Who the one with this number is; null: a common soldier.</param>
        private IEnumerator Fill(Squad squad, Held held, List<Vector3> places, Vector3 facing, float leash, System.Func<int, Jobs.Foe> who = null)
        {
            who ??= number => Romans.Soldier(number, _levy.Random);
            for (int i = 0; i < places.Count; i++)
            {
                int number = i;
                Put(new Reinforcements.Part
                {
                    Home = squad, Held = held, Station = leash > 0f ? new Station { Place = places[i], Facing = facing, Leash = leash } : null,
                    Stand = (where, way, with) => _levy.Stand(who(number), with, where, way, transform),
                }, places[i], facing);
                if (++_made % PerFrame == 0)
                {
                    yield return null;
                }
            }
        }

        /// <summary>The first who has this part, where he belongs.</summary>
        private void Put(Reinforcements.Part part, Vector3 place, Vector3 facing)
        {
            DuelistBrain man = part.Stand(place, facing, part.Home);
            if (man == null)
            {
                return;
            }

            if (part.Station != null)
            {
                man.Hold(part.Station);
            }

            _more.Give(part, man);
            _men.Add(man.Self);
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
                Put(new Reinforcements.Part
                {
                    Home = squad, Stand = (where, way, with) => _citizens.Stand(Look.Fighter, Romans.GladiatorsWeapon, Romans.GladiatorsShield, with, where, way, transform),
                }, place, facing);
                yield return null;
            }

            _gladiators = squad;
            squad.Waits = _home = door;
            squad.WayTo = enemy => _need != null && Flat(enemy.Centre - _need.Rally).sqrMagnitude < Goes * Goes && IsWithin(enemy.Centre) ? enemy.Centre : (Vector3?)null;
        }

        /// <summary>On the city's side of its wall: nobody runs out through the shields in a gate.</summary>
        private static bool IsWithin(Vector3 at)
        {
            C.Locate(at.x, at.z, out _, out float d);
            return d < C.WallD - 3f;
        }

        /// <summary>The middle of the side of a block that looks at the plaza, so much further in (m).</summary>
        private static Vector3 Door(C.Block block, float inside)
        {
            Vector3 front = (block.Corners[0] + block.Corners[1]) * 0.5f;
            return front + Flat(block.Middle - front).normalized * inside;
        }

        /// <summary>Where citizens stand together with swords in their hands: angle (degrees), how far out (m) and how many.</summary>
        private static readonly (float degrees, float d, int men)[] Knots =
        {
            (22.5f, 116f, 4), (157.5f, 118f, 3), (4f, 107f, 3), (42f, 107f, 4), (176f, 107f, 3), (90f, 60f, 3), (200f, 50f, 2), (340f, 50f, 2),
        };

        private IEnumerator CallTheCitizens()
        {
            foreach ((float degrees, float d, int men) in Knots)
            {
                Vector3 at = L.Point(degrees * Mathf.Deg2Rad, d), facing = L.Normal(degrees * Mathf.Deg2Rad);
                Squad squad = _levy.Host.Raise(Sides.First);
                (squad.WayTo, squad.Waits) = (_ => null, at);
                foreach (Vector3 place in _levy.Places(at, facing, men, 1.5f))
                {
                    Settle(_citizens.Stand(Look.Man, Romans.Sword, "", squad, place, facing, transform), place, facing, CitizensLeash);
                    yield return null;
                }
            }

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
                    Settle(_citizens.Stand(Look.Woman, Romans.Fists, "", squad, stand[k], -out_, transform), shelter[k], out_, 0f);
                    yield return null;
                }
            }
        }

        private void Settle(DuelistBrain one, Vector3 place, Vector3 facing, float leash)
        {
            if (one != null)
            {
                one.Hold(new Station { Place = place, Facing = facing, Leash = leash });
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
            Orders.enabled = true;
            _more.Begin();
            _nextLook = Time.time + LooksEvery;
        }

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
            foreach (Held held in _held)
            {
                if (held.Quota == 0 || held.IsLastLine)
                {
                    continue;
                }

                bool tooFew = held.Men.Standing <= held.MensQuota * TooFew && (held.Men.Standing == 0 || _horde.Near(held.Place, Near) > 0);
                if (!held.Lost)
                {
                    if (tooFew)
                    {
                        Lose(held);
                    }
                }
                else if (!held.Strikes)
                {
                    if (!held.Men.Engaged && held.Men.Members.Count(m => m != null && !m.Self.IsDead && IsOnTheSand(m.transform.position)) >= held.MensQuota * Enough)
                    {
                        StrikeOut(held);
                    }
                }
                else if (held.Men.Standing <= held.MensQuota * TooFew)
                {
                    held.Strikes = false;
                    FallBack(held);
                }
                else if (Flat(held.Men.Centre - held.Rally).sqrMagnitude < Back * Back && _horde.Near(held.Place, Back, SameFloor) <= Stragglers)
                {
                    TakeBack(held);
                }
            }

            if (_gladiators != null && _gladiators.Standing > 0)
            {
                _need = Worst() ?? _held.Find(h => h.Strikes);
                _gladiators.Waits = _need?.Rally ?? _home;
            }
        }

        // ------------------------------------------------------------------ falling back, and out again

        /// <summary>A high horn from there, twice, and whoever is left runs for the sand. Of a gate the way up to those on its wall is free then.</summary>
        private void Lose(Held held)
        {
            held.Lost = true;
            StartCoroutine(BlowTheHorn(held.Place, 2));
            LostOne?.Invoke(held);
            FallBack(held);
            if (held.Squads.Count > 1)
            {
                _horde.GoUpTo(held.Squads[1], held.Rally);
            }
        }

        /// <summary>They are enough again: out of the arena and through the streets, for whoever is where they were.</summary>
        private void StrikeOut(Held held)
        {
            held.Strikes = true;
            Squad men = held.Men;
            (men.Ignores, men.Waits) = (null, held.Rally);
            men.WayTo = enemy => Flat(enemy.Centre - held.Rally).sqrMagnitude < Goes * Goes && IsWithin(enemy.Centre) ? enemy.Centre : (Vector3?)null;
        }

        /// <summary>The same horn once: they stand there again as they did at first.</summary>
        private void TakeBack(Held held)
        {
            (held.Lost, held.Strikes) = (false, false);
            StartCoroutine(BlowTheHorn(held.Place, 1));
            Set(held);
            _more.Settle(held);
            if (held.Squads.Count > 1)
            {
                _horde.LeaveBe(held.Squads[1]);
            }

            TookBack?.Invoke(held);
        }

        /// <summary>They run for the sand and strike only at who is upon them; there they stand and fight.</summary>
        private void FallBack(Held held)
        {
            Squad squad = held.Men;
            foreach (DuelistBrain man in squad.Members)
            {
                if (man != null && !man.Self.IsDead && man.Station != null)
                {
                    man.Hold(null);
                }
            }

            (squad.Formed, squad.Abreast) = (Forming.Loose, 0);
            squad.OpenUp(rush: true);
            squad.Release();
            squad.Waits = held.OnTheSand;
            squad.Ignores = at => !IsOnTheSand(at);
            squad.WayTo = enemy => IsOnTheSand(enemy.Centre) ? enemy.Centre : (Vector3?)null;
        }

        private static bool IsOnTheSand(Vector3 at)
        {
            C.Locate(at.x, at.z, out _, out float d);
            return d < Edge && at.y < 1f;
        }

        private static IEnumerator BlowTheHorn(Vector3 from, int times)
        {
            for (int i = 0; i < times; i++)
            {
                SiegeSounds.Play(SoundId.Horn, from + Vector3.up * 3f, 1f, CueTuning.HornOfRetreat, matters: true);
                yield return new WaitForSeconds(CueTuning.HornAgain);
            }
        }

        /// <summary>Of the places that are not lost yet the one that has the most enemies to every man left; where they are already, they rather stay.</summary>
        private Held Worst()
        {
            Held worst = null;
            float most = 0f;
            foreach (Held held in _held)
            {
                if (held.Lost)
                {
                    continue;
                }

                int foes = _horde.Near(held.Place, Near), left = held.Standing;
                float need = foes / (float)Mathf.Max(1, left) * (held == _need ? 1.5f : 1f);
                if (left > 0 && foes >= Trouble && need > most)
                {
                    (most, worst) = (need, held);
                }
            }

            return worst;
        }

        private static Vector3 Flat(Vector3 v) => new Vector3(v.x, 0f, v.z);
    }
}
