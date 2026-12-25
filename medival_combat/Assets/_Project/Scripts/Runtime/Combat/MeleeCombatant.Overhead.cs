using UnityEngine;

namespace MedievalCombat.Combat
{
    /// <summary>
    /// The shield held flat over the head, against arrows and blows from above. It stops what reaches it, as a
    /// shield does anywhere, for the same stamina; the other hand is free. Where it is held is the body's
    /// affair (<see cref="SoldierBody"/>, which knows nothing of ladders there, so that ranks can use it too).
    /// </summary>
    public sealed partial class MeleeCombatant
    {
        /// <summary>A kick from above costs him this many blocks; without the stamina for it he is thrown down.</summary>
        private const float OverheadKickCost = 2.5f;
        /// <summary>Beaten down, he gets it up again after this long (s).</summary>
        private const float OverheadAgain = 1.2f;

        private float _overheadFrom = float.NegativeInfinity;

        public bool ShieldOverhead { get; private set; }

        /// <summary>Raises it over his head, or lets it down. For now only on a ladder.</summary>
        /// <returns>True while it is up.</returns>
        public bool HoldShieldOverhead(bool up)
        {
            ShieldOverhead = up && ShieldActive && OnLadder != null && !IsDead && CurrentPhase != Phase.Stunned && Time.time >= _overheadFrom;
            return ShieldOverhead;
        }

        private void DropShieldOverhead()
        {
            if (ShieldOverhead)
            {
                ShieldOverhead = false;
                _overheadFrom = Time.time + OverheadAgain;
            }
        }

        /// <summary>A kick from up there lands on the shield over his head, and he holds on.</summary>
        private bool BearsOverhead(Vector3 from)
        {
            return ShieldOverhead && from.y > viewAnchor.position.y
                && (_stamina == null || _stamina.TrySpendIfAffordable(shield.BlockStaminaCost * OverheadKickCost));
        }
    }
}
