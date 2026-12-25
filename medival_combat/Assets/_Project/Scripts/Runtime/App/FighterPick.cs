using MedievalCombat.Combat;
using MedievalCombat.Mounts;
using UnityEngine;

namespace MedievalCombat.App
{
    /// <summary>
    /// One fighter as picked on a menu: body, weapon, shield and mount. A two-handed grip and a shield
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

        /// <summary>The number of the mount in the roster, 0 on foot.</summary>
        public int Mount;

        public const int Random = -1;

        /// <summary>The same pick with everything in range, and no shield where the weapon leaves no hand for it.</summary>
        public FighterPick Checked(SoldierRoster soldiers, WeaponCatalog weapons, MountRoster mounts = null)
        {
            FighterPick pick = this;
            pick.Look = Mathf.Clamp(Look, Random, soldiers.Count - 1);
            pick.Weapon = Mathf.Clamp(Weapon, 0, weapons.Count - 1);
            pick.Shield = weapons.Shield(Shield) != null && CanCarryShield(weapons, pick.Weapon) ? Shield : 0;
            pick.Mount = mounts != null && mounts.Prefab(Mount) != null ? Mount : 0;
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
            Transform parent, Vector3 position, Quaternion rotation, MountRoster mounts = null)
        {
            if (Look < 0)
            {
                return null;
            }

            MeleeCombatant fighter = Dress(fighterPrefab, soldiers.Prefabs, Look, soldiers.Name(Look), parent, position, rotation);
            int fists = 0;
            while (RandomGear && fists < weapons.Count - 1 && !weapons.Get(fists).IsBareHanded)
            {
                fists++;
            }

            weapons.Arm(fighter, RandomGear ? fists : Weapon, RandomGear ? 0 : Shield);
            if (mounts != null)
            {
                mounts.GiveMount(fighter, Mount);
            }

            return fighter;
        }

        /// <summary>Puts a fighter in one of these bodies on a spot, unarmed; its brain is off.</summary>
        public static MeleeCombatant Dress(GameObject fighterPrefab, GameObject[] looks, int look, string name, Transform parent, Vector3 position, Quaternion rotation)
        {
            // Dressed before it wakes: under an object that is switched off.
            var holder = new GameObject("Dressing");
            holder.SetActive(false);
            GameObject go = Object.Instantiate(fighterPrefab, holder.transform);
            go.name = name;
            go.GetComponent<SoldierBody>().Configure(looks, look);
            if (go.TryGetComponent(out AI.DuelistBrain brain))
            {
                brain.enabled = false;
            }

            go.transform.SetPositionAndRotation(position, rotation);
            go.transform.SetParent(parent, true);
            Object.Destroy(holder);
            return go.GetComponent<MeleeCombatant>();
        }

        /// <summary>Takes away a fighter stood by <see cref="Stand"/>, and the mount under him.</summary>
        public static void Remove(MeleeCombatant fighter)
        {
            if (fighter == null)
            {
                return;
            }

            GameObject mount = fighter.Ride != null ? fighter.Ride.gameObject : null;
            fighter.gameObject.SetActive(false); // Destroy waits for the end of the frame
            Object.Destroy(fighter.gameObject);
            if (mount != null)
            {
                mount.SetActive(false);
                Object.Destroy(mount);
            }
        }
    }
}
