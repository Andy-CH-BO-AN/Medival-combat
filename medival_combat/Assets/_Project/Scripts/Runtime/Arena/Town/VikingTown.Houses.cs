using System;
using MedievalCombat.Combat;
using UnityEngine;
using L = MedievalCombat.Arena.TownLayout;

namespace MedievalCombat.Arena
{
    /// <summary>
    /// The buildings. Each stands in its own space: ridge along X, front gable at +X, ground at 0.
    /// Walls are single upright boards between posts, roofs bend a little like real old ones, and a
    /// blanket of snow of uneven thickness lies on them, worn through in places.
    /// </summary>
    public sealed partial class VikingTown
    {
        private const float Eaves = 0.65f;
        private const float GableOverhang = 0.75f;
        /// <summary>Eaves that a man fits under leave him this much (m): right over his head they would hold him fast against the ground.</summary>
        private const float HeadRoom = 2f;
        /// <summary>Under eaves lower than this (m) he does not fit.</summary>
        private const float TooLow = 1.8f;

        /// <summary>One side of a roof: from a line along the ridge down to a line along the eaves.</summary>
        private struct Pitch
        {
            public Func<float, Vector3> Top;
            public Func<float, Vector3> Foot;
            public float Length;
            public bool Thatch;
            /// <summary>Thickness of the lying snow, metres.</summary>
            public float Snow;
        }

        private void BuildHouse(L.House house)
        {
            At(house.Position, house.Rotation);
            float half = house.Length * 0.5f, deep = house.Width * 0.5f, wall = house.Wall;
            float rise = house.Width * Next(0.62f, 0.72f), bow = Next(0.04f, 0.09f), sag = Next(0.18f, 0.4f);
            float level = Next(0.8f, 1.25f);
            bool thatch = house.Roof == L.Roof.Thatch;

            // The long walls bulge like a ship's side; the ridge dips in the middle.
            float Deep(float x) => deep * (1f - bow * Sq(x / half));
            float Ridge(float x) => wall + rise + sag * (Sq(x / half) - 0.5f);

            foreach (float side in new[] { -1f, 1f })
            {
                int bays = Mathf.Max(2, Mathf.RoundToInt(house.Length / 2.3f));
                BoardWall(x => new Vector3(x, 0f, side * Deep(x)), -half, half, _ => wall, Vector3.forward * side, level,
                    house.SideDoor && side > 0f ? 0f : float.NaN);
                for (int i = 0; i <= bays; i++)
                {
                    float x = Mathf.Lerp(-half, half, (float)i / bays);
                    var foot = new Vector3(x, -0.3f, side * (Deep(x) + 0.07f));
                    Mesh(Part.Wood).Beam(foot, foot + Vector3.up * (wall + 0.3f), 0.2f, 0.2f, Vector3.forward, Tone(level * 0.85f), Next(0f, 3f));
                    if (i > 0 && i < bays && Mathf.Abs(x) > 1.3f)
                    {
                        // Raking posts carry the thrust of the roof.
                        Mesh(Part.Wood).Beam(new Vector3(x, -0.2f, side * (Deep(x) + 0.95f)), new Vector3(x, wall - 0.12f, side * (Deep(x) + 0.12f)), 0.16f, 0.16f,
                            Vector3.right, Tone(level * 0.9f), Next(0f, 3f));
                    }
                }

                const int plates = 6;
                for (int i = 0; i < plates; i++)
                {
                    float x0 = Mathf.Lerp(-half - 0.3f, half + 0.3f, (float)i / plates), x1 = Mathf.Lerp(-half - 0.3f, half + 0.3f, (i + 1f) / plates);
                    Mesh(Part.Wood).Beam(new Vector3(x0, wall, side * (Deep(x0) + 0.05f)), new Vector3(x1, wall, side * (Deep(x1) + 0.05f)), 0.2f, 0.24f, Vector3.up,
                        Tone(level * 0.8f), Next(0f, 3f));
                }

                float end = half + GableOverhang;
                Roofing(new Pitch
                {
                    Top = x => new Vector3(x, Ridge(x), 0f),
                    Foot = x => new Vector3(x, wall - 0.28f + sag * 0.3f * Sq(x / half), side * (Deep(x) + Eaves)),
                    Length = end,
                    Thatch = thatch,
                    Snow = Next(0.1f, 0.19f),
                });
            }

            foreach (float side in new[] { -1f, 1f })
            {
                float end = side * half, narrow = Deep(end);
                float Under(float z) => Mathf.Lerp(Ridge(end), wall, Mathf.Abs(z) / narrow) - 0.03f;
                BoardWall(z => new Vector3(end, 0f, z), -narrow, narrow, Under, Vector3.right * side, level, !house.SideDoor && side > 0f ? 0f : float.NaN);
                // Dark boarding behind, so no light comes through the joints or under the roof.
                Mesh(Part.Planks).Sheet(new Vector3(end - side * 0.06f, wall, -narrow), new Vector3(end - side * 0.06f, wall, narrow),
                    new Vector3(end - side * 0.06f, Ridge(end) + 0.1f, 0f), new Vector3(end - side * 0.06f, Ridge(end) + 0.1f, 0f), Tone(level * 0.6f, 0f, 0f));
                Mesh(Part.Wood).Beam(new Vector3(end + side * 0.1f, wall, -narrow), new Vector3(end + side * 0.1f, wall, narrow), 0.18f, 0.22f, Vector3.up, Tone(level * 0.8f), Next(0f, 3f));
                GableBoards(new Vector3(side * (half + GableOverhang), 0f, 0f), side, Ridge(end) + 0.16f, wall - 0.2f, narrow + Eaves, level, house.Length > 12f);
                if (house.SideDoor || side < 0f)
                {
                    Shutter(new Vector3(end + side * 0.06f, wall + rise * 0.22f, 0f), side, level);
                }
            }

            if (house.SideDoor)
            {
                Door(new Vector3(0f, 0f, Deep(0f) + 0.06f), Quaternion.identity, level);
            }
            else
            {
                Door(new Vector3(half + 0.06f, 0f, 0f), Quaternion.Euler(0f, 90f, 0f), level);
            }

            Mesh(Part.Planks).Box(new Vector3(-half + 0.05f, -0.3f, -Deep(half) + 0.06f), new Vector3(half - 0.05f, wall + 0.1f, Deep(half) - 0.06f), Tone(level * 0.6f, 0f, 0f));
            RidgeCap(x => new Vector3(x, Ridge(x) + (thatch ? 0.24f : 0.14f), 0f), half + GableOverhang - 0.1f, level);
            Banks(half, deep, house.SideDoor);
            SolidHouse(half, deep, wall, wall + rise + 0.15f);

            if (house.Smoke)
            {
                float x = Next(-0.25f, 0.25f) * half;
                Vent(new Vector3(x, Ridge(x) + 0.1f, 0f), level);
                Smoke(_place.MultiplyPoint3x4(new Vector3(x, Ridge(x) + 0.75f, 0f)), 1f);
            }

            // Stores against the walls.
            float back = -deep - 0.55f;
            if (house.Length > 11f)
            {
                FirewoodStack(new Vector3(Next(-0.6f, 0.6f) * half, 0f, back), Quaternion.identity, Next(1.6f, 2.8f), Next(0.8f, 1.3f));
            }

            Barrel(new Vector3(half * 0.72f, 0f, deep + 0.75f), Next(0.85f, 1.1f));
            if (_random.Next(2) == 0)
            {
                Barrel(new Vector3(half * 0.72f - 0.85f, 0f, deep + 0.7f), Next(0.7f, 0.9f));
            }
        }

