using System;
using System.Collections.Generic;
using MedievalCombat.Combat;
using UnityEngine;
using L = MedievalCombat.Arena.ColosseumLayout;

namespace MedievalCombat.Arena
{
    /// <summary>
    /// Generates the Roman colosseum around the duel sand from <see cref="ColosseumLayout"/>:
    /// sand floor, podium wall with gates and a balustrade, three tiers of stone seating with
    /// walkways, the top parapet, an outer facade of three storeys of Roman arches with
    /// half-columns and cornices, the main-gate portico, the Imperial box (pulvinar), marble
    /// statues on pedestals, braziers with fire, red banners, the velarium awning on its masts,
    /// a paved apron and distant cypresses, a seated crowd of cut-out figures on the stands, dust
    /// drifting over the sand, and a reflection probe over the sand so metal, gold
    /// and marble in and around the arena reflect the colosseum instead of the default sky. All
    /// of it is on the <c>Arena</c> layer, which is all that probe sees.
    ///
    /// Everything is built when the component is enabled (in the editor too) and never saved, so
    /// the scene holds only this component, its materials and the two statue meshes. One mesh
    /// per material keeps it to a few dozen draw calls. The sand, podium wall and stands get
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
            /// <summary>Weathered Roman timber for exterior camp, market stalls and carts.</summary>
            Wood,
            /// <summary>Terracotta roof tiles for exterior barracks and market pavilions.</summary>
            RoofTile,
            /// <summary>Warm ochre cloth for exterior market awnings and camp tents.</summary>
            ClothOchre,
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
        [SerializeField, Range(0, 120)] private int treeCount = 70;
        [SerializeField] private bool braziersLit = true;
        [Tooltip("Seated spectators: cut-out figures from an atlas of 8 x 2 looks (the Crowd material).")]
        [SerializeField] private bool crowd = true;
        [Tooltip("The portcullises are up, except under the Imperial box: the gates can be walked into.")]
        [SerializeField] private bool gatesOpen;

        /// <summary>Where the gate to the fortress stands (degrees): seen from the start between two of the mounts, clear of the horses.</summary>
        public const float FortressGate = 318f;
        [SerializeField, Range(0f, 1f)] private float crowdFill = 0.62f;
        [SerializeField] private int crowdSeed = 17;
        [Tooltip("Soft alpha particle material for the dust drifting over the sand.")]
        [SerializeField] private Material dustMaterial;
        [Tooltip("Textured broadleaf foliage material (MedievalCombat/Vegetation) for exterior trees.")]
        [SerializeField] private Material leavesMaterial;
        [Tooltip("Textured conifer/cypress foliage material (MedievalCombat/Vegetation) for exterior cypresses.")]
        [SerializeField] private Material spruceMaterial;
        [Tooltip("Alpha-clipped grass tuft material (MedievalCombat/Vegetation) for exterior grounds.")]
        [SerializeField] private Material tuftsMaterial;
        [Tooltip("3D civilian/villager prefabs baked into the instanced spectator pool.")]
        [SerializeField] private GameObject[] spectatorCivilians = Array.Empty<GameObject>();
        [Tooltip("3D Roman statesman prefabs for the Imperial box and front rows.")]
        [SerializeField] private GameObject[] spectatorStatesmen = Array.Empty<GameObject>();
        [Tooltip("3D Roman guard prefabs flanking the Imperial box, tunnels and exterior plaza.")]
        [SerializeField] private GameObject[] spectatorGuards = Array.Empty<GameObject>();
        [Tooltip("Target count of real 3D instanced spectators across stands, box and exterior.")]
        [SerializeField, Range(0, 400)] private int realSpectatorCount = 200;

        private const string GeneratedName = "~Generated";
        /// <summary>Layer of every generated object (Project Settings > Tags and Layers).</summary>
        public const string ArenaLayerName = "Arena";
        private const float StatueFigureHeight = 2.4f;
        private const float PedestalHalf = 0.6f;
        private const float PedestalHeight = 1.2f;
        /// <summary>How high the points of a raised portcullis hang (m).</summary>
        private const float RaisedBars = 1.95f;

        private Transform _generated;
        private Dictionary<Part, MeshBuilder> _parts;
        private MeshBuilder _collision;

