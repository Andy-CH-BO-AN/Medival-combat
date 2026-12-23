using System.Collections.Generic;
using System.Linq;
using MedievalCombat.Combat;
using MedievalCombat.Mounts;
using UnityEditor;
using UnityEditor.Animations;
using UnityEngine;
using UnityEngine.Rendering;

namespace MedievalCombat.EditorTools
{
    /// <summary>
    /// Imports the mounts (Models/Mounts, made by mount_to_fbx.py, see ATTRIBUTION.md there) and
    /// builds for each its materials, animator, data asset and prefab: three levels of detail, hit
    /// zones measured on the mesh and carried by its bones, a body to bump into and the saddle; then
    /// the roster the menus read. Run from the menu or in batch mode with
    /// -executeMethod MedievalCombat.EditorTools.MountsBuilder.BuildAll.
    /// </summary>
    public static class MountsBuilder
    {
        private const string ModelsFolder = "Assets/_Project/Models/Mounts";
        private const string PrefabsFolder = "Assets/_Project/Prefabs/Mounts";
        private const string DataFolder = "Assets/_Project/Data/Mounts";
        private const string AnimationFolder = "Assets/_Project/Animation/Mounts";
        private const string MaterialsFolder = "Assets/_Project/Materials/Mounts";
        public const string RosterPath = "Assets/_Project/Data/MountRoster.asset";

        /// <summary>Hit zones: the bones whose skin each one covers, and how much a hit there hurts.</summary>
        private readonly struct Zone
        {
            public readonly string Name;
            public readonly BodyZone Kind;
            public readonly float Multiplier;
            public readonly string[] Bones;

            public Zone(string name, BodyZone kind, float multiplier, params string[] bones)
            {
                (Name, Kind, Multiplier, Bones) = (name, kind, multiplier, bones);
            }
        }

        private sealed class Recipe
        {
            public string Name;
            public string DisplayName;
            /// <summary>A clip and the ground speeds it is fully in at and was made for, slowest first.</summary>
            public (string clip, float at, float madeFor)[] Gaits;
            /// <summary>Clip shown in the air, and how fast.</summary>
            public (string clip, float speed) Jump = ("gallop", 0.55f);
            public Zone[] Zones;
            /// <summary>Parts with see-through hair, and the shine of parts without a map.</summary>
            public string[] Hair = new string[0];
            /// <summary>Parts that are open sheets (a blanket, straps), drawn from both sides.</summary>
            public string[] Sheets = new string[0];
            public System.Action<SerializedObject> Data;
        }

        private const float Head = 2f, Neck = 1.2f, Trunk = 1f, Leg = 0.6f;

        private static Zone[] HorseZones => new[]
        {
            new Zone("Head", BodyZone.Head, Head, "horse_04", "horse_04_0", "horse_07_0", "horse_00_0", "horse_09_0", "horse_010", "horse_010_0"),
            new Zone("Neck", BodyZone.Torso, Neck, "horse_02", "horse_02_0", "horse_03", "horse_03_0"),
            new Zone("Trunk", BodyZone.Torso, Trunk, "horse_01", "horse_01_0", "horse_031", "horse_031_0", "horse_032", "horse_032_0"),
            new Zone("ForeLegL", BodyZone.Leg, Leg, "horse_018", "horse_018_0", "horse_019", "horse_019_0", "horse_020"),
            new Zone("ForeLegR", BodyZone.Leg, Leg, "horse_023", "horse_023_0", "horse_024", "horse_024_0", "horse_025"),
            new Zone("HindLegL", BodyZone.Leg, Leg, "horse_040", "horse_041", "horse_042"),
            new Zone("HindLegR", BodyZone.Leg, Leg, "horse_035", "horse_035_0", "horse_036", "horse_037"),
        };

        private static readonly (string clip, float at, float madeFor)[] HorseGaits =
        {
            ("walk", 1.9f, 2.76f), ("trot", 3.4f, 2.6f), ("canter", 5.5f, 4.6f), ("gallop", 8f, 12.13f),
        };

