using System;
using UnityEngine;

namespace MedievalCombat.Arena
{
    /// <summary>What the bandits sleep under, and the hides and the plunder they keep about it.</summary>
    internal sealed partial class CampBuilder
    {
        /// <summary>A ridge tent: how it is cut, and what has become of it.</summary>
        private struct Pitch
        {
            /// <summary>Half its width and depth, and its ridge over the door and at the back (m).</summary>
            public float Wide, Deep, Front, Back;
            /// <summary>The ridge lies this far beside the middle (m).</summary>
            public float Lean;
            /// <summary>Beside the camp's own canvas.</summary>
            public Color Cloth;
            /// <summary>How black the smoke has made it about the door, 0 to 1.</summary>
            public float Soot;
            public int Patches, Pelts;
            /// <summary>An awning stands before the door, so no ropes run down there.</summary>
            public bool Covered;

            public readonly bool Slumped => Back < 0.9f;
        }

        private static readonly Color Wolf = new Color(0.46f, 0.43f, 0.41f), Bear = new Color(0.3f, 0.2f, 0.14f), Deer = new Color(0.62f, 0.47f, 0.34f), Goat = new Color(0.72f, 0.66f, 0.58f);
        private static readonly Color[] Coats = { Bear, Deer, Wolf, Goat };
        private static readonly Color Bone = new Color(0.85f, 0.78f, 0.62f), Soot = new Color(0.07f, 0.06f, 0.055f), Mud = new Color(0.17f, 0.13f, 0.1f);

        private Color Coat() => Coats[Mathf.Min((int)Next(0f, Coats.Length), Coats.Length - 1)] * Next(0.8f, 1.15f);

        private void Tents()
        {
            Color grey = new Color(0.8f, 0.84f, 0.92f), brown = new Color(0.72f, 0.6f, 0.5f), pale = new Color(1.15f, 1.12f, 1.08f), dark = new Color(0.55f, 0.52f, 0.5f);
            Tent(-1.5f, 13.6f, 176f, true, new Pitch { Wide = 1.85f, Deep = 2.3f, Front = 2.3f, Back = 2.1f, Lean = 0.08f, Cloth = pale, Soot = 0.35f, Patches = 3, Pelts = 1 });
            Tent(8.2f, 11.6f, Towards(8.2f, 11.6f, 2f, 2f), true, new Pitch { Wide = 1.5f, Deep = 1.8f, Front = 1.8f, Back = 1.55f, Lean = -0.12f, Cloth = brown, Soot = 0.8f, Patches = 2 });
            Tent(14.8f, 5.2f, Towards(14.8f, 5.2f, 6f, 2f), false, new Pitch { Wide = 1.7f, Deep = 2.1f, Front = 1.8f, Back = 0.36f, Lean = 0.45f, Cloth = grey, Soot = 0.3f, Patches = 1 });
            Tent(20.3f, -7.4f, Towards(20.3f, -7.4f, 13f, -6f), false, new Pitch { Wide = 1.75f, Deep = 2.45f, Front = 2.15f, Back = 1.9f, Lean = -0.05f, Cloth = dark, Soot = 0.4f, Patches = 3, Pelts = 1 });
            Windbreak(10.4f, -11.2f, Towards(10.4f, -11.2f, 9f, -4f));
            Tent(-15.3f, -10.4f, Towards(-15.3f, -10.4f, -7f, -5f), true, new Pitch { Wide = 1.6f, Deep = 1.95f, Front = 2f, Back = 2f, Lean = 0.1f, Cloth = brown * 0.85f, Soot = 0.55f, Patches = 1, Pelts = 2 });
            Tent(-18.2f, -1.9f, 97f, false, new Pitch { Wide = 1.8f, Deep = 2.1f, Front = 2.05f, Back = 1.3f, Lean = -0.28f, Cloth = grey * 0.9f, Soot = 0.6f, Patches = 2 });

            FireRing(At(4.4f, 9.1f), 0.5f, 10, 0.2f, 7f);
            FireRing(At(12.3f, -7.4f), 0.46f, 8, 0.2f, 0f);
            FireRing(At(-14f, -3.9f), 0.54f, 9, 0.2f, 7f);
            FireRing(At(-10.5f, -8.5f), 0.48f, 7, 0.2f, 0f);
            LanternPost(-4.4f, 9.6f, 0f);
            LanternPost(-12.4f, -2.6f, 200f);
            LanternPost(4f, -11.6f, 90f);
            LanternPost(-5.9f, -1.9f, 40f);
        }

        /// <summary>A ridge tent, open to +Z, with bedding in it and, if so, beside it.</summary>
        private void Tent(float x, float z, float yaw, bool moreBeds, Pitch pitch) => Piece(x, z, yaw, () =>
        {
            float w = pitch.Wide, l = pitch.Deep;
            RidgeTent(pitch);
            Bedroll(-0.38f * w, -0.2f * l, 180f);
            Bedroll(0.38f * w, -0.24f * l, 180f);
            if (moreBeds)
            {
                Bedroll(-w - 0.95f, 0.4f, 170f);
                _t.Barrel(At(w + 0.75f, l - 0.6f), Next(0.85f, 1f));
            }
            else
            {
                _t.Crate(At(w + 0.85f, 0.9f), Next(-20f, 20f), 0.62f, 0.52f);
                _t.Sack(At(w + 0.7f, 0.05f), 0.55f);
            }
        });

