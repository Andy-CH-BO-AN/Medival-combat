using System;
using UnityEngine;
using L = MedievalCombat.Arena.MedievalTownLayout;

namespace MedievalCombat.Arena
{
    /// <summary>Gardens, fences and livestock.</summary>
    public sealed partial class MedievalTown
    {
        private void BuildFarmsAndPastures()
        {
            Garden(new Vector3(-25.5f, 0f, -24.5f), 20f, 7.2f, 4.8f);
            Garden(new Vector3(31.5f, 0f, -1.2f), 12f, 5.4f, 4.4f);
            Garden(new Vector3(-33.5f, 0f, 18.5f), -22f, 5.8f, 4.2f);

            // The sheep pen inside the south-east palisade.
            Vector3 a = new Vector3(11.5f, 0f, -33.5f), b = new Vector3(23.5f, 0f, -32.2f), c = new Vector3(24.8f, 0f, -24.5f), d = new Vector3(12.2f, 0f, -25.2f);
            BuildFenceRun(a, b);
            BuildFenceRun(b, c);
            BuildFenceRun(c, d);
            BuildFenceRun(d, a);
            for (int i = 0; i < 9; i++)
            {
                Sheep(new Vector3(13.6f + i % 3 * 3.6f + Next(-0.9f, 0.9f), 0f, -31.6f + i / 3 * 2.4f + Next(-0.6f, 0.6f)), Next(0f, 360f));
            }

            BuildFenceRun(new Vector3(-28f, 0f, -43f), new Vector3(-56f, 0f, -78f));
            BuildFenceRun(new Vector3(34f, 0f, -40f), new Vector3(64f, 0f, -76f));
            BuildFenceRun(new Vector3(-52f, 0f, -20f), new Vector3(-56f, 0f, 16f));

            var cattle = new (float x, float z, float yaw)[]
            {
                (66f, -32f, 40f), (72f, -27f, -25f), (75f, -38f, 120f), (62f, -44f, 80f),
                (74f, 26f, -40f), (80f, 30f, 15f), (76f, 36f, 110f), (85f, 24f, -85f),
            };
            foreach ((float x, float z, float yaw) in cattle)
            {
                if (L.RiverDistance(x, z) > L.RiverHalfWidth + L.BankWidth + 1.5f)
                {
                    Cow(new Vector3(x, Ground(x, z), z), yaw);
                }
            }

            for (int i = 0; i < 9; i++)
            {
                float x = Next(-84f, -62f), z = Next(28f, 52f);
                if (L.RoadGap(x, z) > 1f)
                {
                    Sheep(new Vector3(x, Ground(x, z), z), Next(0f, 360f));
                }
            }
        }

        /// <summary>Raised beds edged with boards, cabbages and onions in rows.</summary>
        private void Garden(Vector3 center, float yaw, float width, float depth)
        {
            Quaternion turn = Quaternion.Euler(0f, yaw, 0f);
            Stand(center, yaw, width, depth, soil: true);
            At(center, turn);
            int beds = Mathf.Max(2, Mathf.RoundToInt(depth / 1.5f));
            float each = depth / beds;
            for (int k = 0; k < beds; k++)
            {
                float z = -depth * 0.5f + each * (k + 0.5f), half = each * 0.5f - 0.22f, wide = width * 0.5f - 0.15f, wave = Next(0f, 90f);
                Sheet(Fine(Part.DirtDark), Mathf.CeilToInt(wide * 5f), 6, (u, v) =>
                {
                    float x = Mathf.Lerp(-wide, wide, u), off = v * 2f - 1f;
                    return new Vector3(x, 0.12f * (1f - off * off * off * off) + 0.07f * L.Noise(x + wave, off, 0.35f), z + off * half);
                }, Tone(1f, 0.08f, 0.4f), Vector3.up);
                foreach (float side in new[] { -1f, 1f })
                {
                    Beam(new Vector3(-wide, 0.07f, z + side * (half + 0.02f)), new Vector3(wide, 0.07f, z + side * (half + 0.02f)), 0.2f, 0.04f, Vector3.forward, Tone(1.1f));
                }

                bool cabbages = k % 2 == 0;
                for (float x = -wide + 0.3f; x < wide - 0.15f; x += cabbages ? 0.5f : 0.22f)
                {
                    foreach (float row in new[] { -half * 0.5f, half * 0.5f })
                    {
                        var at = new Vector3(x + Next(-0.05f, 0.05f), 0.14f, z + row + Next(-0.03f, 0.03f));
                        if (cabbages)
                        {
                            Cabbage(at, Next(0.13f, 0.2f));
                        }
                        else
                        {
                            Sprouts(at, Next(0.2f, 0.34f));
                        }
                    }
                }
            }

            AtTown();
            Vector3 X = turn * Vector3.right * (width * 0.5f + 0.25f), Z = turn * Vector3.forward * (depth * 0.5f + 0.25f);
            Wattle(center - X - Z, center + X - Z);
            Wattle(center + X - Z, center + X + Z);
            Wattle(center + X + Z, center - X + Z);
        }

