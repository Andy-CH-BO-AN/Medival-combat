namespace MedievalCombat.Combat
{
    /// <summary>
    /// What a man has learnt, as small changes to what his body and his weapons do: all 1 for whoever has learnt
    /// nothing, and that is everybody but the player (see <see cref="Career.Skills"/>).
    /// </summary>
    public sealed class Practice
    {
        public static readonly Practice None = new Practice();

        // Damage, by what is in his hand; that of a rider comes on top.
        public float OneHanded = 1f, TwoHanded = 1f, Bow = 1f, Riding = 1f;
        // Stamina.
        public float ShieldCost = 1f, ParryCost = 1f, HoldCost = 1f, FeintCost = 1f, KickCost = 1f, BashCost = 1f;
        /// <summary>How long he stands open when his guard is broken.</summary>
        public float GuardBreak = 1f;
        /// <summary>How much his bow arm shakes, and how fast he walks with a drawn bow.</summary>
        public float Sway = 1f, DrawnWalk = 1f;
        /// <summary>How fast his mount gathers speed, and its top speed.</summary>
        public float Spur = 1f, TopSpeed = 1f;

        /// <summary>For a blow with this weapon; a lance is driven by the mount alone.</summary>
        public float Damage(WeaponDefinition weapon, AttackKind kind, bool riding)
        {
            float hand = kind == AttackKind.Lance || weapon == null ? 1f : weapon.IsBow ? Bow : weapon.IsTwoHanded ? TwoHanded : OneHanded;
            return hand * (riding ? Riding : 1f);
        }
    }
}
