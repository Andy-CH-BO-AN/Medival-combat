using System;
using System.Collections.Generic;
using MedievalCombat.Climbing;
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
    public sealed partial class Fortress : MedievalPlace, IScaledWall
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

        private readonly List<Transform> _garrison = new List<Transform>();

        /// <summary>The fires out of doors; the ones inside do not change with the weather.</summary>
        public override IReadOnlyList<Light> BrazierLights => Torches;
        protected override Material FireMaterial => kit.fire;
        protected override GameObject[] WallShields => kit.wallShields;
        protected override GameObject[] RackSwords => kit.rackSwords;
        protected override GameObject[] RackSpears => kit.rackSpears;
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
            _garrison.Clear();
            _towerStairs.Clear();
            _towerRooms.Clear();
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
    }
}
