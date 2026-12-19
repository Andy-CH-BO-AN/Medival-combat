using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

namespace MedievalCombat.Arena
{
    /// <summary>
    /// Accumulates triangles for one procedural mesh: quads that face a requested direction,
    /// boxes, cylinders and cones, prisms and flat arch panels.
    /// </summary>
    public sealed class MeshBuilder
    {
        private readonly List<Vector3> _vertices = new List<Vector3>();
        private readonly List<Vector3> _normals = new List<Vector3>();
        private readonly List<Vector2> _uvs = new List<Vector2>();
        private readonly List<int> _triangles = new List<int>();

        public int VertexCount => _vertices.Count;
        public int TriangleCount => _triangles.Count / 3;

        /// <summary>A quad a-b-c-d (in order round its edge), wound so it faces <paramref name="facing"/>.</summary>
        public void Quad(Vector3 a, Vector3 b, Vector3 c, Vector3 d, Vector3 na, Vector3 nb, Vector3 nc, Vector3 nd,
            Vector3 facing, Vector2 uvMin, Vector2 uvMax)
        {
            int i = _vertices.Count;
            _vertices.Add(a); _vertices.Add(b); _vertices.Add(c); _vertices.Add(d);
            _normals.Add(na); _normals.Add(nb); _normals.Add(nc); _normals.Add(nd);
            _uvs.Add(uvMin); _uvs.Add(new Vector2(uvMax.x, uvMin.y)); _uvs.Add(uvMax); _uvs.Add(new Vector2(uvMin.x, uvMax.y));
            // Unity's front face: cross(b - a, c - a) points at the viewer.
            if (Vector3.Dot(Vector3.Cross(b - a, c - a), facing) >= 0f)
            {
                Add(i, i + 1, i + 2); Add(i, i + 2, i + 3);
            }
            else
            {
                Add(i, i + 2, i + 1); Add(i, i + 3, i + 2);
            }
        }

        /// <summary>A flat quad with one normal.</summary>
        public void Quad(Vector3 a, Vector3 b, Vector3 c, Vector3 d, Vector3 normal)
        {
            float w = Vector3.Distance(a, b), h = Vector3.Distance(b, c);
            Quad(a, b, c, d, normal, normal, normal, normal, normal, Vector2.zero, new Vector2(w, h));
        }

        public void Triangle(Vector3 a, Vector3 b, Vector3 c, Vector3 normal)
        {
            int i = _vertices.Count;
            _vertices.Add(a); _vertices.Add(b); _vertices.Add(c);
            _normals.Add(normal); _normals.Add(normal); _normals.Add(normal);
            _uvs.Add(Vector2.zero); _uvs.Add(Vector2.right); _uvs.Add(Vector2.up);
            if (Vector3.Dot(Vector3.Cross(b - a, c - a), normal) >= 0f)
            {
                Add(i, i + 1, i + 2);
            }
            else
            {
                Add(i, i + 2, i + 1);
            }
        }

        /// <summary>An axis-aligned (in <paramref name="rotation"/>) box.</summary>
        public void Box(Vector3 center, Vector3 size, Quaternion rotation)
        {
            Vector3 h = size * 0.5f;
            Vector3 X = rotation * Vector3.right, Y = rotation * Vector3.up, Z = rotation * Vector3.forward;
            Vector3 P(float sx, float sy, float sz) => center + X * (sx * h.x) + Y * (sy * h.y) + Z * (sz * h.z);
            Quad(P(1, -1, -1), P(1, 1, -1), P(1, 1, 1), P(1, -1, 1), X);
            Quad(P(-1, -1, -1), P(-1, -1, 1), P(-1, 1, 1), P(-1, 1, -1), -X);
            Quad(P(-1, 1, -1), P(-1, 1, 1), P(1, 1, 1), P(1, 1, -1), Y);
            Quad(P(-1, -1, -1), P(1, -1, -1), P(1, -1, 1), P(-1, -1, 1), -Y);
            Quad(P(-1, -1, 1), P(1, -1, 1), P(1, 1, 1), P(-1, 1, 1), Z);
            Quad(P(-1, -1, -1), P(-1, 1, -1), P(1, 1, -1), P(1, -1, -1), -Z);
        }

        public void Box(Vector3 center, Vector3 size) => Box(center, size, Quaternion.identity);

        /// <summary>Box between two corners (world-axis aligned).</summary>
        public void BoxBetween(Vector3 min, Vector3 max) => Box((min + max) * 0.5f, max - min);

