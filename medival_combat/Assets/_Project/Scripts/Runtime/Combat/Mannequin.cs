using System;
using System.Collections.Generic;
using MedievalCombat.Characters;
using UnityEngine;

namespace MedievalCombat.Combat
{
    /// <summary>
    /// A jointed primitive body (11 bones, each a Rigidbody with a CharacterJoint to its parent).
    ///
    /// Standing, every bone is kinematic and posed here: the authored stand pose, a walk cycle
    /// driven by how fast the root moves, a lean away from the last blow, and the right arm
    /// reaching for the weapon grip (two-bone IK).
    /// Knocked down or killed, the bones go dynamic (ragdoll) with the upper body thrown along the
    /// push, so the body topples the way it was hit; dead hands drop what they hold. Getting up blends every bone from where it
    /// lies back to the stand pose, with the root moved to where the pelvis landed.
    /// On a character with a CharacterController (the player) the bones never collide with it,
    /// and getting up teleports the controller. Built by <see cref="MannequinFactory"/>.
    /// </summary>
    [DefaultExecutionOrder(110)] // after MeleeCombatant (100) has posed the weapon this frame
    public sealed partial class Mannequin : MonoBehaviour
    {
        [SerializeField] private Rigidbody pelvis;
        [SerializeField] private Rigidbody chest;
        [SerializeField] private Rigidbody head;
        [SerializeField] private Rigidbody upperArmLeft;
        [SerializeField] private Rigidbody forearmLeft;
        [SerializeField] private Rigidbody upperArmRight;
        [SerializeField] private Rigidbody forearmRight;
        [SerializeField] private Rigidbody thighLeft;
        [SerializeField] private Rigidbody shinLeft;
        [SerializeField] private Rigidbody thighRight;
        [SerializeField] private Rigidbody shinRight;
        [Tooltip("Where the right hand closes: a child of the right forearm.")]
        [SerializeField] private Transform handRight;

        [Tooltip("Where the elbow points while reaching for the grip (root space, from the shoulder).")]
        [SerializeField] private Vector3 elbowHint = new Vector3(0.6f, -0.6f, -0.4f);

        [Header("Walk cycle")]
        [Tooltip("Ground covered by one full cycle (two steps), metres.")]
        [SerializeField, Min(0.2f)] private float strideLength = 1.3f;
        [SerializeField, Range(0f, 60f)] private float legSwingDegrees = 28f;
        [Tooltip("How far the right thigh swings up in a front kick, and how far the knee chambers first.")]
        [SerializeField, Range(0f, 120f)] private float kickThighDegrees = 85f;
        [SerializeField, Range(0f, 150f)] private float kickKneeDegrees = 100f;
        [SerializeField, Range(0f, 90f)] private float kneeBendDegrees = 40f;
        [Tooltip("Speed (m/s) at which the swing reaches its full size.")]
        [SerializeField, Min(0.1f)] private float fullSwingSpeed = 3f;

        private Rigidbody[] _bones;
        private int _standingLayer;
        private int _limpLayer;
        private Pose[] _stand;
        private Pose[] _getUpFrom;
        private MeleeCombatant _combatant;
        private Transform _weaponHome;
        private Transform _shieldHome;
        private readonly List<DroppedGear> _dropped = new List<DroppedGear>();
        private float _upperArmLength;
        private float _forearmLength;

        private Vector3 _leanAxis;
        private float _leanDegrees;
        private float _leanStart = float.NegativeInfinity;
        private float _leanSeconds = 1f;

        private Vector3 _lastRootPosition;
        private Vector3 _gaitVelocity;
        private float _gaitPhase;

        private float _getUpStart;
        private float _getUpSeconds;

        public bool IsLimp { get; private set; }
        public bool IsGettingUp { get; private set; }
        public Rigidbody Pelvis => pelvis;
        public Rigidbody Head => head;
        public Rigidbody Chest => chest;
        public Transform HandRight => handRight;

        /// <summary>The eyes, standing or lying (where a first-person view belongs).</summary>
        public Vector3 Eyes => head.transform.TransformPoint(MannequinFactory.EyesInHead);

