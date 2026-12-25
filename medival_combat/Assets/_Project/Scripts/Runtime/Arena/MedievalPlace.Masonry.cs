using System;
using MedievalCombat.Combat;
using UnityEngine;

namespace MedievalCombat.Arena
{
    /// <summary>Walls with ways through them, battlements, stairs and floors: what a building needs to be walked about in.</summary>
    public abstract partial class MedievalPlace
    {
        /// <summary>A door or window in a wall, placed by the middle of its foot.</summary>
        protected readonly struct Opening
        {
            public readonly float X, Sill, Half, Height;
            public readonly bool Arched;
            /// <summary>Arched, and coming to a point like a <see cref="PointedArch"/>.</summary>
            public readonly bool Pointed;

            public Opening(float x, float sill, float half, float height, bool arched = false, bool pointed = false) =>
                (X, Sill, Half, Height, Arched, Pointed) = (x, sill, half, height, arched || pointed, pointed);

            public float Top => Sill + Height;
            /// <summary>Too high up to be walked through.</summary>
            public bool IsWindow(float foot) => Sill > foot + 0.7f;

            /// <summary>Its upper edge this far from the middle.</summary>
            public float Edge(float x)
            {
                if (Pointed)
                {
                    float rise = PointedRise(Half, Height), r = (Half * Half + rise * rise) / (2f * Half), off = Mathf.Abs(x) + r - Half;
                    return Top - rise + Mathf.Sqrt(Mathf.Max(0f, r * r - off * off));
                }

                return !Arched ? Top : Top - Half + Mathf.Sqrt(Mathf.Max(0f, Half * Half - x * x));
            }
        }

        // ------------------------------------------------------------------ what stops people and blades

        /// <summary>A box between two corners of the present space that nothing goes through.</summary>
        protected void Solid(MeshBuilder solid, Vector3 min, Vector3 max) =>
            solid.Box(_place.MultiplyPoint3x4((min + max) * 0.5f), max - min, _place.rotation);

        /// <summary>A slope across X, from (z0, y0) up to (z1, y1), closed down to <paramref name="deep"/> below it.</summary>
        protected void Slope(MeshBuilder solid, float half, float z0, float y0, float z1, float y1, float deep)
        {
            Vector3 P(float x, float y, float z) => _place.MultiplyPoint3x4(new Vector3(x, y, z));
            Vector3 N(float x, float y, float z) => _place.MultiplyVector(new Vector3(x, y, z)).normalized;
            Vector3 up = N(0f, z1 - z0, y0 - y1);
            solid.Quad(P(-half, y0, z0), P(half, y0, z0), P(half, y1, z1), P(-half, y1, z1), up);
            solid.Quad(P(-half, y0 - deep, z0), P(half, y0 - deep, z0), P(half, y1 - deep, z1), P(-half, y1 - deep, z1), -up);
            solid.Quad(P(-half, y0 - deep, z0), P(half, y0 - deep, z0), P(half, y0, z0), P(-half, y0, z0), N(0f, 0f, -1f));
            solid.Quad(P(-half, y1 - deep, z1), P(half, y1 - deep, z1), P(half, y1, z1), P(-half, y1, z1), N(0f, 0f, 1f));
            foreach (float x in new[] { -half, half })
            {
                solid.Quad(P(x, y0 - deep, z0), P(x, y1 - deep, z1), P(x, y1, z1), P(x, y0, z0), N(x, 0f, 0f));
            }
        }

        // ------------------------------------------------------------------ walls

        /// <summary>A flat piece that faces <paramref name="facing"/>, whichever way its corners run.</summary>
        protected static void Face(TownMesh mesh, Vector3 a, Vector3 b, Vector3 c, Vector3 d, Vector3 facing, Color32 color, Vector2 uv = default)
        {
            if (Vector3.Dot(Vector3.Cross(b - a, c - a), facing) >= 0f)
            {
                mesh.Quad(a, b, c, d, color, uv);
            }
            else
            {
                mesh.Quad(b, a, d, c, color, uv);
            }
        }

