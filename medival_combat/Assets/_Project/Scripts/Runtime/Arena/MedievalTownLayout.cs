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
        /// <summary>One can go this far from here (m): well past the bandits' camp in the south-west, and round the town as far as its fields.</summary>
        public const float WorldWalkRadius = 227f;
        public static readonly Vector2 WorldMiddle = new Vector2(-30f, -70f);

        /// <summary>How far it is to the edge of the world, metres; negative beyond it.</summary>
        public static float Walkable(float x, float z) => WorldWalkRadius - Vector2.Distance(WorldMiddle, new Vector2(x, z));

        /// <summary>Gate openings along the palisade (angle in degrees, angular half-width in degrees).</summary>
        public readonly struct GateSpec
        {
            public readonly string Name;
            public readonly float AngleDeg;
            public readonly float HalfGapDeg;
            public readonly bool HasGatehouse;
            /// <summary>Its ladder stands inside the wall, on this side of the way (1: the right of one who goes out).</summary>
            public readonly float LadderSide;
            /// <summary>Inside there is no room beside the way on the other side: a house stands there, or it is where the lane runs.</summary>
            public readonly bool Cramped;

            public GateSpec(string name, float angleDeg, float halfGapDeg, bool hasGatehouse = true, float ladderSide = 1f, bool cramped = false)
            {
                Name = name;
                AngleDeg = angleDeg;
                HalfGapDeg = halfGapDeg;
                HasGatehouse = hasGatehouse;
                LadderSide = ladderSide;
                Cramped = cramped;
            }
        }

        public static readonly GateSpec[] Gates =
        {
            new GateSpec("Gate_SW", -118f, 4.8f, ladderSide: -1f),
            new GateSpec("Gate_SE", -52f, 4.8f, cramped: true),
            new GateSpec("Gate_EastBridge", 7f, 5.2f),
            new GateSpec("Gate_NW", 136f, 4.2f, cramped: true),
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
            // From there on south it runs straight, clear of the bandits' camp.
            const float straightFrom = -150f;
            float t = (Mathf.Max(z, straightFrom) - 5.5f) / 60f;
            float baseX = 58.5f - 28f * t - 10.5f * t * t - (28f + 21f * t) / 60f * Mathf.Min(0f, z - straightFrom);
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
        public static float TerrainHeight(float x, float z) => CampSite.Medieval.Shape(x, z, Land(x, z));

        /// <summary>The same without the bandits' camp.</summary>
        private static float Land(float x, float z)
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

        /// <summary>Two of them go on through the woods to the edge of the world.</summary>
        private static readonly Road[] FarRoads =
        {
            new Road(-98f, -128f, -150f, -152f, 3.8f),
            new Road(-150f, -152f, -245f, -170f, 3.6f),
            new Road(108f, -118f, 152f, -156f, 3.8f),
            new Road(152f, -156f, 205f, -186f, 3.6f),
            new Road(168f, 14f, 215f, 10f, 3.8f),
        };

        private const float RingRx = 38.5f, RingRz = 34.5f, RingHalfWidth = 1.85f;

        /// <summary>How far (x, z) is outside the nearest road, lane or the market square, metres; negative on it.</summary>
        public static float RoadGap(float x, float z) => Mathf.Min(Mathf.Min(TownRoadGap(x, z), FarRoadGap(x, z)), CampSite.Medieval.TrackGap(x, z));

        /// <summary>The same without the roads far out and the tracks of the bandits' camp.</summary>
        private static float TownRoadGap(float x, float z)
        {
            var p = new Vector2(x, z);
            float square = (Mathf.Sqrt(Sq(x / (MarketHalfX + 3.2f)) + Sq(z / (MarketHalfZ + 3f))) - 1f) * MarketHalfZ;
            float ring = Mathf.Abs(Mathf.Sqrt(Sq(x / RingRx) + Sq(z / RingRz)) - 1f) * RingRz - RingHalfWidth;
            return Mathf.Min(Mathf.Min(square, ring), Gap(Roads, p));
        }

        /// <summary>The same for the roads that go on far out in the woods.</summary>
        public static float FarRoadGap(float x, float z) => Gap(FarRoads, new Vector2(x, z));

        private static float Gap(Road[] roads, Vector2 p)
        {
            float gap = float.PositiveInfinity;
            foreach (Road road in roads)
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
        public static bool IsDirtRoad(float x, float z) => TownRoadGap(x, z) < 0.4f;

        // ---- Patrols ----
        // Closed rounds, walked and ridden straight from point to point: nothing solid may stand in between.
        // Houses stand on the ring lane in many places, so they wind round them.

        /// <summary>On foot along the inside of the palisade, from the east gate by the north.</summary>
        public static readonly Vector2[] FootRound =
        {
            new Vector2(40f, 0f), new Vector2(28.5f, 11.5f), new Vector2(28f, 23f), new Vector2(27f, 25f), new Vector2(25.5f, 27f),
            new Vector2(17.5f, 32f), new Vector2(14.5f, 31.8f), new Vector2(6.5f, 37f), new Vector2(-12.5f, 37f), // behind the churchyard and the northern houses
            new Vector2(-17f, 32.5f), new Vector2(-20f, 31f), new Vector2(-20f, 20f), new Vector2(-24.5f, 15.5f), // round the house inside the north-west gate
            new Vector2(-32f, 15.5f), new Vector2(-40.5f, 6f), new Vector2(-40.5f, 2f), new Vector2(-39f, -10f), new Vector2(-40f, -14f),
            new Vector2(-38.5f, -16.5f), new Vector2(-36.2f, -19f), new Vector2(-29f, -19.3f), new Vector2(-19.4f, -22.6f), new Vector2(-20.2f, -27.5f), new Vector2(-19f, -31f), // round the garden
            new Vector2(-14f, -34f), new Vector2(0f, -35.5f),
            new Vector2(11f, -29f), new Vector2(11.5f, -24.3f), new Vector2(24.5f, -25f), // round the sheep
            new Vector2(27f, -27.2f), new Vector2(28.6f, -27.1f), new Vector2(32.6f, -23f), new Vector2(31.5f, -18f), new Vector2(35.5f, -15f),
            new Vector2(38f, -14f), new Vector2(39.8f, -12f), new Vector2(40f, -7f),
        };

        /// <summary>
        /// On horseback along the western and the southern lane to the south-east gate, and back by the south side
        /// of the market: in the north and the south-east the houses leave no room for a mount. It keeps away from
        /// where the player starts (-16, -26): they wait for one who stands in their way.
        /// </summary>
        public static readonly Vector2[] RidingRound =
        {
            new Vector2(-14f, -33f), new Vector2(2f, -32f), new Vector2(10.5f, -23.4f), new Vector2(21.5f, -23.6f), new Vector2(10.5f, -20.5f),
            new Vector2(9f, -18f), new Vector2(5.5f, -10.5f), new Vector2(2.5f, -9.8f), new Vector2(-8f, -15.5f), new Vector2(-16.5f, -21f),
            new Vector2(-21.2f, -20.8f), new Vector2(-26.8f, -18.7f), new Vector2(-28.2f, -17f), new Vector2(-27.5f, -12f), new Vector2(-31.5f, -7.5f),
            new Vector2(-36f, -7.7f), new Vector2(-38f, -11.3f), new Vector2(-39.6f, -12.6f), new Vector2(-40.6f, -14f), new Vector2(-39.6f, -16.3f), new Vector2(-36.5f, -19.5f),
            new Vector2(-29.3f, -19.2f), new Vector2(-26f, -20.05f), new Vector2(-17.6f, -22.4f), new Vector2(-19.6f, -27.5f), new Vector2(-19f, -30.8f), // round the garden, on the other side of the lane
        };

        /// <summary>On horseback over the roads south of the town, round the fenced fields.</summary>
        public static readonly Vector2[] SouthernRound =
        {
            new Vector2(-37f, -58f), new Vector2(-24f, -52f), new Vector2(0f, -50f), new Vector2(26f, -49f),
            new Vector2(44f, -56f), new Vector2(43f, -72f), new Vector2(24f, -80f), new Vector2(-36f, -80f),
        };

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
