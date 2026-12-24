using UnityEngine;

namespace MedievalCombat.Combat
{
    /// <summary>
    /// Keeps a visible body's weapon where its body can hold it: out of its own head, torso and
    /// legs, and within reach of both hands. The body is a few capsules in view space (x right,
    /// y up, z forward); a weapon pose that would pass through one is pushed forward, out in
    /// front of the body, just far enough to clear it, and one whose grips are further from the
    /// shoulders than the arms reach is drawn in until they are not. Both are the same function
    /// of the pose every frame, so a swing stays one smooth arc, and hit detection uses the
    /// result: what is seen is what strikes.
    /// </summary>
    public sealed class BodyClearance
    {
        public readonly struct Capsule
        {
            public readonly Vector3 A;
            public readonly Vector3 B;
            public readonly float Radius;

            public Capsule(Vector3 a, Vector3 b, float radius)
            {
                A = a;
                B = b;
                Radius = radius;
            }
        }

        /// <summary>The body: head, torso and thighs (view space).</summary>
        public Capsule[] Volumes { get; set; }
        /// <summary>Where the arms start (view space): the shoulder joints.</summary>
        public Vector3 RightShoulder { get; set; }
        public Vector3 LeftShoulder { get; set; }
        /// <summary>Kept between the weapon and the body (its own thickness, and a hand's).</summary>
        public float WeaponMargin { get; set; } = 0.04f;
        public float ArmMargin { get; set; } = 0.05f;
        /// <summary>Furthest the pose is pushed forward (m).</summary>
        public float MaxPush { get; set; } = 0.6f;
        /// <summary>
        /// How far from its shoulder each hand's grip can be (m), the upper body's lean and turn
        /// included. Unlimited until the body measures its arms.
        /// </summary>
        public float RightReach { get; set; } = float.PositiveInfinity;
        public float LeftReach { get; set; } = float.PositiveInfinity;

        /// <summary>How far from the left shoulder a bow can be held up, the body leaning into it.</summary>
        public float BowReach { get; set; } = float.PositiveInfinity;

        private const int MaxPoints = 40;
        // Arms are checked from about the elbow out: the upper arm may lie against the chest.
        private static readonly float[] ArmSamples = { 0.6f, 0.75f, 0.9f };

        private readonly Vector3[] _points = new Vector3[MaxPoints];
        private readonly float[] _gain = new float[MaxPoints];
        private readonly float[] _margin = new float[MaxPoints];

        /// <summary>
        /// The standard soldier: volumes measured on the KayKit-rigged soldiers with the view
        /// anchor at 1.70 m (head mesh to 0.12 m above it with a helmet, chest to 0.12 m in front).
        /// </summary>
        public static BodyClearance Soldier()
        {
            return new BodyClearance
            {
                Volumes = new[]
                {
                    new Capsule(new Vector3(0f, -0.07f, -0.05f), new Vector3(0f, -0.07f, -0.05f), 0.18f),
                    new Capsule(new Vector3(0f, -0.32f, -0.09f), new Vector3(0f, -0.80f, -0.08f), 0.2f),
                    new Capsule(new Vector3(0.13f, -0.88f, -0.07f), new Vector3(0.17f, -1.45f, -0.12f), 0.12f),
                    new Capsule(new Vector3(-0.13f, -0.88f, -0.07f), new Vector3(-0.17f, -1.45f, -0.12f), 0.12f),
                },
                RightShoulder = new Vector3(0.21f, -0.31f, -0.09f),
                LeftShoulder = new Vector3(-0.2f, -0.31f, -0.11f),
            };
        }

        /// <summary>
        /// The pose moved forward until the weapon (rig z from <paramref name="buttZ"/> to
        /// <paramref name="tipZ"/>), the hands and the forearms clear the body, and drawn in
        /// until both hands reach their grips.
        /// </summary>
        /// <param name="rightHandZ">Where the right hand holds the weapon (rig z), or null when it does not.</param>
        /// <param name="leftHandZ">Where the left hand holds it (rig z), or null when it does not.</param>
        public Pose Clear(Pose pose, float buttZ, float tipZ, float? rightHandZ, float? leftHandZ)
        {
            // Twice round: drawing the grips in can take the weapon back towards the body. The
            // reach has the last word: a hand off its grip shows more than a graze of the body.
            for (int round = 0; round < 2; round++)
            {
                pose = PushedOut(pose, buttZ, tipZ, rightHandZ, leftHandZ);
                pose = InReach(pose, rightHandZ, leftHandZ);
            }

            return pose;
        }

        /// <summary>The pose moved the least way that brings each grip within its arm's reach.</summary>
        private Pose InReach(Pose pose, float? rightHandZ, float? leftHandZ)
        {
            Vector3 along = pose.rotation * Vector3.forward;
            Vector3 position = pose.position;
            // Each hand in turn, a few times: where both pull, this settles where both reach.
            for (int i = 0; i < 4; i++)
            {
                if (rightHandZ.HasValue)
                {
                    position += Pull(position + along * rightHandZ.Value, RightShoulder, RightReach);
                }

                if (leftHandZ.HasValue)
                {
                    position += Pull(position + along * leftHandZ.Value, LeftShoulder, LeftReach);
                }
            }

            return new Pose(position, pose.rotation);
        }

