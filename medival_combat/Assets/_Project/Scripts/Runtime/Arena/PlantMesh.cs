using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

namespace MedievalCombat.Arena
{
    /// <summary>
    /// Builds the meshes of the open field's plants, each at three levels of detail: chunks of
    /// grass blades (whole blades, single triangles, crossed cards) and trees and bushes (every
    /// spray of leaves, fewer and larger ones, a handful of large cards).
    /// Vertex colour, read by the Vegetation shader: r tint, g light reaching it, a sway.
    /// </summary>
    public sealed class PlantMesh
    {
        /// <summary>Levels of detail of every plant: 0 from close by, 2 from far away.</summary>
        public const int Levels = 3;

        private readonly List<Vector3> _vertices = new List<Vector3>();
        private readonly List<Vector3> _normals = new List<Vector3>();
        private readonly List<Vector2> _uvs = new List<Vector2>();
        private readonly List<Color32> _colors = new List<Color32>();
        private readonly List<int> _triangles = new List<int>();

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

        private Mesh ToMesh(string name, bool tangents = false)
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
            if (tangents)
            {
                mesh.RecalculateTangents();
            }

            return mesh;
        }

        // ------------------------------------------------------------------ grass

        /// <summary>
        /// A square of grass, <paramref name="size"/> metres wide round the origin, standing at
        /// height 0: the shader moves each blade onto the ground.
        /// </summary>
        public static Mesh Grass(int level, float size, int seed)
        {
            var mesh = new PlantMesh();
            var random = new System.Random(seed * 31 + level);
            float Range(float from, float to) => Mathf.Lerp(from, to, (float)random.NextDouble());
            float area = size * size, half = size * 0.5f;
            if (level == 2)
            {
                int tufts = Mathf.RoundToInt(area * 1.1f);
                for (int i = 0; i < tufts; i++)
                {
                    var at = new Vector3(Range(-half, half), 0f, Range(-half, half));
                    float yaw = Range(0f, 180f), tall = Range(0.3f, 0.42f), tint = Range(0.3f, 0.7f);
                    for (int side = 0; side < 2; side++)
                    {
                        mesh.Tuft(at, yaw + side * 90f, 1.5f, tall, tint, random.Next(2));
                    }
                }
            }
            else
            {
                int blades = Mathf.RoundToInt(area * (level == 0 ? 230f : 70f));
                Vector3 clump = Vector3.zero;
                float clumpTall = 0f, clumpTint = 0f;
                for (int i = 0; i < blades; i++)
                {
                    if (i % 9 == 0) // blades grow in clumps of about one height and colour
                    {
                        clump = new Vector3(Range(-half, half), 0f, Range(-half, half));
                        clumpTall = Range(0.13f, 0.32f);
                        clumpTint = Range(0.25f, 0.75f);
                    }

                    Vector3 at = clump + new Vector3(Range(-0.3f, 0.3f), 0f, Range(-0.3f, 0.3f));
                    float tall = clumpTall * Range(0.7f, 1.25f);
                    mesh.Blade(at, Range(0f, 360f), tall, tall * Range(0.15f, 0.6f), level == 0 ? Range(0.005f, 0.009f) : Range(0.013f, 0.02f),
                        clumpTint + Range(-0.2f, 0.2f), level == 0);
                }
            }

            Mesh built = mesh.ToMesh($"Grass_{seed}_LOD{level}");
            // The shader lifts it onto the ground: room for a slope across the chunk.
            built.bounds = new Bounds(Vector3.up * 0.3f, new Vector3(size + 0.8f, 9f, size + 0.8f));
            return built;
        }

