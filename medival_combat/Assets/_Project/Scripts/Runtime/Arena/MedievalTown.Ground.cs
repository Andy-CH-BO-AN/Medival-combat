using System;
using System.Collections.Generic;
using System.Threading.Tasks;
using UnityEngine;
using UnityEngine.Rendering;
using L = MedievalCombat.Arena.MedievalTownLayout;

namespace MedievalCombat.Arena
{
    /// <summary>
    /// The land under the town: one mesh whose vertex colours say where it is trodden, dug or wet
    /// (TownGround.shader blends them), the river, and everything low that grows on it.
    /// </summary>
    public sealed partial class MedievalTown
    {
        private const int GroundCells = 300;
        private const int FieldMapSize = 640;
        private const float MeadowReach = 160f;
        private const float MeadowChunk = 10f;
        private const float HighestGround = 40f;

        private static readonly int FieldMapId = Shader.PropertyToID("_FieldMap");
        private static readonly int FieldMapScaleId = Shader.PropertyToID("_FieldMapScale");

        private readonly struct Footprint
        {
            public readonly Vector2 Center;
            public readonly float Cos, Sin, HalfWidth, HalfDepth;
            public readonly bool Soil;

            public Footprint(Vector3 center, float yaw, float width, float depth, bool soil)
            {
                Center = new Vector2(center.x, center.z);
                Cos = Mathf.Cos(yaw * Mathf.Deg2Rad);
                Sin = Mathf.Sin(yaw * Mathf.Deg2Rad);
                (HalfWidth, HalfDepth, Soil) = (width * 0.5f, depth * 0.5f, soil);
            }

            /// <summary>How far outside a point is, metres; negative within.</summary>
            public float Gap(float x, float z)
            {
                float dx = x - Center.x, dz = z - Center.y;
                return Mathf.Max(Mathf.Abs(dx * Cos - dz * Sin) - HalfWidth, Mathf.Abs(dx * Sin + dz * Cos) - HalfDepth);
            }
        }

        private readonly List<Footprint> _footprints = new List<Footprint>();
        private float[] _groundAt;
        private float[,] _groundHeights;

        /// <summary>Notes where something stands, so grass keeps off and feet have worn the ground round it.</summary>
        private void Stand(Vector3 center, float yaw, float width, float depth, bool soil = false) =>
            _footprints.Add(new Footprint(center, yaw, width, depth, soil));

        /// <summary>Lays out the grid of heights that the ground, and all that stands on it, share.</summary>
        private void SurveyGround()
        {
            _footprints.Clear();
            const int n = GroundCells + 1;
            _groundAt = new float[n];
            _groundHeights = new float[n, n];
            for (int i = 0; i < n; i++)
            {
                // Finer in the town and at the river, coarser on the hills.
                float s = -1f + 2f * i / GroundCells;
                _groundAt[i] = L.TerrainHalfSize * (0.46f * s + 0.54f * s * s * s);
            }

            Parallel.For(0, n, iz =>
            {
                for (int ix = 0; ix < n; ix++)
                {
                    _groundHeights[ix, iz] = L.TerrainHeight(_groundAt[ix], _groundAt[iz]);
                }
            });
        }

        private int GroundCell(float at)
        {
            int i = Array.BinarySearch(_groundAt, at);
            return Mathf.Clamp(i >= 0 ? i : ~i - 1, 0, GroundCells - 1);
        }

        /// <summary>The height of the ground as it is drawn and walked on.</summary>
        private float Ground(float x, float z) => Ground(x, z, GroundCell(x), GroundCell(z));

        private float Ground(float x, float z, int ix, int iz)
        {
            float fx = Mathf.Clamp01((x - _groundAt[ix]) / (_groundAt[ix + 1] - _groundAt[ix])), fz = Mathf.Clamp01((z - _groundAt[iz]) / (_groundAt[iz + 1] - _groundAt[iz]));
            float a = _groundHeights[ix, iz], b = _groundHeights[ix + 1, iz], c = _groundHeights[ix + 1, iz + 1], d = _groundHeights[ix, iz + 1];
            return fx > fz ? a + fx * (b - a) + fz * (c - b) : a + fz * (d - a) + fx * (c - d);
        }

        private static float Step(float from, float to, float value)
        {
            float t = Mathf.Clamp01((value - from) / (to - from));
            return t * t * (3f - 2f * t);
        }