        private static Recipe[] Recipes => new[]
        {
            new Recipe
            {
                Name = "Horse", DisplayName = "馬", Gaits = HorseGaits, Zones = HorseZones, Hair = new[] { "mane" }, Sheets = new[] { "saddle" },
                Data = d =>
                {
                    d.FindProperty("width").floatValue = 0.62f;
                    d.FindProperty("foot").vector3Value = new Vector3(0.37f, -0.74f, 0.12f);
                },
            },
            new Recipe
            {
                Name = "ArmouredHorse", DisplayName = "重裝馬", Gaits = HorseGaits, Zones = HorseZones,
                Data = d =>
                {
                    d.FindProperty("cruiseSpeed").floatValue = 5.8f;
                    d.FindProperty("topSpeed").floatValue = 10.5f;
                    d.FindProperty("acceleration").floatValue = 3.8f;
                    d.FindProperty("width").floatValue = 0.9f;
                    d.FindProperty("height").floatValue = 1.8f;
                    d.FindProperty("foot").vector3Value = new Vector3(0.58f, -0.66f, 0.12f);
                    d.FindProperty("kneesOut").floatValue = 1f;
                },
            },
        };

        [MenuItem("Medieval Combat/Build Mounts")]
        public static void BuildAll()
        {
            Build();
            AssetDatabase.SaveAssets();
            Debug.Log("[MountsBuilder] Built " + string.Join(", ", Recipes.Select(r => r.Name)));
        }

        public static MountRoster LoadRoster() => AssetDatabase.LoadAssetAtPath<MountRoster>(RosterPath);

        public static void Build()
        {
            foreach (string folder in new[] { PrefabsFolder, DataFolder, AnimationFolder, MaterialsFolder })
            {
                M0ArenaBuilder.EnsureFolder(folder);
            }

            var entries = Recipes.Select(r => new MountRoster.Entry { displayName = r.DisplayName, prefab = BuildOne(r) }).ToArray();
            MountRoster roster = LoadRoster();
            if (roster == null)
            {
                roster = ScriptableObject.CreateInstance<MountRoster>();
                AssetDatabase.CreateAsset(roster, RosterPath);
            }

            roster.SetEntries(entries);
            EditorUtility.SetDirty(roster);
        }

        private static Mount BuildOne(Recipe recipe)
        {
            string folder = $"{ModelsFolder}/{recipe.Name}";
            string modelPath = $"{folder}/{recipe.Name}.fbx";
            ConfigureImporter(modelPath, recipe);
            var model = AssetDatabase.LoadAssetAtPath<GameObject>(modelPath);
            Dictionary<string, AnimationClip> clips = AssetDatabase.LoadAllAssetsAtPath(modelPath).OfType<AnimationClip>()
                .Where(c => !c.name.StartsWith("__")).ToDictionary(c => c.name);
            MountDefinition definition = BuildDefinition(recipe);

            var root = new GameObject(recipe.Name);
            try
            {
                var controller = root.AddComponent<CharacterController>();
                controller.radius = Mathf.Min(definition.Width * 0.5f, 0.42f);
                controller.height = definition.Height;
                controller.center = new Vector3(0f, definition.Height * 0.5f + 0.02f, 0f);
                controller.slopeLimit = 50f;
                controller.stepOffset = 0.4f;
                controller.skinWidth = 0.03f;
                controller.minMoveDistance = 0f;

                var health = root.AddComponent<Health>();
                Set(health, "maxHealth", p => p.floatValue = definition.Health);
                var motor = root.AddComponent<MountMotor>();
                Set(motor, "definition", p => p.objectReferenceValue = definition);

                var tilt = new GameObject("Tilt").transform;
                tilt.SetParent(root.transform, false);
                var instance = (GameObject)PrefabUtility.InstantiatePrefab(model, tilt);
                instance.name = "Model";
                // The importer makes its own group from the _LOD names; the root's below replaces it.
                if (instance.TryGetComponent(out LODGroup imported))
                {
                    Object.DestroyImmediate(imported);
                }

                instance.transform.SetLocalPositionAndRotation(Vector3.zero, instance.transform.localRotation);
                Animator animator = instance.TryGetComponent(out Animator own) ? own : instance.AddComponent<Animator>();
                animator.avatar = AssetDatabase.LoadAllAssetsAtPath(modelPath).OfType<Avatar>().FirstOrDefault();
                animator.applyRootMotion = false;
                animator.cullingMode = AnimatorCullingMode.AlwaysAnimate; // the rider sits on its bones
                animator.runtimeAnimatorController = BuildAnimator(recipe, clips);

                Dictionary<string, Transform> bones = instance.GetComponentsInChildren<Transform>(true)
                    .GroupBy(t => t.name).ToDictionary(g => g.Key, g => g.First());
                SkinnedMeshRenderer[] levels = Dress(instance, folder, recipe);
                FaceForward(instance.transform, bones, recipe);
                BuildLevels(root, levels);
                foreach (Zone zone in recipe.Zones)
                {
                    BuildZone(levels[0], bones, zone);
                }

                // Lying along it, clear of the ground: legs may step over what the belly would not.
                var bulk = new GameObject("Bulk").AddComponent<CapsuleCollider>();
                bulk.transform.SetParent(root.transform, false);
                bulk.direction = 2;
                bulk.radius = definition.Width * 0.5f;
                bulk.height = definition.Length;
                bulk.center = new Vector3(0f, definition.Height - definition.Width * 0.5f - 0.1f, 0f);
                var body = bulk.gameObject.AddComponent<Rigidbody>();
                body.isKinematic = true;

                var looks = root.AddComponent<MountBody>();
                Set(looks, "tilt", p => p.objectReferenceValue = tilt);
                Set(looks, "animator", p => p.objectReferenceValue = animator);
                var mount = root.AddComponent<Mount>();
                Set(mount, "saddle", p => p.objectReferenceValue = bones["socket_saddle_seat"]);
                Set(mount, "bulk", p => p.objectReferenceValue = bulk);
                return PrefabUtility.SaveAsPrefabAsset(root, $"{PrefabsFolder}/{recipe.Name}.prefab").GetComponent<Mount>();
            }
            finally
            {
                Object.DestroyImmediate(root);
            }
        }

