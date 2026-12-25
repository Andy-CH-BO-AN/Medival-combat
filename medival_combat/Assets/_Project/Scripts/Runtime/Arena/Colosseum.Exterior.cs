using System.Collections.Generic;
using MedievalCombat.Combat;
using UnityEngine;
using UnityEngine.Rendering;
using L = MedievalCombat.Arena.ColosseumLayout;

namespace MedievalCombat.Arena
{
    /// <summary>
    /// Vaulted walk-through exit tunnels (vomitoria) piercing the podium and outer facade, plus the
    /// surrounding Roman exterior map: paved apron, triumphal avenue, gladiator camp, Roman market
    /// plaza with fountain, northern colonnade ruins, undulating Mediterranean terrain (TownGround),
    /// and textured branching trees &amp; cypresses (Vegetation).
    /// </summary>
    public sealed partial class Colosseum
    {
        private const int TerrainSteps = 96;
        private const float TerrainHalfSize = 240f;

        /// <summary>True when <paramref name="local"/> is inside one of the open vaulted exit tunnels.</summary>
        private bool IsInExitTunnel(Vector3 local)
        {
            if (!gatesOpen || local.y < -0.5f || local.y > L.TunnelVaultHeight + 0.5f)
            {
                return false;
            }

            foreach (float deg in L.ExitTunnelDegrees)
            {
                float rad = deg * Mathf.Deg2Rad;
                Vector3 origin = L.Point(rad, 0f);
                Vector3 n = L.Normal(rad), t = L.Tangent(rad);
                Vector3 rel = local - origin;
                float along = Vector3.Dot(rel, n);
                float across = Mathf.Abs(Vector3.Dot(rel, t));
                if (along >= -0.5f && along <= L.OuterD + 0.5f && across <= L.TunnelHalfWidth + 0.3f)
                {
                    return true;
                }
            }

            return false;
        }

        // ------------------------------------------------------------------ exit tunnels

        /// <summary>
        /// The open tunnels: a brick vault on stone ribs all the way under the stands, low under the terrace
        /// and higher under the seats. (Their mouths, and the doors that shut them for a duel, are with the
        /// gates and the outer wall.)
        /// </summary>
        private void BuildExitTunnels()
        {
            if (!gatesOpen)
            {
                return;
            }

            MeshBuilder trim = Mesh(Part.Trim), paving = Mesh(Part.Paving), brick = Mesh(Part.Brick), bronze = Mesh(Part.Bronze);
            const float splitD = 4.4f; // low under the terrace (2.45 m), taller under the seating (3.25 m)
            const float hw = L.TunnelHalfWidth;
            foreach (float deg in L.ExitTunnelDegrees)
            {
                var bay = new Bay(deg * Mathf.Deg2Rad, 0f);
                float outer = L.OuterD;
                ArchLine low = new Opening(deg, true).Arch, high = new ArchLine(hw * 2f, 0f, 1.95f, 1.3f);
                Portcullis(bay, low, 0.5f, low.Crown - 0.3f);

                // Floor (visual + collider): the stone runs out a little onto the sand and the apron.
                paving.Tint = Color.white * 0.6f;
                paving.NewPiece();
                Vector3 a = bay.At(-hw, 0.015f, -0.4f), b = bay.At(hw, 0.015f, -0.4f), c = bay.At(hw, 0.015f, outer + 0.4f), d = bay.At(-hw, 0.015f, outer + 0.4f);
                paving.Quad(a, b, c, d, Vector3.up);
                paving.Tint = Color.white;
                _collision.Quad(a, b, c, d, Vector3.up);

                // The vault, darkest in the middle, where no daylight reaches from either end.
                float Shade(float at) => 0.38f + 0.42f * Mathf.Exp(-Mathf.Min(at, outer - at) / 3.5f);
                void Vault(ArchLine arch, float from, float to)
                {
                    int pieces = Mathf.CeilToInt((to - from) / 2.2f);
                    for (int i = 0; i < pieces; i++)
                    {
                        float p = Mathf.Lerp(from, to, i / (float)pieces), q = Mathf.Lerp(from, to, (i + 1) / (float)pieces);
                        brick.Tint = Color.white * Shade((p + q) * 0.5f);
                        Passage(brick, bay, arch, p, q);
                    }
                }

                Vault(low, 0.12f, splitD);
                Vault(high, splitD, outer - 0.1f);
                TunnelCollision(bay, 0f, splitD, hw, L.TunnelPodiumHeight);
                TunnelCollision(bay, splitD, outer, hw, L.TunnelVaultHeight);

                // The step up between the two vaults.
                brick.Tint = Color.white * Shade(splitD);
                brick.NewPiece();
                for (int i = 0; i < 10; i++)
                {
                    Vector2 l0 = low.Head(i / 10f), l1 = low.Head((i + 1) / 10f), h0 = high.Head(i / 10f), h1 = high.Head((i + 1) / 10f);
                    brick.Quad(bay.At(l0.x, l0.y, splitD), bay.At(l1.x, l1.y, splitD), bay.At(h1.x, h1.y, splitD), bay.At(h0.x, h0.y, splitD), bay.Out);
                }

                brick.Tint = Color.white;

                // Stone ribs, with a torch on every other one.
                int rib = 0;
                for (float at = splitD + 1.4f; at < outer - 1.5f; at += 4.6f, rib++)
                {
                    trim.Tint = Color.white * (Shade(at) + 0.12f);
                    var line = new ArchLine(hw * 2f - 0.24f, 0f, high.Spring, high.Rise - 0.1f);
                    for (int i = 0; i < 9; i++)
                    {
                        Vector2 p = line.Head(i / 9f), q = line.Head((i + 1) / 9f), r = line.Head((i + 1) / 9f, 0.2f), t = line.Head(i / 9f, 0.2f);
                        trim.Block(bay.At(p.x, p.y, at - 0.22f), bay.At(q.x, q.y, at - 0.22f), bay.At(r.x, r.y, at - 0.22f), bay.At(t.x, t.y, at - 0.22f),
                            bay.At(p.x, p.y, at + 0.22f), bay.At(q.x, q.y, at + 0.22f), bay.At(r.x, r.y, at + 0.22f), bay.At(t.x, t.y, at + 0.22f));
                    }

                    foreach (float s in new[] { -1f, 1f })
                    {
                        trim.Box(bay.At(s * (hw - 0.05f), high.Spring * 0.5f, at), new Vector3(0.24f, high.Spring, 0.5f), bay.FacingOut);
                    }

                    if (rib % 2 == 0)
                    {
                        Vector3 sconce = bay.At(hw - 0.3f, 1.75f, at);
                        bronze.Cylinder(sconce, Vector3.up, 0.04f, 0.12f, 0.24f, 10);
                        bronze.Box(sconce + bay.Along * 0.1f + Vector3.up * 0.06f, new Vector3(0.22f, 0.04f, 0.04f), bay.FacingOut);
                        Fire(sconce + Vector3.up * 0.28f, 0.2f, true);
                    }
                }

                trim.Tint = Color.white;
            }
        }

