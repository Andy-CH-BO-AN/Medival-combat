using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

namespace MedievalCombat.Arena
{
    /// <summary>
    /// Builds the medieval town's low plants for the Vegetation shader: squares of meadow at three
    /// levels of detail, standing crops and reeds.
    /// Vertex colour: r tint, g light reaching it, a sway.
    /// </summary>
    public sealed class TownGrassMesh
    {
        public const int Levels = 3;
        /// <summary>How much of a plant's own height the field map leaves standing in a sown field.</summary>
        public const float FieldGrowth = 0.35f;

        private readonly List<Vector3> _vertices = new List<Vector3>();
        private readonly List<Vector3> _normals = new List<Vector3>();
        private readonly List<Vector2> _uvs = new List<Vector2>();
        private readonly List<Color32> _colors = new List<Color32>();
        private readonly List<int> _triangles = new List<int>();
        private readonly System.Random _random;

        private TownGrassMesh(int seed) => _random = new System.Random(seed);

        private float Range(float from, float to) => Mathf.Lerp(from, to, (float)_random.NextDouble());

        private int Add(Vector3 position, Vector3 normal, Vector2 uv, float tint, float light, float sway)
        {
            _vertices.Add(position);
            _normals.Add(normal);
            _uvs.Add(uv);
            _colors.Add(new Color(Mathf.Clamp01(tint), Mathf.Clamp01(light), 0f, Mathf.Clamp01(sway)));
            return _vertices.Count - 1;
        }

        private void Face(int a, int b, int c)
        {
            _triangles.Add(a);
            _triangles.Add(b);
            _triangles.Add(c);
        }

        private Mesh ToMesh(string name)
        {
            var mesh = new Mesh
            {
                name = name,
                hideFlags = HideFlags.DontSave,
                indexFormat = _vertices.Count > 65000 ? IndexFormat.UInt32 : IndexFormat.UInt16,
            };
            mesh.SetVertices(_vertices);
            mesh.SetNormals(_normals);
            mesh.SetUVs(0, _uvs);
            mesh.SetColors(_colors);
            mesh.SetTriangles(_triangles, 0);
            mesh.RecalculateBounds();
            return mesh;
        }

        private Mesh OnTheField(string name, float width, float depth)
        {
            Mesh mesh = ToMesh(name);
            // The shader lifts it onto the ground: room for a slope across it.
            mesh.bounds = new Bounds(Vector3.zero, new Vector3(width + 1f, 14f, depth + 1f));
            return mesh;
        }

        /// <summary>A square of meadow round the origin at height 0; the shader stands each blade on the ground.</summary>
        public static Mesh Meadow(int level, float size, int seed)
        {
            var mesh = new TownGrassMesh(seed * 31 + level);
            float area = size * size, half = size * 0.5f;
            if (level == 2)
            {
                for (int i = 0; i < Mathf.RoundToInt(area * 1.2f); i++)
                {
                    var at = new Vector3(mesh.Range(-half, half), 0f, mesh.Range(-half, half));
                    mesh.Tuft(at, 1.4f, mesh.Range(0.26f, 0.4f), mesh.Range(0.3f, 0.7f));
                }
            }
            else
            {
                Vector3 clump = Vector3.zero;
                float clumpTall = 0f, clumpTint = 0f, spread = 0f;
                for (int i = 0; i < Mathf.RoundToInt(area * (level == 0 ? 240f : 75f)); i++)
                {
                    if (i % 9 == 0) // blades grow in clumps of about one height and colour
                    {
                        clump = new Vector3(mesh.Range(-half, half), 0f, mesh.Range(-half, half));
                        clumpTall = mesh.Range(0.11f, 0.32f);
                        clumpTint = mesh.Range(0.2f, 0.8f);
                        spread = mesh.Range(0.1f, 0.3f);
                    }

                    Vector3 at = clump + new Vector3(mesh.Range(-spread, spread), 0f, mesh.Range(-spread, spread));
                    float tall = clumpTall * mesh.Range(0.7f, 1.25f);
                    mesh.Blade(at, mesh.Range(0f, 360f), tall, tall * mesh.Range(0.15f, 0.65f),
                        level == 0 ? mesh.Range(0.0028f, 0.0055f) : mesh.Range(0.008f, 0.014f), clumpTint + mesh.Range(-0.2f, 0.2f), level == 0);
                }
            }

            return mesh.OnTheField($"Town_Meadow_{seed}_LOD{level}", size, size);
        }

