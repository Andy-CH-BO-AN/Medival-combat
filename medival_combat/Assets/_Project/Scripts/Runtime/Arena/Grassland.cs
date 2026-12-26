using System;
using System.Collections.Generic;
using MedievalCombat.Combat;
using UnityEngine;
using UnityEngine.Rendering;

namespace MedievalCombat.Arena
{
    /// <summary>
    /// The open field, generated at load from <see cref="GrasslandLayout"/> (or
    /// <see cref="TrainingLayout"/> on the training ground) and not saved with the
    /// scene: a 400 × 400 m terrain with its collider, chunks of grass, trees and bushes, and an
    /// invisible wall that holds everybody in front of the wooded hills.
    ///
    /// Grass, trees and bushes each have three levels of detail on a LODGroup and cross-fade
    /// between them. The switching distances below are for the first-person view at the quality
    /// level's LOD bias; a lower bias brings them nearer.
    /// </summary>
    [ExecuteAlways]
    public sealed class Grassland : MonoBehaviour
    {
        /// <summary>The ground's layers, in the order of the terrain's splat channels.</summary>
        public const int GroundLayers = 4;

        [Header("Ground")]
        [SerializeField] private Material ground;
        [Tooltip("Green grass, dry grass, bare earth, darker grass on a larger scale.")]
        [SerializeField] private TerrainLayer[] layers = new TerrainLayer[GroundLayers];

        [Header("Plants")]
        [SerializeField] private Material blades;
        [Tooltip("Crossed cards for the grass far away.")]
        [SerializeField] private Material tufts;
        [SerializeField] private Material leaves;
        [SerializeField] private Material bark;

        [Header("Levels of detail (m)")]
        [Tooltip("Whole blades up to the first distance, single triangles up to the second, crossed cards up to the third.")]
        [SerializeField] private Vector3 grassDistances = new Vector3(14f, 42f, 125f);
        [Tooltip("Every spray of leaves up to the first distance, fewer and larger up to the second, a handful of cards beyond.")]
        [SerializeField] private Vector2 treeDistances = new Vector2(32f, 85f);

        [Header("Training")]
        [Tooltip("Flatten the spawn, the duel ring and the shooting lane, clear trees from the yard, and wear the grass off where people tread.")]
        [SerializeField] private bool training;

        private const string GeneratedName = "Generated";
        private const int GroundSamples = 513;
        private const int SplatSamples = 512;
        private const float ChunkSize = 10f;
        private const int GrassVariants = 4;
        private const int TreeVariants = 3;
        private const int WallPieces = 64;
        private const float FirstPersonFieldOfView = 70f;

        private static readonly int FieldMapId = Shader.PropertyToID("_FieldMap");
        private static readonly int FieldMapScaleId = Shader.PropertyToID("_FieldMapScale");
        private static readonly int FieldMapMiddleId = Shader.PropertyToID("_FieldMapMiddle");

        private readonly List<UnityEngine.Object> _made = new List<UnityEngine.Object>();
        private Transform _generated;

        /// <summary>The generated ground (null before it is built).</summary>
        public Terrain Ground { get; private set; }

        public void Configure(Material groundMaterial, TerrainLayer[] groundLayers, Material bladeMaterial, Material tuftMaterial,
            Material leafMaterial, Material barkMaterial, bool trainingGround = false)
        {
            ground = groundMaterial;
            layers = groundLayers;
            blades = bladeMaterial;
            tufts = tuftMaterial;
            leaves = leafMaterial;
            bark = barkMaterial;
            training = trainingGround;
            Rebuild();
        }

        private float GroundHeight(float x, float z) => training ? TrainingLayout.Height(x, z) : GrasslandLayout.Height(x, z);

        private Vector3 GroundPoint(float x, float z) => training ? TrainingLayout.OnGround(x, z) : GrasslandLayout.OnGround(x, z);

        /// <summary>Trodden to bare earth here: 1; as it grows: 0.</summary>
        private float Worn(float x, float z) => training ? TrainingLayout.Worn(x, z) : 0f;

        private List<GrasslandLayout.Plant> GroundPlants() => training ? TrainingLayout.Plants() : GrasslandLayout.Plants();

        private void OnEnable() => Rebuild();

        private void OnDisable() => Clear();

