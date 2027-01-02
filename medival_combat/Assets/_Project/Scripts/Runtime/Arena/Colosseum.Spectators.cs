using System.Collections.Generic;
using UnityEngine;
using L = MedievalCombat.Arena.ColosseumLayout;

namespace MedievalCombat.Arena
{
    /// <summary>
    /// The public. Some 50 figures that stir (<see cref="ColosseumSpectatorPool"/>, with the full models and
    /// pre-baked idle frames) stand where one can get close: in the Imperial box, on the terrace and in
    /// the front rows. The benches are filled by thousands of small static ones (<see cref="ColosseumCrowd"/>).
    /// The people outside are <see cref="RomanStreetFolk"/>.
    /// </summary>
    public sealed partial class Colosseum
    {
        private ColosseumNearPublic _nearPublic;
        /// <summary>Those of the seated public whom the player is near to; null in edit mode.</summary>
        public ColosseumNearPublic NearPublic => _nearPublic;

        /// <summary>Somebody sits in the stands: on the day the Germans come all of them have fled.</summary>
        public bool HasPublic => crowd && !_stormed;

        private readonly List<ColosseumSpectatorPool.Placement> _spectatorSeats = new List<ColosseumSpectatorPool.Placement>();

        /// <summary>A whole spectator stands or sits so near to this place (m).</summary>
        internal bool HasSpectatorNear(Vector3 at, float within) => _spectatorSeats.Exists(one => (one.Position - at).sqrMagnitude < within * within);

        /// <summary>Somebody could lean on the balustrade of the terrace here: no stair, no box, no mouth of a tunnel and no fire is in the way.</summary>
        internal static bool HasRoomAtTheRail(float theta)
        {
            const float beside = 2.5f;
            return !NearAny(theta, 90f, 16f) && !SkipStairLandings(theta) && !L.IsAtAPortal(L.Point(theta, 1f), 0.5f) && !System.Array.Exists(Braziers, degrees => NearAny(theta, degrees, beside));
        }

        private void PlanRealSpectators()
        {
            _spectatorSeats.Clear();
            if (!HasPublic || realSpectatorCount <= 0)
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
                if (NearAny(theta, 90f, 16f) || SkipStairLandings(theta) || L.IsAtAPortal(L.Point(theta, 1f), 0.5f))
                {
                    continue;
                }

                float jitter = (float)(rng.NextDouble() * 0.65f);
                Vector3 pos = L.Point(theta, L.BalustradeThickness + 0.65f + jitter, L.PodiumHeight);
                Quaternion rot = Quaternion.LookRotation(-L.Normal(theta));
                GameObject prefab = i % 7 == 0 ? PickGuard(rng) : (i % 5 == 0 ? PickStatesman(rng) : PickCivilian(rng));
                AddSpectator(prefab, pos, rot, rng, collide: true);
            }

            // 3. A few on their feet in the front rows, so that something stirs among the seated public
            // (the seated ones, thousands of them, are ColosseumCrowd's).
            float d = L.TerraceDepth, y = L.PodiumHeight;
            foreach (int count in new[] { 9, 7, 6, 5 })
            {
                y += L.RowRise;
                float seatD = d + L.RowRun * 0.45f;
                float[] thetas = L.ArcParameters(seatD, count, (float)rng.NextDouble() * 0.5f);
                for (int s = 0; s < count; s++)
                {
                    if (!CanSit(thetas[s], seatD, y, 0, seatD - L.TerraceDepth))
                    {
                        continue;
                    }

                    AddSpectator(s % 4 == 0 ? PickStatesman(rng) : PickCivilian(rng), L.Point(thetas[s], seatD, y),
                        Quaternion.LookRotation(-L.Normal(thetas[s])), rng, collide: true);
                }

                d += L.RowRun;
            }
        }

        /// <summary>A place on the benches that is no aisle, no doorway and not behind the Imperial box.</summary>
        private static bool CanSit(float theta, float d, float y, int tier, float intoTier)
        {
            Vector3 at = L.Point(theta, d);
            bool behindBox = y < ImperialBoxRoofY && at.z > 0f && Mathf.Abs(at.x) < ImperialBoxHalfWidth + (d < L.TerraceDepth + 3.5f ? 1.9f : 0.8f);
            return !behindBox && !L.IsAtAPortal(at, 0.35f) && !NearAisle(theta, d) && !InDoorway(theta, tier, intoTier, d);
        }

