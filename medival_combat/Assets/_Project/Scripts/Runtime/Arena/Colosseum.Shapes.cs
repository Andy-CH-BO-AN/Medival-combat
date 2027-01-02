using System.Collections.Generic;
using UnityEngine;
using L = MedievalCombat.Arena.ColosseumLayout;

namespace MedievalCombat.Arena
{
    /// <summary>
    /// The masonry the colosseum is put together from: real arches with a depth (wall, reveal, vault and
    /// the wedge stones round them), columns, cornices and coloured marbles.
    /// </summary>
    public sealed partial class Colosseum
    {
        // Marbles the Romans shipped in, as tints of the veined white one.
        private static readonly Color WhiteMarble = new Color(1f, 0.985f, 0.95f);
        private static readonly Color YellowMarble = new Color(0.98f, 0.70f, 0.38f);  // giallo antico
        private static readonly Color PurpleMarble = new Color(0.86f, 0.64f, 0.62f);  // pavonazzetto
        private static readonly Color GreenMarble = new Color(0.50f, 0.62f, 0.50f);   // cipollino
        private static readonly Color Porphyry = new Color(0.42f, 0.17f, 0.18f);

        /// <summary>A place on a wall: <c>At(x, y, out)</c> is x metres along it (towards larger angles), y up, and out behind its face.</summary>
        private readonly struct Bay
        {
            public readonly float Theta;
            public readonly Vector3 Foot, Along, Out;

            public Bay(float theta, float d)
            {
                Theta = theta;
                Foot = L.Point(theta, d);
                Along = L.Tangent(theta);
                Out = L.Normal(theta);
            }

            public Bay(Vector3 foot, Vector3 along, Vector3 outward) => (Theta, Foot, Along, Out) = (0f, foot, along, outward);

            public Vector3 At(float x, float y, float outward) => Foot + Along * x + Vector3.up * y + Out * outward;
            public Quaternion FacingIn => Quaternion.LookRotation(-Out);
            public Quaternion FacingOut => Quaternion.LookRotation(Out);
        }

        /// <summary>The outline of an arch: a doorway up to the spring line, then part of a circle.</summary>
        private readonly struct ArchLine
        {
            public readonly float HalfWidth, Foot, Spring, Rise;
            private readonly float _radius, _half;

            public ArchLine(float width, float foot, float spring, float rise)
            {
                HalfWidth = width * 0.5f;
                Foot = foot;
                Spring = spring;
                Rise = Mathf.Min(rise, HalfWidth);
                _radius = (HalfWidth * HalfWidth + Rise * Rise) / (2f * Rise);
                _half = Mathf.Asin(Mathf.Min(1f, HalfWidth / _radius));
            }

            public float Crown => Spring + Rise;
            /// <summary>Height of the middle of the circle its head is part of.</summary>
            public float Centre => Spring + Rise - _radius;

            /// <summary>How high the opening is, x metres from its middle.</summary>
            public float HeightAt(float x) => Centre + Mathf.Sqrt(Mathf.Max(0f, _radius * _radius - x * x));

            /// <summary>The head of the arch from one side (0) to the other (1), <paramref name="beyond"/> metres outside its line.</summary>
            public Vector2 Head(float t, float beyond = 0f)
            {
                float a = Mathf.Lerp(-_half, _half, t);
                return new Vector2((_radius + beyond) * Mathf.Sin(a), Spring + Rise - _radius + (_radius + beyond) * Mathf.Cos(a));
            }
        }

        /// <summary>The angle <paramref name="metres"/> farther along the curve at offset <paramref name="d"/>.</summary>
        private static float Along(float theta, float metres, float d)
        {
            float Speed(float t) => Vector3.Distance(L.Point(t - 0.005f, d), L.Point(t + 0.005f, d)) * 100f;
            float half = metres * 0.5f / Speed(theta);
            return theta + metres / Speed(theta + half);
        }

        /// <summary>Metres along the curve at offset <paramref name="d"/> from one angle to another (negative backwards).</summary>
        private static float ArcLength(float from, float to, float d)
        {
            const int pieces = 12;
            float total = 0f;
            for (int i = 0; i < pieces; i++)
            {
                total += Vector3.Distance(L.Point(Mathf.Lerp(from, to, i / (float)pieces), d), L.Point(Mathf.Lerp(from, to, (i + 1) / (float)pieces), d));
            }

            return to >= from ? total : -total;
        }

