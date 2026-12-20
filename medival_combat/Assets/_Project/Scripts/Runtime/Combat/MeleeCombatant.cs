using System;
using System.Collections.Generic;
using UnityEngine;

namespace MedievalCombat.Combat
{
    /// <summary>
    /// One fighter's melee weapon: swings, blocks, parries, clashes and gets stunned.
    /// Players and NPCs drive it through the same calls (TryStartAttack, TryStartBlock, EndBlock);
    /// nothing here reads input.
    ///
    /// Phases: Idle, Windup → Release (the only phase that can hit) → Recovery, Block, Stunned,
    /// ChangingWeapon (taking another weapon, or the other grip on one that allows both).
    ///
    /// Two kinds of attack: a swing (an arc in one of eight directions) and a thrust (the point
    /// driven straight out to the crosshair). Both are posed procedurally in the view anchor's
    /// space, so they follow where the fighter looks. Hit detection sweeps the blade capsule in
    /// small steps between frames (angular for a swing, along the blade for a thrust) so fast
    /// attacks cannot tunnel. On every step the blade is checked, in order, against:
    ///  1. other fighters' blades: a swinging blade → Clash, a blocking blade → block or parry;
    ///  2. body hit zones: the owner's block (aim cone + timing) decides Blocked / Parried /
    ///     GuardBroken, otherwise the hit lands (each body at most once per swing);
    ///  3. the environment: the blade glances off and the swing ends.
    /// </summary>
    [DefaultExecutionOrder(100)]
    public sealed class MeleeCombatant : MonoBehaviour
    {
        public enum Phase
        {
            Idle,
            Windup,
            Release,
            Recovery,
            Block,
            Stunned,
            ChangingWeapon,
        }

        public enum DefenseResult
        {
            None,
            Blocked,
            Parried,
            GuardBroken,
        }

        [SerializeField] private WeaponDefinition weapon;
        [Tooltip("Eyes / camera anchor. Swings and the block cone are computed in its space.")]
        [SerializeField] private Transform viewAnchor;
        [Tooltip("Child of the view anchor that holds the weapon model; this script poses it.")]
        [SerializeField] private Transform weaponRig;
        [Header("Kick (any weapon)")]
        [SerializeField, Min(0.01f)] private float kickWindupTime = 0.2f;
        [SerializeField, Min(0.01f)] private float kickReleaseTime = 0.16f;
        [SerializeField, Min(0.01f)] private float kickRecoveryTime = 0.5f;
        [SerializeField, Min(0f)] private float kickStaminaCost = 15f;
        [SerializeField, Min(0f)] private float kickDamage = 6f;
        [Tooltip("The foot travels forward from this distance to kickReach (m, from the feet) at kickHeight.")]
        [SerializeField, Min(0f)] private float kickStart = 0.3f;
        [SerializeField, Min(0f)] private float kickReach = 0.85f;
        [SerializeField, Min(0f)] private float kickHeight = 0.9f;
        [SerializeField, Min(0.05f)] private float kickRadius = 0.28f;

        [Tooltip("Carried in the left hand with a one-handed weapon (optional).")]
        [SerializeField] private ShieldDefinition shield;
        [Tooltip("Child of the view anchor that holds the shield model; created when missing.")]
        [SerializeField] private Transform shieldRig;

        [Header("Poses (view space, metres)")]
        [SerializeField] private Vector3 shoulderPivot = new Vector3(0f, -0.12f, 0.05f);
        [SerializeField] private Vector3 guardGripPosition = new Vector3(0.24f, -0.34f, 0.36f);
        [SerializeField] private Vector3 guardBladeDirection = new Vector3(0.18f, 0.95f, 0.28f);
        [SerializeField] private Vector3 blockGripPosition = new Vector3(0.22f, -0.16f, 0.42f);
        [SerializeField] private Vector3 blockBladeDirection = new Vector3(-0.95f, 0.25f, 0.12f);
        [SerializeField] private Vector3 stunGripPosition = new Vector3(0.34f, -0.32f, 0.22f);
        [SerializeField] private Vector3 stunBladeDirection = new Vector3(0.45f, 0.8f, -0.4f);
        [Tooltip("How fast the weapon settles into the guard and block poses (1/s).")]
        [SerializeField, Min(1f)] private float poseSharpness = 22f;

        [Header("Defense")]
        [Tooltip("Attacks from within this angle of where you look can be blocked.")]
        [SerializeField, Range(10f, 180f)] private float blockHalfAngle = 60f;
        [Tooltip("A block raised this soon before the hit is a parry.")]
        [SerializeField, Range(0f, 1f)] private float parryWindow = 0.25f;
        [Tooltip("Pause after lowering the block before it can be raised again (stops parry spam).")]
        [SerializeField, Range(0f, 1f)] private float blockCooldown = 0.25f;
        [SerializeField, Min(0f)] private float blockStaminaCost = 25f;
        [Tooltip("Cancelling a windup into a block costs this much stamina.")]
        [SerializeField, Min(0f)] private float feintStaminaCost = 15f;

        [Header("Stuns (s)")]
        [Tooltip("How long an attacker stays stunned after being parried.")]
        [SerializeField, Min(0f)] private float parryStun = 0.8f;
        [SerializeField, Min(0f)] private float guardBreakStun = 1f;
        [Tooltip("Being hit during a windup interrupts it for this long.")]
        [SerializeField, Min(0f)] private float flinchStun = 0.35f;
        [Tooltip("After a parry, attacks started within this time wind up faster.")]
        [SerializeField, Min(0f)] private float riposteWindow = 0.8f;
        [SerializeField, Range(0.1f, 1f)] private float riposteWindupScale = 0.5f;

        [Header("Thrust (view space)")]
        [Tooltip("Where the thrusting hand starts from, relative to the eyes (metres).")]
        [SerializeField] private Vector3 thrustOrigin = new Vector3(0.16f, -0.22f, 0f);
        [Tooltip("The thrust converges on the crosshair this far ahead (metres).")]
        [SerializeField, Min(0.5f)] private float thrustAimDistance = 2.2f;

        [Header("Changing weapon")]
        [Tooltip("Seconds to put one weapon away and take another (a grip switch uses the weapon's own time).")]
        [SerializeField, Min(0.05f)] private float weaponChangeTime = 0.45f;

        [Header("Hit detection")]
        [SerializeField] private LayerMask hitMask = ~0;
        [Tooltip("Largest blade rotation between two overlap checks.")]
        [SerializeField, Range(0.5f, 10f)] private float maxSweepStepDegrees = 2f;
        [Tooltip("Largest thrust advance between two overlap checks (metres).")]
        [SerializeField, Range(0.01f, 0.2f)] private float maxThrustStep = 0.04f;

        private const int OverlapBufferSize = 32;
        private const int MinContactSamples = 6;
        private const float ContactSampleSpacing = 0.1f;

