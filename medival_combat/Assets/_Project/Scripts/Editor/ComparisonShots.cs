using System;
using System.Collections.Generic;
using System.IO;
using MedievalCombat.App;
using MedievalCombat.Arena;
using MedievalCombat.Environment;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.SceneManagement;
using Object = UnityEngine.Object;

namespace MedievalCombat.EditorTools
{
    /// <summary>
    /// Renders the duel colosseum from five fixed views to PNGs, so a visual change can be compared
    /// before and after (issue #17): first person, the opponent close up, the stands seen from the
    /// sand, the sand seen from the stands, and an aerial view. The images go to
    /// <c>medival_combat/Screenshots/&lt;date-time&gt;/</c>, which git ignores; attach them to the PR.
    ///
    /// Run it in edit mode from the menu (Medieval Combat > Capture Comparison Shots): it opens
    /// Duel_Colosseum on its own, re-renders the arena's reflection probe and waits for it,
    /// captures, and reopens the scenes you had. Play mode is refused, because the fighters move
    /// away from the views. To make two captures of the same commit match, the views come from the
    /// spawn points, each still is one render with SMAA at full resolution (TAA and the game's STP
    /// upscaling need earlier frames, so they are off while capturing), the brazier flames are held
    /// at their steady brightness, and the PC quality level is used.
    ///
    /// Batch mode: -batchmode -quit -executeMethod MedievalCombat.EditorTools.ComparisonShots.CaptureAll
    /// (without -nographics). It captures straight after opening the scene, so metal and marble may
    /// show the sky instead of the colosseum: use the menu for PR images.
    /// </summary>
    public static class ComparisonShots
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

