using UnityEngine;

namespace MedievalCombat.Combat
{
    /// <summary>How a shield is held for as long as he likes, other than at his side.</summary>
    public enum ShieldHold
    {
        AtHisSide,
        /// <summary>Upright before him, its rim at his brow: the front rank of a shield wall.</summary>
        High,
        /// <summary>Flat over his head: the ranks behind it, and whoever climbs a ladder.</summary>
        Overhead,
    }

    /// <summary>
    /// The shield held up high or over the head, against arrows and blows. It is no block: it stops what reaches
    /// it, as a shield does anywhere, for the same stamina, and what finds a way past it hits him. The other hand
    /// is free. Where it is held is the body's affair (<see cref="SoldierBody"/>).
    /// </summary>
    public sealed partial class MeleeCombatant
    {
        /// <summary>A kick from above costs him this many blocks; without the stamina for it he is thrown down.</summary>
        private const float OverheadKickCost = 2.5f;
        /// <summary>Beaten down, he gets it up again after this long (s).</summary>
        private const float HoldsAgain = 1.2f;
        /// <summary>A weapon that reaches further than this from the hand is carried level under the shield (m).</summary>
        private const float LongBlade = 1.1f;

        private ShieldHold _shieldHold;
        private float _holdsFrom = float.NegativeInfinity;

        /// <summary>How he holds his shield. While it is up he neither blocks nor bashes with it.</summary>
        public ShieldHold ShieldHold => _shieldHold != ShieldHold.AtHisSide && CanHoldShield(_shieldHold) ? _shieldHold : ShieldHold.AtHisSide;

        public bool ShieldOverhead => ShieldHold == ShieldHold.Overhead;

        /// <summary>Raises his shield so and keeps it there, or lets it down. On a ladder there is only over his head; at work and in the saddle neither.</summary>
        /// <returns>True while he holds it so.</returns>
        public bool HoldShieldUp(ShieldHold how)
        {
            if (how != ShieldHold.AtHisSide && (Time.time < _holdsFrom || CurrentPhase == Phase.Stunned || !CanHoldShield(how)))
            {
                how = ShieldHold.AtHisSide;
            }

            if (how != ShieldHold.AtHisSide)
            {
                EndBlock();
            }

            _shieldHold = how;
            return how != ShieldHold.AtHisSide;
        }

        /// <summary>Raises it over his head, or lets it down.</summary>
        /// <returns>True while it is up.</returns>
        public bool HoldShieldOverhead(bool up) => HoldShieldUp(up ? ShieldHold.Overhead : ShieldHold.AtHisSide);

        private bool CanHoldShield(ShieldHold how) =>
            ShieldActive && !IsDead && !WeaponPoseSuspended && Ride == null && AtWork == null && (OnLadder == null || how == ShieldHold.Overhead);

        private void DropShield()
        {
            if (_shieldHold != ShieldHold.AtHisSide)
            {
                _shieldHold = ShieldHold.AtHisSide;
                _holdsFrom = Time.time + HoldsAgain;
            }
        }

        /// <summary>
        /// The weapon under a shield that is held over his head: across his chest, clear of the board and of the man
        /// before him, or, if it is too long for that, level at his side.
        /// </summary>
        private Pose UnderShieldPose() => weapon.BladeEnd > LongBlade
            ? new Pose(new Vector3(0.28f, -0.62f, 0.04f), HeldFacing(new Vector3(0f, 0.05f, 1f)))
            : new Pose(new Vector3(0.22f, -0.68f, 0.26f), HeldFacing(new Vector3(-0.75f, 0.6f, 0.15f)));

        /// <summary>On a ladder a kick from up there lands on the shield over his head, and he holds on.</summary>
        private bool BearsOverhead(Vector3 from)
        {
            return ShieldOverhead && OnLadder != null && from.y > viewAnchor.position.y
                && (_stamina == null || _stamina.TrySpendIfAffordable(shield.BlockStaminaCost * Practice.ShieldCost * OverheadKickCost));
        }
    }
}
