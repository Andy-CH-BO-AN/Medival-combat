using System.Collections.Generic;
using MedievalCombat.App;
using MedievalCombat.Combat;
using UnityEngine;

namespace MedievalCombat.Feedback
{
    /// <summary>
    /// Leaves marks on sand: blood where a fighter is cut, and footprints where fighters walk. The
    /// marks are flat cut-out quads lying just above the ground, recycled oldest first, so a long
    /// fight never holds more than <see cref="maxBlood"/> + <see cref="maxFootprints"/> of them.
    /// Only ground tagged <see cref="SurfaceKind.Dirt"/> takes marks. The player's blood switch
    /// (<see cref="EffectSettings.Blood"/>) keeps the blood away, and clears what lies there.
    /// </summary>
    public sealed class SandMarks : MonoBehaviour
    {
        [Tooltip("Blood splatters on the sand when a body is cut (turn off for a bloodless fight).")]
        [SerializeField] private bool blood = true;
        [Tooltip("Cut-out material whose base map is a 2 x 2 atlas of splatters.")]
        [SerializeField] private Material bloodMaterial;
        [SerializeField, Min(0)] private int maxBlood = 48;
        [SerializeField] private bool footprints = true;
        [Tooltip("Cut-out material whose base map is one left sole.")]
        [SerializeField] private Material footprintMaterial;
        [SerializeField, Min(0)] private int maxFootprints = 96;
        [Tooltip("Metres walked between two footprints.")]
        [SerializeField, Min(0.2f)] private float stride = 0.75f;

        private const float Lift = 0.008f;
        private const float RaycastHeight = 0.6f;
        private const float FootprintLength = 0.28f;
        private const float FootprintWidth = 0.11f;
        private const float FootSpacing = 0.12f;
        private const float RefreshSeconds = 1f;

        private readonly Queue<Transform> _blood = new Queue<Transform>();
        private readonly Queue<Transform> _prints = new Queue<Transform>();
        private readonly Dictionary<MeleeCombatant, Walker> _walkers = new Dictionary<MeleeCombatant, Walker>();
        private readonly List<MeleeCombatant> _gone = new List<MeleeCombatant>();
        private Mesh[] _bloodMeshes;
        private Mesh _leftSole;
        private Mesh _rightSole;
        private Transform _root;
        private float _nextRefresh;

        private sealed class Walker
        {
            public Vector3 LastStep;
            public bool LeftNext;
        }

        /// <summary>Blood marks lying on the sand now (for tests).</summary>
        public int BloodCount => _blood.Count;

        /// <summary>Footprints lying on the sand now (for tests).</summary>
        public int FootprintCount => _prints.Count;

        /// <summary>Sets the materials and pool sizes from code (tests, tools).</summary>
        public void Configure(Material bloodMarks, Material footprintMarks, int bloodLimit = 48, int footprintLimit = 96)
        {
            bloodMaterial = bloodMarks;
            footprintMaterial = footprintMarks;
            maxBlood = Mathf.Max(0, bloodLimit);
            maxFootprints = Mathf.Max(0, footprintLimit);
        }

        /// <summary>Whether cuts leave blood on this sand at all, whatever the player's switch says.</summary>
        public bool Blood
        {
            get => blood;
            set => blood = value;
        }

        private void OnEnable()
        {
            MeleeCombatant.AnyHitLanded += OnHitLanded;
            EffectSettings.BloodChanged += OnBloodChanged;
        }

        private void OnDisable()
        {
            MeleeCombatant.AnyHitLanded -= OnHitLanded;
            EffectSettings.BloodChanged -= OnBloodChanged;
        }

        private void OnBloodChanged(bool on)
        {
            if (on)
            {
                return;
            }

            foreach (Transform mark in _blood)
            {
                if (mark != null)
                {
                    Destroy(mark.gameObject);
                }
            }

            _blood.Clear();
        }

        private void OnDestroy()
        {
            if (_root != null)
            {
                Destroy(_root.gameObject);
            }

            if (_bloodMeshes != null)
            {
                foreach (Mesh mesh in _bloodMeshes)
                {
                    Destroy(mesh);
                }
            }

            if (_leftSole != null)
            {
                Destroy(_leftSole);
                Destroy(_rightSole);
            }
        }

