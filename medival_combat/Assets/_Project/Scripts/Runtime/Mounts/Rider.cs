using System;
using MedievalCombat.Characters;
using MedievalCombat.Combat;
using UnityEngine;

namespace MedievalCombat.Mounts
{
    /// <summary>
    /// A fighter's seat on a mount: getting on, riding, getting off and being thrown. The fighter
    /// stays his own object and is carried along: his root follows the saddle and turns with the
    /// mount, still facing where he looks, so everything he does with his weapon works as on foot;
    /// <see cref="SoldierBody"/> sits his legs and hips in the saddle.
    /// </summary>
    [DefaultExecutionOrder(30)] // after the mount has moved
    [RequireComponent(typeof(MeleeCombatant))]
    public sealed class Rider : MonoBehaviour
    {
        /// <summary>How far to either side of the mount's nose he can look (degrees).</summary>
        public const float LookLimit = 150f;
        /// <summary>He gets on and off only slower than this (m/s).</summary>
        public const float SlowEnough = 2.5f;
        /// <summary>From how far beside the mount's middle he can get on (m).</summary>
        public const float ReachToMount = 2.4f;
        public const float FallDamage = 10f;

        private const float MountSeconds = 0.8f;
        private const float DismountSeconds = 0.6f;
        /// <summary>Hip joints above the root, standing (as <see cref="MannequinFactory"/> builds it).</summary>
        private const float StandingHips = 0.95f;

        private enum Step
        {
            OnFoot,
            GettingOn,
            Riding,
            GettingOff,
        }

        private MeleeCombatant _fighter;
        private FirstPersonMotor _motor;
        private CharacterController _controller;
        private Mannequin _mannequin;
        private HitReactions _reactions;
        private Health _health;
        private Step _step;
        private float _stepTime;
        private Vector3 _from;
        private Vector3 _landing;
        private Mount _lastMount;

        public Mount Current { get; private set; }
        internal MeleeCombatant Fighter => _fighter;
        internal Beat Beat => _fighter.Beat;
        public bool IsRiding => _step == Step.Riding;
        /// <summary>In the saddle or on the way there or back.</summary>
        public bool IsMounted => Current != null;
        /// <summary>How far he sits rather than stands, 0..1.</summary>
        public float Seated { get; private set; }
        /// <summary>Where he looks from the mount's nose, degrees, to the right positive.</summary>
        public float Twist => Current != null ? Mathf.DeltaAngle(Current.transform.eulerAngles.y, transform.eulerAngles.y) : 0f;

        public event Action<Rider> Mounted;
        /// <summary>Off the mount again; true when he was thrown.</summary>
        public event Action<Rider, bool> Dismounted;

        /// <summary>The fighter's seat, given to him if he has none yet.</summary>
        public static Rider Of(MeleeCombatant fighter) =>
            fighter.TryGetComponent(out Rider rider) ? rider : fighter.gameObject.AddComponent<Rider>();

        private void Awake()
        {
            _fighter = GetComponent<MeleeCombatant>();
            _motor = GetComponent<FirstPersonMotor>();
            _controller = GetComponent<CharacterController>();
            _mannequin = GetComponent<Mannequin>();
            _reactions = GetComponent<HitReactions>();
            _health = GetComponent<Health>();
            if (GetComponent<SoldierBody>() != null)
            {
                gameObject.AddComponent<RiderPose>();
            }
        }

        private void OnEnable()
        {
            if (_reactions != null)
            {
                _reactions.Reacted += OnReacted;
            }
        }

        private void OnDisable()
        {
            if (_reactions != null)
            {
                _reactions.Reacted -= OnReacted;
            }

            if (Current != null)
            {
                Leave(false);
            }
        }

        // ------------------------------------------------------------------ on and off

