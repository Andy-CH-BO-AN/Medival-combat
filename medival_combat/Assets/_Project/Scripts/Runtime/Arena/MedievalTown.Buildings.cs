using System;
using MedievalCombat.AI;
using MedievalCombat.Characters;
using MedievalCombat.Combat;
using UnityEngine;
using L = MedievalCombat.Arena.MedievalTownLayout;

namespace MedievalCombat.Arena
{
    public sealed partial class MedievalTown
    {
        // ------------------------------------------------------------------ palisade, gates, towers, stone front wall

        /// <summary>Upright boards side by side from <paramref name="a"/> to <paramref name="b"/>, seen from both sides.</summary>
        private void BoardWall(Vector3 a, Vector3 b, float bottom, float top, float level = 1f, float ragged = 0.03f)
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
        private void Deck(float y, float halfWidth, float halfDepth, float level = 1f)
        {
            for (float x = -halfWidth; x < halfWidth - 0.03f;)
            {
                float wide = Mathf.Min(Next(0.18f, 0.28f), halfWidth - x);
                float cx = x + wide * 0.5f;
                Fine(Part.WoodPlanks).Beam(new Vector3(cx, y, -halfDepth + Next(-0.04f, 0.04f)), new Vector3(cx, y, halfDepth + Next(-0.04f, 0.04f)), wide - 0.012f, 0.06f, Vector3.up, Tone(level, 0.16f), Next(0f, 9f));
                x += wide;
            }
        }

        private void Post(Vector3 foot, float height, float thick, float level = 1f) =>
            Beam(foot + Vector3.down * 0.15f, foot + Vector3.up * height, thick, thick, Vector3.forward, Tone(level), 0.96f);

        private void BuildPalisade()
        {
            const int logs = 600;
            for (int i = 0; i < logs; i++)
            {
                float theta = i * Mathf.PI * 2f / logs;
                if (L.InGateGap(theta))
                {
                    continue;
                }

                Vector3 p = L.PalisadePoint(theta, Next(-0.03f, 0.03f));
                float h = L.PalisadeHeight + Next(-0.26f, 0.2f), r = Next(0.19f, 0.245f);
                var lean = new Vector3(Next(-0.05f, 0.05f), 0f, Next(-0.05f, 0.05f));
                Fine(Part.Bark).Log(p + Vector3.down * 0.25f, p + Vector3.up * h + lean, r, r * 0.9f, 10, Tone(0.95f, 0.2f), Next(0f, 9f), Next(0.34f, 0.55f), Tone(1.9f, 0.14f, 0.7f));
            }

            const int rails = 140;
            for (int i = 0; i < rails; i++)
            {
                float t0 = i * Mathf.PI * 2f / rails, t1 = (i + 1) * Mathf.PI * 2f / rails, mid = (t0 + t1) * 0.5f;
                if (L.InGateGap(mid, 0.2f))
                {
                    continue;
                }

                Vector3 p0 = L.PalisadePoint(t0), p1 = L.PalisadePoint(t1), n = L.PalisadeNormal(mid), along = (p1 - p0).normalized, middle = (p0 + p1) * 0.5f;
                foreach (float y in new[] { 1.1f, 2.35f })
                {
                    Beam(p0 - n * 0.27f - along * 0.1f + Vector3.up * (y + Next(-0.04f, 0.04f)), p1 - n * 0.27f + along * 0.1f + Vector3.up * (y + Next(-0.04f, 0.04f)), 0.16f, 0.12f, n, Tone(1f));
                }

                if (i % 3 == 0)
                {
                    Beam(p0 - n * 1.5f + Vector3.down * 0.1f, p0 - n * 0.33f + Vector3.up * 2.35f, 0.15f, 0.15f, along, Tone(1f));
                }

                _colWood.Box(middle + Vector3.up * (L.PalisadeHeight * 0.5f), new Vector3(Vector3.Distance(p0, p1) + 0.12f, L.PalisadeHeight + 0.4f, 0.55f), Quaternion.LookRotation(n, Vector3.up));
            }

            BuildSouthStoneWall();
            foreach (L.GateSpec gate in L.Gates)
            {
                BuildGatehouse(gate);
            }

            foreach (float deg in L.WatchtowerAnglesDeg)
            {
                BuildWatchtower(deg * Mathf.Deg2Rad);
            }
        }

        /// <summary>A rubble wall between two points: a mortared core, with rough stones along its top.</summary>
        private void RubbleWall(Vector3 a, Vector3 b, float height, float thick)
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

        private void BuildSouthStoneWall()
        {
            foreach ((float from, float to) in new[] { (-112f, -92f), (-79f, -58f) })
            {
                const int steps = 14;
                for (int i = 0; i < steps; i++)
                {
                    Vector3 a = L.PalisadePoint(Mathf.Lerp(from, to, i / (float)steps) * Mathf.Deg2Rad, 1.35f), b = L.PalisadePoint(Mathf.Lerp(from, to, (i + 1f) / steps) * Mathf.Deg2Rad, 1.35f);
                    RubbleWall(a, b, 1.4f + 0.2f * Mathf.Sin(i * 0.8f) + Next(-0.06f, 0.06f), 0.85f);
                }
            }
        }

        private void BuildGatehouse(L.GateSpec gate)
        {
            float theta = gate.AngleDeg * Mathf.Deg2Rad;
            Vector3 center = L.PalisadePoint(theta), outward = L.PalisadeNormal(theta);
            Quaternion rot = Quaternion.LookRotation(outward, Vector3.up);
            const float clear = 2.3f, half = 3.3f, deep = 1.7f, deck = 3.55f, top = 5.6f;
            At(center, rot);
            foreach (float x in new[] { -1f, 1f })
            {
                foreach (float z in new[] { -1f, 1f })
                {
                    Post(new Vector3(x * (clear + 0.2f), 0f, z * (deep - 0.2f)), top, 0.36f);
                    Post(new Vector3(x * (half - 0.1f), 0f, z * (deep - 0.2f)), top, 0.3f);
                    Beam(new Vector3(x * (clear + 0.1f), deck - 1.15f, z * (deep - 0.2f)), new Vector3(x * (clear - 1f), deck - 0.2f, z * (deep - 0.2f)), 0.2f, 0.18f, Vector3.forward, Tone(1f));
                    BoardWall(new Vector3(x * clear, 0f, z * (deep - 0.12f)), new Vector3(x * half, 0f, z * (deep - 0.12f)), 0f, deck, 0.95f);
                }

                BoardWall(new Vector3(x * (clear + 0.02f), 0f, -deep + 0.2f), new Vector3(x * (clear + 0.02f), 0f, deep - 0.2f), 0f, deck, 0.95f);
                BoardWall(new Vector3(x * half, 0f, -deep + 0.2f), new Vector3(x * half, 0f, deep - 0.2f), 0f, deck, 0.95f);
                _colWood.Box(center + rot * new Vector3(x * (clear + 0.5f), deck * 0.5f, 0f), new Vector3(1f, deck, deep * 2f), rot);

                // The gate's leaf, swung in against the wall.
                float side = x;
                Within(new Vector3(x * (clear - 0.12f), 0f, -deep * 0.8f), Quaternion.Euler(0f, x * 72f, 0f), () =>
                {
                    BoardWall(new Vector3(0f, 0f, 0f), new Vector3(-side * 1.95f, 0f, 0f), 0.08f, 2.95f, 0.9f);
                    foreach (float y in new[] { 0.55f, 1.6f, 2.6f })
                    {
                        Beam(new Vector3(0f, y, 0.06f), new Vector3(-side * 1.92f, y, 0.06f), 0.18f, 0.08f, Vector3.forward, Tone(0.9f));
                        Fine(Part.Iron).Beam(new Vector3(0f, y, -0.035f), new Vector3(-side * 1.5f, y, -0.035f), 0.07f, 0.014f, Vector3.forward, Dye(Color.white), 0f, 0.6f);
                    }

                    Beam(new Vector3(0f, 0.6f, 0.05f), new Vector3(-side * 1.9f, 2.55f, 0.05f), 0.16f, 0.07f, Vector3.forward, Tone(0.9f));
                });
            }

            for (float x = -half - 0.1f; x <= half + 0.15f; x += 0.6f)
            {
                Beam(new Vector3(x, deck - 0.12f, -deep - 0.45f), new Vector3(x, deck - 0.12f, deep + 0.45f), 0.17f, 0.2f, Vector3.up, Tone(1f));
            }

            Deck(deck + 0.01f, half + 0.2f, deep + 0.35f);
            foreach (float z in new[] { -1f, 1f })
            {
                Beam(new Vector3(-half - 0.25f, deck - 0.36f, z * (deep - 0.2f)), new Vector3(half + 0.25f, deck - 0.36f, z * (deep - 0.2f)), 0.3f, 0.3f, Vector3.forward, Tone(1f));
                // The hoarding, with gaps to shoot through.
                for (int i = -2; i <= 2; i++)
                {
                    float x = i * (half * 2f + 0.3f) / 5f;
                    BoardWall(new Vector3(x - 0.68f, 0f, z * (deep + 0.33f)), new Vector3(x + 0.68f, 0f, z * (deep + 0.33f)), deck - 0.1f, deck + (i % 2 == 0 ? 1.35f : 0.8f), 1f, 0.02f);
                }

                Beam(new Vector3(-half - 0.2f, deck + 0.7f, z * (deep + 0.27f)), new Vector3(half + 0.2f, deck + 0.7f, z * (deep + 0.27f)), 0.14f, 0.09f, Vector3.forward, Tone(1f));
                Beam(new Vector3(-half - 0.35f, top - 0.1f, z * (deep - 0.2f)), new Vector3(half + 0.35f, top - 0.1f, z * (deep - 0.2f)), 0.24f, 0.24f, Vector3.forward, Tone(1f));
            }

            foreach (float x in new[] { -1f, 1f })
            {
                BoardWall(new Vector3(x * (half + 0.18f), 0f, -deep - 0.3f), new Vector3(x * (half + 0.18f), 0f, deep + 0.3f), deck - 0.1f, deck + 1.1f);
                RoofTruss(x * (half - 0.1f), top, deep - 0.2f, 1.7f);
            }

            GableRoof(Part.WoodPlanks, new Vector3(0f, top, 0f), Vector3.right, half * 2f, deep * 2f - 0.4f, 1.7f, 0.6f, 0.45f);
            AtTown();
        }

