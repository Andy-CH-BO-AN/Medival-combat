using System;
using UnityEngine;

namespace MedievalCombat.App
{
    /// <summary>
    /// Whether gameplay is paused (pause menu open). Freezes time, frees the cursor, and tells
    /// player input to ignore the mouse and keys. Hit-stop restores this instead of 1.
    /// </summary>
    public static class GamePause
    {
        public static bool IsPaused { get; private set; }

        /// <summary>The time scale gameplay runs at right now (0 while paused).</summary>
        public static float RunningTimeScale => IsPaused ? 0f : 1f;

        public static event Action<bool> Changed;

        private static int _changedAt = -1;

        /// <summary>
        /// Paused or resumed in this very frame. For whatever reads keys on its own in play: the key
        /// that closed the menu must not also do what it does there.
        /// </summary>
        public static bool JustChanged => Time.frameCount == _changedAt;

        public static void Pause()
        {
            if (IsPaused)
            {
                return;
            }

            IsPaused = true;
            _changedAt = Time.frameCount;
            Time.timeScale = 0f;
            Cursor.lockState = CursorLockMode.None;
            Cursor.visible = true;
            Changed?.Invoke(true);
        }

        public static void Resume()
        {
            if (!IsPaused)
            {
                return;
            }

            IsPaused = false;
            _changedAt = Time.frameCount;
            Time.timeScale = 1f;
            Cursor.lockState = CursorLockMode.Locked;
            Cursor.visible = false;
            Changed?.Invoke(false);
        }

        /// <summary>Clears the pause without touching the cursor (scene changes, tests).</summary>
        public static void Reset()
        {
            bool was = IsPaused;
            IsPaused = false;
            Time.timeScale = 1f;
            if (was)
            {
                _changedAt = Time.frameCount;
                Changed?.Invoke(false);
            }
        }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetOnDomainLoad()
        {
            IsPaused = false;
            _changedAt = -1;
            Changed = null;
        }
    }
}
