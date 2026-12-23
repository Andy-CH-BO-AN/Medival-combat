using MedievalCombat.AI;
using MedievalCombat.App;
using MedievalCombat.Characters;
using MedievalCombat.Combat;
using MedievalCombat.Feedback;
using MedievalCombat.Modes;
using MedievalCombat.UI;
using Unity.Cinemachine;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;

namespace MedievalCombat.EditorTools
{
    /// <summary>
    /// Builds the test arena, the placeholder player, the training dummy and mannequin prefabs and the starter
    /// weapon from code, so they can be regenerated (menu: Medieval Combat > Build M0 Arena, or batch
    /// mode with -executeMethod MedievalCombat.EditorTools.M0ArenaBuilder.Build).
    /// Re-running overwrites the scene, prefabs and materials it owns. Weapon assets are created once
    /// and then left alone, so tuning done in the Inspector survives a rebuild.
    /// </summary>
    public static class M0ArenaBuilder
    {
        private const string Root = "Assets/_Project";
        private const string MaterialsFolder = Root + "/Materials";
        private const string PrefabsFolder = Root + "/Prefabs";
        private const string ScenesFolder = Root + "/Scenes";
        private const string WeaponsFolder = Root + "/Data/Weapons";

        public const string PlayerPrefabPath = PrefabsFolder + "/Player.prefab";
        public const string DummyPrefabPath = PrefabsFolder + "/TrainingDummy.prefab";
        public const string SparringPrefabPath = PrefabsFolder + "/SparringDummy.prefab";
        public const string MannequinPrefabPath = PrefabsFolder + "/TrainingMannequin.prefab";
        public const string DuelistPrefabPath = PrefabsFolder + "/Duelist.prefab";
        public const string SwordPath = WeaponsFolder + "/W_ArmingSword.asset";
        public const string ScenePath = ScenesFolder + "/M0_Arena.unity";
        private const string TemplateScenePath = "Assets/Scenes/SampleScene.unity";

        // Player proportions (metres). The eyes sit slightly in front of the head centre.
        private const float CapsuleHeight = 1.8f;
        private const float CapsuleRadius = 0.3f;
        internal static readonly Vector3 EyePosition = new Vector3(0f, 1.66f, 0.08f);
        private static readonly Vector3 PlayerSpawn = new Vector3(0f, 0f, -8f);
        private static readonly Vector3 SparringSpot = new Vector3(6f, 0f, -4f);
        private static readonly Vector3 MannequinSpot = new Vector3(-6f, 0f, -4f);
        // Far end of the training ground: the duellist only engages once you walk over.
        private static readonly Vector3 DuelistSpot = new Vector3(0f, 0f, 20f);
        private const float TrainingDuelistAwareness = 9f;

        private const float ArenaHalfSize = 30f;

        /// <summary>The soldier prefabs NPC bodies wear (built at the start of <see cref="Build"/>).</summary>
        private static GameObject[] s_soldierLooks;

        [MenuItem("Medieval Combat/Build M0 Arena")]
        public static void Build()
        {
            EnsureFolder(MaterialsFolder);
            EnsureFolder(PrefabsFolder);
            EnsureFolder(ScenesFolder);
            EnsureFolder(WeaponsFolder);

            Palette palette = CreatePalette();
            WeaponDefinition sword = LoadOrCreateSword();
            WeaponsBuilder.SetModel(sword, BuildSwordModelPrefab(palette, sword), "單手劍");
            WeaponDefinition spear = WeaponsBuilder.BuildSpear();
            WeaponsBuilder.BuildAxes(out WeaponDefinition handAxe, out WeaponDefinition greatAxe);
            WeaponDefinition longsword = WeaponsBuilder.BuildLongsword();
            WeaponDefinition fists = WeaponsBuilder.BuildFists(palette.Skin);
            // Last, so the weapon choices saved by their place in the list stay what they were.
            WeaponDefinition bow = WeaponsBuilder.BuildBow(palette.Wood, palette.Steel, palette.Leather);
            WeaponsBuilder.BuildCatalog(WeaponsBuilder.BuildShield(), sword, spear, spear.AlternateGrip, handAxe, greatAxe, longsword, fists, bow);
            GameObject playerPrefab = BuildPlayerPrefab(palette, sword, new[] { sword, spear, handAxe, greatAxe, longsword, fists, bow });
            GameObject dummyPrefab = BuildDummyPrefab(palette);
            s_soldierLooks = SoldiersBuilder.Build();
            GameObject sparringPrefab = BuildSparringPrefab(palette, sword);
            GameObject mannequinPrefab = BuildMannequinPrefab(palette);
            GameObject duelistPrefab = BuildDuelistPrefab(palette, sword);
            ImpactEffectLibrary effects = ImpactEffectsBuilder.Build(PrefabsFolder + "/Effects", MaterialsFolder);
            BuildScene(palette, playerPrefab, dummyPrefab, sparringPrefab, mannequinPrefab, duelistPrefab, effects);
            RemoveTemplateScene();

            AssetDatabase.SaveAssets();
            Debug.Log($"[M0ArenaBuilder] Built {ScenePath} and {PlayerPrefabPath}");
        }

