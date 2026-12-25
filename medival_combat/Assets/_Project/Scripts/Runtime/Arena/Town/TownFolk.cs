using System;
using System.Collections.Generic;
using MedievalCombat.AI;
using MedievalCombat.Combat;
using UnityEngine;
using L = MedievalCombat.Arena.TownLayout;
using Random = System.Random;

namespace MedievalCombat.Arena
{
    /// <summary>
    /// Fills the town when play starts: sellers and buyers at the stalls, guards at the hall, gates,
    /// watchtowers, piers, market, smithy and on patrol (both foot and mounted in explore mode),
    /// people talking, trading, at work and walking the roads, some with a load. Round the duelling ring they
    /// stand and watch, and no blade reaches them; from a duel on horseback all but the sellers and
    /// guards keep away. Where there is no duel they are flesh and blood: strike one, and those near
    /// come for you, bare-handed, the guards with their weapons.
    /// </summary>
    [RequireComponent(typeof(VikingTown))]
    public sealed class TownFolk : MonoBehaviour
    {
        [Tooltip("Townspeople, drawn from in turn.")]
        [SerializeField] private GameObject[] people = Array.Empty<GameObject>();
        [Tooltip("Those of them who walk about.")]
        [SerializeField] private GameObject[] walkers = Array.Empty<GameObject>();
        [Tooltip("Armoured men for the gates, hall, towers and patrols.")]
        [SerializeField] private GameObject[] guards = Array.Empty<GameObject>();
        [Tooltip("The smallest part of the screen's height at which one is still drawn.")]
        [SerializeField] private float smallest = 0.018f;

        /// <summary>The roads walked, the main ones first (4 leads into the hall).</summary>
        private static readonly int[] Roads = { 1, 2, 3, 0, 6, 7, 5, 8, 9, 10 };
        /// <summary>What the walkers carry, by turns.</summary>
        private static readonly Chore[] Loads = { Chore.None, Chore.Basket, Chore.Sack, Chore.None, Chore.None, Chore.Sack, Chore.Basket };
        private static readonly Chore[] Watching = { Chore.Listen, Chore.Wait, Chore.Talk, Chore.None, Chore.Listen };

        [Tooltip("What the townspeople fight with: their fists.")]
        [SerializeField] private WeaponDefinition fists;
        [Tooltip("What the melee guards carry, in turn.")]
        [SerializeField] private Arms[] guardArms = Array.Empty<Arms>();
        [Tooltip("Bows carried by watchtower archers.")]
        [SerializeField] private WeaponDefinition[] guardBows = Array.Empty<WeaponDefinition>();
        [Tooltip("Mount prefab ridden by patrolling cavalry guards.")]
        [SerializeField] private GameObject cavalryMount;
        [Tooltip("Weapons carried by patrolling cavalry guards.")]
        [SerializeField] private Arms[] cavalryArms = Array.Empty<Arms>();
        [Tooltip("Heavy weapons carried by longhouse / hall huscarls.")]
        [SerializeField] private Arms[] hallArms = Array.Empty<Arms>();

        [Serializable]
        public struct Arms
        {
            public WeaponDefinition weapon;
            public ShieldDefinition shield;
        }

        private bool _fighters;
        private int _armed;
        private int _bowIndex;
        private int _cavalryIndex;
        private int _hallIndex;
        private readonly List<Villager> _all = new List<Villager>();
        private readonly Random _random = new Random(5);
        private VikingTown _town;
        private int _drawn;

        public IReadOnlyList<Villager> All => _all;

        public void Configure(GameObject[] townspeople, GameObject[] onTheRoads, GameObject[] armed, WeaponDefinition bareHands,
            Arms[] theirArms, WeaponDefinition[] bows = null, GameObject mount = null, Arms[] riders = null, Arms[] huscarls = null)
        {
            walkers = onTheRoads;
            people = townspeople;
            guards = armed;
            fists = bareHands;
            guardArms = theirArms ?? Array.Empty<Arms>();
            guardBows = bows ?? Array.Empty<WeaponDefinition>();
            cavalryMount = mount;
            cavalryArms = riders ?? Array.Empty<Arms>();
            hallArms = huscarls ?? Array.Empty<Arms>();
        }

