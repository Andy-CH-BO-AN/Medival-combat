using System;
using System.Collections.Generic;
using System.Threading.Tasks;
using UnityEngine;
using UnityEngine.Rendering;
using L = MedievalCombat.Arena.MedievalTownLayout;

namespace MedievalCombat.Arena
{
    /// <summary>
    /// The land under the town: one mesh whose vertex colours say where it is trodden, dug or wet
    /// (TownGround.shader blends them), the river, and everything low that grows on it.
    /// </summary>
    public sealed partial class MedievalTown
    {
        /// <summary>As everywhere round the town; beyond that on to where one can see, and close by the bandits' camp and its brook.</summary>
        protected override float[] GroundLines(bool northwards)
        {
            const float fineFrom = -300f, fineTo = -165f, fine = 1.6f, coarse = 4f;
            var lines = new List<float>(EvenLines());
            if (northwards)
            {
                lines.RemoveAll(z => z < fineTo);
                while (lines[0] > fineFrom)
                {
                    lines.Insert(0, lines[0] - fine);
                }
            }

            for (float end = northwards ? -390f : -345f; lines[0] > end;)
            {
                lines.Insert(0, lines[0] - coarse);
            }

            while (!northwards && lines[lines.Count - 1] < 295f)
            {
                lines.Add(lines[lines.Count - 1] + coarse);
            }

            return lines.ToArray();
        }

        /// <summary>What covers the ground: r trodden, g dug, b wet, a dry; and how tall grass stands there.</summary>
        protected override Color Cover(float x, float z, float y, out float grass)
        {
            float gap = L.RoadGap(x, z), rough = L.Noise(x, z, 5.3f), fine = L.Noise(x + 60f, z, 1.7f);
            bool inside = L.InsideTown(x, z);
            float bare = 1f - Step(-0.9f, 1.5f, gap);
            float worn = inside ? 0.16f + 0.42f * Step(0.5f, 0.85f, rough) : 0.12f * rough;
            float camp = 1f - Step(CampSite.Radius - 3f, CampSite.Radius + 3f, Camp.Distance(x, z)), brook = camp > 0f || Camp.Distance(x, z) < 116f ? CampSite.StreamGap(Camp.Local(x, z)) : 90f;
            worn = Mathf.Max(worn, camp * (0.22f + 0.45f * Step(0.4f, 0.8f, rough)));
            float soil = 0f, nearest = float.PositiveInfinity, beds = float.PositiveInfinity;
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

            worn = Mathf.Max(worn, 0.62f * (1f - Step(0.1f, 1.6f, nearest)));
            float inField = -10f;
            bool sown = false;
            foreach (L.Field field in L.Fields)
            {
                float d = field.Inside(x, z);
                if (d > inField)
                {
                    (inField, sown) = (d, field.Crop != L.Crop.Fallow);
                }
            }

            soil = Mathf.Max(Step(-0.5f, 0.35f, inField), 1f - Step(-0.1f, 0.25f, beds));
            float bank = Step(-0.02f, -0.3f, y);
            float river = L.RiverDistance(x, z) - L.RiverHalfWidth - L.BankWidth;
            float mud = Mathf.Max(Step(-0.12f, -0.4f, y), 0.55f * Step(0.7f, 0.92f, L.Noise(x, z + 90f, 2.6f)) * (1f - Step(-1.6f, -0.2f, gap)));
            float shore = 1f - Step(0f, CampSite.StreamBank, brook);
            mud = Mathf.Max(mud, Mathf.Max(shore, camp > 0f ? 0.85f * Camp.Mire(x, z) : 0f));
            bare = Mathf.Max(Mathf.Max(bare, worn), Mathf.Max(bank, shore));

            float lush = 0.42f + 0.75f * rough + 0.25f * (fine - 0.5f);
            lush += 0.35f * (1f - Step(0f, 5f, river));                     // by the water
            lush *= inside ? 0.55f : 0.85f;                                 // trampled and grazed
            lush = Mathf.Max(lush, 0.75f * (1f - Step(0.05f, 0.55f, nearest)) * (0.4f + rough)); // nobody treads at a wall's foot
            lush *= 1f - 0.45f * camp;
            grass = lush * (1f - shore) * Step(0.1f, 1.9f + 1.4f * fine, gap) * (1f - Step(-0.03f, -0.16f, y)) * Step(-0.15f, 0.02f, nearest);
            if (inside)
            {
                grass *= 1f - 0.8f * Step(0.45f, 0.75f, rough * 0.7f + fine * 0.3f);
            }

            grass = Mathf.Lerp(grass, sown ? TownGrassMesh.FieldGrowth : 0.12f * fine, soil);
            float dry = 0.28f + 0.55f * (L.Noise(x, z, 27f) - 0.5f) + 0.2f * (1f - Step(0.5f, 4f, gap)) - 0.22f * (1f - Step(0f, 7f, river));
            return new Color(Mathf.Clamp01(bare), Mathf.Clamp01(soil), Mathf.Clamp01(mud), Mathf.Clamp01(dry));
        }

        // ------------------------------------------------------------------ water