        /// <summary>The tent alone: the sides hang from the ridge to the pegs, mended, muddy at the foot and black over the door.</summary>
        private void RidgeTent(Pitch pitch)
        {
            float w = pitch.Wide, l = pitch.Deep, highest = Mathf.Max(pitch.Front, pitch.Back), wave = Next(0f, 300f);
            Color dye = Tinted(_t.Canvas, pitch.Cloth);
            Vector3 smoky = At(pitch.Lean, l, pitch.Front);
            float High(float u) => Mathf.Lerp(pitch.Back, pitch.Front, u) - 0.07f * Mathf.Sin(u * Mathf.PI) * (pitch.Slumped ? 2.2f : 1f);

            // From the ridge down to the pegs: it hangs in between and is drawn out at the ropes. Where the poles are gone it lies in folds.
            Vector3 On(float s, float u, float v)
            {
                float high = High(u), slack = 1f - high / highest, along = Mathf.Lerp(-l, l, u);
                float hang = Mathf.Sin(v * Mathf.PI) * (0.11f + 0.07f * Mathf.Sin(u * Mathf.PI) + 0.12f * slack) * Mathf.Min(1f, high * 0.7f);
                float ties = 0.08f * Mathf.Abs(Mathf.Sin(u * Mathf.PI * 3f)) * v * v, fold = (0.09f + 0.3f * slack) * Crease(along + wave, v * 2f + s * 9f, 0.5f) * Mathf.Sin(v * Mathf.PI);
                float out0 = w * (1f + 0.22f * slack);
                return new Vector3(Mathf.Lerp(pitch.Lean, s * out0, v) + s * (fold - hang * 0.75f - ties), Mathf.Max(0.02f, high * (1f - v) - hang * 0.6f + ties + fold * slack * 0.8f), along * (1f + 0.03f * v));
            }

            _t.Stand(Vector3.zero, 0f, w * 2f, l * 2f);
            foreach (float s in new[] { -1f, 1f })
            {
                Vector3 outwards = new Vector3(s, 1f, 0f);
                Worn(CampStuff.Canvas, 16, 10, (u, v) => On(s, u, v), dye, outwards, smoky, pitch.Soot);
                // A flap of the door, thrown back.
                Worn(CampStuff.Canvas, 5, 8, (u, v) => new Vector3(Mathf.Lerp(s * Mathf.Lerp(w, w * 0.5f, u), pitch.Lean, v), pitch.Front * v * 0.985f, l * 1.02f + u * 0.4f * (1f - v) + 0.04f * Mathf.Sin(u * 9f + wave)), dye * 0.9f, Vector3.forward, smoky, pitch.Soot);
                Wood.Log(At(s * (w * 0.86f), l - 0.06f, -0.1f), At(pitch.Lean - s * Next(0.1f, 0.2f), l - 0.06f, pitch.Front + Next(0.1f, 0.3f)), 0.04f, 0.032f, 7, Tone(1.1f), Next(0f, 9f));
                if (!pitch.Covered)
                {
                    Guy(At(pitch.Lean, l, pitch.Front), At(s * 0.75f, l + 1.35f));
                }

                if (!pitch.Slumped)
                {
                    Wood.Log(At(s * (w * 0.86f), -l + 0.06f, -0.1f), At(pitch.Lean - s * Next(0.1f, 0.2f), -l + 0.06f, pitch.Back + Next(0.1f, 0.3f)), 0.04f, 0.032f, 7, Tone(1.1f), Next(0f, 9f));
                    Guy(At(pitch.Lean, -l, pitch.Back), At(s * 0.75f, -l - 1.35f));
                }

                // One slab a side; in pieces where the ridge comes down.
                int pieces = pitch.Slumped ? 3 : 1;
                for (int i = 0; i < pieces; i++)
                {
                    float u = (i + 0.5f) / pieces, high = High(u), across = s * w - pitch.Lean, half = Mathf.Sqrt(across * across + high * high) * 0.5f, reach = l / pieces;
                    _t.Within(new Vector3((s * w + pitch.Lean) * 0.5f, high * 0.5f, Mathf.Lerp(-l, l, u)), Quaternion.Euler(0f, 0f, Mathf.Atan2(-high, across) * Mathf.Rad2Deg),
                        () => _t.Solid(new Vector3(-half, -0.04f, -reach), new Vector3(half, 0.04f, reach), false));
                }

                Drift(At(s * (w - 0.12f), s * -l), At(s * (w - 0.12f), s * l), 0.34f, 0.8f);
            }

            Vector3 behind = At(pitch.Lean, -l - 0.18f, pitch.Back - 0.02f), before = At(pitch.Lean, l + 0.18f, pitch.Front - 0.02f);
            Wood.Log(behind, before, 0.035f, 0.035f, 7, Tone(1.1f), Next(0f, 9f));
            if (pitch.Slumped)
            {
                // The poles that held it: one snapped, one on the ground.
                Wood.Log(At(0.5f * w, -l - 0.1f, -0.05f), At(0.3f * w, -l - 0.16f, 0.62f), 0.04f, 0.034f, 7, Tone(1.1f), Next(0f, 9f), 0.14f, Tone(1.8f));
                Wood.Log(At(-0.9f * w, -l - 0.5f, 0.04f), At(0.5f * w, -l - 0.75f, 0.05f), 0.04f, 0.032f, 7, Tone(1f), Next(0f, 9f), 0.1f, Tone(1.8f));
            }

            Worn(CampStuff.Canvas, 8, 8, (u, v) => new Vector3(Mathf.Lerp(Mathf.Lerp(-w, w, u), pitch.Lean, v), pitch.Back * v * 0.985f, -l + 0.05f * Mathf.Sin(u * 7f + wave) * (1f - v)), dye, Vector3.back, smoky, 0f);
            _t.Solid(new Vector3(-w * 0.62f, 0f, -l - 0.04f), new Vector3(w * 0.62f, pitch.Back * 0.55f, -l + 0.04f), false);

            for (int i = 0; i < pitch.Patches; i++)
            {
                float s = i % 2 == 0 ? 1f : -1f;
                Patch((u, v) => On(s, u, v), Next(0.2f, 0.8f), Next(0.3f, 0.72f), Next(0.1f, 0.16f), Next(0.11f, 0.18f), new Vector3(s, 1f, 0f));
            }

            for (int i = 0; i < pitch.Pelts; i++)
            {
                // Thrown over the ridge against the rain.
                float at = Mathf.Lerp(-0.5f, 0.5f, pitch.Pelts == 1 ? Next(0.25f, 0.6f) : i) * l + Next(-0.15f, 0.15f), off = Next(-0.35f, 0.35f), slope = Mathf.Sqrt(w * w + highest * highest);
                Pelt((across, along) =>
                {
                    float d = along + off;
                    return On(d < 0f ? -1f : 1f, Mathf.Clamp01((at + across + l) / (2f * l)), Mathf.Min(1f, Mathf.Abs(d) / slope));
                }, Vector3.up * 1.6f, Next(1.3f, 1.6f), Next(2f, 2.5f), Coat());
            }
        }