        private static float Sq(float x) => x * x;

        // ------------------------------------------------------------------ parts of a building

        /// <summary>
        /// Upright boards along a line, each a little out of true. <paramref name="door"/> leaves a
        /// doorway at that place on the line.
        /// </summary>
        private void BoardWall(Func<float, Vector3> foot, float from, float to, Func<float, float> top, Vector3 face, float level, float door,
            float doorHalf = 0.62f, float doorHeight = 1.95f, float bottom = -0.35f)
        {
            float at = from;
            TownMesh wood = Mesh(Part.Wood);
            while (at < to - 0.02f)
            {
                float width = Mathf.Min(Next(0.2f, 0.33f), to - at), middle = at + width * 0.5f;
                bool above = !float.IsNaN(door) && Mathf.Abs(middle - door) < doorHalf + width * 0.4f;
                Vector3 a = foot(middle) + Vector3.up * (above ? doorHeight : bottom) + face * Next(-0.02f, 0.025f);
                Vector3 b = foot(middle);
                b.y += top(middle) + 0.04f;
                b += face * Next(-0.012f, 0.012f);
                if (b.y > a.y + 0.05f)
                {
                    // Splashed and rotten at the foot, bleached under the eaves.
                    wood.Beam(a, b, width - 0.012f, 0.07f, face, Tone(level * Next(0.85f, 1.12f), 0.1f, 0.4f, Next(-0.02f, 0.1f)), Next(0f, 9f));
                }

                at += width;
            }
        }

