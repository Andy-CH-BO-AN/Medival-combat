using MedievalCombat.App;
using MedievalCombat.Career;
using UnityEngine;

namespace MedievalCombat.Jobs
{
    /// <summary>
    /// Who gives jobs and what is sold in each town, and about where. The places are wishes: each takes the
    /// nearest free ground (<see cref="FreeSpot"/>).
    /// </summary>
    public static class TownBook
    {
        public static readonly Giver.Person Captain = new Giver.Person
        {
            Id = JobBook.Captain, Name = "小鎮守衛隊長", Scene = GameScenes.TownExplore,
            Greeting = new[] { "你就是傳令兵說的那個人？", "我這裡缺的是真的敢動手的。挑一件吧。" },
            // On the right of the way from the gate to the market, in sight of who has just come.
            Body = new Foe("Soldier_VarangianCaptain", "W_ArmingSword", "S_Shield"), At = new Vector3(-11.4f, 0f, -21.4f), Yaw = 225f,
        };

        public static readonly Giver.Person[] People = { Captain };

        public static readonly Shop[] Shops =
        {
            new Shop
            {
                // Before the merchant's house, beside its door.
                Name = "武器商", Scene = GameScenes.TownExplore, At = new Vector3(-7.6f, 0f, 7.6f), Yaw = 156f, Keeper = "Soldier_RomanStatesman", Kind = Goods.Weapon,
                Ids = new[] { "W_ArmingSword", "W_Spear_OneHand", "W_Longsword", "W_HuntingBow", "S_Shield", "S_PaladinShield" },
            },
            new Shop
            {
                // Before the tavern.
                Name = "傭兵頭子", Scene = GameScenes.TownExplore, At = new Vector3(13.4f, 0f, -17f), Yaw = 200f, Keeper = "Soldier_Bandit", Kind = Goods.Soldier,
                Ids = new[] { "Soldier_RomanSoldierB", "Soldier_Bandit", "Soldier_RomanInfantry", "Soldier_RomanCenturion", "Soldier_DragonOathguard" },
            },
            new Shop
            {
                // By the barn.
                Name = "馬販", Scene = GameScenes.TownExplore, At = new Vector3(0.5f, 0f, -24f), Yaw = 180f, Kind = Goods.Mount,
                Ids = new[] { "Horse", "Corgi", "OrangeCat" },
            },
        };
    }
}