        /// <summary>
        /// The seated public. By custom the senators had the marble seats in front, citizens the rows
        /// behind them, and women and the poor sat at the top; the lower rows are the fullest.
        /// </summary>
        private List<ColosseumCrowd.Seat> SeatThePublic()
        {
            const float place = 0.62f;
            const int blocks = 8;
            var random = new System.Random(crowdSeed);
            var taken = new List<Vector3>();
            foreach (ColosseumSpectatorPool.Placement p in _spectatorSeats)
            {
                taken.Add(p.Position);
            }

            var seats = new List<ColosseumCrowd.Seat>();
            List<Vector3> below = new List<Vector3>(), row = new List<Vector3>(); // who sits in the row in front, and in this one
            float d = L.TerraceDepth, y = L.PodiumHeight;
            for (int tier = 0; tier < L.Tiers.Length; tier++)
            {
                (int rows, float walkway) = L.Tiers[tier];
                float start = d;
                for (int r = 0; r < rows; r++)
                {
                    y += L.RowRise;
                    (below, row) = (row, below);
                    row.Clear();
                    float sit = d + 0.34f, full = crowdFill * (tier == 0 ? 1.12f - 0.02f * r : tier == 1 ? 0.78f - 0.015f * r : 0.5f - 0.015f * r);
                    int count = Mathf.FloorToInt(L.Perimeter(sit) / place);
                    float[] at = L.ArcParameters(sit, count, (float)random.NextDouble() * 0.1f);
                    for (int i = 0; i < count; i++)
                    {
                        int luck = random.Next(1 << 16);
                        double here = random.NextDouble();
                        // People come in parties: whole stretches of a row fill up, others stay empty.
                        float party = Mathf.PerlinNoise(i * 0.17f + tier * 31f, r * 0.55f + 7f);
                        if (here > full * Mathf.Clamp(0.15f + 1.7f * party, 0f, 1.6f) || !CanSit(at[i], sit, y, tier, sit - start))
                        {
                            continue;
                        }

                        Vector3 position = L.Point(at[i], sit + ((luck & 7) - 3.5f) * 0.012f, y);
                        if (r < 5 && tier == 0 && taken.Exists(p => (p - position).sqrMagnitude < 0.35f))
                        {
                            continue;
                        }

                        int kind = luck / 8 % 100;
                        char who = tier == 0 ? (kind < (r < 3 ? 75 : 14) ? 's' : kind < 88 ? 'm' : 'w') : kind < (tier == 1 ? 66 : 38) ? 'm' : 'w';
                        // Standing in front of his seat, where nobody's back is in the way.
                        Vector3 stand = L.Point(at[i], d - 0.17f, y - L.RowRise);
                        bool up = who != 's' && luck / 800 % 100 < 14 && !below.Exists(p => (p - stand).sqrMagnitude < 0.3f);
                        if (up)
                        {
                            position = stand;
                        }

                        row.Add(position);

                        // Most look at the sand, a few at a neighbour.
                        float turn = ((luck / 16 % 32) - 15.5f) * (luck % 9 == 0 ? 3.4f : 0.9f);
                        int level = tier == 0 && r < 3 ? 0 : tier == 0 || (tier == 1 && r < 5) ? 1 : 2;
                        int block = tier * blocks + Mathf.FloorToInt(Mathf.Repeat(at[i] / (Mathf.PI * 2f), 1f) * blocks);
                        seats.Add(new ColosseumCrowd.Seat(position, Quaternion.Euler(0f, turn, 0f) * -L.Normal(at[i]), who, up, level, block, luck, 0.93f + (luck % 13) * 0.011f));
                    }

                    d += L.RowRun;
                }

                d += walkway;
            }

            return seats;
        }

        private void SpawnPublic(int layer)
        {
            Material material = MaterialFor(Part.Crowd);
            if (!HasPublic || crowdFigures == null || material == null)
            {
                return;
            }

            var root = new GameObject("Public") { hideFlags = HideFlags.DontSave };
            root.transform.SetParent(_generated, false);
            foreach (Mesh mesh in ColosseumCrowd.Build($"{crowdFigures.name}/{crowdSeed}/{crowdFill}/{_spectatorSeats.Count}/{crowdFigures.dataSize}", crowdFigures, SeatThePublic))
            {
                var go = new GameObject(mesh.name) { hideFlags = HideFlags.DontSave };
                go.transform.SetParent(root.transform, false);
                go.layer = layer >= 0 ? layer : 0;
                go.AddComponent<MeshFilter>().sharedMesh = mesh;
                var renderer = go.AddComponent<MeshRenderer>();
                renderer.sharedMaterial = material;
                // Thousands of small shadows on the benches would cost more than all the rest of the arena.
                renderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            }

            // Whoever the player comes near to steps out of these meshes as somebody with a face.
            if (Application.isPlaying && streetFolk != null && MaterialFor(Part.Folk) != null)
            {
                var near = new GameObject("NearPublic") { hideFlags = HideFlags.DontSave };
                near.transform.SetParent(_generated, false);
                _nearPublic = near.AddComponent<ColosseumNearPublic>();
                _nearPublic.Begin(this, streetFolk, MaterialFor(Part.Folk));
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
