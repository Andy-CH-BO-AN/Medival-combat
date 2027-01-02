using System;
using System.Collections.Generic;
using UnityEngine;

namespace MedievalCombat.Jobs
{
    /// <summary>
    /// The way a cart takes, as a line with a length. A way that has been found for a man hugs every corner; a cart is
    /// broad, so this one keeps to the middle where it is narrow, goes round its corners in a bend, and up and down with the land.
    /// </summary>
    public sealed class CartWay
    {
        /// <summary>It is looked at so often along its length, and so far to either side (m).</summary>
        private const float Step = 2f, Looks = 3.5f;
        /// <summary>So often every place is moved half way to where its neighbours are.</summary>
        private const int Bends = 3;
        /// <summary>So often somebody looks to both sides between one place and the next.</summary>
        private const int Probes = 3;

        private readonly List<Vector3> _points = new List<Vector3>();
        private readonly List<float> _far = new List<float>();

        public float Length => _far[_far.Count - 1];

        /// <param name="corners">Two at least.</param>
        /// <param name="clear">How far one gets from here that way, and no further than so far (m); null: it is open everywhere.</param>
        /// <param name="ground">How high the ground lies here, on the floor nearest to this height; null: it is even from corner to corner.</param>
        public CartWay(IReadOnlyList<Vector3> corners, Func<Vector3, Vector3, float, float> clear = null, Func<Vector3, float> ground = null)
        {
            if (corners.Count < 2)
            {
                throw new ArgumentException("a way has two ends", nameof(corners));
            }

            for (int i = 1; i < corners.Count; i++)
            {
                float leg = Vector3.Distance(corners[i - 1], corners[i]);
                int steps = Mathf.Max(1, Mathf.CeilToInt(leg / Step));
                for (int s = 0; s < steps; s++)
                {
                    _points.Add(Vector3.Lerp(corners[i - 1], corners[i], s / (float)steps));
                }
            }

            _points.Add(corners[corners.Count - 1]);
            LieOn(ground);
            for (int round = 0; round < (clear != null ? 2 : 1); round++) // a bend cuts its corner: back to the middle once more
            {
                if (clear != null)
                {
                    KeepToTheMiddle(clear);
                    LieOn(ground);
                }

                Bend();
                LieOn(ground);
            }

            _far.Add(0f);
            for (int i = 1; i < _points.Count; i++)
            {
                _far.Add(_far[i - 1] + Flat(_points[i] - _points[i - 1]).magnitude);
            }
        }

        private void Bend()
        {
            for (int b = 0; b < Bends; b++)
            {
                Vector3 before = _points[0];
                for (int i = 1; i < _points.Count - 1; i++)
                {
                    Vector3 at = _points[i];
                    _points[i] = at * 0.5f + (before + _points[i + 1]) * 0.25f;
                    before = at;
                }
            }
        }

        /// <summary>
        /// Between two corners of the way found the land rises and falls, and nobody has said so. Each place is looked for from
        /// the height of the one before it, so that it leads through under a gate and not over it.
        /// </summary>
        private void LieOn(Func<Vector3, float> ground)
        {
            if (ground == null)
            {
                return;
            }

            for (int i = 1; i < _points.Count; i++)
            {
                Vector3 at = _points[i];
                at.y = _points[i - 1].y;
                at.y = ground(at);
                _points[i] = at;
            }
        }

        private void KeepToTheMiddle(Func<Vector3, Vector3, float, float> clear)
        {
            var moved = new List<Vector3>(_points);
            for (int i = 1; i < _points.Count - 1; i++)
            {
                Vector3 right = Right(Flat(_points[i + 1] - _points[i - 1]));
                float onRight = Looks, onLeft = Looks;
                for (int p = -Probes; p <= Probes; p++) // a post between two places stands in the way as well
                {
                    Vector3 from = Vector3.Lerp(_points[i], _points[i + (p < 0 ? -1 : 1)], Mathf.Abs(p) / (Probes + 1f));
                    onRight = Mathf.Min(onRight, clear(from, right, Looks));
                    onLeft = Mathf.Min(onLeft, clear(from, -right, Looks));
                }

                moved[i] = _points[i] + right * ((onRight - onLeft) * 0.5f);
            }

            _points.Clear();
            _points.AddRange(moved);
        }

        /// <summary>The place so many metres along it; before its beginning and behind its end it goes straight on.</summary>
        public Vector3 At(float far)
        {
            int i = Leg(far);
            Vector3 from = _points[i - 1], to = _points[i];
            float leg = _far[i] - _far[i - 1];
            return leg > 0f ? Vector3.LerpUnclamped(from, to, (far - _far[i - 1]) / leg) : from;
        }

        /// <summary>Which way it goes there, level.</summary>
        public Vector3 Ahead(float far)
        {
            int i = Leg(far);
            Vector3 way = Flat(_points[i] - _points[i - 1]);
            return way.sqrMagnitude > 0f ? way.normalized : Vector3.forward;
        }

        public static Vector3 Right(Vector3 way) => Vector3.Cross(Vector3.up, way).normalized;

        /// <summary>The number of the point this leg ends at.</summary>
        private int Leg(float far)
        {
            int low = 1, high = _far.Count - 1;
            while (low < high)
            {
                int middle = (low + high) / 2;
                if (_far[middle] < far)
                {
                    low = middle + 1;
                }
                else
                {
                    high = middle;
                }
            }

            return low;
        }

        private static Vector3 Flat(Vector3 v) => new Vector3(v.x, 0f, v.z);
    }
}
