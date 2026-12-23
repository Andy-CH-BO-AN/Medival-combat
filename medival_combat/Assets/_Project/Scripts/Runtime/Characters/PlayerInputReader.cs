using UnityEngine;
using UnityEngine.InputSystem;

namespace MedievalCombat.Characters
{
    /// <summary>
    /// Reads the Player action map and feeds a FirstPersonMotor.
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

        private void Awake()
        {
            _motor = GetComponent<FirstPersonMotor>();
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
                _motor.SetMoveInput(Vector2.zero, false);
                return; // the pause menu owns the cursor and the keys
            }

            UpdateCursor();
            UpdateSensitivityKeys();

            if (Suppressed)
            {
                _motor.SetMoveInput(Vector2.zero, false);
                return;
            }

            _motor.SetMoveInput(_move.ReadValue<Vector2>(), _sprint.IsPressed());

            if (_jump.WasPressedThisFrame())
            {
                _motor.RequestJump();
            }

            if (!manageCursor || Cursor.lockState == CursorLockMode.Locked)
            {
                _motor.AddLook(ReadLookDegrees());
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