        private void Roofing(Pitch pitch)
        {
            float slope = Vector3.Distance(pitch.Top(0f), pitch.Foot(0f));
            Vector3 down = (pitch.Foot(0f) - pitch.Top(0f)).normalized;
            Vector3 out3 = Vector3.Cross(Vector3.right, down).normalized;
            if (out3.y < 0f)
            {
                out3 = -out3;
            }

            bool flip = Vector3.Dot(Vector3.Cross(down, Vector3.right), out3) < 0f;
            float length = pitch.Length, noise = Next(0f, 400f);
            int along = Mathf.CeilToInt(length * 2f / 0.42f);
            Vector3 On(float u, float v) => Vector3.Lerp(pitch.Top(Mathf.Lerp(-length, length, u)), pitch.Foot(Mathf.Lerp(-length, length, u)), v);
            float N(float u, float v, float scale, float s) => L.Noise(u * length * 2f, v * slope, scale, noise + s);

            float lift;
            if (pitch.Thatch)
            {
                // A thick coat, rounded at the ridge and shaggy at the eaves.
                Color32 straw = Tone(0.52f, 0.1f, 0.75f, 0.03f);
                lift = 0.3f;
                Vector3 Coat(float u, float v) => On(u, Mathf.Min(1f, v)) + out3 * (lift * (0.75f + 0.5f * N(u, v, 0.9f, 3f)) * (v > 0.97f ? 0.55f : 1f));
                Mesh(Part.Thatch).Surface(along, 9, Coat, (_, __) => straw, flip);
                Mesh(Part.Thatch).Surface(along, 1, (u, v) => v < 0.5f ? Coat(u, 1f) : On(u, 1f) - out3 * (0.05f + 0.08f * N(u, 0f, 0.35f, 7f)), (_, __) => Tone(0.4f, 0f, 0f), flip);
                foreach (float end in new[] { 0f, 1f })
                {
                    Mesh(Part.Thatch).Surface(1, 9, (u, v) => u < 0.5f ? Coat(end, v) : On(end, v) - out3 * 0.04f, (_, __) => Tone(0.4f, 0f, 0f), flip ^ end < 0.5f);
                }
            }
            else
            {
                // Rows of shingles, each lying over the next.
                lift = 0.12f;
                int rows = Mathf.Max(5, Mathf.RoundToInt(slope / 0.38f));
                TownMesh shingle = Mesh(Part.Shingle);
                for (int r = 0; r < rows; r++)
                {
                    float v0 = (float)r / rows, v1 = Mathf.Min(1f, (r + 1.12f) / rows), jitter = r * 13.7f, end = r == rows - 1 ? -0.04f : 0.02f; // the last row down past the boards
                    Color32 tone = Tone(1.05f, 0.18f, 1f, 0.05f);
                    float Ragged(float u) => (L.Noise(u * length * 2f, jitter, 0.22f, noise) - 0.5f) * 0.09f / slope;
                    shingle.Surface(along, 1, (u, v) => On(u, Mathf.Lerp(v0, v1 + Ragged(u), v)) + out3 * Mathf.Lerp(0.02f, lift, v), (_, __) => tone, flip, new Vector2(Next(0f, 1f), Next(0f, 1f)));
                    shingle.Surface(along, 1, (u, v) => On(u, v1 + Ragged(u)) + out3 * Mathf.Lerp(lift, end, v), (_, __) => TownMesh.Paint(Color.white * 0.45f, 0f), flip);
                }
            }

            // Boards under it, seen from below.
            Mesh(Part.Planks).Surface(Mathf.Max(4, along / 4), 1, (u, v) => On(u, v) - out3 * 0.03f, (_, __) => TownMesh.Paint(Color.white * 0.5f, 0f), !flip);

            // The snow: thick in the middle of the slope, thin and torn where wind and warmth reach.
            float bare = Next(0.30f, 0.46f), thick = pitch.Snow;
            float Depth(float u, float v)
            {
                float edge = Mathf.Clamp01(Mathf.Min(u, 1f - u) * length * 2f / 0.35f) * Mathf.Clamp01((1f - v) * slope / 0.2f + 0.25f);
                float worn = 0.65f * N(u, v, 2.4f, 30f) + 0.35f * N(u, v, 0.8f, 60f) - bare + 0.13f * Mathf.Sin(v * Mathf.PI);
                return worn > 0f ? thick * Mathf.Min(1f, worn * 5f) * (0.75f + 0.5f * N(u, v, 0.5f, 90f)) * edge : -0.1f + worn * 0.4f;
            }

            Mesh(Part.Snow).Surface(along, Mathf.CeilToInt(slope / 0.36f), (u, v) => On(u, v) + out3 * (lift + Depth(u, v)), (_, __) => Plain, flip);
        }

        /// <summary>The boards along a gable's edges, crossing over the ridge with carved ends.</summary>
        private void GableBoards(Vector3 at, float side, float top, float foot, float reach, float level, bool carved)
        {
            foreach (float way in new[] { -1f, 1f })
            {
                var low = new Vector3(at.x, foot - 0.12f, way * (reach + 0.1f));
                var peak = new Vector3(at.x, top + 0.12f, 0f);
                Vector3 along = (peak - low).normalized;
                Vector3 set = Vector3.right * (side * (0.05f + way * 0.03f));
                Color32 tone = Tone(level * 0.95f);
                Mesh(Part.Wood).Beam(low + set, peak + along * 0.85f + set, 0.26f, 0.06f, Vector3.right, tone, Next(0f, 5f));
                if (carved)
                {
                    Beast(peak + along * 0.8f + set, Quaternion.LookRotation(Vector3.right, along) , -way, 0.42f, tone);
                }
            }
        }

        /// <summary>
        /// A dragon's head carved from a board: neck, brow, open jaws. Local Y is the way it grows;
        /// it looks to local X times <paramref name="look"/>.
        /// </summary>
        private void Beast(Vector3 at, Quaternion turned, float look, float size, Color32 tone)
        {
            TownMesh wood = Mesh(Part.Wood);
            Vector3 P(float x, float y) => at + turned * new Vector3(x * look * size, y * size, 0f);
            Vector3 face = turned * Vector3.forward;
            float thick = size * 0.24f;
            wood.Beam(P(0f, -0.1f), P(0.12f, 0.75f), size * 0.5f, thick, face, tone, 0f, 0.85f);
            wood.Beam(P(0.05f, 0.7f), P(0.62f, 1.18f), size * 0.46f, thick, face, tone, 1f, 0.8f);
            wood.Beam(P(0.5f, 1.2f), P(1.25f, 1.12f), size * 0.24f, thick * 0.9f, face, tone, 2f, 0.55f);
            wood.Beam(P(0.5f, 0.98f), P(1.1f, 0.78f), size * 0.15f, thick * 0.8f, face, tone, 3f, 0.6f);
            wood.Beam(P(0.32f, 1.2f), P(-0.15f, 1.62f), size * 0.2f, thick * 0.7f, face, tone, 4f, 0.3f);
            wood.Beam(P(1.12f, 1.16f), P(1.2f, 1.4f), size * 0.13f, thick * 0.7f, face, tone, 5f, 0.4f);
        }

        private void RidgeCap(Func<float, Vector3> ridge, float half, float level)
        {
            const int pieces = 8;
            for (int i = 0; i < pieces; i++)
            {
                Vector3 a = ridge(Mathf.Lerp(-half, half, (float)i / pieces)), b = ridge(Mathf.Lerp(-half, half, (i + 1f) / pieces));
                Mesh(Part.Wood).Beam(a, b, 0.24f, 0.14f, Vector3.up, Tone(level * 0.9f), Next(0f, 4f));
            }

            float noise = Next(0f, 300f);
            Mesh(Part.Snow).Surface(24, 6, (u, v) =>
            {
                Vector3 p = ridge(Mathf.Lerp(-half, half, u));
                float a = Mathf.Lerp(-100f, 100f, v) * Mathf.Deg2Rad, r = 0.06f + 0.2f * (L.Noise(u * half * 2f, 0f, 1.3f, noise) - 0.18f);
                return p + new Vector3(0f, 0.02f + Mathf.Cos(a) * r, Mathf.Sin(a) * (r + 0.1f));
            }, (_, __) => Plain);
        }

