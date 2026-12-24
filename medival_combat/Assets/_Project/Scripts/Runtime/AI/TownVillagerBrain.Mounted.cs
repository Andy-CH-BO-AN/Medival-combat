using MedievalCombat.Arena;
using MedievalCombat.Combat;
using MedievalCombat.Mounts;
using UnityEngine;

namespace MedievalCombat.AI
{
    /// <summary>
    /// Mounted combat for patrolling cavalry guards: charges past the target, swings or thrusts on
    /// the pass (or levels a lance), rides out to turn round, and seamlessly falls back to foot
    /// combat if dismounted or the horse falls.
    /// </summary>
    public sealed partial class TownVillagerBrain
    {
        private static readonly float[] SteerWays = { 0f, 30f, -30f, 60f, -60f, 95f, -95f };

        private bool _ridingOut;
        private float _rideOutUntil;
        private float _passSide = 1f;
        private float _mountStuckFor;
        private float _mountBackUntil;
        private float _mountBlockedSide;

        private void StopMount()
        {
            Mount mine = _self != null ? _self.Ride : null;
            if (mine != null)
            {
                mine.Motor.Steer(0f, 0f, false);
                _self.LowerLance();
            }
        }

        private void FaceMounted(float dt)
        {
            Mount mine = _self.Ride;
            Vector3 aimPoint = _self.HasBow ? AimPoint() : Target.position + Vector3.up * aimHeight;
            Vector3 to = aimPoint - transform.position;
            to.y = 0f;
            if (to.sqrMagnitude < 1e-4f)
            {
                return;
            }

            float now = mine.Rider.Twist;
            float wanted = Vector3.SignedAngle(mine.transform.forward, to, Vector3.up);
            if (Mathf.Abs(wanted) > Rider.LookLimit)
            {
                wanted = Rider.LookLimit * (now >= 0f ? 1f : -1f);
            }

            float yaw = Mathf.Clamp(wanted - now, -turnSpeed * dt, turnSpeed * dt);
            float pitchDelta = 0f;
            if (_self.ViewAnchor != null)
            {
                Vector3 aim = aimPoint - _self.ViewAnchor.position;
                float pitchWanted = Mathf.Atan2(-aim.y, new Vector2(aim.x, aim.z).magnitude) * Mathf.Rad2Deg;
                pitchDelta = Mathf.Clamp(_motor.Pitch - pitchWanted, -turnSpeed * dt, turnSpeed * dt);
            }

            _motor.AddLook(new Vector2(yaw, pitchDelta));
        }

        private void RideInCombat(float dt)
        {
            Mount mine = _self.Ride;
            Transform mount = mine.transform;
            Vector3 to = FlatToTarget();
            float distance = to.magnitude;
            float bearing = Vector3.SignedAngle(mount.forward, to, Vector3.up);

            if (!_ridingOut && Mathf.Abs(bearing) > 95f && distance < 10f)
            {
                _ridingOut = true;
                _rideOutUntil = Time.time + 2.8f;
                _self.LowerLance();
            }
            else if (_ridingOut && (distance > 14f || Time.time > _rideOutUntil))
            {
                _ridingOut = false;
                _passSide = bearing >= -10f ? 1f : -1f;
            }

            if (_ridingOut)
            {
                HeadMounted(dt, Quaternion.AngleAxis(-_passSide * 12f, Vector3.up) * mount.forward, 0.85f, false);
                return;
            }

            Vector3 dir = distance > 0.1f ? to / distance : mount.forward;
            float beside = _self.Weapon.Couchable ? 0.35f : 0.95f;
            Vector3 meet = to - Vector3.Cross(Vector3.up, dir) * (_passSide * beside);
            float off = Mathf.Abs(Vector3.SignedAngle(mount.forward, meet, Vector3.up));
            HeadMounted(dt, meet, off > 65f ? 0.65f : 1f, off < 28f && distance > 8f);
        }