        private static void Set(Object target, string property, System.Action<SerializedProperty> set)
        {
            var serialized = new SerializedObject(target);
            set(serialized.FindProperty(property));
            serialized.ApplyModifiedPropertiesWithoutUndo();
        }

        private static MountDefinition BuildDefinition(Recipe recipe)
        {
            string path = $"{DataFolder}/{recipe.Name}.asset";
            var definition = AssetDatabase.LoadAssetAtPath<MountDefinition>(path);
            if (definition == null)
            {
                definition = ScriptableObject.CreateInstance<MountDefinition>();
                AssetDatabase.CreateAsset(definition, path);
            }

            var data = new SerializedObject(definition);
            SerializedProperty gaits = data.FindProperty("gaits");
            gaits.arraySize = recipe.Gaits.Length;
            for (int i = 0; i < recipe.Gaits.Length; i++)
            {
                gaits.GetArrayElementAtIndex(i).FindPropertyRelative("at").floatValue = recipe.Gaits[i].at;
                gaits.GetArrayElementAtIndex(i).FindPropertyRelative("madeFor").floatValue = recipe.Gaits[i].madeFor;
            }

            recipe.Data(data);
            data.ApplyModifiedPropertiesWithoutUndo();
            EditorUtility.SetDirty(definition);
            return definition;
        }

        // ---------------------------------------------------------------- model

        private static void ConfigureImporter(string path, Recipe recipe)
        {
            var importer = AssetImporter.GetAtPath(path) as ModelImporter;
            if (importer == null)
            {
                throw new System.InvalidOperationException($"No model importer for {path}");
            }

            if (importer.animationType != ModelImporterAnimationType.Generic || !importer.importAnimation ||
                importer.materialImportMode != ModelImporterMaterialImportMode.None || importer.optimizeGameObjects)
            {
                importer.animationType = ModelImporterAnimationType.Generic;
                importer.avatarSetup = ModelImporterAvatarSetup.CreateFromThisModel;
                importer.importAnimation = true;
                importer.optimizeGameObjects = false; // the rider and the hit zones need the bones
                importer.materialImportMode = ModelImporterMaterialImportMode.None;
                importer.importLights = importer.importCameras = importer.importBlendShapes = false;
                importer.SaveAndReimport();
            }

            var loops = new HashSet<string>(recipe.Gaits.Select(g => g.clip)) { "idle" };
            ModelImporterClipAnimation[] clips = importer.defaultClipAnimations.Select(c =>
            {
                c.name = c.name.Substring(c.name.LastIndexOf('|') + 1);
                c.loopTime = loops.Contains(c.name);
                return c;
            }).ToArray();
            ModelImporterClipAnimation[] now = importer.clipAnimations;
            if (now.Length != clips.Length || now.Zip(clips, (a, b) => a.name == b.name && a.loopTime == b.loopTime).Any(same => !same))
            {
                importer.clipAnimations = clips;
                importer.SaveAndReimport();
            }
        }