        /// <summary>Centre of the head, standing or lying.</summary>
        public Vector3 HeadCenter
        {
            get
            {
                return head.TryGetComponent(out SphereCollider skull) ? head.transform.TransformPoint(skull.center) : head.transform.position;
            }
        }
        public int BoneCount => _bones?.Length ?? 0;
        /// <summary>Current lean of the chest away from the stand pose, in degrees.</summary>
        public float CurrentLeanDegrees => _leanDegrees * LeanEnvelope(Time.time - _leanStart);

        /// <summary>The axis the current lean turns about (world), see <see cref="Lean"/>.</summary>
        public Vector3 LeanAxis => transform.TransformDirection(_leanAxis);

        /// <summary>How fast the body is walking (root's local space, smoothed), metres per second.</summary>
        public Vector3 GaitVelocity => _gaitVelocity;

        public Rigidbody[] Bones => _bones;

        public event Action<Mannequin> StoodUp;

        // ------------------------------------------------------------------ setup

        /// <summary>The foot (sole) below the knee along the shin, metres.</summary>
        private const float FootBelowKnee = 0.42f;

        /// <summary>How fast a limp limb's turning dies away (1/s): flesh does not swing on like a chain.</summary>
        private const float LimpAngularDamping = 2f;

        /// <summary>
        /// How fast limp bones that overlap come apart (m/s). The guard holds the arms against the
        /// chest; at the engine's default 10 m/s they would throw the body about.
        /// </summary>
        private const float LimpSeparationSpeed = 1.5f;

        private const float DroppedWeaponMass = 2f; // kg
        private const float DroppedShieldMass = 5f;

        /// <summary>
        /// The limbs of whoever is on his feet and has a capsule of his own: blades and arrows meet them, but
        /// nobody who walks does (see <see cref="FirstPersonMotor"/>). A limp body lies in the way as before.
        /// What dead hands have let go of is on it too (<see cref="DroppedGear"/>).
        /// </summary>
        public const string LimbsLayerName = "Limbs";

        private void Awake()
        {
            _combatant = GetComponent<MeleeCombatant>();
            if (pelvis != null)
            {
                Initialise();
            }
        }

        /// <summary>Wires the bones from code (factory, tests). The current pose becomes the stand pose.</summary>
        public void Configure(Rigidbody pelvisBone, Rigidbody chestBone, Rigidbody headBone,
            Rigidbody upperArmL, Rigidbody forearmL, Rigidbody upperArmR, Rigidbody forearmR,
            Rigidbody thighL, Rigidbody shinL, Rigidbody thighR, Rigidbody shinR, Transform handR)
        {
            pelvis = pelvisBone;
            chest = chestBone;
            head = headBone;
            upperArmLeft = upperArmL;
            forearmLeft = forearmL;
            upperArmRight = upperArmR;
            forearmRight = forearmR;
            thighLeft = thighL;
            shinLeft = shinL;
            thighRight = thighR;
            shinRight = shinR;
            handRight = handR;
            Initialise();
        }

        private void Initialise()
        {
            // Parents before children: SetBonePoses relies on this order.
            _bones = new[]
            {
                pelvis, chest, head, upperArmLeft, forearmLeft, upperArmRight, forearmRight,
                thighLeft, shinLeft, thighRight, shinRight,
            };
            _stand = new Pose[_bones.Length];
            _getUpFrom = new Pose[_bones.Length];
            for (int i = 0; i < _bones.Length; i++)
            {
                Transform t = _bones[i].transform;
                _stand[i] = new Pose(t.localPosition, t.localRotation);
            }

            if (_combatant == null)
            {
                _combatant = GetComponent<MeleeCombatant>();
            }

            if (_combatant != null && _combatant.KickFoot == null)
            {
                // The kick strikes where this right foot (the shin's end) really goes.
                Transform shin = shinRight.transform;
                _combatant.KickFoot = () => shin.TransformPoint(0f, -FootBelowKnee, 0f);
            }

            _upperArmLength = Vector3.Distance(upperArmRight.transform.position, forearmRight.transform.position);
            _forearmLength = Vector3.Distance(forearmRight.transform.position, handRight.position);
            _hung = Hanging();
            _limpLayer = gameObject.layer;
            _standingLayer = TryGetComponent(out CharacterController controller) ? LayerMask.NameToLayer(LimbsLayerName) : _limpLayer;
            SetKinematic(true);
            _lastRootPosition = transform.position;

            // The player's own capsule must neither be pushed by its bones nor push the ragdoll.
            if (controller != null)
            {
                foreach (Rigidbody bone in _bones)
                {
                    foreach (Collider c in bone.GetComponents<Collider>())
                    {
                        Physics.IgnoreCollision(controller, c, true);
                    }
                }
            }
        }

