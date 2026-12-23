using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

namespace MedievalCombat.Arena
{
    /// <summary>
    /// Procedural branching broadleaf trees and bushes at three levels of detail (adapted from
    /// PR #54's <c>PlantMesh</c>): a flared leaning trunk splitting into primary limbs and twigs
    /// supporting golden-angle crown lobes covered in alpha-clipped oak leaf-spray cards, with
    /// spherical-lobe normals and baked crown ambient occlusion in vertex colour
    /// (<c>r</c> tint, <c>g</c> light reaching it, <c>a</c> wind sway) for <c>MedievalCombat/Vegetation</c>.
    /// </summary>
    public sealed class TownTreeMesh
    {
        public enum Kind
        {
            Oak = 0,
            TallOak = 1,
            Bush = 2,
        }

        public const int Levels = 3;

        private readonly List<Vector3> _vertices = new List<Vector3>();
        private readonly List<Vector3> _normals = new List<Vector3>();
        private readonly List<Vector2> _uvs = new List<Vector2>();
        private readonly List<Color32> _colors = new List<Color32>();
        private readonly List<int> _triangles = new List<int>();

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

        private readonly struct Lobe
        {
            public readonly Vector3 Middle;
            public readonly float Radius;

            public Lobe(Vector3 middle, float radius) => (Middle, Radius) = (middle, radius);
        }

        private int Add(Vector3 position, Vector3 normal, Vector2 uv, float tint, float light, float sway)
        {
            _vertices.Add(position);
            _normals.Add(normal);
            _uvs.Add(uv);
            _colors.Add(new Color(Mathf.Clamp01(tint), Mathf.Clamp01(light), 0f, Mathf.Clamp01(sway)));
            return _vertices.Count - 1;
        }

        /// <summary>TownLit reads a vertex colour as half the tint, with the ageing in alpha.</summary>
        private static Color Bark(float height)
        {
            float tone = Mathf.Lerp(0.42f, 0.56f, height / 3f);
            return new Color(tone, tone * 0.97f, tone * 0.92f, 1f);
        }

