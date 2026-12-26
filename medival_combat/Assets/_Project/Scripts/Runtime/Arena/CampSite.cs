using UnityEngine;

namespace MedievalCombat.Arena
{
    /// <summary>
    /// The bandits' camp in the woods far outside a town: where it lies, how it levels the land, the tracks to it
    /// and the stream beside it. Both towns have the same camp, turned another way (<see cref="CampBuilder"/>
    /// draws it). In its own space the fire is in the middle, the way in on the -Z side and the stream in the
    /// corner of +X and +Z. Everything here is a plain function of the place, safe on any thread.
    /// </summary>
    public sealed class CampSite
    {
        /// <summary>What it is fenced with stands this far from the fire; the ground is level a little further (m).</summary>
        public const float Radius = 24f, LevelTo = 29f;
        /// <summary>Beyond this nothing of the land is changed (m).</summary>
        private const float Reach = 118f;
        public const float StreamHalf = 1.9f, StreamBank = 2.2f, StreamDepth = 0.85f, WaterBelow = 0.36f;
        private const float WayHalf = 1.8f;

        public static readonly CampSite Medieval = new CampSite(new Vector2(-95f, -205f), 180f, 8f, (new Vector2(-31.4f, -42.6f), -100f),
            new[] { new Vector2(-95.5f, -172f), new Vector2(-84f, -146f), new Vector2(-98f, -128f) },
            new[] { new Vector2(-60f, -208.5f), new Vector2(-30f, -196f), new Vector2(0f, -165f), new Vector2(34f, -128f), new Vector2(58f, -104f), new Vector2(72f, -86f) });

        public static readonly CampSite Viking = new CampSite(new Vector2(-235f, 178f), -90f, 30f, (new Vector2(-24.6f, 107.5f), 36f),
            new[] { new Vector2(-202f, 178.5f), new Vector2(-180f, 172f), new Vector2(-171f, 146f), new Vector2(-150f, 137f), new Vector2(-126f, 130f), new Vector2(-123f, 114f), new Vector2(-106f, 119f), new Vector2(-89f, 120f), new Vector2(-72f, 118f), new Vector2(-55f, 113f), new Vector2(-32f, 118f) });

        /// <summary>From the hills behind it round its corner and back.</summary>
        public static readonly Vector2[] Stream =
        {
            new Vector2(3f, 88f), new Vector2(4f, 62f), new Vector2(1f, 42f), new Vector2(4.5f, 28f), new Vector2(9.5f, 23f), new Vector2(15.5f, 18.5f), new Vector2(19.5f, 13f),
            new Vector2(22.5f, 8f), new Vector2(25.5f, 3.5f), new Vector2(30f, 1f), new Vector2(38f, 3f), new Vector2(48f, 13f), new Vector2(58f, 32f), new Vector2(66f, 60f),
        };

        /// <summary>Where feet go every day, and half as wide: to the way in and the west, from the fire to each shelter and the pen, and down to the water.</summary>
        private static readonly (Vector2 from, Vector2 to, float half)[] Tracks =
        {
            (new Vector2(0f, -6f), new Vector2(0.5f, -33f), 1.5f), (new Vector2(-6f, 2f), new Vector2(-35f, 3.5f), 1.4f),
            (new Vector2(-5f, -3f), new Vector2(-12.6f, -8.2f), 0.9f), (new Vector2(-6f, 0f), new Vector2(-15f, -2f), 0.7f), (new Vector2(-6f, 4f), new Vector2(-10f, 6.6f), 1.5f),
            (new Vector2(-1f, 5f), new Vector2(-1.5f, 11f), 1f), (new Vector2(4f, 5f), new Vector2(6.6f, 9f), 0.9f), (new Vector2(6f, 2f), new Vector2(12.6f, 4.2f), 0.7f),
            (new Vector2(6f, -2f), new Vector2(12f, -3f), 1.1f), (new Vector2(12f, -3f), new Vector2(17.6f, -6.6f), 0.8f), (new Vector2(5f, -4f), new Vector2(9.9f, -8.6f), 0.9f),
            (new Vector2(7f, 6f), new Vector2(12.4f, 8.6f), 0.6f), (new Vector2(12.4f, 8.6f), new Vector2(16.2f, 14.6f), 0.6f), (new Vector2(-1.5f, 11f), new Vector2(-6.4f, 14.6f), 0.7f),
        };

