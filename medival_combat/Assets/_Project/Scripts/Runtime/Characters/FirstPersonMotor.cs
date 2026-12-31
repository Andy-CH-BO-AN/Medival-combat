using System;
using MedievalCombat.Combat;
using UnityEngine;

namespace MedievalCombat.Characters
{
    /// <summary>
    /// Moves a character with a CharacterController and turns its view.
    /// It knows nothing about devices: the player's input reader and, later, the NPC brain
    /// drive it through the same three calls (SetMoveInput, AddLook, RequestJump).
    /// Yaw turns the whole body; pitch only turns the camera anchor at the eyes.
    /// </summary>
    [RequireComponent(typeof(CharacterController))]
    public sealed partial class FirstPersonMotor : MonoBehaviour
    {
        [Header("View")]
        [SerializeField] private Transform cameraAnchor;
        [SerializeField, Range(-89f, 0f)] private float minPitch = -85f;
        [SerializeField, Range(0f, 89f)] private float maxPitch = 85f;

        [Header("Ground movement (m/s, m/s²)")]
        [SerializeField, Min(0f)] private float walkSpeed = 4f;
        [SerializeField, Min(0f)] private float sprintSpeed = 6.5f;
        [SerializeField, Min(0f)] private float backpedalMultiplier = 0.7f;
        [SerializeField, Min(0f)] private float groundAcceleration = 40f;
        [SerializeField, Min(0f)] private float airAcceleration = 8f;

        [Header("Jump")]
        [SerializeField, Min(0f)] private float jumpHeight = 1.1f;
        [SerializeField] private float gravity = -20f;
        [SerializeField, Min(0f)] private float coyoteTime = 0.1f;
        [SerializeField, Min(0f)] private float jumpBufferTime = 0.12f;

        private const float GroundedStickVelocity = -2f;
        private const float SprintForwardThreshold = 0.1f;
        /// <summary>How fast he slides off somebody he came down on (m/s).</summary>
        private const float SlideOff = 2.5f;
        /// <summary>Who has stood still for so long (s) may take root.</summary>
        private const float RootsAfter = 1f;
        /// <summary>The ground is looked for from so far above his feet to so far below them (m); when it has moved by more than this (m) he stands on it no more.</summary>
        private const float GroundAbove = 0.5f, GroundBelow = 0.5f, GroundMoves = 0.03f;
        /// <summary>Only who has his feet no higher than this above the ground under his middle (m) takes root.</summary>
        private const float OnTheGround = 0.1f;
        /// <summary>Between these heights (m), this far around his middle (m), nothing solid is in him unless it has come there.</summary>
        private const float HollowFrom = 0.6f, HollowTo = 1.5f, HollowRadius = 0.2f;

        private static readonly Collider[] InHim = new Collider[16];

        private CharacterController _controller;
        private CapsuleCollider _root; // what the others bump into while he has taken root
        private float _stillSince, _rootedOn; // the height of the ground then
        private bool _wasRooted; // his controller has yet to find out that he stands
        private MeleeCombatant _fighter;
        private Vector2 _moveInput;
        private bool _sprintHeld;
        private float _pitch;
        private Vector3 _planarVelocity;
        private float _verticalVelocity;
        private float _timeSinceGrounded = float.PositiveInfinity;
        private float _timeSinceJumpRequested = float.PositiveInfinity;
        private Vector3 _knockback;
        private float _knockbackDamping;
        private float _highest = float.NegativeInfinity; // since he last stood
        private float _ownStep, _nextStep;

        /// <summary>How high he steps up, where that is not the same everywhere (m); no answer: as high as he is made to.</summary>
        public Func<Vector3, float?> StepAt { get; set; }

        public Transform CameraAnchor => cameraAnchor;
        public float Pitch => _pitch;
        public float Yaw => transform.eulerAngles.y;
        public bool IsGrounded => IsRooted || _wasRooted || (_controller != null && _controller.isGrounded);
        public bool IsSprinting { get; private set; }
        /// <summary>Multiplies the walking speed; below 1 (a drawn bow) there is no sprint either.</summary>
        public float SpeedScale { get; set; } = 1f;
        /// <summary>What the weight he wears leaves of every speed on foot; it does not keep him from sprinting.</summary>
        public float LoadScale { get; set; } = 1f;
        /// <summary>How fast a runner he is; like the load, it does not keep him from sprinting.</summary>
        public float BodyScale { get; set; } = 1f;
        /// <summary>Carried by something (a mount): only the view turns, whatever carries it does the moving.</summary>
        public bool IsCarried { get; private set; }
        /// <summary>How fast he is being shoved, whatever his own legs do (m/s).</summary>
        public float Shoved => _knockback.magnitude;
        public Vector3 Velocity => _planarVelocity + _knockback + Vector3.up * _verticalVelocity;
        public float WalkSpeed => walkSpeed;
        public float SprintSpeed => sprintSpeed;
        public float MinPitch => minPitch;
        public float MaxPitch => maxPitch;

