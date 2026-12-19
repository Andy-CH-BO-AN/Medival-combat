using UnityEngine;

namespace MedievalCombat.Combat
{
    /// <summary>What a struck thing is made of. Picks the impact particles (and later, sounds).</summary>
    public enum SurfaceKind
    {
        Flesh,
        Straw,
        Wood,
        Metal,
        Stone,
        Dirt,
    }

    /// <summary>
    /// Tags an environment collider with its material. Colliders without one count as stone.
    /// Body parts carry their surface on HitZone instead.
    /// </summary>
    public sealed class Surface : MonoBehaviour
    {
        [SerializeField] private SurfaceKind kind = SurfaceKind.Stone;

        public SurfaceKind Kind
        {
            get => kind;
            set => kind = value;
        }

        public static SurfaceKind Of(Collider collider)
        {
            if (collider == null)
            {
                return SurfaceKind.Stone;
            }

            if (collider.TryGetComponent(out HitZone zone))
            {
                return zone.Surface;
            }

            Surface surface = collider.GetComponentInParent<Surface>();
            return surface != null ? surface.Kind : SurfaceKind.Stone;
        }
    }
}
