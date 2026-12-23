using System;
using MedievalCombat.AI;
using MedievalCombat.Characters;
using MedievalCombat.Combat;
using UnityEngine;
using L = MedievalCombat.Arena.MedievalTownLayout;

namespace MedievalCombat.Arena
{
    public sealed partial class MedievalTown
    {
        // ------------------------------------------------------------------ palisade, gates, towers, stone front wall

        private void BuildPalisade(System.Random random)
        {
            MeshBuilder bark = Mesh(Part.Bark);
            MeshBuilder wood = Mesh(Part.WoodPlanks);
            MeshBuilder timber = Mesh(Part.Timber);
            MeshBuilder stone = Mesh(Part.StoneWall);

            // Tightly packed pointed vertical palisade logs round the village oval, skipping gate openings.
            const int logCount = 580;
            for (int i = 0; i < logCount; i++)
            {
                float theta = i * Mathf.PI * 2f / logCount;
                if (L.InGateGap(theta))
                {
                    continue;
                }

                Vector3 p = L.PalisadePoint(theta);
                float h = L.PalisadeHeight + ((float)random.NextDouble() - 0.5f) * 0.42f;
                float r = 0.21f + (float)random.NextDouble() * 0.04f;
                float tipH = 0.40f + (float)random.NextDouble() * 0.16f;
                Vector3 axis = (Vector3.up + new Vector3(((float)random.NextDouble() - 0.5f) * 0.03f, 0f,
                    ((float)random.NextDouble() - 0.5f) * 0.03f)).normalized;

                bark.Cylinder(p - Vector3.up * 0.25f, axis, r, r * 0.92f, h, 5, caps: false);
                bark.Cylinder(p + axis * (h - 0.25f), axis, r * 0.92f, 0.01f, tipH, 5, caps: false);
            }

            // Continuous horizontal stringer rails & collision segments along non-gate arcs.
            const int railSegs = 140;
            for (int i = 0; i < railSegs; i++)
            {
                float t0 = i * Mathf.PI * 2f / railSegs;
                float t1 = (i + 1) * Mathf.PI * 2f / railSegs;
                float mid = (t0 + t1) * 0.5f;
                if (L.InGateGap(mid, 0.2f))
                {
                    continue;
                }

                Vector3 p0 = L.PalisadePoint(t0);
                Vector3 p1 = L.PalisadePoint(t1);
                Vector3 n = L.PalisadeNormal(mid);
                Vector3 seg = p1 - p0;
                float len = seg.magnitude + 0.12f;
                Quaternion rot = Quaternion.LookRotation(n, Vector3.up);
                Vector3 center = (p0 + p1) * 0.5f;

                timber.Box(center - n * 0.22f + Vector3.up * 1.15f, new Vector3(len, 0.16f, 0.14f), rot);
                timber.Box(center - n * 0.22f + Vector3.up * 2.35f, new Vector3(len, 0.16f, 0.14f), rot);

                if (i % 3 == 0)
                {
                    // Interior diagonal support post every few metres.
                    timber.Box(center - n * 0.55f + Vector3.up * 1.1f, new Vector3(0.16f, 2.3f, 0.16f),
                        rot * Quaternion.Euler(14f, 0f, 0f));
                }

                // Solid wood collider along the palisade wall.
                _colWood.Box(center + Vector3.up * (L.PalisadeHeight * 0.5f), new Vector3(len, L.PalisadeHeight + 0.4f, 0.55f), rot);
            }

            // Rugged low stone reinforcement wall hugging the southern front outside the palisade (as in reference).
            BuildSouthStoneWall(stone, random);

            // Four timber gatehouses.
            foreach (L.GateSpec gate in L.Gates)
            {
                BuildGatehouse(gate, timber, wood, bark);
            }

            // Three perimeter watchtowers on timber stilts.
            foreach (float deg in L.WatchtowerAnglesDeg)
            {
                BuildWatchtower(deg * Mathf.Deg2Rad, timber, wood, bark);
            }
        }

        private void BuildSouthStoneWall(MeshBuilder stone, System.Random random)
        {
            // Two flanking stone masonry runs between SW gate (-118°) and SE gate (-52°),
            // leaving a brief wooden-palisade gap in the centre just like the reference image.
            float[][] arcs = { new[] { -112f, -92f }, new[] { -79f, -58f } };
            foreach (float[] arc in arcs)
            {
                int steps = 14;
                for (int i = 0; i < steps; i++)
                {
                    float a0 = Mathf.Lerp(arc[0], arc[1], i / (float)steps) * Mathf.Deg2Rad;
                    float a1 = Mathf.Lerp(arc[0], arc[1], (i + 1) / (float)steps) * Mathf.Deg2Rad;
                    float mid = (a0 + a1) * 0.5f;
                    Vector3 p0 = L.PalisadePoint(a0, 1.35f);
                    Vector3 p1 = L.PalisadePoint(a1, 1.35f);
                    Vector3 n = L.PalisadeNormal(mid);
                    float len = Vector3.Distance(p0, p1) + 0.18f;
                    float h = 1.45f + 0.35f * Mathf.Sin(i * 0.8f) + ((float)random.NextDouble() - 0.5f) * 0.25f;
                    float thick = 0.85f + (float)random.NextDouble() * 0.18f;
                    Quaternion rot = Quaternion.LookRotation(n, Vector3.up);
                    Vector3 center = (p0 + p1) * 0.5f;

                    stone.Box(center + Vector3.up * (h * 0.5f - 0.1f), new Vector3(len, h + 0.2f, thick), rot);
                    _colStone.Box(center + Vector3.up * (h * 0.5f), new Vector3(len, h, thick), rot);
                }
            }
        }

        private void BuildGatehouse(L.GateSpec gate, MeshBuilder timber, MeshBuilder wood, MeshBuilder bark)
        {
            float theta = gate.AngleDeg * Mathf.Deg2Rad;
            Vector3 center = L.PalisadePoint(theta);
            Vector3 outward = L.PalisadeNormal(theta);
            Quaternion rot = Quaternion.LookRotation(outward, Vector3.up);
            Vector3 right = rot * Vector3.right;
            Vector3 fwd = rot * Vector3.forward;

            const float clearW = 4.6f;
            const float totalW = 6.6f;
            const float depth = 3.4f;
            const float deckY = 3.55f;
            const float topY = 5.6f;
            float postX = clearW * 0.5f + 0.28f;

            // Four heavy corner posts & side framing walls flanking the open passage.
            foreach (float sx in new[] { -1f, 1f })
            {
                foreach (float sz in new[] { -1f, 1f })
                {
                    Vector3 p = center + right * (sx * postX) + fwd * (sz * (depth * 0.5f - 0.2f));
                    timber.Box(p + Vector3.up * (topY * 0.5f), new Vector3(0.38f, topY, 0.38f), rot);
                }

                // Side wall enclosing the flanking wing of the gatehouse.
                Vector3 wing = center + right * (sx * (clearW * 0.5f + 0.55f));
                wood.Box(wing + Vector3.up * (deckY * 0.5f), new Vector3(0.95f, deckY, depth - 0.2f), rot);
                _colWood.Box(wing + Vector3.up * (deckY * 0.5f), new Vector3(1.0f, deckY, depth), rot);

                // Open heavy wooden gate leaves swung inward.
                Vector3 leafHinge = center + right * (sx * (clearW * 0.5f - 0.1f)) - fwd * (depth * 0.4f);
                Quaternion leafRot = rot * Quaternion.Euler(0f, sx * -72f, 0f);
                wood.Box(leafHinge + leafRot * (Vector3.right * (-sx * 1.0f)) + Vector3.up * 1.45f,
                    new Vector3(1.9f, 2.85f, 0.16f), leafRot);
            }

            // Overhead lintel beam & guard platform floor.
            timber.Box(center + Vector3.up * (deckY - 0.18f), new Vector3(totalW + 0.4f, 0.36f, depth + 0.4f), rot);
            wood.Box(center + Vector3.up * (deckY + 0.08f), new Vector3(totalW + 0.2f, 0.16f, depth + 0.3f), rot);

            // Upper timber gallery parapet (overhanging slightly like a medieval hoarding).
            float paraH = 1.05f;
            wood.Box(center + fwd * (depth * 0.5f + 0.15f) + Vector3.up * (deckY + paraH * 0.5f),
                new Vector3(totalW + 0.5f, paraH, 0.18f), rot);
            wood.Box(center - fwd * (depth * 0.5f + 0.15f) + Vector3.up * (deckY + paraH * 0.5f),
                new Vector3(totalW + 0.5f, paraH, 0.18f), rot);
            foreach (float sx in new[] { -1f, 1f })
            {
                wood.Box(center + right * (sx * (totalW * 0.5f + 0.15f)) + Vector3.up * (deckY + paraH * 0.5f),
                    new Vector3(0.18f, paraH, depth + 0.45f), rot);
            }

            // Pitched plank roof over the gatehouse.
            AddGableRoof(wood, timber, center + Vector3.up * topY, right, fwd, totalW + 0.9f, depth + 1.0f, 1.85f, 0.16f, ridgeAlongX: true);
        }

