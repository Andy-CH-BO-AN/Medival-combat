using MedievalCombat.Combat;
using UnityEngine;

namespace MedievalCombat.Mounts
{
    /// <summary>Finding the ground under a point: scenery only, never a body, a mount or an unseen wall.</summary>
    public static class MountGround
    {
        private static readonly RaycastHit[] Hits = new RaycastHit[64];
        private static int _limbs;

        /// <summary>The limbs of those on their feet.</summary>
        private static int Limbs => _limbs != 0 ? _limbs : _limbs = LayerMask.GetMask(Mannequin.LimbsLayerName);

        /// <summary>All but the limbs of those on their feet: eleven a man in a crowd, and none of them is ground or a wall.</summary>
        internal static int Solid => Physics.DefaultRaycastLayers & ~Limbs;
        internal static int AllButLimbs => ~Limbs;

        /// <summary>The ground below this point, looking from a little above it down as far as given.</summary>
        public static bool Below(Vector3 point, out Vector3 ground, float above = 1.2f, float down = 6f)
        {
            int count = Physics.RaycastNonAlloc(point + Vector3.up * above, Vector3.down, Hits, above + down,
                Solid, QueryTriggerInteraction.Ignore);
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

        /// <summary>What is trodden on below this point: the nearest thing that is no part of a man or a mount.</summary>
        internal static bool Underfoot(Vector3 from, float down, out RaycastHit ground)
        {
            int count = Physics.RaycastNonAlloc(from, Vector3.down, Hits, down, AllButLimbs, QueryTriggerInteraction.Ignore);
            int nearest = -1;
            for (int i = 0; i < count; i++)
            {
                Collider other = Hits[i].collider;
                if ((nearest < 0 || Hits[i].distance < Hits[nearest].distance) && !other.TryGetComponent(out HitZone _)
                    && other.GetComponentInParent<MeleeCombatant>() == null && other.GetComponentInParent<Mount>() == null)
                {
                    nearest = i;
                }
            }

            ground = nearest >= 0 ? Hits[nearest] : default;
            return nearest >= 0;
        }
    }
}
