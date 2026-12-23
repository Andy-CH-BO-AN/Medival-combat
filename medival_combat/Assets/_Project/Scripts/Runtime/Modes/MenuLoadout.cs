using MedievalCombat.Combat;
using UnityEngine;

namespace MedievalCombat.Modes
{
    /// <summary>
    /// Outside the duel (the training ground), dresses and arms the player as picked
    /// in the main menu, so it can all be tried on the dummies.
    /// </summary>
    public sealed class MenuLoadout : MonoBehaviour
    {
        [SerializeField] private WeaponCatalog weapons;
        [SerializeField] private SoldierRoster soldiers;

        public WeaponCatalog Weapons
        {
            get => weapons;
            set => weapons = value;
        }

        public SoldierRoster Soldiers
        {
            get => soldiers;
            set => soldiers = value;
        }

        private void Awake()
        {
            var player = FindAnyObjectByType<PlayerCombatInput>();
            if (soldiers != null)
            {
                soldiers.Dress(player, DuelSettings.PlayerLook);
            }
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
