using MedievalCombat.Combat;
using UnityEngine;

namespace MedievalCombat.AI
{
    /// <summary>
    /// The duelist and bows. With one: keeps its distance, circles, draws, aims ahead of a moving
    /// target and above a far one; whoever gets close he meets with his side arm (<see cref="MindsArrows"/>), or
    /// kicks if he has none. Against one: raises its shield while
    /// the string is back, or zigzags without a shield, and runs in between arrows.
    /// </summary>
    public sealed partial class DuelistBrain
    {
        [Header("With a bow")]
        [Tooltip("Backs away from an opponent nearer than this (m).")]
        [SerializeField, Min(1f)] private float archerNear = 7f;
        [Tooltip("Walks closer to an opponent further than this (m).")]
        [SerializeField, Min(1f)] private float archerFar = 15f;
        [Tooltip("Lets the bow down, or does not draw, with the opponent nearer than this (m).")]
        [SerializeField, Min(0.5f)] private float tooCloseToShoot = 2.2f;

        /// <summary>A man at a rail shows from here up: his shoulders (m).</summary>
        private const float BehindRail = 1.45f;
        /// <summary>Whoever is so much higher stands behind battlements (m).</summary>
        private const float OnAWall = 5f;

        private static readonly RaycastHit[] SightHits = new RaycastHit[32];

        private Vector3 _opponentWas;
        private bool _opponentKnown;
        private Vector3 _opponentVelocity;
        private bool _inSight = true;
        private float _nextLook;
        private Vector2 _aimError;
        private float _aimFor;
        private float _dodge = 1f;
        private float _nextDodgeChange;

        /// <summary>Arrows loosed (counted for tests).</summary>
        public int ShotsLoosed { get; private set; }

        /// <summary>The opponent is drawing or has just loosed.</summary>
        private bool OpponentShoots => opponent.HasBow && (opponent.IsDrawing || ArrowComing
            || (opponent.CurrentAttack == AttackKind.Shot && opponent.CurrentPhase == MeleeCombatant.Phase.Release));

        private bool ArrowComing
        {
            get
            {
                foreach (Arrow arrow in Arrow.InFlight)
                {
                    if (arrow.Shooter == opponent
                        && Vector3.Dot(arrow.Velocity, transform.position - arrow.transform.position) > 0f)
                    {
                        return true;
                    }
                }

                return false;
            }
        }

        /// <summary>Follows how the opponent moves and whether anything stands in between.</summary>
        private void WatchOpponent(float dt)
        {
            Vector3 now = opponent.transform.position;
            if (_opponentKnown && dt > 1e-5f)
            {
                Vector3 velocity = Vector3.ClampMagnitude((now - _opponentWas) / dt, Theirs != null ? 20f : 8f);
                _opponentVelocity = Vector3.Lerp(_opponentVelocity, velocity, 1f - Mathf.Exp(-8f * dt));
            }

            bool isNew = !_opponentKnown;
            _opponentWas = now;
            _opponentKnown = true;
            if (_self.HasBow && Time.time >= _nextLook)
            {
                _nextLook = Time.time + 0.15f;
                Vector3 eye = Eye;
                Vector3 way = Chest(opponent) - eye;
                if (isNew)
                {
                    _inSight = !Blocked(eye, way);
                }
                else
                {
                    Sights.Ask(this, opponent, eye, way);
                }

                _friendInWay = FriendBefore(eye, now - eye);
            }
        }

        /// <summary>Told at the end of the frame, with all the other archers, whether anything stands between him and this one.</summary>
        internal void EndWatch(MeleeCombatant one, bool isFree)
        {
            if (one == opponent)
            {
                _inSight = isFree;
            }
        }

        private Vector3 Eye => _self.ViewAnchor != null ? _self.ViewAnchor.position : transform.position + Vector3.up * 1.6f;

