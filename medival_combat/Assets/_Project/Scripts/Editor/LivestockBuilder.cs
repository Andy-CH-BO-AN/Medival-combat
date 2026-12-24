using System.Collections.Generic;
using System.Linq;
using UnityEditor;
using UnityEditor.Animations;
using UnityEngine;
using UnityEngine.Rendering;

namespace MedievalCombat.EditorTools
{
    /// <summary>
    /// Imports the realistic livestock FBX models (Models/Livestock, see ATTRIBUTION.md there) and
    /// builds their URP Lit PBR materials, looping idle AnimatorControllers, and 3-LOD prefabs
    /// (LOD0 / LOD1 / LOD2 with CrossFade LODGroup) for the medieval town pastures.
    /// </summary>
    public static class LivestockBuilder
    {
        private const string ModelsFolder = "Assets/_Project/Models/Livestock";
        public const string PrefabsFolder = "Assets/_Project/Prefabs/Livestock";
        private const string AnimationFolder = "Assets/_Project/Animation/Livestock";
        private const string MaterialsFolder = "Assets/_Project/Materials/Livestock";

        public const string CowPrefabPath = PrefabsFolder + "/Cow.prefab";
        public const string SheepPrefabPath = PrefabsFolder + "/Sheep.prefab";

        private readonly struct Spec
        {
            public readonly string Name;
            public readonly string[] Parts;
            public readonly float[] Smoothness;
            public readonly Color[] Tints;
            public readonly string[] Clips;
            public readonly float[] LodThresholds;

            public Spec(string name, string[] parts, float[] smoothness, Color[] tints, string[] clips, float[] lodThresholds)
            {
                Name = name;
                Parts = parts;
                Smoothness = smoothness;
                Tints = tints;
                Clips = clips;
                LodThresholds = lodThresholds;
            }
        }

        private static readonly Spec CowSpec = new Spec(
            name: "Cow",
            parts: new[] { "body", "eyes" },
            smoothness: new[] { 0.22f, 0.85f },
            tints: new[] { new Color(0.94f, 0.92f, 0.89f), Color.white },
            clips: new[] { "idle1", "idle2" },
            lodThresholds: new[] { 0.22f, 0.08f, 0.012f });

        private static readonly Spec SheepSpec = new Spec(
            name: "Sheep",
            parts: new[] { "body" },
            smoothness: new[] { 1f },
            tints: new[] { new Color(1f, 0.99f, 0.96f) },
            clips: new[] { "idle" },
            lodThresholds: new[] { 0.20f, 0.08f, 0.012f });

        [MenuItem("Medieval Combat/Build Livestock")]
        public static void BuildAll()
        {
            Build(out _, out _);
            AssetDatabase.SaveAssets();
            Debug.Log("[LivestockBuilder] Built Cow and Sheep prefabs with LOD0/LOD1/LOD2");
        }

        public static void Build(out GameObject cowPrefab, out GameObject sheepPrefab)
        {
            foreach (string folder in new[] { PrefabsFolder, AnimationFolder, MaterialsFolder })
            {
                M0ArenaBuilder.EnsureFolder(folder);
            }

            cowPrefab = BuildOne(CowSpec, CowPrefabPath);
            sheepPrefab = BuildOne(SheepSpec, SheepPrefabPath);
        }

        private static GameObject BuildOne(Spec spec, string prefabPath)
        {
            string folder = $"{ModelsFolder}/{spec.Name}";
            string modelPath = $"{folder}/{spec.Name}.fbx";
            ConfigureImporter(modelPath, spec);

            var model = AssetDatabase.LoadAssetAtPath<GameObject>(modelPath);
            if (model == null)
            {
                throw new System.InvalidOperationException($"[LivestockBuilder] missing model {modelPath}");
            }

            Dictionary<string, AnimationClip> clips = AssetDatabase.LoadAllAssetsAtPath(modelPath).OfType<AnimationClip>()
                .Where(c => !c.name.StartsWith("__")).ToDictionary(c => c.name);
            Material[] materials = new Material[spec.Parts.Length];
            for (int i = 0; i < spec.Parts.Length; i++)
            {
                materials[i] = BuildMaterial(folder, spec.Name, spec.Parts[i], spec.Smoothness[i], spec.Tints[i]);
            }

            RuntimeAnimatorController controller = BuildAnimator(spec, clips);

            var root = new GameObject(spec.Name);
            try
            {
                var instance = (GameObject)PrefabUtility.InstantiatePrefab(model, root.transform);
                instance.name = "Model";
                if (instance.TryGetComponent(out LODGroup imported))
                {
                    Object.DestroyImmediate(imported);
                }

                instance.transform.SetLocalPositionAndRotation(Vector3.zero, instance.transform.localRotation);

                Animator animator = instance.TryGetComponent(out Animator own) ? own : instance.AddComponent<Animator>();
                animator.avatar = AssetDatabase.LoadAllAssetsAtPath(modelPath).OfType<Avatar>().FirstOrDefault();
                animator.applyRootMotion = false;
                animator.cullingMode = AnimatorCullingMode.CullUpdateTransforms;
                animator.runtimeAnimatorController = controller;

                SkinnedMeshRenderer[] levels = instance.GetComponentsInChildren<SkinnedMeshRenderer>(true)
                    .OrderBy(r => r.name).ToArray();
                foreach (SkinnedMeshRenderer r in levels)
                {
                    r.sharedMaterials = materials.Take(r.sharedMesh.subMeshCount).ToArray();
                    r.updateWhenOffscreen = false;
                    Bounds b = r.localBounds;
                    b.Expand(b.size * 0.25f);
                    r.localBounds = b;
                }

                var group = root.AddComponent<LODGroup>();
                group.fadeMode = LODFadeMode.CrossFade;
                group.animateCrossFading = true;
                group.SetLODs(levels.Select((r, i) => new LOD(spec.LodThresholds[Mathf.Min(i, spec.LodThresholds.Length - 1)], new Renderer[] { r })).ToArray());
                group.RecalculateBounds();

                return PrefabUtility.SaveAsPrefabAsset(root, prefabPath);
            }
            finally
            {
                Object.DestroyImmediate(root);
            }
        }

