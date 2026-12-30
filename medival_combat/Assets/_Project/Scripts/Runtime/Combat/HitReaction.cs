using UnityEngine;

namespace MedievalCombat.Combat
{
    /// <summary>One reaction to one blow, as raised by <see cref="HitReactions"/>.</summary>
    public readonly struct HitReaction
    {
        public readonly HitReactions Target;
        public readonly HitReactionTier Tier;
        public readonly StaggerDirection Direction;
        /// <summary>Horizontal unit vector (world) the body is pushed along.</summary>
        public readonly Vector3 Push;
        public readonly HitInfo Hit;

        public HitReaction(HitReactions target, HitReactionTier tier, StaggerDirection direction, Vector3 push, in HitInfo hit)
        {
            Target = target;
            Tier = tier;
            Direction = direction;
            Push = push;
            Hit = hit;
        }
    }
}