        /// <summary>The model's nose is turned to +Z (its head's zone lies ahead of its trunk's), its saddle over the origin.</summary>
        private static void FaceForward(Transform model, Dictionary<string, Transform> bones, Recipe recipe)
        {
            Vector3 Middle(string zone)
            {
                Transform[] of = recipe.Zones.First(z => z.Name == zone).Bones.Where(bones.ContainsKey).Select(b => bones[b]).ToArray();
                return of.Aggregate(Vector3.zero, (sum, t) => sum + t.position) / of.Length;
            }

            Vector3 nose = Vector3.ProjectOnPlane(Middle("Head") - Middle("Trunk"), Vector3.up);
            model.rotation = Quaternion.AngleAxis(Mathf.Round(Vector3.SignedAngle(nose, Vector3.forward, Vector3.up) / 90f) * 90f, Vector3.up) * model.rotation;
        }

        /// <summary>The three levels' renderers, near first, in their materials.</summary>
        private static SkinnedMeshRenderer[] Dress(GameObject model, string folder, Recipe recipe)
        {
            SkinnedMeshRenderer[] levels = model.GetComponentsInChildren<SkinnedMeshRenderer>(true).OrderBy(r => r.name).ToArray();
            string[] parts = AssetDatabase.FindAssets("t:Texture2D", new[] { folder }).Select(AssetDatabase.GUIDToAssetPath)
                .Where(p => p.EndsWith("_BaseColor.png")).Select(p => System.IO.Path.GetFileName(p).Replace("_BaseColor.png", "").Substring(recipe.Name.Length + 1)).ToArray();
            foreach (SkinnedMeshRenderer r in levels)
            {
                int level = r.name[r.name.Length - 1] - '0';
                // A level has its own textures ("lod1"), or all share the parts' in the file's order.
                string[] own = parts.Contains("lod1") ? new[] { level == 0 ? "body" : "lod" + level } : PartOrder.Where(parts.Contains).ToArray();
                r.sharedMaterials = own.Take(r.sharedMesh.subMeshCount).Select(p => BuildMaterial(folder, recipe, p)).ToArray();
                r.updateWhenOffscreen = false;
                Bounds b = r.localBounds;
                b.Expand(b.size * 0.6f); // it rears and lies down
                r.localBounds = b;
            }

            return levels;
        }

        /// <summary>The order the converter writes a mesh's parts in.</summary>
        private static readonly string[] PartOrder = { "body", "mane", "saddle" };

        private static Material BuildMaterial(string folder, Recipe recipe, string part)
        {
            string path = $"{MaterialsFolder}/M_{recipe.Name}_{part}.mat";
            var material = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (material == null)
            {
                material = new Material(Shader.Find("Universal Render Pipeline/Lit"));
                AssetDatabase.CreateAsset(material, path);
            }

            string stem = $"{folder}/{recipe.Name}_{part}_";
            int size = part.StartsWith("lod") ? 1024 : 2048;
            bool hair = recipe.Hair.Contains(part);
            material.SetTexture("_BaseMap", ImportTexture(stem + "BaseColor.png", true, size, alpha: hair));
            Texture2D metallic = ImportTexture(stem + "MetallicSmoothness.png", false, 1024);
            material.SetTexture("_MetallicGlossMap", metallic);
            Keyword(material, "_METALLICSPECGLOSSMAP", metallic != null);
            material.SetFloat("_Smoothness", metallic != null ? 1f : 0.25f);
            Texture2D normal = ImportTexture(stem + "Normal.png", false, 1024, TextureImporterType.NormalMap);
            material.SetTexture("_BumpMap", normal);
            Keyword(material, "_NORMALMAP", normal != null);
            material.SetFloat("_Cull", (float)(hair || recipe.Sheets.Contains(part) ? CullMode.Off : CullMode.Back));
            if (hair)
            {
                material.SetFloat("_AlphaClip", 1f);
                material.SetFloat("_Cutoff", 0.25f);
                material.EnableKeyword("_ALPHATEST_ON");
                material.SetOverrideTag("RenderType", "TransparentCutout");
                material.renderQueue = (int)RenderQueue.AlphaTest;
            }

            EditorUtility.SetDirty(material);
            return material;
        }

