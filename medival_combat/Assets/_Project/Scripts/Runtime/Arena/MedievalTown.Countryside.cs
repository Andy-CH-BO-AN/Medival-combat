using System;
using UnityEngine;
using L = MedievalCombat.Arena.MedievalTownLayout;

namespace MedievalCombat.Arena
{
    public sealed partial class MedievalTown
    {
        private void BuildTreesAndForests()
        {
            if (!GrowTrees())
            {
                return;
            }

            System.Random random = _detail;
            // ---- 1. Iconic village & riverside branching oaks (clear of buildings, roads & river water) ----
            var villageTrees = new (float x, float z, float scale, TownTreeMesh.Kind kind)[]
            {
                // Prominent spreading oak beside the way to the church, clear of its west door (signature landmark of reference!)
                (  2.8f,  25.8f, 1.05f, TownTreeMesh.Kind.Oak),
                // Yard oaks tucked organically inside the village
                (-23.5f,   2.5f, 0.85f, TownTreeMesh.Kind.Oak),
                (-33.0f,  -4.5f, 0.90f, TownTreeMesh.Kind.TallOak),
                (-28.5f, -21.0f, 0.82f, TownTreeMesh.Kind.Oak),
                ( 29.5f, -15.5f, 0.88f, TownTreeMesh.Kind.Oak),
                ( 26.5f,  22.5f, 0.92f, TownTreeMesh.Kind.TallOak),
                ( 14.5f,  34.5f, 0.96f, TownTreeMesh.Kind.Oak),
                (-10.0f,  47.0f, 0.90f, TownTreeMesh.Kind.TallOak), // outside the wall, clear of the watchtowers
                // Riverside oaks lining dry banks near the bridge and watermill
                ( 56.5f,  44.5f, 1.00f, TownTreeMesh.Kind.Oak),
                ( 48.0f,  55.5f, 1.05f, TownTreeMesh.Kind.TallOak),
                ( 32.5f,  66.0f, 0.98f, TownTreeMesh.Kind.Oak),
                ( 68.0f,  35.5f, 1.00f, TownTreeMesh.Kind.Oak),
                ( 74.0f,  15.0f, 0.95f, TownTreeMesh.Kind.TallOak),
                ( 78.0f, -12.0f, 1.02f, TownTreeMesh.Kind.Oak),
                ( 48.0f, -24.0f, 0.88f, TownTreeMesh.Kind.Oak),
                (-48.0f,  16.0f, 0.98f, TownTreeMesh.Kind.TallOak),
                (-49.0f, -25.0f, 0.94f, TownTreeMesh.Kind.Oak),
            };

            foreach ((float x, float z, float s, TownTreeMesh.Kind kind) in villageTrees)
            {
                if (L.RiverDistance(x, z) < L.RiverHalfWidth + L.BankWidth + 1.0f)
                {
                    continue;
                }

                PlacePlant(new Vector3(x, Ground(x, z), z), s, kind, collide: true);
            }

            // ---- 2. Village & riverbank bushes for natural ground-level softening ----
            var bushes = new (float x, float z, float scale)[]
            {
                ( 1.2f,  21.5f, 1.1f), ( 5.5f,  28.5f, 1.0f), (23.5f,  24.8f, 1.15f),
                (-19.5f, -20.5f, 1.0f), (34.0f,  2.5f, 1.1f), (45.2f,  -4.5f, 1.2f),
                (46.8f,  14.2f, 1.15f), (68.5f,  -1.5f, 1.25f), (69.5f,  18.5f, 1.2f),
                (-46.5f, -12.0f, 1.2f), (-44.5f,  24.0f, 1.1f), ( 8.5f, -43.5f, 1.15f),
                (-14.5f, -44.2f, 1.1f), (36.5f, -34.0f, 1.2f),
            };
            foreach ((float x, float z, float s) in bushes)
            {
                if (L.RiverDistance(x, z) < L.RiverHalfWidth + 1.5f)
                {
                    continue;
                }

                PlacePlant(new Vector3(x, Ground(x, z), z), s, TownTreeMesh.Kind.Bush, collide: false);
            }

            // ---- 3. Lush hillside oak woodland groves framing the valley ----
            var groves = new (float cx, float cz, float radius, int count, float minScale, float maxScale)[]
            {
                (-105f,  95f, 46f, 40, 1.05f, 1.65f), // Top-left dense woodland
                ( -35f, 138f, 48f, 32, 1.15f, 1.75f), // Far northern ridge forest
                (  55f, 128f, 46f, 32, 1.15f, 1.75f), // North-east ridge woodland
                ( 118f,  72f, 44f, 40, 1.05f, 1.65f), // Top-right dense woodland (behind watermill)
                ( 128f,  -8f, 38f, 24, 1.00f, 1.55f), // Far east hillside woods
                (-115f,   5f, 38f, 22, 1.00f, 1.50f), // Far west woods
                ( -86f, -68f, 32f, 18, 0.95f, 1.45f), // Foreground SW corner woods
                (  96f, -66f, 32f, 16, 0.95f, 1.45f), // Far SE woods
            };

            foreach ((float cx, float cz, float rad, int count, float minS, float maxS) in groves)
            {
                for (int i = 0; i < count; i++)
                {
                    float a = (float)(random.NextDouble() * Mathf.PI * 2f);
                    float r = rad * Mathf.Sqrt((float)random.NextDouble());
                    float tx = cx + Mathf.Cos(a) * r;
                    float tz = cz + Mathf.Sin(a) * r;
                    if (L.InsideTown(tx, tz, -6f) || L.RiverDistance(tx, tz) < L.RiverHalfWidth + 3.8f || L.IsDirtRoad(tx, tz))
                    {
                        continue;
                    }

                    float s = minS + (float)random.NextDouble() * (maxS - minS);
                    TownTreeMesh.Kind kind = random.NextDouble() < 0.55 ? TownTreeMesh.Kind.Oak : TownTreeMesh.Kind.TallOak;
                    if (Camp.IsClear(tx, tz))
                    {
                        continue; // after the chances are drawn: the other trees stay where they were
                    }

                    PlacePlant(new Vector3(tx, Ground(tx, tz), tz), s, kind, collide: tx * tx + tz * tz < Sq(L.WorldWalkRadius + 2f));
                }
            }
        }
    }
}
