using System;
using System.Collections.Generic;
using MedievalCombat.Combat;
using UnityEngine;

namespace MedievalCombat.Climbing
{
    /// <summary>
    /// A ladder up to a railed deck, with a gap in the rail where it comes up. A tower only says how it is
    /// built (<see cref="Plan"/>); climbing it, standing on it and shooting from it is the same everywhere.
    /// Its own space: the middle of the tower at the foot, and whoever climbs faces +Z.
    /// </summary>
    public sealed class Ladder : MonoBehaviour
    {
        /// <summary>From rung to rung, and the lowest above the foot (m).</summary>
        public const float Gap = 0.3f;
        /// <summary>Half the way between the poles, and half the gap in the rail (m).</summary>
        public const float HalfWidth = 0.27f, HalfMouth = 0.46f;
        /// <summary>The posts beside the gap stand this high above the deck, to hold on to; the rail comes to the waist (m).</summary>
        public const float PostHeight = 1.4f, RailHeight = 0.95f;
        /// <summary>How thick a rung and a post are to the hand (radius, m).</summary>
        public const float RungRadius = 0.024f, PostRadius = 0.045f;
        /// <summary>His feet get this near the deck before he steps over onto it (m).</summary>
        private const float StepOver = 0.35f;
        /// <summary>He hangs this far behind the ladder, seen at the height of his waist (m).</summary>
        private const float Behind = 0.47f, Waist = 0.9f;

        /// <summary>How a tower is built.</summary>
        [Serializable]
        public struct Plan
        {
            /// <summary>How high its deck is, and how far from its middle the rail stands.</summary>
            public float Deck, Rail;
            /// <summary>How far before the middle the ladder stands at its foot.</summary>
            public float Foot;

            /// <summary>Where the ladder is at this height: it leans on the edge of the deck.</summary>
            public readonly Vector3 On(float y) => new Vector3(0f, y, Mathf.LerpUnclamped(-Foot, -Rail - 0.08f, y / Deck));
            public readonly int Rungs => Mathf.FloorToInt((Deck - 0.1f) / Gap);
            public readonly Vector3 Rung(int i) => On((i + 1) * Gap);
        }

        /// <summary>A straight piece of something solid: from A to B, this wide, and this thick the way it faces.</summary>
        public readonly struct Piece
        {
            public readonly Vector3 A, B, Face;
            public readonly float Width, Depth;

            public Piece(Vector3 a, Vector3 b, float width, float depth, Vector3 face) => (A, B, Width, Depth, Face) = (a, b, width, depth, face);
            public Vector3 Middle => (A + B) * 0.5f;
            public Vector3 Size => new Vector3(Width, Vector3.Distance(A, B), Depth);
            public Quaternion Turned => Quaternion.LookRotation(Face, B - A);
        }

        /// <summary>
        /// What there is to stand on, to lean on and to bump into, apart from the tower's own posts and
        /// roof: the deck, the rail round it with its gap, and the ladder.
        /// </summary>
        public static IEnumerable<Piece> Solids(Plan plan)
        {
            const float thick = 0.1f, floor = 0.18f;
            float r = plan.Rail, y = plan.Deck + RailHeight * 0.5f, under = plan.Deck + 0.02f - floor * 0.5f;
            yield return new Piece(new Vector3(0f, under, -r), new Vector3(0f, under, r), r * 2f, floor, Vector3.up);
            yield return new Piece(new Vector3(-r, y, r), new Vector3(r, y, r), RailHeight, thick, Vector3.forward);
            foreach (float side in new[] { -1f, 1f })
            {
                yield return new Piece(new Vector3(side * r, y, -r), new Vector3(side * r, y, r), RailHeight, thick, Vector3.right);
                yield return new Piece(new Vector3(side * HalfMouth, y, -r), new Vector3(side * r, y, -r), RailHeight, thick, Vector3.forward);
            }

            // All the way up: whoever falls slides down along it, with no upper end to land on.
            yield return new Piece(plan.On(-0.3f), plan.On(plan.Deck - 0.12f), HalfWidth * 2f + 0.08f, 0.08f, Vector3.forward);
        }

