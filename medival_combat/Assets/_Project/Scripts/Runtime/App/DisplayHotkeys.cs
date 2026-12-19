using UnityEngine;
using UnityEngine.InputSystem;

namespace MedievalCombat.App
{
    /// <summary>
    /// F11 (or Cmd/Alt + Enter) toggles fullscreen in a built game.
    /// In the Editor the Game view cannot go fullscreen from script: use Play Maximized there.
    /// </summary>
    public sealed class DisplayHotkeys : MonoBehaviour
    {
        private void Update()
        {
            Keyboard keyboard = Keyboard.current;
            if (keyboard == null)
            {
                return;
            }

            bool modifierEnter = keyboard.enterKey.wasPressedThisFrame &&
                                 (keyboard.leftCommandKey.isPressed || keyboard.rightCommandKey.isPressed ||
                                  keyboard.leftAltKey.isPressed || keyboard.rightAltKey.isPressed);
            if (keyboard.f11Key.wasPressedThisFrame || modifierEnter)
            {
                ToggleFullscreen();
            }
        }

        private static void ToggleFullscreen()
        {
#if UNITY_EDITOR
            Debug.Log("[DisplayHotkeys] Fullscreen works in a built game. In the Editor use Play Maximized (Game view toolbar).");
#else
            Screen.fullScreenMode = Screen.fullScreen ? FullScreenMode.Windowed : FullScreenMode.FullScreenWindow;
#endif
        }
    }
}