        /// <summary>A roof of boughs and an old hide from two forks down to the ground, open to +Z.</summary>
        private void Windbreak(float x, float z, float yaw) => Piece(x, z, yaw, () =>
        {
            const float half = 1.75f, high = 1.75f, front = 0.95f, back = -1.35f;
            float wave = Next(0f, 300f);
            _t.Stand(Vector3.zero, 0f, half * 2f, 2.2f);
            foreach (float s in new[] { -1f, 1f })
            {
                Vector3 fork = At(s * half, front, high);
                Wood.Log(At(s * (half + 0.12f), front + 0.05f, -0.2f), fork, 0.05f, 0.042f, 8, Tone(1f), Next(0f, 9f));
                Wood.Log(fork + Vector3.down * 0.05f, fork + new Vector3(0f, 0.22f, 0.14f), 0.035f, 0.022f, 6, Tone(1f), Next(0f, 9f));
                Wood.Log(fork + Vector3.down * 0.05f, fork + new Vector3(0f, 0.2f, -0.12f), 0.035f, 0.022f, 6, Tone(1f), Next(0f, 9f));
                _t.Solid(At(s * half - 0.06f, front - 0.06f), At(s * half + 0.06f, front + 0.06f, high), false);
            }

            Wood.Log(At(-half - 0.3f, front, high + 0.03f), At(half + 0.35f, front, high + 0.06f), 0.045f, 0.035f, 8, Tone(1.1f), Next(0f, 9f));
            for (int i = 0; i < 9; i++)
            {
                float px = Mathf.Lerp(-half - 0.1f, half + 0.1f, i / 8f);
                Wood.Log(At(px + Next(-0.2f, 0.2f), back - Next(0f, 0.25f), -0.05f), At(px + Next(-0.08f, 0.08f), front + Next(0.1f, 0.4f), high + Next(0.12f, 0.24f)), 0.032f, 0.02f, 6, Tone(1f, 0.25f), Next(0f, 9f));
            }

            Vector3 Roof(float u, float v)
            {
                float ragged = 0.35f * MedievalTownLayout.Noise(u * 9f + wave, v > 0.5f ? 4f : 0f, 0.8f) * Mathf.Abs(v * 2f - 1f);
                float down = Mathf.Lerp(-0.06f, 1f, v * (1f - ragged * 0.4f));
                return new Vector3(Mathf.Lerp(-half, half, u) * (1f - 0.05f * down), high * (1f - down) + 0.08f - 0.09f * Mathf.Sin(v * Mathf.PI) + 0.06f * Crease(u * 4f + wave, v * 3f, 0.6f), Mathf.Lerp(front, back, down));
            }

            Vector3 smoky = At(0f, front, high);
            Worn(CampStuff.Canvas, 14, 8, (u, v) => Roof(Mathf.Lerp(0f, 0.62f, u), v), Tinted(_t.Canvas, new Color(0.6f, 0.5f, 0.42f)), Vector3.up, smoky, 0.7f);
            // Straw over the rest of it.
            for (int row = 0; row < 3; row++)
            {
                float lower = 0.98f - row * 0.3f;
                Color32 straw = Tone(0.62f, 0.2f);
                float shift = Next(0f, 50f);
                Faced(CampStuff.Straw, 8, 3, (u, v) => Roof(Mathf.Lerp(0.58f, 1f, u), Mathf.Clamp01(lower - (1f - v) * 0.44f + 0.09f * Mathf.Sin(u * 23f + shift) * v)) + Vector3.up * (0.05f + 0.05f * v), (_, __) => straw, new Vector3(0f, 1f, -0.5f), bothSides: true);
            }

            Pelt((across, along) => Roof(0.42f + along / (half * 2f), Mathf.Clamp01(0.42f + across * 0.42f)) + Vector3.up * 0.02f, Vector3.up, 1.5f, 1.35f, Coat());
            float slope = Mathf.Atan2(high, front - back) * Mathf.Rad2Deg, side = Mathf.Sqrt(high * high + (front - back) * (front - back)) * 0.5f;
            _t.Within(new Vector3(0f, high * 0.5f, (front + back) * 0.5f), Quaternion.Euler(-slope, 0f, 0f), () => _t.Solid(new Vector3(-half, -0.05f, -side), new Vector3(half, 0.05f, side), false));
            Drift(At(-half, back + 0.12f), At(half, back + 0.12f), 0.4f, 0.8f);
            Bedroll(-0.75f, 0.1f, 87f);
            Bedroll(0.95f, -0.2f, 176f);
            _t.Barrel(At(half + 0.75f, 0.6f), 0.9f);
            _t.Sack(At(-half - 0.5f, 0.35f), 0.6f);
        });

