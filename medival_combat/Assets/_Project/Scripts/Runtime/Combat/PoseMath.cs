using Unity.Burst;
using Unity.Mathematics;

namespace MedievalCombat.Combat
{
    /// <summary>
    /// The sums behind how a body holds what it holds, done for everybody every frame: how a weapon
    /// clears the body, how an arm holds a grip, and how a shield is kept off its bearer. Nothing here
    /// touches a scene object, so Burst makes machine code of it, some twenty times as fast as the
    /// scripts around it. Angles are in degrees, as they are there.
    /// </summary>
    [BurstCompile]
    internal static unsafe class PoseMath
    {
        // ------------------------------------------------------------------ a weapon clear of the body

        /// <summary>What <see cref="BodyClearance.Clear"/> works on (view space).</summary>
        public struct Held
        {
            public float3 Position;
            public quaternion Rotation;
            /// <summary>Along the weapon (its z): its ends, and where each hand holds it; NaN where one does not.</summary>
            public float Butt, Tip, Right, Left;
            public float3 RightShoulder, LeftShoulder;
            public float RightReach, LeftReach;
            public float WeaponMargin, ArmMargin, MaxPush, WaistRadius, FrontHandSlide;
            /// <summary>Not 0: past the body's side (see <see cref="BodyClearance.PassesBeside"/>).</summary>
            public int Beside;
            public BodyClearance.Capsule* Volumes;
            public int VolumeCount;
        }

        /// <summary>Which of the volumes is the torso.</summary>
        private const int Waist = 1;
        /// <summary>Kept between the fist at a spear's butt and the body (m).</summary>
        private const float FistMargin = 0.07f;
        /// <summary>How many times sooner a haft that points to the right goes forward instead of aside.</summary>
        private const float ForwardSooner = 3f;
        /// <summary>A haft's butt is behind the body's middle more often than not, and must come all the way out from there.</summary>
        private const float RoundTheBack = 4f;
        /// <summary>How far the shoulders are above the top of the torso's capsule (m).</summary>
        private const float ShouldersAbove = 0.08f;

        /// <summary>Where the weapon goes; how it is turned does not change.</summary>
        [BurstCompile]
        public static void Clear(in Held held, out float3 position)
        {
            position = held.Position;
            float3 along = math.mul(held.Rotation, new float3(0f, 0f, 1f));
            if (held.Beside != 0)
            {
                // Held as it always was; only as far as the body then pushes it out, the front hand
                // gives by sliding down the haft.
                InReach(held, along, 0f, ref position);
                PushOut(held, along, ref position);
                InReach(held, along, held.FrontHandSlide, ref position);
                return;
            }

            // Twice round: drawing the grips in can take the weapon back towards the body. The
            // reach has the last word: a hand off its grip shows more than a graze of the body.
            for (int round = 0; round < 2; round++)
            {
                PushOut(held, along, ref position);
                InReach(held, along, 0f, ref position);
            }
        }

        /// <summary>Moves it the least way that brings each grip within its arm's reach.</summary>
        private static void InReach(in Held held, float3 along, float slide, ref float3 position)
        {
            // Each hand in turn, a few times: where both pull, this settles where both reach.
            for (int i = 0; i < 4; i++)
            {
                if (!math.isnan(held.Right))
                {
                    position += Pull(position + along * held.Right, held.RightShoulder, held.RightReach);
                }

                if (!math.isnan(held.Left))
                {
                    float at = FrontHand(held.LeftShoulder - position, along, held.LeftReach, held.Left, slide);
                    position += Pull(position + along * at, held.LeftShoulder, held.LeftReach);
                }
            }
        }

        /// <summary>See <see cref="BodyClearance.FrontHand"/>.</summary>
        public static float FrontHand(float3 toShoulder, float3 along, float reach, float grip, float slide)
        {
            float nearest = math.dot(toShoulder, along);
            float aside = math.lengthsq(toShoulder) - nearest * nearest;
            float within = math.sqrt(math.max(0f, reach * reach - aside));
            return math.clamp(nearest + within, grip - slide, grip);
        }

