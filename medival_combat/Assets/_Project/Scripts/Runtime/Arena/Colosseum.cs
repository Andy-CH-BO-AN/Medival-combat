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
    public sealed class Colosseum : MonoBehaviour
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
        [SerializeField, Range(0f, 1f)] private float crowdFill = 0.62f;
        [SerializeField] private int crowdSeed = 17;
        [Tooltip("Soft alpha particle material for the dust drifting over the sand.")]
        [SerializeField] private Material dustMaterial;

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

        private readonly List<Transform> _statues = new List<Transform>();
        private readonly List<Light> _lights = new List<Light>();
        private ReflectionProbe _probe;

        public void Configure(PartMaterial[] partMaterials, Material fire, Mesh orator, Mesh legionary, Material dust = null)
        {
            materials = partMaterials;
            fireMaterial = fire;
            dustMaterial = dust;
            oratorStatue = orator;
            legionaryStatue = legionary;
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

            BuildArenaFloor();
            BuildPodium();
            BuildStands();
            BuildFacade();
            BuildPortico();
            BuildPulvinar();
            BuildStatues();
            BuildBraziers();
            BuildBanners();
            BuildVelarium();
            BuildGrounds();
            BuildCrowd();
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

            _parts = null;
            _collision = null;
        }

        private void Clear()
        {
            _statues.Clear();
            _lights.Clear();
            _probe = null;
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
                _parts[part] = builder;
            }

            return builder;
        }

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
            MeshBuilder sand = Mesh(Part.Sand);
            for (int i = 0; i < sectors; i++)
            {
                float t0 = i * Mathf.PI * 2f / sectors, t1 = (i + 1) * Mathf.PI * 2f / sectors;
                sand.Triangle(Vector3.zero, L.Point(t1, 0.05f), L.Point(t0, 0.05f), Vector3.up);
            }

            var floor = new GameObject("ArenaFloor") { hideFlags = HideFlags.DontSave };
            floor.transform.SetParent(_generated, false);
            var box = floor.AddComponent<BoxCollider>();
            box.center = new Vector3(0f, -0.5f, 0f);
            box.size = new Vector3(L.ArenaA * 2f + 2f, 1f, L.ArenaB * 2f + 2f);
            floor.AddComponent<Surface>().Kind = SurfaceKind.Dirt;
        }

        private void BuildPodium()
        {
            // Arena-facing wall, its top and the balustrade above it.
            Sweep(Part.Trim, 0f, 0f, 0f, L.PodiumHeight, Vector2.left, collide: true);
            Sweep(Part.Trim, 0f, L.PodiumHeight, 0f, L.PodiumHeight + L.BalustradeHeight, Vector2.left, collide: true);
            Sweep(Part.Walkway, 0f, L.PodiumHeight + L.BalustradeHeight, L.BalustradeThickness, L.PodiumHeight + L.BalustradeHeight, Vector2.up);
            Sweep(Part.Riser, L.BalustradeThickness, L.PodiumHeight + L.BalustradeHeight, L.BalustradeThickness, L.PodiumHeight, Vector2.right);
            // A dark course along the foot of the wall.
            Sweep(Part.Riser, -0.02f, 0f, -0.02f, 0.35f, Vector2.left);

            // Gates at the four compass points, the main one under the main entrance (-Z).
            foreach (float degrees in new[] { 0f, 90f, 180f, 270f })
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

            // Radial aisles: lighter stair strips down the seating every so often.
            int aisles = 24;
            for (int a = 0; a < aisles; a++)
            {
                float theta = (a + 0.5f) * Mathf.PI * 2f / aisles;
                if (NearAny(theta, 90f, 14f))
                {
                    continue; // the Imperial box sits there
                }

                float dd = L.TerraceDepth, yy = L.PodiumHeight;
                foreach ((int rows, float walkway) in L.Tiers)
                {
                    for (int r = 0; r < rows; r++)
                    {
                        Vector3 p = L.Point(theta, dd + L.RowRun * 0.5f, yy + L.RowRise + 0.01f);
                        Mesh(Part.Walkway).Box(p, new Vector3(1.2f, 0.02f, L.RowRun), Quaternion.LookRotation(L.Normal(theta)));
                        dd += L.RowRun;
                        yy += L.RowRise;
                    }

                    dd += walkway;
                }
            }
        }

        // ------------------------------------------------------------------ facade

        private void BuildFacade()
        {
            float outer = L.OuterD;
            float top = L.ParapetTopY;
            Sweep(Part.Facade, outer, 0f, outer, top, Vector2.right);

            // Plinth and cornices at each storey.
            Sweep(Part.Trim, outer + 0.4f, 0f, outer + 0.4f, L.Storeys[0], Vector2.right);
            Sweep(Part.Trim, outer, L.Storeys[0], outer + 0.4f, L.Storeys[0], Vector2.up);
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

                for (int s = 0; s < 3; s++)
                {
                    float y0 = L.Storeys[s], y1 = L.Storeys[s + 1];
                    if (s == 0 && mainGate)
                    {
                        opening.Arch(L.Point(center, outer + 0.03f, y0 - 0.7f), t, n, 4.6f, 6.4f, 14);
                        continue;
                    }

                    float width = s == 2 ? 2.6f : (s == 0 && compassGate ? 3.8f : 3.2f);
                    float height = s == 2 ? (y1 - y0) - 2.2f : (y1 - y0) - 1.0f;
                    float bottom = s == 0 ? y0 - 0.7f : y0 + 0.5f;
                    opening.Arch(L.Point(center, outer + 0.03f, bottom), t, n, width, height + (s == 0 ? 0.7f : 0f), 10);
                    // Keystone.
                    trim.Box(L.Point(center, outer + 0.12f, bottom + height + (s == 0 ? 0.7f : 0f) + 0.12f), new Vector3(0.45f, 0.55f, 0.25f), faceOut);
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
                marble.BoxBetween(new Vector3(side > 0 ? w - 0.3f : -w, floor, front + 0.3f), new Vector3(side > 0 ? w : -w + 0.3f, roof, back));
            }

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
            var go = new GameObject("Fire") { hideFlags = HideFlags.DontSave };
            go.transform.SetParent(_generated, false);
            go.transform.localPosition = position;
            go.transform.localRotation = Quaternion.Euler(-90f, 0f, 0f);
            var system = go.AddComponent<ParticleSystem>();
            system.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
            ParticleSystem.MainModule main = system.main;
            main.loop = true;
            main.playOnAwake = true;
            main.duration = 1f;
            main.startLifetime = new ParticleSystem.MinMaxCurve(0.45f, 0.9f);
            main.startSpeed = new ParticleSystem.MinMaxCurve(0.5f, 1.3f);
            main.startSize = new ParticleSystem.MinMaxCurve(radius * 0.7f, radius * 1.4f);
            main.startColor = new ParticleSystem.MinMaxGradient(new Color(1f, 0.55f, 0.12f, 0.9f), new Color(1f, 0.82f, 0.35f, 0.9f));
            main.simulationSpace = ParticleSystemSimulationSpace.World;
            main.maxParticles = 80;
            main.gravityModifier = -0.15f;
            ParticleSystem.EmissionModule emission = system.emission;
            emission.rateOverTime = 40f;
            ParticleSystem.ShapeModule shape = system.shape;
            shape.shapeType = ParticleSystemShapeType.Cone;
            shape.angle = 8f;
            shape.radius = radius * 0.6f;
            ParticleSystem.ColorOverLifetimeModule colour = system.colorOverLifetime;
            colour.enabled = true;
            var gradient = new Gradient();
            gradient.SetKeys(
                new[] { new GradientColorKey(new Color(1f, 0.85f, 0.4f), 0f), new GradientColorKey(new Color(1f, 0.35f, 0.08f), 0.6f), new GradientColorKey(new Color(0.3f, 0.1f, 0.05f), 1f) },
                new[] { new GradientAlphaKey(0f, 0f), new GradientAlphaKey(0.9f, 0.15f), new GradientAlphaKey(0f, 1f) });
            colour.color = gradient;
            ParticleSystem.SizeOverLifetimeModule size = system.sizeOverLifetime;
            size.enabled = true;
            size.size = new ParticleSystem.MinMaxCurve(1f, AnimationCurve.Linear(0f, 1f, 1f, 0.3f));
            var renderer = go.GetComponent<ParticleSystemRenderer>();
            renderer.sharedMaterial = fireMaterial;
            if (Application.isPlaying)
            {
                system.Play();
            }

            if (light && braziersLit)
            {
                var lightGo = new GameObject("FireLight") { hideFlags = HideFlags.DontSave };
                lightGo.transform.SetParent(_generated, false);
                lightGo.transform.localPosition = position + Vector3.up * 0.4f;
                var pointLight = lightGo.AddComponent<Light>();
                pointLight.type = LightType.Point;
                pointLight.color = new Color(1f, 0.62f, 0.28f);
                pointLight.range = 6f + radius * 4f;
                pointLight.intensity = 2.2f;
                pointLight.shadows = LightShadows.None;
                lightGo.AddComponent<FireFlicker>();
                _lights.Add(pointLight);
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
                if (NearAny(theta, 0f, 8f) || NearAny(theta, 90f, 16f) || NearAny(theta, 180f, 8f) || NearAny(theta, 270f, 8f))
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

        // ------------------------------------------------------------------ outside

        private void BuildGrounds()
        {
            // Paved apron round the building, then a wide plain with cypresses.
            Sweep(Part.Paving, L.OuterD + 0.4f, 0.02f, L.ApronD, 0.02f, Vector2.up);
            const float plain = 1500f;
            Mesh(Part.Grass).Quad(new Vector3(-plain, -0.02f, -plain), new Vector3(plain, -0.02f, -plain),
                new Vector3(plain, -0.02f, plain), new Vector3(-plain, -0.02f, plain), Vector3.up);

            var random = new System.Random(treeSeed);
            MeshBuilder foliage = Mesh(Part.Foliage), bark = Mesh(Part.Bark);
            for (int i = 0; i < treeCount; i++)
            {
                float theta = (float)(random.NextDouble() * Mathf.PI * 2f);
                if (NearAny(theta, 270f, 9f))
                {
                    i--;
                    continue; // keep the approach to the main gate clear
                }

                float d = L.ApronD + 10f + (float)random.NextDouble() * 90f;
                float h = 7f + (float)random.NextDouble() * 6f;
                float r = 1.0f + (float)random.NextDouble() * 0.7f;
                Vector3 p = L.Point(theta, d);
                bark.Cylinder(p, Vector3.up, 0.22f, 0.18f, 1.3f, 6, caps: false);
                foliage.Cylinder(p + Vector3.up * 0.9f, Vector3.up, r, 0f, h, 7);
            }
        }

        // ------------------------------------------------------------------ crowd and dust

        private const int CrowdAtlasColumns = 8;
        private const int CrowdAtlasRows = 2;
        private const float SpectatorWidth = 0.52f;
        private const float SpectatorHeight = 1.04f;
        private const float SeatSpacing = 0.62f;
        /// <summary>Top of the Imperial box's pediment (see <see cref="BuildPulvinar"/>), plus a seated figure.</summary>
        private const float ImperialBoxRoofY = 8.85f + 2.2f + 1f;
        /// <summary>Half the Imperial box's width with its trim (see <see cref="BuildPulvinar"/>).</summary>
        private const float ImperialBoxHalfWidth = 5.6f;

        /// <summary>
        /// One cut-out figure per seat on a share of the seats, standing on each tread and facing the
        /// sand. All of them are one mesh (one draw call); aisles and the seats the Imperial box
        /// stands on stay empty.
        /// Seeded, so the crowd is the same on every load.
        /// </summary>
        private void BuildCrowd()
        {
            if (!crowd)
            {
                return;
            }

            var random = new System.Random(crowdSeed);
            MeshBuilder people = Mesh(Part.Crowd);
            float d = L.TerraceDepth, y = L.PodiumHeight;
            foreach ((int rows, float walkway) in L.Tiers)
            {
                for (int r = 0; r < rows; r++)
                {
                    y += L.RowRise;
                    float seatD = d + L.RowRun * 0.45f;
                    int seats = Mathf.FloorToInt(L.Perimeter(seatD) / SeatSpacing);
                    float[] thetas = L.ArcParameters(seatD, seats, (float)random.NextDouble());
                    // The last parameter closes the loop (start + 2π), so it is skipped.
                    for (int seat = 0; seat < seats; seat++)
                    {
                        float theta = thetas[seat];
                        // Seats inside the Imperial box's footprint, up to its roof, are taken by the box.
                        Vector3 seatPoint = L.Point(theta, seatD);
                        bool behindBox = y < ImperialBoxRoofY && seatPoint.z > 0f
                            && Mathf.Abs(seatPoint.x) < ImperialBoxHalfWidth + SpectatorWidth;
                        if (random.NextDouble() > crowdFill || behindBox || NearAisle(theta, seatD))
                        {
                            continue;
                        }

                        int look = random.Next(CrowdAtlasColumns * CrowdAtlasRows);
                        float scale = 0.92f + (float)random.NextDouble() * 0.14f;
                        Spectator(people, theta, seatD + ((float)random.NextDouble() - 0.5f) * 0.12f, y, look, scale);
                    }

                    d += L.RowRun;
                }

                d += walkway;
                // The walkway behind each tier has no seats.
            }
        }

        private static void Spectator(MeshBuilder people, float theta, float d, float y, int look, float scale)
        {
            Vector3 facing = -L.Normal(theta);
            // The viewer's right, looking at the figure from the sand (Unity is left-handed).
            Vector3 right = Vector3.Cross(facing, Vector3.up).normalized * (SpectatorWidth * 0.5f * scale);
            Vector3 foot = L.Point(theta, d, y);
            Vector3 up = Vector3.up * (SpectatorHeight * scale);
            float u0 = (look % CrowdAtlasColumns) / (float)CrowdAtlasColumns;
            float v0 = (look / CrowdAtlasColumns) / (float)CrowdAtlasRows;
            // Atlas row 0 is the top of the image, so flip V.
            // Inset by half a texel of the 512 x 256 atlas so filtering never reads the next cell.
            var inset = new Vector2(0.5f / 512f, 0.5f / 256f);
            var uvMin = new Vector2(u0, 1f - v0 - 1f / CrowdAtlasRows) + inset;
            var uvMax = new Vector2(u0 + 1f / CrowdAtlasColumns, 1f - v0) - inset;
            people.Quad(foot - right, foot + right, foot + right + up, foot - right + up,
                facing, facing, facing, facing, facing, uvMin, uvMax);
        }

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
