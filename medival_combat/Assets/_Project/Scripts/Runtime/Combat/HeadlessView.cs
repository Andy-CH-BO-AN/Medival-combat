using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

namespace MedievalCombat.Combat
{
    /// <summary>
    /// Dresses a soldier for its own wearer's eyes: they sit inside its head, so the head and neck
    /// are left out of what is drawn, while a second copy of the whole body only casts its shadow.
    /// </summary>
    public static class HeadlessView
    {
        /// <summary>A corner that hangs on the head by at least this much is part of it.</summary>
        private const float HeadShare = 0.35f;

        private static readonly Dictionary<Mesh, Mesh> s_headless = new Dictionary<Mesh, Mesh>();

        public static void Apply(Animator animator)
        {
            Transform neck = animator.GetBoneTransform(HumanBodyBones.Neck);
            Transform head = neck != null ? neck : animator.GetBoneTransform(HumanBodyBones.Head);
            if (head == null)
            {
                return;
            }

            foreach (SkinnedMeshRenderer body in animator.GetComponentsInChildren<SkinnedMeshRenderer>())
            {
                if (!body.sharedMesh.isReadable)
                {
                    Debug.LogWarning($"{body.sharedMesh.name} is not readable: its head cannot be hidden from its own eyes.", body);
                    continue;
                }

                SkinnedMeshRenderer shadow = Object.Instantiate(body, body.transform.parent, false);
                shadow.name = body.name + "_Shadow";
                shadow.shadowCastingMode = ShadowCastingMode.ShadowsOnly;
                shadow.updateWhenOffscreen = true;

                body.sharedMesh = Headless(body.sharedMesh, body.bones, head);
                body.shadowCastingMode = ShadowCastingMode.Off;
                body.updateWhenOffscreen = true; // the eyes are inside its bounds, wherever they look
            }
        }

        /// <summary>The mesh without the triangles that hang on <paramref name="head"/> or anything below it.</summary>
        private static Mesh Headless(Mesh mesh, Transform[] bones, Transform head)
        {
            if (s_headless.TryGetValue(mesh, out Mesh made) && made != null)
            {
                return made;
            }

            var onHead = new bool[bones.Length];
            for (int i = 0; i < bones.Length; i++)
            {
                onHead[i] = bones[i] != null && bones[i].IsChildOf(head);
            }

            BoneWeight[] weights = mesh.boneWeights;
            var hidden = new bool[weights.Length];
            for (int i = 0; i < weights.Length; i++)
            {
                BoneWeight w = weights[i];
                float share = (onHead[w.boneIndex0] ? w.weight0 : 0f) + (onHead[w.boneIndex1] ? w.weight1 : 0f)
                    + (onHead[w.boneIndex2] ? w.weight2 : 0f) + (onHead[w.boneIndex3] ? w.weight3 : 0f);
                hidden[i] = share >= HeadShare;
            }

            made = Object.Instantiate(mesh);
            made.name = mesh.name + "_Headless";
            var kept = new List<int>();
            for (int sub = 0; sub < mesh.subMeshCount; sub++)
            {
                int[] triangles = mesh.GetTriangles(sub);
                kept.Clear();
                for (int t = 0; t < triangles.Length; t += 3)
                {
                    if (!hidden[triangles[t]] && !hidden[triangles[t + 1]] && !hidden[triangles[t + 2]])
                    {
                        kept.Add(triangles[t]);
                        kept.Add(triangles[t + 1]);
                        kept.Add(triangles[t + 2]);
                    }
                }

                made.SetTriangles(kept, sub, false);
            }

            s_headless[mesh] = made;
            return made;
        }
    }
}
