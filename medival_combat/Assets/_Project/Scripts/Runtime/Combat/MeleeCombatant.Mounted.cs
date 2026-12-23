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

        private static int s_syncedFrame = -1;

        private float _saddleTurnGoal;
        private Vector3 _anchorBefore;
        private int _anchorFrame = -1;
        private Vector3 _carried;      // how far his mount (or a mount coming at him) took the blade since the last frame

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
            _carried = _anchorFrame == Time.frameCount - 1 && Ride != null ? Vector3.ClampMagnitude(anchor - _anchorBefore, 2f) : Vector3.zero;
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

            SyncBodies();
        }

        /// <summary>The colliders where the bodies are now: at a gallop, a physics step ago is half a stride off.</summary>
        internal static void SyncBodies()
        {
            if (Mount.All.Count > 0 && s_syncedFrame != Time.frameCount)
            {
                s_syncedFrame = Time.frameCount;
                Physics.SyncTransforms();
            }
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
            Vector3 mine = Ride != null ? Ride.Velocity : Vector3.zero;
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
