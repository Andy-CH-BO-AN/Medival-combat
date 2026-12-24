using MedievalCombat.App;
using UnityEngine;

namespace MedievalCombat.Lobby
{
    /// <summary>A mount in the stable: E gets on, or, at its empty stall, off again.</summary>
    public sealed class MountStall : PickSlot
    {
        private int _number;

        /// <param name="number">The mount's number in the roster, from 1.</param>
        public void Configure(Picks picks, int number, GameObject model, Vector3 point)
        {
            _number = number;
            Place(picks, model, point);
        }

        public override bool IsMine => Picks.Mine.Mount == _number;
        public override bool IsTheirs => Picks.Theirs.Mount == _number;
        public override float Size => 0.8f;
        public override float Reach => 12f;
        public override float NameHeight => 1.1f;
        public override string Title => Picks.Mounts.Name(_number);

        public override string Trait =>
            IsMine ? IsTheirs ? "你跟對手都騎這種" : "你正騎著"
            : IsTheirs ? "對手騎這種" : "騎上去就改到草地上打";

        public override string MineVerb => IsMine ? "牽回去" : "騎上去";
        public override string TheirVerb => IsTheirs ? "讓對手步行" : "給對手騎";

        public override void UseMine()
        {
            FighterPick pick = Picks.Mine;
            pick.Mount = IsMine ? 0 : _number;
            Picks.SetMine(pick);
        }

        public override void UseTheirs()
        {
            FighterPick pick = Picks.Theirs;
            pick.Mount = IsTheirs ? 0 : _number;
            Picks.SetTheirs(pick);
        }
    }
}
