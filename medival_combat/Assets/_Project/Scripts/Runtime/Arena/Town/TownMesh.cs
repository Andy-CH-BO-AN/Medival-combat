using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

namespace MedievalCombat.Arena
{
    /// <summary>
    /// Accumulates triangles for one mesh of the town: beams, logs, turned shapes, stones and curved
    /// surfaces, placed through <see cref="Place"/>. UVs are in metres with the grain of the wood along
    /// V. Vertex colours carry a tint and how much snow may lie there (see SnowLit.shader).
    /// </summary>
    public sealed class TownMesh
    {
        private readonly List<Vector3> _vertices = new List<Vector3>();
        private readonly List<Vector3> _normals = new List<Vector3>();
        private readonly List<Vector2> _uvs = new List<Vector2>();
        private readonly List<Color32> _colors = new List<Color32>();
        private readonly List<int> _triangles = new List<int>();

        /// <summary>Where the shapes added next stand.</summary>
        public Matrix4x4 Place { get; set; } = Matrix4x4.identity;
        public int TriangleCount => _triangles.Count / 3;
        public int VertexCount => _vertices.Count;

        public static Color32 Paint(Color tint, float snow) => new Color32(Byte(tint.r * 0.5f), Byte(tint.g * 0.5f), Byte(tint.b * 0.5f), Byte(snow));

        private static byte Byte(float value) => (byte)Mathf.RoundToInt(Mathf.Clamp01(value) * 255f);

        public int Vertex(Vector3 p, Vector3 n, Vector2 uv, Color32 color)
        {
            _vertices.Add(Place.MultiplyPoint3x4(p));
            _normals.Add(Place.MultiplyVector(n).normalized);
            _uvs.Add(uv);
            _colors.Add(color);
            return _vertices.Count - 1;
        }

        public void Triangle(int a, int b, int c)
        {
            _triangles.Add(a);
            _triangles.Add(b);
            _triangles.Add(c);
        }

        /// <summary>A flat quad a-b-c-d; its front is where a-b-c runs clockwise. U along a-b, V along b-c.</summary>
        public void Quad(Vector3 a, Vector3 b, Vector3 c, Vector3 d, Color32 color, Vector2 uv = default)
        {
            Vector3 n = Vector3.Cross(b - a, c - a).normalized;
            float w = Vector3.Distance(a, b), h = Vector3.Distance(b, c);
            int i = Vertex(a, n, uv, color);
            Vertex(b, n, uv + new Vector2(w, 0f), color);
            Vertex(c, n, uv + new Vector2(w, h), color);
            Vertex(d, n, uv + new Vector2(0f, h), color);
            Triangle(i, i + 1, i + 2);
            Triangle(i, i + 2, i + 3);
        }

        /// <summary>A quad seen from both sides.</summary>
        public void Sheet(Vector3 a, Vector3 b, Vector3 c, Vector3 d, Color32 color)
        {
            Quad(a, b, c, d, color);
            Quad(b, a, d, c, color);
        }

        /// <summary>
        /// A squared timber from <paramref name="a"/> to <paramref name="b"/>, <paramref name="width"/>
        /// across and <paramref name="depth"/> along <paramref name="face"/>; it may taper to
        /// <paramref name="taper"/> of that at the far end.
        /// </summary>
        public void Beam(Vector3 a, Vector3 b, float width, float depth, Vector3 face, Color32 color, float shift = 0f, float taper = 1f)
        {
            Vector3 along = (b - a).normalized;
            Vector3 side = Vector3.Cross(along, face).normalized * (width * 0.5f);
            Vector3 front = Vector3.Cross(side, along).normalized * (depth * 0.5f);
            Vector3 a0 = a - side - front, a1 = a + side - front, a2 = a + side + front, a3 = a - side + front;
            Vector3 b0 = b - side * taper - front * taper, b1 = b + side * taper - front * taper;
            Vector3 b2 = b + side * taper + front * taper, b3 = b - side * taper + front * taper;
            var uv = new Vector2(shift, shift * 1.7f);
            Quad(a3, a2, b2, b3, color, uv);
            Quad(a1, a0, b0, b1, color, uv + new Vector2(0.31f, 0f));
            Quad(a2, a1, b1, b2, color, uv + new Vector2(0.57f, 0f));
            Quad(a0, a3, b3, b0, color, uv + new Vector2(0.83f, 0f));
            Quad(b3, b2, b1, b0, color, uv);
            Quad(a0, a1, a2, a3, color, uv);
        }

