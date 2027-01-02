using MedievalCombat.Climbing;
using MedievalCombat.Combat;
using MedievalCombat.Mounts;
using UnityEngine;
using UnityEngine.InputSystem;

namespace MedievalCombat.Characters
{
    /// <summary>
    /// Reads the Player action map and feeds a FirstPersonMotor, or the mount while riding one:
    /// W / S its speed, A / D its head, Shift flat out, Space jumps. Interact (E, held) gets on a
    /// mount in reach and off again.
    /// With a drawn bow Shift looks far instead (PlayerCombatInput).
    /// Uses the project-wide actions (Assets/InputSystem_Actions.inputactions) unless
    /// Bind() hands it another asset, which tests use.
    /// Runs before the motor so the motor sees this frame's input.
    /// </summary>
    [DefaultExecutionOrder(-100)]
    [RequireComponent(typeof(FirstPersonMotor))]
    public sealed class PlayerInputReader : MonoBehaviour
    {
        [Tooltip("Degrees of view rotation per pixel of mouse movement. In play: - and = change it, and it is remembered.")]
        [SerializeField, Range(MinMouseSensitivity, MaxMouseSensitivity)] private float mouseSensitivity = 0.15f;
        [SerializeField, Min(0.001f)] private float mouseSensitivityStep = 0.02f;
        [Tooltip("Degrees per second at full stick deflection.")]
        [SerializeField, Min(0f)] private float stickLookSpeed = 180f;
        [SerializeField] private bool invertY;
        [Tooltip("Lock and hide the cursor while playing; Esc releases it, a click takes it back.")]
        [SerializeField] private bool manageCursor = true;

        private const float MinMouseSensitivity = 0.02f;
        private const float MaxMouseSensitivity = 1f;
        private const string MouseSensitivityPrefsKey = "settings.look.mouseSensitivity";
        private const float ReadoutSeconds = 1.5f;

        private FirstPersonMotor _motor;
        private float _showReadoutUntil = float.NegativeInfinity;
        private InputAction _move;
        private InputAction _look;
        private InputAction _jump;
        private InputAction _sprint;
        private InputAction _interact;
        private MeleeCombatant _fighter;
        private PlayerCombatInput _combat;

        /// <summary>Degrees per pixel of mouse movement; clamped and saved to PlayerPrefs.</summary>
        public float MouseSensitivity
        {
            get => mouseSensitivity;
            set
            {
                mouseSensitivity = Mathf.Clamp(value, MinMouseSensitivity, MaxMouseSensitivity);
                PlayerPrefs.SetFloat(MouseSensitivityPrefsKey, mouseSensitivity);
                PlayerPrefs.Save();
            }
        }

        public bool ManageCursor
        {
            get => manageCursor;
            set => manageCursor = value;
        }

        /// <summary>Multiplies how far the view turns: less while a drawn bow narrows it.</summary>
        public float LookScale { get; set; } = 1f;

        /// <summary>When true movement, jumping and looking are ignored (e.g. while dead).</summary>
        public bool Suppressed { get; set; }

        /// <summary>When true he stays where he is and only looks about: he is busy with something before him.</summary>
        public bool StaysPut { get; set; }
        /// <summary>He presses a key to walk or to jump, whether he may or not.</summary>
        public bool WantsAway => _move != null && !Suppressed && (_move.ReadValue<Vector2>().sqrMagnitude > 0.16f || _jump.IsPressed());

        private void Awake()
        {
            _motor = GetComponent<FirstPersonMotor>();
            _fighter = GetComponent<MeleeCombatant>();
            _combat = GetComponent<PlayerCombatInput>();
            if (PlayerPrefs.HasKey(MouseSensitivityPrefsKey))
            {
                mouseSensitivity = Mathf.Clamp(PlayerPrefs.GetFloat(MouseSensitivityPrefsKey),
                    MinMouseSensitivity, MaxMouseSensitivity);
            }
            if (_move == null && InputSystem.actions != null)
            {
                Bind(InputSystem.actions);
            }
        }

        /// <summary>Reads from the Player map of the given asset instead of the project-wide one.</summary>
        public void Bind(InputActionAsset actions)
        {
            InputActionMap player = actions.FindActionMap("Player", throwIfNotFound: true);
            _move = player.FindAction("Move", throwIfNotFound: true);
            _look = player.FindAction("Look", throwIfNotFound: true);
            _jump = player.FindAction("Jump", throwIfNotFound: true);
            _sprint = player.FindAction("Sprint", throwIfNotFound: true);
            _interact = player.FindAction("Interact", throwIfNotFound: false);
            player.Enable();
        }

        private void OnEnable()
        {
            if (manageCursor)
            {
                SetCursorLocked(true);
            }
        }

        private void OnDisable()
        {
            if (manageCursor)
            {
                SetCursorLocked(false);
            }
        }

