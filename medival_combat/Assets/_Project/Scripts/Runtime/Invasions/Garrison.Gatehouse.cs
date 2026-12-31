using System.Collections;
using System.Collections.Generic;
using MedievalCombat.AI;
using MedievalCombat.Arena;
using UnityEngine;

namespace MedievalCombat.Invasions
{
    /// <summary>
    /// The archers of a gate. They fill the windows of the chamber over it first, then the battlements on its roof, and
    /// only those who are left stand on the wall beside it. Once the enemy is in the city, whoever in the gatehouse sees
    /// nobody any more goes over to the side of the town and shoots from there.
    /// </summary>
    public sealed partial class Garrison
    {
        private const int ArchersOfABroadGate = 15, ArchersOfANarrowGate = 13;
        /// <summary>With nobody to shoot at for so long he looks on the other side (s): on that of the town only if one of them is in the city so near to the gate (m).</summary>
        private const float LooksAcross = 5f, InTheStreets = 60f;

        /// <summary>An archer who has a place on either side of a gatehouse.</summary>
        private sealed class Watch
        {
            public DuelistBrain Man;
            public int Gate;
            public Vector3 Country, Town, Outward;
            public bool LooksIn;
            public float Since;
        }

        private readonly List<Watch> _watches = new List<Watch>();

        private IEnumerator PostTheArchers(int gate, Squad squad, int count)
        {
            List<Colosseum.Lookout> places = Colosseum.InTheGatehouse(gate);
            places.AddRange(Colosseum.OnTheGatehouse(gate));
            for (int i = 0; i < places.Count && count > 0; i++)
            {
                DuelistBrain man = PostOnTheWall(squad, places[i].Country, true);
                if (man == null)
                {
                    continue;
                }

                count--;
                if (places[i].Town is { } town && _levy.Ground.TryPlace(town.at, false, out Vector3 stand, 0.8f))
                {
                    _watches.Add(new Watch { Man = man, Gate = gate, Country = man.Station.Place, Town = stand, Outward = places[i].Country.facing });
                }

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

        private void TurnTheArchers()
        {
            _watches.RemoveAll(w => w.Man == null || w.Man.Self.IsDead);
            foreach (Watch one in _watches)
            {
                if (!one.Man.AtStation || one.Man.SeesNobodyFor < LooksAcross || Time.time < one.Since + LooksAcross
                    || (!one.LooksIn && _horde.Near(_held[one.Gate].Place, InTheStreets, inside: true) == 0))
                {
                    continue;
                }

                (one.LooksIn, one.Since) = (!one.LooksIn, Time.time);
                one.Man.Hold(new Station { Place = one.LooksIn ? one.Town : one.Country, Facing = one.LooksIn ? -one.Outward : one.Outward, Leash = WallLeash, Rooted = true });
            }
        }
    }
}
