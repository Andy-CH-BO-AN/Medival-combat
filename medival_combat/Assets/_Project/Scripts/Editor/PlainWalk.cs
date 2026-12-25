using System.Linq;
using UnityEditor;
using UnityEngine;
using UnityEngine.Animations;
using UnityEngine.Playables;

namespace MedievalCombat.EditorTools
{
    /// <summary>
    /// KayKit's walks are a cartoon's: the thigh comes up as high as in its run (79° against 71°)
    /// with the knee folded right under it. Baked into a man's walk, so that only a run lifts the
    /// knees: each leg's muscle curves are squeezed into a walking range, and the hips are moved so
    /// that the lower foot stays where the take had it.
    /// </summary>
    internal static class PlainWalk
    {
        // Humanoid muscles. Upper leg: smaller is further forwards (0 is about 30° forwards, 1.1
        // about 25° back). Lower leg stretch: 1 is straight, 0.2 is bent about 65°.
        private const float ThighFront = 0f, ThighBack = 1.1f;
        private const float KneeBent = 0.2f, KneeStraight = 1f;
        /// <summary>The ankle's angle when standing, and how much of the take's swing about it is kept.</summary>
        private const float AnkleStanding = -0.25f, AnkleSwing = 0.5f;

        /// <param name="rig">The model the take came with, to see where its feet go.</param>
        /// <param name="path">Where the walk is kept.</param>
        public static AnimationClip Bake(AnimationClip take, GameObject rig, string path)
        {
            AnimationClip walk = Object.Instantiate(take);
            walk.name = System.IO.Path.GetFileNameWithoutExtension(path);
            foreach (string side in new[] { "Left", "Right" })
            {
                Remap(walk, $"{side} Upper Leg Front-Back", (v, min, max) => Mathf.Lerp(ThighFront, ThighBack, Mathf.InverseLerp(min, max, v)));
                Remap(walk, $"{side} Lower Leg Stretch", (v, min, max) => Mathf.Lerp(KneeBent, KneeStraight, Mathf.InverseLerp(min, max, v)));
                Remap(walk, $"{side} Foot Up-Down", (v, min, max) => Mathf.Lerp(AnkleStanding, v, AnkleSwing));
            }

            KeepOnTheGround(walk, take, rig);
            AnimationUtility.SetAnimationClipSettings(walk, AnimationUtility.GetAnimationClipSettings(take));

            AnimationClip kept = AssetDatabase.LoadAssetAtPath<AnimationClip>(path);
            if (kept == null)
            {
                AssetDatabase.CreateAsset(walk, path);
                return walk;
            }

            EditorUtility.CopySerialized(walk, kept);
            Object.DestroyImmediate(walk);
            return kept;
        }

        private static void Remap(AnimationClip clip, string muscle, System.Func<float, float, float, float> map)
        {
            EditorCurveBinding binding = Binding(clip, muscle);
            AnimationCurve curve = AnimationUtility.GetEditorCurve(clip, binding);
            float min = curve.keys.Min(k => k.value), max = curve.keys.Max(k => k.value);
            var mapped = new AnimationCurve(curve.keys.Select(k => new Keyframe(k.time, map(k.value, min, max))).ToArray());
            Smooth(mapped);
            AnimationUtility.SetEditorCurve(clip, binding, mapped);
        }

        private static void KeepOnTheGround(AnimationClip walk, AnimationClip take, GameObject rig)
        {
            EditorCurveBinding height = Binding(walk, "RootT.y");
            AnimationCurve curve = AnimationUtility.GetEditorCurve(walk, height);
            int samples = Mathf.CeilToInt(take.length * take.frameRate);
            float[] wanted = LowestFoot(take, rig, samples, out float scale);
            float[] got = LowestFoot(walk, rig, samples, out _);
            var keys = new Keyframe[samples + 1];
            for (int i = 0; i <= samples; i++)
            {
                float time = take.length * i / samples;
                keys[i] = new Keyframe(time, curve.Evaluate(time) + (wanted[i] - got[i]) / scale);
            }

            var moved = new AnimationCurve(keys);
            Smooth(moved);
            AnimationUtility.SetEditorCurve(walk, height, moved);
        }

        /// <summary>How high the lower foot is (ankle or toes, whichever is nearer the ground), over the take.</summary>
        private static float[] LowestFoot(AnimationClip clip, GameObject rig, int samples, out float scale)
        {
            GameObject model = Object.Instantiate(rig);
            var animator = model.GetComponent<Animator>();
            animator.applyRootMotion = false;
            Transform[] feet = { animator.GetBoneTransform(HumanBodyBones.LeftFoot), animator.GetBoneTransform(HumanBodyBones.RightFoot) };
            Transform[] toes = { animator.GetBoneTransform(HumanBodyBones.LeftToes), animator.GetBoneTransform(HumanBodyBones.RightToes) };
            float ankle = feet[0].position.y - toes[0].position.y;
            scale = animator.humanScale;

            PlayableGraph graph = PlayableGraph.Create(nameof(PlainWalk));
            AnimationClipPlayable playable = AnimationClipPlayable.Create(graph, clip);
            playable.SetApplyFootIK(false);
            AnimationPlayableOutput.Create(graph, "pose", animator).SetSourcePlayable(playable);
            var lowest = new float[samples + 1];
            for (int i = 0; i <= samples; i++)
            {
                playable.SetTime(clip.length * Mathf.Min(i, samples - 0.01f) / samples);
                graph.Evaluate(0f);
                lowest[i] = Mathf.Min(
                    Mathf.Min(feet[0].position.y - ankle, toes[0].position.y),
                    Mathf.Min(feet[1].position.y - ankle, toes[1].position.y));
            }

            graph.Destroy();
            Object.DestroyImmediate(model);
            return lowest;
        }

        private static EditorCurveBinding Binding(AnimationClip clip, string property) =>
            AnimationUtility.GetCurveBindings(clip).Single(b => b.propertyName == property);

        private static void Smooth(AnimationCurve curve)
        {
            for (int i = 0; i < curve.length; i++)
            {
                AnimationUtility.SetKeyLeftTangentMode(curve, i, AnimationUtility.TangentMode.ClampedAuto);
                AnimationUtility.SetKeyRightTangentMode(curve, i, AnimationUtility.TangentMode.ClampedAuto);
            }
        }
    }
}
