using UnityEngine;

namespace MedievalCombat.Arena
{
    /// <summary>
    /// Marks a collider that only holds fighters and mounts inside the field. Blades and arrows
    /// pass it, so nothing sparks or sticks in mid-air.
    /// </summary>
    public sealed class InvisibleWall : MonoBehaviour
    {
    }
}
