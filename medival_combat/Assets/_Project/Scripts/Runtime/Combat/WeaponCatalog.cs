using System.Collections.Generic;
using UnityEngine;

namespace MedievalCombat.Combat
{
    /// <summary>The weapons the main menu offers for a duel, in menu order (a spear is listed once per grip).</summary>
    [CreateAssetMenu(menuName = "Medieval Combat/Weapon Catalog", fileName = "WeaponCatalog")]
    public sealed class WeaponCatalog : ScriptableObject
    {
        [SerializeField] private WeaponDefinition[] weapons = new WeaponDefinition[0];

        public IReadOnlyList<WeaponDefinition> Weapons => weapons;
        public int Count => weapons.Length;

        /// <summary>The weapon at this index, clamped into range; null when the catalog is empty.</summary>
        public WeaponDefinition Get(int index) => weapons.Length == 0 ? null : weapons[Mathf.Clamp(index, 0, weapons.Length - 1)];

        public void SetWeapons(WeaponDefinition[] list) => weapons = list ?? new WeaponDefinition[0];
    }
}
