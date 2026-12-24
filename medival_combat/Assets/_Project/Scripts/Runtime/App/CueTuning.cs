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
    }
}
