using System;
using System.Collections.Generic;
using MedievalCombat.Combat;
using MedievalCombat.Mounts;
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
            /// <summary>
            /// How far the deck goes to either side of the ladder, where that is not in its middle; 0: as far as
            /// the rail stands from it before and behind.
            /// </summary>
            public float Left, Right;
            /// <summary>People ride and walk through between its legs: only the ladder itself is in the way.</summary>
            public bool Passage;
            /// <summary>
            /// It leans on a breastwork instead of a tower's deck: <see cref="Deck"/> is the top of that, and whoever
            /// comes up climbs over it onto the walk behind, which lies this high (m). 0: no such ladder.
            /// </summary>
            public float Walk;
            /// <summary>How thick the breastwork is (m).</summary>
            public float Breastwork;
            /// <summary>One who comes to it looks at the others so far away too, and takes the one where he gets up soonest (m); 0: only at those close by.</summary>
            public float Together;

            public readonly bool OnWall => Walk > 0f;

            public readonly float ToLeft => Left > 0f ? Left : Rail;
            public readonly float ToRight => Right > 0f ? Right : Rail;
            /// <summary>The middle of the deck beside the ladder, and half its width.</summary>
            public readonly float Middle => (ToRight - ToLeft) * 0.5f;
            public readonly float Half => (ToRight + ToLeft) * 0.5f;

            /// <summary>Where the ladder is at this height: it leans on the edge of the deck.</summary>
            public readonly Vector3 On(float y) => new Vector3(0f, y, Mathf.LerpUnclamped(-Foot, -Rail - 0.08f, y / Deck));
            /// <summary>Against a wall it stands out over the top, to hold on to; elsewhere there are posts.</summary>
            public readonly float Top => OnWall ? Deck + 0.85f : Deck;
            public readonly int Rungs => Mathf.FloorToInt((Top - 0.1f) / Gap);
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
            if (plan.OnWall)
            {
                yield return new Piece(plan.On(-0.1f), plan.On(plan.Deck - 0.12f), HalfWidth * 2f + 0.08f, 0.08f, Vector3.forward);
                yield break; // the wall is there already
            }

            yield return new Piece(new Vector3(plan.Middle, under, -r), new Vector3(plan.Middle, under, r), plan.Half * 2f, floor, Vector3.up);
            yield return new Piece(new Vector3(-plan.ToLeft, y, r), new Vector3(plan.ToRight, y, r), RailHeight, thick, Vector3.forward);
            foreach (float side in new[] { -1f, 1f })
            {
                float edge = side < 0f ? -plan.ToLeft : plan.ToRight;
                yield return new Piece(new Vector3(edge, y, -r), new Vector3(edge, y, r), RailHeight, thick, Vector3.right);
                yield return new Piece(new Vector3(side * HalfMouth, y, -r), new Vector3(edge, y, -r), RailHeight, thick, Vector3.forward);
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
                if (plan.Passage)
                {
                    return new Bounds(new Vector3(0f, 1f, -(front + plan.Rail) * 0.5f), new Vector3(HalfWidth * 2f + 0.5f, 5f, front - plan.Rail + 0.4f));
                }

                return new Bounds(new Vector3(plan.Middle, 1f, (back - front) * 0.5f), new Vector3(plan.Half * 2f + 0.4f, 5f, back + front));
            }
        }

        private static readonly List<Ladder> Standing = new List<Ladder>();

        [SerializeField] private Plan plan;

        public static IReadOnlyList<Ladder> All => Standing;
        public Plan Shape => plan;
        /// <summary>The man whose turn it is to go up. NPCs settle it among themselves.</summary>
        public MeleeCombatant Next { get; set; }
        /// <summary>Which way one looks who climbs it.</summary>
        public Vector3 Facing => transform.forward;
        public Vector3 Right => transform.right;
        /// <summary>Where one stands to climb it.</summary>
        public Vector3 Foot => At(plan.On(0f) + Vector3.back * Behind);
        /// <summary>As high as his feet get on it.</summary>
        public float Highest => plan.Deck - StepOver;
        /// <summary>The middle of the deck, and how far it is from there to its corners.</summary>
        public Vector3 Deck => At(new Vector3(plan.Middle, plan.Deck, 0f));
        public float Span => new Vector2(plan.Half, plan.Rail).magnitude;
        /// <summary>The middle of the tower at its foot.</summary>
        public Vector3 Base => At(new Vector3(plan.Middle, 0f, 0f));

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

            if (plan.OnWall)
            {
                handle = Right * -side;
                radius = RungRadius;
                return At(plan.Rung(plan.Rungs - 1) + Vector3.right * (side * 0.17f));
            }

            handle = Vector3.up;
            radius = PostRadius;
            float y = Mathf.Clamp((i + 1) * Gap, plan.Deck + 0.2f, plan.Deck + PostHeight - 0.08f);
            return At(new Vector3(side * (HalfMouth + PostRadius), y, -plan.Rail));
        }

        /// <summary>Where the ball of a foot stands on rung <paramref name="i"/>, or the last there is.</summary>
        public Vector3 Stand(int i, bool right) =>
            At(plan.Rung(Mathf.Clamp(i, 0, plan.Rungs - 1)) + new Vector3(right ? 0.11f : -0.11f, RungRadius, 0f));

        // ------------------------------------------------------------------ who is on it

        /// <summary>From one man's feet to the next one's: his head stays below the feet above him (m).</summary>
        public const float Apart = 1.8f;

        private readonly List<Climber> _climbers = new List<Climber>();

        /// <summary>Those on it, in the order they took hold.</summary>
        public IReadOnlyList<Climber> Climbers => _climbers;

        internal void Bear(Climber climber) => _climbers.Add(climber);

        internal void Free(Climber climber) => _climbers.Remove(climber);

        /// <summary>Nobody on it is nearer to this height than one man is long.</summary>
        public bool HasRoomAt(float height)
        {
            foreach (Climber one in _climbers)
            {
                if (Mathf.Abs(one.Height - height) < Apart)
                {
                    return false;
                }
            }

            return true;
        }

        /// <summary>Another can take hold at its foot, and nobody is on his way down to him.</summary>
        public bool HasRoomBelow => HasRoomAt(Lowest) && !ComesDownFrom(Lowest);

        /// <summary>The next one above this height is on his way down.</summary>
        internal bool ComesDownFrom(float height)
        {
            Climber next = null;
            foreach (Climber one in _climbers)
            {
                if (one.Height > height + 0.01f && (next == null || one.Height < next.Height))
                {
                    next = one;
                }
            }

            return next != null && next.Way < 0f;
        }

        private float _ground = float.NaN;

        /// <summary>How high the ground before the ladder is above the foot of the tower.</summary>
        internal float Ground
        {
            get
            {
                if (float.IsNaN(_ground) && MountGround.Below(Foot, out Vector3 ground, 1f, 3f))
                {
                    _ground = HeightOf(ground);
                }

                return float.IsNaN(_ground) ? 0f : _ground;
            }
        }

        /// <summary>How high the feet are of one who takes hold of it from the ground.</summary>
        internal float Lowest => Ground + Climber.Lowest + 0.05f;

        /// <summary>How far a climber gets who goes from this height to that: the others keep him off (feet to feet).</summary>
        internal float Between(Climber climber, float from, float to)
        {
            foreach (Climber other in _climbers)
            {
                if (other == climber)
                {
                    continue;
                }

                if (to > from && other.Height >= from)
                {
                    to = Mathf.Min(to, Mathf.Max(from, other.Height - Apart));
                }
                else if (to < from && other.Height <= from)
                {
                    to = Mathf.Max(to, Mathf.Min(from, other.Height + Apart));
                }
            }

            return to;
        }

        /// <summary>The highest on it whom this one would keep down; null: nobody of the kind comes up.</summary>
        public Climber EnemyOf(MeleeCombatant man)
        {
            Climber highest = null;
            foreach (Climber one in _climbers)
            {
                if ((highest == null || one.Height > highest.Height) && Sides.AreEnemies(man, one.Fighter))
                {
                    highest = one;
                }
            }

            return highest;
        }

        // ------------------------------------------------------------------ whose post it is

        private readonly List<MeleeCombatant> _keepers = new List<MeleeCombatant>();

        /// <summary>A wide deck has room for three archers beside each other, a tower for one.</summary>
        private bool IsWide => plan.Half > plan.Rail + 0.5f;

        /// <summary>The archers whose post its deck is, or who are on their way there. NPCs settle it among themselves.</summary>
        public IReadOnlyList<MeleeCombatant> Keepers => _keepers;

        public bool HasPost
        {
            get
            {
                _keepers.RemoveAll(k => k == null || k.IsDead);
                return !plan.OnWall && _keepers.Count < (IsWide ? 3 : 1);
            }
        }

        /// <param name="ordered">He is told to stand there, room for him or not.</param>
        public bool TakePost(MeleeCombatant archer, bool ordered = false)
        {
            if (_keepers.Contains(archer))
            {
                return true;
            }

            if (!HasPost && !ordered)
            {
                return false;
            }

            _keepers.Add(archer);
            return true;
        }

        public void LeavePost(MeleeCombatant archer) => _keepers.Remove(archer);

        // ------------------------------------------------------------------ the deck

        /// <summary>This is on the deck, or just above it. A wall is no deck: up there one walks as on any ground.</summary>
        public bool Holds(Vector3 at)
        {
            Vector3 p = transform.InverseTransformPoint(at);
            return !plan.OnWall && p.y > plan.Deck - 0.3f && p.y < plan.Deck + 2f && p.x > -plan.ToLeft && p.x < plan.ToRight && Mathf.Abs(p.z) < plan.Rail;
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
        /// <param name="keeper">One of several whose post it is: they stand beside each other.</param>
        public Vector3 AtTheRail(Vector3 wanted, MeleeCombatant keeper = null)
        {
            Vector3 p = transform.InverseTransformPoint(wanted);
            float wide = plan.Half - 0.43f, deep = plan.Rail - 0.43f;
            // Out to the rail in that direction.
            var on = new Vector2((p.x - plan.Middle) / wide, p.z / deep);
            on /= Mathf.Max(0.01f, Mathf.Abs(on.x), Mathf.Abs(on.y));
            int place = keeper != null && (IsWide || _keepers.Count > 1) ? _keepers.IndexOf(keeper) : -1;
            if (place >= 0)
            {
                float aside = IsWide ? place == 0 ? 0f : place == 1 ? 0.55f : -0.55f : place == 0 ? 0.6f : -0.6f;
                on = new Vector2(aside, on.y < 0f ? -1f : 1f);
            }

            on = Vector2.ClampMagnitude(on, 1.18f);
            float x = plan.Middle + on.x * wide, z = on.y * deep, beside = HalfMouth + 0.4f;
            if (z < 0f && Mathf.Abs(x) < beside)
            {
                bool left = x < 0f ? plan.ToLeft - 0.43f >= beside : plan.ToRight - 0.43f < beside;
                x = left ? -beside : beside;
            }

            return At(new Vector3(x, plan.Deck, z));
        }

        /// <summary>Where one stands inside the gap to keep others from coming up.</summary>
        public Vector3 Mouth => At(plan.OnWall ? new Vector3(0f, plan.Walk, plan.Breastwork + LandsBehind) : new Vector3(0f, plan.Deck, -plan.Rail + 0.62f));

        /// <summary>Sheltered from whoever is on the deck: under it. A few have room beside each other.</summary>
        public Vector3 Shelter(int place)
        {
            float near = plan.Passage ? 1.3f : plan.Rail - 1.05f;
            Vector3 at = Vector3.right * plan.Middle + (place % 5) switch
            {
                0 => new Vector3(0f, 0f, 0.1f),
                1 => new Vector3(near, 0f, near),
                2 => new Vector3(-near, 0f, near),
                3 => new Vector3(-near, 0f, -near),
                _ => new Vector3(near, 0f, -near),
            };
            return At(at);
        }

        /// <summary>He comes down so far behind the breastwork (m).</summary>
        private const float LandsBehind = 0.42f;
        private static readonly float[] LandsAt = { 0f, 0.65f, -0.65f };

        /// <summary>A free place inside the gap to step onto from the ladder; false while others stand in the way.</summary>
        public bool TryFindLanding(MeleeCombatant climber, out Vector3 place)
        {
            float inside = -plan.Rail + 0.75f;
            foreach (float x in LandsAt)
            {
                if (!plan.OnWall && (x > plan.ToRight - 0.3f || x < 0.3f - plan.ToLeft))
                {
                    continue; // the rail
                }

                // Over a breastwork he gets only straight ahead between the merlons, and may go on from there.
                place = plan.OnWall
                    ? At(new Vector3(x * 0.6f, plan.Walk + 0.03f, plan.Breastwork + LandsBehind + Mathf.Abs(x) * 1.1f))
                    : At(new Vector3(x, plan.Deck + 0.03f, inside + Mathf.Abs(x) * 0.3f));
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

        // ------------------------------------------------------------------ who waits at its foot

        /// <summary>At a ladder against a wall so many at once are on it or on their way to it.</summary>
        private const int MostWaiting = 5;
        /// <summary>Whoever does not say again that he means to climb it gives up his turn after this long (s).</summary>
        private const float KeepsHisTurn = 1.5f;

        private readonly List<(MeleeCombatant man, float until)> _waiting = new List<(MeleeCombatant, float)>();

        /// <summary>How many mean to go up this one now, without him.</summary>
        public int WaitingBut(MeleeCombatant man)
        {
            int n = 0;
            for (int i = _waiting.Count - 1; i >= 0; i--)
            {
                (MeleeCombatant one, float until) = _waiting[i];
                if (one == null || one.IsDead || Time.time > until)
                {
                    _waiting.RemoveAt(i);
                }
                else
                {
                    n += one != man ? 1 : 0;
                }
            }

            return n;
        }

        /// <summary>He may join those who mean to go up this one.</summary>
        public bool HasTurnFor(MeleeCombatant man) => WaitingBut(man) < MostWaiting;

        /// <summary>He means to go up this one, and says so again and again until he is up.</summary>
        /// <returns>False: too many do already.</returns>
        public bool WaitsFor(MeleeCombatant man)
        {
            if (!HasTurnFor(man))
            {
                return false;
            }

            float until = Time.time + KeepsHisTurn;
            for (int i = 0; i < _waiting.Count; i++)
            {
                if (_waiting[i].man == man)
                {
                    _waiting[i] = (man, until);
                    return true;
                }
            }

            _waiting.Add((man, until));
            return true;
        }

        // ------------------------------------------------------------------ within reach

        /// <summary>From here one can take hold of it: before its foot, or on the deck by the gap.</summary>
        public bool InReach(Vector3 at) => InReachBelow(at) || (Holds(at) && Flat(at - Mouth).sqrMagnitude < 1.1f * 1.1f);

        public bool InReachBelow(Vector3 at) => Mathf.Abs(at.y - Foot.y) < 1f && Flat(at - Foot).sqrMagnitude < 1.2f * 1.2f;

        private static Vector3 Flat(Vector3 v) => new Vector3(v.x, 0f, v.z);
    }
}
