using System;
using System.Collections.Generic;
using MedievalCombat.Combat;
using UnityEngine;

namespace MedievalCombat.Arena
{
    /// <summary>
    /// A place of the middle ages that is built by code: the ground, what stands and grows on it, and
    /// the tools its builders share (see the other parts of this class). <see cref="MedievalTown"/> and
    /// <see cref="Fortress"/> say what stands where.
    ///
    /// Built on enable (in the editor too) and never saved, so the scene stores only the component and
    /// its materials. Visual meshes are merged one per material; colliders are split by
    /// <see cref="SurfaceKind"/> (dirt, wood, stone) so footsteps, blood/footprints and weapon
    /// impacts react to what they strike.
    /// </summary>
    [ExecuteAlways]
    public abstract partial class MedievalPlace : MonoBehaviour, IWeatherScenery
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
        [Tooltip("Soft alpha particle material for chimney smoke and sunlit dust.")]
        [SerializeField] private Material smokeMaterial;
        [SerializeField] protected int seed = 1047;
        [SerializeField] private bool chimneySmoke = true;
        [SerializeField] private bool ambientDust = true;

        private const string GeneratedName = "~Generated";
        public const string ArenaLayerName = Colosseum.ArenaLayerName;

        protected Transform _generated;
        private Dictionary<Part, MeshBuilder> _parts;
        protected MeshBuilder _colDirt;
        protected MeshBuilder _colWood;
        protected MeshBuilder _colStone;
        protected ReflectionProbe _probe;
        protected readonly List<Vector3> _chimneyTops = new List<Vector3>();
        protected readonly List<Mesh> _ownedMeshes = new List<Mesh>();
        private readonly Dictionary<(Material, Color), Material> _tinted = new Dictionary<(Material, Color), Material>();

        private Dictionary<Part, TownMesh> _fine;
        private Texture2D _fieldMap;

        /// <summary>From the middle to where the way is barred (m).</summary>
        protected abstract float WalkRadius { get; }
        /// <summary>The middle of the land one can walk on.</summary>
        protected virtual Vector2 WalkMiddle => Vector2.zero;
        /// <summary>Where dust hangs in the sun, round the middle.</summary>
        protected virtual Vector3 DustSpan => new Vector3(32f, 3.2f, 28f);
        public abstract IReadOnlyList<Light> BrazierLights { get; }
        public abstract bool Sheltered(Vector3 position);
        public IReadOnlyList<string> GroundParts => WetParts;
        private static readonly string[] WetParts = { "Grass", "Dirt", "DirtDark", "RoofTile", "RoofTileDark", "RoofThatch", "RoofSlate", "Rock" };
        /// <summary>Pale walls and ground throw light back into the shade, which skybox light alone leaves out.</summary>
        public virtual float AmbientScale => 1.75f;

        public Transform Generated => _generated;
        public ReflectionProbe ReflectionProbe => _probe;

        public float GroundHeight(Vector3 position)
        {
            Vector3 p = position - transform.position;
            return transform.position.y + (_groundHeights != null ? Ground(p.x, p.z) : 0f);
        }

        public int ChimneyCount => _chimneyTops.Count;

        /// <summary>The materials of what grows here.</summary>
        public struct PlantMaterials
        {
            public Material Leaves, Grass, Tufts, Wheat, WheatTufts, Crop, Reeds;
        }

        /// <summary>Takes what it is built of; the caller rebuilds it once it has the rest.</summary>
        protected void Take(PartMaterial[] partMaterials, PlantMaterials plants, Material smoke)
        {
            materials = partMaterials;
            leavesMaterial = plants.Leaves;
            grassMaterial = plants.Grass;
            tuftsMaterial = plants.Tufts;
            smokeMaterial = smoke;
        }

        private void OnEnable() => Rebuild();

        private void OnDisable() => Clear();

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
            _piecesApart = 0;
            _panesOutside = _panesInside = null;
            AtTown();
            SurveyGround();
            BuildPlace();
            BuildWorldBoundary();
            BuildAtmosphereParticles();

            PutUp(_generated);
            Glaze();
            int arenaLayer = ToArenaLayer(_generated);

            // The people stay off the Arena layer, so that reflection probes see only what stands still.
            Populate();
            BuildReflectionProbes(arenaLayer);

