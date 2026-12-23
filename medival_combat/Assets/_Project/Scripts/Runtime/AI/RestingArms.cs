using System;
using MedievalCombat.Combat;
using UnityEngine;

namespace MedievalCombat.AI
{
    /// <summary>
    /// The movement clips hold the arms wide, for a figure in armour. While a townsperson is at peace
    /// this lets them down to the sides, keeping their swing; in a brawl the fighting pose is left alone.
    /// </summary>
    [DefaultExecutionOrder(125)] // after SoldierBody (120) has posed the body this frame
    public sealed class RestingArms : MonoBehaviour
    {
        private const float Blend = 4f;

        private static readonly HumanBodyBones[] ArmBones =
        {
            HumanBodyBones.LeftUpperArm, HumanBodyBones.LeftLowerArm, HumanBodyBones.LeftHand,
            HumanBodyBones.RightUpperArm, HumanBodyBones.RightLowerArm, HumanBodyBones.RightHand,
        };

        private TownVillagerBrain _brain;
        private Health _health;
        private Transform[] _arms = Array.Empty<Transform>();
        private float _weight = 1f;

        private void Start()
        {
            _brain = GetComponent<TownVillagerBrain>();
            _health = GetComponent<Health>();
            Animator animator = GetComponentInChildren<Animator>();
            if (animator != null && animator.isHuman)
            {
                _arms = Array.ConvertAll(ArmBones, animator.GetBoneTransform);
            }
        }

        private void LateUpdate()
        {
            bool peaceful = (_brain == null || !_brain.IsProvoked) && (_health == null || !_health.IsDead);
            _weight = Mathf.MoveTowards(_weight, peaceful ? 1f : 0f, Blend * Time.deltaTime);
            for (int i = 0; _weight > 0f && i < _arms.Length; i += 3)
            {
                float side = i == 0 ? -1f : 1f;
                Lower(_arms[i], _arms[i + 1], side * 0.24f);
                Lower(_arms[i + 1], _arms[i + 2], side * 0.05f);
            }
        }

        private void Lower(Transform bone, Transform next, float outwards)
        {
            if (bone == null || next == null)
            {
                return;
            }

            Vector3 way = (next.position - bone.position).normalized, body = transform.InverseTransformDirection(way);
            float swing = Mathf.Clamp(body.z, -0.45f, 0.6f);
            var hanging = new Vector3(outwards, -Mathf.Sqrt(Mathf.Max(0.05f, 1f - outwards * outwards - swing * swing)), swing);
            Quaternion lowered = Quaternion.FromToRotation(way, transform.TransformDirection(hanging)) * bone.rotation;
            bone.rotation = Quaternion.Slerp(bone.rotation, lowered, _weight);
        }
    }
}
