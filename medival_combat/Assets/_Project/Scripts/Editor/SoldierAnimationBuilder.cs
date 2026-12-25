using System.Collections.Generic;
using System.Linq;
using MedievalCombat.Combat;
using UnityEditor;
using UnityEditor.Animations;
using UnityEngine;

namespace MedievalCombat.EditorTools
{
    /// <summary>
    /// Imports KayKit Character Animations (CC0, see the folder's License.txt) as Humanoid clips
    /// and builds the soldiers' AnimatorController:
    /// <list type="bullet">
    /// <item>Base layer: idle and a 2D blend of walking, running, backing off and strafing, driven
    /// by the body's local velocity (<see cref="SoldierAnimation.MoveX"/>, <see cref="SoldierAnimation.MoveZ"/>).</item>
    /// <item>Upper body: one state per attack clip, its time driven by
    /// <see cref="SoldierAnimation.AttackTime"/> (so the fighter's own windup, release and
    /// recovery set the pace) and mirrored by <see cref="SoldierAnimation.Mirror"/>, plus a held block.</item>
    /// <item>Kick: the full body, time driven by <see cref="SoldierAnimation.KickTime"/>.</item>
    /// </list>
    /// <see cref="SoldierBody"/> sets the parameters and layer weights from the fighter's state.
    /// </summary>
    public static class SoldierAnimationBuilder
    {
        public const string Folder = "Assets/_Project/Animations/KayKit";
        public const string ControllerPath = "Assets/_Project/Animations/Soldier.controller";
        private const string WalkClip = "Soldier_Walk", WalkBackClip = "Soldier_WalkBack";
        private const string UpperMaskPath = "Assets/_Project/Animations/UpperBody.mask";

        private static readonly string[] Files =
        {
            "Rig_Medium_General", "Rig_Medium_MovementBasic", "Rig_Medium_MovementAdvanced", "Rig_Medium_CombatMelee",
            "Rig_Medium_CombatRanged",
        };

        /// <summary>The owner's Meshy two-handed axe attack (see the folder's ATTRIBUTION.md).</summary>
        private const string AxeClipPath = "Assets/_Project/Animations/Meshy/Meshy_2H_Axe_Attack.fbx";
        /// <summary>The axe's path through that take (a <see cref="BodySwingTrack"/>).</summary>
        public const string AxeTrackPath = "Assets/_Project/Animations/Meshy/Meshy_2H_Axe_Attack.haft.json";
        /// <summary>The owner's Meshy unarmed punch (from SagaBurst's Punch_Combo_1; see ATTRIBUTION.md).</summary>
        private const string PunchClipPath = "Assets/_Project/Animations/Meshy/Meshy_Punch.fbx";

        /// <summary>Humanoid bone → bone name in the Meshy rig.</summary>
        private static readonly (HumanBodyBones human, string bone)[] MeshyBoneMap =
        {
            (HumanBodyBones.Hips, "hips"),
            (HumanBodyBones.Spine, "spine"),
            (HumanBodyBones.Chest, "chest"),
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
        };

        /// <summary>Meshy rig with an upper chest bone (the unarmed punch clip).</summary>
        private static readonly (HumanBodyBones human, string bone)[] MeshyUpperChestBoneMap =
            MeshyBoneMap.Append((HumanBodyBones.UpperChest, "upper_chest")).ToArray();

