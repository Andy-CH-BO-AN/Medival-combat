using System;
using System.Collections.Generic;
using MedievalCombat.App;
using MedievalCombat.Characters;
using MedievalCombat.Combat;
using MedievalCombat.Jobs;
using MedievalCombat.Mounts;

namespace MedievalCombat.Invasions
{
    /// <summary>What the riders from the north look like and carry.</summary>
    public static class Germans
    {
        private static readonly string[] Looks = { "Soldier_VikingSoldierA", "Soldier_VikingSoldierB", "Soldier_VikingInfantry" };

        /// <summary>Most have a spear, or an axe behind a round shield.</summary>
        private static readonly (string weapon, string shield)[] Arms =
        {
            ("W_Spear_TwoHand", ""), ("W_Spear_OneHand", "S_BerserkerShield"), ("W_HandAxe", "S_BerserkerShield"), ("W_Spear_TwoHand", ""), ("W_ArmingSword", "S_DragonShield"),
        };

        public static FighterPick Rider(SoldierRoster soldiers, WeaponCatalog weapons, MountRoster mounts, Random rng) =>
            Man(rng.Next(Looks.Length), rng.Next(Arms.Length)).Pick(soldiers, weapons, mounts);

        private static Foe Man(int look, int arms) => new Foe(Looks[look], Arms[arms].weapon, Arms[arms].shield, "Horse");

        /// <summary>One of each look and each kind of arms.</summary>
        public static IEnumerable<Foe> Each()
        {
            for (int i = 0; i < Math.Max(Looks.Length, Arms.Length); i++)
            {
                yield return Man(i % Looks.Length, i % Arms.Length);
            }
        }
    }
}
