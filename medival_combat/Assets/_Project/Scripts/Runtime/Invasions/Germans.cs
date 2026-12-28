using System;
using System.Collections.Generic;
using MedievalCombat.Jobs;

namespace MedievalCombat.Invasions
{
    /// <summary>
    /// What the men from the north look like and carry: a few bodies, the same clothes dyed in several ways, old
    /// painted shields, plain ash spears, and if they ride horses of every colour (<see cref="GermanDress"/> puts it on them).
    /// </summary>
    public static class Germans
    {
        /// <summary>A man of theirs, and the names of his clothes, of the paint on his shield and of his horse's coat; null: as they are.</summary>
        public readonly struct Look
        {
            public readonly Foe Man;
            public readonly string Clothes, Paint;
            public readonly int Coat;

            public Look(Foe man, string clothes, string paint, int coat) => (Man, Clothes, Paint, Coat) = (man, clothes, paint, coat);
        }

        /// <summary>Mail and helmets are for the few.</summary>
        private static readonly (string body, string clothes)[] Bodies =
        {
            ("Soldier_NordicWarrior", "Undyed"), ("Soldier_VikingSoldierA", "Checked"), ("Soldier_NordicWarrior", "Green"), ("Soldier_VikingSoldierA", "Ochre"), ("Soldier_NordicWarrior", "Madder"),
            ("Soldier_VikingInfantry", "Mail"),
        };

        private const string Shield = "S_DragonShield";

        /// <summary>Most have a spear, or an axe behind a round shield. Only the first has no shield.</summary>
        private static readonly (string weapon, string shield)[] Arms =
        {
            ("W_Spear_TwoHand", ""), ("W_Spear_OneHand", Shield), ("W_HandAxe", Shield), ("W_Spear_OneHand", Shield), ("W_ArmingSword", Shield),
        };

        public static readonly string[] Paints = { "ShieldRays", "ShieldHalves", "ShieldQuarters", "ShieldRing" };

        public static Look Rider(Random rng)
        {
            (string body, string clothes) = Bodies[rng.Next(Bodies.Length)];
            (string weapon, string shield) = Arms[rng.Next(Arms.Length)];
            return new Look(new Foe(body, weapon, shield, "Horse"), clothes, Paints[rng.Next(Paints.Length)], rng.Next(GermanDress.Coats));
        }

        /// <summary>In mail and helmet, on a horse in scales: that one comes as it is, or its scales would take the colour of its coat.</summary>
        public static Look Heavy(Random rng) =>
            new Look(new Foe("Soldier_VikingInfantry", "W_Spear_OneHand", Shield, "ArmouredHorse"), "Mail", Paints[rng.Next(Paints.Length)], 0);

        /// <summary>With a hunter's bow, and lightly dressed.</summary>
        public static Look HorseArcher(Random rng)
        {
            (string body, string clothes) = Bodies[rng.Next(Bodies.Length - 1)];
            return new Look(new Foe(body, "W_HuntingBow", "", "Horse"), clothes, null, rng.Next(GermanDress.Coats));
        }

        /// <summary>An archer on foot, dressed as lightly.</summary>
        public static Look Bowman(Random rng)
        {
            (string body, string clothes) = Bodies[rng.Next(Bodies.Length - 1)];
            return new Look(new Foe(body, "W_HuntingBow", ""), clothes, null, 0);
        }

        /// <summary>One of those who come on foot and climb the wall or push the ram: they all have a shield to hold over their heads.</summary>
        public static Look OnFoot(Random rng)
        {
            (string body, string clothes) = Bodies[rng.Next(Bodies.Length)];
            (string weapon, string shield) = Arms[rng.Next(1, Arms.Length)];
            return new Look(new Foe(body, weapon, shield), clothes, Paints[rng.Next(Paints.Length)], 0);
        }

        /// <summary>He who leads a road's men, under his banner (<see cref="Banner"/>), on a black horse.</summary>
        public static Look Chief => new Look(new Foe("Soldier_IronbloodWarlord", "W_ArmingSword", "", "Horse"), null, null, GermanDress.Black);

        public static Look ChiefOnFoot => new Look(new Foe("Soldier_IronbloodWarlord", "W_ArmingSword", ""), null, null, 0);

        /// <summary>One of each body and each kind of arms.</summary>
        public static IEnumerable<Foe> Each()
        {
            for (int i = 0; i < Math.Max(Bodies.Length, Arms.Length); i++)
            {
                yield return new Foe(Bodies[i % Bodies.Length].body, Arms[i % Arms.Length].weapon, Arms[i % Arms.Length].shield, "Horse");
            }

            yield return Heavy(new Random(1)).Man;
            yield return HorseArcher(new Random(1)).Man;
            yield return Chief.Man;
        }

        /// <summary>The names of all their clothes.</summary>
        public static IEnumerable<string> Clothes
        {
            get
            {
                foreach ((string _, string clothes) in Bodies)
                {
                    yield return clothes;
                }
            }
        }
    }
}
