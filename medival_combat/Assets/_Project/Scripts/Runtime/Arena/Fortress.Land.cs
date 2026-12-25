using System.Collections.Generic;
using MedievalCombat.Combat;
using UnityEngine;
using L = MedievalCombat.Arena.FortressLayout;

namespace MedievalCombat.Arena
{
    /// <summary>The land the fortress stands on: what covers it, the spruce woods on the hills, boulders and a wayside shrine.</summary>
    public sealed partial class Fortress
    {
        private const float WoodsCell = 42f, TreeSpacing = 7f;
        private static readonly Vector3 Shrine = new Vector3(66f, 0f, 58f);

        protected override Color Cover(float x, float z, float y, out float grass)
        {
            float gap = L.WayGap(x, z), out0 = L.WallGap(x, z), rough = Noise(x, z, 5.3f), fine = Noise(x + 60f, z, 1.7f);
            bool inside = out0 < 0f;
            float nearest = float.PositiveInfinity, beds = float.PositiveInfinity;
            foreach (Footprint f in _footprints)
            {
                float d = f.Gap(x, z);
                if (f.Soil)
                {
                    beds = Mathf.Min(beds, d);
                }
                else
                {
                    nearest = Mathf.Min(nearest, d);
                }
            }

            float bare = 1f - Step(-0.9f, 1.6f, gap);
            float worn = inside ? 0.42f + 0.5f * Step(0.35f, 0.75f, rough) : 0.12f * rough;
            worn = Mathf.Max(worn, 0.75f * (1f - Step(0.1f, 1.8f, nearest)));
            float ditch = Step(L.DitchFrom - 0.4f, L.DitchFrom + 1.6f, out0) * (1f - Step(L.DitchTo - 1.4f, L.DitchTo + 0.8f, out0));
            float bank = Step(L.DitchTo - 0.6f, L.DitchTo + 0.6f, out0) * (1f - Step(13.6f, 17f, out0));
            bare = Mathf.Clamp01(Mathf.Max(Mathf.Max(bare, worn), Mathf.Max(ditch * (0.72f + 0.3f * rough), bank * (0.35f + 0.6f * fine))));
            float soil = Mathf.Max(1f - Step(-0.1f, 0.25f, beds), 0.75f * ditch * Step(0.4f, 0.8f, fine));
            float puddles = 0.6f * Step(0.68f, 0.9f, Noise(x, z + 90f, 2.6f)) * (1f - Step(-1.6f, 0.4f, gap));
            float mud = Mathf.Max(Step(-L.DitchDepth * 0.55f, -L.DitchDepth * 0.92f, y), inside || out0 < 30f ? puddles : 0f);

            float lush = (0.42f + 0.75f * rough + 0.25f * (fine - 0.5f)) * (inside ? 0.5f : 0.85f);
            lush = Mathf.Max(lush, 0.7f * (1f - Step(0.05f, 0.6f, nearest)) * (0.4f + rough));
            if (inside)
            {
                // Tufts at the foot of the wall, hardly any where people walk.
                lush *= Mathf.Lerp(1f, 0.25f, Step(0.35f, 0.7f, rough * 0.6f + fine * 0.4f)) * Mathf.Lerp(1.4f, 0.75f, Step(-4f, -9f, out0));
            }

            grass = lush * Step(0.1f, 1.9f + 1.4f * fine, gap) * Step(-0.15f, 0.02f, nearest) * (1f - 0.8f * ditch) * (1f - 0.55f * bank) * (1f - mud);
            grass = Mathf.Lerp(grass, 0.1f * fine, soil);
            float dry = 0.34f + 0.55f * (Noise(x, z, 27f) - 0.5f) + 0.22f * (1f - Step(0.5f, 4f, gap));
            return new Color(bare, Mathf.Clamp01(soil), Mathf.Clamp01(mud), Mathf.Clamp01(dry));
        }