        /// <summary>What to aim at: the chest; of one behind the rail of a tower or up on a wall, what he shows over it.</summary>
        private Vector3 Chest(MeleeCombatant one)
        {
            float higher = one.transform.position.y - transform.position.y;
            float up = higher > OnAWall || (higher > SameLevel && Climbing.Ladder.Under(one.transform.position) != null) ? BehindRail : aimHeight;
            return one.transform.position + Vector3.up * up;
        }

        /// <summary>Anything that is not a fighter stands on the way (for a walk, the edge of the field too).</summary>
        internal static bool Blocked(Vector3 from, Vector3 way, bool walking = false)
        {
            int count = Physics.RaycastNonAlloc(from, way.normalized, SightHits, way.magnitude, ~0, QueryTriggerInteraction.Ignore);
            for (int i = 0; i < count; i++)
            {
                Collider other = SightHits[i].collider;
                if ((walking && other.TryGetComponent(out Arena.InvisibleWall _)) || BarsTheWay(other))
                {
                    return true;
                }
            }

            return false;
        }

        /// <summary>Scenery, and nothing that anybody rides, wears or is.</summary>
        internal static bool BarsTheWay(Collider other) => MeleeCombatant.IsEnvironment(other) && other.GetComponentInParent<MeleeCombatant>() == null;

        /// <summary>Where it looks (world): the opponent's chest, or where an arrow has to be aimed to reach it.</summary>
        private Vector3 AimTarget()
        {
            Vector3 chest = _aimAtMount && Theirs != null
                ? Theirs.transform.position + Vector3.up * (Theirs.Definition.Height * 0.62f) + Theirs.transform.forward * (Theirs.Definition.Length * 0.15f)
                : _goesForLegs ? opponent.transform.position + Vector3.up * legHeight : Chest(opponent);
            if (!_self.IsDrawing || _self.ViewAnchor == null)
            {
                return chest;
            }

            Vector3 eye = _self.ViewAnchor.position;
            float speed = _self.Weapon.ArrowSpeedRange.y;
            float distance = Vector3.Distance(eye, chest);
            float drag = _self.Weapon.ArrowPrefab != null ? _self.Weapon.ArrowPrefab.Drag : 0f;
            chest += _opponentVelocity * (profile.aimLead * distance / speed * (1f + drag * distance * 0.5f)); // the air slows it on the way
            chest = Arrow.AimFor(eye, chest, speed, drag);
            Vector3 way = chest - eye;
            Quaternion facing = Quaternion.LookRotation(way);
            return eye + facing * Quaternion.Euler(-_aimError.y, _aimError.x, 0f) * Vector3.forward * way.magnitude;
        }

        private bool OnTarget
        {
            get
            {
                Transform eye = _self.ViewAnchor;
                return eye == null || Vector3.Angle(eye.forward, AimTarget() - eye.position) < 1f;
            }
        }

