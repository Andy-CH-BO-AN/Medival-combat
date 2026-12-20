using System.Collections.Generic;
using UnityEngine;

namespace MedievalCombat.Combat
{
    /// <summary>The weapons the main menu offers for a duel, in menu order (a spear is listed once per grip), and the shield.</summary>
    [CreateAssetMenu(menuName = "Medieval Combat/Weapon Catalog", fileName = "WeaponCatalog")]
    public sealed class WeaponCatalog : ScriptableObject
    {
        [SerializeField] private WeaponDefinition[] weapons = new WeaponDefinition[0];
        [SerializeField] private ShieldDefinition shield;

        public IReadOnlyList<WeaponDefinition> Weapons => weapons;
        public int Count => weapons.Length;
        public ShieldDefinition Shield => shield;

        /// <summary>The weapon at this index, clamped into range; null when the catalog is empty.</summary>
        public WeaponDefinition Get(int index) => weapons.Length == 0 ? null : weapons[Mathf.Clamp(index, 0, weapons.Length - 1)];

        public void SetWeapons(WeaponDefinition[] list) => weapons = list ?? new WeaponDefinition[0];

        public void SetShield(ShieldDefinition value) => shield = value;

        /// <summary>The index of this weapon, or -1.</summary>
        public int IndexOf(WeaponDefinition weapon) => System.Array.IndexOf(weapons, weapon);

        /// <summary>
        /// A random pick: any weapon, and for a one-handed one the shield half the time.
        /// </summary>
        public void PickRandom(System.Random rng, out int weaponIndex, out bool withShield)
        {
            weaponIndex = weapons.Length == 0 ? 0 : rng.Next(weapons.Length);
            WeaponDefinition weapon = Get(weaponIndex);
            withShield = shield != null && weapon != null && !weapon.IsTwoHanded && rng.NextDouble() < 0.5;
        }

        /// <summary>
        /// Arms a fighter with a pick from the menu: the shield first (or none), then the weapon,
        /// which a shield turns to its one-handed grip.
        /// </summary>
        public void Arm(MeleeCombatant fighter, int weaponIndex, bool withShield)
        {
            if (fighter == null)
            {
                return;
            }

            fighter.SetShield(withShield ? shield : null);
            WeaponDefinition weapon = Get(weaponIndex);
            if (weapon != null)
            {
                fighter.Equip(weapon);
            }
        }
    }
}
