using MedievalCombat.Mounts;
using UnityEngine;

namespace MedievalCombat.Combat
{
    /// <summary>
    /// Fighting from the saddle, and against riders: whose body is his own, strikes that go to
    /// either side of the mount's neck, the mounts' speed in a blow, and a sweep that keeps up with
    /// a gallop.
    /// </summary>
    public sealed partial class MeleeCombatant
    {
        /// <summary>A cut goes at least this far to the side of the mount's nose (degrees).</summary>
        private const float BesideTheNeck = 34f;
        /// <summary>Looking within this of straight ahead, neither side is nearer.</summary>
        private const float StraightAhead = 6f;
        private const float SaddleTurnSpeed = 260f;
        /// <summary>How much harder a blow lands per m/s the mounts bring to it, and how far that goes.</summary>
        private const float RideDamagePerSpeed = 0.06f;
        private const float LeastRideFactor = 0.5f, MostRideFactor = 1.8f;

        /// <summary>From so many on, the colliders are brought up to date no oftener than they must.</summary>
        private const int ManyMen = 80;

        private static int s_synced = -1;

        /// <summary>His body, once it has had its limbs put away; null: he has them.</summary>
        internal Mannequin Limbs { get; set; }

        private float _saddleTurnGoal;
        private Vector3 _anchorBefore;
        private int _anchorFrame = -1;
        private Vector3 _carried;      // how far his mount (or a mount coming at him) took the blade since he last moved on

        /// <summary>The mount he is on, or null on foot. Set by his <see cref="Rider"/>.</summary>
        public Mount Ride { get; internal set; }

        /// <summary>How far his shoulders are turned from where he looks, to strike beside the mount's neck (degrees, right positive).</summary>
        public float SaddleTurn { get; private set; }

        /// <summary>Part of the fighter or of the mount under him: his weapon passes it by.</summary>
        internal bool IsOwn(Transform other) => other.IsChildOf(transform) || (Ride != null && other.IsChildOf(Ride.transform));

        private float GroundLevel => Ride != null ? Ride.transform.position.y : transform.position.y;

        /// <summary>Which way his shoulders turn for a cut from where he looks now.</summary>
        private void PlanSaddleTurn()
        {
            _saddleTurnGoal = 0f;
            if (Ride == null)
            {
                return;
            }

            float twist = Mathf.DeltaAngle(Ride.transform.eulerAngles.y, transform.eulerAngles.y);
            if (Mathf.Abs(twist) < BesideTheNeck)
            {
                // Straight ahead, the side of the hand that leads: across him the arm would bar his view.
                bool left = Mathf.Abs(twist) < StraightAhead ? weapon.IsTwoHanded && !weapon.RightHandOnSupportGrip : twist < 0f;
                _saddleTurnGoal = (left ? -BesideTheNeck : BesideTheNeck) - twist;
            }
        }

        /// <summary>Called first each frame: turns the shoulders, and measures how far he was carried.</summary>
        private void TickSaddle(float dt)
        {
            bool cutting = CurrentAttack == AttackKind.Swing && CurrentPhase is (Phase.Windup or Phase.Release);
            SaddleTurn = Ride == null ? 0f : Mathf.MoveTowards(SaddleTurn, cutting ? _saddleTurnGoal : 0f, SaddleTurnSpeed * dt);

            Vector3 anchor = viewAnchor.position;
            _carried = _anchorFrame == Beat.Before && Ride != null ? Vector3.ClampMagnitude(anchor - _anchorBefore, 2f) : Vector3.zero;
            _anchorBefore = anchor;
            _anchorFrame = Time.frameCount;
            if (CurrentPhase != Phase.Release || Mount.All.Count == 0)
            {
                return;
            }

            // Seen from a mount that comes at him, it is his blade that moves.
            Mount nearest = null;
            float near = 8f * 8f;
            foreach (Mount m in Mount.All)
            {
                float d = (m.transform.position - anchor).sqrMagnitude;
                if (m != Ride && !m.IsDead && d < near)
                {
                    near = d;
                    nearest = m;
                }
            }

            if (nearest != null)
            {
                _carried -= nearest.Velocity * dt;
            }

            SyncBodies(afterRiders: true);
        }

