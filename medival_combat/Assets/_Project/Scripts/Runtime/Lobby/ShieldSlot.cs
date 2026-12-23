using MedievalCombat.App;
using UnityEngine;

namespace MedievalCombat.Lobby
{
    /// <summary>A shield on its rack: E takes it, or hangs it back.</summary>
    public sealed class ShieldSlot : PickSlot
    {
        private int _number;

        /// <param name="number">The shield's number in the catalog, from 1.</param>
        public void Configure(Picks picks, int number, GameObject model, Vector3 point)
        {
            _number = number;
            Place(picks, model, point);
        }

        public override bool IsMine => Picks.Mine.Shield == _number;
        public override bool IsTheirs => !Picks.Theirs.RandomGear && Picks.Theirs.Shield == _number;
        public override float Size => 0.32f;
        public override float Reach => 7.8f; // from where he starts
        public override float NameHeight => 0.5f;
        public override string Title => Picks.Weapons.Shield(_number).DisplayName;

        private bool ICan => FighterPick.CanCarryShield(Picks.Weapons, Picks.Mine.Weapon);
        private bool TheyCan => !Picks.Theirs.RandomGear && FighterPick.CanCarryShield(Picks.Weapons, Picks.Theirs.Weapon);

        public override string Trait =>
            IsMine ? IsTheirs ? "你跟對手都拿這面" : "在你手上"
            : !ICan ? "你的武器要用雙手"
            : IsTheirs ? "對手拿這面" : null;

        public override string MineVerb => IsMine ? "掛回去" : ICan ? "拿起來" : null;
        public override string TheirVerb => IsTheirs ? "跟對手收回來" : TheyCan ? "給對手" : null;

        public override void UseMine()
        {
            FighterPick pick = Picks.Mine;
            pick.TakeShield(Picks.Weapons, IsMine ? 0 : _number);
            Picks.SetMine(pick);
        }

        public override void UseTheirs()
        {
            FighterPick pick = Picks.Theirs;
            pick.TakeShield(Picks.Weapons, IsTheirs ? 0 : _number);
            Picks.SetTheirs(pick);
        }
    }
}
