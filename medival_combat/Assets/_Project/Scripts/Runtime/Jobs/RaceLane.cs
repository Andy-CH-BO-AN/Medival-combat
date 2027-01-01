using System;
using System.Collections.Generic;
using UnityEngine;

namespace MedievalCombat.Jobs
{
    /// <summary>
    /// The road a race keeps to itself: what of the ground is closed to everybody else, and where the soldiers stand who
    /// line it on both sides, from the square to a little way outside the gate. It is as broad as there is room for, up to
    /// <see cref="Broad"/>; where it gets too narrow, as in a gate, nobody stands beside it. Only numbers: who stands there is up to <see cref="Cordon"/>.
    /// </summary>
    public sealed class RaceLane
    {
        /// <summary>From one line of soldiers to the other (m), and how little of that still leaves room for the race between two of them.</summary>
        public const float Broad = 7.4f, Narrowest = 4.5f;
        /// <summary>Nobody stands nearer than this to the way itself: where it goes along a wall, the wall is on that side (m).</summary>
        private const float FromTheWay = 2f;
        /// <summary>From one soldier to the next, on the inside of a bend at least so much, and they go on so far outside the gate (m).</summary>
        private const float Apart = 3.5f, Least = 2f, Outside = 14f;
        /// <summary>A way that comes no nearer to a gate than this does not go through it; and so near to the gate nobody lines it, before, in and behind (m).</summary>
        private const float ThroughIt = 8f, InTheGate = 4f;
        /// <summary>People who watch stand so far behind the soldiers (m).</summary>
        private const float Behind = 1.5f;
        /// <summary>The ground is kept in squares this large, looked at this often on the way, and is closed up to so far from the soldiers (m).</summary>
        private const float Square = 0.5f, Grain = 0.35f, FromTheLine = 0.9f;
        /// <summary>Somebody so much higher or lower is on another floor: on a gate, or under it (m).</summary>
        private const float OneFloor = 2.5f;

        /// <summary>A place to stand, and the way he looks: across the road.</summary>
        public readonly struct Spot
        {
            public readonly Vector3 At, Facing;

            public Spot(Vector3 at, Vector3 facing) => (At, Facing) = (at, facing);
        }

        private readonly Dictionary<Vector2Int, float> _closed = new Dictionary<Vector2Int, float>();
        private readonly List<Spot> _line = new List<Spot>(), _watchers = new List<Spot>(), _wanted = new List<Spot>(), _wantedBehind = new List<Spot>();
        private readonly List<Vector3> _ends = new List<Vector3>();
        /// <summary>How far one gets from here that way, at most so far (m).</summary>
        private readonly Func<Vector3, Vector3, float, float> _clear;
        /// <summary>How high the ground lies there, on the floor nearest to this height.</summary>
        private readonly Func<Vector3, float> _ground;

        public RaceLane(Func<Vector3, Vector3, float, float> clear, Func<Vector3, float> ground) => (_clear, _ground) = (clear, ground);

        /// <summary>Where the soldiers stand, and where there is room behind them for people to watch; once <see cref="LineUp"/> has been called.</summary>
        public IReadOnlyList<Spot> Line => _line;
        public IReadOnlyList<Spot> Watchers => _watchers;
        /// <summary>The last of the road that is lined, outside each gate.</summary>
        public IReadOnlyList<Vector3> Ends => _ends;

        /// <summary>This spot belongs to the race.</summary>
        /// <param name="beside">Or one so far beside it (m).</param>
        public bool IsClosed(Vector3 at, float beside = 0f) => Holds(at, beside, OneFloor);

        /// <summary>The same for a way known only from above: no matter how high it lies.</summary>
        public bool IsCrossed(Vector3 at, float beside) => Holds(at, beside, float.PositiveInfinity);

        private bool Holds(Vector3 at, float beside, float within)
        {
            if (Holds(at.x, at.y, at.z, within))
            {
                return true;
            }

            for (int i = 0; beside > 0f && i < 8; i++)
            {
                float a = i * Mathf.PI / 4f;
                if (Holds(at.x + Mathf.Cos(a) * beside, at.y, at.z + Mathf.Sin(a) * beside, within))
                {
                    return true;
                }
            }

            return false;
        }

        private bool Holds(float x, float y, float z, float within) => _closed.TryGetValue(SquareOf(x, z), out float high) && Mathf.Abs(high - y) < within;

        private static Vector2Int SquareOf(float x, float z) => new Vector2Int((int)Mathf.Floor(x / Square), (int)Mathf.Floor(z / Square));

        private void Close(Vector3 at) => _closed[SquareOf(at.x, at.z)] = at.y;

        /// <summary>Closes the ground round a place.</summary>
        public void CloseRound(Vector3 middle, float radius)
        {
            for (float x = -radius; x <= radius; x += Square)
            {
                for (float z = -radius; z <= radius; z += Square)
                {
                    if (x * x + z * z <= radius * radius)
                    {
                        Close(middle + new Vector3(x, 0f, z));
                    }
                }
            }
        }

        /// <summary>Closes a way across the country. Nobody lines it.</summary>
        public void Close(IReadOnlyList<Vector3> way) => Close(Steps(way), 0, lined: false);

