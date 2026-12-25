using MedievalCombat.Combat;
using UnityEngine;
using L = MedievalCombat.Arena.TownLayout;

namespace MedievalCombat.Arena
{
    /// <summary>Piers, longships, rowing boats and the ice drifting in the fjord.</summary>
    public sealed partial class VikingTown
    {
        private void BuildHarbour()
        {
            foreach (L.Pier pier in L.Piers)
            {
                BuildPier(pier);
            }

            Moor(L.Piers[0], 0.72f, -1f, 0);
            Moor(L.Piers[1], 0.7f, 1f, 1);
            Moor(L.Piers[1], 0.76f, -1f, 2);
            Moor(L.Piers[2], 0.7f, 1f, 3);
            Moor(L.Piers[3], 0.68f, -1f, 4);
            LongShip(128f, 92f, 160f, 5);
            LongShip(-34f, -128f, 25f, 6);

            foreach ((float x, float z, float yaw) in new[] { (20f, -66f, 40f), (62f, -60f, -30f), (57f, -54f, 70f), (98f, 74f, 100f), (24f, -72f, 10f), (-8f, -86f, 120f) })
            {
                if (L.Inland(x, z) < -3f)
                {
                    At(new Vector3(x, L.SeaLevel, z), Quaternion.Euler(0f, yaw, Next(-2f, 2f)));
                    Hull(5.2f, 1.6f, 0.62f, 0.18f, 4, 0.55f, Tone(1.15f, 0.2f, 0.5f, 0.05f));
                    Thwarts(5.2f, 1.6f, 0.3f, 3);
                }
            }

            // Drawn up on the pebbles.
            foreach ((float x, float yaw) in new[] { (16f, 80f), (27f, 110f), (59.3f, 75f), (66f, 95f), (92f, 70f) })
            {
                float z = -20f;
                while (L.Inland(x, z) > 5.5f && z > -80f)
                {
                    z -= 0.5f;
                }

                At(new Vector3(x, L.Height(x, z) + 0.2f, z), Quaternion.Euler(0f, yaw, 0f) * Quaternion.Euler(9f, 0f, 8f));
                Hull(5.2f, 1.6f, 0.62f, 0.18f, 4, 0.55f, Tone(1.1f, 0.2f, 0.9f, 0.05f));
                Thwarts(5.2f, 1.6f, 0.3f, 3);
                Solid().Box(new Vector3(-2.2f, -0.3f, -0.7f), new Vector3(2.2f, 0.65f, 0.7f), Plain);
            }

            BuildIce();
        }

