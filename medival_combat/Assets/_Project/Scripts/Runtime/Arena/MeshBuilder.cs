using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

namespace MedievalCombat.Arena
{
    /// <summary>
    /// Accumulates triangles for one procedural mesh: quads that face a requested direction,
    /// boxes, cylinders and cones, prisms and flat arch panels.
    ///
    /// UVs are in metres everywhere, so a tiling texture keeps one scale across the whole
    /// colosseum: a quad's UVs run along its edges from its first corner, a cylinder's around its
    /// circumference and up its side, and a triangle's (and an arch panel's) are a planar
    /// projection along its normal. The mesh gets tangents, so normal maps work.
    /// </summary>
    public sealed class MeshBuilder
    {
        private readonly List<Vector3> _vertices = new List<Vector3>();
        private readonly List<Vector3> _normals = new List<Vector3>();
        private readonly List<Vector2> _uvs = new List<Vector2>();
        private readonly List<int> _triangles = new List<int>();
        private readonly List<Color32> _colors = new List<Color32>();
        private Color32 _tone = new Color32(128, 128, 128, 255);
        private Vector2 _shift;
        private Color _tint = Color.white;

        /// <summary>Gives each piece (box, cylinder, ...) its own tone; the mesh then has vertex colours, tint / 2.</summary>
        public System.Random Vary { get; set; }
        /// <summary>How far a piece's tone may be from neutral.</summary>
        public float Spread { get; set; } = 0.14f;
        /// <summary>Boxes run the texture's V along their longest side, as the grain runs in a beam.</summary>
        public bool GrainAlong { get; set; }
        /// <summary>Colours the pieces that follow, on top of their own tone (needs <see cref="Vary"/>): a dyed cloth, a red marble.</summary>
        public Color Tint
        {
            get => _tint;
            set
            {
                _tint = value;
                NewPiece(); // loose quads take the tone of the piece before them
            }
        }

        /// <summary>Darkens all of it: things in rooms, where the light of the sky does not get to but the renderer thinks it does.</summary>
        public float Dim { get; set; } = 1f;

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
            Paint(4);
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

        /// <summary>A flat quad (or, with two corners in one place, a triangle) with a UV of its own at each corner.</summary>
        public void Slab(Vector3 a, Vector3 b, Vector3 c, Vector3 d, Vector3 normal, Vector2 uvA, Vector2 uvB, Vector2 uvC, Vector2 uvD)
        {
            int i = _uvs.Count;
            Quad(a, b, c, d, normal, normal, normal, normal, normal, uvA, uvC);
            _uvs[i + 1] = uvB;
            _uvs[i + 3] = uvD;
        }

        /// <summary>
        /// A flat triangle. Its UVs are a planar projection in metres whose axes depend only on the
        /// normal (U horizontal to the viewer's right, V up the face; X and Z on a level face), so
        /// triangles sharing a plane, like an arch head's fan or a cylinder's caps, tile without seams.
        /// </summary>
        public void Triangle(Vector3 a, Vector3 b, Vector3 c, Vector3 normal)
        {
            int i = _vertices.Count;
            _vertices.Add(a); _vertices.Add(b); _vertices.Add(c);
            _normals.Add(normal); _normals.Add(normal); _normals.Add(normal);
            _uvs.Add(PlanarUv(a, normal)); _uvs.Add(PlanarUv(b, normal)); _uvs.Add(PlanarUv(c, normal));
            Paint(3);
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
            NewPiece();
            int along = !GrainAlong ? -1 : size.x >= size.y && size.x >= size.z ? 0 : size.y >= size.z ? 1 : 2;
            Side(P(1, -1, 1), P(1, -1, -1), P(1, 1, -1), P(1, 1, 1), X, along == 2);
            Side(P(-1, -1, -1), P(-1, -1, 1), P(-1, 1, 1), P(-1, 1, -1), -X, along == 2);
            Side(P(-1, 1, -1), P(-1, 1, 1), P(1, 1, 1), P(1, 1, -1), Y, along == 2);
            Side(P(-1, -1, -1), P(1, -1, -1), P(1, -1, 1), P(-1, -1, 1), -Y, along == 0);
            Side(P(-1, -1, 1), P(1, -1, 1), P(1, 1, 1), P(-1, 1, 1), Z, along == 0);
            Side(P(1, -1, -1), P(-1, -1, -1), P(-1, 1, -1), P(1, 1, -1), -Z, along == 0);
        }