        /// <summary>The boarded triangle that closes a roof's end.</summary>
        private void RoofTruss(float x, float y, float deep, float rise)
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

        private void BuildWatchtower(float theta)
        {
            Vector3 center = L.PalisadePoint(theta, -1.5f);
            Quaternion rot = Quaternion.LookRotation(L.PalisadeNormal(theta), Vector3.up);
            const float half = 1.45f, deck = 4.4f, top = 6.6f;
            Stand(center, rot.eulerAngles.y, 2.8f, 2.8f);
            At(center, rot);
            foreach (float x in new[] { -1f, 1f })
            {
                foreach (float z in new[] { -1f, 1f })
                {
                    Fine(Part.Bark).Log(new Vector3(x * (half + 0.12f), -0.2f, z * (half + 0.12f)), new Vector3(x * (half - 0.05f), top, z * (half - 0.05f)), 0.18f, 0.14f, 10, Tone(1f, 0.15f), Next(0f, 9f));
                }

                foreach ((float y0, float y1) in new[] { (0.3f, 2.2f), (2.2f, 4.1f) })
                {
                    Beam(new Vector3(-x * half, y0, half + 0.16f), new Vector3(x * half, y1, half + 0.16f), 0.13f, 0.1f, Vector3.forward, Tone(1.05f));
                    Beam(new Vector3(-x * half, y0, -half - 0.16f), new Vector3(x * half, y1, -half - 0.16f), 0.13f, 0.1f, Vector3.forward, Tone(1.05f));
                    Beam(new Vector3(half + 0.16f, y0, -x * half), new Vector3(half + 0.16f, y1, x * half), 0.13f, 0.1f, Vector3.right, Tone(1.05f));
                    Beam(new Vector3(-half - 0.16f, y0, -x * half), new Vector3(-half - 0.16f, y1, x * half), 0.13f, 0.1f, Vector3.right, Tone(1.05f));
                }

                float w = half + 0.28f;
                Beam(new Vector3(-w, deck - 0.12f, x * half), new Vector3(w, deck - 0.12f, x * half), 0.2f, 0.2f, Vector3.forward, Tone(1f));
                BoardWall(new Vector3(-w, 0f, x * w), new Vector3(w, 0f, x * w), deck - 0.05f, deck + 1.05f);
                BoardWall(new Vector3(x * w, 0f, -w), new Vector3(x * w, 0f, w), deck - 0.05f, deck + 1.05f);
                Beam(new Vector3(-w - 0.05f, deck + 1.05f, x * w), new Vector3(w + 0.05f, deck + 1.05f, x * w), 0.12f, 0.12f, Vector3.up, Tone(1f));
                Beam(new Vector3(x * w, deck + 1.05f, -w - 0.05f), new Vector3(x * w, deck + 1.05f, w + 0.05f), 0.12f, 0.12f, Vector3.up, Tone(1f));
                Beam(new Vector3(-w, top, x * (half - 0.05f)), new Vector3(w, top, x * (half - 0.05f)), 0.18f, 0.18f, Vector3.forward, Tone(1f));
                RoofTruss(x * (half - 0.05f), top, half, 1.35f);
                // The ladder's two poles.
                Fine(Part.Bark).Log(new Vector3(x * 0.24f, 0f, -half - 1.1f), new Vector3(x * 0.2f, deck + 0.5f, -half - 0.3f), 0.045f, 0.04f, 7, Tone(1.3f), Next(0f, 9f));
            }

            for (float t = 0.07f; t < 0.95f; t += 0.075f)
            {
                Vector3 p = Vector3.Lerp(new Vector3(0f, 0f, -half - 1.1f), new Vector3(0f, deck + 0.5f, -half - 0.3f), t);
                Fine(Part.Bark).Log(p + Vector3.left * 0.27f, p + Vector3.right * 0.27f, 0.022f, 0.022f, 6, Tone(1.4f), Next(0f, 9f));
            }

            Deck(deck, half + 0.25f, half + 0.25f);
            GableRoof(Part.WoodPlanks, new Vector3(0f, top + 0.05f, 0f), Vector3.right, half * 2f, half * 2f, 1.35f, 0.5f, 0.45f);
            AtTown();
            _colWood.Box(center + Vector3.up * 2.4f, new Vector3(half * 2f + 0.4f, 4.8f, half * 2f + 0.4f), rot);
        }

        // ------------------------------------------------------------------ stone church & walled graveyard