        private void TunnelCollision(Bay bay, float d0, float d1, float hw, float h)
        {
            foreach (float s in new[] { -1f, 1f })
            {
                _collision.Quad(bay.At(s * hw, 0f, d0), bay.At(s * hw, 0f, d1), bay.At(s * hw, h, d1), bay.At(s * hw, h, d0), bay.Along * -s);
            }

            _collision.Quad(bay.At(-hw, h, d0), bay.At(hw, h, d0), bay.At(hw, h, d1), bay.At(-hw, h, d1), Vector3.down);
        }

        // ------------------------------------------------------------------ exterior map

        private void BuildExteriorMap()
        {
            // Paved stone apron around the colosseum (visual + walkable collider).
            Sweep(Part.Paving, L.OuterD + 0.35f, 0.02f, L.ApronD, 0.02f, Vector2.up, collide: true);

            BuildExteriorTerrain();
            BuildTriumphalAvenue();
            BuildGladiatorCamp();
            BuildRomanMarket();
            BuildNorthernColonnade();
            BuildExteriorBoundary();
            BuildExteriorVegetation();
        }

        private void BuildExteriorTerrain()
        {
            int n = TerrainSteps + 1;
            var verts = new Vector3[n * n];
            var norms = new Vector3[n * n];
            var cols = new Color32[n * n];
            var tris = new List<int>(TerrainSteps * TerrainSteps * 6);
            float step = (TerrainHalfSize * 2f) / TerrainSteps;

            for (int iz = 0; iz < n; iz++)
            {
                float z = -TerrainHalfSize + iz * step;
                for (int ix = 0; ix < n; ix++)
                {
                    float x = -TerrainHalfSize + ix * step;
                    int idx = iz * n + ix;
                    float y = L.ExteriorHeight(x, z);
                    // Depress vertices well inside the colosseum footprint so exterior terrain never pokes through the sand.
                    float d = L.ApproxOutwardDistance(x, z);
                    if (d < L.OuterD - 2f)
                    {
                        y = -0.35f;
                    }

                    verts[idx] = new Vector3(x, y, z);

                    // Finite-difference normal.
                    float hx = L.ExteriorHeight(x + 1f, z) - L.ExteriorHeight(x - 1f, z);
                    float hz = L.ExteriorHeight(x, z + 1f) - L.ExteriorHeight(x, z - 1f);
                    norms[idx] = new Vector3(-hx, 2f, -hz).normalized;

                    // Vertex colour for TownGround: r = bare earth paths, g = dug soil, b = damp, a = dry grass.
                    float bare = RoadMask(x, z, d);
                    float dry = Mathf.Clamp01(0.32f + Mathf.Max(0f, y) * 0.09f);
                    cols[idx] = new Color32(
                        (byte)Mathf.RoundToInt(bare * 255f),
                        0,
                        (byte)Mathf.RoundToInt(Mathf.Clamp01(-y * 0.8f) * 80f),
                        (byte)Mathf.RoundToInt(dry * 255f));
                }
            }

            for (int iz = 0; iz < TerrainSteps; iz++)
            {
                for (int ix = 0; ix < TerrainSteps; ix++)
                {
                    int a = iz * n + ix;
                    int b = a + 1;
                    int c = a + n;
                    int d = c + 1;
                    // Skip quads completely under the arena floor.
                    Vector3 mid = (verts[a] + verts[d]) * 0.5f;
                    if (L.ApproxOutwardDistance(mid.x, mid.z) < L.OuterD - 4f)
                    {
                        continue;
                    }

                    tris.Add(a); tris.Add(c); tris.Add(b);
                    tris.Add(b); tris.Add(c); tris.Add(d);
                }
            }

            var mesh = new Mesh { name = "Colosseum_Terrain", hideFlags = HideFlags.DontSave, indexFormat = IndexFormat.UInt32 };
            mesh.SetVertices(verts);
            mesh.SetNormals(norms);
            mesh.SetColors(cols);
            mesh.SetTriangles(tris, 0);
            mesh.RecalculateBounds();
            _ownedMeshes.Add(mesh);

            var go = new GameObject("Grass") { hideFlags = HideFlags.DontSave };
            go.transform.SetParent(_generated, false);
            go.AddComponent<MeshFilter>().sharedMesh = mesh;
            go.AddComponent<MeshRenderer>().sharedMaterial = MaterialFor(Part.Grass);
            go.AddComponent<MeshCollider>().sharedMesh = mesh;
            go.AddComponent<Surface>().Kind = SurfaceKind.Dirt;
        }

