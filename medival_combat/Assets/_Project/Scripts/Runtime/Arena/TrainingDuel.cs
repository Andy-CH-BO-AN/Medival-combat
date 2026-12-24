using MedievalCombat.AI;
using MedievalCombat.Characters;
using MedievalCombat.Combat;
using MedievalCombat.Modes;
using UnityEngine;

namespace MedievalCombat.Arena
{
    /// <summary>
    /// The training-ground duel: one instructor at a time walks into the rope ring. After a
    /// defeat he returns to the side, and the next can be challenged. Difficulty follows the
    /// field setting. Stats and looks are the instructor's own.
    /// </summary>
    [DefaultExecutionOrder(-85)]
    public sealed class TrainingDuel : MonoBehaviour
    {
        [SerializeField] private SoldierRoster soldiers;
        [SerializeField] private WeaponCatalog weapons;

        private TrainingInstructor[] _instructors = System.Array.Empty<TrainingInstructor>();
        private TrainingInstructor _fighting;
        private float _returnAt = float.PositiveInfinity;
        private MeleeCombatant _player;
        private PlayerVitals _vitals;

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
                    health.Died += OnInstructorDied;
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
                    health.Died -= OnInstructorDied;
                }
            }
        }

        private void Update()
        {
            if (_fighting != null && Time.time >= _returnAt)
            {
                SendHome(_fighting);
            }
        }

        public void Challenge(TrainingInstructor instructor)
        {
            if (!Waiting(instructor) || _player == null)
            {
                return;
            }

            _fighting = instructor;
            _returnAt = float.PositiveInfinity;
            if (instructor.TryGetComponent(out DuelistBrain brain))
            {
                brain.Profile = DuelSettings.Profile(DuelSettings.Difficulty);
                brain.Opponent = _player;
                brain.enabled = true;
            }
        }

        private void OnInstructorDied(Health health, HitInfo hit)
        {
            if (_fighting != null && health.transform == _fighting.transform)
            {
                _returnAt = Time.time + 3.2f;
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

            if (instructor.TryGetComponent(out Health health) && health.IsDead)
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

            _returnAt = float.PositiveInfinity;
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
                _ => "單手劍",
            };
            int weapon = IndexOf(weaponName);
            int shield = weapons.Get(weapon) is { IsTwoHanded: true } ? 0 : 1;
            weapons.Arm(fighter, weapon, shield);
        }

        private int IndexOf(string displayName)
        {
            for (int i = 0; i < weapons.Count; i++)
            {
                if (weapons.Get(i).DisplayName == displayName)
                {
                    return i;
                }
            }

            return 0;
        }
    }
}
