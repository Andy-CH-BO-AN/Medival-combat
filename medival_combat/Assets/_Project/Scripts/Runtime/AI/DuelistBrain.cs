using MedievalCombat.Characters;
using MedievalCombat.Combat;
using UnityEngine;

namespace MedievalCombat.AI
{
    /// <summary>
    /// A 1v1 sword duellist (M3). It drives the same calls the player's input does
    /// (FirstPersonMotor.SetMoveInput / AddLook, MeleeCombatant.TryStartAttack / TryStartBlock /
    /// EndBlock), so it plays by the player's rules: the same windups, stamina, block cone and
    /// parry window.
    ///
    /// Each frame it
    ///  1. faces the opponent and aims at the chest;
    ///  2. reads the opponent: a new windup in reach gets one decision after a reaction delay
    ///     (block, parry timed to the release, step back, or misread and do nothing);
    ///  3. keeps its preferred distance and circles;
    ///  4. attacks: on its own rhythm, at once after a parry (riposte) or into a recovering or
    ///     stunned opponent, avoiding the direction that was just blocked; some windups are feints.
    ///     Some attacks are thrusts, and just outside swing reach every attack is.
    ///     A guard it cannot bash open, it may close in on and kick; a hooking axe treats a raised
    ///     shield as an opening.
    /// Its distance follows the reach of both weapons: a long weapon holds the opponent off, a
    /// short one presses inside its own reach, and rushes in past a weapon that outreaches it.
    /// With a bow it keeps its distance and shoots; against one it closes in, behind its shield or
    /// dodging (DuelistBrain.Archery.cs).
    /// In the saddle, or against a rider, see DuelistBrain.Mounted.cs.
    /// In a squad it picks its opponents itself, see DuelistBrain.Battle.cs.
    /// Under the shields of a testudo, see DuelistBrain.Ranks.cs; in a wedge of riders, DuelistBrain.Wedge.cs.
    /// Up on a tower, or below one who is, see DuelistBrain.Towers.cs.
    /// It stops while dead or on the ground, and when the opponent is dead.
    /// </summary>
    [RequireComponent(typeof(MeleeCombatant), typeof(FirstPersonMotor))]
    public sealed partial class DuelistBrain : MonoBehaviour
    {
        private enum Defense
        {
            Undecided,
            Block,
            Parry,
            Backstep,
            Dodge,
            Ignore,
        }

        [Tooltip("Who to fight. Empty: the player (the object with PlayerCombatInput).")]
        [SerializeField] private MeleeCombatant opponent;
        [SerializeField] private DuelistProfile profile = DuelistProfile.Normal;
        [Tooltip("Random seed (0: different every run).")]
        [SerializeField] private int seed;
        [Tooltip("Engages an opponent within this distance (metres).")]
        [SerializeField, Min(1f)] private float awarenessRange = 30f;
        [SerializeField, Min(10f)] private float turnSpeed = 320f;
        [Tooltip("Turn rate while its own swing is released, so it cannot whip the blade around.")]
        [SerializeField, Min(10f)] private float releaseTurnSpeed = 90f;
        [Tooltip("Height above the opponent's feet to aim at.")]
        [SerializeField] private float aimHeight = 1.25f;
        [Tooltip("A parry is raised this long before the opponent's release.")]
        [SerializeField, Range(0f, 0.25f)] private float parryLead = 0.1f;
        [Tooltip("Keeps the block up this long after the blow has passed.")]
        [SerializeField, Range(0f, 0.5f)] private float blockLinger = 0.12f;

        private static readonly SwingDirection[] Directions =
        {
            SwingDirection.Left, SwingDirection.Right, SwingDirection.Down, SwingDirection.DownLeft,
            SwingDirection.DownRight, SwingDirection.UpLeft, SwingDirection.UpRight, SwingDirection.Up,
        };

        // Overheads hit the head (instant kill), so they are rarer.
        private static readonly float[] DirectionWeights = { 1f, 1f, 0.45f, 1f, 1f, 0.7f, 0.7f, 0.4f };

        private MeleeCombatant _self;
        private FirstPersonMotor _motor;
        private HitReactions _reactions;
        private System.Random _rng;

