using System.Collections.Generic;
using UnityEngine;

namespace MedievalCombat.Lobby
{
    /// <summary>
    /// Which of several things someone looks at. It is generous: the crosshair only has to be near,
    /// more so for small things close by, and what is looked at already is kept until another is
    /// clearly nearer, so the name does not flicker between two weapons on a rack.
    /// </summary>
    public static class Gaze
    {
        /// <summary>How far beside its edge the crosshair may be (degrees).</summary>
        public const float Slack = 3.5f;
        /// <summary>How much better another has to be to take over (degrees).</summary>
        private const float Keep = 1.2f;
        /// <summary>What each metre of distance counts against it (degrees).</summary>
        private const float PerMetre = 0.25f;

        public readonly struct Target
        {
            public readonly Vector3 Point;
            public readonly float Size;
            public readonly float Reach;

            public Target(Vector3 point, float size, float reach)
            {
                Point = point;
                Size = size;
                Reach = reach;
            }
        }

        /// <summary>The place in the list of the one looked at, or −1. <paramref name="current"/> is the last answer.</summary>
        public static int Pick(Vector3 eye, Vector3 forward, IReadOnlyList<Target> targets, int current)
        {
            int best = -1;
            float bestScore = float.PositiveInfinity;
            for (int i = 0; i < targets.Count; i++)
            {
                Target target = targets[i];
                Vector3 to = target.Point - eye;
                float distance = to.magnitude;
                if (distance > target.Reach || distance < 0.05f)
                {
                    continue;
                }

                float half = Mathf.Atan2(target.Size, distance) * Mathf.Rad2Deg;
                float off = Vector3.Angle(forward, to);
                if (off > half + Slack)
                {
                    continue;
                }

                // By how far off its middle is; what is far behind (a gate) gives way to what is close.
                float score = off + Mathf.Min(distance, 20f) * PerMetre - (i == current ? Keep : 0f);
                if (score < bestScore)
                {
                    bestScore = score;
                    best = i;
                }
            }

            return best;
        }
    }
}
