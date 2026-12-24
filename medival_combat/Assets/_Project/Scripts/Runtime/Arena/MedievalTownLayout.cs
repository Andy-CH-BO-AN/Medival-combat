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
        public const float BridgeZ = 6.3f;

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
            /// <summary>Its ladder stands inside the wall, on this side of the way (1: the right of one who goes out).</summary>
            public readonly float LadderSide;

            public GateSpec(string name, float angleDeg, float halfGapDeg, bool hasGatehouse = true, float ladderSide = 1f)
            {
                Name = name;
                AngleDeg = angleDeg;
                HalfGapDeg = halfGapDeg;
                HasGatehouse = hasGatehouse;
                LadderSide = ladderSide;
            }
        }

        public static readonly GateSpec[] Gates =
        {
            new GateSpec("Gate_SW", -118f, 4.8f, ladderSide: -1f),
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

        public const float BridgeLength = 22f;

        /// <summary>From the town to the far bank: turned from square across the river so it meets the gate head on.</summary>
        public static Vector3 BridgeAxis
        {
            get
            {
                Vector3 down = RiverTangent(BridgeZ);
                return Vector3.Slerp(Vector3.right, new Vector3(-down.z, 0f, down.x), 0.35f).normalized;
            }
        }

        /// <summary>A point on the bridge's axis: -1 at the end by the town, 1 at the far end, beyond that on the road.</summary>
        public static Vector3 BridgeEnd(float along)
        {
            return BridgeCenter + BridgeAxis * (along * BridgeLength * 0.5f);
        }

        private static Vector2 GateBeforeBridge
        {
            get
            {
                Vector3 gate = PalisadePoint(7f * Mathf.Deg2Rad);
                return new Vector2(gate.x, gate.z);
            }
        }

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
            float rise = 6.5f + 12f * northBias + (h1 + h2 + h3) * 5.8f;
            float hills = 0.5f * (rise + Mathf.Sqrt(rise * rise + 3f)) * flatFactor; // never a hollow below the river

            // Carve the river valley down below the water surface everywhere along the stream. The
            // shore wanders in and out, except at the bridge's abutments and the mill.
            float rDist = RiverDistance(x, z);
            if (rDist > RiverHalfWidth - 2f && rDist < RiverHalfWidth + BankWidth + 2f)
            {
                float built = Mathf.Min(Mathf.Abs(z - BridgeZ) - 4f, Mathf.Abs(z - WatermillPosition.z) - 7f);
                rDist += (Noise(x, z, 5.5f) - 0.5f) * 2.6f * Mathf.Clamp01(built / 4f);
            }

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

        // ---- Roads ----

        private readonly struct Road
        {
            public readonly Vector2 From, To;
            public readonly float HalfWidth;

            public Road(float x0, float z0, float x1, float z1, float width)
            {
                From = new Vector2(x0, z0);
                To = new Vector2(x1, z1);
                HalfWidth = width * 0.5f;
            }
        }

        private static readonly Road[] Roads =
        {
            new Road(-3f, -8f, -24f, -38f, 4.8f),
            new Road(-24f, -38f, -62f, -92f, 4.4f),
            new Road(-62f, -92f, -98f, -128f, 4f),
            new Road(4f, -8f, 28f, -35f, 4.8f),
            new Road(28f, -35f, 72f, -86f, 4.4f),
            new Road(72f, -86f, 108f, -118f, 4f),
            new Road(10f, 1.5f, GateBeforeBridge.x, GateBeforeBridge.y, 4.4f),
            new Road(GateBeforeBridge.x, GateBeforeBridge.y, BridgeEnd(-1f).x, BridgeEnd(-1f).z, 4.9f),
            new Road(BridgeEnd(1f).x, BridgeEnd(1f).z, BridgeEnd(1.45f).x, BridgeEnd(1.45f).z, 4.9f), // straight off the bridge
            new Road(BridgeEnd(1.45f).x, BridgeEnd(1.45f).z, 125f, 18f, 4.2f),
            new Road(125f, 18f, 168f, 14f, 4f),
            new Road(-8f, 8f, -32f, 29f, 4f),
            new Road(-32f, 29f, -85f, 82f, 3.8f),
            new Road(-85f, 82f, -124f, 106f, 3.6f),
            new Road(4f, 8f, 5.5f, 15.5f, 3.4f), // to the churchyard
        };

        private const float RingRx = 38.5f, RingRz = 34.5f, RingHalfWidth = 1.85f;

        /// <summary>How far (x, z) is outside the nearest road, lane or the market square, metres; negative on it.</summary>
        public static float RoadGap(float x, float z)
        {
            var p = new Vector2(x, z);
            float square = (Mathf.Sqrt(Sq(x / (MarketHalfX + 3.2f)) + Sq(z / (MarketHalfZ + 3f))) - 1f) * MarketHalfZ;
            float ring = Mathf.Abs(Mathf.Sqrt(Sq(x / RingRx) + Sq(z / RingRz)) - 1f) * RingRz - RingHalfWidth;
            float gap = Mathf.Min(square, ring);
            foreach (Road road in Roads)
            {
                // Out in the country a road bends a little between its ends.
                Vector2 along = road.To - road.From;
                float t = Mathf.Clamp01(Vector2.Dot(p - road.From, along) / along.sqrMagnitude);
                Vector2 aside = new Vector2(-along.y, along.x).normalized * (Mathf.Sin(t * Mathf.PI) * 1.1f);
                gap = Mathf.Min(gap, Vector2.Distance(p, road.From + along * t + aside) - road.HalfWidth);
            }

            return gap;
        }

        /// <summary>True when (x, z) is on a packed-dirt road, lane or the market square.</summary>
        public static bool IsDirtRoad(float x, float z) => RoadGap(x, z) < 0.4f;

        // ---- Fields ----

        public enum Crop { Wheat, Green, Fallow }

        public readonly struct Field
        {
            public readonly Vector2 Center;
            public readonly float Yaw, Width, Depth;
            public readonly Crop Crop;

            public Field(float x, float z, float yaw, float width, float depth, Crop crop)
            {
                (Center, Yaw, Width, Depth, Crop) = (new Vector2(x, z), yaw, width, depth, crop);
            }

            /// <summary>How far inside the field's edge a point is, metres; negative outside.</summary>
            public float Inside(float x, float z)
            {
                float c = Mathf.Cos(Yaw * Mathf.Deg2Rad), s = Mathf.Sin(Yaw * Mathf.Deg2Rad);
                float dx = x - Center.x, dz = z - Center.y;
                return Mathf.Min(Width * 0.5f - Mathf.Abs(dx * c - dz * s), Depth * 0.5f - Mathf.Abs(dx * s + dz * c));
            }
        }

        public static readonly Field[] Fields =
        {
            // The hillside north of the village and the river
            new Field(-48f, 72f, 12f, 22f, 15f, Crop.Wheat),
            new Field(-24f, 78f, 10f, 20f, 16f, Crop.Green),
            new Field(-4f, 92f, 14f, 18f, 15f, Crop.Fallow),
            new Field(28f, 90f, -15f, 24f, 14f, Crop.Wheat),
            new Field(52f, 78f, -18f, 22f, 15f, Crop.Green),
            new Field(76f, 64f, -16f, 20f, 14f, Crop.Wheat),
            new Field(94f, 46f, -12f, 22f, 16f, Crop.Fallow),
            // West of the palisade
            new Field(-66f, -10f, 8f, 18f, 16f, Crop.Green),
            new Field(-68f, -30f, 10f, 18f, 15f, Crop.Fallow),
            new Field(-74f, 12f, 5f, 16f, 14f, Crop.Wheat),
            // Outside the south-east gate
            new Field(28f, -66f, -22f, 16f, 14f, Crop.Fallow),
            new Field(70f, -56f, -22f, 16f, 14f, Crop.Green),
            new Field(-14f, -66f, 6f, 24f, 18f, Crop.Wheat),
        };

        /// <summary>Smooth noise from 0 to 1 with features about <paramref name="size"/> metres across. Safe on any thread.</summary>
        public static float Noise(float x, float z, float size)
        {
            x = x / size + 4096f;
            z = z / size + 4096f;
            int ix = (int)x, iz = (int)z;
            float fx = x - ix, fz = z - iz;
            fx = fx * fx * (3f - 2f * fx);
            fz = fz * fz * (3f - 2f * fz);
            return Mathf.Lerp(Mathf.Lerp(Hash(ix, iz), Hash(ix + 1, iz), fx), Mathf.Lerp(Hash(ix, iz + 1), Hash(ix + 1, iz + 1), fx), fz);
        }

        private static float Hash(int x, int z)
        {
            unchecked
            {
                uint h = (uint)(x * 374761393 + z * 668265263);
                h = (h ^ (h >> 13)) * 1274126177u;
                return ((h ^ (h >> 16)) & 0xffffff) / (float)0xffffff;
            }
        }

        private static float Sq(float v) => v * v;
    }
}