        private void Door(Vector3 foot, Quaternion turned, float level, float half = 0.55f, float height = 1.9f)
        {
            Matrix4x4 place = _place;
            _place = place * Matrix4x4.TRS(foot, turned, Vector3.one);
            Color32 frame = Tone(level * 0.7f, 0.05f, 0.6f);
            TownMesh wood = Mesh(Part.Wood);
            foreach (float side in new[] { -1f, 1f })
            {
                wood.Beam(new Vector3(side * (half + 0.1f), -0.2f, 0.05f), new Vector3(side * (half + 0.1f), height + 0.1f, 0.05f), 0.2f, 0.22f, Vector3.forward, frame, Next(0f, 3f));
            }

            wood.Beam(new Vector3(-half - 0.35f, height + 0.2f, 0.06f), new Vector3(half + 0.35f, height + 0.2f, 0.06f), 0.22f, 0.26f, Vector3.forward, frame, Next(0f, 3f));
            wood.Beam(new Vector3(-half - 0.2f, 0.04f, 0.1f), new Vector3(half + 0.2f, 0.04f, 0.1f), 0.14f, 0.34f, Vector3.forward, frame, Next(0f, 3f));
            Mesh(Part.Planks).Box(new Vector3(-half, 0.08f, -0.05f), new Vector3(half, height + 0.1f, 0.03f), Tone(1.15f, 0.2f, 0.2f, 0.08f), Next(0f, 2f));
            foreach (float y in new[] { 0.45f, height - 0.35f })
            {
                Mesh(Part.Iron).Box(new Vector3(-half, y, 0.03f), new Vector3(half * 0.7f, y + 0.07f, 0.05f), Plain);
            }

            Mesh(Part.Iron).Log(new Vector3(half * 0.75f, 0.95f, 0.03f), new Vector3(half * 0.75f, 0.95f, 0.11f), 0.035f, 0.05f, 8, Plain);
            _place = place;
        }

        private void Shutter(Vector3 at, float side, float level)
        {
            Mesh(Part.Planks).Beam(at + Vector3.down * 0.32f, at + Vector3.up * 0.32f, 0.5f, 0.06f, Vector3.right * side, Tone(0.8f, 0.2f, 0.3f), Next(0f, 4f));
            foreach (float y in new[] { -0.36f, 0.36f })
            {
                Mesh(Part.Wood).Beam(at + new Vector3(0f, y, -0.36f), at + new Vector3(0f, y, 0.36f), 0.09f, 0.12f, Vector3.right * side, Tone(level * 0.8f), Next(0f, 4f));
            }
        }

        /// <summary>The little louvred hood the hearth's smoke leaves by.</summary>
        private void Vent(Vector3 at, float level)
        {
            foreach (float x in new[] { -0.45f, 0.45f })
            {
                foreach (float z in new[] { -0.3f, 0.3f })
                {
                    Mesh(Part.Wood).Beam(at + new Vector3(x, -0.2f, z), at + new Vector3(x, 0.55f, z), 0.1f, 0.1f, Vector3.forward, Tone(level * 0.7f));
                }
            }

            foreach (float side in new[] { -1f, 1f })
            {
                Mesh(Part.Shingle).Beam(at + new Vector3(0f, 0.86f, side * 0.02f), at + new Vector3(0f, 0.46f, side * 0.62f), 1.35f, 0.07f, new Vector3(0f, 0.8f, side * 0.6f), Tone(1f));
                Mesh(Part.Snow).Beam(at + new Vector3(0f, 0.94f, side * 0.02f), at + new Vector3(0f, 0.6f, side * 0.5f), 1.2f, 0.09f, new Vector3(0f, 0.8f, side * 0.6f), Plain);
            }
        }

        /// <summary>Snow drifted against the walls, but not before the door.</summary>
        private void Banks(float half, float deep, bool sideDoor)
        {
            float noise = Next(0f, 300f), whole = 4f * (half + deep);
            Vector3 Round(float u, out Vector3 away)
            {
                float d = u * whole;
                if (d < half * 2f) { away = Vector3.back; return new Vector3(-half + d, 0f, -deep); }
                d -= half * 2f;
                if (d < deep * 2f) { away = Vector3.right; return new Vector3(half, 0f, -deep + d); }
                d -= deep * 2f;
                if (d < half * 2f) { away = Vector3.forward; return new Vector3(half - d, 0f, deep); }
                d -= half * 2f;
                away = Vector3.left;
                return new Vector3(-half, 0f, deep - d);
            }

            Mesh(Part.Snow).Surface(Mathf.CeilToInt(whole / 0.5f), 4, (u, v) =>
            {
                Vector3 p = Round(Mathf.Min(u, 0.99999f), out Vector3 away);
                float high = 0.1f + 0.5f * L.Noise(u * whole, 0f, 1.6f, noise), wide = 0.7f + 0.8f * L.Noise(u * whole, 9f, 1.9f, noise);
                Vector3 door = sideDoor ? new Vector3(0f, 0f, deep) : new Vector3(half, 0f, 0f);
                high *= Mathf.SmoothStep(0f, 1f, (Vector3.Distance(p, door) - 0.8f) / 0.9f);
                return p + away * (wide * v) + Vector3.up * (high * (1f - v) * (1f - v * 0.4f) - 0.12f * v);
            }, (_, __) => Plain, true);
        }

