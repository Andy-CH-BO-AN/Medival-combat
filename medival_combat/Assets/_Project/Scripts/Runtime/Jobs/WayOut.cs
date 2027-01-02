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
    internal sealed class WayOut : LaneRide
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

        /// <summary>A point for every metre, and the one where the turn begins.</summary>
        private static List<Vector3> _line;
        private static int _corner;

        /// <param name="aside">How far to the right of the middle he rides (m).</param>
        public WayOut(float aside) : base(Line, aside)
        {
        }

        private static List<Vector3> Line
        {
            get
            {
                Lay();
                return _line;
            }
        }

        /// <summary>Where the man stands who is so far behind the turn, and which way he looks.</summary>
        public static (Vector3 at, Vector3 facing) Behind(float metres, float aside)
        {
            Lay();
            int at = Mathf.Clamp(_corner - Mathf.RoundToInt(metres), 0, _corner);
            return (_line[at] + RightAt(_line, at) * aside, WayAt(_line, at));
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
