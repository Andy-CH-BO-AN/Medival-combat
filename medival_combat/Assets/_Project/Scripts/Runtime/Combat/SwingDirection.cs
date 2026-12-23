using UnityEngine;

namespace MedievalCombat.Combat
{
    /// <summary>
    /// The way the blade travels across the attacker's view, clockwise from straight up.
    /// Down is an overhead strike, Left is a slash from the right side to the left.
    /// </summary>
    public enum SwingDirection
    {
        Up = 0,
        UpRight = 1,
        Right = 2,
        DownRight = 3,
        Down = 4,
        DownLeft = 5,
        Left = 6,
        UpLeft = 7,
    }

    public static class SwingDirections
    {
        public const int Count = 8;
        private const string Arrows = "↑↗→↘↓↙←↖";

        /// <summary>Unit vector in view space (x right, y up).</summary>
        public static Vector2 ToVector(this SwingDirection direction)
        {
            float radians = (90f - (int)direction * 45f) * Mathf.Deg2Rad;
            return new Vector2(Mathf.Cos(radians), Mathf.Sin(radians));
        }

        /// <summary>
        /// Snaps a screen-space movement (e.g. mouse delta, y up) to the nearest of the 8 directions.
        /// Returns false when the movement is shorter than minMagnitude.
        /// </summary>
        public static bool TryFromScreenDelta(Vector2 delta, float minMagnitude, out SwingDirection direction)
        {
            if (delta.sqrMagnitude < minMagnitude * minMagnitude || delta == Vector2.zero)
            {
                direction = default;
                return false;
            }

            float angle = Mathf.Atan2(delta.y, delta.x) * Mathf.Rad2Deg;
            int index = Mathf.RoundToInt((90f - angle) / 45f);
            direction = (SwingDirection)(((index % Count) + Count) % Count);
            return true;
        }

        /// <summary>The blade travels upwards: a cut from below.</summary>
        public static bool IsRising(this SwingDirection direction) =>
            direction == SwingDirection.Up || direction == SwingDirection.UpLeft || direction == SwingDirection.UpRight;

        public static string Arrow(this SwingDirection direction) => Arrows[(int)direction].ToString();
    }
}