        private void BuildPier(L.Pier pier)
        {
            Vector2 way = pier.To - pier.From;
            float length = way.magnitude;
            way /= length;
            At(new Vector3(pier.From.x, 0f, pier.From.y), Quaternion.Euler(0f, Mathf.Atan2(-way.y, way.x) * Mathf.Rad2Deg, 0f));
            float deck = L.PierHeight;
            int boards = Mathf.RoundToInt(length / 0.27f);
            for (int i = 0; i < boards; i++)
            {
                float x = (i + 0.5f) * length / boards;
                Vector2 p = pier.From + way * x;
                if (L.Height(p.x, p.y) > deck + 0.1f)
                {
                    continue; // under the bank
                }

                float a = Next(0f, 0.14f), b = Next(0f, 0.14f), y = deck - 0.04f + Next(-0.012f, 0.012f);
                Mesh(Part.Planks).Beam(new Vector3(x, y, -pier.Half - a), new Vector3(x + Next(-0.02f, 0.02f), y, pier.Half + b), 0.245f, 0.07f, Vector3.up, Tone(1.05f, 0.18f, 0.55f), Next(0f, 9f));
            }

            foreach (float side in new[] { -1f, 1f })
            {
                Mesh(Part.Wood).Beam(new Vector3(0f, deck - 0.2f, side * (pier.Half - 0.25f)), new Vector3(length, deck - 0.2f, side * (pier.Half - 0.25f)), 0.2f, 0.24f, Vector3.up, Tone(0.75f), Next(0f, 5f));
                int posts = Mathf.RoundToInt(length / 3.6f);
                for (int i = 1; i <= posts; i++)
                {
                    float x = i * length / posts - 0.2f;
                    Vector2 p = pier.From + way * x;
                    float bed = L.Height(p.x, p.y);
                    if (bed > deck - 0.15f)
                    {
                        continue;
                    }

                    bool tall = i % 3 == 0 || i == posts;
                    float top = deck + (tall ? 0.95f : 0.12f), z = side * (pier.Half + 0.14f);
                    Mesh(Part.Bark).Log(new Vector3(x, bed - 0.6f, z), new Vector3(x + Next(-0.05f, 0.05f), top, z), 0.16f, 0.14f, 9, Tone(0.8f), Next(0f, 9f), 0f, Tone(1.4f, 0.1f, 1f));
                    Mesh(Part.Snow).Lathe(new Vector3(x, top - 0.01f, z), new[] { new Vector2(0.15f, 0f), new Vector2(0.11f, 0.07f), new Vector2(0.01f, 0.1f) }, 8, Plain);
                    if (tall)
                    {
                        for (int k = 0; k < 3; k++)
                        {
                            Mesh(Part.Wool).Log(new Vector3(x, top - 0.34f + k * 0.055f, z), new Vector3(x, top - 0.29f + k * 0.055f, z), 0.17f, 0.17f, 9, Dyed(0.62f, 0.5f, 0.34f, 0.2f));
                        }

                        Solid().Box(new Vector3(x - 0.13f, deck, z - 0.13f), new Vector3(x + 0.13f, top, z + 0.13f), Plain);
                    }
                }
            }

            Solid().Box(new Vector3(0f, deck - 0.3f, -pier.Half), new Vector3(length, deck, pier.Half), Plain);
            float end = length - 1.6f;
            Barrel(new Vector3(end, deck, pier.Half - 0.5f), 0.95f);
            Crate(new Vector3(end - 1f, deck, pier.Half - 0.5f), 10f, 0.7f, 0.55f, 0.6f);
            Sack(new Vector3(end - 1.8f, deck, pier.Half - 0.45f), 0.9f);
        }

        private void Moor(L.Pier pier, float along, float side, int number)
        {
            Vector2 way = (pier.To - pier.From).normalized, across = new Vector2(-way.y, way.x);
            Vector2 p = Vector2.Lerp(pier.From, pier.To, along) + across * (side * (pier.Half + 2.75f));
            LongShip(p.x, p.y, Mathf.Atan2(-way.y, way.x) * Mathf.Rad2Deg + (number % 2) * 180f, number);
        }

        // ------------------------------------------------------------------ ships

        /// <summary>Half the ship's beam where <paramref name="t"/> runs from stern (−1) to bow (1).</summary>
        private static float Beamy(float t) => Mathf.Pow(Mathf.Max(0f, 1f - Mathf.Pow(Mathf.Abs(t), 2.5f)), 0.75f);

