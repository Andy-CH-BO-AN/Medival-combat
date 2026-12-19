using UnityEngine;

namespace MedievalCombat.Combat
{
    /// <summary>
    /// A practice opponent that never defends: it turns to face the target and, when in reach,
    /// swings at it every couple of seconds from a random direction. Its windup is the telegraph
    /// the player learns to block or parry. The real duelling AI is M3.
    /// </summary>
    [RequireComponent(typeof(MeleeCombatant))]
    public sealed class SparringPartner : MonoBehaviour
    {
        [Tooltip("Who to attack. Empty: the player (the object with PlayerCombatInput).")]
        [SerializeField] private Transform target;
        [Tooltip("Height above the target's feet to aim at.")]
        [SerializeField] private float aimHeight = 1.3f;
        [Tooltip("Attacks only when the target's eyes are this close (metres, horizontal).")]
        [SerializeField, Min(0.5f)] private float attackRange = 1.6f;
        [Tooltip("Notices the target within this distance and turns towards it.")]
        [SerializeField, Min(0.5f)] private float awarenessRange = 8f;
        [SerializeField] private Vector2 attackInterval = new Vector2(1.4f, 2.6f);
        [SerializeField, Min(1f)] private float turnSpeed = 240f;
        [Tooltip("Only swings once it faces the target within this angle, so the windup reads clearly.")]
        [SerializeField, Range(1f, 90f)] private float attackFacingAngle = 20f;
        [SerializeField] private SwingDirection[] directions =
        {
            SwingDirection.Left, SwingDirection.Right, SwingDirection.Down,
            SwingDirection.DownLeft, SwingDirection.DownRight,
        };

        private MeleeCombatant _combatant;
        private Rigidbody _body;
        private HitReactions _reactions;
        private float _nextAttackTime;

        public Transform Target
        {
            get => target;
            set => target = value;
        }

        public Vector2 AttackInterval
        {
            get => attackInterval;
            set => attackInterval = value;
        }

        private void Awake()
        {
            _combatant = GetComponent<MeleeCombatant>();
            _body = GetComponent<Rigidbody>();
            _reactions = GetComponent<HitReactions>();
        }

        private void Start()
        {
            if (target == null)
            {
                PlayerCombatInput player = FindAnyObjectByType<PlayerCombatInput>();
                target = player != null ? player.transform : null;
            }

            ScheduleNextAttack();
        }

        private void Update()
        {
            // On the ground or getting up the body belongs to the ragdoll and the get-up blend.
            bool down = _reactions != null && _reactions.IsDown;
            if (target == null || _combatant.IsDead || _combatant.ViewAnchor == null || down)
            {
                return;
            }

            Vector3 toTarget = target.position - transform.position;
            toTarget.y = 0f;
            float distance = toTarget.magnitude;
            if (distance > awarenessRange || distance < 1e-3f)
            {
                return;
            }

            TurnTowards(toTarget);
            AimAt(target.position + Vector3.up * aimHeight);

            bool facing = Vector3.Angle(transform.forward, toTarget) <= attackFacingAngle;
            if (facing && distance <= attackRange && Time.time >= _nextAttackTime && _combatant.CanAttack)
            {
                _combatant.TryStartAttack(directions[Random.Range(0, directions.Length)]);
                ScheduleNextAttack();
            }
        }

        private void TurnTowards(Vector3 flatDirection)
        {
            // Only while upright: a toppled dummy (dynamic body) is left to physics.
            if (_body != null && !_body.isKinematic)
            {
                return;
            }

            Quaternion goal = Quaternion.LookRotation(flatDirection, Vector3.up);
            Quaternion next = Quaternion.RotateTowards(transform.rotation, goal, turnSpeed * Time.deltaTime);
            if (_body != null)
            {
                _body.MoveRotation(next);
            }

            transform.rotation = next;
        }

        private void AimAt(Vector3 point)
        {
            Transform eye = _combatant.ViewAnchor;
            Vector3 local = transform.InverseTransformDirection(point - eye.position);
            float pitch = -Mathf.Atan2(local.y, new Vector2(local.x, local.z).magnitude) * Mathf.Rad2Deg;
            eye.localRotation = Quaternion.Euler(Mathf.Clamp(pitch, -60f, 60f), 0f, 0f);
        }

        private void ScheduleNextAttack()
        {
            _nextAttackTime = Time.time + Random.Range(attackInterval.x, attackInterval.y);
        }
    }
}
