using MedievalCombat.App;
using MedievalCombat.Career;
using MedievalCombat.Lobby;
using UnityEngine;

namespace MedievalCombat.Jobs
{
    /// <summary>
    /// Something for sale, to be looked at: E buys it, and E again takes it along. It stays there when it is
    /// bought; there are more where it came from.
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
        private bool IsWorn => Outfit.IsWorn(_kind, _number);
        private int Price => Prices.Of(_kind, _id, Stock.Found.Soldiers);
        private bool NoHand => _kind == Goods.Shield && !Outfit.HasHandForShield;

        public override Vector3 Point => transform.TransformPoint(_point);
        public override float Size => _size;
        public override float Reach => 4.5f;
        public override float NameHeight => _kind is Goods.Weapon or Goods.Shield ? 0.75f : 0.8f;
        public override bool NeedsSight => true;
        public override string Title => Outfit.Name(_kind, _number);
        public override SoldierCard? Card => _kind == Goods.Soldier ? new SoldierCard(Stock.Found.Soldiers, _number) : (SoldierCard?)null;

        public override string Trait
        {
            get
            {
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
                if (!IsOwned)
                {
                    return PlayerCareer.Current.Money < Price ? null : _kind == Goods.Soldier ? "雇用" : "買";
                }

                return IsWorn || NoHand ? null : _kind switch { Goods.Soldier => "用他出戰", Goods.Mount => "騎這匹", _ => "帶上" };
            }
        }

        public override void UseMine()
        {
            if (!IsOwned)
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
