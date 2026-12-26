using UnityEngine;

namespace MedievalCombat.Arena
{
    /// <summary>
    /// Where everything of the winter town lies, in metres: X east, Z north, the market square in the
    /// middle at height 0 and the fjord <see cref="SeaLevel"/> below it. Coast, hills, roads and
    /// building plots are all plain functions of the place, so the ground, the props, the wall that
    /// keeps walkers in and the tests agree.
    /// </summary>
    public static class TownLayout
    {
        public const float SeaLevel = -3f;
        public const float Size = 768f;
        public const float HalfSize = Size * 0.5f;
        /// <summary>The market square: level, and free of buildings.</summary>
        public const float SquareRadius = 19f;
        /// <summary>The ring the duel is fought in.</summary>
        public const float RingRadius = 11f;
        public const float SeaBed = -10f;
        private const float WadeDepth = 0.55f;
        /// <summary>The hills in the north-west where the bandits live: so far round here one can go (m), beside the land about the town.</summary>
        public const float WoodsRadius = 115f;
        public static readonly Vector2 Woods = new Vector2(-185f, 140f);

        public enum Roof
        {
            Thatch,
            Shingle,
        }

        public readonly struct House
        {
            public readonly Vector2 Centre;
            public readonly float Length;
            public readonly float Width;
            /// <summary>Degrees about Y; at 0 the ridge runs along X and the front door faces +X.</summary>
            public readonly float Yaw;
            public readonly Roof Roof;
            public readonly float Wall;
            public readonly bool Smoke;
            /// <summary>The door is in the long wall (local +Z) rather than in the gable.</summary>
            public readonly bool SideDoor;

            public House(float x, float z, float length, float width, float yaw, Roof roof, float wall = 2.1f, bool smoke = true, bool sideDoor = false)
            {
                Centre = new Vector2(x, z);
                Length = length;
                Width = width;
                Yaw = yaw;
                Roof = roof;
                Wall = wall;
                Smoke = smoke;
                SideDoor = sideDoor;
            }

            public Vector3 Position => new Vector3(Centre.x, 0f, Centre.y);
            public Quaternion Rotation => Quaternion.Euler(0f, Yaw, 0f);

            /// <summary>How far outside the plot a point is; negative within.</summary>
            public float Distance(float x, float z)
            {
                Vector2 p = Local(x, z);
                float dx = Mathf.Abs(p.x) - Length * 0.5f, dz = Mathf.Abs(p.y) - Width * 0.5f;
                return new Vector2(Mathf.Max(dx, 0f), Mathf.Max(dz, 0f)).magnitude + Mathf.Min(Mathf.Max(dx, dz), 0f);
            }

            private Vector2 Local(float x, float z)
            {
                float a = Yaw * Mathf.Deg2Rad, c = Mathf.Cos(a), s = Mathf.Sin(a);
                x -= Centre.x;
                z -= Centre.y;
                return new Vector2(x * c - z * s, x * s + z * c);
            }
        }

        /// <summary>The mead hall, its porch towards the square.</summary>
        public static readonly House Hall = new House(-31f, 21f, 30f, 17f, 34f, Roof.Shingle, 2.8f);