        private void BuildWatchtower(float theta, MeshBuilder timber, MeshBuilder wood, MeshBuilder bark)
        {
            Vector3 center = L.PalisadePoint(theta, -1.1f);
            Vector3 outward = L.PalisadeNormal(theta);
            Quaternion rot = Quaternion.LookRotation(outward, Vector3.up);
            Vector3 right = rot * Vector3.right;
            Vector3 fwd = rot * Vector3.forward;

            const float w = 3.2f;
            const float deckY = 4.2f;
            const float roofY = 6.3f;

            foreach (float sx in new[] { -1f, 1f })
            {
                foreach (float sz in new[] { -1f, 1f })
                {
                    Vector3 p = center + right * (sx * (w * 0.45f)) + fwd * (sz * (w * 0.45f));
                    bark.Cylinder(p, Vector3.up, 0.18f, 0.15f, roofY, 7);
                }
            }

            // Cross braces on stilts & platform deck.
            timber.Box(center + Vector3.up * 2.1f, new Vector3(w, 0.16f, 0.16f), rot);
            timber.Box(center + Vector3.up * (deckY - 0.1f), new Vector3(w + 0.4f, 0.24f, w + 0.4f), rot);
            wood.Box(center + Vector3.up * (deckY + 0.55f) + fwd * (w * 0.5f + 0.08f), new Vector3(w + 0.3f, 1.05f, 0.16f), rot);
            wood.Box(center + Vector3.up * (deckY + 0.55f) - fwd * (w * 0.5f + 0.08f), new Vector3(w + 0.3f, 1.05f, 0.16f), rot);
            wood.Box(center + Vector3.up * (deckY + 0.55f) + right * (w * 0.5f + 0.08f), new Vector3(0.16f, 1.05f, w + 0.3f), rot);
            wood.Box(center + Vector3.up * (deckY + 0.55f) - right * (w * 0.5f + 0.08f), new Vector3(0.16f, 1.05f, w + 0.3f), rot);
            AddGableRoof(wood, timber, center + Vector3.up * roofY, right, fwd, w + 0.9f, w + 0.9f, 1.45f, 0.14f, ridgeAlongX: true);
            _colWood.Box(center + Vector3.up * 2.2f, new Vector3(w, 4.4f, w), rot);
        }

        // ------------------------------------------------------------------ stone church & walled graveyard

        private void BuildChurchAndGraveyard(System.Random random)
        {
            MeshBuilder stone = Mesh(Part.StoneWall);
            MeshBuilder slate = Mesh(Part.RoofSlate);
            MeshBuilder timber = Mesh(Part.Timber);
            MeshBuilder opening = Mesh(Part.Opening);
            MeshBuilder iron = Mesh(Part.Iron);

            Vector3 c = L.ChurchCenter;
            // Oriented slightly angled like the reference image (west bell tower, nave pointing ESE).
            Quaternion rot = Quaternion.Euler(0f, 12f, 0f);
            Vector3 X = rot * Vector3.right;   // along nave (west → east)
            Vector3 Z = rot * Vector3.forward; // across nave (south → north)

            // ---- Nave ----
            const float naveLen = 11.2f;
            const float naveW = 6.8f;
            const float naveWallH = 5.2f;
            const float naveRoofH = 3.3f;
            Vector3 naveCenter = c + X * 0.6f;

            stone.Box(naveCenter + Vector3.up * (naveWallH * 0.5f), new Vector3(naveLen, naveWallH, naveW), rot);
            _colStone.Box(naveCenter + Vector3.up * (naveWallH * 0.5f), new Vector3(naveLen, naveWallH, naveW), rot);

            // Gable end stone triangles + pitched slate roof.
            stone.Prism(naveCenter + Vector3.up * naveWallH - X * (naveLen * 0.5f), Z, X, naveW * 0.5f, naveRoofH, naveLen);
            AddGableRoof(slate, timber, naveCenter + Vector3.up * naveWallH, X, Z, naveLen + 0.9f, naveW + 0.9f, naveRoofH + 0.25f, 0.2f, ridgeAlongX: true);

            // Stone buttresses & narrow gothic arched windows along both sides of the nave.
            for (int i = -1; i <= 1; i++)
            {
                float bx = i * 3.4f;
                foreach (float sz in new[] { -1f, 1f })
                {
                    Vector3 bp = naveCenter + X * bx + Z * (sz * (naveW * 0.5f + 0.28f));
                    stone.Box(bp + Vector3.up * 2.1f, new Vector3(0.62f, 4.2f, 0.56f), rot);
                    stone.Box(bp + Vector3.up * 4.35f, new Vector3(0.55f, 0.35f, 0.45f), rot);

                    // Narrow arched window between buttresses.
                    if (i < 1)
                    {
                        Vector3 wp = naveCenter + X * (bx + 1.7f) + Z * (sz * (naveW * 0.5f + 0.03f));
                        opening.Arch(wp + Vector3.up * 1.9f, sz > 0f ? -X : X, sz * Z, 0.72f, 1.95f, 8);
                    }
                }
            }

            // ---- Lower Eastern Chancel ----
            Vector3 chancelCenter = naveCenter + X * (naveLen * 0.5f + 2.1f);
            const float chLen = 4.2f, chW = 4.6f, chWallH = 3.8f, chRoofH = 2.2f;
            stone.Box(chancelCenter + Vector3.up * (chWallH * 0.5f), new Vector3(chLen, chWallH, chW), rot);
            stone.Prism(chancelCenter + Vector3.up * chWallH - X * (chLen * 0.5f), Z, X, chW * 0.5f, chRoofH, chLen);
            AddGableRoof(slate, timber, chancelCenter + Vector3.up * chWallH, X, Z, chLen + 0.6f, chW + 0.8f, chRoofH + 0.2f, 0.18f, ridgeAlongX: true);
            _colStone.Box(chancelCenter + Vector3.up * (chWallH * 0.5f), new Vector3(chLen, chWallH, chW), rot);

            // ---- Western Square Bell Tower + Slate Spire ----
            const float towerW = 4.4f;
            const float towerH = 10.6f;
            const float spireH = 4.4f;
            Vector3 towerCenter = naveCenter - X * (naveLen * 0.5f + towerW * 0.42f);

            stone.Box(towerCenter + Vector3.up * (towerH * 0.5f), new Vector3(towerW, towerH, towerW), rot);
            // Stepped stone cornice & corner pilasters.
            stone.Box(towerCenter + Vector3.up * (towerH - 0.18f), new Vector3(towerW + 0.36f, 0.36f, towerW + 0.36f), rot);
            stone.Box(towerCenter + Vector3.up * 5.2f, new Vector3(towerW + 0.24f, 0.24f, towerW + 0.24f), rot);
            // Pyramidal slate roof + iron cross atop the spire.
            slate.Pyramid(towerCenter + Vector3.up * towerH, towerW + 0.55f, towerW + 0.55f, spireH, rot);
            Vector3 spireTop = towerCenter + Vector3.up * (towerH + spireH);
            iron.Box(spireTop + Vector3.up * 0.55f, new Vector3(0.08f, 1.15f, 0.08f), rot);
            iron.Box(spireTop + Vector3.up * 0.78f, new Vector3(0.55f, 0.08f, 0.08f), rot);

            // Belfry louvre arch openings on all 4 faces + main arched west entrance door.
            opening.Arch(towerCenter - X * (towerW * 0.5f + 0.03f) + Vector3.up * 0.1f, Z, -X, 1.55f, 2.7f, 10);
            foreach (Vector3 dir in new[] { X, -X, Z, -Z })
            {
                Vector3 side = Vector3.Cross(Vector3.up, dir);
                opening.Arch(towerCenter + dir * (towerW * 0.5f + 0.03f) + Vector3.up * 7.6f, side, dir, 0.95f, 1.85f, 8);
            }

            _colStone.Box(towerCenter + Vector3.up * (towerH * 0.5f), new Vector3(towerW, towerH, towerW), rot);

            // ---- Curved Low Stone Churchyard Wall + Arched Gateway + Gravestones ----
            const float wallRx = 12.8f, wallRz = 9.0f;
            const int wallSegs = 40;
            const float gateAngleDeg = -132f; // facing SW toward the market square
            for (int i = 0; i < wallSegs; i++)
            {
                float a0 = i * Mathf.PI * 2f / wallSegs;
                float a1 = (i + 1) * Mathf.PI * 2f / wallSegs;
                float mid = (a0 + a1) * 0.5f;
                if (Mathf.Abs(Mathf.DeltaAngle(mid * Mathf.Rad2Deg, gateAngleDeg)) < 9f)
                {
                    continue;
                }

                Vector3 p0 = c + new Vector3(wallRx * Mathf.Cos(a0), 0f, wallRz * Mathf.Sin(a0));
                Vector3 p1 = c + new Vector3(wallRx * Mathf.Cos(a1), 0f, wallRz * Mathf.Sin(a1));
                Vector3 dir = (p1 - p0).normalized;
                Vector3 n = new Vector3(dir.z, 0f, -dir.x);
                float len = Vector3.Distance(p0, p1) + 0.12f;
                Quaternion wRot = Quaternion.LookRotation(n, Vector3.up);
                Vector3 midP = (p0 + p1) * 0.5f;
                stone.Box(midP + Vector3.up * 0.58f, new Vector3(len, 1.16f, 0.52f), wRot);
                _colStone.Box(midP + Vector3.up * 0.58f, new Vector3(len, 1.16f, 0.56f), wRot);
            }

            // Stone arched churchyard gate facing the market square.
            float ga = gateAngleDeg * Mathf.Deg2Rad;
            Vector3 gateP = c + new Vector3(wallRx * Mathf.Cos(ga), 0f, wallRz * Mathf.Sin(ga));
            Vector3 gateOut = new Vector3(Mathf.Cos(ga) / wallRx, 0f, Mathf.Sin(ga) / wallRz).normalized;
            Quaternion gateRot = Quaternion.LookRotation(gateOut, Vector3.up);
            Vector3 gateR = gateRot * Vector3.right;
            stone.Box(gateP - gateR * 1.35f + Vector3.up * 1.25f, new Vector3(0.65f, 2.5f, 0.72f), gateRot);
            stone.Box(gateP + gateR * 1.35f + Vector3.up * 1.25f, new Vector3(0.65f, 2.5f, 0.72f), gateRot);
            stone.Box(gateP + Vector3.up * 2.55f, new Vector3(3.4f, 0.55f, 0.76f), gateRot);
            _colStone.Box(gateP - gateR * 1.35f + Vector3.up * 1.25f, new Vector3(0.7f, 2.5f, 0.76f), gateRot);
            _colStone.Box(gateP + gateR * 1.35f + Vector3.up * 1.25f, new Vector3(0.7f, 2.5f, 0.76f), gateRot);

            // Weathered gravestones dotted across the southern & eastern churchyard lawn.
            for (int i = 0; i < 24; i++)
            {
                float gx = c.x - 4f + (float)random.NextDouble() * 14f;
                float gz = c.z - 6.8f + (float)random.NextDouble() * 6.2f;
                // Keep clear of the church walls and entrance path.
                Vector3 local = Quaternion.Inverse(rot) * (new Vector3(gx, 0f, gz) - naveCenter);
                if (Mathf.Abs(local.x) < 6.8f && Mathf.Abs(local.z) < 4.5f)
                {
                    continue;
                }

                float dx = (gx - c.x) / (wallRx - 1.2f);
                float dz = (gz - c.z) / (wallRz - 1.2f);
                if (dx * dx + dz * dz > 0.88f)
                {
                    continue;
                }

                float gh = 0.65f + (float)random.NextDouble() * 0.48f;
                float gw = 0.36f + (float)random.NextDouble() * 0.16f;
                Quaternion gRot = Quaternion.Euler(((float)random.NextDouble() - 0.5f) * 8f,
                    12f + ((float)random.NextDouble() - 0.5f) * 18f, ((float)random.NextDouble() - 0.5f) * 7f);
                stone.Box(new Vector3(gx, gh * 0.48f, gz), new Vector3(gw, gh, 0.14f), gRot);
            }
        }

