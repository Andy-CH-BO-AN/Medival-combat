using System;
using System.Collections.Generic;
using MedievalCombat.Combat;
using UnityEngine;
using L = MedievalCombat.Arena.ColosseumLayout;

namespace MedievalCombat.Arena
{
    /// <summary>
    /// Generates the Roman colosseum around the duel sand from <see cref="ColosseumLayout"/>: the sand,
    /// the podium wall with its marble facing and vaulted gates (Colosseum.Gates), three tiers of stone
    /// benches with doorways and a colonnade on top (Colosseum.Cavea), the outer wall of open arcades and
    /// the porch of the main entrance (Colosseum.Facade), the Imperial box (Colosseum.Pulvinar), the awning
    /// and all other cloth (Colosseum.Cloth), statues, braziers, the tunnels out (Colosseum.Tunnels), the
    /// city outside (<see cref="RomanCityLayout"/>, Colosseum.City and its neighbours), the public
    /// (Colosseum.Spectators), dust drifting over the sand, and a reflection probe so metal, gold and marble in
    /// and around the arena reflect the colosseum instead of the default sky. All of it is on the
    /// <c>Arena</c> layer, which is all that probe sees.
    ///
    /// Everything is built when the component is enabled (in the editor too) and never saved, so
    /// the scene holds only this component, its materials, the two statue meshes and the figures of the
    /// public. One mesh per material keeps it to a few dozen draw calls. The sand, walls and stands get
    /// colliders.
    /// </summary>
    [ExecuteAlways]
    public sealed partial class Colosseum : MonoBehaviour, IWeatherScenery
    {
        public enum Part
        {
            Sand,
            Tread,
            Riser,
            Walkway,
            Facade,
            Trim,
            Opening,
            Marble,
            Gold,
            Cloth,
            ClothLight,
            Bronze,
            Iron,
            Paving,
            Grass,
            Foliage,
            Bark,
            Crowd,
            /// <summary>The statues' own marble: smooth and untextured (Marble is the textured stonework).</summary>
            Statue,
            /// <summary>Weathered Roman timber: roofs, floors, market stalls and carts.</summary>
            Wood,
            /// <summary>Terracotta roof tiles.</summary>
            RoofTile,
            /// <summary>Warm ochre cloth for awnings.</summary>
            ClothOchre,
            /// <summary>Roman brick: the vaults of the gates, tunnels and arcades, and the wall behind the colonnade.</summary>
            Brick,
            /// <summary>Limewashed walls of the city's houses.</summary>
            Plaster,
            /// <summary>The basalt of the city's streets.</summary>
            Road,
            /// <summary>Fountains, baths and the river.</summary>
            Water,
            /// <summary>Leaves, needles and grass of the city's plants; their materials are fields of their own.</summary>
            Leaves,
            Needles,
            Tufts,
            /// <summary>The people in the city's streets.</summary>
            Folk,
        }

        [Serializable]
        public struct PartMaterial
        {
            public Part part;
            public Material material;
        }

        [SerializeField] private PartMaterial[] materials = Array.Empty<PartMaterial>();
        [Tooltip("Additive particle material for the brazier flames.")]
        [SerializeField] private Material fireMaterial;
        [Tooltip("Statue figures (static meshes, standing on the origin, facing +Z).")]
        [SerializeField] private Mesh oratorStatue;
        [SerializeField] private Mesh legionaryStatue;
        [SerializeField, Range(48, 384)] private int sectors = 192;
        [SerializeField] private int treeSeed = 7;
        [SerializeField] private bool braziersLit = true;
        [Tooltip("The public on the benches and those who stand about.")]
        [SerializeField] private bool crowd = true;
        [Tooltip("The portcullises are up, except under the Imperial box: the gates can be walked into. In play they always are, but in a battle.")]
        [SerializeField] private bool gatesOpen;
        [Tooltip("The roads to the city's five gates can be walked, and under the stands every arch is open, with the corridors and stairs behind them. With the gates open only; in play they are, but in a battle.")]
        [SerializeField] private bool roadsOpen;
        /// <summary>The Germans come: everybody has fled, and the gates of the sand are ways through too. With the roads open only.</summary>
        private bool _stormed;