        // ---------------------------------------------------------------- materials

        private readonly struct Palette
        {
            public readonly Material Ground, Sand, Wall, Wood, Straw, Tunic, Trousers, Skin, Stone, Steel, Leather, SparringCloth, DuelistCloth;

            public Palette(Material ground, Material sand, Material wall, Material wood, Material straw,
                Material tunic, Material trousers, Material skin, Material stone, Material steel, Material leather,
                Material sparringCloth, Material duelistCloth)
            {
                Ground = ground; Sand = sand; Wall = wall; Wood = wood; Straw = straw;
                Tunic = tunic; Trousers = trousers; Skin = skin; Stone = stone; Steel = steel; Leather = leather;
                SparringCloth = sparringCloth;
                DuelistCloth = duelistCloth;
            }
        }

        private static Palette CreatePalette() => new Palette(
            ground: LitMaterial("M_Ground", new Color(0.33f, 0.38f, 0.27f)),
            sand: LitMaterial("M_Sand", new Color(0.72f, 0.62f, 0.45f)),
            wall: LitMaterial("M_Wall", new Color(0.52f, 0.49f, 0.45f)),
            wood: LitMaterial("M_Wood", new Color(0.42f, 0.28f, 0.16f)),
            straw: LitMaterial("M_Straw", new Color(0.80f, 0.70f, 0.38f)),
            tunic: LitMaterial("M_Tunic", new Color(0.20f, 0.27f, 0.45f)),
            trousers: LitMaterial("M_Trousers", new Color(0.25f, 0.20f, 0.16f)),
            skin: LitMaterial("M_Skin", new Color(0.86f, 0.68f, 0.56f)),
            stone: LitMaterial("M_Stone", new Color(0.60f, 0.60f, 0.62f)),
            steel: LitMaterial("M_Steel", new Color(0.74f, 0.76f, 0.80f), smoothness: 0.75f, metallic: 1f),
            leather: LitMaterial("M_Leather", new Color(0.30f, 0.18f, 0.10f), smoothness: 0.3f),
            sparringCloth: LitMaterial("M_SparringCloth", new Color(0.55f, 0.12f, 0.10f)),
            duelistCloth: LitMaterial("M_DuelistCloth", new Color(0.62f, 0.45f, 0.12f)));

        private static Material LitMaterial(string name, Color color, float smoothness = 0.15f, float metallic = 0f)
        {
            string path = $"{MaterialsFolder}/{name}.mat";
            Material material = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (material == null)
            {
                Shader lit = Shader.Find("Universal Render Pipeline/Lit");
                material = new Material(lit);
                AssetDatabase.CreateAsset(material, path);
            }

            material.SetColor("_BaseColor", color);
            material.SetFloat("_Smoothness", smoothness);
            material.SetFloat("_Metallic", metallic);
            EditorUtility.SetDirty(material);
            return material;
        }

        // ---------------------------------------------------------------- weapons

