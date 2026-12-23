using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

namespace MedievalCombat.Combat
{
    /// <summary>
    /// Dresses a soldier for its own wearer's eyes: they sit inside its head, so the head and neck
    /// are left out of what is drawn, while a second copy of the whole body only casts its shadow.
    /// Soldiers are drawn from the front only, and from up there one looks into the open neck and
    /// sleeves: what is left gets an inside of its own.
    /// </summary>
    public static class HeadlessView
    {
        /// <summary>A corner that hangs on the head by at least this much is part of it.</summary>
        private const float HeadShare = 0.35f;

        private static readonly int s_cull = Shader.PropertyToID("_Cull");
        private static readonly Dictionary<Mesh, Mesh> s_headless = new Dictionary<Mesh, Mesh>();
        private static readonly Dictionary<Material, Material> s_shadow = new Dictionary<Material, Material>();

        /// <summary>One skinned part of the soldier: what its wearer sees of it, and the whole of it.</summary>
        public readonly struct Part
        {
            private readonly SkinnedMeshRenderer _seen;
            private readonly SkinnedMeshRenderer _whole; // casts the shadow

            public Part(SkinnedMeshRenderer seen, SkinnedMeshRenderer whole) => (_seen, _whole) = (seen, whole);

            /// <summary>Draws the whole body, head and all, or again only what the wearer may see.</summary>
            public void ShowWhole(bool whole)
            {
                _seen.forceRenderingOff = whole;
                _whole.shadowCastingMode = whole ? ShadowCastingMode.TwoSided : ShadowCastingMode.ShadowsOnly;
                _whole.sharedMaterial = whole ? _seen.sharedMaterial : TwoSided(_seen.sharedMaterial);
            }
        }

        public static void Apply(Animator animator, List<Part> parts)
        {
            parts.Clear();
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
                shadow.sharedMaterial = TwoSided(body.sharedMaterial); // "shadows only" has no two-sided mode of its own
                shadow.updateWhenOffscreen = true;

                body.sharedMesh = Headless(body.sharedMesh, body.bones, head);
                body.shadowCastingMode = ShadowCastingMode.Off;
                body.updateWhenOffscreen = true; // the eyes are inside its bounds, wherever they look
                parts.Add(new Part(body, shadow));
            }
        }

        private static Material TwoSided(Material material)
        {
            if (!s_shadow.TryGetValue(material, out Material made) || made == null)
            {
                made = new Material(material) { name = material.name + "_Shadow" };
                made.SetFloat(s_cull, (float)CullMode.Off);
                s_shadow[material] = made;
            }

            return made;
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
            int corners = AddInsideCorners(made);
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

                for (int t = 0, outside = kept.Count; t < outside; t += 3)
                {
                    kept.Add(corners + kept[t]);
                    kept.Add(corners + kept[t + 2]);
                    kept.Add(corners + kept[t + 1]);
                }

                made.SetTriangles(kept, sub, false);
            }

            s_headless[mesh] = made;
            return made;
        }

        /// <summary>Adds a second set of corners that face the other way. Returns where it starts.</summary>
        private static int AddInsideCorners(Mesh mesh)
        {
            Vector3[] vertices = mesh.vertices, normals = mesh.normals;
            Vector4[] tangents = mesh.tangents;
            Vector2[] uv = mesh.uv;
            BoneWeight[] weights = mesh.boneWeights;
            if (vertices.Length * 2 > ushort.MaxValue)
            {
                mesh.indexFormat = IndexFormat.UInt32;
            }

            mesh.vertices = Twice(vertices);
            mesh.normals = Twice(normals, n => -n);
            mesh.tangents = Twice(tangents, t => new Vector4(t.x, t.y, t.z, -t.w));
            mesh.uv = Twice(uv);
            mesh.boneWeights = Twice(weights);
            return vertices.Length;
        }

        private static T[] Twice<T>(T[] list, System.Func<T, T> second = null)
        {
            var both = new T[list.Length * 2];
            list.CopyTo(both, 0);
            for (int i = 0; i < list.Length; i++)
            {
                both[list.Length + i] = second != null ? second(list[i]) : list[i];
            }

            return both;
        }
    }
}
