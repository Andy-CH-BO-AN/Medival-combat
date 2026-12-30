using MedievalCombat.Combat;
using UnityEngine;

namespace MedievalCombat.AI
{
    /// <summary>
    /// Archery support for town and garrison guards: aims ahead of a moving target with arrow-drop
    /// compensation, checks line of sight and friendly fire, and holds elevated posts (watchtowers,
    /// battlements, walls, keep roof) without stepping off ledges. Like the duelist he has a side arm for whoever
    /// gets at him, and for when his arrows are gone; on his post he never runs out.
    /// </summary>
    public sealed partial class TownVillagerBrain
    {
        private const float ArcherNear = 7f;
        private const float ArcherFar = 18f;
        private const float TooCloseToShoot = 2.2f;
        private const float SameLevelDelta = 1.6f;

        private static readonly RaycastHit[] SightHits = new RaycastHit[24];

        private Vector3 _targetWas;
        private bool _targetKnown;
        private Vector3 _targetVelocity;
        private bool _inSight = true;
        private bool _friendInWay;
        private float _nextLook;
        private Vector2 _aimError;
        private float _aimFor;

        /// <summary>As the duelist's (m, s).</summary>
        private const float SideArmWithin = 3.8f, BowAgainFrom = 8f, BowAgainAtPost = 5f, BowAgainAfter = 1.2f;

        private float _clearSince = float.PositiveInfinity;

        /// <summary>He has room and arrows, and takes up his bow in a moment: running after his man he would lose that room again.</summary>
        private bool IsAboutToTakeUpBow => _self.HasSlungBow && !float.IsPositiveInfinity(_clearSince);

        /// <summary>Which weapon is in his hand, and whether there are arrows for it.</summary>
        private void MindArrows()
        {
            if (!_self.HasBow && !_self.HasSlungBow)
            {
                return;
            }

            if (!_self.HasOwnArrows)
            {
                _self.Arrows = Quiver.Of(_self.Tier);
            }

            bool peace = !IsProvoked || Target == null;
            if (peace || (_holdPost && _self.Arrows.IsEmpty))
            {
                _self.Arrows.Refill();
            }

            bool loosing = _self.CurrentAttack == AttackKind.Shot
                && ((_self.IsDrawing && _self.Draw > 0.7f) || _self.CurrentPhase == MeleeCombatant.Phase.Release);
            float apart = peace ? float.PositiveInfinity : FlatToTarget().magnitude;
            bool sameLevel = !peace && Mathf.Abs(Target.position.y - transform.position.y) < SameLevelDelta;
            bool rider = _targetCombatant != null && _targetCombatant.Ride != null; // gone before the sword is out
            if (_self.HasBow)
            {
                bool upon = sameLevel && apart < SideArmWithin && !rider && _self.Ride == null;
                if (!peace && !loosing && (_self.Arrows.IsEmpty || upon) && _self.TryDrawSideArm())
                {
                    _clearSince = float.PositiveInfinity;
                    _ringRadius = Mathf.Max(_ringRadius, Mathf.Max(_self.ApproximateReach, _self.ApproximateThrustReach) + 0.35f);
                }

                return;
            }

            if (_self.Arrows.IsEmpty || (sameLevel && apart < (_holdPost ? BowAgainAtPost : BowAgainFrom)))
            {
                _clearSince = float.PositiveInfinity;
                return;
            }

            _clearSince = Mathf.Min(_clearSince, Time.time);
            if (Time.time > _clearSince + BowAgainAfter && !_self.IsAttacking && _self.TryTakeUpBow())
            {
                LowerBlock();
            }
        }

        /// <summary>Arrows loosed by this guard (used for verification tests).</summary>
        public int ShotsLoosed { get; private set; }

        private void WatchTarget(float dt)
        {
            if (Target == null)
            {
                return;
            }

            Vector3 now = Target.position;
            if (_targetKnown && dt > 1e-5f)
            {
                Vector3 vel = Vector3.ClampMagnitude((now - _targetWas) / dt, 18f);
                _targetVelocity = Vector3.Lerp(_targetVelocity, vel, 1f - Mathf.Exp(-8f * dt));
            }

            _targetWas = now;
            _targetKnown = true;

            if (_self.HasBow && Time.time >= _nextLook)
            {
                _nextLook = Time.time + 0.2f;
                Vector3 eye = _self.ViewAnchor != null ? _self.ViewAnchor.position : transform.position + Vector3.up * 1.6f;
                Vector3 chest = Target.position + Vector3.up * aimHeight;
                _inSight = !SightBlocked(eye, chest - eye);
                _friendInWay = FriendInLine(eye, chest);
            }
        }

        private static bool SightBlocked(Vector3 from, Vector3 way)
        {
            float len = way.magnitude;
            if (len < 0.2f)
            {
                return false;
            }

            int count = Physics.RaycastNonAlloc(from, way / len, SightHits, len, ~0, QueryTriggerInteraction.Ignore);
            for (int i = 0; i < count; i++)
            {
                Collider other = SightHits[i].collider;
                if (MeleeCombatant.IsEnvironment(other) && other.GetComponentInParent<MeleeCombatant>() == null)
                {
                    return true;
                }
            }

            return false;
        }