        private void Add(Vector3 position, Vector3 normal, Vector2 uv, Color color)
        {
            _vertices.Add(position);
            _normals.Add(normal);
            _uvs.Add(uv);
            _colors.Add(color);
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

        /// <summary>Builds the bark wood mesh and leaf-spray crown mesh for one tree/bush variant at <paramref name="level"/>.</summary>
        public static void Build(Kind kind, int seed, int level, out Mesh wood, out Mesh leaves)
        {
            var random = new System.Random(seed);
            var limbs = new List<Limb>();
            var lobes = new List<Lobe>();
            bool bush = kind == Kind.Bush;
            bool tall = kind == Kind.TallOak;

            Vector3 crown = bush ? new Vector3(0.75f, 0.5f, 0.75f)
                : tall ? new Vector3(2.2f, 3.3f, 2.2f)
                : new Vector3(3.3f, 2.3f, 3.3f);
            Vector3 middle = Vector3.up * (bush ? 0.55f : tall ? 6.6f : 5.4f);
            int count = bush ? 7 : tall ? 17 : 18;
            float lobeRadius = bush ? 0.5f : 1.5f;
            float fork = bush ? 0f : tall ? 3.4f : 2.6f;
            float spin = Between(random, 0f, 360f);

            for (int i = 0; i < count; i++)
            {
                float y = Mathf.Lerp(0.98f, bush ? -0.4f : -0.75f, (i + 0.5f) / count);
                float flat = Mathf.Sqrt(Mathf.Max(0f, 1f - y * y));
                float angle = (spin + i * 137.5f) * Mathf.Deg2Rad;
                Vector3 at = middle + Vector3.Scale(new Vector3(flat * Mathf.Cos(angle), y, flat * Mathf.Sin(angle)), crown)
                    * Between(random, 0.78f, 1.12f);
                lobes.Add(new Lobe(at, lobeRadius * Between(random, 0.75f, 1.2f)));
            }

            lobes.Add(new Lobe(middle, lobeRadius * 1.3f));
            BuildTrunkAndLimbs(random, limbs, lobes, bush, fork, middle.y, tall ? 0.33f : 0.42f);
            wood = BuildWood(limbs, level, kind, seed);
            leaves = BuildLeaves(lobes, level, bush, middle, crown + Vector3.one * lobeRadius, kind, seed);
        }

        private static void BuildTrunkAndLimbs(System.Random random, List<Limb> limbs, List<Lobe> lobes,
            bool bush, float fork, float top, float radius)
        {
            var points = new List<Vector3> { Vector3.up * -0.4f };
            if (!bush)
            {
                const int pieces = 5;
                Vector3 lean = new Vector3(Between(random, -0.35f, 0.35f), 0f, Between(random, -0.35f, 0.35f));
                for (int i = 1; i <= pieces; i++)
                {
                    float t = i / (float)pieces;
                    points.Add(Vector3.up * Mathf.Lerp(-0.4f, top, t) + lean * t
                        + new Vector3(Between(random, -0.08f, 0.08f), 0f, Between(random, -0.08f, 0.08f)));
                    limbs.Add(new Limb(points[i - 1], points[i],
                        radius * (i == 1 ? 1.4f : 1.1f - 0.75f * (i - 1f) / pieces),
                        radius * (1.1f - 0.75f * t), 0));
                }
            }

            foreach (Lobe lobe in lobes)
            {
                float leavesY = bush ? 0f : Mathf.Clamp(lobe.Middle.y - Between(random, 1.4f, 2.6f), fork, top - 0.3f);
                Vector3 from = bush ? Vector3.up * -0.1f : OnTrunk(points, leavesY);
                float thick = bush ? 0.025f : radius * Between(random, 0.24f, 0.36f);
                Vector3 bend = Vector3.Lerp(from, lobe.Middle, 0.5f) + OnSphere(random) * (bush ? 0.06f : 0.22f)
                    - Vector3.up * (bush ? 0f : 0.2f);
                limbs.Add(new Limb(from, bend, thick, thick * 0.7f, 1));
                limbs.Add(new Limb(bend, lobe.Middle, thick * 0.7f, thick * 0.3f, 1));
                for (int i = 0; i < 3; i++)
                {
                    limbs.Add(new Limb(Vector3.Lerp(bend, lobe.Middle, Between(random, 0.3f, 0.9f)),
                        lobe.Middle + OnSphere(random) * (lobe.Radius * 0.8f), thick * 0.35f, thick * 0.1f, 2));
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

        private static Mesh BuildWood(List<Limb> limbs, int level, Kind kind, int seed)
        {
            var mesh = new TownTreeMesh();
            foreach (Limb limb in limbs)
            {
                if (limb.Order > 2 - level)
                {
                    continue;
                }

                int sides = level == 0 ? (limb.Order == 0 ? 12 : limb.Order == 1 ? 6 : 3)
                    : level == 1 ? (limb.Order == 0 ? 6 : 3) : 4;
                Vector3 axis = (limb.To - limb.From).normalized;
                Vector3 u = limb.Order == 0
                    ? Vector3.right
                    : Vector3.Cross(axis, Mathf.Abs(axis.x) < 0.9f ? Vector3.right : Vector3.forward).normalized;
                Vector3 v = limb.Order == 0 ? Vector3.back : Vector3.Cross(axis, u);
                float length = Vector3.Distance(limb.From, limb.To);
                float around = limb.Order == 0 ? 2.4f : 1f;
                int first = mesh._vertices.Count;
                for (int i = 0; i <= sides; i++)
                {
                    float angle = i * 2f * Mathf.PI / sides;
                    Vector3 way = u * Mathf.Cos(angle) + v * Mathf.Sin(angle);
                    mesh.Add(limb.From + way * limb.FromRadius, way, new Vector2(around * i / sides, limb.From.y), Bark(limb.From.y));
                    mesh.Add(limb.To + way * limb.ToRadius, way, new Vector2(around * i / sides, limb.From.y + length), Bark(limb.To.y));
                }

                for (int i = 0; i < sides; i++)
                {
                    int a = first + i * 2;
                    mesh.Face(a, a + 2, a + 1);
                    mesh.Face(a + 1, a + 2, a + 3);
                }
            }

            return mesh.ToMesh($"Town_Tree_{kind}_{seed}_Wood_LOD{level}", tangents: true);
        }

        private static Mesh BuildLeaves(List<Lobe> lobes, int level, bool bush, Vector3 middle, Vector3 extents,
            Kind kind, int seed)
        {
            var mesh = new TownTreeMesh();
            var random = new System.Random(seed + 7);
            int cards = level == 0 ? 46 : level == 1 ? 14 : 5;
            float size = (bush ? 0.4f : 1.12f) * (level == 0 ? 1f : level == 1 ? 1.5f : 2.1f);
            foreach (Lobe lobe in lobes)
            {
                float lobeTint = Between(random, -0.2f, 0.2f);
                for (int k = 0; k < cards; k++)
                {
                    float y = 1f - 1.75f * (k + 0.5f) / cards;
                    float flat = Mathf.Sqrt(Mathf.Max(0f, 1f - y * y));
                    float angle = k * 2.4f + Between(random, 0f, 0.9f);
                    var skin = new Vector3(flat * Mathf.Cos(angle), y, flat * Mathf.Sin(angle));
                    Vector3 outwards = (skin + OnSphere(random) * 0.75f).normalized;
                    Vector3 right = Vector3.Cross(outwards, OnSphere(random)).normalized;
                    if (right.sqrMagnitude < 1e-4f)
                    {
                        right = Vector3.Cross(outwards, Vector3.up).normalized;
                    }

                    float half = size * Between(random, 0.4f, 0.6f);
                    Vector3 root = lobe.Middle + skin * (lobe.Radius * (level == 2 ? 0.45f : 0.75f)) - outwards * (half * 0.9f);
                    float tint = 0.45f + lobeTint + Between(random, -0.25f, 0.25f);
                    int cell = random.Next(4);
                    var corner = new Vector2(cell % 2 * 0.5f, cell / 2 * 0.5f);
                    int first = mesh._vertices.Count;
                    for (int c = 0; c < 4; c++)
                    {
                        Vector3 p = root + right * (c % 2 == 0 ? -half : half) + outwards * (c < 2 ? 0f : 2f * half);
                        Vector3 from = p - middle;
                        var ball = new Vector3(from.x / extents.x, from.y / extents.y, from.z / extents.z);
                        Vector3 onLobe = (p - lobe.Middle) / lobe.Radius;
                        float light = Mathf.Clamp01(0.25f + 0.75f * ball.magnitude)
                            * Mathf.Lerp(0.55f, 1f, Mathf.InverseLerp(-0.9f, 0.7f, onLobe.y))
                            * Mathf.Lerp(0.65f, 1f, Mathf.InverseLerp(-0.8f, 0.5f, ball.y));
                        Vector3 n = (ball.normalized * 0.6f + onLobe.normalized * 0.6f + Vector3.up * 0.15f).normalized;
                        mesh.Add(p, n, corner + new Vector2(c % 2 * 0.5f, c / 2 * 0.5f), tint, light, bush ? 0.45f : 0.85f);
                    }

                    mesh.Face(first, first + 2, first + 1);
                    mesh.Face(first + 1, first + 2, first + 3);
                }
            }

            return mesh.ToMesh($"Town_Tree_{kind}_{seed}_Leaves_LOD{level}", tangents: true);
        }

        private static float Between(System.Random random, float from, float to) => Mathf.Lerp(from, to, (float)random.NextDouble());

        private static Vector3 OnSphere(System.Random random)
        {
            float y = Between(random, -1f, 1f);
            float angle = Between(random, 0f, 2f * Mathf.PI);
            float r = Mathf.Sqrt(Mathf.Max(0f, 1f - y * y));
            return new Vector3(r * Mathf.Cos(angle), y, r * Mathf.Sin(angle));
        }
    }
}