        public void Rebuild()
        {
            Clear();
            if (!isActiveAndEnabled || ground == null || blades == null)
            {
                return;
            }

            _generated = Child(transform, GeneratedName).transform;
            BuildGround();
            BuildGrass();
            BuildPlants();
            BuildWall();
        }

        private void Clear()
        {
            if (_generated != null)
            {
                Remove(_generated.gameObject);
                _generated = null;
            }

            foreach (UnityEngine.Object made in _made)
            {
                Remove(made);
            }

            _made.Clear();
            Ground = null;
        }

        private static void Remove(UnityEngine.Object what)
        {
            if (Application.isPlaying)
            {
                Destroy(what);
            }
            else
            {
                DestroyImmediate(what);
            }
        }

        private static GameObject Child(Transform parent, string name)
        {
            var go = new GameObject(name) { hideFlags = HideFlags.DontSave };
            go.transform.SetParent(parent, false);
            return go;
        }

        private T Keep<T>(T made) where T : UnityEngine.Object
        {
            _made.Add(made);
            return made;
        }

        // ------------------------------------------------------------------ ground

        private void BuildGround()
        {
            const int N = GroundSamples;
            const float Step = GrasslandLayout.Size / (N - 1);
            var heights = new float[N, N];
            var map = new ushort[N * N * 4];
            for (int j = 0; j < N; j++)
            {
                for (int i = 0; i < N; i++)
                {
                    float x = i * Step - GrasslandLayout.HalfSize, z = j * Step - GrasslandLayout.HalfSize;
                    float height = GroundHeight(x, z) / GrasslandLayout.MaxHeight;
                    heights[j, i] = height;
                    int at = (j * N + i) * 4;
                    map[at] = (ushort)(height * ushort.MaxValue);
                    map[at + 1] = (ushort)(GrasslandLayout.Grass(x, z) * (1f - Worn(x, z)) * ushort.MaxValue);
                    map[at + 2] = (ushort)(GrasslandLayout.Dryness(x, z) * ushort.MaxValue);
                    map[at + 3] = ushort.MaxValue;
                }
            }

            // What the grass shader stands its blades on.
            var field = Keep(new Texture2D(N, N, TextureFormat.RGBA64, false, true)
            {
                name = "FieldMap",
                hideFlags = HideFlags.DontSave,
                wrapMode = TextureWrapMode.Clamp,
                filterMode = FilterMode.Bilinear,
            });
            field.SetPixelData(map, 0);
            field.Apply(false, true);
            Shader.SetGlobalTexture(FieldMapId, field);
            float scale = (N - 1f) / N / GrasslandLayout.Size;
            Shader.SetGlobalVector(FieldMapScaleId, new Vector4(scale, scale, 0.5f, GrasslandLayout.MaxHeight));
            Shader.SetGlobalVector(FieldMapMiddleId, Vector4.zero);

            var data = Keep(new TerrainData { name = "Field", hideFlags = HideFlags.DontSave });
            data.heightmapResolution = N;
            data.size = new Vector3(GrasslandLayout.Size, GrasslandLayout.MaxHeight, GrasslandLayout.Size);
            data.SetHeights(0, 0, heights);
            data.terrainLayers = layers;
            data.alphamapResolution = SplatSamples;
            data.baseMapResolution = 512;
            data.SetAlphamaps(0, 0, Splat());

            GameObject go = Child(_generated, "Ground");
            go.transform.localPosition = new Vector3(-GrasslandLayout.HalfSize, 0f, -GrasslandLayout.HalfSize);
            go.AddComponent<Surface>().Kind = SurfaceKind.Dirt;
            Ground = go.AddComponent<Terrain>();
            Ground.terrainData = data;
            Ground.materialTemplate = ground;
            Ground.drawInstanced = false;
            Ground.heightmapPixelError = 4f;
            Ground.basemapDistance = 1000f;
            Ground.shadowCastingMode = ShadowCastingMode.On;
            Ground.reflectionProbeUsage = ReflectionProbeUsage.Off;
            go.AddComponent<TerrainCollider>().terrainData = data;
        }

