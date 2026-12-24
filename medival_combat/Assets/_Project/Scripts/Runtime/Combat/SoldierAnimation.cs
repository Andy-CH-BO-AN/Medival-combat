using UnityEngine;

namespace MedievalCombat.Combat
{
    /// <summary>
    /// The soldiers' animator contract (the controller is built in the editor from KayKit
    /// Character Animations, CC0) and which clip shows which attack.
    /// <para>
    /// An attack clip's time is not its own: the fighter's windup, release and recovery
    /// (<see cref="MeleeCombatant.AttackProgress"/>, 0..3) are mapped onto the clip's windup,
    /// strike and recovery, measured from the clip (where the weapon hand starts and stops its
    /// fast travel). So the body strikes exactly when the blade does, however fast the weapon.
    /// </para>
    /// </summary>
    public static class SoldierAnimation
    {
        public const string MoveX = "MoveX";
        public const string MoveZ = "MoveZ";
        /// <summary>How fast the steps are played.</summary>
        public const string Stride = "Stride";
        public const string AttackTime = "AttackTime";
        public const string KickTime = "KickTime";
        public const string Mirror = "Mirror";

        public const string BaseLayerName = "Base";
        public const string UpperLayerName = "UpperBody";
        public const string KickLayerName = "Kick";
        public const int UpperLayer = 1;
        public const int KickLayer = 2;
        public const string WholeBodyLayerName = "WholeBody";
        /// <summary>The whole-body swing with its legs too, for a fighter standing still.</summary>
        public const int WholeBodyLayer = 3;

        public const string EmptyState = "Empty";
        public const string BlockState = "Block";
        public const string KickState = "Kick";

        public static readonly int MoveXId = Animator.StringToHash(MoveX);
        public static readonly int MoveZId = Animator.StringToHash(MoveZ);
        public static readonly int StrideId = Animator.StringToHash(Stride);
        public static readonly int AttackTimeId = Animator.StringToHash(AttackTime);
        public static readonly int KickTimeId = Animator.StringToHash(KickTime);
        public static readonly int MirrorId = Animator.StringToHash(Mirror);
        public static readonly int EmptyStateId = Animator.StringToHash(EmptyState);
        public static readonly int BlockStateId = Animator.StringToHash(BlockState);
        public static readonly int KickStateId = Animator.StringToHash(KickState);

        /// <summary>How fast the feet of the running clip travel (m/s, measured where they touch the ground).</summary>
        private const float RunningFeet = 5.05f;

        /// <summary>Whoever runs faster than the clip takes quicker steps, or his feet would slide.</summary>
        public static float StrideFor(float forwardSpeed) => Mathf.Max(1f, forwardSpeed / RunningFeet);

        /// <summary>
        /// One attack clip: the state that plays it and where (normalised) its windup ends and its
        /// strike ends.
        /// </summary>
        public readonly struct Move
        {
            public readonly string State;
            public readonly string Clip;
            /// <summary>Where the attack takes the clip up (normalised): past a wait at its start.</summary>
            public readonly float Start;
            public readonly float WindupEnd;
            public readonly float StrikeEnd;
            public readonly float Length;
            public readonly int StateId;

            /// <param name="length">The clip's length (seconds).</param>
            /// <param name="windupSeconds">Where its windup ends (seconds).</param>
            /// <param name="strikeSeconds">Where its strike ends (seconds).</param>
            /// <param name="startSeconds">Where the attack takes it up (seconds).</param>
            public Move(string state, string clip, float length, float windupSeconds, float strikeSeconds, float startSeconds = 0f)
            {
                Start = startSeconds / length;
                State = state;
                Clip = clip;
                Length = length;
                WindupEnd = windupSeconds / length;
                StrikeEnd = strikeSeconds / length;
                StateId = Animator.StringToHash(state);
            }
        }

        // Key times measured from the clips (seconds / length): where the weapon hand starts its
        // fast travel and where it stops.
        public static readonly Move Chop1H = new Move("Chop1H", "Melee_1H_Attack_Chop", 1.07f, 0.50f, 0.57f);
        public static readonly Move SliceDiagonal1H = new Move("SliceDiagonal1H", "Melee_1H_Attack_Slice_Diagonal", 1.00f, 0.33f, 0.47f);
        public static readonly Move SliceHorizontal1H = new Move("SliceHorizontal1H", "Melee_1H_Attack_Slice_Horizontal", 1.37f, 0.15f, 0.22f);
        public static readonly Move Stab1H = new Move("Stab1H", "Melee_1H_Attack_Stab", 1.60f, 0.21f, 0.27f);
        public static readonly Move Chop2H = new Move("Chop2H", "Melee_2H_Attack_Chop", 1.63f, 0.38f, 0.53f);
        public static readonly Move Slice2H = new Move("Slice2H", "Melee_2H_Attack_Slice", 1.10f, 0.33f, 0.39f);
        public static readonly Move Stab2H = new Move("Stab2H", "Melee_2H_Attack_Stab", 1.60f, 0.21f, 0.27f);
        /// <summary>
        /// The owner's Meshy unarmed punch (from SagaBurst's Punch_Combo_1): left jab natively from
        /// boxing guard (fast travel 0.233–0.467 s), mirrored for the right punch.
        /// </summary>
        public static readonly Move Punch = new Move("Punch", "Melee_Unarmed_Punch", 0.80f, 0.233f, 0.467f);
        public static readonly Move Bash = new Move("Bash", "Melee_Block_Attack", 1.07f, 0.28f, 0.43f);
        public static readonly Move Kick = new Move(KickState, "Melee_Unarmed_Attack_Kick", 0.93f, 0.25f, 0.46f);

