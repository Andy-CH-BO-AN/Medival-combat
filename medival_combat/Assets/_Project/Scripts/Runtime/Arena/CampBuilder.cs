using System;
using MedievalCombat.Climbing;
using UnityEngine;

namespace MedievalCombat.Arena
{
    /// <summary>What a camp is made of; each town has its own materials for it.</summary>
    internal enum CampStuff
    {
        /// <summary>Logs with their bark on.</summary>
        Round,
        Planks,
        Canvas,
        Red,
        Blanket,
        Rock,
        Iron,
        Straw,
        Rope,
        /// <summary>Only where <see cref="CampTools.Snow"/>.</summary>
        Snow,
    }

    /// <summary>The hands of the town that builds the camp. All of them work in the present space.</summary>
    internal sealed class CampTools
    {
        public Func<CampStuff, TownMesh> Mesh;
        public Action<Vector3, Quaternion, Action> Within;
        /// <summary>A box nothing goes through; of stone, or else of wood.</summary>
        public Action<Vector3, Vector3, bool> Solid;
        public Func<float, float, float> Next;
        public Func<Color, float, Color32> Dye;
        /// <summary>Flames of this radius, and how far they shine; 0: no light.</summary>
        public Action<Vector3, float, float> Fire;
        public Action<Vector3> Smoke;
        public Action<Ladder.Plan> Ladder;
        public Action<Vector3, float> Barrel, Sack;
        public Action<Vector3, float, float, float> Crate;
        /// <summary>Something stands here, this wide and deep: no grass grows under it.</summary>
        public Action<Vector3, float, float, float> Stand;
        /// <summary>Cloth has to be drawn on both sides, and snow lies on everything.</summary>
        public bool BothSides, Snow;
        public Color Canvas, Red, Blanket;
    }

    /// <summary>
    /// Draws the bandits' camp of a <see cref="CampSite"/>: the great fire with logs to sit on, the chief's round
    /// tent, seven small ones each with its fire and bedding, a covered wagon, a ring to spar in with a target and
    /// racks, and a fence of stakes and felled trunks with a lookout beside the way in.
    /// </summary>
    internal sealed class CampBuilder
    {
        private static readonly Vector2[] EntranceRocks = { new Vector2(-6.4f, -19.5f), new Vector2(7.2f, -19.2f) };
        private const float TentHalf = 1.75f, TentDeep = 2.15f, TentHigh = 2.2f;

        /// <summary>The trees that stand among the boulders beside the way in, in the camp's space.</summary>
        public static readonly Vector2[] Trees = { new Vector2(-9.6f, -21.2f), new Vector2(-8.9f, -17.2f), new Vector2(7.6f, -19.8f), new Vector2(10f, -22.6f), new Vector2(16.2f, 10.6f), new Vector2(3f, 19.8f) };

        private readonly CampTools _t;
        private readonly bool _closedToTheWest;

        /// <param name="closedToTheWest">No way leads out there: a trunk lies across.</param>
        public CampBuilder(CampTools tools, bool closedToTheWest) => (_t, _closedToTheWest) = (tools, closedToTheWest);

        private TownMesh Wood => _t.Mesh(CampStuff.Round);
        private TownMesh Boards => _t.Mesh(CampStuff.Planks);
        private float Next(float from, float to) => _t.Next(from, to);

        private Color32 Tone(float level, float spread = 0.12f) => _t.Dye(Color.white * (level * Next(1f - spread, 1f + spread)), 0.8f);

        private static Vector3 At(float x, float z, float y = 0f) => new Vector3(x, y, z);

        private void Piece(float x, float z, float yaw, Action build) => _t.Within(At(x, z), Quaternion.Euler(0f, yaw, 0f), build);

        /// <summary>The way something at this place has to be turned for its +Z to look at that one.</summary>
        private static float Towards(float x, float z, float toX, float toZ) => Mathf.Atan2(toX - x, toZ - z) * Mathf.Rad2Deg;

        public void Build()
        {
            GreatFire();
            ChiefsTent(-13.9f, 9.7f, Towards(-13.9f, 9.7f, -4f, 3f));
            Tents();
            Stores();
            SparringGround();
            Fence();
            Entrance();
        }

        // ------------------------------------------------------------------ cloth

        private void Cloth(CampStuff stuff, int nu, int nv, Func<float, float, Vector3> f, Color dye, Vector3 facing)
        {
            Color32 colour = _t.Dye(dye * Next(0.92f, 1.06f), 0.75f);
            Vector3 du = f(0.6f, 0.5f) - f(0.4f, 0.5f), dv = f(0.5f, 0.6f) - f(0.5f, 0.4f);
            bool flip = Vector3.Dot(Vector3.Cross(dv, du), facing) < 0f;
            _t.Mesh(stuff).Surface(nu, nv, f, (_, __) => colour, flip);
            if (_t.BothSides)
            {
                _t.Mesh(stuff).Surface(nu, nv, f, (_, __) => colour, !flip);
            }
        }

        private void Rope(Vector3 a, Vector3 b) => _t.Mesh(CampStuff.Rope).Log(a, b, 0.012f, 0.012f, 5, _t.Dye(new Color(0.55f, 0.45f, 0.3f), 0.2f));

        /// <summary>A rope from up there down to a peg.</summary>
        private void Guy(Vector3 from, Vector3 peg)
        {
            Rope(from, peg + Vector3.up * 0.12f);
            Vector3 lean = (peg - from).normalized * 0.12f;
            Wood.Log(peg + Vector3.down * 0.15f, peg + new Vector3(lean.x, 0.2f, lean.z), 0.022f, 0.026f, 5, Tone(1.3f));
        }

        private static float Crease(float x, float z, float size) => MedievalTownLayout.Noise(x, z, size) - 0.5f;

        /// <summary>Snow blown against the foot of something, from here along to there, outwards on its right.</summary>
        private void Drift(Vector3 a, Vector3 b, float high, float wide)
        {
            if (!_t.Snow)
            {
                return;
            }

            float wave = Next(0f, 200f), length = Vector3.Distance(a, b);
            Vector3 outwards = Vector3.Cross(Vector3.up, (b - a).normalized);
            Color32 white = _t.Dye(Color.white, 1f);
            Vector3 On(float u, float v) => Vector3.Lerp(a, b, u) + outwards * (v * wide)
                + Vector3.up * (high * (1f - v) * (1f - v) * (0.45f + MedievalTownLayout.Noise(u * length + wave, 0f, 1.1f)) * Mathf.Sin(Mathf.Lerp(0.15f, Mathf.PI - 0.15f, u)) - 0.03f);
            Vector3 du = On(0.6f, 0.5f) - On(0.4f, 0.5f), dv = On(0.5f, 0.6f) - On(0.5f, 0.4f);
            _t.Mesh(CampStuff.Snow).Surface(Mathf.Max(4, Mathf.CeilToInt(length / 0.4f)), 4, On, (_, __) => white, Vector3.Dot(Vector3.Cross(dv, du), Vector3.up) < 0f);
        }