        private bool FriendInLine(Vector3 eye, Vector3 targetPoint)
        {
            Vector3 to = targetPoint - eye;
            float dist = to.magnitude;
            if (dist < 1f)
            {
                return false;
            }

            Vector3 dir = to / dist;
            for (int i = 0; i < Active.Count; i++)
            {
                TownVillagerBrain other = Active[i];
                if (other == null || other == this || other._townScope != _townScope || other._health.IsDead)
                {
                    continue;
                }

                Vector3 rel = other.transform.position + Vector3.up * 1.1f - eye;
                float along = Vector3.Dot(rel, dir);
                if (along <= 0.5f || along >= dist - 0.5f)
                {
                    continue;
                }

                if ((rel - dir * along).sqrMagnitude < 0.45f * 0.45f)
                {
                    return true;
                }
            }

            return false;
        }

        private Vector3 AimPoint()
        {
            Vector3 chest = Target.position + Vector3.up * aimHeight;
            if (!_self.IsDrawing || _self.ViewAnchor == null)
            {
                return chest;
            }

            Vector3 eye = _self.ViewAnchor.position;
            float speed = _self.Weapon.ArrowSpeedRange.y;
            float distance = Vector3.Distance(eye, chest);
            chest += _targetVelocity * (0.75f * distance / Mathf.Max(1f, speed));
            chest += Vector3.up * Arrow.Drop(speed, distance);
            Vector3 way = chest - eye;
            if (way.sqrMagnitude < 1e-4f)
            {
                return chest;
            }

            Quaternion facing = Quaternion.LookRotation(way);
            return eye + facing * Quaternion.Euler(-_aimError.y, _aimError.x, 0f) * Vector3.forward * way.magnitude;
        }

        private bool ArcherOnTarget
        {
            get
            {
                Transform eye = _self.ViewAnchor;
                return eye == null || Vector3.Angle(eye.forward, AimPoint() - eye.position) < 2.2f;
            }
        }

        private void MoveAsArcher(float dt)
        {
            if (_holdPost)
            {
                _motor.SetMoveInput(Vector2.zero, false);
                return;
            }

            if (_self.IsAttacking && _self.CurrentAttack == AttackKind.Kick)
            {
                _motor.SetMoveInput(Vector2.zero, false);
                return;
            }

            _motor.SpeedScale = _self.MoveScale;
            if (!_inSight)
            {
                Vector3 way = Toward(Target.position) - transform.position;
                if (GoesRound)
                {
                    way.y = 0f;
                    way.Normalize();
                    _motor.SetMoveInput(new Vector2(Vector3.Dot(way, transform.right), Vector3.Dot(way, transform.forward)), false);
                    return;
                }
            }

            float distance = FlatToTarget().magnitude;
            float forward = 0f;
            if (!_inSight || distance > ArcherFar)
            {
                forward = 1f;
            }
            else if (distance < ArcherNear)
            {
                forward = -0.7f;
            }

            if (Time.time >= _nextOrbitFlipAt)
            {
                _orbitDir = Roll() < 0.5f ? -1f : 1f;
                _nextOrbitFlipAt = Time.time + Mathf.Lerp(1.2f, 2.6f, Roll());
            }

            float strafe = _friendInWay ? _orbitDir * 0.8f : _orbitDir * 0.35f;
            _motor.SetMoveInput(new Vector2(strafe, forward), forward > 0f && distance > ArcherFar + 5f);
        }

        private void Shoot()
        {
            float apart = Vector3.Distance(Target.position, transform.position);
            bool sameLevel = Mathf.Abs(Target.position.y - transform.position.y) < SameLevelDelta;

            if (_self.IsDrawing)
            {
                if (sameLevel && apart < TooCloseToShoot && !_self.CanLoose)
                {
                    _self.CancelDraw();
                    return;
                }

                bool aimed = _self.HeldAtFullDraw >= _aimFor || (_self.Draw > 0.75f && apart < ArcherNear * 0.6f);
                if (aimed && _inSight && !_friendInWay && ArcherOnTarget && _self.ReleaseShot())
                {
                    ShotsLoosed++;
                    AttacksStarted++;
                    _nextAttackAt = Time.time + Range(attackInterval);
                }

                return;
            }

            if (!_self.CanAttack)
            {
                return;
            }

            if (sameLevel && apart <= _self.ApproximateKickReach - 0.1f && Time.time >= _nextAttackAt && _self.Ride == null)
            {
                if (_self.TryStartKick())
                {
                    KicksStarted++;
                    AttacksStarted++;
                    _nextAttackAt = Time.time + Range(attackInterval) * 0.6f;
                }

                return;
            }

            float maxShot = aggroRadius + 12f;
            if ((sameLevel && apart < TooCloseToShoot) || apart > maxShot || !_inSight || _friendInWay || Time.time < _nextAttackAt)
            {
                return;
            }

            if (_self.Arrows.HasChoice && _targetCombatant != null
                && _self.TryNock(ArrowRules.BestAgainst(_targetCombatant.Armour.torso, _self.Arrows)))
            {
                return;
            }

            if (!_self.TryStartDraw())
            {
                return;
            }

            float angle = Roll() * Mathf.PI * 2f;
            float spread = Mathf.Sqrt(Roll()) * 1.8f;
            _aimError = new Vector2(Mathf.Cos(angle), Mathf.Sin(angle) * 0.5f) * spread;
            _aimFor = Mathf.Lerp(0.35f, 0.85f, Roll());
        }
    }
}