        /// <summary>One side of a box; with <paramref name="turned"/> the texture's V runs along a-b.</summary>
        private void Side(Vector3 a, Vector3 b, Vector3 c, Vector3 d, Vector3 normal, bool turned)
        {
            int i = _uvs.Count;
            Quad(a, b, c, d, normal);
            float w = Vector3.Distance(a, b), h = Vector3.Distance(b, c);
            _uvs[i] = _shift;
            _uvs[i + 1] = _shift + (turned ? new Vector2(0f, w) : new Vector2(w, 0f));
            _uvs[i + 2] = _shift + (turned ? new Vector2(h, w) : new Vector2(w, h));
            _uvs[i + 3] = _shift + (turned ? new Vector2(h, 0f) : new Vector2(0f, h));
        }

        /// <summary>Adds all of this to <paramref name="other"/>, so one mesh holds both.</summary>
        internal void CopyTo(TownMesh other)
        {
            var white = new Color32(128, 128, 128, 255);
            int first = other.VertexCount;
            for (int i = 0; i < _vertices.Count; i++)
            {
                other.Vertex(_vertices[i], _normals[i], _uvs[i], _colors.Count == _vertices.Count ? _colors[i] : white);
            }

            for (int i = 0; i < _triangles.Count; i += 3)
            {
                other.Triangle(first + _triangles[i], first + _triangles[i + 1], first + _triangles[i + 2]);
            }
        }

        /// <summary>Boxes, cylinders and the like start a piece of their own; call this before loose quads that make up one.</summary>
        internal void NewPiece()
        {
            if (Vary == null)
            {
                return;
            }

            float level = Dim * (1f + ((float)Vary.NextDouble() * 2f - 1f) * Spread), warm = ((float)Vary.NextDouble() - 0.5f) * 0.08f;
            _tone = new Color32((byte)Mathf.Min(255f, 127f * level * (1f + warm) * Tint.r), (byte)Mathf.Min(255f, 127f * level * Tint.g),
                (byte)Mathf.Min(255f, 127f * level * (1f - warm) * Tint.b), 255);
            _shift = GrainAlong ? new Vector2((float)Vary.NextDouble() * 7f, (float)Vary.NextDouble() * 7f) : Vector2.zero;
        }

        /// <summary>
        /// A block with any eight corners, 0-3 round one end and 4-7 behind them round the other (a wedge
        /// of an arch, a leaning slab), flat-shaded.
        /// </summary>
        public void Block(params Vector3[] c)
        {
            NewPiece();
            Vector3 middle = Vector3.zero;
            foreach (Vector3 corner in c)
            {
                middle += corner * 0.125f;
            }

            void Face(int a, int b, int d, int e)
            {
                Vector3 n = Vector3.Cross(c[b] - c[a], c[d] - c[a]).normalized;
                if (Vector3.Dot(n, (c[a] + c[b] + c[d] + c[e]) * 0.25f - middle) < 0f) n = -n;
                Quad(c[a], c[b], c[d], c[e], n);
            }

            Face(0, 1, 2, 3);
            Face(4, 5, 6, 7);
            Face(0, 1, 5, 4);
            Face(1, 2, 6, 5);
            Face(2, 3, 7, 6);
            Face(3, 0, 4, 7);
        }

