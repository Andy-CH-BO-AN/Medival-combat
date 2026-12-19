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
        [Tooltip("Degrees of view rotation per pixel of mouse movement.")]
        [SerializeField, Min(0f)] private float mouseSensitivity = 0.08f;
        [Tooltip("Degrees per second at full stick deflection.")]
        [SerializeField, Min(0f)] private float stickLookSpeed = 180f;
        [SerializeField] private bool invertY;
        [Tooltip("Lock and hide the cursor while playing; Esc releases it, a click takes it back.")]
        [SerializeField] private bool manageCursor = true;

        private FirstPersonMotor _motor;
        private InputAction _move;
        private InputAction _look;
        private InputAction _jump;
        private InputAction _sprint;

        public bool ManageCursor
        {
            get => manageCursor;
            set => manageCursor = value;
        }

        private void Awake()
        {
            _motor = GetComponent<FirstPersonMotor>();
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

            UpdateCursor();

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

            return degrees;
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
