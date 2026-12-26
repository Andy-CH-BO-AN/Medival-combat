using UnityEngine;

namespace MedievalCombat.Combat
{
    /// <summary>
    /// Keeps a visible body's weapon where its body can hold it: out of its own head, torso and
    /// legs, and within reach of both hands. The body is a few capsules in view space (x right,
    /// y up, z forward); a weapon pose that would pass through one is pushed forward, out in
    /// front of the body, just far enough to clear it, and one whose grips are further from the
    /// shoulders than the arms reach is drawn in until they are not. A spear goes past the body's
    /// side instead (see <see cref="PassesBeside"/>). Both are the same function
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

        /// <summary>
        /// A spear held with the left hand leading runs past the body's right side, not out of its
        /// middle: held clear of the waist the weapon goes square to its own haft, out to the
        /// right as far as it points forward and forward as far as it points across.
        /// </summary>
        public bool PassesBeside { get; set; }

        /// <summary>Half the width of this body's waist, armour included (m): what such a haft must pass.</summary>
        public float WaistRadius { get; set; } = 0.2f;

        /// <summary>How far down the haft of such a spear the front hand may slide to stay on it now (m).</summary>
        public float FrontHandSlide { get; set; }

        /// <summary>How far from the left shoulder a bow can be held up, the body leaning into it.</summary>
        public float BowReach { get; set; } = float.PositiveInfinity;

        /// <summary>How far forward along body +Z the animated torso has leaned past standing rest (m).</summary>
        public float TorsoForward { get; set; }

        /// <summary>How far a running body has carried its chest from where it is standing (view space): the weapon goes along.</summary>
        public Vector3 Carry { get; set; }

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
        public unsafe Pose Clear(Pose pose, float buttZ, float tipZ, float? rightHandZ, float? leftHandZ)
        {
            fixed (Capsule* volumes = Volumes)
            {
                var held = new PoseMath.Held
                {
                    Position = pose.position, Rotation = pose.rotation,
                    Butt = buttZ, Tip = tipZ, Right = rightHandZ ?? float.NaN, Left = leftHandZ ?? float.NaN,
                    RightShoulder = RightShoulder - Carry, LeftShoulder = LeftShoulder - Carry, RightReach = RightReach, LeftReach = LeftReach,
                    WeaponMargin = WeaponMargin, ArmMargin = ArmMargin, MaxPush = MaxPush, WaistRadius = WaistRadius,
                    FrontHandSlide = FrontHandSlide, Beside = PassesBeside ? 1 : 0,
                    Volumes = volumes, VolumeCount = Volumes != null ? Volumes.Length : 0,
                };
                PoseMath.Clear(held, out Unity.Mathematics.float3 position);
                return new Pose((Vector3)position + Carry, pose.rotation);
            }
        }

        /// <summary>
        /// Where the front hand holds a spear (rig z): at <paramref name="grip"/>, or as little nearer
        /// the other hand, down to <paramref name="slide"/>, as brings it within the left arm's reach.
        /// </summary>
        public float FrontHand(Pose pose, float grip, float slide) =>
            PoseMath.FrontHand(LeftShoulder - pose.position, pose.rotation * Vector3.forward, LeftReach, grip, slide);

        /// <summary>A pose held by the left hand at its origin (a shield's handle), drawn within the left arm's reach.</summary>
        public Pose InLeftReach(Pose pose) =>
            new Pose(pose.position + Pull(pose.position, LeftShoulder, LeftReach), pose.rotation);

        /// <summary>
        /// Keeps a carried bow ahead of a torso that leans forward (running, stooping): shifts it
        /// forward along the body's front by the live lean before <see cref="InBowReach"/> clamps it.
        /// </summary>
        public Pose ClearBowGuard(Pose pose, Vector3 bodyForward, float guardWeight = 1f)
        {
            float push = Mathf.Max(0f, TorsoForward) * Mathf.Clamp01(guardWeight);
            return push > 1e-4f ? new Pose(pose.position + bodyForward * push, pose.rotation) : pose;
        }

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
    }
}