        /// <summary>Snow along the top of a lying trunk or a pole.</summary>
        private void Cap(Vector3 a, Vector3 b, float radius)
        {
            if (_t.Snow)
            {
                Vector3 up = Vector3.up * (radius * 0.55f), inset = (b - a) * 0.04f;
                _t.Mesh(CampStuff.Snow).Log(a + up + inset, b + up - inset, radius * 0.72f, radius * 0.66f, 9, _t.Dye(Color.white, 1f), 0f, radius * 0.4f);
            }
        }

        // ------------------------------------------------------------------ fires

        private void FireRing(Vector3 at, float r, int stones, float flames, float shines)
        {
            _t.Mesh(CampStuff.Rock).Stone(at + Vector3.down * 0.02f, new Vector3(r * 0.95f, 0.05f, r * 0.95f), Next(0f, 90f), _t.Dye(Color.white * 0.2f, 0f), 6, 0.2f);
            for (int i = 0; i < stones; i++)
            {
                float a = (i + Next(-0.2f, 0.2f)) * Mathf.PI * 2f / stones, size = r * Next(0.17f, 0.25f);
                _t.Mesh(CampStuff.Rock).Stone(at + new Vector3(Mathf.Cos(a) * r, size * 0.35f, Mathf.Sin(a) * r), new Vector3(size, size * Next(0.7f, 0.95f), size * Next(0.8f, 1.1f)), Next(0f, 300f), _t.Dye(Color.white * Next(0.55f, 0.95f), 0f), 6, 0.5f);
            }

            for (int i = 0; i < 6; i++)
            {
                // Charred billets that lean against each other.
                Vector3 way = Quaternion.Euler(0f, i * 60f + Next(-14f, 14f), 0f) * Vector3.forward;
                Wood.Log(at + way * (r * 0.72f) + Vector3.up * 0.05f, at - way * (r * 0.1f) + Vector3.up * (r * 0.5f), r * 0.085f, r * 0.06f, 7, _t.Dye(Color.white * Next(0.25f, 0.5f), 0f), Next(0f, 9f));
            }

            _t.Solid(at - new Vector3(r, 0f, r) * 0.7f, at + new Vector3(r * 0.7f, r * 0.45f, r * 0.7f), true);
            _t.Fire(at + Vector3.up * (r * 0.2f), flames, shines);
        }

        private void GreatFire()
        {
            FireRing(Vector3.zero, 1.35f, 17, 0.6f, 15f);
            _t.Smoke(Vector3.up * 1.6f);
            LogSeat(-2.6f, 4.6f, 27f);
            LogSeat(5.1f, -0.9f, 86f);
            LogSeat(-2.3f, -4.8f, -20f);
            Stump(2.1f, 4.6f);
            Stump(3f, -4.3f);
            foreach ((float x, float z, float size) in new[] { (1.1f, 2.9f, 0.34f), (2.7f, 2.1f, 0.28f), (-2.9f, 1.6f, 0.5f), (3.3f, -1.1f, 0.42f), (-2.9f, -1.6f, 0.36f), (-1.7f, -2.6f, 0.4f), (0.7f, -3.1f, 0.44f), (5f, 3.9f, 0.5f) })
            {
                Boulder(x, z, size, false);
            }

            // The pot between two trestles.
            Piece(-4.9f, -0.7f, 0f, () =>
            {
                foreach (float z in new[] { -1.15f, 1.15f })
                {
                    Wood.Log(At(-0.42f, z), At(0.16f, z, 1.55f), 0.045f, 0.035f, 7, Tone(1f), Next(0f, 9f));
                    Wood.Log(At(0.42f, z), At(-0.16f, z, 1.55f), 0.045f, 0.035f, 7, Tone(1f), Next(0f, 9f));
                }

                Wood.Log(At(0f, -1.45f, 1.36f), At(0f, 1.45f, 1.36f), 0.04f, 0.035f, 7, Tone(1.1f), Next(0f, 9f));
                TownMesh iron = _t.Mesh(CampStuff.Iron);
                Color32 black = _t.Dye(Color.white * 0.8f, 0f);
                const float r = 0.36f;
                iron.Lathe(At(0f, 0f, 0.52f), new[] { new Vector2(0.01f, 0f), new Vector2(r * 0.7f, r * 0.12f), new Vector2(r, r * 0.6f), new Vector2(r * 0.96f, r * 1.05f), new Vector2(r * 0.8f, r * 1.3f), new Vector2(r * 0.92f, r * 1.42f), new Vector2(r * 0.76f, r * 1.4f), new Vector2(r * 0.74f, r * 1.1f), new Vector2(0.01f, r * 1.1f) }, 16, black);
                foreach (float z in new[] { -0.3f, 0.3f })
                {
                    iron.Log(At(0f, z, 1f), At(0f, 0f, 1.36f), 0.01f, 0.01f, 5, black);
                }

                _t.Solid(new Vector3(-0.35f, 0f, -1.3f), new Vector3(0.35f, 1.3f, 1.3f), false);
                FireRing(Vector3.zero, 0.42f, 9, 0.15f, 0f);
            });
        }

        private void LogSeat(float x, float z, float yaw) => Piece(x, z, yaw, () =>
        {
            Vector3 a = At(-1.55f, 0f, 0.23f), b = At(1.55f, 0f, 0.22f);
            Wood.Log(a, b, 0.26f, 0.23f, 12, Tone(1f), Next(0f, 9f), 0f, Tone(1.7f));
            Cap(a, b, 0.24f);
            _t.Solid(new Vector3(-1.5f, 0f, -0.22f), new Vector3(1.5f, 0.44f, 0.22f), false);
        });

        private void Stump(float x, float z)
        {
            float r = Next(0.26f, 0.32f);
            Wood.Log(At(x, z, -0.05f), At(x, z, 0.46f), r * 1.1f, r, 12, Tone(0.95f), Next(0f, 9f), 0f, Tone(1.8f));
            _t.Solid(At(x - r * 0.8f, z - r * 0.8f), At(x + r * 0.8f, z + r * 0.8f, 0.46f), false);
        }

        private void Boulder(float x, float z, float size, bool solid)
        {
            var shape = new Vector3(size * Next(0.85f, 1.25f), size * Next(0.6f, 0.9f), size * Next(0.8f, 1.15f));
            Piece(x, z, Next(0f, 360f), () =>
            {
                _t.Mesh(CampStuff.Rock).Stone(Vector3.up * (size * 0.18f), shape, Next(0f, 500f), _t.Dye(Color.white * Next(0.75f, 1f), 0.9f), size > 0.9f ? 9 : 6);
                if (solid)
                {
                    _t.Solid(new Vector3(-shape.x * 0.72f, 0f, -shape.z * 0.72f), new Vector3(shape.x * 0.72f, shape.y * 0.95f, shape.z * 0.72f), true);
                }
            });
        }

        // ------------------------------------------------------------------ tents

