using UnityEngine;

namespace MedievalCombat.Combat
{
    /// <summary>One weapon contact. Direction is the blade's travel direction at impact (world, unit).</summary>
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

        public HitInfo(BodyZone zone, float damage, bool lethal, Vector3 point, Vector3 direction, float speed,
            GameObject attacker, WeaponDefinition weapon)
        {
            Zone = zone;
            Damage = damage;
            Lethal = lethal;
            Point = point;
            Direction = direction;
            Speed = speed;
            Attacker = attacker;
            Weapon = weapon;
        }
    }
}
