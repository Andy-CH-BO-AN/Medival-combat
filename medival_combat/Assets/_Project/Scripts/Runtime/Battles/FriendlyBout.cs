using MedievalCombat.Jobs;
using MedievalCombat.Modes;
using UnityEngine;

namespace MedievalCombat.Battles
{
    /// <summary>
    /// A few against as many, on one spot and to nobody's death: who has nothing left is out, and when it is decided
    /// all of them get up again. Fought as a <see cref="BattleMatch"/> with these men in place of an army.
    /// </summary>
    public sealed class FriendlyBout
    {
        /// <summary>Those beside the player, and those against him.</summary>
        public Foe[] Mates = new Foe[0], Rivals = new Foe[0];
        /// <summary>Everybody against everybody: they stand in a ring, and the rivals are each other's rivals too. He has no mates, and wins if he is the last on his feet.</summary>
        public bool FreeForAll;
        /// <summary>With nothing but their hands and feet: the player's weapons and shield are kept for him.</summary>
        public bool Fists;
        /// <summary>How well his rivals fight; null: as picked in the arena.</summary>
        public DuelDifficulty? Difficulty;
        /// <summary>The middle of it, and the way the player looks.</summary>
        public Vector3 Centre, Facing = Vector3.forward;
        /// <summary>From the middle to each front rank (m).</summary>
        public float Apart = 5f;

        /// <summary>Where the one with this number stands in the ring, and which way he looks: the player is 0.</summary>
        public (Vector3 at, Vector3 facing) InTheRing(int number)
        {
            Vector3 inward = Quaternion.Euler(0f, 360f * number / (Rivals.Length + 1), 0f) * Facing;
            return (Centre - inward * Apart, inward);
        }

        public const string BareHands = "W_Fists";

        /// <summary>Where people make room for one: the middle of the sand or of the grass, the square of a town, the yard of the fortress.</summary>
        public static Vector3 Place => Vector3.zero;
    }
}
