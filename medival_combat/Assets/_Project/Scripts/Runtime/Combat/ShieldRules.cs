using UnityEngine;

namespace MedievalCombat.Combat
{
    /// <summary>What wears a shield out, beyond the numbers of the weapon that strikes it.</summary>
    public static class ShieldRules
    {
        /// <summary>With no more of it left than this share, it sounds and shows that it is about to go.</summary>
        public const float Cracked = 0.3f;

        // A couched lance goes by how fast the two of them close (m/s), whatever weapon it is.
        private const float LanceSlow = MeleeCombatant.LanceFrom, LanceFast = 13.5f;

        /// <summary>Times the stamina the shield costs its bearer to stop a couched lance.</summary>
        public static float LanceStamina(float closing) => Mathf.Lerp(2.5f, 4.75f, Mathf.InverseLerp(LanceSlow, LanceFast, closing));

        /// <summary>What a couched lance takes from the shield.</summary>
        public static float LanceDamage(float closing) => Mathf.Lerp(50f, 110f, Mathf.InverseLerp(LanceSlow, LanceFast, closing));
    }
}