        private static readonly List<MeleeCombatant> Active = new List<MeleeCombatant>();

        private readonly Collider[] _overlaps = new Collider[OverlapBufferSize];
        private readonly HashSet<Health> _hitThisSwing = new HashSet<Health>();
        private readonly Dictionary<Health, Candidate> _candidates = new Dictionary<Health, Candidate>();

        private Health _health;
        private Stamina _stamina;
        private float _phaseTime;
        private float _phaseDuration;
        private float _previousAngle;
        private float _previousExtension;
        private float _windupTime;
        private float _blockStartTime = float.NegativeInfinity;
        private float _blockReadyTime = float.NegativeInfinity;
        private float _riposteUntil = float.NegativeInfinity;
        private Pose _blendFrom;
        private Pose _currentPose;
        private GameObject _model;
        private GameObject _shieldModel;
        private Pose _shieldPose;
        private Pose _shieldFrom;
        private readonly Dictionary<Health, (MeleeCombatant owner, Vector3 point)> _shieldContacts =
            new Dictionary<Health, (MeleeCombatant, Vector3)>();

        public WeaponDefinition Weapon => weapon;
        /// <summary>The shield carried, whether or not it is in use (a two-handed weapon puts it away).</summary>
        public ShieldDefinition Shield => shield;
        public Transform ShieldRig => shieldRig;
        /// <summary>A shield is in the left hand: carried, and the weapon is one-handed.</summary>
        public bool ShieldActive => shield != null && weapon != null && !weapon.IsTwoHanded;
        public bool CanBash => ShieldActive && CanAttack;
        public bool CanKick => CanAttack;
        /// <summary>Rough horizontal reach of a kick from the feet (metres).</summary>
        public float ApproximateKickReach => kickReach + kickRadius + 0.2f;

        /// <summary>
        /// For the body: 0 when not kicking; 0..1 chambering the knee (windup), 1..2 driving the
        /// foot out (release), 2..3 bringing it back (recovery).
        /// </summary>
        public float KickProgress => CurrentAttack == AttackKind.Kick ? AttackProgress : 0f;

        /// <summary>
        /// For the body, any attack (see <see cref="CurrentAttack"/>): 0 when not attacking; 0..1
        /// through the windup, 1..2 through the release, 2..3 through the recovery.
        /// </summary>
        public float AttackProgress
        {
            get
            {
                float release = CurrentAttack switch
                {
                    AttackKind.Kick => kickReleaseTime,
                    AttackKind.Bash => shield != null ? shield.BashReleaseTime : kickReleaseTime,
                    AttackKind.Thrust => weapon != null ? weapon.ThrustReleaseTime : kickReleaseTime,
                    _ => weapon != null ? weapon.ReleaseTime : kickReleaseTime,
                };
                return CurrentPhase switch
                {
                    Phase.Windup => Mathf.Clamp01(_phaseTime / Mathf.Max(0.01f, _windupTime)),
                    Phase.Release => 1f + Mathf.Clamp01(_phaseTime / Mathf.Max(0.01f, release)),
                    Phase.Recovery => 2f + Mathf.Clamp01(_phaseTime / Mathf.Max(0.01f, _phaseDuration)),
                    _ => 0f,
                };
            }
        }

        /// <summary>A bash or a kick: a shove that breaks guards, swept by a sphere instead of the blade.</summary>
        private bool IsShove => CurrentAttack == AttackKind.Bash || CurrentAttack == AttackKind.Kick;
        public Transform ViewAnchor => viewAnchor;
        public Transform WeaponRig => weaponRig;
        /// <summary>
        /// While true the weapon rig is left alone (e.g. it went down with a ragdoll's hand) and
        /// the fighter cannot attack or block.
        /// </summary>
        public bool WeaponPoseSuspended { get; set; }
        public Health Health => _health;
        public Stamina Stamina => _stamina;
        public Phase CurrentPhase { get; private set; } = Phase.Idle;
        public SwingDirection CurrentDirection { get; private set; } = SwingDirection.Left;
        /// <summary>Swing or thrust: what the current (or last) attack is.</summary>
        public AttackKind CurrentAttack { get; private set; } = AttackKind.Swing;
        public bool CanThrust => weapon != null && weapon.CanThrust;
        /// <summary>
        /// A weapon or grip change can start: any time except while stunned, down or already
        /// changing. It interrupts an attack or a block.
        /// </summary>
        public bool CanChangeWeapon => IsReady && CurrentPhase != Phase.Stunned && CurrentPhase != Phase.ChangingWeapon;
        /// <summary>The weapon can be held the other way (one hand / two hands) right now.</summary>
        public bool CanSwitchGrip => CanChangeWeapon && weapon.AlternateGrip != null && AllowsWithShield(weapon.AlternateGrip);
        public float WeaponChangeTime => weaponChangeTime;
        public bool IsDead => _health != null && _health.IsDead;
        public bool IsAttacking => CurrentPhase == Phase.Windup || CurrentPhase == Phase.Release || CurrentPhase == Phase.Recovery;
        public bool IsBlocking => CurrentPhase == Phase.Block;
        public bool IsStunned => CurrentPhase == Phase.Stunned;
        public bool CanAttack => IsReady && (CurrentPhase == Phase.Idle || CurrentPhase == Phase.Block);
        public bool CanRiposte => Time.time < _riposteUntil;
        public float ParryWindow => parryWindow;
        /// <summary>The parry window with the weapon in hand (a longsword's is wider).</summary>
        public float CurrentParryWindow => weapon != null ? parryWindow * weapon.ParryWindowScale : parryWindow;
        public float BlockCooldown => blockCooldown;
        public float BlockStaminaCost => ShieldActive ? shield.BlockStaminaCost : blockStaminaCost;
        public float ParryStun => parryStun;
        /// <summary>Seconds the current windup takes (shorter on a riposte).</summary>
        public float CurrentWindupTime => _windupTime;
        /// <summary>Seconds spent in the current phase.</summary>
        public float PhaseElapsed => _phaseTime;

        /// <summary>
        /// Where a thrust starts and draws back to (view space). The default suits a first-person
        /// view; a fighter with a visible body (see <see cref="SoldierBody"/>) chambers it at the
        /// hip instead, so the arm can push straight out. Reach is unchanged: the blade still
        /// travels the weapon's extension towards the crosshair.
        /// </summary>
        public Vector3 ThrustOrigin
        {
            get => thrustOrigin;
            set => thrustOrigin = value;
        }

        /// <summary>
        /// What a swing turns about (view space): in front of the face for a first-person view; a
        /// visible body swings from its right shoulder (see <see cref="SoldierBody"/>).
        /// </summary>
        public Vector3 ShoulderPivot
        {
            get => shoulderPivot;
            set => shoulderPivot = value;
        }

