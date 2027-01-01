using System.Collections.Generic;
using System.Linq;
using MedievalCombat.Modes;

namespace MedievalCombat.Jobs
{
    /// <summary>Who rides out from a place, and who rides about outside it.</summary>
    public sealed class Cavalry
    {
        /// <summary>What they are called, in the middle of a sentence.</summary>
        public string Name { get; private set; }
        /// <summary>By turns: those who close with the enemy, those who shoot from the saddle, and those who break a line with their weight.</summary>
        public Foe[] Melee { get; private set; }
        public Foe[] Archers { get; private set; }
        public Foe[] Heavy { get; private set; }
        /// <summary>He who leads the last of them.</summary>
        public Foe Chief { get; private set; }
        /// <summary>Those at the head of an army's squads (<see cref="CampaignRun"/>).</summary>
        public Foe Officer { get; private set; }

        private const string Horse = "Horse", Armoured = "ArmouredHorse";

        public static readonly Cavalry Romans = new Cavalry
        {
            Name = "羅馬騎兵",
            Melee = new[]
            {
                new Foe("Soldier_RomanInfantry", "W_Spear_OneHand", "S_EagleShield", Horse), new Foe("Soldier_RomanSoldierA", "W_ArmingSword", "S_Shield", Horse),
                new Foe("Soldier_RomanSoldierB", "W_Spear_OneHand", "S_LaurelShield", Horse), new Foe("Soldier_RomanCenturion", "W_ArmingSword", "S_LaurelShield", Horse),
            },
            Archers = new[] { new Foe("Soldier_RomanSoldierA", "W_Bow", "", Horse), new Foe("Soldier_RomanSoldierB", "W_Bow", "", Horse) },
            Heavy = new[] { new Foe("Soldier_ByzantineCataphract", "W_BannerLance", "", Armoured), new Foe("Soldier_MaskedRoman", "W_Spear_OneHand", "S_EagleShield", Armoured) },
            Officer = new Foe("Soldier_RomanCenturion", "W_ArmingSword", "S_LaurelShield", Armoured),
        };

        public static readonly Cavalry Guards = new Cavalry
        {
            Name = "小鎮的騎兵",
            Melee = new[]
            {
                new Foe("Soldier_RomanInfantry", "W_ArmingSword", "S_Shield", Horse), new Foe("Soldier_RomanSoldierB", "W_Spear_OneHand", "S_Shield", Horse), new Foe("Soldier_VarangianCaptain", "W_ArmingSword", "S_Shield", Horse),
            },
            Archers = new[] { new Foe("Soldier_RomanSoldierA", "W_HuntingBow", "", Horse) },
        };

        public static readonly Cavalry Vikings = new Cavalry
        {
            Name = "維京騎手",
            Melee = new[]
            {
                new Foe("Soldier_VikingSoldierA", "W_HandAxe", "S_BerserkerShield", Horse), new Foe("Soldier_VikingInfantry", "W_ArmingSword", "S_DragonShield", Horse), new Foe("Soldier_VikingSoldierB", "W_Spear_OneHand", "S_DragonShield", Horse),
            },
            Archers = new[] { new Foe("Soldier_VikingInfantry", "W_HuntingBow", "", Horse) },
        };

        public static readonly Cavalry Knights = new Cavalry
        {
            Name = "騎士",
            Melee = new[]
            {
                new Foe("Soldier_RomanInfantry", "W_ArmingSword", "S_PaladinShield", Horse), new Foe("Soldier_PlateKnight", "W_ArmingSword", "S_PaladinShield", Armoured), new Foe("Soldier_RomanSoldierA", "W_Spear_OneHand", "S_PaladinShield", Horse),
            },
            Archers = new[] { new Foe("Soldier_RomanSoldierA", "W_Bow", "", Horse) },
        };

        public static readonly Cavalry Bandits = new Cavalry
        {
            Name = "騎馬的強盜",
            Melee = new[] { new Foe("Soldier_Bandit", "W_ArmingSword", "", Horse), new Foe("Soldier_Bandit", "W_Spear_OneHand", "", Horse), new Foe("Soldier_Bandit", "W_HandAxe", "", Horse) },
            Archers = new[] { new Foe("Soldier_Bandit", "W_HuntingBow", "", Horse) },
            Chief = new Foe("Soldier_IronbloodWarlord", "W_ArmingSword", "", Horse),
        };

        public static readonly Cavalry Germans = new Cavalry
        {
            Name = "日耳曼騎兵",
            Melee = new[]
            {
                new Foe("Soldier_NordicWarrior", "W_Spear_OneHand", "S_DragonShield", Horse), new Foe("Soldier_VikingSoldierA", "W_HandAxe", "S_DragonShield", Horse), new Foe("Soldier_NordicWarrior", "W_ArmingSword", "S_DragonShield", Horse),
            },
            Archers = new[] { new Foe("Soldier_NordicWarrior", "W_HuntingBow", "", Horse) },
            Chief = new Foe("Soldier_IronbloodWarlord", "W_ArmingSword", "S_DragonShield", Armoured),
        };

        public static readonly Cavalry Scouts = new Cavalry
        {
            Name = "敵方斥候",
            Melee = new[] { new Foe("Soldier_RomanSoldierB", "W_Spear_OneHand", "S_IronShield", Horse), new Foe("Soldier_ShadowWarden", "W_ArmingSword", "S_IronShield", Horse), new Foe("Soldier_RomanSoldierB", "W_ArmingSword", "", Horse) },
            Archers = new[] { new Foe("Soldier_RomanSoldierB", "W_Bow", "", Horse) },
            Chief = new Foe("Soldier_ByzantineCataphract", "W_ArmingSword", "S_IronShield", Armoured),
        };

        /// <summary>Those who ride out from here.</summary>
        public static Cavalry From(DuelField field) => field switch
        {
            DuelField.Colosseum => Romans,
            DuelField.VikingTown => Vikings,
            DuelField.Fortress => Knights,
            _ => Guards,
        };

        /// <summary>Those one finds outside.</summary>
        public static Cavalry Outside(DuelField field) => field switch
        {
            DuelField.Colosseum => Germans,
            DuelField.Fortress => Scouts,
            _ => Bandits,
        };

        /// <summary>One of each.</summary>
        public static IEnumerable<Foe> Each() => new[] { Romans, Guards, Vikings, Knights, Bandits, Germans, Scouts }
            .SelectMany(one => one.Melee.Concat(one.Archers).Concat(one.Heavy ?? new Foe[0]).Append(one.Chief).Append(one.Officer)).Where(foe => foe != null);
    }
}
