using MedievalCombat.App;
using MedievalCombat.Arena;
using MedievalCombat.Battles;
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

        public static readonly Giver.Person Drill = new Giver.Person
        {
            Id = JobBook.Drill, Name = "老教官", Scene = GameScenes.TownExplore,
            Greeting = new[] { "手還生？去訓練場練一練，練會了我照樣付錢。", "場上的武器和馬都借你用，但不能帶走。" },
            // On the left of the same way, across from the captain: clear of the bush by the farm, which nothing solid gives away, and of the rider's round.
            Body = new Foe("Soldier_RomanCenturion", "W_Gladius"), At = new Vector3(-16f, 0f, -17.6f), Yaw = 185f,
        };

        public static readonly Giver.Person Jarl = new Giver.Person
        {
            Id = JobBook.Jarl, Name = "雅爾", Scene = GameScenes.ExploreVikingTown,
            Greeting = new[] { "南方來的？在這裡，說話沒用，動手才算。" },
            Body = new Foe("Soldier_VikingChampion", "W_HandAxe", "S_DragonShield"), At = InViking(-12.5f, 11.5f), Yaw = 134f, // before the porch of his hall
        };

        public static readonly Giver.Person Castellan = new Giver.Person
        {
            Id = JobBook.Castellan, Name = "堡壘城主", Scene = GameScenes.ExploreFortress,
            Greeting = new[] { "我的人要守牆，走不開。外面的事得花錢請人。" },
            Body = new Foe("Soldier_ByzantineCataphract", "W_Longsword"), At = FortressLayout.Forecourt.ToWorld(3.5f, 0f, -6f), Yaw = 205f, // beside the way to the keep, behind the watch that goes round the yard
        };

        /// <summary>In Rome, that is in the arena's own scene: outside the western tunnel, on the right.</summary>
        public static readonly Giver.Person Senator = new Giver.Person
        {
            Id = JobBook.Senator, Name = "元老", Scene = GameScenes.MainMenu,
            Greeting = new[] { "競技場裡什麼都借得到，真正的角鬥士只帶自己的東西。", "人民要看比賽，我出獎金。" },
            Body = new Foe("Soldier_RomanStatesman", "W_Fists"), At = InRome(153.5f, 43f), Yaw = ToTheArena(153.5f),
        };

        public static readonly Giver.Person Innkeeper = new Giver.Person
        {
            Id = JobBook.Innkeeper, Name = "酒館老闆", Scene = GameScenes.TownExplore, KeepsTavern = true,
            Greeting = new[] { "要喝酒就坐，要打架就到外面。", "我這裡每天都有人想試試自己的拳頭。" },
            Body = new Foe("Soldier_Bandit", "W_Mace"), At = new Vector3(10.4f, 0f, -16.2f), Yaw = 215f, // before his door, beside the one who hires men out
        };

        public static readonly Giver.Person RomanInnkeeper = new Giver.Person
        {
            Id = JobBook.RomanInnkeeper, Name = "羅馬的酒館老闆", Scene = GameScenes.MainMenu, KeepsTavern = true,
            Greeting = new[] { "競技場沒比賽的日子，人們來我這裡找樂子。", "晚上他們把沙地借給我，只准用拳頭。" },
            Body = new Foe("Soldier_RomanSoldierA", FriendlyBout.BareHands), At = InRome(RomanCityLayout.TavernDoor - 3.5f, 60.5f), Yaw = ToTheArena(RomanCityLayout.TavernDoor - 3.5f),
        };

        /// <summary>He watches over the medieval town and the fortress: one of their guards in each.</summary>
        public static readonly Foe Knight = new Foe("Soldier_PlateKnight", "W_ArmingSword", "S_PaladinShield");
        /// <summary>The knights on foot before the keep in a siege: half of them with a mace and a shield, the others with a sword for both hands.</summary>
        public static readonly Foe KnightWithMace = new Foe(Knight.Look, "W_Mace", Knight.Shield), KnightWithLongsword = new Foe(Knight.Look, "W_Longsword");

        public static readonly Giver.Person[] People = { Captain, Drill, Jarl, Castellan, Senator, Innkeeper, RomanInnkeeper };

        private static Vector3 InRome(float degrees, float out0) => ColosseumLayout.Point(degrees * Mathf.Deg2Rad, out0);

        private static float ToTheArena(float degrees) => Quaternion.LookRotation(-ColosseumLayout.Normal(degrees * Mathf.Deg2Rad)).eulerAngles.y;

        private static Vector3 InViking(float x, float z) => new Vector3(x, TownLayout.Height(x, z), z);

        private static readonly string[] Victual = { "F_Bread", "F_Roast", "F_Ale", "F_Mead" };

        public static readonly Shop[] Shops =
        {
            new Shop
            {
                // Before the merchant's house, beside its door.
                Name = "武器商", Scene = GameScenes.TownExplore, At = new Vector3(-7.6f, 0f, 7.6f), Yaw = 156f, Keeper = "Soldier_RomanStatesman", Kind = Goods.Weapon,
                Ids = new[] { "W_ArmingSword", "W_Spear_OneHand", "W_Longsword", "W_Mace", "W_HuntingBow", "A_Plain", "A_Bodkin", "S_Shield", "S_PaladinShield" },
            },
            new Shop
            {
                // Before the tavern.
                Name = "傭兵頭子", Scene = GameScenes.TownExplore, At = new Vector3(13.4f, 0f, -17f), Yaw = 200f, Keeper = "Soldier_Bandit", Kind = Goods.Soldier,
                Ids = new[] { "Soldier_RomanSoldierB", "Soldier_Bandit", "Soldier_RomanInfantry", "Soldier_RomanCenturion", "Soldier_DragonOathguard" },
            },
            new Shop
            {
                // Before the barn, along the way from the gate to the market; the rider's round passes in front.
                Name = "馬販", Scene = GameScenes.TownExplore, At = new Vector3(-4f, 0f, -18f), Yaw = 315f, Kind = Goods.Mount,
                Ids = new[] { "Horse", "Corgi", "OrangeCat" },
            },
            new Shop
            {
                // On the market, beside the potter.
                Name = "麵包和酒", Scene = GameScenes.TownExplore, At = new Vector3(6.319f, 0f, -4.729f), Yaw = 10f, Kind = Goods.Food,
                Ids = Victual,
            },
            new Shop
            {
                // By the market, before one comes to the one with the beasts.
                Name = "大會堂的酒窖", Scene = GameScenes.ExploreVikingTown, At = InViking(6.5f, -16f), Yaw = 320f, Keeper = "Soldier_VikingSoldierB", Kind = Goods.Food,
                Ids = Victual,
            },
            new Shop
            {
                // In the yard, for those who keep watch.
                Name = "堡壘廚房", Scene = GameScenes.ExploreFortress, At = new Vector3(13.5f, 0f, -14f), Yaw = 320f, Kind = Goods.Food,
                Ids = Victual,
            },
            new Shop
            {
                // To the right of the potter, whom it leaves in sight.
                Name = "羅馬的小吃攤", Scene = GameScenes.MainMenu, At = new Vector3(-52.262f, 0f, 57.944f), Yaw = 142f, Keeper = "Soldier_RomanStatesman", Kind = Goods.Food,
                Ids = Victual,
            },
            new Shop
            {
                // Across the road from the open smithy by the bay: before it the riders come by.
                Name = "維京鐵匠", Scene = GameScenes.ExploreVikingTown, At = InViking(51f, -1.2f), Yaw = 10f, Keeper = "Soldier_VikingInfantry", Kind = Goods.Weapon,
                Ids = new[] { "W_ArmingSword", "W_HandAxe", "W_Spear_TwoHand", "W_GreatAxe", "A_Plain", "S_BerserkerShield", "S_DragonShield" },
            },
            new Shop
            {
                // At the edge of the square, before the mead hall: the riders cross it.
                Name = "大會堂的戰士頭子", Scene = GameScenes.ExploreVikingTown, At = InViking(-15.5f, 2f), Yaw = 100f, Keeper = "Soldier_VikingSoldierA", Kind = Goods.Soldier,
                Ids = new[] { "Soldier_VikingSoldierA", "Soldier_VikingSoldierB", "Soldier_VikingInfantry", "Soldier_VikingChampion", "Soldier_VarangianCaptain" },
            },
            new Shop
            {
                // At the edge of the market.
                Name = "北方獸販", Scene = GameScenes.ExploreVikingTown, At = InViking(-3f, -20.5f), Yaw = 10f, Kind = Goods.Mount,
                Ids = new[] { "WhiteCat", "Caracal", "SnowLeopard" },
            },
            new Shop
            {
                // By the yard, on the way in from the main gate, inside the round of the watch: before his own smithy the back of the stable hides him.
                Name = "城堡鐵匠", Scene = GameScenes.ExploreFortress, At = new Vector3(17.1f, 0f, -6.1f), Yaw = 320f, Keeper = "Soldier_RomanInfantry", Kind = Goods.Weapon,
                Ids = new[] { "W_ArmingSword", "W_Spear_OneHand", "W_Partisan", "W_BannerLance", "W_HolyLance", "W_Bow", "W_HeavyBow", "A_Plain", "A_Bodkin", "S_EagleShield", "S_IronShield" },
            },
            new Shop
            {
                Name = "兵營管事", Scene = GameScenes.ExploreFortress, At = FortressLayout.Barracks[0].ToWorld(0f, 0f, -6.5f), Yaw = 147f, Keeper = "Soldier_RomanSoldierA", Kind = Goods.Soldier,
                Ids = new[] { "Soldier_RomanSoldierA", "Soldier_ByzantineCataphract", "Soldier_MaskedRoman", "Soldier_ShadowWarden", "Soldier_IronbloodWarlord", "Soldier_PlateKnight" },
            },
            new Shop
            {
                // By the paddock.
                Name = "馬廄長", Scene = GameScenes.ExploreFortress, At = FortressLayout.Paddock.ToWorld(-8.5f, 0f, -1f), Yaw = 270f, Kind = Goods.Mount,
                Ids = new[] { "Horse", "ArmouredHorse", "HolyWarhorse", "Serval", "BlackCat" },
            },
            new Shop
            {
                // Outside the two ways that people walk round the arena.
                Name = "市集的武器商", Scene = GameScenes.MainMenu, At = InRome(148f, 53.5f), Yaw = ToTheArena(148f), Keeper = "Soldier_RomanSoldierB", Kind = Goods.Weapon,
                Ids = new[] { "W_Gladius", "W_ArmingSword", "W_Spear_OneHand", "A_Plain", "A_Bodkin", "S_LaurelShield", "S_Shield", "S_EagleShield" },
            },
            new Shop
            {
                // The gladiators' school is across the plaza from here.
                Name = "角鬥士學校", Scene = GameScenes.MainMenu, At = InRome(166f, 53.5f), Yaw = ToTheArena(166f), Keeper = "Soldier_RomanCenturion", Kind = Goods.Soldier,
                Ids = new[] { "Soldier_RomanSoldierA", "Soldier_RomanInfantry", "Soldier_RomanCenturion", "Soldier_RomanStatesman", "Soldier_MaskedRoman" },
            },
        };
    }
}
