using MedievalCombat.Combat;
using UnityEngine;

namespace MedievalCombat.Arena
{
    /// <summary>
    /// What a citizen of the Roman city needs to be a fighter: the soldiers whose skeletons they were recorded with
    /// (scripts/gen-street-folk.py), and what they have at their sides. Found by its name, so that no scene has to
    /// know it.
    /// </summary>
    [CreateAssetMenu(menuName = "Medieval Combat/Roman Citizens", fileName = AssetName)]
    public sealed class RomanCitizens : ScriptableObject
    {
        private const string AssetName = "RomanCitizens";

        [SerializeField] private GameObject man;
        [SerializeField] private GameObject statesman;
        [SerializeField] private GameObject woman;
        [SerializeField] private GameObject guard;
        [Tooltip("In the scabbard of every man and every gladiator.")]
        [SerializeField] private WeaponDefinition sword;
        [SerializeField] private WeaponDefinition spear;
        [SerializeField] private WeaponDefinition fists;

        private static RomanCitizens _found;

        public static RomanCitizens Found => _found != null ? _found : _found = Resources.Load<RomanCitizens>(AssetName);

        public WeaponDefinition Sword => sword;
        public WeaponDefinition Spear => spear;

        public GameObject SkeletonOf(RomanStreetFolk.Look look) => look switch
        {
            RomanStreetFolk.Look.Statesman => statesman,
            RomanStreetFolk.Look.Woman => woman,
            RomanStreetFolk.Look.Guard => guard,
            RomanStreetFolk.Look.Horse => null,
            _ => man,
        };

        /// <summary>Men have swords, guards their spears, the others their fists.</summary>
        public WeaponDefinition WeaponOf(RomanStreetFolk.Look look) => look switch
        {
            RomanStreetFolk.Look.Man or RomanStreetFolk.Look.Fighter => sword,
            RomanStreetFolk.Look.Guard => spear,
            _ => fists,
        };
    }
}