        private static float3 Pull(float3 grip, float3 shoulder, float reach)
        {
            float3 d = grip - shoulder;
            float distance = math.length(d);
            return distance > reach ? -d * ((distance - reach) / distance) : float3.zero;
        }

        private static void PushOut(in Held held, float3 along, ref float3 position)
        {
            if (held.VolumeCount == 0)
            {
                return;
            }

            // One pass: moving that way only takes a point in front of a volume further out, so the
            // largest need clears them all; a point behind is helped out only as far as it is in.
            float push = 0f;
            float3 way = held.Beside != 0 ? WayBeside(along) : new float3(0f, 0f, 1f);
            int samples = math.clamp((int)math.ceil((held.Tip - held.Butt) / 0.1f), 1, 24);
            for (int i = 0; i <= samples; i++)
            {
                Need(held, position + along * math.lerp(held.Butt, held.Tip, i / (float)samples), 1f, held.WeaponMargin, way, ref push);
            }

            if (held.Beside != 0)
            {
                // Only the fists: beside the body the arms lie against it, as arms do.
                if (!math.isnan(held.Right))
                {
                    Need(held, position + along * held.Right, 1f, FistMargin, way, ref push);
                }
            }
            else
            {
                if (!math.isnan(held.Right))
                {
                    NeedOfArm(held, held.RightShoulder, position + along * held.Right, way, ref push);
                }

                if (!math.isnan(held.Left))
                {
                    NeedOfArm(held, held.LeftShoulder, position + along * held.Left, way, ref push);
                }
            }

            position += way * math.min(push, held.MaxPush);
        }

        /// <summary>Arms are checked from about the elbow out: the upper arm may lie against the chest.</summary>
        private static void NeedOfArm(in Held held, float3 shoulder, float3 hand, float3 way, ref float push)
        {
            Need(held, math.lerp(shoulder, hand, 0.6f), 0.6f, held.ArmMargin, way, ref push);
            Need(held, math.lerp(shoulder, hand, 0.75f), 0.75f, held.ArmMargin, way, ref push);
            Need(held, math.lerp(shoulder, hand, 0.9f), 0.9f, held.ArmMargin, way, ref push);
            Need(held, hand, 1f, held.ArmMargin, way, ref push);
        }

        /// <summary>How far the weapon must go for this point, which moves <paramref name="gain"/> as far as it does.</summary>
        private static void Need(in Held held, float3 point, float gain, float margin, float3 way, ref float push)
        {
            for (int v = 0; v < held.VolumeCount; v++)
            {
                float3 a = held.Volumes[v].A, b = held.Volumes[v].B;
                float radius = held.Volumes[v].Radius;
                if (held.Beside != 0 && v == Waist)
                {
                    // As wide as this body is, and up to its shoulders: a cut takes the haft past them.
                    a.y += ShouldersAbove;
                    radius = math.max(held.WaistRadius, radius);
                }

                push = math.max(push, ToClear(point, a, b, radius + margin, way, held.Beside != 0 ? RoundTheBack : 1f) / gain);
            }
        }

        /// <summary>
        /// The way a haft pointing <paramref name="along"/> is moved to pass the body on its right:
        /// square to it, right for one that points ahead and forward for one across to the left.
        /// Pointing to the right the butt is what crosses the belly, and only forward clears that:
        /// the way turns there early, but never in a jump.
        /// </summary>
        private static float3 WayBeside(float3 along)
        {
            float level = math.length(along.xz);
            float across = math.degrees(math.atan2(along.x, math.max(0f, along.z))) * math.saturate(level * 2f);
            float turn = math.radians(math.min(90f, across < 0f ? -across : across * ForwardSooner));
            return new float3(math.cos(turn), 0f, math.sin(turn));
        }

        /// <summary>
        /// How far the point must move along <paramref name="way"/> to reach the volume's surface; 0
        /// outside. A point behind the middle gets less, down to nothing at the back: the need is 0
        /// on the whole surface and grows smoothly inside, so the push never jumps as a point slips
        /// out of a volume sideways. <paramref name="soon"/> is how fast it grows from the back.
        /// </summary>
        private static float ToClear(float3 p, float3 a, float3 b, float r, float3 way, float soon)
        {
            float3 ab = b - a;
            float long_ = math.lengthsq(ab);
            float t = long_ > 1e-8f ? math.saturate(math.dot(p - a, ab) / long_) : 0f;
            float3 w = p - (a + ab * t);
            float out_ = math.lengthsq(w);
            if (out_ >= r * r)
            {
                return 0f;
            }

            float ahead = math.dot(w, way);
            float surface = math.sqrt(math.max(0f, r * r - (out_ - ahead * ahead)));
            return math.max(0f, math.min(surface - ahead, soon * (surface + ahead)));
        }