        private void Blade(Vector3 at, float yaw, float tall, float lean, float half, float tint, bool bent)
        {
            Quaternion turn = Quaternion.Euler(0f, yaw, 0f);
            Vector3 right = turn * Vector3.right * half, forward = turn * Vector3.forward;
            Vector3 normal = (forward + Vector3.up).normalized;
            int a = Add(at - right, normal, Vector2.zero, tint, 0f, 0f);
            int b = Add(at + right, normal, Vector2.right, tint, 0f, 0f);
            if (bent)
            {
                Vector3 middle = at + Vector3.up * (tall * 0.55f) + forward * (lean * 0.3f);
                int c = Add(middle - right * 0.8f, normal, new Vector2(0f, 0.55f), tint, 0.55f, 0.5f);
                int d = Add(middle + right * 0.8f, normal, new Vector2(1f, 0.55f), tint, 0.55f, 0.5f);
                Face(a, c, b);
                Face(b, c, d);
                (a, b) = (c, d);
            }

            int tip = Add(at + Vector3.up * tall + forward * lean, normal, new Vector2(0.5f, 1f), tint, 1f, 1f);
            Face(a, tip, b);
        }

        private void Tuft(Vector3 at, float yaw, float width, float tall, float tint, int cell)
        {
            Vector3 right = Quaternion.Euler(0f, yaw, 0f) * Vector3.right * (width * 0.5f);
            float u = cell * 0.5f;
            int a = Add(at - right, Vector3.up, new Vector2(u, 0f), tint, 0.35f, 0f);
            int b = Add(at + right, Vector3.up, new Vector2(u + 0.5f, 0f), tint, 0.35f, 0f);
            int c = Add(at - right + Vector3.up * tall, Vector3.up, new Vector2(u, 1f), tint, 1f, 0.8f);
            int d = Add(at + right + Vector3.up * tall, Vector3.up, new Vector2(u + 0.5f, 1f), tint, 1f, 0.8f);
            Face(a, c, b);
            Face(b, c, d);
        }

        // ------------------------------------------------------------------ trees

        private readonly struct Limb
        {
            public readonly Vector3 From, To;
            public readonly float FromRadius, ToRadius;
            public readonly int Order;

            public Limb(Vector3 from, Vector3 to, float fromRadius, float toRadius, int order)
            {
                (From, To, FromRadius, ToRadius, Order) = (from, to, fromRadius, toRadius, order);
            }
        }

        /// <summary>One of the rounded masses of leaves that make up a crown.</summary>
        private readonly struct Lobe
        {
            public readonly Vector3 Middle;
            public readonly float Radius;

            public Lobe(Vector3 middle, float radius) => (Middle, Radius) = (middle, radius);
        }

        /// <summary>
        /// A tree or bush standing at the origin: a crown of leafy lobes, each at the end of a limb.
        /// The same seed gives the same plant at every level.
        /// </summary>
        public static void Tree(GrasslandLayout.PlantKind kind, int seed, int level, out Mesh wood, out Mesh leaves)
        {
            var random = new System.Random(seed);
            var limbs = new List<Limb>();
            var lobes = new List<Lobe>();
            bool bush = kind == GrasslandLayout.PlantKind.Bush, tall = kind == GrasslandLayout.PlantKind.TallOak;

            // The crown is an egg; its lobes sit on the skin of it, evenly by the golden angle.
            Vector3 crown = bush ? new Vector3(0.75f, 0.5f, 0.75f) : tall ? new Vector3(2.2f, 3.3f, 2.2f) : new Vector3(3.3f, 2.3f, 3.3f);
            Vector3 middle = Vector3.up * (bush ? 0.55f : tall ? 6.6f : 5.4f);
            int count = bush ? 7 : tall ? 17 : 18;
            float lobeRadius = bush ? 0.5f : 1.5f;
            float fork = bush ? 0f : tall ? 3.4f : 2.6f;
            float spin = Between(random, 0f, 360f);
            for (int i = 0; i < count; i++)
            {
                float y = Mathf.Lerp(0.98f, bush ? -0.4f : -0.75f, (i + 0.5f) / count);
                float flat = Mathf.Sqrt(1f - y * y), angle = (spin + i * 137.5f) * Mathf.Deg2Rad;
                Vector3 at = middle + Vector3.Scale(new Vector3(flat * Mathf.Cos(angle), y, flat * Mathf.Sin(angle)), crown) * Between(random, 0.78f, 1.12f);
                lobes.Add(new Lobe(at, lobeRadius * Between(random, 0.75f, 1.2f)));
            }

            lobes.Add(new Lobe(middle, lobeRadius * 1.3f));
            Trunk(random, limbs, lobes, bush, fork, middle.y, tall ? 0.33f : 0.42f);
            wood = Wood(limbs, level, kind, seed);
            leaves = Leaves(lobes, level, bush, middle, crown + Vector3.one * lobeRadius, kind, seed);
        }