        // ------------------------------------------------------------------ medieval houses & key buildings

        private enum RoofKind { Thatch, ClayTile, ClayDark, Slate }
        private enum WallKind { Plaster, PlasterWarm, Stone, WoodBarn }

        private readonly struct HouseSpec
        {
            public readonly float X, Z, Yaw, Width, Depth, WallH, RoofH;
            public readonly WallKind Wall;
            public readonly RoofKind Roof;
            public readonly bool Chimney;
            public readonly bool Smoke;
            public readonly bool TwoStory;

            public HouseSpec(float x, float z, float yaw, float w, float d, float wallH, float roofH,
                WallKind wall, RoofKind roof, bool chimney = false, bool smoke = false, bool twoStory = false)
            {
                X = x; Z = z; Yaw = yaw; Width = w; Depth = d; WallH = wallH; RoofH = roofH;
                Wall = wall; Roof = roof; Chimney = chimney; Smoke = smoke; TwoStory = twoStory;
            }
        }

        private void BuildHouses(System.Random random)
        {
            // ---- 1. SE Large L-Shaped Tavern / Inn (foreground-right of market square) ----
            BuildHouse(new HouseSpec(17.5f, -11.5f, -12f, 11.5f, 6.2f, 3.6f, 2.7f, WallKind.Plaster, RoofKind.ClayTile, chimney: true, smoke: true));
            BuildHouse(new HouseSpec(21.6f, -16.8f, 78f, 8.8f, 5.4f, 3.3f, 2.4f, WallKind.PlasterWarm, RoofKind.ClayTile));
            BuildTavernVeranda(new Vector3(13.8f, 0f, -14.8f), -12f);

            // ---- 2. SW Large L-Shaped Farmhouse / Hall (foreground-left of market square) ----
            BuildHouse(new HouseSpec(-17.8f, -9.8f, 22f, 11.2f, 5.8f, 3.4f, 2.8f, WallKind.PlasterWarm, RoofKind.Thatch, chimney: true, smoke: true));
            BuildHouse(new HouseSpec(-22.2f, -14.8f, -68f, 7.8f, 5.2f, 3.1f, 2.5f, WallKind.Plaster, RoofKind.Thatch));

            // ---- 3. NW Tall Stone-Gabled Merchant House (right at NW edge of market square, matches image!) ----
            BuildHouse(new HouseSpec(-11.2f, 14.8f, -24f, 6.4f, 8.4f, 5.2f, 3.1f, WallKind.Stone, RoofKind.ClayDark, chimney: true, twoStory: true));

            // ---- 4. Curated village ring of houses, cottages and barns (zero overlaps with square or roads) ----
            var specs = new[]
            {
                // South-center cottage & timber barn flanking SW / SE roads
                new HouseSpec(-5.5f, -25.5f, 18f, 8.2f, 5.2f, 2.9f, 2.4f, WallKind.Plaster, RoofKind.Thatch),
                new HouseSpec(2.8f, -18.5f, -15f, 6.2f, 4.8f, 2.8f, 2.2f, WallKind.WoodBarn, RoofKind.Thatch),

                // West quarter (clay tiles + thatch, 2-story gabled townhouses + outer barns)
                new HouseSpec(-19.5f, 3.5f, 14f, 7.6f, 5.4f, 4.4f, 2.6f, WallKind.Plaster, RoofKind.ClayTile, chimney: true, twoStory: true),
                new HouseSpec(-27.0f, -1.5f, 78f, 7.4f, 5.0f, 3.2f, 2.5f, WallKind.PlasterWarm, RoofKind.ClayDark),
                new HouseSpec(-29.5f, 9.5f, 28f, 8.2f, 5.2f, 3.1f, 2.5f, WallKind.Plaster, RoofKind.Thatch),
                new HouseSpec(-34.2f, -13.5f, -35f, 7.6f, 4.8f, 2.7f, 2.2f, WallKind.WoodBarn, RoofKind.Thatch),
                new HouseSpec(-36.5f, 2.5f, 86f, 6.8f, 4.6f, 2.6f, 2.1f, WallKind.WoodBarn, RoofKind.Thatch),

                // North-West & North quarter encircling the north arc
                new HouseSpec(-19.0f, 14.2f, -10f, 7.2f, 5.0f, 4.2f, 2.5f, WallKind.PlasterWarm, RoofKind.ClayTile, twoStory: true),
                new HouseSpec(-25.5f, 21.0f, 38f, 7.4f, 4.8f, 3.0f, 2.4f, WallKind.Plaster, RoofKind.Thatch, chimney: true, smoke: true),
                new HouseSpec(-14.5f, 26.8f, 12f, 7.8f, 5.2f, 3.2f, 2.4f, WallKind.PlasterWarm, RoofKind.ClayDark),
                new HouseSpec(-5.0f, 22.8f, -16f, 7.2f, 5.0f, 4.1f, 2.5f, WallKind.Plaster, RoofKind.Thatch, chimney: true, twoStory: true),
                new HouseSpec(-6.5f, 32.5f, 6f, 8.0f, 5.0f, 3.1f, 2.4f, WallKind.Plaster, RoofKind.ClayTile),
                new HouseSpec(3.2f, 32.8f, -12f, 7.0f, 4.8f, 3.0f, 2.3f, WallKind.PlasterWarm, RoofKind.ClayDark),

                // East & South-East quarter (toward bridge and riverside)
                new HouseSpec(24.5f, 8.2f, -22f, 7.4f, 5.0f, 3.0f, 2.4f, WallKind.Plaster, RoofKind.Thatch),
                new HouseSpec(33.5f, 13.5f, 16f, 7.2f, 4.8f, 3.1f, 2.4f, WallKind.PlasterWarm, RoofKind.ClayTile),
                new HouseSpec(32.5f, 25.2f, -35f, 7.6f, 5.0f, 3.2f, 2.5f, WallKind.Plaster, RoofKind.ClayDark, chimney: true),
                new HouseSpec(34.5f, -9.5f, 72f, 7.8f, 4.8f, 2.8f, 2.3f, WallKind.WoodBarn, RoofKind.Thatch),
                new HouseSpec(27.5f, -22.5f, 45f, 6.2f, 4.4f, 2.6f, 2.0f, WallKind.WoodBarn, RoofKind.Thatch),
                // Small perimeter lean-tos & cottages tucked along the inner palisade (as in reference)
                new HouseSpec(-25.5f, -31.0f, 34f, 5.2f, 3.6f, 2.3f, 1.6f, WallKind.WoodBarn, RoofKind.Thatch),
                new HouseSpec( 35.5f, -20.0f, 58f, 5.4f, 3.8f, 2.4f, 1.7f, WallKind.WoodBarn, RoofKind.Thatch),
                new HouseSpec( 22.0f,  34.5f, -24f, 6.2f, 4.4f, 2.8f, 2.1f, WallKind.Plaster, RoofKind.Thatch),
                new HouseSpec(-31.5f,  23.5f, 48f, 5.6f, 4.0f, 2.5f, 1.9f, WallKind.WoodBarn, RoofKind.ClayDark),
            };

            foreach (HouseSpec spec in specs)
            {
                BuildHouse(spec);
            }
        }