        /// <summary>
        /// A field of standing grain or, with <paramref name="rows"/>, of leafy plants in rows. Heights are
        /// divided by <see cref="FieldGrowth"/>, by which the field map scales them again.
        /// </summary>
        public static Mesh Crop(float width, float depth, bool rows, bool near, int seed)
        {
            var mesh = new TownGrassMesh(seed);
            float halfW = width * 0.5f - 0.35f, halfD = depth * 0.5f - 0.35f;
            if (rows)
            {
                for (float z = -halfD; z <= halfD; z += 0.7f)
                {
                    for (float x = -halfW; x <= halfW; x += near ? 0.33f : 0.6f)
                    {
                        if (mesh._random.Next(12) == 0)
                        {
                            continue; // one that never came up
                        }

                        var at = new Vector3(x + mesh.Range(-0.05f, 0.05f), 0f, z + mesh.Range(-0.05f, 0.05f));
                        float tall = mesh.Range(0.2f, 0.36f) / FieldGrowth, tint = mesh.Range(0.2f, 0.8f), spin = mesh.Range(0f, 360f);
                        int leaves = near ? 7 : 4;
                        for (int i = 0; i < leaves; i++)
                        {
                            mesh.Leaf(at, spin + i * 360f / leaves + mesh.Range(-20f, 20f), tall * mesh.Range(0.75f, 1.1f), mesh.Range(0.1f, 0.2f), near ? 0.045f : 0.09f, tint);
                        }
                    }
                }
            }
            else if (near)
            {
                for (int i = 0; i < Mathf.RoundToInt(width * depth * 85f); i++)
                {
                    var at = new Vector3(mesh.Range(-halfW, halfW), 0f, mesh.Range(-halfD, halfD));
                    float tall = mesh.Range(0.72f, 0.98f) / FieldGrowth, tint = mesh.Range(0.2f, 0.8f), yaw = mesh.Range(0f, 360f), lean = mesh.Range(0.04f, 0.2f);
                    mesh.Blade(at, yaw, tall, lean, 0.004f, tint, false);
                    // The ear, nodding.
                    Vector3 way = Quaternion.Euler(0f, yaw, 0f) * Vector3.forward, right = Vector3.Cross(Vector3.up, way) * 0.011f;
                    Vector3 top = at + way * lean + Vector3.up * tall, end = top + way * 0.045f + Vector3.up * (0.075f / FieldGrowth), middle = Vector3.Lerp(top, end, 0.45f);
                    int a = mesh.Add(top, Vector3.up, Vector2.zero, tint + 0.25f, 1f, 0.9f), b = mesh.Add(middle - right, Vector3.up, Vector2.zero, tint + 0.25f, 1f, 0.95f);
                    int c = mesh.Add(middle + right, Vector3.up, Vector2.zero, tint + 0.25f, 1f, 0.95f), d = mesh.Add(end, Vector3.up, Vector2.zero, tint + 0.3f, 1f, 1f);
                    mesh.Face(a, b, c);
                    mesh.Face(b, d, c);
                }
            }
            else
            {
                for (int i = 0; i < Mathf.RoundToInt(width * depth * 3.2f); i++)
                {
                    var at = new Vector3(mesh.Range(-halfW, halfW), 0f, mesh.Range(-halfD, halfD));
                    mesh.Tuft(at, 1.1f, mesh.Range(0.85f, 1.1f) / FieldGrowth, mesh.Range(0.3f, 0.7f));
                }
            }

            return mesh.OnTheField($"Town_Crop_{seed}_{near}", width, depth);
        }

