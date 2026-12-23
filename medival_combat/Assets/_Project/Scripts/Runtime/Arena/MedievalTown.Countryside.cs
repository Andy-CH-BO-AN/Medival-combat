using System;
using UnityEngine;
using L = MedievalCombat.Arena.MedievalTownLayout;

namespace MedievalCombat.Arena
{
    public sealed partial class MedievalTown
    {
        // ------------------------------------------------------------------ terrain, dirt roads & river water

        private void BuildTerrainAndRoads(System.Random random)
        {
            MeshBuilder grass = Mesh(Part.Grass);
            MeshBuilder dirt = Mesh(Part.Dirt);
            MeshBuilder water = Mesh(Part.Water);

            // Sculpted countryside terrain grid: non-uniform spacing packs ~2.2 m cells across the
            // village & riverbanks so banks and hills are smooth without exploding vertex counts.
            const int cells = 112;
            var coords = new float[cells + 1];
            for (int i = 0; i <= cells; i++)
            {
                float s = -1f + 2f * i / cells; // [-1, 1]
                // Smooth cubic stretch: denser near the town/river, wider on the outer hills.
                coords[i] = L.TerrainHalfSize * (0.48f * s + 0.52f * s * s * s);
            }

            var heights = new float[cells + 1, cells + 1];
            var normals = new Vector3[cells + 1, cells + 1];

            for (int iz = 0; iz <= cells; iz++)
            {
                float z = coords[iz];
                for (int ix = 0; ix <= cells; ix++)
                {
                    float x = coords[ix];
                    heights[ix, iz] = L.TerrainHeight(x, z);
                }
            }

            for (int iz = 0; iz <= cells; iz++)
            {
                for (int ix = 0; ix <= cells; ix++)
                {
                    int x0 = Mathf.Max(0, ix - 1), x1 = Mathf.Min(cells, ix + 1);
                    int z0 = Mathf.Max(0, iz - 1), z1 = Mathf.Min(cells, iz + 1);
                    float dhdx = (heights[x1, iz] - heights[x0, iz]) / Mathf.Max(0.01f, coords[x1] - coords[x0]);
                    float dhdz = (heights[ix, z1] - heights[ix, z0]) / Mathf.Max(0.01f, coords[z1] - coords[z0]);
                    normals[ix, iz] = new Vector3(-dhdx, 1f, -dhdz).normalized;
                }
            }

            for (int iz = 0; iz < cells; iz++)
            {
                float z0 = coords[iz], z1 = coords[iz + 1];
                for (int ix = 0; ix < cells; ix++)
                {
                    float x0 = coords[ix], x1 = coords[ix + 1];
                    Vector3 a = new Vector3(x0, heights[ix, iz], z0);
                    Vector3 b = new Vector3(x1, heights[ix + 1, iz], z0);
                    Vector3 c = new Vector3(x1, heights[ix + 1, iz + 1], z1);
                    Vector3 d = new Vector3(x0, heights[ix, iz + 1], z1);
                    Vector3 na = normals[ix, iz], nb = normals[ix + 1, iz], nc = normals[ix + 1, iz + 1], nd = normals[ix, iz + 1];
                    Vector2 uv0 = new Vector2(x0, z0), uv1 = new Vector2(x1, z1);

                    float mx = (x0 + x1) * 0.5f, mz = (z0 + z1) * 0.5f;
                    bool inRiverBed = L.RiverDistance(mx, mz) < L.RiverHalfWidth + L.BankWidth * 0.55f;
                    MeshBuilder target = inRiverBed ? dirt : grass;
                    target.Quad(a, b, c, d, na, nb, nc, nd, Vector3.up, uv0, uv1);

                    // Full walkable terrain collider tagged SurfaceKind.Dirt.
                    _colDirt.Quad(a, b, c, d, na, nb, nc, nd, Vector3.up, uv0, uv1);
                }
            }

            // Crisp packed-dirt central market square, inner lane, and radial country roads layered
            // just above the level ground (y = +0.015 m) so road edges read cleanly without z-fighting.
            BuildMarketDirtSurface(dirt);
            BuildRoadRibbon(dirt, new Vector2(-3f, -8f), new Vector2(-24f, -38f), 4.8f);
            BuildRoadRibbon(dirt, new Vector2(-24f, -38f), new Vector2(-62f, -92f), 4.4f);
            BuildRoadRibbon(dirt, new Vector2(4f, -8f), new Vector2(28f, -35f), 4.8f);
            BuildRoadRibbon(dirt, new Vector2(28f, -35f), new Vector2(72f, -86f), 4.4f);
            BuildRoadRibbon(dirt, new Vector2(10f, 1.5f), new Vector2(L.BridgeCenter.x - 10.5f, L.BridgeZ), 4.4f);
            BuildRoadRibbon(dirt, new Vector2(L.BridgeCenter.x + 10.5f, L.BridgeZ), new Vector2(125f, 18f), 4.2f);
            BuildRoadRibbon(dirt, new Vector2(-8f, 8f), new Vector2(-32f, 29f), 4.0f);
            BuildRoadRibbon(dirt, new Vector2(-32f, 29f), new Vector2(-85f, 82f), 3.8f);
            BuildRoadRibbon(dirt, new Vector2(4f, 8f), new Vector2(6f, 16f), 3.4f); // church approach
            BuildInnerRingRoad(dirt);

            // Winding river water ribbon following RiverCenterX(z), tucked cleanly inside the sculpted banks.
            // Subdivide across the river width (4 strips) so the vertex swell ripples smoothly across the channel.
            const int riverSegs = 160;
            const int across = 4;
            const float zMin = -180f, zMax = 180f;
            float waterW = L.RiverHalfWidth + L.BankWidth * 0.42f;
            for (int i = 0; i < riverSegs; i++)
            {
                float z0 = Mathf.Lerp(zMin, zMax, i / (float)riverSegs);
                float z1 = Mathf.Lerp(zMin, zMax, (i + 1) / (float)riverSegs);
                float x0 = L.RiverCenterX(z0), x1 = L.RiverCenterX(z1);
                Vector3 t0 = L.RiverTangent(z0), t1 = L.RiverTangent(z1);
                Vector3 n0 = new Vector3(-t0.z, 0f, t0.x).normalized;
                Vector3 n1 = new Vector3(-t1.z, 0f, t1.x).normalized;
                if (n0.x < 0f) n0 = -n0;
                if (n1.x < 0f) n1 = -n1;

                for (int s = 0; s < across; s++)
                {
                    float f0 = -1f + 2f * s / across;
                    float f1 = -1f + 2f * (s + 1) / across;
                    Vector3 a = new Vector3(x0, L.WaterSurfaceY, z0) + n0 * (f0 * waterW);
                    Vector3 b = new Vector3(x0, L.WaterSurfaceY, z0) + n0 * (f1 * waterW);
                    Vector3 c = new Vector3(x1, L.WaterSurfaceY, z1) + n1 * (f1 * waterW);
                    Vector3 d = new Vector3(x1, L.WaterSurfaceY, z1) + n1 * (f0 * waterW);
                    water.Quad(a, b, c, d, Vector3.up, Vector3.up, Vector3.up, Vector3.up, Vector3.up,
                        new Vector2((f0 + 1f) * waterW, z0), new Vector2((f1 + 1f) * waterW, z1));
                }
            }

            // Natural river boulders & stones partially submerged along the shallow banks and near the bridge/mill
            // so the depth-based water foam swirls organically around them.
            MeshBuilder stone = Mesh(Part.StoneWall);
            for (int i = 0; i < 48; i++)
            {
                float rz = -55f + (float)random.NextDouble() * 135f;
                if (Mathf.Abs(rz - L.BridgeZ) < 4.5f) continue; // keep clear under the bridge road
                float side = random.NextDouble() > 0.5 ? 1f : -1f;
                float off = L.RiverHalfWidth + (float)(random.NextDouble() - 0.35) * 2.4f;
                Vector3 tang = L.RiverTangent(rz);
                Vector3 perp = new Vector3(-tang.z, 0f, tang.x).normalized;
                if (perp.x < 0f) perp = -perp;
                Vector3 rp = new Vector3(L.RiverCenterX(rz), 0f, rz) + perp * (side * off);
                rp.y = L.TerrainHeight(rp.x, rp.z) + 0.12f;
                float rx = 0.45f + (float)random.NextDouble() * 0.75f;
                float ry = 0.28f + (float)random.NextDouble() * 0.42f;
                float rzRad = 0.45f + (float)random.NextDouble() * 0.75f;
                stone.Ellipsoid(rp, new Vector3(rx, ry, rzRad), 4, 7);
            }
        }