        private void BuildHouse(HouseSpec h)
        {
            Quaternion rot = Quaternion.Euler(0f, h.Yaw, 0f);
            Vector3 c = new Vector3(h.X, 0f, h.Z);
            Vector3 X = rot * Vector3.right;
            Vector3 Z = rot * Vector3.forward;

            MeshBuilder wall = Mesh(h.Wall switch
            {
                WallKind.PlasterWarm => Part.PlasterWarm,
                WallKind.Stone => Part.StoneWall,
                WallKind.WoodBarn => Part.WoodPlanks,
                _ => Part.Plaster,
            });
            MeshBuilder roof = Mesh(h.Roof switch
            {
                RoofKind.ClayTile => Part.RoofTile,
                RoofKind.ClayDark => Part.RoofTileDark,
                RoofKind.Slate => Part.RoofSlate,
                _ => Part.RoofThatch,
            });
            MeshBuilder timber = Mesh(Part.Timber);
            MeshBuilder stone = Mesh(Part.StoneWall);
            MeshBuilder opening = Mesh(Part.Opening);

            // Stone masonry plinth foundation.
            const float plinthH = 0.55f;
            stone.Box(c + Vector3.up * (plinthH * 0.5f), new Vector3(h.Width + 0.16f, plinthH, h.Depth + 0.16f), rot);

            // Main wall volume + gable end triangles.
            float bodyH = h.WallH - plinthH;
            wall.Box(c + Vector3.up * (plinthH + bodyH * 0.5f), new Vector3(h.Width, bodyH, h.Depth), rot);
            wall.Prism(c + Vector3.up * h.WallH - X * (h.Width * 0.5f), Z, X, h.Depth * 0.5f, h.RoofH, h.Width);

            // Authentic half-timbered framing beams (corner posts, horizontal sills/plates, studs, diagonal braces).
            if (h.Wall != WallKind.Stone)
            {
                const float beam = 0.16f;
                const float outOff = 0.03f;
                foreach (float sx in new[] { -1f, 1f })
                {
                    foreach (float sz in new[] { -1f, 1f })
                    {
                        Vector3 corner = c + X * (sx * (h.Width * 0.5f + outOff)) + Z * (sz * (h.Depth * 0.5f + outOff));
                        timber.Box(corner + Vector3.up * (plinthH + bodyH * 0.5f), new Vector3(beam, bodyH + 0.05f, beam), rot);
                    }
                }

                // Horizontal timber belts along front & back walls.
                float[] heights = h.TwoStory
                    ? new[] { plinthH + 0.08f, plinthH + bodyH * 0.48f, h.WallH - 0.08f }
                    : new[] { plinthH + 0.08f, h.WallH - 0.08f };
                foreach (float y in heights)
                {
                    foreach (float sz in new[] { -1f, 1f })
                    {
                        timber.Box(c + Z * (sz * (h.Depth * 0.5f + outOff)) + Vector3.up * y,
                            new Vector3(h.Width + beam, beam, beam), rot);
                    }

                    foreach (float sx in new[] { -1f, 1f })
                    {
                        timber.Box(c + X * (sx * (h.Width * 0.5f + outOff)) + Vector3.up * y,
                            new Vector3(beam, beam, h.Depth + beam), rot);
                    }
                }

                // Vertical studs & diagonal corner braces along the long walls.
                int bays = Mathf.Max(3, Mathf.RoundToInt(h.Width / 1.9f));
                for (int b = 1; b < bays; b++)
                {
                    float lx = -h.Width * 0.5f + h.Width * b / bays;
                    foreach (float sz in new[] { -1f, 1f })
                    {
                        timber.Box(c + X * lx + Z * (sz * (h.Depth * 0.5f + outOff)) + Vector3.up * (plinthH + bodyH * 0.5f),
                            new Vector3(beam * 0.85f, bodyH, beam * 0.85f), rot);
                    }
                }

                // Gable vertical king-post & collar tie on both gable ends.
                foreach (float sx in new[] { -1f, 1f })
                {
                    Vector3 gBase = c + X * (sx * (h.Width * 0.5f + outOff)) + Vector3.up * h.WallH;
                    timber.Box(gBase + Vector3.up * (h.RoofH * 0.48f), new Vector3(beam * 0.8f, h.RoofH * 0.92f, beam * 0.8f), rot);
                    timber.Box(gBase + Vector3.up * (h.RoofH * 0.46f), new Vector3(beam * 0.8f, beam * 0.8f, h.Depth * 0.52f), rot);
                }
            }

            // Overhanging pitched gable roof with ridge beam & bargeboards.
            float overhang = h.Roof == RoofKind.Thatch ? 0.55f : 0.42f;
            float roofThick = h.Roof == RoofKind.Thatch ? 0.34f : 0.18f;
            AddGableRoof(roof, timber, c + Vector3.up * h.WallH, X, Z, h.Width + overhang * 2f, h.Depth + overhang * 2f,
                h.RoofH + 0.15f, roofThick, ridgeAlongX: true);

            // Recessed timber-framed front doorway + dark shuttered windows.
            Vector3 doorPos = c - Z * (h.Depth * 0.5f + 0.03f);
            opening.Box(doorPos + Vector3.up * 1.15f, new Vector3(1.1f, 2.2f, 0.08f), rot);
            timber.Box(doorPos - X * 0.6f + Vector3.up * 1.15f, new Vector3(0.14f, 2.3f, 0.16f), rot);
            timber.Box(doorPos + X * 0.6f + Vector3.up * 1.15f, new Vector3(0.14f, 2.3f, 0.16f), rot);
            timber.Box(doorPos + Vector3.up * 2.28f, new Vector3(1.36f, 0.16f, 0.18f), rot);

            // Windows on both long facades (two rows if two-story).
            int winCount = Mathf.Max(2, Mathf.FloorToInt(h.Width / 3.0f));
            for (int w = 0; w < winCount; w++)
            {
                float wx = -h.Width * 0.34f + (winCount > 1 ? h.Width * 0.68f * w / (winCount - 1) : 0f);
                if (Mathf.Abs(wx) < 1.0f) continue; // don't overlap front door
                foreach (float sz in new[] { -1f, 1f })
                {
                    AddWindow(opening, timber, c + X * wx + Z * (sz * (h.Depth * 0.5f + 0.04f)) + Vector3.up * 1.85f, rot);
                    if (h.TwoStory)
                    {
                        AddWindow(opening, timber, c + X * wx + Z * (sz * (h.Depth * 0.5f + 0.04f)) + Vector3.up * (h.WallH - 0.95f), rot);
                    }
                }
            }

            // Stone chimney rising through the roof slope.
            if (h.Chimney)
            {
                float chH = h.WallH + h.RoofH + 1.15f;
                Vector3 chPos = c + X * (h.Width * 0.28f) + Z * (h.Depth * 0.18f);
                stone.Box(chPos + Vector3.up * (chH * 0.5f), new Vector3(0.95f, chH, 0.95f), rot);
                stone.Box(chPos + Vector3.up * (chH + 0.08f), new Vector3(1.12f, 0.18f, 1.12f), rot);
                if (h.Smoke)
                {
                    _chimneyTops.Add(chPos + Vector3.up * (chH + 0.2f));
                }
            }

            // House collider (wood for timber/plaster houses, stone for stone houses).
            MeshBuilder col = h.Wall == WallKind.Stone ? _colStone : _colWood;
            col.Box(c + Vector3.up * ((h.WallH + h.RoofH * 0.5f) * 0.5f),
                new Vector3(h.Width + 0.2f, h.WallH + h.RoofH * 0.5f, h.Depth + 0.2f), rot);
        }

