using System;
using System.Collections.Generic;
using MedievalCombat.Combat;
using UnityEngine;
using L = MedievalCombat.Arena.FortressLayout;

namespace MedievalCombat.Arena
{
    /// <summary>
    /// A fortress built from <see cref="FortressLayout"/>: a stone curtain wall with a walk along its
    /// top, towers and two gatehouses, a staked ditch, a keep of two storeys and a roof with stairs
    /// and furnished rooms, three barracks to walk into, and what a garrison lives from.
    /// </summary>
    [ExecuteAlways]
    public sealed partial class Fortress : MedievalPlace
    {
        [Serializable]
        public struct Arms
        {
            public WeaponDefinition weapon;
            public ShieldDefinition shield;
        }

        [Serializable]
        public struct Kit
        {
            [Tooltip("Vegetation shader, spruce boughs.")]
            public Material boughs;
            [Tooltip("Additive, for flames.")]
            public Material fire;
            [Tooltip("Whose body stands in the stable and the paddock.")]
            public GameObject horse;
            [Tooltip("Heavy mount ridden by fortress cavalry patrols.")]
            public GameObject armouredHorse;
            public GameObject[] soldiers;
            [Tooltip("What the soldiers carry, by turns.")]
            public Arms[] arms;
            [Tooltip("Bows carried by tower, wall, battlement and keep-roof archers.")]
            public WeaponDefinition[] bows;
            [Tooltip("Weapons carried by patrolling cavalry.")]
            public Arms[] cavalryArms;
            [Tooltip("Smith, cook and grooms.")]
            public GameObject[] servants;
            public WeaponDefinition fists;
            [Tooltip("Real shield prefabs hung on walls, gatehouse and barracks.")]
            public GameObject[] wallShields;
            [Tooltip("Real sword and axe prefabs for racks, workbenches and smithy.")]
            public GameObject[] rackSwords;
            [Tooltip("Real polearm prefabs (spear, partisan) for racks.")]
            public GameObject[] rackSpears;
            [Tooltip("Real arrow prefab stuck in the training targets.")]
            public GameObject arrow;
        }

        [SerializeField] private Kit kit;
        [Tooltip("Duel scene keeps a light garrison; explore scene mans the full 100-man garrison.")]
        [SerializeField] private bool forDuels;

        private readonly List<Light> _torches = new List<Light>();
        private readonly List<Transform> _garrison = new List<Transform>();
        private readonly List<(Vector3 at, float radius, float reach, float power, bool flames, bool outside)> _fires =
            new List<(Vector3, float, float, float, bool, bool)>();
        private Transform _weaponProps;

        private Transform WeaponProps => _weaponProps != null ? _weaponProps : (_weaponProps = Group("WeaponProps"));

        /// <summary>The fires out of doors; the ones inside do not change with the weather.</summary>
        public override IReadOnlyList<Light> BrazierLights => _torches;
        public IReadOnlyList<Transform> Garrison => _garrison;
        public bool IsForDuels => forDuels;
        protected override float WalkRadius => L.WalkRadius;
        protected override float TerrainHalfSize => L.TerrainHalfSize;
        protected override int GroundCells => 380;
        protected override Vector3 DustSpan => new Vector3(60f, 3.2f, 56f);
        protected override float TerrainHeight(float x, float z) => L.TerrainHeight(x, z);
        protected override float RoadGap(float x, float z) => L.WayGap(x, z);

        public void Configure(PartMaterial[] partMaterials, PlantMaterials plants, Material smoke, Kit rest, bool duel = false)
        {
            Take(partMaterials, plants, smoke);
            kit = rest;
            forDuels = duel;
            Rebuild();
        }

        protected override void BuildPlace()
        {
            BuildCurtain();
            BuildKeep();
            BuildForecourt();
            foreach (L.Plot plot in L.Barracks)
            {
                BuildBarracks(plot);
            }

            BuildYard();
            BuildGround(); // after everything that stands on it
            BuildMeadow();
            BuildWoods();
            BuildFires();
            BuildWicks();
            LimitRiding();
        }

        /// <summary>Nobody rides into the ditch, under a roof or up to the wall-walk.</summary>
        private void LimitRiding()
        {
            var limits = _generated.gameObject.AddComponent<RidingLimits>();
            limits.Ditch(-0.7f);
            limits.Close(L.Keep.Position + Vector3.up * 6f, L.Keep.Rotation, new Vector3(L.Keep.Width, 13f, L.Keep.Depth));
            foreach (L.Plot house in L.Barracks)
            {
                limits.Close(house.Position + Vector3.up * 3f, house.Rotation, new Vector3(house.Width, 7f, house.Depth));
            }

            const float deep = L.WallThick + L.WalkWide + 1.6f, from = 0.6f, to = 14f; // with the stairs along its foot
            foreach (L.Side side in L.Sides)
            {
                limits.Close(side.At(side.Length * 0.5f, -deep * 0.5f, (from + to) * 0.5f), side.Rotation, new Vector3(side.Length, to - from, deep));
            }
        }

        protected override void Populate()
        {
            BuildHorses();
            BuildGarrison();
        }