        private static WeaponDefinition LoadOrCreateSword()
        {
            var sword = AssetDatabase.LoadAssetAtPath<WeaponDefinition>(SwordPath);
            if (sword == null)
            {
                sword = ScriptableObject.CreateInstance<WeaponDefinition>(); // defaults are the arming sword
                AssetDatabase.CreateAsset(sword, SwordPath);
            }

            return sword;
        }

        /// <summary>
        /// Arming sword model prefab, origin at the grip, built along +Z with the edges along ±Y
        /// (matches the WeaponDefinition blade lengths). Visual only: hit detection uses the weapon
        /// data, not colliders. Fighters spawn it under their weapon rig from the definition.
        /// </summary>
        private static GameObject BuildSwordModelPrefab(Palette palette, WeaponDefinition sword)
        {
            EnsureFolder(WeaponsBuilder.ModelPrefabsFolder);
            var root = new GameObject("WM_ArmingSword");
            try
            {
                BuildSwordModel(root.transform, palette, sword);
                return PrefabUtility.SaveAsPrefabAsset(root, WeaponsBuilder.ModelPrefabsFolder + "/WM_ArmingSword.prefab");
            }
            finally
            {
                Object.DestroyImmediate(root);
            }
        }

        private static void BuildSwordModel(Transform rig, Palette palette, WeaponDefinition sword)
        {
            float bladeLength = sword.BladeEnd - sword.BladeStart;
            Visual(PrimitiveType.Cube, "Blade", rig, new Vector3(0f, 0f, sword.BladeStart + bladeLength * 0.5f),
                new Vector3(0.008f, 0.045f, bladeLength), palette.Steel);
            Visual(PrimitiveType.Cube, "Guard", rig, new Vector3(0f, 0f, sword.BladeStart - 0.012f),
                new Vector3(0.025f, 0.2f, 0.025f), palette.Steel);
            Visual(PrimitiveType.Cylinder, "Grip", rig, new Vector3(0f, 0f, 0f),
                new Vector3(0.032f, 0.08f, 0.032f), palette.Leather, new Vector3(90f, 0f, 0f));
            Visual(PrimitiveType.Sphere, "Pommel", rig, new Vector3(0f, 0f, -0.1f), Vector3.one * 0.045f, palette.Steel);
        }

        // ---------------------------------------------------------------- player

        private static GameObject BuildPlayerPrefab(Palette palette, WeaponDefinition sword, WeaponDefinition[] loadout)
        {
            var root = new GameObject("Player");
            try
            {
                AddCharacterController(root);

                var anchor = new GameObject("CameraAnchor").transform;
                anchor.SetParent(root.transform, false);
                anchor.localPosition = EyePosition;

                BuildPlayerBody(root, palette);

                var motor = root.AddComponent<FirstPersonMotor>();
                var serializedMotor = new SerializedObject(motor);
                serializedMotor.FindProperty("cameraAnchor").objectReferenceValue = anchor;
                serializedMotor.ApplyModifiedPropertiesWithoutUndo();

                root.AddComponent<PlayerInputReader>();

                var weaponRig = new GameObject("WeaponRig").transform;
                weaponRig.SetParent(anchor, false);

                root.AddComponent<Health>();
                root.AddComponent<Stamina>();
                AddCombatant(root, sword, anchor, weaponRig);
                root.AddComponent<PlayerCombatInput>().Loadout = loadout;
                root.AddComponent<HitReactions>();
                root.AddComponent<PlayerVitals>();

                var impulse = root.AddComponent<CinemachineImpulseSource>();
                impulse.ImpulseDefinition.ImpulseType = CinemachineImpulseDefinition.ImpulseTypes.Uniform;
                impulse.ImpulseDefinition.ImpulseShape = CinemachineImpulseDefinition.ImpulseShapes.Bump;
                impulse.ImpulseDefinition.ImpulseDuration = 0.18f;
                root.AddComponent<CombatFeedback>();
                root.AddComponent<BowView>();

                return PrefabUtility.SaveAsPrefabAsset(root, PlayerPrefabPath);
            }
            finally
            {
                Object.DestroyImmediate(root);
            }
        }

