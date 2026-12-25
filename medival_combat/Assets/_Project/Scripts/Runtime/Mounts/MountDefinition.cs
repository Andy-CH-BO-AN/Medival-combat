using System;
using UnityEngine;

namespace MedievalCombat.Mounts
{
    /// <summary>
    /// One kind of mount: how it moves, what it can take, what it does to people in its way, and
    /// how a rider sits on it. All speeds in m/s.
    /// </summary>
    [CreateAssetMenu(menuName = "Medieval Combat/Mount", fileName = "Mount")]
    public sealed class MountDefinition : ScriptableObject
    {
        /// <summary>A man in armour in its way holds a mount up as if he weighed this much (kg): he is caught between its legs.</summary>
        private const float ManInTheWay = 190f;
        /// <summary>A horse of 500 kg at 12 m/s does 28.</summary>
        private const float DamagePerMomentum = 28f / 6000f;

        /// <summary>One gait of the animation: from this speed on it is what the legs do.</summary>
        [Serializable]
        public struct Gait
        {
            [Tooltip("The ground speed at which this gait is fully in.")]
            public float at;
            [Tooltip("The ground speed its clip was made for: faster or slower, the clip plays faster or slower.")]
            public float madeFor;
        }

        [Header("Movement")]
        [Tooltip("W alone.")]
        [SerializeField, Min(0.1f)] private float cruiseSpeed = 6.5f;
        [Tooltip("W and Shift.")]
        [SerializeField, Min(0.1f)] private float topSpeed = 12f;
        [SerializeField, Min(0f)] private float backSpeed = 1.6f;
        [SerializeField, Min(0.1f)] private float acceleration = 4.5f;
        [Tooltip("S while still going forwards.")]
        [SerializeField, Min(0.1f)] private float braking = 9f;
        [Tooltip("No key held: it slows down by itself.")]
        [SerializeField, Min(0.1f)] private float easing = 2.5f;
        [Tooltip("Fastest turn, at a walk (degrees per second).")]
        [SerializeField, Min(1f)] private float turnSpeed = 110f;
        [Tooltip("Sideways grip (m/s²): at speed v it turns no tighter than v² / grip.")]
        [SerializeField, Min(1f)] private float grip = 13f;
        [SerializeField, Min(0f)] private float jumpHeight = 1.1f;

        [Header("Body")]
        [SerializeField, Min(1f)] private float health = 100f;
        [Tooltip("Its length along the ground and how wide it is, for walls and people beside it (m).")]
        [SerializeField, Min(0.2f)] private float length = 2.3f;
        [SerializeField, Min(0.1f)] private float width = 0.7f;
        [Tooltip("Height of its back (m).")]
        [SerializeField, Min(0.2f)] private float height = 1.65f;

        [Tooltip("With its rider and what both of them wear (kg): the heavier, the harder it runs into somebody and the less he holds it up.")]
        [SerializeField, Min(1f)] private float weight = 500f;

        [Header("Trampling")]
        [Tooltip("From this speed on it runs people down.")]
        [SerializeField, Min(0f)] private float trampleFrom = 4f;

        [Header("Rider")]
        [Tooltip("The rider's hip joints from the saddle point: up, and back or forth (m).")]
        [SerializeField] private float hipHeight = 0.1f;
        [SerializeField] private float hipForward;
        [Tooltip("The right ankle from the saddle point, in the mount's own terms (m): out, up, forward. The left mirrors it.")]
        [SerializeField] private Vector3 foot = new Vector3(0.36f, -0.72f, 0.1f);
        [Tooltip("How far out the knees point (0 straight ahead, 1 straight to the side).")]
        [SerializeField, Range(0f, 1f)] private float kneesOut = 0.45f;
        [Tooltip("How much of the back's rise and fall the rider's view follows.")]
        [SerializeField, Range(0f, 1f)] private float viewBob = 0.25f;

        [Header("Animation")]
        [Tooltip("Slowest first. The names of the clips are the builder's business.")]
        [SerializeField] private Gait[] gaits = new Gait[0];

        [Header("Sound")]
        [Tooltip("Paws rather than hooves.")]
        [SerializeField] private bool paws;
        [Tooltip("Hisses when it is hurt; others snort.")]
        [SerializeField] private bool hisses;

        public float CruiseSpeed => cruiseSpeed;
        public float TopSpeed => topSpeed;
        public float BackSpeed => backSpeed;
        public float Acceleration => acceleration;
        public float Braking => braking;
        public float Easing => easing;
        public float TurnSpeed => turnSpeed;
        public float Grip => grip;
        public float JumpHeight => jumpHeight;
        public float Health => health;
        public float Length => length;
        public float Width => width;
        public float Height => height;
        public float TrampleFrom => trampleFrom;
        public float Weight => weight;
        /// <summary>What is left of its speed after it has run into somebody: he takes his share of the momentum.</summary>
        public float TrampleSlowdown => weight / (weight + ManInTheWay);
        public float HipHeight => hipHeight;
        public float HipForward => hipForward;
        public Vector3 Foot => foot;
        public float KneesOut => kneesOut;
        public float ViewBob => viewBob;
        public Gait[] Gaits => gaits;
        public bool Paws => paws;
        public bool Hisses => hisses;

        /// <summary>The tightest it turns at this speed (degrees per second).</summary>
        public float TurnAt(float speed)
        {
            float v = Mathf.Abs(speed);
            return v < 0.1f ? turnSpeed : Mathf.Min(turnSpeed, grip / v * Mathf.Rad2Deg);
        }

        /// <summary>Its momentum at this speed (kg m/s).</summary>
        public float Momentum(float speed) => weight * Mathf.Abs(speed);

        /// <summary>What running into someone at this speed does to him.</summary>
        public float TrampleDamage(float speed) => Momentum(speed) * DamagePerMomentum;

        /// <summary>How fast the legs' clips play at this ground speed, so the feet keep up with the ground.</summary>
        public float ClipRate(float speed)
        {
            float v = Mathf.Abs(speed);
            if (gaits.Length == 0 || v < 0.05f)
            {
                return 1f;
            }

            float madeFor = gaits[0].madeFor;
            for (int i = 0; i < gaits.Length - 1; i++)
            {
                if (v > gaits[i].at)
                {
                    madeFor = Mathf.Lerp(gaits[i].madeFor, gaits[i + 1].madeFor, Mathf.InverseLerp(gaits[i].at, gaits[i + 1].at, v));
                }
            }

            return Mathf.Clamp(v / Mathf.Max(0.1f, madeFor), 0.45f, 1.9f);
        }
    }
}