        /// <summary>
        /// A house nobody can go into is solid all through, walls and roof: through thin walls a crowd
        /// presses men in, and out of a solid one they are pushed again. Nor may it press them fast under the
        /// eaves: there is room for a man there, or none at all.
        /// </summary>
        private void SolidHouse(float half, float deep, float wall, float top)
        {
            SolidBox(half, deep, wall);
            float end = half + GableOverhang, out_ = deep + Eaves, foot = wall - 0.28f;
            if (foot < TooLow)
            {
                SolidBox(end, out_, foot).AddComponent<InvisibleWall>();
            }
            else
            {
                foot = Mathf.Max(foot, HeadRoom);
            }

            SolidBlock(new[]
            {
                new Vector3(-end, foot, -out_), new Vector3(end, foot, -out_), new Vector3(-end, foot, out_),
                new Vector3(end, foot, out_), new Vector3(-end, top, 0f), new Vector3(end, top, 0f),
            }, new[] { 0, 4, 5, 0, 5, 1, 2, 3, 5, 2, 5, 4, 0, 2, 4, 1, 5, 3, 0, 1, 3, 0, 3, 2 });
        }

        private GameObject SolidBox(float half, float deep, float top)
        {
            var corners = new Vector3[8];
            for (int i = 0; i < corners.Length; i++)
            {
                corners[i] = new Vector3((i & 1) == 0 ? -half : half, (i & 2) == 0 ? -0.5f : top, (i & 4) == 0 ? -deep : deep);
            }

            return SolidBlock(corners, new[] { 0, 2, 3, 0, 3, 1, 4, 5, 7, 4, 7, 6, 0, 4, 6, 0, 6, 2, 1, 3, 7, 1, 7, 5, 0, 1, 5, 0, 5, 4, 2, 6, 7, 2, 7, 3 });
        }

        private GameObject SolidBlock(Vector3[] corners, int[] triangles, SurfaceKind kind = SurfaceKind.Wood)
        {
            for (int i = 0; i < corners.Length; i++)
            {
                corners[i] = _place.MultiplyPoint3x4(corners[i]);
            }

            GameObject go = Child("House");
            go.AddComponent<Surface>().Kind = kind;
            var block = go.AddComponent<MeshCollider>();
            block.convex = true;
            block.sharedMesh = Keep(new Mesh { name = "Solid House", vertices = corners, triangles = triangles, hideFlags = HideFlags.DontSave });
            return go;
        }

        private void SolidRoof(float half, float deep, float foot, float top)
        {
            TownMesh solid = Solid();
            foreach (float side in new[] { -1f, 1f })
            {
                solid.Sheet(new Vector3(-half, foot, side * deep), new Vector3(half, foot, side * deep), new Vector3(half, top, 0f), new Vector3(-half, top, 0f), Plain);
            }
        }

        // ------------------------------------------------------------------ the mead hall

        private const float HallFloor = 0.12f;