        /// <summary>
        /// Added to the weapon's reach for how far the grip swings from <see cref="ShoulderPivot"/>:
        /// a body swinging from the shoulder holds the weapon out at the end of its arm.
        /// </summary>
        public float ArmReach { get; set; }

        private float SwingRadius => weapon.Reach + ArmReach;
        /// <summary>Seconds until the current windup releases (0 when not winding up). What an opponent reads to time a parry.</summary>
        public float WindupRemaining => CurrentPhase == Phase.Windup ? Mathf.Max(0f, _windupTime - _phaseTime) : 0f;
        /// <summary>The block cooldown has passed.</summary>
        public bool BlockReady => Time.time >= _blockReadyTime;
        /// <summary>Rough horizontal reach of a swing from the feet (metres), for brains judging distance.</summary>
        public float ApproximateReach => weapon != null ? weapon.Reach + weapon.BladeEnd + 0.3f : 1.5f;
        /// <summary>Rough horizontal reach of a thrust from the feet (metres): longer than a swing.</summary>
        public float ApproximateThrustReach => CanThrust ? weapon.ThrustExtension + weapon.BladeEnd + 0.1f : 0f;
        /// <summary>Rough horizontal reach of a shield bash from the feet (metres); 0 without a shield.</summary>
        public float ApproximateBashReach => ShieldActive
            ? shield.BashExtendedPose.position.z + shield.BashRadius + 0.2f
            : 0f;

        private bool IsReady => weapon != null && viewAnchor != null && !IsDead && !WeaponPoseSuspended;

        /// <summary>Raised on the attacker for every landed hit, after the target's Health was updated.</summary>
        public event Action<HitInfo, HitZone> HitLanded;
        public event Action<SwingDirection> SwingStarted;
        public event Action ThrustStarted;
        public event Action BashStarted;
        public event Action KickStarted;
        /// <summary>An axe hooked a shield aside (attacker, shield bearer).</summary>
        public static event Action<MeleeCombatant, MeleeCombatant> ShieldHooked;
        /// <summary>A different weapon (or grip) was equipped.</summary>
        public event Action<WeaponDefinition> WeaponChanged;

        /// <summary>Every landed hit by any fighter.</summary>
        public static event Action<MeleeCombatant, HitInfo, HitZone> AnyHitLanded;
        /// <summary>Every block, parry, guard break, clash or environment glance.</summary>
        public static event Action<CombatContact> AnyContact;

        private readonly struct Candidate
        {
            public readonly HitZone Zone;
            public readonly Vector3 Point;
            public readonly float Distance;
            public readonly float RadiusFromPivot;
            /// <summary>Contact distance along the weapon from the grip.</summary>
            public readonly float AlongBlade;

            public Candidate(HitZone zone, Vector3 point, float distance, float radiusFromPivot, float alongBlade)
            {
                Zone = zone;
                Point = point;
                Distance = distance;
                RadiusFromPivot = radiusFromPivot;
                AlongBlade = alongBlade;
            }
        }

        // ------------------------------------------------------------------ lifecycle

        private void Awake()
        {
            _health = GetComponent<Health>();
            _stamina = GetComponent<Stamina>();
            _currentPose = GuardPose();
            ApplyPose(_currentPose);
            SpawnModel();
            SpawnShieldModel();
        }

        private void OnEnable()
        {
            Active.Add(this);
            if (_health != null)
            {
                _health.Damaged += OnDamaged;
                _health.Died += OnDied;
            }
        }

        private void OnDisable()
        {
            Active.Remove(this);
            if (_health != null)
            {
                _health.Damaged -= OnDamaged;
                _health.Died -= OnDied;
            }
        }

        /// <summary>Wires the fighter from code (tests, spawned NPCs).</summary>
        public void Configure(WeaponDefinition weaponDefinition, Transform view, Transform rig = null)
        {
            weapon = weaponDefinition;
            viewAnchor = view;
            weaponRig = rig;
            _currentPose = GuardPose();
            ApplyPose(_currentPose);
            SpawnModel();
            SpawnShieldModel();
        }

        /// <summary>Puts a shield in the left hand, or takes it away (null). For setting a fighter up: only while idle.</summary>
        public bool SetShield(ShieldDefinition next)
        {
            if (IsDead || CurrentPhase != Phase.Idle)
            {
                return false;
            }

            shield = next;
            SpawnShieldModel();
            if (weapon != null && GripForShield(weapon) != weapon)
            {
                SetWeapon(GripForShield(weapon));
                _currentPose = GuardPose();
                ApplyPose(_currentPose);
            }

            return true;
        }

        /// <summary>With a shield, a weapon that has a one-handed grip is held in one hand.</summary>
        public WeaponDefinition GripForShield(WeaponDefinition next)
        {
            return !AllowsWithShield(next) && next.AlternateGrip != null && AllowsWithShield(next.AlternateGrip)
                ? next.AlternateGrip
                : next;
        }

        /// <summary>A two-handed weapon needs the left hand: not while carrying a shield.</summary>
        public bool AllowsWithShield(WeaponDefinition next) => shield == null || next == null || !next.IsTwoHanded;

        /// <summary>
        /// Puts another weapon in hand at once, for setting a fighter up (spawn, duel start):
        /// only while idle. In a fight use <see cref="TryChangeWeapon"/>.
        /// </summary>
        public bool Equip(WeaponDefinition next)
        {
            if (next == null || (weapon != null && CurrentPhase != Phase.Idle) || IsDead)
            {
                return false;
            }

            SetWeapon(GripForShield(next));
            _currentPose = GuardPose();
            ApplyPose(_currentPose);
            return true;
        }

        /// <summary>
        /// Changes between one and two hands on a weapon that allows both (the spear). Takes the
        /// weapon's switch time, during which the fighter can neither attack nor block.
        /// </summary>
        public bool TrySwitchGrip()
        {
            if (!CanSwitchGrip)
            {
                return false;
            }

            BeginChange(weapon.AlternateGrip, weapon.AlternateGrip.GripSwitchTime);
            return true;
        }

        /// <summary>
        /// Takes another weapon in the middle of a fight: interrupts an attack or a block and
        /// leaves the fighter unable to attack or block for <see cref="WeaponChangeTime"/>.
        /// </summary>
        public bool TryChangeWeapon(WeaponDefinition next)
        {
            next = next == null ? null : GripForShield(next);
            if (next == null || next == weapon || !CanChangeWeapon || !AllowsWithShield(next))
            {
                return false;
            }

            BeginChange(next, weaponChangeTime);
            return true;
        }

        private void BeginChange(WeaponDefinition next, float seconds)
        {
            if (CurrentPhase == Phase.Block)
            {
                _blockReadyTime = Time.time + blockCooldown;
            }

            EnterPhase(Phase.ChangingWeapon);
            _phaseDuration = seconds;
            SetWeapon(next);
        }