        /// <summary>The colliders where the bodies are now: at a gallop, a physics step ago is half a stride off.</summary>
        /// <param name="afterRiders">Everyone has moved for this frame, riders with their mounts: look again.</param>
        internal static void SyncBodies(bool afterRiders = false)
        {
            int now = Time.frameCount * 2 + (afterRiders ? 1 : 0);
            if (Mount.All.Count > 0 && s_synced < now)
            {
                Sync(now);
            }
        }

        /// <summary>
        /// The same for who only has to know who is about, not where his hand is: with hundreds of them it is dear,
        /// and where they were at the end of the last frame will do.
        /// </summary>
        internal static void SyncRoughly()
        {
            if (Active.Count < ManyMen || s_synced < Time.frameCount * 2 - 1)
            {
                SyncBodies();
            }
        }

        /// <summary>The colliders where everybody is drawn; in a crowd, where he was when the weapons moved this frame.</summary>
        internal static void SyncForArrows()
        {
            int now = Time.frameCount * 2 + 1;
            if (Active.Count < ManyMen || s_synced < now)
            {
                Sync(now);
            }
        }

        private static void Sync(int now)
        {
            using FrameCosts.Span cost = FrameCosts.Of(FrameCosts.Part.Syncs);
            s_synced = now;
            Physics.SyncTransforms();
        }

        /// <summary>Steps enough that nothing slips between two of them while he is carried along.</summary>
        private int WithCarry(int steps) =>
            _carried == Vector3.zero ? steps : Mathf.Max(steps, Mathf.CeilToInt(_carried.magnitude / 0.08f));

        /// <summary>Where the blade was at this step of the frame, against where it would be had he stood here all along.</summary>
        private Vector3 CarryAt(int step, int steps) => _carried * (step / (float)steps - 1f);

        /// <summary>The pose turned with his shoulders, about the upright through his neck.</summary>
        private Pose Turned(Pose pose)
        {
            if (SaddleTurn == 0f)
            {
                return pose;
            }

            Quaternion turn = Quaternion.AngleAxis(SaddleTurn, viewAnchor.InverseTransformDirection(Vector3.up));
            return new Pose(turn * pose.position, turn * pose.rotation);
        }

        /// <summary>What the mounts' speed adds to this blow (m/s): 0 when nobody rides.</summary>
        private float RideSpeed(Health owner, Vector3 point, Vector3 travelWorld, bool thrust)
        {
            Vector3 mine = Ride != null ? Ride.Velocity / Morale.Of(this) : Vector3.zero; // the blow is harder by that already
            Vector3 theirs = Vector3.zero;
            if (owner.TryGetComponent(out Mount mount))
            {
                theirs = mount.Velocity;
            }
            else if (owner.TryGetComponent(out MeleeCombatant other) && other.Ride != null)
            {
                theirs = other.Ride.Velocity;
            }

            return RideSpeed(mine - theirs, travelWorld, point - transform.TransformPoint(shoulderPivot), thrust);
        }

        /// <summary>
        /// The rule on its own: <paramref name="relative"/> is the attacker's mount's velocity less
        /// the target's. A thrust gains what of it goes along the point; a cut, what drives the
        /// edge on or what closes on the target, whichever is more. Negative takes away.
        /// </summary>
        public static float RideSpeed(Vector3 relative, Vector3 travel, Vector3 toTarget, bool thrust)
        {
            if (relative == Vector3.zero)
            {
                return 0f;
            }

            float along = Vector3.Dot(relative, travel.normalized);
            if (thrust)
            {
                return along;
            }

            toTarget.y = 0f;
            float closing = Vector3.Dot(relative, toTarget.normalized);
            along = Mathf.Max(along, 0f);
            return Mathf.Abs(closing) > along ? closing : along;
        }