        private void Cabbage(Vector3 at, float size)
        {
            Color green = new Color(0.4f, 0.56f, 0.3f) * Next(0.8f, 1.15f);
            Fine(Part.Goods).Stone(at + Vector3.up * size * 0.7f, Vector3.one * (size * 0.72f), Next(0f, 90f), Dye(green * 1.2f, 0.3f), 5, 0.15f);
            for (int i = 0; i < 7; i++)
            {
                Quaternion q = Quaternion.Euler(0f, i * 51f + Next(-12f, 12f), 0f);
                float reach = size * Next(1f, 1.45f), lift = size * Next(0.6f, 1.1f), half = size * 0.62f;
                Color32 tone = Dye(green * Next(0.8f, 1.05f), 0.3f);
                Vector3 Leaf(float u, float v) => at + q * new Vector3((u - 0.5f) * 2f * half * Mathf.Sin((0.12f + v * 0.8f) * Mathf.PI), lift * Mathf.Sin(v * 2.1f) + 0.18f * half * Mathf.Abs(u - 0.5f) * 2f, reach * v);
                Sheet(Fine(Part.Goods), 3, 4, Leaf, tone, Vector3.up);
                Sheet(Fine(Part.Goods), 3, 4, Leaf, tone, Vector3.down);
            }
        }

        private void Sprouts(Vector3 at, float tall)
        {
            Color green = new Color(0.36f, 0.52f, 0.22f) * Next(0.8f, 1.2f);
            for (int i = 0; i < 6; i++)
            {
                Vector3 lean = Quaternion.Euler(0f, i * 60f + Next(-20f, 20f), 0f) * Vector3.forward * (tall * Next(0.15f, 0.45f));
                Fine(Part.Goods).Beam(at, at + Vector3.up * (tall * Next(0.75f, 1f)) + lean, 0.014f, 0.006f, lean, Dye(green, 0.2f), 0f, 0.2f);
            }
        }

        // ------------------------------------------------------------------ fences

        /// <summary>Split rails on rough posts, no two alike.</summary>
        private void BuildFenceRun(Vector3 start, Vector3 end, float height = 1.05f)
        {
            float length = Vector2.Distance(new Vector2(start.x, start.z), new Vector2(end.x, end.z));
            int spans = Mathf.Max(1, Mathf.RoundToInt(length / 2.5f));
            Vector3 along = (end - start).normalized, aside = Vector3.Cross(Vector3.up, along);
            Vector3 On(float t)
            {
                Vector3 p = Vector3.Lerp(start, end, t);
                p.y = Ground(p.x, p.z);
                return p;
            }

            for (int i = 0; i <= spans; i++)
            {
                Vector3 p = On(i / (float)spans);
                bool road = L.RoadGap(p.x, p.z) < 0.6f;
                if (!road)
                {
                    Fine(Part.Bark).Log(p + Vector3.down * 0.2f, p + new Vector3(Next(-0.05f, 0.05f), height + Next(-0.05f, 0.14f), Next(-0.05f, 0.05f)), Next(0.06f, 0.08f), Next(0.05f, 0.07f), 7,
                        Tone(0.95f, 0.2f), Next(0f, 9f), 0.04f, Tone(1.8f, 0.1f));
                }

                if (i == spans)
                {
                    break;
                }

                Vector3 q = On((i + 1f) / spans);
                if (road || L.RoadGap(q.x, q.z) < 0.6f)
                {
                    continue; // where a road goes through
                }

                foreach (float y in new[] { 0.82f, 0.42f })
                {
                    float hand = (i & 1) == 0 ? 0.07f : -0.07f;
                    Beam(p + aside * hand - along * 0.12f + Vector3.up * (height * y + Next(-0.05f, 0.05f)), q + aside * hand + along * 0.12f + Vector3.up * (height * y + Next(-0.05f, 0.05f)),
                        Next(0.075f, 0.11f), 0.05f, aside, Tone(1.25f, 0.18f), Next(0.7f, 1f));
                }

                Vector3 middle = (p + q) * 0.5f, flat = q - p;
                flat.y = 0f;
                _colWood.Box(middle + Vector3.up * (height * 0.5f), new Vector3(flat.magnitude, height, 0.16f), Quaternion.LookRotation(Vector3.Cross(flat, Vector3.up), Vector3.up));
            }
        }

