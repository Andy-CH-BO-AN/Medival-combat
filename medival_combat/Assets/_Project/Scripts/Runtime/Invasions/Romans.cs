using System;
using System.Collections.Generic;
using MedievalCombat.Jobs;

namespace MedievalCombat.Invasions
{
    /// <summary>What those who hold the city look like and carry.</summary>
    public static class Romans
    {
        private static readonly string[] Looks = { "Soldier_RomanInfantry", "Soldier_RomanSoldierA", "Soldier_RomanSoldierB" };

        /// <summary>All of them have a shield they can thrust past.</summary>
        private static readonly (string weapon, string shield)[] Arms =
        {
            ("W_Spear_OneHand", "S_EagleShield"), ("W_Spear_OneHand", "S_LaurelShield"), ("W_ArmingSword", "S_EagleShield"),
        };

        /// <summary>The arms of a gladiator; his body is a citizen's (<see cref="Citizens"/>).</summary>
        public const string GladiatorsWeapon = "W_ArmingSword", GladiatorsShield = "S_LaurelShield", Fists = "W_Fists", Sword = "W_ArmingSword";

        /// <summary>One of a squad; the first leads it.</summary>
        public static Foe Soldier(int number, Random rng)
        {
            (string weapon, string shield) = Arms[number % Arms.Length];
            return new Foe(number == 0 ? "Soldier_RomanCenturion" : Looks[rng.Next(Looks.Length)], weapon, shield);
        }

        /// <summary>The picked men before the arena, all of them alike: in plate and a mask of iron, with a spear and an eagle on the shield.</summary>
        public static readonly Foe Picked = new Foe("Soldier_MaskedRoman", "W_Spear_OneHand", "S_EagleShield");

        public static Foe Archer(Random rng) => new Foe(Looks[rng.Next(Looks.Length)], "W_HuntingBow");

        /// <summary>One of each look and each kind of arms.</summary>
        public static IEnumerable<Foe> Each()
        {
            var rng = new Random(1);
            for (int i = 0; i < Arms.Length; i++)
            {
                yield return Soldier(i, rng);
            }

            foreach (string look in Looks)
            {
                yield return new Foe(look, "W_HuntingBow");
            }

            yield return Picked;
            yield return new Foe(Looks[0], GladiatorsWeapon, GladiatorsShield);
            yield return new Foe(Looks[0], Fists);
        }
    }
}
