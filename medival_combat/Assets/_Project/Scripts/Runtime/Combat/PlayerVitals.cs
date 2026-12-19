using MedievalCombat.Characters;
using UnityEngine;

namespace MedievalCombat.Combat
{
    /// <summary>
    /// Player death and respawn: on death the controls lock and the view sinks to the ground;
    /// after a delay the player is back at the spawn point with full health and stamina.
    /// </summary>
    [RequireComponent(typeof(Health))]
    public sealed class PlayerVitals : MonoBehaviour
    {
        [SerializeField, Min(0f)] private float respawnDelay = 3f;
        [Tooltip("Eye height while dead, metres above the feet.")]
        [SerializeField] private float deadEyeHeight = 0.35f;
        [SerializeField, Min(0.01f)] private float fallSeconds = 0.6f;

        private Health _health;
        private Stamina _stamina;
        private FirstPersonMotor _motor;
        private PlayerInputReader _reader;
        private PlayerCombatInput _combatInput;
        private Vector3 _spawnPosition;
        private float _spawnYaw;
        private Vector3 _aliveEyePosition;
        private float _diedAt;

        public float RespawnDelay
        {
            get => respawnDelay;
            set => respawnDelay = Mathf.Max(0f, value);
        }

        /// <summary>Seconds until respawn, or 0 while alive.</summary>
        public float RespawnCountdown => _health.IsDead ? Mathf.Max(0f, _diedAt + respawnDelay - Time.time) : 0f;

        private void Awake()
        {
            _health = GetComponent<Health>();
            _stamina = GetComponent<Stamina>();
            _motor = GetComponent<FirstPersonMotor>();
            _reader = GetComponent<PlayerInputReader>();
            _combatInput = GetComponent<PlayerCombatInput>();
        }

        private void Start()
        {
            _spawnPosition = transform.position;
            _spawnYaw = transform.eulerAngles.y;
            if (_motor != null && _motor.CameraAnchor != null)
            {
                _aliveEyePosition = _motor.CameraAnchor.localPosition;
            }
        }

        private void OnEnable() => GetComponent<Health>().Died += OnDied;

        private void OnDisable() => GetComponent<Health>().Died -= OnDied;

        private void OnDied(Health health, HitInfo hit)
        {
            _diedAt = Time.time;
            SetControlsLocked(true);
        }

        private void Update()
        {
            if (!_health.IsDead)
            {
                return;
            }

            if (_motor != null && _motor.CameraAnchor != null)
            {
                float t = SwingMath.SmoothStep01((Time.time - _diedAt) / fallSeconds);
                Vector3 dead = new Vector3(_aliveEyePosition.x, deadEyeHeight, _aliveEyePosition.z);
                _motor.CameraAnchor.localPosition = Vector3.Lerp(_aliveEyePosition, dead, t);
            }

            if (Time.time >= _diedAt + respawnDelay)
            {
                Respawn();
            }
        }

        public void Respawn()
        {
            if (_motor != null)
            {
                if (_motor.CameraAnchor != null)
                {
                    _motor.CameraAnchor.localPosition = _aliveEyePosition;
                }

                _motor.Teleport(_spawnPosition, _spawnYaw);
            }

            _stamina?.Refill();
            _health.Revive();
            SetControlsLocked(false);
        }

        private void SetControlsLocked(bool locked)
        {
            if (_reader != null)
            {
                _reader.Suppressed = locked;
            }

            if (_combatInput != null)
            {
                _combatInput.Suppressed = locked;
            }
        }
    }
}
