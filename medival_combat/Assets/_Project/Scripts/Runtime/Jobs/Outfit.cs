using System;
using System.Collections.Generic;
using MedievalCombat.App;
using MedievalCombat.Career;
using MedievalCombat.Combat;

namespace MedievalCombat.Jobs
{
    /// <summary>What the player takes along of what he owns, by number in the lists of the <see cref="Stock"/>.</summary>
    public static class Outfit
    {
        /// <summary>He goes in something else from now on.</summary>
        public static event Action Changed;

        public static FighterPick Now => PlayerCareer.Current.Pick(Stock.Found.Soldiers, Stock.Found.Weapons, Stock.Found.Mounts);

        /// <summary>The second weapon, an index into the catalog; −1 for none.</summary>
        public static int Second => PlayerCareer.Current.Second(Stock.Found.Weapons);

        public static string Id(Goods kind, int number) => kind switch
        {
            Goods.Soldier => Stock.Found.Soldiers.Id(number),
            Goods.Weapon => Stock.Found.Weapons.ItemId(number),
            Goods.Shield => Stock.Found.Weapons.ShieldId(number),
            Goods.Arrow => ArrowRules.Id((ArrowKind)number),
            Goods.Food => FoodRules.Id((Food)number),
            _ => Stock.Found.Mounts.Id(number),
        };

        public static int Number(Goods kind, string id) => kind switch
        {
            Goods.Soldier => Stock.Found.Soldiers.Find(id),
            Goods.Weapon => Stock.Found.Weapons.Find(id),
            Goods.Shield => Stock.Found.Weapons.FindShield(id),
            Goods.Arrow => ArrowRules.Find(id),
            Goods.Food => FoodRules.Find(id),
            _ => Stock.Found.Mounts.Find(id),
        };

        public static string Name(Goods kind, int number) => kind switch
        {
            Goods.Soldier => Stock.Found.Soldiers.Name(number),
            Goods.Weapon => Stock.Found.Weapons.Get(number).DisplayName,
            Goods.Arrow => ArrowRules.Name((ArrowKind)number),
            Goods.Food => FoodRules.Name((Food)number),
            Goods.Shield => number == 0 ? "不拿盾" : Stock.Found.Weapons.Shield(number).DisplayName,
            _ => number == 0 ? "步行" : Stock.Found.Mounts.Name(number),
        };

        /// <summary>The numbers of all he owns of this kind; a weapon in each grip. Shields and mounts begin with 0, none.</summary>
        public static List<int> Owned(Goods kind)
        {
            bool canGoWithout = kind is Goods.Shield or Goods.Mount;
            int count = kind switch
            {
                Goods.Soldier => Stock.Found.Soldiers.Count,
                Goods.Weapon => Stock.Found.Weapons.Count,
                Goods.Shield => Stock.Found.Weapons.Shields.Count + 1,
                _ => Stock.Found.Mounts.Count + 1,
            };
            var owned = new List<int>();
            for (int i = 0; i < count; i++)
            {
                if ((canGoWithout && i == 0) || PlayerCareer.Current.Owns(kind, Id(kind, i)))
                {
                    owned.Add(i);
                }
            }

            return owned;
        }

        public static bool IsWorn(Goods kind, int number)
        {
            FighterPick now = Now;
            return kind switch
            {
                Goods.Soldier => now.Look == number,
                Goods.Weapon => IsSame(now.Weapon, number) || IsSame(Second, number),
                Goods.Shield => now.Shield == number,
                _ => now.Mount == number,
            };
        }

        /// <summary>The weapon in his hand leaves one for a shield.</summary>
        public static bool HasHandForShield => FighterPick.CanCarryShield(Stock.Found.Weapons, Now.Weapon);

        /// <summary>Takes this from now on. A new weapon goes into the hand, and the one that was there becomes the second.</summary>
        public static bool Wear(Goods kind, int number)
        {
            FighterPick pick = Now;
            int second = Second;
            switch (kind)
            {
                case Goods.Soldier:
                    pick.Look = number;
                    break;
                case Goods.Weapon:
                    second = IsSame(pick.Weapon, number) ? second : pick.Weapon;
                    pick.TakeWeapon(Stock.Found.Weapons, number);
                    break;
                case Goods.Shield:
                    pick.TakeShield(Stock.Found.Weapons, number);
                    break;
                default:
                    pick.Mount = number;
                    break;
            }

            return Take(pick, second);
        }

        /// <param name="number">An index into the catalog; −1 for none.</param>
        public static bool WearSecond(int number) => Take(Now, number);

        public static bool IsSame(int weapon, int other) =>
            weapon >= 0 && other >= 0 && Stock.Found.Weapons.ItemId(weapon) == Stock.Found.Weapons.ItemId(other);

        private static bool Take(FighterPick pick, int second)
        {
            if (!PlayerCareer.Current.TryTake(pick, second, Stock.Found.Soldiers, Stock.Found.Weapons, Stock.Found.Mounts))
            {
                return false;
            }

            Changed?.Invoke();
            return true;
        }
    }
}
