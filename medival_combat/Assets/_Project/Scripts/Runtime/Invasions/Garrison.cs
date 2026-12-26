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
    /// Those who hold the city beside the player: at each gate a shield wall in the passage and archers above, a few
    /// men in every great building and in the two tunnels, the gladiators, who run to where it goes worst, the
    /// citizens who have taken up swords, and the player's own squad, which does as he says. Nobody comes to take the
    /// place of the fallen. The women make for the houses at the plaza when the horn is blown.
    /// </summary>
    public sealed class Garrison : MonoBehaviour
    {
        private const int WallOfShields = 10, ArchersAtAGate = 4, InABuilding = 6, Gladiators = 10, HisSquad = 10, Women = 12, PerFrame = 6;
        /// <summary>The front rank stands so far out from the middle of the city wall (m): in the gate's passage, which it fills.</summary>
        private const float InThePassage = 0.5f;
        /// <summary>Who holds a building goes for nobody further from his place than this (m), and a citizen from his.</summary>
        private const float GuardsLeash = 9f, CitizensLeash = 13f;
        /// <summary>The gladiators look where they are needed this often (s): where so many of them are this near (m).</summary>
        private const float LooksEvery = 2f, Near = 22f;
        private const int Trouble = 3;
        /// <summary>With no more than this part of them left, and an enemy there, a place is given up.</summary>
        private const float TooFew = 0.25f;
        /// <summary>On the sand they go for whoever is on it too, or in a tunnel's mouth (m from its edge).</summary>
        private const float OnTheSand = 3f;
        /// <summary>Where they are sent they go for whoever is this near to the place (m).</summary>
        private const float Goes = 26f;

        /// <summary>A place that is held, and by whom.</summary>
        public sealed class Held
        {
            public readonly string Name;
            public readonly Vector3 Place;
            /// <summary>Where those who come to help stand: behind a gate, not in it.</summary>
            public Vector3 Rally;
            public readonly List<Squad> Squads = new List<Squad>();
            public int Quota;
            /// <summary>One of the two tunnels, which are held to the last man.</summary>
            public bool IsTunnel;
            /// <summary>Too few were left, and they have fallen back.</summary>
            public bool Lost { get; internal set; }
            /// <summary>Those who fall back when it is lost: all but the archers on the wall.</summary>
            internal Squad Men => Squads[0];

            public Held(string name, Vector3 place) => (Name, Place, Rally) = (name, place, place);

            public int Standing => Squads.Sum(s => s.Standing);
        }

        private readonly List<Held> _held = new List<Held>();
        /// <summary>Citizens with swords, who stay in the streets until the last stand.</summary>
        private readonly List<Squad> _armed = new List<Squad>();
        private readonly List<MeleeCombatant> _men = new List<MeleeCombatant>();
        private Levy _levy;
        private Horde _horde;
        private Citizens _citizens;
        private Squad _gladiators, _his;
        private Held _need;
        private Vector3 _home;
        private Senators _senators;
        private int _onTheSand;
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
        /// <summary>Senators are left in the arena only, and everybody has fallen back to the sand.</summary>
        public bool StandsLast { get; private set; }
        /// <summary>Raised when a place is given up.</summary>
        public event System.Action<Held> LostOne;

        // ------------------------------------------------------------------ drawn up

        public IEnumerator DrawUp(Levy levy, Horde horde, Citizens citizens, Senators senators)
        {
            (_levy, _horde, _citizens, _senators) = (levy, horde, citizens, senators);
            var taken = new List<Vector3>();
            for (int gate = 0; gate < C.MainStreets.Length; gate++)
            {
                yield return HoldGate(gate);
            }

            _his = levy.Host.Raise(Sides.First);
            Post post = levy.Plan.Post;
            taken.Add(post.Place);
            yield return Fill(_his, levy.Places(post.Place, post.Facing, HisSquad, 1.5f, taken), post.Facing, 0f);
            foreach (Post one in Posts.All)
            {
                if (!one.IsGate && one.Id != "wall" && one.Id != "arena")
                {
                    yield return HoldPlace(one.Name, one.Place, one.Facing, taken, false);
                }
            }

            for (int i = 0; i < L.ExitTunnelDegrees.Length; i++)
            {
                float theta = L.ExitTunnelDegrees[i] * Mathf.Deg2Rad;
                yield return HoldPlace(i == 0 ? "東隧道" : "西隧道", L.Point(theta, L.OuterD - 3f), L.Normal(theta), taken, true);
            }

            yield return CallTheGladiators();
            yield return CallTheCitizens();

            // Whom he orders about are his own; there is room to close up for anybody here.
            var tactics = gameObject.AddComponent<Tactics>().Take(levy.Host, levy.Player, squad => squad.Side == Sides.First);
            Orders = gameObject.AddComponent<PlayerOrders>();
            Orders.Take(levy.Host, levy.Player, tactics, new[] { _his });
            gameObject.AddComponent<OrdersHud>().Show(Orders);
            Raised = _men.Count;
        }

        private IEnumerator HoldGate(int gate)
        {
            float theta = C.MainStreets[gate].Theta;
            Vector3 outward = L.Normal(theta), place = L.Point(theta, C.WallD + InThePassage);
            var held = new Held(Posts.All[gate].Name, place) { Rally = L.Point(theta, C.WallD - 8f) };
            _held.Add(held);
            Squad wall = _levy.Host.Raise(Sides.First);
            (wall.Abreast, wall.Formed) = (6, Forming.Close);
            yield return Fill(wall, _levy.Places(place - outward * 1f, outward, WallOfShields, 1.1f), outward, 0f);
            wall.Obey(SquadOrder.Hold, place, outward);
            held.Squads.Add(wall);

            Squad archers = _levy.Host.Raise(Sides.First);
            foreach ((Vector3 at, Vector3 facing) in Colosseum.ArchersAt(gate, ArchersAtAGate))
            {
                if (_levy.Ground.TryPlace(at, false, out Vector3 stand, 0.8f))
                {
                    DuelistBrain archer = _levy.Stand(Romans.Archer(_levy.Random), archers, stand, facing, transform);
                    archer.Hold(new Station { Place = stand, Facing = facing, Rooted = true });
                    _men.Add(archer.Self);
                }
            }

            (archers.WayTo, archers.Waits) = (_ => null, held.Rally);
            held.Squads.Add(archers);
            held.Quota = wall.Members.Count + archers.Members.Count;
        }

        /// <summary>A few men who keep to a building or a tunnel.</summary>
        private IEnumerator HoldPlace(string name, Vector3 place, Vector3 facing, List<Vector3> taken, bool tunnel)
        {
            Squad squad = _levy.Host.Raise(Sides.First);
            (squad.WayTo, squad.Waits) = (_ => null, place);
            var held = new Held(name, place) { IsTunnel = tunnel };
            held.Squads.Add(squad);
            _held.Add(held);
            yield return Fill(squad, _levy.Places(place, facing, InABuilding, 1.4f, taken), facing, GuardsLeash);
            held.Quota = squad.Members.Count;
        }

        /// <param name="leash">He has his own place there and goes no further from it (m); 0: he goes with his squad.</param>
        private IEnumerator Fill(Squad squad, List<Vector3> places, Vector3 facing, float leash)
        {
            for (int i = 0; i < places.Count; i++)
            {
                DuelistBrain man = _levy.Stand(Romans.Soldier(i, _levy.Random), squad, places[i], facing, transform);
                if (leash > 0f)
                {
                    man.Hold(new Station { Place = places[i], Facing = facing, Leash = leash });
                }

                _men.Add(man.Self);
                if (++_made % PerFrame == 0)
                {
                    yield return null;
                }
            }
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
                DuelistBrain man = _citizens.Stand(Look.Fighter, Romans.GladiatorsWeapon, Romans.GladiatorsShield, squad, place, facing, transform);
                if (man != null)
                {
                    _men.Add(man.Self);
                }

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
            (22.5f, 116f, 4), (157.5f, 118f, 3), (222f, 116f, 3), (270f, 118f, 4), (318f, 116f, 3), (90f, 60f, 3), (200f, 50f, 2), (340f, 50f, 2),
        };

        private IEnumerator CallTheCitizens()
        {
            foreach ((float degrees, float d, int men) in Knots)
            {
                Vector3 at = L.Point(degrees * Mathf.Deg2Rad, d), facing = L.Normal(degrees * Mathf.Deg2Rad);
                Squad squad = _levy.Host.Raise(Sides.First);
                (squad.WayTo, squad.Waits) = (_ => null, at);
                _armed.Add(squad);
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

            _his.Obey(SquadOrder.Hold, _levy.Plan.Post.Place, _levy.Plan.Post.Facing);
            Orders.enabled = true;
            _nextLook = Time.time + LooksEvery;
        }

        /// <summary>The player has fallen: his squad does as it sees fit.</summary>
        public void Leave()
        {
            StopAllCoroutines();
            _nextLook = float.PositiveInfinity; // no more horns
            if (Orders != null)
            {
                Orders.Dismiss();
            }
        }

        private void Update()
        {
            if (Time.time < _nextLook)
            {
                return;
            }

            _nextLook = Time.time + LooksEvery;
            _men.RemoveAll(m => m == null);
            foreach (Held held in _held)
            {
                if (!held.Lost && held.Quota > 0 && held.Men.Standing <= held.Men.Members.Count * TooFew && !held.IsTunnel && (held.Men.Standing == 0 || _horde.Near(held.Place, Near) > 0))
                {
                    Lose(held);
                }
            }

            if (!StandsLast && _senators.Left > 0 && _senators.Led == 0 && _senators.Refuges.All(r => r.IsLast || r.Left == 0))
            {
                StandLast();
            }

            if (!StandsLast && _gladiators != null && _gladiators.Standing > 0)
            {
                _need = Worst();
                _gladiators.Waits = _need?.Rally ?? _home;
            }
        }

        // ------------------------------------------------------------------ falling back

        /// <summary>A high horn from there, twice, and whoever is left runs for the sand. Of a gate the way up to its archers is free then.</summary>
        private void Lose(Held held)
        {
            StartCoroutine(BlowTheRetreat(held.Place, 2));
            GiveUp(held);
        }

        private void GiveUp(Held held)
        {
            held.Lost = true;
            LostOne?.Invoke(held);
            FallBack(held.Men);
            if (held.Squads.Count > 1)
            {
                _horde.GoUpTo(held.Squads[1], held.Rally);
            }
        }

        /// <summary>Nobody is left to be guarded out in the city: everybody comes to the arena.</summary>
        private void StandLast()
        {
            StandsLast = true;
            StartCoroutine(BlowTheRetreat(Colosseum.ImperialBox, 3));
            foreach (Held held in _held)
            {
                if (!held.Lost && !held.IsTunnel)
                {
                    GiveUp(held);
                }
            }

            _armed.ForEach(FallBack);
            if (_gladiators != null)
            {
                FallBack(_gladiators);
            }
        }

        /// <summary>They run for the sand and strike only at who is upon them; there they stand and fight.</summary>
        private void FallBack(Squad squad)
        {
            if (squad.Standing == 0)
            {
                return;
            }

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
            // Before one tunnel and the other in turn: three abreast, and as many behind them.
            int place = _onTheSand / 2;
            float theta = L.ExitTunnelDegrees[_onTheSand % 2] * Mathf.Deg2Rad;
            squad.Waits = L.Point(theta, 0f) * (0.6f - 0.25f * (place / 3 % 3)) + L.Tangent(theta) * ((place % 3 - 1) * 8f);
            squad.Ignores = at => !IsOnTheSand(at);
            squad.WayTo = enemy => IsOnTheSand(enemy.Centre) ? enemy.Centre : (Vector3?)null;
            _onTheSand++;
        }

        private static bool IsOnTheSand(Vector3 at)
        {
            C.Locate(at.x, at.z, out _, out float d);
            return d < OnTheSand && at.y < 1f;
        }

        private static IEnumerator BlowTheRetreat(Vector3 from, int times)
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