        // ------------------------------------------------------------------ commands

        /// <summary>Bends the upper body away along a world push for a moment (flinch, stagger).</summary>
        public void Lean(Vector3 worldPush, float degrees, float seconds)
        {
            Vector3 local = transform.InverseTransformDirection(worldPush);
            local.y = 0f;
            if (local.sqrMagnitude < 1e-6f)
            {
                return;
            }

            // Rotating about up × push tips the top of the body towards the push.
            _leanAxis = Vector3.Cross(Vector3.up, local.normalized);
            _leanDegrees = degrees;
            _leanStart = Time.time;
            _leanSeconds = Mathf.Max(0.05f, seconds);
        }

        /// <summary>
        /// Ragdoll. Each bone keeps going at <paramref name="speed"/> along the push scaled by its
        /// height, so the feet stay and the body topples that way; the bone nearest the blow gets a
        /// little extra. <paramref name="letGo"/> (a death): the hands open and what they held falls;
        /// otherwise it goes down in them.
        /// </summary>
        public void GoLimp(Vector3 worldPush, float speed, Vector3 hitPoint, bool letGo = false)
        {
            IsGettingUp = false;
            Rouse();
            if (TryGetComponent(out FirstPersonMotor motor))
            {
                motor.Uproot(); // his limbs know to pass by his controller, not by what stands in for it
            }

            if (letGo)
            {
                DropGear(worldPush, speed);
            }

            if (!IsLimp)
            {
                DetachWeapon();
                PlaceInPhysics(); // it falls from where it is drawn
                SetKinematic(false);
                IsLimp = true;
            }

            float headHeight = Mathf.Max(0.5f, head.transform.position.y - transform.position.y);
            foreach (Rigidbody bone in _bones)
            {
                float height = Mathf.Clamp01((bone.transform.position.y - transform.position.y) / headHeight);
                bone.linearVelocity = worldPush * (speed * height) + Vector3.up * (0.4f * height);
            }

            Shove(worldPush, speed * 0.5f, hitPoint);
        }

        /// <summary>Adds this speed to the whole limp body: it was moving when it fell (thrown from a mount).</summary>
        public void AddSpeed(Vector3 velocity)
        {
            if (!IsLimp)
            {
                return;
            }

            foreach (Rigidbody bone in _bones)
            {
                bone.linearVelocity += velocity;
            }
        }

        /// <summary>Kicks the bone nearest a point (a blow on a body that is already limp).</summary>
        public void Shove(Vector3 worldPush, float speed, Vector3 point)
        {
            if (!IsLimp)
            {
                return;
            }

            Rigidbody nearest = NearestBone(point);
            nearest.AddForceAtPosition(worldPush * (speed * nearest.mass), point, ForceMode.Impulse);
        }

        /// <summary>
        /// Starts standing up from wherever the body lies: the root jumps to the pelvis (keeping
        /// its heading) and the bones blend back to the stand pose over <paramref name="seconds"/>.
        /// </summary>
        public void BeginGetUp(float seconds)
        {
            if (!IsLimp)
            {
                return;
            }

            Pose[] world = new Pose[_bones.Length];
            for (int i = 0; i < _bones.Length; i++)
            {
                world[i] = new Pose(_bones[i].transform.position, _bones[i].transform.rotation);
            }

            SetKinematic(true);
            IsLimp = false;

            // The ground where it lies: thrown from a horse, or down a slope, it is not where it stood.
            Vector3 pelvisOnGround = new Vector3(world[0].position.x, transform.position.y, world[0].position.z);
            if (Mounts.MountGround.Below(world[0].position, out Vector3 ground, 0.6f, 3f))
            {
                pelvisOnGround.y = ground.y;
            }

            if (TryGetComponent(out FirstPersonMotor motor))
            {
                motor.Teleport(pelvisOnGround, transform.eulerAngles.y); // a CharacterController cannot just be moved
            }
            else
            {
                transform.position = pelvisOnGround;
            }

            for (int i = 0; i < _bones.Length; i++)
            {
                Transform t = _bones[i].transform;
                t.SetPositionAndRotation(world[i].position, world[i].rotation);
                _getUpFrom[i] = new Pose(t.localPosition, t.localRotation);
            }

            IsGettingUp = true;
            _getUpStart = Time.time;
            _getUpSeconds = Mathf.Max(0.01f, seconds);
        }