        /// <summary>Back on the ground after a jump or a fall: how far below the highest point of it (m).</summary>
        public event Action<float> Landed;

        private void Start() => TryGetComponent(out _fighter); // he may be put together piece by piece

        private void OnDisable() => Uproot();

        private void Awake()
        {
            _controller = GetComponent<CharacterController>();
            _ownStep = _controller.stepOffset;
            // Others stop him with their capsules. Their limbs are posed anew every frame, right into him in a
            // crowd: getting clear of an arm above him, he would be put down through the ground.
            _controller.excludeLayers = LayerMask.GetMask(Mannequin.LimbsLayerName);
            if (cameraAnchor != null)
            {
                _pitch = NormalizeAngle(cameraAnchor.localEulerAngles.x);
            }
        }

        /// <summary>Wires the eye/camera anchor from code (runtime-spawned NPCs).</summary>
        public void Configure(Transform anchor)
        {
            cameraAnchor = anchor;
            if (cameraAnchor != null)
            {
                _pitch = NormalizeAngle(cameraAnchor.localEulerAngles.x);
            }
        }

        /// <summary>Local move direction: x = strafe, y = forward. Magnitude is clamped to 1.</summary>
        public void SetMoveInput(Vector2 move, bool sprint)
        {
            _moveInput = Vector2.ClampMagnitude(move, 1f);
            _sprintHeld = sprint;
        }

        /// <summary>Turns the view by (yaw, pitch) degrees. Positive pitch looks up.</summary>
        public void AddLook(Vector2 deltaDegrees)
        {
            transform.Rotate(0f, deltaDegrees.x, 0f, Space.Self);
            _pitch = Mathf.Clamp(_pitch - deltaDegrees.y, minPitch, maxPitch);
            ApplyPitch();
        }

        /// <summary>Taken up by a mount, or set down again.</summary>
        public void Carry(bool carried)
        {
            Uproot();
            _wasRooted = false;
            IsCarried = carried;
            IsSprinting = false;
            _planarVelocity = Vector3.zero;
            _verticalVelocity = 0f;
            _knockback = Vector3.zero;
            _highest = float.NegativeInfinity;
        }

        /// <summary>Buffered: a press shortly before landing still jumps.</summary>
        public void RequestJump() => _timeSinceJumpRequested = 0f;

        /// <summary>
        /// Shoves the body (being hit): an extra horizontal velocity on top of walking that dies
        /// away exponentially at <paramref name="damping"/> per second, so the total distance is
        /// about |velocity| / damping. Walls still stop it.
        /// </summary>
        public void AddKnockback(Vector3 velocity, float damping)
        {
            if (IsCarried)
            {
                return; // the saddle holds him
            }

            _knockback = new Vector3(velocity.x, 0f, velocity.z);
            _knockbackDamping = Mathf.Max(0.01f, damping);
        }

        /// <summary>Moves without carrying velocity, e.g. on spawn or respawn.</summary>
        public void Teleport(Vector3 position, float yawDegrees)
        {
            Uproot();
            _wasRooted = false;
            _controller.enabled = false;
            transform.SetPositionAndRotation(position, Quaternion.Euler(0f, yawDegrees, 0f));
            _controller.enabled = true;
            _planarVelocity = Vector3.zero;
            _verticalVelocity = 0f;
            _knockback = Vector3.zero;
            _highest = float.NegativeInfinity;
        }

        /// <summary>Standing still, he feels for the ground under him this often (s); 0: every frame. Others still bump into him.</summary>
        public float RestEvery { get; set; }

        private float _nextFeel;

        private bool StandsStill => _moveInput == Vector2.zero && _planarVelocity.sqrMagnitude < 1e-6f && _knockback.sqrMagnitude < 1e-6f
            && IsGrounded && _verticalVelocity <= 0f && _timeSinceJumpRequested > jumpBufferTime;

        // ------------------------------------------------------------------ taking root

