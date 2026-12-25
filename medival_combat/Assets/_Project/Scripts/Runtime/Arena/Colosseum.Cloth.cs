using System.Collections.Generic;
using UnityEngine;
using L = MedievalCombat.Arena.ColosseumLayout;

namespace MedievalCombat.Arena
{
    /// <summary>
    /// Everything that hangs: the awning over the seats (velarium), curtains, swags and banners. The awning
    /// is what sailors rigged it as: undyed sailcloth slung between ropes that run from the masts on the
    /// attic down to one great ring of rope, each strip drawn out or furled on its own.
    /// </summary>
    public sealed partial class Colosseum
    {
        // Tints of the red linen: faded by the sun outside, deeper under a roof.
        private static readonly Color Madder = new Color(1f, 1f, 1f);
        private static readonly Color Purple = new Color(0.62f, 0.42f, 1.15f);
        private static readonly Color Hemp = new Color(0.52f, 0.42f, 0.30f);

        /// <summary>Heads of the awning's masts, and how far in and how high the ring of rope hangs (m).</summary>
        private const float MastHeadY = AtticTopY + 3.9f, RingD = 12.5f, RingY = 19.6f;

        private void Rope(MeshBuilder builder, IReadOnlyList<Vector3> points, float radius)
        {
            builder.NewPiece();
            for (int i = 0; i < points.Count - 1; i++)
            {
                Vector3 way = points[i + 1] - points[i];
                builder.Cylinder(points[i], way, radius, radius, way.magnitude, 5, caps: false);
            }
        }

        private void BuildVelarium()
        {
            var random = new System.Random(80);
            MeshBuilder wood = Mesh(Part.Wood), sail = Mesh(Part.ClothLight), iron = Mesh(Part.Iron);
            int masts = _piers.Length;
            const int along = 10;

            // How the rope of mast m hangs, from the mast (0) down to the ring (1).
            Vector3 OnRope(int m, float t)
            {
                float theta = _piers[(m % masts + masts) % masts];
                Vector3 head = L.Point(theta, L.OuterD + 0.35f, MastHeadY - 0.25f), ring = L.Point(theta, RingD, RingY);
                return Vector3.Lerp(head, ring, t) + Vector3.down * (1.1f * 4f * t * (1f - t));
            }

            wood.Tint = OldOak;
            for (int m = 0; m < masts; m++)
            {
                float theta = _piers[m];
                Vector3 foot = L.Point(theta, L.OuterD + 0.35f, AtticTopY - 1.6f);
                wood.Cylinder(foot, Vector3.up, 0.17f, 0.1f, MastHeadY - foot.y, 8);
                iron.Cylinder(foot + Vector3.up * (MastHeadY - foot.y - 0.42f), Vector3.up, 0.14f, 0.14f, 0.16f, 8);
            }

            wood.Tint = Hemp;
            var points = new Vector3[8];
            for (int m = 0; m < masts; m++)
            {
                for (int i = 0; i < points.Length; i++)
                {
                    points[i] = OnRope(m, i / (points.Length - 1f));
                }

                Rope(wood, points, 0.035f);
                // The ring, drooping a little from rope to rope.
                Vector3 a = OnRope(m, 1f), b = OnRope(m + 1, 1f);
                Rope(wood, new[] { a, Vector3.Lerp(a, b, 0.33f) + Vector3.down * 0.13f, Vector3.Lerp(a, b, 0.67f) + Vector3.down * 0.13f, b }, 0.06f);
            }

            wood.Tint = Color.white;
            for (int m = 0; m < masts; m++)
            {
                // Bay m + 1 is the one after pier m; the strips over the main gate stay furled, and here and there one more.
                bool gate = m == 0 || m == masts - 1 || m == masts - 2 || m == 1;
                double luck = random.NextDouble();
                float reach = gate || luck < 0.07 ? 0.3f : luck < 0.2 ? 0.62f + (float)random.NextDouble() * 0.2f : 0.93f + (float)random.NextDouble() * 0.05f;
                float slack = 0.35f + (float)random.NextDouble() * 0.35f, age = (float)random.NextDouble(), wave = (float)random.NextDouble() * 6f;
                sail.Tint = Color.Lerp(new Color(1f, 0.98f, 0.94f), new Color(0.80f, 0.74f, 0.64f), age);
                int rows = Mathf.Max(3, Mathf.RoundToInt(along * reach)), mast = m;
                Vector3 On(float u, float t)
                {
                    Vector3 p = Vector3.Lerp(OnRope(mast, t), OnRope(mast + 1, t), Mathf.Lerp(0.03f, 0.97f, u));
                    float belly = 4f * u * (1f - u), end = t / reach;
                    // Slung between the ropes, it sags in the middle, more towards its loose end, with soft creases across.
                    return p + Vector3.down * (0.07f + belly * slack * (0.55f + 0.6f * end) + belly * 0.05f * Mathf.Sin(t * 46f + wave));
                }

                sail.Sheet(6, rows, (c, r) => On(c / 6f, Mathf.Lerp(0.02f, reach, r / (float)rows)), Vector3.down);
                // The loose end: a hem that hangs from the ropes, thicker where the strip is gathered up.
                float roll = reach < 0.5f ? 0.34f : reach < 0.9f ? 0.2f : 0.09f;
                for (int c = 0; c < 6; c++)
                {
                    Vector3 a = On(c / 6f, reach) + Vector3.down * roll * 0.7f, b = On((c + 1) / 6f, reach) + Vector3.down * roll * 0.7f;
                    float swell = roll * (0.85f + 0.3f * ((c * 7 + m) % 3) / 2f);
                    sail.Cylinder(a, b - a, swell, roll, Vector3.Distance(a, b), 7, caps: false);
                }
            }

            sail.Tint = Color.white;
        }