        /// <summary>What covers the ground: r trodden, g dug, b wet, a dry; and how tall grass stands there.</summary>
        private Color Cover(float x, float z, float y, out float grass)
        {
            float gap = L.RoadGap(x, z), rough = L.Noise(x, z, 5.3f), fine = L.Noise(x + 60f, z, 1.7f);
            bool inside = L.InsideTown(x, z);
            float bare = 1f - Step(-0.9f, 1.5f, gap);
            float worn = inside ? 0.16f + 0.42f * Step(0.5f, 0.85f, rough) : 0.12f * rough;
            float soil = 0f, nearest = float.PositiveInfinity, beds = float.PositiveInfinity;
            foreach (Footprint f in _footprints)
            {
                float d = f.Gap(x, z);
                if (f.Soil)
                {
                    beds = Mathf.Min(beds, d);
                }
                else
                {
                    nearest = Mathf.Min(nearest, d);
                }
            }

            worn = Mathf.Max(worn, 0.62f * (1f - Step(0.1f, 1.6f, nearest)));
            float inField = -10f;
            bool sown = false;
            foreach (L.Field field in L.Fields)
            {
                float d = field.Inside(x, z);
                if (d > inField)
                {
                    (inField, sown) = (d, field.Crop != L.Crop.Fallow);
                }
            }

            soil = Mathf.Max(Step(-0.5f, 0.35f, inField), 1f - Step(-0.1f, 0.25f, beds));
            float bank = Step(-0.02f, -0.3f, y);
            float river = L.RiverDistance(x, z) - L.RiverHalfWidth - L.BankWidth;
            float mud = Mathf.Max(Step(-0.12f, -0.4f, y), 0.55f * Step(0.7f, 0.92f, L.Noise(x, z + 90f, 2.6f)) * (1f - Step(-1.6f, -0.2f, gap)));
            bare = Mathf.Max(Mathf.Max(bare, worn), bank);

            float lush = 0.42f + 0.75f * rough + 0.25f * (fine - 0.5f);
            lush += 0.35f * (1f - Step(0f, 5f, river));                     // by the water
            lush *= inside ? 0.55f : 0.85f;                                 // trampled and grazed
            lush = Mathf.Max(lush, 0.75f * (1f - Step(0.05f, 0.55f, nearest)) * (0.4f + rough)); // nobody treads at a wall's foot
            grass = lush * Step(0.1f, 1.9f + 1.4f * fine, gap) * (1f - Step(-0.03f, -0.16f, y)) * Step(-0.15f, 0.02f, nearest);
            if (inside)
            {
                grass *= 1f - 0.8f * Step(0.45f, 0.75f, rough * 0.7f + fine * 0.3f);
            }

            grass = Mathf.Lerp(grass, sown ? TownGrassMesh.FieldGrowth : 0.12f * fine, soil);
            float dry = 0.28f + 0.55f * (L.Noise(x, z, 27f) - 0.5f) + 0.2f * (1f - Step(0.5f, 4f, gap)) - 0.22f * (1f - Step(0f, 7f, river));
            return new Color(Mathf.Clamp01(bare), Mathf.Clamp01(soil), Mathf.Clamp01(mud), Mathf.Clamp01(dry));
        }