        /// <summary>The nearest live mount without a rider that he can reach, or null.</summary>
        public Mount FindMount()
        {
            Mount best = null;
            float nearest = ReachToMount;
            foreach (Mount m in Mounts.Mount.All)
            {
                if (m.IsDead || m.Rider != null || Mathf.Abs(m.Motor.Speed) > SlowEnough)
                {
                    continue;
                }

                Vector3 to = m.transform.position - transform.position;
                float distance = new Vector2(to.x, to.z).magnitude;
                if (distance < nearest && Mathf.Abs(to.y) < 1.5f)
                {
                    nearest = distance;
                    best = m;
                }
            }

            return best;
        }

        /// <summary>Gets on this mount: over a moment, or already in the saddle.</summary>
        public bool Mount(Mount mount, bool atOnce = false)
        {
            if (mount == null || mount.IsDead || mount.Rider != null || Current != null || _fighter.OnLadder != null
                || (_health != null && _health.IsDead) || (_reactions != null && _reactions.IsDown))
            {
                return false;
            }

            Current = _lastMount = mount;
            mount.Take(this);
            mount.Motor.Practice = _fighter.Practice;
            _fighter.Ride = mount;
            _from = transform.position;
            _stepTime = 0f;
            _step = atOnce ? Step.Riding : Step.GettingOn;
            Seated = atOnce ? 1f : 0f;
            Ignore(mount, true);
            if (_motor != null)
            {
                _motor.Carry(true);
            }

            if (_controller != null)
            {
                _controller.enabled = false;
            }

            if (_mannequin != null)
            {
                _mannequin.TreadmillVelocity = Vector3.zero; // carried, not walking
            }

            if (atOnce)
            {
                transform.position = SeatedRoot(mount);
            }

            Mounted?.Invoke(this);
            return true;
        }

        /// <summary>Gets off, if the mount goes slowly enough and there is room beside it.</summary>
        public bool TryDismount()
        {
            if (_step != Step.Riding || Mathf.Abs(Current.Motor.Speed) > SlowEnough || !Current.Motor.IsGrounded
                || !Current.TryFindPlaceBeside(transform.position + transform.right * 0.1f, out _landing))
            {
                return false;
            }

            Current.Motor.Steer(-1f, 0f, false);
            _from = transform.position;
            _stepTime = 0f;
            _step = Step.GettingOff;
            return true;
        }

        /// <summary>
        /// Thrown off: down to the ground, a little hurt (never enough to kill), and up again on
        /// foot. <paramref name="carried"/> is the speed he flies off with.
        /// </summary>
        public void Fall(in HitInfo hit, Vector3 carried)
        {
            if (Current == null)
            {
                return;
            }

            Leave(true);
            if (_health != null && !_health.IsDead)
            {
                float hurt = Mathf.Min(FallDamage, _health.Current - 1f);
                if (hurt > 0f)
                {
                    _health.ApplyHit(new HitInfo(BodyZone.Torso, hurt, false, transform.position + Vector3.up, Vector3.down, 4f,
                        hit.Attacker, null, AttackKind.Fall));
                }
            }

            if (_reactions != null && !_reactions.IsDown && !(_health != null && _health.IsDead))
            {
                _reactions.React(HitReactionTier.Knockdown, hit);
            }

            if (_mannequin != null)
            {
                _mannequin.AddSpeed(Vector3.ClampMagnitude(carried, 7f));
            }
        }

        /// <summary>Whatever knocks him over or kills him throws him.</summary>
        private void OnReacted(HitReaction reaction)
        {
            if (Current != null && reaction.Tier is (HitReactionTier.Knockdown or HitReactionTier.Death))
            {
                Fall(reaction.Hit, Current.Velocity);
            }
        }

        private void Leave(bool thrown)
        {
            Mount mount = Current;
            Vector3 speed = mount.Velocity;
            Current = null;
            _step = Step.OnFoot;
            Seated = 0f;
            _fighter.Ride = null;
            mount.Lose(this);
            mount.Motor.Practice = Practice.None;
            if (_mannequin != null)
            {
                _mannequin.TreadmillVelocity = null;
            }

            if (_controller != null)
            {
                _controller.enabled = true;
            }

            if (_motor != null)
            {
                _motor.Carry(false);
                if (thrown)
                {
                    _motor.AddKnockback(speed * 0.6f, 2f);
                }
            }

            Dismounted?.Invoke(this, thrown);
        }

