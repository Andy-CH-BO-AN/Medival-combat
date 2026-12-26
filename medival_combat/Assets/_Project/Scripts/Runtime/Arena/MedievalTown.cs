using System;
using System.Collections.Generic;
using MedievalCombat.Combat;
using UnityEngine;
using L = MedievalCombat.Arena.MedievalTownLayout;

namespace MedievalCombat.Arena
{
    /// <summary>
    /// Generates the fortified medieval village from <see cref="MedievalTownLayout"/>: an oval
    /// wooden palisade with four timber gatehouses, watchtowers and a southern stone reinforcement
    /// wall; a packed-dirt central market square ringed by stalls, carts, barrels and townsfolk;
    /// half-timbered thatched and clay-tiled houses around an inner lane; a stone church with a
    /// bell tower and walled graveyard; a winding river spanned by a two-arch stone bridge beside a
    /// turning watermill; and rolling countryside hills with patchwork fields, pastures, livestock
    /// and broadleaf woods.
    /// </summary>
    [ExecuteAlways]
    public sealed partial class MedievalTown : MedievalPlace
    {
        [Serializable]
        public struct Arms
        {
            public WeaponDefinition weapon;
            public ShieldDefinition shield;
        }

        [Serializable]
        public struct GuardKit
        {
            public GameObject[] soldiers;
            public Arms[] arms;
            public WeaponDefinition[] bows;
            public GameObject horse;
            public Arms[] cavalryArms;
        }

        [SerializeField] private Material wheatMaterial;
        [SerializeField] private Material wheatTuftsMaterial;
        [SerializeField] private Material cropMaterial;
        [SerializeField] private Material reedsMaterial;
        [Tooltip("The townspeople at the stalls and in the lanes, by turns.")]
        [SerializeField] private GameObject[] villagerPrefabs = Array.Empty<GameObject>();
        [Tooltip("Unarmed weapon definition (W_Fists) equipped on townsfolk for bare-handed retaliation.")]
        [SerializeField] private WeaponDefinition fistsWeapon;
        [Tooltip("Realistic animated cow prefab (3-LOD) placed in the countryside pastures.")]
        [SerializeField] private GameObject cowPrefab;
        [Tooltip("Realistic animated sheep prefab (3-LOD) placed in the pen and pastures.")]
        [SerializeField] private GameObject sheepPrefab;
        [Tooltip("Duel scene keeps only the townsfolk; explore scene spawns the full town garrison.")]
        [SerializeField] private bool forDuels;
        [SerializeField] private GuardKit guardKit;
        [Tooltip("Additive, for the flames of candles, torches and hearths indoors.")]
        [SerializeField] private Material fireMaterial;

        private const float WaterwheelSpeedDeg = 14f;

        private Transform _waterwheel;
        private ReflectionProbe _riverProbe;
        private readonly List<Transform> _villagers = new List<Transform>();
        private readonly List<Transform> _livestock = new List<Transform>();
        private readonly List<(bool cow, Vector3 at, float yaw)> _pastureSpots = new List<(bool, Vector3, float)>();
        private readonly List<Transform> _guards = new List<Transform>();

        public Transform Waterwheel => _waterwheel;
        public ReflectionProbe RiverReflectionProbe => _riverProbe;
        public override IReadOnlyList<Light> BrazierLights => Array.Empty<Light>();
        /// <summary>Out of the rain: in the houses that can be walked into.</summary>
        public override bool Sheltered(Vector3 position) => InAHouse(position);
        protected override Material FireMaterial => fireMaterial;
        public IReadOnlyList<Transform> Villagers => _villagers;
        public IReadOnlyList<Transform> Livestock => _livestock;
        public IReadOnlyList<Transform> Guards => _guards;
        public bool IsForDuels => forDuels;
        protected override float WalkRadius => L.WorldWalkRadius;
        protected override Vector2 WalkMiddle => L.WorldMiddle;
        protected override float MeadowReach => L.WorldWalkRadius + 3f;
        protected override Vector2 MeadowMiddle => L.WorldMiddle;
        protected override float TerrainHeight(float x, float z) => L.TerrainHeight(x, z);
        protected override float RoadGap(float x, float z) => L.RoadGap(x, z);

