using System;
using MedievalCombat.Combat;
using UnityEngine;

namespace MedievalCombat.Mounts
{
    /// <summary>
    /// Moves a mount over the ground: it has weight. It gathers speed and loses it over metres,
    /// turns in a wider circle the faster it goes, and pulls up before a wall or deep water. Whoever rides it,
    /// player or NPC, steers with the same two calls (<see cref="Steer"/>, <see cref="RequestJump"/>).
    /// </summary>
    [DefaultExecutionOrder(20)] // after whoever steers it this frame
    [RequireComponent(typeof(CharacterController))]
    public sealed class MountMotor : MonoBehaviour
    {
        [SerializeField] private MountDefinition definition;

        private const float Gravity = -20f;
        private const float JumpBuffer = 0.2f;
        /// <summary>How hard it pulls up in front of a wall, whatever the rider wants (m/s²).</summary>
        private const float RefusalBraking = 26f;
        /// <summary>It stops this far short: touching someone would shove him along step by step (m).</summary>
        private const float StandOff = 0.2f;
        /// <summary>From a wall of shields with points between them it keeps this far away (m).</summary>
        private const float ShyOfShields = 0.9f, ShyWhenPressed = 0.3f;
        /// <summary>How quickly a turn builds up (degrees per second, per second).</summary>
        private const float TurnGathering = 420f;
        /// <summary>Ground steeper than this ahead is a wall.</summary>
        private const float WallNormal = 0.55f;

        private static readonly RaycastHit[] Hits = new RaycastHit[64];

        private CharacterController _controller;
        private Mount _mount;
        private float _drive;
        private float _turnInput;
        private bool _full;
        private float _vertical;
        private Vector3 _slide;
        private float _jumpAsked = float.PositiveInfinity;

        public MountDefinition Definition => definition;
        /// <summary>Along its nose, m/s; negative going backwards.</summary>
        public float Speed { get; private set; }
        /// <summary>What whoever rides it has learnt.</summary>
        public Practice Practice { get; set; } = Practice.None;
        /// <summary>Degrees per second, to the right positive.</summary>
        public float TurnRate { get; private set; }
        /// <summary>How far it turned in its last step (degrees).</summary>
        public float LastTurn { get; private set; }
        public float VerticalSpeed => _vertical;
        public Vector3 Velocity => transform.forward * Speed + Vector3.up * (IsGrounded ? 0f : _vertical);
        public bool IsGrounded { get; private set; } = true;
        public bool Halted { get; private set; }
        /// <summary>Whoever rides it wants it to go on.</summary>
        public bool WantsOn => _drive > 0.05f;
        /// <summary>What it holds back before, when it last looked; null: nothing. And whether that is water or other shut ground.</summary>
        public Collider HeldBy { get; private set; }
        public bool HeldByWater => _dryFor < 1f;

        public event Action Jumped;
        public event Action Landed;

        private void Awake()
        {
            _controller = GetComponent<CharacterController>();
            _mount = GetComponent<Mount>();
        }

        /// <summary>
        /// What the rider wants: <paramref name="drive"/> 1 on, 0 let it run out, −1 brake and then
        /// back; <paramref name="turn"/> −1 left, 1 right; <paramref name="full"/> flat out.
        /// </summary>
        public void Steer(float drive, float turn, bool full)
        {
            _drive = Mathf.Clamp(drive, -1f, 1f);
            _turnInput = Mathf.Clamp(turn, -1f, 1f);
            _full = full;
        }

        public void RequestJump() => _jumpAsked = 0f;

        /// <summary>Loses speed at once (it ran into something): this share of it is left.</summary>
        public void Check(float share) => Speed *= Mathf.Clamp01(share);

        /// <summary>It will not move again (it is dead). What pushed it no longer bars the way.</summary>
        public void Halt()
        {
            Halted = true;
            Speed = 0f;
            TurnRate = 0f;
            _controller.enabled = false;
        }

        /// <summary>Puts it somewhere, standing.</summary>
        public void Place(Vector3 position, float yaw)
        {
            _controller.enabled = false;
            transform.SetPositionAndRotation(position, Quaternion.Euler(0f, yaw, 0f));
            _controller.enabled = !Halted;
            Speed = TurnRate = _vertical = 0f;
        }

        /// <summary>Standing still, it feels for the ground under it this often (s); 0: every frame. Others still bump into it.</summary>
        public float RestEvery { get; set; }

        /// <summary>It looks out for walls and shut ground this often (s), and in between goes by what it saw; 0: every frame.</summary>
        public float LooksEvery { get; set; }

        private float _nextFeel, _nextLook;
        /// <summary>What it saw ahead when it last looked: how much room to a wall and to ground it does not go on (m), how squarely it runs at the wall, and which way it went.</summary>
        private float _wallIn, _dryFor, _squarely = 1f, _lookedAlong;
        private float _wallRuns; // a mount ahead: how fast it runs on the same way, or less than nothing towards this one (m/s)

