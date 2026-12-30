using System;
using System.Collections.Generic;
using MedievalCombat.App;
using MedievalCombat.Combat;
using MedievalCombat.Jobs;
using MedievalCombat.Mounts;

namespace MedievalCombat.Battles
{
    /// <summary>
    /// Who takes the field on one side: squads of about ten, foot, archers and riders apart, men of a kind
    /// together. Soldiers and veterans, and one of the elite or a hero to lead each squad.
    /// </summary>
    public static class Army
    {
        private const int SquadSize = 10;

        /// <summary>How many of each kind: shares of the whole, rounded so that they add up; riders over the most go on foot with sword and shield.</summary>
        public static int[] Count(int men, IReadOnlyList<int> shares, int mostRiders)
        {
            var counts = new int[shares.Count];
            int all = 0;
            foreach (int share in shares)
            {
                all += Math.Max(0, share);
            }

            if (all == 0)
            {
                counts[(int)TroopKind.Sword] = men; // nothing picked: swords
                return counts;
            }

            int before = 0, given = 0;
            for (int i = 0; i < counts.Length; i++)
            {
                before += Math.Max(0, shares[i]);
                int upTo = (int)Math.Round(men * before / (double)all, MidpointRounding.AwayFromZero);
                counts[i] = upTo - given;
                given = upTo;
            }

            int over = Math.Max(0, counts[(int)TroopKind.Rider] - mostRiders);
            counts[(int)TroopKind.Rider] -= over;
            counts[(int)TroopKind.Sword] += over;
            return counts;
        }

        /// <summary>The squads, the leader first in each: those on foot, then the archers, then the riders.</summary>
        /// <param name="lances">Every rider has something to couch, for a charge all together.</param>
        public static List<List<FighterPick>> Muster(IReadOnlyList<int> counts, SoldierRoster soldiers, WeaponCatalog weapons, MountRoster mounts, Random rng, bool lances = false)
        {
            var foot = new List<FighterPick>();
            var archers = new List<FighterPick>();
            var riders = new List<FighterPick>();
            for (int kind = 0; kind < counts.Count; kind++)
            {
                List<FighterPick> part = (TroopKind)kind switch { TroopKind.Bow => archers, TroopKind.Rider => riders, _ => foot };
                for (int i = 0; i < counts[kind]; i++)
                {
                    part.Add(Arm((TroopKind)kind, (TroopKind)kind == TroopKind.Rider ? lances : i % 2 == 0, weapons, mounts, rng));
                }
            }

            List<int> men = Bodies(soldiers, SoldierTier.Soldier, SoldierTier.Veteran);
            List<int> leaders = Bodies(soldiers, SoldierTier.Elite, SoldierTier.Hero);
            var squads = new List<List<FighterPick>>();
            foreach (List<FighterPick> part in new[] { foot, archers, riders })
            {
                int number = (part.Count + SquadSize - 1) / SquadSize;
                for (int s = 0, i = 0; s < number; s++)
                {
                    var squad = new List<FighterPick>();
                    for (int end = part.Count * (s + 1) / number; i < end; i++)
                    {
                        FighterPick man = part[i];
                        List<int> from = squad.Count == 0 ? leaders : men;
                        man.Look = from[rng.Next(from.Count)];
                        squad.Add(man);
                    }

                    squads.Add(squad);
                }
            }

            return squads;
        }

        /// <summary>
        /// The same squads as bandits come: the first man of the first squad is their chief and keeps what he
        /// has; every other is a bandit with a plain sword, or a hunting bow, and no shield.
        /// </summary>
        public static void AsBandits(List<List<FighterPick>> squads, SoldierRoster soldiers, WeaponCatalog weapons, MountRoster mounts)
        {
            FighterPick sword = new Foe("Soldier_Bandit", "W_ArmingSword").Pick(soldiers, weapons, mounts);
            FighterPick bow = new Foe("Soldier_Bandit", "W_HuntingBow").Pick(soldiers, weapons, mounts);
            for (int s = 0; s < squads.Count; s++)
            {
                for (int i = s == 0 ? 1 : 0; i < squads[s].Count; i++)
                {
                    FighterPick man = weapons.Get(squads[s][i].Weapon).IsBow ? bow : sword;
                    man.Mount = squads[s][i].Mount;
                    squads[s][i] = man;
                }
            }
        }

