using MedievalCombat.Combat;
using UnityEngine;

namespace MedievalCombat.Mounts
{
    /// <summary>Finding the ground under a point: scenery only, never a body, a mount or an unseen wall.</summary>
    public static class MountGround
    {
        private static readonly RaycastHit[] Hits = new RaycastHit[16];

        /// <summary>The ground below this point, looking from a little above it down as far as given.</summary>
        public static bool Below(Vector3 point, out Vector3 ground, float above = 1.2f, float down = 6f)
        {
            int count = Physics.RaycastNonAlloc(point + Vector3.up * above, Vector3.down, Hits, above + down,
                Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore);
            float best = float.PositiveInfinity;
            ground = point;
            for (int i = 0; i < count; i++)
            {
                if (Hits[i].distance < best && MeleeCombatant.IsEnvironment(Hits[i].collider))
                {
                    best = Hits[i].distance;
                    ground = Hits[i].point;
                }
            }

            return !float.IsPositiveInfinity(best);
        }
    }
}