        public static readonly House[] Houses =
        {
            new House(-20f, -21f, 18f, 6.6f, -45f, Roof.Thatch, sideDoor: true),
            new House(29f, -10f, 17f, 6.4f, 72f, Roof.Shingle, sideDoor: true),
            new House(22f, 25f, 18f, 6.8f, 130f, Roof.Shingle, 2.4f, sideDoor: true),
            new House(-2f, 36f, 15f, 6f, 6f, Roof.Thatch),
            new House(8f, -31f, 13f, 6f, 80f, Roof.Thatch, smoke: false),
            new House(-36f, -40f, 19f, 6.8f, -14f, Roof.Thatch, sideDoor: true),
            new House(-52f, -12f, 16f, 6.4f, 78f, Roof.Shingle, sideDoor: true),
            new House(-72f, -16f, 12f, 5.6f, 20f, Roof.Thatch),
            new House(-92f, -26f, 9f, 5f, -40f, Roof.Thatch, 1.9f),
            new House(-64f, -46f, 14f, 6f, 30f, Roof.Shingle),
            new House(-88f, 4f, 12f, 5.6f, 70f, Roof.Thatch),
            new House(-65f, 19f, 16f, 6.4f, 100f, Roof.Thatch, sideDoor: true),
            new House(-84f, 40f, 12f, 5.6f, -20f, Roof.Shingle),
            new House(-52f, 54f, 10f, 5.4f, 40f, Roof.Thatch, 1.9f),
            new House(-26f, 54f, 14f, 6f, 160f, Roof.Thatch, sideDoor: true),
            new House(-40f, 76f, 11f, 5.4f, 10f, Roof.Shingle),
            new House(-5f, 51f, 11f, 5.4f, 90f, Roof.Shingle),
            new House(18f, 58f, 22f, 7f, -12f, Roof.Thatch, 2.3f, sideDoor: true),
            new House(6f, 80f, 10f, 5.2f, 30f, Roof.Thatch, 1.9f),
            new House(44f, 36f, 10f, 5.4f, 200f, Roof.Thatch, 1.9f),
            new House(49f, 60f, 13f, 6f, 60f, Roof.Shingle),
            new House(52f, -22f, 14f, 6f, -20f, Roof.Thatch, sideDoor: true),
            new House(68f, 36f, 13f, 6f, 110f, Roof.Thatch),
            new House(88f, 14f, 14f, 6.4f, 170f, Roof.Shingle, sideDoor: true),
            new House(-14f, -36f, 9f, 5f, 10f, Roof.Thatch, 1.9f, smoke: true),
            new House(62f, -10f, 9f, 5f, 60f, Roof.Shingle, 1.9f, smoke: true),
            new House(-80f, -42f, 10f, 5.2f, -60f, Roof.Thatch, 1.9f, smoke: false),
            new House(-68f, -64f, 9f, 5f, 20f, Roof.Shingle, 1.9f, smoke: true),
            new House(-97f, 32f, 9f, 5f, 60f, Roof.Thatch, 1.9f, smoke: true),
            new House(-60f, 42f, 9f, 5f, -30f, Roof.Shingle, 1.9f, smoke: false),
            new House(30f, 83f, 10f, 5.2f, -30f, Roof.Thatch, 1.9f, smoke: true),
            new House(-10f, 86f, 9f, 5f, 80f, Roof.Shingle, 1.9f, smoke: true),
            new House(56f, 24f, 9f, 5f, 100f, Roof.Thatch, 1.9f, smoke: false),
            new House(100f, 30f, 10f, 5.2f, 60f, Roof.Shingle, 1.9f, smoke: true),
            new House(104f, -10f, 9f, 5f, -30f, Roof.Thatch, 1.9f, smoke: true),
            new House(-98f, -42f, 8f, 5f, 75f, Roof.Shingle, 1.9f, smoke: false),
            new House(68f, 58f, 9f, 5f, 10f, Roof.Thatch, 1.9f, smoke: true),
            new House(-16f, -52f, 8f, 5f, 30f, Roof.Shingle, 1.9f, smoke: true),
            new House(-80f, 60f, 9f, 5f, -40f, Roof.Thatch, 1.9f, smoke: false),
        };

        /// <summary>The open smithy by the way to the bay.</summary>
        public static readonly House Smithy = new House(54f, 10f, 9f, 6.5f, 185f, Roof.Shingle, 2.5f, false);

