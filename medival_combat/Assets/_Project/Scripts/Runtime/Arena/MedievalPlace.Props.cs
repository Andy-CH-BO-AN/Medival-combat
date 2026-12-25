using System;
using UnityEngine;

namespace MedievalCombat.Arena
{
    /// <summary>What carpenters, masons and households leave standing about.</summary>
    public abstract partial class MedievalPlace
    {
        // ------------------------------------------------------------------ palisade, gates, towers, stone front wall

        /// <summary>Upright boards side by side from <paramref name="a"/> to <paramref name="b"/>, seen from both sides.</summary>
        protected void BoardWall(Vector3 a, Vector3 b, float bottom, float top, float level = 1f, float ragged = 0.03f)
        {
            Vector3 along = (b - a).normalized, face = Vector3.Cross(Vector3.up, along);
            float length = Vector3.Distance(a, b);
            for (float s = 0f; s < length - 0.03f;)
            {
                float wide = Mathf.Min(Next(0.15f, 0.25f), length - s);
                Vector3 p = a + along * (s + wide * 0.5f) + face * Next(-0.01f, 0.01f);
                Fine(Part.WoodPlanks).Beam(p + Vector3.up * (bottom + Next(-ragged, ragged)), p + Vector3.up * (top + Next(-ragged, ragged)), wide - 0.01f, 0.045f, face, Tone(level, 0.17f), Next(0f, 9f));
                s += wide;
            }
        }

        /// <summary>A deck of planks laid along Z of the present space.</summary>
        protected void Deck(float y, float halfWidth, float halfDepth, float level = 1f)
        {
            for (float x = -halfWidth; x < halfWidth - 0.03f;)
            {
                float wide = Mathf.Min(Next(0.18f, 0.28f), halfWidth - x);
                float cx = x + wide * 0.5f;
                Fine(Part.WoodPlanks).Beam(new Vector3(cx, y, -halfDepth + Next(-0.04f, 0.04f)), new Vector3(cx, y, halfDepth + Next(-0.04f, 0.04f)), wide - 0.012f, 0.06f, Vector3.up, Tone(level, 0.16f), Next(0f, 9f));
                x += wide;
            }
        }

        protected void Post(Vector3 foot, float height, float thick, float level = 1f) =>
            Beam(foot + Vector3.down * 0.15f, foot + Vector3.up * height, thick, thick, Vector3.forward, Tone(level), 0.96f);

        /// <summary>A rubble wall between two points: a mortared core, with rough stones along its top.</summary>
        protected void RubbleWall(Vector3 a, Vector3 b, float height, float thick)
        {
            Vector3 along = (b - a).normalized, face = Vector3.Cross(Vector3.up, along);
            Fine(Part.StoneWall).Beam(a - along * 0.06f + Vector3.down * 0.25f, a - along * 0.06f + Vector3.up * height, 0.02f, thick, face, Tone(1f));
            Vector3 middle = (a + b) * 0.5f;
            Fine(Part.StoneWall).Beam(middle + Vector3.down * 0.25f, middle + Vector3.up * height, Vector3.Distance(a, b) + 0.1f, thick, face, Tone(1f, 0.05f), 0f, 0.99f);
            for (float s = 0f; s < Vector3.Distance(a, b); s += 0.42f)
            {
                var size = new Vector3(Next(0.24f, 0.33f), Next(0.1f, 0.17f), thick * Next(0.5f, 0.62f));
                Within(a + along * (s + Next(-0.05f, 0.05f)) + Vector3.up * height, Quaternion.LookRotation(face, Vector3.up), () => Fine(Part.Rock).Stone(Vector3.zero, size, Next(0f, 90f), Tone(1f, 0.16f), 5));
            }

            _colStone.Box(middle + Vector3.up * (height * 0.5f), new Vector3(Vector3.Distance(a, b) + 0.1f, height + 0.2f, thick + 0.05f), Quaternion.LookRotation(face, Vector3.up));
        }