        private void Tents()
        {
            Tent(-1.5f, 13.6f, 180f, true);
            Tent(8.2f, 11.6f, Towards(8.2f, 11.6f, 2f, 2f), true);
            Tent(14.8f, 5.2f, Towards(14.8f, 5.2f, 6f, 2f), false);
            Tent(20.3f, -7.4f, Towards(20.3f, -7.4f, 13f, -6f), false);
            Tent(10.4f, -11.2f, Towards(10.4f, -11.2f, 9f, -4f), true);
            Tent(-15.3f, -10.4f, Towards(-15.3f, -10.4f, -7f, -5f), true);
            Tent(-18.2f, -1.9f, 90f, false);

            FireRing(At(4.4f, 9.1f), 0.5f, 10, 0.2f, 7f);
            FireRing(At(12.3f, -7.4f), 0.5f, 10, 0.2f, 0f);
            FireRing(At(-14f, -3.9f), 0.5f, 10, 0.2f, 7f);
            FireRing(At(-10.5f, -8.5f), 0.5f, 10, 0.2f, 0f);
            LanternPost(-4.4f, 9.6f, 0f);
            LanternPost(-12.4f, -2.6f, 200f);
            LanternPost(4f, -11.6f, 90f);
            LanternPost(-5.9f, -1.9f, 40f);
        }

        /// <summary>A ridge tent, open to +Z, with bedding in it and, if so, beside it.</summary>
        private void Tent(float x, float z, float yaw, bool moreBeds) => Piece(x, z, yaw, () =>
        {
            const float w = TentHalf, l = TentDeep, h = TentHigh;
            float wave = Next(0f, 300f);
            _t.Stand(Vector3.zero, 0f, w * 2f, l * 2f);
            foreach (float s in new[] { -1f, 1f })
            {
                // From the ridge down to the pegs: it hangs in between and is drawn out at the ropes.
                Vector3 On(float u, float v)
                {
                    float along = Mathf.Lerp(-l, l, u), hang = Mathf.Sin(v * Mathf.PI) * (0.1f + 0.05f * Mathf.Sin(u * Mathf.PI));
                    float ties = 0.07f * Mathf.Abs(Mathf.Sin(u * Mathf.PI * 3f)) * v * v, fold = 0.05f * Crease(along + wave, v * 2f + s * 9f, 0.5f) * Mathf.Sin(v * Mathf.PI);
                    float dip = 0.07f * Mathf.Sin(u * Mathf.PI) * (1f - v);
                    return new Vector3(s * (w * v - hang * 0.75f - ties + fold), h * (1f - v) - hang * 0.6f - dip + ties, along * (1f + 0.03f * v));
                }

                Cloth(CampStuff.Canvas, 16, 10, On, _t.Canvas, new Vector3(s, 1f, 0f));
                // A flap of the door, thrown back.
                Cloth(CampStuff.Canvas, 5, 8, (u, v) => new Vector3(s * Mathf.Lerp(w, w * 0.5f, u) * (1f - v), h * v * 0.985f, l * 1.02f + u * 0.4f * (1f - v) + 0.04f * Mathf.Sin(u * 9f + wave)), _t.Canvas, Vector3.forward);
                foreach (float end in new[] { -1f, 1f })
                {
                    Wood.Log(At(s * (w * 0.86f), end * (l - 0.06f), -0.1f), At(-s * 0.13f, end * (l - 0.06f), h + 0.17f), 0.04f, 0.032f, 7, Tone(1.1f), Next(0f, 9f));
                    Guy(At(0f, end * l, h), At(s * 0.75f, end * (l + 1.35f)));
                }

                float slope = Mathf.Atan2(h, w) * Mathf.Rad2Deg, side = Mathf.Sqrt(w * w + h * h) * 0.5f;
                _t.Within(new Vector3(s * w * 0.5f, h * 0.5f, 0f), Quaternion.Euler(0f, 0f, -s * slope), () => _t.Solid(new Vector3(-side, -0.04f, -l), new Vector3(side, 0.04f, l), false));
                Drift(At(s * (w - 0.12f), s * -l), At(s * (w - 0.12f), s * l), 0.34f, 0.8f);
            }

            Wood.Log(At(0f, -l - 0.18f, h - 0.02f), At(0f, l + 0.18f, h - 0.02f), 0.035f, 0.035f, 7, Tone(1.1f), Next(0f, 9f));
            Cloth(CampStuff.Canvas, 8, 8, (u, v) => new Vector3(Mathf.Lerp(-w, w, u) * (1f - v), h * v * 0.985f, -l + 0.05f * Mathf.Sin(u * 7f + wave) * (1f - v)), _t.Canvas, Vector3.back);
            _t.Solid(new Vector3(-w * 0.62f, 0f, -l - 0.04f), new Vector3(w * 0.62f, h * 0.55f, -l + 0.04f), false);

            Bedroll(-0.62f, -0.5f, 180f);
            Bedroll(0.62f, -0.5f, 180f);
            if (moreBeds)
            {
                Bedroll(-w - 0.95f, 0.4f, 170f);
                _t.Barrel(At(w + 0.75f, 1.5f), Next(0.85f, 1f));
            }
            else
            {
                _t.Crate(At(w + 0.85f, 0.9f), Next(-20f, 20f), 0.62f, 0.52f);
                _t.Sack(At(w + 0.7f, 0.05f), 0.55f);
            }
        });

        /// <summary>A mat, a rolled up cloak for the head at +Z, and a blanket thrown back.</summary>
        private void Bedroll(float x, float z, float yaw) => Piece(x, z, yaw + Next(-7f, 7f), () =>
        {
            const float half = 0.37f, deep = 0.93f;
            float wave = Next(0f, 200f);
            float High(float u, float v) => 0.075f * Mathf.Sqrt(Mathf.Clamp01(8f * Mathf.Min(0.5f - Mathf.Abs(u - 0.5f), 0.5f - Mathf.Abs(v - 0.5f))));
            Cloth(CampStuff.Canvas, 6, 12, (u, v) => new Vector3(Mathf.Lerp(-half, half, u), 0.01f + High(u, v), Mathf.Lerp(-deep, deep, v)), _t.Canvas * 0.82f, Vector3.up);
            Cloth(CampStuff.Blanket, 8, 12, (u, v) => new Vector3(Mathf.Lerp(-half - 0.05f, half + 0.05f, u), 0.035f + High(u, v * 0.98f + 0.01f) * 1.25f + 0.05f * Mathf.Max(0f, Crease(u * 2f + wave, v * 3f, 0.4f)), Mathf.Lerp(-deep - 0.03f, deep * 0.3f, v)), _t.Blanket * Next(0.75f, 1.2f), Vector3.up);
            _t.Mesh(CampStuff.Canvas).Stone(new Vector3(0f, 0.13f, deep * 0.76f), new Vector3(0.27f, 0.09f, 0.14f), wave, _t.Dye(_t.Canvas * 1.05f, 0.2f), 6, 0.15f);
        });