        private void AddWindow(MeshBuilder opening, MeshBuilder timber, Vector3 pos, Quaternion rot)
        {
            opening.Box(pos, new Vector3(0.76f, 0.86f, 0.08f), rot);
            timber.Box(pos + Vector3.down * 0.45f, new Vector3(0.94f, 0.1f, 0.18f), rot);
            timber.Box(pos + Vector3.up * 0.45f, new Vector3(0.94f, 0.1f, 0.14f), rot);
            timber.Box(pos, new Vector3(0.06f, 0.86f, 0.11f), rot);
            timber.Box(pos, new Vector3(0.76f, 0.06f, 0.11f), rot);
        }

        private void BuildTavernVeranda(Vector3 center, float yaw)
        {
            Quaternion rot = Quaternion.Euler(0f, yaw, 0f);
            Vector3 X = rot * Vector3.right;
            Vector3 Z = rot * Vector3.forward;
            MeshBuilder cloth = Mesh(Part.ClothCream);
            MeshBuilder wood = Mesh(Part.WoodPlanks);
            MeshBuilder timber = Mesh(Part.Timber);
            MeshBuilder stone = Mesh(Part.StoneWall);

            // Sloped canvas awning over the tavern terrace.
            const float w = 5.4f, d = 3.2f;
            for (int i = -1; i <= 1; i++)
            {
                timber.Box(center + X * (i * 2.4f) - Z * (d * 0.45f) + Vector3.up * 1.25f, new Vector3(0.14f, 2.5f, 0.14f), rot);
            }

            Vector3 a0 = center - X * (w * 0.5f) + Z * (d * 0.5f) + Vector3.up * 2.95f;
            Vector3 a1 = center + X * (w * 0.5f) + Z * (d * 0.5f) + Vector3.up * 2.95f;
            Vector3 a2 = center + X * (w * 0.5f) - Z * (d * 0.5f) + Vector3.up * 2.35f;
            Vector3 a3 = center - X * (w * 0.5f) - Z * (d * 0.5f) + Vector3.up * 2.35f;
            Vector3 n = Vector3.Cross(a1 - a0, a3 - a0).normalized;
            cloth.Quad(a0, a1, a2, a3, n);
            cloth.Quad(a0, a3, a2, a1, -n);

            // Two wooden trestle dining tables & benches under the porch.
            foreach (float tx in new[] { -1.35f, 1.35f })
            {
                Vector3 tp = center + X * tx;
                wood.Box(tp + Vector3.up * 0.78f, new Vector3(1.7f, 0.08f, 0.85f), rot);
                timber.Box(tp - X * 0.65f + Vector3.up * 0.38f, new Vector3(0.12f, 0.76f, 0.72f), rot);
                timber.Box(tp + X * 0.65f + Vector3.up * 0.38f, new Vector3(0.12f, 0.76f, 0.72f), rot);
                wood.Box(tp + Z * 0.68f + Vector3.up * 0.44f, new Vector3(1.6f, 0.07f, 0.3f), rot);
                wood.Box(tp - Z * 0.68f + Vector3.up * 0.44f, new Vector3(1.6f, 0.07f, 0.3f), rot);
            }

            // Low stone tavern courtyard wall framing the dining terrace (seen in reference).
            stone.Box(center - Z * (d * 0.5f + 1.2f) + Vector3.up * 0.45f, new Vector3(w + 1.8f, 0.9f, 0.45f), rot);
            _colStone.Box(center - Z * (d * 0.5f + 1.2f) + Vector3.up * 0.45f, new Vector3(w + 1.8f, 0.9f, 0.48f), rot);
        }

        // ------------------------------------------------------------------ market square: stalls, well, carts, villagers

        private void BuildMarketSquare(System.Random random)
        {
            MeshBuilder wood = Mesh(Part.WoodPlanks);
            MeshBuilder timber = Mesh(Part.Timber);
            MeshBuilder stone = Mesh(Part.StoneWall);
            MeshBuilder iron = Mesh(Part.Iron);

            // Nine wooden market stalls ringing the perimeter of the central square (central r < 10.5 m kept clear!).
            var stalls = new (float x, float z, float yaw, Part canopy)[]
            {
                (-11.8f, -2.5f,  84f, Part.ClothCream),
                (-11.4f,  3.2f,  98f, Part.ClothRed),
                ( -7.8f,  9.2f, 152f, Part.ClothOchre),
                ( -2.2f, 10.8f, 178f, Part.ClothCream),
                (  4.5f, 10.4f, -162f, Part.ClothRed),
                ( 10.6f,  6.2f, -114f, Part.ClothCream),
                ( 11.4f, -0.5f, -88f, Part.ClothOchre),
                (  9.2f, -6.8f, -44f, Part.ClothCream),
                ( -8.6f, -8.2f,  42f, Part.ClothOchre),
            };

            foreach ((float x, float z, float yaw, Part canopy) in stalls)
            {
                BuildMarketStall(new Vector3(x, 0f, z), yaw, canopy, random);
            }

            // Stone-rimmed village well on the NE edge of the square.
            BuildWell(new Vector3(8.5f, 0f, 11.8f), stone, timber, wood);

            // Three wooden medieval supply carts parked near square edges & roads (outside combat clearing).
            BuildCart(new Vector3(-11.5f, 0f, -12.8f), 32f, wood, timber, iron);
            BuildCart(new Vector3(6.8f, 0f, -21.2f), -18f, wood, timber, iron);
            BuildCart(new Vector3(-2.5f, 0f, 15.2f), 105f, wood, timber, iron);

            // Barrel & crate clusters beside houses and tavern.
            Vector3[] clusters =
            {
                new Vector3(11.8f, 0f, -10.2f),
                new Vector3(-12.5f, 0f, -6.5f),
                new Vector3(-13.8f, 0f, 7.8f),
                new Vector3(14.8f, 0f, 3.8f),
                new Vector3(23.5f, 0f, 2.5f),
            };
            foreach (Vector3 cl in clusters)
            {
                AddBarrel(cl, wood, iron);
                AddBarrel(cl + new Vector3(0.75f, 0f, 0.25f), wood, iron);
                wood.Box(cl + new Vector3(-0.7f, 0.38f, 0.45f), new Vector3(0.78f, 0.76f, 0.78f), Quaternion.Euler(0f, 18f, 0f));
                _colWood.Box(cl + Vector3.up * 0.45f, new Vector3(2.2f, 0.95f, 1.5f));
            }
        }

        private void BuildMarketStall(Vector3 pos, float yaw, Part canopyPart, System.Random random)
        {
            Quaternion rot = Quaternion.Euler(0f, yaw, 0f);
            Vector3 X = rot * Vector3.right;
            Vector3 Z = rot * Vector3.forward;
            MeshBuilder wood = Mesh(Part.WoodPlanks);
            MeshBuilder timber = Mesh(Part.Timber);
            MeshBuilder cloth = Mesh(canopyPart);
            MeshBuilder sack = Mesh(Part.ClothCream);
            MeshBuilder iron = Mesh(Part.Iron);

            const float w = 3.1f, d = 1.6f;
            // Four corner posts (taller at back, lower at front so awning slopes outward).
            foreach (float sx in new[] { -1f, 1f })
            {
                timber.Box(pos + X * (sx * (w * 0.48f)) - Z * (d * 0.46f) + Vector3.up * 1.25f, new Vector3(0.11f, 2.5f, 0.11f), rot);
                timber.Box(pos + X * (sx * (w * 0.48f)) + Z * (d * 0.46f) + Vector3.up * 1.05f, new Vector3(0.11f, 2.1f, 0.11f), rot);
            }

            // Wooden counter table & front skirt.
            wood.Box(pos + Vector3.up * 0.86f, new Vector3(w, 0.09f, d * 0.82f), rot);
            wood.Box(pos + Z * (d * 0.36f) + Vector3.up * 0.43f, new Vector3(w - 0.12f, 0.84f, 0.08f), rot);

            // Sloped linen canopy.
            Vector3 c0 = pos - X * (w * 0.54f) - Z * (d * 0.56f) + Vector3.up * 2.52f;
            Vector3 c1 = pos + X * (w * 0.54f) - Z * (d * 0.56f) + Vector3.up * 2.52f;
            Vector3 c2 = pos + X * (w * 0.54f) + Z * (d * 0.62f) + Vector3.up * 2.08f;
            Vector3 c3 = pos - X * (w * 0.54f) + Z * (d * 0.62f) + Vector3.up * 2.08f;
            Vector3 n = Vector3.Cross(c1 - c0, c3 - c0).normalized;
            cloth.Quad(c0, c1, c2, c3, n);
            cloth.Quad(c0, c3, c2, c1, -n);

            // Goods on counter (crates, plump burlap sacks) + barrel beside stall.
            wood.Box(pos - X * 0.8f + Vector3.up * 1.12f, new Vector3(0.55f, 0.42f, 0.48f), rot * Quaternion.Euler(0f, 12f, 0f));
            sack.Ellipsoid(pos + X * 0.55f + Vector3.up * 1.08f, new Vector3(0.32f, 0.22f, 0.26f), 4, 7);
            sack.Ellipsoid(pos + X * 0.95f + Vector3.up * 1.06f, new Vector3(0.26f, 0.20f, 0.24f), 4, 7);
            if (random.NextDouble() > 0.35)
            {
                AddBarrel(pos + X * (w * 0.5f + 0.45f), wood, iron);
            }

            _colWood.Box(pos + Vector3.up * 1.1f, new Vector3(w + 0.1f, 2.2f, d + 0.1f), rot);
        }

