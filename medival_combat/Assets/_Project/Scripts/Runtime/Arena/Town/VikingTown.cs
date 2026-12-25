using System;
using System.Collections.Generic;
using MedievalCombat.Combat;
using MedievalCombat.Modes;
using UnityEngine;
using UnityEngine.Rendering;
using L = MedievalCombat.Arena.TownLayout;
using Random = System.Random;

namespace MedievalCombat.Arena
{
    /// <summary>
    /// Generates a Viking town in the snow from <see cref="TownLayout"/>: the shore, hills and roads,
    /// a mead hall one can walk into, two dozen longhouses, a smithy, market stalls, fences and stores,
    /// a palisade with watchtowers, piers with longships and boats in the ice, and snow-laden woods.
    /// In the duel's scene it also ropes off a ring in the market square.
    ///
    /// Everything is built when the component is enabled (in the editor too) and never saved, so the
    /// scene holds only this component and its materials. There is one mesh per material and
    /// <see cref="CellSize"/> of ground, so what is out of sight is not drawn.
    /// </summary>
    [ExecuteAlways]
    public sealed partial class VikingTown : MonoBehaviour, IWeatherScenery
    {
        public enum Part
        {
            /// <summary>Hewn timber: posts, boards, beams.</summary>
            Wood,
            /// <summary>Broad planks: floors, doors, piers, hulls.</summary>
            Planks,
            Bark,
            Shingle,
            Thatch,
            Snow,
            Rock,
            Iron,
            Wool,
            Branches,
            Ice,
            Mountain,
        }

        [Serializable]
        public struct PartMaterial
        {
            public Part part;
            public Material material;
        }

        [SerializeField] private PartMaterial[] materials = Array.Empty<PartMaterial>();
        [SerializeField] private Material water;
        [SerializeField] private Material ground;
        [Tooltip("Snow, trodden track, pebbles, rock.")]
        [SerializeField] private TerrainLayer[] layers = Array.Empty<TerrainLayer>();
        [Tooltip("Additive particles of the fires.")]
        [SerializeField] private Material fireMaterial;
        [Tooltip("Soft particles of the smoke.")]
        [SerializeField] private Material smokeMaterial;
        [Tooltip("Real Viking round shield prefabs for the hall, gates and longships.")]
        [SerializeField] private GameObject[] shieldPrefabs = Array.Empty<GameObject>();
        [Tooltip("Real weapon prefabs for the smithy (hand axe, arming sword, longsword, great axe, spear).")]
        [SerializeField] private GameObject[] smithyWeapons = Array.Empty<GameObject>();
        [Tooltip("Ropes off the duelling ring in the market square and keeps the fighters in it.")]
        [SerializeField] private bool duelRing;
        [SerializeField] private int seed = 11;

        private const string GeneratedName = "~Generated";
        private const float CellSize = 48f;
        private static readonly string[] NoParts = Array.Empty<string>();

        private readonly Dictionary<(Part, int, int), TownMesh> _parts = new Dictionary<(Part, int, int), TownMesh>();
        private readonly Dictionary<SurfaceKind, TownMesh> _solid = new Dictionary<SurfaceKind, TownMesh>();
        private readonly List<UnityEngine.Object> _made = new List<UnityEngine.Object>();
        private readonly List<Light> _lights = new List<Light>();
        private Transform _generated;
        private Transform _weaponProps;
        private ReflectionProbe _probe;

        private Transform WeaponProps => _weaponProps != null ? _weaponProps : (_weaponProps = Child("WeaponProps").transform);
        private Terrain _terrain;
        private Random _random;
        private Matrix4x4 _place = Matrix4x4.identity;
        private (int x, int z) _cell;

        public Transform Generated => _generated;
        public ReflectionProbe ReflectionProbe => _probe;
        public IReadOnlyList<Light> BrazierLights => _lights;
        public IReadOnlyList<string> GroundParts => NoParts;
        /// <summary>Snow throws the sky's light back up under eaves and chins.</summary>
        public float AmbientScale => 1.7f;
        public Terrain Ground => _terrain;
        /// <summary>Soft particles, for smoke and breath.</summary>
        public Material Vapour => smokeMaterial;
        /// <summary>A duel is fought here, with a ring or, on horseback, all over the town.</summary>
        public bool IsForDuels => duelRing;

