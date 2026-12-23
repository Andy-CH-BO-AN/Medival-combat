using UnityEngine;

namespace MedievalCombat.Arena
{
    /// <summary>
    /// The plan of the fortified medieval village: an oval wooden palisade with four timber
    /// gatehouses and watchtowers, a low stone reinforcement wall along the southern front, a
    /// packed-dirt central market square for 1 vs 1 duels, a stone church with a walled graveyard
    /// to the north-east, a winding river with a two-arch stone bridge and watermill on the east
    /// bank, and rolling countryside hills with patchwork crop fields beyond.
    ///
    /// Coordinates (metres): +X east, +Z north, Y up; (0, 0, 0) is the centre of the market square.
    /// </summary>
    public static class MedievalTownLayout
    {
        // ---- Palisade ellipse ----
        public const float PalisadeRx = 45f;
        public const float PalisadeRz = 41f;
        public const float PalisadeHeight = 3.1f;

        // ---- Central market square (duel clearing) ----
        public const float MarketHalfX = 12.5f;
        public const float MarketHalfZ = 11.5f;
        public const float DuelClearRadius = 10.5f;

        // ---- River & bridge ----
        public const float WaterSurfaceY = -0.32f;
        public const float RiverBedY = -1.65f;
        public const float RiverHalfWidth = 6.2f;
        public const float BankWidth = 4.2f;
        public const float BridgeZ = 5.5f;

        // ---- World terrain extent ----
        public const float TerrainHalfSize = 240f;
        public const float WorldWalkRadius = 150f;

        /// <summary>Gate openings along the palisade (angle in degrees, angular half-width in degrees).</summary>
        public readonly struct GateSpec
        {
            public readonly string Name;
            public readonly float AngleDeg;
            public readonly float HalfGapDeg;
            public readonly bool HasGatehouse;

            public GateSpec(string name, float angleDeg, float halfGapDeg, bool hasGatehouse = true)
            {
                Name = name;
                AngleDeg = angleDeg;
                HalfGapDeg = halfGapDeg;
                HasGatehouse = hasGatehouse;
            }
        }

        public static readonly GateSpec[] Gates =
        {
            new GateSpec("Gate_SW", -118f, 4.8f),
            new GateSpec("Gate_SE", -52f, 4.8f),
            new GateSpec("Gate_EastBridge", 7f, 5.2f),
            new GateSpec("Gate_NW", 136f, 4.2f),
        };

        /// <summary>Watchtower positions along the palisade (degrees).</summary>
        public static readonly float[] WatchtowerAnglesDeg = { -166f, 114f, 84f };

        /// <summary>Point on the palisade oval at <paramref name="theta"/> (radians), offset <paramref name="d"/> outward.</summary>
        public static Vector3 PalisadePoint(float theta, float d = 0f, float y = 0f)
        {
            // Slight organic modulation so the village wall reads hand-built rather than geometric.
            float rMod = 1f + 0.032f * Mathf.Sin(theta * 2f - 0.5f) + 0.02f * Mathf.Cos(theta * 3f + 0.9f);
            float x = PalisadeRx * rMod * Mathf.Cos(theta);
            float z = PalisadeRz * rMod * Mathf.Sin(theta);
            Vector3 n = PalisadeNormal(theta);
            return new Vector3(x + n.x * d, y, z + n.z * d);
        }

        /// <summary>Unit outward normal of the palisade oval at <paramref name="theta"/>.</summary>
        public static Vector3 PalisadeNormal(float theta)
        {
            var n = new Vector2(Mathf.Cos(theta) / PalisadeRx, Mathf.Sin(theta) / PalisadeRz).normalized;
            return new Vector3(n.x, 0f, n.y);
        }

        /// <summary>Unit tangent along increasing <paramref name="theta"/>.</summary>
        public static Vector3 PalisadeTangent(float theta)
        {
            Vector3 n = PalisadeNormal(theta);
            return new Vector3(-n.z, 0f, n.x);
        }