        /// <summary>Humanoid bone → bone name in KayKit's Rig_Medium (no neck, clavicles or fingers).</summary>
        private static readonly (HumanBodyBones human, string bone)[] BoneMap =
        {
            (HumanBodyBones.Hips, "hips"),
            (HumanBodyBones.Spine, "spine"),
            (HumanBodyBones.Chest, "chest"),
            (HumanBodyBones.Head, "head"),
            (HumanBodyBones.LeftUpperArm, "upperarm.l"),
            (HumanBodyBones.LeftLowerArm, "lowerarm.l"),
            (HumanBodyBones.LeftHand, "wrist.l"),
            (HumanBodyBones.RightUpperArm, "upperarm.r"),
            (HumanBodyBones.RightLowerArm, "lowerarm.r"),
            (HumanBodyBones.RightHand, "wrist.r"),
            (HumanBodyBones.LeftUpperLeg, "upperleg.l"),
            (HumanBodyBones.LeftLowerLeg, "lowerleg.l"),
            (HumanBodyBones.LeftFoot, "foot.l"),
            (HumanBodyBones.LeftToes, "toes.l"),
            (HumanBodyBones.RightUpperLeg, "upperleg.r"),
            (HumanBodyBones.RightLowerLeg, "lowerleg.r"),
            (HumanBodyBones.RightFoot, "foot.r"),
            (HumanBodyBones.RightToes, "toes.r"),
        };

        private static readonly HashSet<string> Loops = new HashSet<string>
        {
            "Idle_A", "Walking_A", "Running_A", "Walking_Backwards", "Running_Strafe_Left", "Running_Strafe_Right",
            "Melee_Blocking", "Melee_Unarmed_Idle", "Melee_2H_Idle",
        };

        /// <summary>Imports the clips and (re)builds the controller.</summary>
        public static AnimatorController Build()
        {
            M0ArenaBuilder.EnsureFolder("Assets/_Project/Animations");
            var clips = new Dictionary<string, AnimationClip>();
            var sources = Files.Select(f => (path: $"{Folder}/{f}.fbx", bones: BoneMap))
                .Append((path: AxeClipPath, bones: MeshyBoneMap))
                .Append((path: PunchClipPath, bones: MeshyUpperChestBoneMap));
            foreach ((string path, (HumanBodyBones, string)[] bones) in sources)
            {
                ConfigureImporter(path, bones);
                foreach (AnimationClip clip in AssetDatabase.LoadAllAssetsAtPath(path).OfType<AnimationClip>())
                {
                    if (!clip.name.StartsWith("__preview__"))
                    {
                        clips[clip.name] = clip;
                    }
                }
            }

            AnimationClip Clip(string name) => clips.TryGetValue(name, out AnimationClip c)
                ? c
                : throw new System.InvalidOperationException($"Clip {name} not found");

            AssetDatabase.DeleteAsset(ControllerPath);
            AnimatorController controller = AnimatorController.CreateAnimatorControllerAtPath(ControllerPath);
            controller.AddParameter(SoldierAnimation.MoveX, AnimatorControllerParameterType.Float);
            controller.AddParameter(SoldierAnimation.MoveZ, AnimatorControllerParameterType.Float);
            controller.AddParameter(new AnimatorControllerParameter { name = SoldierAnimation.Stride, type = AnimatorControllerParameterType.Float, defaultFloat = 1f });
            controller.AddParameter(SoldierAnimation.AttackTime, AnimatorControllerParameterType.Float);
            controller.AddParameter(SoldierAnimation.KickTime, AnimatorControllerParameterType.Float);
            controller.AddParameter(SoldierAnimation.Mirror, AnimatorControllerParameterType.Bool);

            // Its walks lift the knees as high as its run does: baked down (see PlainWalk).
            var rig = AssetDatabase.LoadAssetAtPath<GameObject>($"{Folder}/Rig_Medium_MovementBasic.fbx");
            clips[WalkClip] = PlainWalk.Bake(Clip("Walking_A"), rig, $"Assets/_Project/Animations/{WalkClip}.anim");
            clips[WalkBackClip] = PlainWalk.Bake(Clip("Walking_Backwards"), rig, $"Assets/_Project/Animations/{WalkBackClip}.anim");

            BuildLocomotion(controller, Clip);
            BuildUpperBody(controller, Clip);
            BuildKick(controller, Clip);
            BuildWholeBody(controller, Clip);
            EditorUtility.SetDirty(controller);
            AssetDatabase.SaveAssets();
            return controller;
        }

