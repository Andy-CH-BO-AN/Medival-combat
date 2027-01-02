using System.Collections.Generic;
using MedievalCombat.Characters;
using MedievalCombat.Combat;
using UnityEngine;

namespace MedievalCombat.AI
{
    /// <summary>
    /// Mob retaliation AI for the people of the towns: bare-handed, or with what a guard carries.
    /// Villagers stand peacefully at their spawn spots until any villager in the same town is
    /// struck by a non-villager attacker. From then on everybody he comes near to (see
    /// TownVillagerBrain.Grudge.cs) raises his fists or draws, closes in with staggered angular
    /// spacing, and fights back (hooks, jabs, kicks and brief forearm blocks) without harming the others.
    /// </summary>
    [RequireComponent(typeof(MeleeCombatant), typeof(FirstPersonMotor), typeof(Health))]
    public sealed partial class TownVillagerBrain : MonoBehaviour
    {
        [Tooltip("When raiders strike somebody, villagers within this radius of either join the brawl (metres).")]
        [SerializeField, Min(1f)] private float aggroRadius = 45f;
        [SerializeField, Min(10f)] private float turnSpeed = 300f;
        [Tooltip("Height above the target's feet to aim at.")]
        [SerializeField] private float aimHeight = 1.25f;
        [Tooltip("Preferred circling ring distance around the target (min, max metres).")]
        [SerializeField] private Vector2 ringDistanceRange = new Vector2(1.25f, 1.55f);
        [Tooltip("Spacing distance kept from neighboring provoked villagers (metres).")]
        [SerializeField, Min(0.2f)] private float neighborSpacing = 0.95f;
        [Tooltip("Seconds between unarmed attacks (min, max).")]
        [SerializeField] private Vector2 attackInterval = new Vector2(0.55f, 1.15f);
        [SerializeField, Range(0f, 1f)] private float defendChance = 0.4f;
        [SerializeField, Range(0f, 1f)] private float kickAgainstBlockChance = 0.65f;
        [SerializeField, Range(0f, 1f)] private float kickMixupChance = 0.18f;
        [SerializeField, Range(0f, 0.5f)] private float blockLinger = 0.12f;
        [SerializeField, Range(0.1f, 1f)] private float maxBlockHold = 0.45f;

        private static readonly List<TownVillagerBrain> Active = new List<TownVillagerBrain>();

        private static readonly SwingDirection[] HookDirections =
        {
            SwingDirection.Left,
            SwingDirection.Right,
            SwingDirection.DownLeft,
            SwingDirection.DownRight,
            SwingDirection.UpLeft,
            SwingDirection.UpRight,
        };

        private MeleeCombatant _self;
        private FirstPersonMotor _motor;
        private Health _health;
        private HitReactions _reactions;
        private System.Random _rng;

        private Transform _townScope;
        private int _slotIndex;
        private int _totalSlots = 1;
        private float _ringRadius = 1.35f;
        private float _orbitAngle;
        private float _orbitDir = 1f;

        private Health _targetHealth;
        private MeleeCombatant _targetCombatant;

        private bool _targetWasThreatening;
        private bool _defenseDecided;
        private bool _defending;
        private bool _backstepping;
        private float _blockStartedAt;
        private float _lowerBlockAt = float.PositiveInfinity;

        private float _nextAttackAt;
        private float _nextOrbitFlipAt;
        private SwingDirection _lastHook = SwingDirection.Left;

        /// <summary>How long the town stays roused after its enemy is down: less than the 3 s until a player is back on their feet.</summary>
        private const float CalmAfter = 2f;
        /// <summary>Whoever keeps his place fights a robber as near as this, and lets him go when he is so far away again (m).</summary>
        private const float AtHisThroat = 4f, LetsHimGo = 7f;
        private Vector3 _homeAt;
        private Quaternion _homeFacing;
        private float _wonAt = float.PositiveInfinity;
        private bool _returning;
        private bool _homing;
        private bool _armed;
        private bool _holdPost;

        /// <summary>What to do in peace instead of standing at home; home is then wherever the fight broke out.</summary>
        public System.Action<float> Errand { get; set; }