        private bool _opponentWasWinding;
        private float _threatSeenAt;
        private Defense _defense = Defense.Undecided;
        private bool _defending;
        private float _lowerBlockAt = float.PositiveInfinity;
        private bool _punishDecided;

        private float _nextAttackAt;
        private float _feintAt = float.PositiveInfinity;
        private bool _feinting;
        private SwingDirection _lastDirection = SwingDirection.Left;
        private SwingDirection? _lastBlockedDirection;
        private bool _lastBlockedThrust;
        private bool _bashDecided;
        private bool _kickDecided;
        private bool _kickPlanned;
        private bool _bashPlanned;

        private float _strafe;
        private float _nextStrafeChange;

        public MeleeCombatant Opponent
        {
            get => opponent;
            set => opponent = value;
        }

        public DuelistProfile Profile
        {
            get => profile;
            set => profile = value;
        }

        public int Seed
        {
            get => seed;
            set
            {
                seed = value;
                _rng = new System.Random(seed);
            }
        }

        /// <summary>Swings and thrusts it has started (feints included).</summary>
        public int AttacksStarted { get; private set; }
        /// <summary>Of those, the thrusts.</summary>
        public int ThrustsStarted { get; private set; }
        /// <summary>Shield bashes started (counted for tests).</summary>
        public int BashesStarted { get; private set; }
        /// <summary>Kicks started (counted for tests).</summary>
        public int KicksStarted { get; private set; }
        /// <summary>Opponent swings it chose to block or parry.</summary>
        public int DefensesChosen { get; private set; }

        private void Awake()
        {
            _self = GetComponent<MeleeCombatant>();
            _motor = GetComponent<FirstPersonMotor>();
            _reactions = GetComponent<HitReactions>();
            _motor.Beat = _self.Beat;
            _rng = seed != 0 ? new System.Random(seed) : new System.Random();
        }

        private void OnEnable()
        {
            _self.BlowMet += OnBlowMet;
            _self.HitLanded += OnHitLanded;
            if (TryGetComponent(out Health health))
            {
                health.Revived += OnRevived;
                health.Damaged += OnDamaged;
            }
        }

        private void OnDisable()
        {
            _self.BlowMet -= OnBlowMet;
            _self.HitLanded -= OnHitLanded;
            if (TryGetComponent(out Health health))
            {
                health.Revived -= OnRevived;
                health.Damaged -= OnDamaged;
            }

            if (Squad != null)
            {
                Engage(null);
            }
        }

        private void Start()
        {
            if (opponent == null && Squad == null)
            {
                PlayerCombatInput player = FindAnyObjectByType<PlayerCombatInput>();
                opponent = player != null ? player.GetComponent<MeleeCombatant>() : null;
            }

            _nextAttackAt = Time.time + Range(profile.attackInterval);
        }

        private void OnBlowMet(CombatContact contact)
        {
            StruckAt = contact.Defender != null ? Time.time : StruckAt;
            // Remember which of its directions the opponent just stopped, to try another next.
            if (contact.Defender == opponent &&
                (contact.Type == ContactType.Blocked || contact.Type == ContactType.Parried))
            {
                _lastBlockedThrust = _self.CurrentAttack == AttackKind.Thrust;
                _lastBlockedDirection = _lastBlockedThrust ? (SwingDirection?)null : _self.CurrentDirection;
            }
        }