        private bool StandsStill => IsGrounded && Speed == 0f && TurnRate == 0f && Mathf.Abs(_drive) <= 0.05f && _turnInput == 0f
            && _slide == Vector3.zero && _jumpAsked > JumpBuffer;

        private void Update()
        {
            Beat beat = _mount != null ? _mount.Beat : null;
            if (beat != null && !beat.IsOn)
            {
                LastTurn = 0f;
                return;
            }

            using FrameCosts.Span cost = FrameCosts.Of(FrameCosts.Part.Mounts);
            Simulate(beat != null ? beat.DeltaTime : Time.deltaTime);
        }

        private void Simulate(float dt)
        {
            LastTurn = 0f;
            if (dt <= 0f || definition == null)
            {
                return;
            }

            if (Halted)
            {
                Settle(dt);
                return;
            }

            if (RestEvery > 0f)
            {
                if (StandsStill && Time.time < _nextFeel)
                {
                    return;
                }

                _nextFeel = Time.time + RestEvery;
            }

            Turn(dt);
            if (IsGrounded)
            {
                Drive(dt);
            }

            HoldBeforeWalls(dt);
            Vector3 before = transform.position;
            bool was = IsGrounded;
            Fall(dt);
            _jumpAsked += Mathf.Min(dt, JumpBuffer); // however long a frame lasts, it is still good in the one after it
            // Down a slope at speed it must be pressed on, or it would sail off every rise.
            float press = IsGrounded ? -2f - Mathf.Abs(Speed) * 0.8f : _vertical - Gravity * dt * 0.5f; // in the air at its mean speed over this step
            _controller.Move((transform.forward * Speed + _slide + Vector3.up * press) * dt);
            _slide = Vector3.MoveTowards(_slide, Vector3.zero, 10f * dt);
            IsGrounded = _controller.isGrounded;
            if (IsGrounded && !was)
            {
                _vertical = 0f;
                Landed?.Invoke();
            }
            else if (!IsGrounded && was && _vertical <= 0f)
            {
                _vertical = 0f; // over an edge
            }

            // Stopped by something it could not see coming: it does not run on the spot.
            Vector3 moved = transform.position - before;
            float along = Vector3.Dot(moved, transform.forward) / dt;
            if (Mathf.Abs(Speed) > 0.5f && (_controller.collisionFlags & CollisionFlags.Sides) != 0 && Mathf.Abs(along) < Mathf.Abs(Speed) * 0.6f)
            {
                Speed = Mathf.MoveTowards(Speed, along, 60f * dt);
            }
        }

        /// <summary>It does not stand on anyone: off the back of another mount it slides down to the ground.</summary>
        private void OnControllerColliderHit(ControllerColliderHit hit)
        {
            if (hit.normal.y > 0.3f && transform.position.y > hit.transform.position.y + 0.3f
                && hit.collider.GetComponentInParent<Health>() is { } under && under.transform != transform)
            {
                Vector3 off = transform.position - under.transform.position;
                off.y = 0f;
                _slide = (off.sqrMagnitude > 1e-4f ? off.normalized : transform.right) * 2.5f;
            }
        }

        private void Turn(float dt)
        {
            float wanted = _turnInput * definition.TurnAt(Speed);
            TurnRate = Mathf.MoveTowards(TurnRate, wanted, TurnGathering * dt);
            LastTurn = TurnRate * dt;
            transform.Rotate(0f, LastTurn, 0f, Space.World);
        }

        private void Drive(float dt)
        {
            float target, rate;
            if (_drive > 0.05f)
            {
                target = (_full ? definition.TopSpeed * Practice.TopSpeed : definition.CruiseSpeed) * _drive
                    * (_mount != null && _mount.Rider != null ? Morale.Of(_mount.Rider.Fighter) : 1f);
                rate = Speed < target ? definition.Acceleration * Practice.Spur : definition.Easing;
            }
            else if (_drive < -0.05f)
            {
                target = Speed > 0.05f ? 0f : definition.BackSpeed * _drive;
                rate = Speed > 0.05f ? definition.Braking : definition.Acceleration * 0.5f;
            }
            else
            {
                target = 0f;
                rate = definition.Easing;
            }

            Speed = Mathf.MoveTowards(Speed, target, rate * dt);
        }

