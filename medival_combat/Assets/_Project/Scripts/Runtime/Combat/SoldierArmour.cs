using UnityEngine;

namespace MedievalCombat.Combat
{
    /// <summary>
    /// On a soldier's prefab: what the model is seen to wear. <see cref="SoldierBody"/> puts it on
    /// the hit zones of whoever wears that soldier.
    /// </summary>
    public sealed class SoldierArmour : MonoBehaviour
    {
        [SerializeField] private ArmourSet worn;

        public ArmourSet Worn
        {
            get => worn;
            set => worn = value;
        }
    }
}
