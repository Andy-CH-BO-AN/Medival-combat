using System.Collections.Generic;
using System.Linq;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;

namespace MedievalCombat.EditorTools
{
    /// <summary>
    /// Imports the four soldier models (SagaBurst ordinary infantry, see the folder's
    /// ATTRIBUTION.md) as Humanoid with an explicit bone map, gives each a URP Lit material and
    /// saves one prefab per soldier, facing +Z with the feet on the origin, animated by the
    /// KayKit controller (<see cref="SoldierAnimationBuilder"/>). The NPC bodies
    /// (<see cref="MedievalCombat.Combat.SoldierBody"/>) pick one of these prefabs.
    /// </summary>
    public static class SoldiersBuilder
    {
        public const string ModelsFolder = "Assets/_Project/Models/Characters/Soldiers";
        public const string PrefabsFolder = "Assets/_Project/Prefabs/Soldiers";
        private const string MaterialsFolder = "Assets/_Project/Materials";

        public static readonly string[] Names = { "RomanSoldierA", "RomanSoldierB", "VikingSoldierA", "VikingSoldierB" };

        /// <summary>Humanoid bone → bone name in the soldier rig (all four share it).</summary>
        private static readonly (HumanBodyBones human, string bone)[] BoneMap =
        {
            (HumanBodyBones.Hips, "hips"),
            (HumanBodyBones.Spine, "spine"),
            (HumanBodyBones.Chest, "chest"),
            (HumanBodyBones.UpperChest, "upper_chest"),
            (HumanBodyBones.Neck, "neck"),
            (HumanBodyBones.Head, "head"),
            (HumanBodyBones.LeftShoulder, "clavicle_l"),
            (HumanBodyBones.LeftUpperArm, "upper_arm_l"),
            (HumanBodyBones.LeftLowerArm, "lower_arm_l"),
            (HumanBodyBones.LeftHand, "hand_l"),
            (HumanBodyBones.RightShoulder, "clavicle_r"),
            (HumanBodyBones.RightUpperArm, "upper_arm_r"),
            (HumanBodyBones.RightLowerArm, "lower_arm_r"),
            (HumanBodyBones.RightHand, "hand_r"),
            (HumanBodyBones.LeftUpperLeg, "upper_leg_l"),
            (HumanBodyBones.LeftLowerLeg, "lower_leg_l"),
            (HumanBodyBones.LeftFoot, "foot_l"),
            (HumanBodyBones.LeftToes, "toe_l"),
            (HumanBodyBones.RightUpperLeg, "upper_leg_r"),
            (HumanBodyBones.RightLowerLeg, "lower_leg_r"),
            (HumanBodyBones.RightFoot, "foot_r"),
            (HumanBodyBones.RightToes, "toe_r"),
            (HumanBodyBones.LeftThumbProximal, "thumb_01_l"),
            (HumanBodyBones.LeftThumbIntermediate, "thumb_02_l"),
            (HumanBodyBones.LeftThumbDistal, "thumb_03_l"),
            (HumanBodyBones.LeftIndexProximal, "index_01_l"),
            (HumanBodyBones.LeftIndexIntermediate, "index_02_l"),
            (HumanBodyBones.LeftIndexDistal, "index_03_l"),
            (HumanBodyBones.LeftMiddleProximal, "middle_01_l"),
            (HumanBodyBones.LeftMiddleIntermediate, "middle_02_l"),
            (HumanBodyBones.LeftMiddleDistal, "middle_03_l"),
            (HumanBodyBones.LeftRingProximal, "ring_01_l"),
            (HumanBodyBones.LeftRingIntermediate, "ring_02_l"),
            (HumanBodyBones.LeftRingDistal, "ring_03_l"),
            (HumanBodyBones.LeftLittleProximal, "pinky_01_l"),
            (HumanBodyBones.LeftLittleIntermediate, "pinky_02_l"),
            (HumanBodyBones.LeftLittleDistal, "pinky_03_l"),
            (HumanBodyBones.RightThumbProximal, "thumb_01_r"),
            (HumanBodyBones.RightThumbIntermediate, "thumb_02_r"),
            (HumanBodyBones.RightThumbDistal, "thumb_03_r"),
            (HumanBodyBones.RightIndexProximal, "index_01_r"),
            (HumanBodyBones.RightIndexIntermediate, "index_02_r"),
            (HumanBodyBones.RightIndexDistal, "index_03_r"),
            (HumanBodyBones.RightMiddleProximal, "middle_01_r"),
            (HumanBodyBones.RightMiddleIntermediate, "middle_02_r"),
            (HumanBodyBones.RightMiddleDistal, "middle_03_r"),
            (HumanBodyBones.RightRingProximal, "ring_01_r"),
            (HumanBodyBones.RightRingIntermediate, "ring_02_r"),
            (HumanBodyBones.RightRingDistal, "ring_03_r"),
            (HumanBodyBones.RightLittleProximal, "pinky_01_r"),
            (HumanBodyBones.RightLittleIntermediate, "pinky_02_r"),
            (HumanBodyBones.RightLittleDistal, "pinky_03_r"),
        };