        /// <summary>
        /// Turned on a lathe: the profile (radius, height) goes round an upright axis through
        /// <paramref name="foot"/>, smooth but for corners sharper than about 50°. With <paramref name="flutes"/>
        /// every other upright edge is cut in, as a column's are (then segments is twice their number).
        /// </summary>
        public void Lathe(Vector3 foot, Vector2[] profile, int segments, bool flutes = false)
        {
            NewPiece();
            float mean = 0f;
            foreach (Vector2 p in profile)
            {
                mean += p.x / profile.Length;
            }

            var ways = new Vector3[segments + 1];
            for (int i = 0; i <= segments; i++)
            {
                float a = i * Mathf.PI * 2f / segments;
                ways[i] = new Vector3(Mathf.Cos(a), 0f, Mathf.Sin(a));
            }

            Vector2 Out(int k) // outward in the profile's plane, of the piece from k to k + 1
            {
                Vector2 along = profile[k + 1] - profile[k];
                return new Vector2(along.y, -along.x).normalized;
            }

            float v = 0f;
            for (int k = 0; k < profile.Length - 1; k++)
            {
                Vector2 low = profile[k], high = profile[k + 1], n = Out(k);
                float length = Vector2.Distance(low, high);
                if (length < 1e-4f)
                {
                    continue;
                }

                Vector2 below = k > 0 ? Out(k - 1) : n, above = k < profile.Length - 2 ? Out(k + 1) : n;
                Vector2 n0 = Vector2.Dot(below, n) > 0.64f ? (below + n).normalized : n, n1 = Vector2.Dot(above, n) > 0.64f ? (above + n).normalized : n;
                for (int i = 0; i < segments; i++)
                {
                    float cut0 = flutes && i % 2 == 1 ? 0.93f : 1f, cut1 = flutes && i % 2 == 0 ? 0.93f : 1f;
                    Vector3 w0 = ways[i], w1 = ways[i + 1], mid = (w0 + w1).normalized;
                    Vector3 a = foot + w0 * (low.x * cut0) + Vector3.up * low.y, b = foot + w1 * (low.x * cut1) + Vector3.up * low.y;
                    Vector3 c = foot + w1 * (high.x * cut1) + Vector3.up * high.y, d = foot + w0 * (high.x * cut0) + Vector3.up * high.y;
                    Vector3 facing = mid * n.x + Vector3.up * n.y;
                    float u0 = Mathf.PI * 2f * mean * i / segments, u1 = Mathf.PI * 2f * mean * (i + 1) / segments;
                    if (flutes)
                    {
                        Vector3 flat = Vector3.Cross(b - a, d - a).normalized;
                        flat = Vector3.Dot(flat, facing) < 0f ? -flat : flat;
                        Quad(a, b, c, d, flat, flat, flat, flat, flat, new Vector2(u0, v), new Vector2(u1, v + length));
                        continue;
                    }

                    Quad(a, b, c, d, w0 * n0.x + Vector3.up * n0.y, w1 * n0.x + Vector3.up * n0.y, w1 * n1.x + Vector3.up * n1.y, w0 * n1.x + Vector3.up * n1.y,
                        facing, new Vector2(u0, v), new Vector2(u1, v + length));
                }

                v += length;
            }
        }

        /// <summary>
        /// A bent sheet (hanging cloth, a sail, a vault) through (columns + 1) × (rows + 1) points, smooth,
        /// its front towards <paramref name="facing"/>.
        /// </summary>
        public void Sheet(int columns, int rows, System.Func<int, int, Vector3> at, Vector3 facing)
        {
            NewPiece();
            int wide = columns + 1;
            var points = new Vector3[wide * (rows + 1)];
            var normals = new Vector3[points.Length];
            for (int r = 0; r <= rows; r++)
            {
                for (int c = 0; c <= columns; c++)
                {
                    points[r * wide + c] = at(c, r);
                }
            }

            Vector3 total = Vector3.zero;
            for (int r = 0; r < rows; r++)
            {
                for (int c = 0; c < columns; c++)
                {
                    int i = r * wide + c;
                    Vector3 n = Vector3.Cross(points[i + wide + 1] - points[i], points[i + wide] - points[i + 1]);
                    normals[i] += n;
                    normals[i + 1] += n;
                    normals[i + wide] += n;
                    normals[i + wide + 1] += n;
                    total += n;
                }
            }

            float side = Vector3.Dot(total, facing) < 0f ? -1f : 1f;
            float width = 0f, height = 0f;
            for (int c = 0; c < columns; c++) width += Vector3.Distance(points[c], points[c + 1]);
            for (int r = 0; r < rows; r++) height += Vector3.Distance(points[r * wide], points[(r + 1) * wide]);
            for (int r = 0; r < rows; r++)
            {
                for (int c = 0; c < columns; c++)
                {
                    int i = r * wide + c;
                    Vector3 front = Vector3.Cross(points[i + wide + 1] - points[i], points[i + wide] - points[i + 1]) * side;
                    Quad(points[i], points[i + 1], points[i + wide + 1], points[i + wide], (normals[i] * side).normalized, (normals[i + 1] * side).normalized,
                        (normals[i + wide + 1] * side).normalized, (normals[i + wide] * side).normalized, front,
                        new Vector2(width * c / columns, height * r / rows), new Vector2(width * (c + 1) / columns, height * (r + 1) / rows));
                }
            }
        }

        private void Paint(int vertices)
        {
            for (int k = 0; Vary != null && k < vertices; k++)
            {
                _colors.Add(_tone);
            }
        }

        public void Box(Vector3 center, Vector3 size) => Box(center, size, Quaternion.identity);

        /// <summary>Box between two corners (world-axis aligned).</summary>
        public void BoxBetween(Vector3 min, Vector3 max) => Box((min + max) * 0.5f, max - min);

