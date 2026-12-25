using System.Collections.Generic;
using UnityEngine;
using L = MedievalCombat.Arena.ColosseumLayout;

namespace MedievalCombat.Arena
{
    /// <summary>
    /// Plans and spawns ~200 real 3D spectators (using <see cref="ColosseumSpectatorPool"/>'s
    /// pre-baked pose frames) across the Imperial box, podium terrace, lower seating tiers (rows 1–6),
    /// and the exterior Roman plaza, camp and market. Seats taken by 3D spectators are automatically
    /// excluded from the distant 2D cutout crowd.
    /// </summary>
    public sealed partial class Colosseum
    {
        private readonly List<ColosseumSpectatorPool.Placement> _spectatorSeats = new List<ColosseumSpectatorPool.Placement>();

        private void PlanRealSpectators()
        {
            _spectatorSeats.Clear();
            if (!crowd || realSpectatorCount <= 0)
            {
                return;
            }

            bool hasAny = (spectatorCivilians != null && spectatorCivilians.Length > 0)
                || (spectatorStatesmen != null && spectatorStatesmen.Length > 0)
                || (spectatorGuards != null && spectatorGuards.Length > 0);
            if (!hasAny)
            {
                return;
            }

            var rng = new System.Random(crowdSeed + 709);

            // 1. Imperial box (8): Emperor/statesman at the throne, noble retinue and Roman guards.
            const float boxFloor = 4.5f;
            float boxZ = L.ArenaB + 2.4f;
            AddSpectator(PickStatesman(rng), new Vector3(0f, boxFloor, L.ArenaB + 4.1f), Quaternion.LookRotation(Vector3.back), rng, collide: true);
            foreach (float x in new[] { -2.8f, -1.2f, 1.2f, 2.8f })
            {
                AddSpectator(PickStatesman(rng), new Vector3(x, boxFloor, boxZ + (float)(rng.NextDouble() * 0.6f)),
                    Quaternion.LookRotation(Vector3.back), rng, collide: true);
            }

            foreach (float side in new[] { -1f, 1f })
            {
                AddSpectator(PickGuard(rng), new Vector3(side * 4.1f, boxFloor, L.ArenaB + 2.2f), Quaternion.LookRotation(Vector3.back), rng, collide: true);
            }

            // 2. Podium terrace standing spectators along the balustrade (30), avoiding stair landings and the box.
            const int terraceCount = 30;
            float[] terraceThetas = L.ArcParameters(L.BalustradeThickness + 0.75f, terraceCount, 0.17f);
            for (int i = 0; i < terraceCount && _spectatorSeats.Count < realSpectatorCount - 24; i++)
            {
                float theta = terraceThetas[i];
                if (NearAny(theta, 90f, 16f) || SkipStairLandings(theta))
                {
                    continue;
                }

                float jitter = (float)(rng.NextDouble() * 0.65f);
                Vector3 pos = L.Point(theta, L.BalustradeThickness + 0.65f + jitter, L.PodiumHeight);
                Quaternion rot = Quaternion.LookRotation(-L.Normal(theta));
                GameObject prefab = i % 7 == 0 ? PickGuard(rng) : (i % 5 == 0 ? PickStatesman(rng) : PickCivilian(rng));
                AddSpectator(prefab, pos, rot, rng, collide: true);
            }

            // 3. Seating tiers: spread real 3D spectators across lower & mid tiers (rows 0–17) around the 360° oval (~140 spectators).
            int exteriorReserve = 22;
            int standTarget = Mathf.Max(0, realSpectatorCount - exteriorReserve);
            int[] rowCounts = { 26, 20, 16, 14, 12, 10, 8, 8, 6, 6, 5, 5, 6, 5, 4, 4, 3, 3 };
            float d = L.TerraceDepth;
            float y = L.PodiumHeight;
            int rowIndex = 0;
            foreach ((int rows, float walkway) in L.Tiers)
            {
                for (int r = 0; r < rows && rowIndex < rowCounts.Length && _spectatorSeats.Count < standTarget; r++, rowIndex++)
                {
                    y += L.RowRise;
                    float seatD = d + L.RowRun * 0.45f;
                    int count = rowCounts[rowIndex];
                    float[] thetas = L.ArcParameters(seatD, count, (float)rng.NextDouble() * 0.5f);
                    for (int s = 0; s < count && _spectatorSeats.Count < standTarget; s++)
                    {
                        float theta = thetas[s];
                        Vector3 pt = L.Point(theta, seatD);
                        bool behindBox = y < ImperialBoxRoofY && pt.z > 0f && Mathf.Abs(pt.x) < ImperialBoxHalfWidth + 0.8f;
                        if (behindBox || NearAisle(theta, seatD))
                        {
                            continue;
                        }

                        Vector3 pos = L.Point(theta, seatD + ((float)rng.NextDouble() - 0.5f) * 0.1f, y);
                        Quaternion rot = Quaternion.LookRotation(-L.Normal(theta));
                        GameObject prefab = rowIndex == 0 && s % 4 == 0 ? PickStatesman(rng) : PickCivilian(rng);
                        AddSpectator(prefab, pos, rot, rng, collide: rowIndex < 4);
                    }

                    d += L.RowRun;
                }

                d += walkway;
            }

            // 4. Exterior plaza, exit tunnel guards, gladiator camp and Roman market (~22).
            // Guards flanking the exterior mouths of the two exit tunnels.
            foreach (float deg in L.ExitTunnelDegrees)
            {
                float rad = deg * Mathf.Deg2Rad;
                Vector3 n = L.Normal(rad), t = L.Tangent(rad);
                Vector3 mouth = L.Point(rad, L.OuterD + 1.4f);
                foreach (float side in new[] { -1f, 1f })
                {
                    Vector3 pos = mouth + t * (side * (L.TunnelHalfWidth + 0.9f));
                    AddSpectator(PickGuard(rng), pos, Quaternion.LookRotation(n), rng, collide: true);
                }
            }

            // Guards flanking the southern portico entrance.
            float porticoZ = -(L.ArenaB + L.OuterD + 2.2f);
            foreach (float side in new[] { -1f, 1f })
            {
                AddSpectator(PickGuard(rng), new Vector3(side * 3.1f, 0f, porticoZ), Quaternion.LookRotation(Vector3.back), rng, collide: true);
            }

            // Market vendors & shoppers around the eastern fountain (86, 0, 16).
            var market = new Vector3(86f, 0f, 16f);
            for (int i = 0; i < 8 && _spectatorSeats.Count < realSpectatorCount; i++)
            {
                float a = (i * 45f + 12f) * Mathf.Deg2Rad;
                float rad = i % 2 == 0 ? 8.4f : 4.2f;
                Vector3 pos = market + new Vector3(Mathf.Cos(a) * rad, 0f, Mathf.Sin(a) * rad);
                pos.y = L.ExteriorHeight(pos.x, pos.z);
                Quaternion rot = Quaternion.LookRotation((market - pos).normalized);
                AddSpectator(PickCivilian(rng), pos, rot, rng, collide: true);
            }

            // Gladiator camp guards & attendants (-82, 0, 34).
            var camp = new Vector3(-82f, 0f, 34f);
            for (int i = 0; i < 8 && _spectatorSeats.Count < realSpectatorCount; i++)
            {
                float a = (i * 45f + 20f) * Mathf.Deg2Rad;
                float rad = 7.4f + (i % 2) * 2.2f;
                Vector3 pos = camp + new Vector3(Mathf.Cos(a) * rad, 0f, Mathf.Sin(a) * rad);
                pos.y = L.ExteriorHeight(pos.x, pos.z);
                Quaternion rot = Quaternion.LookRotation((camp - pos).normalized);
                AddSpectator(i % 2 == 0 ? PickGuard(rng) : PickCivilian(rng), pos, rot, rng, collide: true);
            }
        }

