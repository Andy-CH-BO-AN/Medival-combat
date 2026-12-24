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
    /// Fills the town when play starts: sellers and buyers at the stalls, guards at the hall and the
    /// gates, people talking, working at the harbour and walking the roads. Round the duelling ring
    /// they stand and watch, and no blade reaches them; from a duel on horseback all but the sellers and
    /// guards keep away. Where there is no duel they are flesh and
    /// blood: strike one, and those near come for you, bare-handed, the guards with their weapons.
    /// </summary>
    [RequireComponent(typeof(VikingTown))]
    public sealed class TownFolk : MonoBehaviour
    {
        [Tooltip("Townspeople, drawn from in turn.")]
        [SerializeField] private GameObject[] people = Array.Empty<GameObject>();
        [Tooltip("Those of them who walk about: no long skirts, the legs come through.")]
        [SerializeField] private GameObject[] walkers = Array.Empty<GameObject>();
        [Tooltip("Armoured men for the gates and the hall.")]
        [SerializeField] private GameObject[] guards = Array.Empty<GameObject>();
        [Tooltip("The smallest part of the screen's height at which one is still drawn.")]
        [SerializeField] private float smallest = 0.018f;

        /// <summary>The roads walked, the main ones first (4 leads into the hall).</summary>
        private static readonly int[] Roads = { 1, 2, 3, 0, 6, 7, 5, 8, 9, 10 };

        [Tooltip("What the townspeople fight with: their fists.")]
        [SerializeField] private WeaponDefinition fists;
        [Tooltip("What the guards carry, in turn.")]
        [SerializeField] private Arms[] guardArms = Array.Empty<Arms>();

        [Serializable]
        public struct Arms
        {
            public WeaponDefinition weapon;
            public ShieldDefinition shield;
        }

        private bool _fighters;
        private int _armed;
        private readonly List<Villager> _all = new List<Villager>();
        private readonly Random _random = new Random(5);
        private VikingTown _town;
        private int _drawn;

        public IReadOnlyList<Villager> All => _all;

        public void Configure(GameObject[] townspeople, GameObject[] onTheRoads, GameObject[] armed, WeaponDefinition bareHands, Arms[] theirArms)
        {
            walkers = onTheRoads;
            people = townspeople;
            guards = armed;
            fists = bareHands;
            guardArms = theirArms;
        }

        private void Start()
        {
            _town = GetComponent<VikingTown>();
            if (people.Length == 0 || walkers.Length == 0)
            {
                return;
            }

            _fighters = !_town.IsForDuels && fists != null;
            Market();
            Guards();
            if (_town.HasRing)
            {
                Spectators();
                Walkers(3);
            }
            else if (!_town.IsForDuels) // or they would be ridden down
            {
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
                Stand(outwards * (_town.StallRadius + 0.35f) + aside * Next(-0.6f, 0.6f), -outwards);
                if (!_town.IsForDuels && i % 2 == 0)
                {
                    Stand(outwards * (_town.StallRadius - 1.75f) + aside * Next(-0.8f, 0.8f), outwards);
                }
            }
        }

        private void Spectators()
        {
            for (int i = 0; i < 18; i++)
            {
                float a = (i * 20f + Next(-6f, 6f)) * Mathf.Deg2Rad;
                var outwards = new Vector3(Mathf.Cos(a), 0f, Mathf.Sin(a));
                Stand(outwards * (L.RingRadius + Next(1.3f, 2.2f)), -outwards);
            }
        }

        private void Guards()
        {
            if (guards.Length == 0)
            {
                return;
            }

            Quaternion hall = L.Hall.Rotation;
            foreach (float side in new[] { -1f, 1f })
            {
                Stand(L.Hall.Position + hall * new Vector3(L.Hall.Length * 0.5f + 4.3f, 0f, side * 1.75f), hall * Vector3.right, guards);
            }

            foreach (Vector2 gate in L.Gates)
            {
                var to = new Vector3(-gate.x, 0f, -gate.y);
                Vector3 inwards = to.normalized, aside = Vector3.Cross(Vector3.up, inwards);
                foreach (float side in new[] { -1f, 1f })
                {
                    Stand(new Vector3(gate.x, 0f, gate.y) + inwards * 3.2f + aside * (side * 1.6f), -inwards, guards);
                }
            }
        }

        private void Talkers()
        {
            foreach ((float x, float z) in new[] { (-4f, 3f), (5f, 7f), (-22f, 1f), (34f, 0f), (14f, 42f), (-42f, 2f), (30f, -36f), (70f, 44f) })
            {
                Vector3 way = Quaternion.Euler(0f, Next(0f, 360f), 0f) * Vector3.forward;
                var at = new Vector3(x, 0f, z);
                Stand(at + way * 0.65f, -way);
                Stand(at - way * 0.65f, way);
            }

            // In the hall, at the smithy, out on the piers.
            Quaternion hall = L.Hall.Rotation;
            Stand(L.Hall.Position + hall * new Vector3(-10.2f, 0f, 0f), hall * Vector3.right);
            Stand(L.Hall.Position + hall * new Vector3(2f, 0f, 1.7f), hall * Vector3.back);
            Stand(L.Hall.Position + hall * new Vector3(-2.5f, 0f, -1.7f), hall * Vector3.forward);
            Stand(L.Smithy.Position + L.Smithy.Rotation * new Vector3(0.4f, 0f, 0.3f), L.Smithy.Rotation * Vector3.back);
            foreach (L.Pier pier in L.Piers)
            {
                Vector2 p = Vector2.Lerp(pier.From, pier.To, 0.62f), way = (pier.To - pier.From).normalized;
                Stand(new Vector3(p.x, 0f, p.y), new Vector3(-way.y, 0f, way.x));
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
                one.Walk(_town, way, from, Next(1.05f, 1.45f), Next(0f, 1f));
            }
        }

        private void Stand(Vector3 position, Vector3 facing, GameObject[] from = null) =>
            Place(position, Quaternion.Euler(0f, Next(-14f, 14f), 0f) * facing, from ?? people).Stand(_town, Next(0f, 1f));

        private Villager Place(Vector3 position, Vector3 facing, GameObject[] from)
        {
            position.y = Floor(position);
            if (_fighters)
            {
                return Fighter(position, facing, from);
            }

            GameObject go = Instantiate(from[_drawn++ % from.Length], position, Quaternion.LookRotation(facing), transform);
            go.transform.localScale = Vector3.one * Next(0.95f, 1.04f);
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

        private float Next(float min, float max) => min + (float)_random.NextDouble() * (max - min);
    }
}