        private void Start()
        {
            _town = GetComponent<VikingTown>();
            if (people.Length == 0 || walkers.Length == 0)
            {
                return;
            }

            _fighters = !_town.IsForDuels && fists != null;
            if (_town.Vapour != null)
            {
                gameObject.AddComponent<Breath>().Configure(_town, _all);
            }

            Market();
            if (_town.IsForDuels)
            {
                DuelGuards();
            }
            else
            {
                ExploreGuards();
            }

            if (_town.HasRing)
            {
                Spectators();
                Walkers(3);
            }
            else if (!_town.IsForDuels) // or they would be ridden down
            {
                Workers();
                Talkers();
                Walkers(10);
            }
        }

        private void Market()
        {
            for (int i = 0; i < VikingTown.StallAngles.Length; i++)
            {
                float a = VikingTown.StallAngles[i] * Mathf.Deg2Rad;
                var outwards = new Vector3(Mathf.Cos(a), 0f, Mathf.Sin(a));
                Vector3 aside = Vector3.Cross(Vector3.up, outwards);
                Stand(outwards * (_town.StallRadius + 0.35f) + aside * Next(-0.6f, 0.6f), -outwards, Chore.Sell);
                if (!_town.IsForDuels && i % 2 == 0)
                {
                    Stand(outwards * (_town.StallRadius - 1.75f) + aside * Next(-0.8f, 0.8f), outwards, Chore.Browse);
                }
            }
        }

        private void Spectators()
        {
            for (int i = 0; i < 18; i++)
            {
                float a = (i * 20f + Next(-6f, 6f)) * Mathf.Deg2Rad;
                var outwards = new Vector3(Mathf.Cos(a), 0f, Mathf.Sin(a));
                Stand(outwards * (L.RingRadius + Next(1.3f, 2.2f)), -outwards, Watching[i % Watching.Length]);
            }
        }

        /// <summary>Compact guard presence for duel mode: 2 at the hall + 4 at the two gates = 6.</summary>
        private void DuelGuards()
        {
            if (guards.Length == 0)
            {
                return;
            }

            Quaternion hall = L.Hall.Rotation;
            foreach (float side in new[] { -1f, 1f })
            {
                Stand(L.Hall.Position + hall * new Vector3(L.Hall.Length * 0.5f + 4.3f, 0f, side * 1.75f), hall * Vector3.right, from: guards);
            }

            foreach (Vector2 gate in L.Gates)
            {
                var to = new Vector3(-gate.x, 0f, -gate.y);
                Vector3 inwards = to.normalized, aside = Vector3.Cross(Vector3.up, inwards);
                foreach (float side in new[] { -1f, 1f })
                {
                    Stand(new Vector3(gate.x, 0f, gate.y) + inwards * 3.2f + aside * (side * 1.6f), -inwards, from: guards);
                }
            }
        }

