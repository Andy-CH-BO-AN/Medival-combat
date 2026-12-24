using UnityEngine;

namespace MedievalCombat.Combat
{
    /// <summary>
    /// One weapon contact. Direction is the blade's travel direction at impact (world, unit): across
    /// the swing for a cut, along the blade for a thrust.
    /// </summary>
    public readonly struct HitInfo
    {
        public readonly BodyZone Zone;
        public readonly float Damage;
        public readonly bool Lethal;
        public readonly Vector3 Point;
        public readonly Vector3 Direction;
        public readonly float Speed;
        public readonly GameObject Attacker;
        public readonly WeaponDefinition Weapon;
        public readonly AttackKind Kind;
        /// <summary>Struck with the shaft (behind a spear's head): weak and never lethal.</summary>
        public readonly bool ShaftHit;
        /// <summary>What it had to go through.</summary>
        public readonly ArmourMaterial Armour;

        public HitInfo(BodyZone zone, float damage, bool lethal, Vector3 point, Vector3 direction, float speed,
            GameObject attacker, WeaponDefinition weapon, AttackKind kind = AttackKind.Swing, bool shaftHit = false, ArmourMaterial armour = ArmourMaterial.None)
        {
            Zone = zone;
            Damage = damage;
            Lethal = lethal;
            Point = point;
            Direction = direction;
            Speed = speed;
            Attacker = attacker;
            Weapon = weapon;
            Kind = kind;
            ShaftHit = shaftHit;
            Armour = armour;
        }

        /// <summary>What it struck, for sparks and sounds: metal armour, or whatever the zone itself is.</summary>
        public SurfaceKind SurfaceOn(HitZone zone) =>
            Armour.IsMetal() ? SurfaceKind.Metal : zone != null ? zone.Surface : SurfaceKind.Flesh;
    }
}