        /// <summary>Where the bandits stand about, and what each looks at. Their chief comes first, then those at the way in.</summary>
        public static readonly (Vector2 at, Vector2 looksAt)[] Posts =
        {
            (new Vector2(-9.2f, 5.6f), Vector2.zero),
            (new Vector2(2.6f, -13.5f), new Vector2(1f, -34f)), (new Vector2(-2.2f, -12f), new Vector2(0f, -34f)),
            (new Vector2(3.6f, -1.6f), Vector2.zero), (new Vector2(-0.4f, 3.2f), Vector2.zero), (new Vector2(1.2f, -3.7f), Vector2.zero),
            (new Vector2(13.6f, -1.2f), new Vector2(15.4f, -2.8f)), (new Vector2(15.4f, -2.8f), new Vector2(13.6f, -1.2f)),
            (new Vector2(-10.6f, -6.4f), new Vector2(-10.5f, -8.5f)), (new Vector2(12.4f, -5.9f), new Vector2(12.3f, -7.4f)),
            (new Vector2(3.2f, 7.4f), new Vector2(4.4f, 9.1f)), (new Vector2(-6.2f, 13.6f), new Vector2(-7f, 17f)),
            (new Vector2(11.2f, 4.2f), Vector2.zero), (new Vector2(-14.6f, -2.2f), new Vector2(-14.4f, -3.9f)),
            (new Vector2(-3.6f, -1.6f), Vector2.zero), (new Vector2(6f, 8.2f), new Vector2(4.4f, 9.1f)),
        };

        private readonly float _cos, _sin;

        public Vector2 Centre { get; }
        public float Yaw { get; }
        /// <summary>How high the camp lies.</summary>
        public float Level { get; }
        /// <summary>Outside the gate on the way there a sign warns of it; its back looks this way (degrees). See <see cref="CampSign"/>.</summary>
        public (Vector2 At, float Yaw) Sign { get; }
        /// <summary>The tracks through the country that lead to it, from the camp outwards; the first one from the way in.</summary>
        public Vector2[][] Ways { get; }

        private CampSite(Vector2 centre, float yaw, float level, (Vector2 at, float yaw) sign, params Vector2[][] ways)
        {
            (Centre, Yaw, Level, Sign, Ways) = (centre, yaw, level, sign, ways);
            (_cos, _sin) = (Mathf.Cos(yaw * Mathf.Deg2Rad), Mathf.Sin(yaw * Mathf.Deg2Rad));
        }

        public Vector3 Position => new Vector3(Centre.x, Level, Centre.y);
        public Quaternion Rotation => Quaternion.Euler(0f, Yaw, 0f);

        public Vector2 Local(float x, float z)
        {
            x -= Centre.x;
            z -= Centre.y;
            return new Vector2(x * _cos - z * _sin, x * _sin + z * _cos);
        }

        public Vector2 World(Vector2 p) => new Vector2(Centre.x + p.x * _cos + p.y * _sin, Centre.y - p.x * _sin + p.y * _cos);

        /// <summary>On the level ground of the camp.</summary>
        public Vector3 Place(Vector2 p)
        {
            Vector2 at = World(p);
            return new Vector3(at.x, Level, at.y);
        }

        public float Distance(float x, float z) => Vector2.Distance(Centre, new Vector2(x, z));

        /// <summary>The height of the land here once the camp and its stream lie in it.</summary>
        public float Shape(float x, float z, float land)
        {
            if (Distance(x, z) > Reach)
            {
                return land;
            }

            Vector2 p = Local(x, z);
            float stream = StreamGap(p);
            float level = Mathf.Max(1f - Smooth(LevelTo, 56f, p.magnitude), 1f - Smooth(StreamBank + 2f, 24f, stream));
            return Mathf.Lerp(land, Level, level) - StreamDepth * (1f - Smooth(0f, StreamBank, stream));
        }