        [MenuItem("Medieval Combat/Capture Comparison Shots")]
        public static void CaptureFromMenu()
        {
            if (s_busy)
            {
                Debug.LogWarning("[ComparisonShots] a capture is already waiting");
                return;
            }

            if (EditorApplication.isPlayingOrWillChangePlaymode)
            {
                Debug.LogError("[ComparisonShots] leave play mode first: the views assume the fighters at their spawns");
                return;
            }

            SceneSetup[] setup = EditorSceneManager.GetSceneManagerSetup();
            bool opened = !OnlyDuelSceneOpen();
            if (opened && (!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo() || !OpenDuelScene()))
            {
                return;
            }

            if (!opened && SceneManager.GetActiveScene().isDirty)
            {
                Debug.LogWarning("[ComparisonShots] the duel scene has unsaved changes; they are in the shots");
            }

            // Hold the flames and the quality level first, so the probe sees what the shots see;
            // then re-render the probe and wait (a few frames at least) until it is done. A script
            // reload during the wait would drop it, so reloads wait too.
            var steady = new Steady();
            EditorApplication.LockReloadAssemblies();
            // Opening a scene in the editor does not recompute skybox lighting (the game does it on
            // load, see RenderQuality), so do it here before the probe renders.
            DynamicGI.UpdateEnvironment();
            ReflectionProbe probe = Object.FindAnyObjectByType<Colosseum>()?.ReflectionProbe;
            int renderId = probe != null ? probe.RenderProbe() : -1;
            int frames = 0;
            s_busy = true;
            EditorApplication.CallbackFunction wait = null;
            wait = () =>
            {
                frames++;
                bool probeDone = probe == null || probe.IsFinishedRendering(renderId);
                if (!EditorApplication.isPlayingOrWillChangePlaymode && (frames < SettleFrames || !probeDone) && frames < ProbeTimeoutFrames)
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
                    if (EditorApplication.isPlayingOrWillChangePlaymode)
                    {
                        Debug.LogError("[ComparisonShots] play mode started while waiting: nothing captured");
                        return;
                    }

                    if (!OnlyDuelSceneOpen())
                    {
                        Debug.LogError("[ComparisonShots] the open scenes changed while waiting: nothing captured");
                        return;
                    }

                    if (!probeDone)
                    {
                        Debug.LogWarning("[ComparisonShots] the reflection probe did not finish; reflections may show the sky");
                    }

                    folder = Capture();
                }
                finally
                {
                    steady.Dispose();
                    EditorApplication.UnlockReloadAssemblies();
                    // Reopen the user's scenes (not in play mode, and not when one was unsaved).
                    if (opened && !EditorApplication.isPlayingOrWillChangePlaymode && setup.Length > 0
                        && Array.TrueForAll(setup, s => !string.IsNullOrEmpty(s.path)))
                    {
                        EditorSceneManager.RestoreSceneManagerSetup(setup);
                    }
                }

                EditorUtility.RevealInFinder(folder);
            };
            EditorApplication.update += wait;
        }

        /// <summary>Batch-mode entry point: opens the duel scene and saves the five views.</summary>
        public static void CaptureAll()
        {
            if (!OnlyDuelSceneOpen() && !OpenDuelScene())
            {
                throw new InvalidOperationException("[ComparisonShots] could not open " + GameScenesBuilder.DuelScenePath);
            }

            using (new Steady())
            {
                DynamicGI.UpdateEnvironment();
                Capture();
            }
        }

        /// <summary>
        /// Renders two representative duel views (first-person and stands/sky) for every
        /// <see cref="WeatherKind"/> preset into <c>Screenshots/weather-&lt;timestamp&gt;/</c>.
        /// Callable from the menu or in batch mode (<c>-executeMethod MedievalCombat.EditorTools.ComparisonShots.CaptureWeather</c>).
        /// </summary>
        [MenuItem("Medieval Combat/Capture Weather Shots")]
        public static void CaptureWeather()
        {
            if (!OnlyDuelSceneOpen() && !OpenDuelScene())
            {
                throw new InvalidOperationException("[ComparisonShots] could not open " + GameScenesBuilder.DuelScenePath);
            }

            WeatherController weather = Object.FindAnyObjectByType<WeatherController>();
            if (weather == null)
            {
                throw new InvalidOperationException("[ComparisonShots] Duel_Colosseum has no WeatherController");
            }

            string folder = Path.Combine(Path.GetDirectoryName(Application.dataPath), OutputFolder,
                "weather-" + DateTime.Now.ToString("yyyyMMdd-HHmmss"));
            Directory.CreateDirectory(folder);

            List<View> allViews = Views();
            View firstPerson = allViews[0];
            View stands = allViews[2];

            using (new Steady())
            {
                try
                {
                    foreach (WeatherKind kind in WeatherSettings.All)
                    {
                        weather.Apply(kind, simulateParticles: true);
                        CaptureViews(folder, new[]
                        {
                            new View($"{(int)kind}_{kind}_fp", firstPerson.Position, firstPerson.LookAt, firstPerson.FieldOfView),
                            new View($"{(int)kind}_{kind}_stands", stands.Position, stands.LookAt, stands.FieldOfView),
                        });
                    }
                }
                finally
                {
                    weather.Apply(WeatherKind.Clear, simulateParticles: false);
                }
            }

            Debug.Log($"[ComparisonShots] saved weather shots to {folder}");
        }

        /// <summary>True when the duel scene is the one and only open scene.</summary>
        private static bool OnlyDuelSceneOpen() =>
            SceneManager.sceneCount == 1 && SceneManager.GetActiveScene().path == GameScenesBuilder.DuelScenePath;

        private static bool OpenDuelScene()
        {
            Scene scene = EditorSceneManager.OpenScene(GameScenesBuilder.DuelScenePath, OpenSceneMode.Single);
            return scene.IsValid() && scene.isLoaded;
        }

        private static List<View> Views()
        {
            // Every view comes from the spawn points, so a fighter moved in the saved scene cannot
            // shift one view and not another.
            Vector3 eye = GameScenesBuilder.DuelPlayerSpawn + M0ArenaBuilder.EyePosition; // the player faces +Z
            Vector3 opponent = GameScenesBuilder.DuelOpponentSpawn;
            Vector3 towardPlayer = (GameScenesBuilder.DuelPlayerSpawn - opponent).normalized;

            // A seat halfway up the lowest tier, on the west side.
            const float seatD = 8f;
            Vector3 seat = ColosseumLayout.Point(Mathf.PI, seatD, ColosseumLayout.StandHeight(seatD) + 1.2f);

            return new List<View>
            {
                new View("1_first_person", eye, opponent + Vector3.up * 1.5f, 70f),
                new View("2_opponent_close", opponent + towardPlayer * 2.2f + Vector3.up * 1.6f, opponent + Vector3.up * 1.3f, 45f),
                new View("3_stands_from_sand", new Vector3(0f, 1.7f, -4f), new Vector3(0f, 9f, ColosseumLayout.ArenaB + 6f), 70f),
                new View("4_from_the_stands", seat, new Vector3(0f, 1f, 0f), 70f),
                // Close enough that the sand (up to about 105 m away) is inside the 110 m shadow
                // distance; the top of the far stands is just past it.
                new View("5_aerial", new Vector3(0f, 55f, -70f), Vector3.zero, 55f),
            };
        }

        /// <summary>
        /// While alive: the brazier flames held at their steady brightness (FireFlicker restores it
        /// when disabled), the PC quality level in use, and its pipeline asset rendering at full
        /// scale with no upscaler. The game upscales a 75 % render with STP, which is temporal: URP
        /// then forces TAA on every camera, so a single-frame still would be an STP resolve of one
        /// frame mixed with the previous view's history. Dispose puts all of it back.
        /// </summary>
        private sealed class Steady : IDisposable
        {
            private readonly List<FireFlicker> _flames = new List<FireFlicker>();
            private readonly int _quality;
            private RenderPipelineAsset _pipeline;
            private int _scalingMode;
            private float _renderScale;
            private bool _disposed;

            public Steady()
            {
                _quality = QualitySettings.GetQualityLevel();
                int pc = Array.IndexOf(QualitySettings.names, QualityLevel);
                if (pc >= 0)
                {
                    QualitySettings.SetQualityLevel(pc, true);
                }
                else
                {
                    Debug.LogWarning($"[ComparisonShots] no '{QualityLevel}' quality level; using the current one");
                }

                // Full resolution, no upscaler (URP's m_ScalingMode 0 = None), so the camera's SMAA is used.
                // Set through the serialized asset: this assembly does not reference URP.
                _pipeline = GraphicsSettings.currentRenderPipeline;
                if (_pipeline != null)
                {
                    (_scalingMode, _renderScale) = SetScaling(_pipeline, 0, 1f);
                }

                foreach (FireFlicker flame in Object.FindObjectsByType<FireFlicker>(FindObjectsSortMode.None))
                {
                    if (flame.enabled)
                    {
                        flame.enabled = false;
                        _flames.Add(flame);
                    }
                }
            }

            public void Dispose()
            {
                if (_disposed)
                {
                    return;
                }

                _disposed = true;
                foreach (FireFlicker flame in _flames)
                {
                    if (flame != null)
                    {
                        flame.enabled = true;
                    }
                }

                if (_pipeline != null)
                {
                    SetScaling(_pipeline, _scalingMode, _renderScale);
                }

                QualitySettings.SetQualityLevel(_quality, true);
            }

            /// <summary>Sets the URP asset's scaling mode and render scale, and returns the old ones.</summary>
            private static (int mode, float scale) SetScaling(RenderPipelineAsset asset, int mode, float scale)
            {
                var serialized = new SerializedObject(asset);
                SerializedProperty modeProperty = serialized.FindProperty("m_ScalingMode");
                SerializedProperty scaleProperty = serialized.FindProperty("m_RenderScale");
                if (modeProperty == null || scaleProperty == null)
                {
                    Debug.LogWarning("[ComparisonShots] the pipeline asset is not URP's; stills may be upscaled");
                    return (mode, scale);
                }

                (int mode, float scale) previous = (modeProperty.intValue, scaleProperty.floatValue);
                modeProperty.intValue = mode;
                scaleProperty.floatValue = scale;
                serialized.ApplyModifiedPropertiesWithoutUndo();
                return previous;
            }
        }

        /// <summary>Renders every view of the open scene (hold a <see cref="Steady"/> around it) and returns the folder.</summary>
        private static string Capture()
        {
            string folder = Path.Combine(Path.GetDirectoryName(Application.dataPath), OutputFolder,
                DateTime.Now.ToString("yyyyMMdd-HHmmss-fff"));
            Directory.CreateDirectory(folder);
            List<View> views = Views();
            CaptureViews(folder, views);
            Debug.Log($"[ComparisonShots] saved {views.Count} views to {folder}");
            return folder;
        }

        private static void CaptureViews(string folder, IReadOnlyList<View> views)
        {
            GameObject go = null;
            RenderTexture rt = null;
            Texture2D texture = null;
            RenderTexture previous = RenderTexture.active;
            try
            {
                go = new GameObject("~ComparisonCamera") { hideFlags = HideFlags.HideAndDontSave };
                rt = new RenderTexture(Width, Height, 24, RenderTextureFormat.ARGB32, RenderTextureReadWrite.sRGB);
                texture = new Texture2D(Width, Height, TextureFormat.RGB24, false);
                Camera camera = go.AddComponent<Camera>();
                camera.enabled = false;
                camera.nearClipPlane = 0.05f;
                camera.farClipPlane = 1400f;
                RenderQuality.Apply(camera, singleFrame: true);
                camera.targetTexture = rt;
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
                if (go != null)
                {
                    Object.DestroyImmediate(go);
                }

                if (rt != null)
                {
                    rt.Release();
                    Object.DestroyImmediate(rt);
                }

                if (texture != null)
                {
                    Object.DestroyImmediate(texture);
                }
            }
        }
    }
}
