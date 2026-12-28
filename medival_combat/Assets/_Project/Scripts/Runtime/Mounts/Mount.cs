using System;
using System.Collections.Generic;
using MedievalCombat.Combat;
using UnityEngine;

namespace MedievalCombat.Mounts
{
    /// <summary>
    /// An animal to ride: its own body, hit points and hit zones, apart from its rider's. The
    /// rider is not its child: he follows the saddle (see <see cref="Rider"/>), so a blow that
    /// lands on one never counts for the other.
    /// </summary>
    [DefaultExecutionOrder(25)] // after MountMotor
    [RequireComponent(typeof(Health), typeof(MountMotor), typeof(MountBody))]
    public sealed partial class Mount : MonoBehaviour
    {
        [Tooltip("The bone the rider sits on, turned and moved by the gait.")]
        [SerializeField] private Transform saddle;
        [Tooltip("The solid body people and other mounts bump into. Blades look for the hit zones.")]
        [SerializeField] private Collider bulk;

        private static readonly List<Mount> Everyone = new List<Mount>();

        private Vector3 _saddleAtRest;       // in the tilting model's space
        private Quaternion _saddleTurnAtRest;

        /// <summary>Every mount in the world, dead ones too.</summary>
        public static IReadOnlyList<Mount> All => Everyone;

        public Health Health { get; private set; }
        public MountMotor Motor { get; private set; }
        public MountBody Body { get; private set; }
        public MountDefinition Definition => Motor.Definition;
        /// <summary>Whoever is in the saddle, or null.</summary>
        public Rider Rider { get; private set; }
        public bool IsDead => Health.IsDead;

        private readonly Beat _own = new Beat();

        /// <summary>How often it moves on: along with its rider.</summary>
        internal Beat Beat => Rider != null ? Rider.Beat : _own;
        public Collider Bulk => bulk;
        public Vector3 Velocity => IsDead ? Vector3.zero : Motor.Velocity;

        /// <summary>The saddle as the gait has it this moment: where, and which way the animal's body lies (its nose along +Z).</summary>
        public Pose Saddle
        {
            get
            {
                Quaternion turn = saddle.rotation * Quaternion.Inverse(_saddleTurnAtRest);
                return new Pose(saddle.position, turn);
            }
        }

        /// <summary>
        /// The saddle with only some of the gait's rise and fall: what the rider's eyes ride on.
        /// </summary>
        public Vector3 QuietSaddle
        {
            get
            {
                Transform tilt = Body.Tilt;
                Vector3 still = tilt.TransformPoint(_saddleAtRest);
                return Vector3.Lerp(still, saddle.position, IsDead ? 1f : Definition.ViewBob);
            }
        }

        private void Awake()
        {
            Health = GetComponent<Health>();
            Motor = GetComponent<MountMotor>();
            Body = GetComponent<MountBody>();
            // The prefab stands in its rest pose.
            _saddleAtRest = Body.Tilt.InverseTransformPoint(saddle.position);
            _saddleTurnAtRest = Quaternion.Inverse(Body.Tilt.rotation) * saddle.rotation;
            if (bulk != null)
            {
                Physics.IgnoreCollision(GetComponent<CharacterController>(), bulk, true);
            }

            FindNeck();
        }

        private void OnEnable()
        {
            Everyone.Add(this);
            Health.Damaged += OnDamaged;
            Health.Died += OnDied;
        }

        private void OnDisable()
        {
            Everyone.Remove(this);
            Health.Damaged -= OnDamaged;
            Health.Died -= OnDied;
        }

        internal void Take(Rider rider)
        {
            Rider = rider;
            _own.Every = 1; // from now on it goes by his
        }

        internal void Lose(Rider rider)
        {
            if (Rider == rider)
            {
                Rider = null;
                Motor.Steer(0f, 0f, false); // it runs out and stands
            }
        }

        private void OnDamaged(Health health, HitInfo hit)
        {
            if (!health.IsDead)
            {
                Body.ShowBlow();
            }
        }

        private void OnDied(Health health, HitInfo hit)
        {
            Vector3 carried = Motor.Velocity;
            Body.ShowDeath();
            Motor.Halt();
            if (bulk != null)
            {
                bulk.enabled = false;
            }

            if (Rider != null)
            {
                Rider.Fall(hit, carried);
            }
        }

        /// <summary>
        /// Where a rider gets off: on the ground beside it, where there is room; his nearer side first.
        /// </summary>
        public bool TryFindPlaceBeside(Vector3 nearer, out Vector3 place)
        {
            float first = Vector3.Dot(nearer - transform.position, transform.right) >= 0f ? 1f : -1f;
            float out_ = Definition.Width * 0.5f + 0.55f;
            foreach (Vector3 way in new[] { transform.right * first, transform.right * -first, -transform.forward * 1.6f })
            {
                Vector3 beside = transform.position + way * out_;
                if (MountGround.Below(beside, out Vector3 ground, 1.2f, 2f) && HasRoom(ground))
                {
                    place = ground;
                    return true;
                }
            }

            place = transform.position;
            return false;
        }

        private static readonly Collider[] Around = new Collider[16];

        private bool HasRoom(Vector3 ground)
        {
            int count = Physics.OverlapCapsuleNonAlloc(ground + Vector3.up * 0.55f, ground + Vector3.up * 1.5f, 0.3f, Around,
                Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore);
            for (int i = 0; i < count; i++)
            {
                bool mine = Around[i].transform.IsChildOf(transform) || (Rider != null && Around[i].transform.IsChildOf(Rider.transform));
                if (!mine)
                {
                    return false;
                }
            }

            return true;
        }
    }
}
