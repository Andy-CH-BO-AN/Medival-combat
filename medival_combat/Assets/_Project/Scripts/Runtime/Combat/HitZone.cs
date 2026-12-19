using UnityEngine;

namespace MedievalCombat.Combat
{
    /// <summary>Marks a collider as a body part. Weapons look for this component on what they touch.</summary>
    [RequireComponent(typeof(Collider))]
    public sealed class HitZone : MonoBehaviour
    {
        [SerializeField] private BodyZone zone = BodyZone.Torso;
        [SerializeField] private SurfaceKind surface = SurfaceKind.Flesh;

        private Health _owner;

        public BodyZone Zone => zone;
        public SurfaceKind Surface => surface;

        /// <summary>Sets the zone from code (bodies built at runtime or by editor tools).</summary>
        public void Configure(BodyZone bodyZone, SurfaceKind surfaceKind)
        {
            zone = bodyZone;
            surface = surfaceKind;
        }

        public Health Owner
        {
            get
            {
                if (_owner == null)
                {
                    _owner = GetComponentInParent<Health>();
                }

                return _owner;
            }
        }
    }
}
