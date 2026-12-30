using UnityEngine;
using UnityEngine.InputSystem;

namespace MedievalCombat.App
{
    /// <summary>The half that reads the keyboard and the gamepad.</summary>
    public sealed partial class MenuInput
    {
        /// <summary>The stick counts as pushed from the first, and until it is back under the second.</summary>
        private const float StickOn = 0.55f, StickOff = 0.35f;

        private static int _takenAt = -1;
        private static bool _usingPad;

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
        /// Marks this frame's keys as used, by a menu that opens or closes on one: Esc that shuts a
        /// list must not also open the pause menu, nor Enter on 繼續 start the next fight.
        /// </summary>
        public static void Take() => _takenAt = Time.frameCount;

        /// <summary>No menu has used this frame's keys yet.</summary>
        public static bool Free => Time.frameCount != _takenAt;

        /// <summary>Whether the last thing touched was a gamepad: which keys the hints name.</summary>
        public static bool UsingPad
        {
            get
            {
                Gamepad pad = Gamepad.current;
                if (pad != null && (pad.leftStick.ReadValue().sqrMagnitude > 0.2f || pad.rightStick.ReadValue().sqrMagnitude > 0.2f
                    || pad.buttonSouth.isPressed || pad.buttonNorth.isPressed || pad.buttonWest.isPressed || pad.buttonEast.isPressed
                    || pad.startButton.isPressed || pad.selectButton.isPressed || pad.leftShoulder.isPressed || pad.rightShoulder.isPressed))
                {
                    _usingPad = true;
                }
                else if (pad == null || (Keyboard.current != null && Keyboard.current.anyKey.isPressed)
                    || (Mouse.current != null && Mouse.current.delta.ReadValue().sqrMagnitude > 4f))
                {
                    _usingPad = false;
                }

                return _usingPad;
            }
        }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetOnDomainLoad()
        {
            _takenAt = -1; // statics survive when domain reload is off
            _usingPad = false;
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
                    && !SystemKeyHeld(keyboard);
            }
        }

        /// <summary>Tab alone (with Cmd or Alt it is another window's), or the gamepad's View.</summary>
        public static bool ListPressed =>
            (Keyboard.current != null && Keyboard.current.tabKey.wasPressedThisFrame && !SystemKeyHeld(Keyboard.current))
            || (Gamepad.current != null && Gamepad.current.selectButton.wasPressedThisFrame);

        /// <summary>The same keys, held down.</summary>
        public static bool ListHeld =>
            (Keyboard.current != null && Keyboard.current.tabKey.isPressed && !SystemKeyHeld(Keyboard.current))
            || (Gamepad.current != null && Gamepad.current.selectButton.isPressed);

        private static bool SystemKeyHeld(Keyboard keyboard) =>
            keyboard.leftCommandKey.isPressed || keyboard.rightCommandKey.isPressed
            || keyboard.leftAltKey.isPressed || keyboard.rightAltKey.isPressed;

        /// <summary>Esc, or the gamepad's Start: opens the pause menu and closes it again.</summary>
        public static bool PausePressed =>
            (Keyboard.current != null && Keyboard.current.escapeKey.wasPressedThisFrame) || StartPressed;

        /// <summary>The gamepad's Start, which closes a menu from any of its pages.</summary>
        public static bool StartPressed => Gamepad.current != null && Gamepad.current.startButton.wasPressedThisFrame;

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
