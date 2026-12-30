using UnityEngine;

namespace MedievalCombat.App
{
    /// <summary>
    /// What a menu is told to do this frame, by keyboard (arrows or WASD, Enter, Esc) or gamepad
    /// (stick or d-pad, A, B). A direction that is held repeats. Runs on unscaled time, so it works
    /// while the game is paused. This half only counts and is tested without Unity (rules-tests);
    /// the keys are read in MenuInput.Devices.cs.
    /// </summary>
    public sealed partial class MenuInput
    {
        /// <summary>A held direction repeats after this long, and then this often (s).</summary>
        private const float RepeatAfter = 0.38f, RepeatEvery = 0.1f;

        private Vector2Int _held;
        private float _repeatAt;
        private bool _waitForRest;

        /// <summary>One step this frame: x to the right, y downwards; zero most frames.</summary>
        public Vector2Int Step { get; private set; }
        /// <summary>This step comes from a direction held down, not from a new press.</summary>
        public bool IsRepeat { get; private set; }
        public bool Confirm { get; private set; }
        public bool Back { get; private set; }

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

        /// <summary>Turns a held direction into steps: at once, then again and again.</summary>
        public void Repeat(Vector2Int direction, float now)
        {
            Step = Vector2Int.zero;
            IsRepeat = false;
            if (_waitForRest)
            {
                _waitForRest = direction != Vector2Int.zero;
                _held = direction; // the stick has to come all the way back
                if (_waitForRest)
                {
                    return;
                }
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
    }
}