        /// <summary>
        /// Drives the shield forward: whoever it reaches is staggered, and a raised guard is broken
        /// instead of hurting them. Works from idle and out of a block; costs stamina.
        /// </summary>
        public bool TryStartBash()
        {
            if (!CanBash || (_stamina != null && !_stamina.TrySpendIfAffordable(shield.BashStaminaCost)))
            {
                return false;
            }

            CurrentAttack = AttackKind.Bash;
            _windupTime = shield.BashWindupTime;
            _riposteUntil = float.NegativeInfinity;
            EnterPhase(Phase.Windup);
            _hitThisSwing.Clear();
            BashStarted?.Invoke();
            return true;
        }

        /// <summary>
        /// Kicks straight ahead with any weapon in hand: like a bash, whoever the foot reaches is
        /// staggered and a raised guard is broken instead of hurt. Works from idle and out of a block.
        /// </summary>
        public bool TryStartKick()
        {
            if (!CanKick || (_stamina != null && !_stamina.TrySpendIfAffordable(kickStaminaCost)))
            {
                return false;
            }

            CurrentAttack = AttackKind.Kick;
            _windupTime = kickWindupTime;
            _riposteUntil = float.NegativeInfinity;
            EnterPhase(Phase.Windup);
            _hitThisSwing.Clear();
            KickStarted?.Invoke();
            return true;
        }

        /// <summary>Where the left hand holds a two-handed weapon (world), for the body's arms.</summary>
        public bool TryGetSupportGrip(out Vector3 world)
        {
            world = default;
            if (weapon == null || weaponRig == null || !weapon.IsTwoHanded || weapon.SupportGrip <= 0f)
            {
                return false;
            }

            world = weaponRig.TransformPoint(0f, 0f, weapon.SupportGrip);
            return true;
        }

        /// <summary>What the left hand holds (world): the shield's grip or a two-handed weapon's support grip.</summary>
        public bool TryGetLeftHandTarget(out Vector3 world)
        {
            if (ShieldActive && shieldRig != null)
            {
                world = shieldRig.position;
                return true;
            }

            return TryGetSupportGrip(out world);
        }

        private void SetWeapon(WeaponDefinition next)
        {
            weapon = next;
            SpawnModel();
            UpdateShieldVisibility();
            WeaponChanged?.Invoke(next);
        }

        private void SpawnShieldModel()
        {
            if (_shieldModel != null)
            {
                Destroy(_shieldModel);
                _shieldModel = null;
            }

            if (shield == null || shield.ModelPrefab == null || viewAnchor == null)
            {
                return;
            }

            if (shieldRig == null)
            {
                shieldRig = new GameObject("ShieldRig").transform;
                shieldRig.SetParent(viewAnchor, false);
            }

            _shieldModel = Instantiate(shield.ModelPrefab, shieldRig, false);
            _shieldModel.name = shield.ModelPrefab.name;
            foreach (ShieldFace face in _shieldModel.GetComponentsInChildren<ShieldFace>(true))
            {
                face.Owner = this;
            }

            _shieldPose = shield.RestPose;
            ApplyShieldPose();
            UpdateShieldVisibility();
        }

        /// <summary>A two-handed weapon needs both hands: the shield is put away meanwhile.</summary>
        private void UpdateShieldVisibility()
        {
            if (_shieldModel != null)
            {
                _shieldModel.SetActive(ShieldActive);
            }
        }

        /// <summary>Puts the weapon's model under the rig, replacing the one spawned before.</summary>
        private void SpawnModel()
        {
            if (weapon == null || weapon.ModelPrefab == null || weaponRig == null)
            {
                return;
            }

            if (_model != null)
            {
                Destroy(_model);
            }

            _model = Instantiate(weapon.ModelPrefab, weaponRig, false);
            _model.name = weapon.ModelPrefab.name;
            _model.transform.SetLocalPositionAndRotation(weapon.ModelOffset, Quaternion.identity);
        }

        // ------------------------------------------------------------------ commands

        public bool TryStartAttack(SwingDirection direction)
        {
            if (!CanAttack)
            {
                return false;
            }

            CurrentDirection = direction;
            CurrentAttack = AttackKind.Swing;
            _windupTime = weapon.WindupTime * (CanRiposte ? riposteWindupScale : 1f);
            _riposteUntil = float.NegativeInfinity;
            EnterPhase(Phase.Windup);
            _hitThisSwing.Clear();
            SwingStarted?.Invoke(direction);
            return true;
        }

        /// <summary>
        /// Draws the weapon back, then drives the point out to where the fighter looks. Reaches
        /// further than a swing; blocked, parried and clashed by the same rules.
        /// </summary>
        public bool TryStartThrust()
        {
            if (!CanAttack || !weapon.CanThrust)
            {
                return false;
            }

            CurrentAttack = AttackKind.Thrust;
            _windupTime = weapon.ThrustWindupTime * (CanRiposte ? riposteWindupScale : 1f);
            _riposteUntil = float.NegativeInfinity;
            EnterPhase(Phase.Windup);
            _hitThisSwing.Clear();
            ThrustStarted?.Invoke();
            return true;
        }

        /// <summary>
        /// Raises the weapon to block. Works from Idle and Recovery; from a windup it is a feint and
        /// costs stamina. The first <see cref="ParryWindow"/> seconds of a block are a parry.
        /// </summary>
        public bool TryStartBlock()
        {
            if (!IsReady || Time.time < _blockReadyTime)
            {
                return false;
            }

            switch (CurrentPhase)
            {
                case Phase.Idle:
                case Phase.Recovery:
                    break;
                case Phase.Windup:
                    if (_stamina != null && !_stamina.TrySpendIfAffordable(feintStaminaCost))
                    {
                        return false;
                    }

                    break;
                default:
                    return false;
            }

            EnterPhase(Phase.Block);
            _blockStartTime = Time.time;
            return true;
        }

        public void EndBlock()
        {
            if (CurrentPhase != Phase.Block)
            {
                return;
            }

            EnterPhase(Phase.Idle);
            _blockReadyTime = Time.time + blockCooldown;
        }

        /// <summary>Interrupts whatever the fighter is doing; it can do nothing until the stun ends.</summary>
        public void Stun(float seconds)
        {
            if (IsDead)
            {
                return;
            }

            EnterPhase(Phase.Stunned);
            _phaseDuration = Mathf.Max(0.01f, seconds);
        }

        // ------------------------------------------------------------------ defense