        // Counter-clockwise: the south shore from the west, the wooded eastern headland, the bay, and
        // then far round behind the hills.
        private static readonly Vector2[] Land =
        {
            new Vector2(-52.4f, -700f), new Vector2(-40f, -120f), new Vector2(-24f, -84f), new Vector2(-6f, -60f), new Vector2(20f, -50f),
            new Vector2(45f, -45f), new Vector2(75f, -37f), new Vector2(100f, -28f), new Vector2(122f, -38f), new Vector2(158f, -46f),
            new Vector2(196f, -30f), new Vector2(214f, 10f), new Vector2(200f, 58f), new Vector2(168f, 68f), new Vector2(136f, 56f),
            new Vector2(108f, 54f), new Vector2(88f, 62f), new Vector2(78f, 78f), new Vector2(66f, 92f), new Vector2(52f, 108f),
            new Vector2(66f, 132f), new Vector2(104f, 148f), new Vector2(146f, 162f), new Vector2(184f, 186f), new Vector2(206f, 228f),
            new Vector2(200.5f, 700f), new Vector2(-700f, 700f), new Vector2(-700f, -700f),
        };

        /// <summary>The palisade, from the west shore round to the bay, with gates where the roads leave.</summary>
        public static readonly Vector2[] Palisade =
        {
            new Vector2(-62f, -84f), new Vector2(-96f, -58f), new Vector2(-114f, -24f), new Vector2(-114f, 14f), new Vector2(-104f, 50f),
            new Vector2(-80f, 78f), new Vector2(-46f, 95f), new Vector2(-8f, 100f), new Vector2(28f, 98f), new Vector2(48f, 88f),
        };

        public static readonly Vector2[] Gates = { new Vector2(-114f, -5f), new Vector2(-27f, 97.5f) };

        /// <summary>Palisade watchtowers: (x, z, yaw facing inward); deck stands 5.9 m above local ground.</summary>
        public static readonly (float x, float z, float yaw)[] Watchtowers =
        {
            (-106f, 30f, 105f),
            (-70f, 77f, 150f),
            (24f, 92f, 185f),
        };

        /// <summary>Roads as lines of points; X is the half width.</summary>
        private static readonly (float half, Vector2[] way)[] Roads =
        {
            (2.6f, new[] { new Vector2(0f, -8f), new Vector2(18f, -26f), new Vector2(26f, -40f), new Vector2(34f, -52f) }),
            (2.4f, new[] { new Vector2(-10f, -4f), new Vector2(-34f, -5f), new Vector2(-58f, 2f), new Vector2(-80f, -6f), new Vector2(-114f, -5f), new Vector2(-150f, -2f) }),
            (2.2f, new[] { new Vector2(2f, 10f), new Vector2(9f, 28f), new Vector2(8f, 48f), new Vector2(-10f, 72f), new Vector2(-27f, 97f), new Vector2(-32f, 130f) }),
            (2.4f, new[] { new Vector2(8f, 2f), new Vector2(32f, 5f), new Vector2(46f, 2f), new Vector2(66f, 6f), new Vector2(76f, 26f), new Vector2(80f, 50f), new Vector2(84f, 64f) }),
            (1.7f, new[] { new Vector2(-8f, 6f), new Vector2(-18f, 12f), new Vector2(-24f, 16f) }),
            (1.7f, new[] { new Vector2(-34f, -5f), new Vector2(-40f, -26f), new Vector2(-52f, -36f), new Vector2(-54f, -62f) }),
            (1.7f, new[] { new Vector2(8f, 48f), new Vector2(32f, 46f), new Vector2(56f, 46f), new Vector2(78f, 44f) }),
            (1.7f, new[] { new Vector2(-52f, 2f), new Vector2(-50f, 30f), new Vector2(-40f, 44f), new Vector2(-38f, 62f), new Vector2(-24f, 90f) }),
            (1.6f, new[] { new Vector2(46f, 2f), new Vector2(42f, -16f), new Vector2(40f, -40f), new Vector2(34f, -50f) }),
            (1.6f, new[] { new Vector2(66f, 6f), new Vector2(76f, -12f), new Vector2(78f, -34f) }),
            (1.5f, new[] { new Vector2(-50f, 30f), new Vector2(-72f, 34f), new Vector2(-96f, 24f), new Vector2(-100f, 0f), new Vector2(-88f, -8f) }),
        };

        public static int RoadCount => Roads.Length;

        public static Vector2[] Road(int index) => Roads[index].way;

