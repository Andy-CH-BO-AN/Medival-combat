using System;
using System.Collections.Generic;
using MedievalCombat.Characters;
using MedievalCombat.Combat;
using UnityEngine;

namespace MedievalCombat.AI
{
    /// <summary>
    /// Takes one of the townspeople out of harm's way, and back again to where he was and what he was doing.
    /// Who is struck on the way still hits back (<see cref="TownVillagerBrain"/>).
    /// </summary>
    [RequireComponent(typeof(TownVillagerBrain))]
    public sealed class Refuge : MonoBehaviour
    {
        private const float TurnSpeed = 260f, Arrives = 0.45f;
        /// <summary>Held up for this long (s) he takes a few steps to the side.</summary>
        private const float Patience = 1.2f, Sidestep = 0.7f;

        private readonly List<Vector3> _way = new List<Vector3>();
        private TownVillagerBrain _brain;
        private FirstPersonMotor _motor;
        private Action<float> _before;
        private Vector3 _home, _goal, _facing, _homeFacing;
        private bool _goesBack;
        private Vector3 _strayedFrom;
        private float _strayedAt;
        private float _asideUntil;
        private float _aside = 1f;

        /// <summary>He is not back where he belongs.</summary>
        public bool IsAway { get; private set; }

        public static Refuge Of(TownVillagerBrain brain) =>
            brain.TryGetComponent(out Refuge refuge) ? refuge : brain.gameObject.AddComponent<Refuge>();

        /// <summary>Runs there, and stays until he is sent back.</summary>
        public void Flee(Vector3 to, Vector3 facing)
        {
            _brain = GetComponent<TownVillagerBrain>();
            _motor = GetComponent<FirstPersonMotor>();
            if (!IsAway)
            {
                _before = _brain.Errand;
                _home = transform.position;
                _homeFacing = transform.forward;
                IsAway = true;
            }

            _goesBack = false;
            _brain.TakesShelter = true;
            Set(to, facing);
        }

        public void GoBack()
        {
            if (IsAway)
            {
                _goesBack = true;
                Set(_home, _homeFacing);
            }
        }

        /// <summary>He is back home already, whichever way he came: he takes up what he was doing.</summary>
        public void Forget()
        {
            if (IsAway)
            {
                IsAway = false;
                _brain.TakesShelter = false;
                _brain.Errand = _before;
                _brain.SetHome(_home, Quaternion.LookRotation(_homeFacing));
            }
        }

        private void Set(Vector3 goal, Vector3 facing)
        {
            _goal = goal;
            _facing = facing;
            _strayedAt = Time.time;
            _strayedFrom = transform.position;
            FindWay();
            _brain.Errand = Step;
        }

        private void FindWay()
        {
            if (NavGround.Current == null || !NavGround.Current.TryFindWay(transform.position, _goal, false, _way))
            {
                _way.Clear();
                _way.Add(_goal);
            }
        }

        private void Step(float dt)
        {
            while (_way.Count > 0 && Flat(_way[0] - transform.position).sqrMagnitude < Arrives * Arrives)
            {
                _way.RemoveAt(0);
            }

            bool there = _way.Count == 0;
            Vector3 to = there ? _facing : Flat(_way[0] - transform.position);
            float yaw = Vector3.SignedAngle(transform.forward, to, Vector3.up);
            _motor.AddLook(new Vector2(Mathf.Clamp(yaw, -TurnSpeed * dt, TurnSpeed * dt), 0f));
            if (there)
            {
                _motor.SetMoveInput(Vector2.zero, false);
                if (_goesBack && Mathf.Abs(yaw) < 5f)
                {
                    Forget();
                }

                return;
            }

            if (Time.time > _strayedAt + Patience)
            {
                if (Flat(transform.position - _strayedFrom).sqrMagnitude < 0.09f)
                {
                    _asideUntil = Time.time + Sidestep;
                    _aside = -_aside;
                    FindWay();
                }

                (_strayedAt, _strayedFrom) = (Time.time, transform.position);
            }

            _motor.SpeedScale = 1f;
            float ahead = Mathf.Abs(yaw) < 60f ? 1f : 0f;
            _motor.SetMoveInput(Time.time < _asideUntil ? new Vector2(_aside, 0.3f) : new Vector2(0f, _goesBack ? ahead * 0.5f : ahead), !_goesBack && ahead > 0f);
        }

        private static Vector3 Flat(Vector3 v) => new Vector3(v.x, 0f, v.z);
    }
}