        /// <summary>
        /// A wall of the present space from <paramref name="a"/> to <paramref name="b"/> (its middle line),
        /// with openings measured along it from its middle. Its outside is on the left of that way.
        /// </summary>
        /// <param name="inShade">How light it is on the inside (see <see cref="Indoors"/>); 1 out of doors.</param>
        protected void Wall(Part outside, Part inside, Vector3 a, Vector3 b, float y0, float y1, float thick, float outShade, float inShade, MeshBuilder solid,
            params Opening[] openings)
        {
            Vector3 along = (b - a).normalized;
            float half = Vector3.Distance(a, b) * 0.5f, z = thick * 0.5f;
            Within((a + b) * 0.5f, Quaternion.LookRotation(Vector3.Cross(along, Vector3.up), Vector3.up), () =>
            {
                Array.Sort(openings, (p, q) => p.X.CompareTo(q.X));
                Color32 outer = default, inner = default;
                void Paint(float shade, Action take)
                {
                    if (shade < 1f)
                    {
                        Indoors(shade, take);
                    }
                    else
                    {
                        take();
                    }
                }

                Paint(outShade, () => outer = Tone(1f, 0.03f));
                Paint(inShade, () => inner = Tone(1f, 0.03f));
                TownMesh front = Fine(outside), back = Fine(inside);

                // From x0 to x1, its foot (or the edge of an arch) from b0 to b1, up to the top.
                void Panel(float x0, float x1, float b0, float b1, float top)
                {
                    if (x1 - x0 < 0.001f || top - Mathf.Min(b0, b1) < 0.001f)
                    {
                        return;
                    }

                    foreach (float side in new[] { 1f, -1f })
                    {
                        TownMesh mesh = side > 0f ? front : back;
                        Color32 color = side > 0f ? outer : inner;
                        Vector3 n = Vector3.forward * side;
                        int i = mesh.Vertex(new Vector3(x0, b0, z * side), n, new Vector2(x0 * side, b0), color);
                        mesh.Vertex(new Vector3(x1, b1, z * side), n, new Vector2(x1 * side, b1), color);
                        mesh.Vertex(new Vector3(x1, top, z * side), n, new Vector2(x1 * side, top), color);
                        mesh.Vertex(new Vector3(x0, top, z * side), n, new Vector2(x0 * side, top), color);
                        if (side > 0f)
                        {
                            mesh.Triangle(i, i + 1, i + 2);
                            mesh.Triangle(i, i + 2, i + 3);
                        }
                        else
                        {
                            mesh.Triangle(i, i + 2, i + 1);
                            mesh.Triangle(i, i + 3, i + 2);
                        }
                    }
                }

                float from = -half;
                foreach (Opening o in openings)
                {
                    float left = o.X - o.Half, right = o.X + o.Half, sill = Mathf.Max(y0, o.Sill), top = Mathf.Min(y1, o.Top);
                    Panel(from, left, y0, y0, y1);
                    Solid(solid, new Vector3(from, y0, -z), new Vector3(left, y1, z));
                    from = right;
                    Panel(left, right, y0, y0, sill);
                    bool window = o.IsWindow(y0);
                    if (window || sill - y0 > 0.01f)
                    {
                        Solid(solid, new Vector3(left, y0, -z), new Vector3(right, window ? top : sill, z));
                    }

                    if (top < y1 - 0.01f)
                    {
                        Solid(solid, new Vector3(left, top, -z), new Vector3(right, y1, z));
                    }

                    // The arch, or a straight lintel; and the depth of the wall round the opening.
                    float foot = Mathf.Min(top, o.Edge(o.Half));
                    int pieces = o.Pointed ? 24 : o.Arched ? 10 : 1;
                    for (int i = 0; i < pieces; i++)
                    {
                        float x0 = -o.Half * Mathf.Cos(Mathf.PI * i / pieces), x1 = -o.Half * Mathf.Cos(Mathf.PI * (i + 1f) / pieces);
                        float e0 = Mathf.Min(top, o.Edge(x0)), e1 = Mathf.Min(top, o.Edge(x1));
                        Panel(o.X + x0, o.X + x1, e0, e1, y1);
                        if (top < y1 - 0.01f)
                        {
                            Face(front, new Vector3(o.X + x0, e0, -z), new Vector3(o.X + x0, e0, z), new Vector3(o.X + x1, e1, z), new Vector3(o.X + x1, e1, -z),
                                new Vector3(-(x0 + x1), -o.Half, 0f), inner);
                        }
                    }

                    Face(front, new Vector3(left, sill, -z), new Vector3(left, sill, z), new Vector3(left, foot, z), new Vector3(left, foot, -z), Vector3.right, inner);
                    Face(front, new Vector3(right, sill, -z), new Vector3(right, sill, z), new Vector3(right, foot, z), new Vector3(right, foot, -z), Vector3.left, inner);
                    Face(front, new Vector3(left, sill, -z), new Vector3(right, sill, -z), new Vector3(right, sill, z), new Vector3(left, sill, z), Vector3.up, inner);
                }

                Panel(from, half, y0, y0, y1);
                Solid(solid, new Vector3(from, y0, -z), new Vector3(half, y1, z));
                Face(front, new Vector3(-half, y1, -z), new Vector3(half, y1, -z), new Vector3(half, y1, z), new Vector3(-half, y1, z), Vector3.up, outer);
                foreach (float x in new[] { -half, half })
                {
                    Face(front, new Vector3(x, y0, -z), new Vector3(x, y0, z), new Vector3(x, y1, z), new Vector3(x, y1, -z), Vector3.right * x, outer);
                }
            });
        }