        /// <summary>A low hurdle of woven hazel.</summary>
        private void Wattle(Vector3 start, Vector3 end)
        {
            Vector3 along = (end - start).normalized, aside = Vector3.Cross(Vector3.up, along);
            float length = Vector3.Distance(start, end);
            int stakes = Mathf.Max(2, Mathf.RoundToInt(length / 0.45f));
            for (int i = 0; i <= stakes; i++)
            {
                Vector3 p = Vector3.Lerp(start, end, i / (float)stakes);
                Fine(Part.Bark).Log(p, p + Vector3.up * Next(0.66f, 0.8f), 0.024f, 0.018f, 5, Tone(1f, 0.2f), Next(0f, 9f), 0.03f);
            }

            for (int row = 0; row < 9; row++)
            {
                float hand = row % 2 == 0 ? 1f : -1f, y = 0.08f + row * 0.065f;
                int steps = stakes * 2;
                Vector3 On(float u, float v)
                {
                    float a = v * Mathf.PI * 2f, s = u * stakes;
                    return Vector3.Lerp(start, end, u) + aside * (hand * 0.03f * Mathf.Cos(s * Mathf.PI) + 0.016f * Mathf.Cos(a)) + Vector3.up * (y + 0.028f * Mathf.Sin(a));
                }

                Sheet(Fine(Part.Bark), steps, 4, On, Tone(1.3f, 0.2f), On(0.5f, 0.5f) - (On(0.5f, 0f) + On(0.5f, 0.5f)) * 0.5f);
            }
        }

        // ------------------------------------------------------------------ livestock

        /// <summary>A rounded body through rings: centre height and place along Z, half width, half height.</summary>
        private void Loft(Part part, (float z, float y, float w, float h)[] rings, int sides, Func<Vector3, Color32> color, float lumps = 0f)
        {
            (float z, float y, float w, float h) At(float t)
            {
                float s = t * (rings.Length - 1);
                int i = Mathf.Min((int)s, rings.Length - 2);
                float f = s - i;
                var a = rings[Mathf.Max(0, i - 1)];
                var b = rings[i];
                var c = rings[i + 1];
                var d = rings[Mathf.Min(rings.Length - 1, i + 2)];
                float C(float p0, float p1, float p2, float p3) => p1 + 0.5f * f * (p2 - p0 + f * (2f * p0 - 5f * p1 + 4f * p2 - p3 + f * (3f * (p1 - p2) + p3 - p0)));
                return (C(a.z, b.z, c.z, d.z), C(a.y, b.y, c.y, d.y), Mathf.Max(0.002f, C(a.w, b.w, c.w, d.w)), Mathf.Max(0.002f, C(a.h, b.h, c.h, d.h)));
            }

            float seed = Next(0f, 300f);
            Vector3 On(float u, float v)
            {
                (float z, float y, float w, float h) = At(v);
                float a = u * Mathf.PI * 2f, push = 1f;
                if (lumps > 0f)
                {
                    push += lumps * (0.6f * L.Noise(a / (Mathf.PI * 2f) * 13f + seed, v * 13f, 1f) + 0.7f * L.Noise(a / (Mathf.PI * 2f) * 26f, v * 26f + seed, 1f) - 0.5f) * Mathf.Clamp01(u * 6f) * Mathf.Clamp01((1f - u) * 6f);
                }

                return new Vector3(Mathf.Sin(a) * w * push, y - Mathf.Cos(a) * h * push, z);
            }

            int along = (rings.Length - 1) * (lumps > 0f ? 8 : 3);
            Vector3 du = On(0.6f, 0.5f) - On(0.4f, 0.5f), dv = On(0.5f, 0.6f) - On(0.5f, 0.4f);
            Fine(part).Surface(sides, along, On, (u, v) => color(On(u, v)), Vector3.Dot(Vector3.Cross(dv, du), Vector3.up) < 0f);
        }

        private void Leg(Part part, Vector3 hip, float length, float thick, Color32 color, Color32 hoof)
        {
            Vector3 knee = hip + new Vector3(0f, -length * 0.5f, Next(-0.03f, 0.03f) * length * 2f), foot = new Vector3(hip.x * 0.95f, hip.y - length, hip.z + Next(-0.08f, 0.08f) * length);
            TownMesh mesh = Fine(part);
            mesh.Log(hip + Vector3.up * thick, knee, thick * 1.35f, thick * 0.62f, 9, color);
            mesh.Log(knee + Vector3.up * thick * 0.15f, foot + Vector3.up * thick * 0.7f, thick * 0.66f, thick * 0.5f, 9, color);
            Fine(Part.Goods).Log(foot + Vector3.up * thick * 0.75f, foot, thick * 0.55f, thick * 0.72f, 8, hoof);
        }