        private static void Trunk(System.Random random, List<Limb> limbs, List<Lobe> lobes, bool bush, float fork, float top, float radius)
        {
            var points = new List<Vector3> { Vector3.up * -0.4f };
            if (!bush)
            {
                // A trunk that leans a little, with a flared foot, going on up into the crown.
                const int Pieces = 5;
                Vector3 lean = new Vector3(Between(random, -0.35f, 0.35f), 0f, Between(random, -0.35f, 0.35f));
                for (int i = 1; i <= Pieces; i++)
                {
                    float t = i / (float)Pieces;
                    points.Add(Vector3.up * Mathf.Lerp(-0.4f, top, t) + lean * t + new Vector3(Between(random, -0.08f, 0.08f), 0f, Between(random, -0.08f, 0.08f)));
                    limbs.Add(new Limb(points[i - 1], points[i], radius * (i == 1 ? 1.4f : 1.1f - 0.75f * (i - 1f) / Pieces), radius * (1.1f - 0.75f * t), 0));
                }
            }

            foreach (Lobe lobe in lobes)
            {
                // Each limb leaves the trunk below its lobe and bends up to it.
                float leaves = bush ? 0f : Mathf.Clamp(lobe.Middle.y - Between(random, 1.4f, 2.6f), fork, top - 0.3f);
                Vector3 from = bush ? Vector3.up * -0.1f : OnTrunk(points, leaves);
                float thick = bush ? 0.025f : radius * Between(random, 0.24f, 0.36f);
                Vector3 bend = Vector3.Lerp(from, lobe.Middle, 0.5f) + OnSphere(random) * (bush ? 0.06f : 0.22f) - Vector3.up * (bush ? 0f : 0.2f);
                limbs.Add(new Limb(from, bend, thick, thick * 0.7f, 1));
                limbs.Add(new Limb(bend, lobe.Middle, thick * 0.7f, thick * 0.3f, 1));
                for (int i = 0; i < 3; i++)
                {
                    limbs.Add(new Limb(Vector3.Lerp(bend, lobe.Middle, Between(random, 0.3f, 0.9f)), lobe.Middle + OnSphere(random) * (lobe.Radius * 0.8f), thick * 0.35f, thick * 0.1f, 2));
                }
            }
        }

        private static Vector3 OnTrunk(List<Vector3> points, float height)
        {
            for (int i = 1; i < points.Count; i++)
            {
                if (points[i].y >= height)
                {
                    return Vector3.Lerp(points[i - 1], points[i], Mathf.InverseLerp(points[i - 1].y, points[i].y, height));
                }
            }

            return points[points.Count - 1];
        }

        private static Mesh Wood(List<Limb> limbs, int level, GrasslandLayout.PlantKind kind, int seed)
        {
            var mesh = new PlantMesh();
            foreach (Limb limb in limbs)
            {
                if (limb.Order > 2 - level)
                {
                    continue;
                }

                int sides = level == 0 ? (limb.Order == 0 ? 12 : limb.Order == 1 ? 6 : 3) : level == 1 ? (limb.Order == 0 ? 6 : 3) : 4;
                Vector3 axis = (limb.To - limb.From).normalized;
                // The trunk's rings lie flat, so that its pieces meet without a gap at the bends.
                Vector3 u = limb.Order == 0 ? Vector3.right : Vector3.Cross(axis, Mathf.Abs(axis.x) < 0.9f ? Vector3.right : Vector3.forward).normalized;
                Vector3 v = limb.Order == 0 ? Vector3.back : Vector3.Cross(axis, u);
                float length = Vector3.Distance(limb.From, limb.To);
                float around = limb.Order == 0 ? 3f : 1f;
                int first = mesh._vertices.Count;
                for (int i = 0; i <= sides; i++)
                {
                    float angle = i * 2f * Mathf.PI / sides;
                    Vector3 way = u * Mathf.Cos(angle) + v * Mathf.Sin(angle);
                    mesh.Add(limb.From + way * limb.FromRadius, way, new Vector2(around * i / sides, limb.From.y), 0.5f, 1f, 0f);
                    mesh.Add(limb.To + way * limb.ToRadius, way, new Vector2(around * i / sides, limb.From.y + length), 0.5f, 1f, 0f);
                }

                for (int i = 0; i < sides; i++)
                {
                    int a = first + i * 2;
                    mesh.Face(a, a + 2, a + 1);
                    mesh.Face(a + 1, a + 2, a + 3);
                }
            }

            return mesh.ToMesh($"{kind}_{seed}_Wood_LOD{level}", tangents: true);
        }