        /// <summary>Dressed stones round an opening in a wall whose face is at z = 0 of the present space, towards +Z.</summary>
        protected void Surround(Opening o, float foot = 0f, float level = 1.14f)
        {
            float spring = o.Arched ? o.Top - o.Half : o.Top;
            foreach (float side in new[] { -1f, 1f })
            {
                bool wide = false;
                for (float y = o.Sill; y < spring - 0.05f; y += 0.36f)
                {
                    wide = !wide;
                    float w = wide ? 0.42f : 0.27f, x = o.X + side * (o.Half + w * 0.5f);
                    Fine(Part.StoneWall).Box(new Vector3(x - w * 0.5f, y, -0.06f), new Vector3(x + w * 0.5f, Mathf.Min(spring, y + 0.345f), 0.05f), Tone(level, 0.1f), Next(0f, 5f));
                }
            }

            if (o.Arched)
            {
                int stones = Mathf.Max(5, Mathf.RoundToInt(Mathf.PI * o.Half / Mathf.Min(0.34f, o.Half * 0.4f))) | 1;
                for (int i = 0; i < stones; i++)
                {
                    float a = Mathf.PI * (i + 0.5f) / stones;
                    var way = new Vector3(Mathf.Cos(a), Mathf.Sin(a), 0f);
                    Vector3 middle = new Vector3(o.X, spring, 0f);
                    float wide = 2f * o.Half * Mathf.Tan(Mathf.PI * 0.5f / stones) - 0.01f;
                    Fine(Part.StoneWall).Beam(middle + way * o.Half, middle + way * (o.Half + (i == stones / 2 ? 0.52f : 0.42f)), wide, i == stones / 2 ? 0.2f : 0.12f, Vector3.forward, Tone(level, 0.1f), Next(0f, 5f), 1f + 0.4f / o.Half);
                }
            }
            else
            {
                Fine(Part.StoneWall).Box(new Vector3(o.X - o.Half - 0.35f, o.Top, -0.06f), new Vector3(o.X + o.Half + 0.35f, o.Top + 0.32f, 0.08f), Tone(level, 0.1f));
            }

            if (o.IsWindow(foot))
            {
                Fine(Part.StoneWall).Box(new Vector3(o.X - o.Half - 0.2f, o.Sill - 0.16f, -0.05f), new Vector3(o.X + o.Half + 0.2f, o.Sill, 0.14f), Tone(level, 0.1f));
            }
        }