        private static MeleeCombatant AddCombatant(GameObject root, WeaponDefinition sword, Transform anchor, Transform weaponRig)
        {
            var combatant = root.AddComponent<MeleeCombatant>();
            var serialized = new SerializedObject(combatant);
            serialized.FindProperty("weapon").objectReferenceValue = sword;
            serialized.FindProperty("viewAnchor").objectReferenceValue = anchor;
            serialized.FindProperty("weaponRig").objectReferenceValue = weaponRig;
            serialized.ApplyModifiedPropertiesWithoutUndo();
            return combatant;
        }

        private static void SetZone(HitZone hitZone, BodyZone zone, SurfaceKind surface)
        {
            var serialized = new SerializedObject(hitZone);
            serialized.FindProperty("zone").enumValueIndex = (int)zone;
            serialized.FindProperty("surface").enumValueIndex = (int)surface;
            serialized.ApplyModifiedPropertiesWithoutUndo();
        }

        /// <summary>
        /// The player's body is the same jointed mannequin as the NPCs: its bones are the hit
        /// zones, the right hand follows the sword, and knockdowns and death ragdoll it (the view
        /// rides its head, see PlayerVitals). Over it the player wears a soldier like the NPCs',
        /// seen from its own eyes (see SoldierBody.firstPerson).
        /// </summary>
        private static void BuildPlayerBody(GameObject root, Palette palette)
        {
            MannequinFactory.Build(root, palette.Tunic, palette.Skin, palette.Trousers);
            AddSoldierBody(root, true);
        }

        // ---------------------------------------------------------------- training dummy

        /// <summary>
        /// Straw training dummy in a T pose. Each body part is a collider with a HitZone; the root
        /// carries Health and a kinematic Rigidbody that turns dynamic when it is killed.
        /// </summary>
        private static GameObject BuildDummyPrefab(Palette palette)
        {
            var root = new GameObject("TrainingDummy");
            try
            {
                BuildDummyBody(root, palette, palette.Straw);
                return PrefabUtility.SaveAsPrefabAsset(root, DummyPrefabPath);
            }
            finally
            {
                Object.DestroyImmediate(root);
            }
        }

        /// <summary>
        /// A jointed mannequin in a red tunic that fights back: eyes, a sword held in its right
        /// hand and a SparringPartner that swings at the player when in reach. It never blocks.
        /// Blows make it flinch, stagger or fall (ragdoll) and get up; it respawns after dying.
        /// </summary>
        private static GameObject BuildSparringPrefab(Palette palette, WeaponDefinition sword)
        {
            var root = new GameObject("SparringDummy");
            try
            {
                BuildMannequinBody(root, palette.SparringCloth, palette);

                var eye = new GameObject("ViewAnchor").transform;
                eye.SetParent(root.transform, false);
                eye.localPosition = MannequinFactory.EyePosition;
                var weaponRig = new GameObject("WeaponRig").transform;
                weaponRig.SetParent(eye, false);

                root.AddComponent<Stamina>();
                AddCombatant(root, sword, eye, weaponRig);
                root.AddComponent<SparringPartner>();
                root.AddComponent<HitReactions>();
                return PrefabUtility.SaveAsPrefabAsset(root, SparringPrefabPath);
            }
            finally
            {
                Object.DestroyImmediate(root);
            }
        }

        /// <summary>
        /// An unarmed jointed mannequin that only takes blows: the place to try staggers from
        /// every side, knockdowns and the ragdoll death without being hit back.
        /// </summary>
        private static GameObject BuildMannequinPrefab(Palette palette)
        {
            var root = new GameObject("TrainingMannequin");
            try
            {
                BuildMannequinBody(root, palette.Sand, palette);
                root.AddComponent<HitReactions>();
                return PrefabUtility.SaveAsPrefabAsset(root, MannequinPrefabPath);
            }
            finally
            {
                Object.DestroyImmediate(root);
            }
        }