        private void Update()
        {
            if (!_self.Beat.IsOn)
            {
                return;
            }

            using FrameCosts.Span cost = FrameCosts.Of(FrameCosts.Part.Thoughts);
            _sinceThought += _self.Beat.DeltaTime;
            float soon = _self.Beat.Every > 1 ? _self.Beat.DeltaTime * 0.5f : 0f; // nearer to when he should than the next time he moves on
            if (_sinceThought + soon < ThinkEvery)
            {
                if (_fighting && opponent != null)
                {
                    Face(_self.Beat.DeltaTime);
                }

                return;
            }

            float dt = _thoughtFor = _sinceThought;
            _sinceThought = 0f;
            _fighting = false;
            bool down = _reactions != null && _reactions.IsDown;
            bool able = !down && !_self.IsDead;
            if (able)
            {
                MindsArrows();
            }

            if (able && Squad?.Shell != null && InRanks(dt))
            {
                return;
            }

            if (able && Squad?.Wedge != null && Mine != null && _errand == null && RidesInWedge(dt))
            {
                return;
            }

            if (able && ShootsRiding(dt))
            {
                return;
            }

            if (able && MindsTowers(dt))
            {
                return;
            }

            if (able)
            {
                MeetsWithSideArm();
            }

            if (able && Squad != null && Station != null && Mine == null
                && (Station.Work != null ? Works(dt) : Station.Rooted && _self.HasBow && ShootsFromHisPlace(dt)))
            {
                return;
            }

            if (able && (Squad != null ? !FindsAFight(dt) : opponent != null && !opponent.IsDead && GoesRound(dt)))
            {
                _self.CancelDraw();
                _self.LowerLance();
                LowerBlock();
                return;
            }

            if (opponent == null || opponent.IsDead || _self.IsDead || down || (Squad == null && !InAwareness()))
            {
                if (_self.IsDead)
                {
                    LeavePost(0f);
                    GiveUpTurn();
                }

                _motor.SetMoveInput(Vector2.zero, false);
                _self.CancelDraw();
                StopRiding();
                LowerBlock();
                if (Squad != null && _self.IsDead)
                {
                    Engage(null);
                }

                return;
            }

            _fighting = true;
            WatchOpponent(dt);
            Face(_self.Beat.DeltaTime);
            ReadOpponent();
            if (Mine != null)
            {
                Ride();
            }
            else
            {
                Move();
            }

            Attack();
        }

        // ------------------------------------------------------------------ sensing

        private Vector3 ToOpponent()
        {
            Vector3 to = opponent.transform.position - transform.position;
            to.y = 0f;
            return to;
        }

        private float Distance => ToOpponent().magnitude;

        /// <summary>A rider is seen from anywhere, and from the saddle one sees everybody.</summary>
        private bool InAwareness() => Distance <= awarenessRange || Mine != null || Theirs != null;

        private bool OpponentThreatens => OpponentShoots || Apart <= (opponent.CurrentAttack is AttackKind.Thrust or AttackKind.Lance
            ? opponent.ApproximateThrustReach
            : opponent.ApproximateReach) + 0.5f + ThreatMargin;

        private void Face(float dt)
        {
            Vector3 target = AimTarget();
            Vector3 to = target - transform.position;
            to.y = 0f;
            if (to.sqrMagnitude < 1e-4f)
            {
                return;
            }

            float rate = _self.CurrentPhase == MeleeCombatant.Phase.Release ? (Mine != null ? turnSpeed : releaseTurnSpeed) : turnSpeed;
            float yaw = Mine != null ? TurnInSaddle(to) : Vector3.SignedAngle(transform.forward, to, Vector3.up);
            yaw = Mathf.Clamp(yaw, -rate * dt, rate * dt);

            float pitchDelta = 0f;
            if (_self.ViewAnchor != null)
            {
                Vector3 eye = _self.ViewAnchor.position;
                Vector3 aim = target - eye;
                float wanted = Mathf.Atan2(-aim.y, new Vector2(aim.x, aim.z).magnitude) * Mathf.Rad2Deg;
                // AddLook: positive y looks up, i.e. lowers the pitch angle.
                pitchDelta = Mathf.Clamp(_motor.Pitch - wanted, -rate * dt, rate * dt);
            }

            _motor.AddLook(new Vector2(yaw, pitchDelta));
        }

        // ------------------------------------------------------------------ defense

