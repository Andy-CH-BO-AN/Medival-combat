using UnityEngine;
using UnityEngine.InputSystem;

namespace MedievalCombat.App
{
    /// <summary>
    /// What a menu is told to do this frame, by keyboard (arrows or WASD, Enter, Esc) or gamepad
    /// (stick or d-pad, A, B). A direction that is held repeats. Runs on unscaled time, so it works
    /// while the game is paused.
    /// </summary>
    public sealed class MenuInput
    {
        /// <summary>A held direction repeats after this long, and then this often (s).</summary>
        private const float RepeatAfter = 0.38f, RepeatEvery = 0.1f;
        /// <summary>The stick counts as pushed from the first, and until it is back under the second.</summary>
        private const float StickOn = 0.55f, StickOff = 0.35f;

        private Vector2Int _held;
        private float _repeatAt;
        private bool _waitForRest;

        /// <summary>One step this frame: x to the right, y downwards; zero most frames.</summary>
        public Vector2Int Step { get; private set; }
        /// <summary>This step comes from a direction held down, not from a new press.</summary>
        public bool IsRepeat { get; private set; }
        public bool Confirm { get; private set; }
        public bool Back { get; private set; }

        /// <summary>Call once a frame while the menu is open.</summary>
        public void Read()
        {
            Keyboard keyboard = Keyboard.current;
            Gamepad pad = Gamepad.current;
            Confirm = ConfirmPressed;
            Back = (keyboard != null && keyboard.escapeKey.wasPressedThisFrame) || (pad != null && pad.buttonEast.wasPressedThisFrame);
            Repeat(Direction(keyboard, pad, _held), Time.unscaledTime);
        }

        /// <summary>
        /// Call when the menu opens: a direction already held (he was walking) does nothing until
        /// it has been let go.
        /// </summary>
        public void Reset()
        {
            _waitForRest = true;
            _held = Step = Vector2Int.zero;
            Confirm = Back = IsRepeat = false;
        }

        /// <summary>Enter, or the gamepad's A. Not with Cmd or Alt, which switch to full screen.</summary>
        public static bool ConfirmPressed => EnterPressed || (Gamepad.current != null && Gamepad.current.buttonSouth.wasPressedThisFrame);

        /// <summary>Enter alone, without the Cmd or Alt that switch to full screen.</summary>
        public static bool EnterPressed
        {
            get
            {
                Keyboard keyboard = Keyboard.current;
                return keyboard != null
                    && (keyboard.enterKey.wasPressedThisFrame || keyboard.numpadEnterKey.wasPressedThisFrame)
                    && !keyboard.leftCommandKey.isPressed && !keyboard.rightCommandKey.isPressed
                    && !keyboard.leftAltKey.isPressed && !keyboard.rightAltKey.isPressed;
            }
        }

        /// <summary>Esc, or the gamepad's Start: opens the pause menu and closes it again.</summary>
        public static bool PausePressed =>
            (Keyboard.current != null && Keyboard.current.escapeKey.wasPressedThisFrame) || StartPressed;

        /// <summary>The gamepad's Start, which closes a menu from any of its pages.</summary>
        public static bool StartPressed => Gamepad.current != null && Gamepad.current.startButton.wasPressedThisFrame;

        /// <summary>Turns a held direction into steps: at once, then again and again.</summary>
        public void Repeat(Vector2Int direction, float now)
        {
            Step = Vector2Int.zero;
            IsRepeat = false;
            if (_waitForRest)
            {
                _waitForRest = direction != Vector2Int.zero;
                return;
            }

            if (direction != _held)
            {
                _held = direction;
                Step = direction;
                _repeatAt = now + RepeatAfter;
            }
            else if (direction != Vector2Int.zero && now >= _repeatAt)
            {
                Step = direction;
                IsRepeat = true;
                _repeatAt = now + RepeatEvery;
            }
        }

        private static Vector2Int Direction(Keyboard keyboard, Gamepad pad, Vector2Int held)
        {
            int x = 0, y = 0;
            if (keyboard != null)
            {
                x += Held(keyboard.rightArrowKey.isPressed || keyboard.dKey.isPressed) - Held(keyboard.leftArrowKey.isPressed || keyboard.aKey.isPressed);
                y += Held(keyboard.downArrowKey.isPressed || keyboard.sKey.isPressed) - Held(keyboard.upArrowKey.isPressed || keyboard.wKey.isPressed);
            }

            if (pad != null)
            {
                Vector2 stick = pad.leftStick.ReadValue();
                x += Held(Pushed(stick.x, held.x > 0) || pad.dpad.right.isPressed) - Held(Pushed(-stick.x, held.x < 0) || pad.dpad.left.isPressed);
                y += Held(Pushed(-stick.y, held.y > 0) || pad.dpad.down.isPressed) - Held(Pushed(stick.y, held.y < 0) || pad.dpad.up.isPressed);
            }

            // One way at a time: up and down win.
            return y != 0 ? new Vector2Int(0, y > 0 ? 1 : -1) : new Vector2Int(x > 0 ? 1 : x < 0 ? -1 : 0, 0);
        }

        private static bool Pushed(float stick, bool already) => stick > (already ? StickOff : StickOn);

        private static int Held(bool pressed) => pressed ? 1 : 0;
    }
}
