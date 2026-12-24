using System.Collections.Generic;
using System.Linq;
using UnityEngine;

namespace MedievalCombat.Combat
{
    /// <summary>
    /// The front of a soldier's body as its own model has it (chest, belly, belt, skirt, beard,
    /// thighs), as a few spots that move with its bones. Every soldier is built and dressed
    /// differently, so what must be kept clear of him is measured on him.
    /// </summary>
    public sealed class BodySurface
    {
        /// <summary>One spot for each square of this size, seen from each of these sides (m, degrees from straight ahead).</summary>
        private const float Square = 0.08f;
        private static readonly float[] SeenFrom = { 0f, -50f, 50f };

        public enum Part
        {
            /// <summary>Moves with the hips: the hips themselves and what hangs from them.</summary>
            Hips,
            /// <summary>From the waist up, without the arms.</summary>
            Upper,
            LeftLeg,
            RightLeg,
        }

        /// <summary>What one bone carries.</summary>
        public readonly struct Piece
        {
            public readonly Transform Bone;
            public readonly Part Part;
            /// <summary>In the bone's own space. Shared by everyone with this model.</summary>
            public readonly Vector3[] Spots;

            public Piece(Transform bone, Part part, Vector3[] spots) => (Bone, Part, Spots) = (bone, part, spots);
        }

        private static readonly Dictionary<Mesh, (int bone, Part part, Vector3[] spots)[]> s_measured =
            new Dictionary<Mesh, (int, Part, Vector3[])[]>();

        public Piece[] Pieces { get; private set; }
        /// <summary>How many spots they have together.</summary>
        public int Count { get; private set; }

        /// <summary>Measures a soldier standing in his model's own pose, facing along <paramref name="body"/>.</summary>
        public static BodySurface Of(Animator animator, Transform body)
        {
            var pieces = new List<Piece>();
            foreach (SkinnedMeshRenderer skin in animator.GetComponentsInChildren<SkinnedMeshRenderer>())
            {
                if (skin.sharedMesh == null || !skin.sharedMesh.isReadable)
                {
                    continue;
                }

                Transform[] bones = skin.bones;
                if (!s_measured.TryGetValue(skin.sharedMesh, out (int bone, Part part, Vector3[] spots)[] measured))
                {
                    measured = Measure(skin.sharedMesh, bones, animator, body);
                    s_measured[skin.sharedMesh] = measured;
                }

                foreach ((int bone, Part part, Vector3[] spots) in measured)
                {
                    pieces.Add(new Piece(bones[bone], part, spots));
                }
            }

            return new BodySurface { Pieces = pieces.ToArray(), Count = pieces.Sum(p => p.Spots.Length) };
        }

        private static (int, Part, Vector3[])[] Measure(Mesh mesh, Transform[] bones, Animator animator, Transform body)
        {
            var parts = new Part?[bones.Length]; // null: an arm
            Transform Of(HumanBodyBones bone) => animator.GetBoneTransform(bone);
            bool Under(Transform bone, Transform top) => top != null && bone.IsChildOf(top);
            for (int i = 0; i < bones.Length; i++)
            {
                Transform bone = bones[i];
                parts[i] = bone == null || Under(bone, Of(HumanBodyBones.LeftUpperArm)) || Under(bone, Of(HumanBodyBones.RightUpperArm)) ? null
                    : Under(bone, Of(HumanBodyBones.LeftUpperLeg)) ? Part.LeftLeg
                    : Under(bone, Of(HumanBodyBones.RightUpperLeg)) ? Part.RightLeg
                    : Under(bone, Of(HumanBodyBones.Spine)) ? Part.Upper
                    : Part.Hips;
            }

            Vector3[] vertices = mesh.vertices;
            BoneWeight[] weights = mesh.boneWeights;
            Matrix4x4[] binds = mesh.bindposes;
            // The foremost in each square, seen from in front and from half to the sides: what is at the
            // side of a pauldron or a helmet comes to the front when he turns from the waist. Each leg
            // swings on its own, and may pass behind the skirt.
            var foremost = new Dictionary<(int, int, int, int), (float z, int vertex)>();
            for (int i = 0; i < vertices.Length; i++)
            {
                int bone = weights[i].boneIndex0; // Unity puts the heaviest first
                if (parts[bone] is not { } part)
                {
                    continue;
                }

                Vector3 at = body.InverseTransformPoint(bones[bone].TransformPoint(binds[bone].MultiplyPoint3x4(vertices[i])));
                int leg = part is Part.LeftLeg or Part.RightLeg ? (int)part : 0;
                for (int from = 0; from < SeenFrom.Length; from++)
                {
                    Vector3 seen = Quaternion.AngleAxis(-SeenFrom[from], Vector3.up) * at;
                    var square = (Mathf.FloorToInt(seen.x / Square), Mathf.FloorToInt(seen.y / Square), leg, from);
                    if (!foremost.TryGetValue(square, out (float z, int) found) || seen.z > found.z)
                    {
                        foremost[square] = (seen.z, i);
                    }
                }
            }

            return foremost.Values.Select(f => f.vertex).Distinct()
                .GroupBy(v => weights[v].boneIndex0)
                .Select(g => (g.Key, parts[g.Key].Value, g.Select(v => binds[g.Key].MultiplyPoint3x4(vertices[v])).ToArray()))
                .ToArray();
        }
    }
}
