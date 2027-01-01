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
        /// <summary>Those who fall upon a town: enemies to whoever stands with anybody.</summary>
        public const int Raiders = 4;
        /// <summary>From here on each side is one man, who fights all the others of these (<see cref="AloneAs"/>).</summary>
        private const int FirstAlone = 5, MostAlone = 8;
        /// <summary>All of these are below this.</summary>
        internal const int Count = FirstAlone + MostAlone;

        /// <summary>The side of the man with this number, from 0, where everybody fights everybody.</summary>
        public static int AloneAs(int number) => FirstAlone + number % MostAlone;

        private static bool IsAlone(int side) => side >= FirstAlone;

        private static bool IsArmy(int side) => side is First or Second;

        public static bool AreFriends(MeleeCombatant a, MeleeCombatant b) =>
            a != null && b != null && a.Side != None && a.Side == b.Side;

        /// <summary>A mount belongs to the side of whoever rides it.</summary>
        public static bool AreFriends(MeleeCombatant a, Health b) => a != null && a.Side != None && AreFriends(a, FighterOf(b));

        /// <summary>
        /// Of two armies that fight each other, two who fight alone against all, or raiders and anybody of another side. Otherwise townsfolk, and
        /// always who fights for himself, are looked for by nobody.
        /// </summary>
        public static bool AreEnemies(MeleeCombatant a, MeleeCombatant b) => AreEnemies(a.Side, b.Side);

        internal static bool AreEnemies(int a, int b) =>
            a != b && a != None && b != None && (a == Raiders || b == Raiders || (IsArmy(a) && IsArmy(b)) || (IsAlone(a) && IsAlone(b)));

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
