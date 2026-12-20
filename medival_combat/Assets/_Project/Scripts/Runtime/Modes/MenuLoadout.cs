using MedievalCombat.Combat;
using UnityEngine;

namespace MedievalCombat.Modes
{
    /// <summary>
    /// Outside the duel (the training ground), arms the player with the weapon and shield picked
    /// in the main menu, so both can be tried on the dummies.
    /// </summary>
    public sealed class MenuLoadout : MonoBehaviour
    {
        [SerializeField] private WeaponCatalog weapons;

        public WeaponCatalog Weapons
        {
            get => weapons;
            set => weapons = value;
        }

        private void Start()
        {
            var player = FindAnyObjectByType<PlayerCombatInput>();
            if (weapons != null && player != null)
            {
                weapons.Arm(player.GetComponent<MeleeCombatant>(), DuelSettings.PlayerWeapon, DuelSettings.PlayerShield);
            }
        }
    }
}