        /// <summary>From the water's edge, metres, in the camp's own space; negative in the stream.</summary>
        public static float StreamGap(Vector2 p)
        {
            float nearest = float.PositiveInfinity;
            for (int i = 1; i < Stream.Length; i++)
            {
                nearest = Mathf.Min(nearest, ToSegment(p, Stream[i - 1], Stream[i]));
            }

            return nearest - StreamHalf;
        }

        /// <summary>
        /// From the edge of the trodden ground of the camp, metres, and of the ways to it; negative on it. Round
        /// the fire it is one worn patch that runs out unevenly, with tracks that wander off from it.
        /// </summary>
        public float TrackGap(float x, float z)
        {
            // They bend and widen as feet and wheels have it.
            float wander = (MedievalTownLayout.Noise(x, z, 4.5f) - 0.5f) * 0.9f;
            if (Distance(x, z) > Reach)
            {
                return WayGap(x, z) + wander;
            }

            Vector2 p = Local(x, z);
            float stray = (MedievalTownLayout.Noise(x + 40f, z, 2.6f) - 0.5f) * 1.1f;
            float gap = p.magnitude < Radius ? p.magnitude - 4.6f - 7.5f * MedievalTownLayout.Noise(x, z + 60f, 6.5f) : float.PositiveInfinity;
            foreach ((Vector2 from, Vector2 to, float half) in Tracks)
            {
                gap = Mathf.Min(gap, ToSegment(p, from, to) - half + stray);
            }

            return Mathf.Min(gap + wander, WayGap(x, z) + wander);
        }

        /// <summary>How far the ground here has been trampled to mire, 0 to 1: in places round the fire, at the way in and by the pen.</summary>
        public float Mire(float x, float z)
        {
            Vector2 p = Local(x, z);
            if (p.magnitude > LevelTo)
            {
                return 0f;
            }

            float busy = Mathf.Min(p.magnitude - 6.5f, Mathf.Min(ToSegment(p, new Vector2(0f, -8f), new Vector2(0.5f, -24f)) - 1.2f, Vector2.Distance(p, new Vector2(-9f, 6f)) - 2.2f));
            busy = Mathf.Min(busy, Vector2.Distance(p, new Vector2(11.4f, -3f)) - 2f);
            return (1f - Smooth(-1f, 2.5f, busy)) * Smooth(0.4f, 0.72f, MedievalTownLayout.Noise(x + 17f, z, 3.1f));
        }

        /// <summary>From the nearest way through the country, metres; negative on it.</summary>
        public float WayGap(float x, float z)
        {
            var at = new Vector2(x, z);
            float gap = float.PositiveInfinity;
            foreach (Vector2[] way in Ways)
            {
                for (int i = 1; i < way.Length; i++)
                {
                    gap = Mathf.Min(gap, ToSegment(at, way[i - 1], way[i]));
                }
            }

            return gap - WayHalf;
        }

        /// <summary>No tree and no boulder of the woods here: the clearing, the stream, the ways and the sign.</summary>
        public bool IsClear(float x, float z, float gap = 2f) =>
            WayGap(x, z) < gap || Vector2.Distance(Sign.At, new Vector2(x, z)) < gap || (Distance(x, z) < Reach && (Distance(x, z) < Radius + 2f + gap || StreamGap(Local(x, z)) < 1.2f));

        /// <summary>Among what belongs to the camp.</summary>
        public bool Holds(Vector3 at) => Distance(at.x, at.z) < LevelTo + 6f;

        private static float Smooth(float from, float to, float value)
        {
            float t = Mathf.Clamp01((value - from) / (to - from));
            return t * t * (3f - 2f * t);
        }

        private static float ToSegment(Vector2 p, Vector2 a, Vector2 b)
        {
            Vector2 way = b - a;
            return Vector2.Distance(p, a + way * Mathf.Clamp01(Vector2.Dot(p - a, way) / way.sqrMagnitude));
        }
    }
}