        private void ReadOpponent()
        {
            MeleeCombatant.Phase phase = opponent.CurrentPhase;
            bool winding = phase == MeleeCombatant.Phase.Windup;
            if (winding && !_opponentWasWinding)
            {
                _threatSeenAt = Time.time;
                _defense = Defense.Undecided;
                _punishDecided = false;
            }

            _opponentWasWinding = winding;
            bool incoming = winding || phase == MeleeCombatant.Phase.Release || ArrowComing;

            if (incoming)
            {
                if (_defense == Defense.Undecided && OpponentThreatens && Time.time - _threatSeenAt >= profile.reactionTime)
                {
                    _defense = DecideDefense();
                }

                switch (_defense)
                {
                    case Defense.Block when OpponentShoots && Distance <= OwnReach:
                        LowerBlock(); // past the arrow: strike instead
                        break;
                    case Defense.Block:
                        RaiseBlock();
                        break;
                    case Defense.Parry when opponent.WindupRemaining <= parryLead:
                        RaiseBlock();
                        break;
                }

                return;
            }

            // The blow is over (landed, blocked, parried or missed).
            if (_defending && float.IsPositiveInfinity(_lowerBlockAt))
            {
                _lowerBlockAt = Time.time + blockLinger;
            }

            if (Time.time >= _lowerBlockAt)
            {
                LowerBlock();
            }

            if (phase != MeleeCombatant.Phase.Windup)
            {
                _defense = Defense.Undecided;
            }
        }

        private Defense DecideDefense()
        {
            if (Roll() >= profile.defendChance)
            {
                return Defense.Ignore;
            }

            DefensesChosen++;
            if (OpponentShoots)
            {
                return _self.ShieldActive ? Defense.Block : Defense.Dodge;
            }

            if (_self.HasBow)
            {
                return Mine != null ? Defense.Ignore : Defense.Backstep; // a bow cannot block
            }

            if (Mine != null)
            {
                return !_self.ShieldActive && Roll() < profile.parryChance ? Defense.Parry : Defense.Block;
            }

            if (Theirs != null && !_self.ShieldActive && opponent.CurrentAttack == AttackKind.Lance)
            {
                return Defense.Dodge; // nothing in his hands stops that
            }

            if (!_self.CanBlockWeapon(opponent))
            {
                return Mine != null ? Defense.Ignore : Defense.Backstep;
            }

            // A bash or a kick breaks a guard: the only answer is to step out of its way.
            if (opponent.CurrentAttack == AttackKind.Bash || opponent.CurrentAttack == AttackKind.Kick)
            {
                return Defense.Backstep;
            }

            float r = Roll();
            if (r < profile.backstepChance)
            {
                return Defense.Backstep;
            }

            // A shield cannot parry, but it blocks a wide arc: just raise it.
            if (_self.ShieldActive)
            {
                return Defense.Block;
            }

            // A heavy weapon (a great axe) drains a block; a one-handed held block is crushed or
            // pierced through by heavy swings and spear thrusts: step back more often or parry.
            bool overwhelmed = _self.HeldBlockOverwhelmedBy(opponent);
            float heavy = opponent.Weapon != null ? opponent.Weapon.BlockStaminaScale : 1f;
            if ((heavy > 1.5f || overwhelmed) && r < profile.backstepChance * 3f)
            {
                return Defense.Backstep;
            }

            if (overwhelmed)
            {
                return Defense.Parry;
            }

            bool tired = _self.Stamina != null && _self.Stamina.Current < _self.BlockStaminaCost * heavy;
            // Low on stamina a held block would break the guard: only a parry is free.
            return tired || r < profile.backstepChance + profile.parryChance ? Defense.Parry : Defense.Block;
        }

        private void RaiseBlock()
        {
            if (_self.IsBlocking)
            {
                _defending = true;
                _lowerBlockAt = float.PositiveInfinity;
                return;
            }

            if (_self.TryStartBlock())
            {
                _defending = true;
                _feinting = false;
                _feintAt = float.PositiveInfinity;
                _lowerBlockAt = float.PositiveInfinity;
            }
        }

        private void LowerBlock()
        {
            if (_defending || _feinting)
            {
                _self.EndBlock();
            }

            _defending = false;
            _feinting = false;
            _lowerBlockAt = float.PositiveInfinity;
        }

        // ------------------------------------------------------------------ movement

        private float OwnReach => Mathf.Max(_self.ApproximateReach, _self.ApproximateThrustReach);

        private float OpponentReach => opponent.HasBow ? opponent.ApproximateKickReach : Mathf.Max(opponent.ApproximateReach, opponent.ApproximateThrustReach);

