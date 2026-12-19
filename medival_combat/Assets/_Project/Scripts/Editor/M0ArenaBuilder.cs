using MedievalCombat.App;
using MedievalCombat.Characters;
using Unity.Cinemachine;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;

namespace MedievalCombat.EditorTools
{
    /// <summary>
    /// Builds the M0 test arena and the placeholder player prefab from code, so the scene can be
    /// regenerated (menu: Medieval Combat > Build M0 Arena, or batch mode with
    /// -executeMethod MedievalCombat.EditorTools.M0ArenaBuilder.Build).
    /// Re-running overwrites the scene, prefab and materials it owns.
    /// </summary>
    public static class M0ArenaBuilder
    {
        private const string Root = "Assets/_Project";
        private const string MaterialsFolder = Root + "/Materials";
        private const string PrefabsFolder = Root + "/Prefabs";
        private const string ScenesFolder = Root + "/Scenes";

        public const string PlayerPrefabPath = PrefabsFolder + "/Player.prefab";
        public const string ScenePath = ScenesFolder + "/M0_Arena.unity";
        private const string TemplateScenePath = "Assets/Scenes/SampleScene.unity";

        // Player proportions (metres). The eyes sit slightly in front of the head centre.
        private const float CapsuleHeight = 1.8f;
        private const float CapsuleRadius = 0.3f;
        private static readonly Vector3 EyePosition = new Vector3(0f, 1.66f, 0.08f);
        private static readonly Vector3 PlayerSpawn = new Vector3(0f, 0f, -8f);

        private const float ArenaHalfSize = 30f;

        [MenuItem("Medieval Combat/Build M0 Arena")]
        public static void Build()
        {
            EnsureFolder(MaterialsFolder);
            EnsureFolder(PrefabsFolder);
            EnsureFolder(ScenesFolder);

            Palette palette = CreatePalette();
            GameObject playerPrefab = BuildPlayerPrefab(palette);
            BuildScene(palette, playerPrefab);
            RemoveTemplateScene();

            AssetDatabase.SaveAssets();
            Debug.Log($"[M0ArenaBuilder] Built {ScenePath} and {PlayerPrefabPath}");
        }

        // ---------------------------------------------------------------- materials

        private readonly struct Palette
        {
            public readonly Material Ground, Sand, Wall, Wood, Straw, Tunic, Trousers, Skin, Stone;

            public Palette(Material ground, Material sand, Material wall, Material wood, Material straw,
                Material tunic, Material trousers, Material skin, Material stone)
            {
                Ground = ground; Sand = sand; Wall = wall; Wood = wood; Straw = straw;
                Tunic = tunic; Trousers = trousers; Skin = skin; Stone = stone;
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
            stone: LitMaterial("M_Stone", new Color(0.60f, 0.60f, 0.62f)));

        private static Material LitMaterial(string name, Color color, float smoothness = 0.15f)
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
            EditorUtility.SetDirty(material);
            return material;
        }

        // ---------------------------------------------------------------- player

        private static GameObject BuildPlayerPrefab(Palette palette)
        {
            var root = new GameObject("Player");
            try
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

                var anchor = new GameObject("CameraAnchor").transform;
                anchor.SetParent(root.transform, false);
                anchor.localPosition = EyePosition;

                BuildPlaceholderBody(root.transform, palette);

                var motor = root.AddComponent<FirstPersonMotor>();
                var serializedMotor = new SerializedObject(motor);
                serializedMotor.FindProperty("cameraAnchor").objectReferenceValue = anchor;
                serializedMotor.ApplyModifiedPropertiesWithoutUndo();

                root.AddComponent<PlayerInputReader>();

                return PrefabUtility.SaveAsPrefabAsset(root, PlayerPrefabPath);
            }
            finally
            {
                Object.DestroyImmediate(root);
            }
        }