        /// <summary>He keeps out of a fight that goes on: only he himself, struck, and those right beside him hit back.</summary>
        public bool TakesShelter { get; set; }
        private const float ShelterRadius = 5f;

        public bool IsProvoked { get; private set; }
        public bool IsArmed => _armed;
        public bool HoldsPost => _holdPost;
        public Transform Target { get; private set; }
        public int AttacksStarted { get; private set; }
        public int KicksStarted { get; private set; }
        public int BlocksStarted { get; private set; }

        /// <summary>Wires town scope, ring slot and deterministic RNG seed when spawned at runtime.</summary>
        public void Configure(Transform townScope, int slotIndex, int totalSlots, int seed)
        {
            _townScope = townScope;
            _homeAt = transform.position;
            _homeFacing = transform.rotation;
            _slotIndex = Mathf.Max(0, slotIndex);
            _totalSlots = Mathf.Max(1, totalSlots);
            _rng = seed != 0 ? new System.Random(seed) : new System.Random();
            _ringRadius = Mathf.Lerp(ringDistanceRange.x, ringDistanceRange.y, Roll());
            _orbitAngle = (_slotIndex / (float)_totalSlots) * Mathf.PI * 2f;
            _orbitDir = (slotIndex & 1) == 0 ? 1f : -1f;

            if (!IsProvoked)
            {
                SetWeaponRigVisible(false);
            }
        }

        /// <summary>A trained man with a weapon: he keeps its length away, parries more and strikes less wildly.</summary>
        public void StandGuard(bool holdPost = false)
        {
            _armed = true;
            _holdPost = holdPost;
            defendChance = 0.65f;
            kickMixupChance = 0.08f;
            maxBlockHold = 0.8f;
            attackInterval = _self.HasBow ? new Vector2(0.9f, 1.8f) : new Vector2(0.8f, 1.5f);
            if (_self.HasBow)
            {
                aggroRadius = Mathf.Max(aggroRadius, holdPost ? 65f : 50f);
            }

            _ringRadius = Mathf.Max(_ringRadius, Mathf.Max(_self.ApproximateReach, _self.ApproximateThrustReach) + 0.35f);
            SetWeaponRigVisible(true);
        }

        /// <summary>
        /// The road before him is kept clear for a race: he leaves robbers to those who meet them, unless one comes right up to him.
        /// Whoever else strikes one of the town still has all of it against him.
        /// </summary>
        public bool KeepsPlace { get; set; }

        /// <summary>He does not leave his place for this one, who is a robber and not at his throat.</summary>
        private bool LeavesAlone(MeleeCombatant robber, float within) =>
            KeepsPlace && robber != null && robber.Side == Sides.Raiders && (robber.transform.position - transform.position).sqrMagnitude > within * within;

        /// <summary>Where he stands when nothing is going on.</summary>
        public void SetHome(Vector3 at, Quaternion facing)
        {
            _homeAt = at;
            _homeFacing = facing;
            _returning = false;
            _homing = true;
        }

        /// <summary>Turns this villager hostile against <paramref name="attacker"/>.</summary>
        public void Provoke(Transform attacker)
        {
            if (attacker == null || _health == null || _health.IsDead)
            {
                return;
            }

            bool newlyProvoked = !IsProvoked || Target != attacker;
            IsProvoked = true;
            Target = attacker;
            _targetHealth = attacker.GetComponentInParent<Health>();
            _targetCombatant = attacker.GetComponentInParent<MeleeCombatant>();
            SetWeaponRigVisible(true);
            _self.Unsheathe();

            if (newlyProvoked)
            {
                _nextAttackAt = Time.time + Mathf.Lerp(0.15f, 0.55f, Roll());
                _nextOrbitFlipAt = Time.time + Mathf.Lerp(1.2f, 2.8f, Roll());
                ForgetWay();
            }
        }

        private void Awake()
        {
            _self = GetComponent<MeleeCombatant>();
            _motor = GetComponent<FirstPersonMotor>();
            _health = GetComponent<Health>();
            _reactions = GetComponent<HitReactions>();
            _rng = new System.Random();
            _ringRadius = Mathf.Lerp(ringDistanceRange.x, ringDistanceRange.y, Roll());
            _self.Side = Sides.Townsfolk;
            SetWeaponRigVisible(false);
        }

