using System;
using MedievalCombat.AI;
using MedievalCombat.Characters;
using MedievalCombat.Combat;
using UnityEngine;

namespace MedievalCombat.Arena
{
    /// <summary>
    /// Someone of the town: stands about, or walks a road up and down, waiting when the player is in
    /// the way. Round the duelling ring only a body in the way of walkers and blades; elsewhere a
    /// fighter (<see cref="TownFighter"/>), who leaves this alone while <see cref="TownVillagerBrain"/> has him in a brawl.
    /// </summary>
    public sealed class Villager : MonoBehaviour
    {
        /// <summary>The walking clip's own pace, m/s: at it the feet do not slide.</summary>
        private const float ClipPace = 1.6f;
        /// <summary>The clip is a cartoon's, knees and heels high: this much of it over standing looks like a walk.</summary>
        private const float Stride = 0.62f;
        private const float TurnSpeed = 200f;
        private const float WaitDistance = 1.5f;
        private const float LeaveOut = 0.35f;

        private static readonly int MoveZ = Animator.StringToHash(SoldierAnimation.MoveZ);

        private VikingTown _town;
        private Animator _animator;
        private FirstPersonMotor _motor;
        private Transform _player;
        private Vector2[] _way;
        private int _next;
        private int _step = 1;
        private float _pace;
        private float _speed;

        public bool Walks => _way != null;
        public Animator Animator => _animator;

        public void Stand(VikingTown town, float phase, Chore chore = Chore.None)
        {
            SetUp(town, phase, chore);
            _animator.speed = 0.8f + phase * 0.3f;
        }

        /// <summary>Walks <paramref name="way"/> to its end and back, from its point <paramref name="from"/>.</summary>
        public void Walk(VikingTown town, Vector2[] way, int from, float pace, float phase, Chore load = Chore.None)
        {
            SetUp(town, phase, load);
            _way = way;
            _next = Mathf.Min(from + 1, way.Length - 1);
            _pace = pace;
            if (_motor != null)
            {
                GetComponent<TownVillagerBrain>().Errand = GoOn;
            }
        }

        private void SetUp(VikingTown town, float phase, Chore chore)
        {
            _town = town;
            _animator = GetComponentInChildren<Animator>();
            // A culled animator writes its pose late on the frame it comes into view, over the lowered arms.
            _animator.cullingMode = AnimatorCullingMode.AlwaysAnimate;
            _animator.Play(0, 0, phase);
            if (chore != Chore.None && TryGetComponent(out RestingArms arms))
            {
                arms.Do(chore, phase * 20f);
            }

            if (TryGetComponent(out _motor))
            {
                return; // a fighter has a body of his own
            }

            var body = gameObject.AddComponent<CapsuleCollider>();
            body.height = 1.75f;
            body.radius = 0.28f;
            body.center = new Vector3(0f, 0.88f, 0f);
            gameObject.AddComponent<Surface>().Kind = SurfaceKind.Straw; // a dull thud
        }

        private void Start()
        {
            var player = FindAnyObjectByType<PlayerCombatInput>();
            _player = player != null ? player.transform : null;
        }

        private void Update()
        {
            if (_way != null && _motor == null)
            {
                GoOn(Time.deltaTime);
            }
        }

        private void GoOn(float dt)
        {
            // Everyone keeps to the right of the road, so two who meet pass each other.
            Vector2 leg = (_way[_next] - _way[_next - _step]).normalized;
            Vector2 goal = _way[_next] + new Vector2(leg.y, -leg.x) * 0.75f;
            Vector3 position = transform.position;
            var to = new Vector2(goal.x - position.x, goal.y - position.z);
            if (to.magnitude < LeaveOut)
            {
                if (_next + _step < 0 || _next + _step >= _way.Length)
                {
                    _step = -_step;
                }

                _next += _step;
                return;
            }

            to.Normalize();
            bool blocked = false;
            if (_player != null)
            {
                Vector3 off = _player.position - position;
                blocked = off.magnitude < WaitDistance && Vector3.Dot(off, new Vector3(to.x, 0f, to.y)) > 0f;
            }

            _speed = Mathf.MoveTowards(_speed, blocked ? 0f : _pace, 3f * dt);
            var ahead = Quaternion.LookRotation(new Vector3(to.x, 0f, to.y));
            if (_motor != null)
            {
                float yaw = Vector3.SignedAngle(transform.forward, ahead * Vector3.forward, Vector3.up);
                _motor.AddLook(new Vector2(Mathf.Clamp(yaw, -TurnSpeed * dt, TurnSpeed * dt), 0f));
                _motor.SpeedScale = 1f;
                _motor.SetMoveInput(new Vector2(0f, _speed / _motor.WalkSpeed), false);
                return;
            }

            transform.rotation = Quaternion.RotateTowards(transform.rotation, ahead, TurnSpeed * dt);
            position += transform.forward * (_speed * dt);
            position.y = _town.GroundHeight(position);
            transform.position = position;
            _animator.SetFloat(MoveZ, ClipPace * Stride * Mathf.Clamp01(_speed / _pace));
            _animator.speed = Mathf.Lerp(1f, _pace / ClipPace, _speed / _pace);
        }
    }
}
