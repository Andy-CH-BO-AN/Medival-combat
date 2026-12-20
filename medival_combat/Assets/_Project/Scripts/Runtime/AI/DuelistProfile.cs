using System;
using UnityEngine;

namespace MedievalCombat.AI
{
    /// <summary>How a <see cref="DuelistBrain"/> fights: how fast it reads attacks, how often it
    /// defends, parries, feints and presses. Presets: Easy, Normal, Hard.</summary>
    [Serializable]
    public struct DuelistProfile
    {
        [Tooltip("Seconds from the opponent starting a windup until it can react.")]
        [Range(0.05f, 1f)] public float reactionTime;
        [Tooltip("Chance to defend a swing it sees coming (the rest it misreads and eats).")]
        [Range(0f, 1f)] public float defendChance;
        [Tooltip("Of the defended swings, the share it tries to parry instead of block.")]
        [Range(0f, 1f)] public float parryChance;
        [Tooltip("Of the defended swings, the share it steps back from instead.")]
        [Range(0f, 1f)] public float backstepChance;
        [Tooltip("Chance to turn its own windup into a feint.")]
        [Range(0f, 1f)] public float feintChance;
        [Tooltip("Chance to strike back at once after a parry or into a recovering opponent.")]
        [Range(0f, 1f)] public float punishChance;
        [Tooltip("Share of its attacks that are thrusts when a swing would also reach (beyond swing reach it always thrusts).")]
        [Range(0f, 1f)] public float thrustChance;
        [Tooltip("With a shield: chance to bash an opponent who holds a block within reach.")]
        [Range(0f, 1f)] public float bashChance;
        [Tooltip("Without a shield: chance to close in and kick an opponent who holds a block.")]
        [Range(0f, 1f)] public float kickChance;
        [Tooltip("Pause between its own attacks while in reach (s, random in range).")]
        public Vector2 attackInterval;
        [Tooltip("Distance it likes to hold from the opponent (metres, feet to feet).")]
        [Range(0.8f, 3f)] public float preferredDistance;

        public static DuelistProfile Easy => new DuelistProfile
        {
            reactionTime = 0.4f, defendChance = 0.45f, parryChance = 0.1f, backstepChance = 0.1f,
            feintChance = 0f, punishChance = 0.3f, thrustChance = 0.15f, bashChance = 0.2f, kickChance = 0.15f, attackInterval = new Vector2(1.4f, 2.6f), preferredDistance = 1.5f,
        };

        public static DuelistProfile Normal => new DuelistProfile
        {
            reactionTime = 0.24f, defendChance = 0.7f, parryChance = 0.35f, backstepChance = 0.15f,
            feintChance = 0.15f, punishChance = 0.6f, thrustChance = 0.3f, bashChance = 0.45f, kickChance = 0.4f, attackInterval = new Vector2(0.7f, 1.6f), preferredDistance = 1.4f,
        };

        public static DuelistProfile Hard => new DuelistProfile
        {
            reactionTime = 0.16f, defendChance = 0.9f, parryChance = 0.6f, backstepChance = 0.15f,
            feintChance = 0.25f, punishChance = 0.9f, thrustChance = 0.35f, bashChance = 0.7f, kickChance = 0.65f, attackInterval = new Vector2(0.4f, 1.1f), preferredDistance = 1.35f,
        };
    }
}