        // ------------------------------------------------------------------ an arm on a grip

        /// <summary>How far the forearm itself turns (pronation, supination) from neutral, degrees.</summary>
        private const float MaxForearmRoll = 85f;
        /// <summary>A wrist bent less than this (degrees) needs no easing.</summary>
        private const float EasyWrist = 30f;
        /// <summary>What a whole frame's turn costs the fist: in line with the forearm the handle turns to no gain, and the fist stays put.</summary>
        private const float TurnCost = 0.4f;
        private const int TurnSteps = 12;

        /// <summary>An arm and the handle it is to hold (world).</summary>
        public struct Hold
        {
            public float3 Shoulder, Target;
            /// <summary>Along the handle.</summary>
            public float3 Axis;
            /// <summary>Where the elbow usually points, and where it did as the frame began.</summary>
            public float3 Hint, LastBend;
            public float3 Up;
            /// <summary>The grip point in hand space, scaled to the world; the back of the hand in the grip frame.</summary>
            public float3 Grip, Fingers;
            public quaternion EdgeOn, GripFrameInverse, LowerFrameInverse, HandRest;
            public float UpperLength, LowerLength;
            /// <summary>The hand's turn round the handle as the frame began, and the furthest it may go (degrees).</summary>
            public float Roll, MaxRoll;
            public float ElbowPull;
            /// <summary>So many turns are tried each way; 0: only the one it has.</summary>
            public int Rolls;
            /// <summary>Not 0: in the middle of an attack; it already holds this weapon.</summary>
            public int Attacking, Known;
            /// <summary>The trunk the arm bends round: a line and its thickness; 0: not looked at.</summary>
            public float3 TrunkFrom, TrunkTo;
            public float TrunkRadius;
        }

        /// <summary>Elbow positions tried round the shoulder–wrist line, either side of the hint (degrees), nearest first.</summary>
        private static float Swivel(int k) => k switch
        {
            0 => 0f, 1 => -20f, 2 => 20f, 3 => -40f, 4 => 40f, 5 => -60f, 6 => 60f,
            7 => -85f, 8 => 85f, 9 => -110f, 10 => 110f, 11 => -140f, _ => 140f,
        };

        private const int Swivels = 13;