        private static Mesh Leaves(List<Lobe> lobes, int level, bool bush, Vector3 middle, Vector3 extents, GrasslandLayout.PlantKind kind, int seed)
        {
            var mesh = new PlantMesh();
            var random = new System.Random(seed + 7);
            int cards = level == 0 ? 30 : level == 1 ? 10 : 4;
            float size = (bush ? 0.42f : 1.35f) * (level == 0 ? 1f : level == 1 ? 1.5f : 2.1f);
            foreach (Lobe lobe in lobes)
            {
                float lobeTint = Between(random, -0.2f, 0.2f);
                for (int k = 0; k < cards; k++)
                {
                    // Sprays stand on the lobe's skin and point outwards, each its own way.
                    float y = 1f - 1.75f * (k + 0.5f) / cards, flat = Mathf.Sqrt(1f - y * y), angle = k * 2.4f + Between(random, 0f, 0.9f);
                    var skin = new Vector3(flat * Mathf.Cos(angle), y, flat * Mathf.Sin(angle));
                    Vector3 outwards = (skin + OnSphere(random) * 0.75f).normalized;
                    Vector3 right = Vector3.Cross(outwards, OnSphere(random)).normalized;
                    float half = size * Between(random, 0.4f, 0.6f);
                    Vector3 root = lobe.Middle + skin * (lobe.Radius * (level == 2 ? 0.45f : 0.75f)) - outwards * (half * 0.9f);
                    float tint = 0.45f + lobeTint + Between(random, -0.25f, 0.25f);
                    int cell = random.Next(4);
                    var corner = new Vector2(cell % 2 * 0.5f, cell / 2 * 0.5f);
                    int first = mesh._vertices.Count;
                    for (int c = 0; c < 4; c++)
                    {
                        Vector3 p = root + right * (c % 2 == 0 ? -half : half) + outwards * (c < 2 ? 0f : 2f * half);
                        // Lit as rounded lobes on a round crown, not as loose cards; darker underneath and inside.
                        Vector3 from = p - middle;
                        var ball = new Vector3(from.x / extents.x, from.y / extents.y, from.z / extents.z);
                        Vector3 onLobe = (p - lobe.Middle) / lobe.Radius;
                        float light = Mathf.Clamp01(0.25f + 0.75f * ball.magnitude) * Mathf.Lerp(0.55f, 1f, Mathf.InverseLerp(-0.9f, 0.7f, onLobe.y))
                            * Mathf.Lerp(0.65f, 1f, Mathf.InverseLerp(-0.8f, 0.5f, ball.y));
                        mesh.Add(p, (ball.normalized * 0.6f + onLobe.normalized * 0.6f + Vector3.up * 0.15f).normalized,
                            corner + new Vector2(c % 2 * 0.5f, c / 2 * 0.5f), tint, light, bush ? 0.5f : 0.9f);
                    }

                    mesh.Face(first, first + 2, first + 1);
                    mesh.Face(first + 1, first + 2, first + 3);
                }
            }

            return mesh.ToMesh($"{kind}_{seed}_Leaves_LOD{level}");
        }

        private static float Between(System.Random random, float from, float to) => Mathf.Lerp(from, to, (float)random.NextDouble());

        private static Vector3 OnSphere(System.Random random)
        {
            float y = Between(random, -1f, 1f), angle = Between(random, 0f, 2f * Mathf.PI), r = Mathf.Sqrt(1f - y * y);
            return new Vector3(r * Mathf.Cos(angle), y, r * Mathf.Sin(angle));
        }
    }
}
