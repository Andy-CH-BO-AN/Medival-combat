using System;
using MedievalCombat.Combat;
using UnityEngine;

namespace MedievalCombat.Mounts
{
    /// <summary>
    /// Notices each hoof or paw coming down, from the bones themselves, so that sound and dust keep
    /// to the legs in every gait. How high a foot swings differs from mount to mount and gait to
    /// gait: each foot is measured against its own last few steps.
    /// </summary>
    [DefaultExecutionOrder(26)] // LateUpdate: the gait has moved the bones
    [RequireComponent(typeof(Mount))]
    public sealed class MountSteps : MonoBehaviour
    {
        public readonly struct Step
        {
            public readonly Mount Mount;
            public readonly Vector3 Point;
            /// <summary>Its speed (m/s).</summary>
            public readonly float Speed;

            public Step(Mount mount, Vector3 point, float speed) => (Mount, Point, Speed) = (mount, point, speed);
        }

        [Tooltip("Lowest leg bones: fore left, fore right, hind left, hind right.")]
        [SerializeField] private Transform[] feet = new Transform[0];

        private const float SlowestStep = 0.4f;
        /// <summary>A foot that swings less than this is standing (m).</summary>
        private const float LeastSwing = 0.03f;

        private struct Foot
        {
            public float Low;
            public float High;
            public bool Down;
        }

        private Foot[] _feet;
        private float _kept; // so long it has kept its pose (s)
        private Mount _mount;

        /// <summary>A foot of any mount has come down.</summary>
        public static event Action<Step> Any;

        private void Awake()
        {
            _mount = GetComponent<Mount>();
            _feet = new Foot[feet.Length];
        }

        private void OnEnable()
        {
            for (int i = 0; i < _feet.Length; i++)
            {
                float height = Height(i);
                _feet[i] = new Foot { Low = height, High = height, Down = true };
            }
        }

        private float Height(int i) => transform.InverseTransformPoint(feet[i].position).y;

        private void LateUpdate()
        {
            using FrameCosts.Span cost = FrameCosts.Of(FrameCosts.Part.Mounts);
            if (_mount.Body.KeepsPose)
            {
                _kept += Time.deltaTime;
                return;
            }

            float speed = Mathf.Abs(_mount.Motor.Speed);
            bool walks = speed > SlowestStep && _mount.Motor.IsGrounded && !_mount.IsDead;
            float forget = (Time.deltaTime + _kept) * 0.35f; // the range closes in again when the steps get lower
            _kept = 0f;
            for (int i = 0; i < _feet.Length; i++)
            {
                ref Foot foot = ref _feet[i];
                float height = Height(i);
                foot.Low = Mathf.Min(height, foot.Low + forget * (foot.High - foot.Low));
                foot.High = Mathf.Max(height, foot.High - forget * (foot.High - foot.Low));
                float swing = foot.High - foot.Low;
                if (foot.Down)
                {
                    foot.Down = height < foot.Low + Mathf.Max(LeastSwing, swing * 0.5f);
                }
                else if (height < foot.Low + swing * 0.22f)
                {
                    foot.Down = true;
                    if (walks)
                    {
                        Vector3 at = feet[i].position;
                        at.y = transform.position.y;
                        Any?.Invoke(new Step(_mount, at, speed));
                    }
                }
            }
        }
    }
}
