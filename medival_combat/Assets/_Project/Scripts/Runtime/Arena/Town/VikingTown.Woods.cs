using System.Collections.Generic;
using MedievalCombat.Combat;
using UnityEngine;
using UnityEngine.Rendering;
using L = MedievalCombat.Arena.TownLayout;
using Random = System.Random;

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
                bool cleared = Camp.IsClear(x, z); // the chances are drawn all the same: every other stone lies where it always did
                (cleared ? new TownMesh() : Mesh(Part.Rock)).Stone(Vector3.zero, shape, kind, Tone(0.85f, 0.15f), size > 1f ? 8 : 5);
                if (size > 0.5f && !cleared)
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

        private void BuildWoods()
        {
            TreeCount = 0;
            var groves = new Dictionary<(int, int), SpruceGrove>();
            SpruceGrove felled = NewGrove();
            const float old = 256f, seen = 45f, hinted = 75f;
            for (float gz = -old + 5f; gz < old - 5f; gz += TreeSpacing)
            {
                for (float gx = -old + 5f; gx < old - 5f; gx += TreeSpacing)
                {
                    Stand(gx, gz, 1f);
                }
            }

            // Beyond, only as far as one sees from where the bandits live, and with chances of their own.
            Random common = _random;
            _random = new Random(seed + 47);
            for (float gz = -20f; gz < L.HalfSize - 5f; gz += TreeSpacing)
            {
                for (float gx = -L.HalfSize + 5f; gx < 0f; gx += TreeSpacing)
                {
                    float off = Vector2.Distance(L.Woods, new Vector2(gx, gz)) - L.WoodsRadius;
                    if ((gx < -old + 5f || gz > old - 5f) && off < hinted)
                    {
                        Stand(gx, gz, off < seen ? 1f : 0.4f);
                    }
                }
            }

            _random = common;

            void Stand(float gx, float gz, float share)
            {
                float x = gx + Next(-0.45f, 0.45f) * TreeSpacing, z = gz + Next(-0.45f, 0.45f) * TreeSpacing, dice = Next(0f, 1f), tall = Next(0.7f, 1.2f);
                float wild = L.Wild(x, z), glade = L.Noise(x, z, 24f, 90f);
                // Dense in the hills, a few old trees among the houses.
                float chance = wild > 0.06f ? Mathf.Clamp01(0.25f + wild * 1.4f) * Mathf.InverseLerp(0.2f, 0.5f, glade) * share : 0.075f;
                if (dice > chance || L.Inland(x, z) < 8f || !L.Free(x, z, 3.2f) || L.ToPalisade(x, z) < 3.5f)
                {
                    return;
                }

                (int, int) key = (Mathf.FloorToInt(x / WoodsCell), Mathf.FloorToInt(z / WoodsCell));
                if (!groves.TryGetValue(key, out SpruceGrove grove))
                {
                    grove = NewGrove();
                    groves[key] = grove;
                }

                float height = (wild > 0.06f ? 13.5f : 9.5f) * tall;
                if (Camp.IsClear(x, z, 3f))
                {
                    felled.Add(Vector3.zero, height, Next(0f, 360f)); // for the chances it takes: every other tree stays as it was
                    return;
                }

                grove.Add(new Vector3(x, L.Height(x, z) - 0.25f, z), height, Next(0f, 360f));
                if (L.Walkable(x, z) > -2f)
                {
                    _place = Matrix4x4.Translate(new Vector3(x, L.Height(x, z) - 0.3f, z));
                    Solid().Log(Vector3.zero, Vector3.up * 5f, height * 0.017f, height * 0.013f, 6, Plain);
                }

                TreeCount++;
            }

            Transform root = Child("Woods").transform;
            foreach (KeyValuePair<(int x, int z), SpruceGrove> pair in groves)
            {
                ShowGrove($"Grove {pair.Key.x},{pair.Key.z}", pair.Value, root);
            }
        }

        private SpruceGrove NewGrove() =>
            new SpruceGrove(Next, () => Tone(0.8f, 0.1f, 0.3f), (shade, sway) => TownMesh.Paint(new Color(shade, shade, shade), sway));

        private void ShowGrove(string name, SpruceGrove grove, Transform root)
        {
            GameObject go = Child(name, root);
            Mesh near = Keep(grove.Near.ToMesh("Near")), far = Keep(grove.Far.ToMesh("Far")), trunks = Keep(grove.Trunks.ToMesh("Trunks"));
            Renderer nearShown = Show("Near", near, MaterialFor(Part.Branches), go.transform);
            Renderer trunksShown = Show("Trunks", trunks, MaterialFor(Part.Bark), go.transform);
            Renderer farShown = Show("Far", far, MaterialFor(Part.Branches), go.transform);
            var lod = go.AddComponent<LODGroup>();
            lod.SetLODs(new[] { new LOD(0.42f, new[] { nearShown, trunksShown }), new LOD(0.001f, new[] { farShown }) });
            lod.RecalculateBounds();
            TriangleCount += grove.Near.TriangleCount;
        }
    }
}