        /// <summary>
        /// Called by an attacker whose blade reached this fighter. Decides whether the blow is
        /// stopped and applies the defender's side of it (stamina, guard-break stun, riposte).
        /// </summary>
        /// <param name="bladeContact">The attacker's blade touched this fighter's blocking blade:
        /// that blocks whatever the angle.</param>
        public DefenseResult ResolveIncoming(MeleeCombatant attacker, bool bladeContact)
        {
            if (CurrentPhase != Phase.Block || attacker == null)
            {
                return DefenseResult.None;
            }

            if (!bladeContact && !IsInBlockCone(attacker.viewAnchor.position))
            {
                return DefenseResult.None;
            }

            if (ShieldActive)
            {
                return ShieldAbsorb(attacker); // a shield soaks the blow but cannot parry
            }

            if (Time.time - _blockStartTime <= CurrentParryWindow)
            {
                _riposteUntil = Time.time + riposteWindow;
                return DefenseResult.Parried;
            }

            float cost = blockStaminaCost * (attacker.weapon != null ? attacker.weapon.BlockStaminaScale : 1f)
                * (weapon != null ? weapon.DefendStaminaScale : 1f);
            if (_stamina == null || _stamina.TrySpend(cost))
            {
                return DefenseResult.Blocked;
            }

            Stun(guardBreakStun);
            return DefenseResult.GuardBroken;
        }

        public bool IsInBlockCone(Vector3 worldPoint)
        {
            Vector3 toPoint = worldPoint - viewAnchor.position;
            float halfAngle = ShieldActive ? shield.BlockHalfAngle : blockHalfAngle;
            return toPoint.sqrMagnitude < 1e-6f || Vector3.Angle(viewAnchor.forward, toPoint) <= halfAngle;
        }

        /// <summary>
        /// An attacker's blade reached this fighter's shield face. Raised or lowered, the shield
        /// stops it for its block stamina; without the stamina the guard breaks.
        /// </summary>
        public DefenseResult ResolveShieldContact(MeleeCombatant attacker)
        {
            return !ShieldActive || IsDead || attacker == null ? DefenseResult.None : ShieldAbsorb(attacker);
        }

        /// <summary>The shield takes a blow: its block cost, scaled by the attacking weapon (an axe bites deeper).</summary>
        private DefenseResult ShieldAbsorb(MeleeCombatant attacker)
        {
            float scale = attacker != null && attacker.weapon != null ? attacker.weapon.ShieldStaminaScale : 1f;
            if (_stamina == null || _stamina.TrySpend(shield.BlockStaminaCost * scale))
            {
                return DefenseResult.Blocked;
            }

            Stun(guardBreakStun);
            return DefenseResult.GuardBroken;
        }

        /// <summary>The blade as a world-space segment (base, tip) in its current pose.</summary>
        public void GetBladeSegment(out Vector3 bladeBase, out Vector3 bladeTip)
        {
            Vector3 along = _currentPose.rotation * Vector3.forward;
            bladeBase = viewAnchor.TransformPoint(_currentPose.position + along * weapon.BladeStart);
            bladeTip = viewAnchor.TransformPoint(_currentPose.position + along * weapon.BladeEnd);
        }

        private void OnDamaged(Health health, HitInfo hit)
        {
            if (CurrentPhase == Phase.Windup || CurrentPhase == Phase.Block)
            {
                Stun(flinchStun);
            }
        }

        private void OnDied(Health health, HitInfo hit)
        {
            EnterPhase(Phase.Idle);
        }

        // ------------------------------------------------------------------ phases and poses

        private void LateUpdate() => Tick(Time.deltaTime);

        private void Tick(float dt)
        {
            if (weapon == null || viewAnchor == null)
            {
                return;
            }

            _phaseTime += dt;
            Vector2 travel = CurrentDirection.ToVector();
            float settle = 1f - Mathf.Exp(-poseSharpness * dt);

            switch (CurrentPhase)
            {
                case Phase.Idle:
                    _currentPose = SwingMath.Blend(_currentPose, GuardPose(), settle);
                    break;

                case Phase.Block:
                    // With a shield the shield is raised and the weapon stays ready.
                    _currentPose = SwingMath.Blend(_currentPose, ShieldActive ? GuardPose() : BlockPose(), settle);
                    break;

                case Phase.Windup when IsShove:
                {
                    float t = _phaseTime / _windupTime;
                    _currentPose = SwingMath.Blend(_currentPose, GuardPose(), settle);
                    if (t >= 1f)
                    {
                        EnterPhase(Phase.Release);
                        _shieldFrom = _shieldPose;
                    }

                    break;
                }

                case Phase.Release when IsShove:
                {
                    bool bash = CurrentAttack == AttackKind.Bash;
                    float t = Mathf.Clamp01(_phaseTime / (bash ? shield.BashReleaseTime : kickReleaseTime));
                    _currentPose = SwingMath.Blend(_currentPose, GuardPose(), settle);
                    bool struck = bash
                        ? ShoveStrike(shieldRig.TransformPoint(Vector3.forward * 0.05f), shield.BashRadius, shield.BashDamage, SurfaceKind.Wood)
                        : ShoveStrike(KickPoint(t), kickRadius, kickDamage, SurfaceKind.Flesh);
                    if (struck || t >= 1f)
                    {
                        EnterPhase(Phase.Recovery);
                        _phaseDuration = RecoveryTime;
                    }

                    break;
                }

                case Phase.Windup when CurrentAttack == AttackKind.Thrust:
                {
                    float t = _phaseTime / _windupTime;
                    _currentPose = SwingMath.Blend(_blendFrom, ThrustPose(weapon.ThrustDrawBack), SwingMath.SmoothStep01(t));
                    if (t >= 1f)
                    {
                        EnterPhase(Phase.Release);
                        _previousExtension = weapon.ThrustDrawBack;
                    }

                    break;
                }

                case Phase.Release when CurrentAttack == AttackKind.Thrust:
                {
                    float t = Mathf.Clamp01(_phaseTime / weapon.ThrustReleaseTime);
                    float extension = Mathf.Lerp(weapon.ThrustDrawBack, weapon.ThrustExtension, SwingMath.SmoothStep01(t));
                    if (SweepThrust(_previousExtension, extension, dt, out float stoppedAt))
                    {
                        _currentPose = ThrustPose(stoppedAt);
                        _blendFrom = _currentPose;
                        break;
                    }

                    _previousExtension = extension;
                    _currentPose = ThrustPose(extension);
                    if (t >= 1f)
                    {
                        EnterPhase(Phase.Recovery);
                        _phaseDuration = RecoveryTime;
                    }

                    break;
                }

                case Phase.Windup:
                {
                    float t = _phaseTime / _windupTime;
                    Pose windupPose = SwingMath.GripPose(travel, weapon.WindupAngle, shoulderPivot, SwingRadius);
                    _currentPose = SwingMath.Blend(_blendFrom, windupPose, SwingMath.SmoothStep01(t));
                    if (t >= 1f)
                    {
                        EnterPhase(Phase.Release);
                        _previousAngle = weapon.WindupAngle;
                    }

                    break;
                }

                case Phase.Release:
                {
                    float t = Mathf.Clamp01(_phaseTime / weapon.ReleaseTime);
                    float angle = Mathf.Lerp(weapon.WindupAngle, weapon.FollowThroughAngle, SwingMath.SmoothStep01(t));
                    if (Sweep(travel, _previousAngle, angle, dt, out float stoppedAt))
                    {
                        // The swing was stopped (blocked, parried, clashed, glanced): Bounce/Stun
                        // already changed the phase; leave the blade where it struck.
                        _currentPose = SwingMath.GripPose(travel, stoppedAt, shoulderPivot, SwingRadius);
                        _blendFrom = _currentPose;
                        break;
                    }

                    _previousAngle = angle;
                    _currentPose = SwingMath.GripPose(travel, angle, shoulderPivot, SwingRadius);
                    if (t >= 1f)
                    {
                        EnterPhase(Phase.Recovery);
                        _phaseDuration = weapon.RecoveryTime;
                    }

                    break;
                }

                case Phase.Recovery:
                {
                    float t = _phaseTime / _phaseDuration;
                    _currentPose = SwingMath.Blend(_blendFrom, GuardPose(), SwingMath.SmoothStep01(t));
                    if (t >= 1f)
                    {
                        EnterPhase(Phase.Idle);
                    }

                    break;
                }

                case Phase.ChangingWeapon:
                {
                    float t = _phaseTime / _phaseDuration;
                    _currentPose = SwingMath.Blend(_blendFrom, GuardPose(), SwingMath.SmoothStep01(t));
                    if (t >= 1f)
                    {
                        EnterPhase(Phase.Idle);
                    }

                    break;
                }

                case Phase.Stunned:
                {
                    _currentPose = SwingMath.Blend(_currentPose, StunPose(), settle);
                    if (_phaseTime >= _phaseDuration)
                    {
                        EnterPhase(Phase.Idle);
                    }

                    break;
                }
            }

            ApplyPose(_currentPose);
            TickShield(settle);
        }