        /// <summary>The boarded triangle that closes a roof's end.</summary>
        protected void RoofTruss(float x, float y, float deep, float rise)
        {
            for (float z = -deep + 0.1f; z < deep; z += 0.21f)
            {
                float h = rise * (1f - Mathf.Abs(z) / deep);
                if (h > 0.12f)
                {
                    Fine(Part.WoodPlanks).Beam(new Vector3(x, y - 0.05f, z), new Vector3(x, y + h, z), 0.2f, 0.04f, Vector3.right, Tone(0.95f, 0.17f), Next(0f, 9f));
                }
            }

            foreach (float side in new[] { -1f, 1f })
            {
                Beam(new Vector3(x, y, side * deep), new Vector3(x, y + rise, 0f), 0.16f, 0.12f, Vector3.right, Tone(1f));
            }
        }

        // ------------------------------------------------------------------ stone church & walled graveyard

        private static float PointedRise(float half, float height) => Mathf.Min(height * 0.6f, half * 1.75f);

        /// <summary>The outline of a pointed arch, from one foot over the top to the other.</summary>
        protected static Vector2[] PointedArch(float half, float height)
        {
            float rise = PointedRise(half, height), spring = height - rise, r = (half * half + rise * rise) / (2f * half);
            const int n = 7;
            var points = new Vector2[2 + n * 2 + 1];
            points[0] = new Vector2(-half, 0f);
            float end = Mathf.Asin(Mathf.Clamp01(rise / r));
            for (int i = 0; i <= n; i++)
            {
                float a = end * i / n;
                var p = new Vector2(-half + r - r * Mathf.Cos(a), spring + r * Mathf.Sin(a));
                points[1 + i] = p;
                points[points.Length - 2 - i] = new Vector2(-p.x, p.y);
            }

            points[points.Length - 1] = new Vector2(half, 0f);
            return points;
        }

        /// <summary>A pointed opening in the wall behind: dressed stone round it, and glass, boards or louvres within.</summary>
        /// <param name="pierced">The wall really has a hole here: the glass lets light through, a door stands open.</param>
        protected void GothicOpening(Vector3 sill, Quaternion facing, float half, float height, Part fill, bool pierced = false)
        {
            Within(sill, facing, () =>
            {
                Vector2[] arch = PointedArch(half, height);
                TownMesh panel = pierced ? PanesOutside : Fine(fill);
                Color32 tone = Tone(fill == Part.WoodPlanks ? 0.85f : 1f);
                int middle = panel.Vertex(new Vector3(0f, height * 0.4f, 0.03f), Vector3.forward, new Vector2(0f, height * 0.4f), tone), first = middle + 1;
                foreach (Vector2 p in arch)
                {
                    panel.Vertex(new Vector3(p.x, p.y, 0.03f), Vector3.forward, p, tone);
                }

                for (int i = 0; i < arch.Length && !(pierced && fill == Part.WoodPlanks); i++)
                {
                    panel.Triangle(middle, first + i, first + (i + 1) % arch.Length);
                }

                for (int i = 0; i + 1 < arch.Length; i++)
                {
                    foreach ((float grow, float depth, float width) in new[] { (0.09f, 0.13f, 0.2f), (0.22f, 0.07f, 0.1f) })
                    {
                        Vector2 a = Out(arch, i, grow), b = Out(arch, i + 1, grow);
                        int pieces = Mathf.Max(1, Mathf.RoundToInt(Vector2.Distance(a, b) / 0.4f));
                        for (int k = 0; k < pieces; k++)
                        {
                            Fine(Part.StoneWall).Beam(Vector2.Lerp(a, b, k / (float)pieces), Vector2.Lerp(a, b, (k + 1f) / pieces), width, depth * 2f, Vector3.forward, Tone(1.12f, 0.1f), Next(0f, 5f));
                        }
                    }
                }

                if (fill == Part.Glass)
                {
                    Fine(Part.StoneWall).Box(new Vector3(-half - 0.26f, -0.16f, -0.05f), new Vector3(half + 0.26f, 0.02f, 0.24f), Tone(1.12f));
                    Fine(Part.StoneWall).Beam(new Vector3(0f, 0f, 0.05f), new Vector3(0f, height * 0.72f, 0.05f), 0.08f, 0.1f, Vector3.forward, Tone(1.1f));
                    foreach (float side in new[] { -1f, 1f })
                    {
                        Fine(Part.StoneWall).Beam(new Vector3(0f, height * 0.7f, 0.05f), new Vector3(side * half * 0.62f, height * 0.88f, 0.05f), 0.07f, 0.09f, Vector3.forward, Tone(1.1f));
                    }

                    for (float y = 0.22f; y < height * 0.9f; y += 0.24f)
                    {
                        float reach = Mathf.Min(half, half * 1.5f * (1f - y / height) + 0.05f);
                        Fine(Part.Iron).Beam(new Vector3(-reach, y, 0.04f), new Vector3(reach, y, 0.04f), 0.014f, 0.014f, Vector3.forward, Dye(Color.white));
                    }

                    if (pierced)
                    {
                        StainedGlass(half, height);
                    }
                }
                else if (fill == Part.Opening)
                {
                    for (float y = 0.12f; y < height - 0.35f; y += 0.21f)
                    {
                        float reach = Mathf.Min(half, half * 1.6f * (1f - y / height));
                        Beam(new Vector3(-reach, y, 0.05f), new Vector3(reach, y, 0.05f), 0.17f, 0.03f, new Vector3(0f, 0.7f, 0.7f), Tone(0.9f));
                    }
                }
                else if (!pierced)
                {
                    foreach (float y in new[] { 0.5f, height * 0.6f })
                    {
                        Fine(Part.Iron).Beam(new Vector3(-half, y, 0.05f), new Vector3(half * 0.85f, y, 0.05f), 0.08f, 0.02f, Vector3.forward, Dye(Color.white), 0f, 0.6f);
                    }
                }
            });

            Vector2 Out(Vector2[] arch, int i, float grow)
            {
                Vector2 way = arch[Mathf.Min(arch.Length - 1, i + 1)] - arch[Mathf.Max(0, i - 1)];
                Vector2 n = new Vector2(-way.y, way.x).normalized;
                return arch[i] + (i == 0 ? Vector2.left : i == arch.Length - 1 ? Vector2.right : n) * grow;
            }
        }