        /// <summary>Where the gate to the fortress stands (degrees): seen from the start between two of the mounts, clear of the horses.</summary>
        public const float FortressGate = 318f;
        [SerializeField, Range(0f, 1f)] private float crowdFill = 0.62f;
        [SerializeField] private int crowdSeed = 17;
        [Tooltip("Soft alpha particle material for the dust drifting over the sand.")]
        [SerializeField] private Material dustMaterial;
        [Tooltip("Textured broadleaf foliage material (MedievalCombat/Vegetation) for the trees outside.")]
        [SerializeField] private Material leavesMaterial;
        [Tooltip("Textured conifer/cypress foliage material (MedievalCombat/Vegetation) for cypresses and pines.")]
        [SerializeField] private Material spruceMaterial;
        [Tooltip("Alpha-clipped grass tuft material (MedievalCombat/Vegetation) for the grass outside.")]
        [SerializeField] private Material tuftsMaterial;
        [Tooltip("3D civilian/villager prefabs baked into the instanced spectator pool.")]
        [SerializeField] private GameObject[] spectatorCivilians = Array.Empty<GameObject>();
        [Tooltip("3D Roman statesman prefabs for the Imperial box and front rows.")]
        [SerializeField] private GameObject[] spectatorStatesmen = Array.Empty<GameObject>();
        [Tooltip("3D Roman guard prefabs flanking the Imperial box and the tunnels.")]
        [SerializeField] private GameObject[] spectatorGuards = Array.Empty<GameObject>();
        [Tooltip("At most this many figures that stir, with the full models: box, terrace and front rows.")]
        [SerializeField, Range(0, 400)] private int realSpectatorCount = 100;
        [Tooltip("Models/Spectators/Spectators.txt: the small static figures that fill the benches (Crowd material).")]
        [SerializeField] private TextAsset crowdFigures;
        [Tooltip("Models/Spectators/StreetFolk.bytes: the people of the city, walking, selling, talking (Folk material).")]
        [SerializeField] private TextAsset streetFolk;

        private const string GeneratedName = "~Generated";
        /// <summary>Layer of every generated object (Project Settings > Tags and Layers).</summary>
        public const string ArenaLayerName = "Arena";
        private const float StatueFigureHeight = 2.4f;
        private const float PedestalHalf = 0.6f;
        private const float PedestalHeight = 1.2f;

        private Transform _generated;
        private Dictionary<Part, MeshBuilder> _parts;
        private MeshBuilder _collision;

        /// <summary>Statues placed by the last build (pedestal tops, figure scale, yaw).</summary>
        public IReadOnlyList<Transform> Statues => _statues;
        public IReadOnlyList<Light> BrazierLights => _lights;
        public Transform Generated => _generated;
        public bool GatesOpen => gatesOpen;
        public ReflectionProbe ReflectionProbe => _probe;
        public IReadOnlyList<string> GroundParts => WetParts;
        private static readonly string[] WetParts = { "Sand", "Paving", "Tread", "Walkway", "City/Ground/Facade", "City/Ground/Road", "City/Ground/Grass" };

        public float AmbientScale => 1f;

        public float GroundHeight(Vector3 position) => transform.position.y + RomanCityLayout.Height(position.x - transform.position.x, position.z - transform.position.z);

        public bool Sheltered(Vector3 position) => IsInExitTunnel(position - transform.position) || IsUnderTheStands(position - transform.position) || (_view != null && _view.InRoom(position - transform.position));

        private readonly List<Transform> _statues = new List<Transform>();
        private readonly List<Light> _lights = new List<Light>();
        private readonly List<Mesh> _ownedMeshes = new List<Mesh>();
        private ReflectionProbe _probe;
        private ColosseumSpectatorPool _spectatorPool;

        /// <summary>The runtime instanced 3D spectator pool (null in edit mode or when disabled).</summary>
        public ColosseumSpectatorPool SpectatorPool => _spectatorPool;

        public void Configure(PartMaterial[] partMaterials, Material fire, Mesh orator, Mesh legionary, Material dust = null,
            Material leaves = null, Material spruce = null, Material tufts = null,
            GameObject[] civilians = null, GameObject[] statesmen = null, GameObject[] guards = null, TextAsset figures = null, TextAsset folk = null)
        {
            materials = partMaterials;
            fireMaterial = fire;
            dustMaterial = dust;
            oratorStatue = orator;
            legionaryStatue = legionary;
            leavesMaterial = leaves;
            spruceMaterial = spruce;
            tuftsMaterial = tufts;
            spectatorCivilians = civilians ?? Array.Empty<GameObject>();
            spectatorStatesmen = statesmen ?? Array.Empty<GameObject>();
            spectatorGuards = guards ?? Array.Empty<GameObject>();
            crowdFigures = figures;
            streetFolk = folk;
            Rebuild();
        }

