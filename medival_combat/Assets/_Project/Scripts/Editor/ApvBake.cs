using System;
using System.Collections.Generic;
using System.Linq;
using MedievalCombat.Arena;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.SceneManagement;
using Object = UnityEngine.Object;

namespace MedievalCombat.EditorTools
{
    /// <summary>
    /// Bakes Adaptive Probe Volumes (APV) for the duel colosseum, so the sand's warm bounce light
    /// reaches under the arches, the stands and the fighters (issue #17). See docs/apv.md.
    ///
    /// The colosseum is generated when the scene loads and is never saved, so it can't be marked
    /// static. APV only stores light at points in space, though, and lights whatever stands there at
    /// runtime, so the tool bakes against temporary static copies of the generated meshes and
    /// deletes them when the bake ends. It also:
    /// <list type="bullet">
    /// <item>switches the PC pipeline asset's light probe system to Adaptive Probe Volumes;</item>
    /// <item>gives the scene a lighting settings asset with baked GI, indirect-only mixed lighting
    /// (the sun stays realtime for direct light and shadows) and the GPU lightmapper;</item>
    /// <item>makes the sun a Mixed light, so its bounce is baked;</item>
    /// <item>adds a global Probe Volume.</item>
    /// </list>
    /// Run it from the menu in edit mode. It needs the editor (and a GPU for a quick bake), so it
    /// was written without being run: check the result in the Lighting window and the comparison
    /// shots before committing.
    /// </summary>
    public static class ApvBake
    {
        private const string PcPipelinePath = "Assets/Settings/PC_RPAsset.asset";
        private const string LightingSettingsPath = "Assets/_Project/Scenes/Duel_Colosseum_Lighting.lighting";
        private const string ProbeVolumeTypeName = "UnityEngine.Rendering.ProbeVolume, Unity.RenderPipelines.Core.Runtime";
        private const string ProxyRootName = "~APV Bake Proxies";
        private const string ProbeVolumeName = "Adaptive Probe Volume";
        /// <summary>URP's LightProbeSystem.ProbeVolumes.</summary>
        private const int ProbeVolumesSystem = 1;

        /// <summary>Update ticks to wait for the bake to start before giving up.</summary>
        private const int StartTimeoutTicks = 600;

        private static GameObject s_proxies;
        private static readonly List<Mesh> s_proxyMeshes = new List<Mesh>();
        private static Colosseum s_colosseum;
        private static Scene s_scene;
        private static bool s_started;
        private static bool s_completed;
        private static int s_waitTicks;

        [MenuItem("Medieval Combat/Lighting/Bake APV (Duel Colosseum)")]
        public static void BakeDuel()
        {
            if (EditorApplication.isPlayingOrWillChangePlaymode || Lightmapping.isRunning)
            {
                EditorUtility.DisplayDialog("Bake APV", "Leave Play mode and wait for any bake to finish first.", "OK");
                return;
            }

            if (!EditorUtility.DisplayDialog("Bake APV",
                    "This switches PC_RPAsset to Adaptive Probe Volumes, makes the duel's sun a Mixed light, "
                    + "gives Duel_Colosseum a lighting settings asset and a global Probe Volume, and bakes. "
                    + "The bake can take several minutes.", "Bake", "Cancel")
                || !EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo())
            {
                return;
            }

            Type probeVolumeType = Type.GetType(ProbeVolumeTypeName);
            if (probeVolumeType == null)
            {
                Debug.LogError($"[ApvBake] no {ProbeVolumeTypeName}: is the Core render pipeline package installed?");
                return;
            }

            Scene scene = EditorSceneManager.OpenScene(GameScenesBuilder.DuelScenePath, OpenSceneMode.Single);
            Colosseum colosseum = Object.FindAnyObjectByType<Colosseum>();
            if (colosseum == null || colosseum.Generated == null)
            {
                Debug.LogError("[ApvBake] no generated Colosseum in Duel_Colosseum");
                return;
            }

            if (!UseProbeVolumes())
            {
                return;
            }

            UseLightingSettings();
            Light sun = Object.FindObjectsByType<Light>().FirstOrDefault(l => l.type == LightType.Directional);
            if (sun != null)
            {
                Undo.RecordObject(sun, "Bake APV");
                sun.lightmapBakeType = LightmapBakeType.Mixed;
            }
            else
            {
                Debug.LogWarning("[ApvBake] no directional light: only the sky's light gets baked");
            }

            EnsureProbeVolume(probeVolumeType);
            s_colosseum = colosseum;
            s_scene = scene;
            BuildProxies();
            EditorSceneManager.MarkSceneDirty(scene);

            s_started = false;
            s_completed = false;
            s_waitTicks = 0;
            // A script reload would forget the proxies; a save while baking must not write them.
            EditorApplication.LockReloadAssemblies();
            Lightmapping.bakeCompleted += OnBakeCompleted;
            EditorSceneManager.sceneSaving += OnSceneSaving;
            EditorSceneManager.sceneSaved += OnSceneSaved;
            EditorApplication.update += WaitForBake;
            if (!Lightmapping.BakeAsync())
            {
                Finish(false, "the bake did not start; see the Lighting window");
            }
        }

