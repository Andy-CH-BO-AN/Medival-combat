using System.Collections.Generic;
using MedievalCombat.AI;
using MedievalCombat.Arena;
using MedievalCombat.Combat;
using UnityEngine;

namespace MedievalCombat.Jobs
{
    /// <summary>
    /// The ways that patrols, people in the street and carts always go here. They go straight from point to point
    /// and do not look what is put there later, so nothing may be.
    /// </summary>
    public sealed class Rounds
    {
        /// <summary>So much stays free beside the line (m).</summary>
        private const float OnFoot = 0.9f, OnWheelsOrHorse = 1.4f;
        /// <summary>A way that much higher or lower is another one: along the top of a wall.</summary>
        private const float SameLevel = 3f;

        private readonly List<(Vector3 from, Vector3 to, float free)> _legs = new List<(Vector3, Vector3, float)>();

        /// <summary>All there are now.</summary>
        public static Rounds Here()
        {
            var rounds = new Rounds();
            foreach (TownPatrol patrol in Object.FindObjectsByType<TownPatrol>())
            {
                if (patrol.IsPatrolling)
                {
                    bool rides = patrol.TryGetComponent(out MeleeCombatant man) && man.Ride != null;
                    rounds.Add(patrol.Waypoints, patrol.IsLoop, rides);
                }
            }

            // Also while nobody sees them: they are switched off then.
            foreach (RomanStreetFolk folk in Object.FindObjectsByType<RomanStreetFolk>(FindObjectsInactive.Include))
            {
                foreach (RomanStreetFolk.Route route in folk.OnFoot)
                {
                    rounds.Add(route.Points, false, false);
                }

                foreach (RomanStreetFolk.Route route in folk.Driven)
                {
                    rounds.Add(route.Points, false, true);
                }
            }

            return rounds;
        }

        public void Add(IReadOnlyList<Vector3> points, bool isLoop, bool wide)
        {
            for (int i = 0; i < points.Count - (isLoop ? 0 : 1); i++)
            {
                _legs.Add((points[i], points[(i + 1) % points.Count], wide ? OnWheelsOrHorse : OnFoot));
            }
        }

        /// <summary>One of them goes over this piece of ground, or too close by.</summary>
        /// <param name="half">Half its width (X) and depth (Z).</param>
        public bool Cross(Vector3 at, Quaternion turn, Vector3 half)
        {
            Quaternion back = Quaternion.Inverse(turn);
            foreach ((Vector3 from, Vector3 to, float free) in _legs)
            {
                Vector3 a = back * (from - at), way = back * (to - at) - a;
                float enters = 0f, leaves = 1f;
                if (Clip(a.x, way.x, half.x + free, ref enters, ref leaves) && Clip(a.z, way.z, half.z + free, ref enters, ref leaves)
                    && Clip(a.y, way.y, SameLevel, ref enters, ref leaves))
                {
                    return true;
                }
            }

            return false;
        }

        /// <summary>Leaves of the line only what lies within ±<paramref name="half"/>; false when that is nothing.</summary>
        private static bool Clip(float start, float way, float half, ref float enters, ref float leaves)
        {
            if (Mathf.Abs(way) < 1e-5f)
            {
                return Mathf.Abs(start) <= half;
            }

            float one = (-half - start) / way, other = (half - start) / way;
            enters = Mathf.Max(enters, Mathf.Min(one, other));
            leaves = Mathf.Min(leaves, Mathf.Max(one, other));
            return enters <= leaves;
        }
    }
}
