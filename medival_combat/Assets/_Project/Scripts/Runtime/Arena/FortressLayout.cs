using UnityEngine;

namespace MedievalCombat.Arena
{
    /// <summary>
    /// The plan of the fortress: a curtain wall of eleven sides with towers at its corners and a
    /// gatehouse to the south-west and the east, a ditch all round, the keep in the north, three
    /// barracks along the western wall, and stable, smithy, stores, kitchen and training yard round
    /// an open middle.
    ///
    /// Coordinates (metres): +X east, +Z north, Y up; (0, 0, 0) is the middle of the yard.
    /// </summary>
    public static class FortressLayout
    {
        // ---- The curtain wall. How far out something is, is measured from its outer face. ----
        public const float WallTop = 4.2f;
        public const float WallThick = 1.6f;
        /// <summary>The boarded walk that widens the top of the wall inwards.</summary>
        public const float WalkWide = 1.5f;

        // ---- The ditch, measured outwards from the wall ----
        public const float DitchFrom = 3.2f, DitchTo = 11.4f, DitchDepth = 1.9f;
        public const float StakesAt = 12.4f;

        public const float TerrainHalfSize = 230f;
        public const float WalkRadius = 125f;
        /// <summary>Kept clear for a duel.</summary>
        public const float YardRadius = 10f;

        public enum Tower { None, Roofed, Square }

        public readonly struct Corner
        {
            public readonly Vector2 At;
            public readonly Tower Tower;

            public Corner(float x, float z, Tower tower = Tower.None) => (At, Tower) = (new Vector2(x, z), tower);
        }

        /// <summary>Counter-clockwise from the south, seen from above.</summary>
        public static readonly Corner[] Corners =
        {
            new Corner(6f, -42f, Tower.Roofed), new Corner(30f, -32f), new Corner(44f, -14f, Tower.Roofed), new Corner(48f, 12f, Tower.Roofed),
            new Corner(42f, 34f), new Corner(18f, 46f, Tower.Roofed), new Corner(-12f, 46f, Tower.Roofed), new Corner(-34f, 32f, Tower.Square),
            new Corner(-46f, 8f, Tower.Roofed), new Corner(-40f, -16f), new Corner(-28f, -32f, Tower.Roofed),
        };

        /// <summary>
        /// One side of the wall. In its own space it runs along X from 0 to <see cref="Length"/>, and Z
        /// points outwards; the corners cut it off on the slant.
        /// </summary>
        public readonly struct Side
        {
            public readonly Vector3 Origin;
            public readonly Quaternion Rotation;
            public readonly float Length;
            private readonly float _slantAtStart, _slantAtEnd;

            internal Side(int i)
            {
                int n = Corners.Length;
                Vector2 before = Corners[(i + n - 1) % n].At, from = Corners[i % n].At, to = Corners[(i + 1) % n].At, after = Corners[(i + 2) % n].At;
                Vector2 way = to - from;
                Length = way.magnitude;
                Origin = new Vector3(to.x, 0f, to.y);
                Rotation = Quaternion.LookRotation(new Vector3(way.y, 0f, -way.x), Vector3.up);
                _slantAtStart = Mathf.Tan(Vector2.Angle(way, after - to) * 0.5f * Mathf.Deg2Rad);
                _slantAtEnd = Mathf.Tan(Vector2.Angle(from - before, way) * 0.5f * Mathf.Deg2Rad);
            }

            /// <summary>Where the side starts and ends this far outwards from the wall's outer face.</summary>
            public float Start(float outwards) => -outwards * _slantAtStart;
            public float End(float outwards) => Length + outwards * _slantAtEnd;

            public Vector3 At(float along, float outwards, float up = 0f) => Origin + Rotation * new Vector3(along, up, outwards);
        }

        public static readonly Side[] Sides = System.Array.ConvertAll(new[] { 0, 1, 2, 3, 4, 5, 6, 7, 8, 9, 10 }, i => new Side(i));

        // ---- Gates ----

        public readonly struct Gate
        {
            public readonly int Side;
            /// <summary>Along its side of the wall.</summary>
            public readonly float Along;
            /// <summary>Half the way through, and half of each tower beside it.</summary>
            public readonly float ClearHalf, TowerHalf;
            public readonly float TowerTop, RoomTop;

            public Gate(int side, float along, float clearHalf, float towerHalf, float towerTop, float roomTop) =>
                (Side, Along, ClearHalf, TowerHalf, TowerTop, RoomTop) = (side, along, clearHalf, towerHalf, towerTop, roomTop);

            public float Reach => ClearHalf + TowerHalf * 2f;
            public Vector3 Position => Sides[Side].At(Along, 0f);
            public Quaternion Rotation => Sides[Side].Rotation;
            public Vector3 Out(float metres) => Sides[Side].At(Along, metres);
        }

        public static readonly Gate MainGate = new Gate(10, 17.8f, 2.1f, 2.3f, 9.4f, 6.9f);
        public static readonly Gate EastGate = new Gate(2, 13.2f, 1.7f, 1.95f, 7.4f, 6.2f);
        public static readonly Gate[] Gates = { MainGate, EastGate };