        private void HeadMounted(float dt, Vector3 way, float drive, bool full)
        {
            Mount mine = _self.Ride;
            MountMotor motor = mine.Motor;
            Transform mount = mine.transform;
            way.y = 0f;
            way = way.sqrMagnitude > 1e-4f ? way.normalized : mount.forward;

            if (Time.time < _mountBackUntil)
            {
                motor.Steer(-0.8f, _mountBlockedSide >= 0f ? -1f : 1f, false);
                return;
            }

            float look = 5f + Mathf.Abs(motor.Speed) * 1.4f;
            Vector3 from = mount.position + Vector3.up * (mine.Definition.Height * 0.6f);
            float best = 0f, longest = -1f;
            foreach (float turn in SteerWays)
            {
                float angle = _mountBlockedSide < 0f ? -turn : turn;
                float clear = MountedClearFor(from, Quaternion.AngleAxis(angle, Vector3.up) * way, look);
                if (clear >= look)
                {
                    best = angle;
                    break;
                }

                if (clear > longest)
                {
                    longest = clear;
                    best = angle;
                }
            }

            _mountBlockedSide = Mathf.Abs(best) > 1f ? Mathf.Sign(best) : 0f;
            Vector3 heading = Quaternion.AngleAxis(best, Vector3.up) * way;
            float bearing = Vector3.SignedAngle(mount.forward, heading, Vector3.up);
            float ahead = MountedClearFor(from, mount.forward, look);
            if (ahead < look * 0.6f)
            {
                full = false;
                drive = Mathf.Min(drive, 0.55f);
            }

            motor.Steer(drive, Mathf.Clamp(bearing / 25f, -1f, 1f), full && ahead >= 12f);

            _mountStuckFor = Mathf.Abs(motor.Speed) < 0.7f ? _mountStuckFor + dt : 0f;
            if (_mountStuckFor > 1.2f)
            {
                _mountStuckFor = 0f;
                _mountBackUntil = Time.time + 0.9f;
            }
        }

        internal static float MountedClearFor(Vector3 from, Vector3 way, float far)
        {
            float clear = RidingLimits.Clear(from, way, far);
            int count = Physics.SphereCastNonAlloc(from, 0.35f, way, SightHits, far, ~0, QueryTriggerInteraction.Ignore);
            for (int i = 0; i < count; i++)
            {
                RaycastHit hit = SightHits[i];
                bool wall = hit.collider.TryGetComponent(out InvisibleWall _)
                    || (MeleeCombatant.IsEnvironment(hit.collider) && hit.collider.GetComponentInParent<MeleeCombatant>() == null);
                if (wall && hit.normal.y < 0.6f)
                {
                    clear = Mathf.Min(clear, hit.distance);
                }
            }

            return clear;
        }

        private void AttackMounted()
        {
            Mount mine = _self.Ride;
            Vector3 to = FlatToTarget();
            float distance = to.magnitude;

            if (!_self.IsCouching && _self.CanCouch && !_ridingOut && distance is > 5f and < 18f
                && Vector3.Angle(mine.transform.forward, to) < 35f)
            {
                if (_self.TryCouchLance())
                {
                    AttacksStarted++;
                    return;
                }
            }

            if (_self.IsCouching || !_self.CanAttack || Time.time < _nextAttackAt)
            {
                return;
            }

            float reach = Mathf.Max(_self.ApproximateReach, _self.ApproximateThrustReach) + Mathf.Max(0f, mine.Motor.Speed) * 0.25f + 0.35f;
            if (distance > reach || Vector3.Angle(transform.forward, to) > 65f)
            {
                return;
            }

            bool thrust = _self.CanThrust && Roll() < 0.45f;
            bool started = thrust ? _self.TryStartThrust() : _self.TryStartAttack(PickHookDirection());
            if (started)
            {
                AttacksStarted++;
                _nextAttackAt = Time.time + Range(attackInterval) * 0.75f;
            }
        }
    }
}
