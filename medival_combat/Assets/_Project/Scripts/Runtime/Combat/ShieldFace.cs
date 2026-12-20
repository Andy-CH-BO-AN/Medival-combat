using UnityEngine;

namespace MedievalCombat.Combat
{
    /// <summary>
    /// Marks a shield's collider (a trigger). A blade that reaches it is stopped for the shield's
    /// block stamina, raised or lowered; without the stamina the guard breaks.
    /// </summary>
    public sealed class ShieldFace : MonoBehaviour
    {
        /// <summary>The fighter carrying the shield (set when the shield is put in hand).</summary>
        public MeleeCombatant Owner { get; set; }
    }
}