        // ------------------------------------------------------------------ market square

        /// <summary>
        /// Canvas between a back rail and a front one: it sags between them and between its ties, and a
        /// hem hangs down in front. Light comes through it (both sides are the same cloth).
        /// </summary>
        protected void Canopy(Part cloth, float half, float backZ, float backY, float frontZ, float frontY, Color tint)
        {
            float wave = Next(0f, 90f);
            Vector3 On(float u, float v)
            {
                float x = Mathf.Lerp(-half, half, u), ties = Mathf.Abs(Mathf.Sin(u * Mathf.PI * 3f));
                float sag = Mathf.Sin(v * Mathf.PI) * (0.1f + 0.07f * Mathf.Sin(u * Mathf.PI)) + v * v * ties * 0.05f;
                float fold = 0.03f * (Noise(x + wave, v * 0.7f, 0.22f) - 0.5f);
                return new Vector3(x * (1f - 0.03f * Mathf.Sin(v * Mathf.PI)), Mathf.Lerp(backY, frontY, v) - sag + fold, Mathf.Lerp(backZ, frontZ, v));
            }

            Vector3 Hem(float u, float v)
            {
                Vector3 p = On(u, 1f);
                float drop = 0.2f + 0.05f * Mathf.Abs(Mathf.Sin(u * Mathf.PI * 7f)), sway = 0.035f * Mathf.Sin(u * 23f + wave) * v;
                return p + new Vector3(0f, -drop * v, 0.02f + sway);
            }

            Color32 dye = Dye(tint, 0.7f);
            TownMesh mesh = Fine(cloth);
            Sheet(mesh, 24, 10, On, dye, Vector3.up);
            Sheet(mesh, 42, 3, Hem, dye, Vector3.forward);
        }