        /// <summary>A mat, a rolled up cloak for the head at +Z, and a blanket or a pelt thrown back.</summary>
        private void Bedroll(float x, float z, float yaw) => Piece(x, z, yaw + Next(-9f, 9f), () =>
        {
            const float half = 0.37f, deep = 0.93f;
            float wave = Next(0f, 200f), grey = Next(0.45f, 0.7f);
            float High(float u, float v) => 0.075f * Mathf.Sqrt(Mathf.Clamp01(8f * Mathf.Min(0.5f - Mathf.Abs(u - 0.5f), 0.5f - Mathf.Abs(v - 0.5f))));
            Cloth(CampStuff.Canvas, 6, 8, (u, v) => new Vector3(Mathf.Lerp(-half, half, u), 0.01f + High(u, v), Mathf.Lerp(-deep, deep, v)), _t.Canvas * grey, Vector3.up);
            if (Next(0f, 1f) < (_t.Northern ? 0.75f : 0.35f))
            {
                Pelt((across, along) => new Vector3(across, 0.1f + 0.03f * Crease(across * 2f + wave, along * 2f, 0.5f), along - 0.28f), Vector3.up, 1.35f, 0.98f, Coat());
            }
            else
            {
                Color wool = Color.Lerp(_t.Blanket, new Color(0.34f, 0.35f, 0.38f), Next(0f, 0.8f)) * Next(0.65f, 1.05f);
                Cloth(CampStuff.Blanket, 8, 10, (u, v) => new Vector3(Mathf.Lerp(-half - 0.05f, half + 0.05f, u), 0.035f + High(u, v * 0.98f + 0.01f) * 1.25f + 0.09f * Mathf.Max(0f, Crease(u * 2f + wave, v * 3f, 0.4f)), Mathf.Lerp(-deep - 0.03f, deep * 0.3f, v) + 0.08f * Crease(u * 3f + wave, 0f, 0.7f) * v), wool, Vector3.up);
            }

            _t.Mesh(CampStuff.Canvas).Stone(new Vector3(0f, 0.13f, deep * 0.76f), new Vector3(0.27f, 0.09f, 0.14f), wave, _t.Dye(_t.Canvas * (grey * 0.9f), 0.2f), 6, 0.15f);
        });

        // ------------------------------------------------------------------ the chief

        /// <summary>His tent, its door to +Z, and what he has taken, in front of it.</summary>
        private void ChiefsTent(float x, float z, float yaw) => Piece(x, z, yaw, () =>
        {
            if (_t.Northern)
            {
                GabledTent();
            }
            else
            {
                StolenPavilion();
            }

            foreach (float s in new[] { -1f, 1f })
            {
                SkullPole(s * 2.75f, 4.9f, s * 14f);
            }

            // What is his: a carpet from some manor, a bed and a chest.
            Color carpet = _t.Northern ? _t.Blanket * 0.8f : new Color(0.34f, 0.13f, 0.11f);
            Worn(CampStuff.Blanket, 8, 8, (u, v) => new Vector3(Mathf.Lerp(-1.1f, 1.1f, u), 0.03f + 0.02f * Crease(u * 3f, v * 3f, 0.6f), Mathf.Lerp(0.6f, 2.9f, v)), carpet, Vector3.up, Vector3.zero, 0f, muddy: false);
            Bedroll(_t.Northern ? -1.5f : -2.6f, -0.9f, _t.Northern ? 8f : 75f);
            _t.Crate(At(_t.Northern ? 1.6f : 2.7f, -0.8f), -28f, 0.8f, 0.5f);
            _t.Crate(At(_t.Northern ? 1.7f : 2.2f, 1.3f), 14f, 0.55f, 0.55f);
            _t.Crate(At(-4.6f, 3.1f), 20f, 0.7f, 0.62f);
            _t.Crate(At(-3.9f, 3.7f), -8f, 0.62f, 0.55f);
            _t.Sack(At(3.7f, 3.6f), 0.62f);
            _t.Sack(At(4.2f, 3.2f), 0.58f);
            _t.Sack(At(4.35f, 3.75f), 0.5f);
            // Shields of those who tried to stop him.
            Shield(At(-3.95f, 4.07f, 0.4f), Quaternion.Euler(72f, -8f, 0f), new Color(0.75f, 0.5f, 0.42f));
            Shield(At(-4.85f, 3.68f, 0.39f), Quaternion.Euler(68f, -16f, 0f), new Color(0.62f, 0.66f, 0.72f));
            Shield(At(3.35f, 4.05f, 0.05f), Quaternion.Euler(4f, 60f, 3f), new Color(0.8f, 0.68f, 0.48f));
        });

