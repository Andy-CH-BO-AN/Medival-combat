using System.Collections.Generic;
using MedievalCombat.Combat;
using UnityEngine;
using UnityEngine.Rendering;
using L = MedievalCombat.Arena.TownLayout;

namespace MedievalCombat.Arena
{
    /// <summary>The land, the fjord, the mountains round it, and the wall that keeps walkers in.</summary>
    public sealed partial class VikingTown
    {
        private const int GroundSamples = 513;
        private const int SplatSamples = 1024;
        private const float TopOfTheHills = 90f;
        private const float WaterCell = 4f;

        private void BuildGround()
        {
            const float step = L.Size / (GroundSamples - 1);
            var heights = new float[GroundSamples, GroundSamples];
            for (int j = 0; j < GroundSamples; j++)
            {
                for (int i = 0; i < GroundSamples; i++)
                {
                    heights[j, i] = (L.Height(i * step - L.HalfSize, j * step - L.HalfSize) - L.SeaBed) / TopOfTheHills;
                }
            }

            TerrainData data = Keep(new TerrainData { name = "Town", hideFlags = HideFlags.DontSave });
            data.heightmapResolution = GroundSamples;
            data.size = new Vector3(L.Size, TopOfTheHills, L.Size);
            data.SetHeights(0, 0, heights);
            data.terrainLayers = layers;
            data.alphamapResolution = SplatSamples;
            data.baseMapResolution = 1024;
            data.SetAlphamaps(0, 0, Splat(data));

            GameObject go = Child("Ground");
            go.transform.localPosition = new Vector3(-L.HalfSize, L.SeaBed, -L.HalfSize);
            go.AddComponent<Surface>().Kind = SurfaceKind.Dirt;
            _terrain = go.AddComponent<Terrain>();
            _terrain.terrainData = data;
            _terrain.materialTemplate = ground;
            _terrain.drawInstanced = false;
            _terrain.heightmapPixelError = 4f;
            _terrain.basemapDistance = 1000f;
            _terrain.shadowCastingMode = ShadowCastingMode.On;
            _terrain.reflectionProbeUsage = ReflectionProbeUsage.Off;
            go.AddComponent<TerrainCollider>().terrainData = data;
        }

        private static float[,,] Splat(TerrainData data)
        {
            var splat = new float[SplatSamples, SplatSamples, 4];
            for (int j = 0; j < SplatSamples; j++)
            {
                for (int i = 0; i < SplatSamples; i++)
                {
                    float u = (i + 0.5f) / SplatSamples, v = (j + 0.5f) / SplatSamples;
                    float x = u * L.Size - L.HalfSize, z = v * L.Size - L.HalfSize;
                    float height = data.GetInterpolatedHeight(u, v) + L.SeaBed, steep = 1f - data.GetInterpolatedNormal(u, v).y;
                    float patches = L.Noise(x, z, 2.3f, 5f) - 0.5f, broad = L.Noise(x, z, 9f, 15f) - 0.5f;

                    float track = 0f;
                    if (Mathf.Abs(x) < 170f && z > -100f && z < 140f)
                    {
                        track = L.Trodden(x, z, out float across);
                        // Wheels cut through to the mud, the ridge between them keeps its snow.
                        float rut = Mathf.Exp(-Mathf.Pow((Mathf.Abs(across) - 0.42f) * 5.5f, 2f));
                        bool square = x * x + z * z < L.SquareRadius * L.SquareRadius;
                        track *= square ? 0.5f + 0.5f * broad + 0.7f * patches : 0.45f + 0.65f * rut + 0.7f * patches;
                        track = Mathf.Clamp01(track);
                    }

                    float shore = 1f - Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(L.SeaLevel + 0.55f, L.SeaLevel + 1.15f, height + patches * 0.9f + broad * 0.8f));
                    float rock = Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(0.16f, 0.32f, steep + broad * 0.12f));
                    float snow = 1f;
                    snow *= 1f - rock;
                    float rest = snow * (1f - shore);
                    splat[j, i, 2] = shore * (1f - rock);
                    splat[j, i, 3] = rock;
                    splat[j, i, 1] = rest * track;
                    splat[j, i, 0] = rest * (1f - track);
                }
            }

