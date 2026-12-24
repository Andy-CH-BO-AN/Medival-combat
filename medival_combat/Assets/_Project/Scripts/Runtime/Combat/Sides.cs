using MedievalCombat.Mounts;

namespace MedievalCombat.Combat
{
    /// <summary>
    /// Who fights for whom (<see cref="MeleeCombatant.Side"/>). Everything that has to tell a friend from an
    /// enemy asks here: blades, arrows, shoves, mounts and whoever picks a target.
    /// </summary>
    public static class Sides
    {
        /// <summary>For nobody but himself: anyone may strike him, and he anyone.</summary>
        public const int None = 0;
        public const int First = 1, Second = 2;
        /// <summary>The people of a town.</summary>
        public const int Townsfolk = 3;

        public static bool AreFriends(MeleeCombatant a, MeleeCombatant b) =>
            a != null && b != null && a.Side != None && a.Side == b.Side;

        /// <summary>A mount belongs to the side of whoever rides it.</summary>
        public static bool AreFriends(MeleeCombatant a, Health b) => a != null && a.Side != None && AreFriends(a, FighterOf(b));

        /// <summary>Of two armies that fight each other. Townsfolk, and who fights for himself, are looked for by nobody.</summary>
        public static bool AreEnemies(MeleeCombatant a, MeleeCombatant b) =>
            a.Side != b.Side && a.Side is (First or Second) && b.Side is (First or Second);

        /// <summary>The same for whoever this body belongs to; the rider for a mount.</summary>
        public static bool AreEnemies(MeleeCombatant a, Health b)
        {
            MeleeCombatant other = FighterOf(b);
            return other != null && AreEnemies(a, other);
        }

        private static MeleeCombatant FighterOf(Health health)
        {
            if (health == null)
            {
                return null;
            }

            if (health.TryGetComponent(out MeleeCombatant fighter))
            {
                return fighter;
            }

            return health.TryGetComponent(out Mount mount) && mount.Rider != null ? mount.Rider.GetComponent<MeleeCombatant>() : null;
        }
    }
}
