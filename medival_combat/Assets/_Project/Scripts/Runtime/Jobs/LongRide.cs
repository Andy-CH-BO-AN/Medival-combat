using System.Collections.Generic;
using MedievalCombat.AI;
using UnityEngine;

namespace MedievalCombat.Jobs
{
    /// <summary>
    /// One rider on a long way over land, to a camp or back to the gate, along corners that have been worked out once for his
    /// squad. In ranks he would make for a place beside a point that waits, turns and jumps back: whenever it came to lie
    /// behind him his horse had to go round in a circle. Like this each rides straight on behind the one before him.
    /// </summary>
    internal sealed class LongRide : Errand
    {
        /// <summary>He has been at a corner this near to it, and then makes for the next (m).</summary>
        private const float IsAtIt = 9f;

        private readonly IReadOnlyList<Vector3> _corners;
        private readonly float _aside;
        private int _next;

        /// <param name="corners">The last is his squad's place.</param>
        /// <param name="aside">How far to the right of them he rides (m).</param>
        public LongRide(IReadOnlyList<Vector3> corners, float aside)
        {
            (_corners, _aside) = (corners, aside);
            Before = Place = corners[corners.Count - 1];
        }

        public override bool TryLead(Vector3 at, out Vector3 next)
        {
            while (_next < _corners.Count - 1 && (Flat(_corners[_next] - at).magnitude < IsAtIt || IsPast(at)))
            {
                _next++;
            }

            Vector3 way = Flat(_corners[_next] - (_next > 0 ? _corners[_next - 1] : at)).normalized;
            next = _corners[_next] + Vector3.Cross(Vector3.up, way) * _aside;
            next.y = at.y;
            return true;
        }

        /// <summary>He has cut the corner, or set out from beyond it.</summary>
        private bool IsPast(Vector3 at)
        {
            Vector3 on = Flat(_corners[_next + 1] - _corners[_next]), off = Flat(at - _corners[_next]);
            return Vector3.Dot(off, on.normalized) > 0f
                && (off.magnitude < IsAtIt * 3f || (NavGround.Current != null && NavGround.Current.IsStraight(at, _corners[_next + 1], true, out _)));
        }

        private static Vector3 Flat(Vector3 v) => new Vector3(v.x, 0f, v.z);
    }
}
