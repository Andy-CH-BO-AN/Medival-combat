using System.Collections;
using System.Collections.Generic;
using System.Linq;
using MedievalCombat.AI;
using MedievalCombat.Arena;
using MedievalCombat.Battles;
using MedievalCombat.Combat;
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
        /// <summary>Where they are sent they go for whoever is this near to the place (m).</summary>
        private const float Goes = 26f;

        /// <summary>A place that is held, and by whom.</summary>
        public sealed class Held
        {
            public readonly string Post;
            public readonly Vector3 Place;
            /// <summary>Where those who come to help stand: behind a gate, not in it.</summary>
            public Vector3 Rally;
            public readonly List<Squad> Squads = new List<Squad>();
            public int Quota;

            public Held(string post, Vector3 place) => (Post, Place, Rally) = (post, place, place);

            public int Standing => Squads.Sum(s => s.Standing);
        }

        private readonly List<Held> _held = new List<Held>();
        private readonly List<MeleeCombatant> _men = new List<MeleeCombatant>();
        private Levy _levy;
        private Horde _horde;
        private Citizens _citizens;
        private Squad _gladiators, _his;
        private Held _need;
        private float _nextLook;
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

        // ------------------------------------------------------------------ drawn up

        public IEnumerator DrawUp(Levy levy, Horde horde, Colosseum colosseum)
        {
            (_levy, _horde) = (levy, horde);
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
                if (!one.IsGate && one.Id != "wall")
                {
                    yield return HoldPlace(one.Id, one.Place, one.Facing, taken);
                }
            }

            float west = L.ExitTunnelDegrees[1] * Mathf.Deg2Rad;
            yield return HoldPlace("arena", L.Point(west, L.OuterD - 3f), L.Normal(west), taken);
            _citizens = gameObject.AddComponent<Citizens>();
            if (_citizens.Take(levy, colosseum))
            {
                yield return CallTheGladiators();
                yield return CallTheCitizens();
            }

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
            var held = new Held(Posts.All[gate].Id, place) { Rally = L.Point(theta, C.WallD - 8f) };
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
        private IEnumerator HoldPlace(string post, Vector3 place, Vector3 facing, List<Vector3> taken)
        {
            Squad squad = _levy.Host.Raise(Sides.First);
            (squad.WayTo, squad.Waits) = (_ => null, place);
            var held = new Held(post, place);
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
            squad.Waits = door;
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
        }

        /// <summary>The player has fallen: his squad does as it sees fit.</summary>
        public void Leave()
        {
            if (Orders != null)
            {
                Orders.Dismiss();
            }
        }

        private void Update()
        {
            if (_levy == null || Time.time < _nextLook)
            {
                return;
            }

            _nextLook = Time.time + LooksEvery;
            _men.RemoveAll(m => m == null);
            if (_gladiators != null && _gladiators.Standing > 0)
            {
                _need = Worst();
                _gladiators.Waits = _need?.Rally ?? _gladiators.Waits;
            }
        }

        /// <summary>Of the places that are not lost yet the one that has the most enemies to every man left; where they are already, they rather stay.</summary>
        private Held Worst()
        {
            Held worst = null;
            float most = 0f;
            foreach (Held held in _held)
            {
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
