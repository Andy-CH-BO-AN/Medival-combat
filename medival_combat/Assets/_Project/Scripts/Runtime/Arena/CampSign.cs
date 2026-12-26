using UnityEngine;

namespace MedievalCombat.Arena
{
    /// <summary>
    /// The sign outside the gate where the road to the bandits' camp begins (<see cref="CampSite.Sign"/>): a skull
    /// over crossed bones, daubed on old boards, and under it an arrow the way to go. In its own space whoever
    /// comes out of the gate looks at it along +Z, and the arrow points to his left, -X.
    /// </summary>
    internal static class CampSign
    {
        private const float Face = -0.075f, Coat = 0.006f, Middle = 2.05f;
        private static readonly Color Bone = new Color(1.25f, 1.2f, 1.02f), Pitch = new Color(0.07f, 0.06f, 0.06f), Blood = new Color(0.62f, 0.07f, 0.05f);

        public static void Build(CampTools t)
        {
            TownMesh round = t.Mesh(CampStuff.Round);
            round.Log(new Vector3(0f, -0.4f, 0f), new Vector3(0.05f, 2.95f, 0.02f), 0.085f, 0.07f, 8, t.Dye(Color.white * 0.8f, 0.2f), 0f, 0.2f);
            t.Solid(new Vector3(-0.12f, 0f, -0.12f), new Vector3(0.12f, 2.8f, 0.12f), false);

            // Four boards that never matched, on two battens.
            float[] left = { -0.74f, -0.7f, -0.78f, -0.69f }, right = { 0.7f, 0.77f, 0.71f, 0.75f };
            for (int i = 0; i < left.Length; i++)
            {
                float y = Middle - 0.56f + i * 0.28f, tilt = t.Next(-0.012f, 0.012f);
                t.Mesh(CampStuff.Planks).Beam(new Vector3(left[i], y + 0.135f - tilt, Face + 0.02f), new Vector3(right[i], y + 0.135f + tilt, Face + 0.02f), 0.268f, 0.04f, Vector3.forward,
                    t.Dye(Color.white * t.Next(0.5f, 0.68f), 0f), i * 1.3f);
            }

            foreach (float x in new[] { -0.45f, 0.48f })
            {
                t.Mesh(CampStuff.Planks).Beam(new Vector3(x, Middle - 0.5f, Face + 0.06f), new Vector3(x, Middle + 0.52f, Face + 0.06f), 0.1f, 0.04f, Vector3.forward, t.Dye(Color.white * 0.45f, 0f), x);
            }

            Arrow(t);
            if (t.Snow)
            {
                t.Mesh(CampStuff.Snow).Box(new Vector3(-0.67f, Middle + 0.55f, Face - 0.02f), new Vector3(0.73f, Middle + 0.6f, Face + 0.07f), t.Dye(Color.white, 1f));
            }

            TownMesh paint = t.Mesh(CampStuff.Canvas);
            Color32 bone = t.Dye(Bone, 0f), pitch = t.Dye(Pitch, 0f), blood = t.Dye(Blood, 0f);
            foreach (float s in new[] { -1f, 1f })
            {
                Vector2 from = new Vector2(-0.5f * s, Middle - 0.44f), to = new Vector2(0.5f * s, Middle - 0.02f);
                Stroke(paint, from, to, 0.085f, s > 0f ? 1 : 2, blood);
                Vector2 along = (to - from).normalized, aside = new Vector2(-along.y, along.x) * 0.05f;
                foreach ((Vector2 end, float way) in new[] { (from, -1f), (to, 1f) })
                {
                    Spot(paint, end + along * (0.02f * way) + aside, 0.065f, 0.06f, s > 0f ? 1 : 2, blood);
                    Spot(paint, end + along * (0.02f * way) - aside, 0.065f, 0.06f, s > 0f ? 1 : 2, blood);
                }
            }

            Spot(paint, new Vector2(0f, Middle + 0.19f), 0.29f, 0.27f, 3, bone);
            Stroke(paint, new Vector2(0f, Middle + 0.05f), new Vector2(0f, Middle - 0.2f), 0.33f, 4, bone);
            foreach (float s in new[] { -1f, 1f })
            {
                Spot(paint, new Vector2(s * 0.115f, Middle + 0.13f), 0.082f, 0.092f, 5, pitch);
                Stroke(paint, new Vector2(s * 0.05f, Middle - 0.1f), new Vector2(s * 0.055f, Middle - 0.21f), 0.016f, 5, pitch);
            }

            Stroke(paint, new Vector2(0f, Middle - 0.1f), new Vector2(0f, Middle - 0.21f), 0.016f, 5, pitch);
            Fan(paint, new[] { new Vector2(0f, Middle + 0.04f), new Vector2(0.045f, Middle - 0.045f), new Vector2(-0.045f, Middle - 0.045f) }, 5, pitch);
            foreach ((float x, float y, float far) in new[] { (-0.38f, -0.4f, 0.13f), (0.43f, -0.05f, 0.2f), (0.3f, -0.36f, 0.12f) })
            {
                Stroke(paint, new Vector2(x, Middle + y), new Vector2(x + 0.004f, Middle + y - far), 0.02f, 1, blood); // it ran before it was dry
            }
        }