        /// <summary>Opens or shuts the gates (all but the one under the Imperial box) and builds it anew.</summary>
        public void SetGatesOpen(bool open)
        {
            gatesOpen = open;
            Rebuild();
        }

        private void OnEnable()
        {
            if (Application.isPlaying && OpensRoadsIn == gameObject.scene.name)
            {
                (gatesOpen, roadsOpen, _stormed) = (true, true, true);
            }
            else if (Application.isPlaying && StaysShutIn != gameObject.scene.name)
            {
                gatesOpen = roadsOpen = true; // the same arena to start in and to fight a duel in (DuelMatch)
            }

            Rebuild();
        }

        private void OnDisable() => Clear();

        public void Rebuild()
        {
            Clear();
            if (!isActiveAndEnabled)
            {
                return;
            }

            var root = new GameObject(GeneratedName);
            root.hideFlags = HideFlags.DontSave;
            _generated = root.transform;
            _generated.SetParent(transform, false);
            _parts = new Dictionary<Part, MeshBuilder>();
            _collision = new MeshBuilder();
            _spectatorSeats.Clear();

            BuildArenaFloor();
            BuildPodium();
            BuildPodiumStairs();
            BuildStands();
            BuildFacade();
            BuildPortico();
            BuildPulvinar();
            BuildPulvinarStairs();
            BuildExitTunnels();
            BuildCorridors();
            BuildStairways();
            BuildSeatSlopes();
            BuildStatues();
            BuildBraziers();
            BuildBanners();
            BuildVelarium();
            PlanRealSpectators();
            BuildDust();

            foreach (KeyValuePair<Part, MeshBuilder> pair in _parts)
            {
                var go = new GameObject(pair.Key.ToString()) { hideFlags = HideFlags.DontSave };
                go.transform.SetParent(_generated, false);
                go.AddComponent<MeshFilter>().sharedMesh = pair.Value.ToMesh($"Colosseum_{pair.Key}");
                go.AddComponent<MeshRenderer>().sharedMaterial = MaterialFor(pair.Key);
            }

            var collision = new GameObject("Collision") { hideFlags = HideFlags.DontSave };
            collision.transform.SetParent(_generated, false);
            collision.AddComponent<MeshCollider>().sharedMesh = _collision.ToMesh("Colosseum_Collision", tangents: false);

            int arenaLayer = LayerMask.NameToLayer(ArenaLayerName);
            if (arenaLayer >= 0)
            {
                foreach (Transform child in _generated.GetComponentsInChildren<Transform>(true))
                {
                    child.gameObject.layer = arenaLayer;
                }
            }

            SpawnPublic(arenaLayer);
            BuildReflectionProbe(arenaLayer);
            SpawnRealSpectators();

            _parts = null;
            _collision = null;
            if (gatesOpen)
            {
                FoundCity(); // in a battle nobody can get out: there it waits until somebody looks (LateUpdate)
            }
        }