        private void BuildWell(Vector3 pos, MeshBuilder stone, MeshBuilder timber, MeshBuilder wood)
        {
            stone.Cylinder(pos, Vector3.up, 1.05f, 1.02f, 0.92f, 12);
            Mesh(Part.Opening).Cylinder(pos + Vector3.up * 0.05f, Vector3.up, 0.72f, 0.72f, 0.89f, 12);
            timber.Box(pos + new Vector3(-0.95f, 1.4f, 0f), new Vector3(0.14f, 2.4f, 0.14f));
            timber.Box(pos + new Vector3(0.95f, 1.4f, 0f), new Vector3(0.14f, 2.4f, 0.14f));
            AddGableRoof(wood, timber, pos + Vector3.up * 2.5f, Vector3.right, Vector3.forward, 2.3f, 2.1f, 0.85f, 0.1f, ridgeAlongX: true);
            _colStone.Cylinder(pos, Vector3.up, 1.08f, 1.08f, 2.5f, 10);
        }

        private void BuildCart(Vector3 pos, float yaw, MeshBuilder wood, MeshBuilder timber, MeshBuilder iron)
        {
            Quaternion rot = Quaternion.Euler(0f, yaw, 0f);
            Vector3 X = rot * Vector3.right;
            Vector3 Z = rot * Vector3.forward;

            // Plank bed & slatted cargo rails.
            wood.Box(pos + Vector3.up * 0.76f, new Vector3(1.55f, 0.12f, 2.85f), rot);
            foreach (float sx in new[] { -1f, 1f })
            {
                wood.Box(pos + X * (sx * 0.76f) + Vector3.up * 1.16f, new Vector3(0.08f, 0.68f, 2.85f), rot);
                // Pulling shafts extending forward.
                timber.Box(pos + X * (sx * 0.45f) + Z * 2.15f + Vector3.up * 0.62f, new Vector3(0.09f, 0.09f, 1.7f),
                    rot * Quaternion.Euler(10f, 0f, 0f));
            }

            wood.Box(pos - Z * 1.4f + Vector3.up * 1.16f, new Vector3(1.55f, 0.68f, 0.08f), rot);

            // Four iron-rimmed spoked wheels.
            foreach (float sx in new[] { -1f, 1f })
            {
                foreach (float sz in new[] { -0.85f, 0.85f })
                {
                    Vector3 wc = pos + X * (sx * 0.92f) + Z * sz + Vector3.up * 0.56f;
                    AddSpokedWheel(wc, X, 0.56f, 0.1f, 8, timber, iron);
                }
            }

            // Cargo sacks inside cart.
            Mesh(Part.ClothCream).Ellipsoid(pos + Vector3.up * 1.05f - Z * 0.4f, new Vector3(0.45f, 0.28f, 0.55f), 4, 7);
            AddBarrel(pos + Z * 0.55f + Vector3.up * 0.82f, wood, iron, 0.75f);
            _colWood.Box(pos + Vector3.up * 0.85f, new Vector3(1.9f, 1.5f, 3.1f), rot);
        }

        private void AddBarrel(Vector3 basePos, MeshBuilder wood, MeshBuilder iron, float scale = 1f)
        {
            float h = 0.88f * scale, rEnd = 0.28f * scale, rMid = 0.34f * scale;
            wood.Cylinder(basePos, Vector3.up, rEnd, rMid, h * 0.5f, 10, caps: true);
            wood.Cylinder(basePos + Vector3.up * (h * 0.5f), Vector3.up, rMid, rEnd, h * 0.5f, 10, caps: true);
            iron.Cylinder(basePos + Vector3.up * (h * 0.2f), Vector3.up, rMid * 0.98f, rMid * 0.99f, 0.05f * scale, 10, caps: false);
            iron.Cylinder(basePos + Vector3.up * (h * 0.76f), Vector3.up, rMid * 0.99f, rMid * 0.98f, 0.05f * scale, 10, caps: false);
        }

        private static void AddSpokedWheel(Vector3 center, Vector3 axle, float radius, float width, int spokes,
            MeshBuilder wood, MeshBuilder iron)
        {
            axle.Normalize();
            Vector3 up = Mathf.Abs(axle.y) > 0.9f ? Vector3.forward : Vector3.up;
            Vector3 u = Vector3.Cross(axle, up).normalized;
            Vector3 v = Vector3.Cross(axle, u);

            wood.Cylinder(center - axle * (width * 0.65f), axle, radius * 0.22f, radius * 0.22f, width * 1.3f, 8);
            const int segs = 14;
            for (int i = 0; i < segs; i++)
            {
                float a0 = i * Mathf.PI * 2f / segs;
                float a1 = (i + 1) * Mathf.PI * 2f / segs;
                Vector3 p0 = center + (u * Mathf.Cos(a0) + v * Mathf.Sin(a0)) * radius;
                Vector3 p1 = center + (u * Mathf.Cos(a1) + v * Mathf.Sin(a1)) * radius;
                Vector3 seg = p1 - p0;
                Vector3 mid = (p0 + p1) * 0.5f;
                Vector3 radial = (mid - center).normalized;
                Quaternion q = Quaternion.LookRotation(seg.normalized, radial);
                wood.Box(mid - radial * 0.04f, new Vector3(width, 0.08f, seg.magnitude + 0.02f), q);
                iron.Box(mid + radial * 0.01f, new Vector3(width + 0.01f, 0.025f, seg.magnitude + 0.02f), q);
            }

            for (int i = 0; i < spokes; i++)
            {
                float a = i * Mathf.PI * 2f / spokes;
                Vector3 dir = u * Mathf.Cos(a) + v * Mathf.Sin(a);
                wood.Cylinder(center, dir, 0.03f, 0.026f, radius - 0.04f, 5, caps: false);
            }
        }