        /// <summary>
        /// A stretch of curved wall from one angle to another with an arch cut out of it round
        /// <paramref name="center"/>. <paramref name="facing"/> is +1 for a face outwards, -1 towards the sand.
        /// </summary>
        private void WallWithArch(MeshBuilder wall, float center, float d, float from, float to, float y0, float y1, ArchLine arch, float facing, int steps = 10)
        {
            float left = ArcLength(center, from, d), right = ArcLength(center, to, d);
            Vector3 P(float x, float y)
            {
                Vector3 p = L.Point(x == left ? from : x == right ? to : Along(center, x, d), d); // at its ends exactly where the next piece begins
                p.y = y;
                return p;
            }

            Vector3 n = L.Normal(center) * facing;
            void Panel(float x0, float low0, float high0, float x1, float low1, float high1)
            {
                if (x1 - x0 < 1e-3f || (high0 - low0 < 1e-3f && high1 - low1 < 1e-3f))
                {
                    return;
                }

                // Two triangles with the wall's own metres for UVs, so the courses run on over the arch.
                Vector3 a = P(x0, low0), b = P(x1, low1), c = P(x1, high1), e = P(x0, high0);
                wall.Slab(a, b, c, e, n, new Vector2(x0, low0), new Vector2(x1, low1), new Vector2(x1, high1), new Vector2(x0, high0));
            }

            Panel(left, y0, y1, -arch.HalfWidth, y0, y1);
            Panel(arch.HalfWidth, y0, y1, right, y0, y1);
            for (int i = 0; i < steps; i++)
            {
                Vector2 h0 = arch.Head(i / (float)steps), h1 = arch.Head((i + 1) / (float)steps);
                Panel(h0.x, h0.y, y1, h1.x, h1.y, y1);
                if (arch.Foot > y0 + 1e-3f)
                {
                    Panel(h0.x, y0, arch.Foot, h1.x, y0, arch.Foot);
                }
            }
        }

        /// <summary>The inside of an arched passage: its two sides and the vault, from one depth to another behind the bay's face.</summary>
        private static void Passage(MeshBuilder lining, Bay bay, ArchLine arch, float from, float to, int steps = 10)
        {
            lining.NewPiece();
            float depth = to - from, side = arch.Spring - arch.Foot, v = 0f;
            foreach (float s in new[] { -1f, 1f })
            {
                float x = s * arch.HalfWidth;
                lining.Quad(bay.At(x, arch.Foot, from), bay.At(x, arch.Foot, to), bay.At(x, arch.Spring, to), bay.At(x, arch.Spring, from),
                    bay.Along * -s, bay.Along * -s, bay.Along * -s, bay.Along * -s, bay.Along * -s, new Vector2(from, arch.Foot), new Vector2(to, arch.Spring));
            }

            var middle = new Vector2(0f, arch.Centre);
            for (int i = 0; i < steps; i++)
            {
                Vector2 a = arch.Head(i / (float)steps), b = arch.Head((i + 1) / (float)steps);
                Vector2 na = (middle - a).normalized, nb = (middle - b).normalized;
                Vector3 n0 = bay.Along * na.x + Vector3.up * na.y, n1 = bay.Along * nb.x + Vector3.up * nb.y;
                float length = Vector2.Distance(a, b);
                lining.Quad(bay.At(a.x, a.y, from), bay.At(a.x, a.y, to), bay.At(b.x, b.y, to), bay.At(b.x, b.y, from), n0, n0, n1, n1, n0 + n1,
                    new Vector2(from, side + v), new Vector2(to, side + v + length));
                v += length;
            }
        }