        /// <summary>The outline of a pointed arch, from one foot over the top to the other.</summary>
        private static Vector2[] PointedArch(float half, float height)
        {
            float rise = Mathf.Min(height * 0.6f, half * 1.75f), spring = height - rise, r = (half * half + rise * rise) / (2f * half);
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
        private void GothicOpening(Vector3 sill, Quaternion facing, float half, float height, Part fill)
        {
            Within(sill, facing, () =>
            {
                Vector2[] arch = PointedArch(half, height);
                TownMesh panel = Fine(fill);
                Color32 tone = Tone(fill == Part.WoodPlanks ? 0.85f : 1f);
                int middle = panel.Vertex(new Vector3(0f, height * 0.4f, 0.03f), Vector3.forward, new Vector2(0f, height * 0.4f), tone), first = middle + 1;
                foreach (Vector2 p in arch)
                {
                    panel.Vertex(new Vector3(p.x, p.y, 0.03f), Vector3.forward, p, tone);
                }

                for (int i = 0; i < arch.Length; i++)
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
                }
                else if (fill == Part.Opening)
                {
                    for (float y = 0.12f; y < height - 0.35f; y += 0.21f)
                    {
                        float reach = Mathf.Min(half, half * 1.6f * (1f - y / height));
                        Beam(new Vector3(-reach, y, 0.05f), new Vector3(reach, y, 0.05f), 0.17f, 0.03f, new Vector3(0f, 0.7f, 0.7f), Tone(0.9f));
                    }
                }
                else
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

        private void BuildChurchAndGraveyard()
        {
            Vector3 c = L.ChurchCenter;
            Quaternion rot = Quaternion.Euler(0f, 12f, 0f);
            Vector3 nave = c + rot * Vector3.right * 0.6f;
            const float half = 5.6f, deep = 3.4f, wall = 5.2f, rise = 3.5f, chHalf = 2.1f, chDeep = 2.3f, chWall = 3.8f, chRise = 2.4f, tower = 2.2f, towerTop = 10.6f, spire = 4.8f;
            const float chX = half + chHalf, towerX = -half - tower * 0.84f;
            Stand(nave + rot * Vector3.right * 0.4f, 12f, 19f, 7.4f);
            At(nave, rot);
            TownMesh stone = Fine(Part.StoneWall);
            Color32 tone = Tone(1f, 0.02f);
            stone.Box(new Vector3(-half, 0f, -deep), new Vector3(half, wall, deep), tone);
            stone.Box(new Vector3(half, 0f, -chDeep), new Vector3(half + chHalf * 2f, chWall, chDeep), tone);
            stone.Box(new Vector3(-half - 0.12f, -0.2f, -deep - 0.12f), new Vector3(half + 0.12f, 0.6f, deep + 0.12f), Tone(0.9f));
            stone.Box(new Vector3(half, -0.2f, -chDeep - 0.12f), new Vector3(half + chHalf * 2f + 0.12f, 0.6f, chDeep + 0.12f), Tone(0.9f));
            Triangle(stone, new Vector3(half, wall, -deep), new Vector3(half, wall, deep), new Vector3(half, wall + rise, 0f), tone);
            Triangle(stone, new Vector3(-half, wall, -deep), new Vector3(-half, wall, deep), new Vector3(-half, wall + rise, 0f), tone);
            float east = half + chHalf * 2f;
            Triangle(stone, new Vector3(east, chWall, -chDeep), new Vector3(east, chWall, chDeep), new Vector3(east, chWall + chRise, 0f), tone);
            Within(new Vector3(0f, wall, 0f), Quaternion.identity, () => GableRoof(Part.RoofSlate, Vector3.zero, Vector3.right, half * 2f, deep * 2f, rise, 0.35f, 0.18f));
            GableRoof(Part.RoofSlate, new Vector3(chX, chWall, 0f), Vector3.right, chHalf * 2f, chDeep * 2f, chRise, 0.3f, 0.2f);
            foreach (float z in new[] { -1f, 1f })
            {
                Quaternion facing = Quaternion.Euler(0f, z > 0f ? 0f : 180f, 0f);
                for (int i = -1; i <= 2; i++)
                {
                    float x = i * 3.4f - 1.6f;
                    // Buttresses in two steps, their tops sloped to shed the rain.
                    Within(new Vector3(x, 0f, z * deep), facing, () =>
                    {
                        Fine(Part.StoneWall).Box(new Vector3(-0.32f, -0.2f, -0.1f), new Vector3(0.32f, 2.5f, 0.72f), Tone(1.04f));
                        Fine(Part.StoneWall).Box(new Vector3(-0.28f, 2.5f, -0.1f), new Vector3(0.28f, 4.1f, 0.4f), Tone(1.04f));
                        Fine(Part.StoneWall).Beam(new Vector3(0f, 2.42f, 0.8f), new Vector3(0f, 2.98f, 0.3f), 0.7f, 0.12f, new Vector3(0f, 0.7f, 0.7f), Tone(1.15f));
                        Fine(Part.StoneWall).Beam(new Vector3(0f, 4.02f, 0.48f), new Vector3(0f, 4.6f, -0.02f), 0.62f, 0.12f, new Vector3(0f, 0.7f, 0.7f), Tone(1.15f));
                    });
                    if (i < 2)
                    {
                        GothicOpening(new Vector3(x + 1.7f, 1.75f, z * deep), facing, 0.46f, 2.35f, Part.Glass);
                    }
                }

                GothicOpening(new Vector3(chX, 1.4f, z * chDeep), facing, 0.4f, 1.8f, Part.Glass);
                for (float x = -half + 0.2f; x < half; x += 0.52f)
                {
                    Fine(Part.StoneWall).Box(new Vector3(x - 0.09f, wall - 0.3f, Mathf.Min(z * deep, z * (deep + 0.16f))), new Vector3(x + 0.09f, wall - 0.08f, Mathf.Max(z * deep, z * (deep + 0.16f))), Tone(1.1f));
                }

                Quoins(new Vector3(half, 0f, z * deep), 1f, z, wall);
                Quoins(new Vector3(east, 0f, z * chDeep), 1f, z, chWall);
            }

            GothicOpening(new Vector3(east, 1.3f, 0f), Quaternion.Euler(0f, 90f, 0f), 0.75f, 2.7f, Part.Glass);

            // The west tower.
            Within(new Vector3(towerX, 0f, 0f), Quaternion.identity, () =>
            {
                TownMesh t = Fine(Part.StoneWall);
                t.Box(new Vector3(-tower, -0.2f, -tower), new Vector3(tower, towerTop, tower), tone);
                t.Box(new Vector3(-tower - 0.14f, -0.2f, -tower - 0.14f), new Vector3(tower + 0.14f, 0.7f, tower + 0.14f), Tone(0.9f));
                foreach ((float y, float grow) in new[] { (5.2f, 0.1f), (7.35f, 0.08f), (towerTop - 0.3f, 0.16f), (towerTop - 0.12f, 0.26f) })
                {
                    t.Box(new Vector3(-tower - grow, y, -tower - grow), new Vector3(tower + grow, y + 0.18f, tower + grow), Tone(1.12f));
                }

                foreach (float x in new[] { -1f, 1f })
                {
                    foreach (float z in new[] { -1f, 1f })
                    {
                        Quoins(new Vector3(x * tower, 0f, z * tower), x, z, towerTop - 0.4f);
                    }
                }

                for (int k = 0; k < 4; k++)
                {
                    Quaternion facing = Quaternion.Euler(0f, k * 90f, 0f);
                    foreach (float x in new[] { -0.62f, 0.62f })
                    {
                        GothicOpening(facing * new Vector3(x, 7.7f, tower), facing, 0.4f, 1.95f, Part.Opening);
                    }

                    GothicOpening(facing * new Vector3(0f, 5.65f, tower), facing, 0.16f, 0.95f, Part.Opening);
                    // The spire flares at its foot, and each side dips a little.
                    float edge = tower + 0.45f;
                    Vector3 Slope(float u, float v)
                    {
                        float s = 1f - v, up = s * spire, w = edge * (v < 0.82f ? v * 0.93f / 0.82f * 0.88f : Mathf.Lerp(0.818f, 1f, (v - 0.82f) / 0.18f));
                        return facing * new Vector3((u * 2f - 1f) * w, towerTop + up * 1f, w);
                    }

                    Sheet(Fine(Part.RoofSlate), 6, 12, (u, v) => Slope(u, 1f - v), Tone(1f, 0.05f), facing * new Vector3(0f, 0.5f, 1f));
                    Fine(Part.RoofSlate).Beam(Slope(1f, 0.02f), Slope(1f, 0.82f), 0.14f, 0.1f, facing * new Vector3(1f, 0.6f, 1f), Tone(0.85f));
                    Fine(Part.RoofSlate).Beam(Slope(1f, 0.82f), Slope(1f, 1f), 0.14f, 0.1f, facing * new Vector3(1f, 0.6f, 1f), Tone(0.85f));
                }

                GothicOpening(new Vector3(-tower, 0.12f, 0f), Quaternion.Euler(0f, -90f, 0f), 0.8f, 2.9f, Part.WoodPlanks);
                Fine(Part.StoneWall).Box(new Vector3(-tower - 0.95f, -0.2f, -1.3f), new Vector3(-tower, 0.12f, 1.3f), Tone(1.05f));
                float tip = towerTop + spire;
                Fine(Part.Iron).Log(new Vector3(0f, tip - 0.3f, 0f), new Vector3(0f, tip + 1.25f, 0f), 0.04f, 0.03f, 8, Dye(Color.white));
                Fine(Part.Iron).Log(new Vector3(-0.32f, tip + 0.85f, 0f), new Vector3(0.32f, tip + 0.85f, 0f), 0.03f, 0.03f, 8, Dye(Color.white));
                Fine(Part.Iron).Stone(new Vector3(0f, tip, 0f), Vector3.one * 0.11f, 0f, Dye(Color.white), 5, 0f);
            });
            AtTown();
            _colStone.Box(nave + Vector3.up * (wall * 0.5f), new Vector3(half * 2f, wall, deep * 2f), rot);
            _colStone.Box(nave + rot * new Vector3(chX, chWall * 0.5f, 0f), new Vector3(chHalf * 2f, chWall, chDeep * 2f), rot);
            _colStone.Box(nave + rot * new Vector3(towerX, towerTop * 0.5f, 0f), new Vector3(tower * 2f, towerTop, tower * 2f), rot);

            BuildChurchyard(c, rot, nave);
        }

        private void BuildChurchyard(Vector3 c, Quaternion rot, Vector3 nave)
        {
            const float rx = 12.8f, rz = 9f, gate = -132f;
            const int pieces = 40;
            Vector3 On(float a) => c + new Vector3(rx * Mathf.Cos(a), 0f, rz * Mathf.Sin(a));
            for (int i = 0; i < pieces; i++)
            {
                float a0 = i * Mathf.PI * 2f / pieces, a1 = (i + 1) * Mathf.PI * 2f / pieces;
                if (Mathf.Abs(Mathf.DeltaAngle((a0 + a1) * 0.5f * Mathf.Rad2Deg, gate)) >= 9f)
                {
                    RubbleWall(On(a0), On(a1), 1.08f + Next(-0.04f, 0.04f), 0.5f);
                }
            }

            float ga = gate * Mathf.Deg2Rad;
            Vector3 at = On(ga), outward = new Vector3(Mathf.Cos(ga) / rx, 0f, Mathf.Sin(ga) / rz).normalized;
            Quaternion turn = Quaternion.LookRotation(outward, Vector3.up);
            At(at, turn);
            foreach (float x in new[] { -1f, 1f })
            {
                Fine(Part.StoneWall).Box(new Vector3(x * 1.35f - 0.34f, -0.2f, -0.36f), new Vector3(x * 1.35f + 0.34f, 2.15f, 0.36f), Tone(1.05f));
                Fine(Part.StoneWall).Box(new Vector3(x * 1.35f - 0.4f, 2.15f, -0.42f), new Vector3(x * 1.35f + 0.4f, 2.3f, 0.42f), Tone(1.15f));
                _colStone.Box(at + turn * new Vector3(x * 1.35f, 1.25f, 0f), new Vector3(0.7f, 2.5f, 0.76f), turn);
            }

            // Wedge stones over the gate.
            const int stones = 11;
            for (int i = 0; i < stones; i++)
            {
                float a = Mathf.Lerp(0f, Mathf.PI, (i + 0.5f) / stones);
                var way = new Vector3(Mathf.Cos(a), Mathf.Sin(a) * 0.62f, 0f);
                Fine(Part.StoneWall).Beam(new Vector3(0f, 2.3f, 0f) + way * 1.02f, new Vector3(0f, 2.3f, 0f) + way * 1.6f, 0.36f, 0.6f, Vector3.forward, Tone(1.1f, 0.14f), Next(0f, 5f), 1.25f);
            }

            AtTown();
            for (int i = 0; i < 60; i++)
            {
                float x = c.x + Next(-10.5f, 10.5f), z = c.z + Next(-7.6f, 7.4f), dx = (x - c.x) / (rx - 1.4f), dz = (z - c.z) / (rz - 1.4f);
                Vector3 local = Quaternion.Inverse(rot) * (new Vector3(x, 0f, z) - nave);
                if (dx * dx + dz * dz > 0.9f || (Mathf.Abs(local.x - 0.3f) < 10.5f && Mathf.Abs(local.z) < 4.8f) || L.RoadGap(x, z) < 0.4f || i % 2 == 1 && z > c.z)
                {
                    continue;
                }

                At(new Vector3(x, 0f, z), Quaternion.Euler(Next(-7f, 9f), 12f + 90f + Next(-9f, 9f), Next(-7f, 7f)));
                Gravestone(Next(0.6f, 1f), Next(0.2f, 0.29f), i % 4);
                AtTown();
                _colStone.Box(new Vector3(x, 0.35f, z), new Vector3(0.2f, 0.9f, 0.5f), Quaternion.Euler(0f, 12f, 0f));
            }
        }

        private void Gravestone(float height, float half, int kind)
        {
            Color32 tone = Tone(0.95f, 0.16f);
            if (kind == 3)
            {
                Fine(Part.Rock).Beam(new Vector3(0f, -0.2f, 0f), new Vector3(0f, height + 0.1f, 0f), 0.15f, 0.12f, Vector3.forward, tone, Next(0f, 5f), 0.9f);
                Fine(Part.Rock).Beam(new Vector3(-half * 1.1f, height * 0.72f, 0f), new Vector3(half * 1.1f, height * 0.72f, 0f), 0.14f, 0.11f, Vector3.forward, tone, Next(0f, 5f));
                return;
            }

            const int n = 10;
            const float thick = 0.055f;
            Vector2 Edge(float t)
            {
                float a = Mathf.Lerp(Mathf.PI, 0f, t), top = kind == 1 ? 0.5f : 1f;
                return new Vector2(Mathf.Cos(a) * half, height - half * top + Mathf.Sin(a) * half * top);
            }

            TownMesh mesh = Fine(Part.Rock);
            Sheet(mesh, n, 1, (u, v) => new Vector3(Edge(u).x, Mathf.Lerp(-0.2f, Edge(u).y, v), thick), tone, Vector3.forward);
            Sheet(mesh, n, 1, (u, v) => new Vector3(Edge(u).x, Mathf.Lerp(-0.2f, Edge(u).y, v), -thick), tone, Vector3.back);
            Sheet(mesh, n, 1, (u, v) => new Vector3(Edge(u).x, Edge(u).y, Mathf.Lerp(-thick, thick, v)), tone, Vector3.up);
            foreach (float x in new[] { -1f, 1f })
            {
                float side = x;
                Sheet(mesh, 1, 1, (u, v) => new Vector3(side * half, Mathf.Lerp(-0.2f, height - half * 0.5f, v), Mathf.Lerp(-thick, thick, u)), tone, Vector3.right * side);
            }
        }

        // ------------------------------------------------------------------ medieval houses & key buildings

        private readonly struct HouseSpec
        {
            public readonly float X, Z, Yaw, Width, Depth, WallH, RoofH;
            public readonly WallKind Wall;
            public readonly RoofKind Roof;
            public readonly bool Chimney;
            public readonly bool Smoke;
            public readonly bool TwoStory;

            public HouseSpec(float x, float z, float yaw, float w, float d, float wallH, float roofH,
                WallKind wall, RoofKind roof, bool chimney = false, bool smoke = false, bool twoStory = false)
            {
                X = x; Z = z; Yaw = yaw; Width = w; Depth = d; WallH = wallH; RoofH = roofH;
                Wall = wall; Roof = roof; Chimney = chimney; Smoke = smoke; TwoStory = twoStory;
            }
        }

        private void BuildHouses()
        {
            // ---- 1. SE Large L-Shaped Tavern / Inn (foreground-right of market square) ----
            BuildHouse(new HouseSpec(17.5f, -11.5f, -12f, 11.5f, 6.2f, 3.6f, 2.7f, WallKind.Plaster, RoofKind.ClayTile, chimney: true, smoke: true));
            BuildHouse(new HouseSpec(21.6f, -16.8f, 78f, 8.8f, 5.4f, 3.3f, 2.4f, WallKind.PlasterWarm, RoofKind.ClayTile));
            BuildTavernVeranda(new Vector3(13.8f, 0f, -14.8f), -12f);

            // ---- 2. SW Large L-Shaped Farmhouse / Hall (foreground-left of market square) ----
            BuildHouse(new HouseSpec(-17.8f, -9.8f, 22f, 11.2f, 5.8f, 3.4f, 2.8f, WallKind.PlasterWarm, RoofKind.Thatch, chimney: true, smoke: true));
            BuildHouse(new HouseSpec(-22.2f, -14.8f, -68f, 7.8f, 5.2f, 3.1f, 2.5f, WallKind.Plaster, RoofKind.Thatch));

            // ---- 3. NW Tall Stone-Gabled Merchant House (right at NW edge of market square, matches image!) ----
            BuildHouse(new HouseSpec(-11.2f, 14.8f, -24f, 6.4f, 8.4f, 5.2f, 3.1f, WallKind.Stone, RoofKind.ClayDark, chimney: true, twoStory: true));

            // ---- 4. Curated village ring of houses, cottages and barns (zero overlaps with square or roads) ----
            var specs = new[]
            {
                // South-center cottage & timber barn flanking SW / SE roads
                new HouseSpec(-5.5f, -25.5f, 18f, 8.2f, 5.2f, 2.9f, 2.4f, WallKind.Plaster, RoofKind.Thatch),
                new HouseSpec(2.8f, -18.5f, -15f, 6.2f, 4.8f, 2.8f, 2.2f, WallKind.WoodBarn, RoofKind.Thatch),

                // West quarter (clay tiles + thatch, 2-story gabled townhouses + outer barns)
                new HouseSpec(-19.5f, 3.5f, 14f, 7.6f, 5.4f, 4.4f, 2.6f, WallKind.Plaster, RoofKind.ClayTile, chimney: true, twoStory: true),
                new HouseSpec(-27.0f, -1.5f, 78f, 7.4f, 5.0f, 3.2f, 2.5f, WallKind.PlasterWarm, RoofKind.ClayDark),
                new HouseSpec(-29.5f, 9.5f, 28f, 8.2f, 5.2f, 3.1f, 2.5f, WallKind.Plaster, RoofKind.Thatch),
                new HouseSpec(-34.2f, -13.5f, -35f, 7.6f, 4.8f, 2.7f, 2.2f, WallKind.WoodBarn, RoofKind.Thatch),
                new HouseSpec(-36.5f, 2.5f, 86f, 6.8f, 4.6f, 2.6f, 2.1f, WallKind.WoodBarn, RoofKind.Thatch),

                // North-West & North quarter encircling the north arc
                new HouseSpec(-19.0f, 14.2f, -10f, 7.2f, 5.0f, 4.2f, 2.5f, WallKind.PlasterWarm, RoofKind.ClayTile, twoStory: true),
                new HouseSpec(-25.5f, 21.0f, 38f, 7.4f, 4.8f, 3.0f, 2.4f, WallKind.Plaster, RoofKind.Thatch, chimney: true, smoke: true),
                new HouseSpec(-14.5f, 26.8f, 12f, 7.8f, 5.2f, 3.2f, 2.4f, WallKind.PlasterWarm, RoofKind.ClayDark),
                new HouseSpec(-5.0f, 22.8f, -16f, 7.2f, 5.0f, 4.1f, 2.5f, WallKind.Plaster, RoofKind.Thatch, chimney: true, twoStory: true),
                new HouseSpec(-6.5f, 32.5f, 6f, 8.0f, 5.0f, 3.1f, 2.4f, WallKind.Plaster, RoofKind.ClayTile),
                new HouseSpec(3.2f, 32.8f, -12f, 7.0f, 4.8f, 3.0f, 2.3f, WallKind.PlasterWarm, RoofKind.ClayDark),

                // East & South-East quarter (toward bridge and riverside)
                new HouseSpec(24.5f, 8.2f, -22f, 7.4f, 5.0f, 3.0f, 2.4f, WallKind.Plaster, RoofKind.Thatch),
                new HouseSpec(33.5f, 13.5f, 16f, 7.2f, 4.8f, 3.1f, 2.4f, WallKind.PlasterWarm, RoofKind.ClayTile),
                new HouseSpec(32.5f, 25.2f, -35f, 7.6f, 5.0f, 3.2f, 2.5f, WallKind.Plaster, RoofKind.ClayDark, chimney: true),
                new HouseSpec(34.5f, -9.5f, 72f, 7.8f, 4.8f, 2.8f, 2.3f, WallKind.WoodBarn, RoofKind.Thatch),
                new HouseSpec(27.5f, -22.5f, 45f, 6.2f, 4.4f, 2.6f, 2.0f, WallKind.WoodBarn, RoofKind.Thatch),
                // Small perimeter lean-tos & cottages tucked along the inner palisade (as in reference)
                new HouseSpec(-25.5f, -31.0f, 34f, 5.2f, 3.6f, 2.3f, 1.6f, WallKind.WoodBarn, RoofKind.Thatch),
                new HouseSpec( 35.5f, -20.0f, 58f, 5.4f, 3.8f, 2.4f, 1.7f, WallKind.WoodBarn, RoofKind.Thatch),
                new HouseSpec( 22.0f,  34.5f, -24f, 6.2f, 4.4f, 2.8f, 2.1f, WallKind.Plaster, RoofKind.Thatch),
                new HouseSpec(-31.5f,  23.5f, 48f, 5.6f, 4.0f, 2.5f, 1.9f, WallKind.WoodBarn, RoofKind.ClayDark),
            };

            foreach (HouseSpec spec in specs)
            {
                BuildHouse(spec);
            }
        }

        // ------------------------------------------------------------------ market square

        /// <summary>
        /// Canvas between a back rail and a front one: it sags between them and between its ties, and a
        /// hem hangs down in front. Light comes through it (both sides are the same cloth).
        /// </summary>
        private void Canopy(Part cloth, float half, float backZ, float backY, float frontZ, float frontY, Color tint)
        {
            float wave = Next(0f, 90f);
            Vector3 On(float u, float v)
            {
                float x = Mathf.Lerp(-half, half, u), ties = Mathf.Abs(Mathf.Sin(u * Mathf.PI * 3f));
                float sag = Mathf.Sin(v * Mathf.PI) * (0.1f + 0.07f * Mathf.Sin(u * Mathf.PI)) + v * v * ties * 0.05f;
                float fold = 0.03f * (L.Noise(x + wave, v * 0.7f, 0.22f) - 0.5f);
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

        private void BuildTavernVeranda(Vector3 center, float yaw)
        {
            Quaternion rot = Quaternion.Euler(0f, yaw, 0f);
            At(center, rot * Quaternion.Euler(0f, 180f, 0f));
            foreach (float x in new[] { -2.55f, 0f, 2.55f })
            {
                Post(new Vector3(x, 0f, 1.5f), 2.4f, 0.13f);
                Beam(new Vector3(x, 1.8f, 1.5f), new Vector3(x + (x > 0f ? -0.5f : 0.5f), 2.38f, 1.5f), 0.09f, 0.09f, Vector3.forward, Tone(1f));
            }

            Beam(new Vector3(-2.75f, 2.42f, 1.5f), new Vector3(2.75f, 2.42f, 1.5f), 0.12f, 0.12f, Vector3.forward, Tone(1f));
            Canopy(Part.ClothCream, 2.7f, -1.6f, 2.95f, 1.62f, 2.5f, new Color(0.95f, 0.9f, 0.8f));
            foreach (float x in new[] { -1.35f, 1.35f })
            {
                Within(new Vector3(x, 0f, 0f), Quaternion.Euler(0f, 90f + Next(-6f, 6f), 0f), () =>
                {
                    Deck(0.76f, 0.4f, 0.85f, 1.1f);
                    foreach (float z in new[] { -0.6f, 0.6f })
                    {
                        Beam(new Vector3(-0.34f, 0f, z), new Vector3(0.25f, 0.74f, z), 0.09f, 0.07f, Vector3.forward, Tone(1f));
                        Beam(new Vector3(0.34f, 0f, z), new Vector3(-0.25f, 0.74f, z), 0.09f, 0.07f, Vector3.forward, Tone(1f));
                    }

                    foreach (float bench in new[] { -0.72f, 0.72f })
                    {
                        Fine(Part.WoodPlanks).Beam(new Vector3(bench, 0.45f, -0.85f), new Vector3(bench, 0.45f, 0.85f), 0.28f, 0.06f, Vector3.up, Tone(1.1f), Next(0f, 9f));
                        foreach (float z in new[] { -0.65f, 0.65f })
                        {
                            Beam(new Vector3(bench, 0f, z), new Vector3(bench, 0.43f, z), 0.24f, 0.05f, Vector3.forward, Tone(1f));
                        }
                    }

                    for (int i = 0; i < 4; i++)
                    {
                        Pot(new Vector3(Next(-0.25f, 0.25f), 0.79f, -0.6f + i * 0.4f), Next(0.09f, 0.15f), i % 2);
                    }
                });
            }

            AtTown();
            Vector3 X = rot * Vector3.right * 3.6f, off = rot * Vector3.back * 2.8f;
            RubbleWall(center - X + off, center - X * 0.25f + off, 0.85f, 0.42f);
            RubbleWall(center + X * 0.3f + off, center + X + off, 0.85f, 0.42f);
        }

        private void BuildMarketSquare()
        {
            // The middle, 10.5 m round, stays clear for the duel.
            var stalls = new (float x, float z, float yaw, Part cloth)[]
            {
                (-11.8f, -2.5f, 84f, Part.ClothCream), (-11.4f, 3.2f, 98f, Part.ClothRed), (-7.8f, 9.2f, 152f, Part.ClothOchre),
                (-2.2f, 10.8f, 178f, Part.ClothCream), (4.5f, 10.4f, -162f, Part.ClothBlue), (10.6f, 6.2f, -114f, Part.ClothCream),
                (11.4f, -0.5f, -88f, Part.ClothOchre), (9.2f, -6.8f, -44f, Part.ClothRed), (-8.6f, -8.2f, 42f, Part.ClothCream),
            };
            for (int i = 0; i < stalls.Length; i++)
            {
                BuildMarketStall(new Vector3(stalls[i].x, 0f, stalls[i].z), stalls[i].yaw, stalls[i].cloth, i);
            }

            BuildWell(new Vector3(8.5f, 0f, 11.8f));
            BuildCart(new Vector3(-11.5f, 0f, -12.8f), 32f);
            BuildCart(new Vector3(6.8f, 0f, -21.2f), -18f);
            BuildCart(new Vector3(-2.5f, 0f, 15.2f), 105f);
            foreach (Vector3 at in new[] { new Vector3(11.8f, 0f, -10.2f), new Vector3(-12.5f, 0f, -6.5f), new Vector3(-13.8f, 0f, 7.8f), new Vector3(14.8f, 0f, 3.8f), new Vector3(23.5f, 0f, 2.5f) })
            {
                At(at, Quaternion.Euler(0f, Next(0f, 360f), 0f));
                Cask(Vector3.zero, 1f);
                Cask(new Vector3(0.78f, 0f, 0.2f), 0.92f);
                Crate(new Vector3(-0.72f, 0f, 0.3f), Next(-20f, 20f), 0.7f, 0.55f);
                Crate(new Vector3(-0.68f, 0.56f, 0.28f), Next(-40f, 40f), 0.5f, 0.38f);
                Sack(new Vector3(0.2f, 0f, 0.72f), 0.55f, false);
                Sack(new Vector3(-0.28f, 0f, 0.85f), 0.48f, false);
                AtTown();
                _colWood.Box(at + Vector3.up * 0.45f, new Vector3(1.9f, 0.95f, 1.7f));
            }
        }

        private void Crate(Vector3 at, float yaw, float wide, float tall)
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
        private void Sack(Vector3 at, float tall, bool open)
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
                float a = u * Mathf.PI * 2f, crease = 1f + 0.16f * (L.Noise(Mathf.Cos(a) * 2f + wave, Mathf.Sin(a) * 2f + p.y * 1.5f + wave, 0.7f) - 0.5f) + 0.05f * Mathf.Sin(a * 9f) * Step(0.4f, 0.8f, p.y);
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

        private void Pot(Vector3 at, float r, int kind)
        {
            Color clay = kind == 0 ? new Color(0.66f, 0.38f, 0.24f) : new Color(0.46f, 0.4f, 0.32f);
            Vector2[] shape = kind == 0
                ? new[] { new Vector2(0.6f, 0f), new Vector2(0.98f, 0.5f), new Vector2(0.95f, 1.1f), new Vector2(0.55f, 1.65f), new Vector2(0.66f, 1.85f), new Vector2(0.52f, 1.83f), new Vector2(0.4f, 1.5f) }
                : new[] { new Vector2(0.45f, 0f), new Vector2(0.6f, 0.08f), new Vector2(1f, 0.55f), new Vector2(1.04f, 0.62f), new Vector2(0.94f, 0.58f), new Vector2(0.05f, 0.2f) };
            Fine(Part.Goods).Lathe(at, Array.ConvertAll(shape, p => p * r), 14, Dye(clay * Next(0.85f, 1.15f), 0.3f));
        }

        /// <summary>A shallow basket heaped with round things.</summary>
        private void Basket(Vector3 at, float r, Color fruit, float size)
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

        private void Loaf(Vector3 at, float yaw, float size) => Within(at, Quaternion.Euler(0f, yaw, 0f), () =>
            Fine(Part.Goods).Stone(new Vector3(0f, size * 0.3f, 0f), new Vector3(size, size * 0.46f, size * 0.62f), yaw, Dye(new Color(0.86f, 0.54f, 0.27f) * Next(0.75f, 1.1f), 0f), 6, 0.12f));

        private void BuildMarketStall(Vector3 at, float yaw, Part cloth, int trade)
        {
            Quaternion rot = Quaternion.Euler(0f, yaw, 0f);
            const float half = 1.5f, deep = 0.72f, top = 0.9f;
            Stand(at, yaw, 3f, 1.5f);
            At(at, rot);
            foreach (float x in new[] { -1f, 1f })
            {
                Fine(Part.Bark).Log(new Vector3(x * half, -0.1f, -deep), new Vector3(x * (half + 0.03f), 2.62f, -deep), 0.055f, 0.045f, 8, Tone(1.2f, 0.15f), Next(0f, 9f));
                Fine(Part.Bark).Log(new Vector3(x * half, -0.1f, deep), new Vector3(x * (half + 0.03f), 2.2f, deep + 0.1f), 0.055f, 0.045f, 8, Tone(1.2f, 0.15f), Next(0f, 9f));
                Fine(Part.Bark).Log(new Vector3(x * half, 2.56f, -deep - 0.1f), new Vector3(x * half, 2.15f, deep + 0.14f), 0.035f, 0.03f, 7, Tone(1.2f), Next(0f, 9f));
                Beam(new Vector3(x * (half - 0.05f), top - 0.08f, -deep), new Vector3(x * (half - 0.05f), top - 0.08f, deep), 0.09f, 0.08f, Vector3.up, Tone(1f));
            }

            Fine(Part.Bark).Log(new Vector3(-half - 0.13f, 2.58f, -deep), new Vector3(half + 0.13f, 2.58f, -deep), 0.04f, 0.035f, 7, Tone(1.2f), Next(0f, 9f));
            Fine(Part.Bark).Log(new Vector3(-half - 0.13f, 2.17f, deep + 0.12f), new Vector3(half + 0.13f, 2.17f, deep + 0.12f), 0.04f, 0.035f, 7, Tone(1.2f), Next(0f, 9f));
            Canopy(cloth, half + 0.17f, -deep - 0.08f, 2.68f, deep + 0.21f, 2.31f, Color.white * Next(0.85f, 1.05f));
            for (int i = 0; i < 6; i++)
            {
                float z = -deep + (i + 0.5f) * deep * 2f / 6f;
                Fine(Part.WoodPlanks).Beam(new Vector3(-half - 0.06f + Next(-0.03f, 0.03f), top, z), new Vector3(half + 0.06f + Next(-0.03f, 0.03f), top, z), deep * 2f / 6f - 0.01f, 0.045f, Vector3.up, Tone(1.15f, 0.15f), Next(0f, 9f));
            }

            BoardWall(new Vector3(-half + 0.06f, 0f, deep - 0.06f), new Vector3(half - 0.06f, 0f, deep - 0.06f), 0.06f, top - 0.04f, 1.05f, 0.025f);
            Wares(trade, half, deep, top + 0.025f);
            Sack(new Vector3(half + 0.42f, 0f, Next(-0.2f, 0.3f)), 0.62f, true);
            Sack(new Vector3(half + 0.5f, 0f, Next(0.55f, 0.75f)), 0.5f, trade % 2 == 0);
            if (trade % 3 != 1)
            {
                Cask(new Vector3(-half - 0.5f, 0f, Next(-0.2f, 0.2f)), 0.95f);
            }
            else
            {
                Crate(new Vector3(-half - 0.5f, 0f, 0.1f), Next(-15f, 15f), 0.62f, 0.5f);
                Basket(new Vector3(-half - 0.5f, 0.54f, 0.1f), 0.26f, new Color(0.9f, 0.72f, 0.28f), 0.05f);
            }

            AtTown();
            _colWood.Box(at + Vector3.up * 1.1f, new Vector3(half * 2f + 0.15f, 2.2f, deep * 2f + 0.15f), rot);
        }

        private void Wares(int trade, float half, float deep, float top)
        {
            switch (trade % 5)
            {
                case 0: // the baker
                    for (int i = 0; i < 17; i++)
                    {
                        Loaf(new Vector3(-half + 0.28f + i % 6 * 0.42f, top + (i >= 12 ? 0.1f : 0f), i / 6 % 2 == 0 ? 0.3f + Next(-0.05f, 0.05f) : -0.12f + Next(-0.05f, 0.05f)), Next(0f, 180f), Next(0.13f, 0.18f));
                    }

                    Basket(new Vector3(half - 0.4f, top, -0.38f), 0.24f, new Color(0.86f, 0.58f, 0.32f), 0.055f);
                    break;
                case 1: // fruit and roots
                    Color[] fruit = { new Color(0.72f, 0.16f, 0.1f), new Color(0.6f, 0.66f, 0.22f), new Color(0.86f, 0.45f, 0.16f), new Color(0.44f, 0.2f, 0.3f), new Color(0.74f, 0.6f, 0.42f) };
                    for (int i = 0; i < 10; i++)
                    {
                        Basket(new Vector3(-half + 0.32f + i % 5 * 0.59f, top, i < 5 ? 0.34f : -0.26f), 0.24f, fruit[(i + i / 5 * 2) % fruit.Length], Next(0.034f, 0.05f));
                    }

                    break;
                case 2: // the potter
                    for (int i = 0; i < 18; i++)
                    {
                        Pot(new Vector3(-half + 0.22f + i % 7 * 0.43f + Next(-0.04f, 0.04f), top, 0.42f - i / 7 * 0.38f), Next(0.09f, 0.155f), _detail.Next(2));
                    }

                    break;
                case 3: // greens
                    for (int i = 0; i < 13; i++)
                    {
                        Cabbage(new Vector3(-half + 0.28f + i % 7 * 0.42f, top, i < 7 ? 0.32f : -0.14f), Next(0.12f, 0.16f));
                    }

                    Basket(new Vector3(half - 0.35f, top, -0.3f), 0.26f, new Color(0.8f, 0.62f, 0.44f), 0.045f);
                    break;
                default: // the draper: bolts of cloth
                    Color[] dyes = { new Color(0.52f, 0.2f, 0.15f), new Color(0.24f, 0.31f, 0.4f), new Color(0.68f, 0.5f, 0.22f), new Color(0.32f, 0.38f, 0.22f), new Color(0.86f, 0.8f, 0.68f) };
                    for (int i = 0; i < 12; i++)
                    {
                        float x = -half + 0.36f + i % 4 * 0.76f, y = top + 0.075f + i / 8 * 0.13f, z = i / 4 == 1 ? -0.1f : i / 4 == 2 ? 0.14f : 0.3f;
                        Fine(Part.ClothCream).Log(new Vector3(x - 0.33f, y, z + Next(-0.03f, 0.03f)), new Vector3(x + 0.33f, y, z + Next(-0.03f, 0.03f)), 0.075f, 0.075f, 12, Dye(dyes[(i * 3 + i / 4) % dyes.Length] * Next(0.9f, 1.1f), 0f));
                    }

                    break;
            }
        }

        private void BuildWell(Vector3 at)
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

        private void BuildCart(Vector3 at, float yaw)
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

        private static void AddSpokedWheel(Vector3 center, Vector3 axle, float radius, float width, int spokes,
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

        private void BuildVillagers(System.Random random)
        {
            if (villagerPrefabs == null || villagerPrefabs.Length == 0)
            {
                return;
            }

            // Townsfolk standing naturally around market stalls, tavern veranda, church path and lanes.
            var spots = new (float x, float z, float yaw, int lookIndex)[]
            {
                (-10.1f, -2.2f,   78f, 0),
                ( -9.8f,  3.5f,  112f, 1),
                ( -6.8f,  7.9f,  160f, 2),
                ( -1.8f,  9.4f,  185f, 0),
                (  4.8f,  9.0f, -155f, 1),
                (  9.2f,  5.6f, -105f, 2),
                ( 10.0f, -0.4f,  -85f, 0),
                (  7.9f, -5.8f,  -45f, 1),
                ( -7.2f, -7.2f,   40f, 2),
                ( 12.6f, -14.2f,  25f, 0),
                ( 14.5f, -14.8f, -35f, 1),
                (  3.5f,  13.2f,  45f, 1),
                (  4.7f,  13.9f, -135f, 0),
                (-13.2f, -11.2f,  65f, 2),
                ( 26.8f,   3.2f,  85f, 0),
                ( 18.0f,   5.2f,  20f, 2),
            };

            // Subtle cloth warmth/value variations so repeated civilian models read as distinct townsfolk.
            Color[] tints =
            {
                Color.white,
                new Color(0.95f, 0.90f, 0.84f, 1f),
                new Color(0.88f, 0.92f, 0.96f, 1f),
                new Color(0.96f, 0.86f, 0.82f, 1f),
                new Color(0.90f, 0.94f, 0.86f, 1f),
            };

            var villagersRoot = new GameObject("Villagers") { hideFlags = HideFlags.DontSave };
            villagersRoot.transform.SetParent(_generated, false);
            var block = new MaterialPropertyBlock();

            for (int i = 0; i < spots.Length; i++)
            {
                (float x, float z, float yaw, int lookIndex) = spots[i];
                GameObject prefab = villagerPrefabs[lookIndex % villagerPrefabs.Length];
                if (prefab == null)
                {
                    continue;
                }

                float scale = 0.94f + (float)random.NextDouble() * 0.10f;
                GameObject go;
                if (Application.isPlaying)
                {
                    // Real slashable/killable fighter in Play Mode: CharacterController, motor, 11-bone
                    // hit zones, unarmed MeleeCombatant (W_Fists), HitReactions and TownVillagerBrain!
                    go = new GameObject($"Villager_{i + 1:00}");
                    go.transform.SetParent(villagersRoot.transform, false);
                    go.transform.SetPositionAndRotation(new Vector3(x, 0f, z), Quaternion.Euler(0f, yaw, 0f));
                    go.transform.localScale = Vector3.one;

                    var controller = go.AddComponent<CharacterController>();
                    controller.height = 1.8f;
                    controller.radius = 0.3f;
                    controller.center = new Vector3(0f, 0.9f, 0f);
                    controller.stepOffset = 0.35f;
                    controller.slopeLimit = 45f;
                    controller.skinWidth = 0.03f;
                    controller.minMoveDistance = 0f;

                    go.AddComponent<Health>();
                    MannequinFactory.Build(go, null, null, null);
                    var body = go.AddComponent<SoldierBody>();
                    body.Configure(new[] { prefab }, 0);

                    var eye = new GameObject("ViewAnchor").transform;
                    eye.SetParent(go.transform, false);
                    eye.localPosition = MannequinFactory.EyePosition;

                    var motor = go.AddComponent<FirstPersonMotor>();
                    motor.Configure(eye);

                    var weaponRig = new GameObject("WeaponRig").transform;
                    weaponRig.SetParent(eye, false);

                    go.AddComponent<Stamina>();
                    var combatant = go.AddComponent<MeleeCombatant>();
                    combatant.Configure(fistsWeapon, eye, weaponRig);
                    go.AddComponent<HitReactions>();

                    var brain = go.AddComponent<TownVillagerBrain>();
                    brain.Configure(transform, i, spots.Length, seed + (i + 1) * 97);

                    go.AddComponent<RestingArms>();
                    MarkDontSave(go);
                }
                else
                {
                    // Lightweight animated SagaBurst character in Edit Mode (no bare mannequin capsules in stills).
                    go = Instantiate(prefab, villagersRoot.transform);
                    go.name = $"Villager_{i + 1:00}";
                    MarkDontSave(go);
                    go.transform.SetPositionAndRotation(new Vector3(x, 0f, z), Quaternion.Euler(0f, yaw, 0f));
                    go.transform.localScale = Vector3.one * scale;
                }

                // Natural varied idle stance (works in edit-mode screenshots and animates in play mode).
                Animator animator = go.GetComponentInChildren<Animator>();
                if (animator != null)
                {
                    animator.cullingMode = Application.isPlaying
                        ? AnimatorCullingMode.AlwaysAnimate
                        : AnimatorCullingMode.CullUpdateTransforms;
                    animator.speed = 0.88f + (float)random.NextDouble() * 0.24f;
                    animator.Play("Move", 0, (float)random.NextDouble());
                    animator.Update(0f);
                }

                Color tint = tints[i % tints.Length];
                foreach (Renderer r in go.GetComponentsInChildren<Renderer>(true))
                {
                    if (r is SkinnedMeshRenderer)
                    {
                        r.GetPropertyBlock(block);
                        block.SetColor("_BaseColor", tint);
                        r.SetPropertyBlock(block);
                    }
                }

                _villagers.Add(go.transform);
            }
        }

        private static void MarkDontSave(GameObject root)
        {
            foreach (Transform t in root.GetComponentsInChildren<Transform>(true))
            {
                t.gameObject.hideFlags = HideFlags.DontSave;
            }
        }

        // ------------------------------------------------------------------ stone arched bridge & watermill

        private void BuildBridgeAndWatermill()
        {
            MeshBuilder stone = Mesh(Part.StoneWall);
            MeshBuilder dirt = Mesh(Part.Dirt);

            // ---- Two-Arch Stone Bridge across the East River ----
            Vector3 bc = L.BridgeCenter;
            Vector3 riverDir = Vector3.Cross(L.BridgeAxis, Vector3.up); // along the water, square to the bridge
            Quaternion bRot = Quaternion.LookRotation(riverDir, Vector3.up);
            Vector3 Z = bRot * Vector3.forward; // river direction
            Vector3 X = bRot * Vector3.right;   // across river

            const float bridgeLen = L.BridgeLength;
            const float bridgeW = 5.4f;
            const float crownH = 1.65f;
            const int deckSegs = 28;

            // Arched deck profile: clamp cos >= 0 so endpoints u = ±1 never produce Pow(-eps, 1.35) = NaN.
            float DeckY(float u) => crownH * Mathf.Pow(Mathf.Max(0f, Mathf.Cos(u * Mathf.PI * 0.5f)), 1.35f);

            for (int i = 0; i < deckSegs; i++)
            {
                float u0 = -1f + 2f * i / deckSegs;
                float u1 = -1f + 2f * (i + 1) / deckSegs;
                float x0 = u0 * (bridgeLen * 0.5f), x1 = u1 * (bridgeLen * 0.5f);
                float y0 = DeckY(u0), y1 = DeckY(u1);
                Vector3 p0 = bc + X * x0, p1 = bc + X * x1;

                // Walkable dirt road deck across the bridge.
                Vector3 da = p0 - Z * (bridgeW * 0.45f) + Vector3.up * y0;
                Vector3 db = p1 - Z * (bridgeW * 0.45f) + Vector3.up * y1;
                Vector3 dc = p1 + Z * (bridgeW * 0.45f) + Vector3.up * y1;
                Vector3 dd = p0 + Z * (bridgeW * 0.45f) + Vector3.up * y0;
                Vector3 upN = Vector3.Cross(dc - da, db - da).normalized;
                if (upN.y < 0f) upN = -upN;
                dirt.Quad(da, db, dc, dd, upN);
                _colStone.Quad(da, db, dc, dd, upN);

                // Spandrel faces and the vault under them, finer than the deck so the arch is round.
                const int fine = 5;
                for (int k = 0; k < fine; k++)
                {
                    float f0 = k / (float)fine, f1 = (k + 1f) / fine;
                    Vector3 q0 = Vector3.Lerp(p0, p1, f0), q1 = Vector3.Lerp(p0, p1, f1), edge = Z * (bridgeW * 0.5f);
                    Vector3 low0 = Vector3.up * BridgeArchBottom(Mathf.Lerp(u0, u1, f0), crownH), low1 = Vector3.up * BridgeArchBottom(Mathf.Lerp(u0, u1, f1), crownH);
                    Vector3 top0 = Vector3.up * Mathf.Lerp(y0, y1, f0), top1 = Vector3.up * Mathf.Lerp(y0, y1, f1);
                    stone.Quad(q0 + edge + low0, q1 + edge + low1, q1 + edge + top1, q0 + edge + top0, Z);
                    stone.Quad(q0 - edge + low0, q1 - edge + low1, q1 - edge + top1, q0 - edge + top0, -Z);
                    stone.Quad(q0 - edge + low0, q0 + edge + low0, q1 + edge + low1, q1 - edge + low1, Vector3.down);
                }

                // Smoothly pitched left & right stone parapet walls along the bridge curve.
                float segLen = Mathf.Sqrt((x1 - x0) * (x1 - x0) + (y1 - y0) * (y1 - y0)) + 0.06f;
                float roll = Mathf.Atan2(y1 - y0, x1 - x0) * Mathf.Rad2Deg;
                Quaternion segRot = bRot * Quaternion.Euler(0f, 0f, roll);
                Vector3 segMid = (p0 + p1) * 0.5f;
                float deckMidY = (y0 + y1) * 0.5f;

                foreach (float sz in new[] { -1f, 1f })
                {
                    Vector3 paraP = segMid + Z * (sz * (bridgeW * 0.5f - 0.24f)) + Vector3.up * (deckMidY + 0.52f);
                    stone.Box(paraP, new Vector3(segLen, 1.05f, 0.48f), segRot);
                    _colStone.Box(paraP, new Vector3(segLen, 1.15f, 0.52f), segRot);
                }
            }

            // Three heavy masonry piers standing firmly on the riverbed (west abutment, central pier, east abutment).
            foreach (float px in new[] { -bridgeLen * 0.42f, 0f, bridgeLen * 0.42f })
            {
                Vector3 pier = bc + X * px;
                // The abutments stop below the deck, which comes down to the road over them.
                float bottom = L.RiverBedY - 0.65f, top = px == 0f ? 0.95f : -0.04f;
                stone.Box(pier + Vector3.up * ((bottom + top) * 0.5f), new Vector3(2.2f, top - bottom, bridgeW + 0.5f), bRot);
                if (px == 0f)
                {
                    // A pointed cutwater up- and downstream parts the current: a square pillar set cornerwise.
                    foreach (float sz in new[] { -1f, 1f })
                    {
                        stone.Box(pier + Z * (sz * (bridgeW * 0.5f + 0.25f)) + Vector3.up * ((bottom + 0.55f) * 0.5f), new Vector3(1.5f, 0.55f - bottom, 1.5f), bRot * Quaternion.Euler(0f, 45f, 0f));
                    }
                }
            }

            // Dressed wedge stones that follow the edge of each arch, both sides.
            foreach (float mid in new[] { -0.45f, 0.45f })
            {
                const int samples = 400;
                float reach = 0f;
                Vector2 Edge(int k)
                {
                    float u = mid + Mathf.Lerp(-0.352f, 0.352f, k / (float)samples);
                    return new Vector2(u * bridgeLen * 0.5f, BridgeArchBottom(u, crownH));
                }

                for (int k = 2; k < samples - 1; k++)
                {
                    Vector2 at = Edge(k), way = (Edge(k + 2) - Edge(k - 2)).normalized;
                    reach += Vector2.Distance(at, Edge(k - 1));
                    if (reach < 0.36f || at.y < L.WaterSurfaceY - 0.1f)
                    {
                        continue;
                    }

                    reach = 0f;
                    var outwards = new Vector2(-way.y, way.x);
                    float tall = Mathf.Min(0.36f, DeckY(at.x / (bridgeLen * 0.5f)) - at.y - 0.03f);
                    foreach (float sz in new[] { -1f, 1f })
                    {
                        Vector3 In(float grow) => bc + X * (at.x + outwards.x * grow) + Vector3.up * (at.y + outwards.y * grow) + Z * (sz * bridgeW * 0.5f);
                        Fine(Part.StoneWall).Beam(In(-0.03f), In(tall), 0.35f, 0.14f, Z, Tone(1.14f, 0.14f), Next(0f, 5f), 1.06f);
                    }
                }
            }

            // ---- Riverside watermill (east bank, upstream of the bridge). Its ridge runs along the river. ----
            Vector3 mp = L.WatermillPosition;
            Quaternion mRot = Quaternion.Euler(0f, -14f, 0f), house = Quaternion.Euler(0f, -104f, 0f);
            const float half = 4.7f, deep = 3.6f, floor = 2.6f, eave = 5.3f;
            Stand(mp, -104f, half * 2f, deep * 2f);
            At(mp, house);
            Fine(Part.StoneWall).Box(new Vector3(-half - 0.12f, -1.7f, -deep - 0.12f), new Vector3(half + 0.12f, floor, deep + 0.12f), Tone(1f, 0.03f));
            foreach (float x in new[] { -1f, 1f })
            {
                foreach (float z in new[] { -1f, 1f })
                {
                    Quoins(new Vector3(x * (half + 0.12f), 0f, z * (deep + 0.12f)), x, z, floor);
                }

                Window(new Vector3(x * 2.6f, 1.5f, -deep - 0.12f), -1f, 0.6f, 0.8f, true, ShutterPaints[1], true);
            }

            for (float x = -half + 0.1f; x < half; x += 0.55f)
            {
                Beam(new Vector3(x, floor - 0.1f, -deep - 0.3f), new Vector3(x, floor - 0.1f, deep + 0.3f), 0.15f, 0.18f, Vector3.up, Tone(1f));
            }

            Storey(Part.PlasterWarm, half + 0.05f, deep + 0.22f, floor, eave, 0.95f, ShutterPaints[1], false);
            Gables(Part.PlasterWarm, half + 0.05f, deep + 0.22f, eave, 2.9f, 0.95f);
            GableRoof(Part.RoofTileDark, new Vector3(0f, eave, 0f), Vector3.right, half * 2f, deep * 2f + 0.44f, 2.9f, 0.45f, 0.4f);
            Chimney(new Vector3(1.8f, eave, -2.4f), 9f);
            _chimneyTops.Add(_place.MultiplyPoint3x4(new Vector3(1.8f, 9.35f, -2.4f)));
            Within(Vector3.zero, Quaternion.Euler(0f, 90f, 0f), () => Door(new Vector3(0f, 0f, -half - 0.12f), 1f, true));
            Within(new Vector3(-1.6f, 0f, -deep - 2.2f), Quaternion.identity, () =>
            {
                Boards(2.7f, 2f, 3f, 1.5f, 1f);
                Door(new Vector3(0f, 0f, -2f), 1f, false);
                GableRoof(Part.WoodPlanks, new Vector3(0f, 3f, 0f), Vector3.right, 5.4f, 4f, 1.5f, 0.4f, 0.35f);
            });
            AtTown();
            Vector3 mX = mRot * Vector3.right, mZ = mRot * Vector3.forward;
            Stand(mp + mX * 5.8f - mZ * 1.6f, -104f, 5.4f, 4f);
            _colStone.Box(mp + Vector3.up * 3f, new Vector3(7.8f, 6.2f, 9.8f), mRot);
            _colWood.Box(mp + mX * 5.8f - mZ * 1.6f + Vector3.up * 1.8f, new Vector3(4.2f, 3.6f, 5.6f), mRot);
            BuildWaterwheel(mp - mX * 4.4f + Vector3.up * 1.55f, mRot);
        }

        private static float BridgeArchBottom(float u, float crownH)
        {
            // Two semicircular arches centred at u = -0.45 and u = +0.45 (span ~0.36 each).
            float leftD = Mathf.Abs(u + 0.45f) / 0.36f;
            float rightD = Mathf.Abs(u - 0.45f) / 0.36f;
            float d = Mathf.Min(leftD, rightD);
            if (d < 0.98f)
            {
                return L.WaterSurfaceY + 0.1f + Mathf.Sqrt(1f - d * d) * (crownH * 0.78f);
            }

            return L.RiverBedY;
        }

        private void BuildWaterwheel(Vector3 axlePos, Quaternion millRot)
        {
            var wheelGo = new GameObject("Waterwheel") { hideFlags = HideFlags.DontSave };
            wheelGo.transform.SetParent(_generated, false);
            wheelGo.transform.SetPositionAndRotation(axlePos, millRot);
            _waterwheel = wheelGo.transform;

            var wb = new MeshBuilder { Vary = _detail, GrainAlong = true };
            const float rOuter = 2.25f;
            const float rInner = 1.78f;
            const float width = 1.05f;
            const int paddles = 20;

            // Central horizontal axle into the mill wall.
            wb.Cylinder(new Vector3(-width * 0.7f, 0f, 0f), Vector3.right, 0.24f, 0.24f, width * 1.9f, 10);

            // Twin wooden rims + radial spokes + water paddles.
            for (int i = 0; i < paddles; i++)
            {
                float a0 = i * Mathf.PI * 2f / paddles;
                float a1 = (i + 1) * Mathf.PI * 2f / paddles;
                Vector3 dir = new Vector3(0f, Mathf.Sin(a0), Mathf.Cos(a0));
                Vector3 p0 = new Vector3(0f, Mathf.Sin(a0), Mathf.Cos(a0)) * rInner;
                Vector3 p1 = new Vector3(0f, Mathf.Sin(a1), Mathf.Cos(a1)) * rInner;
                Vector3 seg = p1 - p0;
                Vector3 mid = (p0 + p1) * 0.5f;
                Quaternion rimRot = Quaternion.LookRotation(seg.normalized, mid.normalized);

                foreach (float sx in new[] { -width * 0.46f, width * 0.46f })
                {
                    wb.Box(mid + Vector3.right * sx, new Vector3(0.12f, 0.22f, seg.magnitude + 0.04f), rimRot);
                }

                // Water paddle board extending outward between rims.
                Quaternion padRot = Quaternion.LookRotation(Vector3.Cross(Vector3.right, dir), dir);
                wb.Box(dir * ((rInner + rOuter) * 0.5f), new Vector3(width, rOuter - rInner + 0.08f, 0.08f), padRot);

                if (i % 2 == 0)
                {
                    wb.Cylinder(Vector3.right * (-width * 0.38f), dir, 0.07f, 0.06f, rInner, 6, caps: false);
                    wb.Cylinder(Vector3.right * (width * 0.38f), dir, 0.07f, 0.06f, rInner, 6, caps: false);
                }
            }

            wheelGo.AddComponent<MeshFilter>().sharedMesh = wb.ToMesh("Town_Waterwheel");
            wheelGo.AddComponent<MeshRenderer>().sharedMaterial = MaterialFor(Part.Timber);
        }
    }
}
