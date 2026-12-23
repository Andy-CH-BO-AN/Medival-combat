using UnityEngine;

namespace MedievalCombat.Combat
{
    /// <summary>Marks a collider as a body part. Weapons look for this component on what they touch.</summary>
    [RequireComponent(typeof(Collider))]
    public sealed class HitZone : MonoBehaviour
    {
        [SerializeField] private BodyZone zone = BodyZone.Torso;
        [SerializeField] private SurfaceKind surface = SurfaceKind.Flesh;
        [Tooltip("0: a person's zone, by the common rules (a head hit kills). Above 0: how much a hit here hurts instead, and it never kills outright (a mount; later, armour).")]
        [SerializeField, Min(0f)] private float ownMultiplier;

        private Health _owner;

        public BodyZone Zone => zone;
        public SurfaceKind Surface => surface;

        /// <summary>A hit here kills outright.</summary>
        public bool IsLethal => ownMultiplier <= 0f && DamageRules.IsLethal(zone);
        /// <summary>How much a hit here hurts.</summary>
        public float Multiplier => ownMultiplier > 0f ? ownMultiplier : DamageRules.Multiplier(zone);

        /// <summary>Sets the zone from code (bodies built at runtime or by editor tools).</summary>
        public void Configure(BodyZone bodyZone, SurfaceKind surfaceKind, float multiplier = 0f)
        {
            ownMultiplier = Mathf.Max(0f, multiplier);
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