            _parts = null;
            _fine = null;
            _colDirt = null;
            _colWood = null;
            _colStone = null;
        }

        /// <summary>Makes objects of what has been drawn, one for each material and each kind of thing to bump into.</summary>
        private void PutUp(Transform parent)
        {
            Draw(parent);
            AddCollisionMesh("Collision_Dirt", _colDirt, SurfaceKind.Dirt, parent);
            AddCollisionMesh("Collision_Wood", _colWood, SurfaceKind.Wood, parent);
            AddCollisionMesh("Collision_Stone", _colStone, SurfaceKind.Stone, parent);
        }

        private void Draw(Transform parent)
        {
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
                    AddPart(pair.Key, pair.Value.ToMesh($"Town_{pair.Key}"), parent);
                }
            }

            if (_parts.TryGetValue(Part.Water, out MeshBuilder water))
            {
                AddPart(Part.Water, water.ToMesh("Town_Water"), parent).shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            }
        }

        private static int ToArenaLayer(Transform root)
        {
            int arenaLayer = LayerMask.NameToLayer(ArenaLayerName);
            if (arenaLayer >= 0)
            {
                foreach (Transform child in root.GetComponentsInChildren<Transform>(true))
                {
                    child.gameObject.layer = arenaLayer;
                }
            }

            return arenaLayer;
        }

        private int _piecesApart;

        /// <summary>
        /// Builds something that is an object of its own, to be moved or taken away later: a gate, a cart. It is
        /// drawn with the same tools in its own space, now or long after the place itself was built.
        /// </summary>
        /// <param name="parent">Null: the place itself.</param>
        protected Transform Apart(string name, Transform parent, Vector3 at, Quaternion turned, Action build)
        {
            (Dictionary<Part, MeshBuilder> parts, Dictionary<Part, TownMesh> fine, MeshBuilder dirt, MeshBuilder wood, MeshBuilder stone, Matrix4x4 place, System.Random detail) =
                (_parts, _fine, _colDirt, _colWood, _colStone, _place, _detail);
            (_parts, _fine) = (new Dictionary<Part, MeshBuilder>(), new Dictionary<Part, TownMesh>());
            (_colDirt, _colWood, _colStone) = (new MeshBuilder(), new MeshBuilder(), new MeshBuilder());
            _detail = new System.Random(seed + 7919 * ++_piecesApart); // what is built after it does not change with it
            AtTown();
            build();
            AtTown();

            var go = new GameObject(name) { hideFlags = HideFlags.DontSave };
            go.transform.SetParent(parent != null ? parent : _generated, false);
            go.transform.SetLocalPositionAndRotation(at, turned);
            PutUp(go.transform);
            ToArenaLayer(go.transform);
            (_parts, _fine, _colDirt, _colWood, _colStone, _place, _detail) = (parts, fine, dirt, wood, stone, place, detail);
            return go.transform;
        }

        /// <summary>Everything that stands, lies and grows here, with <see cref="BuildGround"/> after what stands on it.</summary>
        protected abstract void BuildPlace();

        /// <summary>The people and what moves.</summary>
        protected abstract void Populate();

        protected abstract void BuildReflectionProbes(int arenaLayer);

        /// <summary>Lets go of what <see cref="BuildPlace"/> and <see cref="Populate"/> kept hold of.</summary>
        protected abstract void Forget();

        private MeshRenderer AddPart(Part part, Mesh mesh, Transform parent)
        {
            var go = new GameObject(part.ToString()) { hideFlags = HideFlags.DontSave };
            go.transform.SetParent(parent, false);
            go.AddComponent<MeshFilter>().sharedMesh = mesh;
            var renderer = go.AddComponent<MeshRenderer>();
            renderer.sharedMaterial = MaterialFor(part);
            return renderer;
        }

        protected void AddCollisionMesh(string name, MeshBuilder builder, SurfaceKind kind, Transform parent = null)
        {
            if (builder.VertexCount == 0)
            {
                return;
            }

            var go = new GameObject(name) { hideFlags = HideFlags.DontSave };
            go.transform.SetParent(parent != null ? parent : _generated, false);
            go.AddComponent<MeshCollider>().sharedMesh = builder.ToMesh($"Town_{name}", tangents: false);
            go.AddComponent<Surface>().Kind = kind;
        }

        /// <summary>
        /// Gives a renderer a colour of its own with a copy of each of its materials, shared by all that
        /// wear that colour. Not with a MaterialPropertyBlock: on a skinned mesh whose material has GPU
        /// instancing, that draws it see-through and smeared (Unity 6000.7.1).
        /// </summary>
        protected void Tint(Renderer renderer, Color colour)
        {
            Material[] worn = renderer.sharedMaterials;
            for (int i = 0; i < worn.Length; i++)
            {
                if (worn[i] == null)
                {
                    continue;
                }

                if (!_tinted.TryGetValue((worn[i], colour), out Material tinted))
                {
                    tinted = new Material(worn[i]) { name = worn[i].name, hideFlags = HideFlags.DontSave };
                    tinted.SetColor("_BaseColor", colour);
                    _tinted.Add((worn[i], colour), tinted);
                }

                worn[i] = tinted;
            }

            renderer.sharedMaterials = worn;
        }

        private void Clear()
        {
            _probe = null;
            _chimneyTops.Clear();
            ForgetFires();
            _closed.Clear();
            Forget();
            foreach (Mesh owned in _ownedMeshes)
            {
                if (owned != null)
                {
                    DestroyAsset(owned);
                }
            }

            _ownedMeshes.Clear();
            foreach (Material tinted in _tinted.Values)
            {
                if (tinted != null)
                {
                    DestroyAsset(tinted);
                }
            }

            _tinted.Clear();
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

        protected static void DestroyAsset(UnityEngine.Object o)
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

        protected Material MaterialFor(Part part)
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

        protected MeshBuilder Mesh(Part part)
        {
            if (!_parts.TryGetValue(part, out MeshBuilder builder))
            {
                builder = new MeshBuilder { Vary = part == Part.Water ? null : _detail, GrainAlong = part == Part.Timber || part == Part.WoodPlanks };
                _parts[part] = builder;
            }

            return builder;
        }

        /// <summary>The mesh of a part, for shapes in the space set by <see cref="At"/> and <see cref="Within"/>.</summary>
        protected TownMesh Fine(Part part)
        {
            if (!_fine.TryGetValue(part, out TownMesh mesh))
            {
                _fine[part] = mesh = new TownMesh();
            }

            mesh.Place = _place;
            return mesh;
        }

        /// <summary>
        /// Builds something that moves about on its own (a straw man that can be knocked over): its meshes,
        /// one for each part, are kept apart from the place's own.
        /// </summary>
        protected List<(Part part, Mesh mesh)> Apart(string name, Action build)
        {
            (Dictionary<Part, MeshBuilder> parts, Dictionary<Part, TownMesh> fine, Matrix4x4 place) before = (_parts, _fine, _place);
            (_parts, _fine, _place) = (new Dictionary<Part, MeshBuilder>(), new Dictionary<Part, TownMesh>(), Matrix4x4.identity);
            build();
            var meshes = new List<(Part, Mesh)>();
            foreach (KeyValuePair<Part, TownMesh> pair in _fine)
            {
                if (pair.Value.VertexCount > 0)
                {
                    Mesh mesh = pair.Value.ToMesh($"Town_{name}_{pair.Key}");
                    _ownedMeshes.Add(mesh);
                    meshes.Add((pair.Key, mesh));
                }
            }

            (_parts, _fine, _place) = before;
            return meshes;
        }

        protected ReflectionProbe CreateProbe(string name, Vector3 pos, Vector3 size, Vector3 center, int arenaLayer)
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

        protected static System.Collections.IEnumerator RenderProbesAgain(params ReflectionProbe[] probes)
        {
            yield return null;
            yield return null;
            foreach (ReflectionProbe probe in probes)
            {
                if (probe != null)
                {
                    probe.RenderProbe();
                }
            }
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
                BuildDust();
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

        private void BuildDust()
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
            shape.scale = DustSpan;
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
            Vector3 middle = new Vector3(WalkMiddle.x, -4f, WalkMiddle.y);
            for (int i = 0; i < pieces; i++)
            {
                float a0 = i * Mathf.PI * 2f / pieces, a1 = (i + 1) * Mathf.PI * 2f / pieces;
                Vector3 p0 = new Vector3(Mathf.Cos(a0), 0f, Mathf.Sin(a0)) * WalkRadius, p1 = new Vector3(Mathf.Cos(a1), 0f, Mathf.Sin(a1)) * WalkRadius;
                ring.Quad(middle + p0, middle + p1, middle + p1 + Vector3.up * 44f, middle + p0 + Vector3.up * 44f, -new Vector3(p0.x + p1.x, 0f, p0.z + p1.z).normalized);
            }

            AddCollisionMesh("Boundary", ring, SurfaceKind.Dirt);
            _generated.Find("Boundary").gameObject.AddComponent<InvisibleWall>();
        }

        /// <summary>
        /// Keeps what is put there out of the saved scene. Not for people who live in play: FindObjectsByType
        /// leaves out whatever is marked, and the sounds, the footprints and the duel would not know of them.
        /// </summary>
        protected static void MarkDontSave(GameObject root)
        {
            foreach (Transform t in root.GetComponentsInChildren<Transform>(true))
            {
                t.gameObject.hideFlags = HideFlags.DontSave;
            }
        }
    }
}
