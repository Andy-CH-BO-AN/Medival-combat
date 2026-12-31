using System.Collections;
using System.Collections.Generic;
using MedievalCombat.AI;
using MedievalCombat.Arena;
using MedievalCombat.Combat;
using UnityEngine;

namespace MedievalCombat.Invasions
{
    /// <summary>
    /// The archers of a gate. They fill the windows of the chamber over it first, then the battlements on its roof, and
    /// only those who are left stand on the wall beside it. Once the enemy has come to the gate, whichever of them has
    /// nobody to shoot at any more is told to attack: he comes down, and goes for one enemy after the other with his bow.
    /// </summary>
    public sealed partial class Garrison
    {
        private const int ArchersOfABroadGate = 15, ArchersOfANarrowGate = 13;
        /// <summary>With nobody to shoot at for so long he attacks (s), wherever the enemy is; but that counts only from when the first of them has been so near to the gate (m), or all would leave before anybody has come. He joins those who have gone down before him if they are no further off than this (m).</summary>
        private const float AttacksAfter = 5f, HasCome = 60f, JoinsThem = 30f;

        /// <summary>The archers of each gate who are still at their places, on the wall too, and of each gate the squad of those who went down last.</summary>
        private readonly List<(DuelistBrain man, int gate)> _atTheGates = new List<(DuelistBrain man, int gate)>();
        /// <summary>When the enemy first came to each gate (s).</summary>
        private readonly float?[] _cameAt = new float?[InvasionRoads.Gates];
        private readonly Squad[] _wentDown = new Squad[InvasionRoads.Gates];

        private IEnumerator PostTheArchers(int gate, Squad squad, int count)
        {
            List<(Vector3 at, Vector3 facing)> places = Colosseum.InTheGatehouse(gate);
            places.AddRange(Colosseum.OnTheGatehouse(gate));
            for (int i = 0; i < places.Count && count > 0; i++)
            {
                DuelistBrain man = PostOnTheWall(squad, places[i], true);
                if (man == null)
                {
                    continue;
                }

                count--;
                _atTheGates.Add((man, gate));
                if (++_made % PerFrame == 0)
                {
                    yield return null;
                }
            }

            foreach (float gap in ArchersGaps)
            {
                for (int flank = 0; flank < Escalade.Flanks && count > 0; flank++)
                {
                    DuelistBrain man = PostOnTheWall(squad, Colosseum.BesideGate(gate, flank, gap), true);
                    if (man != null)
                    {
                        count--;
                        _atTheGates.Add((man, gate));
                    }
                }
            }

            yield return null;
        }

        /// <summary>Whichever archer of a gate has nobody left to shoot at leaves his place to attack, and does not come back.</summary>
        private void SendTheArchers()
        {
            for (int gate = 0; gate < _cameAt.Length; gate++)
            {
                _cameAt[gate] ??= _horde.Near(_held[gate].Place, HasCome) > 0 ? Time.time : (float?)null;
            }

            for (int i = _atTheGates.Count - 1; i >= 0; i--)
            {
                (DuelistBrain man, int gate) = _atTheGates[i];
                if (man == null || man.Self.IsDead)
                {
                    _atTheGates.RemoveAt(i);
                    continue;
                }

                if (!man.AtStation || man.OfNoUseFor < AttacksAfter || !(Time.time >= _cameAt[gate] + AttacksAfter))
                {
                    continue;
                }

                _atTheGates.RemoveAt(i);
                Squad down = _wentDown[gate];
                if (down == null || down.Standing == 0 || (down.Centre - man.transform.position).sqrMagnitude > JoinsThem * JoinsThem)
                {
                    _wentDown[gate] = down = _levy.Host.Raise(Sides.First);
                }

                man.Squad.Remove(man);
                down.Add(man);
                man.Hold(null);
                down.Count(); // at once: with nobody standing it would be taken for one that has fallen
                Hunt(down);
                (down.Ignores, down.WayTo) = (null, WayToThem); // the others who attack stay in the city
            }
        }

        /// <summary>For whoever attacks: the nearest enemies are his, in the city or before it. As long as no gate lets him out he goes to the one that is nearest to them.</summary>
        private Vector3? WayToThem(Squad enemy)
        {
            Vector3 at = enemy.Centre;
            int nearest = 0;
            for (int gate = 0; gate < InvasionRoads.Gates; gate++)
            {
                if (!_horde.IsBarred(gate))
                {
                    return at;
                }

                nearest = (_held[gate].Place - at).sqrMagnitude < (_held[nearest].Place - at).sqrMagnitude ? gate : nearest;
            }

            return IsWithin(at) || Colosseum.IsOnTheWalk(at) ? at : _held[nearest].Rally;
        }
    }
}
