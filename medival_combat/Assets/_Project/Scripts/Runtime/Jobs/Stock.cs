using MedievalCombat.Combat;
using MedievalCombat.Lobby;
using MedievalCombat.Mounts;
using UnityEngine;

namespace MedievalCombat.Jobs
{
    /// <summary>
    /// What jobs, shops and those who give jobs are made of. Found by its name, so that no scene has to know it.
    /// </summary>
    [CreateAssetMenu(menuName = "Medieval Combat/Sellsword Stock", fileName = AssetName)]
    public sealed class Stock : ScriptableObject
    {
        private const string AssetName = "Sellsword";

        [SerializeField] private GameObject fighterPrefab;
        [SerializeField] private SoldierRoster soldiers;
        [SerializeField] private WeaponCatalog weapons;
        [SerializeField] private MountRoster mounts;
        [SerializeField] private PropMaterials materials;

        private static Stock _found;

        public static Stock Found => _found != null ? _found : _found = Resources.Load<Stock>(AssetName);

        /// <summary>A man with a <see cref="AI.DuelistBrain"/>.</summary>
        public GameObject FighterPrefab => fighterPrefab;
        public SoldierRoster Soldiers => soldiers;
        public WeaponCatalog Weapons => weapons;
        public MountRoster Mounts => mounts;
        public PropMaterials Materials => materials;

        /// <summary>The body and the arms of this one, for a guard. False if he or what he carries is not there.</summary>
        public static bool TryDress(Foe man, out GameObject look, out WeaponDefinition weapon, out ShieldDefinition shield)
        {
            (look, weapon, shield) = (null, null, null);
            Stock stock = Found;
            if (stock == null || stock.soldiers == null || stock.weapons == null)
            {
                return false;
            }

            int body = stock.soldiers.Find(man.Look), arm = stock.weapons.Find(man.Weapon);
            if (body < 0 || arm < 0)
            {
                return false;
            }

            (look, weapon, shield) = (stock.soldiers.Prefabs[body], stock.weapons.Get(arm), stock.weapons.Shield(stock.weapons.FindShield(man.Shield)));
            return true;
        }
    }
}