        /// <summary>
        /// A lord's pavilion once: the roof sags between its poles, cut from more than one tent, the trimmings are
        /// torn off, and hides are sewn over where it leaks.
        /// </summary>
        private void StolenPavilion()
        {
            const float rx = 4.5f, rz = 3.7f, wall = 1.95f, top = 3.9f, half = 1.35f, door = 15f;
            const int ribs = 12;
            _t.Stand(Vector3.zero, 0f, rx * 1.75f, rz * 1.75f);
            Vector3 Eave(float a, float out0) => new Vector3(Mathf.Cos(a) * (rx + out0), 0f, Mathf.Sin(a) * (rz + out0));
            float wave = Next(0f, 300f);
            Vector3 smoky = At(0f, rz * 0.6f, wall + 0.5f);
            float FromDoor(float a) => Mathf.Abs(Mathf.DeltaAngle(a * Mathf.Rad2Deg, 90f));
            // No two poles are of one length, but one can walk in upright.
            float Rim(float a) => wall + Mathf.Lerp(0.12f, 0.34f * Crease(Mathf.Cos(a) * 3f + wave, Mathf.Sin(a) * 3f, 1.7f), Smooth(door, door + 20f, FromDoor(a)));
            Vector3 Roof(float u, float v)
            {
                float a = u * Mathf.PI * 2f, between = Mathf.Abs(Mathf.Sin(a * ribs * 0.5f));
                Vector3 eave = Eave(a, 0.16f - 0.16f * between), peak = new Vector3(Mathf.Clamp(Mathf.Cos(a) * 2.2f, -1f, 1f) * half, top, 0f);
                Vector3 p = Vector3.Lerp(new Vector3(eave.x, Rim(a) - 0.12f * between, eave.z), peak, v);
                p.y -= Mathf.Sin(v * Mathf.PI) * (0.38f + 0.12f * between + 0.5f * Crease(p.x + wave, p.z, 2.6f)) - 0.12f * Crease(p.x + wave, p.z, 0.6f) * (1f - v);
                p.y = Mathf.Max(p.y, Mathf.Lerp(Rim(a) - 0.2f, wall + 0.12f, v * 8f)); // over the head of whoever stands in it
                return p;
            }

            Color dye = Tinted(_t.Canvas, new Color(0.92f, 0.9f, 0.86f)), other = Tinted(_t.Canvas, new Color(0.62f, 0.52f, 0.42f)), third = Tinted(_t.Canvas, new Color(0.62f, 0.66f, 0.72f));
            Color Breadth(float u) => (Mathf.FloorToInt(u * ribs) % ribs) switch { 1 => other, 2 => other, 4 => third, 6 => other, 9 => third, 10 => other, _ => dye };
            for (int i = 0; i < ribs; i++)
            {
                // Breadth by breadth, so each keeps its own colour up to the seam.
                float from0 = (float)i / ribs;
                Worn(CampStuff.Canvas, 5, 10, (u, v) => Roof(from0 + u / ribs, v), Breadth(from0 + 0.01f), Vector3.up, smoky, 0.55f);
            }

            foreach ((float u, float v, float turned) in new[] { (0.13f, 0.12f, 0.2f), (0.37f, 0.22f, -0.3f), (0.55f, 0.1f, 0.15f), (0.7f, 0.3f, 0.25f), (0.9f, 0.14f, -0.1f) })
            {
                float a0 = u * Mathf.PI * 2f, round = Mathf.Sqrt(Mathf.Pow(rx * Mathf.Sin(a0), 2f) + Mathf.Pow(rz * Mathf.Cos(a0), 2f)) * (1f - v) * Mathf.PI * 2f;
                Pelt((across, along) =>
                {
                    float at = u + (across + along * turned) / round, up = v + along / 4.2f;
                    // Those by the eaves hang down over the wall.
                    return up > 0f ? Roof(at, Mathf.Min(up, 0.95f)) : Roof(at, 0f) + new Vector3(Mathf.Cos(at * Mathf.PI * 2f) * 0.1f, up * 4f, Mathf.Sin(at * Mathf.PI * 2f) * 0.1f);
                }, (Vector3.up + new Vector3(Mathf.Cos(a0), 0f, Mathf.Sin(a0)) * 0.8f).normalized * 3f, 1.9f, 2.2f, Coat());
            }

            Patch((u, v) => Roof(u, v), 0.24f, 0.17f, 0.03f, 0.11f, Vector3.up);
            Patch((u, v) => Roof(u, v), 0.45f, 0.4f, 0.034f, 0.1f, Vector3.up);
            Patch((u, v) => Roof(u, v), 0.77f, 0.2f, 0.032f, 0.09f, Vector3.up);

            float from = (90f + door) * Mathf.Deg2Rad, around = (360f - door * 2f) * Mathf.Deg2Rad;
            Worn(CampStuff.Canvas, ribs * 5, 6, (u, v) =>
            {
                float a = from + u * around, fold = 0.08f * Mathf.Sin(a * ribs * 3f + 2f * Crease(a * 4f, wave, 1f)) * v;
                Vector3 p = Eave(a, 0.02f + v * 0.22f + fold - 0.1f * Mathf.Sin(v * Mathf.PI));
                return new Vector3(p.x, Rim(a) * (1f - v), p.z);
            }, dye * 0.85f, Vector3.back, smoky, 0.3f);
            // Of the scalloped trimming only rags are left.
            Worn(CampStuff.Canvas, ribs * 6, 2, (u, v) =>
            {
                float a = u * Mathf.PI * 2f, rag = FromDoor(a) < door + 2f ? 0.05f : Mathf.Max(0.05f, 0.5f * MedievalTownLayout.Noise(a * 9f + wave, 3f, 0.55f) - 0.02f);
                Vector3 p = Eave(a, 0.17f + 0.05f * v);
                return new Vector3(p.x, Rim(a) - 0.1f * Mathf.Abs(Mathf.Sin(a * ribs * 0.5f)) + 0.02f - rag * v, p.z);
            }, dye * 0.6f, Vector3.forward, smoky, 0.3f);

            for (int i = 0; i < ribs; i++)
            {
                float a = (i + 0.5f) * Mathf.PI * 2f / ribs;
                if (FromDoor(a) < door + 3f)
                {
                    // No pole beside the door, but the cloth from there to the next one is as solid as the rest.
                    Vector3 edge = Eave(a, -0.03f), next = Eave(a + Mathf.Sign(Mathf.Cos(a)) * -Mathf.PI / ribs, -0.03f), way = next - edge;
                    float half0 = way.magnitude * 0.5f;
                    _t.Within((edge + next) * 0.5f, Quaternion.LookRotation(Vector3.Cross(way, Vector3.up) * -Mathf.Sign(Mathf.Cos(a))), () => _t.Solid(new Vector3(-half0, 0f, -0.05f), new Vector3(half0, wall, 0.08f), false));
                    continue;
                }

                Vector3 foot = Eave(a, -0.03f);
                Wood.Log(foot + Vector3.down * 0.1f, foot + new Vector3(Next(-0.08f, 0.08f), Rim(a) + 0.05f, Next(-0.08f, 0.08f)), 0.045f, 0.04f, 7, Tone(1.1f), Next(0f, 9f));
                Guy(foot + Vector3.up * Rim(a), Eave(a, Next(1.2f, 1.7f)));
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
                Wood.Log(At(s * half, 0f, -0.1f), At(s * (half + 0.05f), 0.1f, top + Next(0.2f, 0.5f)), 0.08f, 0.06f, 9, Tone(1f), Next(0f, 9f));
                _t.Solid(new Vector3(s * half - 0.08f, 0f, -0.08f), new Vector3(s * half + 0.08f, top, 0.08f), false);
            }

            Awning(rz - 0.1f, wall + 0.12f, rz + 2.7f, 1.6f);
        }

