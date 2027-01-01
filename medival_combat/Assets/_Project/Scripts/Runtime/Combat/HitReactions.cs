using System;
using MedievalCombat.Characters;
using UnityEngine;

namespace MedievalCombat.Combat
{
    /// <summary>
    /// Turns every blow a character takes into one of four reactions (see
    /// <see cref="HitReactionTier"/>): flinch, a stagger in one of eight directions, a knockdown
    /// with a get-up, or death. It handles the gameplay side (stun, being pushed, the down and
    /// get-up timeline) and leaves the look to the body: a <see cref="Mannequin"/> leans and goes
    /// ragdoll, the player's view is handled by <see cref="PlayerVitals"/>.
    /// </summary>
    [RequireComponent(typeof(Health))]
    public sealed class HitReactions : MonoBehaviour
    {
        private enum State
        {
            Standing,
            Down,
            GettingUp,
        }

        [Header("Thresholds (damage after zone, armour and speed, before strength)")]
        [Tooltip("Blows weaker than this only flinch.")]
        [SerializeField, Min(0f)] private float flinchBelow = 20f;
        [Tooltip("Blows at least this strong knock down outright.")]
        [SerializeField, Min(0f)] private float knockdownAt = 45f;
        [Tooltip("A stagger landing this long after the last one ended still knocks down.")]
        [SerializeField, Min(0f)] private float comboGrace = 0.4f;

        [Header("Timing (s)")]
        [SerializeField, Min(0.05f)] private float flinchSeconds = 0.25f;
        [SerializeField, Min(0.05f)] private float staggerSeconds = 0.6f;
        [SerializeField, Min(0.05f)] private float downSeconds = 1.4f;
        [SerializeField, Min(0.05f)] private float getUpSeconds = 0.8f;

        [Header("Push")]
        [Tooltip("How far a stagger slides the body (metres).")]
        [SerializeField, Min(0f)] private float staggerDistance = 0.5f;
        [Tooltip("How fast a knockdown throws the upper body (m/s at head height).")]
        [SerializeField, Min(0f)] private float knockdownSpeed = 3f;
        [Tooltip("How fast a killing blow throws the upper body (m/s at head height).")]
        [SerializeField, Min(0f)] private float deathSpeed = 3.6f;

        // Exponential slide: covering staggerDistance with this rate takes about a third of a second.
        private const float SlideDamping = 9f;

        private Health _health;
        private MeleeCombatant _combatant;
        private FirstPersonMotor _motor;
        private Mannequin _mannequin;
        private State _state = State.Standing;
        private float _staggerUntil = float.NegativeInfinity;
        private float _getUpAt = float.PositiveInfinity;
        private float _standAt = float.PositiveInfinity;
        private Vector3 _slideVelocity;

        public bool IsStaggered => Time.time < _staggerUntil;
        /// <summary>On the ground or getting up: cannot act, turn or be moved by its brain.</summary>
        public bool IsDown => _state != State.Standing;
        public bool IsGettingUp => _state == State.GettingUp;
        public bool HasReacted { get; private set; }
        public HitReaction LastReaction { get; private set; }
        public float FlinchBelow
        {
            get => flinchBelow;
            set => flinchBelow = Mathf.Max(0f, value);
        }

        public float KnockdownAt
        {
            get => knockdownAt;
            set => knockdownAt = Mathf.Max(0f, value);
        }

        /// <summary>How much harder than anybody else he has to be hit for the same reaction. A kick or a bash asks for none of it.</summary>
        public float Steadiness { get; set; } = 1f;
        /// <summary>The same for what he has drunk, on top of it.</summary>
        public float Nerve { get; set; } = 1f;

        /// <summary>A blow of this force does no more than make him flinch.</summary>
        public bool IsLight(in HitInfo hit) => hit.Force < flinchBelow * Steadiness * Nerve;

        public float StaggerSeconds => staggerSeconds;
        public float DownSeconds => downSeconds;
        public float GetUpSeconds => getUpSeconds;
        public float StaggerDistance => staggerDistance;

        /// <summary>Raised on this character for every reaction.</summary>
        public event Action<HitReaction> Reacted;
        /// <summary>A knocked-down character starts getting up.</summary>
        public event Action<HitReactions> GettingUp;
        /// <summary>A knocked-down character is back on its feet and can act again.</summary>
        public event Action<HitReactions> StoodUp;
        /// <summary>Every reaction of every character.</summary>
        public static event Action<HitReaction> AnyReaction;

        private void Awake()
        {
            _health = GetComponent<Health>();
            Resolve();
        }

        /// <summary>Bodies built from code may add these after this component, so look again.</summary>
        private void Resolve()
        {
            if (_combatant == null)
            {
                _combatant = GetComponent<MeleeCombatant>();
            }

            if (_motor == null)
            {
                _motor = GetComponent<FirstPersonMotor>();
            }

            if (_mannequin == null)
            {
                _mannequin = GetComponent<Mannequin>();
            }
        }

        private void OnEnable()
        {
            _health.Damaged += OnDamaged;
            _health.Died += OnDied;
            _health.Revived += OnRevived;
        }

        private void OnDisable()
        {
            _health.Damaged -= OnDamaged;
            _health.Died -= OnDied;
            _health.Revived -= OnRevived;
        }