        private void Update()
        {
            if (_move == null)
            {
                return;
            }

            if (MedievalCombat.App.GamePause.IsPaused)
            {
                Hold();
                return; // the pause menu owns the cursor and the keys
            }

            UpdateCursor();
            UpdateSensitivityKeys();

            if (Suppressed)
            {
                Hold();
                return;
            }

            if (StaysPut)
            {
                Hold();
                Look();
                return;
            }

            Climber climber = OnLadder;
            if (climber != null)
            {
                Climb(climber);
                return;
            }

            if (_interact != null && _interact.WasPressedThisFrame() && TakeLadder())
            {
                return;
            }

            if (_interact != null && _interact.WasPerformedThisFrame())
            {
                GetOnOrOff();
            }

            Mount mount = _fighter != null ? _fighter.Ride : null;
            Vector2 move = _move.ReadValue<Vector2>();
            bool sprints = _sprint.IsPressed() && (_combat == null || !_combat.SprintBusy);
            if (mount == null)
            {
                _motor.SetMoveInput(move, sprints);
            }
            else if (mount.Rider != null && !mount.Rider.IsRiding)
            {
                mount.Motor.Steer(0f, 0f, false); // still getting on, or off already
            }
            else
            {
                mount.Motor.Steer(move.y, move.x, sprints);
            }

            if (_jump.WasPressedThisFrame())
            {
                if (mount != null)
                {
                    mount.Motor.RequestJump();
                }
                else
                {
                    _motor.RequestJump();
                }
            }

            Look();
        }

        private void Look()
        {
            if (!manageCursor || Cursor.lockState == CursorLockMode.Locked)
            {
                _motor.AddLook(ReadLookDegrees());
            }
        }

        private Climber OnLadder => _fighter != null && _fighter.OnLadder != null ? Climber.Of(_fighter) : null;

        /// <summary>A short press takes the ladder in front of him; a mount beside it takes a long one.</summary>
        private bool TakeLadder()
        {
            Ladder ladder = _fighter != null ? Climber.Find(_fighter) : null;
            return ladder != null && Climber.Of(_fighter).TryTake(ladder);
        }

        /// <summary>Up and down with the walking keys; the jump lets go.</summary>
        private void Climb(Climber climber)
        {
            climber.Steer(_move.ReadValue<Vector2>().y);
            if (_jump.WasPressedThisFrame())
            {
                climber.LetGo();
            }

            Look();
        }

        /// <summary>No movement keys: he stands, or his mount runs out.</summary>
        private void Hold()
        {
            _motor.SetMoveInput(Vector2.zero, false);
            if (_fighter != null && _fighter.Ride != null)
            {
                _fighter.Ride.Motor.Steer(0f, 0f, false);
            }

            OnLadder?.Steer(0f);
        }

        private void GetOnOrOff()
        {
            if (_fighter == null)
            {
                return;
            }

            Rider rider = Rider.Of(_fighter);
            if (_fighter.Ride != null)
            {
                rider.TryDismount();
            }
            else
            {
                rider.Mount(rider.FindMount());
            }
        }

        private Vector2 ReadLookDegrees()
        {
            Vector2 raw = _look.ReadValue<Vector2>();
            bool isPointer = _look.activeControl?.device is Pointer;

            // Mouse delta is already "per frame"; a stick is a rate that needs deltaTime.
            Vector2 degrees = isPointer ? raw * mouseSensitivity : raw * (stickLookSpeed * Time.deltaTime);
            if (invertY)
            {
                degrees.y = -degrees.y;
            }

            return degrees * LookScale;
        }

        private void UpdateSensitivityKeys()
        {
            Keyboard keyboard = Keyboard.current;
            if (keyboard == null)
            {
                return;
            }

            int direction = 0;
            if (keyboard.equalsKey.wasPressedThisFrame || keyboard.numpadPlusKey.wasPressedThisFrame)
            {
                direction = 1;
            }
            else if (keyboard.minusKey.wasPressedThisFrame || keyboard.numpadMinusKey.wasPressedThisFrame)
            {
                direction = -1;
            }

            if (direction != 0)
            {
                MouseSensitivity = mouseSensitivity + direction * mouseSensitivityStep;
                _showReadoutUntil = Time.unscaledTime + ReadoutSeconds;
            }
        }

        private void OnGUI()
        {
            if (Time.unscaledTime > _showReadoutUntil)
            {
                return;
            }

            const float width = 320f;
            var rect = new Rect((Screen.width - width) * 0.5f, Screen.height * 0.12f, width, 28f);
            GUI.Box(rect, $"Mouse sensitivity {mouseSensitivity:0.00}   ( -  / = )");
        }

        private void UpdateCursor()
        {
            if (!manageCursor)
            {
                return;
            }

            Keyboard keyboard = Keyboard.current;
            Mouse mouse = Mouse.current;
            if (keyboard != null && keyboard.escapeKey.wasPressedThisFrame)
            {
                SetCursorLocked(false);
            }
            else if (mouse != null && mouse.leftButton.wasPressedThisFrame && Cursor.lockState != CursorLockMode.Locked)
            {
                SetCursorLocked(true);
            }
        }

        private static void SetCursorLocked(bool locked)
        {
            Cursor.lockState = locked ? CursorLockMode.Locked : CursorLockMode.None;
            Cursor.visible = !locked;
        }
    }
}