        /// <summary>Back to the stand pose at once (respawn, revive).</summary>
        /// <summary>
        /// Walks in place at this velocity (body space, m/s) instead of the root's own movement,
        /// like a treadmill: for viewing the gait without the body travelling. Null: off.
        /// </summary>
        public Vector3? TreadmillVelocity { get; set; }

        public void SnapToStand()
        {
            Rouse();
            SetKinematic(true);
            IsLimp = false;
            IsGettingUp = false;
            _leanStart = float.NegativeInfinity;
            for (int i = 0; i < _bones.Length; i++)
            {
                _bones[i].transform.SetLocalPositionAndRotation(_stand[i].position, _stand[i].rotation);
            }

            AttachWeapon();
            Physics.SyncTransforms();
        }

        // ------------------------------------------------------------------ posing

        /// <summary>It keeps the pose it has for now.</summary>
        public bool Rests { get; set; }

        /// <summary>A drawn body puts every bone of it where its own are, later this frame: standing, it need not be posed first.</summary>
        internal bool IsLed { get; set; }

        private float _rested;

        private void LateUpdate()
        {
            using FrameCosts.Span cost = FrameCosts.Of(FrameCosts.Part.Bodies);
            if (_bones == null || IsLimp)
            {
                return;
            }

            if (Rests)
            {
                _rested += Time.deltaTime;
                return;
            }

            float dt = Time.deltaTime + _rested;
            _rested = 0f;

            if (IsGettingUp)
            {
                float t = SwingMath.SmoothStep01((Time.time - _getUpStart) / _getUpSeconds);
                for (int i = 0; i < _bones.Length; i++)
                {
                    _bones[i].transform.SetLocalPositionAndRotation(
                        Vector3.Lerp(_getUpFrom[i].position, _stand[i].position, t),
                        Quaternion.Slerp(_getUpFrom[i].rotation, _stand[i].rotation, t));
                }

                if (t >= 1f)
                {
                    IsGettingUp = false;
                    AttachWeapon();
                    StoodUp?.Invoke(this);
                }

                return;
            }

            Pace(dt);
            if (IsLed)
            {
                return;
            }

            for (int i = 0; i < _bones.Length; i++)
            {
                _bones[i].transform.SetLocalPositionAndRotation(_stand[i].position, _stand[i].rotation);
            }

            Walk(dt);

            float lean = CurrentLeanDegrees;
            if (lean > 0.01f)
            {
                Quaternion chestLean = Quaternion.AngleAxis(lean, _leanAxis);
                chest.transform.localRotation = chestLean * _stand[1].rotation;
                head.transform.localRotation = Quaternion.AngleAxis(lean * 0.4f, _leanAxis) * _stand[2].rotation;
                // The hips give the other way a little, like being shoved in the chest.
                pelvis.transform.localRotation = Quaternion.AngleAxis(-lean * 0.2f, _leanAxis) * _stand[0].rotation;
            }

            Kick();
            ReachForGrip();
        }

        /// <summary>
        /// A front kick on the right leg: the knee chambers (windup), the foot snaps out (release)
        /// and the leg comes back down (recovery).
        /// </summary>
        private void Kick()
        {
            float progress = _combatant != null ? _combatant.KickProgress : 0f;
            if (progress <= 0f)
            {
                return;
            }

            float thigh, knee;
            if (progress < 1f)
            {
                float t = SwingMath.SmoothStep01(progress);
                thigh = 0.7f * t;
                knee = t;
            }
            else if (progress < 2f)
            {
                float t = SwingMath.SmoothStep01(progress - 1f);
                thigh = Mathf.Lerp(0.7f, 1f, t);
                knee = 1f - t;
            }
            else
            {
                float t = SwingMath.SmoothStep01(progress - 2f);
                thigh = 1f - t;
                knee = 0f;
            }

            // Negative rotation about the local X axis swings a leg forwards (see Walk).
            thighRight.transform.localRotation = Quaternion.AngleAxis(-thigh * kickThighDegrees, Vector3.right) * _stand[9].rotation;
            shinRight.transform.localRotation = Quaternion.AngleAxis(knee * kickKneeDegrees, Vector3.right) * _stand[10].rotation;
        }