        /// <summary>
        /// The dressed stones round an arch, standing proud of the wall: a jamb of blocks on each side, an
        /// impost where the arch springs, the wedges of its head and a larger keystone.
        /// </summary>
        private static void ArchStones(MeshBuilder stone, Bay bay, ArchLine arch, float front, float proud, float broad, int wedges, bool jambs = true)
        {
            float face = front - proud, back = front + 0.12f; // out of the wall is towards smaller depths
            for (int i = 0; i < wedges; i++)
            {
                bool key = i == wedges / 2;
                float t0 = i / (float)wedges, t1 = (i + 1) / (float)wedges, wide = broad * (key ? 1.35f : 1f), out0 = face - (key ? proud * 0.6f : 0f);
                Vector2 a = arch.Head(t0), b = arch.Head(t1), c = arch.Head(t1, wide), d = arch.Head(t0, wide);
                stone.Block(bay.At(a.x, a.y, out0), bay.At(b.x, b.y, out0), bay.At(c.x, c.y, out0), bay.At(d.x, d.y, out0),
                    bay.At(a.x, a.y, back), bay.At(b.x, b.y, back), bay.At(c.x, c.y, back), bay.At(d.x, d.y, back));
            }

            if (!jambs)
            {
                return;
            }

            const float impost = 0.16f;
            float tall = arch.Spring - impost - arch.Foot;
            int courses = Mathf.Max(1, Mathf.RoundToInt(tall / 0.5f));
            foreach (float s in new[] { -1f, 1f })
            {
                float x = s * (arch.HalfWidth + broad * 0.5f);
                for (int i = 0; i < courses; i++)
                {
                    // The narrow ones reach into the joints: were these open, one would look right through them from the side.
                    bool narrow = i % 2 == 1;
                    float wide = broad * (narrow ? 0.92f : 1.18f), each = tall / courses;
                    float low = i * each + (narrow || i == 0 ? 0f : 0.006f), high = (i + 1) * each - (narrow || i == courses - 1 ? 0f : 0.006f);
                    (low, high) = narrow ? (low - 0.006f, high + (i == courses - 1 ? 0f : 0.006f)) : (low, high);
                    stone.Box(bay.At(s * (arch.HalfWidth + wide * 0.5f), arch.Foot + (low + high) * 0.5f, (face + back) * 0.5f),
                        new Vector3(wide, high - low, back - face), bay.FacingOut);
                }

                stone.Box(bay.At(x + s * 0.03f, arch.Spring - impost * 0.5f, (face - 0.05f + back) * 0.5f),
                    new Vector3(broad + 0.16f, impost, back - face + 0.05f), bay.FacingOut);
            }
        }

        // ------------------------------------------------------------------ cornices

        /// <summary>A moulding swept round the ellipse: each step is (how far it stands out, height).</summary>
        private void Cornice(Part part, float d, float facing, Vector2[] profile, float from, float to)
        {
            MeshBuilder builder = Mesh(part);
            for (int i = 0; i < profile.Length - 1; i++)
            {
                Vector2 a = profile[i], b = profile[i + 1];
                Vector2 along = b - a;
                Sweep(builder, d + a.x * facing, a.y, d + b.x * facing, b.y, new Vector2(along.y * facing, -along.x), from, to);
            }
        }

        // ------------------------------------------------------------------ columns

