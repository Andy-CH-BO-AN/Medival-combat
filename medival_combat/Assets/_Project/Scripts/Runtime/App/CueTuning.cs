namespace MedievalCombat.App
{
    /// <summary>
    /// Every number by which the fight tells its own story without words: how hard a man breathes, how
    /// his wounds look, how his blade hangs. All in one place, to be tuned by eye and ear.
    /// </summary>
    public static class CueTuning
    {
        // ------------------------------------------------------------------ breath

        /// <summary>Below this share of stamina (or of health) he starts to breathe audibly.</summary>
        public const float BreathFrom = 0.6f;
        /// <summary>Seconds from one breath to the next, just audible and at his last strength.</summary>
        public const float BreathSlow = 2.4f, BreathFast = 1.15f;
        /// <summary>Loudness of a breath (1: as the sound library has it), just audible and at his last strength.</summary>
        public const float BreathSoft = 0.35f, BreathLoud = 1f;
        /// <summary>Others are heard breathing within this distance of the ear (m).</summary>
        public const float BreathWithin = 5f;

        // ------------------------------------------------------------------ wounds

        /// <summary>Wounds are drawn this near to the eye (m); further off nobody pays for them.</summary>
        public const float WoundsWithin = 9f;
        /// <summary>
        /// Below each of these shares of health one more place is marked. The player: right forearm, left
        /// forearm, right hand. Others: chest, thigh, face. A mount: one side of its neck, the other, its brow.
        /// </summary>
        public static readonly float[] WoundLevels = { 0.7f, 0.45f, 0.2f };
        /// <summary>Half the width of a wound (m), from a scratch and from a blow of <see cref="WoundFullDamage"/>.</summary>
        public const float WoundSmall = 0.018f, WoundBig = 0.05f;
        public const float WoundFullDamage = 50f;
        /// <summary>How many times as long as wide a cut is; a stab is round.</summary>
        public const float CutLength = 2.6f;
        /// <summary>Half the width of the marks that tell how much health is left (m), on a man and on a mount.</summary>
        public const float LevelMark = 0.05f, LevelMarkOnMount = 0.1f;
        /// <summary>On the player's own arm they go all round it: as wide as this to each side (m), and as long as <see cref="LevelMark"/>.</summary>
        public const float LevelRound = 0.11f;
        /// <summary>How far blood runs down from a wound (times its width), and how long that takes (s).</summary>
        public const float BloodRuns = 3.5f, BloodRunSeconds = 6f;

        // ------------------------------------------------------------------ being struck

        /// <summary>How far in from its side of the picture the red of a blow reaches (share of the width), and how strong.</summary>
        public const float HurtEdge = 0.42f, HurtAlpha = 0.6f;
        /// <summary>How long a dying man's lids take to fall (s), and how nearly they shut (1: all the way).</summary>
        public const float LidSeconds = 1.8f, LidsShut = 0.62f;

        // ------------------------------------------------------------------ gong and horns

        /// <summary>The gong's light strokes before a fight: how loud, and how much higher than the full one.</summary>
        public const float GongLight = 0.4f, GongLightPitch = 1.25f;
        /// <summary>Sides of fewer men than this blow no horn.</summary>
        public const int HornFrom = 4;
        /// <summary>A side with no more than this share left is nearly done for: its horn sounds twice.</summary>
        public const float HornLast = 0.2f;
        /// <summary>From one call of a horn to the second (s); the enemy's horn is this much lower than ours.</summary>
        public const float HornAgain = 2.2f, HornOfTheirs = 0.78f;
    }
}
