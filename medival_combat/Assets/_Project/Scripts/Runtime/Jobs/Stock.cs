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
    }
}
