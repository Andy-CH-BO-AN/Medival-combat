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

        /// <summary>Which of the <see cref="Volumes"/> is the torso.</summary>
        private const int Waist = 1;
        /// <summary>Kept between the fist at a spear's butt and the body (m).</summary>
        private const float FistMargin = 0.07f;
        /// <summary>How many times sooner a haft that points to the right goes forward instead of aside.</summary>
        private const float ForwardSooner = 3f;
        /// <summary>A haft's butt is behind the body's middle more often than not, and must come all the way out from there.</summary>
        private const float RoundTheBack = 4f;
        /// <summary>How far the shoulders are above the top of the torso's capsule (m).</summary>
        private const float ShouldersAbove = 0.08f;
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
            if (PassesBeside)
            {
                // Held as it always was; only as far as the body then pushes it out, the front hand
                // gives by sliding down the haft.
                pose = InReach(pose, rightHandZ, leftHandZ);
                pose = PushedOut(pose, buttZ, tipZ, rightHandZ, leftHandZ);
                return InReach(pose, rightHandZ, leftHandZ, FrontHandSlide);
            }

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
        private Pose InReach(Pose pose, float? rightHandZ, float? leftHandZ, float slide = 0f)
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
                    float at = FrontHand(new Pose(position, pose.rotation), leftHandZ.Value, slide);
                    position += Pull(position + along * at, LeftShoulder, LeftReach);
                }
            }

            return new Pose(position, pose.rotation);
        }

        /// <summary>
        /// Where the front hand holds a spear (rig z): at <paramref name="grip"/>, or as little nearer
        /// the other hand, down to <paramref name="slide"/>, as brings it within the left arm's reach.
        /// </summary>
        public float FrontHand(Pose pose, float grip, float slide)
        {
            Vector3 toShoulder = LeftShoulder - pose.position;
            float nearest = Vector3.Dot(toShoulder, pose.rotation * Vector3.forward);
            float aside = toShoulder.sqrMagnitude - nearest * nearest;
            float within = Mathf.Sqrt(Mathf.Max(0f, LeftReach * LeftReach - aside));
            return Mathf.Clamp(nearest + within, grip - slide, grip);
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

            Vector3 way = Vector3.forward;
            if (PassesBeside)
            {
                // Only the fists: beside the body the arms lie against it, as arms do.
                way = WayBeside(along);
                if (rightHandZ.HasValue)
                {
                    Add(ref count, pose.position + along * rightHandZ.Value, 1f, FistMargin);
                }
            }
            else
            {
                if (rightHandZ.HasValue)
                {
                    AddArm(ref count, RightShoulder, pose.position + along * rightHandZ.Value);
                }

                if (leftHandZ.HasValue)
                {
                    AddArm(ref count, LeftShoulder, pose.position + along * leftHandZ.Value);
                }
            }

            // One pass: moving that way only takes a point in front of a volume further out, so the
            // largest need clears them all; a point behind is helped out only as far as it is in.
            float push = 0f;
            for (int i = 0; i < count; i++)
            {
                for (int v = 0; v < Volumes.Length; v++)
                {
                    Capsule volume = PassesBeside && v == Waist ? WideWaist(Volumes[v]) : Volumes[v];
                    float needed = ToClear(_points[i], volume, volume.Radius + _margin[i], way, PassesBeside ? RoundTheBack : 1f);
                    if (needed > 0f)
                    {
                        push = Mathf.Max(push, needed / _gain[i]);
                    }
                }
            }

            push = Mathf.Min(push, MaxPush);
            return push > 0f ? new Pose(pose.position + way * push, pose.rotation) : pose;
        }

        /// <summary>The torso as wide as this body is, and up to its shoulders: a cut takes the haft past them.</summary>
        private Capsule WideWaist(Capsule torso) =>
            new Capsule(torso.A + Vector3.up * ShouldersAbove, torso.B, Mathf.Max(WaistRadius, torso.Radius));

        /// <summary>
        /// The way a haft pointing <paramref name="along"/> is moved to pass the body on its right:
        /// square to it, right for one that points ahead and forward for one across to the left.
        /// Pointing to the right the butt is what crosses the belly, and only forward clears that:
        /// the way turns there early, but never in a jump.
        /// </summary>
        private static Vector3 WayBeside(Vector3 along)
        {
            float level = new Vector2(along.x, along.z).magnitude;
            float across = Mathf.Atan2(along.x, Mathf.Max(0f, along.z)) * Mathf.Rad2Deg * Mathf.Clamp01(level * 2f);
            float turn = Mathf.Min(90f, across < 0f ? -across : across * ForwardSooner) * Mathf.Deg2Rad;
            return new Vector3(Mathf.Cos(turn), 0f, Mathf.Sin(turn));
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
        /// How far the point must move along <paramref name="way"/> to reach the volume's surface; 0
        /// outside. A point behind the middle gets less, down to nothing at the back: the need is 0
        /// on the whole surface and grows smoothly inside, so the push never jumps as a point slips
        /// out of a volume sideways. <paramref name="soon"/> is how fast it grows from the back.
        /// </summary>
        private static float ToClear(Vector3 p, Capsule capsule, float r, Vector3 way, float soon)
        {
            Vector3 ab = capsule.B - capsule.A;
            float t = ab.sqrMagnitude > 1e-8f ? Mathf.Clamp01(Vector3.Dot(p - capsule.A, ab) / ab.sqrMagnitude) : 0f;
            Vector3 w = p - (capsule.A + ab * t);
            if (w.sqrMagnitude >= r * r)
            {
                return 0f;
            }

            float ahead = Vector3.Dot(w, way);
            float across = w.sqrMagnitude - ahead * ahead;
            float surface = Mathf.Sqrt(Mathf.Max(0f, r * r - across));
            return Mathf.Max(0f, Mathf.Min(surface - ahead, soon * (surface + ahead)));
        }
    }
}