        /// <summary>Not with a rider in the duel: he needs the whole town.</summary>
        public bool HasRing => duelRing && !(Application.isPlaying && DuelSettings.AnyMounted);
        public int TriangleCount { get; private set; }

        public void Configure(PartMaterial[] partMaterials, Material groundMaterial, TerrainLayer[] groundLayers, Material waterMaterial,
            Material fire, Material smoke, bool ring, GameObject[] shields = null, GameObject[] weapons = null)
        {
            materials = partMaterials;
            ground = groundMaterial;
            layers = groundLayers;
            water = waterMaterial;
            fireMaterial = fire;
            smokeMaterial = smoke;
            duelRing = ring;
            shieldPrefabs = shields ?? Array.Empty<GameObject>();
            smithyWeapons = weapons ?? Array.Empty<GameObject>();
            Rebuild();
        }

        public float GroundHeight(Vector3 position) => _terrain != null
            ? _terrain.SampleHeight(position) + _terrain.transform.position.y
            : L.Height(position.x, position.z);

        public bool Sheltered(Vector3 position) => position.y < 9f && L.Hall.Distance(position.x, position.z) < -0.6f;

        private void OnEnable() => Rebuild();

        private void OnDisable() => Clear();

        public void Rebuild()
        {
            Clear();
            if (!isActiveAndEnabled || layers.Length == 0)
            {
                return;
            }

            TriangleCount = 0;
            _random = new Random(seed);
            _generated = new GameObject(GeneratedName) { hideFlags = HideFlags.DontSave }.transform;
            _generated.SetParent(transform, false);

            BuildGround();
            BuildWater();
            BuildHall();
            foreach (L.House house in L.Houses)
            {
                BuildHouse(house);
            }

            BuildSmithy();
            BuildPalisade();
            BuildHarbour();
            BuildMarket();
            BuildYards();
            if (HasRing)
            {
                BuildRing();
            }

            BuildRocks();
            BuildWoods();
            BuildWorkplaces();
            BuildCamp();
            BuildBounds();
            LimitRiding();
            Finish();
        }

        // ------------------------------------------------------------------ pieces

        /// <summary>What is added next stands here; it is drawn with the ground cell it is in.</summary>
        private void At(Vector3 position, Quaternion rotation, float scale = 1f)
        {
            _place = Matrix4x4.TRS(position, rotation, Vector3.one * scale);
            _cell = (Mathf.FloorToInt(position.x / CellSize), Mathf.FloorToInt(position.z / CellSize));
        }

        private void At(float x, float z, float yaw, float sunk = 0f, float scale = 1f) =>
            At(new Vector3(x, L.Height(x, z) - sunk, z), Quaternion.Euler(0f, yaw, 0f), scale);

        private TownMesh Mesh(Part part)
        {
            (Part, int, int) key = (part, _cell.x, _cell.z);
            if (!_parts.TryGetValue(key, out TownMesh mesh))
            {
                mesh = new TownMesh();
                _parts[key] = mesh;
            }

            mesh.Place = _place;
            return mesh;
        }

        /// <summary>What blades, arrows and feet meet, by what it is made of.</summary>
        private TownMesh Solid(SurfaceKind kind = SurfaceKind.Wood)
        {
            if (!_solid.TryGetValue(kind, out TownMesh mesh))
            {
                mesh = new TownMesh();
                _solid[kind] = mesh;
            }

            mesh.Place = _place;
            return mesh;
        }

        private static readonly Color32 Plain = TownMesh.Paint(Color.white, 1f);

        private float Next(float min, float max) => min + (float)_random.NextDouble() * (max - min);