        private static float RoadMask(float x, float z, float d)
        {
            float mask = 0f;
            // Outer ring path just beyond the paved apron.
            if (d > L.ApronD - 2f && d < L.ApronD + 7f)
            {
                mask = Mathf.Max(mask, 1f - Mathf.Abs(d - (L.ApronD + 2.5f)) / 4.5f);
            }

            // Southern triumphal approach road.
            if (z < -(L.ArenaB + L.OuterD) && z > -145f && Mathf.Abs(x) < 11f)
            {
                mask = Mathf.Max(mask, Mathf.SmoothStep(1f, 0f, (Mathf.Abs(x) - 5.5f) / 5.5f));
            }

            // Camp pad (NW) & Market pad (E).
            float camp = Vector2.Distance(new Vector2(x, z), new Vector2(-82f, 34f));
            if (camp < 20f) mask = Mathf.Max(mask, Mathf.SmoothStep(1f, 0f, (camp - 12f) / 8f));
            float market = Vector2.Distance(new Vector2(x, z), new Vector2(86f, 16f));
            if (market < 20f) mask = Mathf.Max(mask, Mathf.SmoothStep(1f, 0f, (market - 12f) / 8f));
            // Path connecting NW exit tunnel to camp & E exit tunnel to market.
            float toCamp = PointToSegmentDist(new Vector2(x, z), new Vector2(-60f, 24f), new Vector2(-82f, 34f));
            if (toCamp < 5f) mask = Mathf.Max(mask, 1f - toCamp / 5f);
            float toMarket = PointToSegmentDist(new Vector2(x, z), new Vector2(62f, 20f), new Vector2(86f, 16f));
            if (toMarket < 5f) mask = Mathf.Max(mask, 1f - toMarket / 5f);
            return Mathf.Clamp01(mask);
        }

        private static float PointToSegmentDist(Vector2 p, Vector2 a, Vector2 b)
        {
            Vector2 ab = b - a;
            float t = Mathf.Clamp01(Vector2.Dot(p - a, ab) / Mathf.Max(0.001f, ab.sqrMagnitude));
            return Vector2.Distance(p, a + ab * t);
        }

        private void BuildTriumphalAvenue()
        {
            // Paved Roman flagstone avenue running south (-Z) from the main portico.
            float zStart = -(L.ArenaB + L.ApronD - 0.5f);
            float zEnd = -132f;
            const float halfW = 5.4f;
            MeshBuilder paving = Mesh(Part.Paving), trim = Mesh(Part.Trim), marble = Mesh(Part.Marble);
            MeshBuilder bronze = Mesh(Part.Bronze);

            paving.Quad(new Vector3(-halfW, 0.04f, zStart), new Vector3(halfW, 0.04f, zStart),
                new Vector3(halfW, 0.04f, zEnd), new Vector3(-halfW, 0.04f, zEnd), Vector3.up);
            _collision.Quad(new Vector3(-halfW, 0.04f, zStart), new Vector3(halfW, 0.04f, zStart),
                new Vector3(halfW, 0.04f, zEnd), new Vector3(-halfW, 0.04f, zEnd), Vector3.up);

            // Kerb stones, classical columns, banners and stone benches lining both sides of the road.
            for (float z = zStart - 6f; z >= zEnd + 4f; z -= 10f)
            {
                foreach (float side in new[] { -1f, 1f })
                {
                    float x = side * (halfW + 1.1f);
                    // Column on a pedestal, a banner hanging from it towards the road.
                    trim.Box(new Vector3(x, 0.35f, z), new Vector3(1.1f, 0.7f, 1.1f));
                    Column(new Vector3(x, 0.7f, z), 0.34f, 4.85f, 1, WhiteMarble, Quaternion.identity);
                    _collision.Box(new Vector3(x, 2.5f, z), new Vector3(1.1f, 5f, 1.1f));
                    HangCloth(new Bay(new Vector3(x, 0f, z), Vector3.forward, new Vector3(side, 0f, 0f)), 0f, 4.45f, -0.52f, 0.8f, 2.1f, 3, Madder);

                    // Stone bench midway between columns.
                    if (z - 5f > zEnd + 4f)
                    {
                        float bz = z - 5f;
                        trim.Box(new Vector3(x, 0.45f, bz), new Vector3(0.65f, 0.12f, 2.4f));
                        trim.Box(new Vector3(x, 0.22f, bz - 0.85f), new Vector3(0.55f, 0.44f, 0.24f));
                        trim.Box(new Vector3(x, 0.22f, bz + 0.85f), new Vector3(0.55f, 0.44f, 0.24f));
                        _collision.Box(new Vector3(x, 0.25f, bz), new Vector3(0.65f, 0.5f, 2.4f));
                    }
                }
            }

            // Monumental twin pedestals & fire bowls at the far southern entrance of the avenue.
            foreach (float side in new[] { -1f, 1f })
            {
                var p = new Vector3(side * (halfW + 1.5f), 0f, zEnd);
                marble.BoxBetween(p + new Vector3(-0.7f, 0f, -0.7f), p + new Vector3(0.7f, 2.1f, 0.7f));
                _collision.BoxBetween(p + new Vector3(-0.7f, 0f, -0.7f), p + new Vector3(0.7f, 2.1f, 0.7f));
                bronze.Cylinder(p + Vector3.up * 2.1f, Vector3.up, 0.28f, 0.85f, 0.55f, 16);
                ParticleSystem avenueFire = Flames.Fire(_generated, p + Vector3.up * 2.65f, 0.6f, fireMaterial);
                avenueFire.gameObject.name = "AvenueFire";
                avenueFire.gameObject.hideFlags = HideFlags.DontSave;
            }
        }