        /// <summary>
        /// A Roman column on its base, with a leafy capital. <paramref name="detail"/> 0 is a plain shaft
        /// for a long row seen from far off, 1 one to stand beside, 2 fluted, with leaves round the capital.
        /// </summary>
        private void Column(Vector3 foot, float radius, float height, int detail, Color shaft, Quaternion turn, Part part = Part.Marble)
        {
            MeshBuilder stone = Mesh(part), white = Mesh(Part.Marble);
            Color before = stone.Tint;
            int around = detail == 0 ? 8 : detail == 1 ? 14 : 20;
            float r = radius, plinth = r * 0.5f, capital = r * 2.1f, top = height - capital;
            white.Box(foot + Vector3.up * (plinth * 0.5f), new Vector3(r * 2.7f, plinth, r * 2.7f), turn);
            if (detail == 0)
            {
                white.Lathe(foot, new[] { new Vector2(r * 1.3f, plinth), new Vector2(r * 1.02f, plinth + r * 0.55f) }, around);
            }
            else
            {
                white.Lathe(foot, new[]
                {
                    new Vector2(r * 1.3f, plinth), new Vector2(r * 1.36f, plinth + r * 0.14f), new Vector2(r * 1.3f, plinth + r * 0.28f), new Vector2(r * 1.12f, plinth + r * 0.32f),
                    new Vector2(r * 1.1f, plinth + r * 0.42f), new Vector2(r * 1.2f, plinth + r * 0.48f), new Vector2(r * 1.2f, plinth + r * 0.62f), new Vector2(r * 1.02f, plinth + r * 0.68f),
                }, around);
            }

            // The shaft swells a little and draws in towards the top.
            float start = plinth + r * (detail == 0 ? 0.55f : 0.68f);
            stone.Tint = shaft;
            stone.Lathe(foot, detail == 0
                ? new[] { new Vector2(r, start), new Vector2(r * 0.86f, top) }
                : new[] { new Vector2(r, start), new Vector2(r * 0.99f, Mathf.Lerp(start, top, 0.35f)), new Vector2(r * 0.94f, Mathf.Lerp(start, top, 0.7f)), new Vector2(r * 0.86f, top) },
                detail == 2 ? 36 : around, flutes: detail == 2);
            stone.Tint = before;

            if (detail == 0)
            {
                white.Lathe(foot, new[] { new Vector2(r * 0.86f, top), new Vector2(r * 1.3f, height - r * 0.36f) }, around);
                white.Box(foot + Vector3.up * (height - r * 0.18f), new Vector3(r * 2.75f, r * 0.36f, r * 2.75f), turn);
                return;
            }

            // Capital: a ring, a bell that opens upwards, two rows of leaves round it and a slab on top.
            white.Lathe(foot, new[]
            {
                new Vector2(r * 0.86f, top - r * 0.04f), new Vector2(r * 0.97f, top + r * 0.04f), new Vector2(r * 0.86f, top + r * 0.14f),
                new Vector2(r * 0.92f, top + r * 0.9f), new Vector2(r * 1.3f, height - r * 0.36f),
            }, around);
            white.Box(foot + Vector3.up * (height - r * 0.18f), new Vector3(r * 2.75f, r * 0.36f, r * 2.75f), turn);
            int leaves = detail == 2 ? 8 : 6;
            for (int row = 0; row < 2; row++)
            {
                for (int i = 0; i < leaves; i++)
                {
                    Quaternion way = turn * Quaternion.Euler(0f, (i + row * 0.5f) * 360f / leaves, 0f);
                    Vector3 outward = way * Vector3.forward, across = way * Vector3.right * (r * (row == 0 ? 0.33f : 0.30f));
                    float low = top + r * (0.12f + 0.62f * row), tall = r * 0.82f;
                    Vector3 a = foot + outward * (r * 0.9f) + Vector3.up * low, b = foot + outward * (r * (1.02f + 0.08f * row)) + Vector3.up * (low + tall * 0.72f);
                    Vector3 tip = foot + outward * (r * (1.3f + 0.12f * row)) + Vector3.up * (low + tall * 0.86f);
                    white.Block(a - across, a + across, b + across, b - across, a - across - outward * (r * 0.1f), a + across - outward * (r * 0.1f), b + across - outward * (r * 0.14f), b - across - outward * (r * 0.14f));
                    white.Block(b - across, b + across, tip + across * 0.45f, tip - across * 0.45f,
                        b - across - Vector3.up * (r * 0.12f), b + across - Vector3.up * (r * 0.12f), tip + across * 0.45f - Vector3.up * (r * 0.14f), tip - across * 0.45f - Vector3.up * (r * 0.14f));
                }
            }

            if (detail == 2)
            {
                for (int i = 0; i < 4; i++) // the scrolls under the corners of the slab
                {
                    Vector3 corner = turn * Quaternion.Euler(0f, 45f + i * 90f, 0f) * Vector3.forward;
                    Vector3 across = Vector3.Cross(Vector3.up, corner);
                    white.Cylinder(foot + corner * (r * 1.5f) + Vector3.up * (height - r * 0.52f) - across * (r * 0.12f), across, r * 0.2f, r * 0.2f, r * 0.24f, 10);
                }
            }
        }