        /// <summary>A pointed board under the other, with a red arrow on it.</summary>
        private static void Arrow(CampTools t)
        {
            TownMesh wood = t.Mesh(CampStuff.Planks);
            const float y = 1.18f, half = 0.14f, tip = -0.88f, neck = -0.68f, end = 0.6f, back = Face + 0.04f;
            Vector2[] shape = { new Vector2(tip, y), new Vector2(neck, y + half), new Vector2(end, y + half), new Vector2(end, y - half), new Vector2(neck, y - half) };
            Color32 color = t.Dye(Color.white * 0.62f, 0f);
            Fan(wood, shape, 0, color);
            for (int i = 0; i < shape.Length; i++)
            {
                Vector2 a = shape[i], b = shape[(i + 1) % shape.Length];
                wood.Quad(new Vector3(a.x, a.y, back), new Vector3(b.x, b.y, back), new Vector3(b.x, b.y, Face), new Vector3(a.x, a.y, Face), color);
            }

            int first = wood.VertexCount;
            foreach (Vector2 p in shape)
            {
                wood.Vertex(new Vector3(p.x, p.y, back), Vector3.forward, p, color);
            }

            for (int i = 2; i < shape.Length; i++)
            {
                wood.Triangle(first, first + i, first + i - 1);
            }

            TownMesh paint = t.Mesh(CampStuff.Canvas);
            Color32 red = t.Dye(Blood, 0f);
            Stroke(paint, new Vector2(0.46f, y), new Vector2(-0.56f, y), 0.07f, 1, red);
            Fan(paint, new[] { new Vector2(-0.78f, y), new Vector2(-0.52f, y + 0.1f), new Vector2(-0.52f, y - 0.1f) }, 1, red);
        }

        private static void Stroke(TownMesh mesh, Vector2 from, Vector2 to, float width, int coat, Color32 color)
        {
            Vector2 along = (to - from).normalized, aside = new Vector2(-along.y, along.x) * (width * 0.5f);
            Fan(mesh, new[] { from - aside, from + aside, to + aside, to - aside }, coat, color);
        }

        private static void Spot(TownMesh mesh, Vector2 middle, float wide, float high, int coat, Color32 color)
        {
            var rim = new Vector2[16];
            for (int i = 0; i < rim.Length; i++)
            {
                float a = -i * Mathf.PI * 2f / rim.Length;
                rim[i] = middle + new Vector2(Mathf.Cos(a) * wide, Mathf.Sin(a) * high);
            }

            Fan(mesh, rim, coat, color);
        }

        /// <summary>A flat patch on the front, its rim clockwise as one sees it; a higher coat covers a lower one.</summary>
        private static void Fan(TownMesh mesh, Vector2[] rim, int coat, Color32 color)
        {
            int first = mesh.VertexCount;
            foreach (Vector2 p in rim)
            {
                mesh.Vertex(new Vector3(p.x, p.y, Face - Coat * coat), Vector3.back, p, color);
            }

            for (int i = 2; i < rim.Length; i++)
            {
                mesh.Triangle(first, first + i - 1, first + i);
            }
        }
    }
}