        /// <summary>The great tent of a northern chief: two pairs of carved boards crossed over the gables, wool between them and pelts over the ridge.</summary>
        private void GabledTent()
        {
            var pitch = new Pitch { Wide = 2.9f, Deep = 3.5f, Front = 3.5f, Back = 3.35f, Lean = 0f, Cloth = new Color(0.62f, 0.5f, 0.42f), Soot = 0.7f, Patches = 3, Covered = true };
            float w = pitch.Wide, l = pitch.Deep;
            RidgeTent(pitch);
            foreach (float end in new[] { -1f, 1f })
            {
                float high = end > 0f ? pitch.Front : pitch.Back, z = end * (l + 0.1f);
                foreach (float s in new[] { -1f, 1f })
                {
                    // Up along the edge of the cloth and past the other board, where it ends in a neck and a head.
                    Vector3 foot = At(s * (w + 0.05f), z + s * 0.03f, -0.1f), way = (At(0f, z, high + 0.05f) - At(s * w, z)).normalized, cross = At(0f, z + s * 0.03f, high + 0.1f), neck = cross + way * 0.75f;
                    Boards.Beam(foot, neck, 0.2f, 0.05f, Vector3.forward, Tone(0.75f), Next(0f, 9f), 0.75f);
                    Vector3 head = neck + new Vector3(-s * 0.06f, 0.24f, 0f);
                    Boards.Beam(neck - way * 0.06f, head, 0.15f, 0.05f, Vector3.forward, Tone(0.75f), Next(0f, 9f), 0.85f);
                    Boards.Beam(head + new Vector3(s * 0.05f, -0.02f, 0f), head + new Vector3(-s * 0.3f, -0.06f, 0f), 0.13f, 0.055f, Vector3.forward, Tone(0.75f), Next(0f, 9f), 0.45f);
                }
            }

            float slope = Mathf.Sqrt(w * w + pitch.Front * pitch.Front);
            foreach ((float at, float off, float wide, float tall) in new[] { (-2.3f, 0.5f, 2f, 3.9f), (-0.7f, -0.8f, 1.9f, 3.4f), (1f, 0.6f, 2.1f, 4.1f), (2.5f, -0.4f, 1.7f, 3.2f) })
            {
                Pelt((across, along) =>
                {
                    float d = along + off, v = Mathf.Min(1f, Mathf.Abs(d) / slope), hang = Mathf.Sin(v * Mathf.PI) * 0.1f;
                    return new Vector3(Mathf.Sign(d) * (w * v - hang * 0.75f), Mathf.Lerp(pitch.Back, pitch.Front, (at + across + l) / (2f * l)) * (1f - v) - hang * 0.6f, at + across);
                }, Vector3.up * 1.6f, wide, tall, Coat());
            }

            Awning(l + 0.05f, 2.05f, l + 2.75f, 1.5f);
        }

        /// <summary>An old sail over the door, on two crooked poles.</summary>
        private void Awning(float near, float high, float far, float half) => Awning(near, high, far, half, Next(0f, 300f));