        /// <summary>A box between two corners.</summary>
        public void Box(Vector3 min, Vector3 max, Color32 color, float shift = 0f)
        {
            var middle = new Vector3((min.x + max.x) * 0.5f, 0f, (min.z + max.z) * 0.5f);
            Beam(new Vector3(middle.x, min.y, middle.z), new Vector3(middle.x, max.y, middle.z), max.x - min.x, max.z - min.z, Vector3.forward, color, shift);
        }

        /// <summary>
        /// A round timber from <paramref name="a"/> to <paramref name="b"/>. With <paramref name="point"/>
        /// it ends in a cut point that long.
        /// </summary>
        public void Log(Vector3 a, Vector3 b, float radiusA, float radiusB, int sides, Color32 color, float shift = 0f, float point = 0f,
            Color32? cut = null)
        {
            Vector3 along = (b - a).normalized;
            Vector3 x = Vector3.Cross(Mathf.Abs(along.y) > 0.9f ? Vector3.right : Vector3.up, along).normalized;
            Vector3 y = Vector3.Cross(along, x);
            float length = Vector3.Distance(a, b), around = Mathf.PI * (radiusA + radiusB);
            int first = _vertices.Count;
            for (int i = 0; i <= sides; i++)
            {
                float t = (float)i / sides, angle = t * Mathf.PI * 2f;
                Vector3 n = x * Mathf.Cos(angle) + y * Mathf.Sin(angle);
                Vertex(a + n * radiusA, n, new Vector2(shift + t * around, shift), color);
                Vertex(b + n * radiusB, n, new Vector2(shift + t * around, shift + length), color);
            }

            for (int i = 0; i < sides; i++)
            {
                int v = first + i * 2;
                Triangle(v, v + 3, v + 1);
                Triangle(v, v + 2, v + 3);
            }

            Color32 end = cut ?? color;
            Cap(b, along, x, y, radiusB, sides, end, point);
            Cap(a, -along, y, x, radiusA, sides, end, 0f);
        }

        private void Cap(Vector3 centre, Vector3 n, Vector3 x, Vector3 y, float radius, int sides, Color32 color, float point)
        {
            Vector3 tip = centre + n * point;
            for (int i = 0; i < sides; i++)
            {
                float a0 = i * Mathf.PI * 2f / sides, a1 = (i + 1) * Mathf.PI * 2f / sides;
                Vector3 p0 = centre + (x * Mathf.Cos(a0) + y * Mathf.Sin(a0)) * radius;
                Vector3 p1 = centre + (x * Mathf.Cos(a1) + y * Mathf.Sin(a1)) * radius;
                Vector3 normal = Vector3.Cross(p1 - p0, tip - p0).normalized;
                if (normal.sqrMagnitude < 0.5f)
                {
                    normal = n;
                }

                int v = Vertex(p0, normal, new Vector2(p0.x + p0.z, p0.y), color);
                Vertex(p1, normal, new Vector2(p1.x + p1.z, p1.y), color);
                Vertex(tip, normal, new Vector2(tip.x + tip.z, tip.y), color);
                Triangle(v, v + 1, v + 2);
            }
        }

        /// <summary>A shape turned round the Y axis at <paramref name="foot"/>: x = radius, y = height of each ring, upwards.</summary>
        public void Lathe(Vector3 foot, IReadOnlyList<Vector2> profile, int sides, Color32 color)
        {
            float up = 0f;
            int first = _vertices.Count;
            for (int k = 0; k < profile.Count; k++)
            {
                Vector2 before = profile[Mathf.Max(0, k - 1)], after = profile[Mathf.Min(profile.Count - 1, k + 1)];
                Vector2 way = (after - before).normalized;
                up += k > 0 ? Vector2.Distance(profile[k], profile[k - 1]) : 0f;
                for (int i = 0; i <= sides; i++)
                {
                    float t = (float)i / sides, angle = t * Mathf.PI * 2f;
                    var ring = new Vector3(Mathf.Cos(angle), 0f, Mathf.Sin(angle));
                    Vertex(foot + ring * profile[k].x + Vector3.up * profile[k].y, ring * way.y + Vector3.up * -way.x,
                        new Vector2(t * Mathf.PI * 2f * Mathf.Max(0.2f, profile[k].x), up), color);
                }
            }

            for (int k = 0; k + 1 < profile.Count; k++)
            {
                for (int i = 0; i < sides; i++)
                {
                    int v = first + k * (sides + 1) + i, w = v + sides + 1;
                    Triangle(v, w, w + 1);
                    Triangle(v, w + 1, v + 1);
                }
            }
        }