        /// <summary>A pavilion on two poles, its door and an awning before it to +Z.</summary>
        private void ChiefsTent(float x, float z, float yaw) => Piece(x, z, yaw, () =>
        {
            const float rx = 4.5f, rz = 3.7f, wall = 1.95f, top = 4.1f, half = 1.35f, door = 15f;
            const int ribs = 12;
            _t.Stand(Vector3.zero, 0f, rx * 1.75f, rz * 1.75f);
            Vector3 Eave(float a, float out0) => new Vector3(Mathf.Cos(a) * (rx + out0), 0f, Mathf.Sin(a) * (rz + out0));
            float wave = Next(0f, 300f);
            Vector3 Roof(float u, float v)
            {
                float a = u * Mathf.PI * 2f, between = Mathf.Abs(Mathf.Sin(a * ribs * 0.5f));
                Vector3 eave = Eave(a, 0.16f - 0.1f * between), peak = new Vector3(Mathf.Clamp(Mathf.Cos(a) * 2.2f, -1f, 1f) * half, top, 0f);
                Vector3 p = Vector3.Lerp(new Vector3(eave.x, wall - 0.05f * between, eave.z), peak, v);
                p.y -= Mathf.Sin(v * Mathf.PI) * (0.3f + 0.08f * between) - 0.05f * Crease(p.x + wave, p.z, 0.6f) * (1f - v);
                return p;
            }

            Cloth(CampStuff.Canvas, ribs * 6, 12, Roof, _t.Canvas, Vector3.up);
            // Hides sewn over where it leaks.
            foreach ((float u, float v) in new[] { (0.2f, 0.3f), (0.38f, 0.24f), (0.83f, 0.34f) })
            {
                Cloth(CampStuff.Blanket, 6, 6, (a, b) =>
                {
                    float r = 1f - 0.25f * MedievalTownLayout.Noise(a * 7f + u * 50f, b * 7f, 1.6f);
                    return Roof(u + (a - 0.5f) * 0.075f * r, v + (b - 0.5f) * 0.3f * r) + Vector3.up * 0.035f;
                }, _t.Blanket * 0.6f, Vector3.up);
            }

            float from = (90f + door) * Mathf.Deg2Rad, around = (360f - door * 2f) * Mathf.Deg2Rad;
            Cloth(CampStuff.Canvas, ribs * 5, 5, (u, v) =>
            {
                float a = from + u * around, fold = 0.05f * Mathf.Sin(a * ribs * 3f) * v;
                Vector3 p = Eave(a, 0.02f + v * 0.22f + fold);
                return new Vector3(p.x, wall * (1f - v), p.z);
            }, _t.Canvas * 0.95f, Vector3.back);
            Cloth(CampStuff.Red, ribs * 8, 2, (u, v) =>
            {
                float a = u * Mathf.PI * 2f, tooth = 0.17f + 0.13f * Mathf.Abs(Mathf.Sin(a * ribs * 1.5f));
                Vector3 p = Eave(a, 0.19f + 0.03f * v);
                return new Vector3(p.x, wall + 0.02f - tooth * v, p.z);
            }, _t.Red, Vector3.forward);

            for (int i = 0; i < ribs; i++)
            {
                float a = (i + 0.5f) * Mathf.PI * 2f / ribs;
                if (Mathf.Abs(Mathf.DeltaAngle(a * Mathf.Rad2Deg, 90f)) < door + 3f)
                {
                    continue;
                }

                Vector3 foot = Eave(a, -0.03f);
                Wood.Log(foot + Vector3.down * 0.1f, foot + Vector3.up * (wall + 0.05f), 0.045f, 0.04f, 7, Tone(1.1f), Next(0f, 9f));
                Guy(foot + Vector3.up * wall, Eave(a, 1.5f));
                float b = a + Mathf.PI * 2f / ribs;
                float reach = Vector3.Distance(foot, Eave(b, 0f)) * 0.5f;
                Vector3 outwards = new Vector3(Mathf.Cos(a) / rx, 0f, Mathf.Sin(a) / rz).normalized;
                _t.Within(foot, Quaternion.LookRotation(outwards), () =>
                {
                    _t.Solid(new Vector3(-reach, 0f, -0.05f), new Vector3(reach, wall, 0.08f), false);
                    Drift(At(reach, 0.12f), At(-reach, 0.12f), 0.42f, 0.9f);
                });
            }

            foreach (float s in new[] { -1f, 1f })
            {
                Wood.Log(At(s * half, 0f, -0.1f), At(s * half, 0f, top + 0.45f), 0.08f, 0.06f, 9, Tone(1f), Next(0f, 9f));
                _t.Solid(new Vector3(s * half - 0.08f, 0f, -0.08f), new Vector3(s * half + 0.08f, top, 0.08f), false);
                // The awning's poles, and the banners beside them.
                Wood.Log(At(s * 1.6f, rz + 2.7f, -0.1f), At(s * 1.6f, rz + 2.7f, 2.35f), 0.045f, 0.04f, 7, Tone(1.1f), Next(0f, 9f));
                Guy(At(s * 1.6f, rz + 2.7f, 2.28f), At(s * 2.3f, rz + 4f));
                Banner(s * 2.75f, rz + 1.2f, 8f * s);
            }

            Cloth(CampStuff.Canvas, 14, 8, (u, v) => new Vector3(Mathf.Lerp(-1.65f, 1.65f, u), Mathf.Lerp(wall + 0.12f, 2.28f, v) - 0.17f * Mathf.Sin(v * Mathf.PI) * Mathf.Sin(u * Mathf.PI) + 0.03f * Crease(u * 4f + wave, v * 3f, 0.5f), Mathf.Lerp(rz - 0.1f, rz + 2.75f, v)), _t.Canvas, Vector3.up);

            // What is his: a rug, a bed and a chest, and a table where the plunder is shared out.
            Cloth(CampStuff.Red, 8, 8, (u, v) => new Vector3(Mathf.Lerp(-1.1f, 1.1f, u), 0.02f + 0.01f * Crease(u * 3f, v * 3f, 0.6f), Mathf.Lerp(0.6f, 2.9f, v)), _t.Red * 0.9f, Vector3.up);
            Bedroll(-2.6f, -0.9f, 75f);
            _t.Crate(At(2.7f, -0.8f), -28f, 0.8f, 0.5f);
            _t.Crate(At(2.2f, 1.3f), 14f, 0.55f, 0.55f);
            _t.Crate(At(-4.6f, 3.1f), 20f, 0.7f, 0.62f);
            _t.Crate(At(-3.9f, 3.7f), -8f, 0.62f, 0.55f);
            _t.Sack(At(3.7f, 3.6f), 0.62f);
            _t.Sack(At(4.2f, 3.2f), 0.58f);
        });

        /// <summary>A red cloth with a torn foot, hung from a pole.</summary>
        private void Banner(float x, float z, float yaw) => Piece(x, z, yaw, () =>
        {
            const float high = 2.9f, half = 0.42f;
            float wave = Next(0f, 60f);
            Wood.Log(At(0f, 0f, -0.2f), At(0f, 0f, high + 0.12f), 0.045f, 0.035f, 7, Tone(1f), Next(0f, 9f), 0.12f);
            Wood.Log(At(-half - 0.08f, 0.06f, high - 0.1f), At(half + 0.08f, 0.06f, high - 0.1f), 0.022f, 0.022f, 6, Tone(1.1f), Next(0f, 9f));
            Cloth(CampStuff.Red, 10, 12, (u, v) =>
            {
                float torn = 0.2f * Mathf.Abs(Mathf.Sin(u * 8f + wave)) * Mathf.Clamp01(v * 5f - 4f);
                return new Vector3(Mathf.Lerp(-half, half, u) * (1f - 0.12f * v), high - 0.1f - v * 1.5f + torn, 0.09f + 0.06f * Mathf.Sin(u * 7f + v * 3f + wave) * v);
            }, _t.Red, Vector3.forward);
            _t.Solid(new Vector3(-0.05f, 0f, -0.05f), new Vector3(0.05f, high, 0.05f), false);
        });

