using UnityEngine;

namespace MedievalCombat.Arena
{
    /// <summary>
    /// The plan of the Roman colosseum duel arena (after the SagaBurst reference arena):
    /// an ellipse with the major axis on X. Offsets <c>d</c> are measured outward along the
    /// ellipse normal, d = 0 being the arena (podium) wall face. The Imperial box faces the
    /// arena from +Z; the main gate is at -Z.
    /// </summary>
    public static class ColosseumLayout
    {
        public const float ArenaA = 30f;
        public const float ArenaB = 20f;
        public const float PodiumHeight = 2.6f;
        public const float PodiumWallThickness = 0.45f;
        public const float BalustradeHeight = 1f;
        public const float BalustradeThickness = 0.3f;
        public const float TerraceDepth = 3.2f;
        public const float RowRise = 0.45f;
        public const float RowRun = 0.8f;
        public const float ParapetThickness = 0.6f;
        public const float ParapetHeight = 1.1f;

        /// <summary>Half the width of the two tunnels out to the city and their height (m): two riders abreast with their lances up.</summary>
        public const float TunnelHalfWidth = 3f;
        public const float TunnelVaultHeight = 4.3f;
        /// <summary>The same of the other ways under the stands, from the gates of the sand.</summary>
        public const float WayHalfWidth = 1.85f;
        public const float WayVaultHeight = 3.25f;

        /// <summary>
        /// So high a tunnel does not fit under the terrace: at the sand it runs through a block of masonry that stands across the
        /// terrace and the first rows. Half the block's width, from where to where it reaches (m from the edge of the sand), and its flat top.
        /// </summary>
        public const float PortalHalf = 3.8f, PortalFront = -0.75f;
        public const int PortalRows = 6;
        public const float PortalBack = TerraceDepth + PortalRows * RowRun, PortalTop = PodiumHeight + PortalRows * RowRise;

        /// <summary>Compass angles (degrees) of the two walk-through exit tunnels to the city.</summary>
        public static readonly float[] ExitTunnelDegrees = { 22.5f, 157.5f };

        /// <summary>
        /// Two symmetric staircases hugging the inside of the podium wall (sand y = 0 → terrace y = 2.6 m).
        /// Each tuple is (footDegrees, topDegrees, landingEndDegrees) along the ellipse.
        /// </summary>
        public static readonly (float footDeg, float topDeg, float landingEndDeg)[] PodiumStairs =
        {
            (37f, 51f, 56f),
            (143f, 129f, 124f),
        };

        /// <summary>Width of the podium staircases inward from the podium wall (m).</summary>
        public const float PodiumStairWidth = 1.8f;

        /// <summary>Rows and the flat walkway behind them, per seating tier (bottom to top).</summary>
        public static readonly (int rows, float walkway)[] Tiers = { (12, 2f), (12, 2f), (10, 3f) };

        /// <summary>Storey boundaries of the outer facade (metres above the ground).</summary>
        public static readonly float[] Storeys = { 0.7f, 6.8f, 12.9f, 19.0f };

        public static float GalleryEndD { get; }
        public static float GalleryY { get; }
        public static float OuterD { get; }
        public static float ParapetTopY { get; }

        static ColosseumLayout()
        {
            float d = TerraceDepth, y = PodiumHeight;
            foreach ((int rows, float walkway) in Tiers)
            {
                d += rows * RowRun + walkway;
                y += rows * RowRise;
            }

            GalleryEndD = d;
            GalleryY = y;
            OuterD = d + ParapetThickness;
            ParapetTopY = y + ParapetHeight;
        }

        /// <summary>Point on the ellipse at parameter <paramref name="theta"/>, <paramref name="d"/> metres outward.</summary>
        public static Vector3 Point(float theta, float d, float y = 0f)
        {
            float c = Mathf.Cos(theta), s = Mathf.Sin(theta);
            Vector3 n = Normal(theta);
            return new Vector3(ArenaA * c + n.x * d, y, ArenaB * s + n.z * d);
        }

        /// <summary>Unit outward normal of the ellipse at <paramref name="theta"/>.</summary>
        public static Vector3 Normal(float theta)
        {
            var n = new Vector2(Mathf.Cos(theta) / ArenaA, Mathf.Sin(theta) / ArenaB).normalized;
            return new Vector3(n.x, 0f, n.y);
        }

        /// <summary>Unit tangent (direction of increasing theta) at <paramref name="theta"/>.</summary>
        public static Vector3 Tangent(float theta) => Vector3.Cross(Vector3.up, Normal(theta)) * -1f;

        /// <summary>Walk-surface height of the stands at offset <paramref name="d"/> (seat-row steps).</summary>
        public static float StandHeight(float d)
        {
            if (d <= TerraceDepth)
            {
                return PodiumHeight;
            }

            float start = TerraceDepth, y = PodiumHeight;
            foreach ((int rows, float walkway) in Tiers)
            {
                float end = start + rows * RowRun;
                if (d <= end)
                {
                    return y + (Mathf.Floor((d - start) / RowRun) + 1f) * RowRise;
                }

                y += rows * RowRise;
                if (d <= end + walkway)
                {
                    return y;
                }

                start = end + walkway;
            }

            return GalleryY;
        }

        /// <summary>From one angle to another, both this far from the sand (m).</summary>
        public static float Distance(float a, float b, float d) => Vector3.Distance(Point(a, d), Point(b, d));

        /// <summary>This place lies within the block round a tunnel's mouth, or so near beside it (m).</summary>
        public static bool IsAtAPortal(Vector3 place, float beside = 0f)
        {
            foreach (float degrees in ExitTunnelDegrees)
            {
                float theta = degrees * Mathf.Deg2Rad;
                Vector3 off = place - Point(theta, 0f);
                float outward = Vector3.Dot(off, Normal(theta));
                if (outward > PortalFront - beside && outward < PortalBack + beside && Mathf.Abs(Vector3.Dot(off, Tangent(theta))) < PortalHalf + beside)
                {
                    return true;
                }
            }

            return false;
        }

        /// <summary>
        /// <paramref name="count"/> + 1 parameters spaced at equal arc length round the curve at
        /// offset <paramref name="d"/>, starting (and ending) at <paramref name="start"/>.
        /// </summary>
        public static float[] ArcParameters(float d, int count, float start)
        {
            const int samples = 4096;
            var lengths = new float[samples + 1];
            Vector3 previous = Point(start, d);
            for (int i = 1; i <= samples; i++)
            {
                Vector3 current = Point(start + i * Mathf.PI * 2f / samples, d);
                lengths[i] = lengths[i - 1] + Vector3.Distance(previous, current);
                previous = current;
            }

            var result = new float[count + 1];
            int cursor = 0;
            for (int i = 0; i <= count; i++)
            {
                float target = lengths[samples] * i / count;
                while (cursor < samples - 1 && lengths[cursor + 1] < target)
                {
                    cursor++;
                }

                float span = lengths[cursor + 1] - lengths[cursor];
                float t = span > 0f ? Mathf.Clamp01((target - lengths[cursor]) / span) : 0f;
                result[i] = start + (cursor + t) / samples * Mathf.PI * 2f;
            }

            return result;
        }

        /// <summary>Length of the curve at offset <paramref name="d"/>.</summary>
        public static float Perimeter(float d)
        {
            const int samples = 2048;
            float total = 0f;
            Vector3 previous = Point(0f, d);
            for (int i = 1; i <= samples; i++)
            {
                Vector3 current = Point(i * Mathf.PI * 2f / samples, d);
                total += Vector3.Distance(previous, current);
                previous = current;
            }

            return total;
        }
    }
}
