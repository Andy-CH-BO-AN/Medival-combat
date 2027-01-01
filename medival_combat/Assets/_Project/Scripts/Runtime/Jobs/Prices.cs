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
        /// <summary>So many arrows are sold at once.</summary>
        public const int Bundle = 20;

        private static readonly Dictionary<string, int> Coins = new Dictionary<string, int>
        {
            ["W_ArmingSword"] = 80, ["W_Gladius"] = 70, ["W_HandAxe"] = 150, ["W_Spear_OneHand"] = 250, ["W_Spear_TwoHand"] = 250,
            ["W_HuntingBow"] = 150, ["W_Longsword"] = 260, ["W_Bow"] = 280, ["W_Partisan"] = 400, ["W_GreatAxe"] = 550, ["W_BannerLance"] = 420, ["W_HolyLance"] = 800, ["W_Mace"] = 380, ["W_HeavyBow"] = 520,
            ["A_Plain"] = 20, ["A_Bodkin"] = 50, // for a bundle
            ["F_Bread"] = 8, ["F_Roast"] = 30, ["F_Ale"] = 12, ["F_Mead"] = 20,
            ["S_BerserkerShield"] = 100, ["S_DragonShield"] = 100, ["S_Shield"] = 140, ["S_LaurelShield"] = 160, ["S_EagleShield"] = 220, ["S_PaladinShield"] = 220, ["S_IronShield"] = 450,
            ["Horse"] = 600, ["ArmouredHorse"] = 1500, ["HolyWarhorse"] = 2500, ["Corgi"] = 500, ["BlackCat"] = 700, ["WhiteCat"] = 700, ["OrangeCat"] = 700,
            ["Serval"] = 800, ["Caracal"] = 900, ["SnowLeopard"] = 1800,
            // Soldiers whose armour or strength is worth more or less than their rank; the others go by rank.
            ["Soldier_RomanSoldierB"] = 350, ["Soldier_VikingSoldierB"] = 350, ["Soldier_VikingInfantry"] = 350, ["Soldier_RomanInfantry"] = 600,
            ["Soldier_RomanCenturion"] = 1100, ["Soldier_MaskedRoman"] = 1200, ["Soldier_VarangianCaptain"] = 1500, ["Soldier_ByzantineCataphract"] = 1600,
            ["Soldier_DragonOathguard"] = 2200, ["Soldier_IronbloodWarlord"] = 2200, ["Soldier_PlateKnight"] = 4000,
        };

        public static int Of(Goods kind, string id, SoldierRoster soldiers) =>
            Coins.TryGetValue(id, out int coins) ? coins : kind == Goods.Soldier ? Of(soldiers.Stats(soldiers.Find(id)).tier) : Otherwise;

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