        private void OnEnable()
        {
            Active.Add(this);
            if (_health != null)
            {
                _health.Damaged += OnHealthDamaged;
                _health.Died += OnHealthDied;
            }
        }

        private void OnDisable()
        {
            Active.Remove(this);
            if (_health != null)
            {
                _health.Damaged -= OnHealthDamaged;
                _health.Died -= OnHealthDied;
            }
        }

        private void OnHealthDamaged(Health health, HitInfo hit) => AlertTown(hit.Attacker);

        private void OnHealthDied(Health health, HitInfo hit) => AlertTown(hit.Attacker);

        private void AlertTown(GameObject attackerObject)
        {
            if (attackerObject == null)
            {
                return;
            }

            // Ignore accidental hits from fellow villagers so the mob stays focused on the attacker.
            if (attackerObject.GetComponentInParent<TownVillagerBrain>() != null)
            {
                return;
            }

            Health attackerHealth = attackerObject.GetComponentInParent<Health>();
            if (attackerHealth != null && attackerHealth.IsDead)
            {
                return;
            }

            var attacker = attackerObject.GetComponentInParent<MeleeCombatant>();
            if (attackerHealth != null && attacker != null && attacker.Side == Sides.None) // no horse that has lost its rider
            {
                BearGrudge(attackerHealth);
                return;
            }

            Transform attackerRoot = attackerHealth != null ? attackerHealth.transform : attackerObject.transform;
            Vector3 victimPos = transform.position;
            Vector3 attackerPos = attackerRoot.position;

            for (int i = 0; i < Active.Count; i++)
            {
                TownVillagerBrain villager = Active[i];
                if (villager == null || villager._townScope != _townScope || villager._health.IsDead || villager.LeavesAlone(attacker, AtHisThroat))
                {
                    continue;
                }

                float radius = villager.TakesShelter ? ShelterRadius : Mathf.Max(aggroRadius, villager.aggroRadius);
                float maxDistSq = radius * radius;
                Vector3 pos = villager.transform.position;
                if ((pos - victimPos).sqrMagnitude <= maxDistSq || (pos - attackerPos).sqrMagnitude <= maxDistSq)
                {
                    villager.Provoke(attackerRoot);
                }
            }
        }

        private void Update()
        {
            if (!_health.IsDead)
            {
                MindArrows();
            }

            if (!IsProvoked)
            {
                LookAbout();
            }

            if (!IsProvoked)
            {
                GoHome(Time.deltaTime);
                return;
            }

            bool incapacitated = _health.IsDead
                || (_reactions != null && (_reactions.IsDown || _reactions.IsStaggered));
            bool targetGone = Target == null || (_targetHealth != null && _targetHealth.IsDead);
            if (incapacitated || targetGone)
            {
                _motor.SetMoveInput(Vector2.zero, false);
                LowerBlock();
                if (_self.IsDrawing)
                {
                    _self.CancelDraw();
                }

                StopMount();
                if (targetGone && !incapacitated)
                {
                    _wonAt = Mathf.Min(_wonAt, Time.time);
                    if (Time.time > _wonAt + CalmAfter)
                    {
                        Calm();
                    }
                }

                return;
            }

            _wonAt = float.PositiveInfinity;
            if (LeavesAlone(_targetCombatant, LetsHimGo))
            {
                Calm();
                return;
            }

            float dt = Time.deltaTime;
            WatchTarget(dt);
            if (_self.Ride != null)
            {
                FaceMounted(dt);
                RideInCombat(dt);
                if (_self.HasBow)
                {
                    Shoot();
                }
                else
                {
                    AttackMounted();
                }

                return;
            }

            Face(dt);
            if (_self.HasBow)
            {
                MoveAsArcher(dt);
                Shoot();
                return;
            }

            UpdateDefense();
            Move(dt);
            Attack();
        }

        /// <summary>He forgets at once whom he was after.</summary>
        public void Forgive()
        {
            if (IsProvoked)
            {
                Calm();
                _returning = false;
            }
        }