        /// <summary>Clumps of reeds and rushes rooted at <paramref name="roots"/>, true to height without a field map.</summary>
        public static Mesh Reeds(IReadOnlyList<Vector3> roots, int seed)
        {
            var mesh = new TownGrassMesh(seed);
            foreach (Vector3 root in roots)
            {
                float tint = mesh.Range(0.25f, 0.75f), tall = mesh.Range(0.8f, 1.7f), wide = mesh.Range(0.2f, 0.5f);
                int blades = mesh._random.Next(26, 54);
                for (int i = 0; i < blades; i++)
                {
                    float h = tall * mesh.Range(0.55f, 1.1f);
                    mesh.Blade(root + new Vector3(mesh.Range(-wide, wide), 0f, mesh.Range(-wide, wide)), mesh.Range(0f, 360f), h, h * mesh.Range(0.08f, 0.4f),
                        mesh.Range(0.007f, 0.014f), tint + mesh.Range(-0.2f, 0.2f), true);
                }
            }

            return mesh.ToMesh("Town_Reeds");
        }

        private void Blade(Vector3 at, float yaw, float tall, float lean, float half, float tint, bool bent)
        {
            Quaternion turn = Quaternion.Euler(0f, yaw, 0f);
            Vector3 right = turn * Vector3.right * half, forward = turn * Vector3.forward, normal = (forward + Vector3.up).normalized;
            int a = Add(at - right, normal, Vector2.zero, tint, 0f, 0f), b = Add(at + right, normal, Vector2.right, tint, 0f, 0f);
            if (bent)
            {
                Vector3 middle = at + Vector3.up * (tall * 0.55f) + forward * (lean * 0.3f);
                int c = Add(middle - right * 0.8f, normal, new Vector2(0f, 0.55f), tint, 0.55f, 0.5f);
                int d = Add(middle + right * 0.8f, normal, new Vector2(1f, 0.55f), tint, 0.55f, 0.5f);
                Face(a, c, b);
                Face(b, c, d);
                (a, b) = (c, d);
            }

            Face(a, Add(at + Vector3.up * tall + forward * lean, normal, new Vector2(0.5f, 1f), tint, 1f, 1f), b);
        }

        /// <summary>A broad leaf arching outwards.</summary>
        private void Leaf(Vector3 at, float yaw, float tall, float reach, float half, float tint)
        {
            Quaternion turn = Quaternion.Euler(0f, yaw, 0f);
            Vector3 right = turn * Vector3.right * half, forward = turn * Vector3.forward, normal = (forward * 0.6f + Vector3.up).normalized;
            int root = Add(at, normal, Vector2.zero, tint, 0.15f, 0f);
            Vector3 middle = at + Vector3.up * (tall * 0.72f) + forward * (reach * 0.5f);
            int c = Add(middle - right, normal, Vector2.zero, tint, 0.7f, 0.25f), d = Add(middle + right, normal, Vector2.zero, tint, 0.7f, 0.25f);
            int tip = Add(at + Vector3.up * (tall * 0.95f) + forward * (reach * 1.4f), normal, Vector2.one, tint + 0.1f, 1f, 0.4f);
            Face(root, c, d);
            Face(c, tip, d);
        }

        /// <summary>Two crossed cards of blades.</summary>
        private void Tuft(Vector3 at, float width, float tall, float tint)
        {
            float yaw = Range(0f, 180f), u = _random.Next(2) * 0.5f;
            for (int side = 0; side < 2; side++)
            {
                Vector3 right = Quaternion.Euler(0f, yaw + side * 90f, 0f) * Vector3.right * (width * 0.5f);
                int a = Add(at - right, Vector3.up, new Vector2(u, 0f), tint, 0.35f, 0f), b = Add(at + right, Vector3.up, new Vector2(u + 0.5f, 0f), tint, 0.35f, 0f);
                int c = Add(at - right + Vector3.up * tall, Vector3.up, new Vector2(u, 1f), tint, 1f, 0.8f);
                int d = Add(at + right + Vector3.up * tall, Vector3.up, new Vector2(u + 0.5f, 1f), tint, 1f, 0.8f);
                Face(a, c, b);
                Face(b, c, d);
            }
        }
    }
}
