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
        public const string AttackTime = "AttackTime";
        public const string KickTime = "KickTime";
        public const string Mirror = "Mirror";

        public const string BaseLayerName = "Base";
        public const string UpperLayerName = "UpperBody";
        public const string KickLayerName = "Kick";
        public const int UpperLayer = 1;
        public const int KickLayer = 2;

        public const string EmptyState = "Empty";
        public const string BlockState = "Block";
        public const string KickState = "Kick";

        public static readonly int MoveXId = Animator.StringToHash(MoveX);
        public static readonly int MoveZId = Animator.StringToHash(MoveZ);
        public static readonly int AttackTimeId = Animator.StringToHash(AttackTime);
        public static readonly int KickTimeId = Animator.StringToHash(KickTime);
        public static readonly int MirrorId = Animator.StringToHash(Mirror);
        public static readonly int EmptyStateId = Animator.StringToHash(EmptyState);
        public static readonly int BlockStateId = Animator.StringToHash(BlockState);
        public static readonly int KickStateId = Animator.StringToHash(KickState);

        /// <summary>
        /// One attack clip: the state that plays it and where (normalised) its windup ends and its
        /// strike ends.
        /// </summary>
        public readonly struct Move
        {
            public readonly string State;
            public readonly string Clip;
            public readonly float WindupEnd;
            public readonly float StrikeEnd;
            public readonly float Length;
            public readonly int StateId;

            /// <param name="length">The clip's length (seconds).</param>
            /// <param name="windupSeconds">Where its windup ends (seconds).</param>
            /// <param name="strikeSeconds">Where its strike ends (seconds).</param>
            public Move(string state, string clip, float length, float windupSeconds, float strikeSeconds)
            {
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
        public static readonly Move Punch = new Move("Punch", "Melee_Unarmed_Attack_Punch_A", 1.17f, 0.29f, 0.42f);
        public static readonly Move Bash = new Move("Bash", "Melee_Block_Attack", 1.07f, 0.28f, 0.43f);
        public static readonly Move Kick = new Move(KickState, "Melee_Unarmed_Attack_Kick", 0.93f, 0.25f, 0.46f);

        public static readonly Move[] Moves =
        {
            Chop1H, SliceDiagonal1H, SliceHorizontal1H, Stab1H, Chop2H, Slice2H, Stab2H, Punch, Bash,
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
                float windupEnd = Reversed ? 1f - Move.StrikeEnd : Move.WindupEnd;
                float strikeEnd = Reversed ? 1f - Move.WindupEnd : Move.StrikeEnd;
                float recoveryEnd = Move.Length > 0f
                    ? Mathf.Min(1f, strikeEnd + recoverySeconds * MaxRecoverySpeed / Move.Length)
                    : 1f;
                float t = progress < 1f ? Mathf.Lerp(0f, windupEnd, progress)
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
        public static Pick For(AttackKind kind, SwingDirection direction, WeaponDefinition weapon)
        {
            bool twoHanded = weapon != null && weapon.IsTwoHanded;
            bool bare = weapon != null && weapon.IsBareHanded;
            switch (kind)
            {
                case AttackKind.Kick:
                    return new Pick(Kick);
                case AttackKind.Bash:
                    return new Pick(Bash);
                case AttackKind.Thrust:
                    return new Pick(bare ? Punch : twoHanded ? Stab2H : Stab1H);
            }

            if (bare)
            {
                return new Pick(Punch);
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
