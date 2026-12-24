using MedievalCombat.Combat;
using UnityEngine;

namespace MedievalCombat.AI
{
    /// <summary>
    /// The duelist against armour. Where a cut only rings on the opponent's chest it thrusts more,
    /// and some of its attacks go for the legs when they are worse covered. How often it thinks of
    /// that is the profile's <see cref="DuelistProfile.armourSense"/>.
    /// </summary>
    public sealed partial class DuelistBrain
    {
        [Tooltip("Height above the opponent's feet to aim at when it goes for the legs.")]
        [SerializeField] private float legHeight = 0.75f;

        private bool _goesForLegs;

        /// <summary>Attacks aimed at the legs because the chest was better covered (counted for tests).</summary>
        public int LowAttacksStarted { get; private set; }

        /// <summary>How much more of a thrust than of a cut comes through what covers the opponent's chest.</summary>
        private float ThrustAdvantage
        {
            get
            {
                ArmourMaterial chest = opponent.Armour.torso;
                float cut = ArmourRules.Factor(chest, _self.Weapon, AttackKind.Swing);
                float thrust = ArmourRules.Factor(chest, _self.Weapon, AttackKind.Thrust);
                return Mathf.Lerp(1f, thrust / cut, profile.armourSense);
            }
        }

        /// <summary>
        /// How near it has to be for its weapon to come down to the legs: from the shoulder the way
        /// there is a slant, longer than along the ground.
        /// </summary>
        private float LegDistance
        {
            get
            {
                float reach = (_self.CurrentAttack == AttackKind.Thrust ? _self.ApproximateThrustReach : _self.ApproximateReach) - 0.15f;
                float down = (_self.ViewAnchor != null ? _self.ViewAnchor.position.y - transform.position.y : 1.7f) - legHeight;
                return Mathf.Max(0.7f, Mathf.Sqrt(Mathf.Max(0f, reach * reach - down * down)));
            }
        }

        /// <summary>Chooses between the chest and the legs for the attack it starts now.</summary>
        private void PickHeight(bool thrust)
        {
            AttackKind kind = thrust ? AttackKind.Thrust : AttackKind.Swing;
            float chest = DamageRules.Multiplier(BodyZone.Torso) * ArmourRules.Factor(opponent.Armour.torso, _self.Weapon, kind);
            float legs = DamageRules.Multiplier(BodyZone.Leg) * ArmourRules.Factor(opponent.Armour.thigh, _self.Weapon, kind);
            _goesForLegs = Mine == null && Theirs == null && legs > chest * 1.1f && Roll() < profile.armourSense * 0.7f;
            if (_goesForLegs)
            {
                LowAttacksStarted++;
            }
        }
    }
}
