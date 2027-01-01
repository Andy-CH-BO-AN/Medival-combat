using System.Collections.Generic;
using MedievalCombat.AI;
using MedievalCombat.Arena;
using UnityEngine;
using L = MedievalCombat.Arena.ColosseumLayout;

namespace MedievalCombat.Jobs
{
    /// <summary>
    /// One rider of the column on his way out of Rome, in his lane: round the plaza, through the arch, down the street and out at
    /// the gate. They stand on this line from the start, pair behind pair, so that nobody has to push in before the arch.
    /// </summary>
    internal sealed class WayOut : Errand
    {
        /// <summary>The street of the gate they leave by.</summary>
        public const int Street = 0;
        /// <summary>So far to either side of the middle each of the two lanes runs (m), both through the broad way in the middle of the arch and of the gate.</summary>
        public const float Lane = 1f;
        /// <summary>On the plaza the line goes round so far from the sand; so far before the street it begins to turn into it; and it ends outside the gate (m).</summary>
        private const float RingD = 46f, Turn = 12f, EndD = RomanCityLayout.WallD + 25f;
        /// <summary>Before the main entrance in the south it swings out so far, between the columns of the avenue and the stone posts round the plaza; all the way out so far to either side of the entrance, and none of it this far (m).</summary>
        private const float SwingsOut = 1.5f, AllOut = 14f, NotOut = 26f;
        /// <summary>It reaches so far back round the arena (m).</summary>
        private const int Back = 280;
        /// <summary>A rider makes for a point of it so far ahead (m), and looks no further along it for where he is.</summary>
        private const int LooksAhead = 6, LooksFor = 12;

        /// <summary>So far before him he begins to go round the player, and leaves so much room between them, from middle to middle (m).</summary>
        private const float SeesHim = 14f, Berth = 2f;

        /// <summary>A point for every metre, and the one where the turn begins.</summary>
        private static List<Vector3> _line;
        private static int _corner;

        private readonly float _aside;
        private int _at = -1;

        /// <param name="aside">How far to the right of the middle he rides (m).</param>
        public WayOut(float aside) => _aside = aside;

        /// <summary>Where the man stands who is so far behind the turn, and which way he looks.</summary>
        public static (Vector3 at, Vector3 facing) Behind(float metres, float aside)
        {
            Lay();
            int at = Mathf.Clamp(_corner - Mathf.RoundToInt(metres), 0, _corner);
            return (_line[at] + RightAt(at) * aside, WayAt(at));
        }

        /// <summary>This place is on their way, or so near beside it (m).</summary>
        public static bool IsOnIt(Vector3 at, float beside)
        {
            Lay();
            for (int i = 0; i < _line.Count; i += 2)
            {
                if (new Vector2(_line[i].x - at.x, _line[i].z - at.z).sqrMagnitude < beside * beside)
                {
                    return true;
                }
            }

            return false;
        }

        public override bool TryLead(Vector3 at, out Vector3 next)
        {
            Lay();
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

            int ahead = Mathf.Min(_at + LooksAhead, _line.Count - 1);
            next = _line[ahead] + RightAt(ahead) * _aside;
            if (PassesBy != null)
            {
                next = RoundHim(at, next, RightAt(_at));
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

        private static Vector3 WayAt(int i)
        {
            Vector3 way = _line[Mathf.Min(i + 1, _line.Count - 1)] - _line[Mathf.Max(i - 1, 0)];
            way.y = 0f;
            return way.normalized;
        }

        private static Vector3 RightAt(int i) => Vector3.Cross(Vector3.up, WayAt(i));

        private static void Lay()
        {
            if (_line != null)
            {
                return;
            }

            float street = RomanCityLayout.MainStreets[Street].Theta, theta = RomanCityLayout.Step(street, -Turn, RingD);
            Vector3 from = L.Point(theta, RingD), over = L.Point(street, RingD), into = L.Point(street, RingD + Turn);
            _line = new List<Vector3>();
            for (int i = 0; i < Back; i++)
            {
                Vector3 at = L.Point(theta, RingD);
                float swing = at.z < 0f ? Mathf.SmoothStep(SwingsOut, 0f, Mathf.InverseLerp(AllOut, NotOut, Mathf.Abs(at.x))) : 0f;
                _line.Add(L.Point(theta, RingD + swing));
                theta = RomanCityLayout.Step(theta, -1f, RingD);
            }

            _line.Reverse();
            _corner = _line.Count - 1;
            int steps = Mathf.RoundToInt(Turn * 1.62f); // that long is the curve
            for (int i = 1; i < steps; i++)
            {
                float t = (float)i / steps;
                _line.Add(Vector3.Lerp(Vector3.Lerp(from, over, t), Vector3.Lerp(over, into, t), t));
            }

            for (float d = RingD + Turn; d <= EndD; d += 1f)
            {
                _line.Add(L.Point(street, d));
            }
        }
    }
}
