using System;
using System.Collections.Generic;
using MedievalCombat.AI;
using MedievalCombat.Characters;
using MedievalCombat.Combat;
using MedievalCombat.Jobs;
using MedievalCombat.Modes;
using UnityEngine;

namespace MedievalCombat.Arena
{
    /// <summary>
    /// The training-ground duel: one instructor at a time walks into the rope ring. After a
    /// defeat he returns to the side, and the next can be challenged. Who strikes one that waits has
    /// challenged him. Difficulty follows the field setting. Stats and looks are the instructor's own.
    /// </summary>
    [DefaultExecutionOrder(-85)]
    public sealed class TrainingDuel : MonoBehaviour
    {
        [SerializeField] private SoldierRoster soldiers;
        [SerializeField] private WeaponCatalog weapons;

        private TrainingInstructor[] _instructors = Array.Empty<TrainingInstructor>();
        private readonly Dictionary<TrainingInstructor, float> _down = new Dictionary<TrainingInstructor, float>();
        private TrainingInstructor _fighting;
        private MeleeCombatant _player;
        private PlayerVitals _vitals;

        /// <summary>The player has called this one into the ring.</summary>
        public event Action<TrainingInstructor> Challenged;
        public bool Fighting => _fighting != null;

        public SoldierRoster Soldiers
        {
            get => soldiers;
            set => soldiers = value;
        }

        public WeaponCatalog Weapons
        {
            get => weapons;
            set => weapons = value;
        }

        public bool Waiting(TrainingInstructor instructor) =>
            instructor != null && _fighting == null && instructor.GetComponent<Health>() is { IsDead: false };

        private void Awake()
        {
            _instructors = FindObjectsByType<TrainingInstructor>(FindObjectsInactive.Exclude);
            foreach (TrainingInstructor instructor in _instructors)
            {
                instructor.Bind(soldiers, this);
                if (soldiers != null)
                {
                    soldiers.Dress(instructor, instructor.Look);
                }

                if (instructor.TryGetComponent(out DuelistBrain brain))
                {
                    brain.enabled = false;
                }
            }
        }

        private void Start()
        {
            var input = FindAnyObjectByType<PlayerCombatInput>();
            _player = input != null ? input.GetComponent<MeleeCombatant>() : null;
            _vitals = input != null ? input.GetComponent<PlayerVitals>() : null;
            if (_vitals != null)
            {
                _vitals.Respawned += OnPlayerRespawned;
            }

            foreach (TrainingInstructor instructor in _instructors)
            {
                Arm(instructor);
                if (instructor.TryGetComponent(out Health health))
                {
                    health.Damaged += OnInstructorHurt;
                }
            }
        }

        private void OnDestroy()
        {
            if (_vitals != null)
            {
                _vitals.Respawned -= OnPlayerRespawned;
            }

            foreach (TrainingInstructor instructor in _instructors)
            {
                if (instructor != null && instructor.TryGetComponent(out Health health))
                {
                    health.Damaged -= OnInstructorHurt;
                }
            }
        }

        private void Update()
        {
            foreach (TrainingInstructor instructor in _instructors)
            {
                if (_down.TryGetValue(instructor, out float back) && Time.time >= back)
                {
                    SendHome(instructor);
                }
            }
        }

        public void Challenge(TrainingInstructor instructor)
        {
            if (!Waiting(instructor) || _player == null)
            {
                return;
            }

            _fighting = instructor;
            _player.MendShield();
            if (instructor.TryGetComponent(out MeleeCombatant man))
            {
                man.MendShield();
            }

            if (instructor.TryGetComponent(out DuelistBrain brain))
            {
                brain.Profile = DuelSettings.Profile(Duty.Difficulty);
                brain.Opponent = _player;
                brain.enabled = true;
            }

            Challenged?.Invoke(instructor);
        }

        /// <summary>The instructor nearest to a place.</summary>
        public TrainingInstructor Nearest(Vector3 place)
        {
            TrainingInstructor nearest = null;
            foreach (TrainingInstructor instructor in _instructors)
            {
                if (nearest == null || (instructor.transform.position - place).sqrMagnitude < (nearest.transform.position - place).sqrMagnitude)
                {
                    nearest = instructor;
                }
            }

            return nearest;
        }

        private void OnInstructorHurt(Health health, HitInfo hit)
        {
            var instructor = health.GetComponent<TrainingInstructor>();
            if (health.IsDead)
            {
                _down[instructor] = Time.time + 3.2f; // in the ring or shot down where he stood: he gets up again
            }
            else if (_player != null && hit.Attacker == _player.gameObject)
            {
                Challenge(instructor); // struck while he waited: he takes that for a challenge
            }
        }

        private void OnPlayerRespawned(PlayerVitals vitals)
        {
            if (_fighting != null)
            {
                SendHome(_fighting);
            }
        }

        private void SendHome(TrainingInstructor instructor)
        {
            if (instructor.TryGetComponent(out DuelistBrain brain))
            {
                brain.enabled = false;
            }

            if (instructor.TryGetComponent(out Health health) && health.Current < health.Max)
            {
                health.Revive();
            }

            if (instructor.TryGetComponent(out FirstPersonMotor motor))
            {
                motor.Teleport(instructor.Home, instructor.Yaw);
            }
            else
            {
                instructor.transform.SetPositionAndRotation(instructor.Home, Quaternion.Euler(0f, instructor.Yaw, 0f));
            }

            if (_fighting == instructor)
            {
                _fighting = null;
            }

            _down.Remove(instructor);
        }

        private void Arm(TrainingInstructor instructor)
        {
            if (weapons == null || !instructor.TryGetComponent(out MeleeCombatant fighter))
            {
                return;
            }

            string weaponName = instructor.Title switch
            {
                "瓦良格隊長" => "手斧",
                "英靈殿鬥士" => "大斧",
                "龍誓衛士" => "長劍",
                _ => "單手劍",
            };
            int weapon = weapons.IndexOf(weaponName);
            int shield = weapons.Get(weapon) is { IsTwoHanded: true } ? 0 : 1;
            weapons.Arm(fighter, weapon, shield);
        }
    }
}
