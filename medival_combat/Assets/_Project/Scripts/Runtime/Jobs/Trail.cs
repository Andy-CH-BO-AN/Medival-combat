using System.Collections.Generic;
using MedievalCombat.Arena;
using MedievalCombat.Combat;
using UnityEngine;
using UnityEngine.Rendering;

namespace MedievalCombat.Jobs
{
    /// <summary>
    /// Glowing footprints on the ground along a way. They are laid once and stay where they are; which of them
    /// are lit, a stretch ahead of the player, is the shader's affair. So they never slide under his feet.
    /// </summary>
    public sealed class Trail : MonoBehaviour
    {
        private const string MaterialName = "M_Trail";
        private const float Stride = 0.72f, Beside = 0.13f, Lift = 0.025f;
        /// <summary>Half of a quad; the shader puts the sole, a little larger than life, in its middle and light round it (m).</summary>
        private const float HalfWidth = 0.17f, HalfLength = 0.3f;
        /// <summary>The ground is looked for so far above the last step, and so far below it (m).</summary>
        private const float Up = 1.1f, Down = 2.4f;
        private const int Most = 2500;
        /// <summary>How fast they appear one after the other, and how fast all of them come and go (m/s, 1/s).</summary>
        private const float Comes = 18f, Fades = 3.5f;

        private static readonly int AlongId = Shader.PropertyToID("_Along"), FrontId = Shader.PropertyToID("_Front"), ShownId = Shader.PropertyToID("_Shown");

        private readonly List<Vector3> _steps = new List<Vector3>();
        private readonly List<Vector3> _up = new List<Vector3>();
        private readonly List<float> _far = new List<float>();
        private readonly RaycastHit[] _hits = new RaycastHit[24];
        private Mesh _mesh;
        private Material _light;
        private MeshRenderer _renderer;
        private float _along, _front, _shown;

        /// <summary>The middle of each step, on the ground.</summary>
        public IReadOnlyList<Vector3> Steps => _steps;
        /// <summary>How much of it lies ahead of the player (m).</summary>
        public float Left => _far.Count == 0 ? 0f : _far[_far.Count - 1] - _along;
        /// <summary>Lit, or on the point of going out.</summary>
        public bool IsSeen => _shown > 0f;

        private void Awake()
        {
            _mesh = new Mesh { name = "Trail" };
            gameObject.AddComponent<MeshFilter>().sharedMesh = _mesh;
            _renderer = gameObject.AddComponent<MeshRenderer>();
            var ember = Resources.Load<Material>(MaterialName);
            _light = ember != null ? new Material(ember) : null;
            _renderer.sharedMaterial = _light;
            _renderer.shadowCastingMode = ShadowCastingMode.Off;
            _renderer.receiveShadows = false;
            _renderer.enabled = false;
        }

        private void OnDestroy()
        {
            Destroy(_mesh);
            Destroy(_light);
        }

        /// <summary>Lays it anew along these corners; it comes out of the ground from the player's end on.</summary>
        public void Lay(Vector3 from, IReadOnlyList<Vector3> way)
        {
            _steps.Clear();
            _up.Clear();
            _far.Clear();
            float height = from.y, done = 0f, next = 0f;
            Vector3 corner = from;
            foreach (Vector3 to in way)
            {
                float length = Flat(to - corner).magnitude;
                for (; next <= done + length && _steps.Count < Most; next += Stride)
                {
                    Vector3 at = Vector3.Lerp(corner, to, length > 0f ? (next - done) / length : 1f);
                    if (OnGround(at, height, out Vector3 ground, out Vector3 up))
                    {
                        height = ground.y;
                        _steps.Add(ground);
                        _up.Add(up);
                        _far.Add(next);
                    }
                    else
                    {
                        height = at.y; // the way itself knows better
                    }
                }

                done += length;
                corner = to;
            }

            Draw();
            _along = _shown = 0f;
            _front = 0f;
        }

