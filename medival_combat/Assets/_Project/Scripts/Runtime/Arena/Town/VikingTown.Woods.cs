using System.Collections.Generic;
using MedievalCombat.Combat;
using UnityEngine;
using UnityEngine.Rendering;
using L = MedievalCombat.Arena.TownLayout;

namespace MedievalCombat.Arena
{
    /// <summary>Boulders, and spruces under snow, in chunks that turn simpler with distance.</summary>
    public sealed partial class VikingTown
    {
        private const float WoodsCell = 42f;
        private const float TreeSpacing = 6.6f;

        public int TreeCount { get; private set; }

        private void BuildRocks()
        {
            for (int i = 0; i < 1500; i++)
            {
                float x = Next(-150f, 225f), z = Next(-110f, 150f), inland = L.Inland(x, z), wild = L.Wild(x, z);
                bool shore = inland > -5f && inland < 7f;
                if ((!shore || Next(0f, 1f) > 0.22f) && (wild < 0.35f || Next(0f, 1f) > 0.2f) || inland < -5f || !L.Free(x, z, 2.5f) || OnPier(x, z))
                {
                    continue;
                }

                float size = shore && wild < 0.3f ? Next(0.25f, 0.9f) : Next(0.7f, 2.6f);
                At(x, z, Next(0f, 360f), size * 0.25f);
                var shape = new Vector3(size * Next(0.8f, 1.3f), size * Next(0.55f, 0.9f), size * Next(0.7f, 1.1f));
                float kind = Next(0f, 500f);
                Mesh(Part.Rock).Stone(Vector3.zero, shape, kind, Tone(0.85f, 0.15f), size > 1f ? 8 : 5);
                if (size > 0.5f)
                {
                    Solid(SurfaceKind.Stone).Stone(Vector3.zero, shape * 0.95f, kind, Plain, 4);
                }
            }
        }

        private static bool OnPier(float x, float z)
        {
            foreach (L.Pier pier in L.Piers)
            {
                Vector2 way = pier.To - pier.From, to = new Vector2(x, z) - pier.From;
                float t = Mathf.Clamp01(Vector2.Dot(to, way) / way.sqrMagnitude);
                if ((to - way * t).magnitude < pier.Half + 1.6f)
                {
                    return true;
                }
            }

            return false;
        }

        private sealed class Grove
        {
            public readonly TownMesh Near = new TownMesh();
            public readonly TownMesh Far = new TownMesh();
            public readonly TownMesh Trunks = new TownMesh();
        }

        private void BuildWoods()
        {
            TreeCount = 0;
            var groves = new Dictionary<(int, int), Grove>();
            for (float gz = -L.HalfSize + 5f; gz < L.HalfSize - 5f; gz += TreeSpacing)
            {
                for (float gx = -L.HalfSize + 5f; gx < L.HalfSize - 5f; gx += TreeSpacing)
                {
                    float x = gx + Next(-0.45f, 0.45f) * TreeSpacing, z = gz + Next(-0.45f, 0.45f) * TreeSpacing, dice = Next(0f, 1f), tall = Next(0.7f, 1.2f);
                    float wild = L.Wild(x, z), glade = L.Noise(x, z, 24f, 90f);
                    // Dense in the hills, a few old trees among the houses.
                    float chance = wild > 0.06f ? Mathf.Clamp01(0.25f + wild * 1.4f) * Mathf.InverseLerp(0.2f, 0.5f, glade) : 0.075f;
                    if (dice > chance || L.Inland(x, z) < 8f || !L.Free(x, z, 3.2f) || L.ToPalisade(x, z) < 3.5f)
                    {
                        continue;
                    }

                    (int, int) key = (Mathf.FloorToInt(x / WoodsCell), Mathf.FloorToInt(z / WoodsCell));
                    if (!groves.TryGetValue(key, out Grove grove))
                    {
                        grove = new Grove();
                        groves[key] = grove;
                    }

                    float height = (wild > 0.06f ? 13.5f : 9.5f) * tall;
                    Spruce(grove, new Vector3(x, L.Height(x, z) - 0.25f, z), height, Next(0f, 360f));
                    if (L.Walkable(x, z) > -2f)
                    {
                        _place = Matrix4x4.Translate(new Vector3(x, L.Height(x, z) - 0.3f, z));
                        Solid().Log(Vector3.zero, Vector3.up * 5f, height * 0.017f, height * 0.013f, 6, Plain);
                    }

                    TreeCount++;
                }
            }

            Transform root = Child("Woods").transform;
            foreach (KeyValuePair<(int x, int z), Grove> pair in groves)
            {
                GameObject go = Child($"Grove {pair.Key.x},{pair.Key.z}", root);
                Mesh near = Keep(pair.Value.Near.ToMesh("Near")), far = Keep(pair.Value.Far.ToMesh("Far")), trunks = Keep(pair.Value.Trunks.ToMesh("Trunks"));
                Renderer nearShown = Show("Near", near, MaterialFor(Part.Branches), go.transform);
                Renderer trunksShown = Show("Trunks", trunks, MaterialFor(Part.Bark), go.transform);
                Renderer farShown = Show("Far", far, MaterialFor(Part.Branches), go.transform);
                var lod = go.AddComponent<LODGroup>();
                lod.SetLODs(new[] { new LOD(0.42f, new[] { nearShown, trunksShown }), new LOD(0.001f, new[] { farShown }) });
                lod.RecalculateBounds();
                TriangleCount += pair.Value.Near.TriangleCount;
            }
        }

