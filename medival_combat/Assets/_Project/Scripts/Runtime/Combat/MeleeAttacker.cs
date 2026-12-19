using System;
using System.Collections.Generic;
using UnityEngine;

namespace MedievalCombat.Combat
{
    /// <summary>
    /// Swings a melee weapon procedurally and detects what the blade touches.
    ///
    /// Phases: Idle → Windup (blade moves to the wound-back pose) → Release (the blade sweeps
    /// through the arc; only now can it hit) → Recovery (back to the guard pose) → Idle.
    ///
    /// The weapon rig is a child of the view anchor, so swings follow where the attacker looks.
    /// Hit detection sweeps a capsule along the blade in small angular steps between frames,
    /// so fast swings cannot pass through thin targets. Each target is hit at most once per swing.
    ///
    /// Players and NPCs both call TryStartAttack; nothing here reads input.
    /// </summary>
    [DefaultExecutionOrder(100)]
    public sealed class MeleeAttacker : MonoBehaviour
    {
        public enum Phase
        {
            Idle,
            Windup,
            Release,
            Recovery,
        }

        [SerializeField] private WeaponDefinition weapon;
        [Tooltip("Eyes / camera anchor. Swings are computed in its space.")]
        [SerializeField] private Transform viewAnchor;
        [Tooltip("Child of the view anchor that holds the weapon model; this script poses it.")]
        [SerializeField] private Transform weaponRig;

        [Header("Pose (view space, metres)")]
        [SerializeField] private Vector3 shoulderPivot = new Vector3(0f, -0.12f, 0.05f);
        [SerializeField] private Vector3 guardGripPosition = new Vector3(0.24f, -0.34f, 0.36f);
        [SerializeField] private Vector3 guardBladeDirection = new Vector3(0.18f, 0.95f, 0.28f);

        [Header("Hit detection")]
        [SerializeField] private LayerMask hitMask = ~0;
        [Tooltip("Largest blade rotation between two overlap checks.")]
        [SerializeField, Range(0.5f, 10f)] private float maxSweepStepDegrees = 2f;

        private const int OverlapBufferSize = 32;
        private const int ContactSamples = 6;

        private readonly Collider[] _overlaps = new Collider[OverlapBufferSize];
        private readonly HashSet<Health> _hitThisSwing = new HashSet<Health>();
        private readonly Dictionary<Health, Candidate> _candidates = new Dictionary<Health, Candidate>();

        private float _phaseTime;
        private float _previousAngle;
        private Pose _blendFrom;
        private Pose _currentPose;

        public WeaponDefinition Weapon => weapon;
        public Phase CurrentPhase { get; private set; } = Phase.Idle;
        public SwingDirection CurrentDirection { get; private set; } = SwingDirection.Left;
        public bool CanAttack => CurrentPhase == Phase.Idle && weapon != null && viewAnchor != null;
        public bool IsAttacking => CurrentPhase != Phase.Idle;

        /// <summary>Raised for every landed hit, after the target's Health has been updated.</summary>
        public event Action<HitInfo, HitZone> HitLanded;
        public event Action<SwingDirection> SwingStarted;

        private readonly struct Candidate
        {
            public readonly HitZone Zone;
            public readonly Vector3 Point;
            public readonly float Distance;
            public readonly float RadiusFromPivot;

            public Candidate(HitZone zone, Vector3 point, float distance, float radiusFromPivot)
            {
                Zone = zone;
                Point = point;
                Distance = distance;
                RadiusFromPivot = radiusFromPivot;
            }
        }

        private void Awake()
        {
            _currentPose = GuardPose();
            ApplyPose(_currentPose);
        }

        /// <summary>Wires the attacker from code (tests, spawned NPCs).</summary>
        public void Configure(WeaponDefinition weaponDefinition, Transform view, Transform rig = null)
        {
            weapon = weaponDefinition;
            viewAnchor = view;
            weaponRig = rig;
            _currentPose = GuardPose();
            ApplyPose(_currentPose);
        }

        public bool TryStartAttack(SwingDirection direction)
        {
            if (!CanAttack)
            {
                return false;
            }

            CurrentDirection = direction;
            CurrentPhase = Phase.Windup;
            _phaseTime = 0f;
            _blendFrom = _currentPose;
            _hitThisSwing.Clear();
            SwingStarted?.Invoke(direction);
            return true;
        }

        private void LateUpdate() => Tick(Time.deltaTime);

        private void Tick(float dt)
        {
            if (weapon == null || viewAnchor == null)
            {
                return;
            }

            _phaseTime += dt;
            Vector2 travel = CurrentDirection.ToVector();

            switch (CurrentPhase)
            {
                case Phase.Idle:
                    _currentPose = GuardPose();
                    break;

                case Phase.Windup:
                {
                    float t = _phaseTime / weapon.WindupTime;
                    Pose windupPose = SwingMath.GripPose(travel, weapon.WindupAngle, shoulderPivot, weapon.Reach);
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
                    Sweep(travel, _previousAngle, angle, dt);
                    _previousAngle = angle;
                    _currentPose = SwingMath.GripPose(travel, angle, shoulderPivot, weapon.Reach);
                    if (t >= 1f)
                    {
                        EnterPhase(Phase.Recovery);
                        _blendFrom = _currentPose;
                    }

                    break;
                }

                case Phase.Recovery:
                {
                    float t = _phaseTime / weapon.RecoveryTime;
                    _currentPose = SwingMath.Blend(_blendFrom, GuardPose(), SwingMath.SmoothStep01(t));
                    if (t >= 1f)
                    {
                        EnterPhase(Phase.Idle);
                    }

                    break;
                }
            }

            ApplyPose(_currentPose);
        }