        private void Update()
        {
            using FrameCosts.Span cost = FrameCosts.Of(FrameCosts.Part.Marks);
            if (!footprints || footprintMaterial == null || maxFootprints == 0)
            {
                return;
            }

            if (Time.time >= _nextRefresh)
            {
                _nextRefresh = Time.time + RefreshSeconds;
                foreach (MeleeCombatant fighter in FindObjectsByType<MeleeCombatant>())
                {
                    if (!_walkers.ContainsKey(fighter))
                    {
                        _walkers.Add(fighter, new Walker { LastStep = fighter.transform.position });
                    }
                }
            }

            _gone.Clear();
            foreach (KeyValuePair<MeleeCombatant, Walker> pair in _walkers)
            {
                if (pair.Key == null)
                {
                    _gone.Add(pair.Key);
                    continue;
                }

                Vector3 position = pair.Key.transform.position;
                Vector3 moved = position - pair.Value.LastStep;
                moved.y = 0f;
                if (moved.magnitude < stride)
                {
                    continue;
                }

                Vector3 heading = moved.normalized;
                pair.Value.LastStep = position;
                if (pair.Key.Ride != null)
                {
                    continue; // carried
                }

                bool left = pair.Value.LeftNext;
                pair.Value.LeftNext = !left;
                // Toes point where the fighter faces, so backing off or side-stepping leaves prints
                // that still point at the opponent, and left and right are the fighter's own.
                Vector3 facing = pair.Key.transform.forward;
                facing.y = 0f;
                facing = facing.sqrMagnitude > 1e-4f ? facing.normalized : heading;
                Vector3 side = Vector3.Cross(Vector3.up, facing) * (left ? -FootSpacing : FootSpacing);
                if (OnSand(position + side, out Vector3 ground, out Vector3 up))
                {
                    PlaceFootprint(ground, up, facing, left);
                }
            }

            foreach (MeleeCombatant gone in _gone)
            {
                _walkers.Remove(gone);
            }
        }

        private void OnHitLanded(MeleeCombatant attacker, HitInfo hit, HitZone zone) => Bleed(hit, zone);

        /// <summary>
        /// Leaves blood on the sand for a landed hit, if the zone struck is flesh and the ground
        /// under the blow is sand. Called for every hit that lands.
        /// </summary>
        public void Bleed(HitInfo hit, HitZone zone)
        {
            if (!blood || !EffectSettings.Blood || bloodMaterial == null || maxBlood == 0 || zone == null || zone.Surface != SurfaceKind.Flesh
                || (hit.Armour.IsMetal() && hit.Damage < ArmourRules.BleedsFrom))
            {
                return;
            }

            // The blood lands a little way along the blow, at the victim's feet.
            Vector3 flat = hit.Direction;
            flat.y = 0f;
            Vector3 spot = hit.Point + flat.normalized * Random.Range(0.2f, 0.6f);
            if (!OnSand(spot, out Vector3 ground, out Vector3 up))
            {
                return;
            }

            float size = Random.Range(0.45f, 0.8f) * (hit.Lethal ? 1.6f : hit.Armour.IsMetal() ? 0.6f : 1f);
            Transform mark = Recycle(_blood, maxBlood, "Blood", bloodMaterial, BloodMesh(Random.Range(0, 4)));
            mark.SetPositionAndRotation(ground + up * Lift, Quaternion.FromToRotation(Vector3.up, up) * Quaternion.Euler(0f, Random.Range(0f, 360f), 0f));
            mark.localScale = new Vector3(size, 1f, size);
        }

        private void PlaceFootprint(Vector3 ground, Vector3 up, Vector3 heading, bool left)
        {
            Transform mark = Recycle(_prints, maxFootprints, "Footprint", footprintMaterial, Sole(left));
            mark.SetPositionAndRotation(ground + up * Lift * 0.5f, Quaternion.FromToRotation(Vector3.up, up) * Quaternion.LookRotation(heading, Vector3.up));
            mark.localScale = Vector3.one;
        }