        /// <summary>The part of the bridge before a gate that is drawn up, measured outwards: from its hinge, between the towers, to its free end. The rest stands on piers.</summary>
        public const float DrawFrom = 2.75f, DrawTo = 6.75f;

        // ---- Where the fortress is stormed ----

        /// <summary>Where ladders go up beside each other on one stretch of wall, over a crossing laid for each of them.</summary>
        public readonly struct Breach
        {
            public readonly int Side;
            /// <summary>The middle of it, along its side of the wall.</summary>
            public readonly float Along;

            public Breach(int side, float along) => (Side, Along) = (side, along);
        }

        /// <summary>Ladders at one breach, and from one to the next (m): as wide as the crossing each is carried over.</summary>
        public const int LaddersEach = 3;
        public const float LadderApart = 2.05f;
        /// <summary>To either side of the main gate, clear of its towers and those at the corners.</summary>
        public static readonly Breach[] Breaches = { new Breach(10, 7.2f), new Breach(10, 28.4f) };
        /// <summary>As far out as engines of war are drawn up; nothing big stands on their way from there (m).</summary>
        public const float LaneFrom = 50f;

        /// <summary>How far (x, z) is beside the ways that engines of war take to the gates and the breaches, metres; negative on one.</summary>
        public static float LaneGap(float x, float z)
        {
            var p = new Vector3(x, 0f, z);
            float gap = float.PositiveInfinity;
            void Lane(Side side, float along, float half)
            {
                Vector3 local = Quaternion.Inverse(side.Rotation) * (p - side.Origin);
                if (local.z > 0f && local.z < LaneFrom)
                {
                    gap = Mathf.Min(gap, Mathf.Abs(local.x - along) - half);
                }
            }

            foreach (Gate gate in Gates)
            {
                Lane(Sides[gate.Side], gate.Along, 2.1f);
            }

            foreach (Breach breach in Breaches)
            {
                Lane(Sides[breach.Side], breach.Along, LadderApart * LaddersEach * 0.5f);
            }

            return gap;
        }

        // ---- What stands in the yard ----

        public readonly struct Plot
        {
            public readonly Vector3 Position;
            public readonly float Yaw, Width, Depth;

            public Plot(float x, float z, float yaw, float width, float depth) => (Position, Yaw, Width, Depth) = (new Vector3(x, 0f, z), yaw, width, depth);

            public Quaternion Rotation => Quaternion.Euler(0f, Yaw, 0f);
            public Vector3 ToWorld(float x, float y, float z) => Position + Rotation * new Vector3(x, y, z);

            /// <summary>Whether a point is over the plot, or within <paramref name="margin"/> of it.</summary>
            public bool Holds(Vector3 p, float margin = 0f)
            {
                Vector3 local = Quaternion.Inverse(Rotation) * (p - Position);
                return Mathf.Abs(local.x) < Width * 0.5f + margin && Mathf.Abs(local.z) < Depth * 0.5f + margin;
            }
        }

        /// <summary>The keep, its door to -Z.</summary>
        public static readonly Plot Keep = new Plot(14f, 28.5f, -5f, 20f, 16f);
        /// <summary>The walled court before the keep's door, its gate to -Z.</summary>
        public static readonly Plot Forecourt = new Plot(13.2f, 15.6f, -5f, 19f, 9.4f);
        /// <summary>The soldiers' long houses, their doors to -Z.</summary>
        public static readonly Plot[] Barracks =
        {
            new Plot(-18.2f, 31.2f, -32.5f, 13f, 7f), new Plot(-31.6f, 16.2f, -63.4f, 13f, 7f), new Plot(-33.8f, -1.8f, -104f, 13f, 7f),
        };
        public static readonly Plot Stable = new Plot(33.2f, 20.9f, 75f, 11f, 5f);
        public static readonly Plot Paddock = new Plot(35.5f, 8f, 0f, 10f, 7f);
        public static readonly Plot Smithy = new Plot(31.6f, 31.4f, -20f, 6.4f, 5f);
        public static readonly Plot Store = new Plot(15f, -29.4f, 157.4f, 12f, 6.2f);
        public static readonly Plot Shed = new Plot(32f, -18.6f, 128f, 9f, 4f);
        public static readonly Plot Kitchen = new Plot(17.5f, -14.5f, 14f, 8f, 6f);
        public static readonly Plot Garden = new Plot(1.4f, -32.4f, 8f, 7f, 4.6f);
        public static readonly Plot Training = new Plot(-22f, -15.6f, 0f, 11f, 11f);
        public static readonly Vector3 Well = new Vector3(12.4f, 0f, 3.6f);

        /// <summary>Between so far within the wall and so far out from it, gateways, bridges and ditch included, there is no room for a squad in close ranks (m); nor this near to what stands in the yard.</summary>
        private const float NarrowWithin = 6f, NarrowTo = 15f, BesideHouses = 1.5f;
        private static readonly Plot[] Built = { Keep, Forecourt, Barracks[0], Barracks[1], Barracks[2], Stable, Paddock, Smithy, Store, Shed, Kitchen, Garden, Training };