        /// <summary>Imports the models and (re)builds one prefab per soldier, in <see cref="Names"/> order.</summary>
        public static GameObject[] Build()
        {
            M0ArenaBuilder.EnsureFolder(PrefabsFolder);
            M0ArenaBuilder.EnsureFolder(MaterialsFolder);
            RuntimeAnimatorController controller = SoldierAnimationBuilder.Build();
            return Names.Select(n => BuildOne(n, controller)).ToArray();
        }

        /// <summary>The soldier prefabs already built, in <see cref="Names"/> order.</summary>
        public static GameObject[] LoadPrefabs()
        {
            return Names.Select(n =>
            {
                string path = $"{PrefabsFolder}/Soldier_{n}.prefab";
                var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(path);
                if (prefab == null)
                {
                    throw new System.InvalidOperationException($"Missing {path}: run M0ArenaBuilder first");
                }

                return prefab;
            }).ToArray();
        }

        private static GameObject BuildOne(string name, RuntimeAnimatorController controller)
        {
            string folder = $"{ModelsFolder}/{name}";
            string modelPath = $"{folder}/{name}.fbx";
            ConfigureImporter(modelPath);
            var model = AssetDatabase.LoadAssetAtPath<GameObject>(modelPath);
            if (model == null)
            {
                throw new System.InvalidOperationException($"Missing {modelPath}");
            }

            Material material = BuildMaterial(folder, name);
            var root = new GameObject("Soldier_" + name);
            try
            {
                var instance = (GameObject)PrefabUtility.InstantiatePrefab(model, root.transform);
                instance.name = "Model";
                foreach (Renderer r in instance.GetComponentsInChildren<Renderer>(true))
                {
                    r.sharedMaterial = material;
                }

                var animator = instance.GetComponent<Animator>();
                if (animator == null)
                {
                    animator = instance.AddComponent<Animator>();
                }

                animator.avatar = AssetDatabase.LoadAllAssetsAtPath(modelPath).OfType<Avatar>().FirstOrDefault();
                animator.applyRootMotion = false;
                animator.cullingMode = AnimatorCullingMode.AlwaysAnimate;
                animator.runtimeAnimatorController = controller;
                Face(instance.transform, animator);
                return PrefabUtility.SaveAsPrefabAsset(root, $"{PrefabsFolder}/Soldier_{name}.prefab");
            }
            finally
            {
                Object.DestroyImmediate(root);
            }
        }

        /// <summary>Turns the model about Y so it faces +Z (from its hips), then stands it on the origin.</summary>
        private static void Face(Transform model, Animator animator)
        {
            Vector3 right = animator.GetBoneTransform(HumanBodyBones.RightUpperLeg).position -
                            animator.GetBoneTransform(HumanBodyBones.LeftUpperLeg).position;
            right.y = 0f;
            if (right.sqrMagnitude > 1e-6f)
            {
                Vector3 facing = Vector3.Cross(right.normalized, Vector3.up);
                model.rotation = Quaternion.FromToRotation(facing, Vector3.forward) * model.rotation;
            }

            float lowest = float.PositiveInfinity;
            foreach (SkinnedMeshRenderer smr in model.GetComponentsInChildren<SkinnedMeshRenderer>())
            {
                var baked = new Mesh();
                smr.BakeMesh(baked, true);
                foreach (Vector3 v in baked.vertices)
                {
                    lowest = Mathf.Min(lowest, smr.transform.TransformPoint(v).y);
                }

                Object.DestroyImmediate(baked);
            }

            if (!float.IsInfinity(lowest))
            {
                model.position += Vector3.down * lowest;
            }
        }

