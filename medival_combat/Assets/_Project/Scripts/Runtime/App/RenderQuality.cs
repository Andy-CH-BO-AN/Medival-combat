using UnityEngine;
using UnityEngine.Rendering.Universal;
using UnityEngine.SceneManagement;

namespace MedievalCombat.App
{
    /// <summary>
    /// The game's camera image settings: post-processing on (the PC render pipeline asset's volume
    /// profile: ACES tonemapping, HDR colour grading, bloom, vignette and SSAO) and temporal
    /// anti-aliasing, which the thin stripes of the stands need to stop shimmering.
    ///
    /// The scene builders save these settings on each scene's camera. They are also applied to the
    /// MainCamera-tagged cameras of every scene as it loads, so a scene saved before they existed
    /// gets them too. A scene lit by its skybox (the colosseum's HDRI sky) has no baked lighting
    /// data, so its ambient light and default reflection are recomputed from the sky as it loads.
    /// </summary>
    public static class RenderQuality
    {
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void Install()
        {
            // Unsubscribe first: with domain reload off, statics survive between play sessions.
            SceneManager.sceneLoaded -= OnSceneLoaded;
            SceneManager.sceneLoaded += OnSceneLoaded;
            SceneManager.activeSceneChanged -= OnActiveSceneChanged;
            SceneManager.activeSceneChanged += OnActiveSceneChanged;
        }

        private static void OnActiveSceneChanged(Scene previous, Scene next) => UpdateSkyLighting();

        /// <summary>Recomputes the ambient light and default reflection from the active scene's skybox.</summary>
        private static void UpdateSkyLighting()
        {
            if (RenderSettings.ambientMode == UnityEngine.Rendering.AmbientMode.Skybox && RenderSettings.skybox != null)
            {
                DynamicGI.UpdateEnvironment();
            }
        }

        private static void OnSceneLoaded(Scene scene, LoadSceneMode mode)
        {
            // RenderSettings are the active scene's; recomputing them is harmless when it is another.
            UpdateSkyLighting();

            foreach (GameObject root in scene.GetRootGameObjects())
            {
                foreach (Camera camera in root.GetComponentsInChildren<Camera>(true))
                {
                    if (camera.CompareTag("MainCamera"))
                    {
                        Apply(camera);
                    }
                }
            }
        }

        /// <summary>
        /// Turns on post-processing and high-quality anti-aliasing for <paramref name="camera"/>:
        /// TAA, or SMAA when <paramref name="singleFrame"/> (a still rendered once, where TAA has no
        /// earlier frames to resolve against).
        /// </summary>
        public static void Apply(Camera camera, bool singleFrame = false)
        {
            if (camera == null)
            {
                return;
            }

            UniversalAdditionalCameraData data = camera.GetUniversalAdditionalCameraData();
            data.renderPostProcessing = true;
            data.antialiasing = singleFrame ? AntialiasingMode.SubpixelMorphologicalAntiAliasing : AntialiasingMode.TemporalAntiAliasing;
            data.antialiasingQuality = AntialiasingQuality.High;
        }
    }
}