        /// <summary>A pose held by the left hand at its origin (a shield's handle), drawn within the left arm's reach.</summary>
        public Pose InLeftReach(Pose pose) =>
            new Pose(pose.position + Pull(pose.position, LeftShoulder, LeftReach), pose.rotation);

        /// <summary>
        /// A bow's pose drawn in to where the left arm gets: kept on its aiming line (x, y) and
        /// brought back along z so the bow and string stay clear of the chest instead of being
        /// pulled sideways towards the shoulder.
        /// </summary>
        public Pose InBowReach(Pose pose)
        {
            Vector3 d = pose.position - LeftShoulder;
            if (d.sqrMagnitude <= BowReach * BowReach)
            {
                return pose;
            }

            float sideSq = d.x * d.x + d.y * d.y;
            if (sideSq < BowReach * BowReach && d.z > 0f)
            {
                float z = LeftShoulder.z + Mathf.Sqrt(BowReach * BowReach - sideSq);
                return new Pose(new Vector3(pose.position.x, pose.position.y, z), pose.rotation);
            }

            return new Pose(pose.position + Pull(pose.position, LeftShoulder, BowReach), pose.rotation);
        }

        private static Vector3 Pull(Vector3 grip, Vector3 shoulder, float reach)
        {
            Vector3 d = grip - shoulder;
            float distance = d.magnitude;
            return distance > reach ? -d * ((distance - reach) / distance) : Vector3.zero;
        }

        private Pose PushedOut(Pose pose, float buttZ, float tipZ, float? rightHandZ, float? leftHandZ)
        {
            if (Volumes == null || Volumes.Length == 0)
            {
                return pose;
            }

            int count = 0;
            Vector3 along = pose.rotation * Vector3.forward;
            int weaponSamples = Mathf.Clamp(Mathf.CeilToInt((tipZ - buttZ) / 0.1f), 1, 24);
            for (int i = 0; i <= weaponSamples; i++)
            {
                float z = Mathf.Lerp(buttZ, tipZ, i / (float)weaponSamples);
                Add(ref count, pose.position + along * z, 1f, WeaponMargin);
            }

            if (rightHandZ.HasValue)
            {
                AddArm(ref count, RightShoulder, pose.position + along * rightHandZ.Value);
            }

            if (leftHandZ.HasValue)
            {
                AddArm(ref count, LeftShoulder, pose.position + along * leftHandZ.Value);
            }

            // One pass: moving forward only takes a point in front of a volume further out, so the
            // largest need clears them all; a point behind is helped out only as far as it is in.
            float push = 0f;
            for (int i = 0; i < count; i++)
            {
                for (int v = 0; v < Volumes.Length; v++)
                {
                    float needed = ForwardToClear(_points[i], Volumes[v], _margin[i]);
                    if (needed > 0f)
                    {
                        push = Mathf.Max(push, needed / _gain[i]);
                    }
                }
            }

            push = Mathf.Min(push, MaxPush);
            return push > 0f ? new Pose(pose.position + Vector3.forward * push, pose.rotation) : pose;
        }

        private void AddArm(ref int count, Vector3 shoulder, Vector3 hand)
        {
            foreach (float s in ArmSamples)
            {
                Add(ref count, Vector3.Lerp(shoulder, hand, s), s, ArmMargin);
            }

            Add(ref count, hand, 1f, ArmMargin);
        }

        private void Add(ref int count, Vector3 point, float gain, float margin)
        {
            if (count >= MaxPoints)
            {
                return;
            }

            _points[count] = point;
            _gain[count] = gain;
            _margin[count] = margin;
            count++;
        }

        /// <summary>
        /// How far forward (+z) the point must move to reach the volume's front surface; 0 outside.
        /// A point behind the middle gets the same amount less how far behind it is: the need is 0
        /// on the whole surface and grows smoothly inside, so the push never jumps as a point
        /// slips out of a volume sideways.
        /// </summary>
        private static float ForwardToClear(Vector3 p, Capsule capsule, float margin)
        {
            Vector3 ab = capsule.B - capsule.A;
            float t = ab.sqrMagnitude > 1e-8f ? Mathf.Clamp01(Vector3.Dot(p - capsule.A, ab) / ab.sqrMagnitude) : 0f;
            Vector3 w = p - (capsule.A + ab * t);
            float r = capsule.Radius + margin;
            if (w.sqrMagnitude >= r * r)
            {
                return 0f;
            }

            float across = w.sqrMagnitude - w.z * w.z;
            return Mathf.Max(0f, Mathf.Sqrt(Mathf.Max(0f, r * r - across)) - Mathf.Abs(w.z));
        }
    }
}