        /// <summary>
        /// The M3 opponent: a mannequin in an ochre tunic that walks on a CharacterController like the
        /// player and fights with a DuelistBrain (reads your windups, blocks, parries, feints,
        /// punishes). No respawn: the duel mode decides what happens when it dies.
        /// </summary>
        private static GameObject BuildDuelistPrefab(Palette palette, WeaponDefinition sword)
        {
            var root = new GameObject("Duelist");
            try
            {
                AddCharacterController(root);
                root.AddComponent<Health>();
                MannequinFactory.Build(root, palette.DuelistCloth, palette.Skin, palette.Trousers);
                AddSoldierBody(root);

                var eye = new GameObject("ViewAnchor").transform;
                eye.SetParent(root.transform, false);
                eye.localPosition = MannequinFactory.EyePosition;
                var motor = root.AddComponent<FirstPersonMotor>();
                var serializedMotor = new SerializedObject(motor);
                serializedMotor.FindProperty("cameraAnchor").objectReferenceValue = eye;
                serializedMotor.ApplyModifiedPropertiesWithoutUndo();

                var weaponRig = new GameObject("WeaponRig").transform;
                weaponRig.SetParent(eye, false);

                root.AddComponent<Stamina>();
                AddCombatant(root, sword, eye, weaponRig);
                root.AddComponent<HitReactions>();
                root.AddComponent<DuelistBrain>();
                return PrefabUtility.SaveAsPrefabAsset(root, DuelistPrefabPath);
            }
            finally
            {
                Object.DestroyImmediate(root);
            }
        }

        private static CharacterController AddCharacterController(GameObject root)
        {
            var controller = root.AddComponent<CharacterController>();
            controller.height = CapsuleHeight;
            controller.radius = CapsuleRadius;
            controller.center = new Vector3(0f, CapsuleHeight * 0.5f, 0f);
            controller.stepOffset = 0.35f;
            controller.slopeLimit = 45f;
            controller.skinWidth = 0.03f;
            // Default 0.001 drops every Move smaller than 1 mm, i.e. all of them at high frame rates.
            controller.minMoveDistance = 0f;
            return controller;
        }

        /// <summary>Health, the respawning TrainingDummy behaviour and the 11-bone body.</summary>
        private static void BuildMannequinBody(GameObject root, Material cloth, Palette palette)
        {
            root.AddComponent<Health>();
            MannequinFactory.Build(root, cloth, palette.Skin, palette.Trousers);
            AddSoldierBody(root);
            root.AddComponent<TrainingDummy>();
        }

        /// <summary>A random soldier worn over the mannequin (its primitives are hidden in play).</summary>
        private static void AddSoldierBody(GameObject root, bool firstPerson = false)
        {
            if (s_soldierLooks == null || s_soldierLooks.Length == 0)
            {
                return;
            }

            var body = root.AddComponent<SoldierBody>();
            var serialized = new SerializedObject(body);
            SerializedProperty list = serialized.FindProperty("looks");
            list.arraySize = s_soldierLooks.Length;
            for (int i = 0; i < s_soldierLooks.Length; i++)
            {
                list.GetArrayElementAtIndex(i).objectReferenceValue = s_soldierLooks[i];
            }

            serialized.FindProperty("firstPerson").boolValue = firstPerson;
            serialized.FindProperty("look").intValue = firstPerson ? 0 : -1; // the player is always the same soldier
            serialized.FindProperty("swingTrack").objectReferenceValue = AssetDatabase.LoadAssetAtPath<TextAsset>(SoldierAnimationBuilder.AxeTrackPath);
            serialized.ApplyModifiedPropertiesWithoutUndo();
        }