        /// <summary>Poses the shield for the phase: lowered, raised to block, or driven out in a bash.</summary>
        private void TickShield(float settle)
        {
            if (!ShieldActive || shieldRig == null)
            {
                return;
            }

            bool bashing = CurrentAttack == AttackKind.Bash;
            if (bashing && CurrentPhase == Phase.Windup)
            {
                _shieldPose = SwingMath.Blend(_shieldPose, shield.BashWindupPose, 1f - Mathf.Exp(-30f * Time.deltaTime));
            }
            else if (bashing && CurrentPhase == Phase.Release)
            {
                float t = SwingMath.SmoothStep01(_phaseTime / shield.BashReleaseTime);
                _shieldPose = SwingMath.Blend(_shieldFrom, shield.BashExtendedPose, t);
            }
            else
            {
                _shieldPose = SwingMath.Blend(_shieldPose, CurrentPhase == Phase.Block ? shield.RaisedPose : shield.RestPose, settle);
            }

            ApplyShieldPose();
        }

        private void ApplyShieldPose()
        {
            if (shieldRig != null && !WeaponPoseSuspended)
            {
                shieldRig.SetLocalPositionAndRotation(_shieldPose.position, _shieldPose.rotation);
            }
        }

        /// <summary>Where the kicking foot is (world), t = 0..1 through the release.</summary>
        private Vector3 KickPoint(float t)
        {
            Vector3 forward = transform.forward;
            return transform.position + Vector3.up * kickHeight + forward * Mathf.Lerp(kickStart, kickReach, SwingMath.SmoothStep01(t));
        }

        /// <summary>
        /// A bash's or a kick's strike: the first fighter within the sphere is staggered; a raised
        /// guard facing the attacker is broken instead of hurting them.
        /// </summary>
        /// <returns>True once something was struck.</returns>
        private bool ShoveStrike(Vector3 face, float radius, float damage, SurfaceKind surface)
        {
            int count = Physics.OverlapSphereNonAlloc(face, radius, _overlaps, hitMask, QueryTriggerInteraction.Collide);
            for (int i = 0; i < count; i++)
            {
                Collider other = _overlaps[i];
                if (other.transform.IsChildOf(transform) || !other.TryGetComponent(out HitZone zone))
                {
                    continue;
                }

                Health owner = zone.Owner;
                if (owner == null || owner.IsDead || _hitThisSwing.Contains(owner))
                {
                    continue;
                }

                _hitThisSwing.Add(owner);
                Vector3 push = viewAnchor.forward;
                push.y = 0f;
                push = push.sqrMagnitude > 1e-6f ? push.normalized : transform.forward;
                Vector3 point = other.ClosestPoint(face);
                owner.TryGetComponent(out MeleeCombatant defender);
                bool guarded = defender != null && defender.CurrentPhase == Phase.Block && defender.IsInBlockCone(viewAnchor.position);
                var hit = new HitInfo(zone.Zone, guarded ? 0f : damage, false, point, push, 4f, gameObject, weapon,
                    CurrentAttack);
                if (guarded)
                {
                    defender.EndBlock();
                    Raise(new CombatContact(ContactType.GuardBroken, point, push, this, defender, surface));
                }
                else
                {
                    owner.ApplyHit(hit);
                    HitLanded?.Invoke(hit, zone);
                    AnyHitLanded?.Invoke(this, hit, zone);
                }

                if (owner.TryGetComponent(out HitReactions reactions))
                {
                    reactions.React(HitReactionTier.Stagger, hit);
                }
                else if (defender != null)
                {
                    defender.Stun(guardBreakStun);
                }

                return true;
            }

            return false;
        }

        private void EnterPhase(Phase phase)
        {
            CurrentPhase = phase;
            _phaseTime = 0f;
            _blendFrom = _currentPose;
        }

        /// <summary>The swing is stopped and the weapon recoils back to guard.</summary>
        private void Bounce()
        {
            if (CurrentPhase == Phase.Windup || CurrentPhase == Phase.Release)
            {
                EnterPhase(Phase.Recovery);
                _phaseDuration = RecoveryTime;
            }
        }

        private float RecoveryTime => CurrentAttack switch
        {
            AttackKind.Thrust => weapon.ThrustRecoveryTime,
            AttackKind.Bash => shield.BashRecoveryTime,
            AttackKind.Kick => kickRecoveryTime,
            _ => weapon.RecoveryTime,
        };

        /// <summary>The thrust line: from the thrust origin towards the crosshair <see cref="thrustAimDistance"/> ahead.</summary>
        private Vector3 ThrustDirection => (Vector3.forward * thrustAimDistance - thrustOrigin).normalized;

        private Pose ThrustPose(float extension)
        {
            Vector3 along = ThrustDirection;
            return new Pose(thrustOrigin + along * extension, Quaternion.LookRotation(along, Vector3.up));
        }