        private void EnterPhase(Phase phase)
        {
            CurrentPhase = phase;
            _phaseTime = 0f;
        }

        private Pose GuardPose()
        {
            return new Pose(guardGripPosition, Quaternion.LookRotation(guardBladeDirection, Vector3.forward));
        }

        private void ApplyPose(Pose pose)
        {
            if (weaponRig != null)
            {
                weaponRig.SetLocalPositionAndRotation(pose.position, pose.rotation);
            }
        }

        // ------------------------------------------------------------------ hit detection

        private void Sweep(Vector2 travel, float fromAngle, float toAngle, float dt)
        {
            float delta = toAngle - fromAngle;
            if (Mathf.Approximately(delta, 0f) || dt <= 0f)
            {
                return;
            }

            float angularSpeed = Mathf.Abs(delta) * Mathf.Deg2Rad / dt;
            int steps = Mathf.Max(1, Mathf.CeilToInt(Mathf.Abs(delta) / maxSweepStepDegrees));

            for (int step = 1; step <= steps; step++)
            {
                float angle = Mathf.Lerp(fromAngle, toAngle, step / (float)steps);
                CheckBladeAt(travel, angle, angularSpeed);
            }
        }

        private void CheckBladeAt(Vector2 travel, float angle, float angularSpeed)
        {
            Vector3 blade = SwingMath.BladeDirection(travel, angle);
            float startRadius = weapon.Reach + weapon.BladeStart;
            float endRadius = weapon.Reach + weapon.BladeEnd;
            Vector3 baseWorld = viewAnchor.TransformPoint(shoulderPivot + blade * startRadius);
            Vector3 tipWorld = viewAnchor.TransformPoint(shoulderPivot + blade * endRadius);

            int count = Physics.OverlapCapsuleNonAlloc(baseWorld, tipWorld, weapon.BladeRadius, _overlaps, hitMask,
                QueryTriggerInteraction.Collide);
            if (count == 0)
            {
                return;
            }

            _candidates.Clear();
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

                ClosestContact(other, baseWorld, tipWorld, startRadius, endRadius, out Vector3 point, out float distance,
                    out float radius);
                if (!_candidates.TryGetValue(owner, out Candidate best) || distance < best.Distance)
                {
                    _candidates[owner] = new Candidate(zone, point, distance, radius);
                }
            }

            Vector3 travelWorld = viewAnchor.TransformDirection(SwingMath.EdgeDirection(travel, angle)).normalized;
            foreach (KeyValuePair<Health, Candidate> pair in _candidates)
            {
                Land(pair.Key, pair.Value, travelWorld, angularSpeed * pair.Value.RadiusFromPivot);
            }
        }

        private static void ClosestContact(Collider other, Vector3 baseWorld, Vector3 tipWorld, float startRadius,
            float endRadius, out Vector3 point, out float distance, out float radiusFromPivot)
        {
            point = tipWorld;
            distance = float.PositiveInfinity;
            radiusFromPivot = endRadius;
            for (int s = 0; s < ContactSamples; s++)
            {
                float u = s / (float)(ContactSamples - 1);
                Vector3 onBlade = Vector3.Lerp(baseWorld, tipWorld, u);
                Vector3 onTarget = other.ClosestPoint(onBlade);
                float d = (onTarget - onBlade).sqrMagnitude;
                if (d < distance)
                {
                    distance = d;
                    point = onTarget;
                    radiusFromPivot = Mathf.Lerp(startRadius, endRadius, u);
                }
            }
        }

        private void Land(Health owner, Candidate candidate, Vector3 travelWorld, float contactSpeed)
        {
            BodyZone zone = candidate.Zone.Zone;
            float speedFactor = weapon.SpeedFactor(contactSpeed);
            var hit = new HitInfo(zone, DamageRules.Damage(zone, weapon.CutDamage, speedFactor), DamageRules.IsLethal(zone),
                candidate.Point, travelWorld, contactSpeed, gameObject, weapon);

            _hitThisSwing.Add(owner);
            owner.ApplyHit(hit);
            HitLanded?.Invoke(hit, candidate.Zone);
        }

        private void OnDrawGizmosSelected()
        {
            if (weapon == null || viewAnchor == null || CurrentPhase != Phase.Release)
            {
                return;
            }

            Vector3 blade = SwingMath.BladeDirection(CurrentDirection.ToVector(), _previousAngle);
            Gizmos.color = Color.red;
            Gizmos.DrawLine(viewAnchor.TransformPoint(shoulderPivot + blade * (weapon.Reach + weapon.BladeStart)),
                viewAnchor.TransformPoint(shoulderPivot + blade * (weapon.Reach + weapon.BladeEnd)));
        }
    }
}
