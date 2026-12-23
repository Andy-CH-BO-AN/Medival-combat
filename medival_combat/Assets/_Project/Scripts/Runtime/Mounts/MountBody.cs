using UnityEngine;

namespace MedievalCombat.Mounts
{
    /// <summary>
    /// What a mount looks like: the gait for its speed, its body along the slope it stands on and
    /// leaning into a turn, jumping, struck and dead.
    /// </summary>
    [DefaultExecutionOrder(25)] // after MountMotor
    [RequireComponent(typeof(MountMotor))]
    public sealed class MountBody : MonoBehaviour
    {
        public static readonly int SpeedId = Animator.StringToHash("Speed");
        public static readonly int RateId = Animator.StringToHash("Rate");
        public static readonly int MoveState = Animator.StringToHash("Base Layer.Move");
        public static readonly int JumpState = Animator.StringToHash("Base Layer.Jump");
        public static readonly int HitState = Animator.StringToHash("Base Layer.Hit");
        public static readonly int DeathState = Animator.StringToHash("Base Layer.Death");

        [Tooltip("The model: tips with the ground while the root stays upright.")]
        [SerializeField] private Transform tilt;
        [SerializeField] private Animator animator;

        private const float MaxPitch = 32f;
        private const float MaxLean = 9f;
        /// <summary>Slower than this it shows a blow; faster, its legs keep running.</summary>
        private const float ShowsBlowBelow = 1.5f;

        private MountMotor _motor;
        private float _pitch;
        private float _lean;
        private float _sink;
        private bool _dead;

        public Animator Animator => animator;
        public Transform Tilt => tilt;

        /// <summary>For showing a gait on the spot (the studio): this speed instead of the motor's.</summary>
        public float? TreadmillSpeed { get; set; }

        private void Awake() => _motor = GetComponent<MountMotor>();

        private void OnEnable()
        {
            _motor.Jumped += OnJumped;
            _motor.Landed += OnLanded;
        }

        private void OnDisable()
        {
            _motor.Jumped -= OnJumped;
            _motor.Landed -= OnLanded;
        }

        private void OnJumped() => Play(JumpState, 0.06f);

        private void OnLanded() => Play(MoveState, 0.15f);

        /// <summary>Flinches, if it is not busy running.</summary>
        public void ShowBlow()
        {
            if (Mathf.Abs(_motor.Speed) < ShowsBlowBelow && _motor.IsGrounded)
            {
                Play(HitState, 0.08f);
            }
        }

        public void ShowDeath()
        {
            Play(DeathState, 0.12f);
            _dead = true;
        }

        public void ShowJump() => Play(JumpState, 0.06f);

        /// <summary>Back on its legs.</summary>
        public void Reset()
        {
            _dead = false;
            Play(MoveState, 0f);
        }

        private void Play(int state, float fade)
        {
            if (!_dead && animator != null)
            {
                animator.CrossFadeInFixedTime(state, fade, 0);
            }
        }

        private void Update()
        {
            float dt = Time.deltaTime;
            float speed = TreadmillSpeed ?? _motor.Speed;
            if (animator != null)
            {
                animator.SetFloat(SpeedId, Mathf.Abs(speed));
                animator.SetFloat(RateId, _motor.Definition.ClipRate(speed) * (speed < 0f ? -1f : 1f));
            }

            if (tilt == null || dt <= 0f)
            {
                return;
            }

            float pitch = 0f, sink = 0f;
            float reach = _motor.Definition.Length * 0.36f;
            Vector3 at = transform.position;
            if (!_motor.IsGrounded)
            {
                pitch = Mathf.Clamp(-_motor.VerticalSpeed * 2.2f, -14f, 14f);
            }
            else if (MountGround.Below(at + transform.forward * reach, out Vector3 front, 1.2f, 2.5f)
                     && MountGround.Below(at - transform.forward * reach, out Vector3 back, 1.2f, 2.5f))
            {
                pitch = Mathf.Clamp(-Mathf.Atan2(front.y - back.y, 2f * reach) * Mathf.Rad2Deg, -MaxPitch, MaxPitch);
                sink = Mathf.Clamp((front.y + back.y) * 0.5f - at.y, -0.25f, 0.25f);
            }

            float lean = Mathf.Clamp(-_motor.TurnRate * Mathf.Deg2Rad * _motor.Speed * 0.75f, -MaxLean, MaxLean);
            float settle = 1f - Mathf.Exp(-9f * dt);
            _pitch = Mathf.Lerp(_pitch, pitch, settle);
            _sink = Mathf.Lerp(_sink, sink, settle);
            _lean = Mathf.Lerp(_lean, _dead ? 0f : lean, settle * 0.6f);
            tilt.SetLocalPositionAndRotation(new Vector3(0f, _sink, 0f), Quaternion.Euler(_pitch, 0f, _lean));
        }
    }
}