        /// <summary>
        /// The hand's turn round the handle and the elbow's direction that hold the grip with the least
        /// strain: the wrist bent and wrung as little as it can be, the grip within reach, the knuckles
        /// near the edge and the elbow near its usual place, and both near where they were last frame.
        /// </summary>
        [BurstCompile]
        public static void ChooseHold(in Hold h, out float bestRoll, out float3 bestBend)
        {
            float a = h.UpperLength, b = h.LowerLength;
            bool attacking = h.Attacking != 0;
            bestRoll = attacking ? h.Roll : 0f;
            bestBend = h.Hint;
            float bestCost = float.PositiveInfinity;
            float usualBend = attacking ? Angle(h.Fingers, new float3(0f, 0f, 1f)) : 0f;
            for (int i = -h.Rolls; i <= h.Rolls; i++)
            {
                float roll = attacking ? h.Roll : h.Rolls > 0 ? h.MaxRoll * i / h.Rolls : 0f;
                quaternion grip = math.abs(roll) < 1e-3f ? h.EdgeOn : math.mul(quaternion.AxisAngle(h.Axis, math.radians(roll)), h.EdgeOn);
                quaternion hand = math.mul(grip, h.GripFrameInverse);
                float3 toWrist = h.Target - math.mul(hand, h.Grip) - h.Shoulder;
                float dist = math.length(toWrist);
                if (dist < 1e-4f)
                {
                    continue;
                }

                float3 dir = toWrist / dist;
                float outBy = (dist - (a + b) + 0.02f) / 0.04f;
                // Knuckles near the edge; the grip within reach; settling, near last frame's grip.
                float rollCost = Sq(roll / 180f) * 0.3f + (outBy > 0f ? outBy * outBy : 0f)
                    + (attacking || h.Known == 0 ? 0f : Sq(DeltaAngle(roll - h.Roll) / 60f) * 0.5f);
                if (rollCost >= bestCost)
                {
                    continue;
                }

                float d = math.clamp(dist, math.abs(a - b) + 1e-3f, a + b - 1e-3f);
                float cos = math.clamp((a * a + d * d - b * b) / (2f * a * d), -1f, 1f);
                float sin = math.sqrt(1f - cos * cos);
                float3 wristAt = h.Shoulder + dir * d;
                float3 usual = Square(h.Hint, dir);
                if (math.lengthsq(usual) < 1e-6f)
                {
                    usual = Square(-h.Up, dir);
                }

                usual = math.normalizesafe(usual);
                float3 previous = Square(h.LastBend, dir);
                bool hasPrevious = h.Known != 0 && math.lengthsq(previous) > 1e-6f;
                for (int k = 0; k < Swivels; k++)
                {
                    float offset = Swivel(k);
                    float3 bend = math.mul(quaternion.AxisAngle(dir, math.radians(offset)), usual);
                    float3 elbow = h.Shoulder + (dir * cos + bend * sin) * a;
                    float3 forearm = math.normalizesafe(wristAt - elbow);
                    quaternion lower = math.mul(quaternion.LookRotation(forearm, math.normalizesafe(math.cross(bend, dir))), h.LowerFrameInverse);
                    WristStrain(hand, math.mul(lower, h.HandRest), forearm, out float turn, out float bent);
                    if (attacking)
                    {
                        float ideal = math.abs(Angle(forearm, h.Axis) - usualBend);
                        bent = math.lerp(bent, ideal, 0.3f);
                        turn *= 0.5f;
                    }

                    // Above both the shoulder and the hand an elbow is wrung up beside the head.
                    float raised = math.dot(elbow, h.Up) - math.max(math.dot(h.Shoulder, h.Up), math.dot(wristAt, h.Up));
                    float cost = rollCost + Sq(math.max(0f, raised) / 0.05f)
                        + Sq(bent / 45f) + Sq(math.max(0f, bent - 60f) / 15f)
                        + Sq(turn / 90f) + Sq(math.max(0f, math.abs(turn) - MaxForearmRoll) / 15f)
                        + Sq(offset / 120f) * (attacking ? h.ElbowPull : 0.6f)
                        + (hasPrevious ? Sq(Angle(previous, bend) / 90f) * 0.4f : 0f);
                    if (h.TrunkRadius > 0f)
                    {
                        float into = InTrunk(h, math.lerp(h.Shoulder, elbow, 0.75f)) + InTrunk(h, elbow)
                            + InTrunk(h, math.lerp(elbow, wristAt, 0.4f)) + InTrunk(h, math.lerp(elbow, wristAt, 0.8f));
                        cost += Sq(into / IntoTrunk);
                    }

                    if (cost < bestCost)
                    {
                        bestCost = cost;
                        bestRoll = roll;
                        bestBend = bend;
                    }
                }
            }
        }

        /// <summary>An arm this far into the trunk (m) is as bad as a wrist bent to 45 degrees.</summary>
        private const float IntoTrunk = 0.04f;

        /// <summary>How deep a point is in the trunk (m).</summary>
        private static float InTrunk(in Hold h, float3 p)
        {
            float3 along = h.TrunkTo - h.TrunkFrom;
            float t = math.saturate(math.dot(p - h.TrunkFrom, along) / math.max(math.lengthsq(along), 1e-6f));
            return math.max(0f, h.TrunkRadius - math.distance(p, h.TrunkFrom + along * t));
        }