        private void Spruce(Grove grove, Vector3 foot, float height, float yaw)
        {
            Matrix4x4 place = Matrix4x4.TRS(foot, Quaternion.Euler(Next(-2f, 2f), yaw, Next(-2f, 2f)), Vector3.one);
            grove.Near.Place = place;
            grove.Far.Place = place;
            grove.Trunks.Place = place;
            grove.Trunks.Log(Vector3.zero, Vector3.up * (height * 0.93f), height * 0.017f, height * 0.003f, 7, Tone(0.8f, 0.1f, 0.3f), Next(0f, 5f));
            float green = Next(0.8f, 1.15f), start = height * Next(0.05f, 0.1f), reach = height * Next(0.22f, 0.27f);

            int levels = Mathf.RoundToInt(height * 1.7f);
            float turn = 0f;
            for (int i = 0; i < levels; i++)
            {
                float t = (float)i / levels, y = Mathf.Lerp(start, height * 0.96f, Mathf.Pow(t, 0.92f));
                float length = reach * Mathf.Pow(1f - t, 0.8f) * Next(0.88f, 1.12f) + 0.35f;
                int around = t < 0.45f ? 7 : t < 0.8f ? 5 : 4;
                turn += 137f;
                for (int k = 0; k < around; k++)
                {
                    float a = turn + k * 360f / around + Next(-14f, 14f), size = length * Next(0.82f, 1.1f), shade = green * Mathf.Lerp(0.72f, 1.1f, t) * Next(0.88f, 1.1f);
                    Branch(grove.Near, y + Next(-0.12f, 0.12f), a, size, size * 0.78f, t, shade);
                }
            }

            int few = Mathf.RoundToInt(height * 0.62f);
            for (int i = 0; i < few; i++)
            {
                float t = (float)i / few, length = reach * Mathf.Pow(1f - t, 0.8f) * 1.08f + 0.5f;
                for (int k = 0; k < 4; k++)
                {
                    Branch(grove.Far, Mathf.Lerp(start, height * 0.94f, t), i * 137f + k * 90f, length, length * 1.15f, t, green * Mathf.Lerp(0.74f, 1.05f, t));
                }
            }

            foreach (TownMesh mesh in new[] { grove.Near, grove.Far })
            {
                foreach (float a in new[] { 0f, 90f })
                {
                    Vector3 side = Quaternion.Euler(0f, a, 0f) * Vector3.right * (height * 0.035f);
                    Color32 c = Leaf(green, 0.5f);
                    int v = mesh.Vertex(Vector3.up * (height * 0.87f) - side, Vector3.up, new Vector2(0f, 0f), c);
                    mesh.Vertex(Vector3.up * (height * 0.87f) + side, Vector3.up, new Vector2(1f, 0f), c);
                    mesh.Vertex(Vector3.up * (height * 1.03f) + side, Vector3.up, new Vector2(1f, 1f), c);
                    mesh.Vertex(Vector3.up * (height * 1.03f) - side, Vector3.up, new Vector2(0f, 1f), c);
                    mesh.Triangle(v, v + 1, v + 2);
                    mesh.Triangle(v, v + 2, v + 3);
                }
            }
        }

        private static Color32 Leaf(float shade, float sway) => TownMesh.Paint(new Color(shade, shade, shade), sway);

        /// <summary>A bough: a card from the trunk outwards that hangs under its snow.</summary>
        private void Branch(TownMesh mesh, float y, float yaw, float length, float width, float t, float shade)
        {
            Quaternion turned = Quaternion.Euler(0f, yaw, 0f);
            Vector3 along = turned * Vector3.forward, side = turned * Quaternion.Euler(0f, 0f, Next(-40f, 40f)) * Vector3.right * (width * 0.5f);
            float drop = Mathf.Lerp(0.42f, -0.12f, t) * length;
            Vector3 p0 = Vector3.up * y, p1 = p0 + along * (length * 0.55f) + Vector3.down * (drop * 0.4f), p2 = p0 + along * length + Vector3.down * drop;
            // Lit as part of the whole crown rather than as a flat card.
            Vector3 n = (Vector3.up * 0.9f + along * 0.55f).normalized;
            int v = mesh.Vertex(p0 - side, n, new Vector2(0f, 0f), Leaf(shade * 0.65f, 0f));
            mesh.Vertex(p0 + side, n, new Vector2(1f, 0f), Leaf(shade * 0.65f, 0f));
            mesh.Vertex(p1 - side, n, new Vector2(0f, 0.55f), Leaf(shade, 0.35f));
            mesh.Vertex(p1 + side, n, new Vector2(1f, 0.55f), Leaf(shade, 0.35f));
            mesh.Vertex(p2 - side * 0.9f, n, new Vector2(0f, 1f), Leaf(shade * 1.08f, 1f));
            mesh.Vertex(p2 + side * 0.9f, n, new Vector2(1f, 1f), Leaf(shade * 1.08f, 1f));
            mesh.Triangle(v, v + 2, v + 3);
            mesh.Triangle(v, v + 3, v + 1);
            mesh.Triangle(v + 2, v + 4, v + 5);
            mesh.Triangle(v + 2, v + 5, v + 3);
        }
    }
}
