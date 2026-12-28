using UnityEngine;

namespace MedievalCombat.Combat
{
    /// <summary>Marks a collider as a body part. Weapons look for this component on what they touch.</summary>
    [RequireComponent(typeof(Collider))]
    public sealed class HitZone : MonoBehaviour
    {
        [SerializeField] private BodyZone zone = BodyZone.Torso;
        [SerializeField] private SurfaceKind surface = SurfaceKind.Flesh;
        [Tooltip("0: a person's zone, by the common rules (a head hit kills). Above 0: how much a hit here hurts instead, and it never kills outright (a mount; its armour counts on top).")]
        [SerializeField, Min(0f)] private float ownMultiplier;

        [Tooltip("What covers it. A soldier's armour is put on by his body when he is dressed.")]
        [SerializeField] private ArmourMaterial armour = ArmourMaterial.None;
        [Tooltip("A head whose helmet leaves the face bare.")]
        [SerializeField] private bool openFace;

        /// <summary>The bare face: how far round from straight ahead (degrees) and how far below level its middle is.</summary>
        private const float FaceAngle = 42f, FaceBelow = 0.25f;

        private Health _owner;
        private Collider _collider;

        public BodyZone Zone => zone;
        public SurfaceKind Surface => surface;

        public ArmourMaterial Armour => armour;

        /// <summary>A hit here kills outright, wherever on it.</summary>
        public bool IsLethal => ownMultiplier <= 0f && DamageRules.IsLethal(zone) && armour == ArmourMaterial.None;
        /// <summary>How much a hit here hurts.</summary>
        public float Multiplier => ownMultiplier > 0f ? ownMultiplier : DamageRules.Multiplier(zone);

        /// <summary>Sets the zone from code (bodies built at runtime or by editor tools).</summary>
        public void Configure(BodyZone bodyZone, SurfaceKind surfaceKind, float multiplier = 0f)
        {
            ownMultiplier = Mathf.Max(0f, multiplier);
            zone = bodyZone;
            surface = surfaceKind;
        }

        /// <summary>Covers it, or bares it again.</summary>
        public void Wear(ArmourMaterial material, bool bareFace = false)
        {
            armour = material;
            openFace = bareFace;
        }

        /// <summary>What a blow here does: whether it kills, how much it hurts, and what it struck.</summary>
        public readonly struct Verdict
        {
            public readonly bool Lethal;
            public readonly float Multiplier;
            /// <summary>What the blow had to go through; none when it found the bare face.</summary>
            public readonly ArmourMaterial Armour;

            public Verdict(bool lethal, float multiplier, ArmourMaterial armour)
            {
                Lethal = lethal;
                Multiplier = multiplier;
                Armour = armour;
            }
        }

        /// <summary>
        /// Weighs a blow. A bare head is death (not from fists or the haft of a spear). A helmet turns
        /// that into a hard knock, unless a point finds the open face. Everywhere else the armour takes
        /// its share, but not of a point put into a man who lies on the ground: there is time to find a gap.
        /// </summary>
        /// <param name="point">Where it struck (world).</param>
        /// <param name="travel">The way the blade or arrow was going (world, unit).</param>
        /// <param name="lying">He is down and cannot turn the point away.</param>
        public Verdict Judge(WeaponDefinition weapon, AttackKind kind, Vector3 point, Vector3 travel, bool shaftHit = false, bool lying = false)
        {
            bool mortal = ownMultiplier <= 0f && DamageRules.IsLethal(zone) && !shaftHit && weapon.HeadHitKills;
            if (mortal && (armour == ArmourMaterial.None || (openFace && IsPoint(kind) && IsInTheFace(point, travel))))
            {
                return new Verdict(true, Multiplier, ArmourMaterial.None);
            }

            bool findsGap = lying && kind == AttackKind.Thrust && !shaftHit && !weapon.IsBareHanded;
            ArmourMaterial met = findsGap ? ArmourMaterial.None : armour;
            float multiplier = Multiplier * ArmourRules.Factor(met, weapon, kind, shaftHit);
            return new Verdict(false, mortal ? multiplier * ArmourRules.HelmetFactor : multiplier, met);
        }

        private static bool IsPoint(AttackKind kind) => kind is AttackKind.Thrust or AttackKind.Shot or AttackKind.Lance;

        /// <summary>On the front of the head, between brow and chin, and coming at it.</summary>
        private bool IsInTheFace(Vector3 point, Vector3 travel)
        {
            if (_collider == null)
            {
                _collider = GetComponent<Collider>();
            }

            Transform t = transform;
            Vector3 face = t.forward - t.up * FaceBelow;
            return Vector3.Dot(travel, t.forward) < -0.3f && Vector3.Angle(point - _collider.bounds.center, face) < FaceAngle;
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