        private void BuildVillagers(System.Random random)
        {
            if (villagerPrefabs == null || villagerPrefabs.Length == 0)
            {
                return;
            }

            // Townsfolk standing naturally around market stalls, tavern veranda, church path and lanes.
            var spots = new (float x, float z, float yaw, int lookIndex)[]
            {
                (-10.1f, -2.2f,   78f, 0),
                ( -9.8f,  3.5f,  112f, 1),
                ( -6.8f,  7.9f,  160f, 2),
                ( -1.8f,  9.4f,  185f, 0),
                (  4.8f,  9.0f, -155f, 1),
                (  9.2f,  5.6f, -105f, 2),
                ( 10.0f, -0.4f,  -85f, 0),
                (  7.9f, -5.8f,  -45f, 1),
                ( -7.2f, -7.2f,   40f, 2),
                ( 12.6f, -14.2f,  25f, 0),
                ( 14.5f, -14.8f, -35f, 1),
                (  3.5f,  13.2f,  45f, 1),
                (  4.7f,  13.9f, -135f, 0),
                (-13.2f, -11.2f,  65f, 2),
                ( 26.8f,   3.2f,  85f, 0),
                ( 18.0f,   5.2f,  20f, 2),
            };

            // Subtle cloth warmth/value variations so repeated civilian models read as distinct townsfolk.
            Color[] tints =
            {
                Color.white,
                new Color(0.95f, 0.90f, 0.84f, 1f),
                new Color(0.88f, 0.92f, 0.96f, 1f),
                new Color(0.96f, 0.86f, 0.82f, 1f),
                new Color(0.90f, 0.94f, 0.86f, 1f),
            };

            var villagersRoot = new GameObject("Villagers") { hideFlags = HideFlags.DontSave };
            villagersRoot.transform.SetParent(_generated, false);
            var block = new MaterialPropertyBlock();

            for (int i = 0; i < spots.Length; i++)
            {
                (float x, float z, float yaw, int lookIndex) = spots[i];
                GameObject prefab = villagerPrefabs[lookIndex % villagerPrefabs.Length];
                if (prefab == null)
                {
                    continue;
                }

                float scale = 0.94f + (float)random.NextDouble() * 0.10f;
                GameObject go;
                if (Application.isPlaying)
                {
                    // Real slashable/killable fighter in Play Mode: CharacterController, motor, 11-bone
                    // hit zones, unarmed MeleeCombatant (W_Fists), HitReactions and TownVillagerBrain!
                    go = new GameObject($"Villager_{i + 1:00}");
                    go.transform.SetParent(villagersRoot.transform, false);
                    go.transform.SetPositionAndRotation(new Vector3(x, 0f, z), Quaternion.Euler(0f, yaw, 0f));
                    go.transform.localScale = Vector3.one;

                    var controller = go.AddComponent<CharacterController>();
                    controller.height = 1.8f;
                    controller.radius = 0.3f;
                    controller.center = new Vector3(0f, 0.9f, 0f);
                    controller.stepOffset = 0.35f;
                    controller.slopeLimit = 45f;
                    controller.skinWidth = 0.03f;
                    controller.minMoveDistance = 0f;

                    go.AddComponent<Health>();
                    MannequinFactory.Build(go, null, null, null);
                    var body = go.AddComponent<SoldierBody>();
                    body.Configure(new[] { prefab }, 0);

                    var eye = new GameObject("ViewAnchor").transform;
                    eye.SetParent(go.transform, false);
                    eye.localPosition = MannequinFactory.EyePosition;

                    var motor = go.AddComponent<FirstPersonMotor>();
                    motor.Configure(eye);

                    var weaponRig = new GameObject("WeaponRig").transform;
                    weaponRig.SetParent(eye, false);

                    go.AddComponent<Stamina>();
                    var combatant = go.AddComponent<MeleeCombatant>();
                    combatant.Configure(fistsWeapon, eye, weaponRig);
                    go.AddComponent<HitReactions>();

                    var brain = go.AddComponent<TownVillagerBrain>();
                    brain.Configure(transform, i, spots.Length, seed + (i + 1) * 97);

                    MarkDontSave(go);
                }
                else
                {
                    // Lightweight animated SagaBurst character in Edit Mode (no bare mannequin capsules in stills).
                    go = Instantiate(prefab, villagersRoot.transform);
                    go.name = $"Villager_{i + 1:00}";
                    MarkDontSave(go);
                    go.transform.SetPositionAndRotation(new Vector3(x, 0f, z), Quaternion.Euler(0f, yaw, 0f));
                    go.transform.localScale = Vector3.one * scale;
                }

                // Natural varied idle stance (works in edit-mode screenshots and animates in play mode).
                Animator animator = go.GetComponentInChildren<Animator>();
                if (animator != null)
                {
                    animator.cullingMode = Application.isPlaying
                        ? AnimatorCullingMode.AlwaysAnimate
                        : AnimatorCullingMode.CullUpdateTransforms;
                    animator.speed = 0.88f + (float)random.NextDouble() * 0.24f;
                    animator.Play("Move", 0, (float)random.NextDouble());
                    animator.Update(0f);
                }

                Color tint = tints[i % tints.Length];
                foreach (Renderer r in go.GetComponentsInChildren<Renderer>(true))
                {
                    if (r is SkinnedMeshRenderer)
                    {
                        r.GetPropertyBlock(block);
                        block.SetColor("_BaseColor", tint);
                        r.SetPropertyBlock(block);
                    }
                }

                _villagers.Add(go.transform);
            }
        }

        private static void MarkDontSave(GameObject root)
        {
            foreach (Transform t in root.GetComponentsInChildren<Transform>(true))
            {
                t.gameObject.hideFlags = HideFlags.DontSave;
            }
        }

        // ------------------------------------------------------------------ stone arched bridge & watermill

        private void BuildBridgeAndWatermill(System.Random random)
        {
            MeshBuilder stone = Mesh(Part.StoneWall);
            MeshBuilder dirt = Mesh(Part.Dirt);
            MeshBuilder wood = Mesh(Part.WoodPlanks);
            MeshBuilder timber = Mesh(Part.Timber);
            MeshBuilder plaster = Mesh(Part.PlasterWarm);
            MeshBuilder roof = Mesh(Part.RoofTileDark);
            MeshBuilder iron = Mesh(Part.Iron);

            // ---- Two-Arch Stone Bridge across the East River ----
            Vector3 bc = L.BridgeCenter;
            // Align perpendicular to the local river tangent.
            Vector3 riverDir = L.RiverTangent(L.BridgeZ);
            Vector3 spanDir = new Vector3(-riverDir.z, 0f, riverDir.x).normalized; // west → east across river
            if (spanDir.x < 0f) spanDir = -spanDir;
            Quaternion bRot = Quaternion.LookRotation(riverDir, Vector3.up);
            Vector3 Z = bRot * Vector3.forward; // river direction
            Vector3 X = bRot * Vector3.right;   // across river

            const float bridgeLen = 22f;
            const float bridgeW = 5.4f;
            const float crownH = 1.65f;
            const int deckSegs = 28;

            // Arched deck profile: clamp cos >= 0 so endpoints u = ±1 never produce Pow(-eps, 1.35) = NaN.
            float DeckY(float u) => crownH * Mathf.Pow(Mathf.Max(0f, Mathf.Cos(u * Mathf.PI * 0.5f)), 1.35f);

            for (int i = 0; i < deckSegs; i++)
            {
                float u0 = -1f + 2f * i / deckSegs;
                float u1 = -1f + 2f * (i + 1) / deckSegs;
                float x0 = u0 * (bridgeLen * 0.5f), x1 = u1 * (bridgeLen * 0.5f);
                float y0 = DeckY(u0), y1 = DeckY(u1);
                float a0 = BridgeArchBottom(u0, crownH), a1 = BridgeArchBottom(u1, crownH);
                Vector3 p0 = bc + X * x0, p1 = bc + X * x1;

                // Walkable dirt road deck across the bridge.
                Vector3 da = p0 - Z * (bridgeW * 0.45f) + Vector3.up * y0;
                Vector3 db = p1 - Z * (bridgeW * 0.45f) + Vector3.up * y1;
                Vector3 dc = p1 + Z * (bridgeW * 0.45f) + Vector3.up * y1;
                Vector3 dd = p0 + Z * (bridgeW * 0.45f) + Vector3.up * y0;
                Vector3 upN = Vector3.Cross(dc - da, db - da).normalized;
                if (upN.y < 0f) upN = -upN;
                dirt.Quad(da, db, dc, dd, upN);
                _colStone.Quad(da, db, dc, dd, upN);

                // Smooth continuous stone masonry spandrel faces & arch intrados vault (no stair-stepping!).
                foreach (float sz in new[] { -1f, 1f })
                {
                    Vector3 sideOff = Z * (sz * (bridgeW * 0.5f));
                    stone.Quad(p0 + sideOff + Vector3.up * a0, p1 + sideOff + Vector3.up * a1,
                        p1 + sideOff + Vector3.up * y1, p0 + sideOff + Vector3.up * y0, sz * Z);
                }

                // Arch underside soffit connecting both side faces.
                Vector3 s0 = p0 - Z * (bridgeW * 0.5f) + Vector3.up * a0;
                Vector3 s1 = p1 - Z * (bridgeW * 0.5f) + Vector3.up * a1;
                Vector3 s2 = p1 + Z * (bridgeW * 0.5f) + Vector3.up * a1;
                Vector3 s3 = p0 + Z * (bridgeW * 0.5f) + Vector3.up * a0;
                stone.Quad(s0, s3, s2, s1, Vector3.down);

                // Smoothly pitched left & right stone parapet walls along the bridge curve.
                float segLen = Mathf.Sqrt((x1 - x0) * (x1 - x0) + (y1 - y0) * (y1 - y0)) + 0.06f;
                float roll = Mathf.Atan2(y1 - y0, x1 - x0) * Mathf.Rad2Deg;
                Quaternion segRot = bRot * Quaternion.Euler(0f, 0f, roll);
                Vector3 segMid = (p0 + p1) * 0.5f;
                float deckMidY = (y0 + y1) * 0.5f;

                foreach (float sz in new[] { -1f, 1f })
                {
                    Vector3 paraP = segMid + Z * (sz * (bridgeW * 0.5f - 0.24f)) + Vector3.up * (deckMidY + 0.52f);
                    stone.Box(paraP, new Vector3(segLen, 1.05f, 0.48f), segRot);
                    _colStone.Box(paraP, new Vector3(segLen, 1.15f, 0.52f), segRot);
                }
            }

            // Three heavy masonry piers standing firmly on the riverbed (west abutment, central pier, east abutment).
            foreach (float px in new[] { -bridgeLen * 0.42f, 0f, bridgeLen * 0.42f })
            {
                Vector3 pier = bc + X * px;
                stone.Box(pier + Vector3.up * (L.RiverBedY * 0.5f + 0.15f), new Vector3(2.2f, -L.RiverBedY + 1.6f, bridgeW + 0.5f), bRot);
                // Pointed cutwater beak facing upstream on the central pier.
                stone.Prism(pier + Z * (bridgeW * 0.5f + 0.2f) + Vector3.up * (L.RiverBedY), X, Z, 1.05f, 2.2f, 0.9f);
            }

            // ---- Riverside Watermill (east bank, just north/upstream of the stone bridge) ----
            Vector3 mp = L.WatermillPosition;
            Quaternion mRot = Quaternion.Euler(0f, -14f, 0f);
            Vector3 mX = mRot * Vector3.right;
            Vector3 mZ = mRot * Vector3.forward;

            // Stone lower millroom extending down into the riverbank.
            stone.Box(mp + Vector3.up * 0.95f, new Vector3(7.4f, 3.3f, 9.6f), mRot);
            // Half-timbered upper loft with corner posts, vertical studs and shuttered windows.
            plaster.Box(mp + Vector3.up * 3.95f, new Vector3(7.2f, 2.7f, 9.4f), mRot);
            plaster.Prism(mp + Vector3.up * 5.3f - mZ * 4.7f, mX, mZ, 3.6f, 2.9f, 9.4f);
            timber.Box(mp + Vector3.up * 2.65f, new Vector3(7.55f, 0.22f, 9.75f), mRot);
            timber.Box(mp + Vector3.up * 5.25f, new Vector3(7.45f, 0.2f, 9.65f), mRot);
            foreach (float sx in new[] { -1f, 1f })
            {
                foreach (float sz in new[] { -1f, 1f })
                {
                    timber.Box(mp + mX * (sx * 3.62f) + mZ * (sz * 4.72f) + Vector3.up * 3.95f, new Vector3(0.18f, 2.75f, 0.18f), mRot);
                }

                timber.Box(mp + mX * (sx * 1.4f) - mZ * 4.73f + Vector3.up * 3.95f, new Vector3(0.16f, 2.7f, 0.16f), mRot);
                timber.Box(mp + mX * (sx * 1.4f) + mZ * 4.73f + Vector3.up * 3.95f, new Vector3(0.16f, 2.7f, 0.16f), mRot);
                AddWindow(Mesh(Part.Opening), timber, mp + mX * (sx * 2.3f) - mZ * 4.74f + Vector3.up * 3.95f, mRot);
            }

            // Gable vertical king-post & collar beam on south gable of the watermill.
            timber.Box(mp - mZ * 4.73f + Vector3.up * 6.7f, new Vector3(0.16f, 2.7f, 0.16f), mRot);
            timber.Box(mp - mZ * 4.73f + Vector3.up * 6.5f, new Vector3(3.8f, 0.16f, 0.16f), mRot);
            AddGableRoof(roof, timber, mp + Vector3.up * 5.3f, mZ, mX, 10.4f, 8.2f, 3.05f, 0.2f, ridgeAlongX: true);

            // Smoking chimney on the mill.
            Vector3 mCh = mp + mX * 2.4f + mZ * 1.8f;
            stone.Box(mCh + Vector3.up * 4.4f, new Vector3(0.95f, 8.8f, 0.95f), mRot);
            _chimneyTops.Add(mCh + Vector3.up * 8.95f);

            // Adjacent timber mill-shed & loading dock on the east side.
            wood.Box(mp + mX * 5.6f - mZ * 1.6f + Vector3.up * 1.6f, new Vector3(4.2f, 3.2f, 5.4f), mRot);
            AddGableRoof(roof, timber, mp + mX * 5.6f - mZ * 1.6f + Vector3.up * 3.2f, mZ, mX, 6.0f, 4.8f, 1.7f, 0.16f, ridgeAlongX: true);
            _colStone.Box(mp + Vector3.up * 3.0f, new Vector3(7.8f, 6.2f, 9.8f), mRot);
            _colWood.Box(mp + mX * 5.6f - mZ * 1.6f + Vector3.up * 1.8f, new Vector3(4.4f, 3.6f, 5.6f), mRot);

            // Animated wooden waterwheel mounted on the river-facing (-X) wall, dipping into the water!
            BuildWaterwheel(mp - mX * 4.35f + Vector3.up * 1.55f, mRot);
        }