        public readonly struct Pier
        {
            public readonly Vector2 From;
            public readonly Vector2 To;
            public readonly float Half;

            public Pier(float x0, float z0, float x1, float z1, float half)
            {
                From = new Vector2(x0, z0);
                To = new Vector2(x1, z1);
                Half = half;
            }
        }

        public const float PierHeight = SeaLevel + 1.35f;

        public static readonly Pier[] Piers =
        {
            new Pier(9.5f, -36f, 0f, -88f, 1.5f),
            new Pier(34f, -30f, 40f, -86f, 1.7f),
            new Pier(75.5f, -20f, 84f, -68f, 1.5f),
            new Pier(73f, 56f, 104f, 88f, 1.5f),
        };

        // ------------------------------------------------------------------ the ground

        /// <summary>Metres inland of the waterline; negative out in the water.</summary>
        public static float Inland(float x, float z)
        {
            var p = new Vector2(x, z);
            float nearest = float.PositiveInfinity;
            bool inside = false;
            for (int i = 0, j = Land.Length - 1; i < Land.Length; j = i++)
            {
                Vector2 a = Land[j], b = Land[i];
                nearest = Mathf.Min(nearest, SqrToSegment(p, a, b, out _));
                if (b.y > z != a.y > z && x < (a.x - b.x) * (z - b.y) / (a.y - b.y) + b.x)
                {
                    inside = !inside;
                }
            }

            float wobble = (Noise(x, z, 17f, 3f) - 0.5f) * 7f + (Noise(x, z, 5.5f, 9f) - 0.5f) * 2.4f;
            return Mathf.Sqrt(nearest) * (inside ? 1f : -1f) + wobble;
        }