        /// <summary>A frustum (cylinder when the radii match, cone when the top radius is 0) along <paramref name="axis"/>.</summary>
        public void Cylinder(Vector3 baseCenter, Vector3 axis, float radiusBottom, float radiusTop, float height, int segments, bool caps = true)
        {
            NewPiece();
            axis.Normalize();
            Vector3 side = Vector3.Cross(axis, Mathf.Abs(axis.y) > 0.9f ? Vector3.right : Vector3.up).normalized;
            Vector3 side2 = Vector3.Cross(axis, side);
            Vector3 top = baseCenter + axis * height;
            float slope = (radiusBottom - radiusTop) / Mathf.Max(0.0001f, height);
            // UVs in metres: U round the mean circumference, V up the slanted side.
            float uStep = Mathf.PI * (radiusBottom + radiusTop) / segments;
            float slant = Mathf.Sqrt(height * height + (radiusBottom - radiusTop) * (radiusBottom - radiusTop));
            for (int i = 0; i < segments; i++)
            {
                float a0 = i * Mathf.PI * 2f / segments, a1 = (i + 1) * Mathf.PI * 2f / segments;
                Vector3 d0 = side * Mathf.Cos(a0) + side2 * Mathf.Sin(a0);
                Vector3 d1 = side * Mathf.Cos(a1) + side2 * Mathf.Sin(a1);
                Vector3 n0 = (d0 + axis * slope).normalized, n1 = (d1 + axis * slope).normalized;
                Vector3 b0 = baseCenter + d0 * radiusBottom, b1 = baseCenter + d1 * radiusBottom;
                Vector3 t0 = top + d0 * radiusTop, t1 = top + d1 * radiusTop;
                Vector3 mid = (d0 + d1).normalized;
                Quad(b0, b1, t1, t0, n0, n1, n1, n0, mid, new Vector2(i * uStep, 0f), new Vector2((i + 1) * uStep, slant));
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
            NewPiece();
            // Always up from a level base, whichever way right and forward turn: a gable must not hang down into its wall.
            Vector3 up = Vector3.Cross(forward, right).normalized;
            if (up.y < 0f) up = -up;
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
            NewPiece();
            Vector3 up = Vector3.Cross(normal, right).normalized;
            if (Vector3.Dot(up, Vector3.up) < 0f) up = -up;
            float r = width * 0.5f;
            float spring = Mathf.Max(0f, height - r);
            Vector3 bl = bottomCenter - right * r, br = bottomCenter + right * r;
            // The panel takes the same planar UVs as the head's triangles, so there is no seam
            // at the spring line (right is horizontal and up vertical, so it stays a UV rectangle).
            Vector3 tr = br + up * spring;
            Quad(bl, br, tr, bl + up * spring, normal, normal, normal, normal, normal, PlanarUv(bl, normal), PlanarUv(tr, normal));
            Vector3 c = bottomCenter + up * spring;
            for (int i = 0; i < segments; i++)
            {
                float a0 = Mathf.PI * i / segments, a1 = Mathf.PI * (i + 1) / segments;
                Triangle(c, c + (right * Mathf.Cos(a0) + up * Mathf.Sin(a0)) * r, c + (right * Mathf.Cos(a1) + up * Mathf.Sin(a1)) * r, normal);
            }
        }

        /// <summary>A four-sided pyramid (spire or hipped roof cap) standing on <paramref name="baseCenter"/>.</summary>
        public void Pyramid(Vector3 baseCenter, float width, float depth, float height, Quaternion rotation)
        {
            NewPiece();
            float hw = width * 0.5f, hd = depth * 0.5f;
            Vector3 X = rotation * Vector3.right, Y = rotation * Vector3.up, Z = rotation * Vector3.forward;
            Vector3 c0 = baseCenter - X * hw - Z * hd;
            Vector3 c1 = baseCenter + X * hw - Z * hd;
            Vector3 c2 = baseCenter + X * hw + Z * hd;
            Vector3 c3 = baseCenter - X * hw + Z * hd;
            Vector3 apex = baseCenter + Y * height;

            void Side(Vector3 a, Vector3 b, Vector3 outward)
            {
                Vector3 n = Vector3.Cross(b - a, apex - a).normalized;
                if (Vector3.Dot(n, outward) < 0f) n = -n;
                Triangle(a, b, apex, n);
            }

            Side(c0, c1, -Z + Y * 0.2f);
            Side(c1, c2, X + Y * 0.2f);
            Side(c2, c3, Z + Y * 0.2f);
            Side(c3, c0, -X + Y * 0.2f);
            Quad(c0, c3, c2, c1, -Y);
        }

        /// <summary>
        /// A smooth ellipsoid (tree crown, bush, animal body) with metre UVs around its equator and
        /// up its meridian.
        /// </summary>
        public void Ellipsoid(Vector3 center, Vector3 radii, int rings = 5, int slices = 8)
        {
            NewPiece();
            float meanR = (radii.x + radii.z) * 0.5f;
            float uCircum = 2f * Mathf.PI * meanR;
            float vArc = Mathf.PI * (radii.y + meanR) * 0.5f;
            for (int r = 0; r < rings; r++)
            {
                float phi0 = -Mathf.PI * 0.5f + Mathf.PI * r / rings;
                float phi1 = -Mathf.PI * 0.5f + Mathf.PI * (r + 1) / rings;
                float cp0 = Mathf.Cos(phi0), sp0 = Mathf.Sin(phi0);
                float cp1 = Mathf.Cos(phi1), sp1 = Mathf.Sin(phi1);
                float v0 = vArc * r / rings, v1 = vArc * (r + 1) / rings;
                for (int s = 0; s < slices; s++)
                {
                    float t0 = Mathf.PI * 2f * s / slices;
                    float t1 = Mathf.PI * 2f * (s + 1) / slices;
                    float u0 = uCircum * s / slices, u1 = uCircum * (s + 1) / slices;
                    Vector3 Dir(float cp, float sp, float t) => new Vector3(cp * Mathf.Cos(t), sp, cp * Mathf.Sin(t));
                    Vector3 Pt(Vector3 d) => center + new Vector3(d.x * radii.x, d.y * radii.y, d.z * radii.z);
                    Vector3 Nrm(Vector3 d) => new Vector3(d.x / Mathf.Max(0.01f, radii.x), d.y / Mathf.Max(0.01f, radii.y), d.z / Mathf.Max(0.01f, radii.z)).normalized;

                    Vector3 d00 = Dir(cp0, sp0, t0), d10 = Dir(cp0, sp0, t1);
                    Vector3 d11 = Dir(cp1, sp1, t1), d01 = Dir(cp1, sp1, t0);
                    Vector3 mid = (d00 + d10 + d11 + d01).normalized;
                    Quad(Pt(d00), Pt(d10), Pt(d11), Pt(d01), Nrm(d00), Nrm(d10), Nrm(d11), Nrm(d01),
                        mid, new Vector2(u0, v0), new Vector2(u1, v1));
                }
            }
        }

        /// <summary>A modelled shape as it is; the texture is projected on it along <paramref name="across"/> and up.</summary>
        internal void Shape(Vector3[] points, Vector3[] normals, int[] corners, Vector3 across)
        {
            NewPiece();
            int first = _vertices.Count;
            for (int i = 0; i < points.Length; i++)
            {
                _vertices.Add(points[i]);
                _normals.Add(normals[i]);
                _uvs.Add(_shift + new Vector2(Vector3.Dot(points[i], across), points[i].y));
            }

            Paint(points.Length);
            for (int i = 0; i < corners.Length; i += 3)
            {
                Add(first + corners[i], first + corners[i + 1], first + corners[i + 2]);
            }
        }

        /// <param name="tangents">Leave on for anything rendered; a collision mesh needs none.</param>
        public Mesh ToMesh(string name, bool tangents = true)
        {
            var mesh = new Mesh { name = name, indexFormat = _vertices.Count > 65000 ? IndexFormat.UInt32 : IndexFormat.UInt16 };
            mesh.SetVertices(_vertices);
            mesh.SetNormals(_normals);
            mesh.SetUVs(0, _uvs);
            if (_colors.Count == _vertices.Count)
            {
                mesh.SetColors(_colors);
            }

            mesh.SetTriangles(_triangles, 0);
            mesh.RecalculateBounds();
            if (tangents)
            {
                mesh.RecalculateTangents();
            }

            return mesh;
        }

        /// <summary>
        /// Planar UV (metres) of <paramref name="p"/> on a face with <paramref name="normal"/>: U is
        /// horizontal, to the right of someone looking at the face, and V runs up the face. A level
        /// face uses X and Z.
        /// </summary>
        private static Vector2 PlanarUv(Vector3 p, Vector3 normal)
        {
            Vector3 n = normal.normalized;
            Vector3 u = Vector3.Cross(n, Vector3.up);
            if (u.sqrMagnitude < 1e-6f)
            {
                return new Vector2(p.x, p.z);
            }

            u.Normalize();
            Vector3 v = Vector3.Cross(u, n);
            return new Vector2(Vector3.Dot(p, u), Vector3.Dot(p, v));
        }

        private void Add(int a, int b, int c)
        {
            _triangles.Add(a); _triangles.Add(b); _triangles.Add(c);
        }
    }
}