        /// <summary>How far he has strayed from it (m), having gone as far along it as the step nearest to him.</summary>
        public float Follow(Vector3 player)
        {
            float least = float.PositiveInfinity, along = _along;
            for (int i = 0; i < _steps.Count; i++)
            {
                float away = (_steps[i] - player).sqrMagnitude;
                if (away < least)
                {
                    (least, along) = (away, _far[i]);
                }
            }

            _along = Mathf.MoveTowards(_along, along, Mathf.Max(12f, Mathf.Abs(along - _along) * 6f) * Time.deltaTime);
            return Mathf.Sqrt(least);
        }

        /// <summary>Once a frame: lets it glow, or go out.</summary>
        public void Glow(bool on)
        {
            _shown = Mathf.MoveTowards(_shown, on && _steps.Count > 0 ? 1f : 0f, Fades * Time.deltaTime);
            _front += Comes * Time.deltaTime;
            _renderer.enabled = _shown > 0f && _light != null;
            if (_renderer.enabled)
            {
                _light.SetFloat(AlongId, _along);
                _light.SetFloat(FrontId, _front);
                _light.SetFloat(ShownId, _shown);
            }
        }

        /// <summary>Gone at once.</summary>
        public void Hide()
        {
            _shown = 0f;
            _renderer.enabled = false;
        }

        private static Vector3 Flat(Vector3 v) => new Vector3(v.x, 0f, v.z);

        /// <summary>What one would step on here, coming from this height: no roof overhead, no floor beneath, nobody's head.</summary>
        private bool OnGround(Vector3 at, float height, out Vector3 ground, out Vector3 up)
        {
            (ground, up) = (at, Vector3.up);
            bool found = false;
            int count = Physics.RaycastNonAlloc(new Vector3(at.x, height + Up, at.z), Vector3.down, _hits, Up + Down, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore);
            for (int i = 0; i < count; i++)
            {
                RaycastHit hit = _hits[i];
                if ((!found || hit.point.y > ground.y) && hit.normal.y > 0.6f && MeleeCombatant.IsEnvironment(hit.collider)
                    && hit.collider.GetComponentInParent<RomanStreetFolk>() == null)
                {
                    (found, ground, up) = (true, hit.point, hit.normal);
                }
            }

            return found;
        }

        private void Draw()
        {
            var vertices = new List<Vector3>(_steps.Count * 4);
            var uvs = new List<Vector3>(_steps.Count * 4);
            var triangles = new List<int>(_steps.Count * 6);
            for (int i = 0; i < _steps.Count; i++)
            {
                // From the step before to the one after: he turns with the way, not at its corners.
                Vector3 ahead = Vector3.ProjectOnPlane(_steps[Mathf.Min(i + 1, _steps.Count - 1)] - _steps[Mathf.Max(i - 1, 0)], _up[i]);
                ahead = ahead.sqrMagnitude > 1e-4f ? ahead.normalized : Vector3.ProjectOnPlane(Vector3.forward, _up[i]).normalized;
                Vector3 right = Vector3.Cross(_up[i], ahead);
                float foot = i % 2 == 0 ? -1f : 1f; // the sole is a left one; the right one is its mirror image
                Vector3 middle = _steps[i] + right * (foot * Beside) + _up[i] * Lift;
                int first = vertices.Count;
                foreach ((float x, float z) in new[] { (-1f, -1f), (1f, -1f), (1f, 1f), (-1f, 1f) })
                {
                    vertices.Add(transform.InverseTransformPoint(middle + right * (x * HalfWidth) + ahead * (z * HalfLength)));
                    uvs.Add(new Vector3(-foot * x, z, _far[i]));
                }

                triangles.AddRange(new[] { first, first + 2, first + 1, first, first + 3, first + 2 });
            }

            _mesh.Clear();
            _mesh.SetVertices(vertices);
            _mesh.SetUVs(0, uvs);
            _mesh.SetTriangles(triangles, 0);
            _mesh.RecalculateBounds();
        }
    }
}
