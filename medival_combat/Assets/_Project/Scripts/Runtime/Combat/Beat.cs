using UnityEngine;

namespace MedievalCombat.Combat
{
    /// <summary>
    /// How often somebody moves on: every frame, or, where nobody looks, only every second or third, and then by all
    /// the time that has gone by. Everything of him keeps to the same beat, and a mount to its rider's: thinking,
    /// walking, his weapon and his body, so nothing of him is ever ahead of the rest.
    /// </summary>
    public sealed class Beat
    {
        private static int s_next;

        private readonly int _turn = s_next++; // not all of them in one frame
        private int _frame = -1, _lastOn = -1;
        private float _kept, _elapsed;
        private bool _on = true;

        /// <summary>He moves on every so many frames.</summary>
        public int Every { get; set; } = 1;

        /// <summary>He moves on this frame.</summary>
        public bool IsOn
        {
            get
            {
                Count();
                return _on;
            }
        }

        /// <summary>The time since he last moved on (s), in a frame in which he does.</summary>
        public float DeltaTime
        {
            get
            {
                Count();
                return _elapsed;
            }
        }

        /// <summary>The frame in which he moved on before this one.</summary>
        public int Before { get; private set; } = -1;

        private void Count()
        {
            int frame = Time.frameCount;
            if (_frame == frame)
            {
                return;
            }

            if (_frame != frame - 1)
            {
                _kept = 0f; // he was away
            }

            _frame = frame;
            _kept += Time.deltaTime;
            _on = Every <= 1 || (frame + _turn) % Every == 0;
            if (_on)
            {
                (Before, _lastOn) = (_lastOn, frame);
                _elapsed = _kept;
                _kept = 0f;
            }
        }
    }
}