        private void Sheep(Vector3 at, float yaw)
        {
            At(at, Quaternion.Euler(0f, yaw, 0f));
            float white = Next(0.95f, 1.25f), size = Next(0.88f, 1.06f);
            bool dark = _detail.Next(3) == 0, grazing = _detail.Next(3) > 0;
            Color32 wool = Dye(new Color(white, white * 0.96f, white * 0.86f), 0.8f), face = Dye(dark ? new Color(0.16f, 0.14f, 0.12f) : new Color(0.85f, 0.78f, 0.68f), 0.4f);
            Loft(Part.Wool, new[]
            {
                (-0.5f * size, 0.62f, 0.02f, 0.02f), (-0.44f * size, 0.62f, 0.17f, 0.18f), (-0.22f * size, 0.62f, 0.26f, 0.26f), (0.1f * size, 0.61f, 0.27f, 0.26f),
                (0.34f * size, 0.65f, 0.22f, 0.23f), (0.48f * size, 0.72f, 0.12f, 0.14f), (0.52f * size, 0.76f, 0.02f, 0.02f),
            }, 52, _ => wool, 0.2f);
            float headY = grazing ? 0.2f : 0.86f, headZ = grazing ? 0.72f : 0.62f;
            Vector3 neck = new Vector3(0f, 0.72f, 0.38f * size), head = new Vector3(0f, headY, headZ * size);
            Vector3 reach = head - neck;
            Within(neck, Quaternion.LookRotation(reach, Vector3.up), () => Loft(Part.Wool, new[]
            {
                (-0.14f, 0f, 0.15f, 0.17f), (reach.magnitude * 0.3f, 0f, 0.14f, 0.165f), (reach.magnitude * 0.72f, 0f, 0.1f, 0.115f), (reach.magnitude * 0.98f, 0f, 0.075f, 0.08f), (reach.magnitude, 0f, 0.01f, 0.01f),
            }, 30, _ => wool, 0.2f));
            Within(head, Quaternion.Euler(grazing ? 62f : 24f, Next(-25f, 25f), 0f), () =>
            {
                Loft(Part.Goods, new[]
                {
                    (-0.09f, 0f, 0.02f, 0.02f), (-0.05f, 0.01f, 0.075f, 0.08f), (0.05f, 0f, 0.068f, 0.075f), (0.15f, -0.015f, 0.048f, 0.052f), (0.205f, -0.02f, 0.038f, 0.038f), (0.22f, -0.02f, 0.005f, 0.005f),
                }, 10, _ => face);
                Ears(0.06f, 0.05f, -0.01f, 0.1f, face);
            });
            foreach (float x in new[] { -0.13f, 0.13f })
            {
                foreach (float z in new[] { -0.32f, 0.26f })
                {
                    Leg(Part.Goods, new Vector3(x, 0.46f, z * size), 0.46f, 0.042f, face, Dye(new Color(0.12f, 0.1f, 0.09f), 0.3f));
                }
            }

            AtTown();
        }

        private void Ears(float x, float y, float z, float length, Color32 color)
        {
            foreach (float side in new[] { -1f, 1f })
            {
                Vector3 Ear(float u, float v) => new Vector3(side * (x + length * v), y + length * 0.15f * Mathf.Sin(v * 3f) - (u - 0.5f) * length * 0.55f * Mathf.Sin((0.15f + v * 0.8f) * Mathf.PI), z - length * 0.2f * v);
                Sheet(Fine(Part.Goods), 2, 4, Ear, color, Vector3.forward);
                Sheet(Fine(Part.Goods), 2, 4, Ear, color, Vector3.back);
            }
        }

