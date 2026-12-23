using System.Collections.Generic;
using UnityEngine;

namespace MedievalCombat.Combat
{
    /// <summary>
    /// Gives a soldier's forearms the twist bones its rig lacks. A real forearm turns along its
    /// whole length (one bone rolls over the other); with a single bone the whole turn falls on
    /// the ring of skin at the wrist, which wrings like a sweet's wrapper. Each forearm gets a row
    /// of bones along it, each turning a bigger share, and its skin is hung on the nearest two.
    /// </summary>
    public sealed class ForearmTwist
    {
        private const int Segments = 4;
        /// <summary>The skin starts to turn this far from the elbow, and has turned fully this far (shares of the forearm).</summary>
        private const float TurnsFrom = 0.08f;
        private const float TurnedBy = 0.92f;

        private static readonly Dictionary<Mesh, Mesh> s_made = new Dictionary<Mesh, Mesh>();

        private readonly Transform[] _bones = new Transform[Segments];
        private readonly Vector3 _axis; // from the elbow to the wrist, in the forearm's space
        private readonly float _length;

        private ForearmTwist(Transform lower, Transform hand)
        {
            Vector3 toHand = lower.InverseTransformPoint(hand.position);
            _length = toHand.magnitude;
            _axis = toHand / _length;
            for (int i = 0; i < Segments; i++)
            {
                _bones[i] = new GameObject($"{lower.name}_twist_{i + 1}").transform;
                _bones[i].SetParent(lower, false);
            }
        }

        /// <summary>Turns the forearm's skin: none at the elbow, all of <paramref name="degrees"/> at the wrist.</summary>
        public void Turn(float degrees)
        {
            for (int i = 0; i < Segments; i++)
            {
                _bones[i].localRotation = Quaternion.AngleAxis(degrees * (i + 1) / Segments, _axis);
            }
        }

        /// <summary>Adds the bones and hangs the skin on them. False (and both null) if the rig or a mesh does not allow it.</summary>
        public static bool TryApply(Animator animator, out ForearmTwist right, out ForearmTwist left)
        {
            right = left = null;
            Transform lowerR = animator.GetBoneTransform(HumanBodyBones.RightLowerArm);
            Transform handR = animator.GetBoneTransform(HumanBodyBones.RightHand);
            Transform lowerL = animator.GetBoneTransform(HumanBodyBones.LeftLowerArm);
            Transform handL = animator.GetBoneTransform(HumanBodyBones.LeftHand);
            SkinnedMeshRenderer[] skins = animator.GetComponentsInChildren<SkinnedMeshRenderer>();
            if (lowerR == null || handR == null || lowerL == null || handL == null)
            {
                return false;
            }

            foreach (SkinnedMeshRenderer skin in skins)
            {
                if (!skin.sharedMesh.isReadable)
                {
                    Debug.LogWarning($"{skin.sharedMesh.name} is not readable: its forearms cannot twist.", skin);
                    return false;
                }
            }

            right = new ForearmTwist(lowerR, handR);
            left = new ForearmTwist(lowerL, handL);
            foreach (SkinnedMeshRenderer skin in skins)
            {
                Transform[] bones = skin.bones;
                int boneR = System.Array.IndexOf(bones, lowerR);
                int boneL = System.Array.IndexOf(bones, lowerL);
                if (boneR < 0 && boneL < 0)
                {
                    continue;
                }

                if (!s_made.TryGetValue(skin.sharedMesh, out Mesh mesh) || mesh == null)
                {
                    mesh = Object.Instantiate(skin.sharedMesh);
                    mesh.name = skin.sharedMesh.name + "_Twist";
                    BoneWeight[] weights = mesh.boneWeights;
                    Matrix4x4[] binds = mesh.bindposes;
                    Vector3[] vertices = mesh.vertices;
                    var newBinds = new List<Matrix4x4>(binds);
                    right.Hang(boneR, vertices, weights, binds, newBinds);
                    left.Hang(boneL, vertices, weights, binds, newBinds);
                    mesh.boneWeights = weights;
                    mesh.bindposes = newBinds.ToArray();
                    s_made[skin.sharedMesh] = mesh;
                }

                var all = new List<Transform>(bones);
                all.AddRange(right._bones);
                all.AddRange(left._bones);
                skin.sharedMesh = mesh;
                skin.bones = all.ToArray();
            }

            return true;
        }

        /// <summary>Shares each vertex's hold on the forearm (bone <paramref name="lower"/>) between the two twist bones it lies between.</summary>
        private void Hang(int lower, Vector3[] vertices, BoneWeight[] weights, Matrix4x4[] binds, List<Matrix4x4> newBinds)
        {
            int first = newBinds.Count;
            for (int i = 0; i < Segments; i++)
            {
                newBinds.Add(lower >= 0 ? binds[lower] : Matrix4x4.identity); // unturned they sit where the forearm does
            }

            if (lower < 0)
            {
                return;
            }

            var hold = new List<(int bone, float weight)>(6);
            for (int v = 0; v < vertices.Length; v++)
            {
                BoneWeight w = weights[v];
                float onLower = (w.boneIndex0 == lower ? w.weight0 : 0f) + (w.boneIndex1 == lower ? w.weight1 : 0f)
                    + (w.boneIndex2 == lower ? w.weight2 : 0f) + (w.boneIndex3 == lower ? w.weight3 : 0f);
                if (onLower <= 0f)
                {
                    continue;
                }

                float along = Vector3.Dot(binds[lower].MultiplyPoint3x4(vertices[v]), _axis) / _length;
                float at = Mathf.InverseLerp(TurnsFrom, TurnedBy, along) * Segments;
                int below = Mathf.Min((int)at, Segments - 1);
                float share = at - below;

                hold.Clear();
                AddOther(hold, w.boneIndex0, w.weight0, lower);
                AddOther(hold, w.boneIndex1, w.weight1, lower);
                AddOther(hold, w.boneIndex2, w.weight2, lower);
                AddOther(hold, w.boneIndex3, w.weight3, lower);
                hold.Add((below == 0 ? lower : first + below - 1, onLower * (1f - share)));
                hold.Add((first + below, onLower * share));
                hold.Sort((a, b) => b.weight.CompareTo(a.weight));

                float sum = 0f;
                for (int i = 0; i < hold.Count && i < 4; i++)
                {
                    sum += hold[i].weight;
                }

                (int bone, float weight) At(int i) => i < hold.Count ? (hold[i].bone, hold[i].weight / sum) : (0, 0f);
                (w.boneIndex0, w.weight0) = At(0);
                (w.boneIndex1, w.weight1) = At(1);
                (w.boneIndex2, w.weight2) = At(2);
                (w.boneIndex3, w.weight3) = At(3);
                weights[v] = w;
            }
        }

        private static void AddOther(List<(int bone, float weight)> hold, int bone, float weight, int lower)
        {
            if (bone != lower && weight > 0f)
            {
                hold.Add((bone, weight));
            }
        }
    }
}
