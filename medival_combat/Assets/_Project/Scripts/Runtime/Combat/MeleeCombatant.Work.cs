using UnityEngine;

namespace MedievalCombat.Combat
{
    /// <summary>Somewhere to lay both hands on something that is pushed, carried or swung. It goes where the thing goes.</summary>
    public sealed class Handhold
    {
        public Transform On;
        /// <summary>Where the left and the right hand close on it, seen from <see cref="On"/>.</summary>
        public Vector3 Left, Right;
        /// <summary>The way the bar runs that they hold, seen from <see cref="On"/>.</summary>
        public Vector3 Bar = Vector3.right;
        /// <summary>How thick it is to the hand (radius, m).</summary>
        public float Radius = 0.035f;
        /// <summary>What the right hand has hold of runs another way, and is as thick as this; zero: it holds the same bar.</summary>
        public Vector3 RightBar;
        public float RightRadius;
        /// <summary>He bends this far into it at the waist, and his thighs go down this far as he crouches over it (degrees).</summary>
        public float Stoop = 13f, Crouch;

        public Vector3 At(bool right) => On.TransformPoint(right ? Right : Left);
        public bool IsAnother(bool right) => right && RightBar != Vector3.zero;
        public Vector3 Along => On.TransformDirection(Bar);
        public Vector3 AlongFor(bool right) => IsAnother(right) ? On.TransformDirection(RightBar) : Along;
        public float Thick(bool right) => IsAnother(right) ? RightRadius : Radius;
    }

    /// <summary>Both hands on something else: his weapon hangs on his back meanwhile, as on a ladder.</summary>
    public sealed partial class MeleeCombatant
    {
        /// <summary>What he pushes, carries or swings with others; null: his hands are his own. He cannot attack or block meanwhile.</summary>
        public Handhold AtWork { get; private set; }

        public void TakeHold(Handhold hold)
        {
            if (AtWork == hold || IsDead || OnLadder != null || Ride != null)
            {
                return;
            }

            if (AtWork == null)
            {
                CancelDraw();
                EndBlock();
                if (CurrentPhase != Phase.Idle)
                {
                    EnterPhase(Phase.Idle);
                }
            }

            AtWork = hold;
        }

        /// <summary>His weapon is back in his hands after <see cref="UnslingSeconds"/>.</summary>
        public void LetGoOfWork()
        {
            if (AtWork == null)
            {
                return;
            }

            AtWork = null;
            TakeWeaponInHandAgain();
        }
    }
}