        protected void Crate(Vector3 at, float yaw, float wide, float tall)
        {
            Within(at, Quaternion.Euler(0f, yaw, 0f), () =>
            {
                float h = wide * 0.5f;
                int slats = Mathf.Max(3, Mathf.RoundToInt(tall / 0.13f));
                float slat = tall / slats;
                for (int k = 0; k < 4; k++)
                {
                    Within(Vector3.zero, Quaternion.Euler(0f, k * 90f, 0f), () =>
                    {
                        for (int i = 0; i < slats; i++)
                        {
                            float y = slat * (i + 0.5f);
                            Fine(Part.WoodPlanks).Beam(new Vector3(-h, y, h), new Vector3(h, y, h), slat - 0.012f, 0.02f, Vector3.forward, Tone(1.2f, 0.15f), Next(0f, 9f));
                        }

                        Fine(Part.WoodPlanks).Beam(new Vector3(-h + 0.03f, 0f, h + 0.02f), new Vector3(-h + 0.03f, tall, h + 0.02f), 0.06f, 0.025f, Vector3.forward, Tone(1.1f), Next(0f, 9f));
                        Fine(Part.WoodPlanks).Beam(new Vector3(h - 0.03f, 0f, h + 0.02f), new Vector3(h - 0.03f, tall, h + 0.02f), 0.06f, 0.025f, Vector3.forward, Tone(1.1f), Next(0f, 9f));
                    });
                }

                Within(new Vector3(0f, tall, 0f), Quaternion.identity, () => Deck(0f, h, h, 1.15f));
            });
        }

        /// <summary>A burlap sack slumped on its foot: tied, or rolled open to show the grain.</summary>
        protected void Sack(Vector3 at, float tall, bool open)
        {
            float r = tall * 0.36f, wave = Next(0f, 200f), squash = Next(0.78f, 1f), lean = Next(-0.06f, 0.06f);
            Vector2[] shape = open
                ? new[] { new Vector2(0.75f, 0f), new Vector2(1.06f, 0.1f), new Vector2(1.08f, 0.3f), new Vector2(0.98f, 0.52f), new Vector2(0.92f, 0.62f), new Vector2(1.02f, 0.68f), new Vector2(0.9f, 0.7f), new Vector2(0.86f, 0.6f) }
                : new[] { new Vector2(0.75f, 0f), new Vector2(1.08f, 0.09f), new Vector2(1.1f, 0.3f), new Vector2(0.94f, 0.55f), new Vector2(0.6f, 0.75f), new Vector2(0.2f, 0.84f), new Vector2(0.26f, 0.9f), new Vector2(0.36f, 0.99f), new Vector2(0.02f, 0.96f) };
            Vector3 On(float u, float v)
            {
                float s = v * (shape.Length - 1);
                int i = Mathf.Min((int)s, shape.Length - 2);
                Vector2 p = Vector2.Lerp(shape[i], shape[i + 1], s - i);
                float a = u * Mathf.PI * 2f, crease = 1f + 0.16f * (Noise(Mathf.Cos(a) * 2f + wave, Mathf.Sin(a) * 2f + p.y * 1.5f + wave, 0.7f) - 0.5f) + 0.05f * Mathf.Sin(a * 9f) * Step(0.4f, 0.8f, p.y);
                return at + new Vector3(Mathf.Cos(a) * p.x * r * crease + lean * p.y, p.y * tall, Mathf.Sin(a) * p.x * r * crease * squash);
            }

            Color32 cloth = Dye(new Color(0.56f, 0.48f, 0.37f) * Next(0.85f, 1.12f), 0.8f);
            Vector3 middle = at + Vector3.up * tall * 0.4f;
            Sheet(Fine(Part.ClothCream), 20, shape.Length * 2, On, cloth, On(0.5f, 0.5f) - middle);
            if (open)
            {
                Color grain = _detail.Next(3) switch { 0 => new Color(1.1f, 0.88f, 0.5f), 1 => new Color(0.72f, 0.5f, 0.3f), _ => new Color(1.2f, 1.12f, 0.95f) };
                Fine(Part.Goods).Stone(at + new Vector3(lean * 0.6f, tall * 0.57f, 0f), new Vector3(r * 0.92f, tall * 0.08f, r * 0.92f * squash), wave, Dye(grain, 0f), 6, 0.2f);
            }
            else
            {
                Fine(Part.Goods).Lathe(at + new Vector3(lean * 0.84f, tall * 0.84f, 0f), new[] { new Vector2(r * 0.24f, -0.015f), new Vector2(r * 0.3f, 0f), new Vector2(r * 0.24f, 0.015f) }, 8, Dye(new Color(0.5f, 0.4f, 0.26f), 0f));
            }
        }

