using MedievalCombat.AI;
using MedievalCombat.App;
using MedievalCombat.Characters;
using MedievalCombat.Combat;
using MedievalCombat.Environment;
using MedievalCombat.Feedback;
using MedievalCombat.Modes;
using MedievalCombat.UI;
using Unity.Cinemachine;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace MedievalCombat.EditorTools
{
    /// <summary>
    /// Builds every scene of the game and their build order:
    ///   0 MainMenu           title screen (1 vs 1 單挑, 訓練場, 中古城鎮, 動畫檢視室, 離開)
    ///   1 Duel_Colosseum     the player against one duellist in the Roman colosseum
    ///   2 Duel_MedievalTown  the player against one duellist in the medieval town square
    ///   3 M0_Arena           the training ground (from M0ArenaBuilder)
    ///   4 AnimationStudio    one fighter with any body and gear, playing the move picked
    ///   5 MedievalTown       free-roam exploration of the medieval town
    /// Run from the menu (Medieval Combat > Build All Scenes) or in batch mode with
    /// -executeMethod MedievalCombat.EditorTools.GameScenesBuilder.BuildAll.
    /// </summary>
    public static class GameScenesBuilder
    {
        private const string ScenesFolder = "Assets/_Project/Scenes";
        public const string MainMenuScenePath = ScenesFolder + "/" + GameScenes.MainMenu + ".unity";
        public const string DuelScenePath = ScenesFolder + "/" + GameScenes.Duel + ".unity";
        public const string DuelTownScenePath = ScenesFolder + "/" + GameScenes.DuelTown + ".unity";
        public const string StudioScenePath = ScenesFolder + "/" + GameScenes.Studio + ".unity";
        public const string TownExploreScenePath = ScenesFolder + "/" + GameScenes.TownExplore + ".unity";
        private const string EffectsPath = "Assets/_Project/Prefabs/Effects/ImpactEffects.asset";
        private const string MarksTexturesFolder = "Assets/_Project/Textures/Marks";
        private const string MaterialsFolder = "Assets/_Project/Materials";

        public static readonly Vector3 DuelPlayerSpawn = new Vector3(0f, 0f, -9f);
        public static readonly Vector3 DuelOpponentSpawn = new Vector3(0f, 0f, 9f);
        public static readonly Vector3 TownDuelPlayerSpawn = new Vector3(0f, 0f, -8.2f);
        public static readonly Vector3 TownDuelOpponentSpawn = new Vector3(0f, 0f, 8.2f);
        public static readonly Vector3 TownExplorePlayerSpawn = new Vector3(-16f, 0f, -26f);

        [MenuItem("Medieval Combat/Build All Scenes")]
        public static void BuildAll()
        {
            M0ArenaBuilder.Build();
            BuildDuelScene();
            BuildDuelTownScene();
            BuildMainMenuScene();
            BuildStudioScene();
            BuildTownExploreScene();
            ApplyBuildScenes();
            AssetDatabase.SaveAssets();
            Debug.Log("[GameScenesBuilder] Built MainMenu, Duel_Colosseum, Duel_MedievalTown, M0_Arena, AnimationStudio and MedievalTown");
        }

        [MenuItem("Medieval Combat/Build Medieval Town Scenes")]
        public static void BuildTownScenes()
        {
            BuildDuelTownScene();
            BuildTownExploreScene();
            ApplyBuildScenes();
            AssetDatabase.SaveAssets();
            Debug.Log("[GameScenesBuilder] Built Duel_MedievalTown and MedievalTown");
        }

        /// <summary>Lists the game's scenes that exist, menu first.</summary>
        public static void ApplyBuildScenes()
        {
            var scenes = new System.Collections.Generic.List<EditorBuildSettingsScene>();
            foreach (string path in new[]
            {
                MainMenuScenePath, DuelScenePath, DuelTownScenePath,
                M0ArenaBuilder.ScenePath, StudioScenePath, TownExploreScenePath,
            })
            {
                if (AssetDatabase.LoadAssetAtPath<SceneAsset>(path) != null)
                {
                    scenes.Add(new EditorBuildSettingsScene(path, true));
                }
            }

            EditorBuildSettings.scenes = scenes.ToArray();
        }

        // ---------------------------------------------------------------- duel

        public static void BuildDuelScene()
        {
            Scene scene = EditorSceneManager.NewScene(NewSceneSetup.DefaultGameObjects, NewSceneMode.Single);
            Camera mainCamera = SetUpSunAndCamera();

            var app = new GameObject("App");
            app.AddComponent<DisplayHotkeys>();
            app.AddComponent<CombatHud>();
            app.AddComponent<HitStop>();
            app.AddComponent<ImpactEffects>().Library = AssetDatabase.LoadAssetAtPath<ImpactEffectLibrary>(EffectsPath);
            app.AddComponent<CombatAudio>().Library = SoundLibraryBuilder.Load();
            AddWeather(app);
            var marks = new SerializedObject(app.AddComponent<SandMarks>());
            marks.FindProperty("bloodMaterial").objectReferenceValue = ColosseumBuilder.Cutout($"{MaterialsFolder}/M_Mark_Blood.mat",
                $"{MarksTexturesFolder}/T_Blood_Atlas.png", new Color(0.85f, 0.8f, 0.8f), 0.6f, UnityEngine.Rendering.CullMode.Back);
            marks.FindProperty("footprintMaterial").objectReferenceValue = ColosseumBuilder.Cutout($"{MaterialsFolder}/M_Mark_Footprint.mat",
                $"{MarksTexturesFolder}/T_Footprint.png", new Color(0.78f, 0.66f, 0.5f), 0.05f, UnityEngine.Rendering.CullMode.Back);
            marks.ApplyModifiedPropertiesWithoutUndo();
            app.AddComponent<PauseMenu>();
            var match = new SerializedObject(app.AddComponent<DuelMatch>());
            match.FindProperty("weapons").objectReferenceValue = WeaponsBuilder.LoadCatalog();
            match.FindProperty("soldiers").objectReferenceValue = SoldiersBuilder.LoadRoster();
            match.ApplyModifiedPropertiesWithoutUndo();

            ColosseumBuilder.Build(new GameObject("Colosseum").transform);

            var player = (GameObject)PrefabUtility.InstantiatePrefab(Load<GameObject>(M0ArenaBuilder.PlayerPrefabPath), scene);
            player.transform.SetPositionAndRotation(DuelPlayerSpawn, Quaternion.identity);
            var duelist = (GameObject)PrefabUtility.InstantiatePrefab(Load<GameObject>(M0ArenaBuilder.DuelistPrefabPath), scene);
            duelist.name = "Opponent";
            duelist.transform.SetPositionAndRotation(DuelOpponentSpawn, Quaternion.Euler(0f, 180f, 0f));

            BuildFirstPersonCamera(player.GetComponent<FirstPersonMotor>().CameraAnchor, mainCamera);
            EditorSceneManager.SaveScene(scene, DuelScenePath);
        }

        // ---------------------------------------------------------------- medieval town duel

        public static void BuildDuelTownScene()
        {
            Scene scene = EditorSceneManager.NewScene(NewSceneSetup.DefaultGameObjects, NewSceneMode.Single);
            Camera mainCamera = SetUpTownSunAndCamera();

            var app = new GameObject("App");
            app.AddComponent<DisplayHotkeys>();
            app.AddComponent<CombatHud>();
            app.AddComponent<HitStop>();
            app.AddComponent<ImpactEffects>().Library = AssetDatabase.LoadAssetAtPath<ImpactEffectLibrary>(EffectsPath);
            app.AddComponent<CombatAudio>().Library = SoundLibraryBuilder.Load();
            AddWeather(app);
            AttachSandMarks(app);
            app.AddComponent<PauseMenu>();
            var match = new SerializedObject(app.AddComponent<DuelMatch>());
            match.FindProperty("weapons").objectReferenceValue = WeaponsBuilder.LoadCatalog();
            match.FindProperty("soldiers").objectReferenceValue = SoldiersBuilder.LoadRoster();
            match.ApplyModifiedPropertiesWithoutUndo();

            MedievalTownBuilder.Build(new GameObject("MedievalTown").transform);

            var player = (GameObject)PrefabUtility.InstantiatePrefab(Load<GameObject>(M0ArenaBuilder.PlayerPrefabPath), scene);
            player.transform.SetPositionAndRotation(TownDuelPlayerSpawn, Quaternion.identity);
            var duelist = (GameObject)PrefabUtility.InstantiatePrefab(Load<GameObject>(M0ArenaBuilder.DuelistPrefabPath), scene);
            duelist.name = "Opponent";
            duelist.transform.SetPositionAndRotation(TownDuelOpponentSpawn, Quaternion.Euler(0f, 180f, 0f));

            BuildFirstPersonCamera(player.GetComponent<FirstPersonMotor>().CameraAnchor, mainCamera);
            EditorSceneManager.SaveScene(scene, DuelTownScenePath);
        }

        // ---------------------------------------------------------------- medieval town free-roam

        public static void BuildTownExploreScene()
        {
            Scene scene = EditorSceneManager.NewScene(NewSceneSetup.DefaultGameObjects, NewSceneMode.Single);
            Camera mainCamera = SetUpTownSunAndCamera();

            var app = new GameObject("App");
            app.AddComponent<DisplayHotkeys>();
            app.AddComponent<CombatHud>();
            app.AddComponent<HitStop>();
            app.AddComponent<ImpactEffects>().Library = AssetDatabase.LoadAssetAtPath<ImpactEffectLibrary>(EffectsPath);
            app.AddComponent<CombatAudio>().Library = SoundLibraryBuilder.Load();
            AddWeather(app);
            AttachSandMarks(app);
            app.AddComponent<PauseMenu>();
            var loadout = app.AddComponent<MenuLoadout>();
            loadout.Weapons = WeaponsBuilder.LoadCatalog();
            loadout.Soldiers = SoldiersBuilder.LoadRoster();

            MedievalTownBuilder.Build(new GameObject("MedievalTown").transform);

            var player = (GameObject)PrefabUtility.InstantiatePrefab(Load<GameObject>(M0ArenaBuilder.PlayerPrefabPath), scene);
            Vector3 lookMarket = (Vector3.zero - TownExplorePlayerSpawn);
            lookMarket.y = 0f;
            player.transform.SetPositionAndRotation(TownExplorePlayerSpawn, Quaternion.LookRotation(lookMarket.normalized, Vector3.up));

            BuildFirstPersonCamera(player.GetComponent<FirstPersonMotor>().CameraAnchor, mainCamera);
            EditorSceneManager.SaveScene(scene, TownExploreScenePath);
        }

        private static void AttachSandMarks(GameObject app)
        {
            var marks = new SerializedObject(app.AddComponent<SandMarks>());
            marks.FindProperty("bloodMaterial").objectReferenceValue = ColosseumBuilder.Cutout($"{MaterialsFolder}/M_Mark_Blood.mat",
                $"{MarksTexturesFolder}/T_Blood_Atlas.png", new Color(0.85f, 0.8f, 0.8f), 0.6f, UnityEngine.Rendering.CullMode.Back);
            marks.FindProperty("footprintMaterial").objectReferenceValue = ColosseumBuilder.Cutout($"{MaterialsFolder}/M_Mark_Footprint.mat",
                $"{MarksTexturesFolder}/T_Footprint.png", new Color(0.78f, 0.66f, 0.5f), 0.05f, UnityEngine.Rendering.CullMode.Back);
            marks.ApplyModifiedPropertiesWithoutUndo();
        }

        private static Camera SetUpTownSunAndCamera()
        {
            var sun = Object.FindAnyObjectByType<Light>();
            sun.name = "Sun";
            MedievalTownBuilder.ApplyAtmosphere(sun);

            Camera camera = Camera.main;
            camera.nearClipPlane = 0.05f;
            camera.farClipPlane = 600f;
            camera.gameObject.AddComponent<CinemachineBrain>();
            RenderQuality.Apply(camera);
            return camera;
        }

        // ---------------------------------------------------------------- main menu

        public static void BuildMainMenuScene()
        {
            Scene scene = EditorSceneManager.NewScene(NewSceneSetup.DefaultGameObjects, NewSceneMode.Single);
            Camera mainCamera = SetUpSunAndCamera();
            Object.DestroyImmediate(mainCamera.GetComponent<CinemachineBrain>());

            var app = new GameObject("App");
            app.AddComponent<DisplayHotkeys>();
            MainMenu menu = app.AddComponent<MainMenu>();
            app.AddComponent<CombatAudio>().Library = SoundLibraryBuilder.Load(); // the crowd
            AddWeather(app);

            ColosseumBuilder.Build(new GameObject("Colosseum").transform);

            // Two duellists squaring up in the middle of the sand, frozen mid-guard.
            GameObject duelistPrefab = Load<GameObject>(M0ArenaBuilder.DuelistPrefabPath);
            for (int side = -1; side <= 1; side += 2)
            {
                var duelist = (GameObject)PrefabUtility.InstantiatePrefab(duelistPrefab, scene);
                duelist.name = side < 0 ? "DuelistWest" : "DuelistEast";
                duelist.transform.SetPositionAndRotation(new Vector3(side * 1.1f, 0f, 0f), Quaternion.Euler(0f, side < 0 ? 90f : -90f, 0f));
                duelist.GetComponent<DuelistBrain>().enabled = false;
            }

            // The camera rides a rig turning around the pair.
            var rig = new GameObject("MenuCameraRig").transform;
            mainCamera.transform.SetParent(rig, false);
            mainCamera.transform.localPosition = new Vector3(0f, 2.2f, -7.5f);
            mainCamera.transform.localRotation = Quaternion.Euler(4f, 0f, 0f);
            mainCamera.fieldOfView = 55f;
            var serialized = new SerializedObject(menu);
            serialized.FindProperty("orbit").objectReferenceValue = rig;
            serialized.FindProperty("weapons").objectReferenceValue = WeaponsBuilder.LoadCatalog();
            serialized.FindProperty("soldiers").objectReferenceValue = SoldiersBuilder.LoadRoster();
            serialized.FindProperty("fighterPrefab").objectReferenceValue = duelistPrefab;
            serialized.ApplyModifiedPropertiesWithoutUndo();

            EditorSceneManager.SaveScene(scene, MainMenuScenePath);
        }

        // ---------------------------------------------------------------- animation studio

        public static void BuildStudioScene()
        {
            Scene scene = EditorSceneManager.NewScene(NewSceneSetup.DefaultGameObjects, NewSceneMode.Single);
            Camera mainCamera = SetUpSunAndCamera();
            Object.DestroyImmediate(mainCamera.GetComponent<CinemachineBrain>());
            mainCamera.fieldOfView = 45f;
            StudioCamera studioCamera = mainCamera.gameObject.AddComponent<StudioCamera>();

            // A plain floor.
            var floor = GameObject.CreatePrimitive(PrimitiveType.Plane);
            floor.name = "Floor";
            floor.transform.localScale = new Vector3(10f, 1f, 10f);
            floor.GetComponent<MeshRenderer>().sharedMaterial = Load<Material>($"{MaterialsFolder}/M_Sand.mat");

            var app = new GameObject("App");
            app.AddComponent<DisplayHotkeys>();
            var studio = new SerializedObject(app.AddComponent<AnimationStudio>());
            studio.FindProperty("fighterPrefab").objectReferenceValue = Load<GameObject>(M0ArenaBuilder.DuelistPrefabPath);
            studio.FindProperty("soldiers").objectReferenceValue = SoldiersBuilder.LoadRoster();
            studio.FindProperty("weapons").objectReferenceValue = WeaponsBuilder.LoadCatalog();
            studio.FindProperty("studioCamera").objectReferenceValue = studioCamera;
            studio.ApplyModifiedPropertiesWithoutUndo();

            EditorSceneManager.SaveScene(scene, StudioScenePath);
        }

        // ---------------------------------------------------------------- shared

        internal static WeatherController AddWeather(GameObject app)
        {
            var weather = app.AddComponent<WeatherController>();
            var serialized = new SerializedObject(weather);
            serialized.FindProperty("sun").objectReferenceValue = Object.FindAnyObjectByType<Light>();
            serialized.FindProperty("skyMaterial").objectReferenceValue = ColosseumBuilder.SkyMaterial();
            serialized.FindProperty("particleMaterial").objectReferenceValue = AssetDatabase.LoadAssetAtPath<Material>($"{MaterialsFolder}/M_FX_Alpha.mat");
            serialized.FindProperty("starMaterial").objectReferenceValue = AssetDatabase.LoadAssetAtPath<Material>($"{MaterialsFolder}/M_FX_Additive.mat");
            serialized.FindProperty("followSettings").boolValue = true;
            serialized.ApplyModifiedPropertiesWithoutUndo();
            return weather;
        }

        private static Camera SetUpSunAndCamera()
        {
            var sun = Object.FindAnyObjectByType<Light>();
            sun.name = "Sun";
            ColosseumBuilder.ApplyAtmosphere(sun);

            Camera camera = Camera.main;
            camera.nearClipPlane = 0.05f;
            camera.farClipPlane = 600f;
            camera.gameObject.AddComponent<CinemachineBrain>();
            RenderQuality.Apply(camera);
            return camera;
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
            go.AddComponent<CinemachineImpulseListener>();
            go.transform.SetPositionAndRotation(anchor.position, anchor.rotation);
        }

        private static T Load<T>(string path) where T : Object
        {
            var asset = AssetDatabase.LoadAssetAtPath<T>(path);
            if (asset == null)
            {
                throw new System.InvalidOperationException($"missing {path}: run M0ArenaBuilder first");
            }

            return asset;
        }
    }
}