        /// <summary>Normalised walk cycle (0..1 amount) for how fast the root moved since last frame.</summary>
        public float GaitAmount => Mathf.Clamp01(_gaitVelocity.magnitude / fullSwingSpeed);

        /// <summary>How fast the root has moved since last time.</summary>
        private void Pace(float dt)
        {
            Vector3 moved = transform.position - _lastRootPosition;
            _lastRootPosition = transform.position;
            if (dt <= 0f)
            {
                return;
            }

            moved.y = 0f;
            Vector3 velocity = moved / dt;
            if (velocity.sqrMagnitude > 100f)
            {
                velocity = Vector3.zero; // a teleport, not a step
            }

            if (TreadmillVelocity.HasValue)
            {
                velocity = transform.TransformDirection(TreadmillVelocity.Value);
            }

            _gaitVelocity = Vector3.Lerp(_gaitVelocity, transform.InverseTransformDirection(velocity), 1f - Mathf.Exp(-12f * dt));
        }

        /// <summary>
        /// Swings the legs (and the free left arm) about the axis across the direction of travel,
        /// so walking forwards, backwards and sideways all step; knees bend on the forward swing.
        /// </summary>
        private void Walk(float dt)
        {
            if (dt <= 0f)
            {
                return;
            }

            float speed = _gaitVelocity.magnitude;
            float amount = Mathf.Clamp01(speed / fullSwingSpeed);
            if (amount < 0.02f)
            {
                return;
            }

            _gaitPhase = Mathf.Repeat(_gaitPhase + speed / strideLength * Mathf.PI * 2f * dt, Mathf.PI * 2f);
            Vector3 axis = Vector3.Cross(Vector3.up, _gaitVelocity / speed);
            float swing = Mathf.Sin(_gaitPhase) * legSwingDegrees * amount;
            float kneeLeft = Mathf.Max(0f, Mathf.Cos(_gaitPhase)) * kneeBendDegrees * amount;
            float kneeRight = Mathf.Max(0f, -Mathf.Cos(_gaitPhase)) * kneeBendDegrees * amount;

            // Negative rotation about the travel-cross axis swings a leg towards the travel direction.
            thighLeft.transform.localRotation = Quaternion.AngleAxis(-swing, axis) * _stand[7].rotation;
            thighRight.transform.localRotation = Quaternion.AngleAxis(swing, axis) * _stand[9].rotation;
            shinLeft.transform.localRotation = Quaternion.AngleAxis(kneeLeft, Vector3.right) * _stand[8].rotation;
            shinRight.transform.localRotation = Quaternion.AngleAxis(kneeRight, Vector3.right) * _stand[10].rotation;
            upperArmLeft.transform.localRotation = Quaternion.AngleAxis(swing * 0.6f, axis) * _stand[3].rotation;
        }

        /// <summary>Rises fast (first fifth), then eases back over the rest.</summary>
        private float LeanEnvelope(float age)
        {
            if (age < 0f || age >= _leanSeconds)
            {
                return 0f;
            }

            float rise = _leanSeconds * 0.2f;
            return age < rise
                ? SwingMath.SmoothStep01(age / rise)
                : 1f - SwingMath.SmoothStep01((age - rise) / (_leanSeconds - rise));
        }

        /// <summary>
        /// Two-bone IK: right shoulder → elbow → hand on the weapon grip, and the left hand on a
        /// shield's grip or a two-handed weapon's support grip.
        /// </summary>
        private void ReachForGrip()
        {
            ResolveCombatant();
            if (_combatant == null || _combatant.WeaponRig == null || _combatant.WeaponPoseSuspended)
            {
                return;
            }

            _combatant.TryGetRightHandTarget(out Vector3 main);
            SolveArm(upperArmRight, forearmRight, main, elbowHint);
            if (_combatant.TryGetLeftHandTarget(out Vector3 support))
            {
                SolveArm(upperArmLeft, forearmLeft, support, Vector3.Scale(elbowHint, new Vector3(-1f, 1f, 1f)));
            }
        }

