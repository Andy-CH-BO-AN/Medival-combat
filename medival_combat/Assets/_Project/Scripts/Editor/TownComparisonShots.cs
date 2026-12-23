using System;
using System.Collections.Generic;
using System.IO;
using MedievalCombat.App;
using MedievalCombat.Arena;
using MedievalCombat.Combat;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.SceneManagement;
using Object = UnityEngine.Object;

namespace MedievalCombat.EditorTools
{
    /// <summary>
    /// Renders the medieval town scene from five fixed viewpoints to PNGs (for visual iteration and
    /// PR comparison): an aerial view matching the reference image, first-person in the market square,
    /// looking toward the stone church and tavern, the stone bridge and watermill on the river, and
    /// the south-west palisade gatehouse approach.
    ///
    /// Menu: Medieval Combat > Capture Town Comparison Shots
    /// Batch mode: -batchmode -quit -executeMethod MedievalCombat.EditorTools.TownComparisonShots.CaptureAll
    /// </summary>
    public static class TownComparisonShots
    {
        public const int Width = 1600;
        public const int Height = 900;
        private const string OutputFolder = "Screenshots";
        private const int SettleFrames = 10;
        private const int ProbeTimeoutFrames = 600;
        private const string QualityLevel = "PC";

        private static bool s_busy;

        private readonly struct View
        {
            public readonly string Name;
            public readonly Vector3 Position;
            public readonly Vector3 LookAt;
            public readonly float FieldOfView;

            public View(string name, Vector3 position, Vector3 lookAt, float fieldOfView)
            {
                Name = name;
                Position = position;
                LookAt = lookAt;
                FieldOfView = fieldOfView;
            }
        }

        [MenuItem("Medieval Combat/Capture Town Comparison Shots")]
        public static void CaptureFromMenu()
        {
            if (s_busy)
            {
                Debug.LogWarning("[TownComparisonShots] a capture is already waiting");
                return;
            }

            if (EditorApplication.isPlayingOrWillChangePlaymode)
            {
                Debug.LogError("[TownComparisonShots] leave play mode first");
                return;
            }

            SceneSetup[] setup = EditorSceneManager.GetSceneManagerSetup();
            bool opened = !OnlyTownSceneOpen();
            if (opened && (!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo() || !OpenTownScene()))
            {
                return;
            }

            var steady = new Steady();
            EditorApplication.LockReloadAssemblies();
            DynamicGI.UpdateEnvironment();
            MedievalTown town = Object.FindAnyObjectByType<MedievalTown>();
            ReflectionProbe probeA = town?.ReflectionProbe;
            ReflectionProbe probeB = town?.RiverReflectionProbe;
            int idA = probeA != null ? probeA.RenderProbe() : -1;
            int idB = probeB != null ? probeB.RenderProbe() : -1;
            int frames = 0;
            s_busy = true;
            EditorApplication.CallbackFunction wait = null;
            wait = () =>
            {
                frames++;
                bool doneA = probeA == null || probeA.IsFinishedRendering(idA);
                bool doneB = probeB == null || probeB.IsFinishedRendering(idB);
                if (!EditorApplication.isPlayingOrWillChangePlaymode && (frames < SettleFrames || !doneA || !doneB) && frames < ProbeTimeoutFrames)
                {
                    EditorApplication.QueuePlayerLoopUpdate();
                    SceneView.RepaintAll();
                    return;
                }

                EditorApplication.update -= wait;
                s_busy = false;
                string folder = null;
                try
                {
                    if (EditorApplication.isPlayingOrWillChangePlaymode || !OnlyTownSceneOpen())
                    {
                        return;
                    }

                    folder = Capture();
                }
                finally
                {
                    steady.Dispose();
                    EditorApplication.UnlockReloadAssemblies();
                    if (opened && !EditorApplication.isPlayingOrWillChangePlaymode && setup.Length > 0
                        && Array.TrueForAll(setup, s => !string.IsNullOrEmpty(s.path)))
                    {
                        EditorSceneManager.RestoreSceneManagerSetup(setup);
                    }
                }

                if (!string.IsNullOrEmpty(folder))
                {
                    EditorUtility.RevealInFinder(folder);
                }
            };
            EditorApplication.update += wait;
        }

