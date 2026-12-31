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
    /// only those who are left stand on the wall beside it. Once the enemy is in the streets behind it, whoever in the gatehouse sees
    /// nobody any more is told to attack: he comes down, and goes for one enemy after the other with his bow.
    /// </summary>
    public sealed partial class Garrison
    {
        private const int ArchersOfABroadGate = 15, ArchersOfANarrowGate = 13;
        /// <summary>With nobody to shoot at for so long he attacks (s), if one of them is in the city so near to the gate (m). He joins those who have gone down before him if they are no further off than this (m).</summary>
        private const float AttacksAfter = 5f, InTheStreets = 60f, JoinsThem = 30f;

        /// <summary>The archers in and on each gatehouse who are still at their places, and of each gate the squad of those who went down last.</summary>
        private readonly List<(DuelistBrain man, int gate)> _inTheGatehouses = new List<(DuelistBrain man, int gate)>();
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
                _inTheGatehouses.Add((man, gate));
                if (++_made % PerFrame == 0)
                {
                    yield return null;
                }
            }

            foreach (float gap in ArchersGaps)
            {
                for (int flank = 0; flank < Escalade.Flanks && count > 0; flank++)
                {
                    count -= PostOnTheWall(squad, Colosseum.BesideGate(gate, flank, gap), true) != null ? 1 : 0;
                }
            }

            yield return null;
        }

        /// <summary>Whoever in a gatehouse has nobody left to shoot at leaves it for those in the city, and does not come back.</summary>
        private void SendTheArchers()
        {
            for (int i = _inTheGatehouses.Count - 1; i >= 0; i--)
            {
                (DuelistBrain man, int gate) = _inTheGatehouses[i];
                if (man == null || man.Self.IsDead)
                {
                    _inTheGatehouses.RemoveAt(i);
                    continue;
                }

                if (!man.AtStation || man.SeesNobodyFor < AttacksAfter || _horde.Near(_held[gate].Place, InTheStreets, inside: true) == 0)
                {
                    continue;
                }

                _inTheGatehouses.RemoveAt(i);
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
            }
        }
    }
}