        protected void Pot(Vector3 at, float r, int kind)
        {
            Color clay = kind == 0 ? new Color(0.66f, 0.38f, 0.24f) : new Color(0.46f, 0.4f, 0.32f);
            Vector2[] shape = kind == 0
                ? new[] { new Vector2(0.6f, 0f), new Vector2(0.98f, 0.5f), new Vector2(0.95f, 1.1f), new Vector2(0.55f, 1.65f), new Vector2(0.66f, 1.85f), new Vector2(0.52f, 1.83f), new Vector2(0.4f, 1.5f) }
                : new[] { new Vector2(0.45f, 0f), new Vector2(0.6f, 0.08f), new Vector2(1f, 0.55f), new Vector2(1.04f, 0.62f), new Vector2(0.94f, 0.58f), new Vector2(0.05f, 0.2f) };
            Fine(Part.Goods).Lathe(at, Array.ConvertAll(shape, p => p * r), 14, Dye(clay * Next(0.85f, 1.15f), 0.3f));
        }

        /// <summary>A shallow basket heaped with round things.</summary>
        protected void Basket(Vector3 at, float r, Color fruit, float size)
        {
            // Withies woven over and under upright stakes.
            Color straw = new Color(0.5f, 0.38f, 0.24f) * Next(0.8f, 1.1f);
            const int stakes = 34, courses = 9;
            Vector3 Weave(float u, float v)
            {
                int i = Mathf.RoundToInt(u * stakes) % stakes, j = Mathf.RoundToInt(v * courses);
                float over = (i + j) % 2 == 0 ? 0.012f : -0.006f, angle = i * Mathf.PI * 2f / stakes;
                float wide = Mathf.Lerp(r * 0.74f, r * 1.03f, Mathf.Sqrt(v)) + over;
                return at + new Vector3(Mathf.Cos(angle) * wide, v * 0.175f, Mathf.Sin(angle) * wide);
            }

            Fine(Part.Goods).Surface(stakes, courses, Weave, (u, v) => Dye(straw * ((Mathf.RoundToInt(u * stakes) + Mathf.RoundToInt(v * courses)) % 2 == 0 ? 1.2f : 0.6f), 0.4f), Vector3.Dot(
                Vector3.Cross(Weave(0f, 0.6f) - Weave(0f, 0.4f), Weave(0.03f, 0.5f) - Weave(0f, 0.5f)), Vector3.right) < 0f);
            Fine(Part.Goods).Lathe(at, new[] { new Vector2(r * 1.03f, 0.165f), new Vector2(r * 1.08f, 0.18f), new Vector2(r * 1.02f, 0.195f), new Vector2(r * 0.95f, 0.18f), new Vector2(r * 0.7f, 0.1f), new Vector2(0.01f, 0.09f) }, 20, Dye(straw, 0.4f));
            int count = Mathf.RoundToInt(1.5f * r * r / (size * size));
            for (int i = 0; i < count; i++)
            {
                float a = i * 2.4f, d = Mathf.Sqrt((i + 0.5f) / count);
                var p = new Vector3(Mathf.Cos(a) * d * r * 0.76f, 0.14f + (1f - d * d) * size * 2.2f, Mathf.Sin(a) * d * r * 0.76f);
                Fine(Part.Goods).Stone(at + p, Vector3.one * size * Next(0.88f, 1.08f), i, Dye(fruit * Next(0.7f, 1.2f), 0f), 4, 0.08f);
            }
        }

        protected void Loaf(Vector3 at, float yaw, float size) => Within(at, Quaternion.Euler(0f, yaw, 0f), () =>
            Fine(Part.Goods).Stone(new Vector3(0f, size * 0.3f, 0f), new Vector3(size, size * 0.46f, size * 0.62f), yaw, Dye(new Color(0.86f, 0.54f, 0.27f) * Next(0.75f, 1.1f), 0f), 6, 0.12f));