        /// <summary>How wild a place is: 0 in the town, 1 in the hills and on the headland.</summary>
        public static float Wild(float x, float z)
        {
            float west = Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(122f, 215f, new Vector2(x + 12f, (z - 4f) * 1.08f).magnitude));
            float headland = Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(108f, 146f, x)) * Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(100f, 60f, z));
            return Mathf.Max(west, headland);
        }

        /// <summary>The ground's height; the building plots, the square and the roads are level.</summary>
        public static float Height(float x, float z) => CampSite.Viking.Shape(x, z, Hills(x, z));

        /// <summary>The same without the bandits' camp.</summary>
        private static float Hills(float x, float z)
        {
            float inland = Inland(x, z);
            float shore = inland < 0f
                ? Mathf.Max(SeaLevel + inland * 0.2f, SeaBed)
                : SeaLevel + 3f * Mathf.SmoothStep(0f, 1f, Mathf.Clamp01(inland / 15f)) + Mathf.Min(inland, 4f) * 0.03f * (1f - Mathf.Clamp01(inland / 15f));
            if (inland <= 0f)
            {
                return shore;
            }

            float wild = Wild(x, z);
            float hills = wild * (x > 105f && z < 100f
                ? 7f + 11f * Noise(x, z, 34f, 21f) + 3f * Noise(x, z, 11f, 4f)
                : 12f + 38f * Noise(x, z, 95f, 40f) + 9f * Noise(x, z, 27f, 11f));
            hills *= Mathf.SmoothStep(0f, 1f, Mathf.Clamp01(inland / 70f));
            float roll = ((Noise(x, z, 23f, 51f) - 0.5f) * 1.1f + (Noise(x, z, 6f, 57f) - 0.5f) * 0.28f) * Mathf.Clamp01(inland / 15f) * (1f - Level(x, z));
            return shore + hills + roll;
        }

        /// <summary>1 where the ground was made level for a building or the square.</summary>
        private static float Level(float x, float z)
        {
            float off = Mathf.Sqrt(x * x + z * z) - SquareRadius;
            off = Mathf.Min(off, Hall.Distance(x, z) - 3f);
            off = Mathf.Min(off, Smithy.Distance(x, z));
            foreach (House house in Houses)
            {
                off = Mathf.Min(off, house.Distance(x, z));
            }

            return 1f - Mathf.SmoothStep(0f, 1f, Mathf.Clamp01((off - 1f) / 5f));
        }

        /// <summary>
        /// How trodden the snow is, 0 to 1, and where in the nearest road's width the point lies
        /// (−1 to 1), for the wheel ruts.
        /// </summary>
        public static float Trodden(float x, float z, out float across)
        {
            float town = TownRoads(x, z, out across), gap = CampSite.Viking.TrackGap(x, z);
            float camp = 1f - Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(-0.9f, 1.8f, gap));
            if (camp <= town)
            {
                return town;
            }

            // Feet have been everywhere there: down to the mud in places, elsewhere the snow is only trampled.
            across = Mathf.Lerp(0.16f, 0.42f, Mathf.Max(CampSite.Viking.Mire(x, z), Noise(x, z, 3.7f, 9f)));
            return camp;
        }

        /// <summary>The roads and the square of the town itself.</summary>
        private static float TownRoads(float x, float z, out float across)
        {
            var p = new Vector2(x, z);
            float best = float.PositiveInfinity;
            across = 0f;
            foreach ((float half, Vector2[] way) in Roads)
            {
                for (int i = 1; i < way.Length; i++)
                {
                    float d = Mathf.Sqrt(SqrToSegment(p, way[i - 1], way[i], out float side)) / half;
                    if (d < best)
                    {
                        best = d;
                        across = side < 0f ? -d : d;
                    }
                }
            }

            float wobble = (Noise(x, z, 3.1f, 77f) - 0.5f) * 0.7f;
            float road = 1f - Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(0.65f, 1.55f, best + wobble));
            float square = 1f - Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(SquareRadius - 7f, SquareRadius + 1f, p.magnitude + wobble * 6f));
            return Mathf.Max(road, square * 0.85f);
        }

        // ------------------------------------------------------------------ where one can walk

        /// <summary>
        /// Positive where a walker may be: on land inside the woods' edge, a few steps into the
        /// water, and out on the piers.
        /// </summary>
        public static float Walkable(float x, float z)
        {
            float within = 150f - new Vector2(x + 6f, z * 1.12f).magnitude;
            within = Mathf.Max(within, WoodsRadius - Vector2.Distance(Woods, new Vector2(x, z)), 7f - CampSite.Viking.WayGap(x, z)); // up to the bandits' camp
            float wade = (Height(x, z) - (SeaLevel - WadeDepth)) * 4f;
            float free = Mathf.Min(within, wade);
            foreach (Pier pier in Piers)
            {
                float d = Mathf.Sqrt(SqrToSegment(new Vector2(x, z), pier.From, pier.To, out _));
                free = Mathf.Max(free, pier.Half - 0.1f - d);
            }

            return free;
        }

        /// <summary>Clear of buildings, roads and the square by at least <paramref name="gap"/> metres.</summary>
        public static bool Free(float x, float z, float gap)
        {
            if (Hall.Distance(x, z) < gap + 4f || Smithy.Distance(x, z) < gap || Mathf.Sqrt(x * x + z * z) < SquareRadius + gap)
            {
                return false;
            }

            foreach (House house in Houses)
            {
                if (house.Distance(x, z) < gap)
                {
                    return false;
                }
            }

            return TownRoads(x, z, out _) < 0.15f;
        }

        public static float ToPalisade(float x, float z)
        {
            float nearest = float.PositiveInfinity;
            for (int i = 1; i < Palisade.Length; i++)
            {
                nearest = Mathf.Min(nearest, SqrToSegment(new Vector2(x, z), Palisade[i - 1], Palisade[i], out _));
            }

            return Mathf.Sqrt(nearest);
        }

        // ------------------------------------------------------------------ helpers

        public static float Noise(float x, float z, float scale, float seed) => Mathf.PerlinNoise(x / scale + 137f + seed, z / scale + 211f - seed * 0.7f);

        private static float SqrToSegment(Vector2 p, Vector2 a, Vector2 b, out float side)
        {
            Vector2 way = b - a, to = p - a;
            float t = Mathf.Clamp01(Vector2.Dot(to, way) / way.sqrMagnitude);
            side = way.x * to.y - way.y * to.x;
            return (to - way * t).sqrMagnitude;
        }
    }
}
