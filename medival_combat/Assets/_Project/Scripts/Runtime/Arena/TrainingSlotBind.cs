using UnityEngine;

namespace MedievalCombat.Arena
{
    /// <summary>
    /// What the training-ground builder stored on a rack place, so play can hang a
    /// <see cref="Lobby.WeaponSlot"/> or <see cref="Lobby.ShieldSlot"/> on it.
    /// </summary>
    public sealed class TrainingSlotBind : MonoBehaviour
    {
        public bool shield;
        public int[] grips = { 0 };
        public int shieldNumber;
        public GameObject model;
        public Vector3 point;
    }
}