        protected void BuildWell(Vector3 at)
        {
            Stand(at, 0f, 2f, 2f);
            At(at, Quaternion.Euler(0f, 20f, 0f));
            const int around = 13;
            for (int row = 0; row < 4; row++)
            {
                for (int i = 0; i < around; i++)
                {
                    float a = (i + row % 2 * 0.5f) * Mathf.PI * 2f / around, y = row * 0.22f;
                    var way = new Vector3(Mathf.Cos(a), 0f, Mathf.Sin(a));
                    Vector3 p = way * (0.92f + Next(-0.02f, 0.02f));
                    Fine(row == 3 ? Part.Rock : Part.StoneWall).Beam(p + Vector3.up * y, p + Vector3.up * (y + 0.215f), 0.47f, row == 3 ? 0.36f : 0.3f, way, Tone(1.05f, 0.16f), Next(0f, 5f), 0.97f);
                }
            }

            Fine(Part.Opening).Log(Vector3.zero, Vector3.up * 0.4f, 0.8f, 0.8f, 18, Tone(1f));
            foreach (float x in new[] { -1f, 1f })
            {
                Post(new Vector3(x * 1.02f, 0f, 0f), 2.5f, 0.15f);
                Beam(new Vector3(x * 1.02f, 2.45f, -0.75f), new Vector3(x * 1.02f, 2.45f, 0.75f), 0.12f, 0.12f, Vector3.up, Tone(1f));
                Beam(new Vector3(x * 1.02f, 1.75f, 0f), new Vector3(x * 1.02f, 2.4f, 0.55f), 0.09f, 0.09f, Vector3.right, Tone(1f));
                Beam(new Vector3(x * 1.02f, 1.75f, 0f), new Vector3(x * 1.02f, 2.4f, -0.55f), 0.09f, 0.09f, Vector3.right, Tone(1f));
                RoofTruss(x * 1.02f, 2.5f, 0.75f, 0.75f);
            }

            Fine(Part.Bark).Log(new Vector3(-1.1f, 1.62f, 0f), new Vector3(1.2f, 1.62f, 0f), 0.085f, 0.085f, 10, Tone(1.2f), Next(0f, 9f));
            Fine(Part.Iron).Log(new Vector3(1.2f, 1.62f, 0f), new Vector3(1.24f, 1.32f, 0f), 0.016f, 0.016f, 6, Dye(Color.white));
            Fine(Part.Iron).Log(new Vector3(1.24f, 1.32f, 0f), new Vector3(1.46f, 1.32f, 0f), 0.016f, 0.02f, 6, Dye(Color.white));
            Fine(Part.Goods).Log(new Vector3(0.05f, 1.6f, 0f), new Vector3(0.05f, 1.2f, 0f), 0.012f, 0.012f, 6, Dye(new Color(0.6f, 0.5f, 0.34f), 0f));
            Fine(Part.Timber).Lathe(new Vector3(0.05f, 0.92f, 0f), new[] { new Vector2(0.01f, 0f), new Vector2(0.13f, 0f), new Vector2(0.16f, 0.26f), new Vector2(0.14f, 0.26f), new Vector2(0.11f, 0.05f) }, 12, Tone(1.4f));
            GableRoof(Part.WoodPlanks, new Vector3(0f, 2.5f, 0f), Vector3.right, 2.1f, 1.5f, 0.75f, 0.28f, 0.22f);
            AtTown();
            _colStone.Cylinder(at, Vector3.up, 1.08f, 1.08f, 2.5f, 10);
        }