        /// <summary>Statues placed by the last build (pedestal tops, figure scale, yaw).</summary>
        public IReadOnlyList<Transform> Statues => _statues;
        public IReadOnlyList<Light> BrazierLights => _lights;
        public Transform Generated => _generated;
        public ReflectionProbe ReflectionProbe => _probe;
        public IReadOnlyList<string> GroundParts => WetParts;
        private static readonly string[] WetParts = { "Sand", "Paving", "Grass", "Tread", "Walkway" };

        public float AmbientScale => 1f;

        public float GroundHeight(Vector3 position) => transform.position.y + L.ExteriorHeight(position.x - transform.position.x, position.z - transform.position.z);

        public bool Sheltered(Vector3 position) => IsInExitTunnel(position - transform.position);

        private readonly List<Transform> _statues = new List<Transform>();
        private readonly List<Light> _lights = new List<Light>();
        private readonly List<Mesh> _ownedMeshes = new List<Mesh>();
        private ReflectionProbe _probe;
        private ColosseumSpectatorPool _spectatorPool;

        /// <summary>The runtime instanced 3D spectator pool (null in edit mode or when disabled).</summary>
        public ColosseumSpectatorPool SpectatorPool => _spectatorPool;

        public void Configure(PartMaterial[] partMaterials, Material fire, Mesh orator, Mesh legionary, Material dust = null,
            Material leaves = null, Material spruce = null, Material tufts = null,
            GameObject[] civilians = null, GameObject[] statesmen = null, GameObject[] guards = null)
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
            Rebuild();
        }

        /// <summary>Opens or shuts the gates (all but the one under the Imperial box) and builds it anew.</summary>
        public void SetGatesOpen(bool open)
        {
            gatesOpen = open;
            Rebuild();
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
            BuildStatues();
            BuildBraziers();
            BuildBanners();
            BuildVelarium();
            BuildExteriorMap();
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

            BuildReflectionProbe(arenaLayer);
            SpawnRealSpectators();

            _parts = null;
            _collision = null;
        }

        private void Clear()
        {
            _statues.Clear();
            _lights.Clear();
            _probe = null;
            _spectatorPool = null;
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
                    builder.Vary = new System.Random(101 + (int)part * 37);
                    builder.Spread = part == Part.Cloth || part == Part.ClothLight || part == Part.ClothOchre ? 0.08f : 0.11f;
                    builder.GrainAlong = part == Part.Wood || part == Part.Bark;
                }

                _parts[part] = builder;
            }

            return builder;
        }

        private static bool UsesWeatheredVertexColor(Part part) =>
            part != Part.Crowd && part != Part.Sand && part != Part.Grass && part != Part.Statue && part != Part.Opening;

        // ------------------------------------------------------------------ sweeps

        /// <summary>
        /// Sweeps the cross-section segment (d0, y0) → (d1, y1) round the ellipse from
        /// <paramref name="from"/> to <paramref name="to"/>. <paramref name="facing"/> is the face
        /// direction in the section plane: x outward, y up.
        /// </summary>
        private void Sweep(MeshBuilder builder, float d0, float y0, float d1, float y1, Vector2 facing,
            float from = 0f, float to = Mathf.PI * 2f, int count = 0, bool twoSided = false)
        {
            if (count <= 0)
            {
                count = Mathf.Max(4, Mathf.CeilToInt(sectors * (to - from) / (Mathf.PI * 2f)));
            }

            facing.Normalize();
            float v = new Vector2(d1 - d0, y1 - y0).magnitude;
            float u = 0f; // metres along the d0 edge, summed so neighbouring sectors meet exactly
            for (int i = 0; i < count; i++)
            {
                float t0 = Mathf.Lerp(from, to, i / (float)count), t1 = Mathf.Lerp(from, to, (i + 1) / (float)count);
                Vector3 a = L.Point(t0, d0, y0), b = L.Point(t1, d0, y0), c = L.Point(t1, d1, y1), d = L.Point(t0, d1, y1);
                Vector3 n0 = L.Normal(t0) * facing.x + Vector3.up * facing.y;
                Vector3 n1 = L.Normal(t1) * facing.x + Vector3.up * facing.y;
                float u0 = u, u1 = u + Vector3.Distance(a, b);
                u = u1;
                builder.Quad(a, b, c, d, n0, n1, n1, n0, (n0 + n1) * 0.5f, new Vector2(u0, 0f), new Vector2(u1, v));
                if (twoSided)
                {
                    builder.Quad(a, b, c, d, -n0, -n1, -n1, -n0, -(n0 + n1) * 0.5f, new Vector2(u0, 0f), new Vector2(u1, v));
                }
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
            // Radial rings with vertex colours for TownGround: r = trampled centre, a = sun-bleached dry sand.
            const int rings = 6;
            var mesh = new Mesh { name = "Colosseum_Sand", hideFlags = HideFlags.DontSave };
            int ringVerts = sectors;
            var verts = new List<Vector3>(1 + rings * ringVerts);
            var norms = new List<Vector3>(1 + rings * ringVerts);
            var cols = new List<Color32>(1 + rings * ringVerts);
            var tris = new List<int>(sectors * 3 + (rings - 1) * sectors * 6);

            verts.Add(Vector3.zero);
            norms.Add(Vector3.up);
            cols.Add(new Color32(95, 0, 0, 75)); // slightly darker trampled centre

            for (int r = 1; r <= rings; r++)
            {
                float f = r / (float)rings;
                byte bare = (byte)Mathf.RoundToInt(Mathf.Lerp(95f, 38f, f));
                byte dry = (byte)Mathf.RoundToInt(Mathf.Lerp(75f, 165f, f));
                for (int i = 0; i < sectors; i++)
                {
                    float t = i * Mathf.PI * 2f / sectors;
                    Vector3 edge = L.Point(t, 0.08f);
                    verts.Add(new Vector3(edge.x * f, 0f, edge.z * f));
                    norms.Add(Vector3.up);
                    cols.Add(new Color32(bare, 0, 0, dry));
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

            // Low weathered stone drainage kerb hugging the podium foot (skipping open tunnel mouths).
            SweepSkipping(Part.Paving, -0.45f, 0.03f, 0.02f, 0.03f, Vector2.up, SkipExitTunnels);
            SweepSkipping(Part.Riser, -0.45f, 0f, -0.45f, 0.03f, Vector2.left, SkipExitTunnels);

            var floor = new GameObject("ArenaFloor") { hideFlags = HideFlags.DontSave };
            floor.transform.SetParent(_generated, false);
            var box = floor.AddComponent<BoxCollider>();
            box.center = new Vector3(0f, -0.5f, 0f);
            box.size = new Vector3(L.ArenaA * 2f + 2f, 1f, L.ArenaB * 2f + 2f);
            floor.AddComponent<Surface>().Kind = SurfaceKind.Dirt;
        }

        private void SweepSkipping(Part part, float d0, float y0, float d1, float y1, Vector2 facing,
            Func<float, bool> skip, bool collide = false)
        {
            MeshBuilder builder = Mesh(part);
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
                builder.Quad(a, b, c, d, n0, n1, n1, n0, (n0 + n1) * 0.5f, new Vector2(u0, 0f), new Vector2(u1, v));
                if (collide)
                {
                    _collision.Quad(a, b, c, d, n0, n1, n1, n0, (n0 + n1) * 0.5f, new Vector2(u0, 0f), new Vector2(u1, v));
                }
            }
        }

        private bool SkipExitTunnels(float theta)
        {
            if (!gatesOpen)
            {
                return false;
            }

            foreach (float deg in L.ExitTunnelDegrees)
            {
                float rad = deg * Mathf.Deg2Rad;
                if (Vector3.Distance(L.Point(theta, 0f), L.Point(rad, 0f)) < L.TunnelHalfWidth)
                {
                    return true;
                }
            }

            return false;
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

        private void BuildPodium()
        {
            // Arena-facing wall (with real doorways at exit tunnels when gatesOpen), lintel above them,
            // and the balustrade (with openings at the top of the two podium staircases).
            SweepSkipping(Part.Trim, 0f, 0f, 0f, L.TunnelPodiumHeight, Vector2.left, SkipExitTunnels, collide: true);
            Sweep(Part.Trim, 0f, L.TunnelPodiumHeight, 0f, L.PodiumHeight, Vector2.left, collide: true);
            SweepSkipping(Part.Trim, 0f, L.PodiumHeight, 0f, L.PodiumHeight + L.BalustradeHeight, Vector2.left, SkipStairLandings, collide: true);
            SweepSkipping(Part.Walkway, 0f, L.PodiumHeight + L.BalustradeHeight, L.BalustradeThickness, L.PodiumHeight + L.BalustradeHeight, Vector2.up, SkipStairLandings);
            SweepSkipping(Part.Riser, L.BalustradeThickness, L.PodiumHeight + L.BalustradeHeight, L.BalustradeThickness, L.PodiumHeight, Vector2.right, SkipStairLandings, collide: true);
            // A dark course along the foot of the wall.
            SweepSkipping(Part.Riser, -0.02f, 0f, -0.02f, 0.35f, Vector2.left, SkipExitTunnels);

            // Gates at the four compass points, the main one under the main entrance (-Z).
            // Opened, the arena has more of them on the side of the main one, for more places to go to.
            foreach (float degrees in gatesOpen ? new[] { 0f, 90f, 180f, 240f, 270f, 300f, FortressGate } : new[] { 0f, 90f, 180f, 270f })
            {
                float theta = degrees * Mathf.Deg2Rad;
                Vector3 n = L.Normal(theta), t = L.Tangent(theta);
                float width = degrees == 270f ? 3.6f : 3f;
                bool open = gatesOpen && degrees != 90f;
                Mesh(Part.Opening).Arch(L.Point(theta, -0.03f), t, -n, width, 2.35f);
                Mesh(Part.Trim).Box(L.Point(theta, -0.12f, 2.45f), new Vector3(width + 0.9f, 0.3f, 0.24f), Quaternion.LookRotation(-n));
                for (int i = -3; i <= 3; i++)
                {
                    float x = i * width / 7.5f;
                    float h = 2.35f - (width * 0.5f - Mathf.Sqrt(Mathf.Max(0f, width * width * 0.25f - x * x)));
                    float foot = open ? Mathf.Min(h - 0.05f, RaisedBars) : 0f; // drawn up into the arch
                    Mesh(Part.Iron).Box(L.Point(theta, -0.1f) + t * x + Vector3.up * (h + foot) * 0.5f, new Vector3(0.06f, h - foot, 0.06f), Quaternion.LookRotation(-n));
                }

                if (open)
                {
                    continue;
                }

                Mesh(Part.Iron).Box(L.Point(theta, -0.1f, 1.3f), new Vector3(width * 0.95f, 0.08f, 0.07f), Quaternion.LookRotation(-n));
            }
        }

        private void BuildStands()
        {
            float y = L.PodiumHeight;
            Sweep(Part.Walkway, L.BalustradeThickness, y, L.TerraceDepth, y, Vector2.up, collide: true);
            float d = L.TerraceDepth;
            foreach ((int rows, float walkway) in L.Tiers)
            {
                for (int r = 0; r < rows; r++)
                {
                    // Two-tone riser: the seat's shadowed face, then a pale stone nosing, so each row reads from the sand.
                    Sweep(Part.Riser, d, y, d, y + L.RowRise - 0.12f, Vector2.left);
                    Sweep(Part.Walkway, d, y + L.RowRise - 0.12f, d, y + L.RowRise, Vector2.left);
                    Sweep(_collision, d, y, d, y + L.RowRise, Vector2.left);
                    y += L.RowRise;
                    Sweep(Part.Tread, d, y, d + L.RowRun, y, Vector2.up, collide: true);
                    d += L.RowRun;
                }

                // A low wall at the back of each walkway marks the next tier (praecinctio).
                Sweep(Part.Walkway, d, y, d + walkway, y, Vector2.up, collide: true);
                d += walkway;
            }

            // Top parapet and its coping.
            Sweep(Part.Riser, L.GalleryEndD, L.GalleryY, L.GalleryEndD, L.ParapetTopY, Vector2.left, collide: true);
            Sweep(Part.Walkway, L.GalleryEndD, L.ParapetTopY, L.OuterD + 0.15f, L.ParapetTopY, Vector2.up);

            // Radial aisles: walkable stairs with intermediate half-steps and smooth sloped ramp colliders.
            BuildAisleStairs();
        }

        // ------------------------------------------------------------------ facade

        private bool SkipFacadeTunnel(float theta)
        {
            if (!gatesOpen)
            {
                return false;
            }

            foreach (float deg in L.ExitTunnelDegrees)
            {
                float rad = deg * Mathf.Deg2Rad;
                if (Vector3.Distance(L.Point(theta, L.OuterD), L.Point(rad, L.OuterD)) < L.TunnelHalfWidth + 0.1f)
                {
                    return true;
                }
            }

            return false;
        }

        private void BuildFacade()
        {
            float outer = L.OuterD;
            float top = L.ParapetTopY;
            SweepSkipping(Part.Facade, outer, 0f, outer, L.TunnelVaultHeight + 0.1f, Vector2.right, SkipFacadeTunnel, collide: true);
            Sweep(Part.Facade, outer, L.TunnelVaultHeight + 0.1f, outer, top, Vector2.right, collide: true);

            // Plinth and cornices at each storey.
            SweepSkipping(Part.Trim, outer + 0.4f, 0f, outer + 0.4f, L.Storeys[0], Vector2.right, SkipFacadeTunnel);
            SweepSkipping(Part.Trim, outer, L.Storeys[0], outer + 0.4f, L.Storeys[0], Vector2.up, SkipFacadeTunnel);
            for (int s = 1; s < L.Storeys.Length; s++)
            {
                float y = L.Storeys[s];
                Sweep(Part.Trim, outer, y - 0.45f, outer + 0.55f, y - 0.45f, Vector2.down);
                Sweep(Part.Trim, outer + 0.55f, y - 0.45f, outer + 0.55f, y, Vector2.right);
                Sweep(Part.Trim, outer, y, outer + 0.55f, y, Vector2.up);
            }

            int bays = 4 * Mathf.RoundToInt(L.Perimeter(outer) / 5.6f / 4f);
            float[] fine = L.ArcParameters(outer, bays * 2, Mathf.PI * 1.5f);
            MeshBuilder opening = Mesh(Part.Opening), trim = Mesh(Part.Trim), cloth = Mesh(Part.Cloth), gold = Mesh(Part.Gold), wood = Mesh(Part.Bark);
            for (int b = 0; b < bays; b++)
            {
                float center = fine[b * 2];
                float boundary = fine[b * 2 + 1];
                Vector3 n = L.Normal(center), t = L.Tangent(center);
                Quaternion faceOut = Quaternion.LookRotation(n);
                bool mainGate = b == 0;
                bool compassGate = b == bays / 4 || b == bays / 2 || b == bays * 3 / 4;
                bool tunnelBay = gatesOpen && SkipFacadeTunnel(center);

                for (int s = 0; s < 3; s++)
                {
                    float y0 = L.Storeys[s], y1 = L.Storeys[s + 1];
                    if (s == 0 && tunnelBay)
                    {
                        continue; // real vaulted tunnel mouth opens here
                    }

                    if (s == 0 && mainGate)
                    {
                        opening.Arch(L.Point(center, outer + 0.03f, y0 - 0.7f), t, n, 4.6f, 6.4f, 14);
                        continue;
                    }

                    float width = s == 2 ? 2.6f : (s == 0 && compassGate ? 3.8f : 3.2f);
                    float height = s == 2 ? (y1 - y0) - 2.2f : (y1 - y0) - 1.0f;
                    float bottom = s == 0 ? y0 - 0.7f : y0 + 0.5f;
                    float totalH = height + (s == 0 ? 0.7f : 0f);
                    opening.Arch(L.Point(center, outer + 0.03f, bottom), t, n, width, totalH, 10);
                    // Moulded stone arch jambs and sill for real architectural depth.
                    if (s == 0)
                    {
                        foreach (float side in new[] { -1f, 1f })
                        {
                            trim.Box(L.Point(center, outer + 0.14f, bottom + (totalH - width * 0.5f) * 0.5f) + t * (side * (width * 0.5f + 0.14f)),
                                new Vector3(0.28f, totalH - width * 0.5f, 0.34f), faceOut);
                        }
                    }
                    else
                    {
                        trim.Box(L.Point(center, outer + 0.16f, bottom - 0.1f), new Vector3(width + 0.5f, 0.22f, 0.34f), faceOut);
                    }

                    // Keystone.
                    trim.Box(L.Point(center, outer + 0.16f, bottom + totalH + 0.12f), new Vector3(0.45f, 0.55f, 0.32f), faceOut);
                }

                // Half-columns at the bay boundaries, Doric / Ionic / Corinthian in spirit.
                Vector3 bn = L.Normal(boundary);
                Quaternion boundaryOut = Quaternion.LookRotation(bn);
                for (int s = 0; s < 3; s++)
                {
                    float y0 = L.Storeys[s], y1 = L.Storeys[s + 1] - 0.45f;
                    Vector3 foot = L.Point(boundary, outer + 0.05f, y0);
                    Mesh(Part.Trim).Cylinder(foot + bn * 0.12f, Vector3.up, 0.42f, 0.36f, y1 - y0 - 0.3f, 10);
                    trim.Box(L.Point(boundary, outer + 0.25f, y1 - 0.15f), new Vector3(1.05f, 0.3f, 0.55f), boundaryOut);
                    trim.Box(L.Point(boundary, outer + 0.2f, y0 + 0.1f), new Vector3(1.0f, 0.2f, 0.5f), boundaryOut);
                }

                // Tall red banners on every fourth pier of the first storey.
                if (b % 4 == 2)
                {
                    Vector3 p = L.Point(boundary, outer + 0.62f, 4.1f);
                    cloth.Box(p, new Vector3(1.3f, 4.4f, 0.05f), boundaryOut);
                    gold.Box(p + Vector3.up * 2.25f, new Vector3(1.55f, 0.1f, 0.1f), boundaryOut);
                    gold.Cylinder(p + bn * 0.03f + Vector3.up * 0.9f, bn, 0.32f, 0.32f, 0.02f, 16);
                }

                // Velarium masts on top of the wall, every second pier.
                if (b % 2 == 0)
                {
                    wood.Cylinder(L.Point(boundary, outer - 0.25f, top), Vector3.up, 0.17f, 0.12f, 6.5f, 8);
                }
            }
        }

        private void BuildPortico()
        {
            float face = -(L.ArenaB + L.OuterD);
            MeshBuilder marble = Mesh(Part.Marble), trim = Mesh(Part.Trim), gold = Mesh(Part.Gold);
            const float columnX = 3.4f, radius = 0.55f, depth = 1.7f, columnTop = 10.2f, entablatureTop = 11.1f, pedimentTop = 13.7f, halfWidth = 4.6f;
            float mid = face - depth * 0.5f - 0.3f;
            foreach (float side in new[] { -1f, 1f })
            {
                float x = side * columnX;
                marble.BoxBetween(new Vector3(x - 0.75f, 0f, mid - 0.75f), new Vector3(x + 0.75f, 0.6f, mid + 0.75f));
                marble.Cylinder(new Vector3(x, 0.6f, mid), Vector3.up, radius, radius * 0.88f, columnTop - 0.95f, 16);
                trim.BoxBetween(new Vector3(x - 0.7f, columnTop - 0.35f, mid - 0.7f), new Vector3(x + 0.7f, columnTop, mid + 0.7f));
                trim.BoxBetween(new Vector3(x - 0.6f, 0f, face - 0.25f), new Vector3(x + 0.6f, columnTop, face + 0.05f));
            }

            float front = face - depth - 0.6f;
            trim.BoxBetween(new Vector3(-halfWidth, columnTop, front), new Vector3(halfWidth, entablatureTop, face + 0.05f));
            gold.BoxBetween(new Vector3(-3f, columnTop + 0.25f, front - 0.03f), new Vector3(3f, columnTop + 0.65f, front));
            marble.Prism(new Vector3(0f, entablatureTop, front), Vector3.right, Vector3.forward, halfWidth + 0.2f, pedimentTop - entablatureTop, face + 0.05f - front);
            gold.Cylinder(new Vector3(0f, entablatureTop + 0.95f, front - 0.02f), Vector3.back, 0.45f, 0.45f, 0.04f, 20);
        }

        // ------------------------------------------------------------------ Imperial box

        private void BuildPulvinar()
        {
            MeshBuilder marble = Mesh(Part.Marble), trim = Mesh(Part.Trim), gold = Mesh(Part.Gold), cloth = Mesh(Part.Cloth);
            const float w = 5.3f, front = L.ArenaB + 0.4f, back = L.ArenaB + 6.6f, floor = 4.5f, roof = 8.85f;
            marble.BoxBetween(new Vector3(-w, L.PodiumHeight, front), new Vector3(w, floor - 0.15f, back));
            _collision.BoxBetween(new Vector3(-w, L.PodiumHeight, front), new Vector3(w, floor, back));
            trim.BoxBetween(new Vector3(-w - 0.15f, floor - 0.2f, front - 0.15f), new Vector3(w + 0.15f, floor, back));
            marble.BoxBetween(new Vector3(-w + 0.2f, floor, front), new Vector3(w - 0.2f, floor + 0.95f, front + 0.25f));
            gold.BoxBetween(new Vector3(-w + 0.15f, floor + 0.95f, front - 0.03f), new Vector3(w - 0.15f, floor + 1.03f, front + 0.28f));

            foreach (float x in new[] { -4.6f, -1.6f, 1.6f, 4.6f })
            {
                trim.BoxBetween(new Vector3(x - 0.32f, floor, front + 0.35f), new Vector3(x + 0.32f, floor + 0.2f, front + 0.99f));
                marble.Cylinder(new Vector3(x, floor + 0.2f, front + 0.67f), Vector3.up, 0.26f, 0.23f, roof - floor - 0.45f, 12);
                gold.BoxBetween(new Vector3(x - 0.36f, roof - 0.25f, front + 0.31f), new Vector3(x + 0.36f, roof, front + 1.03f));
            }

            foreach (float side in new[] { -1f, 1f })
            {
                // Side wall with a walkable 1.6 m doorway at the back for the Imperial box stairs.
                float x0 = side > 0 ? w - 0.3f : -w, x1 = side > 0 ? w : -w + 0.3f;
                marble.BoxBetween(new Vector3(x0, floor, front + 0.3f), new Vector3(x1, roof, back - 2.1f));
                marble.BoxBetween(new Vector3(x0, floor + 2.4f, back - 2.1f), new Vector3(x1, roof, back - 0.3f));
                _collision.BoxBetween(new Vector3(x0, floor, front + 0.3f), new Vector3(x1, roof, back - 2.1f));
            }

            // Front balustrade & back wall collisions so the player stays safely inside the box.
            _collision.BoxBetween(new Vector3(-w + 0.2f, floor, front), new Vector3(w - 0.2f, floor + 1.03f, front + 0.28f));
            _collision.BoxBetween(new Vector3(-w, floor, back - 0.3f), new Vector3(w, roof, back));

            marble.BoxBetween(new Vector3(-w, floor, back - 0.3f), new Vector3(w, roof, back));
            trim.BoxBetween(new Vector3(-w - 0.3f, roof, front + 0.1f), new Vector3(w + 0.3f, roof + 0.7f, back + 0.1f));
            gold.BoxBetween(new Vector3(-w - 0.3f, roof + 0.25f, front + 0.07f), new Vector3(w + 0.3f, roof + 0.4f, front + 0.1f));
            marble.Prism(new Vector3(0f, roof + 0.7f, front + 0.1f), Vector3.right, Vector3.forward, w + 0.4f, 1.5f, back - front);
            gold.Cylinder(new Vector3(0f, roof + 1.2f, front + 0.08f), Vector3.back, 0.35f, 0.35f, 0.04f, 20);

            // Red drapes on the back wall and a swag between the columns.
            foreach (float x in new[] { -3.1f, 0f, 3.1f })
            {
                cloth.BoxBetween(new Vector3(x - 1.1f, floor + 0.7f, back - 0.36f), new Vector3(x + 1.1f, roof - 0.4f, back - 0.3f));
            }

            cloth.BoxBetween(new Vector3(-w + 0.3f, roof - 0.75f, front + 0.62f), new Vector3(w - 0.3f, roof - 0.3f, front + 0.7f));
            foreach (float side in new[] { -1f, 1f })
            {
                float x = side * (w - 0.55f);
                cloth.BoxBetween(new Vector3(x - 0.3f, floor - 1.7f, front - 0.06f), new Vector3(x + 0.3f, floor + 0.9f, front - 0.02f));
            }

            // Throne.
            gold.BoxBetween(new Vector3(-0.55f, floor, back - 2.2f), new Vector3(0.55f, floor + 0.5f, back - 1.4f));
            gold.BoxBetween(new Vector3(-0.55f, floor + 0.5f, back - 1.5f), new Vector3(0.55f, floor + 1.9f, back - 1.35f));
            cloth.BoxBetween(new Vector3(-0.45f, floor + 0.5f, back - 2.15f), new Vector3(0.45f, floor + 0.56f, back - 1.5f));
        }

        // ------------------------------------------------------------------ statues

        private void BuildStatues()
        {
            // Two flanking the Imperial box on the terrace, facing the sand; mirrored so they answer each other.
            foreach (float side in new[] { -1f, 1f })
            {
                var position = new Vector3(side * 6.6f, L.PodiumHeight, L.ArenaB + 1.9f);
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
        }

        // ------------------------------------------------------------------ fire

        private void BuildBraziers()
        {
            MeshBuilder bronze = Mesh(Part.Bronze), marble = Mesh(Part.Marble);
            int index = 0;
            foreach (float degrees in new[] { 30f, 60f, 120f, 150f, 210f, 240f, 300f, 330f })
            {
                float theta = degrees * Mathf.Deg2Rad;
                Vector3 p = L.Point(theta, L.BalustradeThickness + 1.05f, L.PodiumHeight);
                bronze.Cylinder(p, Vector3.up, 0.32f, 0.28f, 0.12f, 12);
                bronze.Cylinder(p + Vector3.up * 0.12f, Vector3.up, 0.09f, 0.07f, 0.95f, 8);
                bronze.Cylinder(p + Vector3.up * 1.05f, Vector3.up, 0.18f, 0.48f, 0.3f, 14);
                Fire(p + Vector3.up * 1.32f, 0.36f, index % 2 == 0);
                index++;
            }

            // Two tall fire bowls by the main entrance outside.
            float z = -(L.ArenaB + L.OuterD + 4.2f);
            foreach (float side in new[] { -1f, 1f })
            {
                var p = new Vector3(side * 8.2f, 0f, z);
                marble.BoxBetween(p + new Vector3(-0.55f, 0f, -0.55f), p + new Vector3(0.55f, 1.7f, 0.55f));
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

        // ------------------------------------------------------------------ cloth

        private void BuildBanners()
        {
            MeshBuilder cloth = Mesh(Part.Cloth), gold = Mesh(Part.Gold);
            int count = 32;
            for (int i = 0; i < count; i++)
            {
                float theta = (i + 0.5f) * Mathf.PI * 2f / count;
                if (NearAny(theta, 0f, 8f) || NearAny(theta, 90f, 16f) || NearAny(theta, 180f, 8f) || NearAny(theta, 270f, 8f)
                    || NearAny(theta, 22.5f, 6f) || NearAny(theta, 157.5f, 6f)
                    || NearAny(theta, 41f, 12f) || NearAny(theta, 139f, 12f)
                    || (gatesOpen && (NearAny(theta, 240f, 8f) || NearAny(theta, 300f, 8f) || NearAny(theta, FortressGate, 8f))))
                {
                    continue;
                }

                Vector3 n = L.Normal(theta);
                Quaternion faceIn = Quaternion.LookRotation(-n);
                Vector3 top = L.Point(theta, -0.07f, L.PodiumHeight + L.BalustradeHeight - 0.1f);
                cloth.Box(top + Vector3.down * 1.05f, new Vector3(1.15f, 2.1f, 0.04f), faceIn);
                // Swallow-tail: two small triangles of cloth under the banner.
                Vector3 t = L.Tangent(theta);
                Vector3 bottom = top + Vector3.down * 2.1f;
                cloth.Triangle(bottom - t * 0.575f, bottom - t * 0.05f, bottom - t * 0.575f + Vector3.down * 0.45f, -n);
                cloth.Triangle(bottom + t * 0.575f, bottom + t * 0.05f, bottom + t * 0.575f + Vector3.down * 0.45f, -n);
                gold.Box(top + Vector3.up * 0.02f, new Vector3(1.35f, 0.08f, 0.08f), faceIn);
                gold.Cylinder(top + Vector3.down * 0.85f - n * 0.025f, -n, 0.28f, 0.28f, 0.02f, 16);
            }
        }

        private void BuildVelarium()
        {
            // Strips of awning from the masts on the outer wall down over the upper seats,
            // alternating red and cream.
            const int bands = 48;
            float outer = L.OuterD - 0.3f, inner = 21f;
            float yOuter = L.ParapetTopY + 6.2f, yInner = L.ParapetTopY + 2.8f;
            for (int b = 0; b < bands; b++)
            {
                float from = b * Mathf.PI * 2f / bands, to = (b + 1) * Mathf.PI * 2f / bands;
                if (NearAny((from + to) * 0.5f, 270f, 6f))
                {
                    continue; // open over the main gate
                }

                MeshBuilder strip = Mesh(b % 2 == 0 ? Part.Cloth : Part.ClothLight);
                Sweep(strip, inner, yInner, outer, yOuter, new Vector2(-0.3f, -1f), from, to, 4, twoSided: true);
            }
        }

        // ------------------------------------------------------------------ crowd and dust

        /// <summary>Top of the Imperial box's pediment (see <see cref="BuildPulvinar"/>), plus a seated figure.</summary>
        private const float ImperialBoxRoofY = 8.85f + 2.2f + 1f;
        /// <summary>Half the Imperial box's width with its trim (see <see cref="BuildPulvinar"/>).</summary>
        private const float ImperialBoxHalfWidth = 5.6f;

        /// <summary>True on the radial stair strips of <see cref="BuildStands"/> (1.2 m wide).</summary>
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
            return arc < 0.9f;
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

        private static bool NearAny(float theta, float degrees, float within)
        {
            float delta = Mathf.Abs(Mathf.DeltaAngle(theta * Mathf.Rad2Deg, degrees));
            return delta <= within;
        }
    }
}