        private void Awning(float near, float high, float far, float half, float wave)
        {
            foreach (float s in new[] { -1f, 1f })
            {
                float tall = s < 0f ? 2.3f : 2.5f;
                Wood.Log(At(s * half, far, -0.1f), At(s * (half - 0.08f), far - 0.05f, tall), 0.045f, 0.04f, 7, Tone(1.1f), Next(0f, 9f));
                Guy(At(s * half, far, tall - 0.08f), At(s * (half + 0.7f), far + 1.3f));
            }

            Vector3 Sail(float u, float v)
            {
                float rag = 0.3f * MedievalTownLayout.Noise(u * 6f + wave, 2f, 0.6f) * v;
                return new Vector3(Mathf.Lerp(-half - 0.05f, half + 0.05f, u), Mathf.Lerp(high, Mathf.Lerp(2.2f, 2.4f, u), v) - 0.15f * Mathf.Sin(v * Mathf.PI) * Mathf.Sin(u * Mathf.PI) + 0.08f * Crease(u * 4f + wave, v * 3f, 0.6f), Mathf.Lerp(near, far + 0.15f - rag, v));
            }

            Worn(CampStuff.Canvas, 14, 8, Sail, Tinted(_t.Canvas, new Color(0.62f, 0.55f, 0.48f)), Vector3.up, At(0f, near, high), 0.6f, muddy: false);
            Patch(Sail, 0.7f, 0.5f, 0.12f, 0.1f, Vector3.up);
        }

        // ------------------------------------------------------------------ hides and plunder

        /// <summary>
        /// The skin of a beast with its hair on, legs and neck and all. <paramref name="lay"/>: where on the thing it
        /// lies on a point so far across and along it is (m).
        /// </summary>
        private void Pelt(Func<float, float, Vector3> lay, Vector3 lift, float wide, float tall, Color coat, bool bothSides = false)
        {
            float seed = Next(0f, 300f);
            // How far it reaches to each side from the spine: a belly, two pairs of legs, a neck and a stump of a tail.
            float Half(float t)
            {
                float Bump(float at, float broad) => Mathf.Exp(-(t - at) * (t - at) / (broad * broad));
                float body = 0.6f * Mathf.Clamp01((0.98f - Mathf.Abs(t)) * 5f);
                return Mathf.Max(body, 0.95f * Bump(0.7f, 0.12f), 0.9f * Bump(-0.74f, 0.13f), t > 0f ? 0.2f : 0.09f);
            }

            Vector3 On(float u, float v)
            {
                float t = u * 2f - 1f, side = v * 2f - 1f, out0 = Mathf.Abs(side);
                float ragged = 1f + 0.3f * Crease(u * 12f + seed, side > 0f ? 20f : 0f, 0.5f) * out0 * out0;
                float across = side * Half(t) * ragged, along = t + 0.14f * t * across * across + 0.05f * Crease(u * 9f, seed, 0.6f);
                float thick = (1f - out0 * out0) * Mathf.Clamp01((1f - Mathf.Abs(t)) * 4f);
                return lay(across * wide * 0.5f, along * tall * 0.5f) + lift * (0.012f + 0.045f * thick + 0.022f * Crease(u * 9f + seed, v * 4f, 0.5f));
            }

            // Darker down the back.
            Color32 Hair(float u, float v) => _t.Dye(coat * (Mathf.Lerp(0.6f, 1.12f, Mathf.Abs(v * 2f - 1f)) * (0.75f + 0.5f * MedievalTownLayout.Noise(u * 11f + seed, v * 4f, 0.8f))), 0.25f);

            Faced(CampStuff.Fur, 24, 6, On, Hair, lift, bothSides);
        }

        /// <summary>A piece of other cloth sewn over a hole, so far to each side of a place on that cloth.</summary>
        private void Patch(Func<float, float, Vector3> cloth, float u, float v, float wide, float tall, Vector3 outwards)
        {
            Color dye = Color.Lerp(_t.Blanket * 0.75f, _t.Canvas * 0.62f, Next(0f, 1f));
            float skew = Next(-0.35f, 0.35f), seed = Next(0f, 90f);
            float Edge(float t) => Mathf.Abs(t - 0.5f) > 0.4f ? Mathf.Sign(t - 0.5f) : (t - 0.5f) * 3.05f; // a narrow rim, where the thread is
            Faced(CampStuff.Blanket, 5, 5, (a, b) =>
            {
                float x = Edge(a), y = Edge(b), r = 1f - 0.4f * MedievalTownLayout.Noise(a * 5f + seed, b * 5f, 1.1f);
                return cloth(Mathf.Repeat(u + wide * r * (x + skew * y), 1.0001f), Mathf.Clamp(v + tall * r * (y - skew * x), 0.02f, 0.98f)) + outwards.normalized * 0.03f;
            }, (a, b) => _t.Dye(dye * (Mathf.Max(Mathf.Abs(Edge(a)), Mathf.Abs(Edge(b))) > 0.95f ? 0.35f : 0.65f + 0.7f * MedievalTownLayout.Noise(a * 4f + seed, b * 4f, 1f)), 0.25f), outwards);
        }