        private static void BuildMarketDirtSurface(MeshBuilder dirt)
        {
            // Organic rounded central plaza covering the market square.
            const int rings = 32;
            Vector3 center = new Vector3(0f, 0.016f, 0f);
            for (int i = 0; i < rings; i++)
            {
                float a0 = i * Mathf.PI * 2f / rings;
                float a1 = (i + 1) * Mathf.PI * 2f / rings;
                float r0 = 1f + 0.08f * Mathf.Sin(a0 * 3f + 0.4f);
                float r1 = 1f + 0.08f * Mathf.Sin(a1 * 3f + 0.4f);
                Vector3 p0 = new Vector3(Mathf.Cos(a0) * (L.MarketHalfX + 3.2f) * r0, 0.016f, Mathf.Sin(a0) * (L.MarketHalfZ + 3.0f) * r0);
                Vector3 p1 = new Vector3(Mathf.Cos(a1) * (L.MarketHalfX + 3.2f) * r1, 0.016f, Mathf.Sin(a1) * (L.MarketHalfZ + 3.0f) * r1);
                dirt.Triangle(center, p1, p0, Vector3.up);
            }
        }

        private static void BuildRoadRibbon(MeshBuilder dirt, Vector2 start, Vector2 end, float width)
        {
            float dist = Vector2.Distance(start, end);
            int segs = Mathf.Max(4, Mathf.CeilToInt(dist / 3.5f));
            Vector2 dir = (end - start).normalized;
            Vector2 perp = new Vector2(-dir.y, dir.x) * (width * 0.5f);

            for (int i = 0; i < segs; i++)
            {
                float t0 = i / (float)segs, t1 = (i + 1) / (float)segs;
                Vector2 m0 = Vector2.Lerp(start, end, t0);
                Vector2 m1 = Vector2.Lerp(start, end, t1);
                // Slight natural curve wobble outside the town.
                float wob0 = Mathf.Sin(t0 * Mathf.PI) * 1.1f;
                float wob1 = Mathf.Sin(t1 * Mathf.PI) * 1.1f;
                Vector2 p0 = m0 + perp.normalized * wob0;
                Vector2 p1 = m1 + perp.normalized * wob1;

                Vector3 Lift(Vector2 v) => new Vector3(v.x, Mathf.Max(0f, L.TerrainHeight(v.x, v.y)) + 0.03f, v.y);
                Vector3 a = Lift(p0 - perp), b = Lift(p0 + perp), c = Lift(p1 + perp), d = Lift(p1 - perp);
                dirt.Quad(a, b, c, d, Vector3.up, Vector3.up, Vector3.up, Vector3.up, Vector3.up,
                    new Vector2(0f, t0 * dist), new Vector2(width, t1 * dist));
            }
        }