        /// <summary>A fist on a handle that turns in a swing (world).</summary>
        public struct Fist
        {
            public float3 Axis, Forearm, Fingers;
            public quaternion EdgeOn, GripFrameInverse;
            /// <summary>How the hand sits on the forearm at rest, where the forearm is now.</summary>
            public quaternion Resting;
            /// <summary>Its turn round the handle as the frame began, the most it turns in this one, and the hold it began the attack with.</summary>
            public float Roll, Step, HeldRoll;
            public float HomePull, TurnCare, EasyTurn;
            /// <summary>Last frame's turn about the forearm; NaN when there is none.</summary>
            public float LastTurn;
        }

        /// <summary>
        /// How far (degrees from edge-on) the fist has turned round the handle by the end of
        /// this frame of a swing. The weapon's turn is set, so where the wrist would bend too
        /// far it is the fist that gives, turning on from where it is towards an easier hold;
        /// while the wrist is easy it goes back to the hold it began with, whichever way round
        /// is nearer. A step at a time on a circle: it can neither flip nor wind itself up.
        /// </summary>
        [BurstCompile]
        public static float TurnInHand(in Fist f)
        {
            float best = f.Roll;
            float bestCost = float.PositiveInfinity;
            for (int i = -TurnSteps; i <= TurnSteps; i++)
            {
                float roll = f.Roll + f.Step * i / TurnSteps;
                quaternion rolled = quaternion.AxisAngle(f.Axis, math.radians(roll));
                float bent = Angle(math.mul(rolled, f.Fingers), f.Forearm);
                float wrung = 0f;
                if (f.TurnCare > 0f)
                {
                    WristStrain(math.mul(math.mul(rolled, f.EdgeOn), f.GripFrameInverse), f.Resting, f.Forearm, out float turn, out _);
                    // Counted on from last frame, so half a turn too far does not look like none.
                    turn = math.isnan(f.LastTurn) ? turn : f.LastTurn + DeltaAngle(turn - f.LastTurn);
                    wrung = f.TurnCare * Sq(math.max(0f, math.abs(turn) - f.EasyTurn) / 30f);
                }

                float cost = Sq(math.max(0f, bent - EasyWrist) / 20f) + wrung
                    + f.HomePull * (1f - math.cos(math.radians(roll - f.HeldRoll)))
                    + TurnCost * math.abs(i) / TurnSteps;
                if (cost < bestCost)
                {
                    bestCost = cost;
                    best = roll;
                }
            }

            return best;
        }

        /// <summary>
        /// How a hand sits on a forearm along <paramref name="axis"/>, against how it does at rest: its
        /// turn about the forearm and how far the wrist bends (degrees), by swing–twist.
        /// </summary>
        private static void WristStrain(quaternion hand, quaternion resting, float3 axis, out float turn, out float bent)
        {
            float4 q = math.mul(hand, math.inverse(resting)).value;
            q = q.w < 0f ? -q : q;
            float alongAxis = math.dot(q.xyz, axis);
            turn = DeltaAngle(math.degrees(2f * math.atan2(alongAxis, q.w)));
            bent = math.degrees(2f * math.acos(math.saturate(math.sqrt(q.w * q.w + alongAxis * alongAxis))));
        }

        // ------------------------------------------------------------------ a shield clear of its bearer

        /// <summary>A shield and the spots of the body that can come behind it (shield space).</summary>
        public struct Shield
        {
            /// <summary>How far back it comes in each square (see <see cref="ShieldBack"/>).</summary>
            public float* Back;
            public float2 Corner;
            public int Across, Up;
            public float Square;
            public float3* Spots;
            public int SpotCount;
            public float3 AheadInShield, UpInShield;
            /// <summary>How far out it is held now (m), and the room it keeps to the body.</summary>
            public float Now, Room;
        }

        /// <summary>What he weighs up in choosing how to hold it (world).</summary>
        public struct ShieldChoice
        {
            public float3 Grip, Shoulder, Ahead, Up;
            public float Reach, MostLift;
            /// <summary>Which of the tips and lifts he has now.</summary>
            public int Tip, Lift;
            public float* Tips;
            public float* Lifts;
            public int TipCount, LiftCount;
            public float TipCost, LiftCost, ChangeCost, OutOfReachCost;
        }

        /// <summary>The room taken to be behind a shield with no body behind it (m).</summary>
        private const float NothingBehind = 0.3f;