        private Pose GuardPose()
        {
            return weapon != null && weapon.OverrideGuard
                ? new Pose(weapon.GuardGripPosition, Quaternion.LookRotation(weapon.GuardBladeDirection, Vector3.up))
                : new Pose(guardGripPosition, Quaternion.LookRotation(guardBladeDirection, Vector3.forward));
        }

        private Pose BlockPose() => new Pose(blockGripPosition, Quaternion.LookRotation(blockBladeDirection, Vector3.forward));

        private Pose StunPose() => new Pose(stunGripPosition, Quaternion.LookRotation(stunBladeDirection, Vector3.forward));

        private void ApplyPose(Pose pose)
        {
            if (weaponRig != null && !WeaponPoseSuspended)
            {
                weaponRig.SetLocalPositionAndRotation(pose.position, pose.rotation);
            }
        }

        // ------------------------------------------------------------------ hit detection

        /// <returns>True when something stopped the swing; stoppedAt is the angle where it did.</returns>
        private bool Sweep(Vector2 travel, float fromAngle, float toAngle, float dt, out float stoppedAt)
        {
            stoppedAt = toAngle;
            float delta = toAngle - fromAngle;
            if (Mathf.Approximately(delta, 0f) || dt <= 0f)
            {
                return false;
            }

            float angularSpeed = Mathf.Abs(delta) * Mathf.Deg2Rad / dt;
            int steps = Mathf.Max(1, Mathf.CeilToInt(Mathf.Abs(delta) / maxSweepStepDegrees));

            for (int step = 1; step <= steps; step++)
            {
                float angle = Mathf.Lerp(fromAngle, toAngle, step / (float)steps);
                if (CheckBladeAt(travel, angle, angularSpeed))
                {
                    stoppedAt = angle;
                    return true;
                }
            }

            return false;
        }

        /// <returns>True when something stopped the thrust; stoppedAt is the grip extension where it did.</returns>
        private bool SweepThrust(float fromExtension, float toExtension, float dt, out float stoppedAt)
        {
            stoppedAt = toExtension;
            float delta = toExtension - fromExtension;
            if (Mathf.Approximately(delta, 0f) || dt <= 0f)
            {
                return false;
            }

            float speed = Mathf.Abs(delta) / dt;
            int steps = Mathf.Max(1, Mathf.CeilToInt(Mathf.Abs(delta) / maxThrustStep));
            Vector3 along = ThrustDirection;
            Vector3 travelWorld = viewAnchor.TransformDirection(along).normalized;
            for (int step = 1; step <= steps; step++)
            {
                float extension = Mathf.Lerp(fromExtension, toExtension, step / (float)steps);
                float startRadius = extension + weapon.BladeStart;
                float endRadius = extension + weapon.BladeEnd;
                Vector3 baseWorld = viewAnchor.TransformPoint(thrustOrigin + along * startRadius);
                Vector3 tipWorld = viewAnchor.TransformPoint(thrustOrigin + along * endRadius);
                if (CheckBlades(baseWorld, tipWorld, travelWorld)
                    || CheckBodiesAndEnvironment(baseWorld, tipWorld, startRadius, endRadius, travelWorld, 0f, speed))
                {
                    stoppedAt = extension;
                    return true;
                }
            }

            return false;
        }

        private bool CheckBladeAt(Vector2 travel, float angle, float angularSpeed)
        {
            Vector3 blade = SwingMath.BladeDirection(travel, angle);
            float startRadius = SwingRadius + weapon.BladeStart;
            float endRadius = SwingRadius + weapon.BladeEnd;
            Vector3 baseWorld = viewAnchor.TransformPoint(shoulderPivot + blade * startRadius);
            Vector3 tipWorld = viewAnchor.TransformPoint(shoulderPivot + blade * endRadius);
            Vector3 travelWorld = viewAnchor.TransformDirection(SwingMath.EdgeDirection(travel, angle)).normalized;

            return CheckBlades(baseWorld, tipWorld, travelWorld)
                   || CheckBodiesAndEnvironment(baseWorld, tipWorld, startRadius, endRadius, travelWorld, angularSpeed, 0f);
        }

        private bool CheckBlades(Vector3 baseWorld, Vector3 tipWorld, Vector3 travelWorld)
        {
            for (int i = 0; i < Active.Count; i++)
            {
                MeleeCombatant other = Active[i];
                if (other == this || !other.IsReady || (other._health != null && _hitThisSwing.Contains(other._health)))
                {
                    continue;
                }

                bool swinging = other.CurrentPhase == Phase.Release && !other.IsShove;
                bool blocking = other.CurrentPhase == Phase.Block && !other.ShieldActive;
                if (!swinging && !blocking)
                {
                    continue;
                }

                other.GetBladeSegment(out Vector3 otherBase, out Vector3 otherTip);
                float reach = weapon.BladeRadius + other.weapon.BladeRadius;
                float distanceSq = SwingMath.SegmentSegmentClosest(baseWorld, tipWorld, otherBase, otherTip,
                    out Vector3 mine, out Vector3 theirs);
                if (distanceSq > reach * reach)
                {
                    continue;
                }

                Vector3 point = (mine + theirs) * 0.5f;
                if (swinging)
                {
                    Bounce();
                    other.Bounce();
                    Raise(new CombatContact(ContactType.Clash, point, travelWorld, this, other, SurfaceKind.Metal));
                    return true;
                }

                ApplyDefense(other, other.ResolveIncoming(this, bladeContact: true), point, travelWorld);
                return true;
            }

            return false;
        }