        private void LanternPost(float x, float z, float yaw) => Piece(x, z, yaw, () =>
        {
            Wood.Log(At(0f, 0f, -0.3f), At(0f, 0f, 2.25f), 0.06f, 0.05f, 8, Tone(1f), Next(0f, 9f));
            Wood.Log(At(0f, -0.12f, 2.05f), At(0f, 0.52f, 2.12f), 0.03f, 0.026f, 7, Tone(1.1f), Next(0f, 9f));
            Wood.Log(At(0f, 0f, 1.72f), At(0f, 0.34f, 2.09f), 0.022f, 0.02f, 6, Tone(1.1f), Next(0f, 9f));
            TownMesh iron = _t.Mesh(CampStuff.Iron);
            Color32 black = _t.Dye(Color.white * 0.9f, 0f);
            iron.Log(At(0f, 0.46f, 1.92f), At(0f, 0.46f, 2.1f), 0.008f, 0.008f, 5, black);
            foreach (float y in new[] { 1.66f, 1.9f })
            {
                iron.Box(new Vector3(-0.08f, y, 0.38f), new Vector3(0.08f, y + 0.02f, 0.54f), black);
            }

            foreach (float a in new[] { -0.07f, 0.07f })
            {
                foreach (float b in new[] { 0.39f, 0.53f })
                {
                    iron.Box(new Vector3(a - 0.008f, 1.66f, b - 0.008f), new Vector3(a + 0.008f, 1.92f, b + 0.008f), black);
                }
            }

            _t.Solid(new Vector3(-0.06f, 0f, -0.06f), new Vector3(0.06f, 2.25f, 0.06f), false);
            _t.Fire(At(0f, 0.46f, 1.71f), 0.05f, 5.5f);
        });

        // ------------------------------------------------------------------ stores

        private void Stores()
        {
            Wagon(-7.3f, 17.6f, 12f);
            foreach ((float x, float z, float tall) in new[] { (-8.6f, 15.5f, 0.68f), (-7.9f, 15.2f, 0.62f), (-7.1f, 15.4f, 0.7f), (-6.4f, 15.1f, 0.6f), (-9.5f, -7.2f, 0.72f), (-8.8f, -7.6f, 0.66f), (-9.1f, -6.6f, 0.6f), (-5.2f, -13.2f, 0.7f), (-4.4f, -13.4f, 0.64f) })
            {
                _t.Sack(At(x, z), tall);
            }

            foreach ((float x, float z, float wide, float tall) in new[] { (-12.2f, 17.2f, 0.95f, 0.85f), (-11.1f, 17.6f, 0.9f, 0.8f), (-20.4f, 11.6f, 0.95f, 0.8f), (-21.2f, 10.6f, 0.85f, 0.75f), (-20.6f, 5.2f, 0.9f, 0.7f), (-20.3f, -8f, 0.75f, 0.65f), (11.4f, 10.4f, 0.8f, 0.7f) })
            {
                _t.Crate(At(x, z), Next(-18f, 18f), wide, tall);
            }

            foreach ((float x, float z) in new[] { (-19.6f, 12.4f), (-18.9f, 12.9f), (-20.4f, -9.4f), (-20.2f, -10.4f), (0.9f, 9.8f), (-16.6f, -4.3f) })
            {
                _t.Barrel(At(x, z), Next(0.9f, 1.08f));
            }

            TableOfPlunder(-6.2f, -10.4f, -12f);
        }

        private void TableOfPlunder(float x, float z, float yaw) => Piece(x, z, yaw, () =>
        {
            foreach (float s in new[] { -0.28f, 0f, 0.28f })
            {
                Boards.Beam(At(-1.05f, s, 0.72f), At(1.05f, s, 0.72f), 0.27f, 0.05f, Vector3.up, Tone(1.1f), Next(0f, 9f));
            }

            foreach (float px in new[] { -0.8f, 0.8f })
            {
                foreach (float s in new[] { -1f, 1f })
                {
                    Wood.Log(At(px, s * 0.42f), At(px, s * -0.16f, 0.7f), 0.035f, 0.03f, 6, Tone(1f), Next(0f, 9f));
                }
            }

            Cloth(CampStuff.Red, 8, 5, (u, v) => new Vector3(Mathf.Lerp(-0.5f, 0.35f, u), 0.76f + 0.05f * Mathf.Max(0f, Crease(u * 4f, v * 4f, 0.5f)), Mathf.Lerp(-0.25f, 0.25f, v)), _t.Red, Vector3.up);
            Sword(At(0.55f, -0.3f, 0.77f), new Vector3(0.25f, 0f, 1f).normalized, Vector3.up, 0.8f);
            _t.Solid(new Vector3(-1.05f, 0f, -0.42f), new Vector3(1.05f, 0.75f, 0.42f), false);
        });

        /// <summary>A wagon under canvas, its shaft to -X.</summary>
        private void Wagon(float x, float z, float yaw) => Piece(x, z, yaw, () =>
        {
            const float half = 1.95f, wide = 0.82f, bed = 0.92f;
            _t.Stand(Vector3.zero, 0f, half * 2f, wide * 2f);
            for (int i = 0; i < 6; i++)
            {
                float s = (i - 2.5f) * wide / 3f;
                Boards.Beam(At(-half, s, bed), At(half, s, bed), wide / 3f - 0.01f, 0.05f, Vector3.up, Tone(1.05f), Next(0f, 9f));
            }

            foreach (float s in new[] { -1f, 1f })
            {
                foreach (float y in new[] { 0.16f, 0.4f })
                {
                    Boards.Beam(At(-half, s * (wide + y * 0.1f), bed + y), At(half, s * (wide + y * 0.1f), bed + y), 0.22f, 0.035f, Vector3.forward, Tone(1.05f), Next(0f, 9f));
                }

                Boards.Beam(At(-half, s * 0.4f, bed - 0.1f), At(half, s * 0.4f, bed - 0.1f), 0.1f, 0.12f, Vector3.up, Tone(0.95f), Next(0f, 9f));
                Wood.Log(At(-half - 0.1f, s * 0.36f, bed - 0.12f), At(-half - 2.1f, s * 0.3f, 0.12f), 0.05f, 0.04f, 8, Tone(1f), Next(0f, 9f));
                Wheel(At(-1.2f, s * (wide + 0.2f), 0.5f), 0.5f);
                Wheel(At(1.15f, s * (wide + 0.2f), 0.6f), 0.6f);
            }

            foreach ((float px, float y) in new[] { (-1.2f, 0.5f), (1.15f, 0.6f) })
            {
                Wood.Log(At(px, -wide - 0.28f, y), At(px, wide + 0.28f, y), 0.05f, 0.05f, 8, Tone(0.95f), Next(0f, 9f));
            }

            float wave = Next(0f, 200f);
            Vector3 Tilt(float u, float v)
            {
                float a = v * Mathf.PI, hoops = Mathf.Abs(Mathf.Sin(u * Mathf.PI * 4f)), r = 1f - 0.07f * hoops, along = Mathf.Lerp(-half - 0.22f, half + 0.22f, u);
                return new Vector3(along, bed + 0.42f + Mathf.Sin(a) * 1.22f * r + 0.04f * Crease(along + wave, v * 3f, 0.4f), Mathf.Cos(a) * (wide + 0.12f) * r);
            }

            Cloth(CampStuff.Canvas, 24, 14, Tilt, _t.Canvas, Vector3.up);
            Cloth(CampStuff.Canvas, 10, 5, (u, v) =>
            {
                Vector3 p = Tilt(1f, u);
                return Vector3.Lerp(p, new Vector3(half - 0.05f, bed + 0.95f, 0f), v * 0.75f);
            }, _t.Canvas * 0.9f, Vector3.right);
            _t.Solid(new Vector3(-half, 0.25f, -wide - 0.25f), new Vector3(half, bed + 1.5f, wide + 0.25f), false);
            Drift(At(-half, -wide - 0.3f), At(half, -wide - 0.3f), 0.3f, -0.8f);
        });