        /// <summary>So many of the elite, each with a sword and a shield; the first is the knight whose fortress it is.</summary>
        public static List<FighterPick> Elite(int men, SoldierRoster soldiers, WeaponCatalog weapons, Random rng)
        {
            List<int> bodies = Bodies(soldiers, SoldierTier.Elite, SoldierTier.Elite);
            var elite = new List<FighterPick>();
            for (int i = 0; i < men; i++)
            {
                FighterPick man = Arm(TroopKind.Sword, false, weapons, null, rng);
                man.Look = bodies[rng.Next(bodies.Count)];
                elite.Add(man);
            }

            if (men > 0 && soldiers.Find(TownBook.Knight.Look) >= 0)
            {
                elite[0] = TownBook.Knight.Pick(soldiers, weapons, null);
            }

            return elite;
        }

        private static List<int> Bodies(SoldierRoster soldiers, SoldierTier from, SoldierTier to)
        {
            var found = new List<int>();
            for (int i = 0; i < soldiers.Count; i++)
            {
                SoldierTier tier = soldiers.Stats(i).tier;
                if (tier >= from && tier <= to)
                {
                    found.Add(i);
                }
            }

            if (found.Count == 0)
            {
                found.Add(0);
            }

            return found;
        }

        /// <param name="picked">Of the spearmen: every other one comes with a shield, and his spear in one hand. Of the riders: with a lance or a spear and nothing else.</param>
        private static FighterPick Arm(TroopKind kind, bool picked, WeaponCatalog weapons, MountRoster mounts, Random rng)
        {
            var pick = new FighterPick();
            var fitting = new List<int>();
            for (int i = 0; i < weapons.Count; i++)
            {
                WeaponDefinition weapon = weapons.Get(i);
                if (Suits(kind, weapon) && (kind != TroopKind.Spear || weapon.IsTwoHanded != picked) && (kind != TroopKind.Rider || !picked || weapon.Couchable))
                {
                    fitting.Add(i);
                }
            }

            if (fitting.Count > 0)
            {
                pick.TakeWeapon(weapons, fitting[rng.Next(fitting.Count)]);
            }

            if (kind != TroopKind.Bow && weapons.Shields.Count > 0 && !weapons.Get(pick.Weapon).IsTwoHanded)
            {
                pick.TakeShield(weapons, 1 + rng.Next(weapons.Shields.Count));
            }

            pick.Mount = kind == TroopKind.Rider ? Ride(mounts, rng) : 0;
            return pick;
        }

        /// <summary>Any mount in the roster; a horse when there is none to pick from.</summary>
        private static int Ride(MountRoster mounts, Random rng) =>
            mounts != null && mounts.Count > 0 ? 1 + rng.Next(mounts.Count) : 1;

        /// <summary>The plainest sword for one hand; where there is none, whatever comes first.</summary>
        public static int OneHandedSword(WeaponCatalog weapons)
        {
            for (int i = 0; i < weapons.Count; i++)
            {
                WeaponDefinition weapon = weapons.Get(i);
                if (!weapon.IsBareHanded && !weapon.HasAxeHead && !weapon.HasMaceHead && Suits(TroopKind.Sword, weapon))
                {
                    return i;
                }
            }

            return 0;
        }

        /// <summary>What a man of this kind carries, by what the weapon is, so that a new one finds its place by itself.</summary>
        private static bool Suits(TroopKind kind, WeaponDefinition weapon)
        {
            if (weapon.IsBareHanded || weapon.IsBow)
            {
                return kind == TroopKind.Bow && weapon.IsBow;
            }

            return kind switch
            {
                TroopKind.Spear => weapon.Couchable && weapon.BladeEnd < 2.3f, // the lance is for the saddle
                TroopKind.Rider => weapon.Couchable || !weapon.IsTwoHanded,
                TroopKind.Sword => !weapon.Couchable && !weapon.IsTwoHanded,
                _ => false,
            };
        }
    }
}