        private static void BuildLocomotion(AnimatorController controller, System.Func<string, AnimationClip> clip)
        {
            AnimatorStateMachine sm = controller.layers[0].stateMachine;
            controller.layers[0].name = SoldierAnimation.BaseLayerName;
            AnimatorState move = controller.CreateBlendTreeInController("Move", out BlendTree tree, 0);
            tree.blendType = BlendTreeType.FreeformDirectional2D;
            tree.blendParameter = SoldierAnimation.MoveX;
            tree.blendParameterY = SoldierAnimation.MoveZ;
            tree.useAutomaticThresholds = false;
            // Speeds in metres per second, roughly how fast each clip's feet travel.
            tree.AddChild(clip("Idle_A"), Vector2.zero);
            tree.AddChild(clip(WalkClip), new Vector2(0f, 1.6f));
            tree.AddChild(clip("Running_A"), new Vector2(0f, 4.5f));
            tree.AddChild(clip(WalkBackClip), new Vector2(0f, -1.6f));
            tree.AddChild(clip("Running_Strafe_Left"), new Vector2(-3.5f, 0f));
            tree.AddChild(clip("Running_Strafe_Right"), new Vector2(3.5f, 0f));
            move.speedParameterActive = true;
            move.speedParameter = SoldierAnimation.Stride;
            sm.defaultState = move;
        }

        private static void BuildUpperBody(AnimatorController controller, System.Func<string, AnimationClip> clip)
        {
            controller.AddLayer(SoldierAnimation.UpperLayerName);
            AnimatorControllerLayer[] layers = controller.layers;
            AnimatorControllerLayer upper = layers[SoldierAnimation.UpperLayer];
            upper.avatarMask = UpperBodyMask();
            upper.defaultWeight = 0f;
            AnimatorStateMachine sm = upper.stateMachine;
            sm.defaultState = sm.AddState(SoldierAnimation.EmptyState);

            foreach (SoldierAnimation.Move m in SoldierAnimation.Moves)
            {
                AnimatorState state = sm.AddState(m.State);
                state.motion = clip(m.Clip);
                state.timeParameterActive = true;
                state.timeParameter = SoldierAnimation.AttackTime;
                state.mirrorParameterActive = true;
                state.mirrorParameter = SoldierAnimation.Mirror;
            }

            AnimatorState block = sm.AddState(SoldierAnimation.BlockState);
            block.motion = clip("Melee_Blocking");
            controller.layers = layers;
        }

        private static void BuildKick(AnimatorController controller, System.Func<string, AnimationClip> clip)
        {
            controller.AddLayer(SoldierAnimation.KickLayerName);
            AnimatorControllerLayer[] layers = controller.layers;
            AnimatorControllerLayer kick = layers[SoldierAnimation.KickLayer];
            kick.defaultWeight = 0f;
            AnimatorStateMachine sm = kick.stateMachine;
            sm.defaultState = sm.AddState(SoldierAnimation.EmptyState);
            AnimatorState state = sm.AddState(SoldierAnimation.KickState);
            state.motion = clip("Melee_Unarmed_Attack_Kick");
            state.timeParameterActive = true;
            state.timeParameter = SoldierAnimation.KickTime;
            controller.layers = layers;
        }

        /// <summary>The two-handed axe chop with its legs: over the upper body's while the fighter stands.</summary>
        private static void BuildWholeBody(AnimatorController controller, System.Func<string, AnimationClip> clip)
        {
            controller.AddLayer(SoldierAnimation.WholeBodyLayerName);
            AnimatorControllerLayer[] layers = controller.layers;
            AnimatorControllerLayer whole = layers[SoldierAnimation.WholeBodyLayer];
            whole.defaultWeight = 0f;
            AnimatorStateMachine sm = whole.stateMachine;
            sm.defaultState = sm.AddState(SoldierAnimation.EmptyState);
            AnimatorState state = sm.AddState(SoldierAnimation.AxeChop2H.State);
            state.motion = clip(SoldierAnimation.AxeChop2H.Clip);
            state.timeParameterActive = true;
            state.timeParameter = SoldierAnimation.AttackTime;
            state.mirrorParameterActive = true;
            state.mirrorParameter = SoldierAnimation.Mirror;
            controller.layers = layers;
        }