        /// <summary>How much harder (or softer) a blow lands for that much speed from the mounts.</summary>
        public static float RideDamageFactor(float rideSpeed) =>
            Mathf.Clamp(1f + rideSpeed * RideDamagePerSpeed, LeastRideFactor, MostRideFactor);

        // ------------------------------------------------------------------ the couched lance

        /// <summary>Faster than this he can level his lance (m/s); slower than <see cref="LanceDropsAt"/> it comes up again.</summary>
        public const float LanceFrom = 6f, LanceDropsAt = 4.5f;
        /// <summary>He cannot hold it further round than this from the mount's nose (degrees).</summary>
        private const float LanceTwist = 75f;
        private const float LanceLevelTime = 0.3f;
        /// <summary>Let go sooner than this, it was a thrust he meant.</summary>
        private const float LanceTap = 0.18f;
        /// <summary>Only the head of the lance strikes; its shaft slides past (m).</summary>
        private const float LanceHead = 0.35f;
        /// <summary>Under the arm, against the ribs: lower and further out than a thrust starts (view space).</summary>
        private static readonly Vector3 LanceGrip = new Vector3(0.07f, -0.16f, 0f);

        /// <summary>Its line meets the line of sight this far past the point (m): what he looks at is what he hits.</summary>
        private const float LanceConverges = 0.8f;
        /// <summary>The passing point catches a body this far beside it (m).</summary>
        private const float LanceSpread = 0.1f;
        /// <summary>A lance pointing this near a rider's body is aimed at him, not at his mount (m).</summary>
        private const float LanceAim = 0.6f;

        private bool _lanceHeld;

        /// <summary>Riding fast enough, with a weapon long enough, and free to level it.</summary>
        public bool CanCouch => CanAttack && MayCouch;
        private bool MayCouch => Ride != null && weapon != null && weapon.Couchable && Ride.Motor.Speed >= LanceFrom && LanceFits;
        private bool LanceFits => Mathf.Abs(Mathf.DeltaAngle(Ride.transform.eulerAngles.y, transform.eulerAngles.y)) <= LanceTwist;
        /// <summary>The lance is level (or on its way there).</summary>
        public bool IsCouching => CurrentAttack == AttackKind.Lance && CurrentPhase is (Phase.Windup or Phase.Release);

        /// <summary>
        /// Levels the lance under his arm. It stays there, striking whatever its point rides into,
        /// until it hits, the mount slows or <see cref="LowerLance"/>.
        /// </summary>
        public bool TryCouchLance()
        {
            if (!CanCouch)
            {
                return false;
            }

            CurrentAttack = AttackKind.Lance;
            _windupTime = LanceLevelTime;
            _riposteUntil = float.NegativeInfinity;
            EnterPhase(Phase.Windup);
            _hitThisSwing.Clear();
            _crushedThisSwing.Clear();
            _lanceHeld = true;
            return true;
        }

        /// <summary>Lets the point come up again; right after the press, it becomes a thrust.</summary>
        public void LowerLance()
        {
            if (!_lanceHeld)
            {
                return;
            }

            _lanceHeld = false;
            if (!IsCouching)
            {
                return;
            }

            bool tapped = CurrentPhase == Phase.Windup && _phaseTime < LanceTap;
            RaiseLance();
            if (tapped)
            {
                EnterPhase(Phase.Idle);
                TryStartThrust();
            }
        }

        private void RaiseLance()
        {
            _lanceHeld = false;
            EnterPhase(Phase.Recovery);
            _phaseDuration = RecoveryTime;
        }

        private Pose LancePose()
        {
            Vector3 grip = thrustOrigin + ThrustDirection * Mathf.Lerp(weapon.ThrustDrawBack, weapon.ThrustExtension, 0.25f) + LanceGrip;
            Vector3 along = (Vector3.forward * (weapon.BladeEnd + LanceConverges) - grip).normalized;
            Quaternion guard = GuardPose().rotation;
            return new Pose(grip, Quaternion.FromToRotation(guard * Vector3.forward, along) * guard);
        }

