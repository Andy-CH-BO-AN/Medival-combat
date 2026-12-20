using UnityEngine;

namespace MedievalCombat.Combat
{
    public enum Handedness
    {
        OneHanded,
        TwoHanded,
    }

    /// <summary>Tuning data for one melee weapon. Lengths are metres along the weapon's +Z from the grip.</summary>
    [CreateAssetMenu(menuName = "Medieval Combat/Weapon Definition", fileName = "W_NewWeapon")]
    public sealed class WeaponDefinition : ScriptableObject
    {
        [SerializeField] private string displayName = "Arming Sword";
        [SerializeField] private Handedness handedness = Handedness.OneHanded;

        [Header("Blade (hit capsule)")]
        [SerializeField, Min(0f)] private float bladeStart = 0.1f;
        [SerializeField, Min(0f)] private float bladeEnd = 0.93f;
        [SerializeField, Min(0.001f)] private float bladeRadius = 0.035f;

        [Header("Swing timing (s) and arc (degrees)")]
        [SerializeField, Min(0.01f)] private float windupTime = 0.3f;
        [SerializeField, Min(0.01f)] private float releaseTime = 0.22f;
        [SerializeField, Min(0.01f)] private float recoveryTime = 0.35f;
        [SerializeField, Range(-180f, 0f)] private float windupAngle = -100f;
        [SerializeField, Range(0f, 180f)] private float followThroughAngle = 70f;
        [Tooltip("Shoulder pivot to grip, metres.")]
        [SerializeField, Min(0f)] private float reach = 0.38f;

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

        public string DisplayName => displayName;
        public Handedness Handedness => handedness;
        public float BladeStart => bladeStart;
        public float BladeEnd => bladeEnd;
        public float BladeRadius => bladeRadius;
        public float WindupTime => windupTime;
        public float ReleaseTime => releaseTime;
        public float RecoveryTime => recoveryTime;
        public float WindupAngle => windupAngle;
        public float FollowThroughAngle => followThroughAngle;
        public float Reach => reach;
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
            bladeEnd = Mathf.Max(bladeEnd, bladeStart + 0.01f);
            speedFactorRange.y = Mathf.Max(speedFactorRange.y, speedFactorRange.x);
        }
    }
}