        /// <summary>Switches the PC pipeline asset to Adaptive Probe Volumes (through its serialized field).</summary>
        private static bool UseProbeVolumes()
        {
            var asset = AssetDatabase.LoadAssetAtPath<RenderPipelineAsset>(PcPipelinePath);
            if (asset == null)
            {
                Debug.LogError($"[ApvBake] no pipeline asset at {PcPipelinePath}");
                return false;
            }

            var serialized = new SerializedObject(asset);
            SerializedProperty system = serialized.FindProperty("m_LightProbeSystem");
            if (system == null)
            {
                Debug.LogError("[ApvBake] the pipeline asset has no m_LightProbeSystem field");
                return false;
            }

            if (system.intValue != ProbeVolumesSystem)
            {
                system.intValue = ProbeVolumesSystem;
                serialized.ApplyModifiedProperties();
                AssetDatabase.SaveAssetIfDirty(asset);
            }

            if (GraphicsSettings.currentRenderPipeline != asset)
            {
                Debug.LogWarning("[ApvBake] the active quality level does not use PC_RPAsset, so APV may not bake: switch to the PC quality level");
            }

            return true;
        }

        private static void UseLightingSettings()
        {
            var settings = AssetDatabase.LoadAssetAtPath<LightingSettings>(LightingSettingsPath);
            if (settings == null)
            {
                settings = new LightingSettings { name = "Duel_Colosseum_Lighting" };
                AssetDatabase.CreateAsset(settings, LightingSettingsPath);
            }

            settings.bakedGI = true;
            settings.realtimeGI = false;
            settings.mixedBakeMode = MixedLightingMode.IndirectOnly;
            settings.lightmapper = LightingSettings.Lightmapper.ProgressiveGPU;
            EditorUtility.SetDirty(settings);
            AssetDatabase.SaveAssetIfDirty(settings);
            Lightmapping.lightingSettings = settings;
        }

        private static void EnsureProbeVolume(Type probeVolumeType)
        {
            if (Object.FindAnyObjectByType(probeVolumeType) != null)
            {
                return;
            }

            var go = new GameObject(ProbeVolumeName);
            Undo.RegisterCreatedObjectUndo(go, "Bake APV");
            Component volume = go.AddComponent(probeVolumeType);
            var serialized = new SerializedObject(volume);
            SerializedProperty mode = serialized.FindProperty("mode");
            int global = mode != null ? Array.IndexOf(mode.enumNames, "Global") : -1;
            if (global >= 0)
            {
                mode.enumValueIndex = global;
                serialized.ApplyModifiedPropertiesWithoutUndo();
            }
            else
            {
                Debug.LogWarning("[ApvBake] set the Probe Volume's mode to Global by hand");
            }
        }

