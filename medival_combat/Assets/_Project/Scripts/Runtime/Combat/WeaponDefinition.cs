using UnityEngine;

namespace MedievalCombat.Combat
{
    public enum Handedness
    {
        OneHanded,
        TwoHanded,
    }

    /// <summary>
    /// Tuning data for one melee weapon held one way. Lengths are metres along the weapon's +Z from
    /// the (main) grip. A weapon that can be held two ways, like the spear, is two definitions that
    /// name each other as <see cref="AlternateGrip"/>: switching grip swaps the definition.
    /// </summary>
    [CreateAssetMenu(menuName = "Medieval Combat/Weapon Definition", fileName = "W_NewWeapon")]
    public sealed class WeaponDefinition : ScriptableObject
    {
        [SerializeField] private string displayName = "Arming Sword";
        [SerializeField] private Handedness handedness = Handedness.OneHanded;

        [Header("Blade (hit capsule)")]
        [SerializeField, Min(0f)] private float bladeStart = 0.1f;
        [SerializeField, Min(0f)] private float bladeEnd = 0.93f;
        [SerializeField, Min(0.001f)] private float bladeRadius = 0.035f;
        [Tooltip("Contacts nearer the grip than this hit with the shaft: weak, never lethal. 0: the whole blade cuts.")]
        [SerializeField, Min(0f)] private float edgeStart;
        [SerializeField, Range(0f, 1f)] private float shaftDamageScale = 0.3f;

        [Header("Model and grip")]
        [Tooltip("Visual model placed under the weapon rig. Optional: fighters built with a model keep it.")]
        [SerializeField] private GameObject modelPrefab;
        [Tooltip("Model position under the rig (the rig origin is the grip).")]
        [SerializeField] private Vector3 modelOffset;
        [Tooltip("Where the left hand holds a two-handed weapon, metres along +Z from the grip.")]
        [SerializeField, Min(0f)] private float supportGrip;
        [Tooltip("The same weapon held the other way (one hand / two hands), or none.")]
        [SerializeField] private WeaponDefinition alternateGrip;
        [SerializeField, Min(0.05f)] private float gripSwitchTime = 0.35f;

        [Header("Guard pose (view space)")]
        [Tooltip("Hold this weapon in its own guard pose instead of the fighter's.")]
        [SerializeField] private bool overrideGuard;
        [SerializeField] private Vector3 guardGripPosition = new Vector3(0.24f, -0.34f, 0.36f);
        [SerializeField] private Vector3 guardBladeDirection = new Vector3(0.18f, 0.95f, 0.28f);

        [Header("Swing timing (s) and arc (degrees)")]
        [SerializeField, Min(0.01f)] private float windupTime = 0.3f;
        [SerializeField, Min(0.01f)] private float releaseTime = 0.22f;
        [SerializeField, Min(0.01f)] private float recoveryTime = 0.35f;
        [SerializeField, Range(-180f, 0f)] private float windupAngle = -100f;
        [SerializeField, Range(0f, 180f)] private float followThroughAngle = 70f;
        [Tooltip("Shoulder pivot to grip, metres.")]
        [SerializeField, Min(0f)] private float reach = 0.38f;
        [Tooltip("Off for axes: a rising cut from below is asked for as the level cut on that side (or the overhead chop).")]
        [SerializeField] private bool risingSwings = true;
        [Tooltip("Off for a one-handed spear: held at mid-shaft, a swing would sweep its butt through the wielder, so every attack is a thrust.")]
        [SerializeField] private bool swings = true;
        [Tooltip("How far a hand holding its guard may turn round a round haft (degrees) to keep its wrist straight: a spear or a great axe's haft turns in the hands; a sword's or a hand axe's grip, held edge on, does not. In a swing any fist turns as its wrist needs.")]
        [SerializeField, Range(0f, 180f)] private float haftRoll;
        [Tooltip("A visible body swings it (downwards or level) with the whole-body two-handed clip, and the weapon goes where the clip's hands carry it, instead of along the drawn arc.")]
        [SerializeField] private bool wholeBodySwing;

        [Header("Damage")]
        [SerializeField, Min(0f)] private float cutDamage = 40f;
        [Tooltip("Blade speed (m/s) at the contact point that deals exactly cutDamage.")]
        [SerializeField, Min(0.1f)] private float referenceSpeed = 18f;
        [SerializeField] private Vector2 speedFactorRange = new Vector2(0.6f, 1.2f);

        [Header("Thrust (point driven along the line of sight)")]
        [SerializeField] private bool canThrust = true;
        [SerializeField, Min(0.01f)] private float thrustWindupTime = 0.32f;
        [SerializeField, Min(0.01f)] private float thrustReleaseTime = 0.16f;
        [SerializeField, Min(0.01f)] private float thrustRecoveryTime = 0.38f;
        [Tooltip("Grip distance from the thrust origin when drawn back (end of the windup), metres.")]
        [SerializeField, Min(0f)] private float thrustDrawBack = 0.05f;
        [Tooltip("Grip distance from the thrust origin at full extension, metres.")]
        [SerializeField, Min(0f)] private float thrustExtension = 0.85f;
        [SerializeField, Min(0f)] private float thrustDamage = 34f;
        [Tooltip("Point speed (m/s) at contact that deals exactly thrustDamage.")]
        [SerializeField, Min(0.1f)] private float thrustReferenceSpeed = 5f;
        [Tooltip("For the AI: at least this share of its attacks are thrusts (a spear lives on thrusts).")]
        [SerializeField, Range(0f, 1f)] private float thrustPreference;