        private void Clear()
        {
            ForgetCity();
            _statues.Clear();
            _lights.Clear();
            _probe = null;
            (_spectatorPool, _nearPublic) = (null, null);
            for (int i = 0; i < _ownedMeshes.Count; i++)
            {
                if (_ownedMeshes[i] != null)
                {
                    DestroyAsset(_ownedMeshes[i]);
                }
            }

            _ownedMeshes.Clear();
            if (_generated == null)
            {
                Transform found = transform.Find(GeneratedName);
                _generated = found;
            }

            if (_generated == null)
            {
                return;
            }

            foreach (MeshFilter filter in _generated.GetComponentsInChildren<MeshFilter>(true))
            {
                if (filter.sharedMesh != null && filter.sharedMesh.name.StartsWith("Colosseum_", StringComparison.Ordinal))
                {
                    DestroyAsset(filter.sharedMesh);
                }
            }

            foreach (MeshCollider meshCollider in _generated.GetComponentsInChildren<MeshCollider>(true))
            {
                if (meshCollider.sharedMesh != null && meshCollider.sharedMesh.name.StartsWith("Colosseum_", StringComparison.Ordinal))
                {
                    DestroyAsset(meshCollider.sharedMesh);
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

        /// <summary>
        /// A box-projected reflection probe filling the arena at eye height, reaching just past the
        /// podium wall to the statues by the Imperial box. It is realtime but rendered once, here,
        /// after the meshes exist: the colosseum never changes, and its geometry is generated at
        /// load, so there is nothing to bake it from in the editor. It sees only the arena layer,
        /// so the fighters standing in the scene at load are not frozen into every reflection.
        /// </summary>
        private void BuildReflectionProbe(int arenaLayer)
        {
            const float probeHeight = 1.7f;
            float boxHeight = L.ParapetTopY + 5f; // ParapetTopY is computed, not a constant
            const float beyondWall = 3f;
            var go = new GameObject("ReflectionProbe") { hideFlags = HideFlags.DontSave };
            go.transform.SetParent(_generated, false);
            go.transform.localPosition = new Vector3(0f, probeHeight, 0f);
            _probe = go.AddComponent<ReflectionProbe>();
            _probe.mode = UnityEngine.Rendering.ReflectionProbeMode.Realtime;
            _probe.refreshMode = UnityEngine.Rendering.ReflectionProbeRefreshMode.ViaScripting;
            _probe.timeSlicingMode = UnityEngine.Rendering.ReflectionProbeTimeSlicingMode.NoTimeSlicing;
            _probe.boxProjection = true;
            _probe.size = new Vector3(2f * (L.ArenaA + beyondWall), boxHeight, 2f * (L.ArenaB + beyondWall));
            if (arenaLayer >= 0)
            {
                _probe.cullingMask = 1 << arenaLayer;
            }

            _probe.center = new Vector3(0f, boxHeight * 0.5f - probeHeight, 0f);
            _probe.resolution = 256;
            _probe.hdr = true;
            _probe.RenderProbe();
            if (Application.isPlaying)
            {
                // The skybox ambient is recomputed just after the scene loads (RenderQuality), after
                // this first render; render again once it has settled.
                StartCoroutine(RenderProbeAgain(_probe));
            }
        }

        private static System.Collections.IEnumerator RenderProbeAgain(ReflectionProbe probe)
        {
            yield return null;
            yield return null;
            if (probe != null)
            {
                probe.RenderProbe();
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
                builder = new MeshBuilder();
                if (UsesWeatheredVertexColor(part))
                {
                    builder.Vary = new System.Random(101 + (int)part * 37 + _lotSeed);
                    builder.Spread = part == Part.Cloth || part == Part.ClothLight || part == Part.ClothOchre ? 0.08f : 0.11f;
                    builder.GrainAlong = part == Part.Wood || part == Part.Bark;
                    builder.Dim = _lot != null && _detail == Detail.Inside ? Indoors : 1f;
                }

                _parts[part] = builder;
            }

            return builder;
        }

        private static bool UsesWeatheredVertexColor(Part part) =>
            part != Part.Crowd && part != Part.Sand && part != Part.Grass && part != Part.Statue && part != Part.Opening && part != Part.Water;

        // ------------------------------------------------------------------ sweeps

        /// <summary>
        /// Sweeps the cross-section segment (d0, y0) → (d1, y1) round the ellipse from
        /// <paramref name="from"/> to <paramref name="to"/>. <paramref name="facing"/> is the face
        /// direction in the section plane: x outward, y up.
        /// </summary>
        private void Sweep(MeshBuilder builder, float d0, float y0, float d1, float y1, Vector2 facing,
            float from = 0f, float to = Mathf.PI * 2f, int count = 0, float shift = 0f)
        {
            if (count <= 0)
            {
                count = Mathf.Max(1, Mathf.CeilToInt(sectors * (to - from) / (Mathf.PI * 2f)));
            }

            facing.Normalize();
            float v = new Vector2(d1 - d0, y1 - y0).magnitude;
            float u = shift; // metres along the d0 edge, summed so neighbouring sectors meet exactly
            for (int i = 0; i < count; i++)
            {
                float t0 = Mathf.Lerp(from, to, i / (float)count), t1 = Mathf.Lerp(from, to, (i + 1) / (float)count);
                Vector3 a = L.Point(t0, d0, y0), b = L.Point(t1, d0, y0), c = L.Point(t1, d1, y1), d = L.Point(t0, d1, y1);
                Vector3 n0 = L.Normal(t0) * facing.x + Vector3.up * facing.y;
                Vector3 n1 = L.Normal(t1) * facing.x + Vector3.up * facing.y;
                float u0 = u, u1 = u + Vector3.Distance(a, b);
                u = u1;
                builder.Quad(a, b, c, d, n0, n1, n1, n0, (n0 + n1) * 0.5f, new Vector2(u0, 0f), new Vector2(u1, v));
            }
        }

        private void Sweep(Part part, float d0, float y0, float d1, float y1, Vector2 facing, bool collide = false)
        {
            Sweep(Mesh(part), d0, y0, d1, y1, facing);
            if (collide)
            {
                Sweep(_collision, d0, y0, d1, y1, facing);
            }
        }

        // ------------------------------------------------------------------ arena

        private void BuildArenaFloor()
        {
            // Rings with vertex colours for TownGround: r = trodden down to the earth, g = dug over, b = wet, a = pale dry sand.
            const int rings = 22;
            var mesh = new Mesh { name = "Colosseum_Sand", hideFlags = HideFlags.DontSave };
            int ringVerts = sectors;
            var verts = new List<Vector3>(1 + rings * ringVerts);
            var norms = new List<Vector3>(1 + rings * ringVerts);
            var cols = new List<Color32>(1 + rings * ringVerts);
            var tris = new List<int>(sectors * 3 + (rings - 1) * sectors * 6);
            List<Opening> openings = Openings();

            verts.Add(Vector3.zero);
            norms.Add(Vector3.up);
            cols.Add(SandColour(Vector3.zero, 0f, openings));
            for (int r = 1; r <= rings; r++)
            {
                float f = r / (float)rings;
                for (int i = 0; i < sectors; i++)
                {
                    Vector3 edge = L.Point(i * Mathf.PI * 2f / sectors, 0.3f);
                    var at = new Vector3(edge.x * f, 0f, edge.z * f);
                    verts.Add(at);
                    norms.Add(Vector3.up);
                    cols.Add(SandColour(at, f, openings));
                }
            }

            for (int i = 0; i < sectors; i++)
            {
                int next = (i + 1) % sectors;
                tris.Add(0);
                tris.Add(1 + next);
                tris.Add(1 + i);
            }

            for (int r = 0; r < rings - 1; r++)
            {
                int a0 = 1 + r * ringVerts, b0 = 1 + (r + 1) * ringVerts;
                for (int i = 0; i < sectors; i++)
                {
                    int next = (i + 1) % sectors;
                    tris.Add(a0 + i); tris.Add(a0 + next); tris.Add(b0 + next);
                    tris.Add(a0 + i); tris.Add(b0 + next); tris.Add(b0 + i);
                }
            }

            mesh.SetVertices(verts);
            mesh.SetNormals(norms);
            mesh.SetColors(cols);
            mesh.SetTriangles(tris, 0);
            mesh.RecalculateBounds();
            _ownedMeshes.Add(mesh);

            var sandGo = new GameObject("Sand") { hideFlags = HideFlags.DontSave };
            sandGo.transform.SetParent(_generated, false);
            sandGo.AddComponent<MeshFilter>().sharedMesh = mesh;
            sandGo.AddComponent<MeshRenderer>().sharedMaterial = MaterialFor(Part.Sand);

            var floor = new GameObject("ArenaFloor") { hideFlags = HideFlags.DontSave };
            floor.transform.SetParent(_generated, false);
            var box = floor.AddComponent<BoxCollider>();
            box.center = new Vector3(0f, -0.5f, 0f);
            box.size = new Vector3(L.ArenaA * 2f + 2f, 1f, L.ArenaB * 2f + 2f);
            floor.AddComponent<Surface>().Kind = SurfaceKind.Dirt;
        }

        /// <summary>
        /// How the sand lies: trodden where the fighting is and along the ways in from the gates, raked and
        /// watered in broad strips before the games, swept up pale and dry along the foot of the wall.
        /// </summary>
        private static Color32 SandColour(Vector3 at, float out01, List<Opening> openings)
        {
            float broad = Mathf.PerlinNoise(at.x * 0.13f + 40f, at.z * 0.13f + 12f), small = Mathf.PerlinNoise(at.x * 0.55f + 9f, at.z * 0.55f + 77f);
            float trodden = 0.30f * Mathf.SmoothStep(1f, 0f, out01 * 1.25f) + 0.26f * (small - 0.35f);
            foreach (Opening opening in openings)
            {
                Vector3 mouth = L.Point(opening.Theta, 0f), way = -mouth.normalized;
                float along = Vector3.Dot(at - mouth, way), across = Vector3.Cross(at - mouth, way).magnitude;
                trodden = Mathf.Max(trodden, 0.52f * Mathf.SmoothStep(1f, 0f, across / (1.4f + along * 0.12f)) * Mathf.SmoothStep(1f, 0f, along / 17f));
            }

            float wet = Mathf.SmoothStep(0f, 1f, (broad - 0.58f) / 0.25f) * 0.3f * (1f - out01 * out01);
            float dry = 0.42f + 0.5f * Mathf.SmoothStep(0f, 1f, (out01 - 0.82f) / 0.18f) + (broad - 0.5f) * 0.5f;
            return new Color(Mathf.Clamp01(trodden), 0f, Mathf.Clamp01(wet), Mathf.Clamp01(dry));
        }

        private void SweepSkipping(Part? part, float d0, float y0, float d1, float y1, Vector2 facing,
            Func<float, bool> skip, bool collide = false)
        {
            MeshBuilder builder = part.HasValue ? Mesh(part.Value) : null;
            facing.Normalize();
            float v = new Vector2(d1 - d0, y1 - y0).magnitude;
            float u = 0f;
            for (int i = 0; i < sectors; i++)
            {
                float t0 = i * Mathf.PI * 2f / sectors;
                float t1 = (i + 1) * Mathf.PI * 2f / sectors;
                Vector3 a = L.Point(t0, d0, y0), b = L.Point(t1, d0, y0), c = L.Point(t1, d1, y1), d = L.Point(t0, d1, y1);
                float u0 = u, u1 = u + Vector3.Distance(a, b);
                u = u1;
                if (skip != null && skip((t0 + t1) * 0.5f))
                {
                    continue;
                }

                Vector3 n0 = L.Normal(t0) * facing.x + Vector3.up * facing.y;
                Vector3 n1 = L.Normal(t1) * facing.x + Vector3.up * facing.y;
                builder?.Quad(a, b, c, d, n0, n1, n1, n0, (n0 + n1) * 0.5f, new Vector2(u0, 0f), new Vector2(u1, v));
                if (collide)
                {
                    _collision.Quad(a, b, c, d, n0, n1, n1, n0, (n0 + n1) * 0.5f, new Vector2(u0, 0f), new Vector2(u1, v));
                }
            }
        }

        private static bool SkipStairLandings(float theta)
        {
            float deg = Mathf.Repeat(theta * Mathf.Rad2Deg, 360f);
            foreach ((float _, float topDeg, float landingEndDeg) in L.PodiumStairs)
            {
                float lo = Mathf.Min(topDeg, landingEndDeg) - 0.5f;
                float hi = Mathf.Max(topDeg, landingEndDeg) + 0.5f;
                if (deg >= lo && deg <= hi)
                {
                    return true;
                }
            }

            return false;
        }

        // ------------------------------------------------------------------ statues

        private void BuildStatues()
        {
            // Two flanking the Imperial box on the terrace, facing the sand; mirrored so they answer each other. Where men
            // storm it they stand further off: else they would take up half the breadth of its stairs.
            (float aside, float back) = _stormed ? (8.1f, 2.1f) : (6.6f, 1.9f);
            foreach (float side in new[] { -1f, 1f })
            {
                var position = new Vector3(side * aside, L.PodiumHeight, L.ArenaB + back);
                Statue(oratorStatue, position, Quaternion.LookRotation(new Vector3(-position.x * 0.25f, 0f, -position.z)), 1f, side > 0);
            }

            // Two big ones by the main entrance outside, looking out over the approach.
            float z = -(L.ArenaB + L.OuterD + 2.6f);
            foreach (float side in new[] { -1f, 1f })
            {
                Statue(legionaryStatue, new Vector3(side * 5.4f, 0f, z), Quaternion.LookRotation(Vector3.back), 1.45f, side > 0);
            }
        }

        private void Statue(Mesh figure, Vector3 ground, Quaternion facing, float scale, bool mirror)
        {
            MeshBuilder marble = Mesh(Part.Marble), trim = Mesh(Part.Trim);
            float half = PedestalHalf * scale, height = PedestalHeight * scale;
            trim.Box(ground + Vector3.up * 0.1f * scale, new Vector3(half * 2.3f, 0.2f * scale, half * 2.3f), facing);
            marble.Box(ground + Vector3.up * height * 0.5f, new Vector3(half * 2f, height, half * 2f), facing);
            trim.Box(ground + Vector3.up * (height - 0.08f * scale), new Vector3(half * 2.25f, 0.16f * scale, half * 2.25f), facing);
            _collision.Box(ground + Vector3.up * height * 0.5f, new Vector3(half * 2f, height, half * 2f), facing);
            if (figure == null)
            {
                return;
            }

            var statue = new GameObject("Statue") { hideFlags = HideFlags.DontSave };
            statue.transform.SetParent(_generated, false);
            statue.transform.localPosition = ground + Vector3.up * height;
            statue.transform.localRotation = facing;
            float s = StatueFigureHeight * scale / Mathf.Max(0.01f, figure.bounds.max.y);
            statue.transform.localScale = new Vector3(mirror ? -s : s, s, s);
            statue.AddComponent<MeshFilter>().sharedMesh = figure;
            // Scenes built before Part.Statue existed fall back to the stonework's marble.
            statue.AddComponent<MeshRenderer>().sharedMaterial = MaterialFor(Part.Statue) ?? MaterialFor(Part.Marble);
            _statues.Add(statue.transform);
            _collision.Box(ground + Vector3.up * (height + 0.9f * scale), new Vector3(0.6f, 1.8f, 0.6f) * scale, facing);
        }

        // ------------------------------------------------------------------ fire

        private static readonly float[] Braziers = { 34f, 60f, 120f, 146f, 210f, 240f, 300f, 330f };

        private void BuildBraziers()
        {
            MeshBuilder bronze = Mesh(Part.Bronze), marble = Mesh(Part.Marble);
            int index = 0;
            foreach (float degrees in Braziers)
            {
                float theta = degrees * Mathf.Deg2Rad;
                Vector3 p = L.Point(theta, L.BalustradeThickness + 1.05f, L.PodiumHeight);
                bronze.Cylinder(p, Vector3.up, 0.32f, 0.28f, 0.12f, 12);
                bronze.Cylinder(p + Vector3.up * 0.12f, Vector3.up, 0.09f, 0.07f, 0.95f, 8);
                bronze.Cylinder(p + Vector3.up * 1.05f, Vector3.up, 0.18f, 0.48f, 0.3f, 14);
                _collision.Cylinder(p, Vector3.up, 0.3f, 0.35f, 1.35f, 6);
                Fire(p + Vector3.up * 1.32f, 0.36f, index % 2 == 0);
                index++;
            }

            // Two tall fire bowls by the main entrance outside.
            float z = -(L.ArenaB + L.OuterD + 4.2f);
            foreach (float side in new[] { -1f, 1f })
            {
                var p = new Vector3(side * 8.2f, 0f, z);
                marble.BoxBetween(p + new Vector3(-0.55f, 0f, -0.55f), p + new Vector3(0.55f, 1.7f, 0.55f));
                _collision.BoxBetween(p + new Vector3(-0.55f, 0f, -0.55f), p + new Vector3(0.55f, 2.2f, 0.55f));
                bronze.Cylinder(p + Vector3.up * 1.7f, Vector3.up, 0.25f, 0.85f, 0.55f, 18);
                Fire(p + Vector3.up * 2.2f, 0.65f, true);
            }
        }

        private void Fire(Vector3 position, float radius, bool light)
        {
            Flames.Fire(_generated, position, radius, fireMaterial).gameObject.hideFlags = HideFlags.DontSave;
            if (light && braziersLit)
            {
                Light glow = Flames.Glow(_generated, position + Vector3.up * 0.4f, radius);
                glow.gameObject.hideFlags = HideFlags.DontSave;
                _lights.Add(glow);
            }
        }

        // ------------------------------------------------------------------ crowd and dust

        /// <summary>Top of the Imperial box's pediment (see <see cref="BuildPulvinar"/>), plus a seated figure.</summary>
        private const float ImperialBoxRoofY = 11.4f + 1f;
        /// <summary>Half the Imperial box's width with its trim (see <see cref="BuildPulvinar"/>).</summary>
        private const float ImperialBoxHalfWidth = 5.6f;

        /// <summary>True on the radial stairs of <see cref="BuildAisleStairs"/> (1.36 m wide).</summary>
        private static bool NearAisle(float theta, float d)
        {
            const int aisles = 24;
            float step = Mathf.PI * 2f / aisles;
            float nearest = (Mathf.Round(theta / step - 0.5f) + 0.5f) * step;
            if (NearAny(nearest, 90f, 14f))
            {
                return false; // no stair there: the Imperial box takes its place
            }

            float arc = Vector3.Distance(L.Point(theta, d), L.Point(nearest, d));
            return arc < 1f;
        }

        /// <summary>Fine dust drifting in the low sun over the sand (alpha particles, world space).</summary>
        private void BuildDust()
        {
            if (dustMaterial == null)
            {
                return;
            }

            var go = new GameObject("Dust") { hideFlags = HideFlags.DontSave };
            go.transform.SetParent(_generated, false);
            go.transform.localPosition = new Vector3(0f, 1.6f, 0f);
            var system = go.AddComponent<ParticleSystem>();
            system.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
            system.useAutoRandomSeed = false; // the same drift on every load
            system.randomSeed = (uint)crowdSeed;
            ParticleSystem.MainModule main = system.main;
            main.loop = true;
            main.playOnAwake = true;
            main.prewarm = true;
            main.duration = 10f;
            main.startLifetime = new ParticleSystem.MinMaxCurve(8f, 14f);
            main.startSpeed = new ParticleSystem.MinMaxCurve(0.02f, 0.12f);
            main.startSize = new ParticleSystem.MinMaxCurve(0.02f, 0.06f);
            main.startColor = new ParticleSystem.MinMaxGradient(new Color(1f, 0.93f, 0.8f, 0.35f), new Color(0.9f, 0.82f, 0.68f, 0.2f));
            main.simulationSpace = ParticleSystemSimulationSpace.World;
            main.maxParticles = 600;
            main.gravityModifier = 0f;
            ParticleSystem.EmissionModule emission = system.emission;
            emission.rateOverTime = 45f;
            ParticleSystem.ShapeModule shape = system.shape;
            shape.shapeType = ParticleSystemShapeType.Box;
            shape.scale = new Vector3(L.ArenaA * 1.6f, 2.8f, L.ArenaB * 1.6f);
            ParticleSystem.NoiseModule noise = system.noise;
            noise.enabled = true;
            noise.strength = 0.12f;
            noise.frequency = 0.25f;
            noise.scrollSpeed = 0.1f;
            ParticleSystem.ColorOverLifetimeModule colour = system.colorOverLifetime;
            colour.enabled = true;
            var gradient = new Gradient();
            gradient.SetKeys(
                new[] { new GradientColorKey(Color.white, 0f), new GradientColorKey(Color.white, 1f) },
                new[] { new GradientAlphaKey(0f, 0f), new GradientAlphaKey(1f, 0.2f), new GradientAlphaKey(1f, 0.8f), new GradientAlphaKey(0f, 1f) });
            colour.color = gradient;
            var renderer = go.GetComponent<ParticleSystemRenderer>();
            renderer.sharedMaterial = dustMaterial;
            renderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            renderer.receiveShadows = false;
            if (Application.isPlaying)
            {
                system.Play();
            }
        }

        /// <summary>What it is built of itself, for things put into it later: weathered, and with a tone of their own for every piece (<see cref="MeshBuilder.Vary"/>).</summary>
        public Lobby.PropMaterials Stuff => new Lobby.PropMaterials
        {
            Wood = MaterialFor(Part.Wood), Bronze = MaterialFor(Part.Bronze), Iron = MaterialFor(Part.Iron), Stone = MaterialFor(Part.Trim), Cloth = MaterialFor(Part.ClothLight),
        };

        /// <summary>Soft and round: for dust, and for smoke.</summary>
        internal Material Haze => dustMaterial;

        private static bool NearAny(float theta, float degrees, float within)
        {
            float delta = Mathf.Abs(Mathf.DeltaAngle(theta * Mathf.Rad2Deg, degrees));
            return delta <= within;
        }
    }
}