        /// <summary>Batch-mode entry point: opens Duel_MedievalTown and saves the five views.</summary>
        public static void CaptureAll()
        {
            if (!OnlyTownSceneOpen() && !OpenTownScene())
            {
                throw new InvalidOperationException("[TownComparisonShots] could not open " + GameScenesBuilder.DuelTownScenePath);
            }

            using (new Steady())
            {
                DynamicGI.UpdateEnvironment();
                MedievalTown town = Object.FindAnyObjectByType<MedievalTown>();
                town?.ReflectionProbe?.RenderProbe();
                town?.RiverReflectionProbe?.RenderProbe();
                Capture();
            }
        }

        private static bool OnlyTownSceneOpen() =>
            SceneManager.sceneCount == 1 && SceneManager.GetActiveScene().path == GameScenesBuilder.DuelTownScenePath;

        private static bool OpenTownScene()
        {
            Scene scene = EditorSceneManager.OpenScene(GameScenesBuilder.DuelTownScenePath, OpenSceneMode.Single);
            return scene.IsValid() && scene.isLoaded;
        }

        private static List<View> Views()
        {
            Vector3 bridge = MedievalTownLayout.BridgeCenter;
            Vector3 mill = MedievalTownLayout.WatermillPosition;
            Vector3 church = MedievalTownLayout.ChurchCenter;
            return new List<View>
            {
                // Matches the reference aerial perspective (SSW looking NNE over the fortified village, church, river & hills)
                new View("1_aerial_reference", new Vector3(-6f, 44f, -76f), new Vector3(4f, 1.5f, 8f), 46f),
                // First-person combat perspective from the player's duel spawn
                new View("2_market_first_person", GameScenesBuilder.TownDuelPlayerSpawn + M0ArenaBuilder.EyePosition,
                    GameScenesBuilder.TownDuelOpponentSpawn + Vector3.up * 1.6f, 68f),
                // Market square looking NE toward stalls, stone church, graveyard & tavern
                new View("3_church_and_square", new Vector3(-9f, 3.2f, -10f), church + Vector3.up * 4.2f, 62f),
                // Riverside view framing the two-arch stone bridge and watermill wheel
                new View("4_bridge_and_watermill", new Vector3(bridge.x + 14f, 8.5f, bridge.z - 22f),
                    new Vector3((bridge.x + mill.x) * 0.5f - 2f, 2.5f, (bridge.z + mill.z) * 0.5f), 54f),
                // Eye-level approach from outside the South-West gatehouse & stone reinforcement wall
                new View("5_sw_gate_approach", new Vector3(-34f, 3.6f, -56f), new Vector3(-4f, 3.5f, -8f), 58f),
            };
        }

        private sealed class Steady : IDisposable
        {
            private readonly int _quality;
            private readonly RenderPipelineAsset _pipeline;
            private readonly int _scalingMode;
            private readonly float _renderScale;
            private readonly List<(Renderer renderer, bool wasEnabled)> _hiddenMannequins = new List<(Renderer, bool)>();
            private readonly List<GameObject> _previews = new List<GameObject>();
            private bool _disposed;

            public Steady()
            {
                _quality = QualitySettings.GetQualityLevel();
                int pc = Array.IndexOf(QualitySettings.names, QualityLevel);
                if (pc >= 0)
                {
                    QualitySettings.SetQualityLevel(pc, true);
                }

                _pipeline = GraphicsSettings.currentRenderPipeline;
                if (_pipeline != null)
                {
                    (_scalingMode, _renderScale) = SetScaling(_pipeline, 0, 1f);
                }

                // In Edit mode, Player and Opponent show bare Mannequin placeholder capsules until
                // Play mode runs SoldierBody. Hide those placeholders and place a real SagaBurst
                // soldier preview at the opponent spawn so stills show no dummy capsules.
                GameObject soldierPreview = AssetDatabase.LoadAssetAtPath<GameObject>(
                    SoldiersBuilder.PrefabsFolder + "/Soldier_VikingInfantry.prefab");
                foreach (Mannequin m in Object.FindObjectsByType<Mannequin>(FindObjectsSortMode.None))
                {
                    foreach (Renderer r in m.GetComponentsInChildren<Renderer>(true))
                    {
                        if (r.enabled)
                        {
                            _hiddenMannequins.Add((r, true));
                            r.enabled = false;
                        }
                    }

                    if (soldierPreview != null && m.GetComponent<PlayerCombatInput>() == null)
                    {
                        GameObject preview = Object.Instantiate(soldierPreview, m.transform.position, m.transform.rotation);
                        foreach (Transform t in preview.GetComponentsInChildren<Transform>(true))
                        {
                            t.gameObject.hideFlags = HideFlags.HideAndDontSave;
                        }

                        Animator anim = preview.GetComponentInChildren<Animator>();
                        if (anim != null)
                        {
                            anim.Play("Move", 0, 0.25f);
                            anim.Update(0f);
                        }

                        _previews.Add(preview);
                    }
                }
            }