        private void Calm()
        {
            IsProvoked = false;
            Target = null;
            _targetHealth = null;
            _targetCombatant = null;
            _targetKnown = false;
            _wonAt = float.PositiveInfinity;
            ForgetWay();
            if (_self.IsDrawing)
            {
                _self.CancelDraw();
            }

            StopMount();
            _returning = Errand == null || (_self.Ride == null && !TakesShelter); // from there his errand finds the way
            _self.Sheathe();
            SetWeaponRigVisible(false);
        }

        /// <summary>Walks back to where they stood before the fight, and turns the way they faced.</summary>
        private void GoHome(float dt)
        {
            if (_townScope == null || _health.IsDead)
            {
                _motor.SetMoveInput(Vector2.zero, false);
                StopMount();
                return;
            }

            if (Errand != null && !_returning)
            {
                _homeAt = transform.position;
                _homeFacing = transform.rotation;
                Errand(dt);
                return;
            }

            if (_self.Ride != null)
            {
                StopMount();
                return;
            }

            Vector3 to = _homeAt - transform.position;
            if (GoesRound || to.sqrMagnitude > NearHome * NearHome)
            {
                to = Toward(_homeAt) - transform.position;
            }

            to.y = 0f;
            // Pushed a little aside he stays there; but once he goes back he goes all the way, to where his work is.
            float off = GoesRound ? 1f : to.magnitude; // round a corner he is not there yet
            bool away = off > (_homing ? 0.12f : 0.5f);
            _homing = away;
            _returning &= away;
            Vector3 way = away ? to : _homeFacing * Vector3.forward;
            float yaw = Vector3.SignedAngle(transform.forward, way, Vector3.up);
            if (Mathf.Abs(yaw) > 1f)
            {
                _motor.AddLook(new Vector2(Mathf.Clamp(yaw, -160f * dt, 160f * dt), 0f));
            }

            _motor.SpeedScale = 1f;
            _motor.SetMoveInput(new Vector2(0f, away && Mathf.Abs(yaw) < 50f ? (off < 0.6f ? 0.18f : 0.45f) : 0f), false);
        }

        // ------------------------------------------------------------------ sensing & facing

        private Vector3 FlatToTarget()
        {
            Vector3 to = Target.position - transform.position;
            to.y = 0f;
            return to;
        }

        private void Face(float dt)
        {
            Vector3 aimPoint = _self.HasBow ? AimPoint() : Target.position + Vector3.up * aimHeight;
            if (GoesRound && !_self.HasBow)
            {
                // He looks where he goes, but not away from somebody who can strike him over a fence.
                float reach = _targetCombatant != null ? Mathf.Max(_targetCombatant.ApproximateReach, _targetCombatant.ApproximateThrustReach) : 0f;
                if (FlatToTarget().magnitude > Mathf.Max(_ringRadius, reach) + 1f)
                {
                    aimPoint = _round[0] + Vector3.up * aimHeight;
                }
            }

            Vector3 to = aimPoint - transform.position;
            to.y = 0f;
            if (to.sqrMagnitude < 1e-4f)
            {
                return;
            }

            float yaw = Vector3.SignedAngle(transform.forward, to, Vector3.up);
            yaw = Mathf.Clamp(yaw, -turnSpeed * dt, turnSpeed * dt);

            float pitchDelta = 0f;
            if (_self.ViewAnchor != null)
            {
                Vector3 aim = aimPoint - _self.ViewAnchor.position;
                float wanted = Mathf.Atan2(-aim.y, new Vector2(aim.x, aim.z).magnitude) * Mathf.Rad2Deg;
                pitchDelta = Mathf.Clamp(_motor.Pitch - wanted, -turnSpeed * dt, turnSpeed * dt);
            }

            _motor.AddLook(new Vector2(yaw, pitchDelta));
        }

        // ------------------------------------------------------------------ defense