        private void BuildWoods()
        {
            Material bark = MaterialFor(Part.Bark);
            if (kit.boughs != null && bark != null)
            {
                BuildSpruces(bark);
            }

            if (GrowTrees())
            {
                foreach ((float x, float z, float scale, TownTreeMesh.Kind kind) in new[]
                {
                    (-24.5f, 5.4f, 0.72f, TownTreeMesh.Kind.Oak), (-4f, -31.4f, 0.6f, TownTreeMesh.Kind.Oak),
                    (-58f, -46f, 1.05f, TownTreeMesh.Kind.Oak), (-14f, -66f, 0.95f, TownTreeMesh.Kind.TallOak), (30f, -62f, 1.1f, TownTreeMesh.Kind.Oak), (78f, -30f, 1f, TownTreeMesh.Kind.Oak),
                })
                {
                    PlacePlant(new Vector3(x, Ground(x, z), z), scale, kind, true);
                }

                for (int i = 0; i < 120; i++)
                {
                    float x = Next(-120f, 130f), z = Next(-120f, 130f), out0 = L.WallGap(x, z);
                    if (out0 > 17f && L.WayGap(x, z) > 2f && L.LaneGap(x, z) > 1.5f)
                    {
                        PlacePlant(new Vector3(x, Ground(x, z) - 0.05f, z), Next(0.7f, 1.4f), TownTreeMesh.Kind.Bush, false);
                    }
                }
            }

            for (int i = 0; i < 420; i++)
            {
                float x = Next(-170f, 180f), z = Next(-150f, 180f), out0 = L.WallGap(x, z);
                bool ditch = out0 > L.DitchFrom && out0 < L.DitchTo;
                if ((out0 < 18f && !ditch) || L.WayGap(x, z) < 2.6f || L.LaneGap(x, z) < 1.5f || Next(0f, 1f) > (ditch ? 1f : 0.35f + 0.8f * Noise(x, z, 30f)))
                {
                    continue;
                }

                float size = ditch ? Next(0.14f, 0.45f) : Next(0f, 1f) > 0.8f ? Next(1.4f, 3f) : Next(0.4f, 1.1f);
                At(new Vector3(x, Ground(x, z) + size * 0.2f, z), Quaternion.Euler(0f, Next(0f, 360f), 0f));
                var shape = new Vector3(size * Next(0.8f, 1.3f), size * Next(0.55f, 0.95f), size * Next(0.7f, 1.1f));
                float kind = Next(0f, 500f);
                Fine(Part.Rock).Stone(Vector3.zero, shape, kind, Tone(0.95f, 0.15f), size > 1.2f ? 9 : 6);
                if (size > 0.6f)
                {
                    var solid = new TownMesh { Place = _place }; // the same stone, coarser
                    solid.Stone(Vector3.zero, shape, kind, default, 5);
                    solid.CopyTo(_colStone);
                }
            }

            BuildShrine();
            AtTown();
        }

