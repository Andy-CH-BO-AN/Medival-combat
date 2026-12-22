using System;
using System.Collections.Generic;
using System.IO;
using MedievalCombat.App;
using MedievalCombat.Arena;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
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
    /// spawn points, each still is one render with SMAA (TAA needs earlier frames), the brazier
    /// flames are held at their steady brightness, and the PC quality level is used.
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
        private const float EyeHeight = 1.69f;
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

            // Re-render the arena's reflection probe and wait (a few frames at least) until it is done.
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
                    SceneView.RepaintAll();
                    return;
                }

                EditorApplication.update -= wait;
                s_busy = false;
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

                string folder;
                try
                {
                    folder = Capture();
                }
                finally
                {
                    // An unsaved (untitled) scene cannot be reopened; leave the duel scene open then.
                    if (opened && setup.Length > 0 && Array.TrueForAll(setup, s => !string.IsNullOrEmpty(s.path)))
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

            Capture();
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
            Vector3 eye = GameScenesBuilder.DuelPlayerSpawn + Vector3.up * EyeHeight;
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

        /// <summary>Renders every view of the open scene and returns the folder they were saved in.</summary>
        private static string Capture()
        {
            string folder = Path.Combine(Path.GetDirectoryName(Application.dataPath), OutputFolder,
                DateTime.Now.ToString("yyyyMMdd-HHmmss-fff"));
            Directory.CreateDirectory(folder);
            List<View> views = Views();

            // Hold the flames at their steady brightness (FireFlicker restores it when disabled).
            var flames = new List<FireFlicker>();
            foreach (FireFlicker flame in Object.FindObjectsByType<FireFlicker>(FindObjectsSortMode.None))
            {
                if (flame.enabled)
                {
                    flame.enabled = false;
                    flames.Add(flame);
                }
            }

            GameObject go = null;
            RenderTexture rt = null;
            Texture2D texture = null;
            RenderTexture previous = RenderTexture.active;
            int quality = QualitySettings.GetQualityLevel();
            try
            {
                int pc = Array.IndexOf(QualitySettings.names, QualityLevel);
                if (pc >= 0)
                {
                    QualitySettings.SetQualityLevel(pc, true);
                }
                else
                {
                    Debug.LogWarning($"[ComparisonShots] no '{QualityLevel}' quality level; using the current one");
                }

                go = new GameObject("~ComparisonCamera") { hideFlags = HideFlags.HideAndDontSave };
                rt = new RenderTexture(Width, Height, 24, RenderTextureFormat.ARGB32, RenderTextureReadWrite.sRGB);
                texture = new Texture2D(Width, Height, TextureFormat.RGB24, false);
                Camera camera = go.AddComponent<Camera>();
                camera.enabled = false;
                camera.nearClipPlane = 0.05f;
                camera.farClipPlane = 600f;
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
                QualitySettings.SetQualityLevel(quality, true);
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

                foreach (FireFlicker flame in flames)
                {
                    if (flame != null)
                    {
                        flame.enabled = true;
                    }
                }
            }

            Debug.Log($"[ComparisonShots] saved {views.Count} views to {folder}");
            return folder;
        }
    }
}