        /// <summary>How far to tip and raise it: whatever keeps it closest to where he would hold it.</summary>
        [BurstCompile]
        public static void ChooseShieldHold(in Shield shield, in ShieldChoice c, out int bestTip, out int bestLift)
        {
            float bestCost = float.PositiveInfinity;
            (bestTip, bestLift) = (0, 0);
            for (int l = 0; l < c.LiftCount; l++)
            {
                float lift = math.min(c.Lifts[l], c.MostLift);
                for (int t = 0; t < c.TipCount; t++)
                {
                    float change = c.Tips[t] * c.TipCost + lift * c.LiftCost
                        + (math.abs(t - c.Tip) + math.abs(l - c.Lift)) * c.ChangeCost;
                    if (change >= bestCost)
                    {
                        continue; // worse even if it then needs no holding out
                    }

                    float need = math.max(0f, OutToClear(shield, c.Tips[t], lift, bestCost - change));
                    float beyond = math.distance(c.Grip + c.Up * lift + c.Ahead * need, c.Shoulder) - c.Reach;
                    float cost = change + need + math.max(0f, beyond) * c.OutOfReachCost;
                    if (cost < bestCost)
                    {
                        (bestCost, bestTip, bestLift) = (cost, t, l);
                    }
                }

                if (lift >= c.MostLift)
                {
                    break;
                }
            }
        }

        /// <summary>
        /// How far the shield must be held out (m) so that no spot of the body is in it, when it is
        /// tipped and raised by this much; negative with room to spare. Which spots are behind it is
        /// judged from where it is now.
        /// </summary>
        /// <param name="enough">Once it must go this far out, how much further does not matter.</param>
        [BurstCompile]
        public static float OutToClear(in Shield s, float tip, float lift, float enough)
        {
            math.sincos(math.radians(tip), out float sin, out float cos);
            float3 moved = s.UpInShield * lift + s.AheadInShield * s.Now;
            float perMetre = math.max(0.5f, s.AheadInShield.z * cos + s.AheadInShield.y * sin);
            float most = -NothingBehind;
            for (int i = 0; i < s.SpotCount; i++)
            {
                float3 p = s.Spots[i] - moved;
                int across = (int)math.floor((p.x - s.Corner.x) / s.Square);
                int up = (int)math.floor((p.y * cos - p.z * sin - s.Corner.y) / s.Square);
                if (across < 0 || up < 0 || across >= s.Across || up >= s.Up)
                {
                    continue; // beside it
                }

                float back = s.Back[across + up * s.Across];
                if (math.isinf(back))
                {
                    continue;
                }

                most = math.max(most, p.y * sin + p.z * cos - back);
                if (s.Now + (most + s.Room) / perMetre >= enough)
                {
                    break;
                }
            }

            return s.Now + (most + s.Room) / perMetre;
        }

        /// <summary>Adds the spots of one bone that can come behind a shield: those within these bounds of it (left, right, bottom, top).</summary>
        /// <returns>How many there are now.</returns>
        [BurstCompile]
        public static int Gather(float3* spots, int count, in float4x4 toShield, in float4 bounds, float3* into, int have)
        {
            for (int i = 0; i < count; i++)
            {
                float3 p = math.transform(toShield, spots[i]);
                if (p.x > bounds.x && p.x < bounds.y && p.y > bounds.z && p.y < bounds.w)
                {
                    into[have++] = p;
                }
            }

            return have;
        }

        // ------------------------------------------------------------------ small things

        private static float Sq(float x) => x * x;

        private static float DeltaAngle(float degrees)
        {
            degrees -= math.floor(degrees / 360f) * 360f;
            return degrees > 180f ? degrees - 360f : degrees;
        }

        /// <summary>What is left of it square to a direction of length 1.</summary>
        private static float3 Square(float3 v, float3 direction) => v - direction * math.dot(v, direction);

        private static float Angle(float3 a, float3 b)
        {
            float lengths = math.sqrt(math.lengthsq(a) * math.lengthsq(b));
            return lengths < 1e-15f ? 0f : math.degrees(math.acos(math.clamp(math.dot(a, b) / lengths, -1f, 1f)));
        }
    }
}
