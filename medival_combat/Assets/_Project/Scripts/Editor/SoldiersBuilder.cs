using System.Collections.Generic;
using System.Linq;
using MedievalCombat.Combat;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;

namespace MedievalCombat.EditorTools
{
    /// <summary>
    /// Imports the soldier models (SagaBurst characters, see the folder's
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

        public const string RosterPath = "Assets/_Project/Data/SoldierRoster.asset";

        private const ArmourMaterial None = ArmourMaterial.None, Leather = ArmourMaterial.Leather, Mail = ArmourMaterial.Mail, Plate = ArmourMaterial.Plate,
            Scale = ArmourMaterial.Scale, Roman = ArmourMaterial.Roman;

        /// <summary>
        /// What each model is seen to wear, from the front and from behind. Sleeves of mail and the
        /// Romans' shoulder plates cover the upper arm; hanging leather straps or skirts, or a long coat
        /// of mail, the thigh. Anyone not listed wears plain clothes.
        /// </summary>
        private static readonly Dictionary<string, ArmourSet> Wears = new Dictionary<string, ArmourSet>
        {
            ["RomanSoldierA"] = Set(Plate, true, None, None, None, None, None),
            ["RomanSoldierB"] = Set(Plate, true, Mail, Mail, None, None, None),
            ["VikingSoldierA"] = Set(None, false, None, None, Leather, None, None),
            ["VikingSoldierB"] = Set(Plate, true, Mail, Mail, Leather, None, None),
            ["RomanInfantry"] = Set(Plate, true, Roman, Roman, Plate, Leather, Plate),
            ["RomanCenturion"] = Set(Plate, true, Roman, Roman, Plate, Leather, Plate),
            ["MaskedRoman"] = Set(Plate, false, Roman, Roman, Plate, Leather, Plate),
            ["ByzantineCataphract"] = Set(Plate, false, Scale, Scale, Plate, Scale, Plate),
            ["VikingInfantry"] = Set(Plate, true, Leather, Leather, Leather, None, None),
            ["VikingChampion"] = Set(Plate, true, Leather, None, Leather, Leather, Leather),
            ["VarangianCaptain"] = Set(Plate, true, Mail, Mail, None, Mail, None),
            ["DragonOathguard"] = Set(Plate, true, Mail, Leather, Plate, Leather, Leather),
            ["IronbloodWarlord"] = Set(None, false, Mail, Leather, Leather, Leather, Leather),
            ["ShadowWarden"] = Set(None, false, Leather, Leather, Leather, None, None),
            ["PlateKnight"] = Set(Plate, false, Plate, Plate, Plate, Plate, Plate),
        };

        private static ArmourSet Set(ArmourMaterial head, bool openFace, ArmourMaterial torso, ArmourMaterial upperArm,
            ArmourMaterial forearm, ArmourMaterial thigh, ArmourMaterial shin) => new ArmourSet
        {
            head = head, openFace = openFace, torso = torso, upperArm = upperArm, forearm = forearm, thigh = thigh, shin = shin,
        };

        /// <summary>
        /// How strong each one is: who looks it, is. The Romans' officers last by plate and breath; the
        /// berserker is quick and hits hard, with next to nothing on him. The strongest of the North can break
        /// down a man in iron, with a great axe or a spear. The knight in plate from head to foot is beyond them all,
        /// and costs as much. Anyone not listed is a common soldier.
        /// </summary>
        private static readonly Dictionary<string, BodyStats> Strengths = new Dictionary<string, BodyStats>
        {
            ["RomanStatesman"] = Body(SoldierTier.Civilian, 80f, 80f, 0.93f, 0.85f),
            ["NordicWarrior"] = Body(SoldierTier.Civilian, 90f, 90f, 1f, 0.9f),
            ["Bandit"] = Body(SoldierTier.Civilian, 95f, 100f, 1.04f, 0.95f),
            ["RomanInfantry"] = Body(SoldierTier.Veteran, 110f, 110f, 1f, 1.05f),
            ["VikingInfantry"] = Body(SoldierTier.Veteran, 115f, 105f, 1f, 1.1f),
            ["RomanCenturion"] = Body(SoldierTier.Elite, 125f, 120f, 1.03f, 1.12f),
            ["MaskedRoman"] = Body(SoldierTier.Elite, 120f, 120f, 1.05f, 1.12f),
            ["ByzantineCataphract"] = Body(SoldierTier.Elite, 120f, 115f, 1f, 1.1f),
            ["VarangianCaptain"] = Body(SoldierTier.Elite, 125f, 115f, 1.02f, 1.62f),
            ["ShadowWarden"] = Body(SoldierTier.Elite, 105f, 125f, 1.1f, 1.05f),
            ["VikingChampion"] = Body(SoldierTier.Hero, 135f, 125f, 1.1f, 1.68f),
            ["DragonOathguard"] = Body(SoldierTier.Hero, 130f, 115f, 1f, 1.62f),
            ["IronbloodWarlord"] = Body(SoldierTier.Hero, 145f, 120f, 1.03f, 1.75f),
            ["PlateKnight"] = Body(SoldierTier.Hero, 160f, 135f, 1.05f, 1.8f),
        };