        private static void Keyword(Material material, string keyword, bool on)
        {
            if (on)
            {
                material.EnableKeyword(keyword);
            }
            else
            {
                material.DisableKeyword(keyword);
            }
        }

        private static Texture2D ImportTexture(string path, bool sRGB, int maxSize, TextureImporterType type = TextureImporterType.Default, bool alpha = false)
        {
            if (AssetImporter.GetAtPath(path) is TextureImporter importer && (importer.textureType != type || importer.sRGBTexture != sRGB
                    || importer.maxTextureSize != maxSize || importer.mipMapsPreserveCoverage != alpha))
            {
                importer.textureType = type;
                importer.sRGBTexture = sRGB;
                importer.maxTextureSize = maxSize;
                importer.mipMapsPreserveCoverage = alpha; // hair does not thin out with distance
                importer.alphaTestReferenceValue = 0.25f;
                importer.SaveAndReimport();
            }

            return AssetDatabase.LoadAssetAtPath<Texture2D>(path);
        }

        private static void BuildLevels(GameObject root, SkinnedMeshRenderer[] levels)
        {
            var group = root.AddComponent<LODGroup>();
            group.fadeMode = LODFadeMode.CrossFade;
            group.animateCrossFading = true;
            float[] until = { 0.22f, 0.08f, 0.006f };
            group.SetLODs(levels.Select((r, i) => new LOD(until[i], new Renderer[] { r })).ToArray());
            group.RecalculateBounds();
        }

        // ---------------------------------------------------------------- animator

        /// <summary>One layer: standing and every gait by speed, and the states it is sent to (see MountBody).</summary>
        private static RuntimeAnimatorController BuildAnimator(Recipe recipe, Dictionary<string, AnimationClip> clips)
        {
            string path = $"{AnimationFolder}/{recipe.Name}.controller";
            var controller = AssetDatabase.LoadAssetAtPath<AnimatorController>(path);
            if (controller == null)
            {
                controller = AnimatorController.CreateAnimatorControllerAtPath(path);
                controller.AddParameter("Speed", AnimatorControllerParameterType.Float);
                controller.AddParameter(new AnimatorControllerParameter { name = "Rate", type = AnimatorControllerParameterType.Float, defaultFloat = 1f });
            }

            AnimatorStateMachine sm = controller.layers[0].stateMachine;
            AnimatorState State(string name)
            {
                AnimatorState found = sm.states.Select(s => s.state).FirstOrDefault(s => s.name == name);
                return found != null ? found : sm.AddState(name);
            }

            AnimatorState move = State("Move");
            sm.defaultState = move;
            var tree = move.motion as BlendTree;
            if (tree == null)
            {
                tree = new BlendTree { name = "Gaits", hideFlags = HideFlags.HideInHierarchy };
                AssetDatabase.AddObjectToAsset(tree, controller);
                move.motion = tree;
            }

            tree.blendType = BlendTreeType.Simple1D;
            tree.blendParameter = "Speed";
            tree.useAutomaticThresholds = false;
            tree.children = new[] { new ChildMotion { motion = clips["idle"], threshold = 0f, timeScale = 1f } }
                .Concat(recipe.Gaits.Select(g => new ChildMotion { motion = clips[g.clip], threshold = g.at, timeScale = 1f })).ToArray();
            move.speedParameterActive = true;
            move.speedParameter = "Rate";

            AnimatorState jump = State("Jump");
            jump.motion = clips[recipe.Jump.clip];
            jump.speed = recipe.Jump.speed;
            AnimatorState hit = State("Hit");
            hit.motion = clips["hit"];
            if (hit.transitions.Length == 0)
            {
                AnimatorStateTransition back = hit.AddTransition(move);
                back.hasExitTime = true;
                back.exitTime = 0.8f;
                back.duration = 0.2f;
            }

            State("Death").motion = clips["death"];
            EditorUtility.SetDirty(controller);
            return controller;
        }

        // ---------------------------------------------------------------- hit zones