        /// <summary>
        /// Static, GI-contributing copies of the generated colosseum (crowd and dust left out), lit
        /// by probes so they need no lightmap UVs. Deleted when the bake ends; never saved.
        /// </summary>
        private static void BuildProxies()
        {
            DestroyProxies();
            if (s_colosseum == null || s_colosseum.Generated == null)
            {
                return;
            }

            s_proxies = new GameObject(ProxyRootName);
            foreach (MeshRenderer source in s_colosseum.Generated.GetComponentsInChildren<MeshRenderer>())
            {
                var filter = source.GetComponent<MeshFilter>();
                if (filter == null || filter.sharedMesh == null || source.name == nameof(Colosseum.Part.Crowd))
                {
                    continue;
                }

                var copy = new GameObject(source.name);
                copy.transform.SetParent(s_proxies.transform, false);
                copy.transform.SetPositionAndRotation(source.transform.position, source.transform.rotation);
                copy.transform.localScale = source.transform.lossyScale;
                // Own copies, so a rebuild of the colosseum mid-bake can't pull the meshes away.
                Mesh mesh = Object.Instantiate(filter.sharedMesh);
                s_proxyMeshes.Add(mesh);
                copy.AddComponent<MeshFilter>().sharedMesh = mesh;
                var renderer = copy.AddComponent<MeshRenderer>();
                renderer.sharedMaterials = source.sharedMaterials;
                renderer.receiveGI = ReceiveGI.LightProbes;
                GameObjectUtility.SetStaticEditorFlags(copy, StaticEditorFlags.ContributeGI);
            }
        }

        private static void OnBakeCompleted() => s_completed = true;

        /// <summary>Keeps the proxies out of any save of the duel scene while the bake runs.</summary>
        private static void OnSceneSaving(Scene scene, string path)
        {
            if (scene == s_scene)
            {
                DestroyProxies();
            }
        }

        private static void OnSceneSaved(Scene scene)
        {
            if (scene == s_scene && Lightmapping.isRunning)
            {
                BuildProxies();
            }
        }

        private static void WaitForBake()
        {
            if (Lightmapping.isRunning)
            {
                s_started = true;
                return;
            }

            if (!s_started && !s_completed)
            {
                if (++s_waitTicks > StartTimeoutTicks)
                {
                    Finish(false, "the bake never started; see the Lighting window");
                }

                return;
            }

            Finish(s_completed, "the bake was cancelled or failed; the scene was left unsaved");
        }

        private static void Finish(bool succeeded, string failure)
        {
            try
            {
                EditorApplication.update -= WaitForBake;
                Lightmapping.bakeCompleted -= OnBakeCompleted;
                EditorSceneManager.sceneSaving -= OnSceneSaving;
                EditorSceneManager.sceneSaved -= OnSceneSaved;
                DestroyProxies();
            }
            finally
            {
                EditorApplication.UnlockReloadAssemblies();
            }

            if (!succeeded)
            {
                Debug.LogWarning($"[ApvBake] {failure}");
                return;
            }

            if (s_scene.IsValid() && s_scene.isLoaded)
            {
                EditorSceneManager.MarkSceneDirty(s_scene);
                EditorSceneManager.SaveScene(s_scene);
                Debug.Log("[ApvBake] bake finished and Duel_Colosseum saved; check the Lighting window, then run Capture Comparison Shots");
            }
            else
            {
                Debug.LogWarning("[ApvBake] bake finished, but Duel_Colosseum is no longer open: open it and save it by hand");
            }
        }

        private static void DestroyProxies()
        {
            if (s_proxies == null)
            {
                s_proxies = GameObject.Find(ProxyRootName);
            }

            if (s_proxies != null)
            {
                Object.DestroyImmediate(s_proxies);
                s_proxies = null;
            }

            foreach (Mesh mesh in s_proxyMeshes)
            {
                if (mesh != null)
                {
                    Object.DestroyImmediate(mesh);
                }
            }

            s_proxyMeshes.Clear();
        }
    }
}