        /// <summary>True when <paramref name="theta"/> falls inside any gate opening.</summary>
        public static bool InGateGap(float theta, float extraDeg = 0f)
        {
            float deg = theta * Mathf.Rad2Deg;
            foreach (GateSpec gate in Gates)
            {
                if (Mathf.Abs(Mathf.DeltaAngle(deg, gate.AngleDeg)) <= gate.HalfGapDeg + extraDeg)
                {
                    return true;
                }
            }

            return false;
        }

        /// <summary>
        /// River centreline X as a function of Z: sweeps from the north-west background around the
        /// north-east and east sides of the village, passing beneath the stone bridge at BridgeZ
        /// and past the watermill at z ≈ 24.
        /// </summary>
        public static float RiverCenterX(float z)
        {
            // Piecewise-smooth S-curve:
            //   z = -120 → x ≈ 96
            //   z = -30  → x ≈ 71
            //   z =   5.5 → x ≈ 58.5 (Bridge)
            //   z =  24  → x ≈ 51.5 (Watermill)
            //   z =  50  → x ≈ 34
            //   z =  80  → x ≈ 4
            //   z = 140  → x ≈ -55
            float t = (z - 5.5f) / 60f;
            float baseX = 58.5f - 28f * t - 10.5f * t * t;
            float meander = 4.2f * Mathf.Sin(z * 0.042f - 0.3f);
            return baseX + meander;
        }

        /// <summary>Approximate perpendicular distance from (x, z) to the river centreline.</summary>
        public static float RiverDistance(float x, float z)
        {
            // Evaluate slope dX/dZ numerically for perpendicular correction.
            float cx = RiverCenterX(z);
            float dxdz = (RiverCenterX(z + 1f) - RiverCenterX(z - 1f)) * 0.5f;
            float cosAngle = 1f / Mathf.Sqrt(1f + dxdz * dxdz);
            return Mathf.Abs(x - cx) * cosAngle;
        }

        /// <summary>Signed side of the river: negative on the town (west) side, positive on the far (east) bank.</summary>
        public static float RiverSignedDistance(float x, float z)
        {
            float cx = RiverCenterX(z);
            float dxdz = (RiverCenterX(z + 1f) - RiverCenterX(z - 1f)) * 0.5f;
            float cosAngle = 1f / Mathf.Sqrt(1f + dxdz * dxdz);
            return (x - cx) * cosAngle;
        }

        /// <summary>Direction tangent pointing downstream (decreasing Z) at Z.</summary>
        public static Vector3 RiverTangent(float z)
        {
            float dx = RiverCenterX(z - 1f) - RiverCenterX(z + 1f);
            return new Vector3(dx, 0f, -2f).normalized;
        }

        /// <summary>Centre of the stone arched bridge spanning the river on the east side.</summary>
        public static Vector3 BridgeCenter => new Vector3(RiverCenterX(BridgeZ), 0f, BridgeZ);

        /// <summary>Position of the watermill on the east riverbank just upstream of the bridge.</summary>
        public static Vector3 WatermillPosition => new Vector3(RiverCenterX(24.5f) + RiverHalfWidth + 4.4f, 0f, 24.5f);

        /// <summary>Centre of the stone church and its walled graveyard to the north-east.</summary>
        public static readonly Vector3 ChurchCenter = new Vector3(13.5f, 0f, 21.5f);