        private void BuildSpruces(Material bark)
        {
            var groves = new Dictionary<(int x, int z), SpruceGrove>();
            float edge = L.TerrainHalfSize - 6f;
            for (float gz = -edge; gz < edge; gz += TreeSpacing)
            {
                for (float gx = -edge; gx < edge; gx += TreeSpacing)
                {
                    float x = gx + Next(-0.45f, 0.45f) * TreeSpacing, z = gz + Next(-0.45f, 0.45f) * TreeSpacing, dice = Next(0f, 1f), tall = Next(0.7f, 1.2f);
                    float out0 = L.WallGap(x, z), glade = Noise(x + 90f, z, 26f);
                    // Cleared for a bowshot round the walls, open to the south, thick in the north.
                    float clear = 27f + 14f * Mathf.Clamp01((-z - 20f) / 60f);
                    float chance = Step(clear, clear + 34f, out0) * Mathf.InverseLerp(0.16f, 0.5f, glade + 0.16f * Mathf.Clamp01(z / 60f)) + (out0 > 20f ? 0.03f : 0f);
                    if (dice > chance || L.WayGap(x, z) < 4f || L.LaneGap(x, z) < 1.5f || Sq(x - Shrine.x) + Sq(z - Shrine.z) < 60f)
                    {
                        continue;
                    }

                    (int, int) key = (Mathf.FloorToInt(x / WoodsCell), Mathf.FloorToInt(z / WoodsCell));
                    if (!groves.TryGetValue(key, out SpruceGrove grove))
                    {
                        // The vegetation shader reads tint, how much light gets there, and how far it sways.
                        groves[key] = grove = new SpruceGrove(Next, () => Tone(0.85f, 0.1f), (shade, sway) =>
                            new Color32((byte)Mathf.Clamp(shade * 128f, 0f, 255f), (byte)Mathf.Clamp(120f + 110f * shade, 0f, 255f), 0, (byte)(sway * 255f)));
                    }

                    float height = 13.5f * tall, y = Ground(x, z);
                    grove.Add(new Vector3(x, y - 0.25f, z), height, Next(0f, 360f));
                    if (x * x + z * z < Sq(L.WalkRadius + 4f))
                    {
                        _colWood.Cylinder(new Vector3(x, y - 0.3f, z), Vector3.up, height * 0.018f + 0.08f, height * 0.015f + 0.06f, 5f, 6);
                    }
                }
            }

            Transform root = Group("Woods");
            foreach (KeyValuePair<(int x, int z), SpruceGrove> pair in groves)
            {
                var go = new GameObject($"Grove {pair.Key.x},{pair.Key.z}") { hideFlags = HideFlags.DontSave };
                go.transform.SetParent(root, false);
                Renderer Show(string name, TownMesh from, Material material)
                {
                    Mesh mesh = from.ToMesh(name);
                    _ownedMeshes.Add(mesh);
                    return Plant(name, mesh, material, go.transform, true);
                }

                Renderer near = Show("Near", pair.Value.Near, kit.boughs), trunks = Show("Trunks", pair.Value.Trunks, bark), far = Show("Far", pair.Value.Far, kit.boughs);
                var lod = go.AddComponent<LODGroup>();
                lod.SetLODs(new[] { new LOD(0.42f, new[] { near, trunks }), new LOD(0.001f, new[] { far }) });
                lod.RecalculateBounds();
            }
        }

        /// <summary>A small open chapel on the hill, for those who leave and those who come back.</summary>
        private void BuildShrine()
        {
            Vector3 at = Shrine;
            at.y = Ground(at.x, at.z);
            At(at, Quaternion.Euler(0f, 48f, 0f));
            Fine(Part.StoneWall).Box(new Vector3(-1.9f, -1.6f, -1.6f), new Vector3(1.9f, 0.25f, 1.6f), Tone(0.95f));
            Solid(_colStone, new Vector3(-1.9f, -1.6f, -1.6f), new Vector3(1.9f, 0.25f, 1.6f));
            foreach (float x in new[] { -1.5f, 1.5f })
            {
                Fine(Part.StoneWall).Box(new Vector3(x - 0.25f, 0.25f, -1.3f), new Vector3(x + 0.25f, 2.4f, 1.3f), Tone(1f));
                Solid(_colStone, new Vector3(x - 0.25f, 0.25f, -1.3f), new Vector3(x + 0.25f, 2.4f, 1.3f));
                RoofTruss(x, 2.4f, 1.3f, 1.4f);
            }

            Fine(Part.StoneWall).Box(new Vector3(-1.3f, 0.25f, 0.9f), new Vector3(1.3f, 2.4f, 1.3f), Tone(0.8f));
            Solid(_colStone, new Vector3(-1.3f, 0.25f, 0.6f), new Vector3(1.3f, 2.4f, 1.3f));
            Fine(Part.StoneWall).Box(new Vector3(-0.7f, 0.25f, 0.35f), new Vector3(0.7f, 1.1f, 0.9f), Tone(1.15f));
            Beam(new Vector3(0f, 1.1f, 0.75f), new Vector3(0f, 2.1f, 0.75f), 0.12f, 0.1f, Vector3.forward, Tone(1.1f));
            Beam(new Vector3(-0.32f, 1.76f, 0.75f), new Vector3(0.32f, 1.76f, 0.75f), 0.12f, 0.1f, Vector3.forward, Tone(1.1f));
            GableRoof(Part.RoofTileDark, new Vector3(0f, 2.4f, 0f), Vector3.right, 3.5f, 2.6f, 1.4f, 0.4f, 0.35f);
        }
    }
}