        /// <summary>
        /// Architrave, frieze and cornice across the front of a bay, <paramref name="half"/> metres to each
        /// side, its foot at <paramref name="y"/>, from <paramref name="front"/> back to <paramref name="back"/>.
        /// Returns the height of its top.
        /// </summary>
        private float Entablature(Bay bay, float half, float y, float front, float back, float scale, Color frieze)
        {
            MeshBuilder white = Mesh(Part.Marble), stone = Mesh(Part.Trim);
            void Course(MeshBuilder m, float proud, float tall)
            {
                m.Box(bay.At(0f, y + tall * 0.5f, (front - proud + back) * 0.5f), new Vector3((half + proud) * 2f, tall, back - front + proud), bay.FacingOut);
                y += tall;
            }

            Course(white, 0f, 0.13f * scale);
            Course(white, 0.03f * scale, 0.15f * scale);
            Course(white, 0.07f * scale, 0.05f * scale);
            Color before = white.Tint;
            white.Tint = frieze;
            Course(white, 0f, 0.26f * scale);
            white.Tint = before;
            Course(stone, 0.06f * scale, 0.05f * scale);
            float tooth = 0.13f * scale;
            int teeth = Mathf.Max(3, Mathf.FloorToInt((half * 2f + 0.1f) / (tooth * 1.75f)));
            for (int i = 0; i < teeth; i++)
            {
                float x = Mathf.Lerp(-half, half, (i + 0.5f) / teeth);
                white.Box(bay.At(x, y + tooth * 0.5f, front - tooth * 0.4f), new Vector3(tooth, tooth, tooth * 1.1f), bay.FacingOut);
            }

            Course(stone, 0.02f * scale, tooth);
            Course(white, 0.24f * scale, 0.10f * scale);
            Course(white, 0.30f * scale, 0.07f * scale);
            return y;
        }

        /// <summary>A gable over an entablature: the wall behind, the sloping cornices, a wreath in the middle and an ornament on each corner.</summary>
        private void Pediment(Bay bay, float half, float y, float rise, float front, float back, float wreath, float inset = 0.22f)
        {
            MeshBuilder white = Mesh(Part.Marble), roof = Mesh(Part.RoofTile), gold = Mesh(Part.Gold);
            float recess = front + inset, thick = 0.2f;
            Vector3 l = bay.At(-half, y, recess), r = bay.At(half, y, recess), apex = bay.At(0f, y + rise, recess);
            Color before = white.Tint;
            white.Tint = new Color(0.86f, 0.80f, 0.74f);
            white.NewPiece();
            white.Triangle(l, r, apex, -bay.Out);
            white.Tint = before;
            white.Triangle(bay.At(-half, y, back), bay.At(half, y, back), bay.At(0f, y + rise, back), bay.Out);
            foreach (float s in new[] { -1f, 1f })
            {
                Vector2 low = new Vector2(s * (half + 0.14f), y), high = new Vector2(0f, y + rise), slope = (high - low).normalized;
                var up = new Vector2(-slope.y * s, slope.x * s); // away from the gable
                up = up.y < 0f ? -up : up;
                void Bar(float inner, float outer, float from, float to)
                {
                    Vector2 a = low + up * inner, b = high + Vector2.up * (inner / Mathf.Max(0.2f, up.y)), c = high + Vector2.up * (outer / Mathf.Max(0.2f, up.y)), d = low + up * outer;
                    white.Block(bay.At(a.x, a.y, from), bay.At(b.x, b.y, from), bay.At(c.x, c.y, from), bay.At(d.x, d.y, from),
                        bay.At(a.x, a.y, to), bay.At(b.x, b.y, to), bay.At(c.x, c.y, to), bay.At(d.x, d.y, to));
                }

                Bar(-thick * 0.35f, thick * 0.35f, front - 0.04f, recess + 0.05f);
                Bar(thick * 0.35f, thick, front - 0.18f, recess + 0.05f);
                // Tiles behind the sloping cornice, down to the eaves.
                Vector2 e0 = low + up * thick, e1 = high + Vector2.up * (thick / Mathf.Max(0.2f, up.y));
                Vector3 n = bay.Along * up.x + Vector3.up * up.y;
                float run = Vector2.Distance(e0, e1);
                roof.NewPiece();
                roof.Quad(bay.At(e0.x, e0.y, recess), bay.At(e0.x, e0.y, back + 0.15f), bay.At(e1.x, e1.y, back + 0.15f), bay.At(e1.x, e1.y, recess), n, n, n, n, n,
                    Vector2.zero, new Vector2(back + 0.15f - recess, run));
                // What one sees of it from below, where it stands out over the wall and past the back.
                Vector2 f0 = e0 - up * 0.08f, f1 = e1 - Vector2.up * (0.08f / Mathf.Max(0.2f, up.y));
                float end = back + 0.15f;
                roof.Quad(bay.At(f0.x, f0.y, recess), bay.At(f0.x, f0.y, end), bay.At(f1.x, f1.y, end), bay.At(f1.x, f1.y, recess), -n);
                roof.Quad(bay.At(f0.x, f0.y, recess), bay.At(f0.x, f0.y, end), bay.At(e0.x, e0.y, end), bay.At(e0.x, e0.y, recess), bay.Along * s);
                roof.Quad(bay.At(f0.x, f0.y, end), bay.At(f1.x, f1.y, end), bay.At(e1.x, e1.y, end), bay.At(e0.x, e0.y, end), bay.Out);
            }

            if (wreath > 0f)
            {
                Wreath(gold, bay.At(0f, y + rise * 0.42f, recess - 0.02f), bay.Along, -bay.Out, wreath);
            }

            Palmette(white, bay.At(0f, y + rise + thick * 1.05f, front + 0.05f), bay, 0.5f);
            Palmette(white, bay.At(-half - 0.05f, y + thick * 0.8f, front + 0.05f), bay, 0.36f);
            Palmette(white, bay.At(half + 0.05f, y + thick * 0.8f, front + 0.05f), bay, 0.36f);
        }