        /// <summary>He never bumps into the mount he is on, nor into the one he has just left until he is clear of it.</summary>
        private void Ignore(Mount mount, bool ignore)
        {
            foreach (Collider theirs in new[] { mount.Bulk, mount.GetComponent<CharacterController>() })
            {
                if (theirs == null)
                {
                    continue;
                }

                if (_controller != null)
                {
                    Physics.IgnoreCollision(_controller, theirs, ignore);
                }

                if (_mannequin == null || _mannequin.Bones == null)
                {
                    continue;
                }

                _mannequin.Rouse(); // only of limbs that are there can the physics be told

                foreach (Rigidbody bone in _mannequin.Bones)
                {
                    foreach (Collider c in bone.GetComponents<Collider>())
                    {
                        Physics.IgnoreCollision(c, theirs, ignore);
                    }
                }
            }
        }

        // ------------------------------------------------------------------ carried along

        private Vector3 SeatedRoot(Mount mount)
        {
            Vector3 up = Vector3.up * (mount.Definition.HipHeight - StandingHips);
            return mount.QuietSaddle + up + mount.transform.forward * mount.Definition.HipForward;
        }

        private void Update()
        {
            if (!Beat.IsOn)
            {
                return;
            }

            using FrameCosts.Span cost = FrameCosts.Of(FrameCosts.Part.Mounts);
            if (Current == null)
            {
                if (_lastMount != null && !(_reactions != null && _reactions.IsDown))
                {
                    Vector3 apart = _lastMount.transform.position - transform.position;
                    if (apart.magnitude > _lastMount.Definition.Length * 0.5f + 0.6f || _lastMount.IsDead)
                    {
                        Ignore(_lastMount, false);
                        _lastMount = null;
                    }
                }

                return;
            }

            // He turns with the mount and can only look so far round.
            float twist = Mathf.Clamp(Twist + Current.Motor.LastTurn, -LookLimit, LookLimit);
            transform.rotation = Quaternion.Euler(0f, Current.transform.eulerAngles.y + twist, 0f);

            _stepTime += Beat.DeltaTime;
            Vector3 seat = SeatedRoot(Current);
            switch (_step)
            {
                case Step.GettingOn:
                {
                    float t = Mathf.Clamp01(_stepTime / MountSeconds);
                    float up = SwingMath.SmoothStep01(Mathf.Clamp01(t * 1.25f));
                    float over = SwingMath.SmoothStep01(Mathf.Clamp01((t - 0.2f) / 0.8f));
                    transform.position = new Vector3(Mathf.Lerp(_from.x, seat.x, over), Mathf.Lerp(_from.y, seat.y + 0.15f * (1f - t), up), Mathf.Lerp(_from.z, seat.z, over));
                    Seated = SwingMath.SmoothStep01(Mathf.Clamp01((t - 0.35f) / 0.65f));
                    if (t >= 1f)
                    {
                        _step = Step.Riding;
                    }

                    break;
                }

                case Step.Riding:
                    Seated = 1f;
                    transform.position = seat;
                    break;

                case Step.GettingOff:
                {
                    float t = Mathf.Clamp01(_stepTime / DismountSeconds);
                    float over = SwingMath.SmoothStep01(Mathf.Clamp01(t / 0.7f));
                    float down = SwingMath.SmoothStep01(Mathf.Clamp01((t - 0.25f) / 0.75f));
                    transform.position = new Vector3(Mathf.Lerp(_from.x, _landing.x, over), Mathf.Lerp(_from.y, _landing.y + 0.03f, down), Mathf.Lerp(_from.z, _landing.z, over));
                    Seated = 1f - SwingMath.SmoothStep01(Mathf.Clamp01(t / 0.6f));
                    if (t >= 1f)
                    {
                        Leave(false);
                    }

                    break;
                }
            }
        }
    }
}