        /// <summary>
        /// Primitive stand-in for the real character so that looking down shows a body.
        /// The head only casts shadows: the camera sits inside it.
        /// </summary>
        private static void BuildPlaceholderBody(Transform parent, Palette palette)
        {
            Transform body = new GameObject("PlaceholderBody").transform;
            body.SetParent(parent, false);

            Visual(PrimitiveType.Capsule, "Leg_L", body, new Vector3(-0.11f, 0.45f, 0f), new Vector3(0.17f, 0.45f, 0.17f), palette.Trousers);
            Visual(PrimitiveType.Capsule, "Leg_R", body, new Vector3(0.11f, 0.45f, 0f), new Vector3(0.17f, 0.45f, 0.17f), palette.Trousers);
            Visual(PrimitiveType.Capsule, "Torso", body, new Vector3(0f, 1.18f, 0f), new Vector3(0.42f, 0.38f, 0.26f), palette.Tunic);
            Visual(PrimitiveType.Capsule, "Arm_L", body, new Vector3(-0.29f, 1.2f, 0.05f), new Vector3(0.12f, 0.3f, 0.12f), palette.Tunic, new Vector3(15f, 0f, 8f));
            Visual(PrimitiveType.Capsule, "Arm_R", body, new Vector3(0.29f, 1.2f, 0.05f), new Vector3(0.12f, 0.3f, 0.12f), palette.Tunic, new Vector3(15f, 0f, -8f));
            Visual(PrimitiveType.Sphere, "Hand_L", body, new Vector3(-0.33f, 0.92f, 0.14f), Vector3.one * 0.1f, palette.Skin);
            Visual(PrimitiveType.Sphere, "Hand_R", body, new Vector3(0.33f, 0.92f, 0.14f), Vector3.one * 0.1f, palette.Skin);

            GameObject head = Visual(PrimitiveType.Sphere, "Head", body, new Vector3(0f, 1.64f, 0f), Vector3.one * 0.24f, palette.Skin);
            head.GetComponent<MeshRenderer>().shadowCastingMode = ShadowCastingMode.ShadowsOnly;
        }

        // ---------------------------------------------------------------- scene

        private static void BuildScene(Palette palette, GameObject playerPrefab)
        {
            var scene = EditorSceneManager.NewScene(NewSceneSetup.DefaultGameObjects, NewSceneMode.Single);

            ConfigureSunAndCamera(out Camera mainCamera);
            new GameObject("App").AddComponent<DisplayHotkeys>();

            Transform environment = new GameObject("Environment").transform;
            BuildGround(environment, palette);
            BuildWalls(environment, palette);
            BuildTrainingDummies(environment, palette);
            BuildTraversalTests(environment, palette);

            var player = (GameObject)PrefabUtility.InstantiatePrefab(playerPrefab, scene);
            player.transform.SetPositionAndRotation(PlayerSpawn, Quaternion.identity);

            BuildFirstPersonCamera(player.GetComponent<FirstPersonMotor>().CameraAnchor, mainCamera);

            EditorSceneManager.SaveScene(scene, ScenePath);
            EditorBuildSettings.scenes = new[] { new EditorBuildSettingsScene(ScenePath, true) };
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

        /// <summary>Human-sized targets: later milestones hang head/torso/limb hit zones on them.</summary>
        private static void BuildTrainingDummies(Transform parent, Palette palette)
        {
            Vector3[] spots = { new Vector3(-4f, 0f, 6f), new Vector3(0f, 0f, 8f), new Vector3(4f, 0f, 6f) };
            for (int i = 0; i < spots.Length; i++)
            {
                Transform dummy = new GameObject($"TrainingDummy_{i + 1}").transform;
                dummy.SetParent(parent, false);
                dummy.localPosition = spots[i];
                dummy.LookAt(new Vector3(0f, 0f, -8f));

                Solid(PrimitiveType.Cylinder, "Post", dummy, new Vector3(0f, 0.6f, 0f), new Vector3(0.12f, 0.6f, 0.12f), palette.Wood);
                Solid(PrimitiveType.Capsule, "Torso", dummy, new Vector3(0f, 1.35f, 0f), new Vector3(0.45f, 0.4f, 0.3f), palette.Straw);
                Solid(PrimitiveType.Cube, "Arms", dummy, new Vector3(0f, 1.5f, 0f), new Vector3(1.1f, 0.1f, 0.1f), palette.Wood);
                Solid(PrimitiveType.Sphere, "Head", dummy, new Vector3(0f, 1.9f, 0f), Vector3.one * 0.26f, palette.Straw);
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

            Solid(PrimitiveType.Cube, "Crate_0.6m", parent, new Vector3(-10f, 0.3f, -4f), new Vector3(1.2f, 0.6f, 1.2f), palette.Wood);
            Solid(PrimitiveType.Cube, "Crate_1.0m", parent, new Vector3(-12.5f, 0.5f, -4f), new Vector3(1.2f, 1f, 1.2f), palette.Wood);
            Solid(PrimitiveType.Cube, "Crate_1.5m_TooHigh", parent, new Vector3(-15f, 0.75f, -4f), new Vector3(1.2f, 1.5f, 1.2f), palette.Wood);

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

        private static void EnsureFolder(string path)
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