            public void Dispose()
            {
                if (_disposed) return;
                _disposed = true;
                foreach (GameObject p in _previews)
                {
                    if (p != null) Object.DestroyImmediate(p);
                }

                foreach ((Renderer r, bool wasEnabled) in _hiddenMannequins)
                {
                    if (r != null) r.enabled = wasEnabled;
                }

                if (_pipeline != null)
                {
                    SetScaling(_pipeline, _scalingMode, _renderScale);
                }

                QualitySettings.SetQualityLevel(_quality, true);
            }

            private static (int mode, float scale) SetScaling(RenderPipelineAsset asset, int mode, float scale)
            {
                var serialized = new SerializedObject(asset);
                SerializedProperty modeProperty = serialized.FindProperty("m_ScalingMode");
                SerializedProperty scaleProperty = serialized.FindProperty("m_RenderScale");
                if (modeProperty == null || scaleProperty == null)
                {
                    return (mode, scale);
                }

                (int mode, float scale) previous = (modeProperty.intValue, scaleProperty.floatValue);
                modeProperty.intValue = mode;
                scaleProperty.floatValue = scale;
                serialized.ApplyModifiedPropertiesWithoutUndo();
                return previous;
            }
        }

        private static string Capture()
        {
            string folder = Path.Combine(Path.GetDirectoryName(Application.dataPath), OutputFolder,
                "town-" + DateTime.Now.ToString("yyyyMMdd-HHmmss-fff"));
            Directory.CreateDirectory(folder);
            List<View> views = Views();

            GameObject go = null;
            RenderTexture rt = null;
            Texture2D texture = null;
            RenderTexture previous = RenderTexture.active;
            try
            {
                go = new GameObject("~TownComparisonCamera") { hideFlags = HideFlags.HideAndDontSave };
                rt = new RenderTexture(Width, Height, 24, RenderTextureFormat.ARGB32, RenderTextureReadWrite.sRGB);
                texture = new Texture2D(Width, Height, TextureFormat.RGB24, false);
                Camera camera = go.AddComponent<Camera>();
                camera.enabled = false;
                camera.nearClipPlane = 0.05f;
                camera.farClipPlane = 600f;
                RenderQuality.Apply(camera, singleFrame: true);
                camera.targetTexture = rt;

                // Warm-up render so shader variants and streamed textures are fully resident before Shot 1.
                if (views.Count > 0)
                {
                    View first = views[0];
                    camera.transform.SetPositionAndRotation(first.Position, Quaternion.LookRotation(first.LookAt - first.Position));
                    camera.fieldOfView = first.FieldOfView;
                    camera.Render();
                }

                foreach (View view in views)
                {
                    camera.transform.SetPositionAndRotation(view.Position, Quaternion.LookRotation(view.LookAt - view.Position));
                    camera.fieldOfView = view.FieldOfView;
                    camera.Render();

                    RenderTexture.active = rt;
                    texture.ReadPixels(new Rect(0, 0, Width, Height), 0, 0);
                    texture.Apply();
                    RenderTexture.active = previous;
                    File.WriteAllBytes(Path.Combine(folder, view.Name + ".png"), texture.EncodeToPNG());
                }

                camera.targetTexture = null;
            }
            finally
            {
                RenderTexture.active = previous;
                if (go != null) Object.DestroyImmediate(go);
                if (rt != null) { rt.Release(); Object.DestroyImmediate(rt); }
                if (texture != null) Object.DestroyImmediate(texture);
            }

            Debug.Log($"[TownComparisonShots] saved {views.Count} views to {folder}");
            return folder;
        }
    }
}