        /// <summary>
        /// The jarl's hall: a high nave over two aisles, each with its own roof, a lantern on the
        /// ridge, a porch towards the square, and inside two rows of carved posts, a long hearth,
        /// benches and the high seat.
        /// </summary>
        private void BuildHall()
        {
            L.House hall = L.Hall;
            At(hall.Position, hall.Rotation);
            float half = hall.Length * 0.5f, deep = hall.Width * 0.5f;
            const float wall = 2.9f, nave = 4.9f, step = 5.6f, eaves = 7.1f, ridge = 12.6f, level = 0.82f;
            float Bend(float x) => 0.55f * Sq(x / half);

            foreach (float side in new[] { -1f, 1f })
            {
                BoardWall(x => new Vector3(x, 0f, side * deep), -half, half, _ => wall, Vector3.forward * side, level, float.NaN);
                BoardWall(x => new Vector3(x, 0f, side * nave), -half, half, _ => eaves + 0.1f, Vector3.forward * side, level * 0.9f, float.NaN, bottom: step - 0.5f);
                for (int i = 0; i <= 10; i++)
                {
                    float x = Mathf.Lerp(-half, half, i / 10f);
                    Mesh(Part.Wood).Beam(new Vector3(x, -0.3f, side * (deep + 0.1f)), new Vector3(x, wall, side * (deep + 0.1f)), 0.3f, 0.3f, Vector3.forward, Tone(level * 0.8f), Next(0f, 5f));
                    Mesh(Part.Wood).Beam(new Vector3(x, step, side * (nave + 0.1f)), new Vector3(x, eaves, side * (nave + 0.1f)), 0.22f, 0.22f, Vector3.forward, Tone(level * 0.75f), Next(0f, 5f));
                    if (i > 0 && i < 10)
                    {
                        Mesh(Part.Wood).Beam(new Vector3(x, -0.2f, side * (deep + 1.35f)), new Vector3(x, wall - 0.1f, side * (deep + 0.2f)), 0.24f, 0.22f, Vector3.right, Tone(level * 0.85f), Next(0f, 5f));
                    }
                }

                Mesh(Part.Wood).Beam(new Vector3(-half - 0.4f, wall, side * deep), new Vector3(half + 0.4f, wall, side * deep), 0.3f, 0.3f, Vector3.up, Tone(level * 0.7f));
                Roofing(new Pitch
                {
                    Top = x => new Vector3(x, step + 0.15f, side * (nave - 0.05f)),
                    Foot = x => new Vector3(x, wall - 0.35f + Bend(x) * 0.3f, side * (deep + 0.95f)),
                    Length = half + 0.8f, Snow = 0.17f,
                });
                Roofing(new Pitch
                {
                    Top = x => new Vector3(x, ridge + Bend(x), 0f),
                    Foot = x => new Vector3(x, eaves - 0.55f + Bend(x) * 0.5f, side * (nave + 0.95f)),
                    Length = half + 1.1f, Snow = 0.17f,
                });
            }

            foreach (float side in new[] { -1f, 1f })
            {
                float end = side * half;
                float Under(float z)
                {
                    float d = Mathf.Abs(z);
                    return d < nave ? Mathf.Lerp(ridge + 0.5f, eaves, d / nave) : Mathf.Lerp(step, wall, (d - nave) / (deep - nave));
                }

                BoardWall(z => new Vector3(end, 0f, z), -deep, deep, z => Under(z) - 0.05f, Vector3.right * side, level, side > 0f ? 0f : float.NaN, 1.15f, 2.9f);
                foreach (float y in new[] { wall + 0.25f, eaves })
                {
                    float reach = y > 5f ? nave : deep;
                    Mesh(Part.Wood).Beam(new Vector3(end + side * 0.12f, y, -reach), new Vector3(end + side * 0.12f, y, reach), 0.26f, 0.28f, Vector3.up, Tone(level * 0.7f), Next(0f, 5f));
                }

                GableBoards(new Vector3(side * (half + 1.1f), 0f, 0f), side, ridge + 0.75f, eaves - 0.45f, nave + 0.95f, level, true);
                foreach (float z in new[] { -2.6f, 2.6f })
                {
                    RoundShield(new Vector3(end + side * 0.24f, 4.6f, z), Quaternion.LookRotation(Vector3.right * side), z > 0f);
                }

                RoundShield(new Vector3(end + side * 0.24f, 8.9f, 0f), Quaternion.LookRotation(Vector3.right * side), side > 0f);
            }

            RidgeCap(x => new Vector3(x, ridge + Bend(x) + 0.14f, 0f), half + 0.9f, level);
            Lantern(new Vector3(0f, ridge - 0.55f, 0f), 4.2f, 1.25f, 1.7f, 1.5f, level);
            Porch(half, level);
            Banks(half, deep, false);
            Inside(half, deep, nave, wall, step, eaves, level);

            // Walls one can walk between, with the doorway open.
            TownMesh solid = Solid();
            foreach (float side in new[] { -1f, 1f })
            {
                solid.Box(new Vector3(-half, -0.5f, side * deep - 0.12f), new Vector3(half, wall + 0.2f, side * deep + 0.12f), Plain);
                solid.Sheet(new Vector3(-half - 0.8f, wall - 0.35f, side * (deep + 0.95f)), new Vector3(half + 0.8f, wall - 0.35f, side * (deep + 0.95f)),
                    new Vector3(half + 0.8f, step + 0.2f, side * nave), new Vector3(-half - 0.8f, step + 0.2f, side * nave), Plain);
                solid.Sheet(new Vector3(-half, step, side * nave), new Vector3(half, step, side * nave), new Vector3(half, eaves, side * nave), new Vector3(-half, eaves, side * nave), Plain);
                solid.Box(new Vector3(half - 0.12f, -0.5f, side > 0f ? 1.1f : -deep), new Vector3(half + 0.12f, eaves, side > 0f ? deep : -1.1f), Plain);
            }

            solid.Box(new Vector3(-half - 0.12f, -0.5f, -deep), new Vector3(-half + 0.12f, eaves, deep), Plain);
            solid.Box(new Vector3(half - 0.12f, 2.9f, -1.1f), new Vector3(half + 0.12f, eaves, 1.1f), Plain);
            SolidRoof(half + 1.1f, nave + 0.95f, eaves - 0.5f, ridge + 0.3f);
            Smoke(_place.MultiplyPoint3x4(new Vector3(0f, ridge + 2.2f, 0f)), 1.7f);
        }

        /// <summary>A small house on the ridge that lets the smoke out.</summary>
        private void Lantern(Vector3 at, float half, float deep, float high, float rise, float level)
        {
            foreach (float side in new[] { -1f, 1f })
            {
                BoardWall(x => at + new Vector3(x, 0f, side * deep), -half, half, _ => high * 0.62f, Vector3.forward * side, level, float.NaN);
                for (int i = 0; i <= 5; i++)
                {
                    float x = Mathf.Lerp(-half, half, i / 5f);
                    Mesh(Part.Wood).Beam(at + new Vector3(x, 0f, side * deep), at + new Vector3(x, high, side * deep), 0.16f, 0.16f, Vector3.forward, Tone(level * 0.7f));
                }

                Roofing(new Pitch
                {
                    Top = x => at + new Vector3(x, high + rise, 0f),
                    Foot = x => at + new Vector3(x, high - 0.25f, side * (deep + 0.55f)),
                    Length = half + 0.6f, Snow = 0.14f,
                });
                BoardWall(z => at + new Vector3(side * half, 0f, z), -deep, deep, z => high + rise * (1f - Mathf.Abs(z) / deep) - 0.05f, Vector3.right * side, level, float.NaN);
                GableBoards(new Vector3(at.x + side * (half + 0.6f), 0f, 0f), side, at.y + high + rise + 0.1f, at.y + high - 0.2f, deep + 0.55f, level, true);
            }
        }