        private void BuildGladiatorCamp()
        {
            // Northwest gladiator ludus / staging camp outside the 157.5° exit tunnel.
            var center = new Vector3(-82f, 0f, 34f);
            BuildRomanHall(center + new Vector3(-11f, 0f, 6f), 11f, 6.2f, 4.2f, 18f);
            BuildRomanHall(center + new Vector3(4f, 0f, 13f), 9.5f, 5.6f, 3.8f, -72f);

            // Canvas staging tents.
            BuildCampTent(center + new Vector3(-10f, 0f, -8f), 4.2f, 3.2f, 2.6f, 25f, Part.ClothOchre);
            BuildCampTent(center + new Vector3(-2f, 0f, -12f), 4.0f, 3.0f, 2.5f, 12f, Part.Cloth);
            BuildCampTent(center + new Vector3(7f, 0f, -10f), 3.8f, 3.0f, 2.4f, -15f, Part.ClothLight);

            // Wooden training ring & supply props in the centre of the camp.
            MeshBuilder wood = Mesh(Part.Wood), iron = Mesh(Part.Iron);
            const int posts = 12;
            const float ringR = 6.2f;
            for (int i = 0; i < posts; i++)
            {
                if (i == 0 || i == 6) continue; // entry gaps
                float a0 = i * Mathf.PI * 2f / posts, a1 = (i + 1) * Mathf.PI * 2f / posts;
                Vector3 p0 = center + new Vector3(Mathf.Cos(a0) * ringR, 0f, Mathf.Sin(a0) * ringR);
                Vector3 p1 = center + new Vector3(Mathf.Cos(a1) * ringR, 0f, Mathf.Sin(a1) * ringR);
                wood.Cylinder(p0, Vector3.up, 0.1f, 0.09f, 1.15f, 6);
                if (i + 1 != 6 && (i + 1) % posts != 0)
                {
                    Vector3 mid = (p0 + p1) * 0.5f;
                    float len = Vector3.Distance(p0, p1);
                    Quaternion rot = Quaternion.LookRotation(p1 - p0);
                    wood.Box(mid + Vector3.up * 0.92f, new Vector3(0.08f, 0.1f, len), rot);
                    wood.Box(mid + Vector3.up * 0.48f, new Vector3(0.08f, 0.1f, len), rot);
                    _collision.Box(mid + Vector3.up * 0.55f, new Vector3(0.2f, 1.1f, len), rot);
                }
            }

            // Wooden crates, barrels and a supply cart.
            BuildSupplyCluster(center + new Vector3(-6f, 0f, 1f), 15f);
            BuildSupplyCluster(center + new Vector3(8f, 0f, 3f), -40f);
            // Simple wooden cart.
            Vector3 cartPos = center + new Vector3(2f, 0f, -4.5f);
            Quaternion cartRot = Quaternion.Euler(0f, 35f, 0f);
            wood.Box(cartPos + Vector3.up * 0.72f, new Vector3(1.5f, 0.14f, 2.5f), cartRot);
            wood.Box(cartPos + cartRot * new Vector3(-0.72f, 1.05f, 0f), new Vector3(0.08f, 0.55f, 2.5f), cartRot);
            wood.Box(cartPos + cartRot * new Vector3(0.72f, 1.05f, 0f), new Vector3(0.08f, 0.55f, 2.5f), cartRot);
            foreach (float sx in new[] { -0.82f, 0.82f })
            {
                iron.Cylinder(cartPos + cartRot * new Vector3(sx, 0.55f, 0f), cartRot * Vector3.right, 0.55f, 0.55f, 0.1f, 12);
            }

            _collision.Box(cartPos + Vector3.up * 0.75f, new Vector3(1.8f, 1.5f, 2.6f), cartRot);
        }