        /// <summary>The opponent's weapon reaches clearly further than its own.</summary>
        private bool Outreached => OpponentReach > OwnReach + 0.4f;

        /// <summary>
        /// The profile's distance, further out with a weapon that reaches further (a spear), and
        /// always inside its own reach, closer still when the opponent outreaches it.
        /// </summary>
        public float PreferredDistance
        {
            get
            {
                float reach = OwnReach;
                float preferred = Mathf.Min(Mathf.Max(profile.preferredDistance, reach - 0.5f), reach - 0.15f);
                return Outreached ? Mathf.Min(preferred, reach - 0.3f) : preferred;
            }
        }

        private void Move()
        {
            _motor.SpeedScale = _self.MoveScale;
            if (MoveAgainstRider())
            {
                return;
            }

            if (_self.HasBow)
            {
                MoveAsArcher();
                return;
            }

            float distance = Distance;
            float preferred = _waits ? Mathf.Max(PreferredDistance, OpponentReach + 1.2f) : PreferredDistance;
            float forward = 0f;
            bool sprint = false;
            bool shoving = _self.IsAttacking && (_self.CurrentAttack == AttackKind.Kick || _self.CurrentAttack == AttackKind.Bash);
            if (shoving)
            {
                // Holds its ground through its own kick or bash: backing off would carry the foot
                // or the shield away as fast as it goes out.
                forward = 0f;
            }
            else if (_defense == Defense.Backstep && opponent.IsAttacking)
            {
                forward = -1f;
            }
            else if (_goesForLegs && _self.IsAttacking)
            {
                forward = distance > LegDistance ? 1f : 0f; // a step in, or the blow falls short of them
            }
            else if ((_kickPlanned && distance > _self.ApproximateKickReach - 0.3f)
                || (_bashPlanned && distance > _self.ApproximateBashReach - 0.1f))
            {
                forward = 1f; // step in to kick or bash the guard open: only a blow that reaches lands
            }
            else if (distance > preferred + 0.35f && !IsAboutToTakeUpBow)
            {
                forward = 1f;
                // Rush through the stretch where only the longer weapon reaches.
                sprint = distance > 6f || opponent.HasBow || (Outreached && !_waits && distance <= OpponentReach + 0.3f);
            }
            else if (distance < preferred - 0.3f)
            {
                forward = -0.8f;
            }

            if (Time.time >= _nextStrafeChange)
            {
                float r = Roll();
                _strafe = r < 0.3f ? -0.45f : r < 0.6f ? 0.45f : 0f;
                _nextStrafeChange = Time.time + Mathf.Lerp(0.8f, 2.4f, Roll());
            }

            float strafe = _defense == Defense.Dodge ? DodgeSide() : distance < 3f ? _strafe : 0f;
            float scale = _self.IsBlocking ? 0.5f : 1f;
            Walk(new Vector2(strafe, forward) * scale, sprint);
        }

        // ------------------------------------------------------------------ offense