        /// <summary>Spine, chest, head and arms; not the legs or the root.</summary>
        private static AvatarMask UpperBodyMask()
        {
            var mask = AssetDatabase.LoadAssetAtPath<AvatarMask>(UpperMaskPath);
            if (mask == null)
            {
                mask = new AvatarMask();
                AssetDatabase.CreateAsset(mask, UpperMaskPath);
            }

            for (var part = AvatarMaskBodyPart.Root; part < AvatarMaskBodyPart.LastBodyPart; part++)
            {
                bool on = part == AvatarMaskBodyPart.Body || part == AvatarMaskBodyPart.Head ||
                          part == AvatarMaskBodyPart.LeftArm || part == AvatarMaskBodyPart.RightArm ||
                          part == AvatarMaskBodyPart.LeftFingers || part == AvatarMaskBodyPart.RightFingers ||
                          part == AvatarMaskBodyPart.LeftHandIK || part == AvatarMaskBodyPart.RightHandIK;
                mask.SetHumanoidBodyPartActive(part, on);
            }

            EditorUtility.SetDirty(mask);
            return mask;
        }

        private static void ConfigureImporter(string path, (HumanBodyBones human, string bone)[] bones)
        {
            var importer = (ModelImporter)AssetImporter.GetAtPath(path);
            if (importer == null)
            {
                throw new System.InvalidOperationException($"No model importer for {path}");
            }

            HumanBone[] wanted = bones.Select(p => new HumanBone
            {
                humanName = HumanTrait.BoneName[(int)p.human],
                boneName = p.bone,
                limit = new HumanLimit { useDefaultValues = true },
            }).ToArray();

            if (importer.animationType != ModelImporterAnimationType.Human || !importer.importAnimation ||
                importer.materialImportMode != ModelImporterMaterialImportMode.None)
            {
                importer.animationType = ModelImporterAnimationType.Human;
                importer.avatarSetup = ModelImporterAvatarSetup.CreateFromThisModel;
                importer.importAnimation = true;
                importer.materialImportMode = ModelImporterMaterialImportMode.None;
                importer.SaveAndReimport();
            }

            HumanDescription description = importer.humanDescription;
            bool dirty = false;
            if (description.human == null || description.human.Length != wanted.Length ||
                wanted.Any(w => description.human.All(h => h.humanName != w.humanName || h.boneName != w.boneName)))
            {
                description.human = wanted;
                importer.humanDescription = description;
                dirty = true;
            }

            ModelImporterClipAnimation[] clips = importer.defaultClipAnimations
                .Where(c => !c.name.EndsWith("T-Pose") && !c.name.EndsWith("_Pose"))
                .Select(c =>
                {
                    string name = c.name.Contains('|') ? c.name.Substring(c.name.LastIndexOf('|') + 1) : c.name;
                    c.name = name;
                    c.loopTime = Loops.Contains(name);
                    // The body stays where the GameObject is: no drift, no turning, no sinking.
                    c.lockRootRotation = true;
                    c.lockRootHeightY = true;
                    c.lockRootPositionXZ = true;
                    c.keepOriginalOrientation = true;
                    c.keepOriginalPositionY = true;
                    c.keepOriginalPositionXZ = true;
                    return c;
                }).ToArray();
            if (!SameClips(importer.clipAnimations, clips))
            {
                importer.clipAnimations = clips;
                dirty = true;
            }

            if (dirty)
            {
                importer.SaveAndReimport();
            }
        }

        private static bool SameClips(ModelImporterClipAnimation[] current, ModelImporterClipAnimation[] wanted) =>
            current != null && current.Length == wanted.Length &&
            current.Zip(wanted, (a, b) => a.name == b.name && a.loopTime == b.loopTime && a.lockRootRotation == b.lockRootRotation &&
                                          a.lockRootPositionXZ == b.lockRootPositionXZ && a.lockRootHeightY == b.lockRootHeightY).All(x => x);
    }
}