        private void Wheel(Vector3 hub, float r)
        {
            const int parts = 14;
            Color32 tone = Tone(0.95f, 0.05f);
            for (int i = 0; i < parts; i++)
            {
                float a = i * Mathf.PI * 2f / parts, b = (i + 1.05f) * Mathf.PI * 2f / parts;
                Vector3 p = hub + new Vector3(Mathf.Cos(a), Mathf.Sin(a), 0f) * (r - 0.04f), q = hub + new Vector3(Mathf.Cos(b), Mathf.Sin(b), 0f) * (r - 0.04f);
                Boards.Beam(p, q, 0.08f, 0.07f, Vector3.forward, tone, i);
                if (i % 2 == 0)
                {
                    Boards.Beam(hub, p, 0.045f, 0.04f, Vector3.forward, tone, i);
                }
            }

            Wood.Log(hub + Vector3.back * 0.11f, hub + Vector3.forward * 0.11f, 0.1f, 0.09f, 10, tone);
        }

        // ------------------------------------------------------------------ where they practise

        private void SparringGround()
        {
            // Four posts and rails, open towards the fire.
            Piece(14.5f, -2f, 0f, () =>
            {
                const float r = 2.35f, high = 1.05f;
                var corners = new[] { At(-r, -r), At(-r, r), At(r, r), At(r, -r) };
                for (int i = 0; i < 4; i++)
                {
                    Vector3 p = corners[i];
                    Wood.Log(p + Vector3.down * 0.3f, p + Vector3.up * (high + 0.2f), 0.1f, 0.09f, 9, Tone(1f), Next(0f, 9f), 0f, Tone(1.7f));
                    _t.Solid(p - new Vector3(0.09f, 0f, 0.09f), p + new Vector3(0.09f, high + 0.2f, 0.09f), false);
                    if (i == 0)
                    {
                        continue; // the way in
                    }

                    Vector3 q = corners[(i + 1) % 4], along = (q - p).normalized;
                    foreach (float y in new[] { high * 0.52f, high })
                    {
                        Wood.Log(p - along * 0.2f + Vector3.up * y, q + along * 0.2f + Vector3.up * y, 0.055f, 0.045f, 8, Tone(1.1f), Next(0f, 9f));
                    }

                    var half = new Vector3(Mathf.Abs(along.z), 0f, Mathf.Abs(along.x)) * 0.05f;
                    _t.Solid(Vector3.Min(p, q) - half, Vector3.Max(p, q) + half + Vector3.up * high, false);
                    if (i == 2)
                    {
                        Rope(Vector3.Lerp(p, q, 0.3f) + Vector3.up * high, Vector3.Lerp(p, q, 0.32f) + Vector3.up * 0.35f);
                    }
                }
            });

            Target(20.6f, -1.6f, Towards(20.6f, -1.6f, 6f, -9f));
            Rack(9.6f, 6.6f, Towards(9.6f, 6.6f, 0f, 0f), 5);
            Rack(6.4f, -8.8f, Towards(6.4f, -8.8f, 0f, 0f), 4);
            Rack(15f, -12.4f, Towards(15f, -12.4f, 12f, -5f), 5);
            Rack(18.2f, -13.2f, Towards(18.2f, -13.2f, 14f, -5f), 5);
            _t.Crate(At(11.3f, -1.7f), 4f, 0.75f, 0.55f);
            foreach ((float x, float z, float yaw) in new[] { (21.8f, 0.2f, 35f), (21.4f, -11.8f, -30f), (20.6f, -12.7f, -34f), (22f, -10.7f, -24f) })
            {
                Bale(x, z, yaw);
            }
        }

        private void Bale(float x, float z, float yaw) => Piece(x, z, yaw, () =>
        {
            Color32 straw = Tone(1f);
            _t.Mesh(CampStuff.Straw).Box(new Vector3(-0.55f, 0f, -0.28f), new Vector3(0.55f, 0.48f, 0.28f), straw, Next(0f, 9f));
            foreach (float px in new[] { -0.26f, 0.26f })
            {
                foreach (float s in new[] { -0.29f, 0.29f })
                {
                    Rope(At(px, s), At(px, s, 0.49f));
                }

                Rope(At(px, -0.29f, 0.49f), At(px, 0.29f, 0.49f));
            }

            if (_t.Snow)
            {
                _t.Mesh(CampStuff.Snow).Stone(At(0f, 0f, 0.48f), new Vector3(0.52f, 0.07f, 0.26f), Next(0f, 90f), _t.Dye(Color.white, 1f), 6, 0.2f);
            }

            _t.Solid(new Vector3(-0.55f, 0f, -0.28f), new Vector3(0.55f, 0.48f, 0.28f), false);
        });

        /// <summary>A straw butt with a painted cloth on it, looking to +Z.</summary>
        private void Target(float x, float z, float yaw) => Piece(x, z, yaw, () =>
        {
            foreach (float s in new[] { -1f, 1f })
            {
                Wood.Log(At(s * 0.62f, 0.12f), At(s * 0.1f, -0.1f, 1.95f), 0.045f, 0.035f, 7, Tone(1f), Next(0f, 9f));
            }

            Wood.Log(At(0f, -0.85f), At(0f, -0.1f, 1.85f), 0.045f, 0.035f, 7, Tone(1f), Next(0f, 9f));
            _t.Within(At(0f, 0f, 1.15f), Quaternion.Euler(83f, 0f, 0f), () =>
            {
                _t.Mesh(CampStuff.Straw).Lathe(Vector3.zero, new[] { new Vector2(0.01f, 0f), new Vector2(0.6f, 0f), new Vector2(0.66f, 0.08f), new Vector2(0.6f, 0.17f), new Vector2(0.01f, 0.17f) }, 22, Tone(1f));
                for (int i = 0; i < 4; i++)
                {
                    float r = 0.57f - i * 0.14f, y = 0.178f + i * 0.003f;
                    bool red = i % 2 == 0;
                    _t.Mesh(red ? CampStuff.Red : CampStuff.Canvas).Lathe(Vector3.zero, new[] { new Vector2(r, y), new Vector2(0.004f, y + 0.001f) }, 22, _t.Dye(red ? _t.Red : _t.Canvas, 0.2f));
                }
            });
            _t.Solid(new Vector3(-0.55f, 0.4f, -0.1f), new Vector3(0.55f, 1.75f, 0.2f), false);
        });