        private void MoveAsArcher()
        {
            float distance = Distance;
            if (_self.IsAttacking && _self.CurrentAttack == AttackKind.Kick)
            {
                Walk(Vector2.zero, false);
                return;
            }

            if (ShootsFromTheRanks())
            {
                return;
            }

            const float hides = 32f; // from no further off does the rail of a tower hide anybody (m)
            bool up = Above != null;
            float far = Squad != null ? BattleRange : archerFar, near = archerNear;
            if (up)
            {
                (near, far) = (HiddenWithin, Mathf.Max(far, ShootsUpFrom + 6f));
            }

            float forward = 0f;
            if (!_inSight && up)
            {
                forward = distance < hides ? -0.8f : 0f; // the rail hides him from close by
            }
            else if (!_inSight || distance > far || (_kickPlanned && distance > _self.ApproximateKickReach - 0.25f))
            {
                forward = 1f;
            }
            else if (distance < near)
            {
                forward = distance < near * 0.6f || _defense == Defense.Backstep ? -1f : -0.6f;
            }

            if (Time.time >= _nextStrafeChange)
            {
                float r = Roll();
                _strafe = r < 0.4f ? -0.6f : r < 0.8f ? 0.6f : 0f;
                _nextStrafeChange = Time.time + Mathf.Lerp(0.8f, 2.4f, Roll());
            }

            float strafe = _defense == Defense.Dodge ? DodgeSide() : _friendInWay ? (_strafe < 0f ? -0.8f : 0.8f) : _strafe;
            Vector3 chest = transform.position + Vector3.up;
            if (forward < 0f && Blocked(chest, -transform.forward * 1.5f, walking: true))
            {
                // Its back to a wall: slips out along it.
                forward = 0f;
                strafe = strafe < 0f ? -1f : 1f;
            }

            if (Mathf.Abs(strafe) > 0.01f && Blocked(chest, transform.right * (Mathf.Sign(strafe) * 1.2f), walking: true))
            {
                strafe = -strafe;
                _strafe = -_strafe;
                _dodge = -_dodge;
            }

            Walk(new Vector2(strafe, forward), forward > 0f && distance > far + 4f);
        }

        /// <summary>Quick steps from side to side, at a rhythm that is hard to lead.</summary>
        private float DodgeSide()
        {
            if (Time.time >= _nextDodgeChange)
            {
                _dodge = -_dodge;
                _nextDodgeChange = Time.time + Mathf.Lerp(0.3f, 0.8f, Roll());
            }

            return _dodge;
        }

        private void Shoot()
        {
            float distance = Apart;
            bool holdsFire = Squad != null && Squad.HoldsFire;
            if (_inSight && (holdsFire || _self.Draw > 0.5f))
            {
                _hadUseAt = Time.time;
            }

            if (_self.IsDrawing)
            {
                if (holdsFire)
                {
                    _self.CancelDraw();
                    return;
                }

                if (distance < tooCloseToShoot && !_self.CanLoose)
                {
                    _self.CancelDraw(); // caught with half a draw: get rid of them first
                    return;
                }

                // Aims as long as it means to, but does not wait for someone running at it.
                bool aimed = _self.HeldAtFullDraw >= _aimFor || (_self.Draw > 0.75f && distance < archerNear * 0.6f);
                if (aimed && _inSight && !_friendInWay && OnTarget && _self.ReleaseShot())
                {
                    ShotsLoosed++;
                    AttacksStarted++;
                    _nextAttackAt = Time.time + Range(profile.attackInterval);
                }

                return;
            }

            if (!_self.CanAttack)
            {
                return;
            }

            if (distance > _self.ApproximateKickReach + 0.5f || Mine != null)
            {
                _kickPlanned = false;
            }
            else if (!_kickPlanned && Time.time >= _nextAttackAt)
            {
                // Someone right in front: steps in and kicks them off, or keeps backing away.
                _kickPlanned = Roll() < profile.kickChance;
                _nextAttackAt = Time.time + Range(profile.attackInterval) * 0.5f;
            }

            if (_kickPlanned)
            {
                if (distance <= _self.ApproximateKickReach - 0.2f && _self.TryStartKick())
                {
                    _kickPlanned = false;
                    KicksStarted++;
                    AttacksStarted++;
                }

                return;
            }

            if (holdsFire || distance < tooCloseToShoot || !_inSight || _friendInWay || Time.time < _nextAttackAt || TakesBetterArrow() || !_self.TryStartDraw())
            {
                return;
            }

            // How far off this arrow will be: less up and down, so a poor shot is not a lucky head shot.
            float angle = Roll() * Mathf.PI * 2f;
            float off = Mathf.Sqrt(Roll()) * profile.aimSpread;
            _aimError = new Vector2(Mathf.Cos(angle), Mathf.Sin(angle) * 0.5f) * off;
            _aimFor = Range(profile.aimTime);
            if (Theirs != null)
            {
                Judge();
            }
        }
    }
}
