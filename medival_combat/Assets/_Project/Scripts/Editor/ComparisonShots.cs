using System;
using System.Collections.Generic;
using System.IO;
using MedievalCombat.App;
using MedievalCombat.Arena;
using MedievalCombat.Characters;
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
    /// Run from the menu (Medieval Combat > Capture Comparison Shots), in edit or play mode, or in
    /// batch mode with -executeMethod MedievalCombat.EditorTools.ComparisonShots.CaptureAll
    /// (without -nographics). Each view is one render with SMAA, since TAA needs earlier frames.
    /// </summary>
    public static class ComparisonShots
    {
        public const int Width = 1600;
        public const int Height = 900;
        private const string OutputFolder = "Screenshots";
        private const float EyeHeight = 1.69f;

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
            if (!EnsureDuelScene(interactive: true))
            {
                return;
            }

            EditorUtility.RevealInFinder(Capture());
        }

        /// <summary>Batch-mode entry point: opens the duel scene and saves the five views.</summary>
        public static void CaptureAll()
        {
            if (!EnsureDuelScene(interactive: false))
            {
                throw new InvalidOperationException("[ComparisonShots] could not open " + GameScenesBuilder.DuelScenePath);
            }

            Capture();
        }

        private static bool EnsureDuelScene(bool interactive)
        {
            if (SceneManager.GetActiveScene().path == GameScenesBuilder.DuelScenePath)
            {
                return true;
            }

            if (Application.isPlaying)
            {
                Debug.LogError("[ComparisonShots] in play mode, start from the duel scene (Duel_Colosseum)");
                return false;
            }

            if (interactive && !EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo())
            {
                return false;
            }

            EditorSceneManager.OpenScene(GameScenesBuilder.DuelScenePath, OpenSceneMode.Single);
            return true;
        }

        private static List<View> Views()
        {
            // The player's eye: the camera anchor when the player is in the scene, else the spawn.
            FirstPersonMotor player = Object.FindAnyObjectByType<FirstPersonMotor>();
            Vector3 eye = player != null && player.CameraAnchor != null
                ? player.CameraAnchor.position
                : GameScenesBuilder.DuelPlayerSpawn + Vector3.up * EyeHeight;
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
                new View("5_aerial", new Vector3(0f, 70f, -95f), Vector3.zero, 50f),
            };
        }

        /// <summary>Renders every view of the open scene and returns the folder they were saved in.</summary>
        private static string Capture()
        {
            string stamp = DateTime.Now.ToString("yyyyMMdd-HHmmss");
            string folder = Path.Combine(Path.GetDirectoryName(Application.dataPath), OutputFolder, stamp);
            Directory.CreateDirectory(folder);

            var go = new GameObject("~ComparisonCamera") { hideFlags = HideFlags.HideAndDontSave };
            var rt = new RenderTexture(Width, Height, 24, RenderTextureFormat.ARGB32, RenderTextureReadWrite.sRGB);
            var texture = new Texture2D(Width, Height, TextureFormat.RGB24, false);
            List<View> views = Views();
            try
            {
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

                    RenderTexture previous = RenderTexture.active;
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
                Object.DestroyImmediate(go);
                rt.Release();
                Object.DestroyImmediate(rt);
                Object.DestroyImmediate(texture);
            }

            Debug.Log($"[ComparisonShots] saved {views.Count} views to {folder}");
            return folder;
        }
    }
}
