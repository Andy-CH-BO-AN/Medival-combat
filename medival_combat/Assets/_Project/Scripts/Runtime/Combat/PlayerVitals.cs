using MedievalCombat.Characters;
using UnityEngine;

namespace MedievalCombat.Combat
{
    /// <summary>
    /// What being knocked down or killed looks like from the player's eyes, and respawning.
    /// Knocked down (see <see cref="HitReactions"/>): the controls lock and the view drops to the
    /// ground, tipping the way the blow pushed; it rises again as the player gets up.
    /// Killed: the same fall, further over; after a delay the player is back at the spawn point
    /// with full health and stamina.
    /// With a <see cref="Mannequin"/> body the view rides the eyes of the ragdoll's head, so they go down
    /// with the body instead of leaving it standing.
    /// </summary>
    [RequireComponent(typeof(Health))]
    public sealed class PlayerVitals : MonoBehaviour
    {
        [Tooltip("Respawn at the spawn point after dying. Off in the duel, where a death ends the match.")]
        [SerializeField] private bool autoRespawn = true;
        [SerializeField, Min(0f)] private float respawnDelay = 3f;
        [Tooltip("Eye height while dead, metres above the feet (only without a Mannequin body).")]
        [SerializeField] private float deadEyeHeight = 0.35f;
        [Tooltip("Eye height while knocked down (only without a Mannequin body).")]
        [SerializeField] private float downEyeHeight = 0.45f;
        [Tooltip("How far over the view tips when knocked down / killed (degrees).")]
        [SerializeField, Range(0f, 90f)] private float downTilt = 45f;
        [SerializeField, Range(0f, 90f)] private float deadTilt = 70f;
        [Tooltip("How far the eyes travel along the push while falling (metres).")]
        [SerializeField, Min(0f)] private float fallTravel = 0.5f;
        [SerializeField, Min(0.01f)] private float fallSeconds = 0.6f;

        /// <summary>A lying head's eyes come no nearer to the ground (m): the camera would look through it.</summary>
        private const float EyesAboveGround = 0.12f;

        private Health _health;
        private Stamina _stamina;
        private FirstPersonMotor _motor;
        private PlayerInputReader _reader;
        private PlayerCombatInput _combatInput;
        private HitReactions _reactions;
        private Mannequin _body;
        private Vector3 _spawnPosition;
        private bool _wakesElsewhere;
        private float _spawnYaw;
        private Vector3 _aliveEyePosition;
        private float _diedAt;

        // 0 = standing view, 1 = lying view. Moves towards _downTarget at _downRate per second.
        private float _down;
        private float _downTarget;
        private float _downRate = 1f;
        private Vector3 _downEyePosition;
        private Vector3 _eyeFromHead;    // when he began to fall, world axes
        private Vector3 _tiltAxis = Vector3.right;
        private float _tiltDegrees;

        public bool AutoRespawn
        {
            get => autoRespawn;
            set => autoRespawn = value;
        }

        public float RespawnDelay
        {
            get => respawnDelay;
            set => respawnDelay = Mathf.Max(0f, value);
        }

        /// <summary>Seconds until respawn, or 0 while alive.</summary>
        public float RespawnCountdown => _health.IsDead && autoRespawn ? Mathf.Max(0f, _diedAt + respawnDelay - Time.time) : 0f;

        /// <summary>Back at the spawn point, alive.</summary>
        public event System.Action<PlayerVitals> Respawned;

        /// <summary>0 while the view is upright, 1 once it lies on the ground.</summary>
        public float ViewDown => _down;

        private void Awake()
        {
            _health = GetComponent<Health>();
            _stamina = GetComponent<Stamina>();
            _motor = GetComponent<FirstPersonMotor>();
            _reader = GetComponent<PlayerInputReader>();
            _combatInput = GetComponent<PlayerCombatInput>();
            _reactions = GetComponent<HitReactions>();
            _body = GetComponent<Mannequin>();
        }

        private void Start()
        {
            if (!_wakesElsewhere)
            {
                _spawnPosition = transform.position;
                _spawnYaw = transform.eulerAngles.y;
            }

            if (_motor != null && _motor.CameraAnchor != null)
            {
                _aliveEyePosition = _motor.CameraAnchor.localPosition;
            }
        }

        private void OnEnable()
        {
            _health.Died += OnDied;
            _health.Revived += OnRevived;
            if (_reactions != null)
            {
                _reactions.Reacted += OnReacted;
                _reactions.GettingUp += OnGettingUp;
                _reactions.StoodUp += OnStoodUp;
            }
        }

        private void OnDisable()
        {
            _health.Died -= OnDied;
            _health.Revived -= OnRevived;
            if (_reactions != null)
            {
                _reactions.Reacted -= OnReacted;
                _reactions.GettingUp -= OnGettingUp;
                _reactions.StoodUp -= OnStoodUp;
            }
        }