        /// <summary>A squad has room there to close up: in the open yard or the fields, on the ground, not in a gateway, on a wall or in a house.</summary>
        public static bool IsRoomy(Vector3 at)
        {
            float gap = WallGap(at.x, at.z);
            return gap > NarrowTo || (gap < -NarrowWithin && at.y < WallTop * 0.5f && !System.Array.Exists(Built, plot => plot.Holds(at, BesideHouses)));
        }

        // ---- Ground ----

        private static readonly (Vector2 from, Vector2 to, float half)[] Ways = LayWays();

        private static (Vector2, Vector2, float)[] LayWays()
        {
            Vector2 P(Vector3 p) => new Vector2(p.x, p.z);
            Vector2 middle = Vector2.zero, main = P(MainGate.Position), mainOut = P(MainGate.Out(15f)), east = P(EastGate.Position), eastOut = P(EastGate.Out(15f));
            return new[]
            {
                (middle, main, 2.3f), (main, mainOut, 2.2f), (mainOut, new Vector2(-34f, -84f), 2.1f), (new Vector2(-34f, -84f), new Vector2(-40f, -140f), 2f),
                (middle, east, 1.9f), (east, eastOut, 1.8f), (eastOut, new Vector2(92f, 6f), 1.8f), (new Vector2(92f, 6f), new Vector2(150f, 26f), 1.7f),
                (middle, P(Forecourt.ToWorld(0f, 0f, 0f)), 1.8f), (middle, new Vector2(-22f, 12f), 1.8f), (new Vector2(-22f, 12f), new Vector2(-24f, -4f), 1.5f),
                (new Vector2(-22f, 12f), new Vector2(-12f, 23f), 1.5f), (new Vector2(18f, 0f), new Vector2(28f, 20f), 1.6f), (new Vector2(28f, 20f), new Vector2(29f, 27f), 1.5f),
                (middle, new Vector2(13f, -23f), 1.7f), (new Vector2(13f, -21f), new Vector2(27f, -15f), 1.5f),
            };
        }

        /// <summary>How far (x, z) is outside the nearest road, path or the open yard, metres; negative on it.</summary>
        public static float WayGap(float x, float z)
        {
            var p = new Vector2(x, z);
            float gap = p.magnitude - YardRadius - 1f;
            foreach ((Vector2 from, Vector2 to, float half) in Ways)
            {
                Vector2 along = to - from;
                float t = Mathf.Clamp01(Vector2.Dot(p - from, along) / along.sqrMagnitude);
                gap = Mathf.Min(gap, (p - from - along * t).magnitude - half);
            }

            return gap;
        }

        /// <summary>How far (x, z) is outside the wall's outer face, metres; negative within.</summary>
        public static float WallGap(float x, float z)
        {
            var p = new Vector2(x, z);
            float nearest = float.PositiveInfinity;
            bool inside = true;
            for (int i = 0; i < Corners.Length; i++)
            {
                Vector2 a = Corners[i].At, way = Corners[(i + 1) % Corners.Length].At - a, to = p - a;
                float t = Mathf.Clamp01(Vector2.Dot(to, way) / way.sqrMagnitude);
                nearest = Mathf.Min(nearest, (to - way * t).magnitude);
                inside &= way.x * to.y - way.y * to.x >= 0f; // it bends one way all round
            }

            return inside ? -nearest : nearest;
        }

        /// <summary>Level within the walls, a ditch round them, then fields that rise into wooded hills.</summary>
        public static float TerrainHeight(float x, float z)
        {
            float out0 = WallGap(x, z);
            if (out0 < 1f)
            {
                return 0f;
            }

            float ditch = Mathf.SmoothStep(0f, 1f, (out0 - DitchFrom) / 2.6f) * (1f - Mathf.SmoothStep(0f, 1f, (out0 - DitchTo + 2.8f) / 2.8f));
            float height = -(DitchDepth + 0.35f * (Noise(x, z, 4f) - 0.5f)) * ditch;
            // What was dug out lies along the far edge, except where the roads go.
            float bank = Mathf.SmoothStep(0f, 1f, (out0 - DitchTo) / 1.5f) * (1f - Mathf.SmoothStep(0f, 1f, (out0 - 15f) / 5f)) * Mathf.Clamp01(WayGap(x, z) / 4f);
            height += 0.45f * bank;

            float far = Mathf.SmoothStep(0f, 1f, (out0 - 20f) / 62f), north = Mathf.Clamp01((z + 60f) / 170f);
            float roll = (Noise(x, z, 46f) - 0.35f) * 15f + (Noise(x + 300f, z, 19f) - 0.5f) * 4f + (Noise(x, z + 90f, 7f) - 0.5f) * 0.9f;
            height += far * Mathf.Max(0f, 3f + 13f * north + roll) + Mathf.SmoothStep(0f, 1f, (out0 - 14f) / 14f) * (Noise(x, z, 13f) - 0.4f) * 0.9f;
            return height;
        }

        private static float Noise(float x, float z, float size) => MedievalTownLayout.Noise(x, z, size);
    }
}