        /// <summary>
        /// Forces a reaction regardless of damage, e.g. for kicks and shield bashes (M4).
        /// Death is only ever raised by the health running out.
        /// </summary>
        public void React(HitReactionTier tier, in HitInfo hit)
        {
            Resolve();
            if (_health.IsDead || tier == HitReactionTier.Death)
            {
                return;
            }

            Apply(tier, hit);
        }

        private void OnDamaged(Health health, HitInfo hit)
        {
            Resolve();
            if (health.IsDead)
            {
                return; // OnDied follows and handles it
            }

            bool reeling = Time.time < _staggerUntil + comboGrace;
            Apply(HitReactionRules.Classify(hit.Force, false, reeling, flinchBelow * Steadiness * Nerve, knockdownAt * Steadiness * Nerve), hit);
        }

        private void OnDied(Health health, HitInfo hit)
        {
            Resolve();
            Vector3 push = PushOf(hit);
            _slideVelocity = Vector3.zero;
            _staggerUntil = float.NegativeInfinity;
            _getUpAt = _standAt = float.PositiveInfinity;
            _state = State.Down;
            if (_mannequin != null)
            {
                _mannequin.GoLimp(push, deathSpeed, hit.Point, letGo: true);
            }

            Raise(new HitReaction(this, HitReactionTier.Death, Stagger(push), push, hit));
        }

        private void OnRevived(Health health)
        {
            Resolve();
            _state = State.Standing;
            _slideVelocity = Vector3.zero;
            _staggerUntil = float.NegativeInfinity;
            _getUpAt = _standAt = float.PositiveInfinity;
            if (_mannequin != null)
            {
                _mannequin.SnapToStand();
            }
        }

        private void Apply(HitReactionTier tier, in HitInfo hit)
        {
            Vector3 push = PushOf(hit);

            // Already on the ground: the blow just shoves the limp body.
            if (_state == State.Down)
            {
                if (_mannequin != null)
                {
                    _mannequin.Shove(push, knockdownSpeed * 0.5f, hit.Point);
                }

                return;
            }

            switch (tier)
            {
                case HitReactionTier.Flinch:
                    if (_mannequin != null)
                    {
                        _mannequin.Lean(push, 10f, flinchSeconds);
                    }

                    break;

                case HitReactionTier.Stagger:
                    _staggerUntil = Time.time + staggerSeconds;
                    _combatant?.Stun(staggerSeconds);
                    StartSlide(push);
                    if (_mannequin != null)
                    {
                        _mannequin.Lean(push, 28f, staggerSeconds);
                    }

                    break;

                case HitReactionTier.Knockdown:
                    _state = State.Down;
                    _staggerUntil = float.NegativeInfinity;
                    _slideVelocity = Vector3.zero;
                    _getUpAt = Time.time + downSeconds;
                    _standAt = float.PositiveInfinity;
                    _combatant?.Stun(downSeconds + getUpSeconds);
                    if (_mannequin != null)
                    {
                        _mannequin.GoLimp(push, knockdownSpeed, hit.Point);
                    }
                    else
                    {
                        StartSlide(push); // no ragdoll (the player): still knocked back a little
                    }

                    break;
            }

            Raise(new HitReaction(this, tier, Stagger(push), push, hit));
        }

        private void Update()
        {
            float dt = Time.deltaTime;
            if (_state == State.Down && Time.time >= _getUpAt)
            {
                _state = State.GettingUp;
                _getUpAt = float.PositiveInfinity;
                _standAt = Time.time + getUpSeconds;
                if (_mannequin != null)
                {
                    _mannequin.BeginGetUp(getUpSeconds);
                }

                GettingUp?.Invoke(this);
            }
            else if (_state == State.GettingUp && Time.time >= _standAt)
            {
                _state = State.Standing;
                _standAt = float.PositiveInfinity;
                StoodUp?.Invoke(this);
            }

            Slide(dt);
        }

        private void StartSlide(Vector3 push)
        {
            // Total distance of an exponentially decaying velocity v0 is v0 / damping.
            _slideVelocity = push * (staggerDistance * SlideDamping);
            if (_motor != null)
            {
                _motor.AddKnockback(_slideVelocity, SlideDamping);
                _slideVelocity = Vector3.zero;
            }
        }

        private void Slide(float dt)
        {
            if (_slideVelocity.sqrMagnitude < 1e-6f || dt <= 0f)
            {
                return;
            }

            if (_state == State.Standing)
            {
                transform.position += _slideVelocity * ((1f - Mathf.Exp(-SlideDamping * dt)) / SlideDamping);
            }

            _slideVelocity *= Mathf.Exp(-SlideDamping * dt);
        }

        private Vector3 PushOf(in HitInfo hit)
        {
            Vector3 attacker = hit.Attacker != null ? hit.Attacker.transform.position : hit.Point - hit.Direction;
            return HitReactionRules.PushDirection(hit.Direction, attacker, transform.position, transform.forward);
        }

        private StaggerDirection Stagger(Vector3 push) => HitReactionRules.ToStagger(push, transform.rotation);

        private void Raise(in HitReaction reaction)
        {
            HasReacted = true;
            LastReaction = reaction;
            Reacted?.Invoke(reaction);
            AnyReaction?.Invoke(reaction);
        }
    }
}