        /// <summary>
        /// A clinker-built hull with its waterline at 0, bow at +X. Both ends sweep up by
        /// <paramref name="sheer"/> to the stems.
        /// </summary>
        private void Hull(float length, float beam, float side, float draught, int strakes, float sheer, Color32 tone)
        {
            float half = length * 0.5f;
            Vector3 P(float t, float v, float way)
            {
                float a = Mathf.Abs(t);
                float keel = -draught + (sheer * 0.75f + draught) * Mathf.Pow(a, 7f), rail = side + sheer * Mathf.Pow(a, 3.4f);
                float z = beam * 0.5f * Beamy(t) * Mathf.Pow(Mathf.Sin(Mathf.Clamp01(v) * Mathf.PI * 0.5f), 0.8f);
                return new Vector3(t * half, Mathf.Lerp(keel, rail, Mathf.Pow(v, 1.35f)), way * z);
            }

            int along = Mathf.CeilToInt(length * 1.6f);
            foreach (float way in new[] { -1f, 1f })
            {
                for (int s = 0; s < strakes; s++)
                {
                    // Each strake laps over the one below it.
                    float v0 = (float)s / strakes, v1 = (s + 1.12f) / strakes, shift = Next(0f, 5f);
                    Color c = tone;
                    c *= Next(0.9f, 1.1f);
                    c.a = 0.15f;
                    Color32 mine = c;
                    Vector3 Lap(float u, float v, float off) => P(u * 2f - 1f, Mathf.Lerp(v0, v1, v), way) + new Vector3(0f, 0f, way * (off + (1f - v) * 0.028f) * Beamy(u * 2f - 1f));
                    Mesh(Part.Planks).Surface(along, 1, (u, v) => Lap(u, v, 0f), (_, __) => mine, way > 0f, new Vector2(shift, s * 0.3f));
                    Mesh(Part.Planks).Surface(along, 1, (u, v) => Lap(u, v, -0.04f), (_, __) => mine, way < 0f, new Vector2(shift, s * 0.3f));
                }

                for (int i = 0; i < along; i++)
                {
                    float t0 = (float)i / along * 2f - 1f, t1 = (i + 1f) / along * 2f - 1f;
                    Mesh(Part.Wood).Beam(P(t0, 1f, way) + Vector3.up * 0.02f, P(t1, 1f, way) + Vector3.up * 0.02f, 0.1f, 0.09f, Vector3.up, Tone(0.85f, 0.05f, 0.9f), i);
                }
            }

            // Keel and stems.
            const int parts = 26;
            for (int i = 0; i < parts; i++)
            {
                Mesh(Part.Wood).Beam(P((float)i / parts * 2f - 1f, 0f, 1f), P((i + 1f) / parts * 2f - 1f, 0f, 1f), 0.12f, 0.16f, Vector3.forward, Tone(0.75f, 0.03f, 0f), i);
            }
        }

        private void Thwarts(float length, float beam, float height, int count)
        {
            for (int i = 0; i < count; i++)
            {
                float t = Mathf.Lerp(-0.5f, 0.5f, count == 1 ? 0.5f : (float)i / (count - 1)), z = beam * 0.5f * Beamy(t) * 0.92f;
                Mesh(Part.Planks).Beam(new Vector3(t * length * 0.5f, height, -z), new Vector3(t * length * 0.5f, height, z), 0.24f, 0.05f, Vector3.up, Tone(1f, 0.1f, 0.8f), i);
            }
        }