        private void Porch(float half, float level)
        {
            const float outwards = 3.4f, deep = 2.3f, high = 3.1f, rise = 2.5f;
            foreach (float side in new[] { -1f, 1f })
            {
                foreach (float x in new[] { 0.25f, 1.75f, outwards })
                {
                    var foot = new Vector3(half + x, -0.3f, side * deep);
                    Mesh(Part.Wood).Log(foot, foot + Vector3.up * (high + 0.3f), 0.19f, 0.16f, 12, Tone(level * 0.75f), Next(0f, 3f));
                    Solid().Box(foot + new Vector3(-0.17f, 0f, -0.17f), foot + new Vector3(0.17f, high, 0.17f), Plain);
                    // Rings carved into the posts.
                    foreach (float y in new[] { 0.9f, 1.05f, 2.6f })
                    {
                        Mesh(Part.Wood).Log(foot + Vector3.up * y, foot + Vector3.up * (y + 0.08f), 0.225f, 0.225f, 12, Tone(level * 0.6f));
                    }
                }

                Mesh(Part.Wood).Beam(new Vector3(half, high, side * deep), new Vector3(half + outwards + 0.4f, high, side * deep), 0.24f, 0.26f, Vector3.up, Tone(level * 0.7f));
                Func<float, Vector3> top = x => new Vector3(half + outwards * 0.5f + x, high + rise, 0f), foot2 = x => new Vector3(half + outwards * 0.5f + x, high - 0.35f, side * (deep + 0.6f));
                Roofing(new Pitch { Top = top, Foot = foot2, Length = outwards * 0.5f + 0.5f, Snow = 0.16f });
                Solid().Sheet(foot2(-2f), foot2(2f), top(2f), top(-2f), Plain);
                BoardWall(x => new Vector3(half + x, 0f, side * deep), 0.3f, outwards - 0.2f, _ => 0.95f, Vector3.forward * side, level, float.NaN);
                Solid().Box(new Vector3(half, -0.3f, side * deep - 0.08f), new Vector3(half + outwards, 0.95f, side * deep + 0.08f), Plain);
                TorchStand(new Vector3(half + outwards + 1.3f, 0f, side * (deep + 0.7f)), side > 0f);
            }

            GableBoards(new Vector3(half + outwards + 0.5f, 0f, 0f), 1f, high + rise + 0.12f, high - 0.3f, deep + 0.6f, level, true);
            Mesh(Part.Wood).Beam(new Vector3(half + outwards + 0.1f, high + 0.05f, -deep - 0.3f), new Vector3(half + outwards + 0.1f, high + 0.05f, deep + 0.3f), 0.3f, 0.28f, Vector3.right, Tone(level * 0.7f));
            RoundShield(new Vector3(half + outwards + 0.28f, high + 0.95f, 0f), Quaternion.LookRotation(Vector3.right), true);
            RidgeCap(x => new Vector3(half + outwards * 0.5f + x, high + rise + 0.14f, 0f), outwards * 0.5f + 0.4f, level);

            // The doors stand open.
            foreach (float side in new[] { -1f, 1f })
            {
                Mesh(Part.Wood).Beam(new Vector3(half + 0.05f, -0.1f, side * 1.25f), new Vector3(half + 0.05f, 3.05f, side * 1.25f), 0.3f, 0.34f, Vector3.right, Tone(level * 0.6f));
                Mesh(Part.Planks).Beam(new Vector3(half + 0.75f, 0.1f, side * 1.3f), new Vector3(half + 0.75f, 2.85f, side * 1.3f), 1.1f, 0.08f, Vector3.forward, Tone(1.1f, 0.1f, 0.1f, 0.1f));
            }

            Mesh(Part.Wood).Beam(new Vector3(half + 0.05f, 3.05f, -1.6f), new Vector3(half + 0.05f, 3.05f, 1.6f), 0.32f, 0.36f, Vector3.right, Tone(level * 0.6f));
            Mesh(Part.Planks).Beam(new Vector3(half - 0.2f, 0.03f, 0f), new Vector3(half + outwards, 0.03f, 0f), deep * 2f - 0.3f, 0.16f, Vector3.up, Tone(0.95f, 0.05f, 0.35f));
            Solid().Box(new Vector3(half - 0.3f, -0.4f, -deep), new Vector3(half + outwards, 0.11f, deep), Plain);
        }