        private void SolveArm(Rigidbody upperArm, Rigidbody forearm, Vector3 target, Vector3 localElbowHint)
        {
            Vector3 shoulder = upperArm.transform.position;
            float a = _upperArmLength;
            float b = _forearmLength;
            Vector3 toTarget = target - shoulder;
            float d = Mathf.Clamp(toTarget.magnitude, Mathf.Abs(a - b) + 1e-3f, a + b - 1e-3f);
            if (toTarget.sqrMagnitude < 1e-6f)
            {
                return;
            }

            Vector3 dir = toTarget.normalized;
            Vector3 hint = transform.TransformDirection(localElbowHint);
            Vector3 bendSide = Vector3.ProjectOnPlane(hint, dir);
            if (bendSide.sqrMagnitude < 1e-6f)
            {
                bendSide = Vector3.ProjectOnPlane(-transform.up, dir);
            }

            bendSide.Normalize();
            float cosShoulder = Mathf.Clamp((a * a + d * d - b * b) / (2f * a * d), -1f, 1f);
            float sinShoulder = Mathf.Sqrt(1f - cosShoulder * cosShoulder);
            Vector3 upperDir = dir * cosShoulder + bendSide * sinShoulder;
            Vector3 elbow = shoulder + upperDir * a;
            Vector3 foreDir = (shoulder + dir * d - elbow).normalized;

            upperArm.transform.rotation = BoneAlong(upperDir);
            forearm.transform.rotation = BoneAlong(foreDir);
        }

        /// <summary>A bone hangs along its local -Y; keep its +Z roughly towards the body's front.</summary>
        private Quaternion BoneAlong(Vector3 worldDirection)
        {
            Vector3 up = -worldDirection;
            Vector3 forward = Vector3.ProjectOnPlane(transform.forward, up);
            if (forward.sqrMagnitude < 1e-6f)
            {
                forward = Vector3.ProjectOnPlane(-transform.up, up);
            }

            return Quaternion.LookRotation(forward.normalized, up);
        }

        // ------------------------------------------------------------------ helpers

        /// <summary>The fighter may be added after the body (built from code), so look it up late.</summary>
        private void ResolveCombatant()
        {
            if (_combatant == null)
            {
                _combatant = GetComponent<MeleeCombatant>();
            }
        }

        private void SetKinematic(bool kinematic)
        {
            foreach (Rigidbody bone in _bones)
            {
                bone.gameObject.layer = kinematic ? _standingLayer : _limpLayer;
                if (!kinematic)
                {
                    bone.isKinematic = false;
                    bone.collisionDetectionMode = CollisionDetectionMode.ContinuousSpeculative;
                    bone.interpolation = RigidbodyInterpolation.Interpolate;
                    bone.angularDamping = LimpAngularDamping;
                    bone.maxDepenetrationVelocity = LimpSeparationSpeed;
                    bone.WakeUp();
                }
                else
                {
                    if (!bone.isKinematic)
                    {
                        bone.linearVelocity = Vector3.zero;
                        bone.angularVelocity = Vector3.zero;
                    }

                    // Posed through the transform while kinematic: interpolation would fight it.
                    bone.interpolation = RigidbodyInterpolation.None;
                    bone.isKinematic = true;
                    bone.collisionDetectionMode = CollisionDetectionMode.Discrete; // it is put where it goes, nothing has to look ahead for it
                }
            }
        }

        private Rigidbody NearestBone(Vector3 point)
        {
            Rigidbody nearest = chest;
            float best = float.PositiveInfinity;
            foreach (Rigidbody bone in _bones)
            {
                Collider c = bone.GetComponent<Collider>();
                float d = c != null ? (c.ClosestPoint(point) - point).sqrMagnitude : (bone.transform.position - point).sqrMagnitude;
                if (d < best)
                {
                    best = d;
                    nearest = bone;
                }
            }

            return nearest;
        }