        [Header("Against a defence")]
        [Tooltip("Multiplies the stamina a weapon block costs the defender (guard-breaking power).")]
        [SerializeField, Min(0f)] private float blockStaminaScale = 1f;
        [Tooltip("Multiplies the stamina a shield costs the defender to stop this weapon.")]
        [SerializeField, Min(0f)] private float shieldStaminaScale = 1f;
        [Tooltip("A blow stopped by a shield hooks it aside: the bearer is stunned for hookStun seconds.")]
        [SerializeField] private bool hooksShield;
        [SerializeField, Min(0f)] private float hookStun = 0.7f;

        [Header("Defending with it")]
        [Tooltip("Multiplies the fighter's parry window while blocking with this weapon (a longsword controls the bind).")]
        [SerializeField, Min(0f)] private float parryWindowScale = 1f;
        [Tooltip("Multiplies the stamina the fighter pays to block with this weapon (bare fists pay more).")]
        [SerializeField, Min(0f)] private float defendStaminaScale = 1f;

        [Header("Lethality")]
        [Tooltip("A clean head hit kills outright. Off for fists.")]
        [SerializeField] private bool headHitKills = true;

        [Header("Body")]
        [Tooltip("Bare fists: the hand closes into a fist on the knuckles instead of round a handle.")]
        [SerializeField] private bool bareHanded;
        [Tooltip("Two-handed, held head up (great axe, longsword): the right hand takes the support grip, nearer the head, and the left the main grip. Off for spears, where the left hand leads.")]
        [SerializeField] private bool rightHandOnSupportGrip;
        [Tooltip("A visible body holds this weapon at guard here instead (view space): a spear rests in the right hand at the waist, point forward.")]
        [SerializeField] private bool overrideBodyGuard;
        [SerializeField] private Vector3 bodyGuardGripPosition = new Vector3(0.27f, -0.76f, 0.08f);
        [SerializeField] private Vector3 bodyGuardBladeDirection = new Vector3(0f, 0.12f, 1f);

        public string DisplayName => displayName;
        public bool IsBareHanded => bareHanded;
        public bool RightHandOnSupportGrip => rightHandOnSupportGrip;
        public Handedness Handedness => handedness;
        public float BladeStart => bladeStart;
        public float BladeEnd => bladeEnd;
        public float BladeRadius => bladeRadius;
        public float EdgeStart => edgeStart;
        public float ShaftDamageScale => shaftDamageScale;
        public GameObject ModelPrefab => modelPrefab;
        public Vector3 ModelOffset => modelOffset;
        public float SupportGrip => supportGrip;
        public bool IsTwoHanded => handedness == Handedness.TwoHanded;
        public WeaponDefinition AlternateGrip => alternateGrip;
        public float GripSwitchTime => gripSwitchTime;
        public bool OverrideGuard => overrideGuard;
        public Vector3 GuardGripPosition => guardGripPosition;
        public Vector3 GuardBladeDirection => guardBladeDirection;
        public float WindupTime => windupTime;
        public float ReleaseTime => releaseTime;
        public float RecoveryTime => recoveryTime;
        public float WindupAngle => windupAngle;
        public float FollowThroughAngle => followThroughAngle;
        public float Reach => reach;
        public bool AllowsRisingSwings => risingSwings;
        /// <summary>False when every attack is a thrust (bare hands punch the same way).</summary>
        public bool AllowsSwings => swings && !IsBareHanded;
        public float HaftRoll => haftRoll;
        /// <summary>
        /// A visible body's swing in this direction is a clip of the whole body, and the weapon
        /// follows its hands. The clip cuts downwards or level: rising cuts keep the drawn arc.
        /// </summary>
        public bool SwingsWithWholeBody(SwingDirection direction) =>
            wholeBodySwing && IsTwoHanded && direction.ToVector().y < 0.1f;
        public bool OverrideBodyGuard => overrideBodyGuard;
        public Vector3 BodyGuardGripPosition => bodyGuardGripPosition;
        public Vector3 BodyGuardBladeDirection => bodyGuardBladeDirection;
        public float CutDamage => cutDamage;
        public float ReferenceSpeed => referenceSpeed;
        public Vector2 SpeedFactorRange => speedFactorRange;
        public bool CanThrust => canThrust;
        public float ThrustWindupTime => thrustWindupTime;
        public float ThrustReleaseTime => thrustReleaseTime;
        public float ThrustRecoveryTime => thrustRecoveryTime;
        public float ThrustDrawBack => thrustDrawBack;
        public float ThrustExtension => thrustExtension;
        public float ThrustDamage => thrustDamage;
        public float ThrustReferenceSpeed => thrustReferenceSpeed;
        public float ThrustPreference => thrustPreference;
        public float BlockStaminaScale => blockStaminaScale;
        public float ShieldStaminaScale => shieldStaminaScale;
        public bool HooksShield => hooksShield;
        public float HookStun => hookStun;
        public float ParryWindowScale => parryWindowScale;
        public float DefendStaminaScale => defendStaminaScale;
        public bool HeadHitKills => headHitKills;

        public float SpeedFactor(float contactSpeed)
        {
            return Mathf.Clamp(contactSpeed / referenceSpeed, speedFactorRange.x, speedFactorRange.y);
        }

        public float ThrustSpeedFactor(float contactSpeed)
        {
            return Mathf.Clamp(contactSpeed / thrustReferenceSpeed, speedFactorRange.x, speedFactorRange.y);
        }

        private void OnValidate()
        {
            thrustExtension = Mathf.Max(thrustExtension, thrustDrawBack + 0.05f);
            if (alternateGrip == this)
            {
                alternateGrip = null;
            }
            bladeEnd = Mathf.Max(bladeEnd, bladeStart + 0.01f);
            speedFactorRange.y = Mathf.Max(speedFactorRange.y, speedFactorRange.x);
        }
    }
}
