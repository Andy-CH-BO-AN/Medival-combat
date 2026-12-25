using System.Collections.Generic;
using MedievalCombat.Characters;
using MedievalCombat.Combat;
using MedievalCombat.Mounts;
using UnityEngine;

namespace MedievalCombat.AI
{
    /// <summary>
    /// Peaceful patrol errand for town and fortress guards (both on foot and mounted). Follows a
    /// sequence of waypoints (looping or ping-ponging), yields politely if the player steps in front,
    /// and pauses automatically whenever <see cref="TownVillagerBrain"/> enters combat.
    /// </summary>
    [RequireComponent(typeof(TownVillagerBrain))]
    public sealed class TownPatrol : MonoBehaviour
    {
        private const float FootArrive = 0.7f;
        private const float MountedArrive = 2.4f;
        private const float FootYield = 1.6f;
        private const float MountedYield = 3.6f;
        private const float FootTurnSpeed = 180f;

        private FirstPersonMotor _motor;
        private MeleeCombatant _combatant;
        private Transform _player;

        private Vector3[] _waypoints;
        private bool _loop;
        private int _index;
        private int _step = 1;
        private float _pace;
        private float _speed;

        public bool IsPatrolling => _waypoints != null && _waypoints.Length >= 2;
        /// <summary>He goes straight from one to the next, so nothing may stand in between.</summary>
        public IReadOnlyList<Vector3> Waypoints => _waypoints;
        public bool IsLoop => _loop;

        public void Configure(Vector3[] waypoints, int startIndex, bool loop, float pace)
        {
            _motor = GetComponent<FirstPersonMotor>();
            _combatant = GetComponent<MeleeCombatant>();
            _waypoints = waypoints;
            _loop = loop;
            _pace = Mathf.Max(0.8f, pace);
            _index = waypoints != null && waypoints.Length > 0 ? Mathf.Clamp(startIndex, 0, waypoints.Length - 1) : 0;
            AdvanceIndex();
            GetComponent<TownVillagerBrain>().Errand = Step;
        }

        private void Start()
        {
            var player = FindAnyObjectByType<PlayerCombatInput>();
            _player = player != null ? player.transform : null;
        }

        private void Step(float dt)
        {
            if (_waypoints == null || _waypoints.Length < 2)
            {
                return;
            }

            Mount mount = _combatant != null ? _combatant.Ride : null;
            if (mount != null)
            {
                StepMounted(dt, mount);
            }
            else
            {
                StepFoot(dt);
            }
        }

        private void StepFoot(float dt)
        {
            Vector3 pos = transform.position;
            Vector3 to = _waypoints[_index] - pos;
            to.y = 0f;
            if (to.magnitude < FootArrive)
            {
                AdvanceIndex();
                return;
            }

            Vector3 dir = to.normalized;
            bool blocked = PlayerInWay(pos, dir, FootYield);
            _speed = Mathf.MoveTowards(_speed, blocked ? 0f : _pace, 3f * dt);

            float yaw = Vector3.SignedAngle(transform.forward, dir, Vector3.up);
            _motor.AddLook(new Vector2(Mathf.Clamp(yaw, -FootTurnSpeed * dt, FootTurnSpeed * dt), 0f));
            _motor.SpeedScale = 1f;
            _motor.SetMoveInput(new Vector2(0f, Mathf.Abs(yaw) < 55f ? _speed / Mathf.Max(0.5f, _motor.WalkSpeed) : 0f), false);
        }

        private void StepMounted(float dt, Mount mount)
        {
            Transform m = mount.transform;
            Vector3 pos = m.position;
            Vector3 to = _waypoints[_index] - pos;
            to.y = 0f;
            if (to.magnitude < MountedArrive)
            {
                AdvanceIndex();
                return;
            }

            Vector3 dir = to.normalized;
            if (PlayerInWay(pos, dir, MountedYield))
            {
                mount.Motor.Steer(0f, 0f, false);
                return;
            }

            Vector3 from = pos + Vector3.up * (mount.Definition.Height * 0.6f);
            float look = 5f;
            Vector3 heading = dir;
            if (TownVillagerBrain.MountedClearFor(from, dir, look) < look * 0.85f)
            {
                float bestAngle = 0f, bestClear = -1f;
                foreach (float angle in new[] { 35f, -35f, 70f, -70f })
                {
                    float clear = TownVillagerBrain.MountedClearFor(from, Quaternion.AngleAxis(angle, Vector3.up) * dir, look);
                    if (clear > bestClear)
                    {
                        bestClear = clear;
                        bestAngle = angle;
                    }
                }

                heading = Quaternion.AngleAxis(bestAngle, Vector3.up) * dir;
            }

            float bearing = Vector3.SignedAngle(m.forward, heading, Vector3.up);
            float drive = Mathf.Abs(bearing) > 55f ? 0.35f : 0.55f;
            mount.Motor.Steer(drive, Mathf.Clamp(bearing / 28f, -1f, 1f), false);

            // Keep the rider looking forward along the mount while patrolling.
            float twist = mount.Rider != null ? mount.Rider.Twist : 0f;
            if (Mathf.Abs(twist) > 1f)
            {
                _motor.AddLook(new Vector2(Mathf.Clamp(-twist, -140f * dt, 140f * dt), 0f));
            }
        }

        private bool PlayerInWay(Vector3 pos, Vector3 dir, float range)
        {
            if (_player == null)
            {
                return false;
            }

            Vector3 off = _player.position - pos;
            off.y = 0f;
            return off.magnitude < range && Vector3.Dot(off, dir) > 0f;
        }

        private void AdvanceIndex()
        {
            if (_loop)
            {
                _index = (_index + 1) % _waypoints.Length;
                return;
            }

            if (_index + _step < 0 || _index + _step >= _waypoints.Length)
            {
                _step = -_step;
            }

            _index += _step;
        }
    }
}