        /// <summary>The ground it takes up, with the ladder: nobody rides there. Middle and size in its own space.</summary>
        public Bounds Footprint
        {
            get
            {
                float back = plan.Rail + 0.2f, front = plan.Foot + 0.3f;
                return new Bounds(new Vector3(0f, 1f, (back - front) * 0.5f), new Vector3(plan.Rail * 2f + 0.4f, 5f, back + front));
            }
        }

        private static readonly List<Ladder> Standing = new List<Ladder>();

        [SerializeField] private Plan plan;

        public static IReadOnlyList<Ladder> All => Standing;
        public Plan Shape => plan;
        /// <summary>Who is on it: one at a time.</summary>
        public Climber User { get; internal set; }
        /// <summary>The archer whose post its deck is, and the man whose turn it is to go up. NPCs settle it among themselves.</summary>
        public MeleeCombatant Keeper { get; set; }
        public MeleeCombatant Next { get; set; }
        /// <summary>Which way one looks who climbs it.</summary>
        public Vector3 Facing => transform.forward;
        public Vector3 Right => transform.right;
        /// <summary>Where one stands to climb it.</summary>
        public Vector3 Foot => At(plan.On(0f) + Vector3.back * Behind);
        /// <summary>As high as his feet get on it.</summary>
        public float Highest => plan.Deck - StepOver;
        /// <summary>The middle of the deck.</summary>
        public Vector3 Deck => At(new Vector3(0f, plan.Deck, 0f));

        public static Ladder Raise(Transform parent, Vector3 at, Quaternion facing, Plan plan)
        {
            var ladder = new GameObject("Ladder") { hideFlags = HideFlags.DontSave }.AddComponent<Ladder>();
            ladder.transform.SetParent(parent, false);
            ladder.transform.SetPositionAndRotation(at, facing);
            ladder.plan = plan;
            return ladder;
        }

        private void OnEnable() => Standing.Add(this);

        private void OnDisable() => Standing.Remove(this);

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetOnDomainLoad() => Standing.Clear();

        private Vector3 At(Vector3 local) => transform.TransformPoint(local);

        /// <summary>His feet, hanging on it this high.</summary>
        public Vector3 Hanging(float height) => At(new Vector3(0f, height, plan.On(height + Waist).z - Behind));

        /// <summary>How high above the foot of the tower this is.</summary>
        public float HeightOf(Vector3 at) => transform.InverseTransformPoint(at).y;

        /// <summary>Which rung is at this height (its number, counted on between and beyond them).</summary>
        public static float RungAt(float height) => height / Gap - 1f;

        /// <summary>
        /// What a hand takes hold of at rung <paramref name="i"/>: the rung, and above the last one the
        /// post beside the gap. <paramref name="handle"/>: along what it holds, towards its thumb.
        /// </summary>
        public Vector3 Hold(int i, bool right, out Vector3 handle, out float radius)
        {
            float side = right ? 1f : -1f;
            if (i < plan.Rungs)
            {
                handle = Right * -side;
                radius = RungRadius;
                return At(plan.Rung(Mathf.Max(i, 0)) + Vector3.right * (side * 0.17f));
            }

            handle = Vector3.up;
            radius = PostRadius;
            float y = Mathf.Clamp((i + 1) * Gap, plan.Deck + 0.2f, plan.Deck + PostHeight - 0.08f);
            return At(new Vector3(side * (HalfMouth + PostRadius), y, -plan.Rail));
        }

        /// <summary>Where the ball of a foot stands on rung <paramref name="i"/>, or the last there is.</summary>
        public Vector3 Stand(int i, bool right) =>
            At(plan.Rung(Mathf.Clamp(i, 0, plan.Rungs - 1)) + new Vector3(right ? 0.11f : -0.11f, RungRadius, 0f));

        // ------------------------------------------------------------------ the deck

        /// <summary>This is on the deck, or just above it.</summary>
        public bool Holds(Vector3 at)
        {
            Vector3 p = transform.InverseTransformPoint(at);
            return p.y > plan.Deck - 0.3f && p.y < plan.Deck + 2f && Mathf.Abs(p.x) < plan.Rail && Mathf.Abs(p.z) < plan.Rail;
        }