        private float[,,] Splat()
        {
            const int N = SplatSamples;
            var splat = new float[N, N, GroundLayers];
            for (int j = 0; j < N; j++)
            {
                for (int i = 0; i < N; i++)
                {
                    float x = (i + 0.5f) / N * GrasslandLayout.Size - GrasslandLayout.HalfSize;
                    float z = (j + 0.5f) / N * GrasslandLayout.Size - GrasslandLayout.HalfSize;
                    float grass = Mathf.Clamp01(GrasslandLayout.Grass(x, z) * 2f) * (1f - Worn(x, z));
                    float dry = GrasslandLayout.Dryness(x, z);
                    float broad = Mathf.Lerp(0.45f * Mathf.PerlinNoise(500f + x / 19f, 500f + z / 19f), 0.85f,
                        Mathf.InverseLerp(150f, 185f, GrasslandLayout.Reach(x, z)));
                    splat[j, i, 0] = grass * (1f - dry) * (1f - broad);
                    splat[j, i, 1] = grass * dry * (1f - broad);
                    splat[j, i, 2] = 1f - grass;
                    splat[j, i, 3] = grass * broad;
                }
            }

            return splat;
        }

        // ------------------------------------------------------------------ grass

        private void BuildGrass()
        {
            var meshes = new Mesh[GrassVariants, PlantMesh.Levels];
            for (int v = 0; v < GrassVariants; v++)
            {
                for (int level = 0; level < PlantMesh.Levels; level++)
                {
                    meshes[v, level] = Keep(PlantMesh.Grass(level, ChunkSize, v + 1));
                }
            }

            Transform root = Child(_generated, "Grass").transform;
            var random = new System.Random(400);
            int chunks = Mathf.RoundToInt(GrasslandLayout.Size / ChunkSize);
            for (int j = 0; j < chunks; j++)
            {
                for (int i = 0; i < chunks; i++)
                {
                    float x = (i + 0.5f) * ChunkSize - GrasslandLayout.HalfSize, z = (j + 0.5f) * ChunkSize - GrasslandLayout.HalfSize;
                    int variant = random.Next(GrassVariants), turn = random.Next(4);
                    GameObject chunk = Child(root, "Grass");
                    chunk.transform.SetPositionAndRotation(GroundPoint(x, z), Quaternion.Euler(0f, 90f * turn, 0f));
                    var levels = new Renderer[PlantMesh.Levels][];
                    for (int level = 0; level < PlantMesh.Levels; level++)
                    {
                        levels[level] = new Renderer[] { Part(chunk.transform, meshes[variant, level], level == 2 ? tufts : blades, shadows: false) };
                    }

                    Group(chunk, levels, ChunkSize, 0f, grassDistances.x, grassDistances.y, grassDistances.z);
                }
            }
        }

        // ------------------------------------------------------------------ trees and bushes

        private void BuildPlants()
        {
            int kinds = Enum.GetValues(typeof(GrasslandLayout.PlantKind)).Length;
            var wood = new Mesh[kinds, TreeVariants, PlantMesh.Levels];
            var crown = new Mesh[kinds, TreeVariants, PlantMesh.Levels];
            for (int kind = 0; kind < kinds; kind++)
            {
                for (int v = 0; v < TreeVariants; v++)
                {
                    for (int level = 0; level < PlantMesh.Levels; level++)
                    {
                        PlantMesh.Tree((GrasslandLayout.PlantKind)kind, 100 * kind + v + 1, level, out Mesh w, out Mesh l);
                        wood[kind, v, level] = Keep(w);
                        crown[kind, v, level] = Keep(l);
                    }
                }
            }

            Transform root = Child(_generated, "Plants").transform;
            int next = 0;
            foreach (GrasslandLayout.Plant plant in GroundPlants())
            {
                int kind = (int)plant.Kind, variant = next++ % TreeVariants;
                bool bush = plant.Kind == GrasslandLayout.PlantKind.Bush;
                GameObject go = Child(root, plant.Kind.ToString());
                go.transform.SetPositionAndRotation(plant.Position, Quaternion.Euler(0f, plant.Yaw, 0f));
                go.transform.localScale = Vector3.one * plant.Scale;
                var levels = new Renderer[PlantMesh.Levels][];
                for (int level = 0; level < PlantMesh.Levels; level++)
                {
                    MeshRenderer leafy = Part(go.transform, crown[kind, variant, level], leaves, shadows: true);
                    levels[level] = bush && level > 0
                        ? new Renderer[] { leafy }
                        : new Renderer[] { leafy, Part(go.transform, wood[kind, variant, level], bark, shadows: true) };
                }

                float size = crown[kind, variant, 0].bounds.size.y;
                Group(go, levels, size, size * 0.5f, treeDistances.x, treeDistances.y, float.PositiveInfinity);
                if (!bush)
                {
                    var trunk = go.AddComponent<CapsuleCollider>();
                    trunk.radius = 0.38f;
                    trunk.height = 5f;
                    trunk.center = Vector3.up * 2.1f;
                    go.AddComponent<Surface>().Kind = SurfaceKind.Wood;
                }
            }
        }