        private static void ConfigureImporter(string path)
        {
            var importer = (ModelImporter)AssetImporter.GetAtPath(path);
            if (importer == null)
            {
                throw new System.InvalidOperationException($"No model importer for {path}");
            }

            bool dirty = false;
            if (importer.animationType != ModelImporterAnimationType.Human || importer.importAnimation ||
                importer.materialImportMode != ModelImporterMaterialImportMode.None || !importer.isReadable)
            {
                importer.animationType = ModelImporterAnimationType.Human;
                importer.avatarSetup = ModelImporterAvatarSetup.CreateFromThisModel;
                importer.importAnimation = false;
                importer.isReadable = true; // HeadlessView takes the head off the player's own body
                importer.materialImportMode = ModelImporterMaterialImportMode.None;
                importer.SaveAndReimport();
            }

            HumanDescription description = importer.humanDescription;
            HumanBone[] wanted = BoneMap.Select(p => new HumanBone
            {
                humanName = HumanTrait.BoneName[(int)p.human],
                boneName = p.bone,
                limit = new HumanLimit { useDefaultValues = true },
            }).ToArray();
            if (!SameMap(description.human, wanted))
            {
                description.human = wanted;
                importer.humanDescription = description;
                dirty = true;
            }

            if (dirty)
            {
                importer.SaveAndReimport();
            }
        }

        private static bool SameMap(HumanBone[] current, HumanBone[] wanted)
        {
            if (current == null || current.Length != wanted.Length)
            {
                return false;
            }

            var lookup = new Dictionary<string, string>();
            foreach (HumanBone b in current)
            {
                lookup[b.humanName] = b.boneName;
            }

            return wanted.All(b => lookup.TryGetValue(b.humanName, out string bone) && bone == b.boneName);
        }

        private static Material BuildMaterial(string folder, string name)
        {
            Texture2D baseColor = ImportTexture($"{folder}/{name}_BaseColor.png", true, 2048);
            Texture2D metallic = ImportTexture($"{folder}/{name}_MetallicSmoothness.png", false, 1024);
            string path = $"{MaterialsFolder}/M_{name}.mat";
            var material = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (material == null)
            {
                material = new Material(Shader.Find("Universal Render Pipeline/Lit"));
                AssetDatabase.CreateAsset(material, path);
            }

            material.SetColor("_BaseColor", Color.white);
            material.SetTexture("_BaseMap", baseColor);
            material.SetTexture("_MetallicGlossMap", metallic);
            material.EnableKeyword("_METALLICSPECGLOSSMAP");
            material.SetFloat("_Smoothness", 1f); // scales the map's alpha
            material.SetFloat("_Cull", (float)CullMode.Off); // the source material is double-sided
            EditorUtility.SetDirty(material);
            return material;
        }

        private static Texture2D ImportTexture(string path, bool sRGB, int maxSize)
        {
            var importer = (TextureImporter)AssetImporter.GetAtPath(path);
            if (importer != null && (importer.sRGBTexture != sRGB || importer.maxTextureSize != maxSize))
            {
                importer.textureType = TextureImporterType.Default;
                importer.sRGBTexture = sRGB;
                importer.maxTextureSize = maxSize;
                importer.SaveAndReimport();
            }

            return AssetDatabase.LoadAssetAtPath<Texture2D>(path);
        }

        /// <summary>Batch-mode check: avatar validity, height and where the soldier faces.</summary>
        public static void Probe()
        {
            foreach (GameObject prefab in Build())
            {
                GameObject go = Object.Instantiate(prefab);
                var animator = go.GetComponentInChildren<Animator>();
                Avatar avatar = animator.avatar;
                Transform head = animator.GetBoneTransform(HumanBodyBones.Head);
                Transform hand = animator.GetBoneTransform(HumanBodyBones.RightHand);
                Transform toes = animator.GetBoneTransform(HumanBodyBones.LeftToes);
                Bounds b = go.GetComponentInChildren<SkinnedMeshRenderer>().bounds;
                Debug.Log($"[SoldierProbe] {prefab.name} avatar={(avatar != null ? avatar.name : "null")} valid={avatar != null && avatar.isValid} human={avatar != null && avatar.isHuman} " +
                          $"head={head.position} handR={hand.position} toesL={toes.position} bounds={b.min}..{b.max} model={animator.transform.localEulerAngles} at {animator.transform.localPosition}");
                Object.DestroyImmediate(go);
            }
        }
    }
}