        private static void ConfigureImporter(string path, Spec spec)
        {
            var importer = AssetImporter.GetAtPath(path) as ModelImporter;
            if (importer == null)
            {
                throw new System.InvalidOperationException($"[LivestockBuilder] no model importer for {path}");
            }

            if (importer.animationType != ModelImporterAnimationType.Generic || !importer.importAnimation ||
                importer.materialImportMode != ModelImporterMaterialImportMode.None || importer.importBlendShapes)
            {
                importer.animationType = ModelImporterAnimationType.Generic;
                importer.avatarSetup = ModelImporterAvatarSetup.CreateFromThisModel;
                importer.importAnimation = true;
                importer.optimizeGameObjects = false;
                importer.materialImportMode = ModelImporterMaterialImportMode.None;
                importer.importLights = importer.importCameras = importer.importBlendShapes = false;
                importer.SaveAndReimport();
            }

            var wanted = new HashSet<string>(spec.Clips);
            ModelImporterClipAnimation[] clips = importer.defaultClipAnimations.Select(c =>
            {
                c.name = c.name.Substring(c.name.LastIndexOf('|') + 1);
                c.loopTime = wanted.Contains(c.name);
                return c;
            }).ToArray();
            ModelImporterClipAnimation[] now = importer.clipAnimations;
            if (now.Length != clips.Length || now.Zip(clips, (a, b) => a.name == b.name && a.loopTime == b.loopTime).Any(same => !same))
            {
                importer.clipAnimations = clips;
                importer.SaveAndReimport();
            }
        }

        private static Material BuildMaterial(string folder, string animal, string part, float smoothness, Color tint)
        {
            string path = $"{MaterialsFolder}/M_{animal}_{part}.mat";
            var material = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (material == null)
            {
                material = new Material(Shader.Find("Universal Render Pipeline/Lit"));
                AssetDatabase.CreateAsset(material, path);
            }

            string stem = $"{folder}/{animal}_{part}_";
            material.SetColor("_BaseColor", tint);
            material.SetTexture("_BaseMap", ImportTexture(stem + "BaseColor.png", true, 1024));
            Texture2D metallic = ImportTexture(stem + "MetallicSmoothness.png", false, 1024, alpha: true);
            material.SetTexture("_MetallicGlossMap", metallic);
            SetKeyword(material, "_METALLICSPECGLOSSMAP", metallic != null);
            material.SetFloat("_Metallic", 0f);
            material.SetFloat("_Smoothness", smoothness);
            Texture2D normal = ImportTexture(stem + "Normal.png", false, 1024, TextureImporterType.NormalMap);
            material.SetTexture("_BumpMap", normal);
            SetKeyword(material, "_NORMALMAP", normal != null);
            material.SetFloat("_Cull", (float)CullMode.Back);
            material.enableInstancing = true;
            EditorUtility.SetDirty(material);
            return material;
        }

        private static Texture2D ImportTexture(string path, bool sRGB, int maxSize,
            TextureImporterType type = TextureImporterType.Default, bool alpha = false)
        {
            if (AssetImporter.GetAtPath(path) is TextureImporter importer)
            {
                TextureImporterAlphaSource alphaSrc = alpha ? TextureImporterAlphaSource.FromInput : TextureImporterAlphaSource.None;
                if (importer.textureType != type || importer.sRGBTexture != sRGB ||
                    importer.maxTextureSize != maxSize || importer.alphaSource != alphaSrc)
                {
                    importer.textureType = type;
                    importer.sRGBTexture = sRGB;
                    importer.maxTextureSize = maxSize;
                    importer.alphaSource = alphaSrc;
                    importer.SaveAndReimport();
                }
            }

            return AssetDatabase.LoadAssetAtPath<Texture2D>(path);
        }

        private static RuntimeAnimatorController BuildAnimator(Spec spec, Dictionary<string, AnimationClip> clips)
        {
            string path = $"{AnimationFolder}/{spec.Name}.controller";
            var controller = AssetDatabase.LoadAssetAtPath<AnimatorController>(path);
            if (controller == null)
            {
                controller = AnimatorController.CreateAnimatorControllerAtPath(path);
            }

            AnimatorStateMachine sm = controller.layers[0].stateMachine;
            AnimatorState first = null;
            foreach (string clipName in spec.Clips)
            {
                if (!clips.TryGetValue(clipName, out AnimationClip clip))
                {
                    continue;
                }

                AnimatorState state = sm.states.Select(s => s.state).FirstOrDefault(s => s.name == clipName) ?? sm.AddState(clipName);
                state.motion = clip;
                if (first == null)
                {
                    first = state;
                }
            }

            if (first != null)
            {
                sm.defaultState = first;
            }

            EditorUtility.SetDirty(controller);
            return controller;
        }

        private static void SetKeyword(Material material, string keyword, bool on)
        {
            if (on) material.EnableKeyword(keyword);
            else material.DisableKeyword(keyword);
        }
    }
}
