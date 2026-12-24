using System.Collections.Generic;
using UnityEngine;

namespace MedievalCombat.Combat
{
    /// <summary>
    /// How wide a soldier's waist is, belts and armour included, measured once on each model: a haft
    /// that clears a man in a tunic would pass through one in mail and furs.
    /// </summary>
    public static class BodyGirth
    {
        /// <summary>Further out than this is a cloak, not the waist (m): a haft may lie under a cloak.</summary>
        private const float WidestWaist = 0.3f;
        /// <summary>The waist's heights (shares of the way from the hips to the neck).</summary>
        private const float From = 0f, To = 0.6f;
        private const int Slices = 7;
        /// <summary>A corner that hangs on an arm by at least this much is part of it.</summary>
        private const float ArmShare = 0.3f;

        private static readonly Dictionary<Mesh, float> s_measured = new Dictionary<Mesh, float>();

        /// <summary>Half the width of the waist (m), from the spine to the body's right. The model must stand in its rest pose.</summary>
        public static float Waist(Animator animator, Transform body)
        {
            Transform hips = animator.GetBoneTransform(HumanBodyBones.Hips);
            Transform neck = animator.GetBoneTransform(HumanBodyBones.Neck);
            Transform top = neck != null ? neck : animator.GetBoneTransform(HumanBodyBones.Head);
            float widest = 0f;
            foreach (SkinnedMeshRenderer skin in animator.GetComponentsInChildren<SkinnedMeshRenderer>())
            {
                if (hips == null || top == null || !skin.sharedMesh.isReadable)
                {
                    continue;
                }

                if (!s_measured.TryGetValue(skin.sharedMesh, out float width))
                {
                    width = Measure(skin, animator, body, body.InverseTransformPoint(hips.position), body.InverseTransformPoint(top.position));
                    s_measured[skin.sharedMesh] = width;
                }

                widest = Mathf.Max(widest, width);
            }

            return widest;
        }

        private static float Measure(SkinnedMeshRenderer skin, Animator animator, Transform body, Vector3 hips, Vector3 top)
        {
            Mesh mesh = skin.sharedMesh;
            bool[] onArm = OnArms(skin, animator);
            Matrix4x4 toBody = body.worldToLocalMatrix * skin.transform.localToWorldMatrix;
            Vector3[] at = mesh.vertices;
            for (int i = 0; i < at.Length; i++)
            {
                at[i] = toBody.MultiplyPoint3x4(at[i]);
            }

            float widest = 0f;
            int[] corners = mesh.triangles;
            for (int t = 0; t < corners.Length; t += 3)
            {
                int i = corners[t], j = corners[t + 1], k = corners[t + 2];
                if (onArm[i] || onArm[j] || onArm[k])
                {
                    continue;
                }

                for (int s = 0; s < Slices; s++)
                {
                    Vector3 from = Vector3.Lerp(hips, top, Mathf.Lerp(From, To, s / (Slices - 1f)));
                    float outBy = AcrossAt(from, at[i], at[j], at[k]) - from.x;
                    if (outBy > widest && outBy < WidestWaist)
                    {
                        widest = outBy;
                    }
                }
            }

            return widest;
        }

        /// <summary>Where (x) a line straight to the side through <paramref name="p"/> meets a triangle; far left if it does not.</summary>
        private static float AcrossAt(Vector3 p, Vector3 a, Vector3 b, Vector3 c)
        {
            float area = (b.y - c.y) * (a.z - c.z) + (c.z - b.z) * (a.y - c.y);
            if (Mathf.Abs(area) < 1e-10f)
            {
                return float.NegativeInfinity;
            }

            float u = ((b.y - c.y) * (p.z - c.z) + (c.z - b.z) * (p.y - c.y)) / area;
            float v = ((c.y - a.y) * (p.z - c.z) + (a.z - c.z) * (p.y - c.y)) / area;
            return u < 0f || v < 0f || u + v > 1f ? float.NegativeInfinity : u * a.x + v * b.x + (1f - u - v) * c.x;
        }

        private static bool[] OnArms(SkinnedMeshRenderer skin, Animator animator)
        {
            Transform left = animator.GetBoneTransform(HumanBodyBones.LeftUpperArm);
            Transform right = animator.GetBoneTransform(HumanBodyBones.RightUpperArm);
            Transform[] bones = skin.bones;
            var isArm = new bool[bones.Length];
            for (int i = 0; i < bones.Length; i++)
            {
                isArm[i] = bones[i] != null && ((left != null && bones[i].IsChildOf(left)) || (right != null && bones[i].IsChildOf(right)));
            }

            BoneWeight[] weights = skin.sharedMesh.boneWeights;
            var onArm = new bool[weights.Length];
            for (int i = 0; i < weights.Length; i++)
            {
                BoneWeight w = weights[i];
                onArm[i] = (isArm[w.boneIndex0] ? w.weight0 : 0f) + (isArm[w.boneIndex1] ? w.weight1 : 0f)
                    + (isArm[w.boneIndex2] ? w.weight2 : 0f) + (isArm[w.boneIndex3] ? w.weight3 : 0f) >= ArmShare;
            }

            return onArm;
        }
    }
}
