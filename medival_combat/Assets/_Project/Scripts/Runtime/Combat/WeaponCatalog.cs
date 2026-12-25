using System.Collections.Generic;
using UnityEngine;

namespace MedievalCombat.Combat
{
    /// <summary>The weapons there are to pick for a duel, in the order they are listed (a spear is listed once per grip), and the shields.</summary>
    [CreateAssetMenu(menuName = "Medieval Combat/Weapon Catalog", fileName = "WeaponCatalog")]
    public sealed class WeaponCatalog : ScriptableObject
    {
        [SerializeField] private WeaponDefinition[] weapons = new WeaponDefinition[0];
        [SerializeField] private ShieldDefinition[] shields = new ShieldDefinition[0];

        public IReadOnlyList<WeaponDefinition> Weapons => weapons;
        public int Count => weapons.Length;
        public IReadOnlyList<ShieldDefinition> Shields => shields;

        /// <summary>The shield with this number, counted from 1; null for 0 (none) or one not in the list.</summary>
        public ShieldDefinition Shield(int number) => number >= 1 && number <= shields.Length ? shields[number - 1] : null;

        /// <summary>The weapon at this index, clamped into range; null when the catalog is empty.</summary>
        public WeaponDefinition Get(int index) => weapons.Length == 0 ? null : weapons[Mathf.Clamp(index, 0, weapons.Length - 1)];

        public void SetWeapons(WeaponDefinition[] list) => weapons = list ?? new WeaponDefinition[0];

        public void SetShields(ShieldDefinition[] list) => shields = list ?? new ShieldDefinition[0];

        /// <summary>The index of this weapon, or -1.</summary>
        public int IndexOf(WeaponDefinition weapon) => System.Array.IndexOf(weapons, weapon);

        /// <summary>The weapon with this name, or the first when there is none.</summary>
        public int IndexOf(string displayName) => Mathf.Max(0, System.Array.FindIndex(weapons, weapon => weapon.DisplayName == displayName));

        /// <summary>What saved games call this weapon, held this way: its asset's name, wherever it stands in the list. Empty for one not in it.</summary>
        public string Id(int index) => index >= 0 && index < weapons.Length && weapons[index] != null ? weapons[index].name : string.Empty;

        /// <summary>What saved games call the thing itself: the same for both grips of a spear, the one listed first.</summary>
        public string ItemId(int index)
        {
            if (Id(index).Length == 0)
            {
                return string.Empty;
            }

            WeaponDefinition other = weapons[index].AlternateGrip;
            int first = other != null ? IndexOf(other) : -1;
            return Id(first >= 0 && first < index ? first : index);
        }

        /// <summary>The weapon with this <see cref="Id"/>, or -1.</summary>
        public int Find(string id) => string.IsNullOrEmpty(id) ? -1 : System.Array.FindIndex(weapons, weapon => weapon != null && weapon.name == id);

        /// <summary>What saved games call the shield with this number; empty for 0 (none).</summary>
        public string ShieldId(int number)
        {
            ShieldDefinition shield = Shield(number);
            return shield != null ? shield.name : string.Empty;
        }

        /// <summary>The number of the shield with this <see cref="ShieldId"/>, or 0.</summary>
        public int FindShield(string id) => string.IsNullOrEmpty(id) ? 0 : System.Array.FindIndex(shields, shield => shield != null && shield.name == id) + 1;

        /// <summary>
        /// A random pick: any weapon, and for a one-handed one some shield (its number, or 0) half the time.
        /// </summary>
        public void PickRandom(System.Random rng, out int weaponIndex, out int shield)
        {
            weaponIndex = weapons.Length == 0 ? 0 : rng.Next(weapons.Length);
            WeaponDefinition weapon = Get(weaponIndex);
            bool carries = shields.Length > 0 && weapon != null && !weapon.IsTwoHanded && rng.NextDouble() < 0.5;
            shield = carries ? rng.Next(shields.Length) + 1 : 0;
        }

        /// <summary>
        /// Arms a fighter with a pick: the shield first (its number, 0 for none), then the weapon,
        /// which a shield turns to its one-handed grip.
        /// </summary>
        public void Arm(MeleeCombatant fighter, int weaponIndex, int shield)
        {
            if (fighter == null)
            {
                return;
            }

            fighter.SetShield(Shield(shield));
            WeaponDefinition weapon = Get(weaponIndex);
            if (weapon != null)
            {
                fighter.Equip(weapon);
            }
        }
    }
}