        private static void BuildInnerRingRoad(MeshBuilder dirt)
        {
            const int segs = 64;
            const float halfW = 1.85f;
            const float rx = 38.5f, rz = 34.5f;
            for (int i = 0; i < segs; i++)
            {
                float a0 = i * Mathf.PI * 2f / segs;
                float a1 = (i + 1) * Mathf.PI * 2f / segs;
                Vector3 p0 = new Vector3(rx * Mathf.Cos(a0), 0.015f, rz * Mathf.Sin(a0));
                Vector3 p1 = new Vector3(rx * Mathf.Cos(a1), 0.015f, rz * Mathf.Sin(a1));
                Vector3 n0 = new Vector3(Mathf.Cos(a0), 0f, Mathf.Sin(a0)).normalized;
                Vector3 n1 = new Vector3(Mathf.Cos(a1), 0f, Mathf.Sin(a1)).normalized;
                dirt.Quad(p0 - n0 * halfW, p0 + n0 * halfW, p1 + n1 * halfW, p1 - n1 * halfW, Vector3.up);
            }
        }

        // ------------------------------------------------------------------ farms, gardens, fences & livestock

        private void BuildFarmsAndPastures(System.Random random)
        {
            MeshBuilder timber = Mesh(Part.Timber);
            MeshBuilder wood = Mesh(Part.WoodPlanks);
            MeshBuilder darkDirt = Mesh(Part.DirtDark);
            MeshBuilder cropGreen = Mesh(Part.CropGreen);

            // ---- 1. Patchwork crop fields across the rolling countryside (matches upper & outer reference image!) ----
            var fields = new (float cx, float cz, float yaw, float w, float d, Part mat)[]
            {
                // Northern hillside patchwork behind the village & river
                (-48f,  72f,  12f, 22f, 15f, Part.WheatField),
                (-24f,  76f,  10f, 20f, 16f, Part.CropGreen),
                ( -4f,  92f,  14f, 18f, 15f, Part.DirtDark),
                ( 28f,  86f, -15f, 24f, 14f, Part.WheatField),
                ( 52f,  76f, -18f, 22f, 15f, Part.CropGreen),
                ( 72f,  62f, -16f, 20f, 14f, Part.WheatField),
                ( 90f,  46f, -12f, 22f, 16f, Part.DirtDark),
                // Western garden plots outside the west palisade (visible on far left of reference)
                (-66f, -10f,   8f, 18f, 16f, Part.CropGreen),
                (-68f, -30f,  10f, 18f, 15f, Part.DirtDark),
                (-74f,  12f,   5f, 16f, 14f, Part.WheatField),
                // Foreground SE vegetable plots outside the SE gate (visible bottom-right of reference)
                ( 32f, -64f, -22f, 16f, 14f, Part.DirtDark),
                ( 48f, -58f, -22f, 16f, 14f, Part.CropGreen),
            };

            foreach ((float cx, float cz, float yaw, float w, float d, Part mat) in fields)
            {
                BuildCropField(new Vector2(cx, cz), yaw, w, d, Mesh(mat), timber);
            }

            // ---- 2. Inside-town vegetable gardens (raised dark soil rows with leafy crops) ----
            var gardens = new (float x, float z, float yaw, float w, float d)[]
            {
                (-25.5f, -24.5f, 20f, 7.2f, 4.8f),
                ( 31.5f,  -1.2f, 12f, 5.4f, 4.4f),
                (-33.5f,  18.5f, -22f, 5.8f, 4.2f),
            };
            foreach ((float x, float z, float yaw, float w, float d) in gardens)
            {
                BuildGardenPatch(new Vector3(x, 0f, z), yaw, w, d, darkDirt, cropGreen, wood);
            }

            // ---- 3. SE Sheep Pen inside the palisade (matches foreground-right of reference!) ----
            Vector3 penA = new Vector3(11.5f, 0f, -33.5f);
            Vector3 penB = new Vector3(23.5f, 0f, -32.2f);
            Vector3 penC = new Vector3(24.8f, 0f, -24.5f);
            Vector3 penD = new Vector3(12.2f, 0f, -25.2f);
            BuildFenceRun(wood, timber, penA, penB, collide: true);
            BuildFenceRun(wood, timber, penB, penC, collide: true);
            BuildFenceRun(wood, timber, penC, penD, collide: true);
            BuildFenceRun(wood, timber, penD, penA, collide: true);

            // 9 fluffy white sheep grazing inside the SE pen.
            for (int i = 0; i < 9; i++)
            {
                float sx = 13.5f + (float)random.NextDouble() * 9.5f;
                float sz = -32.0f + (float)random.NextDouble() * 6.0f;
                AddSheep(new Vector3(sx, 0f, sz), (float)random.NextDouble() * 360f);
            }

            // ---- 4. Outside roadside wooden rail fences & grazing pastures ----
            BuildFenceRun(wood, timber, new Vector3(-28f, 0f, -43f), new Vector3(-56f, 0f, -78f));
            BuildFenceRun(wood, timber, new Vector3(34f, 0f, -40f), new Vector3(64f, 0f, -76f));
            BuildFenceRun(wood, timber, new Vector3(14f, 0f, -49f), new Vector3(42f, 0f, -55f));
            BuildFenceRun(wood, timber, new Vector3(-52f, 0f, -20f), new Vector3(-56f, 0f, 16f));

            // Grazing cattle outside SE gate and across the east river pasture (just like the reference!).
            var cattleSpots = new (float x, float z, float yaw)[]
            {
                (56f, -32f, 40f), (61f, -27f, -25f), (64f, -36f, 120f), (52f, -39f, 80f),
                (74f, 26f, -40f), (80f, 30f, 15f), (76f, 36f, 110f), (85f, 24f, -85f),
            };
            foreach ((float cx, float cz, float yaw) in cattleSpots)
            {
                float y = L.TerrainHeight(cx, cz);
                AddCow(new Vector3(cx, y, cz), yaw, random);
            }

            // Distant meadow sheep on the NW pasture.
            for (int i = 0; i < 7; i++)
            {
                float sx = -62f - (float)random.NextDouble() * 22f;
                float sz = 28f + (float)random.NextDouble() * 24f;
                AddSheep(new Vector3(sx, L.TerrainHeight(sx, sz), sz), (float)random.NextDouble() * 360f);
            }
        }