        private void Inside(float half, float deep, float nave, float wall, float step, float eaves, float level)
        {
            // The floor and the inner side of the walls.
            Mesh(Part.Planks).Quad(new Vector3(-half, HallFloor, -deep), new Vector3(-half, HallFloor, deep), new Vector3(half, HallFloor, deep), new Vector3(half, HallFloor, -deep), Tone(0.8f, 0f, 0f));
            Solid().Box(new Vector3(-half, -0.5f, -deep), new Vector3(half, HallFloor, deep), Plain);
            for (int i = 0; i < 6; i++)
            {
                float x = Mathf.Lerp(-half + 2.6f, half - 2.6f, i / 5f);
                foreach (float side in new[] { -1f, 1f })
                {
                    var foot = new Vector3(x, 0f, side * (nave - 0.15f));
                    Mesh(Part.Wood).Log(foot, foot + Vector3.up * eaves, 0.24f, 0.2f, 12, Tone(level * 0.95f, 0.1f, 0f, 0.1f), Next(0f, 5f));
                    foreach (float y in new[] { 0.25f, 1.9f, 2.1f, 4.4f })
                    {
                        Mesh(Part.Wood).Log(foot + Vector3.up * y, foot + Vector3.up * (y + 0.1f), 0.29f, 0.29f, 12, Tone(level * 0.7f, 0.1f, 0f, 0.15f));
                    }

                    Solid().Box(foot + new Vector3(-0.2f, 0f, -0.2f), foot + new Vector3(0.2f, eaves, 0.2f), Plain);
                    // Braces up to the tie beam.
                    Mesh(Part.Wood).Beam(foot + Vector3.up * (eaves - 1.6f), new Vector3(x, eaves - 0.1f, side * (nave - 1.6f)), 0.16f, 0.16f, Vector3.right, Tone(level * 0.8f, 0.1f, 0f));
                    RoundShield(foot + new Vector3(0f, 2.9f, -side * 0.3f), Quaternion.LookRotation(Vector3.back * side), (i + (side > 0f ? 1 : 0)) % 2 == 0);
                }

                Mesh(Part.Wood).Beam(new Vector3(x, eaves, -nave), new Vector3(x, eaves, nave), 0.28f, 0.3f, Vector3.up, Tone(level * 0.85f, 0.1f, 0f), Next(0f, 5f));
                Mesh(Part.Wood).Beam(new Vector3(x, eaves, 0f), new Vector3(x, eaves + 5f, 0f), 0.18f, 0.18f, Vector3.right, Tone(level * 0.8f, 0.1f, 0f));
            }

            // The long hearth.
            const float hearth = 5.5f;
            for (int i = 0; i < 26; i++)
            {
                float u = i / 26f * 4f, s = u % 1f;
                Vector3 p = u < 1f ? new Vector3(Mathf.Lerp(-hearth, hearth, s), 0f, -0.8f) : u < 2f ? new Vector3(hearth, 0f, Mathf.Lerp(-0.8f, 0.8f, s))
                    : u < 3f ? new Vector3(Mathf.Lerp(hearth, -hearth, s), 0f, 0.8f) : new Vector3(-hearth, 0f, Mathf.Lerp(0.8f, -0.8f, s));
                Mesh(Part.Rock).Stone(p + Vector3.up * 0.2f, new Vector3(Next(0.3f, 0.48f), 0.2f, Next(0.2f, 0.27f)), Next(0f, 90f), Tone(0.6f, 0.2f, 0f), 4);
            }

            Solid(SurfaceKind.Stone).Box(new Vector3(-hearth - 0.3f, 0f, -1f), new Vector3(hearth + 0.3f, 0.36f, 1f), Plain);
            for (int i = 0; i < 9; i++)
            {
                float x = Mathf.Lerp(-hearth + 0.6f, hearth - 0.6f, i / 8f);
                Mesh(Part.Bark).Log(new Vector3(x - 0.45f, 0.24f, Next(-0.4f, 0f)), new Vector3(x + 0.45f, 0.36f, Next(0f, 0.4f)), 0.09f, 0.08f, 7, Tone(0.35f, 0.1f, 0f));
            }

            foreach (float x in new[] { -3.6f, 0f, 3.6f })
            {
                Fire(_place.MultiplyPoint3x4(new Vector3(x, 0.4f, 0f)), 0.5f, true, 16f);
            }

            // Tables and benches down both sides, and the high seat at the far end.
            foreach (float side in new[] { -1f, 1f })
            {
                foreach (float x in new[] { -4.6f, 1.1f, 6.8f })
                {
                    Table(new Vector3(x, HallFloor, side * 3f), 4.4f, 0.9f, true);
                }

                Mesh(Part.Planks).Box(new Vector3(-half + 0.3f, 0.1f, side > 0f ? deep - 1.4f : -deep + 0.15f), new Vector3(half - 0.4f, 0.55f, side > 0f ? deep - 0.15f : -deep + 1.4f), Tone(0.9f, 0.1f, 0f));
                Solid().Box(new Vector3(-half + 0.3f, 0f, side > 0f ? deep - 1.4f : -deep), new Vector3(half - 0.4f, 0.55f, side > 0f ? deep : -deep + 1.4f), Plain);
                for (int i = 0; i < 5; i++)
                {
                    float x = Mathf.Lerp(-half + 3f, half - 4f, i / 4f);
                    Mesh(Part.Wool).Box(new Vector3(x - 0.8f, 0.55f, side * (deep - 0.75f) - 0.5f), new Vector3(x + 0.8f, 0.64f, side * (deep - 0.75f) + 0.5f), Dyed(Next(0.3f, 0.6f), Next(0.2f, 0.34f), 0.2f, 0f));
                }
            }

            float back = -half + 1.6f;
            Mesh(Part.Planks).Box(new Vector3(-half + 0.2f, 0.1f, -2.6f), new Vector3(back + 1.4f, 0.42f, 2.6f), Tone(1f, 0f, 0f));
            Solid().Box(new Vector3(-half + 0.2f, 0f, -2.6f), new Vector3(back + 1.4f, 0.42f, 2.6f), Plain);
            Mesh(Part.Wood).Box(new Vector3(back - 0.5f, 0.42f, -0.7f), new Vector3(back + 0.4f, 0.95f, 0.7f), Tone(level, 0f, 0f, 0.15f));
            Mesh(Part.Wood).Box(new Vector3(back - 0.62f, 0.42f, -0.8f), new Vector3(back - 0.45f, 2.3f, 0.8f), Tone(level, 0f, 0f, 0.15f));
            Mesh(Part.Wool).Box(new Vector3(back - 0.45f, 0.95f, -0.62f), new Vector3(back + 0.44f, 1.02f, 0.62f), Dyed(0.5f, 0.1f, 0.08f, 0f));
            Solid().Box(new Vector3(back - 0.62f, 0.42f, -0.8f), new Vector3(back + 0.4f, 1f, 0.8f), Plain);
            foreach (float side in new[] { -1f, 1f })
            {
                Mesh(Part.Wood).Log(new Vector3(back - 0.5f, 0.4f, side * 0.95f), new Vector3(back - 0.5f, 2.9f, side * 0.95f), 0.13f, 0.11f, 10, Tone(level * 0.8f, 0f, 0f, 0.2f));
                Beast(new Vector3(back - 0.5f, 2.85f, side * 0.95f), Quaternion.identity, 1f, 0.45f, Tone(level * 0.8f, 0f, 0f, 0.2f));
                Banner(new Vector3(-half + 0.25f, 5.4f, side * 2.6f), Vector3.forward, 1.2f, 3f, side > 0f);
            }
        }
    }
}