            return splat;
        }

        // ------------------------------------------------------------------ the fjord

        private void BuildWater()
        {
            var sea = new TownMesh();
            var depth = new Dictionary<(int, int), int>();
            int n = Mathf.RoundToInt(L.Size / WaterCell);
            int Corner(int i, int j)
            {
                if (!depth.TryGetValue((i, j), out int at))
                {
                    float x = i * WaterCell - L.HalfSize, z = j * WaterCell - L.HalfSize;
                    float deep = Mathf.Clamp01((L.SeaLevel - L.Height(x, z)) / 5f);
                    at = sea.Vertex(new Vector3(x, L.SeaLevel, z), Vector3.up, Vector2.zero, TownMesh.Paint(new Color(deep * 2f, 0f, 0f), 0f));
                    depth[(i, j)] = at;
                }

                return at;
            }

            for (int j = 0; j < n; j++)
            {
                for (int i = 0; i < n; i++)
                {
                    float x = (i + 0.5f) * WaterCell - L.HalfSize, z = (j + 0.5f) * WaterCell - L.HalfSize;
                    if (L.Inland(x, z) < 14f)
                    {
                        int a = Corner(i, j), b = Corner(i, j + 1), c = Corner(i + 1, j + 1), d = Corner(i + 1, j);
                        sea.Triangle(a, b, c);
                        sea.Triangle(a, c, d);
                    }
                }
            }

            // Out to the horizon.
            Color32 open = TownMesh.Paint(new Color(2f, 0f, 0f), 0f);
            const float far = 1900f, h = L.HalfSize;
            foreach (Rect r in new[]
                     {
                         Rect.MinMaxRect(-far, -far, far, -h), Rect.MinMaxRect(h, -h, far, h),
                         Rect.MinMaxRect(-far, h, far, far), Rect.MinMaxRect(-far, -h, -h, h),
                     })
            {
                sea.Quad(new Vector3(r.xMin, L.SeaLevel, r.yMin), new Vector3(r.xMin, L.SeaLevel, r.yMax), new Vector3(r.xMax, L.SeaLevel, r.yMax),
                    new Vector3(r.xMax, L.SeaLevel, r.yMin), open);
            }

            MeshRenderer shown = Show("Water", Keep(sea.ToMesh("Water")), water);
            shown.shadowCastingMode = ShadowCastingMode.Off;
            BuildMountains();
        }

        /// <summary>
        /// The fjord's far walls, all round but for the open sea in the south-east; the terrain's own
        /// hills run up into them.
        /// </summary>
        private void BuildMountains()
        {
            var range = new TownMesh();
            const int around = 220, up = 26;
            Vector3 Slope(float u, float v)
            {
                float angle = Mathf.Lerp(-8f, 262f, u) * Mathf.Deg2Rad; // from the east, round by north and west, to the south
                float cut = Mathf.SmoothStep(0f, 1f, Mathf.Clamp01(Mathf.Min(u, 1f - u) * 9f));
                float a = angle * 180f;
                float near = 238f + 40f * L.Noise(a, 0f, 60f, 1f) + (angle < 1.2f ? 330f * Mathf.SmoothStep(1f, 0f, angle / 1.2f) : 0f);
                float far = near + 560f;
                float r = Mathf.Lerp(near, far, v);
                float x = Mathf.Cos(angle) * r, z = Mathf.Sin(angle) * r;
                float ridge = 1f - Mathf.Abs(L.Noise(x, z, 190f, 8f) * 2f - 1f);
                float fine = 1f - Mathf.Abs(L.Noise(x, z, 62f, 17f) * 2f - 1f);
                float height = Mathf.Pow(v, 0.85f) * (110f + 190f * ridge + 60f * fine) * cut;
                return new Vector3(x, L.SeaLevel - 4f + height, z);
            }

            range.Surface(around, up, Slope, (u, v) => TownMesh.Paint(new Color(0.7f, 0.74f, 0.8f), 0.95f), flip: true);
            MeshRenderer shown = Show("Mountains", Keep(range.ToMesh("Mountains")), MaterialFor(Part.Mountain));
            shown.shadowCastingMode = ShadowCastingMode.Off;
        }

        // ------------------------------------------------------------------ the edge

        /// <summary>
        /// An invisible wall along the line where <see cref="TownLayout.Walkable"/> ends (marching
        /// squares): the woods' edge, waist-deep water and the sides of the piers.
        /// </summary>
        private void BuildBounds()
        {
            const float cell = 1f, reach = 168f;
            int n = Mathf.RoundToInt(2f * reach / cell);
            var free = new float[n + 1, n + 1];
            for (int j = 0; j <= n; j++)
            {
                for (int i = 0; i <= n; i++)
                {
                    free[i, j] = L.Walkable(i * cell - reach, j * cell - reach);
                }
            }

            var wall = new TownMesh();
            var cut = new List<Vector2>(4);
            for (int j = 0; j < n; j++)
            {
                for (int i = 0; i < n; i++)
                {
                    float a = free[i, j], b = free[i + 1, j], c = free[i + 1, j + 1], d = free[i, j + 1];
                    bool any = a > 0f || b > 0f || c > 0f || d > 0f, all = a > 0f && b > 0f && c > 0f && d > 0f;
                    if (!any || all)
                    {
                        continue;
                    }

                    var corner = new Vector2(i * cell - reach, j * cell - reach);
                    cut.Clear();
                    Cross(a, b, corner, Vector2.right * cell, cut);
                    Cross(b, c, corner + Vector2.right * cell, Vector2.up * cell, cut);
                    Cross(c, d, corner + Vector2.one * cell, Vector2.left * cell, cut);
                    Cross(d, a, corner + Vector2.up * cell, Vector2.down * cell, cut);
                    for (int k = 0; k + 1 < cut.Count; k += 2)
                    {
                        Fence(wall, cut[k], cut[k + 1], -8f, 60f);
                    }
                }
            }

            Wall("Bounds", wall);
        }

        /// <summary>Nobody rides into the fjord, onto a pier or into the hall.</summary>
        private void LimitRiding()
        {
            var limits = _generated.gameObject.AddComponent<RidingLimits>();
            limits.Water(L.SeaLevel);
            limits.Close(L.Hall.Position + Vector3.up * 3f, L.Hall.Rotation, new Vector3(L.Hall.Length, 8f, L.Hall.Width));
            limits.CloseTowers();
            foreach (L.Pier pier in L.Piers)
            {
                // From where the boards leave the bank.
                Vector2 way = pier.To - pier.From;
                float from = 0f;
                while (from < 1f && L.Height(pier.From.x + way.x * from, pier.From.y + way.y * from) > L.PierHeight + 0.1f)
                {
                    from += 0.01f;
                }

                Vector2 middle = pier.From + way * ((from + 1f) * 0.5f);
                limits.Close(new Vector3(middle.x, L.PierHeight, middle.y), Quaternion.LookRotation(new Vector3(way.x, 0f, way.y)),
                    new Vector3(pier.Half * 2f + 0.6f, 1.2f, way.magnitude * (1f - from)));
            }
        }

        private static void Cross(float a, float b, Vector2 at, Vector2 way, List<Vector2> cut)
        {
            if (a > 0f != b > 0f)
            {
                cut.Add(at + way * (a / (a - b)));
            }
        }

        private static void Fence(TownMesh wall, Vector2 a, Vector2 b, float low, float high) =>
            wall.Sheet(new Vector3(a.x, low, a.y), new Vector3(b.x, low, b.y), new Vector3(b.x, high, b.y), new Vector3(a.x, high, a.y), default);

        private void Wall(string name, TownMesh wall)
        {
            GameObject go = Child(name);
            go.AddComponent<InvisibleWall>();
            go.AddComponent<MeshCollider>().sharedMesh = Keep(wall.ToCollisionMesh(name));
        }
    }
}
