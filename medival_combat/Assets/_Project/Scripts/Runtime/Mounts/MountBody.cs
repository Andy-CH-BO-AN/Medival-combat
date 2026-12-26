using MedievalCombat.Combat;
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
        private Mount _mount;
        private float _pitch;
        private float _lean;
        private float _sink;
        private bool _dead;

        /// <summary>A blow, a jump or a landing is shown to its end (s).</summary>
        private const float ShowsFor = 1.2f;

        /// <summary>It feels for the slope under it this often (s); 0: every time it is posed.</summary>
        public float FeelsEvery { get; set; }

        private float _nextFeel, _slope, _hollow; // what it felt: the ground's pitch, and how much lower it is than under its middle
        private float _unposed;  // since it was last posed (s)
        private float _busyUntil;
        private bool _off, _catchesUp;

        /// <summary>
        /// It is posed this often (s) as long as it only stands or runs; 0: every frame. For those who are seen from
        /// far away or not at all (see <see cref="SoldierBody.PoseEvery"/>).
        /// </summary>
        public float PoseEvery { get; set; }

        /// <summary>It keeps the pose it has this frame.</summary>
        public bool KeepsPose => _off;

        public Animator Animator => animator;
        public Transform Tilt => tilt;

        /// <summary>For showing a gait on the spot (the studio): this speed instead of the motor's.</summary>
        public float? TreadmillSpeed { get; set; }

        private void Awake()
        {
            _motor = GetComponent<MountMotor>();
            _mount = GetComponent<Mount>();
        }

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
                _busyUntil = Time.time + ShowsFor;
                _unposed = 0f;
                Rest(false);
                animator.CrossFadeInFixedTime(state, fade, 0);
            }
        }

        /// <summary>Switched off, the animator leaves the bones as they are.</summary>
        private void Rest(bool rests)
        {
            if (rests != _off)
            {
                _off = rests;
                animator.enabled = !rests;
            }
        }

        private void Update()
        {
            using FrameCosts.Span cost = FrameCosts.Of(FrameCosts.Part.Mounts);
            float dt = Time.deltaTime;
            if (animator != null)
            {
                _unposed += dt;
                Rest((_unposed < PoseEvery || (_mount != null && !_mount.Beat.IsOn)) && !_dead && _motor.IsGrounded && Time.time >= _busyUntil && !TreadmillSpeed.HasValue);
                if (_off)
                {
                    return;
                }

                // In this one frame it makes up for those it was off.
                bool behind = dt > 0f && _unposed > dt;
                if (behind || _catchesUp)
                {
                    animator.speed = behind ? _unposed / dt : 1f;
                    _catchesUp = behind;
                }

                dt = dt > 0f ? _unposed : 0f;
                _unposed = 0f;
            }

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
                _nextFeel = 0f;
            }
            else if (Time.time < _nextFeel)
            {
                (pitch, sink) = (_slope, _hollow);
            }
            else if (MountGround.Below(at + transform.forward * reach, out Vector3 front, 1.2f, 2.5f)
                     && MountGround.Below(at - transform.forward * reach, out Vector3 back, 1.2f, 2.5f))
            {
                pitch = Mathf.Clamp(-Mathf.Atan2(front.y - back.y, 2f * reach) * Mathf.Rad2Deg, -MaxPitch, MaxPitch);
                sink = Mathf.Clamp((front.y + back.y) * 0.5f - at.y, -0.25f, 0.25f);
                (_slope, _hollow, _nextFeel) = (pitch, sink, Time.time + FeelsEvery);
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