        private static float BridgeArchBottom(float u, float crownH)
        {
            // Two semicircular arches centred at u = -0.45 and u = +0.45 (span ~0.36 each).
            float leftD = Mathf.Abs(u + 0.45f) / 0.36f;
            float rightD = Mathf.Abs(u - 0.45f) / 0.36f;
            float d = Mathf.Min(leftD, rightD);
            if (d < 0.98f)
            {
                return L.WaterSurfaceY + 0.1f + Mathf.Sqrt(1f - d * d) * (crownH * 0.78f);
            }

            return L.RiverBedY;
        }

        private void BuildWaterwheel(Vector3 axlePos, Quaternion millRot)
        {
            var wheelGo = new GameObject("Waterwheel") { hideFlags = HideFlags.DontSave };
            wheelGo.transform.SetParent(_generated, false);
            wheelGo.transform.SetPositionAndRotation(axlePos, millRot);
            _waterwheel = wheelGo.transform;

            var wb = new MeshBuilder();
            const float rOuter = 2.25f;
            const float rInner = 1.78f;
            const float width = 1.05f;
            const int paddles = 16;

            // Central horizontal axle into the mill wall.
            wb.Cylinder(new Vector3(-width * 0.7f, 0f, 0f), Vector3.right, 0.24f, 0.24f, width * 1.9f, 10);

            // Twin wooden rims + radial spokes + water paddles.
            for (int i = 0; i < paddles; i++)
            {
                float a0 = i * Mathf.PI * 2f / paddles;
                float a1 = (i + 1) * Mathf.PI * 2f / paddles;
                Vector3 dir = new Vector3(0f, Mathf.Sin(a0), Mathf.Cos(a0));
                Vector3 p0 = new Vector3(0f, Mathf.Sin(a0), Mathf.Cos(a0)) * rInner;
                Vector3 p1 = new Vector3(0f, Mathf.Sin(a1), Mathf.Cos(a1)) * rInner;
                Vector3 seg = p1 - p0;
                Vector3 mid = (p0 + p1) * 0.5f;
                Quaternion rimRot = Quaternion.LookRotation(seg.normalized, mid.normalized);

                foreach (float sx in new[] { -width * 0.46f, width * 0.46f })
                {
                    wb.Box(mid + Vector3.right * sx, new Vector3(0.12f, 0.22f, seg.magnitude + 0.04f), rimRot);
                }

                // Water paddle board extending outward between rims.
                Quaternion padRot = Quaternion.LookRotation(Vector3.Cross(Vector3.right, dir), dir);
                wb.Box(dir * ((rInner + rOuter) * 0.5f), new Vector3(width, rOuter - rInner + 0.08f, 0.08f), padRot);

                if (i % 2 == 0)
                {
                    wb.Cylinder(Vector3.right * (-width * 0.38f), dir, 0.07f, 0.06f, rInner, 6, caps: false);
                    wb.Cylinder(Vector3.right * (width * 0.38f), dir, 0.07f, 0.06f, rInner, 6, caps: false);
                }
            }

            wheelGo.AddComponent<MeshFilter>().sharedMesh = wb.ToMesh("Town_Waterwheel");
            wheelGo.AddComponent<MeshRenderer>().sharedMaterial = MaterialFor(Part.Timber);
        }

        // ------------------------------------------------------------------ shared pitched roof builder

        /// <summary>
        /// Builds two pitched roof slopes meeting at a ridge, plus a dark timber ridge beam.
        /// When <paramref name="ridgeAlongX"/> is true, the ridge runs along <paramref name="X"/>
        /// for <paramref name="length"/> metres and the roof spans <paramref name="width"/> along <paramref name="Z"/>.
        /// </summary>
        private static void AddGableRoof(MeshBuilder roof, MeshBuilder timber, Vector3 eaveCenter,
            Vector3 X, Vector3 Z, float length, float width, float height, float thickness, bool ridgeAlongX)
        {
            Vector3 ridgeAxis = ridgeAlongX ? X : Z;
            Vector3 spanAxis = ridgeAlongX ? Z : X;
            float halfSpan = width * 0.5f;
            float slopeLen = Mathf.Sqrt(halfSpan * halfSpan + height * height);
            float slopeAngle = Mathf.Atan2(height, halfSpan) * Mathf.Rad2Deg;

            Quaternion baseRot = Quaternion.LookRotation(spanAxis, Vector3.up);
            // Right (+spanAxis) slope & Left (-spanAxis) slope.
            Vector3 rightMid = eaveCenter + spanAxis * (halfSpan * 0.5f) + Vector3.up * (height * 0.5f);
            Vector3 leftMid = eaveCenter - spanAxis * (halfSpan * 0.5f) + Vector3.up * (height * 0.5f);

            Quaternion rightRot = baseRot * Quaternion.Euler(slopeAngle, 0f, 0f);
            Quaternion leftRot = baseRot * Quaternion.Euler(-slopeAngle, 0f, 0f);

            roof.Box(rightMid, new Vector3(length, thickness, slopeLen + 0.14f), rightRot);
            roof.Box(leftMid, new Vector3(length, thickness, slopeLen + 0.14f), leftRot);

            // Timber ridge cap beam along the apex.
            timber.Box(eaveCenter + Vector3.up * (height + thickness * 0.25f), new Vector3(length + 0.12f, 0.22f, 0.22f), baseRot);
        }
    }
}