        /// <summary>
        /// A capsule round the skin these bones carry, held by the first of them: along the way
        /// the skin reaches furthest, thick enough for nine in ten of its points. A trigger: blades and
        /// arrows find it, nothing bumps into it.
        /// </summary>
        private static void BuildZone(SkinnedMeshRenderer skin, Dictionary<string, Transform> bones, Zone zone)
        {
            Mesh mesh = skin.sharedMesh;
            var wanted = new HashSet<string>(zone.Bones);
            BoneWeight[] weights = mesh.boneWeights;
            Vector3[] vertices = mesh.vertices;
            var baked = new Mesh();
            skin.BakeMesh(baked, true);
            Vector3[] posed = baked.vertices;
            var points = new List<Vector3>();
            for (int i = 0; i < vertices.Length; i++)
            {
                if (wanted.Contains(skin.bones[weights[i].boneIndex0].name))
                {
                    points.Add(skin.transform.TransformPoint(posed[i]));
                }
            }

            Object.DestroyImmediate(baked);
            Transform holder = zone.Bones.Where(bones.ContainsKey).Select(b => bones[b]).First();
            if (points.Count < 8)
            {
                throw new System.InvalidOperationException($"{skin.name}: only {points.Count} points for the zone {zone.Name}");
            }

            Vector3 middle = points.Aggregate(Vector3.zero, (a, b) => a + b) / points.Count;
            Vector3 axis = Longest(points, middle);
            float[] along = points.Select(p => Vector3.Dot(p - middle, axis)).OrderBy(x => x).ToArray();
            float[] off = points.Select(p => Vector3.Cross(p - middle, axis).magnitude).OrderBy(x => x).ToArray();
            float low = along[along.Length / 50], high = along[along.Length - 1 - along.Length / 50];
            float radius = off[off.Length * 9 / 10];
            var go = new GameObject("Zone_" + zone.Name);
            go.transform.SetPositionAndRotation(middle + axis * ((low + high) * 0.5f), Quaternion.FromToRotation(Vector3.up, axis));
            go.transform.SetParent(holder, true);
            var capsule = go.AddComponent<CapsuleCollider>();
            capsule.isTrigger = true;
            capsule.radius = radius;
            capsule.height = Mathf.Max(high - low, radius * 2f);
            go.AddComponent<HitZone>();
            var serialized = new SerializedObject(go.GetComponent<HitZone>());
            serialized.FindProperty("zone").enumValueIndex = (int)zone.Kind;
            serialized.FindProperty("surface").enumValueIndex = (int)SurfaceKind.Flesh;
            serialized.FindProperty("ownMultiplier").floatValue = zone.Multiplier;
            serialized.ApplyModifiedPropertiesWithoutUndo();
        }

        /// <summary>The direction the points spread furthest in (power iteration on their covariance).</summary>
        private static Vector3 Longest(List<Vector3> points, Vector3 middle)
        {
            Vector3 axis = new Vector3(0.3f, 0.7f, 0.6f).normalized;
            for (int pass = 0; pass < 24; pass++)
            {
                Vector3 next = Vector3.zero;
                foreach (Vector3 p in points)
                {
                    Vector3 d = p - middle;
                    next += d * Vector3.Dot(d, axis);
                }

                axis = next.normalized;
            }

            return axis;
        }

        /// <summary>Batch-mode check: prints each mount's sizes, zones and saddle.</summary>
        public static void Probe()
        {
            BuildAll();
            MountRoster roster = LoadRoster();
            for (int i = 1; i <= roster.Count; i++)
            {
                GameObject go = Object.Instantiate(roster.Prefab(i).gameObject);
                Debug.Log($"[MountProbe] {roster.Name(i)} {string.Join("; ", go.GetComponentsInChildren<SkinnedMeshRenderer>().Select(r => $"{r.name} {r.bounds.min}..{r.bounds.max} mats {string.Join(",", r.sharedMaterials.Select(m => m.name))}"))}");
                foreach (HitZone z in go.GetComponentsInChildren<HitZone>())
                {
                    var c = z.GetComponent<CapsuleCollider>();
                    Debug.Log($"[MountProbe]   {z.name} at {z.transform.position} up {z.transform.up} r {c.radius:0.00} h {c.height:0.00} scale {z.transform.lossyScale} x{z.Multiplier}");
                }

                Object.DestroyImmediate(go);
            }
        }
    }
}