        /// <summary>A frustum (cylinder when the radii match, cone when the top radius is 0) along <paramref name="axis"/>.</summary>
        public void Cylinder(Vector3 baseCenter, Vector3 axis, float radiusBottom, float radiusTop, float height, int segments, bool caps = true)
        {
            axis.Normalize();
            Vector3 side = Vector3.Cross(axis, Mathf.Abs(axis.y) > 0.9f ? Vector3.right : Vector3.up).normalized;
            Vector3 side2 = Vector3.Cross(axis, side);
            Vector3 top = baseCenter + axis * height;
            float slope = (radiusBottom - radiusTop) / Mathf.Max(0.0001f, height);
            for (int i = 0; i < segments; i++)
            {
                float a0 = i * Mathf.PI * 2f / segments, a1 = (i + 1) * Mathf.PI * 2f / segments;
                Vector3 d0 = side * Mathf.Cos(a0) + side2 * Mathf.Sin(a0);
                Vector3 d1 = side * Mathf.Cos(a1) + side2 * Mathf.Sin(a1);
                Vector3 n0 = (d0 + axis * slope).normalized, n1 = (d1 + axis * slope).normalized;
                Vector3 b0 = baseCenter + d0 * radiusBottom, b1 = baseCenter + d1 * radiusBottom;
                Vector3 t0 = top + d0 * radiusTop, t1 = top + d1 * radiusTop;
                Vector3 mid = (d0 + d1).normalized;
                Quad(b0, b1, t1, t0, n0, n1, n1, n0, mid, new Vector2(i / (float)segments, 0f), new Vector2((i + 1) / (float)segments, 1f));
                if (caps)
                {
                    Triangle(baseCenter, b1, b0, -axis);
                    if (radiusTop > 0f)
                    {
                        Triangle(top, t0, t1, axis);
                    }
                }
            }
        }

        /// <summary>
        /// A triangular prism (pediment or gable): base from -halfWidth to +halfWidth along
        /// <paramref name="right"/>, apex <paramref name="height"/> up, extruded along <paramref name="forward"/>.
        /// </summary>
        public void Prism(Vector3 baseCenter, Vector3 right, Vector3 forward, float halfWidth, float height, float depth)
        {
            Vector3 up = Vector3.Cross(forward, right).normalized;
            Vector3 l = baseCenter - right * halfWidth, r = baseCenter + right * halfWidth, t = baseCenter + up * height;
            Vector3 f = forward.normalized * depth;
            Triangle(l, r, t, -forward);
            Triangle(l + f, r + f, t + f, forward);
            Vector3 leftSlope = Vector3.Cross(t - l, forward).normalized;
            if (Vector3.Dot(leftSlope, -right) < 0f) leftSlope = -leftSlope;
            Vector3 rightSlope = Vector3.Cross(forward, t - r).normalized;
            if (Vector3.Dot(rightSlope, right) < 0f) rightSlope = -rightSlope;
            Quad(l, t, t + f, l + f, leftSlope);
            Quad(r, r + f, t + f, t, rightSlope);
            Quad(l, l + f, r + f, r, -up);
        }

        /// <summary>
        /// A flat round-headed arch panel: a rectangle topped by a half disc, <paramref name="height"/>
        /// tall overall, standing on <paramref name="bottomCenter"/> and facing <paramref name="normal"/>.
        /// </summary>
        public void Arch(Vector3 bottomCenter, Vector3 right, Vector3 normal, float width, float height, int segments = 10)
        {
            Vector3 up = Vector3.Cross(normal, right).normalized;
            if (Vector3.Dot(up, Vector3.up) < 0f) up = -up;
            float r = width * 0.5f;
            float spring = Mathf.Max(0f, height - r);
            Vector3 bl = bottomCenter - right * r, br = bottomCenter + right * r;
            Quad(bl, br, br + up * spring, bl + up * spring, normal);
            Vector3 c = bottomCenter + up * spring;
            for (int i = 0; i < segments; i++)
            {
                float a0 = Mathf.PI * i / segments, a1 = Mathf.PI * (i + 1) / segments;
                Triangle(c, c + (right * Mathf.Cos(a0) + up * Mathf.Sin(a0)) * r, c + (right * Mathf.Cos(a1) + up * Mathf.Sin(a1)) * r, normal);
            }
        }

        public Mesh ToMesh(string name)
        {
            var mesh = new Mesh { name = name, indexFormat = _vertices.Count > 65000 ? IndexFormat.UInt32 : IndexFormat.UInt16 };
            mesh.SetVertices(_vertices);
            mesh.SetNormals(_normals);
            mesh.SetUVs(0, _uvs);
            mesh.SetTriangles(_triangles, 0);
            mesh.RecalculateBounds();
            return mesh;
        }

        private void Add(int a, int b, int c)
        {
            _triangles.Add(a); _triangles.Add(b); _triangles.Add(c);
        }
    }
}