        /// <summary>A pelt laced into a frame of poles to dry, its flesh side to +Z.</summary>
        private void DryingFrame(float x, float z, float yaw) => Piece(x, z, yaw, () =>
        {
            const float half = 0.95f, high = 1.95f;
            Color coat = Coat();
            foreach (float s in new[] { -1f, 1f })
            {
                Wood.Log(At(s * half, 0f, -0.2f), At(s * (half - 0.05f), Next(-0.05f, 0.05f), high + 0.18f), 0.045f, 0.035f, 7, Tone(1f), Next(0f, 9f));
                Wood.Log(At(s * half, -0.75f, -0.1f), At(s * half, 0f, high * 0.72f), 0.035f, 0.03f, 6, Tone(1f), Next(0f, 9f));
            }

            foreach (float y in new[] { 0.22f, high })
            {
                Wood.Log(At(-half - 0.15f, 0.03f, y), At(half + 0.15f, 0.03f, y + 0.03f), 0.035f, 0.03f, 7, Tone(1.1f), Next(0f, 9f));
            }

            Pelt((across, along) => new Vector3(across, 1.08f + along, 0.03f), Vector3.back, 1.5f, 1.62f, coat);
            Pelt((across, along) => new Vector3(across * 0.97f, 1.08f + along * 0.97f, 0.035f), Vector3.forward * 0.2f, 1.5f, 1.62f, new Color(0.62f, 0.44f, 0.36f));
            foreach ((float px, float py, float qx, float qy) in new[] { (-0.66f, 1.66f, -0.9f, high), (0.66f, 1.66f, 0.9f, high), (-0.12f, 1.86f, -0.2f, high), (0.12f, 1.86f, 0.2f, high), (-0.62f, 0.5f, -0.92f, 0.24f), (0.62f, 0.5f, 0.92f, 0.24f), (-0.42f, 1.2f, -half, 1.3f), (0.42f, 1.2f, half, 1.3f), (-0.42f, 0.9f, -half, 0.84f), (0.42f, 0.9f, half, 0.84f), (0f, 0.3f, 0f, 0.22f) })
            {
                Rope(At(px, 0.03f, py), At(qx, 0.03f, qy));
            }

            _t.Solid(new Vector3(-half, 0f, -0.08f), new Vector3(half, high, 0.1f), false);
        });

        /// <summary>The skull of an ox on a stake, with a rag tied under it.</summary>
        private void SkullPole(float x, float z, float yaw) => Piece(x, z, yaw, () =>
        {
            float high = Next(2.15f, 2.5f), wave = Next(0f, 60f);
            Vector3 top = At(Next(-0.06f, 0.06f), 0.02f, high);
            Wood.Log(At(0f, 0f, -0.2f), top, 0.05f, 0.036f, 7, Tone(1f), Next(0f, 9f), 0.12f);
            TownMesh bone = _t.Mesh(CampStuff.Rope);
            Color32 pale = _t.Dye(Bone * Next(0.75f, 0.95f), 0.3f), dark = _t.Dye(Soot, 0f);
            Vector3 brow = top + new Vector3(0f, 0.02f, 0.1f);
            bone.Stone(brow, new Vector3(0.12f, 0.11f, 0.1f), wave, pale, 6, 0.2f);
            bone.Log(brow + new Vector3(0f, -0.02f, 0.02f), brow + new Vector3(0f, -0.36f, 0.12f), 0.095f, 0.05f, 8, pale);
            foreach (float s in new[] { -1f, 1f })
            {
                bone.Stone(brow + new Vector3(s * 0.075f, -0.05f, 0.085f), new Vector3(0.03f, 0.035f, 0.02f), 2f, dark, 4, 0.1f);
                Vector3 a = brow + new Vector3(s * 0.08f, 0.04f, 0f), b = a + new Vector3(s * 0.2f, 0.03f, 0.02f), c = b + new Vector3(s * 0.1f, 0.2f, 0.05f);
                bone.Log(a, b, 0.034f, 0.026f, 6, _t.Dye(Bone * 0.55f, 0.3f));
                bone.Log(b, c, 0.026f, 0.006f, 6, _t.Dye(Bone * 0.35f, 0.3f));
            }

            Worn(CampStuff.Canvas, 5, 7, (u, v) =>
            {
                float torn = 0.3f * MedievalTownLayout.Noise(u * 5f + wave, 0f, 0.6f) * Mathf.Clamp01(v * 4f - 3f);
                return new Vector3(Mathf.Lerp(-0.13f, 0.13f, u) * (0.35f + 0.65f * Mathf.Min(1f, v * 3f)), high - 0.42f - v * 0.75f + torn, 0.07f + 0.05f * Mathf.Sin(u * 6f + v * 4f + wave) * v);
            }, Tinted(_t.Canvas, new Color(0.3f, 0.2f, 0.18f)), Vector3.forward, Vector3.zero, 0f, muddy: false);
            _t.Solid(new Vector3(-0.05f, 0f, -0.05f), new Vector3(0.05f, high, 0.05f), false);
        });

        /// <summary>A round shield, its face to +Y; the paint is what is left of it.</summary>
        private void Shield(Vector3 at, Quaternion turned, Color paint) => _t.Within(at, turned, () =>
        {
            Boards.Lathe(Vector3.zero, new[] { new Vector2(0.01f, 0f), new Vector2(0.41f, 0f), new Vector2(0.42f, 0.02f), new Vector2(0.3f, 0.04f), new Vector2(0.01f, 0.05f) }, 18, _t.Dye(paint, 0.4f));
            Color32 dull = _t.Dye(Color.white * 1.3f, 0f);
            _t.Mesh(CampStuff.Iron).Lathe(Vector3.up * 0.04f, new[] { new Vector2(0.11f, 0f), new Vector2(0.08f, 0.02f), new Vector2(0.06f, 0.06f), new Vector2(0.01f, 0.08f) }, 10, dull);
            _t.Mesh(CampStuff.Iron).Lathe(Vector3.zero, new[] { new Vector2(0.43f, -0.008f), new Vector2(0.43f, 0.02f), new Vector2(0.405f, 0.028f) }, 18, dull);
        });
    }
}