        private void BuildRomanMarket()
        {
            // Eastern market plaza outside the 22.5° exit tunnel.
            var center = new Vector3(86f, 0f, 16f);
            MeshBuilder marble = Mesh(Part.Marble), trim = Mesh(Part.Trim), paving = Mesh(Part.Paving);

            // Paved circular plaza pad.
            const int segs = 24;
            for (int i = 0; i < segs; i++)
            {
                float a0 = i * Mathf.PI * 2f / segs, a1 = (i + 1) * Mathf.PI * 2f / segs;
                paving.Triangle(center + Vector3.up * 0.03f,
                    center + new Vector3(Mathf.Cos(a1) * 14f, 0.03f, Mathf.Sin(a1) * 14f),
                    center + new Vector3(Mathf.Cos(a0) * 14f, 0.03f, Mathf.Sin(a0) * 14f), Vector3.up);
            }

            // Central octagonal Roman stone fountain.
            trim.Cylinder(center, Vector3.up, 2.7f, 2.6f, 0.28f, 8);
            marble.Cylinder(center + Vector3.up * 0.28f, Vector3.up, 2.35f, 2.35f, 0.72f, 8);
            marble.Cylinder(center + Vector3.up * 0.28f, Vector3.up, 0.45f, 0.32f, 2.1f, 10);
            trim.Cylinder(center + Vector3.up * 2.25f, Vector3.up, 0.25f, 1.15f, 0.35f, 12);
            _collision.Cylinder(center, Vector3.up, 2.5f, 2.5f, 1.1f, 8);

            // Six market stalls arranged around the fountain.
            Part[] awningColors = { Part.Cloth, Part.ClothLight, Part.ClothOchre };
            for (int i = 0; i < 6; i++)
            {
                float deg = i * 60f + 15f;
                float rad = deg * Mathf.Deg2Rad;
                Vector3 pos = center + new Vector3(Mathf.Cos(rad) * 10.5f, 0f, Mathf.Sin(rad) * 10.5f);
                BuildMarketStall(pos, Mathf.Atan2(-Mathf.Cos(rad), -Mathf.Sin(rad)) * Mathf.Rad2Deg, awningColors[i % awningColors.Length]);
            }
        }

        private void BuildNorthernColonnade()
        {
            // Scenic classical colonnade ruins crowning the northern ridge beyond the Imperial box.
            MeshBuilder marble = Mesh(Part.Marble), trim = Mesh(Part.Trim);
            const int cols = 9;
            float baseZ = 94f;
            float span = 28f;
            float groundY = L.ExteriorHeight(0f, baseZ);

            trim.Box(new Vector3(0f, groundY + 0.35f, baseZ), new Vector3(span + 4f, 0.7f, 4.4f));
            _collision.Box(new Vector3(0f, groundY + 0.35f, baseZ), new Vector3(span + 4f, 0.7f, 4.4f));

            for (int i = 0; i < cols; i++)
            {
                float x = Mathf.Lerp(-span * 0.5f, span * 0.5f, i / (float)(cols - 1));
                bool broken = i == 2 || i == 6;
                float h = broken ? (i == 2 ? 2.6f : 3.4f) : 5.6f;
                marble.Cylinder(new Vector3(x, groundY + 0.7f, baseZ), Vector3.up, 0.42f, 0.36f, h, 12);
                _collision.Box(new Vector3(x, groundY + 0.7f + h * 0.5f, baseZ), new Vector3(0.9f, h, 0.9f));
                if (!broken)
                {
                    trim.Box(new Vector3(x, groundY + 0.7f + h + 0.14f, baseZ), new Vector3(1.1f, 0.28f, 1.1f));
                }
            }

            // Remaining entablature spans over intact bays.
            trim.Box(new Vector3(-12.25f, groundY + 6.75f, baseZ), new Vector3(4.5f, 0.7f, 1.3f));
            trim.Box(new Vector3(0f, groundY + 6.75f, baseZ), new Vector3(8.0f, 0.7f, 1.3f));
            trim.Box(new Vector3(12.25f, groundY + 6.75f, baseZ), new Vector3(4.5f, 0.7f, 1.3f));

            // Fallen column drums resting on the grass in front of the ruin.
            marble.Cylinder(new Vector3(-7.2f, groundY + 0.36f, baseZ - 4.2f), new Vector3(0.85f, 0f, 0.52f), 0.38f, 0.38f, 2.2f, 10);
            marble.Cylinder(new Vector3(6.8f, groundY + 0.36f, baseZ - 3.6f), new Vector3(0.4f, 0f, -0.9f), 0.38f, 0.38f, 1.9f, 10);
        }

        private void BuildRomanHall(Vector3 pos, float length, float width, float wallH, float yawDeg)
        {
            Quaternion rot = Quaternion.Euler(0f, yawDeg, 0f);
            MeshBuilder wall = Mesh(Part.Facade), trim = Mesh(Part.Trim), roof = Mesh(Part.RoofTile), wood = Mesh(Part.Wood);
            float y = L.ExteriorHeight(pos.x, pos.z);
            Vector3 p = new Vector3(pos.x, y, pos.z);

            wall.Box(p + Vector3.up * (wallH * 0.5f), new Vector3(length, wallH, width), rot);
            trim.Box(p + Vector3.up * 0.22f, new Vector3(length + 0.3f, 0.44f, width + 0.3f), rot);
            trim.Box(p + Vector3.up * (wallH + 0.1f), new Vector3(length + 0.3f, 0.22f, width + 0.3f), rot);
            // Pitched terracotta gable roof.
            roof.Prism(p + Vector3.up * (wallH + 0.15f) - rot * Vector3.right * (length * 0.5f + 0.35f),
                rot * Vector3.forward, rot * Vector3.right, width * 0.5f + 0.5f, 1.9f, length + 0.7f);
            // Timber doorway trim on the front face.
            wood.Box(p + rot * new Vector3(0f, 1.25f, -width * 0.5f - 0.04f), new Vector3(1.5f, 2.5f, 0.14f), rot);
            _collision.Box(p + Vector3.up * (wallH * 0.5f), new Vector3(length + 0.2f, wallH + 1f, width + 0.2f), rot);
        }