        private static BodyStats Body(SoldierTier tier, float health, float stamina, float speed, float strength) => new BodyStats
        {
            tier = tier, health = health, stamina = stamina, speed = speed, strength = strength,
        };

        /// <summary>
        /// Writes <see cref="Wears"/> and <see cref="Strengths"/> into the prefabs that are already built,
        /// and touches nothing else.
        /// </summary>
        [MenuItem("Medieval Combat/Dress Soldiers In Their Armour")]
        public static void WriteArmour()
        {
            foreach (string name in Names)
            {
                string path = $"{PrefabsFolder}/Soldier_{name}.prefab";
                GameObject root = PrefabUtility.LoadPrefabContents(path);
                try
                {
                    Dress(root, name);
                    PrefabUtility.SaveAsPrefabAsset(root, path);
                }
                finally
                {
                    PrefabUtility.UnloadPrefabContents(root);
                }
            }
        }

        private static void Dress(GameObject root, string name)
        {
            if (!root.TryGetComponent(out SoldierArmour armour))
            {
                armour = root.AddComponent<SoldierArmour>();
            }

            armour.Worn = Wears.TryGetValue(name, out ArmourSet set) ? set : default;
            if (!root.TryGetComponent(out SoldierStats stats))
            {
                stats = root.AddComponent<SoldierStats>();
            }

            stats.Body = Strengths.TryGetValue(name, out BodyStats body) ? body : BodyStats.Common;
        }

        /// <summary>Folder and menu name. New ones last: the menu saves its pick by the place in the list.</summary>
        public static readonly (string folder, string displayName)[] Roster =
        {
            ("RomanSoldierA", "軍團新刃"),
            ("RomanSoldierB", "邊境戍卒"),
            ("VikingSoldierA", "峽灣掠襲者"),
            ("VikingSoldierB", "霜海劫掠者"),
            ("RomanInfantry", "鷹旗先鋒"),
            ("RomanCenturion", "百夫長"),
            ("MaskedRoman", "無面鐵衛"),
            ("RomanStatesman", "元老"),
            ("ByzantineCataphract", "拜占庭鐵騎"),
            ("VikingInfantry", "盾牆悍將"),
            ("VikingChampion", "英靈殿鬥士"),
            ("VarangianCaptain", "瓦良格隊長"),
            ("DragonOathguard", "龍誓衛士"),
            ("IronbloodWarlord", "鐵血戰王"),
            ("NordicWarrior", "北地平民"),
            ("ShadowWarden", "暗影守望者"),
            ("Bandit", "荒道劫匪"),
            ("PlateKnight", "聖十字騎士"),
        };

        public static readonly string[] Names = Roster.Select(r => r.folder).ToArray();

