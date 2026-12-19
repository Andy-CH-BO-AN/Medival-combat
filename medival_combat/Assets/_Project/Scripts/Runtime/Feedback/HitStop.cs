using UnityEngine;

namespace MedievalCombat.Feedback
{
    /// <summary>
    /// Freezes the game for a few frames on impact so blows read as heavy. Both fighters freeze
    /// together (freezing only the target looks like a hitch). Overlapping requests extend the
    /// freeze to the latest end time. Without an instance in the scene requests do nothing.
    /// </summary>
    public sealed class HitStop : MonoBehaviour
    {
        [Tooltip("Time scale during the freeze. A little above 0 keeps particles creeping.")]
        [SerializeField, Range(0f, 1f)] private float frozenTimeScale = 0.02f;

        private static HitStop _instance;

        private float _releaseAt;
        private bool _active;

        public static bool IsActive => _instance != null && _instance._active;

        public static void Request(float seconds)
        {
            if (_instance == null || seconds <= 0f)
            {
                return;
            }

            _instance.Begin(seconds);
        }

        private void OnEnable() => _instance = this;

        private void OnDisable()
        {
            if (_instance == this)
            {
                _instance = null;
            }

            End();
        }

        private void Begin(float seconds)
        {
            _releaseAt = Mathf.Max(_releaseAt, Time.unscaledTime + seconds);
            if (!_active)
            {
                _active = true;
                Time.timeScale = frozenTimeScale;
            }
        }

        private void Update()
        {
            if (_active && Time.unscaledTime >= _releaseAt)
            {
                End();
            }
        }

        private void End()
        {
            if (!_active)
            {
                return;
            }

            _active = false;
            _releaseAt = 0f;
            Time.timeScale = MedievalCombat.App.GamePause.RunningTimeScale; // stay frozen if the game was paused meanwhile
        }
    }
}