        private void BuildCampTent(Vector3 pos, float length, float width, float height, float yawDeg, Part clothPart)
        {
            Quaternion rot = Quaternion.Euler(0f, yawDeg, 0f);
            MeshBuilder cloth = Mesh(clothPart), wood = Mesh(Part.Wood);
            float y = L.ExteriorHeight(pos.x, pos.z);
            Vector3 p = new Vector3(pos.x, y, pos.z);

            cloth.Prism(p - rot * Vector3.right * (length * 0.5f),
                rot * Vector3.forward, rot * Vector3.right, width * 0.5f, height, length);
            wood.Cylinder(p - rot * Vector3.right * (length * 0.5f - 0.05f), Vector3.up, 0.06f, 0.05f, height + 0.15f, 6);
            wood.Cylinder(p + rot * Vector3.right * (length * 0.5f - 0.05f), Vector3.up, 0.06f, 0.05f, height + 0.15f, 6);
            _collision.Box(p + Vector3.up * (height * 0.45f), new Vector3(length, height * 0.9f, width * 0.85f), rot);
        }

        private void BuildMarketStall(Vector3 pos, float yawDeg, Part awningPart)
        {
            Quaternion rot = Quaternion.Euler(0f, yawDeg, 0f);
            MeshBuilder wood = Mesh(Part.Wood), cloth = Mesh(awningPart), riser = Mesh(Part.Riser);
            float y = L.ExteriorHeight(pos.x, pos.z);
            Vector3 p = new Vector3(pos.x, y, pos.z);

            // Counter table & four corner posts.
            wood.Box(p + Vector3.up * 0.48f, new Vector3(3.2f, 0.96f, 1.2f), rot);
            foreach (float sx in new[] { -1.5f, 1.5f })
            {
                foreach (float sz in new[] { -0.55f, 0.55f })
                {
                    float ph = sz > 0f ? 2.65f : 2.3f;
                    wood.Cylinder(p + rot * new Vector3(sx, 0f, sz), Vector3.up, 0.06f, 0.055f, ph, 6);
                }
            }

            // Sloped canvas awning.
            Quaternion tilt = rot * Quaternion.Euler(14f, 0f, 0f);
            cloth.Box(p + Vector3.up * 2.52f, new Vector3(3.55f, 0.06f, 1.75f), tilt);
            // Amphorae & crates on/beside the counter.
            riser.Cylinder(p + rot * new Vector3(-0.9f, 0.96f, 0.1f), Vector3.up, 0.16f, 0.11f, 0.52f, 8);
            riser.Cylinder(p + rot * new Vector3(-0.5f, 0.96f, -0.15f), Vector3.up, 0.14f, 0.09f, 0.44f, 8);
            wood.Box(p + rot * new Vector3(0.85f, 1.18f, 0f), new Vector3(0.55f, 0.42f, 0.55f), rot);
            _collision.Box(p + Vector3.up * 0.65f, new Vector3(3.3f, 1.3f, 1.3f), rot);
        }

        private void BuildSupplyCluster(Vector3 pos, float yawDeg)
        {
            Quaternion rot = Quaternion.Euler(0f, yawDeg, 0f);
            MeshBuilder wood = Mesh(Part.Wood), riser = Mesh(Part.Riser);
            float y = L.ExteriorHeight(pos.x, pos.z);
            Vector3 p = new Vector3(pos.x, y, pos.z);

            wood.Box(p + Vector3.up * 0.45f, new Vector3(0.95f, 0.9f, 0.95f), rot);
            wood.Box(p + rot * new Vector3(1.05f, 0.35f, 0.25f), new Vector3(0.75f, 0.7f, 0.75f), rot * Quaternion.Euler(0f, 22f, 0f));
            riser.Cylinder(p + rot * new Vector3(-0.85f, 0f, 0.45f), Vector3.up, 0.32f, 0.28f, 0.95f, 10);
            _collision.Box(p + Vector3.up * 0.5f, new Vector3(2.4f, 1f, 1.4f), rot);
        }

        private void BuildExteriorBoundary()
        {
            // Invisible boundary wall at ExteriorRadius so players cannot wander off the terrain mesh.
            const int segs = 32;
            const float wallH = 6f;
            float r = L.ExteriorRadius;
            for (int i = 0; i < segs; i++)
            {
                float a0 = i * Mathf.PI * 2f / segs, a1 = (i + 1) * Mathf.PI * 2f / segs;
                Vector3 p0 = new Vector3(Mathf.Cos(a0) * r, -2f, Mathf.Sin(a0) * r);
                Vector3 p1 = new Vector3(Mathf.Cos(a1) * r, -2f, Mathf.Sin(a1) * r);
                Vector3 inward = -((p0 + p1) * 0.5f).normalized;
                inward.y = 0f;
                _collision.Quad(p0, p1, p1 + Vector3.up * (wallH + 14f), p0 + Vector3.up * (wallH + 14f), inward);
            }
        }

        // ------------------------------------------------------------------ exterior trees & foliage

