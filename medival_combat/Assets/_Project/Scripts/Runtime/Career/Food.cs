namespace MedievalCombat.Career
{
    /// <summary>What he can carry in his pack to eat and to drink. Saved by number (<see cref="CareerData.food"/>): new ones last.</summary>
    public enum Food
    {
        Bread,
        Roast,
        Ale,
        Mead,
    }

    /// <summary>What sets the things to eat and drink apart; what they do to him is in <see cref="Nourishment"/>.</summary>
    public static class FoodRules
    {
        public const int Kinds = 4;
        /// <summary>There is room in the pack for so many of each.</summary>
        public const int Room = 2;

        /// <summary>By number, as goods are named in the shops.</summary>
        private static readonly string[] Ids = { "F_Bread", "F_Roast", "F_Ale", "F_Mead" };
        private static readonly string[] Names = { "麵包", "烤肉", "麥酒", "蜂蜜酒" };
        private static readonly string[] Uses =
        {
            "慢慢回血，打鬥時回得慢", "耐力上限變高，要吃比較久", "傷害變高、站得更穩，但手會晃", "耐力回得快，喝太多會醉",
        };

        public static string Id(Food food) => Ids[(int)food];

        /// <summary>The kind of this name, as a number; −1 when there is none.</summary>
        public static int Find(string id) => System.Array.IndexOf(Ids, id);

        public static string Name(Food food) => Names[(int)food];

        /// <summary>What it is good for, and what it costs him, in a few words.</summary>
        public static string Use(Food food) => Uses[(int)food];

        public static bool IsDrink(Food food) => food is Food.Ale or Food.Mead;

        /// <summary>How long it takes to get it down (s).</summary>
        public static float Seconds(Food food) => food switch
        {
            Food.Bread => 2.6f,
            Food.Roast => 5f,
            _ => 1.9f,
        };

        /// <summary>So many bites or gulps.</summary>
        public static int Bites(Food food) => food switch
        {
            Food.Bread => 4,
            Food.Roast => 6,
            _ => 3,
        };
    }
}
