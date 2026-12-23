using MedievalCombat.Combat;
using UnityEngine;

namespace MedievalCombat.App
{
    /// <summary>
    /// One fighter as picked on a menu: body, weapon and shield. A two-handed grip and a shield
    /// exclude each other: taking one turns the weapon to its one-handed grip or puts the shield down.
    /// </summary>
    public struct FighterPick
    {
        /// <summary>The body: an index into the soldier roster, or <see cref="Random"/>.</summary>
        public int Look;
        /// <summary>An index into the weapon catalog.</summary>
        public int Weapon;
        /// <summary>The number of the catalog's shield, 0 for none.</summary>
        public int Shield;
        /// <summary>Weapon and shield are drawn at random for each match.</summary>
        public bool RandomGear;

        public const int Random = -1;

        /// <summary>The same pick with everything in range, and no shield where the weapon leaves no hand for it.</summary>
        public FighterPick Checked(SoldierRoster soldiers, WeaponCatalog weapons)
        {
            FighterPick pick = this;
            pick.Look = Mathf.Clamp(Look, Random, soldiers.Count - 1);
            pick.Weapon = Mathf.Clamp(Weapon, 0, weapons.Count - 1);
            pick.Shield = weapons.Shield(Shield) != null && CanCarryShield(weapons, pick.Weapon) ? Shield : 0;
            return pick;
        }

        public void TakeWeapon(WeaponCatalog weapons, int index)
        {
            Weapon = index;
            RandomGear = false;
            if (weapons.Get(index).IsTwoHanded)
            {
                Shield = 0;
            }
        }

        public void TakeShield(WeaponCatalog weapons, int number)
        {
            if (number > 0 && !CanCarryShield(weapons, Weapon))
            {
                return;
            }

            Shield = number;
            WeaponDefinition weapon = weapons.Get(Weapon);
            if (number > 0 && weapon.IsTwoHanded)
            {
                Weapon = weapons.IndexOf(weapon.AlternateGrip);
            }
        }

        /// <summary>The weapon is held in one hand, or can be (a spear).</summary>
        public static bool CanCarryShield(WeaponCatalog weapons, int index)
        {
            WeaponDefinition weapon = weapons.Get(index);
            return !weapon.IsTwoHanded || (weapon.AlternateGrip != null && weapons.IndexOf(weapon.AlternateGrip) >= 0);
        }

        /// <summary>
        /// Puts a fighter dressed and armed like this on a spot, to be looked at: it has no brain.
        /// Its bones are paired and its weapon taken in its first frame. A random body gives null;
        /// random gear leaves the hands empty.
        /// </summary>
        public MeleeCombatant Stand(GameObject fighterPrefab, SoldierRoster soldiers, WeaponCatalog weapons,
            Transform parent, Vector3 position, Quaternion rotation)
        {
            if (Look < 0)
            {
                return null;
            }

            // Dressed before it wakes: under an object that is switched off.
            var holder = new GameObject("Dressing");
            holder.SetActive(false);
            GameObject go = Object.Instantiate(fighterPrefab, holder.transform);
            go.name = soldiers.Name(Look);
            go.GetComponent<SoldierBody>().Configure(soldiers.Prefabs, Look);
            if (go.TryGetComponent(out AI.DuelistBrain brain))
            {
                brain.enabled = false;
            }

            go.transform.SetPositionAndRotation(position, rotation);
            go.transform.SetParent(parent, true);
            Object.Destroy(holder);

            var fighter = go.GetComponent<MeleeCombatant>();
            int fists = 0;
            while (RandomGear && fists < weapons.Count - 1 && !weapons.Get(fists).IsBareHanded)
            {
                fists++;
            }

            weapons.Arm(fighter, RandomGear ? fists : Weapon, RandomGear ? 0 : Shield);
            return fighter;
        }
    }
}