        private void BuildExteriorVegetation()
        {
            var random = new System.Random(treeSeed);
            Material barkMat = MaterialFor(Part.Bark);
            bool hasBroadleaf = leavesMaterial != null && barkMat != null;
            bool hasCypress = spruceMaterial != null && barkMat != null;

            Mesh[,,] woodMeshes = null, leafMeshes = null;
            const int variants = 3;
            if (hasBroadleaf)
            {
                int kinds = System.Enum.GetValues(typeof(TownTreeMesh.Kind)).Length;
                woodMeshes = new Mesh[kinds, variants, TownTreeMesh.Levels];
                leafMeshes = new Mesh[kinds, variants, TownTreeMesh.Levels];
                for (int k = 0; k < kinds; k++)
                {
                    for (int v = 0; v < variants; v++)
                    {
                        for (int lvl = 0; lvl < TownTreeMesh.Levels; lvl++)
                        {
                            TownTreeMesh.Build((TownTreeMesh.Kind)k, 500 + 200 * k + v, lvl, out Mesh wood, out Mesh leaves);
                            woodMeshes[k, v, lvl] = wood;
                            leafMeshes[k, v, lvl] = leaves;
                            _ownedMeshes.Add(wood);
                            _ownedMeshes.Add(leaves);
                        }
                    }
                }
            }

            // Build reusable textured Mediterranean cypress mesh (layered alpha-clipped bough fronds).
            Mesh cypressWood = null, cypressFoliage = null;
            if (hasCypress)
            {
                BuildCypressMesh(out cypressWood, out cypressFoliage);
                _ownedMeshes.Add(cypressWood);
                _ownedMeshes.Add(cypressFoliage);
            }

            var treesRoot = new GameObject("ExteriorTrees") { hideFlags = HideFlags.DontSave };
            treesRoot.transform.SetParent(_generated, false);

            int total = Mathf.Max(treeCount, 95);
            for (int i = 0; i < total; i++)
            {
                float theta = (float)(random.NextDouble() * Mathf.PI * 2f);
                float d = L.ApronD + 9f + (float)random.NextDouble() * 118f;
                Vector3 p = L.Point(theta, d);
                p.y = L.ExteriorHeight(p.x, p.z);

                // Keep the triumphal avenue, gladiator camp, market plaza and colonnade clear.
                if (RoadMask(p.x, p.z, d) > 0.25f) continue;
                if (Mathf.Abs(p.x) < 18f && p.z > 84f && p.z < 104f) continue;

                float roll = (float)random.NextDouble();
                if (hasCypress && roll < 0.52f)
                {
                    float scale = 0.85f + (float)random.NextDouble() * 0.55f;
                    var go = new GameObject("Cypress") { hideFlags = HideFlags.DontSave };
                    go.transform.SetParent(treesRoot.transform, false);
                    go.transform.SetPositionAndRotation(p, Quaternion.Euler(0f, (float)random.NextDouble() * 360f, 0f));
                    go.transform.localScale = new Vector3(scale, scale * (0.95f + (float)random.NextDouble() * 0.25f), scale);
                    AddStaticPart(go.transform, cypressWood, barkMat);
                    AddStaticPart(go.transform, cypressFoliage, spruceMaterial);
                    var col = go.AddComponent<CapsuleCollider>();
                    col.radius = 0.35f;
                    col.height = 4.2f;
                    col.center = Vector3.up * 2.1f;
                    go.AddComponent<Surface>().Kind = SurfaceKind.Wood;
                }
                else if (hasBroadleaf)
                {
                    int kind = roll < 0.72f ? (int)TownTreeMesh.Kind.Oak : (roll < 0.88f ? (int)TownTreeMesh.Kind.TallOak : (int)TownTreeMesh.Kind.Bush);
                    int v = i % variants;
                    float scale = kind == (int)TownTreeMesh.Kind.Bush
                        ? 0.75f + (float)random.NextDouble() * 0.5f
                        : 0.75f + (float)random.NextDouble() * 0.45f;
                    PlaceBroadleaf(treesRoot.transform, p, scale, (float)random.NextDouble() * 360f,
                        woodMeshes, leafMeshes, kind, v, barkMat, leavesMaterial);
                }
                else
                {
                    // Fallback if vegetation materials were not wired.
                    float h = 7f + (float)random.NextDouble() * 6f;
                    float r = 1.0f + (float)random.NextDouble() * 0.7f;
                    Mesh(Part.Bark).Cylinder(p, Vector3.up, 0.22f, 0.18f, 1.3f, 6, caps: false);
                    Mesh(Part.Foliage).Cylinder(p + Vector3.up * 0.9f, Vector3.up, r, 0f, h, 7);
                }
            }
        }

