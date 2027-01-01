using System;
using System.Collections.Generic;

namespace MedievalCombat.Career
{
    /// <summary>
    /// What he has eaten and drunk, and how long it lasts. It has nothing to do with what he has learnt
    /// (<see cref="Skills"/>), comes on top of it, and wears off. What he had before he set out goes with him.
    /// </summary>
    public sealed class Nourishment
    {
        /// <summary>Bread gives back this part of his whole life in so many seconds of peace; while he fights only this share as fast.</summary>
        public const float BreadMends = 0.3f, BreadSeconds = 20f, MendsInAFight = 0.25f;
        public const float RoastSeconds = 240f, DrinkSeconds = 120f;
        /// <summary>Each drink counts one, and is slept off in this long (s). From the second number on he is drunk.</summary>
        public const float SoberAfter = 150f, DrunkFrom = 2.5f;

        private float _bread, _roast, _ale, _mead;

        /// <summary>His own, on his way as a sellsword.</summary>
        public static Nourishment Current { get; private set; } = new Nourishment();

        /// <summary>He has slept on it: nothing is left.</summary>
        public static void Forget() => Current = new Nourishment();

        /// <summary>How much drink is in him, one for each.</summary>
        public float Drink { get; private set; }
        public bool IsDrunk => Drink >= DrunkFrom;

        public bool IsMending => _bread > 0f;
        /// <summary>Times the breath there is in him.</summary>
        public float Stamina => _roast > 0f ? 1.25f : 1f;
        /// <summary>How fast he gets it back: mead warms him, but whoever is drunk pants.</summary>
        public float Breath => (_mead > 0f ? 1.5f : 1f) * (IsDrunk ? 0.5f : 1f);
        /// <summary>How hard he hits, and how hard he is to rock.</summary>
        public float Damage => _ale > 0f ? 1.15f : 1f;
        public float Steady => (_ale > 0f ? 1.25f : 1f) * (IsDrunk ? 0.7f : 1f);
        /// <summary>How much his bow arm shakes.</summary>
        public float Shake => 1f + Math.Min(Drink, 4f) * 0.6f;
        /// <summary>How far what he sees sways (degrees): hardly after one, a good deal when he is drunk.</summary>
        public float Sway => IsDrunk ? 3.5f : Drink * 0.5f;

        /// <summary>He has got it down. The same again lasts as long as the first would have: it does not do more.</summary>
        public void Take(Food food)
        {
            switch (food)
            {
                case Food.Bread:
                    _bread = BreadSeconds;
                    break;
                case Food.Roast:
                    _roast = RoastSeconds;
                    break;
                case Food.Ale:
                    _ale = DrinkSeconds;
                    Drink += 1f;
                    break;
                default:
                    _mead = DrinkSeconds;
                    Drink += 1f;
                    break;
            }
        }

        /// <summary>Time goes by.</summary>
        /// <returns>The part of his whole life that he gets back in it.</returns>
        public float Pass(float seconds, bool fights)
        {
            // In a fight the bread lasts longer, and gives as much in the end.
            float digested = Math.Min(_bread, seconds * (fights ? MendsInAFight : 1f));
            _bread -= digested;
            _roast = Math.Max(0f, _roast - seconds);
            _ale = Math.Max(0f, _ale - seconds);
            _mead = Math.Max(0f, _mead - seconds);
            Drink = Math.Max(0f, Drink - seconds / SoberAfter);
            return digested * BreadMends / BreadSeconds;
        }

        /// <summary>How he feels, a line for each thing that has not worn off.</summary>
        public List<string> Says()
        {
            var says = new List<string>();
            void Add(float left, string what)
            {
                if (left > 0f)
                {
                    int seconds = (int)Math.Ceiling(left);
                    says.Add($"{what}　{seconds / 60}:{seconds % 60:00}");
                }
            }

            Add(_bread, "麵包　慢慢回血");
            Add(_roast, "烤肉　耐力上限變高");
            Add(_ale, "麥酒　打得更重、站得更穩");
            Add(_mead, "蜂蜜酒　耐力回得快");
            if (Drink > 0.05f)
            {
                says.Add(IsDrunk ? "你醉了，喘得厲害，眼前在晃" : "有點酒意，手不太穩");
            }

            return says;
        }
    }
}