        private void TickLance(float dt)
        {
            if (Ride == null || Ride.Motor.Speed < LanceDropsAt || !LanceFits)
            {
                RaiseLance();
                return;
            }

            if (CurrentPhase == Phase.Windup)
            {
                float t = _phaseTime / _windupTime;
                _currentPose = SwingMath.Blend(_blendFrom, LancePose(), SwingMath.SmoothStep01(t));
                if (t >= 1f)
                {
                    EnterPhase(Phase.Release);
                }

                return;
            }

            _currentPose = LancePose();
            Pose pose = Shown(_currentPose);
            Vector3 along = pose.rotation * Vector3.forward;
            Vector3 travelWorld = viewAnchor.TransformDirection(along).normalized;
            Vector3 tip = viewAnchor.TransformPoint(pose.position + along * weapon.BladeEnd);
            Vector3 head = tip - travelWorld * LanceHead;
            FindNearBlades();
            int steps = WithCarry(1);
            for (int step = 1; step <= steps; step++)
            {
                Vector3 carry = CarryAt(step, steps);
                bool stopped = CheckBlades(head + carry, tip + carry, travelWorld)
                               || CheckBodiesAndEnvironment(head + carry, tip + carry, weapon.BladeEnd - LanceHead, weapon.BladeEnd,
                                   travelWorld, 0f, 0f);
                if (stopped || _hitThisSwing.Count > 0)
                {
                    _lanceHeld = false;
                    if (CurrentPhase == Phase.Release)
                    {
                        RaiseLance();
                    }

                    return;
                }
            }
        }

        /// <summary>
        /// A mount whose rider this lance is aimed at: it goes over the neck and past the shoulder
        /// to the man. Aimed lower, it strikes the mount.
        /// </summary>
        private static bool IsAimedOver(Health owner, Vector3 tip, Vector3 along)
        {
            if (!owner.TryGetComponent(out Mount mount) || mount.Rider == null)
            {
                return false;
            }

            Vector3 seat = mount.Rider.transform.position;
            return SwingMath.SegmentSegmentClosest(tip, tip + along * 6f, seat + Vector3.up * 0.9f, seat + Vector3.up * 1.75f, out _, out _)
                   < LanceAim * LanceAim;
        }

        /// <summary>How fast his lance and this man come at each other, along the lance (m/s).</summary>
        private float LanceSpeedAt(MeleeCombatant bearer)
        {
            GetBladeSegment(out Vector3 grip, out Vector3 tip);
            return bearer._health != null ? RideSpeed(bearer._health, tip, tip - grip, thrust: true) : 0f;
        }

        /// <summary>His lance is blunt and hurts nobody. Asked for whoever it strikes, man or mount, whether it throws him; null: it is a lance of war.</summary>
        public System.Func<Health, HitInfo, bool> Blunt { get; set; }

        /// <summary>A lance throws whoever it hits: out of the saddle, or off his feet.</summary>
        private static void Unseat(Health owner, in HitInfo hit)
        {
            if (!owner.IsDead && owner.TryGetComponent(out HitReactions reactions) && !reactions.IsDown)
            {
                reactions.React(HitReactionTier.Knockdown, hit);
            }
        }

        /// <summary>A rider and his mount: a blow counts for the one it reaches first.</summary>
        private static Health PartnerOf(Health owner)
        {
            if (owner.TryGetComponent(out Mount mount))
            {
                return mount.Rider != null ? mount.Rider.GetComponent<Health>() : null;
            }

            return owner.TryGetComponent(out MeleeCombatant rider) && rider.Ride != null ? rider.Ride.Health : null;
        }

        private bool ReachesPartnerFirst(Health owner, in Candidate candidate)
        {
            Health partner = PartnerOf(owner);
            if (partner == null || !_candidates.TryGetValue(partner, out Candidate other))
            {
                return false;
            }

            return Mathf.Approximately(other.Distance, candidate.Distance) ? other.AlongBlade < candidate.AlongBlade : other.Distance < candidate.Distance;
        }
    }
}