        public void Configure(PartMaterial[] partMaterials, PlantMaterials plants, Material smoke = null,
            GameObject[] villagers = null, WeaponDefinition fists = null, GameObject cow = null, GameObject sheep = null,
            bool duel = false, GuardKit garrison = default, Material fire = null)
        {
            Take(partMaterials, plants, smoke);
            wheatMaterial = plants.Wheat;
            wheatTuftsMaterial = plants.WheatTufts;
            cropMaterial = plants.Crop;
            reedsMaterial = plants.Reeds;
            villagerPrefabs = villagers ?? Array.Empty<GameObject>();
            fistsWeapon = fists;
            cowPrefab = cow;
            sheepPrefab = sheep;
            forDuels = duel;
            guardKit = garrison;
            fireMaterial = fire;
            Rebuild();
        }

        private void Update()
        {
            if (Application.isPlaying && _waterwheel != null)
            {
                // Spins continuously around its local X axle dipping into the stream.
                _waterwheel.Rotate(Vector3.right, -WaterwheelSpeedDeg * Time.deltaTime, Space.Self);
                if (_millstone != null)
                {
                    _millstone.Rotate(Vector3.up, WaterwheelSpeedDeg * GearRatio * Time.deltaTime, Space.Self);
                }
            }
        }

        protected override void BuildPlace()
        {
            BuildPalisade();
            BuildChurchAndGraveyard();
            BuildHouses();
            BuildMarketSquare();
            BuildBridgeAndWatermill();
            BuildFarmsAndPastures();
            BuildRiver();
            BuildCamp();
            BuildCampSign();
            BuildGround(); // after everything that stands on it
            BuildMeadow();
            BuildCrops();
            BuildTreesAndForests();
            BuildFarWoods();
            BuildCampWoods();
            var limits = _generated.gameObject.AddComponent<RidingLimits>();
            limits.Water(L.WaterSurfaceY);
            limits.CloseTowers();
            KeepRidersOut(limits);
        }

        protected override void Populate()
        {
            BuildVillagers(_detail);
            BuildLivestock(_detail);
            if (!forDuels)
            {
                BuildGuards();
            }
        }

        protected override void Forget()
        {
            _riverProbe = null;
            _waterwheel = _millstone = null;
            _villagers.Clear();
            _indoors.Clear();
            _livestock.Clear();
            _pastureSpots.Clear();
            _guards.Clear();
        }

        protected override void BuildReflectionProbes(int arenaLayer)
        {
            _probe = CreateProbe("ReflectionProbe", new Vector3(0f, 2.2f, 0f), new Vector3(130f, 36f, 130f),
                new Vector3(0f, 15.8f, 0f), arenaLayer);
            Vector3 bridge = L.BridgeCenter;
            _riverProbe = CreateProbe("RiverReflectionProbe", new Vector3(bridge.x - 1f, 2.0f, bridge.z + 10f),
                new Vector3(42f, 24f, 80f), new Vector3(0f, 10f, 0f), arenaLayer);
            // Under the church's roof it is dark, and a polished blade must not mirror the sky there.
            ReflectionProbe church = CreateProbe("ChurchProbe", L.ChurchCenter + Vector3.up * 2.4f, new Vector3(10f, 9f, 5.5f), Vector3.up * 2f, arenaLayer);
            church.boxProjection = false;
            church.importance = 2;
            church.blendDistance = 0.4f;
            church.resolution = 128;
            church.farClipPlane = 60f;

            if (Application.isPlaying)
            {
                StartCoroutine(RenderProbesAgain(_probe, _riverProbe, church));
            }
        }
    }
}