        private void BuildCropField(Vector2 center, float yaw, float width, float depth, MeshBuilder fieldMesh, MeshBuilder timber)
        {
            Quaternion rot = Quaternion.Euler(0f, yaw, 0f);
            Vector3 X = rot * Vector3.right;
            Vector3 Z = rot * Vector3.forward;

            // Drape a 12x12 grid flush over the hillside terrain so fields hug every slope cleanly.
            const int nx = 12, nz = 12;
            for (int iz = 0; iz < nz; iz++)
            {
                float v0 = -depth * 0.5f + depth * iz / nz;
                float v1 = -depth * 0.5f + depth * (iz + 1) / nz;
                for (int ix = 0; ix < nx; ix++)
                {
                    float u0 = -width * 0.5f + width * ix / nx;
                    float u1 = -width * 0.5f + width * (ix + 1) / nx;

                    Vector3 Sample(float u, float v)
                    {
                        Vector3 p = new Vector3(center.x, 0f, center.y) + X * u + Z * v;
                        p.y = L.TerrainHeight(p.x, p.z) + 0.18f;
                        return p;
                    }

                    Vector3 a = Sample(u0, v0), b = Sample(u1, v0), c = Sample(u1, v1), d = Sample(u0, v1);
                    Vector3 n = Vector3.Cross(c - a, b - a).normalized;
                    if (n.y < 0f) n = -n;
                    fieldMesh.Quad(a, b, c, d, n, n, n, n, n, new Vector2(u0, v0), new Vector2(u1, v1));
                }
            }

            // Wooden fence along two edges of the field.
            Vector3 c0 = new Vector3(center.x, 0f, center.y) - X * (width * 0.5f) - Z * (depth * 0.5f);
            Vector3 c1 = new Vector3(center.x, 0f, center.y) + X * (width * 0.5f) - Z * (depth * 0.5f);
            Vector3 c2 = new Vector3(center.x, 0f, center.y) + X * (width * 0.5f) + Z * (depth * 0.5f);
            BuildFenceRun(timber, timber, c0, c1);
            BuildFenceRun(timber, timber, c1, c2);
        }

