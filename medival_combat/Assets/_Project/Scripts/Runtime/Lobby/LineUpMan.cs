using MedievalCombat.App;
using UnityEngine;

namespace MedievalCombat.Lobby
{
    /// <summary>
    /// One of the men standing in a line at the far side: strike with him in the crosshair (or F) and
    /// he steps out to fight you, E puts you in his body. The black one is somebody else each time.
    /// </summary>
    public sealed class LineUpMan : Spot
    {
        private Picks _picks;
        private int _look;

        /// <param name="look">His place in the roster, or <see cref="FighterPick.Random"/>.</param>
        public void Configure(Picks picks, int look)
        {
            _picks = picks;
            _look = look;
            _picks.TheirsChanged += Show;
            Show();
        }

        public int Look => _look;
        private bool IsMe => _look >= 0 && _picks.Mine.Look == _look;

        public override Vector3 Point => transform.position + Vector3.up * 1.3f;
        public override float Size => 0.4f;
        public override float Reach => 32f; // from anywhere on the sand before him
        public override float NameHeight => 0.8f;
        public override bool StrikePicks => true;
        public override bool NeedsSight => true;
        public override string Title => _look < 0 ? "隨機對手" : _picks.Soldiers.Name(_look);
        public override string Trait => IsMe ? "你現在是他的樣子" : _look < 0 ? "每場來的人都不一樣" : null;
        public override string MineVerb => _look < 0 || IsMe ? null : "變成他";
        public override string TheirVerb => "選他當對手";

        public override void UseMine()
        {
            FighterPick pick = _picks.Mine;
            pick.Look = _look;
            _picks.SetMine(pick);
        }

        public override void UseTheirs()
        {
            FighterPick pick = _picks.Theirs;
            pick.Look = _look;
            _picks.SetTheirs(pick);
        }

        /// <summary>The one you fight has left the line.</summary>
        private void Show() => gameObject.SetActive(_picks.Theirs.Look != _look);

        private void OnDestroy()
        {
            if (_picks != null)
            {
                _picks.TheirsChanged -= Show;
            }
        }
    }
}