        private void BuildRiver()
        {
            // The sheet runs on under the banks: the ground itself draws the shoreline.
            MeshBuilder water = Mesh(Part.Water);
            const int pieces = 253, across = 4;
            const float south = -389.25f, north = 180f, half = L.RiverHalfWidth + 4.8f;
            for (int i = 0; i < pieces; i++)
            {
                float z0 = Mathf.Lerp(south, north, i / (float)pieces), z1 = Mathf.Lerp(south, north, (i + 1f) / pieces);
                Vector3 Across(float z)
                {
                    Vector3 t = L.RiverTangent(z);
                    return new Vector3(-t.z, 0f, t.x).normalized;
                }

                Vector3 m0 = new Vector3(L.RiverCenterX(z0), L.WaterSurfaceY, z0), m1 = new Vector3(L.RiverCenterX(z1), L.WaterSurfaceY, z1), n0 = Across(z0), n1 = Across(z1);
                for (int s = 0; s < across; s++)
                {
                    float f0 = half * (-1f + 2f * s / across), f1 = half * (-1f + 2f * (s + 1) / across);
                    water.Quad(m0 + n0 * f0, m0 + n0 * f1, m1 + n1 * f1, m1 + n1 * f0, Vector3.up, Vector3.up, Vector3.up, Vector3.up, Vector3.up,
                        new Vector2(f0 + half, z0), new Vector2(f1 + half, z1));
                }
            }

            var reeds = new List<Vector3>();
            for (int i = 0; i < 260; i++)
            {
                float z = Next(-130f, 130f), side = _detail.Next(2) == 0 ? -1f : 1f, out0 = Next(1.2f, 4.6f);
                Vector3 t = L.RiverTangent(z), at = new Vector3(L.RiverCenterX(z), 0f, z) + new Vector3(-t.z, 0f, t.x) * (side * (L.RiverHalfWidth + out0));
                at.y = Ground(at.x, at.z);
                float built = Mathf.Min(Mathf.Abs(z - L.BridgeZ) - 5f, Mathf.Abs(z - L.WatermillPosition.z) - 8f);
                if (at.y > -0.85f && at.y < -0.12f && built > 0f && L.Noise(at.x, at.z, 11f) > 0.42f)
                {
                    reeds.Add(at + Vector3.down * 0.04f);
                }
                else if (i % 2 == 0 && built > -1f)
                {
                    // Stones washed out of the bank, half sunk.
                    float size = Next(0.16f, 0.62f);
                    Fine(Part.Rock).Stone(at + Vector3.up * (size * 0.12f), new Vector3(size * Next(0.8f, 1.3f), size * Next(0.45f, 0.75f), size * Next(0.8f, 1.3f)), Next(0f, 90f), Tone(1f, 0.18f));
                }
            }

            if (reedsMaterial != null && reeds.Count > 0)
            {
                Mesh mesh = TownGrassMesh.Reeds(reeds, seed);
                _ownedMeshes.Add(mesh);
                Plant("Reeds", mesh, reedsMaterial, _generated, true);
            }
        }

        private void BuildCrops()
        {
            Transform root = Group("Crops");
            for (int i = 0; i < L.Fields.Length; i++)
            {
                L.Field field = L.Fields[i];
                Quaternion turn = Quaternion.Euler(0f, field.Yaw, 0f);
                Vector3 at = new Vector3(field.Center.x, Ground(field.Center.x, field.Center.y), field.Center.y);
                Vector3 On(float x, float z, float up)
                {
                    Vector3 p = at + turn * new Vector3(x, 0f, z);
                    p.y = Ground(p.x, p.z) + up;
                    return p;
                }

                if (field.Crop != L.Crop.Wheat)
                {
                    // Ridge and furrow.
                    float half = field.Width * 0.5f - 0.2f;
                    for (float z = -field.Depth * 0.5f + 0.35f; z < field.Depth * 0.5f - 0.2f; z += 0.7f)
                    {
                        float row = z, wave = Next(0f, 90f);
                        Sheet(Fine(Part.DirtDark), Mathf.CeilToInt(half * 2f / 0.4f), 5, (u, v) =>
                        {
                            float x = Mathf.Lerp(-half, half, u), off = v * 2f - 1f;
                            float clod = L.Noise(x * 1.6f + wave, row + off * 0.3f, 0.36f) - 0.5f, bend = 0.09f * (L.Noise(x + wave, 3f, 2.4f) - 0.5f);
                            return On(x, row + bend + off * 0.37f, -0.05f + (1f - Mathf.Abs(off)) * (1f + 0.4f * Mathf.Abs(off)) * (0.1f + 0.12f * clod));
                        }, Tone(1f, 0.1f, 0.6f), Vector3.up);
                    }
                }

                Material near = field.Crop == L.Crop.Wheat ? wheatMaterial : cropMaterial, far = field.Crop == L.Crop.Wheat ? wheatTuftsMaterial : cropMaterial;
                if (field.Crop != L.Crop.Fallow && near != null && far != null)
                {
                    var go = new GameObject($"Crop_{field.Crop}") { hideFlags = HideFlags.DontSave };
                    go.transform.SetParent(root, false);
                    go.transform.SetPositionAndRotation(at, turn);
                    Mesh close = TownGrassMesh.Crop(field.Width, field.Depth, field.Crop == L.Crop.Green, true, i + 11);
                    Mesh distant = TownGrassMesh.Crop(field.Width, field.Depth, field.Crop == L.Crop.Green, false, i + 71);
                    _ownedMeshes.Add(close);
                    _ownedMeshes.Add(distant);
                    AttachLod(go, new[] { new Renderer[] { Plant("LOD0", close, near, go.transform) }, new Renderer[] { Plant("LOD1", distant, far, go.transform) } },
                        field.Width, 0f, 48f, 220f);
                }

                BuildFenceRun(On(-field.Width * 0.5f - 0.5f, -field.Depth * 0.5f - 0.5f, 0f), On(field.Width * 0.5f + 0.5f, -field.Depth * 0.5f - 0.5f, 0f));
                BuildFenceRun(On(field.Width * 0.5f + 0.5f, -field.Depth * 0.5f - 0.5f, 0f), On(field.Width * 0.5f + 0.5f, field.Depth * 0.5f + 0.5f, 0f));
            }
        }
    }
}