        private void BuildGardenPatch(Vector3 center, float yaw, float width, float depth,
            MeshBuilder soil, MeshBuilder greens, MeshBuilder wood)
        {
            Quaternion rot = Quaternion.Euler(0f, yaw, 0f);
            Vector3 X = rot * Vector3.right;
            Vector3 Z = rot * Vector3.forward;

            soil.Box(center + Vector3.up * 0.06f, new Vector3(width, 0.12f, depth), rot);
            int rows = Mathf.Max(3, Mathf.FloorToInt(depth / 0.85f));
            for (int r = 0; r < rows; r++)
            {
                float lz = -depth * 0.4f + depth * 0.8f * r / (rows - 1);
                int plants = Mathf.Max(4, Mathf.FloorToInt(width / 0.85f));
                for (int p = 0; p < plants; p++)
                {
                    float lx = -width * 0.42f + width * 0.84f * p / (plants - 1);
                    greens.Ellipsoid(center + X * lx + Z * lz + Vector3.up * 0.24f, new Vector3(0.24f, 0.17f, 0.24f), 3, 6);
                }
            }

            // Low wooden garden border fence.
            Vector3 a = center - X * (width * 0.52f) - Z * (depth * 0.52f);
            Vector3 b = center + X * (width * 0.52f) - Z * (depth * 0.52f);
            Vector3 c = center + X * (width * 0.52f) + Z * (depth * 0.52f);
            Vector3 d = center - X * (width * 0.52f) + Z * (depth * 0.52f);
            BuildFenceRun(wood, wood, a, b, height: 0.72f);
            BuildFenceRun(wood, wood, b, c, height: 0.72f);
            BuildFenceRun(wood, wood, c, d, height: 0.72f);
        }

        private void BuildFenceRun(MeshBuilder rail, MeshBuilder post, Vector3 start, Vector3 end,
            bool collide = false, float height = 1.05f)
        {
            float dist = Vector3.Distance(new Vector3(start.x, 0f, start.z), new Vector3(end.x, 0f, end.z));
            int spans = Mathf.Max(1, Mathf.RoundToInt(dist / 2.6f));
            for (int i = 0; i <= spans; i++)
            {
                Vector3 p = Vector3.Lerp(start, end, i / (float)spans);
                p.y = L.TerrainHeight(p.x, p.z);
                post.Box(p + Vector3.up * (height * 0.5f), new Vector3(0.11f, height, 0.11f));
                if (i < spans)
                {
                    Vector3 next = Vector3.Lerp(start, end, (i + 1) / (float)spans);
                    next.y = L.TerrainHeight(next.x, next.z);
                    Vector3 dir = next - p;
                    float len = dir.magnitude;
                    Quaternion q = Quaternion.LookRotation(new Vector3(-dir.z, 0f, dir.x), Vector3.up);
                    Vector3 mid = (p + next) * 0.5f;
                    rail.Box(mid + Vector3.up * (height * 0.82f), new Vector3(len, 0.08f, 0.06f), q);
                    rail.Box(mid + Vector3.up * (height * 0.44f), new Vector3(len, 0.08f, 0.06f), q);
                    if (collide)
                    {
                        _colWood.Box(mid + Vector3.up * (height * 0.5f), new Vector3(len, height, 0.2f), q);
                    }
                }
            }
        }

