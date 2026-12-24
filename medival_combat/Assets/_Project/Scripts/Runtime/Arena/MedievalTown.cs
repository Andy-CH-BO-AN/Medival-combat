using System;
using System.Collections.Generic;
using MedievalCombat.Combat;
using UnityEngine;
using L = MedievalCombat.Arena.MedievalTownLayout;

namespace MedievalCombat.Arena
{
    /// <summary>
    /// Generates the fortified medieval village from <see cref="MedievalTownLayout"/>: an oval
    /// wooden palisade with four timber gatehouses, watchtowers and a southern stone reinforcement
    /// wall; a packed-dirt central market square ringed by stalls, carts, barrels and townsfolk;
    /// half-timbered thatched and clay-tiled houses around an inner lane; a stone church with a
    /// bell tower and walled graveyard; a winding river spanned by a two-arch stone bridge beside a
    /// turning watermill; and rolling countryside hills with patchwork fields, pastures, livestock
    /// and broadleaf woods.
    ///
    /// Built on enable (in the editor too) and never saved, so the scene stores only this component
    /// and its materials. Visual meshes are merged one per material; colliders are split by
    /// <see cref="SurfaceKind"/> (dirt, wood, stone) so footsteps, blood/footprints and weapon
    /// impacts react to what they strike.
    /// </summary>
    [ExecuteAlways]
    public sealed partial class MedievalTown : MonoBehaviour, IWeatherScenery
    {
        public enum Part
        {
            Grass,
            Dirt,
            DirtDark,
            WheatField,
            CropGreen,
            Plaster,
            PlasterWarm,
            Timber,
            WoodPlanks,
            Bark,
            StoneWall,
            RoofTile,
            RoofTileDark,
            RoofThatch,
            RoofSlate,
            ClothCream,
            ClothRed,
            ClothOchre,
            ClothBlue,
            Water,
            Opening,
            Iron,
            Wool,
            Hide,
            Glass,
            Rock,
            Goods,
        }

        [Serializable]
        public struct PartMaterial
        {
            public Part part;
            public Material material;
        }

        [SerializeField] private PartMaterial[] materials = Array.Empty<PartMaterial>();
        [Tooltip("Alpha-clipped Vegetation shader material for oak leaf-spray crowns and bushes.")]
        [SerializeField] private Material leavesMaterial;
        [SerializeField] private Material grassMaterial;
        [Tooltip("Grass seen from far away: crossed cards.")]
        [SerializeField] private Material tuftsMaterial;
        [SerializeField] private Material wheatMaterial;
        [SerializeField] private Material wheatTuftsMaterial;
        [SerializeField] private Material cropMaterial;
        [SerializeField] private Material reedsMaterial;
        [Tooltip("Soft alpha particle material for chimney smoke and sunlit dust.")]
        [SerializeField] private Material smokeMaterial;
        [Tooltip("Character prefabs (SagaBurst civilians) placed around the market square and lanes.")]
        [SerializeField] private GameObject[] villagerPrefabs = Array.Empty<GameObject>();
        [Tooltip("Unarmed weapon definition (W_Fists) equipped on townsfolk for bare-handed retaliation.")]
        [SerializeField] private WeaponDefinition fistsWeapon;
        [SerializeField] private int seed = 1047;
        [SerializeField] private bool chimneySmoke = true;
        [SerializeField] private bool ambientDust = true;

        private const string GeneratedName = "~Generated";
        public const string ArenaLayerName = Colosseum.ArenaLayerName;
        private const float WaterwheelSpeedDeg = 14f;

        private Transform _generated;
        private Transform _waterwheel;
        private Dictionary<Part, MeshBuilder> _parts;
        private MeshBuilder _colDirt;
        private MeshBuilder _colWood;
        private MeshBuilder _colStone;
        private ReflectionProbe _probe;
        private ReflectionProbe _riverProbe;
        private readonly List<Vector3> _chimneyTops = new List<Vector3>();
        private readonly List<Transform> _villagers = new List<Transform>();
        private readonly List<Mesh> _ownedMeshes = new List<Mesh>();

        private Dictionary<Part, TownMesh> _fine;
        private Texture2D _fieldMap;