        /// <summary>The sand under <paramref name="point"/> and which way it faces, if the ground there is sand.</summary>
        private static bool OnSand(Vector3 point, out Vector3 ground, out Vector3 up)
        {
            ground = default;
            up = Vector3.up;
            var origin = new Vector3(point.x, point.y + RaycastHeight, point.z);
            RaycastHit[] hits = Physics.RaycastAll(origin, Vector3.down, RaycastHeight + 2.5f, ~0, QueryTriggerInteraction.Ignore);
            float nearest = float.PositiveInfinity;
            Collider nearestCollider = null;
            foreach (RaycastHit hit in hits)
            {
                // Fighters' own colliders (hit zones) are skipped: only the ground counts.
                if (hit.collider.GetComponent<HitZone>() != null || hit.collider.GetComponentInParent<MeleeCombatant>() != null
                    || hit.collider.GetComponentInParent<Mounts.Mount>() != null)
                {
                    continue;
                }

                if (hit.distance < nearest)
                {
                    nearest = hit.distance;
                    nearestCollider = hit.collider;
                    ground = hit.point;
                    up = hit.normal;
                }
            }

            return nearestCollider != null && Surface.Of(nearestCollider) == SurfaceKind.Dirt;
        }

        private Transform Recycle(Queue<Transform> pool, int max, string name, Material material, Mesh mesh)
        {
            Transform mark;
            if (pool.Count >= max)
            {
                mark = pool.Dequeue();
            }
            else
            {
                if (_root == null)
                {
                    _root = new GameObject("SandMarks").transform;
                }

                var go = new GameObject(name);
                go.transform.SetParent(_root, false);
                go.AddComponent<MeshFilter>();
                var renderer = go.AddComponent<MeshRenderer>();
                renderer.sharedMaterial = material;
                renderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                mark = go.transform;
            }

            mark.GetComponent<MeshFilter>().sharedMesh = mesh;
            pool.Enqueue(mark);
            return mark;
        }

        private Mesh BloodMesh(int cell)
        {
            if (_bloodMeshes == null)
            {
                _bloodMeshes = new Mesh[4];
                for (int i = 0; i < 4; i++)
                {
                    // 2 x 2 atlas; row 0 is the top of the image.
                    float u = (i % 2) * 0.5f, v = 0.5f - (i / 2) * 0.5f;
                    _bloodMeshes[i] = FlatQuad($"SandMark_Blood{i}", 1f, 1f, new Vector2(u, v), new Vector2(u + 0.5f, v + 0.5f));
                }
            }

            return _bloodMeshes[cell];
        }

        private Mesh Sole(bool left)
        {
            if (_leftSole == null)
            {
                _leftSole = FlatQuad("SandMark_LeftSole", FootprintWidth, FootprintLength, Vector2.zero, Vector2.one);
                // The right sole is the left one mirrored across its length.
                _rightSole = FlatQuad("SandMark_RightSole", FootprintWidth, FootprintLength, new Vector2(1f, 0f), new Vector2(0f, 1f));
            }

            return left ? _leftSole : _rightSole;
        }

        /// <summary>A quad lying on XZ, facing up, <paramref name="width"/> along X and <paramref name="length"/> along Z.</summary>
        private static Mesh FlatQuad(string name, float width, float length, Vector2 uvMin, Vector2 uvMax)
        {
            float x = width * 0.5f, z = length * 0.5f;
            var mesh = new Mesh { name = name };
            mesh.SetVertices(new[] { new Vector3(-x, 0f, -z), new Vector3(x, 0f, -z), new Vector3(x, 0f, z), new Vector3(-x, 0f, z) });
            mesh.SetNormals(new[] { Vector3.up, Vector3.up, Vector3.up, Vector3.up });
            mesh.SetUVs(0, new[] { uvMin, new Vector2(uvMax.x, uvMin.y), uvMax, new Vector2(uvMin.x, uvMax.y) });
            mesh.SetTriangles(new[] { 0, 2, 1, 0, 3, 2 }, 0);
            mesh.RecalculateBounds();
            mesh.RecalculateTangents();
            return mesh;
        }
    }
}