        private void AddSheep(Vector3 pos, float yaw)
        {
            Quaternion rot = Quaternion.Euler(0f, yaw, 0f);
            Vector3 fwd = rot * Vector3.forward;
            Vector3 right = rot * Vector3.right;
            MeshBuilder wool = Mesh(Part.Wool);
            MeshBuilder dark = Mesh(Part.Timber);

            // Fluffy wool torso.
            wool.Ellipsoid(pos + Vector3.up * 0.62f, new Vector3(0.34f, 0.30f, 0.48f), 4, 7);
            // Head & four legs.
            dark.Ellipsoid(pos + fwd * 0.52f + Vector3.up * 0.72f, new Vector3(0.13f, 0.14f, 0.18f), 3, 6);
            foreach (float sx in new[] { -0.15f, 0.15f })
            {
                foreach (float sz in new[] { -0.25f, 0.25f })
                {
                    dark.Cylinder(pos + right * sx + fwd * sz, Vector3.up, 0.045f, 0.04f, 0.45f, 5, caps: false);
                }
            }
        }

        private void AddCow(Vector3 pos, float yaw, System.Random random)
        {
            Quaternion rot = Quaternion.Euler(0f, yaw, 0f);
            Vector3 fwd = rot * Vector3.forward;
            Vector3 right = rot * Vector3.right;
            MeshBuilder body = Mesh(random.NextDouble() > 0.3 ? Part.Hide : Part.Wool);
            MeshBuilder dark = Mesh(Part.Timber);

            body.Ellipsoid(pos + Vector3.up * 1.15f, new Vector3(0.48f, 0.45f, 0.92f), 4, 8);
            body.Ellipsoid(pos + fwd * 0.98f + Vector3.up * 1.32f, new Vector3(0.22f, 0.24f, 0.34f), 3, 6);
            foreach (float sx in new[] { -0.24f, 0.24f })
            {
                foreach (float sz in new[] { -0.52f, 0.52f })
                {
                    dark.Cylinder(pos + right * sx + fwd * sz, Vector3.up, 0.075f, 0.065f, 0.88f, 5, caps: false);
                }
            }
        }

        // ------------------------------------------------------------------ branching LOD broadleaf trees & bushes (after PR #54)

        private const int TreeVariants = 3;
        private const float TreeFirstPersonFov = 70f;
        private const float TreeLodReferenceBias = 2f;