        private void UpdateDefense()
        {
            if (_targetCombatant == null)
            {
                LowerBlock();
                return;
            }

            MeleeCombatant.Phase phase = _targetCombatant.CurrentPhase;
            bool attacking = phase == MeleeCombatant.Phase.Windup || phase == MeleeCombatant.Phase.Release;
            float threatReach = Mathf.Max(_targetCombatant.ApproximateReach, _targetCombatant.ApproximateThrustReach) + 0.65f;
            float distance = FlatToTarget().magnitude;
            bool threatening = attacking && distance <= threatReach;

            if (threatening && !_targetWasThreatening)
            {
                _defenseDecided = false;
                _backstepping = false;
            }

            _targetWasThreatening = threatening;

            if (threatening)
            {
                if (!_defenseDecided)
                {
                    _defenseDecided = true;
                    if (_targetCombatant.CurrentAttack == AttackKind.Kick || _targetCombatant.CurrentAttack == AttackKind.Bash)
                    {
                        _backstepping = Roll() < defendChance;
                    }
                    else if (Roll() < defendChance && _self.TryStartBlock())
                    {
                        _defending = true;
                        _blockStartedAt = Time.time;
                        _lowerBlockAt = float.PositiveInfinity;
                        BlocksStarted++;
                    }
                }

                if (_defending && Time.time >= _blockStartedAt + maxBlockHold)
                {
                    LowerBlock();
                }

                return;
            }

            _backstepping = false;
            if (_defending && float.IsPositiveInfinity(_lowerBlockAt))
            {
                _lowerBlockAt = Time.time + blockLinger;
            }

            if (_defending && (Time.time >= _lowerBlockAt || Time.time >= _blockStartedAt + maxBlockHold))
            {
                LowerBlock();
            }
        }

        private void LowerBlock()
        {
            if (_defending || _self.IsBlocking)
            {
                _self.EndBlock();
            }

            _defending = false;
            _lowerBlockAt = float.PositiveInfinity;
        }

        // ------------------------------------------------------------------ movement & swarm spacing

        private void Move(float dt)
        {
            if (_holdPost)
            {
                _motor.SetMoveInput(Vector2.zero, false);
                return;
            }

            _motor.SpeedScale = _self.MoveScale;
            Vector3 toTarget = FlatToTarget();
            float distance = toTarget.magnitude;

            if ((_self.IsAttacking && _self.CurrentAttack == AttackKind.Kick) || IsAboutToTakeUpBow)
            {
                _motor.SetMoveInput(Vector2.zero, false);
                return;
            }

            if (_backstepping)
            {
                _motor.SetMoveInput(new Vector2(0f, -0.85f), false);
                return;
            }

            if (Time.time >= _nextOrbitFlipAt)
            {
                _orbitDir = Roll() < 0.5f ? -1f : 1f;
                _nextOrbitFlipAt = Time.time + Mathf.Lerp(1.4f, 3.0f, Roll());
            }

            if (distance < 3.5f)
            {
                _orbitAngle += _orbitDir * 0.35f * dt;
            }

            // Step into punch range when ready to strike; otherwise hold a spaced circling ring.
            bool closingForStrike = !_defending && distance <= _ringRadius + 1.2f && Time.time >= _nextAttackAt - 0.35f;
            float strikeDistance = Mathf.Max(0.85f, Mathf.Max(_self.ApproximateReach, _self.ApproximateThrustReach) - 0.04f);
            float desiredRadius = closingForStrike ? strikeDistance : _ringRadius;

            Vector3 slotOffset = new Vector3(Mathf.Cos(_orbitAngle), 0f, Mathf.Sin(_orbitAngle)) * desiredRadius;
            Vector3 desiredPoint = Target.position + slotOffset;
            Vector3 next = Toward(Target.position);
            Vector3 toDesired = (GoesRound ? next : desiredPoint) - transform.position;
            toDesired.y = 0f;

            Vector3 moveWorld = Vector3.zero;
            if (toDesired.magnitude > 0.18f)
            {
                moveWorld = toDesired.normalized * Mathf.Clamp01(toDesired.magnitude / 0.65f);
            }
            else if (distance < 2.2f)
            {
                // Gentle tangent strafe so idle beats feel alive instead of frozen.
                Vector3 tangent = Vector3.Cross(Vector3.up, toTarget.normalized) * _orbitDir;
                moveWorld = tangent * 0.35f;
            }

            // Push away from nearby villagers so the mob spreads around the target instead of stacking.
            Vector3 separation = ComputeNeighborSeparation();
            moveWorld += separation * 1.15f;

            Vector2 localMove = new Vector2(
                Vector3.Dot(moveWorld, transform.right),
                Vector3.Dot(moveWorld, transform.forward));
            localMove = Vector2.ClampMagnitude(localMove, 1f);

            bool sprint = distance > 3.5f && localMove.y > 0.35f && !_defending;
            float scale = _self.IsBlocking ? 0.5f : 1f;
            _motor.SetMoveInput(localMove * scale, sprint);
        }