        /// <summary>The ladder whose deck this is on; null: on none.</summary>
        public static Ladder Under(Vector3 at)
        {
            foreach (Ladder ladder in Standing)
            {
                if (ladder.Holds(at))
                {
                    return ladder;
                }
            }

            return null;
        }

        /// <summary>The ladder he is on, or whose deck he stands on; null: he is on neither.</summary>
        public static Ladder Of(MeleeCombatant man) => man.OnLadder != null ? man.OnLadder : Under(man.transform.position);

        /// <summary>The nearest place on the deck where one can stand at the rail, clear of the corner posts and the gap.</summary>
        public Vector3 AtTheRail(Vector3 wanted)
        {
            Vector3 p = transform.InverseTransformPoint(wanted);
            float most = plan.Rail - 0.43f;
            // Out to the rail in that direction.
            p *= most / Mathf.Max(0.01f, Mathf.Abs(p.x), Mathf.Abs(p.z));
            p.y = 0f;
            p = Vector3.ClampMagnitude(p, most * 1.18f);
            if (p.z < 0f && Mathf.Abs(p.x) < HalfMouth + 0.4f)
            {
                p.x = p.x < 0f ? -HalfMouth - 0.4f : HalfMouth + 0.4f;
            }

            p.y = plan.Deck;
            return At(p);
        }

        /// <summary>Where one stands inside the gap to keep others from coming up.</summary>
        public Vector3 Mouth => At(new Vector3(0f, plan.Deck, -plan.Rail + 0.62f));

        /// <summary>Sheltered from whoever is on the deck: under it. A few have room beside each other.</summary>
        public Vector3 Shelter(int place)
        {
            float near = plan.Rail - 1.05f;
            Vector3 at = (place % 5) switch
            {
                0 => new Vector3(0f, 0f, 0.1f),
                1 => new Vector3(near, 0f, near),
                2 => new Vector3(-near, 0f, near),
                3 => new Vector3(-near, 0f, -near),
                _ => new Vector3(near, 0f, -near),
            };
            return At(at);
        }

        /// <summary>A free place inside the gap to step onto from the ladder; false while others stand in the way.</summary>
        public bool TryFindLanding(MeleeCombatant climber, out Vector3 place)
        {
            float inside = -plan.Rail + 0.75f;
            foreach (float x in new[] { 0f, 0.65f, -0.65f })
            {
                place = At(new Vector3(x, plan.Deck + 0.03f, inside + Mathf.Abs(x) * 0.3f));
                bool free = true;
                foreach (MeleeCombatant one in MeleeCombatant.All)
                {
                    free &= one == climber || one.IsDead || Mathf.Abs(one.transform.position.y - place.y) > 1f
                        || Flat(one.transform.position - place).sqrMagnitude > 0.6f * 0.6f;
                }

                if (free)
                {
                    return true;
                }
            }

            place = default;
            return false;
        }

        /// <summary>One who walks this way (world) on the deck keeps off the gap: what is left of his step.</summary>
        public Vector3 KeepOffTheGap(Vector3 at, Vector3 step)
        {
            Vector3 p = transform.InverseTransformPoint(at), way = transform.InverseTransformDirection(step);
            if (way.z < 0f && Mathf.Abs(p.x) < HalfMouth + 0.15f && p.z < -plan.Rail + 0.6f)
            {
                way.z = 0f;
            }

            return transform.TransformDirection(way);
        }

        // ------------------------------------------------------------------ within reach

        /// <summary>From here one can take hold of it: before its foot, or on the deck by the gap.</summary>
        public bool InReach(Vector3 at) => InReachBelow(at) || (Holds(at) && Flat(at - Mouth).sqrMagnitude < 1.1f * 1.1f);

        public bool InReachBelow(Vector3 at) => Mathf.Abs(at.y - Foot.y) < 1f && Flat(at - Foot).sqrMagnitude < 1.2f * 1.2f;

        private static Vector3 Flat(Vector3 v) => new Vector3(v.x, 0f, v.z);
    }
}