        /// <summary>Humanoid bone → bone name in the soldier rigs (a rig may lack an upper chest).</summary>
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
            GameObject[] prefabs = Names.Select(n => BuildOne(n, controller)).ToArray();
            BuildRoster(prefabs);
            return prefabs;
        }

        private static readonly string[] Fighters = { "Player", "Duelist", "SparringDummy", "TrainingMannequin" };

        /// <summary>
        /// Builds only those of <see cref="Roster"/> who have no prefab yet, and puts them at the end of the
        /// menus' list and of the bodies the fighters' prefabs can wear. Everybody else stays as he is:
        /// <see cref="Build"/> would write every file anew.
        /// </summary>
        [MenuItem("Medieval Combat/Add New Soldiers")]
        public static void AddNew()
        {
            var controller = AssetDatabase.LoadAssetAtPath<RuntimeAnimatorController>(SoldierAnimationBuilder.ControllerPath);
            if (controller == null)
            {
                throw new System.InvalidOperationException($"Missing {SoldierAnimationBuilder.ControllerPath}");
            }

            string[] added = Names.Where(n => AssetDatabase.LoadAssetAtPath<GameObject>($"{PrefabsFolder}/Soldier_{n}.prefab") == null).ToArray();
            foreach (string name in added)
            {
                BuildOne(name, controller);
            }

            GameObject[] prefabs = LoadPrefabs();
            BuildRoster(prefabs);
            foreach (string fighter in Fighters)
            {
                string path = $"Assets/_Project/Prefabs/{fighter}.prefab";
                GameObject root = PrefabUtility.LoadPrefabContents(path);
                try
                {
                    var body = new SerializedObject(root.GetComponentInChildren<SoldierBody>(true));
                    SerializedProperty looks = body.FindProperty("looks");
                    if (looks.arraySize == prefabs.Length)
                    {
                        continue;
                    }

                    looks.arraySize = prefabs.Length;
                    for (int i = 0; i < prefabs.Length; i++)
                    {
                        looks.GetArrayElementAtIndex(i).objectReferenceValue = prefabs[i];
                    }

                    body.ApplyModifiedPropertiesWithoutUndo();
                    PrefabUtility.SaveAsPrefabAsset(root, path);
                }
                finally
                {
                    PrefabUtility.UnloadPrefabContents(root);
                }
            }

            AssetDatabase.SaveAssets();
            Debug.Log($"[SoldiersBuilder] added: {(added.Length > 0 ? string.Join(", ", added) : "nobody")}");
        }

        public static SoldierRoster LoadRoster() => AssetDatabase.LoadAssetAtPath<SoldierRoster>(RosterPath);

        /// <summary>The list the menus read (rewritten on every rebuild).</summary>
        private static void BuildRoster(GameObject[] prefabs)
        {
            SoldierRoster roster = LoadRoster();
            if (roster == null)
            {
                roster = ScriptableObject.CreateInstance<SoldierRoster>();
                AssetDatabase.CreateAsset(roster, RosterPath);
            }

            roster.SetEntries(Roster.Select((r, i) => new SoldierRoster.Entry { displayName = r.displayName, prefab = prefabs[i] }).ToArray());
            roster.AllegianceLight = AssetDatabase.LoadAssetAtPath<Material>("Assets/_Project/Materials/M_AllegianceLight.mat");
            EditorUtility.SetDirty(roster);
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
            SimplerMeshes.MakeFor(modelPath);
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
                Dress(root, name);
                return PrefabUtility.SaveAsPrefabAsset(root, $"{PrefabsFolder}/Soldier_{name}.prefab");
            }
            finally
            {
                Object.DestroyImmediate(root);
            }
        }

        /// <summary>Turns the model about Y so it faces +Z (from its hips), then stands it on the origin.</summary>
        internal static void Face(Transform model, Animator animator)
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

        internal static void ConfigureImporter(string path)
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
            var bones = new HashSet<string>(AssetDatabase.LoadAssetAtPath<GameObject>(path).GetComponentsInChildren<Transform>(true).Select(t => t.name));
            HumanBone[] wanted = BoneMap.Where(p => bones.Contains(p.bone)).Select(p => new HumanBone
            {
                humanName = HumanTrait.BoneName[(int)p.human],
                boneName = p.bone,
                limit = new HumanLimit { useDefaultValues = true },
            }).ToArray();
            if (!SameMap(description.human, wanted))
            {
                description.human = wanted;
                SkeletonBone[] tPose = TPose(AssetDatabase.LoadAssetAtPath<GameObject>(path));
                if (tPose != null)
                {
                    description.skeleton = tPose;
                }

                importer.humanDescription = description;
                dirty = true;
            }

            if (StraightenLegs(AssetDatabase.LoadAssetAtPath<GameObject>(path), description.skeleton))
            {
                importer.humanDescription = description;
                dirty = true;
            }

            if (dirty)
            {
                importer.SaveAndReimport();
            }
        }

        /// <summary>
        /// The skeleton with its arms out to the sides, palms down and fingers straight: the pose
        /// a Humanoid avatar measures its muscles from. Null for a model that already stands so
        /// (its arms at most <see cref="HangingArm"/> below level).
        /// </summary>
        private static SkeletonBone[] TPose(GameObject model)
        {
            GameObject go = Object.Instantiate(model);
            go.name = model.name;
            try
            {
                Dictionary<string, Transform> all = go.GetComponentsInChildren<Transform>(true).GroupBy(t => t.name).ToDictionary(g => g.Key, g => g.First());
                Vector3 across = Vector3.ProjectOnPlane(all["upper_arm_r"].position - all["upper_arm_l"].position, Vector3.up).normalized;
                Vector3 hanging = (all["hand_r"].position - all["upper_arm_r"].position).normalized;
                if (Mathf.Asin(-hanging.y) * Mathf.Rad2Deg < HangingArm)
                {
                    return null;
                }

                foreach (string side in new[] { "_r", "_l" })
                {
                    Vector3 outwards = side == "_r" ? across : -across;
                    void Straighten(string bone, string next)
                    {
                        if (all.TryGetValue(bone + side, out Transform t) && all.TryGetValue(next + side, out Transform n))
                        {
                            t.rotation = Quaternion.FromToRotation(n.position - t.position, outwards) * t.rotation;
                        }
                    }

                    Straighten("upper_arm", "lower_arm");
                    Straighten("lower_arm", "hand");
                    Straighten("hand", "middle_01");
                    Transform hand = all["hand" + side];
                    Vector3 knuckles = all["pinky_01" + side].position - all["index_01" + side].position;
                    Vector3 palm = Vector3.Cross(knuckles, outwards) * (side == "_r" ? 1f : -1f);
                    hand.rotation = Quaternion.AngleAxis(Vector3.SignedAngle(Vector3.ProjectOnPlane(palm, outwards), Vector3.down, outwards), outwards) * hand.rotation;
                    foreach (string finger in new[] { "index", "middle", "ring", "pinky" })
                    {
                        Straighten(finger + "_01", finger + "_02");
                        Straighten(finger + "_02", finger + "_03");
                    }
                }

                return go.GetComponentsInChildren<Transform>(true).Select(t => new SkeletonBone
                {
                    name = t.name,
                    position = t.localPosition,
                    rotation = t.localRotation,
                    scale = t.localScale,
                }).ToArray();
            }
            finally
            {
                Object.DestroyImmediate(go);
            }
        }

        /// <summary>
        /// Stands the avatar's reference skeleton with its legs straight down and its feet straight
        /// ahead. The models stand at ease, legs apart and toes out; the clips' own skeleton does not.
        /// A Humanoid avatar measures its muscles from this pose, so whatever a body's legs are turned
        /// here is added to every step it takes: it would run with its feet turned out and its shins
        /// swinging out to the sides. False if they stand so already.
        /// </summary>
        private static bool StraightenLegs(GameObject model, SkeletonBone[] skeleton)
        {
            GameObject go = Object.Instantiate(model);
            try
            {
                Dictionary<string, Transform> all = go.GetComponentsInChildren<Transform>(true).GroupBy(t => t.name).ToDictionary(g => g.Key, g => g.First());
                Vector3 across = Vector3.ProjectOnPlane(all["upper_leg_r"].position - all["upper_leg_l"].position, Vector3.up).normalized;
                Vector3 ahead = Vector3.Cross(across, Vector3.up);
                string[] sides = { "_r", "_l" };
                Vector3[] soles = sides.Select(s => all["foot" + s].InverseTransformDirection(SoleWay(go, all["foot" + s], all["toe" + s]))).ToArray();

                // From here on it stands in the avatar's pose instead of the model's own.
                foreach (SkeletonBone b in skeleton)
                {
                    if (all.TryGetValue(b.name, out Transform t))
                    {
                        t.localPosition = b.position;
                        t.localRotation = b.rotation;
                    }
                }

                // One angle for both feet: soles are not modelled so alike that each could be trusted alone.
                float ToesOut(int i) => Vector3.SignedAngle(ahead, Vector3.ProjectOnPlane(all["foot" + sides[i]].TransformDirection(soles[i]), Vector3.up), Vector3.up) * (i == 0 ? 1f : -1f);
                float toesOut = (ToesOut(0) + ToesOut(1)) * 0.5f;
                for (int i = 0; i < 2; i++)
                {
                    Transform thigh = all["upper_leg" + sides[i]], shin = all["lower_leg" + sides[i]], foot = all["foot" + sides[i]];
                    Quaternion footWas = foot.rotation;
                    Quaternion inwards = Quaternion.AngleAxis(toesOut * (i == 0 ? -1f : 1f), Vector3.up);
                    thigh.rotation = inwards * thigh.rotation; // the whole leg from the hip, or the ankle would look wrung
                    Upright(thigh, shin);
                    Upright(shin, foot);
                    foot.rotation = inwards * footWas;
                }

                // No sideways lean from this joint to the next; how far it is bent is left as it is.
                void Upright(Transform joint, Transform next)
                {
                    Vector3 way = next.position - joint.position;
                    joint.rotation = Quaternion.FromToRotation(way, Vector3.ProjectOnPlane(way, across)) * joint.rotation;
                }

                bool changed = false;
                for (int i = 0; i < skeleton.Length; i++)
                {
                    string bone = skeleton[i].name;
                    if (LegBones.Any(b => bone == b + "_r" || bone == b + "_l") && Quaternion.Angle(skeleton[i].rotation, all[bone].localRotation) > 0.1f)
                    {
                        skeleton[i].rotation = all[bone].localRotation;
                        changed = true;
                    }
                }

                return changed;
            }
            finally
            {
                Object.DestroyImmediate(go);
            }
        }

        private static readonly string[] LegBones = { "upper_leg", "lower_leg", "foot" };

        /// <summary>
        /// Which way a sole points on the ground, heel to toes, from its shape: the toe bones of some
        /// rigs point straight ahead whatever the foot around them does.
        /// </summary>
        private static Vector3 SoleWay(GameObject go, Transform foot, Transform toe)
        {
            var points = new List<Vector3>();
            foreach (SkinnedMeshRenderer smr in go.GetComponentsInChildren<SkinnedMeshRenderer>())
            {
                var baked = new Mesh();
                smr.BakeMesh(baked, true);
                Vector3[] vertices = baked.vertices;
                BoneWeight[] weights = smr.sharedMesh.boneWeights;
                for (int i = 0; i < vertices.Length; i++)
                {
                    Transform bone = smr.bones[weights[i].boneIndex0];
                    if (bone == foot || bone == toe)
                    {
                        points.Add(smr.transform.TransformPoint(vertices[i]));
                    }
                }

                Object.DestroyImmediate(baked);
            }

            float ground = points.Min(p => p.y);
            points.RemoveAll(p => p.y > ground + SoleThickness);
            Vector3 middle = points.Aggregate(Vector3.zero, (a, b) => a + b) / points.Count;
            float xx = 0f, xz = 0f, zz = 0f;
            foreach (Vector3 p in points)
            {
                Vector3 d = p - middle;
                xx += d.x * d.x;
                xz += d.x * d.z;
                zz += d.z * d.z;
            }

            // The long axis of the points, seen from above.
            float angle = 0.5f * Mathf.Atan2(2f * xz, xx - zz);
            var way = new Vector3(Mathf.Cos(angle), 0f, Mathf.Sin(angle));
            return Vector3.Dot(way, toe.position - foot.position) < 0f ? -way : way;
        }

        /// <summary>How much of a foot counts as its sole, from the ground up (m).</summary>
        private const float SoleThickness = 0.03f;

        /// <summary>Arms that hang more than this below level are no T pose, degrees.</summary>
        private const float HangingArm = 35f;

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
            Texture2D normal = ImportTexture($"{folder}/{name}_Normal.png", false, 1024, TextureImporterType.NormalMap); // some have none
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
            if (normal != null)
            {
                material.SetTexture("_BumpMap", normal);
                material.EnableKeyword("_NORMALMAP");
            }

            material.SetFloat("_Smoothness", 1f); // scales the map's alpha
            // Fronts only: in a pose the inside of armour and cloth comes through the outside, and drawn from
            // behind it is lit the wrong way round, a white patch. add_backs.py gave single sheets a back.
            material.SetFloat("_Cull", (float)CullMode.Back);
            EditorUtility.SetDirty(material);
            return material;
        }

        internal static Texture2D ImportTexture(string path, bool sRGB, int maxSize, TextureImporterType type = TextureImporterType.Default)
        {
            var importer = (TextureImporter)AssetImporter.GetAtPath(path);
            if (importer != null && (importer.textureType != type || importer.sRGBTexture != sRGB || importer.maxTextureSize != maxSize))
            {
                importer.textureType = type;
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
