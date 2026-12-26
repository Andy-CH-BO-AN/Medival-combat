using System.Collections.Generic;
using MedievalCombat.Career;
using MedievalCombat.Combat;

namespace MedievalCombat.Jobs
{
    /// <summary>What things cost, the same in every town. A matter of taste, all in one place.</summary>
    public static class Prices
    {
        /// <summary>For what is not in the list.</summary>
        private const int Otherwise = 300;

        private static readonly Dictionary<string, int> Coins = new Dictionary<string, int>
        {
            ["W_ArmingSword"] = 80, ["W_Gladius"] = 90, ["W_HandAxe"] = 110, ["W_Spear_OneHand"] = 120, ["W_Spear_TwoHand"] = 120,
            ["W_HuntingBow"] = 150, ["W_Longsword"] = 260, ["W_Bow"] = 280, ["W_Partisan"] = 320, ["W_GreatAxe"] = 360, ["W_BannerLance"] = 420,
            ["S_BerserkerShield"] = 100, ["S_Shield"] = 120, ["S_LaurelShield"] = 140, ["S_EagleShield"] = 160, ["S_PaladinShield"] = 180, ["S_DragonShield"] = 220,
            ["Horse"] = 600, ["ArmouredHorse"] = 1200, ["Corgi"] = 500, ["BlackCat"] = 700, ["WhiteCat"] = 700, ["OrangeCat"] = 700,
            ["Serval"] = 800, ["Caracal"] = 900, ["SnowLeopard"] = 1400,
        };

        public static int Of(Goods kind, string id, SoldierRoster soldiers) =>
            kind == Goods.Soldier ? Of(soldiers.Stats(soldiers.Find(id)).tier) : Coins.TryGetValue(id, out int coins) ? coins : Otherwise;

        private static int Of(SoldierTier tier) => tier switch
        {
            SoldierTier.Civilian => 100,
            SoldierTier.Soldier => 250,
            SoldierTier.Veteran => 450,
            SoldierTier.Elite => 900,
            _ => 2000,
        };
    }
}