        private static void BuildDummyBody(GameObject root, Palette palette, Material cloth)
        {
            var body = root.AddComponent<Rigidbody>();
            body.mass = 30f;
            body.isKinematic = true;
            body.interpolation = RigidbodyInterpolation.Interpolate;
            body.collisionDetectionMode = CollisionDetectionMode.ContinuousSpeculative;
            root.AddComponent<Health>();
            root.AddComponent<TrainingDummy>();

            SurfaceKind torsoSurface = SurfaceKind.Straw;
            Zone(PrimitiveType.Capsule, "Leg_L", root.transform, new Vector3(-0.1f, 0.45f, 0f), new Vector3(0.16f, 0.45f, 0.16f), palette.Wood, BodyZone.Leg, SurfaceKind.Wood);
            Zone(PrimitiveType.Capsule, "Leg_R", root.transform, new Vector3(0.1f, 0.45f, 0f), new Vector3(0.16f, 0.45f, 0.16f), palette.Wood, BodyZone.Leg, SurfaceKind.Wood);
            Zone(PrimitiveType.Capsule, "Torso", root.transform, new Vector3(0f, 1.3f, 0f), new Vector3(0.42f, 0.4f, 0.28f), cloth, BodyZone.Torso, torsoSurface);
            Zone(PrimitiveType.Cube, "Arm_L", root.transform, new Vector3(-0.38f, 1.5f, 0f), new Vector3(0.42f, 0.1f, 0.1f), palette.Wood, BodyZone.Arm, SurfaceKind.Wood);
            Zone(PrimitiveType.Cube, "Arm_R", root.transform, new Vector3(0.38f, 1.5f, 0f), new Vector3(0.42f, 0.1f, 0.1f), palette.Wood, BodyZone.Arm, SurfaceKind.Wood);
            Zone(PrimitiveType.Sphere, "Head", root.transform, new Vector3(0f, 1.86f, 0f), Vector3.one * 0.26f, palette.Straw, BodyZone.Head, SurfaceKind.Straw);
        }

        private static void Zone(PrimitiveType type, string name, Transform parent, Vector3 localPosition,
            Vector3 localScale, Material material, BodyZone zone, SurfaceKind surface)
        {
            GameObject go = Solid(type, name, parent, localPosition, localScale, material);
            SetZone(go.AddComponent<HitZone>(), zone, surface);
        }

        // ---------------------------------------------------------------- scene

        private static void BuildScene(Palette palette, GameObject playerPrefab, GameObject dummyPrefab,
            GameObject sparringPrefab, GameObject mannequinPrefab, GameObject duelistPrefab, ImpactEffectLibrary effects)
        {
            var scene = EditorSceneManager.NewScene(NewSceneSetup.DefaultGameObjects, NewSceneMode.Single);

            ConfigureSunAndCamera(out Camera mainCamera);
            var app = new GameObject("App");
            app.AddComponent<DisplayHotkeys>();
            app.AddComponent<CombatHud>();
            app.AddComponent<HitStop>();
            app.AddComponent<ImpactEffects>().Library = effects;
            app.AddComponent<CombatAudio>().Library = SoundLibraryBuilder.Load();
            app.AddComponent<PauseMenu>();
            app.AddComponent<MenuLoadout>().Weapons = WeaponsBuilder.LoadCatalog();

            Transform environment = new GameObject("Environment").transform;
            BuildGround(environment, palette);
            BuildWalls(environment, palette);
            BuildTrainingDummies(environment, dummyPrefab, scene);
            var sparring = (GameObject)PrefabUtility.InstantiatePrefab(sparringPrefab, scene);
            sparring.transform.SetParent(environment, false);
            sparring.transform.localPosition = SparringSpot;
            sparring.transform.LookAt(PlayerSpawn);
            var mannequin = (GameObject)PrefabUtility.InstantiatePrefab(mannequinPrefab, scene);
            mannequin.transform.SetParent(environment, false);
            mannequin.transform.localPosition = MannequinSpot;
            mannequin.transform.LookAt(PlayerSpawn);
            PlaceTrainingDuelist(environment, duelistPrefab, scene);
            BuildTraversalTests(environment, palette);

            var player = (GameObject)PrefabUtility.InstantiatePrefab(playerPrefab, scene);
            player.transform.SetPositionAndRotation(PlayerSpawn, Quaternion.identity);

            BuildFirstPersonCamera(player.GetComponent<FirstPersonMotor>().CameraAnchor, mainCamera);

            EditorSceneManager.SaveScene(scene, ScenePath);
            GameScenesBuilder.ApplyBuildScenes();
        }

        private static void ConfigureSunAndCamera(out Camera mainCamera)
        {
            var sun = Object.FindAnyObjectByType<Light>();
            sun.name = "Sun";
            sun.transform.rotation = Quaternion.Euler(48f, -35f, 0f);
            sun.shadows = LightShadows.Soft;

            mainCamera = Camera.main;
            mainCamera.nearClipPlane = 0.05f;
            mainCamera.farClipPlane = 500f;
            mainCamera.gameObject.AddComponent<CinemachineBrain>();
            RenderQuality.Apply(mainCamera);
        }