        /// <summary>A capsule in its middle is all that stops it: the nose looks out for walls itself.</summary>
        private void HoldBeforeWalls(float dt)
        {
            if (Mathf.Abs(Speed) < 0.05f)
            {
                return;
            }

            float way = Mathf.Sign(Speed);
            if (Time.time >= _nextLook || way != _lookedAlong)
            {
                _nextLook = Time.time + LooksEvery;
                _lookedAlong = way;
                LookAhead(way);
            }

            if (_dryFor < float.PositiveInfinity)
            {
                Slow(Mathf.Sqrt(2f * RefusalBraking * Mathf.Max(0f, _dryFor)));
            }

            if (_wallIn < float.PositiveInfinity)
            {
                Slow(Mathf.Sqrt(2f * RefusalBraking * Mathf.Max(0f, _wallIn)) / _squarely);
            }

            // It has come so much nearer when it next goes by this.
            _dryFor -= Mathf.Abs(Speed) * dt;
            _wallIn -= Mathf.Max(0f, Mathf.Abs(Speed) - _wallRuns) * dt;
        }

        /// <summary>Driven on into the press it comes nearer to the points: near enough for its rider to strike.</summary>
        private float Shy => _mount != null && _mount.Shoves ? ShyWhenPressed : ShyOfShields;

        private void Slow(float most) => Speed = Mathf.Clamp(Speed, -most, most);

        private void LookAhead(float way)
        {
            float half = definition.Length * 0.5f;
            float look = Speed * Speed / (2f * RefusalBraking) + 0.4f + ShyOfShields + Mathf.Abs(Speed) * LooksEvery;
            _dryFor = _wallIn = float.PositiveInfinity;
            HeldBy = null;
            // Water and the like stop it as a wall does.
            float dry = Arena.RidingLimits.Clear(transform.position, transform.forward * way, half + look);
            if (dry < half + look)
            {
                _dryFor = dry - half;
            }

            const float radius = 0.25f;
            Vector3 from = transform.position + Vector3.up * (definition.Height * 0.55f);
            int count = Physics.SphereCastNonAlloc(from, radius, transform.forward * way, Hits, half + look - radius,
                MountGround.Solid, QueryTriggerInteraction.Ignore);
            for (int i = 0; i < count; i++)
            {
                RaycastHit hit = Hits[i];
                if (hit.distance <= 0f || hit.normal.y > WallNormal)
                {
                    continue;
                }

                // Along a wall rather than at it: only what goes into it is held.
                float into = Mathf.Max(0.15f, -Vector3.Dot(hit.normal, transform.forward * way));
                // Whose body it is takes a while to tell: not when something nearer holds it back already.
                float least = Mathf.Max(0f, hit.distance + radius - half - Shy);
                if (Mathf.Sqrt(least) / into >= Mathf.Sqrt(Mathf.Max(0f, _wallIn)) / _squarely || !IsWall(hit.collider))
                {
                    continue;
                }

                float gap = Mathf.Max(0f, hit.distance + radius - half - (hit.collider is CharacterController && AI.Testudo.Withstands(hit.transform, _mount) ? Shy : StandOff));
                if (Mathf.Sqrt(gap) / into < Mathf.Sqrt(Mathf.Max(0f, _wallIn)) / _squarely)
                {
                    (_wallIn, _squarely) = (gap, into);
                    HeldBy = gap < 1f ? hit.collider : HeldBy;
                    MountMotor other = hit.collider.GetComponentInParent<MountMotor>();
                    _wallRuns = other != null ? Vector3.Dot(other.Velocity, transform.forward * way) : 0f;
                }
            }
        }

        /// <summary>Scenery, another mount, and people while it is too slow to run them down, or behind a wall of shields.</summary>
        private bool IsWall(Collider c)
        {
            if (c.transform.IsChildOf(transform))
            {
                return false;
            }

            if (_mount != null && _mount.IsPassing(c))
            {
                return false;
            }

            if (c.GetComponentInParent<MountMotor>() != null)
            {
                return true;
            }

            return c is CharacterController
                ? (Speed < definition.TrampleFrom && !(_mount != null && _mount.Shoves)) || AI.Testudo.Withstands(c.transform, _mount)
                : MeleeCombatant.IsEnvironment(c) || c.TryGetComponent(out Arena.InvisibleWall _);
        }

        private void Fall(float dt)
        {
            if (IsGrounded && _jumpAsked <= JumpBuffer)
            {
                _jumpAsked = float.PositiveInfinity;
                _vertical = Mathf.Sqrt(2f * definition.JumpHeight * -Gravity);
                IsGrounded = false;
                Jumped?.Invoke();
            }

            if (!IsGrounded)
            {
                _vertical += Gravity * dt;
            }
        }

        /// <summary>Dead in the air: it still comes down.</summary>
        private void Settle(float dt)
        {
            if (IsGrounded || !MountGround.Below(transform.position, out Vector3 ground))
            {
                return;
            }

            _vertical += Gravity * dt;
            Vector3 p = transform.position + Vector3.up * (_vertical * dt);
            if (p.y <= ground.y)
            {
                p.y = ground.y;
                IsGrounded = true;
            }

            transform.position = p;
        }
    }
}