        private void BuildGround()
        {
            const int n = GroundCells + 1;
            var vertices = new Vector3[n * n];
            var normals = new Vector3[n * n];
            var colors = new Color32[n * n];
            Parallel.For(0, n, iz =>
            {
                for (int ix = 0; ix < n; ix++)
                {
                    float x = _groundAt[ix], z = _groundAt[iz], y = _groundHeights[ix, iz];
                    int x0 = Math.Max(0, ix - 1), x1 = Math.Min(n - 1, ix + 1), z0 = Math.Max(0, iz - 1), z1 = Math.Min(n - 1, iz + 1);
                    vertices[iz * n + ix] = new Vector3(x, y, z);
                    normals[iz * n + ix] = new Vector3((_groundHeights[x0, iz] - _groundHeights[x1, iz]) / (_groundAt[x1] - _groundAt[x0]), 1f,
                        (_groundHeights[ix, z0] - _groundHeights[ix, z1]) / (_groundAt[z1] - _groundAt[z0])).normalized;
                    colors[iz * n + ix] = Cover(x, z, y, out _);
                }
            });

            var triangles = new int[GroundCells * GroundCells * 6];
            for (int iz = 0, t = 0; iz < GroundCells; iz++)
            {
                for (int ix = 0; ix < GroundCells; ix++)
                {
                    int a = iz * n + ix, b = a + 1, d = a + n, c = d + 1;
                    triangles[t++] = a;
                    triangles[t++] = c;
                    triangles[t++] = b;
                    triangles[t++] = a;
                    triangles[t++] = d;
                    triangles[t++] = c;
                }
            }

            var mesh = new Mesh { name = "Town_Ground", hideFlags = HideFlags.DontSave, indexFormat = IndexFormat.UInt32 };
            mesh.vertices = vertices;
            mesh.normals = normals;
            mesh.colors32 = colors;
            mesh.triangles = triangles;
            _ownedMeshes.Add(mesh);
            var go = new GameObject(nameof(Part.Grass)) { hideFlags = HideFlags.DontSave };
            go.transform.SetParent(_generated, false);
            go.AddComponent<MeshFilter>().sharedMesh = mesh;
            var renderer = go.AddComponent<MeshRenderer>();
            renderer.sharedMaterial = MaterialFor(Part.Grass);
            renderer.shadowCastingMode = ShadowCastingMode.Off;
            go.AddComponent<MeshCollider>().sharedMesh = mesh;
            go.AddComponent<Combat.Surface>().Kind = Combat.SurfaceKind.Dirt;
        }

        // ------------------------------------------------------------------ water

        private void BuildRiver()
        {
            // The sheet runs on under the banks: the ground itself draws the shoreline.
            MeshBuilder water = Mesh(Part.Water);
            const int pieces = 160, across = 4;
            const float end = 180f, half = L.RiverHalfWidth + 4.8f;
            for (int i = 0; i < pieces; i++)
            {
                float z0 = Mathf.Lerp(-end, end, i / (float)pieces), z1 = Mathf.Lerp(-end, end, (i + 1f) / pieces);
                Vector3 Across(float z)
                {
                    Vector3 t = L.RiverTangent(z);
                    return new Vector3(-t.z, 0f, t.x).normalized;
                }

                Vector3 m0 = new Vector3(L.RiverCenterX(z0), L.WaterSurfaceY, z0), m1 = new Vector3(L.RiverCenterX(z1), L.WaterSurfaceY, z1), n0 = Across(z0), n1 = Across(z1);
                for (int s = 0; s < across; s++)
                {
                    float f0 = half * (-1f + 2f * s / across), f1 = half * (-1f + 2f * (s + 1) / across);
                    water.Quad(m0 + n0 * f0, m0 + n0 * f1, m1 + n1 * f1, m1 + n1 * f0, Vector3.up, Vector3.up, Vector3.up, Vector3.up, Vector3.up,
                        new Vector2(f0 + half, z0), new Vector2(f1 + half, z1));
                }
            }

            var reeds = new List<Vector3>();
            for (int i = 0; i < 260; i++)
            {
                float z = Next(-130f, 130f), side = _detail.Next(2) == 0 ? -1f : 1f, out0 = Next(1.2f, 4.6f);
                Vector3 t = L.RiverTangent(z), at = new Vector3(L.RiverCenterX(z), 0f, z) + new Vector3(-t.z, 0f, t.x) * (side * (L.RiverHalfWidth + out0));
                at.y = Ground(at.x, at.z);
                float built = Mathf.Min(Mathf.Abs(z - L.BridgeZ) - 5f, Mathf.Abs(z - L.WatermillPosition.z) - 8f);
                if (at.y > -0.85f && at.y < -0.12f && built > 0f && L.Noise(at.x, at.z, 11f) > 0.42f)
                {
                    reeds.Add(at + Vector3.down * 0.04f);
                }
                else if (i % 2 == 0 && built > -1f)
                {
                    // Stones washed out of the bank, half sunk.
                    float size = Next(0.16f, 0.62f);
                    Fine(Part.Rock).Stone(at + Vector3.up * (size * 0.12f), new Vector3(size * Next(0.8f, 1.3f), size * Next(0.45f, 0.75f), size * Next(0.8f, 1.3f)), Next(0f, 90f), Tone(1f, 0.18f));
                }
            }

            if (reedsMaterial != null && reeds.Count > 0)
            {
                Mesh mesh = TownGrassMesh.Reeds(reeds, seed);
                _ownedMeshes.Add(mesh);
                Plant("Reeds", mesh, reedsMaterial, _generated, true);
            }
        }