        private static void BuildFirstPersonCamera(Transform anchor, Camera mainCamera)
        {
            var go = new GameObject("FirstPersonCamera");
            var vcam = go.AddComponent<CinemachineCamera>();
            vcam.Target.TrackingTarget = anchor;
            vcam.Lens.FieldOfView = 70f;
            vcam.Lens.NearClipPlane = mainCamera.nearClipPlane;
            vcam.Lens.FarClipPlane = mainCamera.farClipPlane;

            go.AddComponent<CinemachineHardLockToTarget>();
            go.AddComponent<CinemachineRotateWithFollowTarget>();
            // Hit shake (game feel, M2) arrives as Cinemachine impulses.
            go.AddComponent<CinemachineImpulseListener>();

            go.transform.SetPositionAndRotation(anchor.position, anchor.rotation);
        }

        private static void BuildGround(Transform parent, Palette palette)
        {
            GameObject ground = Solid(PrimitiveType.Plane, "Ground", parent, Vector3.zero,
                new Vector3(ArenaHalfSize / 5f, 1f, ArenaHalfSize / 5f), palette.Ground);
            GameObjectUtility.SetStaticEditorFlags(ground, StaticEditorFlags.BatchingStatic | StaticEditorFlags.ContributeGI);
            ground.AddComponent<Surface>().Kind = SurfaceKind.Dirt; // walls, steps and ramps default to stone

            // Sand duelling ring: visual only, the ground plane carries the collision.
            Visual(PrimitiveType.Cylinder, "DuelRing", parent, new Vector3(0f, 0.01f, 0f), new Vector3(16f, 0.01f, 16f), palette.Sand);
        }

        private static void BuildWalls(Transform parent, Palette palette)
        {
            const float height = 3f;
            const float thickness = 1f;
            float length = ArenaHalfSize * 2f + thickness;
            float y = height * 0.5f;

            Solid(PrimitiveType.Cube, "Wall_N", parent, new Vector3(0f, y, ArenaHalfSize), new Vector3(length, height, thickness), palette.Wall);
            Solid(PrimitiveType.Cube, "Wall_S", parent, new Vector3(0f, y, -ArenaHalfSize), new Vector3(length, height, thickness), palette.Wall);
            Solid(PrimitiveType.Cube, "Wall_E", parent, new Vector3(ArenaHalfSize, y, 0f), new Vector3(thickness, height, length), palette.Wall);
            Solid(PrimitiveType.Cube, "Wall_W", parent, new Vector3(-ArenaHalfSize, y, 0f), new Vector3(thickness, height, length), palette.Wall);
        }

        /// <summary>A duellist at the far end that respawns and only fights within a few metres.</summary>
        private static void PlaceTrainingDuelist(Transform parent, GameObject duelistPrefab, UnityEngine.SceneManagement.Scene scene)
        {
            var duelist = (GameObject)PrefabUtility.InstantiatePrefab(duelistPrefab, scene);
            duelist.transform.SetParent(parent, false);
            duelist.transform.localPosition = DuelistSpot;
            duelist.transform.LookAt(PlayerSpawn);
            duelist.AddComponent<TrainingDummy>();
            var brain = new SerializedObject(duelist.GetComponent<DuelistBrain>());
            brain.FindProperty("awarenessRange").floatValue = TrainingDuelistAwareness;
            brain.ApplyModifiedPropertiesWithoutUndo();
        }

        /// <summary>Human-sized targets with head, torso, arm and leg hit zones, facing the spawn.</summary>
        private static void BuildTrainingDummies(Transform parent, GameObject dummyPrefab, UnityEngine.SceneManagement.Scene scene)
        {
            Vector3[] spots = { new Vector3(-4f, 0f, 6f), new Vector3(0f, 0f, 8f), new Vector3(4f, 0f, 6f) };
            for (int i = 0; i < spots.Length; i++)
            {
                var dummy = (GameObject)PrefabUtility.InstantiatePrefab(dummyPrefab, scene);
                dummy.name = $"TrainingDummy_{i + 1}";
                dummy.transform.SetParent(parent, false);
                dummy.transform.localPosition = spots[i];
                dummy.transform.LookAt(new Vector3(0f, 0f, -8f));
            }
        }

