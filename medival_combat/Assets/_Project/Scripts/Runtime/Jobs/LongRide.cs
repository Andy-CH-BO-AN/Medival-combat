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
        /// <summary>This near to where he is to stand he makes for his very place, and comes to a stop there (m).</summary>
        private const float Stops = 40f;
        /// <summary>He has been at a corner this near to it, and then makes for the next (m).</summary>
        private const float IsAtIt = 9f;

        private readonly IReadOnlyList<Vector3> _corners;
        private readonly float _aside;
        private int _next;
        /// <summary>He looks again so often whether the next corner lies free before him (s); if not, this is his own way to it.</summary>
        private const float LooksEvery = 0.3f, IsAtHis = 6f;
        /// <summary>Many find the same way round the same tent: each passes its corner so much further out than the next man, in so many lanes (m).</summary>
        private const float LaneRound = 1.8f;
        private const int LanesRound = 6;
        private readonly float _out;
        private readonly List<Vector3> _his = new List<Vector3>();
        private float _looksAt, _off;

        /// <param name="corners">The last is his squad's place.</param>
        /// <param name="aside">How far to the right of them he rides (m).</param>
        /// <param name="rank">The how many-th of his squad he is.</param>
        public LongRide(IReadOnlyList<Vector3> corners, float aside, int rank)
        {
            _out = rank % LanesRound * LaneRound;
            (_corners, _aside) = (corners, aside);
            Before = Place = corners[corners.Count - 1];
            _off = aside;
            Winds = true; // behind a corner stands what the way goes round
        }

        public override bool TryLead(Vector3 at, out Vector3 next)
        {
            while (_next < _corners.Count - 1 && (Flat(_corners[_next] - at).magnitude < IsAtIt || IsPast(at)))
            {
                _next++;
                _looksAt = 0f;
                _his.Clear();
            }

            bool stands = Facing != Vector3.zero && _next == _corners.Count - 1;
            if (stands && Flat(Place - at).magnitude < Stops)
            {
                next = Place;
                return false;
            }

            Vector3 way = Flat(_corners[_next] - (_next > 0 ? _corners[_next - 1] : at)).normalized;
            Vector3 aside = Vector3.Cross(Vector3.up, way);
            if (Time.time >= _looksAt)
            {
                _looksAt = Time.time + LooksEvery;
                LookAhead(at, stands ? Vector3.zero : aside);
            }

            while (_his.Count > 1 && Flat(_his[0] - at).magnitude < IsAtHis)
            {
                _his.RemoveAt(0);
            }

            next = _his.Count > 0 ? _his[0] : _corners[_next] + (stands ? Vector3.zero : aside * _off);
            next.y = at.y;
            return true;
        }

        /// <summary>The corners are those of his squad's middle. From where he is a tent or a tree may stand before them: then he goes round it by himself.</summary>
        private void LookAhead(Vector3 at, Vector3 aside)
        {
            NavGround ground = NavGround.Current;
            _off = _aside;
            if (ground == null || ground.IsStraight(at, _corners[_next] + aside * _aside, true, out _))
            {
                _his.Clear();
                return;
            }

            _off = 0f;
            if (ground.IsStraight(at, _corners[_next], true, out _))
            {
                _his.Clear();
            }
            else
            {
                // He need not touch a corner, only get past it.
                while (_his.Count > 1 && ground.IsStraight(at, _his[1], true, out _))
                {
                    _his.RemoveAt(0);
                }

                if (_his.Count == 0 || !ground.IsStraight(at, _his[0], true, out _))
                {
                    ground.TryFindWay(at, _corners[_next], true, _his);
                    PassFurtherOut(at, ground);
                }
            }
        }

        private void PassFurtherOut(Vector3 at, NavGround ground)
        {
            Vector3 before = at;
            for (int i = 0; i < _his.Count - 1; i++)
            {
                Vector3 corner = _his[i], away = Flat(corner - before).normalized - Flat(_his[i + 1] - corner).normalized; // what he goes round lies on the other side
                before = corner;
                if (away.sqrMagnitude > 0.01f && ground.IsStraight(corner, corner + away.normalized * _out, true, out _))
                {
                    _his[i] = corner + away.normalized * _out;
                }
            }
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
