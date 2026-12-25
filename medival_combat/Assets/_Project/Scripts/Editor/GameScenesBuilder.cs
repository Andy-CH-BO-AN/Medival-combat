using MedievalCombat.AI;
using MedievalCombat.App;
using MedievalCombat.Arena;
using MedievalCombat.Characters;
using MedievalCombat.Combat;
using MedievalCombat.Environment;
using MedievalCombat.Feedback;
using MedievalCombat.Lobby;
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
    ///   0 MainMenu        where the game starts: the player alone in the colosseum, picking by walking about
    ///   1 Duel_Colosseum  the player against one duellist, to the death
    ///   2 Duel_Grassland  the same duel on the open field, 400 × 400 m
    ///   3 M0_Arena        the old walled yard, kept for tests and animation shots
    ///   4 AnimationStudio one fighter with any body, gear and mount, playing the move picked
    ///   5 Training_Grassland the grassland training ground, on foot or mounted
    ///   6 Duel_MedievalTown  the same duel in the medieval town's market square
    ///   7 MedievalTown       the medieval town to walk about in
    ///   8 Duel_VikingTown    the same duel in a ring in the market square of a town in the snow
    ///   9 Explore_VikingTown the town in the snow to walk about in
    ///  10 Duel_Fortress      the same duel in the yard of a fortress
    ///  11 Explore_Fortress   the fortress to walk about in, its keep and barracks too
    /// Run from the menu (Medieval Combat > Build All Scenes) or in batch mode with
    /// -executeMethod MedievalCombat.EditorTools.GameScenesBuilder.BuildAll.
    /// </summary>
    public static class GameScenesBuilder
    {
        private const string ScenesFolder = "Assets/_Project/Scenes";
        public const string MainMenuScenePath = ScenesFolder + "/" + GameScenes.MainMenu + ".unity";
        public const string DuelScenePath = ScenesFolder + "/" + GameScenes.Duel + ".unity";
        public const string FieldDuelScenePath = ScenesFolder + "/" + GameScenes.FieldDuel + ".unity";
        public const string FieldTrainingScenePath = ScenesFolder + "/" + GameScenes.FieldTraining + ".unity";
        public const string DuelTownScenePath = ScenesFolder + "/" + GameScenes.DuelTown + ".unity";
        public const string StudioScenePath = ScenesFolder + "/" + GameScenes.Studio + ".unity";
        public const string TownExploreScenePath = ScenesFolder + "/" + GameScenes.TownExplore + ".unity";
        public const string VikingDuelScenePath = ScenesFolder + "/" + GameScenes.DuelVikingTown + ".unity";
        public const string VikingExploreScenePath = ScenesFolder + "/" + GameScenes.ExploreVikingTown + ".unity";
        public const string FortressDuelScenePath = ScenesFolder + "/" + GameScenes.DuelFortress + ".unity";
        public const string FortressExploreScenePath = ScenesFolder + "/" + GameScenes.ExploreFortress + ".unity";
        private const string EffectsPath = "Assets/_Project/Prefabs/Effects/ImpactEffects.asset";
        private const string MarksTexturesFolder = "Assets/_Project/Textures/Marks";
        private const string MaterialsFolder = "Assets/_Project/Materials";

        public static readonly Vector3 DuelPlayerSpawn = new Vector3(0f, 0f, -9f);
        public static readonly Vector3 DuelOpponentSpawn = new Vector3(0f, 0f, 9f);
        public static readonly Vector3 TownDuelPlayerSpawn = new Vector3(0f, 0f, -8.2f);
        public static readonly Vector3 TownDuelOpponentSpawn = new Vector3(0f, 0f, 8.2f);
        public static readonly Vector3 TownExplorePlayerSpawn = new Vector3(-16f, 0f, -26f);

        public static readonly Vector3 VikingDuelPlayerSpawn = new Vector3(0f, 0f, -7f);
        public static readonly Vector3 VikingDuelOpponentSpawn = new Vector3(0f, 0f, 7f);
        public static readonly Vector3 VikingExploreSpawn = new Vector3(6f, 0f, -9f);

        /// <summary>On the bridge before the main gate.</summary>
        public static readonly Vector3 FortressExploreSpawn = FortressLayout.MainGate.Out(9.5f) + Vector3.up * 0.1f;

        [MenuItem("Medieval Combat/Build All Scenes")]
        public static void BuildAll()
        {
            MountsBuilder.Build();
            M0ArenaBuilder.Build();
            BuildDuelScene();
            BuildFieldDuelScene();
            BuildFieldTrainingScene();
            BuildDuelTownScene();
            BuildMainMenuScene();
            BuildStudioScene();
            BuildTownExploreScene();
            BuildVikingTownScenes();
            BuildFortressScenes();
            ApplyBuildScenes();
            AssetDatabase.SaveAssets();
            Debug.Log("[GameScenesBuilder] Built every scene of the game");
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

        /// <summary>Only the colosseum scenes (MainMenu and Duel_Colosseum).</summary>
        [MenuItem("Medieval Combat/Build Colosseum Scenes")]
        public static void BuildColosseumScenes()
        {
            BuildDuelScene();
            BuildMainMenuScene();
            ApplyBuildScenes();
            AssetDatabase.SaveAssets();
            Debug.Log("[GameScenesBuilder] Built Duel_Colosseum and MainMenu");
        }

        /// <summary>Only the open field, leaving the other scenes as they are.</summary>
        [MenuItem("Medieval Combat/Build Field Duel Scene")]
        public static void BuildFieldDuel()
        {
            BuildFieldDuelScene();
            ApplyBuildScenes();
            AssetDatabase.SaveAssets();
            Debug.Log("[GameScenesBuilder] Built Duel_Grassland");
        }

        /// <summary>Only the grassland training ground, leaving the other scenes as they are.</summary>
        [MenuItem("Medieval Combat/Build Field Training Scene")]
        public static void BuildFieldTraining()
        {
            BuildFieldTrainingScene();
            ApplyBuildScenes();
            AssetDatabase.SaveAssets();
            Debug.Log("[GameScenesBuilder] Built Training_Grassland");
        }

        /// <summary>What the mounts are part of: the mounts themselves, both open fields, the menu and the studio.</summary>
        [MenuItem("Medieval Combat/Build Mounts And Their Scenes")]
        public static void BuildMountedScenes()
        {
            MountsBuilder.Build();
            BuildFieldDuelScene();
            BuildFieldTrainingScene();
            BuildMainMenuScene();
            BuildStudioScene();
            ApplyBuildScenes();
            AssetDatabase.SaveAssets();
            Debug.Log("[GameScenesBuilder] Built the mounts, Duel_Grassland, Training_Grassland, MainMenu and AnimationStudio");
        }

        /// <summary>Lists the game's scenes that exist, menu first.</summary>
        public static void ApplyBuildScenes()
        {
            var scenes = new System.Collections.Generic.List<EditorBuildSettingsScene>();
            foreach (string path in new[]
            {
                MainMenuScenePath, DuelScenePath, FieldDuelScenePath, M0ArenaBuilder.ScenePath, StudioScenePath, FieldTrainingScenePath,
                DuelTownScenePath, TownExploreScenePath, VikingDuelScenePath, VikingExploreScenePath,
                FortressDuelScenePath, FortressExploreScenePath,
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

        /// <summary>The duel in the colosseum.</summary>
        public static void BuildDuelScene() => BuildDuelScene(DuelScenePath, DuelPlayerSpawn, DuelOpponentSpawn, () =>
            ColosseumBuilder.Build(new GameObject("Colosseum").transform));

        /// <summary>The duel on the open field: they start 60 m apart and see each other from there.</summary>
        public static void BuildFieldDuelScene()
        {
            BuildDuelScene(FieldDuelScenePath, OnField(0f, -30f), OnField(0f, 30f), BuildField, sunHeight: 38f, awareness: 600f, openField: true);
        }

        private static Vector3 OnField(float x, float z) => GrasslandLayout.OnGround(x, z) + Vector3.up * 0.05f;

        private static void BuildField()
        {
            RenderSettings.ambientIntensity = 1.3f; // open sky all round: softer shade than between the stands
            GrasslandBuilder.Build(new GameObject("Grassland").transform);
        }

        private static void BuildTrainingField()
        {
            RenderSettings.ambientIntensity = 1.3f;
            GrasslandBuilder.Build(new GameObject("Grassland").transform, training: true);
        }

        /// <summary>
        /// The grassland training ground: flattened spawn, duel ring and 0–110 m shooting lane,
        /// trees cleared from the yard, with the targets, the melee posts, the weapon and shield racks,
        /// the stable of mounts, the instructors at the rope ring, and the timber, stone, straw and
        /// cloth round them. The masters who teach the drills come in play.
        /// </summary>
        public static void BuildFieldTrainingScene()
        {
            Scene scene = EditorSceneManager.NewScene(NewSceneSetup.DefaultGameObjects, NewSceneMode.Single);
            Camera mainCamera = SetUpSunAndCamera(38f);
            GameObject app = BuildApp(openField: true);
            app.AddComponent<TrainingLook>();
            var loadout = app.AddComponent<MenuLoadout>();
            loadout.Weapons = WeaponsBuilder.LoadCatalog();
            loadout.Soldiers = SoldiersBuilder.LoadRoster();
            loadout.Mounts = MountsBuilder.LoadRoster();
            var yard = app.AddComponent<TrainingYard>();
            yard.Weapons = loadout.Weapons;
            yard.Soldiers = loadout.Soldiers;
            yard.Mounts = loadout.Mounts;
            var duel = app.AddComponent<TrainingDuel>();
            duel.Soldiers = loadout.Soldiers;
            duel.Weapons = loadout.Weapons;
            app.AddComponent<TrainingLessons>().FighterPrefab = Load<GameObject>(M0ArenaBuilder.DuelistPrefabPath);
            BuildTrainingField();
            TrainingRangeBuilder.Build(scene);
            TrainingYardBuilder.Build(scene);
            TrainingDuelBuilder.Build(scene);
            TrainingRangeBuilder.BuildGround();

            var player = (GameObject)PrefabUtility.InstantiatePrefab(Load<GameObject>(M0ArenaBuilder.PlayerPrefabPath), scene);
            Vector3 spawn = TrainingLayout.OnGround(TrainingLayout.Spawn.x, TrainingLayout.Spawn.z) + Vector3.up * 0.05f;
            player.transform.SetPositionAndRotation(spawn, Quaternion.identity);
            BuildFirstPersonCamera(player.GetComponent<FirstPersonMotor>().CameraAnchor, mainCamera);
            EditorSceneManager.SaveScene(scene, FieldTrainingScenePath);
        }

        /// <summary>What every place has: the feel of a blow, sounds, marks on the ground, the pause menu and, in a fight, the HUD.</summary>
        private static GameObject BuildApp(bool openField, bool hud = true)
        {
            var app = new GameObject("App");
            app.AddComponent<DisplayHotkeys>();
            if (hud)
            {
                app.AddComponent<CombatHud>();
            }

            app.AddComponent<HitStop>();
            app.AddComponent<ImpactEffects>().Library = AssetDatabase.LoadAssetAtPath<ImpactEffectLibrary>(EffectsPath);
            app.AddComponent<CombatAudio>().Library = SoundLibraryBuilder.Load();
            WeatherController weather = AddWeather(app);
            weather.SetOpenField(openField);
            var marks = new SerializedObject(app.AddComponent<SandMarks>());
            marks.FindProperty("bloodMaterial").objectReferenceValue = ColosseumBuilder.Cutout($"{MaterialsFolder}/M_Mark_Blood.mat",
                $"{MarksTexturesFolder}/T_Blood_Atlas.png", new Color(0.85f, 0.8f, 0.8f), 0.6f, UnityEngine.Rendering.CullMode.Back);
            marks.FindProperty("footprintMaterial").objectReferenceValue = ColosseumBuilder.Cutout($"{MaterialsFolder}/M_Mark_Footprint.mat",
                $"{MarksTexturesFolder}/T_Footprint.png", new Color(0.78f, 0.66f, 0.5f), 0.05f, UnityEngine.Rendering.CullMode.Back);
            marks.FindProperty("footprints").boolValue = !openField; // none show in the grass
            marks.ApplyModifiedPropertiesWithoutUndo();
            app.AddComponent<PauseMenu>();
            return app;
        }

        private static void BuildDuelScene(string path, Vector3 playerSpawn, Vector3 opponentSpawn, System.Action buildPlace,
            float sunHeight = 28f, float awareness = 0f, bool openField = false)
        {
            Scene scene = EditorSceneManager.NewScene(NewSceneSetup.DefaultGameObjects, NewSceneMode.Single);
            Camera mainCamera = SetUpSunAndCamera(sunHeight);

            GameObject app = BuildApp(openField);
            var match = new SerializedObject(app.AddComponent<DuelMatch>());
            match.FindProperty("weapons").objectReferenceValue = WeaponsBuilder.LoadCatalog();
            match.FindProperty("soldiers").objectReferenceValue = SoldiersBuilder.LoadRoster();
            match.FindProperty("mounts").objectReferenceValue = MountsBuilder.LoadRoster();
            match.ApplyModifiedPropertiesWithoutUndo();

            buildPlace();

            var player = (GameObject)PrefabUtility.InstantiatePrefab(Load<GameObject>(M0ArenaBuilder.PlayerPrefabPath), scene);
            player.transform.SetPositionAndRotation(playerSpawn, Quaternion.identity);
            var duelist = (GameObject)PrefabUtility.InstantiatePrefab(Load<GameObject>(M0ArenaBuilder.DuelistPrefabPath), scene);
            duelist.name = "Opponent";
            duelist.transform.SetPositionAndRotation(opponentSpawn, Quaternion.Euler(0f, 180f, 0f));

            if (awareness > 0f)
            {
                var brain = new SerializedObject(duelist.GetComponent<DuelistBrain>());
                brain.FindProperty("awarenessRange").floatValue = awareness;
                brain.ApplyModifiedPropertiesWithoutUndo();
            }

            BuildFirstPersonCamera(player.GetComponent<FirstPersonMotor>().CameraAnchor, mainCamera);
            EditorSceneManager.SaveScene(scene, path);
        }

        // ---------------------------------------------------------------- medieval town duel

        public static void BuildDuelTownScene() => BuildTownDuelScene(DuelTownScenePath, () => MedievalTownBuilder.Build(new GameObject("MedievalTown").transform, forDuels: true));

        /// <summary>A duel under the sky of the medieval town, wherever <paramref name="buildPlace"/> puts it.</summary>
        private static void BuildTownDuelScene(string path, System.Action buildPlace)
        {
            Scene scene = EditorSceneManager.NewScene(NewSceneSetup.DefaultGameObjects, NewSceneMode.Single);
            Camera mainCamera = SetUpTownSunAndCamera();

            GameObject app = BuildApp(openField: false);
            var match = new SerializedObject(app.AddComponent<DuelMatch>());
            match.FindProperty("weapons").objectReferenceValue = WeaponsBuilder.LoadCatalog();
            match.FindProperty("soldiers").objectReferenceValue = SoldiersBuilder.LoadRoster();
            match.FindProperty("mounts").objectReferenceValue = MountsBuilder.LoadRoster();
            match.ApplyModifiedPropertiesWithoutUndo();

            buildPlace();

            var player = (GameObject)PrefabUtility.InstantiatePrefab(Load<GameObject>(M0ArenaBuilder.PlayerPrefabPath), scene);
            player.transform.SetPositionAndRotation(TownDuelPlayerSpawn, Quaternion.identity);
            var duelist = (GameObject)PrefabUtility.InstantiatePrefab(Load<GameObject>(M0ArenaBuilder.DuelistPrefabPath), scene);
            duelist.name = "Opponent";
            duelist.transform.SetPositionAndRotation(TownDuelOpponentSpawn, Quaternion.Euler(0f, 180f, 0f));

            BuildFirstPersonCamera(player.GetComponent<FirstPersonMotor>().CameraAnchor, mainCamera);
            EditorSceneManager.SaveScene(scene, path);
        }

        // ---------------------------------------------------------------- medieval town free-roam

        public static void BuildTownExploreScene() => BuildTownWalkScene(TownExploreScenePath, TownExplorePlayerSpawn, Vector3.zero,
            () => MedievalTownBuilder.Build(new GameObject("MedievalTown").transform, forDuels: false));

        /// <summary>A place to walk about in under the sky of the medieval town, armed as picked before coming.</summary>
        private static void BuildTownWalkScene(string path, Vector3 spawn, Vector3 lookAt, System.Action buildPlace)
        {
            Scene scene = EditorSceneManager.NewScene(NewSceneSetup.DefaultGameObjects, NewSceneMode.Single);
            Camera mainCamera = SetUpTownSunAndCamera();

            GameObject app = BuildApp(openField: false);
            var loadout = app.AddComponent<MenuLoadout>();
            loadout.Weapons = WeaponsBuilder.LoadCatalog();
            loadout.Soldiers = SoldiersBuilder.LoadRoster();
            loadout.Mounts = MountsBuilder.LoadRoster();

            buildPlace();

            var player = (GameObject)PrefabUtility.InstantiatePrefab(Load<GameObject>(M0ArenaBuilder.PlayerPrefabPath), scene);
            Vector3 way = lookAt - spawn;
            way.y = 0f;
            player.transform.SetPositionAndRotation(spawn, Quaternion.LookRotation(way.normalized, Vector3.up));

            BuildFirstPersonCamera(player.GetComponent<FirstPersonMotor>().CameraAnchor, mainCamera);
            EditorSceneManager.SaveScene(scene, path);
        }

        // ---------------------------------------------------------------- the fortress

        [MenuItem("Medieval Combat/Build Fortress Scenes")]
        public static void BuildFortressScenes()
        {
            BuildTownDuelScene(FortressDuelScenePath, () => FortressBuilder.Build(new GameObject("Fortress").transform, forDuels: true));
            BuildTownWalkScene(FortressExploreScenePath, FortressExploreSpawn, FortressLayout.MainGate.Position,
                () => FortressBuilder.Build(new GameObject("Fortress").transform, forDuels: false));
            ApplyBuildScenes();
            AssetDatabase.SaveAssets();
            Debug.Log("[GameScenesBuilder] Built Duel_Fortress and Explore_Fortress");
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

        // ---------------------------------------------------------------- the Viking town

        [MenuItem("Medieval Combat/Build Viking Town Scenes")]
        public static void BuildVikingTownScenes()
        {
            VikingTownBuilder.Prepare();
            BuildDuelScene(VikingDuelScenePath, VikingDuelPlayerSpawn, VikingDuelOpponentSpawn, () => BuildVikingTown(true));
            BuildVikingExploreScene();
            ApplyBuildScenes();
            AssetDatabase.SaveAssets();
        }

        /// <summary>The town in the snow with only the player in it, armed as picked before he came.</summary>
        private static void BuildVikingExploreScene()
        {
            Scene scene = EditorSceneManager.NewScene(NewSceneSetup.DefaultGameObjects, NewSceneMode.Single);
            Camera mainCamera = SetUpSunAndCamera();
            GameObject app = BuildApp(openField: false);
            BuildVikingTown(false);
            var loadout = app.AddComponent<MenuLoadout>();
            loadout.Weapons = WeaponsBuilder.LoadCatalog();
            loadout.Soldiers = SoldiersBuilder.LoadRoster();
            loadout.Mounts = MountsBuilder.LoadRoster();
            var player = (GameObject)PrefabUtility.InstantiatePrefab(Load<GameObject>(M0ArenaBuilder.PlayerPrefabPath), scene);
            player.transform.SetPositionAndRotation(VikingExploreSpawn, Quaternion.Euler(0f, -52f, 0f)); // towards the mead hall
            BuildFirstPersonCamera(player.GetComponent<FirstPersonMotor>().CameraAnchor, mainCamera);
            EditorSceneManager.SaveScene(scene, VikingExploreScenePath);
        }

        private static void BuildVikingTown(bool duel)
        {
            Camera.main.farClipPlane = 2000f; // the fjord's far walls
            var marks = new SerializedObject(Object.FindAnyObjectByType<SandMarks>());
            marks.FindProperty("footprintMaterial").objectReferenceValue = ColosseumBuilder.Cutout($"{MaterialsFolder}/M_Mark_FootprintSnow.mat",
                $"{MarksTexturesFolder}/T_Footprint.png", new Color(0.55f, 0.63f, 0.76f), 0.05f, UnityEngine.Rendering.CullMode.Back);
            marks.ApplyModifiedPropertiesWithoutUndo();
            VikingTownBuilder.Build(new GameObject("VikingTown").transform, duel);
        }

        // ---------------------------------------------------------------- where the game starts

        /// <summary>
        /// The colosseum with its gates open and nobody in it: <see cref="ArenaLobby"/> brings the
        /// player and everything to pick from. Same sun and same sand as the duel, so that striking
        /// the gong does not seem to go anywhere.
        /// </summary>
        public static void BuildMainMenuScene()
        {
            Scene scene = EditorSceneManager.NewScene(NewSceneSetup.DefaultGameObjects, NewSceneMode.Single);
            Camera mainCamera = SetUpSunAndCamera();
            GameObject app = BuildApp(openField: false, hud: false);
            app.AddComponent<QuickList>();

            var colosseum = new SerializedObject(ColosseumBuilder.Build(new GameObject("Colosseum").transform));
            colosseum.FindProperty("gatesOpen").boolValue = true;
            colosseum.ApplyModifiedPropertiesWithoutUndo();

            var lobby = new SerializedObject(app.AddComponent<ArenaLobby>());
            lobby.FindProperty("weapons").objectReferenceValue = WeaponsBuilder.LoadCatalog();
            lobby.FindProperty("soldiers").objectReferenceValue = SoldiersBuilder.LoadRoster();
            lobby.FindProperty("mounts").objectReferenceValue = MountsBuilder.LoadRoster();
            lobby.FindProperty("playerPrefab").objectReferenceValue = Load<GameObject>(M0ArenaBuilder.PlayerPrefabPath);
            lobby.FindProperty("dummyPrefab").objectReferenceValue = Load<GameObject>(M0ArenaBuilder.DummyPrefabPath);
            lobby.FindProperty("opponentPrefab").objectReferenceValue = Load<GameObject>(M0ArenaBuilder.DuelistPrefabPath);
            lobby.FindProperty("view").objectReferenceValue = BuildFirstPersonCamera(null, mainCamera);
            SerializedProperty materials = lobby.FindProperty("materials");
            void Use(string part, string material) =>
                materials.FindPropertyRelative(part).objectReferenceValue = Load<Material>($"{MaterialsFolder}/{material}.mat");
            Use(nameof(PropMaterials.Wood), "M_Wood");
            Use(nameof(PropMaterials.Bronze), "Colosseum/M_Bronze");
            Use(nameof(PropMaterials.Iron), "Colosseum/M_Iron");
            Use(nameof(PropMaterials.Stone), "M_Stone");
            Use(nameof(PropMaterials.Cloth), "Colosseum/M_Col_RedCloth");
            Use(nameof(PropMaterials.Shadow), "Colosseum/M_Col_Opening");
            Use(nameof(PropMaterials.Fire), "M_FX_Additive");
            lobby.ApplyModifiedPropertiesWithoutUndo();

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
            studio.FindProperty("mounts").objectReferenceValue = MountsBuilder.LoadRoster();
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

        private static Camera SetUpSunAndCamera(float sunHeight = 28f)
        {
            var sun = Object.FindAnyObjectByType<Light>();
            sun.name = "Sun";
            ColosseumBuilder.ApplyAtmosphere(sun, sunHeight);

            Camera camera = Camera.main;
            camera.nearClipPlane = 0.05f;
            camera.farClipPlane = 600f;
            camera.gameObject.AddComponent<CinemachineBrain>();
            RenderQuality.Apply(camera);
            return camera;
        }

        /// <param name="anchor">The eyes to follow; null when the player only comes at run time.</param>
        private static CinemachineCamera BuildFirstPersonCamera(Transform anchor, Camera mainCamera)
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
            if (anchor != null)
            {
                go.transform.SetPositionAndRotation(anchor.position, anchor.rotation);
            }

            return vcam;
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
