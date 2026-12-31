using System.Collections;
using System.Collections.Generic;
using MedievalCombat.AI;
using MedievalCombat.Arena;
using MedievalCombat.Combat;
using UnityEngine;
using C = MedievalCombat.Arena.RomanCityLayout;
using L = MedievalCombat.Arena.ColosseumLayout;
using Look = MedievalCombat.Arena.RomanStreetFolk.Look;

namespace MedievalCombat.Invasions
{
    /// <summary>
    /// The reserve: soldiers and citizens with swords, who stand on the plaza all round the arena, where the picked men do not.
    /// The first gate that breaks is the affair of the picked men. Until a second one does these stay, and fight only who comes
    /// near them; then all of them run to that one, past whoever is on the way, and from then on they go for one enemy after the other.
    /// </summary>
    public sealed partial class Garrison
    {
        /// <summary>Where they stand (degrees), how many, and whether they are citizens. Not before the mouths of the tunnels.</summary>
        private static readonly (float degrees, int men, bool citizens)[] ReserveAt = { (90f, 24, false), (0f, 18, false), (180f, 18, false), (45f, 12, true), (135f, 12, true) };
        /// <summary>Their front rank is so far out from the edge of the sand: within the ring of stone posts, clear of stalls and carts; and so far apart they stand (m).</summary>
        private const float WithinThePosts = 47f, ReserveApart = 1.6f;
        /// <summary>They are at the gate when they are this near to their place behind it (m); after so long they fight where they are (s).</summary>
        private const float AtTheGate = 15f, OnTheirWay = 90f;

        private readonly List<(Squad squad, Vector3 place, Vector3 facing)> _reserve = new List<(Squad squad, Vector3 place, Vector3 facing)>();
        /// <summary>The second gate that broke, to which they have been sent, and when (s).</summary>
        private int? _reserveWentTo;
        private float _reserveWentAt;

        /// <summary>Those who wait on the plaza for a second gate to break, and where each squad stands at first.</summary>
        public IReadOnlyList<(Squad squad, Vector3 place, Vector3 facing)> ReserveMen => _reserve;

        private IEnumerator DrawUpTheReserve(List<Vector3> taken)
        {
            foreach ((float degrees, int men, bool citizens) in ReserveAt)
            {
                float theta = degrees * Mathf.Deg2Rad;
                Vector3 place = L.Point(theta, WithinThePosts), facing = L.Normal(theta);
                Squad squad = _levy.Host.Raise(Sides.First);
                (squad.KnowsTheCharge, squad.ClosedAtMost, squad.Leash) = (!citizens, ClosedAtMost, PickedLeash);
                List<Vector3> places = _levy.Places(place, facing, men, ReserveApart, taken);
                if (citizens)
                {
                    foreach (Vector3 stand in places)
                    {
                        DuelistBrain one = _citizens.Stand(Look.Man, Romans.Sword, "", squad, stand, facing, transform);
                        if (one != null)
                        {
                            _men.Add(one.Self); // no other comes for him when he falls
                        }

                        yield return null;
                    }
                }
                else
                {
                    yield return Fill(squad, places, facing, 0f);
                }

                squad.Obey(SquadOrder.Hold, place, facing);
                _reserve.Add((squad, place, facing));
            }
        }

        /// <summary>Once the picked men have gone to the first gate: to the next that is broken, whichever it is.</summary>
        private void SendTheReserve()
        {
            if (_reserveWentTo == null)
            {
                for (int gate = 0; gate < InvasionRoads.Gates; gate++)
                {
                    if (gate != _wentTo && IsBroken(gate))
                    {
                        (_reserveWentTo, _reserveWentAt) = (gate, Time.time);
                        break;
                    }
                }
            }

            if (_reserveWentTo is not int broken)
            {
                return;
            }

            Vector3 outward = L.Normal(C.MainStreets[broken].Theta);
            for (int i = 0; i < _reserve.Count; i++)
            {
                Squad squad = _reserve[i].squad;
                if (squad.Standing == 0 || _hunting.Contains(squad))
                {
                    continue;
                }

                // One behind the other in the street that leads to it.
                Vector3 place = L.Point(C.MainStreets[broken].Theta, C.WallD - ReadyFrom - i * ReadyApart);
                if (Flat(squad.Centre - place).sqrMagnitude < AtTheGate * AtTheGate || Time.time > _reserveWentAt + OnTheirWay)
                {
                    Hunt(squad);
                    continue;
                }

                squad.KnowsTheCharge = false;
                squad.OpenUp(rush: true); // told again and again, or they fall back into a walk
                if (Flat(squad.Post - place).sqrMagnitude > 1f)
                {
                    // Under orders they do not stop for the first enemy they see, who is likely to have come in by the other gate.
                    squad.Obey(SquadOrder.Hold, place, outward);
                }
            }
        }

        /// <summary>Its doors are open and the enemy is there, or he has it to himself. Not so if he has only come near it from within, or over the wall.</summary>
        private bool IsBroken(int gate) => _held[gate].Lost || (!_horde.IsShut(gate) && _horde.Near(_held[gate].Place, Near, SameFloor) >= Trouble);
    }
}