        public Transform Generated => _generated;
        public Transform Waterwheel => _waterwheel;
        public ReflectionProbe ReflectionProbe => _probe;
        public ReflectionProbe RiverReflectionProbe => _riverProbe;
        public IReadOnlyList<Light> BrazierLights => Array.Empty<Light>();
        public IReadOnlyList<string> GroundParts => WetParts;
        private static readonly string[] WetParts = { "Grass", "Dirt", "DirtDark", "RoofTile", "RoofTileDark", "RoofThatch", "RoofSlate", "Rock" };
        /// <summary>Pale walls and ground throw light back into the shade, which skybox light alone leaves out.</summary>
        public float AmbientScale => 1.75f;
        public float GroundHeight(Vector3 position)
        {
            Vector3 p = position - transform.position;
            return transform.position.y + (_groundHeights != null ? Ground(p.x, p.z) : 0f);
        }

        public bool Sheltered(Vector3 position) => false;
        public int ChimneyCount => _chimneyTops.Count;
        public IReadOnlyList<Transform> Villagers => _villagers;

        /// <summary>The materials of what grows here.</summary>
        public struct PlantMaterials
        {
            public Material Leaves, Grass, Tufts, Wheat, WheatTufts, Crop, Reeds;
        }

        public void Configure(PartMaterial[] partMaterials, PlantMaterials plants, Material smoke = null,
            GameObject[] villagers = null, WeaponDefinition fists = null)
        {
            materials = partMaterials;
            leavesMaterial = plants.Leaves;
            grassMaterial = plants.Grass;
            tuftsMaterial = plants.Tufts;
            wheatMaterial = plants.Wheat;
            wheatTuftsMaterial = plants.WheatTufts;
            cropMaterial = plants.Crop;
            reedsMaterial = plants.Reeds;
            smokeMaterial = smoke;
            villagerPrefabs = villagers ?? Array.Empty<GameObject>();
            fistsWeapon = fists;
            Rebuild();
        }

        private void OnEnable() => Rebuild();

        private void OnDisable() => Clear();

        private void Update()
        {
            if (Application.isPlaying && _waterwheel != null)
            {
                // Spins continuously around its local X axle dipping into the stream.
                _waterwheel.Rotate(Vector3.right, -WaterwheelSpeedDeg * Time.deltaTime, Space.Self);
            }
        }

        public void Rebuild()
        {
            Clear();
            if (!isActiveAndEnabled)
            {
                return;
            }

            var root = new GameObject(GeneratedName) { hideFlags = HideFlags.DontSave };
            _generated = root.transform;
            _generated.SetParent(transform, false);
            _parts = new Dictionary<Part, MeshBuilder>();
            _colDirt = new MeshBuilder();
            _colWood = new MeshBuilder();
            _colStone = new MeshBuilder();
            _chimneyTops.Clear();

            _fine = new Dictionary<Part, TownMesh>();
            _detail = new System.Random(seed);
            AtTown();
            SurveyGround();
            BuildPalisade();
            BuildChurchAndGraveyard();
            BuildHouses();
            BuildMarketSquare();
            BuildBridgeAndWatermill();
            BuildFarmsAndPastures();
            BuildRiver();
            BuildGround(); // after everything that stands on it
            BuildMeadow();
            BuildTreesAndForests();
            BuildWorldBoundary();
            _generated.gameObject.AddComponent<RidingLimits>().Water(L.WaterSurfaceY);
            BuildAtmosphereParticles();

            foreach (KeyValuePair<Part, MeshBuilder> pair in _parts)
            {
                if (pair.Key != Part.Water && pair.Value.VertexCount > 0)
                {
                    pair.Value.CopyTo(Fine(pair.Key));
                }
            }

            foreach (KeyValuePair<Part, TownMesh> pair in _fine)
            {
                if (pair.Value.VertexCount > 0)
                {
                    AddPart(pair.Key, pair.Value.ToMesh($"Town_{pair.Key}"));
                }
            }

            AddPart(Part.Water, Mesh(Part.Water).ToMesh("Town_Water")).shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;

            AddCollisionMesh("Collision_Dirt", _colDirt, SurfaceKind.Dirt);
            AddCollisionMesh("Collision_Wood", _colWood, SurfaceKind.Wood);
            AddCollisionMesh("Collision_Stone", _colStone, SurfaceKind.Stone);

            int arenaLayer = LayerMask.NameToLayer(ArenaLayerName);
            if (arenaLayer >= 0)
            {
                foreach (Transform child in _generated.GetComponentsInChildren<Transform>(true))
                {
                    child.gameObject.layer = arenaLayer;
                }
            }

            // Spawn animated SagaBurst villagers outside the Arena layer so reflection probes see only static architecture.
            BuildVillagers(_detail);
            BuildReflectionProbes(arenaLayer);

            _parts = null;
            _fine = null;
            _colDirt = null;
            _colWood = null;
            _colStone = null;
        }

