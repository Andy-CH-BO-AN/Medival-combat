using UnityEngine;

namespace MedievalCombat.Tests
{
    /// <summary>
    /// Play as fast as the machine can draw it, one sixtieth of a second of play a frame, instead of waiting for
    /// the wall clock. Physics keeps its own fixed step and the time scale is untouched, so a test plays what it
    /// played before, and a frame lasts the same however busy the machine is. (A bow's sway is still left to chance.)
    /// Only play time runs fast: sounds, <see cref="Time.unscaledTime"/> and <see cref="WaitForSecondsRealtime"/>
    /// keep to the wall clock. A test that sets play against one of those must not use this.
    /// </summary>
    internal static class TestClock
    {
        private static bool _fast;
        private static int _frameRate;

        /// <summary>From here on every frame is this fraction of a second of play. Call <see cref="Restore"/> in the tear-down.</summary>
        public static void Fast(int framesPerSecond = 60)
        {
            if (!_fast)
            {
                _fast = true;
                _frameRate = Application.targetFrameRate;
            }

            Application.targetFrameRate = -1; // a frame rate cap would hold it back to the wall clock
            Time.captureDeltaTime = 1f / framesPerSecond;
        }

        /// <summary>Back to the wall clock. Safe to call twice.</summary>
        public static void Restore()
        {
            if (!_fast)
            {
                return;
            }

            _fast = false;
            Time.captureDeltaTime = 0f;
            Application.targetFrameRate = _frameRate;
        }
    }
}
