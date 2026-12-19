namespace MedievalCombat.Combat
{
    public enum BodyZone
    {
        Head,
        Torso,
        Arm,
        Leg,
    }

    /// <summary>How much a hit on each zone hurts. A head hit always kills.</summary>
    public static class DamageRules
    {
        public static bool IsLethal(BodyZone zone) => zone == BodyZone.Head;

        public static float Multiplier(BodyZone zone)
        {
            switch (zone)
            {
                case BodyZone.Torso: return 1f;
                case BodyZone.Leg: return 0.75f;
                case BodyZone.Arm: return 0.6f;
                default: return 1f;
            }
        }

        public static float Damage(BodyZone zone, float baseDamage, float speedFactor)
        {
            return IsLethal(zone) ? float.PositiveInfinity : baseDamage * Multiplier(zone) * speedFactor;
        }
    }
}
