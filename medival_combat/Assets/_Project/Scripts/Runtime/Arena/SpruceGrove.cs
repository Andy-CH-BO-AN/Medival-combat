using System;
using UnityEngine;

namespace MedievalCombat.Arena
{
    /// <summary>Spruces that share their meshes: boughs and trunks from close by, and the few boughs that do from afar.</summary>
    internal sealed class SpruceGrove
    {
        public readonly TownMesh Near = new TownMesh();
        public readonly TownMesh Far = new TownMesh();
        public readonly TownMesh Trunks = new TownMesh();

        private readonly Func<float, float, float> _next;
        private readonly Func<Color32> _bark;
        private readonly Func<float, float, Color32> _leaf;

        /// <param name="next">A chance number between two.</param>
        /// <param name="leaf">The vertex colour of a bough so bright (1 is neutral) that sways so much, for its shader.</param>
        public SpruceGrove(Func<float, float, float> next, Func<Color32> bark, Func<float, float, Color32> leaf) =>
            (_next, _bark, _leaf) = (next, bark, leaf);

        public void Add(Vector3 foot, float height, float yaw)
        {
            Matrix4x4 place = Matrix4x4.TRS(foot, Quaternion.Euler(_next(-2f, 2f), yaw, _next(-2f, 2f)), Vector3.one);
            Near.Place = place;
            Far.Place = place;
            Trunks.Place = place;
            Trunks.Log(Vector3.zero, Vector3.up * (height * 0.93f), height * 0.017f, height * 0.003f, 7, _bark(), _next(0f, 5f));
            float green = _next(0.8f, 1.15f), start = height * _next(0.05f, 0.1f), reach = height * _next(0.22f, 0.27f);

            int levels = Mathf.RoundToInt(height * 1.7f);
            float turn = 0f;
            for (int i = 0; i < levels; i++)
            {
                float t = (float)i / levels, y = Mathf.Lerp(start, height * 0.96f, Mathf.Pow(t, 0.92f));
                float length = reach * Mathf.Pow(1f - t, 0.8f) * _next(0.88f, 1.12f) + 0.35f;
                int around = t < 0.45f ? 7 : t < 0.8f ? 5 : 4;
                turn += 137f;
                for (int k = 0; k < around; k++)
                {
                    float a = turn + k * 360f / around + _next(-14f, 14f), size = length * _next(0.82f, 1.1f), shade = green * Mathf.Lerp(0.72f, 1.1f, t) * _next(0.88f, 1.1f);
                    Branch(Near, y + _next(-0.12f, 0.12f), a, size, size * 0.78f, t, shade);
                }
            }

            int few = Mathf.RoundToInt(height * 0.62f);
            for (int i = 0; i < few; i++)
            {
                float t = (float)i / few, length = reach * Mathf.Pow(1f - t, 0.8f) * 1.08f + 0.5f;
                for (int k = 0; k < 4; k++)
                {
                    Branch(Far, Mathf.Lerp(start, height * 0.94f, t), i * 137f + k * 90f, length, length * 1.15f, t, green * Mathf.Lerp(0.74f, 1.05f, t));
                }
            }

            foreach (TownMesh mesh in new[] { Near, Far })
            {
                foreach (float a in new[] { 0f, 90f })
                {
                    Vector3 side = Quaternion.Euler(0f, a, 0f) * Vector3.right * (height * 0.035f);
                    Color32 c = _leaf(green, 0.5f);
                    int v = mesh.Vertex(Vector3.up * (height * 0.87f) - side, Vector3.up, new Vector2(0f, 0f), c);
                    mesh.Vertex(Vector3.up * (height * 0.87f) + side, Vector3.up, new Vector2(1f, 0f), c);
                    mesh.Vertex(Vector3.up * (height * 1.03f) + side, Vector3.up, new Vector2(1f, 1f), c);
                    mesh.Vertex(Vector3.up * (height * 1.03f) - side, Vector3.up, new Vector2(0f, 1f), c);
                    mesh.Triangle(v, v + 1, v + 2);
                    mesh.Triangle(v, v + 2, v + 3);
                }
            }
        }

        /// <summary>A bough: a card from the trunk outwards that hangs under its own weight.</summary>
        private void Branch(TownMesh mesh, float y, float yaw, float length, float width, float t, float shade)
        {
            Quaternion turned = Quaternion.Euler(0f, yaw, 0f);
            Vector3 along = turned * Vector3.forward, side = turned * Quaternion.Euler(0f, 0f, _next(-40f, 40f)) * Vector3.right * (width * 0.5f);
            float drop = Mathf.Lerp(0.42f, -0.12f, t) * length;
            Vector3 p0 = Vector3.up * y, p1 = p0 + along * (length * 0.55f) + Vector3.down * (drop * 0.4f), p2 = p0 + along * length + Vector3.down * drop;
            // Lit as part of the whole crown rather than as a flat card.
            Vector3 n = (Vector3.up * 0.9f + along * 0.55f).normalized;
            int v = mesh.Vertex(p0 - side, n, new Vector2(0f, 0f), _leaf(shade * 0.65f, 0f));
            mesh.Vertex(p0 + side, n, new Vector2(1f, 0f), _leaf(shade * 0.65f, 0f));
            mesh.Vertex(p1 - side, n, new Vector2(0f, 0.55f), _leaf(shade, 0.35f));
            mesh.Vertex(p1 + side, n, new Vector2(1f, 0.55f), _leaf(shade, 0.35f));
            mesh.Vertex(p2 - side * 0.9f, n, new Vector2(0f, 1f), _leaf(shade * 1.08f, 1f));
            mesh.Vertex(p2 + side * 0.9f, n, new Vector2(1f, 1f), _leaf(shade * 1.08f, 1f));
            mesh.Triangle(v, v + 2, v + 3);
            mesh.Triangle(v, v + 3, v + 1);
            mesh.Triangle(v + 2, v + 4, v + 5);
            mesh.Triangle(v + 2, v + 5, v + 3);
        }
    }
}