        private void LongShip(float x, float z, float yaw, int number)
        {
            const float length = 21f, beam = 4.2f, side = 0.95f, sheer = 1.5f, half = length * 0.5f;
            At(new Vector3(x, L.SeaLevel, z), Quaternion.Euler(Next(-1.5f, 1.5f), yaw, Next(-0.6f, 0.6f)));
            Hull(length, beam, side, 0.55f, 8, sheer, Tone(0.95f, 0.15f, 0.2f, 0.08f));

            // Deck, thwarts and the snow that fell on them.
            Vector3 Deck(float u, float v)
            {
                float t = Mathf.Lerp(-0.86f, 0.86f, u);
                return new Vector3(t * half, 0.2f + 0.5f * Mathf.Pow(Mathf.Abs(t), 4f), Mathf.Lerp(-1f, 1f, v) * beam * 0.5f * Beamy(t) * 0.86f);
            }

            Mesh(Part.Planks).Surface(30, 4, Deck, (_, __) => Tone(0.95f, 0.05f, 0.75f));
            for (int i = 0; i < 11; i++)
            {
                float t = Mathf.Lerp(-0.66f, 0.66f, i / 10f), wide = beam * 0.5f * Beamy(t) * 0.93f;
                Mesh(Part.Planks).Beam(new Vector3(t * half, 0.62f, -wide), new Vector3(t * half, 0.62f, wide), 0.26f, 0.06f, Vector3.up, Tone(1f, 0.1f, 0.9f), i);
            }

            // Shields along the rail.
            for (int i = 0; i < 14; i++)
            {
                float t = Mathf.Lerp(-0.62f, 0.62f, i / 13f);
                foreach (float way in new[] { -1f, 1f })
                {
                    RoundShield(new Vector3(t * half, side + sheer * Mathf.Pow(Mathf.Abs(t), 3.4f) - 0.02f, way * (beam * 0.5f * Beamy(t) + 0.09f)), Quaternion.LookRotation(Vector3.forward * way), (i + number) % 2 == 0);
                }
            }

            // The stems rise into a dragon's head and a curled tail.
            foreach (float end in new[] { -1f, 1f })
            {
                Vector3 before = new Vector3(end * (half - 0.1f), side + sheer - 0.4f, 0f);
                const int parts = 7;
                for (int i = 1; i <= parts; i++)
                {
                    float s = (float)i / parts;
                    var next = new Vector3(end * (half - 0.1f + 0.75f * Mathf.Sin(s * 1.7f)), side + sheer - 0.4f + 2f * s, 0f);
                    Mesh(Part.Wood).Beam(before, next + (next - before) * 0.12f, 0.42f - 0.12f * s, 0.2f, Vector3.forward, Tone(0.75f, 0.03f, 0.3f, 0.12f), i);
                    before = next;
                }

                if (end > 0f)
                {
                    Beast(before + Vector3.down * 0.1f, Quaternion.identity, 1f, 0.72f, Tone(0.75f, 0f, 0.3f, 0.12f));
                }
                else
                {
                    for (int i = 0; i < 9; i++)
                    {
                        float a0 = i * 0.6f, a1 = (i + 1.1f) * 0.6f, r0 = 0.42f - i * 0.04f, r1 = r0 - 0.04f;
                        Vector3 centre = before + new Vector3(0.42f, 0f, 0f);
                        Mesh(Part.Wood).Beam(centre + new Vector3(-Mathf.Cos(a0), Mathf.Sin(a0), 0f) * r0, centre + new Vector3(-Mathf.Cos(a1), Mathf.Sin(a1), 0f) * r1, 0.2f - i * 0.013f, 0.16f, Vector3.forward, Tone(0.75f, 0f, 0.3f, 0.12f), i);
                    }
                }
            }

            // Mast, yard with the furled sail, stays.
            const float mast = 9.6f, yard = 7.9f;
            Mesh(Part.Wood).Log(new Vector3(0.4f, 0.1f, 0f), new Vector3(0.4f, mast, 0f), 0.15f, 0.09f, 11, Tone(1.1f, 0.05f, 0.4f, 0.1f));
            Mesh(Part.Wood).Log(new Vector3(0.55f, yard, -4.6f), new Vector3(0.55f, yard, 4.6f), 0.085f, 0.085f, 9, Tone(1f, 0.05f, 0.4f, 0.1f));
            Color32 white = Dyed(0.88f, 0.82f, 0.7f, 0.8f), red = Dyed(0.62f, 0.12f, 0.09f, 0.8f);
            float noise = Next(0f, 99f);
            Mesh(Part.Wool).Surface(44, 10, (u, v) =>
            {
                float at = Mathf.Lerp(-4.35f, 4.35f, u), a = v * Mathf.PI * 2f;
                float lashed = 0.72f + 0.28f * Mathf.Abs(Mathf.Sin(u * Mathf.PI * 7f)), r = (0.2f + 0.12f * L.Noise(at, v * 2f, 0.5f, noise)) * lashed * Mathf.Min(1f, Mathf.Min(u, 1f - u) * 14f + 0.15f);
                return new Vector3(0.55f + Mathf.Cos(a) * r, yard - 0.24f + Mathf.Sin(a) * r * 1.25f, at);
            }, (u, _) => Mathf.FloorToInt(u * 11.999f) % 2 == 0 ? red : white);
            for (int i = 1; i < 7; i++)
            {
                float at = Mathf.Lerp(-4.35f, 4.35f, i / 7f);
                Mesh(Part.Wool).Log(new Vector3(0.55f, yard - 0.25f, at - 0.03f), new Vector3(0.55f, yard - 0.25f, at + 0.03f), 0.26f, 0.26f, 9, Dyed(0.45f, 0.36f, 0.25f, 0.3f));
            }

            foreach (Vector3 foot in new[]
                     {
                         new Vector3(half - 0.6f, side + sheer - 0.2f, 0f), new Vector3(-half + 0.6f, side + sheer - 0.2f, 0f), new Vector3(-1.4f, side, 1.95f), new Vector3(-1.4f, side, -1.95f),
                         new Vector3(1.9f, side, 1.95f), new Vector3(1.9f, side, -1.95f),
                     })
            {
                Mesh(Part.Wool).Log(new Vector3(0.4f, mast - 0.25f, 0f), foot, 0.018f, 0.018f, 5, Dyed(0.4f, 0.33f, 0.24f, 0f));
            }

            // Oars shipped along the middle, and the steering oar at the quarter.
            for (int i = 0; i < 6; i++)
            {
                float at = -0.55f + i * 0.22f;
                Mesh(Part.Wood).Log(new Vector3(-3.6f, 0.75f + (i % 2) * 0.07f, at), new Vector3(1.7f, 0.75f + (i % 2) * 0.07f, at + 0.1f), 0.035f, 0.03f, 6, Tone(1.2f, 0.1f, 0.7f, 0.08f));
            }

            Mesh(Part.Wood).Beam(new Vector3(-half * 0.8f, 2f, 1.15f), new Vector3(-half * 0.84f, -0.9f, 1.3f), 0.3f, 0.06f, Vector3.forward, Tone(0.9f));
            Solid().Box(new Vector3(-half * 0.85f, -0.5f, -beam * 0.42f), new Vector3(half * 0.85f, side, beam * 0.42f), Plain);
        }