        /// <summary>
        /// One of a crowd who stands still may take root: a plain capsule stands where his CharacterController did. Others
        /// bump into the one just as into the other, but with every controller there is a step of anybody takes longer.
        /// Only while he feels for the ground now and then (<see cref="RestEvery"/>). Not for him who lets somebody through
        /// or lies on the ground: that is between the others and his controller. As soon as he moves he has it back, unless
        /// nobody sees him: then he walks without it too, as far as that is simple (<see cref="StepLightly"/>).
        /// </summary>
        public bool MayTakeRoot { get; set; }

        public bool IsRooted => _root != null && _root.enabled;

        /// <summary>He has his controller, and keeps it until he is told again that he may take root.</summary>
        public void Uproot()
        {
            MayTakeRoot = false;
            _stillSince = Time.time;
            PullUp();
        }

        /// <summary>Somebody on foot or a mount, whichever of the two stands for him now.</summary>
        internal static bool IsSomebody(Collider met) =>
            met is CharacterController || (met is CapsuleCollider && met.TryGetComponent(out FirstPersonMotor motor) && motor._root == met);

        private void PullUp()
        {
            if (!IsRooted)
            {
                return;
            }

            _root.enabled = false;
            _controller.enabled = true;
            _wasRooted = true;
        }

        private void TakeRoot()
        {
            if (!Mounts.MountGround.Below(transform.position, out Vector3 ground, GroundAbove, GroundBelow)
                || transform.position.y - ground.y > OnTheGround)
            {
                return; // on the edge of a step, or on somebody who has fallen and will be cleared away
            }

            if (_root == null)
            {
                _root = gameObject.AddComponent<CapsuleCollider>();
                (_root.center, _root.radius, _root.height) = (_controller.center, _controller.radius, _controller.height);
                _root.excludeLayers = _controller.excludeLayers;
            }

            _rootedOn = ground.y;
            _controller.enabled = false;
            _root.enabled = true;
        }

        /// <summary>The ground is where it was, and nothing that moves (an engine, a gate) has come into him: that is for his controller to get clear of.</summary>
        private bool StandsAsHeDid()
        {
            Vector3 at = transform.position;
            if (!MayTakeRoot || !Mounts.MountGround.Below(at, out Vector3 ground, GroundAbove, GroundBelow) || Mathf.Abs(ground.y - _rootedOn) > GroundMoves)
            {
                return false;
            }

            int count = Physics.OverlapCapsuleNonAlloc(at + Vector3.up * HollowFrom, at + Vector3.up * HollowTo, HollowRadius, InHim,
                Mounts.MountGround.Solid, QueryTriggerInteraction.Ignore);
            for (int i = 0; i < count; i++)
            {
                if (MeleeCombatant.IsEnvironment(InHim[i]))
                {
                    return false;
                }
            }

            return true;
        }

        /// <summary>How often he moves on, when not every frame.</summary>
        public Beat Beat { get; set; }

        private void Update()
        {
            if (Beat != null && !Beat.IsOn)
            {
                return;
            }

            using FrameCosts.Span cost = FrameCosts.Of(FrameCosts.Part.Steps);
            Simulate(Beat != null ? Beat.DeltaTime : Time.deltaTime);
        }

        private void Simulate(float dt)
        {
            if (dt <= 0f || IsCarried)
            {
                return;
            }

            bool grounded = IsGrounded, still = StandsStill, pressed = false;
            if (!still)
            {
                _stillSince = Time.time;
            }

            if (RestEvery > 0f)
            {
                if (still && Time.time < _nextFeel)
                {
                    IsSprinting = false;
                    return;
                }

                _nextFeel = Time.time + RestEvery;
                if (still && IsRooted)
                {
                    if (StandsAsHeDid())
                    {
                        IsSprinting = false;
                        return;
                    }

                    _stillSince = Time.time;
                    pressed = true; // his controller sees to it
                }
            }

            _timeSinceGrounded = grounded ? 0f : _timeSinceGrounded + AtMost(dt, coyoteTime);

            UpdatePlanarVelocity(grounded, dt);
            UpdateVerticalVelocity(grounded, dt);
            _timeSinceJumpRequested += AtMost(dt, jumpBufferTime);

            Vector3 way = _planarVelocity * dt;
            if (MayGoLightly && RoundOthers(ref way) && IsRooted && !pressed && _verticalVelocity <= 0f && _knockback.sqrMagnitude < 1e-6f && StepLightly(way))
            {
                return;
            }

            PullUp();
            Vector3 shove = Vector3.zero;
            if (_knockback.sqrMagnitude > 1e-6f)
            {
                // Exact distance of the decaying velocity over this step.
                shove = _knockback * ((1f - Mathf.Exp(-_knockbackDamping * dt)) / _knockbackDamping);
                _knockback *= Mathf.Exp(-_knockbackDamping * dt);
            }

            // In the air he goes as far as at the mean of his speed before and after this step: as high in long frames as in short ones.
            float rises = _timeSinceGrounded > 0f && (_controller.collisionFlags & CollisionFlags.Above) == 0 ? _verticalVelocity - gravity * dt * 0.5f : _verticalVelocity;
            if (StepAt != null && Time.time >= _nextStep)
            {
                _nextStep = Time.time + 0.1f;
                _controller.stepOffset = StepAt(transform.position) ?? _ownStep;
            }

            _controller.Move(way + Vector3.up * (rises * dt) + shove);
            _wasRooted = false;
            WatchTheFall();
            if (MayTakeRoot && RestEvery > 0f && (MayGoLightly ? IsGrounded && _knockback.sqrMagnitude < 1e-6f : StandsStill && Time.time > _stillSince + RootsAfter))
            {
                TakeRoot();
            }
        }