        /// <summary>
        /// Full Viking town garrison for explore mode (50 guards total):
        /// 6 mounted patrol + 8 gate + 6 watchtower archers + 10 longhouse/hall +
        /// 8 harbour/pier + 6 palisade foot patrol + 4 market + 2 smithy.
        /// </summary>
        private void ExploreGuards()
        {
            if (guards.Length == 0)
            {
                return;
            }

            // 1. Gate guards (8): 2 inside + 2 outside each of the 2 palisade gates.
            foreach (Vector2 gate in L.Gates)
            {
                var to = new Vector3(-gate.x, 0f, -gate.y);
                Vector3 inwards = to.normalized, aside = Vector3.Cross(Vector3.up, inwards);
                var origin = new Vector3(gate.x, 0f, gate.y);
                foreach (float side in new[] { -1f, 1f })
                {
                    PlaceGuard(origin + inwards * 3.2f + aside * (side * 1.6f), -inwards, NextMeleeArms());
                    PlaceGuard(origin - inwards * 2.8f + aside * (side * 2.1f), -inwards, NextMeleeArms());
                }
            }

            // 2. Watchtower archers (6): 2 per wooden watchtower, holding elevated decks.
            foreach ((float x, float z, float yaw) in L.Watchtowers)
            {
                Quaternion rot = Quaternion.Euler(0f, yaw + 180f, 0f);
                float deckY = L.Height(x, z) + 5.9f;
                var basePos = new Vector3(x, deckY, z);
                foreach (float sx in new[] { -0.75f, 0.75f })
                {
                    Vector3 worldPos = basePos + rot * new Vector3(sx, 0f, 0.55f);
                    Vector3 facing = rot * Quaternion.Euler(0f, sx * 22f, 0f) * Vector3.forward;
                    PlaceGuard(worldPos, facing, NextBowArms(), holdPost: true, rayFromY: deckY + 1.4f);
                }
            }

            // 3. Longhouse & Mead Hall guards (10): 2 porch + 2 flanks + 4 inside hall + 2 major longhouses.
            Quaternion hall = L.Hall.Rotation;
            foreach (float side in new[] { -1f, 1f })
            {
                PlaceGuard(L.Hall.Position + hall * new Vector3(L.Hall.Length * 0.5f + 4.3f, 0f, side * 1.75f), hall * Vector3.right, NextHallArms());
                PlaceGuard(L.Hall.Position + hall * new Vector3(-1.5f, 0f, side * (L.Hall.Width * 0.5f + 2.0f)), hall * (Vector3.forward * side), NextHallArms());
                PlaceGuard(L.Hall.Position + hall * new Vector3(-9.2f, 0f, side * 1.6f), hall * Vector3.right, NextHallArms());
                PlaceGuard(L.Hall.Position + hall * new Vector3(7.2f, 0f, side * 1.6f), hall * Vector3.left, NextHallArms());
            }

            foreach (int houseIdx in new[] { 2, 17 })
            {
                L.House house = L.Houses[houseIdx];
                Quaternion hRot = house.Rotation;
                PlaceGuard(house.Position + hRot * new Vector3(1.6f, 0f, house.Width * 0.5f + 1.5f), hRot * Vector3.forward, NextMeleeArms());
            }

            // 4. Harbour & pier guards (8): 2 on each of the 4 longship piers.
            foreach (L.Pier pier in L.Piers)
            {
                Vector2 dir = (pier.To - pier.From).normalized;
                Vector3 facing = new Vector3(dir.x, 0f, dir.y);
                foreach (float t in new[] { 0.14f, 0.42f })
                {
                    Vector2 p = Vector2.Lerp(pier.From, pier.To, t);
                    PlaceGuard(new Vector3(p.x, L.PierHeight, p.y), facing, NextMeleeArms(), rayFromY: L.PierHeight + 1.5f);
                }
            }

            // 5. Market square order guards (4): corners outside the stall ring.
            foreach (float deg in new[] { 15f, 105f, 195f, 285f })
            {
                float rad = deg * Mathf.Deg2Rad;
                var outDir = new Vector3(Mathf.Cos(rad), 0f, Mathf.Sin(rad));
                PlaceGuard(outDir * (_town.StallRadius + 3.2f), -outDir, NextMeleeArms());
            }

            // 6. Smithy guards (2): watching the forge and arms stores.
            Quaternion smithy = L.Smithy.Rotation;
            foreach (float side in new[] { -1f, 1f })
            {
                PlaceGuard(L.Smithy.Position + smithy * new Vector3(side * 2.4f, 0f, -4.2f), smithy * Vector3.back, NextMeleeArms());
            }

            // 7. Palisade foot patrols (6): 2 guards along each of 3 perimeter roads.
            int[] patrolRoads = { 10, 5, 7 };
            for (int r = 0; r < patrolRoads.Length; r++)
            {
                Vector2[] road = L.Road(patrolRoads[r]);
                Vector3[] way = ToWay3D(road);
                for (int k = 0; k < 2; k++)
                {
                    int start = k == 0 ? 0 : Mathf.Max(1, way.Length - 2);
                    int next = Mathf.Clamp(start + (k == 0 ? 1 : -1), 0, way.Length - 1);
                    Vector3 face = way[next] - way[start];
                    Villager v = PlaceGuard(way[start], face.sqrMagnitude > 0.01f ? face : Vector3.forward, NextMeleeArms());
                    if (v != null && _fighters)
                    {
                        v.gameObject.AddComponent<TownPatrol>().Configure(way, start, loop: false, pace: 1.45f);
                    }
                }
            }

            // 8. Mounted cavalry patrols (6): 2 closed loops (3 riders each).
            Vector3[] westNorthLoop = ToWay3D(new[]
            {
                new Vector2(-96f, -4f), new Vector2(-72f, -4f), new Vector2(-48f, 2f), new Vector2(-34f, -5f),
                new Vector2(-14f, -4f), new Vector2(4f, 16f), new Vector2(9f, 34f), new Vector2(8f, 52f),
                new Vector2(-10f, 72f), new Vector2(-24f, 88f), new Vector2(-42f, 58f), new Vector2(-50f, 28f),
                new Vector2(-74f, 30f), new Vector2(-96f, 20f),
            });
            Vector3[] eastBayLoop = ToWay3D(new[]
            {
                new Vector2(14f, 2f), new Vector2(32f, 5f), new Vector2(46f, 2f), new Vector2(66f, 6f),
                new Vector2(76f, 26f), new Vector2(78f, 46f), new Vector2(56f, 46f), new Vector2(32f, 46f),
                new Vector2(12f, 44f), new Vector2(10f, 22f),
            });
            SpawnCavalryLoop(westNorthLoop, 3);
            SpawnCavalryLoop(eastBayLoop, 3);
        }

