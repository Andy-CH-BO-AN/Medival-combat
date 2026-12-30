using MedievalCombat.App;
using UnityEngine;

namespace MedievalCombat.Lobby
{
    /// <summary>A crate under a cloth: your opponent draws his weapon from it, another for each fight.</summary>
    public sealed class CoveredCrate : Spot
    {
        private Picks _picks;

        public void Configure(Picks picks) => _picks = picks;

        public override Vector3 Point => transform.position + Vector3.up * 0.5f;
        public override float Size => 0.4f;
        public override float Reach => 9.3f; // at the end of the weapon rack
        public override float NameHeight => 0.6f;
        public override string Title => "蓋著布的箱子";
        public override string Trait => _picks.Theirs.RandomGear ? "對手每場從這裡抽武器" : "不知道會抽到什麼";
        public override string TheirVerb => _picks.Theirs.RandomGear ? null : "讓對手抽武器";

        public override void UseTheirs()
        {
            FighterPick pick = _picks.Theirs;
            pick.RandomGear = true;
            _picks.SetTheirs(pick);
        }
    }
}