        // ------------------------------------------------------------------ meadow and crops

        private static MeshRenderer Plant(string name, Mesh mesh, Material material, Transform parent, bool shadows = false)
        {
            var go = new GameObject(name) { hideFlags = HideFlags.DontSave };
            go.transform.SetParent(parent, false);
            go.AddComponent<MeshFilter>().sharedMesh = mesh;
            var renderer = go.AddComponent<MeshRenderer>();
            renderer.sharedMaterial = material;
            renderer.shadowCastingMode = shadows ? ShadowCastingMode.On : ShadowCastingMode.Off;
            renderer.lightProbeUsage = LightProbeUsage.Off;
            renderer.reflectionProbeUsage = ReflectionProbeUsage.Off;
            renderer.motionVectorGenerationMode = MotionVectorGenerationMode.Camera;
            return renderer;
        }

        private void BuildMeadow()
        {
            if (grassMaterial == null || tuftsMaterial == null)
            {
                return;
            }

            const int n = FieldMapSize;
            var map = new ushort[n * n * 4];
            var tallest = new float[Mathf.CeilToInt(MeadowReach * 2f / MeadowChunk), Mathf.CeilToInt(MeadowReach * 2f / MeadowChunk)];
            var at = new float[n];
            var cell = new int[n];
            for (int i = 0; i < n; i++)
            {
                at[i] = (i + 0.5f) / n * MeadowReach * 2f - MeadowReach;
                cell[i] = GroundCell(at[i]);
            }

            var grown = new float[n * n];
            Parallel.For(0, n, j =>
            {
                for (int i = 0; i < n; i++)
                {
                    float y = Ground(at[i], at[j], cell[i], cell[j]);
                    Color cover = Cover(at[i], at[j], y, out float grass);
                    int k = (j * n + i) * 4;
                    grown[j * n + i] = grass;
                    map[k] = (ushort)(Mathf.Clamp01(y / HighestGround) * ushort.MaxValue);
                    map[k + 1] = (ushort)(Mathf.Clamp01(grass) * ushort.MaxValue);
                    map[k + 2] = (ushort)(cover.a * ushort.MaxValue);
                    map[k + 3] = ushort.MaxValue;
                }
            });

            _fieldMap = new Texture2D(n, n, TextureFormat.RGBA64, false, true) { name = "Town_FieldMap", hideFlags = HideFlags.DontSave, wrapMode = TextureWrapMode.Clamp };
            _fieldMap.SetPixelData(map, 0);
            _fieldMap.Apply(false, true);
            ShareFieldMap();

            int side = tallest.GetLength(0), perChunk = n / side;
            for (int j = 0; j < n; j++)
            {
                for (int i = 0; i < n; i++)
                {
                    int cx = Mathf.Min(side - 1, i / perChunk), cz = Mathf.Min(side - 1, j / perChunk);
                    tallest[cx, cz] = Mathf.Max(tallest[cx, cz], grown[j * n + i]);
                }
            }

            const int variants = 4;
            var meshes = new Mesh[variants, TownGrassMesh.Levels];
            for (int v = 0; v < variants; v++)
            {
                for (int level = 0; level < TownGrassMesh.Levels; level++)
                {
                    _ownedMeshes.Add(meshes[v, level] = TownGrassMesh.Meadow(level, MeadowChunk, v + 1));
                }
            }

            Transform root = Group("Meadow");
            for (int j = 0; j < side; j++)
            {
                for (int i = 0; i < side; i++)
                {
                    float x = (i + 0.5f) * MeadowChunk - MeadowReach, z = (j + 0.5f) * MeadowChunk - MeadowReach;
                    if (tallest[i, j] < 0.08f || x * x + z * z > MeadowReach * MeadowReach)
                    {
                        continue;
                    }

                    var go = new GameObject("Meadow") { hideFlags = HideFlags.DontSave };
                    go.transform.SetParent(root, false);
                    go.transform.localPosition = new Vector3(x, Ground(x, z), z);
                    int v = _detail.Next(variants);
                    var levels = new Renderer[TownGrassMesh.Levels][];
                    for (int level = 0; level < levels.Length; level++)
                    {
                        levels[level] = new Renderer[] { Plant($"LOD{level}", meshes[v, level], level == 2 ? tuftsMaterial : grassMaterial, go.transform) };
                    }

                    AttachLod(go, levels, MeadowChunk, 0f, 15f, 42f, 115f);
                }
            }

            BuildCrops();
        }