        /// <summary>Two trestles and a rail with spears and swords leaning on it.</summary>
        private void Rack(float x, float z, float yaw, int arms) => Piece(x, z, yaw, () =>
        {
            const float half = 1f;
            foreach (float s in new[] { -half, half })
            {
                Wood.Log(At(s, -0.32f), At(s, 0.06f, 1.15f), 0.045f, 0.035f, 7, Tone(1f), Next(0f, 9f));
                Wood.Log(At(s, 0.32f), At(s, -0.06f, 1.15f), 0.045f, 0.035f, 7, Tone(1f), Next(0f, 9f));
            }

            Wood.Log(At(-half - 0.18f, 0f, 1.06f), At(half + 0.18f, 0f, 1.06f), 0.04f, 0.036f, 7, Tone(1.1f), Next(0f, 9f));
            for (int i = 0; i < arms; i++)
            {
                float px = Mathf.Lerp(-half + 0.22f, half - 0.22f, i / (arms - 1f));
                if (i % 2 == 0)
                {
                    Vector3 foot = At(px, 0.46f), tip = At(px + Next(-0.05f, 0.05f), -0.33f, 1.95f), way = (tip - foot).normalized;
                    Wood.Log(foot, tip, 0.017f, 0.015f, 7, Tone(1.6f), Next(0f, 9f));
                    _t.Mesh(CampStuff.Iron).Beam(tip - way * 0.03f, tip + way * 0.27f, 0.06f, 0.014f, Vector3.forward, _t.Dye(Color.white * 1.8f, 0f), 0f, 0.12f);
                }
                else
                {
                    Sword(At(px, 0.12f, 1.14f), new Vector3(0f, -1f, 0.24f).normalized, Vector3.forward, 0.92f);
                }
            }

            _t.Solid(new Vector3(-half, 0f, -0.3f), new Vector3(half, 1.15f, 0.42f), false);
        });

        /// <summary>From its grip along the blade.</summary>
        private void Sword(Vector3 hilt, Vector3 way, Vector3 flat, float length)
        {
            TownMesh iron = _t.Mesh(CampStuff.Iron);
            Color32 bright = _t.Dye(Color.white * 1.9f, 0f), dark = _t.Dye(Color.white, 0f);
            Vector3 across = Vector3.Cross(way, flat).normalized;
            iron.Beam(hilt, hilt + way * length, 0.048f, 0.009f, flat, bright, 0f, 0.45f);
            iron.Beam(hilt - across * 0.1f, hilt + across * 0.1f, 0.026f, 0.022f, flat, dark);
            Wood.Log(hilt - way * 0.12f, hilt, 0.015f, 0.015f, 7, Tone(0.5f));
            iron.Stone(hilt - way * 0.14f, Vector3.one * 0.027f, 3f, dark, 5, 0.05f);
        }

        // ------------------------------------------------------------------ the fence

        private void Fence()
        {
            // Round from the west by the north to the stream, and in the south on both sides of the way in.
            Stakes(-22.6f, 7.2f, -21.4f, 11.2f);
            Stakes(-19.4f, 14.8f, -16.8f, 17f);
            Stakes(-16.4f, 17.6f, -12.6f, 19.6f);
            Stakes(-4f, 20.6f, 1.6f, 20.2f);
            Stakes(-23.4f, -0.4f, -23.2f, -3.6f);
            Trunk(-23f, -3.4f, -22.2f, -7f);
            Stakes(-22.4f, -6.8f, -21.4f, -10f);
            Trunk(-21.2f, -10f, -19.6f, -13.2f);
            Stakes(-19.4f, -13.2f, -15.2f, -16.6f);
            Trunk(-15.4f, -16.8f, -11f, -18.6f);
            Stakes(11.4f, -18.4f, 16.6f, -17f);
            Trunk(16.4f, -17.2f, 21f, -15.6f);
            Trunk(21f, -15.8f, 24f, -11.8f);
            Stakes(24.4f, -8.4f, 24.6f, -4.4f);
            Trunk(-27f, -9.5f, -25.4f, -14f);
            Trunk(24f, -22.8f, 29f, -20.4f);
            if (_closedToTheWest)
            {
                Trunk(-23f, 4.8f, -23.4f, 0.4f);
            }
        }

        /// <summary>A pole with sharpened stakes through it, those that point outwards longer.</summary>
        private void Stakes(float x0, float z0, float x1, float z1)
        {
            float length = Vector2.Distance(new Vector2(x0, z0), new Vector2(x1, z1));
            // Its +Z has to look away from the fire.
            float yaw = Towards(0f, 0f, x1 - x0, z1 - z0) - 90f;
            Vector3 looks = Quaternion.Euler(0f, yaw, 0f) * Vector3.forward;
            if (looks.x * (x0 + x1) + looks.z * (z0 + z1) < 0f)
            {
                yaw += 180f;
            }

            Piece((x0 + x1) * 0.5f, (z0 + z1) * 0.5f, yaw, () =>
            {
                float half = length * 0.5f;
                Vector3 a = At(-half, 0f, 0.72f), b = At(half, 0f, 0.7f);
                Wood.Log(a, b, 0.1f, 0.085f, 9, Tone(1f), Next(0f, 9f), 0f, Tone(1.6f));
                Cap(a, b, 0.09f);
                int stakes = Mathf.Max(4, Mathf.RoundToInt(length / 0.42f));
                for (int i = 0; i < stakes; i++)
                {
                    float px = Mathf.Lerp(-half + 0.2f, half - 0.2f, i / (stakes - 1f)) + Next(-0.05f, 0.05f), side = i % 2 == 0 ? 1f : -1f, tall = Next(1.35f, 1.65f);
                    Wood.Log(At(px, -side * 0.62f, -0.12f), At(px + Next(-0.06f, 0.06f), side * tall * 0.52f, tall), 0.06f, 0.055f, 8, Tone(1.1f), Next(0f, 9f), 0.32f, Tone(1.9f));
                }

                _t.Solid(new Vector3(-half, 0f, -0.42f), new Vector3(half, 1.35f, 0.42f), false);
                Drift(At(half, 0.35f), At(-half, 0.35f), 0.35f, 1.1f);
            });
        }

