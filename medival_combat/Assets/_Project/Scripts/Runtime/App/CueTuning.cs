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

        // ------------------------------------------------------------------ how weapon and body are carried

        /// <summary>Those this near to the eye are seen to tire (m).</summary>
        public const float CarriedWithin = 10f;
        /// <summary>
        /// The player's blade leans to where the next cut will go: to the side, back for a rising one, forward
        /// for a falling one, a spear less (degrees), and his hand with it (m); how many times that when a parry
        /// has just opened the other's guard; how fast (1/s).
        /// </summary>
        public const float LeanAside = 18f, LeanUp = 14f, LeanUpInward = 9f, LeanDown = 20f, LeanDownSpear = 12f;
        public const float LeanHand = 0.045f, LeanLift = 0.07f, LeanRiposte = 1.6f, LeanSpeed = 12f;
        /// <summary>He starts to sag below this share of stamina, and hangs at the second.</summary>
        public const float TiredFrom = 0.65f, TiredAt = 0.2f;
        /// <summary>The same for wounds, by the share of health; they count for this much of it.</summary>
        public const float HurtFrom = 0.55f, HurtAt = 0.15f, HurtShare = 0.6f;
        /// <summary>
        /// At his last strength the weapon tips forward and outward (degrees) and sinks (m). The shield sinks only
        /// a little, since it stops blades where it is held.
        /// </summary>
        public const float SagForward = 26f, SagOutward = 10f, SagDown = 0.07f, ShieldSag = 0.02f;
        /// <summary>The player's own only tips this far, a sword and a spear (degrees).</summary>
        public const float OwnSag = 14f, OwnSagSpear = 6f;
        /// <summary>Too weak to block: it shakes this much (degrees, and m), this often (1/s).</summary>
        public const float Shake = 2.4f, ShakeHand = 0.007f, ShakeRate = 7f;
        /// <summary>While he blocks only this share of sagging is seen, since the guard is where it is; the shaking stays.</summary>
        public const float SagInBlock = 0.2f, ShakeInBlock = 0.6f;
        /// <summary>His hand rises and falls with his breath (m), at rest and at his last strength.</summary>
        public const float HeaveCalm = 0.002f, HeaveHard = 0.013f;
        /// <summary>How far a blow knocks the weapon aside (degrees): his guard broken, his blow parried, stopped, stopping one.</summary>
        public const float JoltBroken = 42f, JoltParried = 34f, JoltStopped = 10f, JoltStopping = 7f;
        /// <summary>How far it goes with that (m per degree), and the spring that brings it back (stiffness, damping).</summary>
        public const float JoltHand = 0.0022f, JoltSpring = 190f, JoltDamping = 15f;
        /// <summary>While he can do nothing the player's hand hangs this far from where it was flung (m), and sways (degrees, 1/s).</summary>
        public static readonly UnityEngine.Vector3 DazedHand = new UnityEngine.Vector3(-0.08f, 0.1f, 0.28f);
        public const float DazedSway = 5f, DazedSwayRate = 6f;
        /// <summary>An opponent stoops this far when he is worn out, and when he is badly hurt (degrees).</summary>
        public const float StoopTired = 9f, StoopHurt = 15f;

        // ------------------------------------------------------------------ gong and horns

        /// <summary>The gong's light strokes before a fight: how loud, and how much higher than the full one.</summary>
        public const float GongLight = 0.4f, GongLightPitch = 1.25f;
        /// <summary>Sides of fewer men than this blow no horn.</summary>
        public const int HornFrom = 4;
        /// <summary>A side with no more than this share left is nearly done for: its horn sounds twice.</summary>
        public const float HornLast = 0.2f;
        /// <summary>From one call of a horn to the second (s); the enemy's horn is this much lower than ours.</summary>
        public const float HornAgain = 2.2f, HornOfTheirs = 0.78f;
        /// <summary>The pitch of the horn that calls the defenders back.</summary>
        public const float HornOfRetreat = 1.24f;
        /// <summary>The horn and the cheer of the defenders when a chief of the Germans has fallen.</summary>
        public const float HornOfOurs = 1f, Cheer = 1.05f;
        /// <summary>The Germans' roar as they set out, and one of them shouting: how much deeper than an angry citizen.</summary>
        public const float WarRoar = 0.78f, WarShout = 0.82f;
    }
}