        /// <summary>
        /// A curtain or banner on a pole across a bay: pleated where it hangs from the pole, falling straighter
        /// below, its foot a little uneven. <paramref name="tied"/> gathers it to one side at that height (0 to 1 from the top).
        /// </summary>
        private void HangCloth(Bay bay, float x, float top, float depth, float width, float drop, int pleats, Color dye, bool pole = true, float tied = 0f, float side = 0f)
        {
            MeshBuilder cloth = Mesh(Part.Cloth);
            cloth.Tint = dye;
            int columns = pleats * 5;
            const int rows = 8;
            var random = new System.Random(Mathf.RoundToInt((bay.Foot.x * 13f + bay.Foot.z * 7f + x * 31f + top * 3f) * 10f));
            float phase = (float)random.NextDouble() * 6f, lean = ((float)random.NextDouble() - 0.5f) * 0.12f;
            cloth.Sheet(columns, rows, (c, r) =>
            {
                float u = c / (float)columns, v = r / (float)rows;
                float narrow = 1f, shift = 0f;
                if (tied > 0f)
                {
                    // Drawn aside and tied: narrowest at the tie, falling open again below it.
                    float pull = v < tied ? Mathf.SmoothStep(0f, 1f, v / tied) : Mathf.Lerp(1f, 0.72f, (v - tied) / (1f - tied));
                    narrow = 1f - 0.72f * pull;
                    shift = side * width * 0.5f * (1f - narrow);
                }

                float fold = Mathf.Sin(u * pleats * Mathf.PI * 2f + phase) * 0.6f + Mathf.Sin(u * pleats * Mathf.PI * 3.3f + phase * 2f + v * 1.5f) * 0.4f;
                float deep = Mathf.Lerp(0.035f, 0.075f, v) * (tied > 0f ? 1.3f : 1f);
                float foot = v > 0.99f ? Mathf.Sin(u * 9f + phase) * 0.025f : 0f;
                return bay.At(x + (u - 0.5f) * width * narrow + shift + lean * v * v, top - drop * v + foot, depth + fold * deep);
            }, -bay.Out);
            cloth.Tint = Color.white;
            if (tied > 0f)
            {
                Mesh(Part.Gold).Box(bay.At(x + side * width * 0.36f, top - drop * tied, depth), new Vector3(width * 0.34f, 0.07f, 0.24f), bay.FacingIn);
            }

            if (pole)
            {
                MeshBuilder wood = Mesh(Part.Wood);
                wood.Tint = OldOak;
                wood.Cylinder(bay.At(x - width * 0.5f - 0.12f, top + 0.02f, depth), bay.Along, 0.028f, 0.028f, width + 0.24f, 6);
                wood.Tint = Color.white;
                foreach (float s in new[] { -1f, 1f })
                {
                    Mesh(Part.Bronze).Box(bay.At(x + s * (width * 0.5f + 0.06f), top + 0.04f, depth * 0.5f), new Vector3(0.05f, 0.05f, Mathf.Abs(depth) + 0.06f), bay.FacingIn);
                }
            }
        }

        /// <summary>A swag: cloth looped between two points at the same height, deepest in the middle.</summary>
        private void Swag(Bay bay, float x0, float x1, float top, float depth, float drop, Color dye)
        {
            MeshBuilder cloth = Mesh(Part.Cloth);
            cloth.Tint = dye;
            const int columns = 14, rows = 9;
            cloth.Sheet(columns, rows, (c, r) =>
            {
                float u = c / (float)columns, v = r / (float)rows, belly = 4f * u * (1f - u);
                float fall = Mathf.Lerp(0.10f, 1f, v) * drop * Mathf.Lerp(0.22f, 1f, belly);
                float ridges = Mathf.Sin(v * Mathf.PI * 7f) * 0.035f * Mathf.Lerp(0.5f, 1f, belly);
                return bay.At(Mathf.Lerp(x0, x1, u), top - fall, depth - 0.16f * belly * v - ridges);
            }, -bay.Out);
            cloth.Tint = Color.white;
        }

        /// <summary>Banners on the wall round the sand: a pair by the main gate and the Imperial box, and a few between.</summary>
        private void BuildBanners()
        {
            foreach (float degrees in new[] { 74f, 106f, 196f, 222f, 258f, 282f, 343f })
            {
                float theta = degrees * Mathf.Deg2Rad;
                if (!BehindStairs(theta, 2f))
                {
                    HangCloth(new Bay(theta, 0f), 0f, L.PodiumHeight + L.BalustradeHeight - 0.18f, -0.26f, 0.95f, 2.35f, 4, Madder);
                }
            }
        }
    }
}