        private void SpawnCavalryLoop(Vector3[] loop, int count)
        {
            for (int i = 0; i < count; i++)
            {
                int start = (i * loop.Length) / count;
                int next = (start + 1) % loop.Length;
                Vector3 pos = loop[start];
                Vector3 face = loop[next] - pos;
                Villager v = PlaceGuard(pos, face.sqrMagnitude > 0.01f ? face : Vector3.forward, NextCavalryArms());
                if (v != null && _fighters)
                {
                    if (cavalryMount != null)
                    {
                        TownFighter.Mount(v.GetComponent<MeleeCombatant>(), cavalryMount, transform, v.transform.position, v.transform.rotation);
                    }

                    v.gameObject.AddComponent<TownPatrol>().Configure(loop, start, loop: true, pace: 3.5f);
                }
            }
        }

        private Vector3[] ToWay3D(Vector2[] points)
        {
            var result = new Vector3[points.Length];
            for (int i = 0; i < points.Length; i++)
            {
                result[i] = new Vector3(points[i].x, _town.GroundHeight(new Vector3(points[i].x, 0f, points[i].y)), points[i].y);
            }

            return result;
        }

        private Arms NextMeleeArms() => guardArms.Length > 0 ? guardArms[_armed++ % guardArms.Length] : default;

        private Arms NextBowArms() => guardBows.Length > 0
            ? new Arms { weapon = guardBows[_bowIndex++ % guardBows.Length] }
            : NextMeleeArms();

        private Arms NextCavalryArms() => cavalryArms.Length > 0
            ? cavalryArms[_cavalryIndex++ % cavalryArms.Length]
            : NextMeleeArms();

        private Arms NextHallArms() => hallArms.Length > 0
            ? hallArms[_hallIndex++ % hallArms.Length]
            : NextMeleeArms();

        private Villager PlaceGuard(Vector3 position, Vector3 facing, Arms arms, bool holdPost = false, float? rayFromY = null)
        {
            position.y = rayFromY.HasValue ? FloorFrom(position, rayFromY.Value) : Floor(position);
            facing.y = 0f;
            if (facing.sqrMagnitude < 1e-4f)
            {
                facing = Vector3.forward;
            }

            if (!_fighters)
            {
                Villager v = Place(position, facing, guards);
                v.Stand(_town, Next(0f, 1f));
                return v;
            }

            GameObject look = guards[_drawn++ % guards.Length];
            WeaponDefinition weapon = arms.weapon != null ? arms.weapon : fists;
            var go = new GameObject($"Guard {_all.Count} {look.name}");
            go.transform.SetParent(transform, false);
            go.transform.SetPositionAndRotation(position + Vector3.up * 0.03f, Quaternion.LookRotation(facing.normalized));
            TownVillagerBrain brain = TownFighter.Build(go, look, weapon, arms.shield);
            brain.Configure(transform, _all.Count, 50, 97 * (_all.Count + 1));
            brain.StandGuard(holdPost);

            var lod = go.AddComponent<LODGroup>();
            lod.SetLODs(new[] { new LOD(smallest, go.GetComponent<SoldierBody>().Model.GetComponentsInChildren<Renderer>()) });
            lod.RecalculateBounds();
            var one = go.AddComponent<Villager>();
            one.Stand(_town, Next(0f, 1f));
            _all.Add(one);
            return one;
        }

        private void Workers()
        {
            foreach (VikingTown.Workplace place in _town.Workplaces)
            {
                Place(place.At, place.Facing, people).Stand(_town, Next(0f, 1f), place.Chore); // exactly there, or the axe misses
            }
        }