        /// <summary>Closes the way from the square out through one of these gates, and has it lined as far as a little way outside. False: it goes through none of them.</summary>
        public bool CloseThrough(IReadOnlyList<Vector3> way, IReadOnlyList<Vector2> gates)
        {
            List<Vector3> steps = Steps(way);
            float least = ThroughIt * ThroughIt;
            int gate = -1;
            for (int i = 0; i < steps.Count; i++)
            {
                foreach (Vector2 one in gates)
                {
                    float x = steps[i].x - one.x, z = steps[i].z - one.y;
                    if (x * x + z * z < least)
                    {
                        (least, gate) = (x * x + z * z, i);
                    }
                }
            }

            if (gate < 0)
            {
                Close(steps, 0, lined: false);
                return false;
            }

            int end = Mathf.Min(steps.Count - 1, gate + Mathf.RoundToInt(Outside / Grain));
            _ends.Add(steps[end]);
            Close(steps, 0, lined: true, end, steps[gate]);
            Close(steps, end, lined: false);
            return true;
        }

        /// <summary>
        /// Corner by corner, and now step by step, up and down with the ground: a way has corners only where it turns, and between
        /// two of them a straight line goes through the hills. Each step asks from the height of the last, so it keeps to its floor.
        /// </summary>
        private List<Vector3> Steps(IReadOnlyList<Vector3> way)
        {
            var steps = new List<Vector3>();
            for (int i = 1; i < way.Count; i++)
            {
                int pieces = Mathf.Max(1, (int)(Vector3.Distance(way[i - 1], way[i]) / Grain));
                for (int k = 0; k < pieces; k++)
                {
                    Vector3 at = Vector3.Lerp(way[i - 1], way[i], (float)k / pieces);
                    at.y = k == 0 ? at.y : steps[steps.Count - 1].y;
                    at.y = _ground(at);
                    steps.Add(at);
                }
            }

            if (way.Count > 0)
            {
                steps.Add(way[way.Count - 1]);
            }

            return steps;
        }

        private void Close(List<Vector3> steps, int from, bool lined, int to = int.MaxValue, Vector3 gate = default)
        {
            const int about = 6; // steps: a bend is taken as a bend, and not as a corner
            float since = Apart;
            for (int i = from; i < steps.Count && i <= to; i++)
            {
                Vector3 at = steps[i], way = steps[Mathf.Min(steps.Count - 1, i + about)] - steps[Mathf.Max(0, i - about)];
                way.y = 0f;
                way = way.normalized;
                var right = new Vector3(way.z, 0f, -way.x);
                since += i > from ? Vector3.Distance(steps[i - 1], at) : 0f;
                float toLeft = Broad * 0.5f, toRight = toLeft;
                if (lined)
                {
                    float far = Broad + Behind, clearLeft = _clear(at, -right, far), clearRight = _clear(at, right, far);
                    // As broad as it may be, and where a wall is near on one side so much broader on the other.
                    toLeft = Mathf.Min(clearLeft, toLeft);
                    toRight = Mathf.Min(clearRight, Broad - toLeft);
                    toLeft = Mathf.Min(clearLeft, Broad - toRight);
                    if (since >= Apart && toLeft + toRight >= Narrowest && !IsNear(at, gate, InTheGate))
                    {
                        since = 0f;
                        Want(at, -right, toLeft, clearLeft);
                        Want(at, right, toRight, clearRight);
                    }
                }

                for (float beside = -Mathf.Max(0f, toLeft - FromTheLine); beside <= Mathf.Max(0f, toRight - FromTheLine); beside += Grain)
                {
                    Close(at + right * beside);
                }
            }
        }

        private void Want(Vector3 at, Vector3 outwards, float beside, float clear)
        {
            if (beside < FromTheWay)
            {
                return;
            }

            _wanted.Add(new Spot(at + outwards * beside, -outwards));
            if (clear >= beside + Behind)
            {
                _wantedBehind.Add(new Spot(at + outwards * (beside + Behind), -outwards));
            }
        }

        /// <summary>All that belongs to the race is closed: now whoever would stand on another stretch of it, or on somebody's toes, is left out.</summary>
        public void LineUp()
        {
            Choose(_wanted, _line, Least);
            Choose(_wantedBehind, _watchers, Behind - 0.3f);
        }

        private void Choose(List<Spot> wanted, List<Spot> into, float fromTheLine)
        {
            into.Clear();
            foreach (Spot one in wanted)
            {
                if (!IsClosed(one.At) && IsFree(one.At, _line, fromTheLine) && IsFree(one.At, into, Least))
                {
                    into.Add(one);
                }
            }
        }

        private static bool IsNear(Vector3 a, Vector3 b, float within)
        {
            float x = a.x - b.x, z = a.z - b.z;
            return x * x + z * z < within * within;
        }

        private static bool IsFree(Vector3 at, List<Spot> taken, float room)
        {
            foreach (Spot other in taken)
            {
                if (IsNear(at, other.At, room))
                {
                    return false;
                }
            }

            return true;
        }

        /// <summary>
        /// Somebody on the road comes too near to one who lines it: he steps back, no further than he has to. From where he belongs. For
        /// whoever comes up behind him he stays: a step back would take him right into that one.
        /// </summary>
        public static Vector3 StepBack(Vector3 home, Vector3 facing, Vector3 from, float room)
        {
            const float most = 1f;
            float x = home.x - from.x, z = home.z - from.z, apart = Mathf.Sqrt(x * x + z * z);
            return apart >= room || x * facing.x + z * facing.z > 0f ? home : home - facing * Mathf.Min(most, room - apart);
        }
    }
}