        private void AddSpectator(GameObject prefab, Vector3 position, Quaternion rotation, System.Random rng, bool collide)
        {
            if (prefab == null)
            {
                return;
            }

            float scale = 0.94f + (float)rng.NextDouble() * 0.12f;
            float phase = (float)rng.NextDouble();
            float speed = 0.78f + (float)rng.NextDouble() * 0.42f;
            _spectatorSeats.Add(new ColosseumSpectatorPool.Placement(prefab, position, rotation, scale, phase, speed, collide));
        }

        private void SpawnRealSpectators()
        {
            if (_spectatorSeats.Count == 0)
            {
                return;
            }

            var go = new GameObject("RealSpectators") { hideFlags = HideFlags.DontSave };
            go.transform.SetParent(_generated, false);
            _spectatorPool = go.AddComponent<ColosseumSpectatorPool>();
            // Place on Default layer (not Arena layer) so reflection probe doesn't bake spectators into metal reflections.
            _spectatorPool.Populate(_spectatorSeats, 0);
        }

        private GameObject PickCivilian(System.Random rng) => PickFrom(spectatorCivilians, rng) ?? PickFrom(spectatorStatesmen, rng) ?? PickFrom(spectatorGuards, rng);
        private GameObject PickStatesman(System.Random rng) => PickFrom(spectatorStatesmen, rng) ?? PickFrom(spectatorCivilians, rng) ?? PickFrom(spectatorGuards, rng);
        private GameObject PickGuard(System.Random rng) => PickFrom(spectatorGuards, rng) ?? PickFrom(spectatorCivilians, rng);

        private static GameObject PickFrom(GameObject[] list, System.Random rng) =>
            list != null && list.Length > 0 ? list[rng.Next(list.Length)] : null;
    }
}