        /// <summary>However long a frame lasts, something that is good for so long (s) is still good in the frame after it.</summary>
        private static float AtMost(float dt, float goodFor) => Mathf.Min(dt, Mathf.Max(goodFor, 0.001f));

        private void WatchTheFall()
        {
            float y = transform.position.y;
            if (!_controller.isGrounded)
            {
                _highest = Mathf.Max(_highest, y);
                return;
            }

            float drop = _highest - y;
            _highest = y;
            if (drop > 0.05f)
            {
                Landed?.Invoke(drop);
            }
        }

        /// <summary>Nobody stands on somebody else: off his head and shoulders he slides down to the ground.</summary>
        private void OnControllerColliderHit(ControllerColliderHit hit)
        {
            Collider other = hit.collider;
            if (!IsSomebody(other) || hit.normal.y < 0.3f || transform.position.y < other.bounds.center.y)
            {
                return;
            }

            Vector3 off = transform.position - other.transform.position;
            off.y = 0f;
            _knockback = (off.sqrMagnitude > 1e-4f ? off.normalized : transform.right) * SlideOff;
            _knockbackDamping = 4f;
        }

        private void UpdatePlanarVelocity(bool grounded, float dt)
        {
            bool movingForward = _moveInput.y > SprintForwardThreshold;
            IsSprinting = _sprintHeld && movingForward && grounded && SpeedScale >= 1f;

            float speed = (IsSprinting ? sprintSpeed : walkSpeed) * SpeedScale * LoadScale * BodyScale * Morale.Of(_fighter);
            if (_moveInput.y < 0f)
            {
                speed *= Mathf.Lerp(1f, backpedalMultiplier, -_moveInput.y);
            }

            Vector3 wishDirection = transform.right * _moveInput.x + transform.forward * _moveInput.y;
            Vector3 target = wishDirection * speed;
            float acceleration = grounded ? groundAcceleration : airAcceleration;
            _planarVelocity = Vector3.MoveTowards(_planarVelocity, target, acceleration * dt);
        }

        private void UpdateVerticalVelocity(bool grounded, float dt)
        {
            if (grounded && _verticalVelocity < 0f)
            {
                _verticalVelocity = GroundedStickVelocity;
            }

            bool canJump = _timeSinceGrounded <= coyoteTime;
            bool wantsJump = _timeSinceJumpRequested <= jumpBufferTime;
            if (canJump && wantsJump)
            {
                _verticalVelocity = Mathf.Sqrt(2f * jumpHeight * -gravity);
                _timeSinceJumpRequested = float.PositiveInfinity;
                _timeSinceGrounded = float.PositiveInfinity;
            }

            _verticalVelocity += gravity * dt;

            // Hitting a ceiling stops the upward motion instead of sliding along it.
            if ((_controller.collisionFlags & CollisionFlags.Above) != 0 && _verticalVelocity > 0f)
            {
                _verticalVelocity = 0f;
            }
        }

        private void ApplyPitch()
        {
            if (cameraAnchor != null)
            {
                cameraAnchor.localRotation = Quaternion.Euler(_pitch, 0f, 0f);
            }
        }

        private static float NormalizeAngle(float degrees) => Mathf.Repeat(degrees + 180f, 360f) - 180f;

        private void OnValidate()
        {
            sprintSpeed = Mathf.Max(sprintSpeed, walkSpeed);
            gravity = Mathf.Min(gravity, -0.01f);
        }
    }
}