        /// <summary>How many merlons stand on a breastwork of this length; they are spread evenly over it.</summary>
        protected static int MerlonsOn(float length) => Mathf.Max(1, Mathf.RoundToInt((length + 0.75f) / 2.05f));

        /// <summary>A breastwork with merlons along X, its outer face at z = 0 and its foot at <paramref name="y"/>.</summary>
        protected void Battlement(float x0, float x1, float y, float thick = 0.5f, float breast = 0.95f, float merlon = 0.75f)
        {
            TownMesh stone = Fine(Part.StoneWall);
            stone.Box(new Vector3(x0, y, -thick), new Vector3(x1, y + breast, 0f), Tone(1f, 0.04f));
            Solid(_colStone, new Vector3(x0, y, -thick), new Vector3(x1, y + breast, 0f));
            float length = x1 - x0;
            int count = MerlonsOn(length);
            float each = length / count, wide = each * 0.62f;
            for (int i = 0; i < count; i++)
            {
                float x = x0 + each * (i + 0.5f), tall = merlon + Next(-0.03f, 0.03f);
                stone.Box(new Vector3(x - wide * 0.5f, y + breast, -thick), new Vector3(x + wide * 0.5f, y + breast + tall, 0f), Tone(1.03f, 0.09f), Next(0f, 5f));
                stone.Box(new Vector3(x - wide * 0.5f - 0.05f, y + breast + tall, -thick - 0.05f), new Vector3(x + wide * 0.5f + 0.05f, y + breast + tall + 0.09f, 0.05f), Tone(1.13f, 0.08f), Next(0f, 5f));
                Solid(_colStone, new Vector3(x - wide * 0.5f, y + breast, -thick), new Vector3(x + wide * 0.5f, y + breast + tall, 0f));
            }

            stone.Box(new Vector3(x0, y - 0.2f, -0.02f), new Vector3(x1, y, 0.12f), Tone(1.12f, 0.05f));
        }

        // ------------------------------------------------------------------ stairs and floors

        /// <summary>
        /// Stairs along +Z of the present space from its origin, <paramref name="rise"/> up over
        /// <paramref name="run"/>; people walk on a slope over the edges of the steps.
        /// </summary>
        /// <param name="massive">Stone down to the ground, instead of stone or timber that spans.</param>
        protected void Stairs(float half, float run, float rise, bool stone, bool massive)
        {
            int steps = Mathf.CeilToInt(rise / 0.2f);
            float up = rise / steps, deep = run / steps;
            for (int i = 0; i < steps; i++)
            {
                float top = up * (i + 1), z = deep * i;
                if (stone)
                {
                    float foot = massive ? -0.1f : top - up - 0.16f;
                    Fine(Part.StoneWall).Box(new Vector3(-half, foot, z), new Vector3(half, top - 0.05f, z + deep + (massive ? 0f : 0.1f)), Tone(1f, 0.05f), i * 0.37f);
                    Fine(Part.Rock).Box(new Vector3(-half, top - 0.05f, z - 0.03f), new Vector3(half, top, z + deep), Tone(1.05f, 0.1f), Next(0f, 5f));
                }
                else
                {
                    Fine(Part.WoodPlanks).Beam(new Vector3(-half + 0.04f, top - 0.03f, z + deep * 0.5f), new Vector3(half - 0.04f, top - 0.03f, z + deep * 0.5f), deep + 0.05f, 0.055f, Vector3.up, Tone(1.1f, 0.15f), Next(0f, 9f));
                }
            }

            var foot0 = new Vector3(0f, -0.12f, 0f);
            var head = new Vector3(0f, rise - 0.17f, run);
            if (stone && !massive)
            {
                Fine(Part.StoneWall).Beam(foot0 + Vector3.forward * 0.1f, head, half * 2f, 0.2f, new Vector3(0f, run, -rise), Tone(0.9f, 0.04f));
            }
            else if (!stone)
            {
                foreach (float x in new[] { -half, half })
                {
                    Beam(new Vector3(x, -0.05f, -0.05f), new Vector3(x, rise - 0.08f, run), 0.08f, 0.3f, new Vector3(0f, run, -rise), Tone(1f));
                }
            }

            Slope(stone ? _colStone : _colWood, half, -deep, 0f, run - deep, rise, massive ? rise + 0.3f : 0.3f);
            Solid(stone ? _colStone : _colWood, new Vector3(-half, rise - 0.3f, run - deep), new Vector3(half, rise, run));
        }