        // ------------------------------------------------------------------ levels of detail

        private static MeshRenderer Part(Transform parent, Mesh mesh, Material material, bool shadows)
        {
            GameObject go = Child(parent, mesh.name);
            go.AddComponent<MeshFilter>().sharedMesh = mesh;
            var part = go.AddComponent<MeshRenderer>();
            part.sharedMaterial = material;
            part.shadowCastingMode = shadows ? ShadowCastingMode.On : ShadowCastingMode.Off;
            part.lightProbeUsage = LightProbeUsage.Off;
            part.reflectionProbeUsage = ReflectionProbeUsage.Off;
            part.motionVectorGenerationMode = MotionVectorGenerationMode.Camera;
            return part;
        }

        /// <summary>
        /// Levels that switch at these distances (m) in the first-person view. The last one is
        /// where the plant disappears; infinity keeps it for good.
        /// </summary>
        private static void Group(GameObject go, Renderer[][] levels, float size, float middle, params float[] distances)
        {
            var group = go.AddComponent<LODGroup>();
            var lods = new LOD[levels.Length];
            for (int i = 0; i < levels.Length; i++)
            {
                lods[i] = new LOD(ScreenHeight(size, distances[i]), levels[i]) { fadeTransitionWidth = i == 0 ? 0.3f : 0.2f };
            }

            group.fadeMode = LODFadeMode.CrossFade;
            group.animateCrossFading = false;
            group.SetLODs(lods);
            group.localReferencePoint = Vector3.up * middle;
            group.size = size;
        }

        /// <summary>The share of the screen's height that something fills at a distance, as LODGroup measures it.</summary>
        private static float ScreenHeight(float size, float distance) => float.IsPositiveInfinity(distance)
            ? 0f
            : Mathf.Min(0.999f, size * 0.5f * ReferenceBias / (distance * Mathf.Tan(FirstPersonFieldOfView * 0.5f * Mathf.Deg2Rad)));

        /// <summary>The PC quality level's LOD bias, which the distances are given for.</summary>
        private const float ReferenceBias = 2f;

        // ------------------------------------------------------------------ the wall

        /// <summary>The way out from the middle at an angle, to the wall.</summary>
        internal static Vector3 WallPoint(float angle)
        {
            var way = new Vector3(Mathf.Cos(angle), 0f, Mathf.Sin(angle));
            return way * (GrasslandLayout.PlayRadius / GrasslandLayout.Reach(way.x, way.z));
        }

        private void BuildWall()
        {
            GameObject wall = Child(_generated, "Wall");
            for (int i = 0; i < WallPieces; i++)
            {
                Vector3 from = WallPoint(i * 2f * Mathf.PI / WallPieces), to = WallPoint((i + 1) * 2f * Mathf.PI / WallPieces);
                Vector3 inwards = Vector3.Cross(to - from, Vector3.up).normalized;
                Vector3 middle = (from + to) * 0.5f;
                if (Vector3.Dot(inwards, middle) > 0f)
                {
                    inwards = -inwards;
                }

                const float Thick = 4f;
                GameObject piece = Child(wall.transform, "Wall");
                piece.transform.SetPositionAndRotation(middle - inwards * (Thick * 0.5f) + Vector3.up * 25f, Quaternion.LookRotation(inwards));
                piece.AddComponent<BoxCollider>().size = new Vector3(Vector3.Distance(from, to) + 1f, 70f, Thick);
                piece.AddComponent<InvisibleWall>();
            }
        }
    }
}