        private void BuildTreesAndForests(System.Random random)
        {
            Material barkMat = MaterialFor(Part.Bark);
            Material leafMat = leavesMaterial;
            if (barkMat == null || leafMat == null)
            {
                return;
            }

            // Build 3 seeded mesh variants × 3 LODs for Oak, TallOak and Bush (shared across all instances via GPU instancing).
            int kinds = Enum.GetValues(typeof(TownTreeMesh.Kind)).Length;
            var woodMeshes = new Mesh[kinds, TreeVariants, TownTreeMesh.Levels];
            var leafMeshes = new Mesh[kinds, TreeVariants, TownTreeMesh.Levels];
            for (int k = 0; k < kinds; k++)
            {
                for (int v = 0; v < TreeVariants; v++)
                {
                    for (int level = 0; level < TownTreeMesh.Levels; level++)
                    {
                        TownTreeMesh.Build((TownTreeMesh.Kind)k, 200 * k + v + 1, level, out Mesh w, out Mesh l);
                        woodMeshes[k, v, level] = w;
                        leafMeshes[k, v, level] = l;
                        _ownedMeshes.Add(w);
                        _ownedMeshes.Add(l);
                    }
                }
            }

            var plantsRoot = new GameObject("Trees") { hideFlags = HideFlags.DontSave };
            plantsRoot.transform.SetParent(_generated, false);
            int nextVariant = 0;

            void PlacePlant(Vector3 pos, float scale, TownTreeMesh.Kind kind, bool collide)
            {
                int k = (int)kind;
                int v = nextVariant++ % TreeVariants;
                bool bush = kind == TownTreeMesh.Kind.Bush;

                var go = new GameObject($"TownTree_{kind}") { hideFlags = HideFlags.DontSave };
                go.transform.SetParent(plantsRoot.transform, false);
                go.transform.SetPositionAndRotation(pos, Quaternion.Euler(0f, (float)random.NextDouble() * 360f, 0f));
                go.transform.localScale = Vector3.one * scale;

                var renderers = new Renderer[TownTreeMesh.Levels][];
                for (int level = 0; level < TownTreeMesh.Levels; level++)
                {
                    MeshRenderer leafy = MakeTreePart(go.transform, leafMeshes[k, v, level], leafMat);
                    renderers[level] = bush && level > 0
                        ? new Renderer[] { leafy }
                        : new Renderer[] { leafy, MakeTreePart(go.transform, woodMeshes[k, v, level], barkMat) };
                }

                float size = leafMeshes[k, v, 0].bounds.size.y;
                AttachTreeLod(go, renderers, size, size * 0.5f, 38f, 95f);

                if (collide && !bush)
                {
                    var trunk = go.AddComponent<CapsuleCollider>();
                    trunk.radius = 0.36f;
                    trunk.height = 4.6f;
                    trunk.center = Vector3.up * 2.0f;
                    go.AddComponent<MedievalCombat.Combat.Surface>().Kind = MedievalCombat.Combat.SurfaceKind.Wood;
                }
            }

            // ---- 1. Iconic village & riverside branching oaks (clear of buildings, roads & river water) ----
            var villageTrees = new (float x, float z, float scale, TownTreeMesh.Kind kind)[]
            {
                // Prominent spreading oak right beside the west churchyard gate (signature landmark of reference!)
                (  2.8f,  23.5f, 1.05f, TownTreeMesh.Kind.Oak),
                // Yard oaks tucked organically inside the village
                (-23.5f,   2.5f, 0.85f, TownTreeMesh.Kind.Oak),
                (-33.0f,  -4.5f, 0.90f, TownTreeMesh.Kind.TallOak),
                (-28.5f, -21.0f, 0.82f, TownTreeMesh.Kind.Oak),
                ( 29.5f, -15.5f, 0.88f, TownTreeMesh.Kind.Oak),
                ( 26.5f,  22.5f, 0.92f, TownTreeMesh.Kind.TallOak),
                ( 14.5f,  34.5f, 0.96f, TownTreeMesh.Kind.Oak),
                (-16.5f,  35.5f, 0.90f, TownTreeMesh.Kind.TallOak),
                // Riverside oaks lining dry banks near the bridge and watermill
                ( 56.5f,  44.5f, 1.00f, TownTreeMesh.Kind.Oak),
                ( 48.0f,  55.5f, 1.05f, TownTreeMesh.Kind.TallOak),
                ( 32.5f,  66.0f, 0.98f, TownTreeMesh.Kind.Oak),
                ( 68.0f,  35.5f, 1.00f, TownTreeMesh.Kind.Oak),
                ( 74.0f,  15.0f, 0.95f, TownTreeMesh.Kind.TallOak),
                ( 78.0f, -12.0f, 1.02f, TownTreeMesh.Kind.Oak),
                ( 48.0f, -24.0f, 0.88f, TownTreeMesh.Kind.Oak),
                (-48.0f,  16.0f, 0.98f, TownTreeMesh.Kind.TallOak),
                (-49.0f, -25.0f, 0.94f, TownTreeMesh.Kind.Oak),
            };

            foreach ((float x, float z, float s, TownTreeMesh.Kind kind) in villageTrees)
            {
                if (L.RiverDistance(x, z) < L.RiverHalfWidth + L.BankWidth + 1.0f)
                {
                    continue;
                }

                PlacePlant(new Vector3(x, L.TerrainHeight(x, z), z), s, kind, collide: true);
            }

            // ---- 2. Village & riverbank bushes for natural ground-level softening ----
            var bushes = new (float x, float z, float scale)[]
            {
                ( 1.2f,  21.5f, 1.1f), ( 5.5f,  28.5f, 1.0f), (23.5f,  24.8f, 1.15f),
                (-19.5f, -20.5f, 1.0f), (34.0f,  2.5f, 1.1f), (45.2f,  -4.5f, 1.2f),
                (46.8f,  14.2f, 1.15f), (68.5f,  -1.5f, 1.25f), (69.5f,  18.5f, 1.2f),
                (-46.5f, -12.0f, 1.2f), (-44.5f,  24.0f, 1.1f), ( 8.5f, -43.5f, 1.15f),
                (-14.5f, -44.2f, 1.1f), (36.5f, -34.0f, 1.2f),
            };
            foreach ((float x, float z, float s) in bushes)
            {
                if (L.RiverDistance(x, z) < L.RiverHalfWidth + 1.5f)
                {
                    continue;
                }

                PlacePlant(new Vector3(x, L.TerrainHeight(x, z), z), s, TownTreeMesh.Kind.Bush, collide: false);
            }

            // ---- 3. Lush hillside oak woodland groves framing the valley ----
            var groves = new (float cx, float cz, float radius, int count, float minScale, float maxScale)[]
            {
                (-105f,  95f, 46f, 40, 1.05f, 1.65f), // Top-left dense woodland
                ( -35f, 138f, 48f, 32, 1.15f, 1.75f), // Far northern ridge forest
                (  55f, 128f, 46f, 32, 1.15f, 1.75f), // North-east ridge woodland
                ( 118f,  72f, 44f, 40, 1.05f, 1.65f), // Top-right dense woodland (behind watermill)
                ( 128f,  -8f, 38f, 24, 1.00f, 1.55f), // Far east hillside woods
                (-115f,   5f, 38f, 22, 1.00f, 1.50f), // Far west woods
                ( -86f, -68f, 32f, 18, 0.95f, 1.45f), // Foreground SW corner woods
                (  96f, -66f, 32f, 16, 0.95f, 1.45f), // Far SE woods
            };

            foreach ((float cx, float cz, float rad, int count, float minS, float maxS) in groves)
            {
                for (int i = 0; i < count; i++)
                {
                    float a = (float)(random.NextDouble() * Mathf.PI * 2f);
                    float r = rad * Mathf.Sqrt((float)random.NextDouble());
                    float tx = cx + Mathf.Cos(a) * r;
                    float tz = cz + Mathf.Sin(a) * r;
                    if (L.InsideTown(tx, tz, -6f) || L.RiverDistance(tx, tz) < L.RiverHalfWidth + 3.8f || L.IsDirtRoad(tx, tz))
                    {
                        continue;
                    }

                    float s = minS + (float)random.NextDouble() * (maxS - minS);
                    TownTreeMesh.Kind kind = random.NextDouble() < 0.55 ? TownTreeMesh.Kind.Oak : TownTreeMesh.Kind.TallOak;
                    PlacePlant(new Vector3(tx, L.TerrainHeight(tx, tz), tz), s, kind, collide: false);
                }
            }
        }