        /// <summary>A handrail on posts from <paramref name="a"/> to <paramref name="b"/>, which are on the floor or the stairs.</summary>
        protected void Railing(Vector3 a, Vector3 b, float height = 1.05f)
        {
            float length = Vector3.Distance(a, b);
            Vector3 along = (b - a) / length, flat = new Vector3(along.x, 0f, along.z).normalized, face = Vector3.Cross(Vector3.up, flat);
            int spans = Mathf.Max(1, Mathf.RoundToInt(length / 1.7f));
            for (int i = 0; i <= spans; i++)
            {
                Vector3 p = Vector3.Lerp(a, b, i / (float)spans);
                Beam(p, p + Vector3.up * (height + 0.06f), 0.1f, 0.1f, face, Tone(1f, 0.12f));
            }

            foreach (float y in new[] { height, height * 0.52f })
            {
                Beam(a + Vector3.up * y - along * 0.06f, b + Vector3.up * y + along * 0.06f, 0.1f, 0.06f, face, Tone(1.1f, 0.12f));
            }

            Matrix4x4 before = _place;
            _place = before * Matrix4x4.TRS((a + b) * 0.5f, Quaternion.LookRotation(along, Vector3.up), Vector3.one);
            Solid(_colWood, new Vector3(-0.06f, 0f, -length * 0.5f), new Vector3(0.06f, height * 1.05f, length * 0.5f));
            _place = before;
        }

        /// <summary>Boards laid along Z over a rectangle, their upper face at <paramref name="y"/>.</summary>
        protected void Planks(float x0, float x1, float z0, float z1, float y, float level = 1f, bool solid = true, float thick = 0.06f)
        {
            for (float x = x0; x < x1 - 0.03f;)
            {
                float wide = Mathf.Min(Next(0.2f, 0.3f), x1 - x);
                Fine(Part.WoodPlanks).Beam(new Vector3(x + wide * 0.5f, y - thick * 0.5f, z0), new Vector3(x + wide * 0.5f, y - thick * 0.5f, z1), wide - 0.008f, thick, Vector3.up, Tone(level, 0.14f), Next(0f, 9f));
                x += wide;
            }

            if (solid)
            {
                Solid(_colWood, new Vector3(x0, y - 0.25f, z0), new Vector3(x1, y, z1));
            }
        }

        /// <summary>Flagstones over a rectangle, their upper face at <paramref name="y"/>.</summary>
        protected void Flags(float x0, float x1, float z0, float z1, float y, float level = 1f, float size = 0.72f)
        {
            int rows = Mathf.Max(1, Mathf.RoundToInt((z1 - z0) / size));
            float deep = (z1 - z0) / rows;
            for (int r = 0; r < rows; r++)
            {
                float z = z0 + deep * r;
                for (float x = x0; x < x1 - 0.02f;)
                {
                    float wide = Next(0.6f, 1.25f) * size;
                    wide = x1 - x - wide < 0.3f * size ? x1 - x : wide;
                    float up = y + Next(-0.012f, 0f);
                    Fine(Part.Rock).Box(new Vector3(x + 0.006f, y - 0.12f, z + 0.006f), new Vector3(x + wide - 0.006f, up, z + deep - 0.006f), Tone(level, 0.11f), Next(0f, 9f));
                    x += wide;
                }
            }

            Solid(_colStone, new Vector3(x0, y - 0.4f, z0), new Vector3(x1, y, z1));
        }
    }
}