        private static void BuildCypressMesh(out Mesh trunkMesh, out Mesh boughMesh)
        {
            var trunk = new MeshBuilder();
            trunk.Vary = new System.Random(71);
            trunk.Cylinder(Vector3.zero, Vector3.up, 0.22f, 0.08f, 7.5f, 7, caps: false);
            trunkMesh = trunk.ToMesh("Colosseum_CypressTrunk", tangents: false);
            trunkMesh.hideFlags = HideFlags.DontSave;

            // Layered vertical & radiating bough cards using T_Town_Spruce for a tall columnar cypress silhouette.
            var verts = new List<Vector3>();
            var norms = new List<Vector3>();
            var uvs = new List<Vector2>();
            var cols = new List<Color32>();
            var tris = new List<int>();

            const int tiers = 9;
            const int cardsPerTier = 6;
            for (int tier = 0; tier < tiers; tier++)
            {
                float f = tier / (float)(tiers - 1);
                float y = Mathf.Lerp(1.1f, 8.8f, f);
                float radius = Mathf.Sin(Mathf.Pow(f, 0.75f) * Mathf.PI) * 1.15f + 0.28f * (1f - f);
                float cardH = Mathf.Lerp(2.1f, 1.25f, f);
                float cardW = radius * 1.55f;
                byte light = (byte)Mathf.RoundToInt(Mathf.Lerp(120f, 245f, f));
                byte sway = (byte)Mathf.RoundToInt(Mathf.Lerp(30f, 220f, f));

                for (int c = 0; c < cardsPerTier; c++)
                {
                    float a = (c + tier * 0.45f) * Mathf.PI * 2f / cardsPerTier;
                    Vector3 outDir = new Vector3(Mathf.Cos(a), 0f, Mathf.Sin(a));
                    Vector3 right = new Vector3(-outDir.z, 0f, outDir.x);
                    Vector3 basePt = outDir * (radius * 0.35f) + Vector3.up * y;
                    Vector3 topPt = outDir * (radius * 0.15f) + Vector3.up * (y + cardH);
                    Vector3 n = (outDir + Vector3.up * 0.35f).normalized;
                    var col = new Color32(130, light, 0, sway);

                    int idx = verts.Count;
                    verts.Add(basePt - right * (cardW * 0.5f));
                    verts.Add(basePt + right * (cardW * 0.5f));
                    verts.Add(topPt + right * (cardW * 0.38f));
                    verts.Add(topPt - right * (cardW * 0.38f));
                    for (int k = 0; k < 4; k++) { norms.Add(n); cols.Add(col); }
                    uvs.Add(new Vector2(0f, 0f)); uvs.Add(new Vector2(1f, 0f));
                    uvs.Add(new Vector2(1f, 1f)); uvs.Add(new Vector2(0f, 1f));
                    tris.Add(idx); tris.Add(idx + 1); tris.Add(idx + 2);
                    tris.Add(idx); tris.Add(idx + 2); tris.Add(idx + 3);
                }
            }

            boughMesh = new Mesh { name = "Colosseum_CypressBoughs", hideFlags = HideFlags.DontSave };
            boughMesh.SetVertices(verts);
            boughMesh.SetNormals(norms);
            boughMesh.SetUVs(0, uvs);
            boughMesh.SetColors(cols);
            boughMesh.SetTriangles(tris, 0);
            boughMesh.RecalculateBounds();
        }

        private static void PlaceBroadleaf(Transform parent, Vector3 pos, float scale, float yaw,
            Mesh[,,] woodMeshes, Mesh[,,] leafMeshes, int kind, int variant, Material barkMat, Material leafMat)
        {
            bool bush = kind == (int)TownTreeMesh.Kind.Bush;
            var go = new GameObject(bush ? "Bush" : "Tree") { hideFlags = HideFlags.DontSave };
            go.transform.SetParent(parent, false);
            go.transform.SetPositionAndRotation(pos, Quaternion.Euler(0f, yaw, 0f));
            go.transform.localScale = Vector3.one * scale;

            var levels = new Renderer[TownTreeMesh.Levels][];
            for (int lvl = 0; lvl < TownTreeMesh.Levels; lvl++)
            {
                MeshRenderer leafy = AddStaticPart(go.transform, leafMeshes[kind, variant, lvl], leafMat);
                levels[lvl] = bush && lvl > 0
                    ? new Renderer[] { leafy }
                    : new Renderer[] { leafy, AddStaticPart(go.transform, woodMeshes[kind, variant, lvl], barkMat) };
            }

            float size = leafMeshes[kind, variant, 0].bounds.size.y;
            var group = go.AddComponent<LODGroup>();
            var lods = new LOD[TownTreeMesh.Levels];
            float[] dists = { 35f, 90f, float.PositiveInfinity };
            for (int i = 0; i < TownTreeMesh.Levels; i++)
            {
                float h = float.IsPositiveInfinity(dists[i])
                    ? 0f
                    : Mathf.Min(0.999f, size / (dists[i] * Mathf.Tan(35f * Mathf.Deg2Rad)));
                lods[i] = new LOD(h, levels[i]) { fadeTransitionWidth = i == 0 ? 0.3f : 0.2f };
            }

            group.fadeMode = LODFadeMode.CrossFade;
            group.animateCrossFading = false;
            group.SetLODs(lods);
            group.localReferencePoint = Vector3.up * (size * 0.5f);
            group.size = size;

            if (!bush)
            {
                var trunk = go.AddComponent<CapsuleCollider>();
                trunk.radius = 0.4f;
                trunk.height = 4.4f;
                trunk.center = Vector3.up * 2f;
                go.AddComponent<Surface>().Kind = SurfaceKind.Wood;
            }
        }

        private static MeshRenderer AddStaticPart(Transform parent, Mesh mesh, Material material)
        {
            var go = new GameObject(mesh.name) { hideFlags = HideFlags.DontSave };
            go.transform.SetParent(parent, false);
            go.AddComponent<MeshFilter>().sharedMesh = mesh;
            var renderer = go.AddComponent<MeshRenderer>();
            renderer.sharedMaterial = material;
            renderer.shadowCastingMode = ShadowCastingMode.On;
            renderer.lightProbeUsage = LightProbeUsage.Off;
            renderer.reflectionProbeUsage = ReflectionProbeUsage.Off;
            renderer.motionVectorGenerationMode = MotionVectorGenerationMode.Camera;
            return renderer;
        }
    }
}