        private Color32 Tone(float level, float spread = 0.12f, float snow = 1f, float warm = 0f)
        {
            float v = level * (1f + Next(-spread, spread));
            return TownMesh.Paint(new Color(v * (1f + warm), v, v * (1f - warm)), snow);
        }

        private static Color32 Dyed(float r, float g, float b, float snow = 0.5f) => TownMesh.Paint(new Color(r, g, b), snow);

        // ------------------------------------------------------------------ objects

        private GameObject Child(string name, Transform parent = null)
        {
            var go = new GameObject(name) { hideFlags = HideFlags.DontSave };
            go.transform.SetParent(parent != null ? parent : _generated, false);
            return go;
        }

        private T Keep<T>(T made) where T : UnityEngine.Object
        {
            _made.Add(made);
            return made;
        }

        private Material MaterialFor(Part part)
        {
            foreach (PartMaterial entry in materials)
            {
                if (entry.part == part)
                {
                    return entry.material;
                }
            }

            return null;
        }

        private MeshRenderer Show(string name, Mesh mesh, Material material, Transform parent = null)
        {
            GameObject go = Child(name, parent);
            go.AddComponent<MeshFilter>().sharedMesh = mesh;
            var shown = go.AddComponent<MeshRenderer>();
            shown.sharedMaterial = material;
            return shown;
        }

        private void Finish()
        {
            Transform root = Child("Town").transform;
            foreach (KeyValuePair<(Part part, int x, int z), TownMesh> pair in _parts)
            {
                string name = $"{pair.Key.part} {pair.Key.x},{pair.Key.z}";
                Show(name, Keep(pair.Value.ToMesh(name)), MaterialFor(pair.Key.part), root);
                TriangleCount += pair.Value.TriangleCount;
            }

            Transform solid = Child("Collision").transform;
            foreach (KeyValuePair<SurfaceKind, TownMesh> pair in _solid)
            {
                GameObject go = Child(pair.Key.ToString(), solid);
                go.AddComponent<Surface>().Kind = pair.Key;
                go.AddComponent<MeshCollider>().sharedMesh = Keep(pair.Value.ToCollisionMesh("Solid " + pair.Key));
            }

            _parts.Clear();
            _solid.Clear();
            int layer = LayerMask.NameToLayer(Colosseum.ArenaLayerName);
            if (layer >= 0)
            {
                foreach (Transform child in _generated.GetComponentsInChildren<Transform>(true))
                {
                    child.gameObject.layer = layer;
                }
            }

            BuildProbe(layer);
        }

        /// <summary>The town as blades, ice and the wet shore mirror it: drawn once, from over the square.</summary>
        private void BuildProbe(int layer)
        {
            GameObject go = Child("ReflectionProbe");
            go.transform.localPosition = new Vector3(0f, 2.5f, 0f);
            _probe = go.AddComponent<ReflectionProbe>();
            _probe.mode = ReflectionProbeMode.Realtime;
            _probe.refreshMode = ReflectionProbeRefreshMode.ViaScripting;
            _probe.timeSlicingMode = ReflectionProbeTimeSlicingMode.NoTimeSlicing;
            _probe.size = new Vector3(320f, 80f, 320f);
            _probe.farClipPlane = 1500f;
            _probe.resolution = 128;
            _probe.hdr = true;
            if (layer >= 0)
            {
                _probe.cullingMask = 1 << layer;
            }

            _probe.RenderProbe();
            if (Application.isPlaying)
            {
                StartCoroutine(DrawAgain(_probe)); // the sky's light settles just after the scene loads
            }
        }

        private static System.Collections.IEnumerator DrawAgain(ReflectionProbe probe)
        {
            yield return null;
            yield return null;
            if (probe != null)
            {
                probe.RenderProbe();
            }
        }

        private void Clear()
        {
            _lights.Clear();
            _workplaces.Clear();
            _parts.Clear();
            _solid.Clear();
            _probe = null;
            _terrain = null;
            _weaponProps = null;
            if (_generated == null)
            {
                _generated = transform.Find(GeneratedName);
            }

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
    }
}
