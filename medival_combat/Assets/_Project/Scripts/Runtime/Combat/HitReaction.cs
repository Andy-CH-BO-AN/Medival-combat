using UnityEngine;

namespace MedievalCombat.Combat
{
    /// <summary>How hard a blow rocks the one it lands on, from lightest to heaviest.</summary>
    public enum HitReactionTier
    {
        /// <summary>A twitch: no loss of footing. A windup or block is still interrupted.</summary>
        Flinch,
        /// <summary>Knocked a step back in the direction of the blow and briefly helpless.</summary>
        Stagger,
        /// <summary>Thrown to the ground (ragdoll), then gets back up.</summary>
        Knockdown,
        /// <summary>Killed: falls limp the way the blow pushed.</summary>
        Death,
    }

    /// <summary>
    /// The way a stagger pushes, relative to the victim's own facing: Back means pushed backwards.
    /// Eight sectors, clockwise from Forward.
    /// </summary>
    public enum StaggerDirection
    {
        Forward,
        ForwardRight,
        Right,
        BackRight,
        Back,
        BackLeft,
        Left,
        ForwardLeft,
    }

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

    /// <summary>Pure rules: which tier a blow earns and which way it pushes.</summary>
    public static class HitReactionRules
    {
        /// <param name="damage">Damage after zone and speed scaling.</param>
        /// <param name="lethal">The blow killed (head hit or no health left).</param>
        /// <param name="alreadyStaggered">Still reeling from an earlier stagger: a second one
        /// knocks the victim off its feet.</param>
        /// <param name="flinchBelow">Blows weaker than this only flinch.</param>
        /// <param name="knockdownAt">Blows at least this strong knock down outright.</param>
        public static HitReactionTier Classify(float damage, bool lethal, bool alreadyStaggered, float flinchBelow,
            float knockdownAt)
        {
            if (lethal)
            {
                return HitReactionTier.Death;
            }

            if (damage < flinchBelow)
            {
                return HitReactionTier.Flinch;
            }

            if (damage >= knockdownAt || alreadyStaggered)
            {
                return HitReactionTier.Knockdown;
            }

            return HitReactionTier.Stagger;
        }

        /// <summary>
        /// Horizontal direction a blow pushes its victim: mostly the way the blade travelled, with
        /// some of "away from the attacker" mixed in so a cut never pulls the victim closer.
        /// </summary>
        public static Vector3 PushDirection(Vector3 bladeTravel, Vector3 attackerPosition, Vector3 victimPosition,
            Vector3 victimForward)
        {
            Vector3 travel = Flat(bladeTravel);
            Vector3 away = Flat(victimPosition - attackerPosition);
            if (away.sqrMagnitude < 1e-6f)
            {
                away = -Flat(victimForward);
            }

            Vector3 push = travel.normalized * 0.6f + away.normalized * 0.6f;
            if (push.sqrMagnitude < 1e-4f)
            {
                push = away.sqrMagnitude > 1e-6f ? away : -Flat(victimForward);
            }

            return push.sqrMagnitude > 1e-6f ? push.normalized : Vector3.back;
        }

        /// <summary>The eight-way sector of a world push, seen from the victim.</summary>
        public static StaggerDirection ToStagger(Vector3 worldPush, Quaternion victimRotation)
        {
            Vector3 local = Quaternion.Inverse(victimRotation) * worldPush;
            float angle = Mathf.Atan2(local.x, local.z) * Mathf.Rad2Deg; // 0 = forward, 90 = right
            int sector = Mathf.RoundToInt(Mathf.Repeat(angle, 360f) / 45f) % 8;
            return (StaggerDirection)sector;
        }

        /// <summary>Unit vector of a stagger sector in the victim's local space (y = 0).</summary>
        public static Vector3 ToLocalVector(this StaggerDirection direction)
        {
            float radians = (int)direction * 45f * Mathf.Deg2Rad;
            return new Vector3(Mathf.Sin(radians), 0f, Mathf.Cos(radians));
        }

        private static Vector3 Flat(Vector3 v) => new Vector3(v.x, 0f, v.z);
    }
}