        private void Talkers()
        {
            foreach ((float x, float z) in new[] { (-4f, 3f), (5f, 7f), (-22f, 1f), (34f, 0f), (14f, 42f) })
            {
                Vector3 way = Quaternion.Euler(0f, Next(0f, 360f), 0f) * Vector3.forward;
                var at = new Vector3(x, 0f, z);
                Stand(at + way * 0.65f, -way, Chore.Talk);
                Stand(at - way * 0.65f, way, Chore.Listen);
            }

            // Behind the high table, and out on the piers.
            Quaternion hall = L.Hall.Rotation;
            Stand(L.Hall.Position + hall * new Vector3(-10.2f, 0f, 0f), hall * Vector3.right, Chore.Wait);
            foreach (L.Pier pier in L.Piers)
            {
                Vector2 p = Vector2.Lerp(pier.From, pier.To, 0.62f), way = (pier.To - pier.From).normalized;
                Stand(new Vector3(p.x, 0f, p.y), new Vector3(-way.y, 0f, way.x), Chore.Wait);
            }
        }

        private void Walkers(int count)
        {
            for (int i = 0; i < count; i++)
            {
                Vector2[] way = L.Road(Roads[i % Roads.Length]);
                int from = _random.Next(0, way.Length - 1);
                Vector2 p = Vector2.Lerp(way[from], way[from + 1], Next(0.2f, 0.8f)), d = way[from + 1] - way[from];
                Villager one = Place(new Vector3(p.x, 0f, p.y), new Vector3(d.x, 0f, d.y), walkers);
                one.Walk(_town, way, from, Next(1.05f, 1.45f), Next(0f, 1f), Loads[i % Loads.Length]);
            }
        }

        private void Stand(Vector3 position, Vector3 facing, Chore chore = Chore.None, GameObject[] from = null) =>
            Place(position, Quaternion.Euler(0f, Next(-14f, 14f), 0f) * facing, from ?? people).Stand(_town, Next(0f, 1f), chore);

        private Villager Place(Vector3 position, Vector3 facing, GameObject[] from)
        {
            position.y = Floor(position);
            if (_fighters)
            {
                return Fighter(position, facing, from);
            }

            GameObject go = Instantiate(from[_drawn++ % from.Length], position, Quaternion.LookRotation(facing), transform);
            go.transform.localScale = Vector3.one * Next(0.95f, 1.04f);
            Townsperson.Dress(go, _all.Count);
            go.AddComponent<RestingArms>();
            var lod = go.AddComponent<LODGroup>();
            lod.SetLODs(new[] { new LOD(smallest, go.GetComponentsInChildren<Renderer>()) });
            lod.RecalculateBounds();
            var one = go.AddComponent<Villager>();
            _all.Add(one);
            return one;
        }

        private Villager Fighter(Vector3 position, Vector3 facing, GameObject[] from)
        {
            GameObject look = from[_drawn++ % from.Length];
            bool guard = from == guards && guardArms.Length > 0;
            Arms arms = guard ? guardArms[_armed++ % guardArms.Length] : default;
            var go = new GameObject(look.name);
            go.transform.SetParent(transform, false);
            facing.y = 0f;
            go.transform.SetPositionAndRotation(position, Quaternion.LookRotation(facing));
            TownVillagerBrain brain = TownFighter.Build(go, look, guard ? arms.weapon : fists, arms.shield);
            brain.Configure(transform, _all.Count, 12, 97 * (_all.Count + 1));
            if (guard)
            {
                brain.StandGuard();
            }
            else
            {
                Townsperson.Dress(go, _all.Count);
                go.AddComponent<RestingArms>();
            }

            var lod = go.AddComponent<LODGroup>();
            lod.SetLODs(new[] { new LOD(smallest, go.GetComponent<SoldierBody>().Model.GetComponentsInChildren<Renderer>()) });
            lod.RecalculateBounds();
            var one = go.AddComponent<Villager>();
            _all.Add(one);
            return one;
        }

        /// <summary>The ground, or the deck or floor lying a little over it.</summary>
        private float Floor(Vector3 at)
        {
            float ground = _town.GroundHeight(at);
            at.y = Mathf.Max(ground, L.SeaLevel) + 2.2f;
            return Physics.Raycast(at, Vector3.down, out RaycastHit hit, 5f, ~0, QueryTriggerInteraction.Ignore) ? hit.point.y : ground;
        }

        private float FloorFrom(Vector3 at, float fromY)
        {
            at.y = fromY;
            return Physics.Raycast(at, Vector3.down, out RaycastHit hit, 3.5f, ~0, QueryTriggerInteraction.Ignore) ? hit.point.y : at.y - 1.4f;
        }

        private float Next(float min, float max) => min + (float)_random.NextDouble() * (max - min);
    }
}
