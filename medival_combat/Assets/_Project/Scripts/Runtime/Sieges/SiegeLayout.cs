using System.Collections.Generic;
using MedievalCombat.Arena;
using UnityEngine;

namespace MedievalCombat.Sieges
{
    /// <summary>One place where the fortress is stormed: a gate, or a breach where ladders go up.</summary>
    public readonly struct Assault
    {
        public readonly int Side;
        public readonly float Along;
        /// <summary>Its number in <see cref="FortressLayout.Gates"/>; -1: ladders.</summary>
        public readonly int Gate;

        public Assault(int side, float along, int gate) => (Side, Along, Gate) = (side, along, gate);

        public bool IsGate => Gate >= 0;

        /// <summary>This far out from the wall there, and this far to the side.</summary>
        public Vector3 At(float outwards, float aside = 0f) => FortressLayout.Sides[Side].At(Along + aside, outwards);
        public Vector3 Outwards => FortressLayout.Sides[Side].Rotation * Vector3.forward;
    }

    /// <summary>Where a siege of the fortress is fought, and where both sides stand when it begins.</summary>
    public static class SiegeLayout
    {
        /// <summary>In the order in which they are taken on: a small army storms only the main gate.</summary>
        private static readonly Assault[] InOrder =
        {
            new Assault(FortressLayout.MainGate.Side, FortressLayout.MainGate.Along, 0),
            new Assault(FortressLayout.Breaches[0].Side, FortressLayout.Breaches[0].Along, -1),
            new Assault(FortressLayout.EastGate.Side, FortressLayout.EastGate.Along, 1),
            new Assault(FortressLayout.Breaches[1].Side, FortressLayout.Breaches[1].Along, -1),
        };
        private static readonly int[] MenFor = { 0, 25, 60, 100 };

        /// <summary>The front of the first engine at each place, that of the ram and of the ladders behind it, and the first squad (m from the wall).</summary>
        public const float FirstEngine = 30f, SecondEngine = 39f, Ladders = 43.5f, FirstSquad = 53f;
        /// <summary>From one squad to the one behind it and to the one beside it (m).</summary>
        private const float SquadDeep = 6.5f, SquadWide = 9.2f;
        /// <summary>The attackers' archers stand between this and that far from the wall (m): beyond the stakes, near enough to see over the wall.</summary>
        public const float ArchersFrom = 17f, ArchersTo = 22f;

        /// <summary>The squads that go before the others under their shields come so near to the wall, behind the archers (m), and stand so far to the side of the engines' way.</summary>
        public const float ShellsTo = 26f, ShellsAside = 6.5f;
        /// <summary>They keep so far behind the last of the engines (m).</summary>
        public const float BehindEngines = 4f;

        /// <summary>The places an army of this size storms.</summary>
        public static List<Assault> Of(int attackers)
        {
            var taken = new List<Assault>();
            for (int i = 0; i < InOrder.Length; i++)
            {
                if (attackers >= MenFor[i])
                {
                    taken.Add(InOrder[i]);
                }
            }

            return taken;
        }

        /// <summary>The middle of a squad's front rank before the siege, and the way it looks.</summary>
        public static (Vector3 at, Vector3 facing) Front(bool attacking, int squad, int attackers)
        {
            List<Assault> places = Of(attackers);
            Assault place = places[squad % places.Count];
            int here = squad / places.Count;
            if (attacking)
            {
                // Beside each other all along that side of the wall, those for the ladders on the outside of those for the gate.
                float aside = (here % 2 == 0 ? -0.5f : 0.5f) * SquadWide;
                if (!place.IsGate)
                {
                    aside = (here % 2 == 0 ? 4.2f : 13.6f) * Mathf.Sign(place.Along - FortressLayout.Gates[0].Along);
                }

                return (place.At(FirstSquad + here / 2 * SquadDeep, aside), -place.Outwards);
            }

            // To either side behind the gates, a throw away from the doors. Behind the east gate stay south of the paddock and stable.
            if (IsBehindAGate(squad, attackers))
            {
                return place.Gate == 1
                    ? (place.At(here == 0 ? -16f : -14f, here == 0 ? 1.5f : 9f), place.Outwards)
                    : (place.At(-14f, here == 0 ? -7f : 7f), place.Outwards);
            }

            return (place.Outwards * (2f - here * 3f) + Vector3.right * (squad % places.Count * 2.5f), place.Outwards);
        }

        /// <summary>This squad of the defenders on foot stands behind a gate that will be stormed.</summary>
        public static bool IsBehindAGate(int squad, int attackers)
        {
            List<Assault> places = Of(attackers);
            return squad / places.Count < 2 && places[squad % places.Count].IsGate;
        }

        /// <summary>
        /// Where one of the knights at the main gate stands: in two staggered ranks directly across the gateway
        /// behind the gatehouse so no gap is left in the middle.
        /// </summary>
        public static (Vector3 at, Vector3 facing) KeepGuard(int number)
        {
            const float apart = 1.1f;
            Assault gate = InOrder[0];
            int pair = number / 2, slot = pair / 2;
            bool front = IsInFrontRank(number);
            float aside;
            if (front)
            {
                int inRank = slot * 2 + number % 2;
                aside = (inRank + 1) / 2 * apart * (inRank % 2 == 1 ? -1f : 1f);
            }
            else
            {
                aside = (slot + 0.5f) * apart * (number % 2 == 0 ? -1f : 1f);
            }

            return (gate.At(front ? -4.2f : -5.4f, aside), gate.Outwards);
        }

        /// <summary>
        /// Where a civilian waits in the court before the battle begins: in rows between the knights and the door of
        /// the keep, so nobody has to push through the knights to get indoors.
        /// </summary>
        public static (Vector3 at, Vector3 facing) CivilianSpot(int number)
        {
            const int inRow = 13;
            const float apart = 1.1f, front = 3.3f, rowDeep = 0.95f;
            FortressLayout.Plot court = FortressLayout.Forecourt;
            int row = number / inRow, col = number % inRow;
            float aside = (col + 1) / 2 * apart * (col % 2 == 1 ? -1f : 1f);
            return (court.ToWorld(aside, 0f, front - row * rowDeep), court.Rotation * Vector3.forward);
        }

        /// <summary>Of the knights before the keep: every other pair stands nearer to the gate of the court.</summary>
        public static bool IsInFrontRank(int number) => number / 2 % 2 == 0;

        /// <summary>A place everybody of a side can walk to while the gates are shut.</summary>
        public static Vector3 Anchor(bool attacking) => attacking ? FortressLayout.MainGate.Out(FirstSquad) : Vector3.zero;

        /// <summary>The ground the engines stand on, so that nobody is drawn up there.</summary>
        public static void KeepClear(int attackers, List<Vector3> taken)
        {
            foreach (Assault place in Of(attackers))
            {
                for (float z = FirstEngine - 2f; z < FirstSquad - 2f; z += 1f)
                {
                    for (float x = -4f; x <= 4f; x += 1f)
                    {
                        Vector3 at = place.At(z, x);
                        at.y = FortressLayout.TerrainHeight(at.x, at.z);
                        taken.Add(at);
                    }
                }
            }
        }
    }
}
