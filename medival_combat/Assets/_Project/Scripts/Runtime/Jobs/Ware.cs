using MedievalCombat.App;
using MedievalCombat.Career;
using MedievalCombat.Combat;
using MedievalCombat.Lobby;
using UnityEngine;

namespace MedievalCombat.Jobs
{
    /// <summary>
    /// Something for sale, to be looked at: E buys it, and E again takes it along. It stays there when it is
    /// bought; there are more where it came from. Arrows he can buy again and again, a bundle at a time, and food as
    /// long as there is room in his pack.
    /// </summary>
    public sealed class Ware : Spot
    {
        private Goods _kind;
        private string _id;
        private int _number;
        private Vector3 _point;
        private float _size;

        public void Offer(Goods kind, string id, Vector3 point, float size)
        {
            _kind = kind;
            _number = Outfit.Number(kind, id);
            _id = Outfit.Id(kind, _number); // the same for both grips of a spear
            _point = transform.InverseTransformPoint(point);
            _size = size;
        }

        public Goods Kind => _kind;
        public string Id => _id;
        private bool IsOwned => PlayerCareer.Current.Owns(_kind, _id);
        private bool IsWorn => !PlayerCareer.IsUsedUp(_kind) && Outfit.IsWorn(_kind, _number);
        private int Price => Prices.Of(_kind, _id, Stock.Found.Soldiers);
        private bool NoHand => _kind == Goods.Shield && !Outfit.HasHandForShield;

        public override Vector3 Point => transform.TransformPoint(_point);
        public override float Size => _size;
        public override float Reach => 4.5f;
        public override float NameHeight => _kind is Goods.Weapon or Goods.Shield or Goods.Arrow or Goods.Food ? 0.75f : 0.8f;
        public override bool NeedsSight => true;
        public override string Title => Outfit.Name(_kind, _number);
        public override SoldierCard? Card => _kind == Goods.Soldier ? new SoldierCard(Stock.Found.Soldiers, _number) : (SoldierCard?)null;

        public override string Trait
        {
            get
            {
                if (_kind == Goods.Arrow)
                {
                    int coins = PlayerCareer.Current.Money, has = PlayerCareer.Current.Arrows((ArrowKind)_number);
                    string use = _number == (int)ArrowKind.Bodkin ? "破甲，對沒穿甲的人傷害較低。" : "";
                    return $"{use}{Prices.Bundle} 枝 {Price} 枚，你有 {has} 枝、{coins} 枚";
                }

                if (_kind == Goods.Food)
                {
                    var food = (Food)_number;
                    int has = PlayerCareer.Current.InPack(food);
                    return $"{FoodRules.Use(food)}。{Price} 枚，背包裡有 {has} / {FoodRules.Room}" + (PlayerCareer.Current.HasRoomFor(food) ? $"，你有 {PlayerCareer.Current.Money} 枚" : "，放不下了");
                }

                if (IsOwned)
                {
                    return IsWorn ? _kind == Goods.Soldier ? "你現在就是他" : "帶在身上" : NoHand ? "你的，但手上的武器要用雙手" : _kind == Goods.Soldier ? "他聽你的" : "你的";
                }

                int money = PlayerCareer.Current.Money;
                return money < Price ? $"{Price} 枚，你有 {money} 枚，還差 {Price - money} 枚" : $"{Price} 枚，你有 {money} 枚";
            }
        }

        public override string MineVerb
        {
            get
            {
                if (_kind == Goods.Food && !PlayerCareer.Current.HasRoomFor((Food)_number))
                {
                    return null;
                }

                if (!IsOwned)
                {
                    return PlayerCareer.Current.Money < Price ? null : _kind == Goods.Soldier ? "雇用" : "買";
                }

                return IsWorn || NoHand ? null : _kind switch { Goods.Soldier => "用他出戰", Goods.Mount => "騎這匹", _ => "帶上" };
            }
        }

        public override void UseMine()
        {
            if (_kind == Goods.Arrow)
            {
                PlayerCareer.Current.TryBuyArrows((ArrowKind)_number, Prices.Bundle, Price);
            }
            else if (_kind == Goods.Food)
            {
                PlayerCareer.Current.TryBuyFood((Food)_number, Price);
            }
            else if (!IsOwned)
            {
                PlayerCareer.Current.TryBuy(_kind, _id, Price);
            }
            else if (!IsWorn)
            {
                Outfit.Wear(_kind, _number);
            }
        }
    }
}
