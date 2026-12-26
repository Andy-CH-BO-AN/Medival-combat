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

        /// <summary>
        /// Where the lines of the ground's grid run, rising, across from west to east or up from south to north:
        /// finer in the town and at the river, coarser on the hills.
        /// </summary>
        protected virtual float[] GroundLines(bool northwards) => EvenLines();

        protected float[] EvenLines()
        {
            var lines = new float[GroundCells + 1];
            for (int i = 0; i < lines.Length; i++)
            {
                float s = -1f + 2f * i / GroundCells;
                lines[i] = TerrainHalfSize * (0.46f * s + 0.54f * s * s * s);
            }

            return lines;
        }

        /// <summary>The lie of the land. Called from several threads at once.</summary>
        protected abstract float TerrainHeight(float x, float z);

        /// <summary>What covers the ground: r trodden, g dug, b wet, a dry; and how tall grass stands there. Called from several threads at once.</summary>
        protected abstract Color Cover(float x, float z, float y, out float grass);

        /// <summary>How far outside the nearest way a point is, metres; negative on it.</summary>
        protected abstract float RoadGap(float x, float z);

        /// <summary>Smooth noise from 0 to 1 with features about <paramref name="size"/> metres across. Safe on any thread.</summary>
        protected static float Noise(float x, float z, float size) => MedievalTownLayout.Noise(x, z, size);

        /// <summary>Grass grows this far (m, whole chunks) from <see cref="MeadowMiddle"/>.</summary>
        protected virtual float MeadowReach => 160f;
        protected virtual Vector2 MeadowMiddle => Vector2.zero;
        private const int FieldMapPerChunk = 20;
        protected const float MeadowChunk = 10f;
        protected const float HighestGround = 40f;

        private static readonly int FieldMapId = Shader.PropertyToID("_FieldMap");
        private static readonly int FieldMapScaleId = Shader.PropertyToID("_FieldMapScale");
        private static readonly int FieldMapMiddleId = Shader.PropertyToID("_FieldMapMiddle");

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
        private float[] _groundX, _groundZ;
        protected float[,] _groundHeights;

        /// <summary>Notes where something stands, so grass keeps off and feet have worn the ground round it.</summary>
        protected void Stand(Vector3 center, float yaw, float width, float depth, bool soil = false) =>
            _footprints.Add(new Footprint(center, yaw, width, depth, soil));

        /// <summary>Lays out the grid of heights that the ground, and all that stands on it, share.</summary>
        protected void SurveyGround()
        {
            _footprints.Clear();
            (_groundX, _groundZ) = (GroundLines(false), GroundLines(true));
            _groundHeights = new float[_groundX.Length, _groundZ.Length];
            Parallel.For(0, _groundZ.Length, iz =>
            {
                for (int ix = 0; ix < _groundX.Length; ix++)
                {
                    _groundHeights[ix, iz] = TerrainHeight(_groundX[ix], _groundZ[iz]);
                }
            });
        }

        private static int GroundCell(float[] lines, float at)
        {
            int i = Array.BinarySearch(lines, at);
            return Mathf.Clamp(i >= 0 ? i : ~i - 1, 0, lines.Length - 2);
        }

        /// <summary>The height of the ground as it is drawn and walked on.</summary>
        protected float Ground(float x, float z) => Ground(x, z, GroundCell(_groundX, x), GroundCell(_groundZ, z));

        private float Ground(float x, float z, int ix, int iz)
        {
            float fx = Mathf.Clamp01((x - _groundX[ix]) / (_groundX[ix + 1] - _groundX[ix])), fz = Mathf.Clamp01((z - _groundZ[iz]) / (_groundZ[iz + 1] - _groundZ[iz]));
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
            int n = _groundX.Length, rows = _groundZ.Length;
            var vertices = new Vector3[n * rows];
            var normals = new Vector3[n * rows];
            var colors = new Color32[n * rows];
            Parallel.For(0, rows, iz =>
            {
                for (int ix = 0; ix < n; ix++)
                {
                    float x = _groundX[ix], z = _groundZ[iz], y = _groundHeights[ix, iz];
                    int x0 = Math.Max(0, ix - 1), x1 = Math.Min(n - 1, ix + 1), z0 = Math.Max(0, iz - 1), z1 = Math.Min(rows - 1, iz + 1);
                    vertices[iz * n + ix] = new Vector3(x, y, z);
                    normals[iz * n + ix] = new Vector3((_groundHeights[x0, iz] - _groundHeights[x1, iz]) / (_groundX[x1] - _groundX[x0]), 1f,
                        (_groundHeights[ix, z0] - _groundHeights[ix, z1]) / (_groundZ[z1] - _groundZ[z0])).normalized;
                    colors[iz * n + ix] = Cover(x, z, y, out _);
                }
            });

            var triangles = new int[(n - 1) * (rows - 1) * 6];
            for (int iz = 0, t = 0; iz < rows - 1; iz++)
            {
                for (int ix = 0; ix < n - 1; ix++)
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

            int side = Mathf.CeilToInt(MeadowReach * 2f / MeadowChunk), n = side * FieldMapPerChunk;
            Vector2 corner = MeadowMiddle - Vector2.one * MeadowReach;
            var map = new ushort[n * n * 4];
            var tallest = new float[side, side];
            var atX = new float[n];
            var atZ = new float[n];
            var cellX = new int[n];
            var cellZ = new int[n];
            for (int i = 0; i < n; i++)
            {
                float along = (i + 0.5f) / n * MeadowReach * 2f;
                (atX[i], atZ[i]) = (corner.x + along, corner.y + along);
                (cellX[i], cellZ[i]) = (GroundCell(_groundX, atX[i]), GroundCell(_groundZ, atZ[i]));
            }

            var grown = new float[n * n];
            Parallel.For(0, n, j =>
            {
                for (int i = 0; i < n; i++)
                {
                    float y = Ground(atX[i], atZ[j], cellX[i], cellZ[j]);
                    Color cover = Cover(atX[i], atZ[j], y, out float grass);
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

            for (int j = 0; j < n; j++)
            {
                for (int i = 0; i < n; i++)
                {
                    int cx = i / FieldMapPerChunk, cz = j / FieldMapPerChunk;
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
                    float x = corner.x + (i + 0.5f) * MeadowChunk, z = corner.y + (j + 0.5f) * MeadowChunk;
                    if (tallest[i, j] < 0.08f || Vector2.Distance(MeadowMiddle, new Vector2(x, z)) > MeadowReach)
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
                Shader.SetGlobalVector(FieldMapMiddleId, MeadowMiddle);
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
