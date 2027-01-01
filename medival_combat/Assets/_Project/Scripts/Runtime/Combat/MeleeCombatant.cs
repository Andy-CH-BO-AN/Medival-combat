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
    /// A bow is drawn, held and loosed instead (see MeleeCombatant.Bow.cs).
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
    public sealed partial class MeleeCombatant : MonoBehaviour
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
            CrushedThrough,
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
        [Tooltip("With a body (see KickFoot): the foot strikes whoever it passes within this radius of.")]
        [SerializeField, Min(0.02f)] private float kickFootRadius = 0.12f;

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
        [Tooltip("A swing keeps the weapon this far above the ground (m): its wind-up or follow-through stops short instead.")]
        [SerializeField, Min(0f)] private float groundClearance = 0.08f;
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
        [Tooltip("Share of damage that passes through when a heavy swing or spear thrust crushes a one-handed held block.")]
        [SerializeField, Range(0f, 1f)] private float crushThroughDamageScale = 0.5f;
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
        [Tooltip("How far back a visible body draws a two-handed spear for a cut from its right or from below (degrees): by then the right hand, at the butt, has crossed to the left or come up to the face.")]
        [SerializeField, Range(0f, 120f)] private float spearWindup = 40f;
        [Tooltip("The same at the end of a cut to its right: how far round the follow-through goes (degrees).")]
        [SerializeField, Range(0f, 120f)] private float spearFollowThrough = 50f;
        [Tooltip("How much lower and further out (m) a visible body turns a two-handed spear in a rising cut: at shoulder height its right hand would be at its neck.")]
        [SerializeField] private Vector3 risingCutPivot = new Vector3(0f, -0.15f, 0.05f);
        [Tooltip("How far in front (m) a weapon swung with the whole body comes round on its way back to the guard.")]
        [SerializeField, Min(0f)] private float bodySwingClearance = 0.12f;
        [Tooltip("Largest thrust advance between two overlap checks (metres).")]
        [SerializeField, Range(0.01f, 0.2f)] private float maxThrustStep = 0.04f;

        private const int OverlapBufferSize = 32;
        private const int MinContactSamples = 6;
        private const float ContactSampleSpacing = 0.1f;

        private static readonly List<MeleeCombatant> Active = new List<MeleeCombatant>();

        /// <summary>Every fighter that is switched on, the dead too.</summary>
        public static IReadOnlyList<MeleeCombatant> All => Active;

        private readonly Collider[] _overlaps = new Collider[OverlapBufferSize];
        private readonly HashSet<Health> _hitThisSwing = new HashSet<Health>();
        private readonly HashSet<Health> _crushedThisSwing = new HashSet<Health>();
        private readonly Dictionary<Health, Candidate> _candidates = new Dictionary<Health, Candidate>();

        private Health _health;
        private Stamina _stamina;
        private float _phaseTime;
        private float _phaseDuration;
        private float _previousAngle;
        private float _swingWindup = -100f;
        private float _swingFollow = 70f;
        private float _weaponButt;
        private float _weaponTip = 1f;
        private Vector3 _previousFoot;
        private float _previousExtension;
        private float _windupTime;
        private float _blockStartTime = float.NegativeInfinity;
        private float _blockReadyTime = float.NegativeInfinity;
        private float _riposteUntil = float.NegativeInfinity;
        private Pose _blendFrom;
        private Pose _currentPose;
        private Pose _heldPose;       // the weapon as last shown (view space)
        private Pose _bodySwingPose;  // where the body's clip last held it (view space)
        private bool _bodyEdgeFlipped;
        private bool _nextPunchLeft = true;
        private GameObject _model;
        private GameObject _shieldModel;
        private float _shieldWear;    // shield damage taken so far
        private Pose _shieldPose;
        private Pose _shieldFrom;
        private readonly Dictionary<Health, (MeleeCombatant owner, Vector3 point)> _shieldContacts =
            new Dictionary<Health, (MeleeCombatant, Vector3)>();

        public WeaponDefinition Weapon => weapon;
        /// <summary>The shield carried, whether or not it is in use (a two-handed weapon puts it away).</summary>
        public ShieldDefinition Shield => shield;
        public Transform ShieldRig => shieldRig;
        /// <summary>A shield is in the left hand: carried, not broken, and the weapon is one-handed.</summary>
        public bool ShieldActive => shield != null && !ShieldBroken && weapon != null && !weapon.IsTwoHanded;
        /// <summary>What a blow meets on his shield.</summary>
        public SurfaceKind ShieldSurface => shield != null ? shield.MadeOf : SurfaceKind.Wood;
        /// <summary>The shield he carried has been broken: until <see cref="MendShield"/> he is like one who never had any.</summary>
        public bool ShieldBroken => shield != null && _shieldWear >= shield.Durability;
        /// <summary>How much of his shield is left: 1 whole, 0 broken (or none).</summary>
        public float ShieldLeft => shield != null ? Mathf.Clamp01(1f - _shieldWear / shield.Durability) : 0f;
        /// <summary>From the saddle there is no bash, nor a kick.</summary>
        public bool CanBash => ShieldActive && CanAttack && Ride == null && ShieldHold == ShieldHold.AtHisSide;
        public bool CanKick => CanAttack && Ride == null;
        /// <summary>Rough horizontal reach of a kick from the feet (metres).</summary>
        /// <summary>
        /// Rough horizontal reach of a kick from the feet (metres), for brains judging distance:
        /// with a body, how far its own foot gets (<see cref="KickFootReach"/>), since that is what strikes.
        /// </summary>
        public float ApproximateKickReach => (KickFoot != null && KickFootReach > 0f ? KickFootReach + kickFootRadius : kickReach + kickRadius) + 0.2f;

        /// <summary>How far forward of the feet the body's kicking foot gets (metres); 0 when unknown.</summary>
        public float KickFootReach { get; set; }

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
                    AttackKind.Lance => 1f,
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

        /// <summary>How long the current recovery lasts (seconds); infinite outside one.</summary>
        public float RecoverySeconds => CurrentPhase == Phase.Recovery ? _phaseDuration : float.PositiveInfinity;

        /// <summary>A bash or a kick: a shove that breaks guards, swept by a sphere instead of the blade.</summary>
        private bool IsShove => CurrentAttack == AttackKind.Bash || CurrentAttack == AttackKind.Kick;
        public Transform ViewAnchor => viewAnchor;
        public Transform WeaponRig => weaponRig;
        /// <summary>
        /// While true the weapon rig is left alone (e.g. it went down with a ragdoll's hand) and
        /// the fighter cannot attack or block.
        /// </summary>
        public bool WeaponPoseSuspended { get; set; }
        /// <summary>The hands have let go (death): weapon and shield lie on the ground.</summary>
        public bool HandsOpen { get; set; }
        /// <summary>Whom he fights for (see <see cref="Sides"/>): his blows pass through his friends.</summary>
        public int Side { get; set; }
        /// <summary>What he wears, for whoever fights him; his body puts it on him.</summary>
        public ArmourSet Armour { get; set; }
        /// <summary>Times the damage of his blows by hand, and how well he masters a bow (<see cref="DrawEase"/>); his body sets it.</summary>
        public float Strength { get; set; } = 1f;
        /// <summary>His rank; his body sets it.</summary>
        public SoldierTier Tier { get; set; } = SoldierTier.Soldier;
        /// <summary>What he has learnt; never null.</summary>
        public Practice Practice { get; set; } = Practice.None;
        /// <summary>What he has eaten and drunk; never null.</summary>
        public Fare Fare { get; set; } = Fare.None;
        /// <summary>How much more breath his blow takes from whoever stops it.</summary>
        private float Press => Practice.Press(weapon);
        public Health Health => _health;
        public Stamina Stamina => _stamina;
        public Phase CurrentPhase { get; private set; } = Phase.Idle;
        public SwingDirection CurrentDirection { get; private set; } = SwingDirection.Left;
        /// <summary>Swing or thrust: what the current (or last) attack is.</summary>
        public AttackKind CurrentAttack { get; private set; } = AttackKind.Swing;
        /// <summary>True while a bare-handed punch is thrown with the left fist.</summary>
        public bool PunchingLeft { get; private set; }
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
        public float BlockStaminaCost => ShieldActive ? shield.BlockStaminaCost * Practice.ShieldCost : blockStaminaCost * Practice.ParryCost;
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

        /// <summary>
        /// A visible body's head, torso and legs, which its weapon and arms are kept out of (see
        /// <see cref="Combat.BodyClearance"/>); null for a first-person view.
        /// </summary>
        public BodyClearance BodyClearance { get; set; }

        /// <summary>A visible body holds weapons that have one in their body guard (a spear at the waist).</summary>
        public bool UsesBodyGuard { get; set; }

        /// <summary>
        /// Moves the guard of a held weapon (view space, metres): a first-person view carries it a
        /// little further out, so the hands on it are seen. Bare fists and bows keep their own.
        /// </summary>
        public Vector3 GuardOffset { get; set; }

        /// <summary>
        /// Where a visible body holds the shield (view space) instead of the shield's own first-person
        /// poses; null to use those.
        /// </summary>
        public ShieldStance ShieldStanceOverride { get; set; }

        /// <summary>
        /// How the weapon, and the shield, is carried between blows: leaning to the next cut, sinking with
        /// weariness, knocked aside. For where the fighter has it, where it is seen (both view space). A blade
        /// strikes from where the fighter has it. Null: just there.
        /// </summary>
        public Func<Pose, Pose> CarryWeapon { get; set; }
        public Func<Pose, Pose> CarryShield { get; set; }

        /// <summary>
        /// For a visible body: where it holds the shield so that it stays out of itself as it is posed
        /// this frame, for where the fighter would have it (both view space). What is seen is what
        /// stops a blade. Null: where the fighter has it.
        /// </summary>
        public Func<Pose, Pose> HoldShield { get; set; }

        /// <summary>
        /// Where the kicking foot is (world), for a fighter with legs: the kick strikes what the foot
        /// actually passes through. Null: a point swept forward from the feet.
        /// </summary>
        public Func<Vector3> KickFoot { get; set; }

        /// <summary>
        /// For a body that swings some weapons with a clip of its whole body (see
        /// <see cref="WeaponDefinition.SwingsWithWholeBody"/>): where the clip's hands hold the weapon
        /// this frame (world). The weapon then goes, and strikes, where the body carries it.
        /// Null: every swing follows the drawn arc.
        /// </summary>
        public Func<Pose> BodySwing { get; set; }

        /// <summary>
        /// How far that clip has carried the body's shoulders from where they are in its stance
        /// (world): it lunges and bows without the fighter itself moving. The guard the weapon
        /// comes from and goes back to moves with them.
        /// </summary>
        public Vector3 BodySwingShift { get; set; }

        /// <summary>How far the weapon (and the body) is in that clip (0..1): in through the windup, out through the recovery.</summary>
        public float BodySwingWeight { get; private set; }

        /// <summary>The <see cref="AttackProgress"/> at which something stopped the swing now recovering; NaN when it went its full way.</summary>
        public float StoppedAt { get; private set; } = float.NaN;

        private bool IsBodySwing => BodySwing != null && weapon != null && IsAttacking
            && CurrentAttack == AttackKind.Swing && weapon.SwingsWithWholeBody(CurrentDirection);

        /// <summary>The weapon model's extent along the rig's +Z (butt, tip), metres from the grip.</summary>
        public Vector2 WeaponExtent => new Vector2(_weaponButt, _weaponTip);

        /// <summary>The weapon model under the rig (null before one is spawned).</summary>
        public GameObject WeaponModel => _model;
        /// <summary>The shield in his hand; null without one.</summary>
        public GameObject ShieldModel => _shieldModel;

        /// <summary>The wind-up and follow-through angles of the current (or last) swing.</summary>
        public Vector2 SwingAngles => new Vector2(_swingWindup, _swingFollow);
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
            ? ShieldBashExtendedPose.position.z + shield.BashRadius + 0.2f
            : 0f;

        private bool IsReady => weapon != null && viewAnchor != null && !IsDead && !WeaponPoseSuspended && OnLadder == null && AtWork == null && InHand >= 1f;

        /// <summary>Raised on the attacker for every landed hit, after the target's Health was updated.</summary>
        public event Action<HitInfo, HitZone> HitLanded;
        public event Action<SwingDirection> SwingStarted;
        public event Action ThrustStarted;
        public event Action BashStarted;
        public event Action KickStarted;
        /// <summary>An axe hooked a shield aside (attacker, shield bearer).</summary>
        public static event Action<MeleeCombatant, MeleeCombatant> ShieldHooked;
        /// <summary>A blow wore a shield: its bearer, and how much of it was left before and is left now (0: it broke).</summary>
        public static event Action<MeleeCombatant, float, float> ShieldWorn;
        /// <summary>A different weapon (or grip) was equipped.</summary>
        public event Action<WeaponDefinition> WeaponChanged;

        /// <summary>A blow of his was blocked, parried or turned aside, broke a guard or struck a wall: what <see cref="AnyContact"/> tells everybody, for those who mind only him.</summary>
        public event Action<CombatContact> BlowMet;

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

        private void Start()
        {
            HearLandings(true); // built from code, he may have been given his legs after his arms
            WearQuiver();
        }

        private void OnEnable()
        {
            Active.Add(this);
            if (_health != null)
            {
                _health.Damaged += OnDamaged;
                _health.Died += OnDied;
                _health.Revived += OnRevived;
            }

            HearLandings(true);
        }

        private void OnDisable()
        {
            Active.Remove(this);
            if (_health != null)
            {
                _health.Damaged -= OnDamaged;
                _health.Died -= OnDied;
                _health.Revived -= OnRevived;
            }

            HearLandings(false);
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
            _shieldWear = 0f;
            PunchingLeft = false;
            _nextPunchLeft = true;
            SpawnShieldModel();
            if (weapon != null && GripForShield(weapon) != weapon)
            {
                SetWeapon(GripForShield(weapon));
                _currentPose = GuardPose();
                ApplyPose(_currentPose);
            }

            return true;
        }

        /// <summary>His shield is whole again, for the next fight. A spear that he took in both hands without it goes back to one.</summary>
        public void MendShield()
        {
            bool wasBroken = ShieldBroken;
            _shieldWear = 0f;
            UpdateShieldVisibility();
            if (!wasBroken || weapon == null || GripForShield(weapon) == weapon)
            {
                return;
            }

            if (CurrentPhase == Phase.Idle)
            {
                SetWeapon(GripForShield(weapon));
            }
            else
            {
                BeginChange(GripForShield(weapon), weapon.GripSwitchTime);
            }
        }

        /// <summary>With a shield, a weapon that has a one-handed grip is held in one hand.</summary>
        public WeaponDefinition GripForShield(WeaponDefinition next)
        {
            return !AllowsWithShield(next) && next.AlternateGrip != null && AllowsWithShield(next.AlternateGrip)
                ? next.AlternateGrip
                : next;
        }

        /// <summary>A two-handed weapon needs the left hand: not while carrying a shield. A broken one leaves it free.</summary>
        public bool AllowsWithShield(WeaponDefinition next) => shield == null || ShieldBroken || next == null || !next.IsTwoHanded;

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

        private void BeginChange(WeaponDefinition next, float seconds, WeaponDefinition slung = null)
        {
            if (CurrentPhase == Phase.Block)
            {
                _blockReadyTime = Time.time + blockCooldown;
            }

            EnterPhase(Phase.ChangingWeapon);
            _phaseDuration = seconds;
            SetWeapon(next, slung);
        }

        /// <summary>
        /// Drives the shield forward: whoever it reaches is staggered, and a raised guard is broken
        /// instead of hurting them. Works from idle and out of a block; costs stamina.
        /// </summary>
        public bool TryStartBash()
        {
            if (!CanBash || (_stamina != null && !_stamina.TrySpendIfAffordable(shield.BashStaminaCost * Practice.BashCost)))
            {
                return false;
            }

            CurrentAttack = AttackKind.Bash;
            _windupTime = shield.BashWindupTime;
            _riposteUntil = float.NegativeInfinity;
            EnterPhase(Phase.Windup);
            _hitThisSwing.Clear();
            _crushedThisSwing.Clear();
            BashStarted?.Invoke();
            return true;
        }

        /// <summary>
        /// Kicks straight ahead with any weapon in hand: like a bash, whoever the foot reaches is
        /// staggered and a raised guard is broken instead of hurt. Works from idle and out of a block.
        /// </summary>
        public bool TryStartKick()
        {
            if (!CanKick || (_stamina != null && !_stamina.TrySpendIfAffordable(kickStaminaCost * Practice.KickCost)))
            {
                return false;
            }

            CurrentAttack = AttackKind.Kick;
            _windupTime = kickWindupTime;
            _riposteUntil = float.NegativeInfinity;
            EnterPhase(Phase.Windup);
            _hitThisSwing.Clear();
            _crushedThisSwing.Clear();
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

        /// <summary>What the left hand holds (world): the shield's grip, a bow, or a two-handed weapon's support grip.</summary>
        public bool TryGetLeftHandTarget(out Vector3 world)
        {
            if (ShieldActive && shieldRig != null)
            {
                world = shieldRig.position;
                return true;
            }

            if (HasBow && weaponRig != null)
            {
                world = weaponRig.position; // the bow itself is in the left hand
                return true;
            }

            return TryGetSupportGrip(out world);
        }

        /// <param name="slung">The bow he puts on his back for it; null: none.</param>
        private void SetWeapon(WeaponDefinition next, WeaponDefinition slung = null)
        {
            _slungBow = slung;
            weapon = next;
            TakeInHand();
            PunchingLeft = false;
            _nextPunchLeft = true;
            SpawnModel();
            WearQuiver();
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

            _shieldPose = ShieldRestPose;
            ApplyShieldPose();
            UpdateShieldVisibility();
        }

        /// <summary>A two-handed weapon needs both hands: the shield is put away meanwhile. A broken one is gone.</summary>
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
            _bow = _model.GetComponent<Bow>();
            _stringHand = Bow.NockAt(Bow.BraceHeight);
            MeasureModel();
        }

        /// <summary>How far the model reaches behind and ahead of the grip, along the rig's +Z.</summary>
        private void MeasureModel()
        {
            _weaponButt = 0f;
            _weaponTip = weapon != null ? weapon.BladeEnd : 1f;
            if (_model == null)
            {
                return;
            }

            foreach (MeshFilter filter in _model.GetComponentsInChildren<MeshFilter>(true))
            {
                if (filter.sharedMesh == null)
                {
                    continue;
                }

                Bounds b = filter.sharedMesh.bounds;
                for (int corner = 0; corner < 8; corner++)
                {
                    var local = new Vector3(
                        (corner & 1) == 0 ? b.min.x : b.max.x,
                        (corner & 2) == 0 ? b.min.y : b.max.y,
                        (corner & 4) == 0 ? b.min.z : b.max.z);
                    float z = weaponRig.InverseTransformPoint(filter.transform.TransformPoint(local)).z;
                    _weaponButt = Mathf.Min(_weaponButt, z);
                    _weaponTip = Mathf.Max(_weaponTip, z);
                }
            }
        }

        // ------------------------------------------------------------------ commands

        /// <summary>
        /// The swing this weapon makes when asked for <paramref name="direction"/>: an axe cannot cut
        /// from below, so a rising cut becomes the level cut on that side, or the overhead chop.
        /// </summary>
        public SwingDirection SwingFor(SwingDirection direction)
        {
            if (weapon == null || weapon.AllowsRisingSwings || !direction.IsRising())
            {
                return direction;
            }

            return direction switch
            {
                SwingDirection.UpLeft => SwingDirection.Left,
                SwingDirection.UpRight => SwingDirection.Right,
                _ => SwingDirection.Down,
            };
        }

        /// <summary>
        /// Swings the weapon. Bare fists do not swing: they punch straight (a thrust) whatever the
        /// direction.
        /// </summary>
        public bool TryStartAttack(SwingDirection direction)
        {
            if (!CanAttack)
            {
                return false;
            }

            if (HasBow)
            {
                return TryStartDraw();
            }

            if (!weapon.AllowsSwings)
            {
                // Fists punch and a one-handed spear stabs, whatever the direction asked.
                return TryStartThrust();
            }

            direction = SwingFor(direction);
            CurrentDirection = direction;
            PlanSaddleTurn();
            PlanSwing(direction.ToVector());
            CurrentAttack = AttackKind.Swing;
            _windupTime = weapon.WindupTime * (CanRiposte ? riposteWindupScale : 1f);
            _riposteUntil = float.NegativeInfinity;
            EnterPhase(Phase.Windup);
            _hitThisSwing.Clear();
            _crushedThisSwing.Clear();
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

            if (weapon.IsBareHanded)
            {
                PunchingLeft = !ShieldActive && _nextPunchLeft;
                _nextPunchLeft = !ShieldActive && !PunchingLeft;
                if (PunchingLeft)
                {
                    // Start from the left fist's guard instead of sweeping across from the right.
                    _currentPose = GuardPose();
                }
            }
            else
            {
                PunchingLeft = false;
            }

            CurrentAttack = AttackKind.Thrust;
            _windupTime = weapon.ThrustWindupTime * (CanRiposte ? riposteWindupScale : 1f);
            _riposteUntil = float.NegativeInfinity;
            EnterPhase(Phase.Windup);
            _hitThisSwing.Clear();
            _crushedThisSwing.Clear();
            ThrustStarted?.Invoke();
            return true;
        }

        /// <summary>
        /// Raises the weapon to block. Works from Idle and Recovery; from a windup it is a feint and
        /// costs stamina. The first <see cref="ParryWindow"/> seconds of a block are a parry. A bow
        /// cannot block, nor can a shield that is held up (<see cref="ShieldHold"/>).
        /// </summary>
        public bool TryStartBlock()
        {
            if (!IsReady || HasBow || Time.time < _blockReadyTime || ShieldHold != ShieldHold.AtHisSide)
            {
                return false;
            }

            switch (CurrentPhase)
            {
                case Phase.Idle:
                case Phase.Recovery:
                    break;
                case Phase.Windup:
                    if (_stamina != null && !_stamina.TrySpendIfAffordable(feintStaminaCost * Practice.FeintCost))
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

            DropShield();
            EnterPhase(Phase.Stunned);
            _phaseDuration = Mathf.Max(0.01f, seconds);
        }

        // ------------------------------------------------------------------ defense

        /// <summary>
        /// True when this fighter's active defence can catch or parry the attacker's blow.
        /// Shields stop weapons and lances; bare fists only stop bare fists; a couched lance
        /// blows past any weapon held without a shield.
        /// </summary>
        public bool CanBlockWeapon(MeleeCombatant attacker)
        {
            if (attacker == null)
            {
                return false;
            }

            if (ShieldActive)
            {
                return true;
            }

            if (attacker.CurrentAttack == AttackKind.Lance)
            {
                return false;
            }

            if (weapon != null && weapon.IsBareHanded && attacker.weapon != null && !attacker.weapon.IsBareHanded)
            {
                return false;
            }

            return true;
        }

        /// <summary>
        /// True when holding a one-handed weapon block (past the parry window) will be crushed or
        /// pierced through by the attacker's heavy swing or spear thrust.
        /// </summary>
        public bool HeldBlockOverwhelmedBy(MeleeCombatant attacker)
        {
            if (attacker == null || attacker.weapon == null || ShieldActive
                || weapon == null || weapon.IsTwoHanded || weapon.IsBareHanded)
            {
                return false;
            }

            return (attacker.CurrentAttack == AttackKind.Swing && attacker.weapon.CrushesOneHandBlock)
                || (attacker.CurrentAttack == AttackKind.Thrust && attacker.weapon.PiercesOneHandBlock);
        }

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

            if (!CanBlockWeapon(attacker))
            {
                return DefenseResult.None;
            }

            if (!bladeContact && !IsInBlockCone(attacker.viewAnchor.position))
            {
                return DefenseResult.None;
            }

            if (ShieldActive)
            {
                return ShieldAbsorb(attacker.weapon, attacker); // a shield soaks the blow but cannot parry
            }

            if (Time.time - _blockStartTime <= CurrentParryWindow)
            {
                _riposteUntil = Time.time + riposteWindow;
                return DefenseResult.Parried;
            }

            float cost = blockStaminaCost * Practice.ParryCost * (attacker.weapon != null ? attacker.weapon.BlockStaminaScale : 1f)
                * (weapon != null ? weapon.DefendStaminaScale : 1f) * attacker.Press;
            if (HeldBlockOverwhelmedBy(attacker))
            {
                _stamina?.TrySpend(cost);
                Stun(guardBreakStun * Practice.GuardBreak);
                return DefenseResult.CrushedThrough;
            }

            if (_stamina == null || _stamina.TrySpend(cost))
            {
                return DefenseResult.Blocked;
            }

            Stun(guardBreakStun * Practice.GuardBreak);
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
            return !ShieldActive || IsDead || attacker == null ? DefenseResult.None : ShieldAbsorb(attacker.weapon, attacker);
        }

        /// <summary>
        /// The shield takes a blow: its block cost, scaled by the attacking weapon (an axe bites deeper), and
        /// some of its durability. The blow that breaks it is still stopped, but leaves him open.
        /// </summary>
        /// <param name="attacker">Null for an arrow.</param>
        private DefenseResult ShieldAbsorb(WeaponDefinition struckBy, MeleeCombatant attacker = null)
        {
            float scale = struckBy != null ? struckBy.ShieldStaminaScale : 1f, damage = struckBy != null ? struckBy.ShieldDamage : 0f;
            if (attacker != null && attacker.CurrentAttack == AttackKind.Lance)
            {
                float closing = attacker.LanceSpeedAt(this); // the mounts drive it, not his arm
                (scale, damage) = (ShieldRules.LanceStamina(closing), ShieldRules.LanceDamage(closing));
            }
            else if (attacker != null)
            {
                scale *= attacker.Press;
            }

            bool held = _stamina == null || _stamina.TrySpend(shield.BlockStaminaCost * Practice.ShieldCost * scale);
            WearShield(damage);
            if (held && !ShieldBroken)
            {
                return DefenseResult.Blocked;
            }

            Stun(guardBreakStun * Practice.GuardBreak);
            return DefenseResult.GuardBroken;
        }

        private void WearShield(float damage)
        {
            if (damage <= 0f)
            {
                return;
            }

            float before = ShieldLeft;
            _shieldWear += damage;
            UpdateShieldVisibility();
            ShieldWorn?.Invoke(this, before, ShieldLeft);
        }

        /// <summary>The blade as a world-space segment (base, tip) in its current pose.</summary>
        public void GetBladeSegment(out Vector3 bladeBase, out Vector3 bladeTip)
        {
            Pose pose = WithBodySwing(Shown(_currentPose));
            Vector3 along = pose.rotation * Vector3.forward;
            bladeBase = viewAnchor.TransformPoint(pose.position + along * weapon.BladeStart);
            bladeTip = viewAnchor.TransformPoint(pose.position + along * weapon.BladeEnd);
        }

        private void OnDamaged(Health health, HitInfo hit)
        {
            if (Practice.Unshaken && TryGetComponent(out HitReactions reactions) && reactions.IsLight(hit))
            {
                return;
            }

            if (CurrentPhase == Phase.Windup || CurrentPhase == Phase.Block)
            {
                Stun(flinchStun);
            }
        }

        private void OnDied(Health health, HitInfo hit)
        {
            _shieldHold = ShieldHold.AtHisSide;
            EnterPhase(Phase.Idle);
        }

        private void OnRevived(Health health) => MendShield();

        // ------------------------------------------------------------------ phases and poses

        /// <summary>His weapon stays as he holds it for now, as long as he does nothing with it.</summary>
        public bool Rests { get; set; }

        /// <summary>How often he moves on: everything of him goes by it.</summary>
        public Beat Beat { get; } = new Beat();

        /// <summary>Moving on seldom, he strikes and blocks in steps no longer than this (s).</summary>
        private const float FinestBeat = 0.05f;

        private float _rested;

        private void LateUpdate()
        {
            if (!Beat.IsOn)
            {
                return;
            }

            using FrameCosts.Span cost = FrameCosts.Of(FrameCosts.Part.Weapons);
            TickScabbard(Beat.DeltaTime);
            if (Rests && CurrentPhase == Phase.Idle)
            {
                _rested += Beat.DeltaTime;
                return;
            }

            // The time he rested counts for settling into his guard, not for a blow he has just begun.
            float dt = Beat.DeltaTime + (CurrentPhase == Phase.Idle ? _rested : 0f);
            _rested = 0f;
            if (Beat.Every <= 1 || CurrentPhase == Phase.Idle)
            {
                Tick(dt);
                return;
            }

            // In a fight every phase would last a whole beat longer than another's: he makes up for it step by step.
            int steps = Mathf.Max(1, Mathf.CeilToInt(dt / FinestBeat));
            for (int i = 0; i < steps; i++)
            {
                Tick(dt / steps, isLast: i == steps - 1);
            }
        }

        /// <summary>Whether his next step begins from where the weapon or the shield is held now, not only from how far the blow has come.</summary>
        private bool GoesOnFromHeld => IsBodySwing || IsShove || HasBow || CurrentAttack == AttackKind.Lance;

        /// <param name="isLast">False for a step nobody sees, with another to follow in the same frame.</param>
        private void Tick(float dt, bool isLast = true)
        {
            if (weapon == null || viewAnchor == null)
            {
                return;
            }

            _phaseTime += dt;
            TickSaddle(dt);
            TickBodySwing(dt);
            TickSway();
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

                case Phase.Windup when CurrentAttack == AttackKind.Shot:
                case Phase.Release when CurrentAttack == AttackKind.Shot:
                    TickShot(dt, settle);
                    break;

                case Phase.Windup when CurrentAttack == AttackKind.Lance:
                case Phase.Release when CurrentAttack == AttackKind.Lance:
                    TickLance(dt);
                    break;

                case Phase.Windup when IsShove:
                {
                    float t = _phaseTime / _windupTime;
                    _currentPose = SwingMath.Blend(_currentPose, GuardPose(), settle);
                    if (t >= 1f)
                    {
                        EnterPhase(Phase.Release);
                        _shieldFrom = _shieldPose;
                        _previousFoot = KickFoot != null ? KickFoot() : KickPoint(0f);
                    }

                    break;
                }

                case Phase.Release when IsShove:
                {
                    bool bash = CurrentAttack == AttackKind.Bash;
                    float t = Mathf.Clamp01(_phaseTime / (bash ? shield.BashReleaseTime : kickReleaseTime));
                    _currentPose = SwingMath.Blend(_currentPose, GuardPose(), settle);
                    bool struck;
                    if (bash)
                    {
                        Vector3 face = shieldRig.TransformPoint(Vector3.forward * 0.05f);
                        struck = ShoveStrike(face, face, shield.BashRadius, shield.BashDamage, ShieldSurface);
                    }
                    else if (KickFoot != null && Beat.Every <= 1) // his foot is posed once a beat, the kick is over by then
                    {
                        // Only where the foot really goes: from last frame's place to this one's.
                        Vector3 foot = KickFoot();
                        struck = ShoveStrike(_previousFoot, foot, kickFootRadius, kickDamage, SurfaceKind.Flesh);
                        _previousFoot = foot;
                    }
                    else
                    {
                        Vector3 point = KickPoint(t);
                        struck = ShoveStrike(point, point, kickRadius, kickDamage, SurfaceKind.Flesh);
                    }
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

                case Phase.Windup when IsBodySwing:
                {
                    // The body raises the weapon (see WithBodySwing); the guard is what it leaves.
                    _currentPose = SwingMath.Blend(_currentPose, GuardPose(), settle);
                    if (_phaseTime >= _windupTime)
                    {
                        EnterPhase(Phase.Release);
                    }

                    break;
                }

                case Phase.Release when IsBodySwing:
                {
                    _currentPose = SwingMath.Blend(_currentPose, GuardPose(), settle);
                    float t = Mathf.Clamp01(_phaseTime / weapon.ReleaseTime);
                    if (SweepHeld(_heldPose, WithBodySwing(Shown(_currentPose)), dt, out Pose stopped))
                    {
                        // Bounce/Stun already changed the phase; the body recoils from here.
                        _bodySwingPose = stopped;
                        break;
                    }

                    if (t >= 1f)
                    {
                        EnterPhase(Phase.Recovery);
                        _phaseDuration = weapon.RecoveryTime;
                    }

                    break;
                }

                case Phase.Windup:
                {
                    float t = _phaseTime / _windupTime;
                    Pose windupPose = SwingMath.GripPose(travel, _swingWindup, SwingPivot(travel), SwingRadius);
                    _currentPose = SwingMath.Blend(_blendFrom, windupPose, SwingMath.SmoothStep01(t));
                    if (t >= 1f)
                    {
                        EnterPhase(Phase.Release);
                        _previousAngle = _swingWindup;
                    }

                    break;
                }

                case Phase.Release:
                {
                    float t = Mathf.Clamp01(_phaseTime / weapon.ReleaseTime);
                    float angle = Mathf.Lerp(_swingWindup, _swingFollow, SwingMath.SmoothStep01(t));
                    if (Sweep(travel, _previousAngle, angle, dt, out float stoppedAt))
                    {
                        // The swing was stopped (blocked, parried, clashed, glanced): Bounce/Stun
                        // already changed the phase; leave the blade where it struck.
                        _currentPose = SwingMath.GripPose(travel, stoppedAt, SwingPivot(travel), SwingRadius);
                        _blendFrom = _currentPose;
                        break;
                    }

                    _previousAngle = angle;
                    _currentPose = SwingMath.GripPose(travel, angle, SwingPivot(travel), SwingRadius);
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

            bool isShown = isLast || GoesOnFromHeld;
            if (isShown)
            {
                _heldPose = WithBodySwing(Shown(_currentPose));
                ApplyPose(CarryWeapon != null ? WithBodySwing(Shown(CarryWeapon(_currentPose))) : _heldPose);
                TickBowModel();
            }

            TickShield(settle, isShown);
        }

        /// <summary>
        /// How much of the weapon's pose is the body's clip this frame, and where the clip has it. In
        /// over the first part of the windup, out over the last of the recovery (from its start
        /// when something stopped the blow).
        /// </summary>
        private void TickBodySwing(float dt)
        {
            if (IsBodySwing)
            {
                float p = AttackProgress;
                float wanted = p < 1f ? SwingMath.SmoothStep01(p / 0.55f)
                    : p < 2f ? 1f
                    : float.IsNaN(StoppedAt) ? 1f - SwingMath.SmoothStep01((p - 2.3f) / 0.7f)
                    : 1f - SwingMath.SmoothStep01((p - 2.1f) / 0.8f);
                BodySwingWeight = Mathf.MoveTowards(BodySwingWeight, wanted, 10f * dt);
            }
            else
            {
                // Broken off (a feint, a stun, a weapon change): the body lets go of it at its own pace.
                BodySwingWeight = BodySwing != null ? Mathf.MoveTowards(BodySwingWeight, 0f, 5f * dt) : 0f;
            }

            if (BodySwingWeight <= 0f)
            {
                return;
            }

            Pose world = BodySwing();
            Quaternion toView = Quaternion.Inverse(viewAnchor.rotation);
            Quaternion rotation = toView * world.rotation;
            // Both edges of the axe cut: the weapon turns to whichever is nearer as it is raised,
            // and keeps to it, rather than spinning half round in the hands.
            if (CurrentPhase == Phase.Windup && AttackProgress < 0.2f)
            {
                _bodyEdgeFlipped = Vector3.Dot(rotation * Vector3.up, GuardPose().rotation * Vector3.up) < 0f;
            }

            if (_bodyEdgeFlipped)
            {
                rotation *= Quaternion.AngleAxis(180f, Vector3.forward);
            }

            _bodySwingPose = new Pose(viewAnchor.InverseTransformPoint(world.position), rotation);
        }

        /// <summary>
        /// The pose with the body's clip blended in. On its way back to the guard the weapon is
        /// brought round in front: straight there, its butt would pass through the bent waist.
        /// </summary>
        private Pose WithBodySwing(Pose pose)
        {
            if (BodySwingWeight <= 0f)
            {
                return pose;
            }

            pose.position += viewAnchor.InverseTransformVector(BodySwingShift);
            Pose blended = SwingMath.Blend(pose, _bodySwingPose, BodySwingWeight);
            if (CurrentPhase != Phase.Windup && CurrentPhase != Phase.Release)
            {
                float from = 2f * BodySwingWeight - 1f;
                float midway = 1f - from * from * from * from; // out early, and out until the body is up
                blended.position += viewAnchor.InverseTransformDirection(transform.forward) * (midway * bodySwingClearance);
            }

            return blended;
        }

        /// <summary>Poses the shield for the phase: lowered, raised to block, or driven out in a bash.</summary>
        private void TickShield(float settle, bool isShown)
        {
            if (!ShieldActive || shieldRig == null)
            {
                return;
            }

            bool bashing = CurrentAttack == AttackKind.Bash;
            if (bashing && CurrentPhase == Phase.Windup)
            {
                _shieldPose = SwingMath.Blend(_shieldPose, ShieldBashWindupPose, 1f - Mathf.Exp(-30f * Beat.DeltaTime));
            }
            else if (bashing && CurrentPhase == Phase.Release)
            {
                float t = SwingMath.SmoothStep01(_phaseTime / shield.BashReleaseTime);
                _shieldPose = SwingMath.Blend(_shieldFrom, ShieldBashExtendedPose, t);
            }
            else
            {
                _shieldPose = SwingMath.Blend(_shieldPose, CurrentPhase == Phase.Block ? ShieldRaisedPose : ShieldRestPose, settle);
            }

            if (isShown)
            {
                ApplyShieldPose();
            }
        }

        private Pose ShieldRestPose => ShieldStanceOverride != null ? ShieldStanceOverride.Rest : shield.RestPose;
        private Pose ShieldRaisedPose => ShieldStanceOverride != null ? ShieldStanceOverride.Raised : shield.RaisedPose;
        private Pose ShieldBashWindupPose => ShieldStanceOverride != null ? ShieldStanceOverride.BashWindup : shield.BashWindupPose;

        private Pose ShieldBashExtendedPose
        {
            get
            {
                if (ShieldStanceOverride == null)
                {
                    return shield.BashExtendedPose;
                }

                Pose raised = ShieldStanceOverride.Raised;
                return new Pose(raised.position + raised.rotation * Vector3.forward * ShieldStanceOverride.BashTravel, raised.rotation);
            }
        }

        /// <summary>His body is only now asked to hold it clear of itself (see <see cref="HoldShield"/>).</summary>
        internal void PlaceShield()
        {
            if (ShieldActive)
            {
                ApplyShieldPose();
            }
        }

        private void ApplyShieldPose()
        {
            if (shieldRig != null && !WeaponPoseSuspended)
            {
                // Held where the left arm reaches: a body that leans (a kick) takes the shield with it.
                Pose carried = CarryShield != null ? CarryShield(_shieldPose) : _shieldPose;
                Pose shown = HoldShield != null ? HoldShield(carried)
                    : BodyClearance != null ? BodyClearance.InLeftReach(carried) : carried;
                shieldRig.SetLocalPositionAndRotation(shown.position, shown.rotation);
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
        private bool ShoveStrike(Vector3 from, Vector3 face, float radius, float damage, SurfaceKind surface)
        {
            Mannequin.RouseAlong(from, face, radius, this);
            int count = Physics.OverlapCapsuleNonAlloc(from, face, radius, _overlaps, hitMask, QueryTriggerInteraction.Collide);
            for (int i = 0; i < count; i++)
            {
                Collider other = _overlaps[i];
                if (IsOwn(other.transform) || !other.TryGetComponent(out HitZone zone))
                {
                    continue;
                }

                Health owner = zone.Owner;
                if (owner == null || owner.IsDead || _hitThisSwing.Contains(owner) || Sides.AreFriends(this, owner))
                {
                    continue;
                }

                _hitThisSwing.Add(owner);
                Vector3 push = viewAnchor.forward;
                push.y = 0f;
                push = push.sqrMagnitude > 1e-6f ? push.normalized : transform.forward;
                Vector3 point = other.ClosestPoint(face);
                owner.TryGetComponent(out MeleeCombatant defender);
                if (defender != null && defender.BearsOverhead(viewAnchor.position))
                {
                    Raise(new CombatContact(ContactType.Blocked, point, push, this, defender, defender.ShieldSurface));
                    return true;
                }

                bool guarded = defender != null && defender.CurrentPhase == Phase.Block && defender.IsInBlockCone(viewAnchor.position);
                var hit = new HitInfo(zone.Zone, guarded ? 0f : damage * Strength * Morale.Of(this), false, point, push, 4f, gameObject, weapon,
                    CurrentAttack, strength: Strength * Morale.Of(this));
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
                    defender.Stun(guardBreakStun * defender.Practice.GuardBreak);
                }

                return true;
            }

            return false;
        }

        private void EnterPhase(Phase phase)
        {
            if (phase == Phase.Windup)
            {
                StoppedAt = float.NaN;
            }
            else if (PunchingLeft && phase != Phase.Release && phase != Phase.Recovery)
            {
                PunchingLeft = false;
                _currentPose = GuardPose();
            }

            CurrentPhase = phase;
            _phaseTime = 0f;
            _blendFrom = _currentPose;
        }

        /// <summary>The swing is stopped and the weapon recoils back to guard.</summary>
        private void Bounce()
        {
            if (CurrentPhase == Phase.Windup || CurrentPhase == Phase.Release)
            {
                StoppedAt = AttackProgress;
                EnterPhase(Phase.Recovery);
                _phaseDuration = RecoveryTime;
            }
        }

        private float RecoveryTime => CurrentAttack switch
        {
            AttackKind.Thrust or AttackKind.Lance => weapon.ThrustRecoveryTime,
            AttackKind.Bash => shield.BashRecoveryTime,
            AttackKind.Kick => kickRecoveryTime,
            _ => weapon.RecoveryTime,
        };

        /// <summary>
        /// Where this thrust starts (view space): spears chamber at the hip in third person,
        /// whereas bare fists punch from shoulder/chest guard and mirror X for the left hand.
        /// </summary>
        private Vector3 ActiveThrustOrigin
        {
            get
            {
                Vector3 origin = weapon != null && weapon.IsBareHanded && UsesBodyGuard
                    ? new Vector3(0.18f, -0.24f, 0.08f)
                    : thrustOrigin;
                return PunchingLeft ? new Vector3(-origin.x, origin.y, origin.z) : origin;
            }
        }

        /// <summary>The thrust line: from the thrust origin towards the crosshair <see cref="thrustAimDistance"/> ahead.</summary>
        private Vector3 ThrustDirection => (Vector3.forward * thrustAimDistance - ActiveThrustOrigin).normalized;

        private Pose ThrustPose(float extension)
        {
            // Turned from the guard the shortest way, so the hand needs no new grip to thrust.
            Vector3 along = ThrustDirection;
            Quaternion guard = GuardPose().rotation;
            Quaternion rotation = Quaternion.FromToRotation(guard * Vector3.forward, along) * guard;
            return new Pose(ActiveThrustOrigin + along * extension, rotation);
        }

        private Pose GuardPose()
        {
            if (ShieldOverhead && OnLadder == null && !weapon.IsBareHanded)
            {
                return UnderShieldPose();
            }

            if (weapon != null && UsesBodyGuard && weapon.OverrideBodyGuard)
            {
                var bodyGuard = new Pose(weapon.BodyGuardGripPosition, HeldFacing(weapon.BodyGuardBladeDirection));
                if (weapon.IsBow && viewAnchor != null && viewAnchor != transform)
                {
                    // Keep a carried bow upright in body space, not pitched with the eyes (e.g. looking down from a tower).
                    Quaternion upright = Quaternion.Inverse(viewAnchor.rotation) * transform.rotation;
                    return new Pose(upright * bodyGuard.position, upright * bodyGuard.rotation);
                }

                return bodyGuard;
            }

            if (weapon != null && weapon.OverrideGuard)
            {
                // Fists keep their own frame: their "edge" is the knuckles' row.
                if (weapon.IsBareHanded)
                {
                    Vector3 pos = weapon.GuardGripPosition;
                    Vector3 dir = weapon.GuardBladeDirection;
                    if (PunchingLeft)
                    {
                        pos.x = -pos.x;
                        dir.x = -dir.x;
                    }

                    return new Pose(pos, Quaternion.LookRotation(dir, Vector3.up));
                }

                return new Pose(weapon.GuardGripPosition + (weapon.IsBow ? Vector3.zero : GuardOffset), HeldFacing(weapon.GuardBladeDirection));
            }

            return new Pose(guardGripPosition + GuardOffset, HeldFacing(guardBladeDirection));
        }

        /// <summary>
        /// A held weapon's rotation for a blade direction, with its edge (+Y) where a hand's knuckles
        /// are when it holds it that way: forward with the blade up, down with the blade forward.
        /// Every pose then agrees with the swings (edge leading) and the thrust, so a hand keeps one
        /// grip through all of them.
        /// </summary>
        private static Quaternion HeldFacing(Vector3 blade)
        {
            Vector3 dir = blade.normalized;
            Vector3 up = Mathf.Abs(dir.z) > 0.7f ? Vector3.down : Vector3.forward;
            return Quaternion.LookRotation(dir, up);
        }

        /// <summary>
        /// The weapon held across in front of the face, edge to the enemy: its head to the left,
        /// out from the right hand. With the right hand nearer the head (great axe, longsword) it
        /// is the other way about, head to the right and the left hand at the butt on the left:
        /// pointed left, each hand would be on the other's side and the arms would cross.
        /// </summary>
        private Pose BlockPose()
        {
            Vector3 grip = blockGripPosition;
            Vector3 blade = blockBladeDirection;
            if (weapon != null && weapon.IsTwoHanded && weapon.RightHandOnSupportGrip)
            {
                grip.x = -grip.x;
                blade.x = -blade.x;
            }

            return new Pose(grip, Quaternion.LookRotation(blade, Vector3.forward));
        }

        private Pose StunPose() => new Pose(stunGripPosition, Quaternion.LookRotation(stunBladeDirection, Vector3.forward));

        /// <summary>The pose as the weapon is held: kept out of a visible body (see <see cref="BodyClearance"/>).</summary>
        private Pose Shown(Pose pose) => Turned(HeldClear(pose));

        private Pose HeldClear(Pose pose)
        {
            if (BodyClearance == null || weapon == null)
            {
                return pose;
            }

            if (weapon.IsBow)
            {
                if (viewAnchor != null)
                {
                    bool aiming = IsAttacking && CurrentAttack == AttackKind.Shot && AttackProgress < 2f;
                    float guardWeight = aiming ? 1f - SwingMath.SmoothStep01(Draw / RaiseShare) : 1f;
                    if (guardWeight > 1e-4f)
                    {
                        pose = BodyClearance.ClearBowGuard(pose, viewAnchor.InverseTransformDirection(transform.forward), guardWeight);
                    }
                }

                return BodyClearance.InBowReach(pose);
            }

            if (weapon.IsBareHanded && PunchingLeft)
            {
                return BodyClearance.Clear(pose, _weaponButt, _weaponTip, null, 0f);
            }

            float rightHand = weapon.IsTwoHanded && weapon.RightHandOnSupportGrip ? weapon.SupportGrip : 0f;
            float? leftHand = null;
            if (weapon.IsTwoHanded)
            {
                leftHand = weapon.RightHandOnSupportGrip ? 0f : weapon.SupportGrip;
            }

            return BodyClearance.Clear(pose, _weaponButt, _weaponTip, rightHand, leftHand);
        }

        /// <summary>
        /// A visible body swinging a two-handed weapon with its left hand leading (a spear): the
        /// right hand, at the butt, must keep clear of the neck and not fold across the chest.
        /// </summary>
        private bool RightHandTrails => BodyClearance != null && weapon.IsTwoHanded && !weapon.RightHandOnSupportGrip;

        /// <summary>What a cut turns about; see <see cref="risingCutPivot"/>.</summary>
        private Vector3 SwingPivot(Vector2 travel) =>
            RightHandTrails && travel.y > 0.1f ? shoulderPivot + risingCutPivot : shoulderPivot;

        /// <summary>
        /// Fits the swing's arc above the ground: a wind-up or follow-through that would put the
        /// weapon (butt or tip) into the ground stops short, 5 degrees at a time.
        /// The windup is drawn back only as far as the weapon stays above the ground: a rising cut
        /// starts low, and must not start inside the floor. A falling or level strike goes its
        /// full way, and glances off the ground if it meets it, as a real cut does; a rising one
        /// stops short too, since what its follow-through drives into the floor is a long
        /// weapon's butt.
        /// </summary>
        private void PlanSwing(Vector2 travel)
        {
            float floor = GroundLevel + groundClearance;
            float windup = weapon.WindupAngle;
            // Left hand leading, the spear's head out to the right carries the right hand across
            // the body: further round than this, its wrist would fold. Drawn down further for a
            // rising cut, the butt would take that hand up to the face.
            if (RightHandTrails && (travel.x < -0.1f || travel.y > 0.1f))
            {
                windup = Mathf.Max(windup, -spearWindup);
            }

            _swingWindup = ClearOfGround(travel, windup, floor);
            float follow = weapon.FollowThroughAngle;
            if (RightHandTrails && travel.x > 0.1f)
            {
                follow = Mathf.Min(follow, spearFollowThrough);
            }

            _swingFollow = travel.y > 0.1f ? ClearOfGround(travel, follow, floor) : follow;
            if (Ride != null)
            {
                _swingWindup = ClearOfGround(travel, _swingWindup, floor, ofMount: true);
                _swingFollow = ClearOfGround(travel, _swingFollow, floor, ofMount: true);
            }
        }

        private float ClearOfGround(Vector2 travel, float end, float floor, bool ofMount = false)
        {
            const float step = 5f;
            float safe = 0f;
            int steps = Mathf.CeilToInt(Mathf.Abs(end) / step);
            for (int i = 1; i <= steps; i++)
            {
                float angle = i == steps ? end : Mathf.Sign(end) * step * i;
                Pose pose = Shown(SwingMath.GripPose(travel, angle, SwingPivot(travel), SwingRadius));
                Vector3 along = pose.rotation * Vector3.forward;
                Vector3 butt = viewAnchor.TransformPoint(pose.position + along * _weaponButt);
                Vector3 tip = viewAnchor.TransformPoint(pose.position + along * _weaponTip);
                if (ofMount ? Ride.IsNeckNear(butt, tip) : Mathf.Min(butt.y, tip.y) < floor)
                {
                    return safe;
                }

                safe = angle;
            }

            return end;
        }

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
            FindNearBlades();
            int steps = WithCarry(Mathf.Max(1, Mathf.CeilToInt(Mathf.Abs(delta) / maxSweepStepDegrees)));

            BladeWay.Clear();
            for (int step = 1; step <= steps; step++)
            {
                BladeWay.Add(BladeAt(travel, Mathf.Lerp(fromAngle, toAngle, step / (float)steps), CarryAt(step, steps)));
            }

            LookAlongTheWay();
            foreach (BladeStep step in BladeWay)
            {
                if (CheckBlades(step.Base, step.Tip, step.Travel)
                    || (MayMeet(step) && CheckBodiesAndEnvironment(step.Base, step.Tip, SwingRadius + weapon.BladeStart, SwingRadius + weapon.BladeEnd,
                        step.Travel, angularSpeed, 0f)))
                {
                    stoppedAt = step.At;
                    return true;
                }
            }

            return false;
        }

        /// <summary>
        /// Sweeps the blade between two poses it was held in (view space), a few centimetres of
        /// its tip at a time.
        /// </summary>
        /// <returns>True when something stopped it; stoppedAt is the pose where it did.</returns>
        private bool SweepHeld(Pose from, Pose to, float dt, out Pose stoppedAt)
        {
            stoppedAt = to;
            Vector3 Along(Pose pose, float z) => viewAnchor.TransformPoint(pose.position + pose.rotation * Vector3.forward * z);
            Vector3 tipTravel = Along(to, weapon.BladeEnd) - Along(from, weapon.BladeEnd);
            Vector3 baseTravel = Along(to, weapon.BladeStart) - Along(from, weapon.BladeStart);
            float travelled = Mathf.Max(tipTravel.magnitude, baseTravel.magnitude);
            if (travelled < 1e-4f || dt <= 0f)
            {
                return false;
            }

            // Faster towards the head: the speed at a point is the base's and a share of the rest.
            float baseSpeed = baseTravel.magnitude / dt;
            float perMetre = (tipTravel.magnitude / dt - baseSpeed) / Mathf.Max(0.01f, weapon.BladeEnd - weapon.BladeStart);
            Vector3 travelWorld = (tipTravel.sqrMagnitude > 1e-8f ? tipTravel : baseTravel).normalized;
            FindNearBlades();
            int steps = WithCarry(Mathf.Max(1, Mathf.CeilToInt(travelled / maxThrustStep)));
            BladeWay.Clear();
            for (int step = 1; step <= steps; step++)
            {
                float share = step / (float)steps;
                Pose pose = SwingMath.Blend(from, to, share);
                Vector3 carry = CarryAt(step, steps);
                BladeWay.Add(new BladeStep(share, Along(pose, weapon.BladeStart) + carry, Along(pose, weapon.BladeEnd) + carry, travelWorld));
            }

            LookAlongTheWay();
            foreach (BladeStep step in BladeWay)
            {
                if (CheckBlades(step.Base, step.Tip, step.Travel)
                    || (MayMeet(step) && CheckBodiesAndEnvironment(step.Base, step.Tip, weapon.BladeStart, weapon.BladeEnd, step.Travel,
                        perMetre, baseSpeed - perMetre * weapon.BladeStart)))
                {
                    stoppedAt = SwingMath.Blend(from, to, step.At);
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
            FindNearBlades();
            int steps = WithCarry(Mathf.Max(1, Mathf.CeilToInt(Mathf.Abs(delta) / maxThrustStep)));
            Vector3 along = ThrustDirection;
            Vector3 travelWorld = viewAnchor.TransformDirection(along).normalized;
            BladeWay.Clear();
            for (int step = 1; step <= steps; step++)
            {
                float extension = Mathf.Lerp(fromExtension, toExtension, step / (float)steps);
                Pose pose = Shown(ThrustPose(extension));
                Vector3 carry = CarryAt(step, steps);
                BladeWay.Add(new BladeStep(extension, viewAnchor.TransformPoint(pose.position + along * weapon.BladeStart) + carry,
                    viewAnchor.TransformPoint(pose.position + along * weapon.BladeEnd) + carry, travelWorld));
            }

            LookAlongTheWay();
            foreach (BladeStep step in BladeWay)
            {
                if (CheckBlades(step.Base, step.Tip, step.Travel)
                    || (MayMeet(step) && CheckBodiesAndEnvironment(step.Base, step.Tip, step.At + weapon.BladeStart, step.At + weapon.BladeEnd,
                        step.Travel, 0f, speed)))
                {
                    stoppedAt = step.At;
                    return true;
                }
            }

            return false;
        }

        /// <summary>The blade where it is held: the same pose the model shows, kept out of the body.</summary>
        private BladeStep BladeAt(Vector2 travel, float angle, Vector3 carry)
        {
            Pose pose = Shown(SwingMath.GripPose(travel, angle, SwingPivot(travel), SwingRadius));
            Vector3 blade = pose.rotation * Vector3.forward;
            Vector3 baseWorld = viewAnchor.TransformPoint(pose.position + blade * weapon.BladeStart) + carry;
            Vector3 tipWorld = viewAnchor.TransformPoint(pose.position + blade * weapon.BladeEnd) + carry;
            Vector3 travelWorld = Quaternion.AngleAxis(SaddleTurn, Vector3.up) * viewAnchor.TransformDirection(SwingMath.EdgeDirection(travel, angle)).normalized;
            return new BladeStep(angle, baseWorld, tipWorld, travelWorld);
        }

        /// <summary>
        /// Where the eyes of everybody are whose weapon may be in a blow or a block this frame, and how far from there
        /// it ends (m). Blows and blocks begin before anybody's weapon moves, so who has begun none by then is left out.
        /// </summary>
        private static readonly List<(MeleeCombatant one, Vector3 eyes, float reach)> Armed = new List<(MeleeCombatant one, Vector3 eyes, float reach)>();
        private static int s_lookedAt = -1, s_armedOf;

        /// <summary>Somebody whose weapon this frame's blow might meet.</summary>
        private struct NearBlade
        {
            public MeleeCombatant Owner;
            /// <summary>Where his blade is: it stays there while this blow goes on, so it is looked up once.</summary>
            public Vector3 Base, Tip;
            public bool Known;
        }

        private static readonly List<NearBlade> NearBlades = new List<NearBlade>();
        /// <summary>More than hands, body and a pose pushed clear of the body ever hold a weapon from the eyes (m).</summary>
        private const float HeldWithin = 2.5f;

        /// <summary>
        /// Called once before a sweep's steps: in a battle most are far too far away to meet his blade, and of the
        /// others most are friends or have theirs down. Nobody begins a blow or a block in the middle of another's,
        /// so who has none in the way now has none in any of the steps. Whoever is near has his limbs from now on.
        /// </summary>
        private void FindNearBlades()
        {
            LookForTheArmed();
            NearBlades.Clear();
            Vector3 eyes = viewAnchor.position;
            Mannequin.RouseAlong(eyes, eyes, weapon.BladeEnd + HeldWithin + _carried.magnitude, this);
            float reach = weapon.BladeEnd + HeldWithin * 2f + _carried.magnitude;
            foreach ((MeleeCombatant other, Vector3 theirs, float ends) in Armed)
            {
                float near = reach + ends;
                if ((theirs - eyes).sqrMagnitude < near * near && other != this && !Sides.AreFriends(this, other) && HasBladeInTheWay(other, out _))
                {
                    NearBlades.Add(new NearBlade { Owner = other });
                }
            }
        }

        /// <summary>Once a frame for everybody's blows: they are struck one after another when all have moved, and hundreds may be on their way at once.</summary>
        private static void LookForTheArmed()
        {
            if (s_lookedAt == Time.frameCount && s_armedOf == Active.Count)
            {
                return;
            }

            (s_lookedAt, s_armedOf) = (Time.frameCount, Active.Count);
            Armed.Clear();
            for (int i = 0; i < Active.Count; i++)
            {
                MeleeCombatant one = Active[i];
                if (one.CurrentPhase is Phase.Windup or Phase.Release or Phase.Block && one.weapon != null && one.viewAnchor != null && !one.IsDead)
                {
                    Armed.Add((one, one.viewAnchor.position, one.weapon.BladeEnd));
                }
            }
        }

        /// <summary>Whether the other's weapon could stop this man's: in a blow of its own (swinging), or held up against it.</summary>
        private bool HasBladeInTheWay(MeleeCombatant other, out bool swinging)
        {
            swinging = other.CurrentPhase == Phase.Release && !other.IsShove
                && other.CurrentAttack is not (AttackKind.Shot or AttackKind.Lance) && CurrentAttack != AttackKind.Lance
                && weapon.IsBareHanded == other.weapon.IsBareHanded;
            return swinging || (other.CurrentPhase == Phase.Block && !other.ShieldActive && other.CanBlockWeapon(this));
        }

        private bool CheckBlades(Vector3 baseWorld, Vector3 tipWorld, Vector3 travelWorld)
        {
            for (int i = 0; i < NearBlades.Count; i++)
            {
                NearBlade blade = NearBlades[i];
                MeleeCombatant other = blade.Owner;
                if (!other.IsReady || !HasBladeInTheWay(other, out bool swinging) || (other._health != null && _hitThisSwing.Contains(other._health)))
                {
                    continue;
                }

                if (!blade.Known)
                {
                    other.GetBladeSegment(out blade.Base, out blade.Tip);
                    blade.Known = true;
                    NearBlades[i] = blade;
                }

                float reach = weapon.BladeRadius + other.weapon.BladeRadius;
                float distanceSq = SwingMath.SegmentSegmentClosest(baseWorld, tipWorld, blade.Base, blade.Tip,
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

                DefenseResult result = other.ResolveIncoming(this, bladeContact: true);
                if (result == DefenseResult.None)
                {
                    continue;
                }

                if (result == DefenseResult.CrushedThrough)
                {
                    if (other._health != null)
                    {
                        _crushedThisSwing.Add(other._health);
                    }

                    Raise(new CombatContact(ContactType.GuardBroken, point, travelWorld, this, other, SurfaceKind.Metal));
                    continue; // do not bounce or stop: the blow carries through into the body
                }

                ApplyDefense(other, result, point, travelWorld);
                return true;
            }

            return false;
        }

        private bool CheckBodiesAndEnvironment(Vector3 baseWorld, Vector3 tipWorld, float startRadius, float endRadius,
            Vector3 travelWorld, float angularSpeed, float linearSpeed)
        {
            int count = Physics.OverlapCapsuleNonAlloc(baseWorld, tipWorld, weapon.BladeRadius + (CurrentAttack == AttackKind.Lance ? LanceSpread : 0f), _overlaps, hitMask,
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
                if (!Matters(other, out ShieldFace face, out HitZone zone))
                {
                    continue;
                }

                if (face != null)
                {
                    MeleeCombatant bearer = face.Owner;
                    if (bearer.ShieldActive)
                    {
                        _shieldContacts[bearer._health] = (bearer, other.ClosestPoint(Vector3.Lerp(baseWorld, tipWorld, 0.5f)));
                    }

                    continue;
                }

                if (zone == null)
                {
                    Vector3 envPoint;
                    float envDistance;
                    if (HasClosestPoint(other))
                    {
                        ClosestContact(other, baseWorld, tipWorld, startRadius, endRadius, out envPoint, out envDistance, out _, out _);
                    }
                    else
                    {
                        MeshContact(other, baseWorld, tipWorld, travelWorld, out envPoint, out envDistance);
                    }

                    if (envDistance < environmentDistance)
                    {
                        environment = other;
                        environmentDistance = envDistance;
                        environmentPoint = envPoint;
                    }

                    continue;
                }

                Health owner = zone.Owner;
                if (CurrentAttack == AttackKind.Lance && IsAimedOver(owner, tipWorld, travelWorld))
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
                    ApplyDefense(pair.Value.owner, result, pair.Value.point, travelWorld, pair.Value.owner.ShieldSurface);
                    return true;
                }
            }

            foreach (KeyValuePair<Health, Candidate> pair in _candidates)
            {
                Health owner = pair.Key;
                Candidate candidate = pair.Value;
                if (_hitThisSwing.Contains(owner) || ReachesPartnerFirst(owner, candidate))
                {
                    continue;
                }

                if (owner.TryGetComponent(out MeleeCombatant defender))
                {
                    SurfaceKind met = defender.ShieldActive ? defender.ShieldSurface : SurfaceKind.Metal; // it may break
                    DefenseResult result = defender.ResolveIncoming(this, bladeContact: false);
                    if (result == DefenseResult.CrushedThrough)
                    {
                        _crushedThisSwing.Add(owner);
                        Raise(new CombatContact(ContactType.GuardBroken, candidate.Point, travelWorld, this, defender, SurfaceKind.Metal));
                    }
                    else if (result != DefenseResult.None)
                    {
                        ApplyDefense(defender, result, candidate.Point, travelWorld, met);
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
        internal static bool IsEnvironment(Collider other)
        {
            return !other.isTrigger && !(other is CharacterController) && other.GetComponentInParent<Health>() == null
                && !other.TryGetComponent(out Arena.InvisibleWall _);
        }

        private void ApplyDefense(MeleeCombatant defender, DefenseResult result, Vector3 point, Vector3 travelWorld,
            SurfaceKind surface = SurfaceKind.Metal)
        {
            if (CurrentAttack == AttackKind.Lance && Blunt != null && defender._health != null)
            {
                Blunt(defender._health, new HitInfo(BodyZone.Arm, 0f, false, point, travelWorld, 0f, gameObject, weapon, AttackKind.Lance)); // caught on what he holds before him
                result = DefenseResult.Blocked;
            }

            ContactType type;
            switch (result)
            {
                case DefenseResult.Parried:
                    Stun(defender.parryStun);
                    type = ContactType.Parried;
                    break;
                case DefenseResult.GuardBroken:
                    if (CurrentAttack == AttackKind.Lance && defender._health != null)
                    {
                        // His shield kept the point off him, but not the weight behind it.
                        Unseat(defender._health, new HitInfo(BodyZone.Torso, 0f, false, point, travelWorld, 0f, gameObject, weapon, AttackKind.Lance));
                    }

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

        private static void Raise(in CombatContact contact)
        {
            if (contact.Attacker != null)
            {
                contact.Attacker.BlowMet?.Invoke(contact);
            }

            AnyContact?.Invoke(contact);
        }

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

        /// <summary>Unity finds the nearest point only on these; for any other it logs an error and gives back the point it was asked about.</summary>
        private static bool HasClosestPoint(Collider other) =>
            other is BoxCollider or SphereCollider or CapsuleCollider or MeshCollider { convex: true };

        /// <summary>
        /// <see cref="ClosestContact"/> for walls and ground of any shape, felt for with rays: where the blade
        /// runs into it, seen from the grip; else what lies nearest before or behind the edge along its way; else the tip.
        /// </summary>
        private void MeshContact(Collider other, Vector3 baseWorld, Vector3 tipWorld, Vector3 travelWorld, out Vector3 point, out float distance)
        {
            Vector3 blade = tipWorld - baseWorld;
            float length = blade.magnitude;
            if (length > 1e-4f && other.Raycast(new Ray(baseWorld, blade), out RaycastHit hit, length))
            {
                point = hit.point;
                distance = 0f;
                return;
            }

            point = tipWorld;
            distance = float.PositiveInfinity;
            float back = 2f * weapon.BladeRadius;
            int samples = Mathf.Max(MinContactSamples, Mathf.CeilToInt(length / ContactSampleSpacing) + 1);
            for (int s = 0; s < samples; s++)
            {
                Vector3 onBlade = Vector3.Lerp(baseWorld, tipWorld, s / (float)(samples - 1));
                if (other.Raycast(new Ray(onBlade - travelWorld * back, travelWorld), out hit, 2f * back)
                    && (hit.point - onBlade).sqrMagnitude < distance)
                {
                    distance = (hit.point - onBlade).sqrMagnitude;
                    point = hit.point;
                }
            }

            if (float.IsPositiveInfinity(distance))
            {
                distance = weapon.BladeRadius * weapon.BladeRadius; // it does touch, only not where it was felt for
            }
        }

        private void Land(Health owner, Candidate candidate, Vector3 travelWorld, float contactSpeed)
        {
            BodyZone zone = candidate.Zone.Zone;
            bool thrust = CurrentAttack is AttackKind.Thrust or AttackKind.Lance;
            float heart = Morale.Of(this);
            float ride = RideSpeed(owner, candidate.Point, travelWorld, thrust);
            contactSpeed = Mathf.Max(0f, contactSpeed + ride);
            float speedFactor = thrust ? weapon.ThrustSpeedFactor(contactSpeed) : weapon.SpeedFactor(contactSpeed);
            speedFactor *= RideDamageFactor(ride);
            float baseDamage = CurrentAttack == AttackKind.Lance ? weapon.LanceDamage : thrust ? weapon.ThrustDamage : weapon.CutDamage;
            bool shaft = CurrentAttack != AttackKind.Lance && candidate.AlongBlade < weapon.EdgeStart; // a lance strikes with its head only
            float strength = CurrentAttack == AttackKind.Lance ? 1f : Strength; // the mount drives a lance
            strength *= Practice.Damage(weapon, CurrentAttack, Ride != null) * (CurrentAttack == AttackKind.Lance ? 1f : Fare.Damage);
            HitZone.Verdict verdict = candidate.Zone.Judge(weapon, CurrentAttack, candidate.Point, travelWorld, shaft);
            bool crushed = _crushedThisSwing.Contains(owner);
            bool lethal = !crushed && verdict.Lethal;
            float damage = lethal
                ? float.PositiveInfinity
                : baseDamage * (shaft ? weapon.ShaftDamageScale : 1f) * verdict.Multiplier * speedFactor * strength
                    * (crushed ? crushThroughDamageScale : 1f) * heart;
            bool blunt = CurrentAttack == AttackKind.Lance && Blunt != null;
            if (blunt)
            {
                (damage, lethal) = (0f, false);
            }

            var hit = new HitInfo(zone, damage, lethal, candidate.Point, travelWorld,
                contactSpeed, gameObject, weapon, CurrentAttack, shaft, verdict.Armour, strength * heart);

            _hitThisSwing.Add(owner);
            if (PartnerOf(owner) is { } partner)
            {
                _hitThisSwing.Add(partner);
            }

            owner.ApplyHit(hit);
            if (CurrentAttack == AttackKind.Lance && (!blunt || Blunt(owner, hit)))
            {
                Unseat(owner, hit);
            }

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