        /// <summary>
        /// The owner's Meshy two-handed axe attack (from SagaBurst): the axe raised overhead and
        /// brought down from the upper right to the lower left with the whole body, down into a
        /// lunge. The head's fast travel is 1.03–1.12 s.
        /// </summary>
        public static readonly Move AxeChop2H = new Move("AxeChop2H", "Melee_2H_Axe_Attack", 2.83f, 1.00f, 1.14f, 0.30f);

        /// <summary>Drawing a bow; its last pose, at full draw, is held until the arrow is loosed.</summary>
        public static readonly Move BowDraw = new Move("BowDraw", "Ranged_Bow_Draw", 1.333f, 1.32f, 1.32f);

        public static readonly Move[] Moves =
        {
            Chop1H, SliceDiagonal1H, SliceHorizontal1H, Stab1H, Chop2H, Slice2H, Stab2H, Punch, Bash, AxeChop2H, BowDraw,
        };

        /// <summary>
        /// How the whole-body chop's plane is turned (in the fighter's frame, about its shoulders) to
        /// cut in a direction: rolled about the way it faces, and for the overhead chop also yawed,
        /// so that the axe comes down on whoever stands straight ahead instead of past their side.
        /// The clip itself cuts down to the left; the rightward cuts are its mirror image, turned
        /// the other way.
        /// </summary>
        public static Quaternion ChopPlaneTurn(SwingDirection direction) => direction switch
        {
            SwingDirection.Down => Quaternion.Euler(0f, 16f, 0f) * Quaternion.Euler(0f, 0f, 28f),
            SwingDirection.Left => Quaternion.Euler(0f, 0f, -42f),
            SwingDirection.Right => Quaternion.Euler(0f, 0f, 42f),
            _ => Quaternion.identity,
        };

        /// <summary>
        /// A clip, mirrored (the other side) and/or played backwards (a rising cut from a falling one).
        /// </summary>
        public readonly struct Pick
        {
            /// <summary>The most a clip's follow-through is sped up to fit the recovery.</summary>
            public const float MaxRecoverySpeed = 1.25f;

            public readonly Move Move;
            public readonly bool Mirrored;
            public readonly bool Reversed;

            public Pick(Move move, bool mirrored = false, bool reversed = false)
            {
                Move = move;
                Mirrored = mirrored;
                Reversed = reversed;
            }

            /// <summary>The clip's normalised time for an attack's progress (0..1 windup, 1..2 release, 2..3 recovery).</summary>
            /// <param name="recoverySeconds">
            /// How long the recovery lasts. The clip's follow-through then plays at no more than
            /// <see cref="MaxRecoverySpeed"/> times its own speed, and the rest of it is left to
            /// the fade back to the guard: squeezing a long follow-through into a short recovery
            /// whips the arms (the free one most) through it in a few frames.
            /// </param>
            public float Time(float progress, float recoverySeconds = float.PositiveInfinity)
            {
                float start = Reversed ? 0f : Move.Start;
                float windupEnd = Reversed ? 1f - Move.StrikeEnd : Move.WindupEnd;
                float strikeEnd = Reversed ? 1f - Move.WindupEnd : Move.StrikeEnd;
                float recoveryEnd = Move.Length > 0f
                    ? Mathf.Min(1f, strikeEnd + recoverySeconds * MaxRecoverySpeed / Move.Length)
                    : 1f;
                float t = progress < 1f ? Mathf.Lerp(start, windupEnd, progress)
                    : progress < 2f ? Mathf.Lerp(windupEnd, strikeEnd, progress - 1f)
                    : Mathf.Lerp(strikeEnd, recoveryEnd, progress - 2f);
                t = Mathf.Clamp(t, 0f, 0.999f);
                return Reversed ? 0.999f - t : t;
            }
        }

        /// <summary>
        /// Which clip shows an attack. KayKit's slices travel to the character's right, so swings
        /// to the left are mirrored; rising cuts play a falling one backwards.
        /// </summary>
        public static Pick For(AttackKind kind, SwingDirection direction, WeaponDefinition weapon, bool leftHand = false)
        {
            bool twoHanded = weapon != null && weapon.IsTwoHanded;
            bool bare = weapon != null && weapon.IsBareHanded;
            switch (kind)
            {
                case AttackKind.Kick:
                    return new Pick(Kick);
                case AttackKind.Bash:
                    return new Pick(Bash);
                case AttackKind.Shot:
                    return new Pick(BowDraw);
                case AttackKind.Thrust:
                case AttackKind.Lance:
                    return bare ? new Pick(Punch, mirrored: !leftHand) : new Pick(twoHanded ? Stab2H : Stab1H);
            }

            if (bare)
            {
                return new Pick(Punch, mirrored: !leftHand);
            }

            if (weapon != null && weapon.SwingsWithWholeBody(direction))
            {
                return new Pick(AxeChop2H, mirrored: direction.ToVector().x > 0.1f);
            }

            Move chop = twoHanded ? Chop2H : Chop1H;
            Move diagonal = twoHanded ? Slice2H : SliceDiagonal1H;
            Move level = twoHanded ? Slice2H : SliceHorizontal1H;
            return direction switch
            {
                SwingDirection.Down => new Pick(chop),
                SwingDirection.Up => new Pick(chop, reversed: true),
                SwingDirection.Right => new Pick(level),
                SwingDirection.Left => new Pick(level, mirrored: true),
                SwingDirection.DownRight => new Pick(diagonal),
                SwingDirection.DownLeft => new Pick(diagonal, mirrored: true),
                // Backwards, a down-left cut rises to the right, and a down-right one to the left.
                SwingDirection.UpRight => new Pick(diagonal, mirrored: true, reversed: true),
                SwingDirection.UpLeft => new Pick(diagonal, reversed: true),
                _ => new Pick(chop),
            };
        }
    }
}