        /// <summary>A felled trunk with its broken end and the stubs of its boughs.</summary>
        private void Trunk(float x0, float z0, float x1, float z1)
        {
            Vector3 a = At(x0, z0, 0.36f), b = At(x1, z1, 0.32f), along = (b - a).normalized, aside = Vector3.Cross(Vector3.up, along);
            float length = Vector3.Distance(a, b);
            Wood.Log(a, b, 0.42f, 0.33f, 14, Tone(0.95f), Next(0f, 9f), 0f, Tone(1.7f));
            for (int i = 0; i < 6; i++)
            {
                // Splinters where it broke.
                float turn = i * 60f + Next(-12f, 12f);
                Vector3 off = (Vector3.up * Mathf.Sin(turn * Mathf.Deg2Rad) + aside * Mathf.Cos(turn * Mathf.Deg2Rad)) * 0.2f;
                Wood.Log(b + off - along * 0.1f, b + off * 0.9f + along * Next(0.1f, 0.42f), 0.09f, 0.02f, 5, Tone(1.8f), Next(0f, 9f), 0.05f);
            }

            foreach (float t in new[] { 0.25f, 0.5f, 0.78f })
            {
                Vector3 from = Vector3.Lerp(a, b, t + Next(-0.06f, 0.06f)), way = (Vector3.up * Next(0.4f, 1f) + aside * Next(-1f, 1f) + along * 0.4f).normalized;
                Wood.Log(from + way * 0.2f, from + way * Next(0.55f, 0.95f), 0.08f, 0.045f, 7, Tone(1f), Next(0f, 9f), 0f, Tone(1.7f));
            }

            Cap(a, b, 0.38f);
            Vector3 middle = (a + b) * 0.5f;
            _t.Within(new Vector3(middle.x, 0f, middle.z), Quaternion.LookRotation(new Vector3(along.x, 0f, along.z)), () =>
            {
                _t.Solid(new Vector3(-0.34f, 0f, -length * 0.5f), new Vector3(0.34f, 0.72f, length * 0.5f), false);
                Drift(At(0.3f, -length * 0.5f), At(0.3f, length * 0.5f), 0.4f, 0.9f);
            });
        }

        // ------------------------------------------------------------------ the way in

        private void Entrance()
        {
            foreach (Vector2 rocks in EntranceRocks)
            {
                float away = Mathf.Sign(rocks.x);
                Boulder(rocks.x + away * 2.4f, rocks.y - 1.6f, 1.9f, true);
                Boulder(rocks.x + away * 3.6f, rocks.y + 0.8f, 1.6f, true);
                Boulder(rocks.x + away * 0.3f, rocks.y - 2.9f, 1.5f, true);
                Boulder(rocks.x - away * 0.9f, rocks.y - 1.4f, 0.8f, true);
                Boulder(rocks.x - away * 1.5f, rocks.y - 2.7f, 0.55f, false);
                // Posts by the road, bound together.
                foreach (float off in new[] { 0f, 0.3f, 0.6f })
                {
                    float x = away * (3.1f + off);
                    Wood.Log(At(x, -20.6f, -0.3f), At(x, -20.6f, 1.5f - off * 0.7f), 0.13f, 0.12f, 9, Tone(1f), Next(0f, 9f), 0.22f, Tone(1.8f));
                }

                _t.Solid(new Vector3(Mathf.Min(away * 3f, away * 3.8f), 0f, -20.75f), new Vector3(Mathf.Max(away * 3f, away * 3.8f), 1.4f, -20.45f), false);
            }

            foreach ((float x, float z, float size) in new[] { (12.4f, -20.8f, 1.2f), (-26.5f, 14.5f, 1.7f), (-25.4f, 12.2f, 0.7f), (-24.4f, -20.4f, 1.3f), (-23.2f, -21.6f, 0.7f), (26.6f, -17.8f, 0.9f) })
            {
                Boulder(x, z, size, true);
            }

            foreach (float t in new[] { 0.24f, 0.29f, 0.345f, 0.4f, 0.455f, 0.5f, 0.56f, 0.61f })
            {
                // Washed out of the bank of the stream.
                float k = t * (CampSite.Stream.Length - 1);
                Vector2 p = Vector2.Lerp(CampSite.Stream[(int)k], CampSite.Stream[(int)k + 1], k - (int)k) + new Vector2(Next(-2.2f, 2.2f), Next(-2.2f, 2.2f));
                _t.Within(At(p.x, p.y, -0.3f), Quaternion.identity, () => Boulder(0f, 0f, Next(0.35f, 0.75f), false));
            }

            Lookout(-6.4f, -18.3f);
        }

        /// <summary>A railed platform among the boulders, its ladder on the side of the camp.</summary>
        private void Lookout(float x, float z) => Piece(x, z, 180f, () =>
        {
            const float deck = 3.1f, w = 1.55f, rail = deck + Ladder.RailHeight, mouth = Ladder.HalfMouth;
            var plan = new Ladder.Plan { Deck = deck, Rail = w, Foot = w + 0.85f };
            _t.Stand(Vector3.zero, 0f, w * 2f, w * 2f);
            foreach (float sx in new[] { -1f, 1f })
            {
                foreach (float sz in new[] { -1f, 1f })
                {
                    Wood.Log(At(sx * (w + 0.12f), sz * (w + 0.12f), -0.3f), At(sx * w, sz * w, rail + 0.22f), 0.15f, 0.12f, 10, Tone(1f), Next(0f, 9f), 0f, Tone(1.7f));
                    _t.Solid(At(sx * w - 0.13f, sz * w - 0.13f), At(sx * w + 0.13f, sz * w + 0.13f, rail + 0.2f), false);
                }

                Wood.Log(At(-sx * w, w + 0.1f, 0.35f), At(sx * w, w + 0.1f, deck - 0.3f), 0.06f, 0.055f, 8, Tone(1.1f), Next(0f, 9f));
                Wood.Log(At(sx * (w + 0.1f), -w, 0.35f), At(sx * (w + 0.1f), w, deck - 0.3f), 0.06f, 0.055f, 8, Tone(1.1f), Next(0f, 9f));
                Wood.Log(At(-w - 0.2f, sx * w * 0.9f, deck - 0.18f), At(w + 0.2f, sx * w * 0.9f, deck - 0.18f), 0.11f, 0.1f, 9, Tone(1f), Next(0f, 9f));
                foreach (float y in new[] { rail - 0.42f, rail })
                {
                    Wood.Log(At(sx * w, -w - 0.1f, y), At(sx * w, w + 0.1f, y), 0.05f, 0.045f, 8, Tone(1.1f), Next(0f, 9f));
                    Wood.Log(At(sx * mouth, -w, y), At(sx * (w + 0.1f), -w, y), 0.05f, 0.045f, 8, Tone(1.1f), Next(0f, 9f));
                }

                Wood.Log(At(sx * (mouth + Ladder.PostRadius), -w, deck - 0.2f), At(sx * (mouth + Ladder.PostRadius), -w, deck + Ladder.PostHeight), Ladder.PostRadius, Ladder.PostRadius, 8, Tone(1.1f), Next(0f, 9f));
            }

            foreach (float y in new[] { rail - 0.42f, rail })
            {
                Wood.Log(At(-w - 0.1f, w, y), At(w + 0.1f, w, y), 0.05f, 0.045f, 8, Tone(1.1f), Next(0f, 9f));
            }

            for (float px = -w; px < w - 0.02f;)
            {
                float wide = Mathf.Min(Next(0.2f, 0.28f), w - px);
                Boards.Beam(At(px + wide * 0.5f, -w - 0.06f, deck - 0.03f), At(px + wide * 0.5f, w + 0.06f, deck - 0.03f), wide - 0.01f, 0.06f, Vector3.up, Tone(1.05f, 0.16f), Next(0f, 9f));
                px += wide;
            }

            _t.Ladder(plan);
        });
    }
}
