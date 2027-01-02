using System.Collections.Generic;
using MedievalCombat.AI;
using UnityEngine;

namespace MedievalCombat.Jobs
{
    /// <summary>
    /// One rider of many on a line that has been laid for him and is known to be clear, one behind the other. He stands on it
    /// until he is given a <see cref="Errand.Pace"/>, keeps his distance to the one before him, and goes round the player.
    /// </summary>
    internal class LaneRide : Errand
    {
        /// <summary>He makes for a point of it so far ahead (m), and looks no further along it for where he is.</summary>
        private const int LooksAhead = 6, LooksFor = 12;
        /// <summary>So far before him he begins to go round the player, and leaves so much room between them, from middle to middle (m).</summary>
        private const float SeesHim = 14f, Berth = 2f;
        /// <summary>This near to its end he makes for his very place, if he is to stand there (m).</summary>
        private const int Stops = 10;

        private readonly IReadOnlyList<Vector3> _line;
        private readonly float _aside;
        private int _at = -1;

        /// <param name="line">A point for every metre.</param>
        /// <param name="aside">How far to the right of it he rides (m).</param>
        public LaneRide(IReadOnlyList<Vector3> line, float aside = 0f)
        {
            (_line, _aside) = (line, aside);
            Before = Place = line[line.Count - 1];
            Winds = PushesOn = true;
        }

        /// <summary>How far he still has to go (m).</summary>
        public int Left => _line.Count - 1 - Mathf.Max(0, _at);

        /// <summary>A line through these corners, a point for every metre, each corner rounded so far before and behind it (m).</summary>
        public static List<Vector3> Lay(IReadOnlyList<Vector3> corners, float turn)
        {
            var bends = new List<Vector3> { corners[0] };
            for (int i = 1; i < corners.Count - 1; i++)
            {
                Vector3 back = corners[i - 1] - corners[i], on = corners[i + 1] - corners[i];
                Vector3 from = corners[i] + back.normalized * Mathf.Min(turn, back.magnitude * 0.5f), to = corners[i] + on.normalized * Mathf.Min(turn, on.magnitude * 0.5f);
                const int pieces = 8;
                for (int k = 0; k <= pieces; k++)
                {
                    float t = (float)k / pieces;
                    bends.Add(Vector3.Lerp(Vector3.Lerp(from, corners[i], t), Vector3.Lerp(corners[i], to, t), t));
                }
            }

            bends.Add(corners[corners.Count - 1]);
            var line = new List<Vector3> { bends[0] };
            float left = 1f;
            for (int i = 1; i < bends.Count; i++)
            {
                Vector3 from = bends[i - 1];
                float length = Vector3.Distance(from, bends[i]), at = 0f;
                for (; length - at >= left; left = 1f)
                {
                    at += left;
                    line.Add(Vector3.Lerp(from, bends[i], at / length));
                }

                left -= length - at;
            }

            if (Vector3.Distance(line[line.Count - 1], bends[bends.Count - 1]) > 0.01f)
            {
                line.Add(bends[bends.Count - 1]);
            }

            return line;
        }

        public override bool TryLead(Vector3 at, out Vector3 next)
        {
            int from = Mathf.Max(0, _at), to = _at < 0 ? _line.Count : Mathf.Min(_line.Count, _at + LooksFor);
            float least = float.PositiveInfinity;
            for (int i = from; i < to; i++)
            {
                float far = new Vector2(_line[i].x - at.x, _line[i].z - at.z).sqrMagnitude;
                if (far < least)
                {
                    (least, _at) = (far, i);
                }
            }

            if (Pace > 0f && Facing != Vector3.zero && Left < Stops)
            {
                next = Place;
                return false;
            }

            int ahead = Mathf.Min(_at + LooksAhead, _line.Count - 1);
            next = _line[ahead] + RightAt(_line, ahead) * _aside;
            if (PassesBy != null)
            {
                next = RoundHim(at, next, RightAt(_line, _at));
            }

            next.y = at.y;
            return true;
        }

        /// <summary>The player stands in the lane: a little to the side of him, if there is room.</summary>
        private Vector3 RoundHim(Vector3 at, Vector3 next, Vector3 right)
        {
            Vector3 way = Vector3.Cross(right, Vector3.up), him = PassesBy.transform.position - at;
            float ahead = Vector3.Dot(him, way), aside = Vector3.Dot(PassesBy.transform.position - _line[_at], right);
            if (ahead < -SeesHim * 0.25f || ahead > SeesHim || Mathf.Abs(aside - _aside) > Berth)
            {
                return next;
            }

            Vector3 round = next + right * (aside + Mathf.Sign(_aside - aside) * Berth - _aside);
            return NavGround.Current == null || NavGround.Current.IsStraight(at, round, true, out _) ? round : next;
        }

        protected static Vector3 WayAt(IReadOnlyList<Vector3> line, int i)
        {
            Vector3 way = line[Mathf.Min(i + 1, line.Count - 1)] - line[Mathf.Max(i - 1, 0)];
            way.y = 0f;
            return way.normalized;
        }

        protected static Vector3 RightAt(IReadOnlyList<Vector3> line, int i) => Vector3.Cross(Vector3.up, WayAt(line, i));
    }
}