        /// <summary>His blade is in its scabbard, and stays there however he falls.</summary>
        private bool Hangs => _combatant.BladeInScabbard && _combatant.Scabbard != null;

        /// <summary>The weapon (and any shield) leaves the view anchor and goes down with the hands.</summary>
        private void DetachWeapon()
        {
            ResolveCombatant();
            if (_combatant == null || _combatant.WeaponRig == null || _combatant.WeaponPoseSuspended)
            {
                return;
            }

            Transform rig = _combatant.WeaponRig;
            _weaponHome = rig.parent;
            _combatant.WeaponPoseSuspended = true;
            if (Hangs)
            {
                rig.SetParent(_combatant.Scabbard, false);
                rig.SetLocalPositionAndRotation(Vector3.zero, Quaternion.identity);
                return; // whoever has a scabbard has no shield while his blade is in it
            }

            Transform handLeft = forearmLeft != null ? forearmLeft.transform.Find("Hand") : null;
            rig.SetParent(_combatant.HasBow && handLeft != null ? handLeft : handRight, false);
            // Grip in the fist, blade along the forearm's front.
            rig.SetLocalPositionAndRotation(Vector3.zero, Quaternion.LookRotation(Vector3.forward, Vector3.up));

            Transform shield = _combatant.ShieldRig;
            if (shield != null && handLeft != null)
            {
                _shieldHome = shield.parent;
                shield.SetParent(handLeft, false);
                // Face out from the forearm's outer side, handle across the fist.
                shield.SetLocalPositionAndRotation(Vector3.zero, Quaternion.LookRotation(Vector3.left, Vector3.down));
            }
        }

        /// <summary>
        /// The dead hands open: weapon and shield fall from where they are, each on its own. Bare
        /// fists stay on the arms.
        /// </summary>
        private void DropGear(Vector3 worldPush, float speed)
        {
            ResolveCombatant();
            if (_combatant == null || _combatant.WeaponRig == null || _combatant.HandsOpen)
            {
                return;
            }

            if (_combatant.Weapon == null || _combatant.Weapon.IsBareHanded || Hangs)
            {
                DetachWeapon();
            }
            else
            {
                if (!_combatant.WeaponPoseSuspended)
                {
                    _weaponHome = _combatant.WeaponRig.parent;
                }

                // Tipped over as well as pushed, so that none is left balancing on its end; and free
                // of the arms and head, or a long haft caught under one is propped up by the body.
                Vector3 tip = Vector3.Cross(Vector3.up, worldPush) * 2.5f;
                _dropped.Add(DroppedGear.Drop(_combatant.WeaponRig, transform, DroppedWeaponMass, 0.35f,
                    worldPush * (speed * 0.4f), tip, head, upperArmLeft, forearmLeft, upperArmRight, forearmRight));
            }

            Transform shield = _combatant.ShieldRig;
            if (shield != null && _combatant.ShieldActive)
            {
                if (_shieldHome == null)
                {
                    _shieldHome = shield.parent;
                }

                _dropped.Add(DroppedGear.Drop(shield, transform, DroppedShieldMass, 0.6f,
                    worldPush * (speed * 0.4f), Vector3.Cross(Vector3.up, worldPush) * 1.5f, forearmLeft, upperArmLeft));
            }

            _combatant.WeaponPoseSuspended = true;
            _combatant.HandsOpen = true;
        }

        private void AttachWeapon()
        {
            ResolveCombatant();
            if (_combatant == null || _combatant.WeaponRig == null || !_combatant.WeaponPoseSuspended)
            {
                return;
            }

            _combatant.WeaponRig.SetParent(_weaponHome != null ? _weaponHome : _combatant.ViewAnchor, false);
            if (_shieldHome != null && _combatant.ShieldRig != null)
            {
                _combatant.ShieldRig.SetParent(_shieldHome, false);
                _shieldHome = null;
            }
            foreach (DroppedGear gear in _dropped)
            {
                if (gear != null)
                {
                    Destroy(gear.gameObject);
                }
            }

            _dropped.Clear();
            _combatant.HandsOpen = false;
            _combatant.WeaponPoseSuspended = false;
        }
    }
}
