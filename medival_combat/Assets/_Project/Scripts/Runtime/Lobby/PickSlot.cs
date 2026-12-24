using MedievalCombat.App;
using UnityEngine;

namespace MedievalCombat.Lobby
{
    /// <summary>
    /// A place where something waits to be picked: a weapon or shield on its rack, a mount in the
    /// stable. What you have taken is gone from its place until you put it back.
    /// </summary>
    public abstract class PickSlot : Spot
    {
        private GameObject _model;
        private Vector3 _point;

        protected Picks Picks { get; private set; }

        /// <summary>You have it, or your opponent does.</summary>
        public abstract bool IsMine { get; }
        public abstract bool IsTheirs { get; }
        /// <summary>It stands in its place.</summary>
        public bool IsThere => _model != null && _model.activeSelf;

        public override Vector3 Point => _point;

        /// <param name="model">What stands there; null where there is nothing to take away.</param>
        /// <param name="point">Where to look for it (world).</param>
        protected void Place(Picks picks, GameObject model, Vector3 point)
        {
            Picks = picks;
            _model = model;
            _point = point;
            Picks.MineChanged += Show;
            Show();
        }

        private void OnDestroy()
        {
            if (Picks != null)
            {
                Picks.MineChanged -= Show;
            }
        }

        private void Show()
        {
            if (_model != null)
            {
                _model.SetActive(!IsMine);
            }
        }
    }
}