        protected override void Forget()
        {
            _torches.Clear();
            _garrison.Clear();
            _fires.Clear();
            _wicks.Clear();
            _towerStairs.Clear();
            _towerRooms.Clear();
            _weaponProps = null;
            _gates.Clear();
            _crenels.Clear();
            _stakesInTheWay = null;
        }

        protected override void BuildReflectionProbes(int arenaLayer)
        {
            _probe = CreateProbe("ReflectionProbe", new Vector3(0f, 2.6f, 0f), new Vector3(110f, 36f, 110f), new Vector3(0f, 15.4f, 0f), arenaLayer);
            // Under a roof it is dark, and a polished thing must not mirror the sky.
            Vector3 hall = L.Keep.ToWorld(-2f, 2.4f, -2f);
            ReflectionProbe keep = CreateProbe("KeepProbe", hall, new Vector3(19f, 10f, 15.4f), L.Keep.ToWorld(0f, 4.8f, 0f) - hall, arenaLayer);
            keep.boxProjection = false;
            keep.importance = 2;
            keep.blendDistance = 0.4f;
            keep.resolution = 128;
            if (Application.isPlaying)
            {
                StartCoroutine(RenderProbesAgain(_probe, keep));
            }
        }

        /// <summary>Out of the rain and the snow: in the keep, the barracks and the towers, and under the open sheds.</summary>
        public override bool Sheltered(Vector3 position)
        {
            Vector3 p = position - transform.position;
            if (L.Keep.Holds(p) && p.y < KeepRoof)
            {
                return true;
            }

            foreach (L.Plot house in L.Barracks)
            {
                if (house.Holds(p) && p.y < 5f)
                {
                    return true;
                }
            }

            return InATower(p) || p.y < 3f && (L.Stable.Holds(p) || L.Smithy.Holds(p) || L.Shed.Holds(p));
        }

        // ------------------------------------------------------------------ fire and light

        /// <summary>A fire in the present space: its flames (unless it is only a candle's light) and how far and strongly it shines.</summary>
        private void Burn(Vector3 at, float radius, float reach, float power, bool flames = true, bool outside = false) =>
            _fires.Add((_place.MultiplyPoint3x4(at), radius, reach, power, flames, outside));

        private void BuildFires()
        {
            Transform root = Group("Fires");
            foreach ((Vector3 at, float radius, float reach, float power, bool flames, bool outside) in _fires)
            {
                if (flames && kit.fire != null)
                {
                    Thicken(Flames.Fire(root, at, radius, kit.fire), radius);
                }

                Light light = Flames.Glow(root, at + Vector3.up * (flames ? radius * 2f : 0.05f), radius);
                light.range = reach;
                light.intensity = power;
                if (light.TryGetComponent(out FireFlicker flicker))
                {
                    // Reads the brightness it is given here as its own.
                    flicker.enabled = false;
                    DestroyImmediate(flicker);
                    light.gameObject.AddComponent<FireFlicker>();
                }

                if (outside)
                {
                    _torches.Add(light);
                }
            }

            MarkDontSave(root.gameObject);
        }

        /// <summary>
        /// Flames that hold together: these fires are small next to a brazier of the arena, and seen by
        /// day, where a few sparks this far apart would not show.
        /// </summary>
        private static void Thicken(ParticleSystem fire, float radius)
        {
            ParticleSystem.MainModule main = fire.main;
            main.startLifetime = new ParticleSystem.MinMaxCurve(0.35f, 0.75f);
            main.startSpeed = new ParticleSystem.MinMaxCurve(0.12f + radius * 1.8f, 0.25f + radius * 3.6f);
            main.startSize = new ParticleSystem.MinMaxCurve(radius * 1.6f, radius * 2.6f);
            ParticleSystem.EmissionModule emission = fire.emission;
            emission.rateOverTime = 75f;
        }

        /// <summary>A torch in an iron ring on a wall that faces +Z of the present space.</summary>
        private void Torch(Vector3 at, float reach = 8f, float power = 2.4f, bool outside = false)
        {
            Fine(Part.Iron).Box(at + new Vector3(-0.05f, -0.16f, 0f), at + new Vector3(0.05f, 0.12f, 0.03f), Dye(Color.white));
            Fine(Part.Iron).Beam(at, at + new Vector3(0f, 0.02f, 0.2f), 0.03f, 0.03f, Vector3.up, Dye(Color.white));
            Fine(Part.Iron).Lathe(at + new Vector3(0f, 0f, 0.2f), new[] { new Vector2(0.045f, -0.02f), new Vector2(0.055f, 0f), new Vector2(0.045f, 0.02f) }, 8, Dye(Color.white));
            Fine(Part.Timber).Log(at + new Vector3(0f, -0.3f, 0.15f), at + new Vector3(0f, 0.2f, 0.22f), 0.022f, 0.035f, 7, Tone(1.1f), Next(0f, 9f));
            Fine(Part.Goods).Stone(at + new Vector3(0f, 0.22f, 0.22f), new Vector3(0.05f, 0.07f, 0.05f), Next(0f, 9f), Dye(new Color(0.16f, 0.1f, 0.07f)), 4);
            Burn(at + new Vector3(0f, 0.26f, 0.23f), 0.075f, reach, power, true, outside);
        }
    }
}