        /// <summary>Two laurel branches bent to a ring, tied at the foot.</summary>
        private static void Wreath(MeshBuilder leaf, Vector3 middle, Vector3 right, Vector3 facing, float radius)
        {
            const int pairs = 9;
            foreach (float side in new[] { -1f, 1f })
            {
                for (int i = 0; i < pairs; i++)
                {
                    float a = Mathf.Lerp(-80f, 70f, i / (float)(pairs - 1)) * Mathf.Deg2Rad;
                    Vector3 way = right * (Mathf.Cos(a) * side) + Vector3.up * Mathf.Sin(a), along = right * (-Mathf.Sin(a) * side) + Vector3.up * Mathf.Cos(a);
                    foreach (float lean in new[] { -0.5f, 0.5f })
                    {
                        Vector3 root = middle + way * radius, tip = root + (along + way * lean).normalized * (radius * 0.42f), half = Vector3.Cross(facing, tip - root).normalized * (radius * 0.09f);
                        Vector3 belly = Vector3.Lerp(root, tip, 0.45f) + facing * (radius * 0.12f);
                        leaf.NewPiece();
                        leaf.Triangle(root, belly + half, tip, (facing + half.normalized * 0.5f).normalized);
                        leaf.Triangle(root, tip, belly - half, (facing - half.normalized * 0.5f).normalized);
                    }
                }
            }

            leaf.Box(middle - Vector3.up * radius + facing * 0.03f, new Vector3(radius * 0.3f, radius * 0.18f, 0.05f), Quaternion.LookRotation(facing));
        }

        /// <summary>A fan of leaves, the ornament on the corners of a temple's gable.</summary>
        private static void Palmette(MeshBuilder stone, Vector3 foot, Bay bay, float tall)
        {
            stone.Box(foot + Vector3.up * (tall * 0.1f), new Vector3(tall * 0.7f, tall * 0.2f, tall * 0.35f), bay.FacingOut);
            for (int i = -3; i <= 3; i++)
            {
                float a = i * 24f * Mathf.Deg2Rad, length = tall * (0.95f - 0.09f * Mathf.Abs(i));
                Vector3 way = bay.Along * Mathf.Sin(a) + Vector3.up * Mathf.Cos(a), half = Vector3.Cross(bay.Out, way) * (tall * 0.08f), root = foot + Vector3.up * (tall * 0.12f);
                Vector3 deep = bay.Out * (tall * 0.07f), end = root + way * length;
                stone.Block(root - half * 0.4f - deep, root + half * 0.4f - deep, end + half - deep, end - half - deep, root - half * 0.4f + deep, root + half * 0.4f + deep, end + half + deep, end - half + deep);
            }
        }
    }
}