        private bool CheckBodiesAndEnvironment(Vector3 baseWorld, Vector3 tipWorld, float startRadius, float endRadius,
            Vector3 travelWorld, float angularSpeed, float linearSpeed)
        {
            int count = Physics.OverlapCapsuleNonAlloc(baseWorld, tipWorld, weapon.BladeRadius, _overlaps, hitMask,
                QueryTriggerInteraction.Collide);
            if (count == 0)
            {
                return false;
            }

            _candidates.Clear();
            _shieldContacts.Clear();
            Collider environment = null;
            float environmentDistance = float.PositiveInfinity;
            Vector3 environmentPoint = default;

            for (int i = 0; i < count; i++)
            {
                Collider other = _overlaps[i];
                if (other.transform.IsChildOf(transform))
                {
                    continue;
                }

                if (other.TryGetComponent(out ShieldFace face))
                {
                    MeleeCombatant bearer = face.Owner;
                    if (bearer != null && bearer != this && bearer._health != null && !_hitThisSwing.Contains(bearer._health)
                        && bearer.ShieldActive)
                    {
                        _shieldContacts[bearer._health] = (bearer, other.ClosestPoint(Vector3.Lerp(baseWorld, tipWorld, 0.5f)));
                    }

                    continue;
                }

                if (!other.TryGetComponent(out HitZone zone))
                {
                    if (IsEnvironment(other))
                    {
                        ClosestContact(other, baseWorld, tipWorld, startRadius, endRadius, out Vector3 envPoint,
                            out float envDistance, out _, out _);
                        if (envDistance < environmentDistance)
                        {
                            environment = other;
                            environmentDistance = envDistance;
                            environmentPoint = envPoint;
                        }
                    }

                    continue;
                }

                Health owner = zone.Owner;
                if (owner == null || owner.IsDead || _hitThisSwing.Contains(owner))
                {
                    continue;
                }

                ClosestContact(other, baseWorld, tipWorld, startRadius, endRadius, out Vector3 point, out float distance,
                    out float radius, out float along);
                if (!_candidates.TryGetValue(owner, out Candidate best) || distance < best.Distance)
                {
                    _candidates[owner] = new Candidate(zone, point, distance, radius, along);
                }
            }

            // A shield in the way stops the blade before it reaches the body behind it.
            foreach (KeyValuePair<Health, (MeleeCombatant owner, Vector3 point)> pair in _shieldContacts)
            {
                DefenseResult result = pair.Value.owner.ResolveShieldContact(this);
                if (result != DefenseResult.None)
                {
                    ApplyDefense(pair.Value.owner, result, pair.Value.point, travelWorld, SurfaceKind.Wood);
                    return true;
                }
            }

            foreach (KeyValuePair<Health, Candidate> pair in _candidates)
            {
                Health owner = pair.Key;
                Candidate candidate = pair.Value;
                if (owner.TryGetComponent(out MeleeCombatant defender))
                {
                    DefenseResult result = defender.ResolveIncoming(this, bladeContact: false);
                    if (result != DefenseResult.None)
                    {
                        ApplyDefense(defender, result, candidate.Point, travelWorld,
                            defender.ShieldActive ? SurfaceKind.Wood : SurfaceKind.Metal);
                        return true;
                    }
                }

                Land(owner, candidate, travelWorld, angularSpeed * candidate.RadiusFromPivot + linearSpeed);
            }

            if (environment != null)
            {
                Bounce();
                Raise(new CombatContact(ContactType.Environment, environmentPoint, travelWorld, this, null,
                    Surface.Of(environment)));
                return true;
            }

            return false;
        }

        /// <summary>Solid scenery: not a trigger, not part of any character, not a character controller.</summary>
        private static bool IsEnvironment(Collider other)
        {
            return !other.isTrigger && !(other is CharacterController) && other.GetComponentInParent<Health>() == null;
        }

        private void ApplyDefense(MeleeCombatant defender, DefenseResult result, Vector3 point, Vector3 travelWorld,
            SurfaceKind surface = SurfaceKind.Metal)
        {
            ContactType type;
            switch (result)
            {
                case DefenseResult.Parried:
                    Stun(defender.parryStun);
                    type = ContactType.Parried;
                    break;
                case DefenseResult.GuardBroken:
                    Bounce();
                    type = ContactType.GuardBroken;
                    break;
                case DefenseResult.Blocked when defender.ShieldActive && weapon.HooksShield && !defender.IsDead:
                    // The axe's beard catches the rim and drags the shield aside: a brief opening.
                    Bounce();
                    defender.Stun(weapon.HookStun);
                    type = ContactType.GuardBroken;
                    ShieldHooked?.Invoke(this, defender);
                    break;
                case DefenseResult.Blocked:
                    Bounce();
                    type = ContactType.Blocked;
                    break;
                default:
                    // Blade touched a raised weapon that could not block (dead or not blocking): glance off.
                    Bounce();
                    type = ContactType.Blocked;
                    break;
            }

            if (defender._health != null)
            {
                _hitThisSwing.Add(defender._health);
            }

            Raise(new CombatContact(type, point, travelWorld, this, defender, surface));
        }

        private static void Raise(in CombatContact contact) => AnyContact?.Invoke(contact);

        /// <summary>
        /// Samples the blade from base to tip and keeps the point nearest the collider; the first
        /// (nearest the grip) wins ties, so a blade buried in a body counts where it entered first.
        /// </summary>
        private void ClosestContact(Collider other, Vector3 baseWorld, Vector3 tipWorld, float startRadius,
            float endRadius, out Vector3 point, out float distance, out float radiusFromPivot, out float alongBlade)
        {
            point = tipWorld;
            distance = float.PositiveInfinity;
            radiusFromPivot = endRadius;
            alongBlade = weapon.BladeEnd;
            int samples = Mathf.Max(MinContactSamples, Mathf.CeilToInt((endRadius - startRadius) / ContactSampleSpacing) + 1);
            for (int s = 0; s < samples; s++)
            {
                float u = s / (float)(samples - 1);
                Vector3 onBlade = Vector3.Lerp(baseWorld, tipWorld, u);
                Vector3 onTarget = other.ClosestPoint(onBlade);
                float d = (onTarget - onBlade).sqrMagnitude;
                if (d < distance)
                {
                    distance = d;
                    point = onTarget;
                    radiusFromPivot = Mathf.Lerp(startRadius, endRadius, u);
                    alongBlade = Mathf.Lerp(weapon.BladeStart, weapon.BladeEnd, u);
                }
            }
        }

        private void Land(Health owner, Candidate candidate, Vector3 travelWorld, float contactSpeed)
        {
            BodyZone zone = candidate.Zone.Zone;
            bool thrust = CurrentAttack == AttackKind.Thrust;
            float speedFactor = thrust ? weapon.ThrustSpeedFactor(contactSpeed) : weapon.SpeedFactor(contactSpeed);
            float baseDamage = thrust ? weapon.ThrustDamage : weapon.CutDamage;
            bool shaft = candidate.AlongBlade < weapon.EdgeStart;
            // A head hit kills, unless it is the haft or a weapon that cannot kill outright (fists).
            bool lethal = !shaft && weapon.HeadHitKills && DamageRules.IsLethal(zone);
            float damage = lethal
                ? DamageRules.Damage(zone, baseDamage, speedFactor)
                : baseDamage * (shaft ? weapon.ShaftDamageScale : 1f) * DamageRules.Multiplier(zone) * speedFactor;
            var hit = new HitInfo(zone, damage, lethal, candidate.Point, travelWorld,
                contactSpeed, gameObject, weapon, CurrentAttack, shaft);

            _hitThisSwing.Add(owner);
            owner.ApplyHit(hit);
            HitLanded?.Invoke(hit, candidate.Zone);
            AnyHitLanded?.Invoke(this, hit, candidate.Zone);
        }

        private void OnDrawGizmosSelected()
        {
            if (weapon == null || viewAnchor == null)
            {
                return;
            }

            GetBladeSegment(out Vector3 a, out Vector3 b);
            Gizmos.color = CurrentPhase == Phase.Release ? Color.red : CurrentPhase == Phase.Block ? Color.cyan : Color.gray;
            Gizmos.DrawLine(a, b);
        }
    }
}
