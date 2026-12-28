using MedievalCombat.Combat;
using UnityEngine;

namespace MedievalCombat.Jobs
{
    /// <summary>
    /// Finds room for something put into a place that was built without it, as near as possible to where it
    /// should be: level ground with nothing solid on it and, for what stays there, on nobody's round (<see cref="Rounds"/>).
    /// </summary>
    public static class FreeSpot
    {
        private const float Farthest = 9f, Step = 0.6f;
        /// <summary>The ground may lie this much higher or lower than at the place asked for, and this much from corner to corner (m).</summary>
        private const float Climb = 1.2f, Level = 0.35f;

        private static readonly Collider[] InTheWay = new Collider[8];

        /// <param name="half">Half its width (X), height and depth (Z).</param>
        /// <param name="rounds">What it must not stand in the way of. If there is no such place, better in the way than nowhere.</param>
        public static bool Find(Vector3 wanted, Quaternion turn, Vector3 half, out Vector3 at, Rounds rounds = null)
        {
            Physics.SyncTransforms(); // what was built this frame counts
            if (rounds != null)
            {
                if (Nearest(wanted, turn, half, rounds, out at))
                {
                    return true;
                }

                Debug.LogWarning($"[FreeSpot] nothing free near {wanted} that is on nobody's round");
            }

            return Nearest(wanted, turn, half, null, out at);
        }

        private static bool Nearest(Vector3 wanted, Quaternion turn, Vector3 half, Rounds rounds, out Vector3 at)
        {
            for (float far = 0f; far <= Farthest; far += Step)
            {
                int around = far <= 0f ? 1 : Mathf.CeilToInt(2f * Mathf.PI * far / 0.9f);
                for (int i = 0; i < around; i++)
                {
                    Vector3 place = wanted + Quaternion.Euler(0f, i * 360f / around, 0f) * (turn * Vector3.forward) * far;
                    if ((rounds == null || !rounds.Cross(place, turn, half)) && Fits(place, turn, half, out at))
                    {
                        return true;
                    }
                }
            }

            at = wanted;
            return false;
        }

        private static bool Fits(Vector3 place, Quaternion turn, Vector3 half, out Vector3 at)
        {
            at = place;
            if (!Ground(place, out float middle))
            {
                return false;
            }

            at.y = middle;
            foreach (float x in new[] { -1f, 1f })
            {
                foreach (float z in new[] { -1f, 1f })
                {
                    if (!Ground(at + turn * new Vector3(x * half.x, 0f, z * half.z), out float corner) || Mathf.Abs(corner - middle) > Level)
                    {
                        return false;
                    }
                }
            }

            Vector3 centre = at + Vector3.up * (half.y + Level + 0.05f);
            int found = Physics.OverlapBoxNonAlloc(centre, half, InTheWay, turn, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore);
            return found == 0;
        }

        /// <summary>From a man's height down, so that no roof is taken for the ground.</summary>
        private static bool Ground(Vector3 place, out float height)
        {
            bool there = Physics.Raycast(place + Vector3.up * 1.9f, Vector3.down, out RaycastHit hit, 1.9f + Climb, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore)
                && hit.normal.y > 0.85f && MeleeCombatant.IsEnvironment(hit.collider) && Mathf.Abs(hit.point.y - place.y) <= Climb;
            height = there ? hit.point.y : 0f;
            return there;
        }
    }
}