        protected void BuildCart(Vector3 at, float yaw)
        {
            Quaternion rot = Quaternion.Euler(0f, yaw, 0f);
            At(at, rot);
            Deck(0.8f, 0.72f, 1.4f, 1.05f);
            foreach (float x in new[] { -1f, 1f })
            {
                Beam(new Vector3(x * 0.5f, 0.71f, -1.45f), new Vector3(x * 0.5f, 0.71f, 1.45f), 0.11f, 0.12f, Vector3.up, Tone(1f));
                Fine(Part.Bark).Log(new Vector3(x * 0.52f, 0.68f, 1.3f), new Vector3(x * 0.36f, 0.12f, 3.35f), 0.05f, 0.038f, 8, Tone(1.35f), Next(0f, 9f));
                foreach (float y in new[] { 0.96f, 1.13f, 1.3f })
                {
                    Fine(Part.WoodPlanks).Beam(new Vector3(x * (0.74f + (y - 0.8f) * 0.18f), y, -1.42f), new Vector3(x * (0.74f + (y - 0.8f) * 0.18f), y, 1.42f), 0.14f, 0.03f, Vector3.right, Tone(1.1f, 0.15f), Next(0f, 9f));
                }

                for (float z = -1.3f; z < 1.4f; z += 0.65f)
                {
                    Beam(new Vector3(x * 0.76f, 0.75f, z), new Vector3(x * 0.88f, 1.42f, z), 0.06f, 0.05f, Vector3.right, Tone(1f));
                }
            }

            foreach (float z in new[] { -1.4f, 1.4f })
            {
                foreach (float y in new[] { 0.96f, 1.13f, 1.3f })
                {
                    Fine(Part.WoodPlanks).Beam(new Vector3(-0.74f, y, z), new Vector3(0.74f, y, z), 0.14f, 0.03f, Vector3.forward, Tone(1.1f, 0.15f), Next(0f, 9f));
                }
            }

            foreach (float z in new[] { -0.85f, 0.85f })
            {
                Beam(new Vector3(-0.98f, 0.56f, z), new Vector3(0.98f, 0.56f, z), 0.1f, 0.1f, Vector3.up, Tone(1f));
                foreach (float x in new[] { -0.95f, 0.95f })
                {
                    AddSpokedWheel(at + rot * new Vector3(x, 0.56f, z), rot * Vector3.right, 0.56f, 0.075f, 10, Mesh(Part.Timber), Mesh(Part.Iron));
                }
            }

            Sack(new Vector3(-0.3f, 0.83f, -0.9f), 0.62f, false);
            Sack(new Vector3(0.28f, 0.83f, -0.75f), 0.56f, false);
            Sack(new Vector3(-0.1f, 0.83f, -0.35f), 0.6f, false);
            Cask(new Vector3(0.25f, 0.83f, 0.5f), 0.78f);
            Crate(new Vector3(-0.35f, 0.83f, 0.65f), 8f, 0.5f, 0.42f);
            AtTown();
            _colWood.Box(at + Vector3.up * 0.75f, new Vector3(2f, 1.5f, 3f), rot);
        }

        protected static void AddSpokedWheel(Vector3 center, Vector3 axle, float radius, float width, int spokes,
            MeshBuilder wood, MeshBuilder iron)
        {
            axle.Normalize();
            Vector3 up = Mathf.Abs(axle.y) > 0.9f ? Vector3.forward : Vector3.up;
            Vector3 u = Vector3.Cross(axle, up).normalized;
            Vector3 v = Vector3.Cross(axle, u);

            wood.Cylinder(center - axle * (width * 0.65f), axle, radius * 0.22f, radius * 0.22f, width * 1.3f, 8);
            const int segs = 22;
            for (int i = 0; i < segs; i++)
            {
                float a0 = i * Mathf.PI * 2f / segs;
                float a1 = (i + 1) * Mathf.PI * 2f / segs;
                Vector3 p0 = center + (u * Mathf.Cos(a0) + v * Mathf.Sin(a0)) * radius;
                Vector3 p1 = center + (u * Mathf.Cos(a1) + v * Mathf.Sin(a1)) * radius;
                Vector3 seg = p1 - p0;
                Vector3 mid = (p0 + p1) * 0.5f;
                Vector3 radial = (mid - center).normalized;
                Quaternion q = Quaternion.LookRotation(seg.normalized, radial);
                wood.Box(mid - radial * 0.04f, new Vector3(width, 0.08f, seg.magnitude + 0.02f), q);
                iron.Box(mid + radial * 0.01f, new Vector3(width + 0.01f, 0.025f, seg.magnitude + 0.02f), q);
            }

            for (int i = 0; i < spokes; i++)
            {
                float a = i * Mathf.PI * 2f / spokes;
                Vector3 dir = u * Mathf.Cos(a) + v * Mathf.Sin(a);
                wood.Cylinder(center, dir, 0.03f, 0.026f, radius - 0.04f, 5, caps: false);
            }
        }
    }
}