        private void ShareFieldMap()
        {
            if (_fieldMap != null)
            {
                float scale = 0.5f / MeadowReach;
                Shader.SetGlobalTexture(FieldMapId, _fieldMap);
                Shader.SetGlobalVector(FieldMapScaleId, new Vector4(scale, scale, 0.5f, HighestGround));
            }
        }

        private void BuildCrops()
        {
            Transform root = Group("Crops");
            for (int i = 0; i < L.Fields.Length; i++)
            {
                L.Field field = L.Fields[i];
                Quaternion turn = Quaternion.Euler(0f, field.Yaw, 0f);
                Vector3 at = new Vector3(field.Center.x, Ground(field.Center.x, field.Center.y), field.Center.y);
                Vector3 On(float x, float z, float up)
                {
                    Vector3 p = at + turn * new Vector3(x, 0f, z);
                    p.y = Ground(p.x, p.z) + up;
                    return p;
                }

                if (field.Crop != L.Crop.Wheat)
                {
                    // Ridge and furrow.
                    float half = field.Width * 0.5f - 0.2f;
                    for (float z = -field.Depth * 0.5f + 0.35f; z < field.Depth * 0.5f - 0.2f; z += 0.7f)
                    {
                        float row = z, wave = Next(0f, 90f);
                        Sheet(Fine(Part.DirtDark), Mathf.CeilToInt(half * 2f / 0.4f), 5, (u, v) =>
                        {
                            float x = Mathf.Lerp(-half, half, u), off = v * 2f - 1f;
                            float clod = L.Noise(x * 1.6f + wave, row + off * 0.3f, 0.36f) - 0.5f, bend = 0.09f * (L.Noise(x + wave, 3f, 2.4f) - 0.5f);
                            return On(x, row + bend + off * 0.37f, -0.05f + (1f - Mathf.Abs(off)) * (1f + 0.4f * Mathf.Abs(off)) * (0.1f + 0.12f * clod));
                        }, Tone(1f, 0.1f, 0.6f), Vector3.up);
                    }
                }

                Material near = field.Crop == L.Crop.Wheat ? wheatMaterial : cropMaterial, far = field.Crop == L.Crop.Wheat ? wheatTuftsMaterial : cropMaterial;
                if (field.Crop != L.Crop.Fallow && near != null && far != null)
                {
                    var go = new GameObject($"Crop_{field.Crop}") { hideFlags = HideFlags.DontSave };
                    go.transform.SetParent(root, false);
                    go.transform.SetPositionAndRotation(at, turn);
                    Mesh close = TownGrassMesh.Crop(field.Width, field.Depth, field.Crop == L.Crop.Green, true, i + 11);
                    Mesh distant = TownGrassMesh.Crop(field.Width, field.Depth, field.Crop == L.Crop.Green, false, i + 71);
                    _ownedMeshes.Add(close);
                    _ownedMeshes.Add(distant);
                    AttachLod(go, new[] { new Renderer[] { Plant("LOD0", close, near, go.transform) }, new Renderer[] { Plant("LOD1", distant, far, go.transform) } },
                        field.Width, 0f, 48f, 220f);
                }

                BuildFenceRun(On(-field.Width * 0.5f - 0.5f, -field.Depth * 0.5f - 0.5f, 0f), On(field.Width * 0.5f + 0.5f, -field.Depth * 0.5f - 0.5f, 0f));
                BuildFenceRun(On(field.Width * 0.5f + 0.5f, -field.Depth * 0.5f - 0.5f, 0f), On(field.Width * 0.5f + 0.5f, field.Depth * 0.5f + 0.5f, 0f));
            }
        }

        private Transform Group(string name)
        {
            var go = new GameObject(name) { hideFlags = HideFlags.DontSave };
            go.transform.SetParent(_generated, false);
            return go.transform;
        }
    }
}
