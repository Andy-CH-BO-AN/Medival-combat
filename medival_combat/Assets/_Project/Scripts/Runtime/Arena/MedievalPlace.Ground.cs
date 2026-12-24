using System;
using System.Collections.Generic;
using System.Threading.Tasks;
using UnityEngine;
using UnityEngine.Rendering;

namespace MedievalCombat.Arena
{
    /// <summary>
    /// The land: one mesh whose vertex colours say where it is trodden, dug or wet
    /// (TownGround.shader blends them), and the grass on it.
    /// </summary>
    public abstract partial class MedievalPlace
    {
        /// <summary>Cells along each side of the ground.</summary>
        protected virtual int GroundCells => 300;
        protected virtual float TerrainHalfSize => 240f;

        /// <summary>The lie of the land. Called from several threads at once.</summary>
        protected abstract float TerrainHeight(float x, float z);

        /// <summary>What covers the ground: r trodden, g dug, b wet, a dry; and how tall grass stands there. Called from several threads at once.</summary>
        protected abstract Color Cover(float x, float z, float y, out float grass);

        /// <summary>How far outside the nearest way a point is, metres; negative on it.</summary>
        protected abstract float RoadGap(float x, float z);

        /// <summary>Smooth noise from 0 to 1 with features about <paramref name="size"/> metres across. Safe on any thread.</summary>
        protected static float Noise(float x, float z, float size) => MedievalTownLayout.Noise(x, z, size);

        protected const int FieldMapSize = 640;
        protected const float MeadowReach = 160f;
        protected const float MeadowChunk = 10f;
        protected const float HighestGround = 40f;

        private static readonly int FieldMapId = Shader.PropertyToID("_FieldMap");
        private static readonly int FieldMapScaleId = Shader.PropertyToID("_FieldMapScale");

        protected readonly struct Footprint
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

        protected readonly List<Footprint> _footprints = new List<Footprint>();
        protected float[] _groundAt;
        protected float[,] _groundHeights;

        /// <summary>Notes where something stands, so grass keeps off and feet have worn the ground round it.</summary>
        protected void Stand(Vector3 center, float yaw, float width, float depth, bool soil = false) =>
            _footprints.Add(new Footprint(center, yaw, width, depth, soil));

        /// <summary>Lays out the grid of heights that the ground, and all that stands on it, share.</summary>
        protected void SurveyGround()
        {
            _footprints.Clear();
            int n = GroundCells + 1;
            _groundAt = new float[n];
            _groundHeights = new float[n, n];
            for (int i = 0; i < n; i++)
            {
                // Finer in the town and at the river, coarser on the hills.
                float s = -1f + 2f * i / GroundCells;
                _groundAt[i] = TerrainHalfSize * (0.46f * s + 0.54f * s * s * s);
            }

            Parallel.For(0, n, iz =>
            {
                for (int ix = 0; ix < n; ix++)
                {
                    _groundHeights[ix, iz] = TerrainHeight(_groundAt[ix], _groundAt[iz]);
                }
            });
        }

        protected int GroundCell(float at)
        {
            int i = Array.BinarySearch(_groundAt, at);
            return Mathf.Clamp(i >= 0 ? i : ~i - 1, 0, GroundCells - 1);
        }

        /// <summary>The height of the ground as it is drawn and walked on.</summary>
        protected float Ground(float x, float z) => Ground(x, z, GroundCell(x), GroundCell(z));

        protected float Ground(float x, float z, int ix, int iz)
        {
            float fx = Mathf.Clamp01((x - _groundAt[ix]) / (_groundAt[ix + 1] - _groundAt[ix])), fz = Mathf.Clamp01((z - _groundAt[iz]) / (_groundAt[iz + 1] - _groundAt[iz]));
            float a = _groundHeights[ix, iz], b = _groundHeights[ix + 1, iz], c = _groundHeights[ix + 1, iz + 1], d = _groundHeights[ix, iz + 1];
            return fx > fz ? a + fx * (b - a) + fz * (c - b) : a + fz * (d - a) + fx * (c - d);
        }

        protected static float Step(float from, float to, float value)
        {
            float t = Mathf.Clamp01((value - from) / (to - from));
            return t * t * (3f - 2f * t);
        }

        protected void BuildGround()
        {
            int n = GroundCells + 1;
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

        // ------------------------------------------------------------------ meadow and crops

        protected static MeshRenderer Plant(string name, Mesh mesh, Material material, Transform parent, bool shadows = false)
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

        protected void BuildMeadow()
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
        }

        protected void ShareFieldMap()
        {
            if (_fieldMap != null)
            {
                float scale = 0.5f / MeadowReach;
                Shader.SetGlobalTexture(FieldMapId, _fieldMap);
                Shader.SetGlobalVector(FieldMapScaleId, new Vector4(scale, scale, 0.5f, HighestGround));
            }
        }

        protected Transform Group(string name)
        {
            var go = new GameObject(name) { hideFlags = HideFlags.DontSave };
            go.transform.SetParent(_generated, false);
            return go.transform;
        }
    }
}