        /// <summary>Stairs, crates and a ramp to check step offset, jump height and slope limit.</summary>
        private static void BuildTraversalTests(Transform parent, Palette palette)
        {
            Transform stairs = new GameObject("Stairs_0.25m").transform;
            stairs.SetParent(parent, false);
            for (int i = 0; i < 6; i++)
            {
                float top = 0.25f * (i + 1);
                Solid(PrimitiveType.Cube, $"Step_{i + 1}", stairs, new Vector3(12f, top * 0.5f, -6f + i * 0.6f),
                    new Vector3(3f, top, 0.6f), palette.Stone);
            }

            Wooden(Solid(PrimitiveType.Cube, "Crate_0.6m", parent, new Vector3(-10f, 0.3f, -4f), new Vector3(1.2f, 0.6f, 1.2f), palette.Wood));
            Wooden(Solid(PrimitiveType.Cube, "Crate_1.0m", parent, new Vector3(-12.5f, 0.5f, -4f), new Vector3(1.2f, 1f, 1.2f), palette.Wood));
            Wooden(Solid(PrimitiveType.Cube, "Crate_1.5m_TooHigh", parent, new Vector3(-15f, 0.75f, -4f), new Vector3(1.2f, 1.5f, 1.2f), palette.Wood));

            GameObject ramp30 = Solid(PrimitiveType.Cube, "Ramp_30deg", parent, new Vector3(18f, 1f, 6f), new Vector3(3f, 0.2f, 6f), palette.Stone);
            ramp30.transform.rotation = Quaternion.Euler(-30f, 0f, 0f);
            GameObject ramp50 = Solid(PrimitiveType.Cube, "Ramp_50deg_TooSteep", parent, new Vector3(22f, 1.5f, 6f), new Vector3(3f, 0.2f, 6f), palette.Stone);
            ramp50.transform.rotation = Quaternion.Euler(-50f, 0f, 0f);
        }

        // ---------------------------------------------------------------- helpers

        /// <summary>Primitive with its collider.</summary>
        private static GameObject Solid(PrimitiveType type, string name, Transform parent, Vector3 localPosition,
            Vector3 localScale, Material material)
        {
            GameObject go = GameObject.CreatePrimitive(type);
            go.name = name;
            go.transform.SetParent(parent, false);
            go.transform.localPosition = localPosition;
            go.transform.localScale = localScale;
            go.GetComponent<MeshRenderer>().sharedMaterial = material;
            return go;
        }

        private static void Wooden(GameObject go) => go.AddComponent<Surface>().Kind = SurfaceKind.Wood;

        /// <summary>Primitive without a collider (looks only).</summary>
        private static GameObject Visual(PrimitiveType type, string name, Transform parent, Vector3 localPosition,
            Vector3 localScale, Material material, Vector3 localEuler = default)
        {
            GameObject go = Solid(type, name, parent, localPosition, localScale, material);
            go.transform.localEulerAngles = localEuler;
            Object.DestroyImmediate(go.GetComponent<Collider>());
            return go;
        }

        private static void RemoveTemplateScene()
        {
            if (AssetDatabase.LoadAssetAtPath<SceneAsset>(TemplateScenePath) != null)
            {
                AssetDatabase.DeleteAsset(TemplateScenePath);
            }

            if (AssetDatabase.IsValidFolder("Assets/Scenes") && AssetDatabase.FindAssets(string.Empty, new[] { "Assets/Scenes" }).Length == 0)
            {
                AssetDatabase.DeleteAsset("Assets/Scenes");
            }
        }

        internal static void EnsureFolder(string path)
        {
            if (AssetDatabase.IsValidFolder(path))
            {
                return;
            }

            string parent = System.IO.Path.GetDirectoryName(path).Replace('\\', '/');
            EnsureFolder(parent);
            AssetDatabase.CreateFolder(parent, System.IO.Path.GetFileName(path));
        }
    }
}
