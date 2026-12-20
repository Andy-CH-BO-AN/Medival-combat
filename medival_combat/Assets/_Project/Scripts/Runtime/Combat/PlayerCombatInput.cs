using UnityEngine;
using UnityEngine.InputSystem;

namespace MedievalCombat.Combat
{
    /// <summary>
    /// Turns the Attack button into a directional swing. The direction is the way the mouse
    /// (or right stick) moved during the last short window before the click, snapped to 8
    /// directions: flick down for an overhead, right-to-left for a forehand, and so on.
    /// With no recent movement the last direction is reused.
    ///
    /// The Thrust button (Q, middle click) drives the point straight at the crosshair instead.
    ///
    /// Holding Block raises the weapon. A block only starts on a fresh press (buffered briefly, so
    /// a press during a recovery still counts): holding the button through an enemy swing is a
    /// normal block, pressing just before it lands is a parry.
    /// </summary>
    [DefaultExecutionOrder(-90)]
    [RequireComponent(typeof(MeleeCombatant))]
    public sealed class PlayerCombatInput : MonoBehaviour
    {
        [Tooltip("How far back (s) mouse movement counts towards the swing direction.")]
        [SerializeField, Range(0.03f, 0.5f)] private float directionWindow = 0.12f;
        [Tooltip("Mouse movement (pixels) needed inside the window to pick a new direction.")]
        [SerializeField, Min(0f)] private float minMousePixels = 6f;
        [Tooltip("Stick deflection needed to pick a direction with a gamepad.")]
        [SerializeField, Range(0f, 1f)] private float minStickDeflection = 0.5f;
        [SerializeField] private SwingDirection defaultDirection = SwingDirection.Left;
        [Tooltip("Ignore clicks while the cursor is free (the click that re-locks it should not attack).")]
        [SerializeField] private bool requireLockedCursor = true;
        [Tooltip("A block press is remembered this long while the weapon is busy (s).")]
        [SerializeField, Range(0f, 0.5f)] private float blockBuffer = 0.15f;

        private const int HistorySize = 64;

        private readonly Vector2[] _deltas = new Vector2[HistorySize];
        private readonly float[] _times = new float[HistorySize];
        private int _head;

        private MeleeCombatant _combatant;
        private bool _cursorWasLocked;
        private float _blockPressedAt = float.NegativeInfinity;
        private InputAction _attack;
        private InputAction _block;
        private InputAction _thrust;
        private InputAction _look;

        /// <summary>When true the player cannot attack or block (e.g. while dead).</summary>
        public bool Suppressed { get; set; }

        public SwingDirection PredictedDirection { get; private set; }

        public bool RequireLockedCursor
        {
            get => requireLockedCursor;
            set => requireLockedCursor = value;
        }

        private void Awake()
        {
            _combatant = GetComponent<MeleeCombatant>();
            PredictedDirection = defaultDirection;
            if (_attack == null && InputSystem.actions != null)
            {
                Bind(InputSystem.actions);
            }
        }

        public void Bind(InputActionAsset actions)
        {
            InputActionMap player = actions.FindActionMap("Player", throwIfNotFound: true);
            _attack = player.FindAction("Attack", throwIfNotFound: true);
            _block = player.FindAction("Block", throwIfNotFound: true);
            _thrust = player.FindAction("Thrust", throwIfNotFound: false);
            _look = player.FindAction("Look", throwIfNotFound: true);
            player.Enable();
        }

        private void Update()
        {
            if (_attack == null)
            {
                return;
            }

            if (MedievalCombat.App.GamePause.IsPaused)
            {
                _cursorWasLocked = false; // the click on 繼續 must not also swing
                _combatant.EndBlock();
                return;
            }

            RecordLook();
            UpdatePredictedDirection();

            // Use last frame's lock state: the click that re-locks the cursor must not also swing.
            bool cursorOk = !requireLockedCursor || _cursorWasLocked;
            _cursorWasLocked = Cursor.lockState == CursorLockMode.Locked;
            if (Suppressed || !cursorOk)
            {
                _combatant.EndBlock();
                return;
            }

            UpdateBlock();
            if (_attack.WasPressedThisFrame())
            {
                _combatant.TryStartAttack(PredictedDirection);
            }
            else if (_thrust != null && _thrust.WasPressedThisFrame())
            {
                _combatant.TryStartThrust();
            }
        }

        private void UpdateBlock()
        {
            if (_block.WasPressedThisFrame())
            {
                _blockPressedAt = Time.unscaledTime;
            }

            bool held = _block.IsPressed();
            if (!held)
            {
                _combatant.EndBlock();
                return;
            }

            if (!_combatant.IsBlocking && Time.unscaledTime - _blockPressedAt <= blockBuffer && _combatant.TryStartBlock())
            {
                _blockPressedAt = float.NegativeInfinity;
            }
        }

        private void RecordLook()
        {
            Vector2 value = _look.ReadValue<Vector2>();
            if (_look.activeControl?.device is Gamepad || _look.activeControl?.device is Joystick)
            {
                // A stick is a held position: its direction is the intent, not its motion.
                if (value.magnitude >= minStickDeflection)
                {
                    SwingDirections.TryFromScreenDelta(value, 0f, out SwingDirection stickDirection);
                    PredictedDirection = stickDirection;
                }

                return;
            }

            _head = (_head + 1) % HistorySize;
            _deltas[_head] = value;
            _times[_head] = Time.unscaledTime;
        }

        private void UpdatePredictedDirection()
        {
            float since = Time.unscaledTime - directionWindow;
            Vector2 sum = Vector2.zero;
            for (int i = 0; i < HistorySize; i++)
            {
                int index = (_head - i + HistorySize) % HistorySize;
                if (_times[index] < since)
                {
                    break;
                }

                sum += _deltas[index];
            }

            if (SwingDirections.TryFromScreenDelta(sum, minMousePixels, out SwingDirection direction))
            {
                PredictedDirection = direction;
            }
        }
    }
}