        private MeshRenderer AddPart(Part part, Mesh mesh)
        {
            var go = new GameObject(part.ToString()) { hideFlags = HideFlags.DontSave };
            go.transform.SetParent(_generated, false);
            go.AddComponent<MeshFilter>().sharedMesh = mesh;
            var renderer = go.AddComponent<MeshRenderer>();
            renderer.sharedMaterial = MaterialFor(part);
            return renderer;
        }

        private void AddCollisionMesh(string name, MeshBuilder builder, SurfaceKind kind)
        {
            if (builder.VertexCount == 0)
            {
                return;
            }

            var go = new GameObject(name) { hideFlags = HideFlags.DontSave };
            go.transform.SetParent(_generated, false);
            go.AddComponent<MeshCollider>().sharedMesh = builder.ToMesh($"Town_{name}", tangents: false);
            go.AddComponent<Surface>().Kind = kind;
        }

        private void Clear()
        {
            _probe = null;
            _riverProbe = null;
            _waterwheel = null;
            _chimneyTops.Clear();
            _villagers.Clear();
            foreach (Mesh owned in _ownedMeshes)
            {
                if (owned != null)
                {
                    DestroyAsset(owned);
                }
            }

            _ownedMeshes.Clear();
            if (_fieldMap != null)
            {
                DestroyAsset(_fieldMap);
                _fieldMap = null;
            }

            if (_generated == null)
            {
                _generated = transform.Find(GeneratedName);
            }

            if (_generated == null)
            {
                return;
            }

            foreach (MeshFilter filter in _generated.GetComponentsInChildren<MeshFilter>(true))
            {
                if (filter.sharedMesh != null && filter.sharedMesh.name.StartsWith("Town_", StringComparison.Ordinal))
                {
                    DestroyAsset(filter.sharedMesh);
                }
            }

            foreach (MeshCollider mc in _generated.GetComponentsInChildren<MeshCollider>(true))
            {
                if (mc.sharedMesh != null && mc.sharedMesh.name.StartsWith("Town_", StringComparison.Ordinal))
                {
                    DestroyAsset(mc.sharedMesh);
                }
            }

            DestroyAsset(_generated.gameObject);
            _generated = null;
        }