        private static MeshRenderer MakeTreePart(Transform parent, Mesh mesh, Material material)
        {
            var go = new GameObject(mesh.name) { hideFlags = HideFlags.DontSave };
            go.transform.SetParent(parent, false);
            go.AddComponent<MeshFilter>().sharedMesh = mesh;
            var renderer = go.AddComponent<MeshRenderer>();
            renderer.sharedMaterial = material;
            renderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.On;
            renderer.lightProbeUsage = UnityEngine.Rendering.LightProbeUsage.Off;
            renderer.reflectionProbeUsage = UnityEngine.Rendering.ReflectionProbeUsage.Off;
            renderer.motionVectorGenerationMode = MotionVectorGenerationMode.Camera;
            return renderer;
        }

        private static void AttachTreeLod(GameObject go, Renderer[][] levels, float size, float middle, float d0, float d1)
        {
            var group = go.AddComponent<LODGroup>();
            float[] distances = { d0, d1, float.PositiveInfinity };
            var lods = new LOD[levels.Length];
            for (int i = 0; i < levels.Length; i++)
            {
                float h = float.IsPositiveInfinity(distances[i])
                    ? 0f
                    : Mathf.Min(0.999f, size * 0.5f * TreeLodReferenceBias / (distances[i] * Mathf.Tan(TreeFirstPersonFov * 0.5f * Mathf.Deg2Rad)));
                lods[i] = new LOD(h, levels[i]) { fadeTransitionWidth = i == 0 ? 0.3f : 0.2f };
            }

            group.fadeMode = LODFadeMode.CrossFade;
            group.animateCrossFading = false;
            group.SetLODs(lods);
            group.localReferencePoint = Vector3.up * middle;
            group.size = size;
        }
    }
}