        /// <summary>
        /// A curved surface of (nu × nv) cells: <paramref name="surface"/> gives each point for u and v from
        /// 0 to 1. Its front is the side the cross product of the V and U directions points to, or the other
        /// one with <paramref name="flip"/>. Normals follow the shape.
        /// </summary>
        public void Surface(int nu, int nv, Func<float, float, Vector3> surface, Func<float, float, Color32> color, bool flip = false,
            Vector2 uvShift = default)
        {
            var points = new Vector3[nu + 1, nv + 1];
            for (int i = 0; i <= nu; i++)
            {
                for (int j = 0; j <= nv; j++)
                {
                    points[i, j] = surface((float)i / nu, (float)j / nv);
                }
            }

            int first = _vertices.Count;
            float along = 0f;
            for (int i = 0; i <= nu; i++)
            {
                along += i > 0 ? Vector3.Distance(points[i, nv / 2], points[i - 1, nv / 2]) : 0f;
                float down = 0f;
                for (int j = 0; j <= nv; j++)
                {
                    down += j > 0 ? Vector3.Distance(points[i, j], points[i, j - 1]) : 0f;
                    Vector3 du = points[Mathf.Min(nu, i + 1), j] - points[Mathf.Max(0, i - 1), j];
                    Vector3 dv = points[i, Mathf.Min(nv, j + 1)] - points[i, Mathf.Max(0, j - 1)];
                    Vector3 n = Vector3.Cross(dv, du).normalized;
                    if (n == Vector3.zero)
                    {
                        // Drawn together into a point, such as the top of a stone: as next to it.
                        int beside = j == 0 ? 1 : nv - 1;
                        n = Vector3.Cross(dv, points[Mathf.Min(nu, i + 1), beside] - points[Mathf.Max(0, i - 1), beside]).normalized;
                    }

                    Vertex(points[i, j], flip ? -n : n, uvShift + new Vector2(along, down), color((float)i / nu, (float)j / nv));
                }
            }

            for (int i = 0; i < nu; i++)
            {
                for (int j = 0; j < nv; j++)
                {
                    int a = first + i * (nv + 1) + j, b = a + nv + 1;
                    if (flip)
                    {
                        Triangle(a, b, b + 1);
                        Triangle(a, b + 1, a + 1);
                    }
                    else
                    {
                        Triangle(a, b + 1, b);
                        Triangle(a, a + 1, b + 1);
                    }
                }
            }
        }

        /// <summary>A weathered stone: a ball pushed in and out by noise.</summary>
        public void Stone(Vector3 centre, Vector3 size, float seed, Color32 color, int rings = 7, float rough = 0.55f)
        {
            int sides = rings * 2;
            Vector3 Point(float u, float v)
            {
                float a = u * Mathf.PI * 2f, b = v * Mathf.PI;
                var d = new Vector3(Mathf.Cos(a) * Mathf.Sin(b), Mathf.Cos(b), Mathf.Sin(a) * Mathf.Sin(b));
                float n = Mathf.PerlinNoise(seed + d.x * 1.3f + 7f, seed * 0.7f + d.y * 1.3f + d.z * 0.9f + 7f) - 0.5f;
                float facet = Mathf.Abs(Mathf.PerlinNoise(seed + d.z * 2.7f + 31f, d.x * 2.7f + d.y * 2.1f + 31f) - 0.5f);
                return centre + Vector3.Scale(d * (1f + rough * (n * 1.4f - facet)), size);
            }

            Surface(sides, rings, Point, (_, __) => color, flip: true);
        }

        /// <summary>Adds the shape alone to a mesh that things bump into.</summary>
        public void CopyTo(MeshBuilder solid)
        {
            for (int i = 0; i < _triangles.Count; i += 3)
            {
                Vector3 a = _vertices[_triangles[i]], b = _vertices[_triangles[i + 1]], c = _vertices[_triangles[i + 2]];
                solid.Triangle(a, b, c, Vector3.Cross(b - a, c - a).normalized);
            }
        }

        public Mesh ToMesh(string name)
        {
            var mesh = new Mesh { name = name, hideFlags = HideFlags.DontSave };
            if (_vertices.Count > 65000)
            {
                mesh.indexFormat = IndexFormat.UInt32;
            }

            mesh.SetVertices(_vertices);
            mesh.SetNormals(_normals);
            mesh.SetUVs(0, _uvs);
            mesh.SetColors(_colors);
            mesh.SetTriangles(_triangles, 0);
            mesh.RecalculateBounds();
            return mesh;
        }

        /// <summary>The shape alone, for a collider.</summary>
        public Mesh ToCollisionMesh(string name)
        {
            var mesh = new Mesh { name = name, hideFlags = HideFlags.DontSave, indexFormat = IndexFormat.UInt32 };
            mesh.SetVertices(_vertices);
            mesh.SetTriangles(_triangles, 0);
            mesh.RecalculateBounds();
            return mesh;
        }
    }
}