        private static readonly List<MeleeCombatant> Shoulders = new List<MeleeCombatant>();

        private Vector3 ComputeNeighborSeparation()
        {
            Vector3 push = Vector3.zero;
            float radiusSq = neighborSpacing * neighborSpacing;
            Vector3 mine = transform.position;
            Crowd.Near(mine, neighborSpacing, Shoulders);
            foreach (MeleeCombatant other in Shoulders)
            {
                if (other == _self || other.Side != _self.Side)
                {
                    continue;
                }

                Vector3 away = mine - other.transform.position;
                away.y = 0f;
                float sqr = away.sqrMagnitude;
                if (sqr > 1e-5f && sqr < radiusSq)
                {
                    float dist = Mathf.Sqrt(sqr);
                    push += (away / dist) * (1f - dist / neighborSpacing);
                }
            }

            return push;
        }

        // ------------------------------------------------------------------ offense

        private void Attack()
        {
            if (!_self.CanAttack || Time.time < _nextAttackAt)
            {
                return;
            }

            Vector3 toTarget = FlatToTarget();
            float distance = toTarget.magnitude;
            if (distance > 1e-3f && Vector3.Angle(transform.forward, toTarget) > 55f)
            {
                return;
            }

            bool targetBlocking = _targetCombatant != null && _targetCombatant.IsBlocking;
            float kickReach = _self.ApproximateKickReach - 0.08f;
            float punchReach = Mathf.Max(_self.ApproximateReach, _self.ApproximateThrustReach) + 0.15f;
            if (distance <= Mathf.Max(kickReach, punchReach) && IsBehindWall())
            {
                return;
            }

            // Kick a blocking target (or mix in an occasional kick) when in close range.
            if (distance <= kickReach && ((targetBlocking && Roll() < kickAgainstBlockChance) || (!_defending && Roll() < kickMixupChance)))
            {
                if (_self.TryStartKick())
                {
                    _defending = false;
                    KicksStarted++;
                    AttacksStarted++;
                    _nextAttackAt = Time.time + Range(attackInterval);
                    return;
                }
            }

            if (_defending || distance > punchReach)
            {
                return;
            }

            bool jab = _self.CanThrust && Roll() < 0.5f;
            bool started;
            if (jab)
            {
                started = _self.TryStartThrust();
            }
            else
            {
                SwingDirection dir = PickHookDirection();
                started = _self.TryStartAttack(dir);
                if (started)
                {
                    _lastHook = dir;
                }
            }

            if (started)
            {
                AttacksStarted++;
                _nextAttackAt = Time.time + Range(attackInterval);
            }
        }

        private SwingDirection PickHookDirection()
        {
            int idx = _rng.Next(HookDirections.Length);
            SwingDirection dir = HookDirections[idx];
            if (dir == _lastHook)
            {
                dir = HookDirections[(idx + 1) % HookDirections.Length];
            }

            return dir;
        }

        private void SetWeaponRigVisible(bool visible)
        {
            visible |= _armed || (_self != null && _self.HasScabbard); // a guard has his in hand in peace too, others at their side
            if (_self != null && _self.WeaponRig != null)
            {
                _self.WeaponRig.gameObject.SetActive(visible);
            }
        }

        private float Roll() => (float)_rng.NextDouble();

        private float Range(Vector2 range) => Mathf.Lerp(range.x, range.y, Roll());
    }
}
