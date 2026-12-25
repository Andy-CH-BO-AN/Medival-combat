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
        public const float Apron = 12f;

        /// <summary>Half-width and clear height of the walk-through exit tunnels under the stands (m).</summary>
        public const float TunnelHalfWidth = 1.85f;
        public const float TunnelPodiumHeight = 2.45f;
        public const float TunnelVaultHeight = 3.25f;

        /// <summary>Compass angles (degrees) of the two walk-through exit tunnels to the exterior map.</summary>
        public static readonly float[] ExitTunnelDegrees = { 22.5f, 157.5f };

        /// <summary>
        /// Two symmetric staircases hugging the inside of the podium wall (sand y = 0 → terrace y = 2.6 m).
        /// Each tuple is (footDegrees, topDegrees, landingEndDegrees) along the ellipse.
        /// </summary>
        public static readonly (float footDeg, float topDeg, float landingEndDeg)[] PodiumStairs =
        {
            (32f, 46f, 51f),
            (148f, 134f, 129f),
        };

        /// <summary>Width of the podium staircases inward from the podium wall (m).</summary>
        public const float PodiumStairWidth = 1.8f;

        /// <summary>Outer walkable radius of the exterior Roman grounds beyond the arena centre (m).</summary>
        public const float ExteriorRadius = 155f;

        /// <summary>Rows and the flat walkway behind them, per seating tier (bottom to top).</summary>
        public static readonly (int rows, float walkway)[] Tiers = { (12, 2f), (12, 2f), (10, 3f) };

        /// <summary>Storey boundaries of the outer facade (metres above the ground).</summary>
        public static readonly float[] Storeys = { 0.7f, 6.8f, 12.9f, 19.0f };

        public static float GalleryEndD { get; }
        public static float GalleryY { get; }
        public static float OuterD { get; }
        public static float ParapetTopY { get; }
        public static float ApronD { get; }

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
            ApronD = OuterD + Apron;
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

        /// <summary>Approximate outward distance (m) from the arena ellipse wall (negative inside the sand).</summary>
        public static float ApproxOutwardDistance(float x, float z)
        {
            float nx = x / ArenaA, nz = z / ArenaB;
            float r = Mathf.Sqrt(nx * nx + nz * nz);
            if (r < 1e-4f)
            {
                return -ArenaB;
            }

            float ex = x / r, ez = z / r;
            float dist = Mathf.Sqrt((x - ex) * (x - ex) + (z - ez) * (z - ez));
            return r >= 1f ? dist : -dist;
        }

        /// <summary>
        /// Natural ground height (m) at world (x, z): level (0) inside the arena, on the paved apron,
        /// along the triumphal approach (-Z), and at the gladiator camp / market pads; gently rolling
        /// Mediterranean hills further out.
        /// </summary>
        public static float ExteriorHeight(float x, float z)
        {
            float d = ApproxOutwardDistance(x, z);
            if (d <= ApronD + 14f)
            {
                return 0f;
            }

            // Keep the southern triumphal road (-Z) level.
            float roadBlend = z < -(ArenaB + OuterD) && Mathf.Abs(x) < 16f
                ? Mathf.SmoothStep(0f, 1f, (Mathf.Abs(x) - 8f) / 8f)
                : 1f;

            // Keep the exterior camp (NW) and market (E) pads level.
            float campDist = Vector2.Distance(new Vector2(x, z), new Vector2(-82f, 34f));
            float campBlend = Mathf.SmoothStep(0f, 1f, (campDist - 18f) / 14f);
            float marketDist = Vector2.Distance(new Vector2(x, z), new Vector2(86f, 16f));
            float marketBlend = Mathf.SmoothStep(0f, 1f, (marketDist - 18f) / 14f);

            float ramp = Mathf.SmoothStep(0f, 1f, (d - (ApronD + 14f)) / 42f) * roadBlend * campBlend * marketBlend;
            float hill = Mathf.Sin(x * 0.022f + 0.7f) * Mathf.Cos(z * 0.024f - 0.4f) * 3.8f
                + Mathf.Sin((x + z) * 0.013f) * 2.6f
                + Mathf.Cos(x * 0.045f - z * 0.038f) * 0.9f;
            float outerRise = Mathf.Max(0f, d - 105f) * 0.14f;
            return Mathf.Max(-0.35f, (hill + 1.8f + outerRise) * ramp);
        }
    }
}