        // ------------------------------------------------------------------ ice

        private void BuildIce()
        {
            for (int i = 0; i < 900; i++)
            {
                // Thick along the shore, scattered farther out.
                float x = Next(-120f, 235f), z = Next(-190f, 125f), inland = L.Inland(x, z);
                float chance = Mathf.Exp(-Mathf.Max(0f, -inland - 4f) / 26f) * (0.35f + 0.9f * L.Noise(x, z, 28f, 71f));
                float size = Next(0.5f, 1f) * Next(0.8f, 3.1f);
                if (inland > -1.5f - size || Next(0f, 1f) > chance || AmongShips(x, z, size + 0.8f))
                {
                    continue;
                }

                At(new Vector3(x, L.SeaLevel, z), Quaternion.Euler(Next(-1.2f, 1.2f), Next(0f, 360f), Next(-1.2f, 1.2f)));
                int n = _random.Next(6, 10);
                var rim = new Vector3[n];
                for (int k = 0; k < n; k++)
                {
                    float a = -k * Mathf.PI * 2f / n;
                    rim[k] = new Vector3(Mathf.Cos(a), 0f, Mathf.Sin(a) * 0.8f) * (size * Next(0.75f, 1.1f));
                }

                TownMesh ice = Mesh(Part.Ice);
                float top = Next(0.06f, 0.2f);
                for (int k = 0; k < n; k++)
                {
                    Vector3 a = rim[k], b = rim[(k + 1) % n], up = Vector3.up * top;
                    int v = ice.Vertex(up * 1.2f, Vector3.up, Vector2.zero, Plain);
                    ice.Vertex(a * 0.93f + up, Vector3.up, new Vector2(a.x, a.z), Plain);
                    ice.Vertex(b * 0.93f + up, Vector3.up, new Vector2(b.x, b.z), Plain);
                    ice.Triangle(v, v + 1, v + 2);
                    ice.Quad(a * 0.93f + up, a + Vector3.down * 0.25f, b + Vector3.down * 0.25f, b * 0.93f + up, TownMesh.Paint(new Color(0.75f, 0.95f, 1.05f), 0f));
                }
            }
        }

        private static bool AmongShips(float x, float z, float gap)
        {
            var p = new Vector2(x, z);
            foreach (L.Pier pier in L.Piers)
            {
                Vector2 way = pier.To - pier.From;
                float t = Mathf.Clamp01(Vector2.Dot(p - pier.From, way) / way.sqrMagnitude);
                if (Vector2.Distance(p, pier.From + way * t) < pier.Half + 5.2f + gap)
                {
                    return true;
                }
            }

            return Vector2.Distance(p, new Vector2(128f, 92f)) < 11f + gap || Vector2.Distance(p, new Vector2(-34f, -128f)) < 11f + gap;
        }
    }
}