        /// <summary>
        /// Ground elevation at (x, z): flat (0 m) across the entire village and immediate riverside
        /// apron, carved down to RiverBedY inside the river channel, and rising smoothly into gentle
        /// European hills beyond ~68 m from town centre.
        /// </summary>
        public static float TerrainHeight(float x, float z)
        {
            float radial = Mathf.Sqrt((x * x) / (56f * 56f) + (z * z) / (52f * 52f));
            // Keep the bridge approach and watermill pad level too.
            float bridgePad = Vector2.Distance(new Vector2(x, z), new Vector2(BridgeCenter.x + 8f, BridgeZ));
            float millPad = Vector2.Distance(new Vector2(x, z), new Vector2(WatermillPosition.x, WatermillPosition.z));
            float flatFactor = Mathf.SmoothStep(0f, 1f, (radial - 1.15f) / 0.85f);
            flatFactor *= Mathf.SmoothStep(0f, 1f, (bridgePad - 16f) / 14f);
            flatFactor *= Mathf.SmoothStep(0f, 1f, (millPad - 12f) / 12f);

            // Rolling hills framing the valley (higher to the north and northeast like the reference).
            float northBias = Mathf.Clamp01((z + 30f) / 170f);
            float h1 = Mathf.Sin(x * 0.022f + 0.6f) * Mathf.Cos(z * 0.019f - 0.3f);
            float h2 = Mathf.Sin((x + z) * 0.013f - 1.1f) * 0.6f;
            float h3 = Mathf.Cos(x * 0.041f - z * 0.033f) * 0.25f;
            float hills = (6.5f + 12f * northBias + (h1 + h2 + h3) * 5.8f) * flatFactor;

            // Carve the river valley down below the water surface everywhere along the stream.
            float rDist = RiverDistance(x, z);
            if (rDist < RiverHalfWidth + BankWidth + 14f)
            {
                // Flatten nearby valley floor toward water level as we approach the river.
                float valleySuppress = Mathf.SmoothStep(0f, 1f, (rDist - (RiverHalfWidth + BankWidth)) / 14f);
                hills *= valleySuppress;
            }

            if (rDist < RiverHalfWidth + BankWidth)
            {
                float bankT = Mathf.Clamp01((rDist - RiverHalfWidth) / BankWidth);
                float carve = Mathf.Lerp(RiverBedY, 0f, Mathf.SmoothStep(0f, 1f, bankT));
                return carve;
            }

            return hills;
        }

        /// <summary>True when (x, z) lies inside the village palisade oval.</summary>
        public static bool InsideTown(float x, float z, float margin = 0f)
        {
            float theta = Mathf.Atan2(z, x);
            Vector3 edge = PalisadePoint(theta, -margin);
            return x * x + z * z <= edge.x * edge.x + edge.z * edge.z;
        }

        /// <summary>
        /// True when (x, z) is on a packed-dirt surface (the central market square, inner ring lane,
        /// or radial gate roads).
        /// </summary>
        public static bool IsDirtRoad(float x, float z)
        {
            // Central market square (softly rounded rectangle)
            float mx = Mathf.Abs(x) / (MarketHalfX + 1.5f);
            float mz = Mathf.Abs(z) / (MarketHalfZ + 1.5f);
            if (mx * mx + mz * mz <= 1.05f)
            {
                return true;
            }

            // Roads radiating from the market square through the 4 gates
            Vector2 p = new Vector2(x, z);
            if (SegmentDistance(p, new Vector2(-4f, -8f), new Vector2(-58f, -88f)) < 3.4f) return true; // SW road
            if (SegmentDistance(p, new Vector2(5f, -8f), new Vector2(68f, -82f)) < 3.4f) return true;  // SE road
            if (SegmentDistance(p, new Vector2(10f, 2f), new Vector2(44f, 5f)) < 3.1f) return true;    // East gate approach
            if (SegmentDistance(p, new Vector2(72f, 6f), new Vector2(130f, 20f)) < 3.1f) return true;  // Beyond bridge
            if (SegmentDistance(p, new Vector2(-8f, 8f), new Vector2(-78f, 75f)) < 3.0f) return true;  // NW road
            // Ring lane inside the palisade
            float r = Mathf.Sqrt((x * x) / (37f * 37f) + (z * z) / (33.5f * 33.5f));
            if (Mathf.Abs(r - 1f) < 0.065f)
            {
                return true;
            }

            return false;
        }

        public static float SegmentDistance(Vector2 p, Vector2 a, Vector2 b)
        {
            Vector2 ab = b - a;
            float lenSq = ab.sqrMagnitude;
            if (lenSq < 1e-6f)
            {
                return Vector2.Distance(p, a);
            }

            float t = Mathf.Clamp01(Vector2.Dot(p - a, ab) / lenSq);
            return Vector2.Distance(p, a + ab * t);
        }
    }
}