        private void OnReacted(HitReaction reaction)
        {
            if (reaction.Tier == HitReactionTier.Knockdown)
            {
                SetControlsLocked(true);
                FallView(reaction.Push, downEyeHeight, downTilt);
            }
        }

        private void OnGettingUp(HitReactions reactions)
        {
            if (!_health.IsDead && _reactions != null)
            {
                _downTarget = 0f;
                _downRate = 1f / Mathf.Max(0.01f, _reactions.GetUpSeconds);
            }
        }

        private void OnStoodUp(HitReactions reactions)
        {
            if (!_health.IsDead)
            {
                SetControlsLocked(false);
            }
        }

        /// <summary>
        /// Revived, he is on his feet at once, with no getting up to bring the view back: without
        /// this it would stay over on its side, and his bow and arms with it.
        /// </summary>
        private void OnRevived(Health health)
        {
            if (_down > 0f || _downTarget > 0f)
            {
                _down = _downTarget = 0f;
                if (_motor != null && _motor.CameraAnchor != null)
                {
                    _motor.CameraAnchor.localPosition = _aliveEyePosition;
                    _motor.CameraAnchor.localRotation = Quaternion.Euler(_motor.Pitch, 0f, 0f);
                }
            }

            SetControlsLocked(false);
        }

        private void OnDied(Health health, HitInfo hit)
        {
            _diedAt = Time.time;
            SetControlsLocked(true);
            Vector3 push = HitReactionRules.PushDirection(hit.Direction,
                hit.Attacker != null ? hit.Attacker.transform.position : hit.Point - hit.Direction,
                transform.position, transform.forward);
            FallView(push, deadEyeHeight, deadTilt);
        }

        /// <summary>Starts dropping the view, tipping it towards a world push.</summary>
        private void FallView(Vector3 worldPush, float eyeHeight, float tilt)
        {
            Vector3 local = transform.InverseTransformDirection(worldPush);
            local.y = 0f;
            local = local.sqrMagnitude > 1e-6f ? local.normalized : Vector3.back;

            // Rotating about up × push tips the top of the view towards the push.
            _tiltAxis = Vector3.Cross(Vector3.up, local);
            _tiltDegrees = tilt;
            _eyeFromHead = _body != null ? transform.TransformPoint(_aliveEyePosition) - LyingEyes() : Vector3.zero;
            _downEyePosition = new Vector3(_aliveEyePosition.x, eyeHeight, _aliveEyePosition.z) + local * fallTravel;
            _down = 0f;
            _downTarget = 1f;
            _downRate = 1f / fallSeconds;
        }

        private void Update()
        {
            UpdateView(Time.deltaTime);
            if (autoRespawn && _health.IsDead && Time.time >= _diedAt + respawnDelay)
            {
                Respawn();
            }
        }

        private void UpdateView(float dt)
        {
            if (_motor == null || _motor.CameraAnchor == null || (_down <= 0f && _downTarget <= 0f))
            {
                return;
            }

            _down = Mathf.MoveTowards(_down, _downTarget, _downRate * dt);
            float s = SwingMath.SmoothStep01(_down);
            Transform anchor = _motor.CameraAnchor;
            Vector3 downEye = _body != null ? LyingEyes() : transform.TransformPoint(_downEyePosition);
            // Falling he goes with his head from the first moment: thrown from a galloping mount it
            // would otherwise fly off ahead of his eyes, and he would see his own back.
            anchor.position = _body != null && _downTarget > 0f
                ? downEye + _eyeFromHead * (1f - s)
                : Vector3.Lerp(transform.TransformPoint(_aliveEyePosition), downEye, s);
            // Whoever fell looking down does not lie there with his eyes turned into his own collar.
            anchor.localRotation = Quaternion.AngleAxis(_tiltDegrees * s, _tiltAxis) * Quaternion.Euler(_motor.Pitch * (1f - s), 0f, 0f);
        }

        /// <summary>The eyes in the head as it lies: in front of the face, not in the middle, where one looks down one's own neck.</summary>
        private Vector3 LyingEyes()
        {
            Vector3 eyes = _body.Eyes;
            if (Mounts.MountGround.Below(eyes, out Vector3 ground, 0.5f, 0.5f))
            {
                eyes.y = Mathf.Max(eyes.y, ground.y + EyesAboveGround); // on his face
            }

            return eyes;
        }

        /// <summary>He comes back to life here, not where this body of his began.</summary>
        public void WakeAt(Vector3 place, float yaw) => (_spawnPosition, _spawnYaw, _wakesElsewhere) = (place, yaw, true);

        public void Respawn()
        {
            // Revive first: the body stands up (bones kinematic) before the root is moved.
            _stamina?.Refill();
            _health.Revive(); // brings the view and the controls back (OnRevived)
            if (_motor != null)
            {
                _motor.Teleport(_spawnPosition, _spawnYaw);
            }

            Respawned?.Invoke(this);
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