        private void Cow(Vector3 at, float yaw)
        {
            At(at, Quaternion.Euler(0f, yaw, 0f));
            Color coat = _detail.Next(3) switch { 0 => new Color(0.62f, 0.36f, 0.2f), 1 => new Color(0.27f, 0.2f, 0.16f), _ => new Color(0.75f, 0.55f, 0.34f) };
            bool patched = _detail.Next(2) == 0, grazing = _detail.Next(5) > 1;
            float seed = Next(0f, 400f);
            Color32 Coat(Vector3 p)
            {
                float n = L.Noise(p.x + p.y * 0.8f + seed, p.z + p.y * 0.4f, 0.42f);
                Color c = patched && n > 0.55f ? new Color(1.12f, 1.05f, 0.94f) : coat * (0.85f + 0.3f * L.Noise(p.x + p.y + seed, p.z, 0.15f));
                return Dye(c * (p.y < 0.85f ? 0.85f : 1f), 0.6f);
            }

            Loft(Part.Hide, new[]
            {
                (-0.95f, 1.18f, 0.02f, 0.02f), (-0.9f, 1.18f, 0.2f, 0.26f), (-0.68f, 1.14f, 0.31f, 0.33f), (-0.25f, 1.07f, 0.37f, 0.39f), (0.2f, 1.05f, 0.36f, 0.39f),
                (0.55f, 1.1f, 0.29f, 0.38f), (0.82f, 1.17f, 0.18f, 0.29f), (0.95f, 1.2f, 0.02f, 0.02f),
            }, 20, Coat);
            Vector3 head = grazing ? new Vector3(0f, 0.36f, 1.34f) : new Vector3(0f, 1.46f, 1.36f), neck = new Vector3(0f, 1.2f, 0.72f);
            Vector3 way = head - neck;
            Within(neck, Quaternion.LookRotation(way, Vector3.up), () => Loft(Part.Hide, new[]
            {
                (-0.3f, -0.06f, 0.02f, 0.02f), (-0.2f, -0.05f, 0.15f, 0.2f), (0f, -0.03f, 0.17f, 0.24f), (way.magnitude * 0.35f, -0.01f, 0.145f, 0.21f), (way.magnitude * 0.7f, 0f, 0.12f, 0.17f), (way.magnitude, 0f, 0.105f, 0.125f), (way.magnitude + 0.08f, 0f, 0.02f, 0.02f),
            }, 12, p => Coat(p + Vector3.up)));
            Within(head, Quaternion.Euler(grazing ? 68f : 26f, Next(-20f, 20f), 0f), () =>
            {
                Color32 horn = Dye(new Color(1.1f, 1.02f, 0.85f), 0.3f), nose = Dye(new Color(0.5f, 0.36f, 0.32f), 0.2f);
                Loft(Part.Hide, new[]
                {
                    (-0.14f, 0.02f, 0.02f, 0.02f), (-0.1f, 0.03f, 0.12f, 0.12f), (0.04f, 0.02f, 0.125f, 0.13f), (0.2f, -0.01f, 0.09f, 0.1f), (0.33f, -0.03f, 0.078f, 0.078f), (0.38f, -0.03f, 0.03f, 0.03f),
                }, 12, p => Coat(p + Vector3.up));
                Fine(Part.Goods).Stone(new Vector3(0f, -0.03f, 0.37f), new Vector3(0.075f, 0.06f, 0.04f), 1f, nose, 5, 0f);
                Ears(0.1f, 0.06f, -0.03f, 0.17f, Coat(Vector3.up));
                foreach (float side in new[] { -1f, 1f })
                {
                    Vector3 root = new Vector3(side * 0.08f, 0.12f, -0.07f), bend = root + new Vector3(side * 0.13f, 0.06f, 0f);
                    Fine(Part.Goods).Log(root, bend, 0.026f, 0.02f, 7, horn);
                    Fine(Part.Goods).Log(bend, bend + new Vector3(side * 0.03f, 0.13f, 0.03f), 0.02f, 0.005f, 7, horn);
                }
            });
            foreach (float x in new[] { -0.2f, 0.2f })
            {
                foreach (float z in new[] { -0.68f, 0.58f })
                {
                    Leg(Part.Hide, new Vector3(z > 0f ? x * 0.78f : x, 0.88f, z), 0.88f, 0.082f, Coat(new Vector3(x, 0.5f, z)), Dye(new Color(0.14f, 0.12f, 0.1f), 0.3f));
                }
            }

            Color32 tail = Coat(new Vector3(0f, 1f, -0.9f));
            Fine(Part.Hide).Log(new Vector3(0f, 1.36f, -0.9f), new Vector3(0.02f, 0.95f, -1.02f), 0.035f, 0.022f, 7, tail);
            Fine(Part.Hide).Log(new Vector3(0.02f, 0.95f, -1.02f), new Vector3(0.03f, 0.5f, -1f), 0.022f, 0.045f, 7, Dye(coat * 0.6f, 0.5f), 0f, 0.05f);
            AtTown();
            _colWood.Box(at + Vector3.up * 0.8f, new Vector3(0.6f, 1.5f, 1.8f), Quaternion.Euler(0f, yaw, 0f));
        }
    }
}
