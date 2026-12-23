using MedievalCombat.Mounts;
using UnityEngine;

namespace MedievalCombat.Combat
{
    /// <summary>Fighting from the saddle: whose body is his own.</summary>
    public sealed partial class MeleeCombatant
    {
        /// <summary>The mount he is on, or null on foot. Set by his <see cref="Rider"/>.</summary>
        public Mount Ride { get; internal set; }

        /// <summary>Part of the fighter or of the mount under him: his weapon passes it by.</summary>
        internal bool IsOwn(Transform other) => other.IsChildOf(transform) || (Ride != null && other.IsChildOf(Ride.transform));
    }
}