        private void Attack()
        {
            _goesForLegs &= _self.IsAttacking;
            if (_self.HasBow)
            {
                Shoot();
                return;
            }

            if (StrikeOnTheMove())
            {
                return;
            }

            // A feinted windup turns into a brief block, then the real attack follows quickly.
            if (_self.CurrentPhase == MeleeCombatant.Phase.Windup && Time.time >= _feintAt)
            {
                _feintAt = float.PositiveInfinity;
                if (_self.TryStartBlock())
                {
                    _feinting = true;
                    _lowerBlockAt = Time.time + 0.12f;
                    _nextAttackAt = Time.time + 0.2f;
                }
            }

            if (_feinting && Time.time >= _lowerBlockAt)
            {
                LowerBlock();
            }

            if (!opponent.IsBlocking)
            {
                _bashDecided = false;
                _kickDecided = false;
                _kickPlanned = false;
                _bashPlanned = false;
            }

            if (!_self.CanAttack || _waits || _feinting || (_defending && !_self.CanBash && !_kickPlanned))
            {
                return;
            }

            float distance = Distance;
            // An opponent hiding behind a block within reach of the shield: bash the guard open.
            // Decided once per guard, then it steps in until the shield reaches.
            if (_self.CanBash && opponent.IsBlocking && !_bashDecided && distance <= OwnReach + 0.5f)
            {
                _bashDecided = true;
                _bashPlanned = Roll() < profile.bashChance;
            }

            if (_bashPlanned && _self.CanBash && distance <= _self.ApproximateBashReach)
            {
                _bashPlanned = false;
                if (_self.TryStartBash())
                {
                    _defending = false;
                    BashesStarted++;
                    AttacksStarted++;
                    _nextAttackAt = Time.time + Range(profile.attackInterval) * 0.5f;
                    return;
                }
            }

            // A guard it cannot bash open: decide once per guard whether to close in and kick it.
            if (!_self.CanBash && opponent.IsBlocking && !_kickDecided && distance <= OwnReach + 0.5f)
            {
                _kickDecided = true;
                _kickPlanned = Roll() < profile.kickChance;
            }

            if (_kickPlanned && distance <= _self.ApproximateKickReach - 0.2f)
            {
                _kickPlanned = false;
                if (_self.TryStartKick())
                {
                    _defending = false;
                    KicksStarted++;
                    AttacksStarted++;
                    _nextAttackAt = Time.time + Range(profile.attackInterval) * 0.5f;
                    return;
                }
            }

            if (_defending || _kickPlanned || _bashPlanned)
            {
                return;
            }

            bool swingReaches = distance <= _self.ApproximateReach + 0.05f;
            bool thrustReaches = _self.CanThrust && distance <= _self.ApproximateThrustReach - 0.1f;
            if (!swingReaches && !thrustReaches)
            {
                return;
            }

            // A hooking axe turns a raised shield into an opening: hit it and drag it aside.
            bool hookable = _self.Weapon.HooksShield && opponent.ShieldActive && opponent.IsBlocking;
            bool opening = _self.CanRiposte || opponent.CurrentPhase == MeleeCombatant.Phase.Recovery || opponent.IsStunned || opponent.IsDrawing || hookable;
            bool punish = false;
            if (opening && !_punishDecided)
            {
                _punishDecided = true;
                punish = Roll() < profile.punishChance;
            }

            if (!punish && Time.time < _nextAttackAt)
            {
                return;
            }

            float thrustOdds = Mathf.Max(profile.thrustChance, _self.Weapon.ThrustPreference) * (_lastBlockedThrust ? 0.4f : 1f);
            thrustOdds = Mathf.Min(thrustOdds * ThrustAdvantage, Mathf.Max(thrustOdds, 0.9f));
            bool thrust = thrustReaches && (!swingReaches || Roll() < thrustOdds);
            SwingDirection direction = PickDirection();
            if (thrust ? _self.TryStartThrust() : _self.TryStartAttack(direction))
            {
                AttacksStarted++;
                PickHeight(thrust);
                if (thrust)
                {
                    ThrustsStarted++;
                }
                else
                {
                    _lastDirection = direction;
                }

                _nextAttackAt = Time.time + Range(profile.attackInterval);
                _feintAt = !punish && Roll() < profile.feintChance
                    ? Time.time + _self.CurrentWindupTime * Mathf.Lerp(0.35f, 0.6f, Roll())
                    : float.PositiveInfinity;
            }
        }

        private SwingDirection PickDirection()
        {
            float total = 0f;
            for (int i = 0; i < Directions.Length; i++)
            {
                total += Weight(i);
            }

            float pick = Roll() * total;
            for (int i = 0; i < Directions.Length; i++)
            {
                pick -= Weight(i);
                if (pick <= 0f)
                {
                    return Directions[i];
                }
            }

            return SwingDirection.Left;
        }

        private float Weight(int i)
        {
            SwingDirection d = Directions[i];
            float w = DirectionWeights[i];
            if (d == _lastDirection)
            {
                w *= 0.35f; // vary the rhythm
            }

            if (_lastBlockedDirection.HasValue && d == _lastBlockedDirection.Value)
            {
                w *= 0.2f; // that one was just read
            }

            return w;
        }

        private float Roll() => (float)_rng.NextDouble();

        private float Range(Vector2 range) => Mathf.Lerp(range.x, range.y, Roll());
    }
}