        private static void DestroyAsset(UnityEngine.Object o)
        {
            if (Application.isPlaying)
            {
                Destroy(o);
            }
            else
            {
                DestroyImmediate(o);
            }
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

        private MeshBuilder Mesh(Part part)
        {
            if (!_parts.TryGetValue(part, out MeshBuilder builder))
            {
                builder = new MeshBuilder { Vary = part == Part.Water ? null : _detail, GrainAlong = part == Part.Timber || part == Part.WoodPlanks };
                _parts[part] = builder;
            }

            return builder;
        }

        /// <summary>The mesh of a part, for shapes in the space set by <see cref="At"/> and <see cref="Within"/>.</summary>
        private TownMesh Fine(Part part)
        {
            if (!_fine.TryGetValue(part, out TownMesh mesh))
            {
                _fine[part] = mesh = new TownMesh();
            }

            mesh.Place = _place;
            return mesh;
        }

        // ------------------------------------------------------------------ reflection probes

        private void BuildReflectionProbes(int arenaLayer)
        {
            _probe = CreateProbe("ReflectionProbe", new Vector3(0f, 2.2f, 0f), new Vector3(130f, 36f, 130f),
                new Vector3(0f, 15.8f, 0f), arenaLayer);
            Vector3 bridge = L.BridgeCenter;
            _riverProbe = CreateProbe("RiverReflectionProbe", new Vector3(bridge.x - 1f, 2.0f, bridge.z + 10f),
                new Vector3(42f, 24f, 80f), new Vector3(0f, 10f, 0f), arenaLayer);

            if (Application.isPlaying)
            {
                StartCoroutine(RenderProbesAgain(_probe, _riverProbe));
            }
        }

        private ReflectionProbe CreateProbe(string name, Vector3 pos, Vector3 size, Vector3 center, int arenaLayer)
        {
            var go = new GameObject(name) { hideFlags = HideFlags.DontSave };
            go.transform.SetParent(_generated, false);
            go.transform.localPosition = pos;
            var probe = go.AddComponent<ReflectionProbe>();
            probe.mode = UnityEngine.Rendering.ReflectionProbeMode.Realtime;
            probe.refreshMode = UnityEngine.Rendering.ReflectionProbeRefreshMode.ViaScripting;
            probe.timeSlicingMode = UnityEngine.Rendering.ReflectionProbeTimeSlicingMode.NoTimeSlicing;
            probe.boxProjection = true;
            probe.size = size;
            probe.center = center;
            probe.resolution = 256;
            probe.hdr = true;
            if (arenaLayer >= 0)
            {
                probe.cullingMask = 1 << arenaLayer;
            }

            probe.RenderProbe();
            return probe;
        }

        private static System.Collections.IEnumerator RenderProbesAgain(ReflectionProbe a, ReflectionProbe b)
        {
            yield return null;
            yield return null;
            if (a != null) a.RenderProbe();
            if (b != null) b.RenderProbe();
        }

        // ------------------------------------------------------------------ particles

        private void BuildAtmosphereParticles()
        {
            if (smokeMaterial == null)
            {
                return;
            }

            if (chimneySmoke)
            {
                for (int i = 0; i < _chimneyTops.Count; i++)
                {
                    BuildChimneySmoke(_chimneyTops[i], (uint)(seed + i * 31));
                }
            }

            if (ambientDust)
            {
                BuildMarketDust();
            }
        }

        private void BuildChimneySmoke(Vector3 position, uint particleSeed)
        {
            var go = new GameObject("ChimneySmoke") { hideFlags = HideFlags.DontSave };
            go.transform.SetParent(_generated, false);
            go.transform.localPosition = position + Vector3.up * 0.25f;
            go.transform.localRotation = Quaternion.Euler(-90f, 0f, 0f);
            var system = go.AddComponent<ParticleSystem>();
            system.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
            system.useAutoRandomSeed = false;
            system.randomSeed = particleSeed;
            ParticleSystem.MainModule main = system.main;
            main.loop = true;
            main.playOnAwake = true;
            main.prewarm = true;
            main.duration = 8f;
            main.startLifetime = new ParticleSystem.MinMaxCurve(5.5f, 8.5f);
            main.startSpeed = new ParticleSystem.MinMaxCurve(0.6f, 1.1f);
            main.startSize = new ParticleSystem.MinMaxCurve(0.45f, 0.8f);
            main.startColor = new ParticleSystem.MinMaxGradient(new Color(0.88f, 0.87f, 0.85f, 0.28f), new Color(0.78f, 0.78f, 0.77f, 0.18f));
            main.simulationSpace = ParticleSystemSimulationSpace.World;
            main.maxParticles = 45;
            main.gravityModifier = -0.02f;
            ParticleSystem.EmissionModule emission = system.emission;
            emission.rateOverTime = 4.5f;
            ParticleSystem.ShapeModule shape = system.shape;
            shape.shapeType = ParticleSystemShapeType.Cone;
            shape.angle = 10f;
            shape.radius = 0.22f;
            ParticleSystem.VelocityOverLifetimeModule vel = system.velocityOverLifetime;
            vel.enabled = true;
            vel.space = ParticleSystemSimulationSpace.World;
            vel.x = new ParticleSystem.MinMaxCurve(0.35f, 0.55f);
            vel.y = new ParticleSystem.MinMaxCurve(0f, 0.1f);
            vel.z = new ParticleSystem.MinMaxCurve(0.15f, 0.3f);
            ParticleSystem.SizeOverLifetimeModule size = system.sizeOverLifetime;
            size.enabled = true;
            size.size = new ParticleSystem.MinMaxCurve(1f, AnimationCurve.Linear(0f, 0.6f, 1f, 3.2f));
            ParticleSystem.ColorOverLifetimeModule col = system.colorOverLifetime;
            col.enabled = true;
            var grad = new Gradient();
            grad.SetKeys(
                new[] { new GradientColorKey(Color.white, 0f), new GradientColorKey(new Color(0.92f, 0.92f, 0.94f), 1f) },
                new[] { new GradientAlphaKey(0f, 0f), new GradientAlphaKey(0.85f, 0.18f), new GradientAlphaKey(0.35f, 0.7f), new GradientAlphaKey(0f, 1f) });
            col.color = grad;
            var renderer = go.GetComponent<ParticleSystemRenderer>();
            renderer.sharedMaterial = smokeMaterial;
            renderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            renderer.receiveShadows = false;
            if (Application.isPlaying)
            {
                system.Play();
            }
        }

        private void BuildMarketDust()
        {
            var go = new GameObject("Dust") { hideFlags = HideFlags.DontSave };
            go.transform.SetParent(_generated, false);
            go.transform.localPosition = new Vector3(0f, 1.8f, 0f);
            var system = go.AddComponent<ParticleSystem>();
            system.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
            system.useAutoRandomSeed = false;
            system.randomSeed = (uint)seed;
            ParticleSystem.MainModule main = system.main;
            main.loop = true;
            main.playOnAwake = true;
            main.prewarm = true;
            main.duration = 10f;
            main.startLifetime = new ParticleSystem.MinMaxCurve(7f, 12f);
            main.startSpeed = new ParticleSystem.MinMaxCurve(0.03f, 0.14f);
            main.startSize = new ParticleSystem.MinMaxCurve(0.02f, 0.055f);
            main.startColor = new ParticleSystem.MinMaxGradient(new Color(1f, 0.95f, 0.82f, 0.28f), new Color(0.92f, 0.86f, 0.72f, 0.16f));
            main.simulationSpace = ParticleSystemSimulationSpace.World;
            main.maxParticles = 450;
            main.gravityModifier = 0f;
            ParticleSystem.EmissionModule emission = system.emission;
            emission.rateOverTime = 35f;
            ParticleSystem.ShapeModule shape = system.shape;
            shape.shapeType = ParticleSystemShapeType.Box;
            shape.scale = new Vector3(32f, 3.2f, 28f);
            ParticleSystem.NoiseModule noise = system.noise;
            noise.enabled = true;
            noise.strength = 0.1f;
            noise.frequency = 0.25f;
            ParticleSystem.ColorOverLifetimeModule col = system.colorOverLifetime;
            col.enabled = true;
            var grad = new Gradient();
            grad.SetKeys(
                new[] { new GradientColorKey(Color.white, 0f), new GradientColorKey(Color.white, 1f) },
                new[] { new GradientAlphaKey(0f, 0f), new GradientAlphaKey(1f, 0.2f), new GradientAlphaKey(1f, 0.8f), new GradientAlphaKey(0f, 1f) });
            col.color = grad;
            var renderer = go.GetComponent<ParticleSystemRenderer>();
            renderer.sharedMaterial = smokeMaterial;
            renderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            renderer.receiveShadows = false;
            if (Application.isPlaying)
            {
                system.Play();
            }
        }

        /// <summary>An unseen ring that keeps wanderers on the land; blades and arrows pass through it.</summary>
        private void BuildWorldBoundary()
        {
            const int pieces = 48;
            var ring = new MeshBuilder();
            for (int i = 0; i < pieces; i++)
            {
                float a0 = i * Mathf.PI * 2f / pieces, a1 = (i + 1) * Mathf.PI * 2f / pieces;
                Vector3 p0 = new Vector3(Mathf.Cos(a0), 0f, Mathf.Sin(a0)) * L.WorldWalkRadius + Vector3.down * 4f, p1 = new Vector3(Mathf.Cos(a1), 0f, Mathf.Sin(a1)) * L.WorldWalkRadius + Vector3.down * 4f;
                ring.Quad(p0, p1, p1 + Vector3.up * 44f, p0 + Vector3.up * 44f, -new Vector3(p0.x + p1.x, 0f, p0.z + p1.z).normalized);
            }

            AddCollisionMesh("Boundary", ring, SurfaceKind.Dirt);
            _generated.Find("Boundary").gameObject.AddComponent<InvisibleWall>();
        }
    }
}
