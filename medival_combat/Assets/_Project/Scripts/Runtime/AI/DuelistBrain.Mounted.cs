using MedievalCombat.Arena;
using MedievalCombat.Combat;
using MedievalCombat.Mounts;
using UnityEngine;

namespace MedievalCombat.AI
{
    /// <summary>
    /// The duelist and mounts. In the saddle he charges past his opponent, strikes as they meet
    /// (with a long weapon he levels it like a lance), rides out and turns round; with a bow he
    /// circles at a distance and shoots. He looks ahead for walls and trees and steers clear of
    /// them early, and rides out no further than there is room. On foot against a rider he steps out of the way of a charge, or with a spear
    /// meets it with the point, and strikes or shoots at the mount as often as at the man.
    /// </summary>
    public sealed partial class DuelistBrain
    {
        private enum Pass
        {
            Charge,
            RideOut,
        }

        /// <summary>He rides out this far before he turns for the next charge (m), where there is room; in a narrow place less, but not less than the second.</summary>
        private const float RideOutTo = 20f, RideOutAtLeast = 8f;
        /// <summary>The room round the opponent is looked at this often (s), and no further than this (m).</summary>
        private const float RoomEvery = 1f, RoomSeen = 30f;
        /// <summary>He rides flat out only with this much way before him (m).</summary>
        private const float GallopRoom = 16f;
        /// <summary>With less room than this round about he gallops only to charge, and canters away again (m).</summary>
        private const float OpenField = 24f;
        private const float RideOutSeconds = 3.5f;
        private const float TurnSeconds = 6f;
        /// <summary>He follows on a tail this long before he gives it up.</summary>
        private const float TailSeconds = 2f;
        /// <summary>A mounted archer circles at this distance (m), and where there is less room nearer, but no nearer than the second.</summary>
        private const float CircleAt = 20f, CircleAtLeast = 9f;
        /// <summary>How far round he can still shoot well (degrees from the mount's nose).</summary>
        private const float ShootBehind = 120f;
        /// <summary>How far beside a rider, and beside a man on foot, he passes (m).</summary>
        private const float PassRider = 1.55f, PassFootman = 0.95f;
        /// <summary>With a lance he rides nearly at a man on foot: who steps aside is still within the point's reach (m).</summary>
        private const float LanceFootman = 0.3f;
        /// <summary>His mount stops this far before a wall of shields, from its nose to the man (m).</summary>
        private const float BeforeShields = 1.6f;
        /// <summary>The same where he presses on: near enough for a spear or a sword to reach over them.</summary>
        private const float InThePress = 0.75f;
        /// <summary>Behind his own he waits so long before he looks for a way round them (s).</summary>
        private const float WaitsHisTurn = 5f;
        /// <summary>How much nearer the two may still come than it looks (m).</summary>
        private const float Swerve = 0.7f;
        /// <summary>Someone riding faster than this at him is a charge (m/s).</summary>
        private const float ChargeSpeed = 4f;

        /// <summary>This near to his man he goes round nobody any more (m).</summary>
        private const float ComesToBlows = 4.5f;

        private static readonly float[] Ways = { 0f, 25f, -25f, 50f, -50f, 80f, -80f, 115f, -115f, 150f, -150f };

        private Pass _pass;
        private float _passUntil;
        private float _turnUntil;
        private float _tailing;
        private bool _breakingOff;
        private float _side = 1f;           // 1: he keeps the opponent on his right
        private bool _sideChosen;
        private bool _rideDown;             // straight at a man on foot, to run him over
        private bool _lanceDecided;
        private bool _lancePlanned;
        private bool _aimAtMount;
        private float _judgement = 1f;      // how well he times the next blow
        private float _stuckFor;
        private float _backUntil;
        private float _circle = 1f;
        private float _nextCircleChange;
        private float _blockedWay;          // which way round an obstacle he has begun to go

        private float _room = RoomSeen;     // how far it is clear round the opponent, on the average
        private float _nextRoom;

        private Mount Mine => _self.Ride;
        private Mount Theirs => opponent.Ride;

        /// <summary>Lances levelled (counted for tests).</summary>
        public int LancesLevelled { get; private set; }

        /// <summary>How fast the two of them come together (m/s).</summary>
        private float Closing => -Vector3.Dot(RelativeVelocity, ToOpponent().normalized);

        private Vector3 RelativeVelocity
        {
            get
            {
                Vector3 mine = Mine != null ? Mine.Velocity : Vector3.zero;
                Vector3 theirs = Theirs != null ? Theirs.Velocity : _opponentVelocity;
                Vector3 relative = theirs - mine;
                relative.y = 0f;
                return relative;
            }
        }

        /// <summary>Extra reach a blow has because one of them rides at the other.</summary>
        private float ThreatMargin => Mine == null && Theirs == null ? 0f : Mathf.Max(0f, Closing) * 0.5f;

        /// <summary>
        /// How far he turns to look this way from the saddle (degrees). He cannot look straight
        /// behind him, so what has gone round behind his back he finds again over his other
        /// shoulder, by way of the mount's head.
        /// </summary>
        private float TurnInSaddle(Vector3 way)
        {
            float now = Mine.Rider.Twist;
            float wanted = Vector3.SignedAngle(Mine.transform.forward, way, Vector3.up);
            if (Mathf.Abs(wanted) > Rider.LookLimit)
            {
                wanted = Rider.LookLimit * (now >= 0f ? 1f : -1f);
            }

            return wanted - now;
        }

        private void StopRiding()
        {
            if (Mine != null)
            {
                Mine.Motor.Steer(0f, 0f, false);
                _self.LowerLance();
            }
        }

        // ------------------------------------------------------------------ steering

        private void Ride()
        {
            LookRound();
            if (_self.HasBow && _errand is { PushesOn: true })
            {
                if (_errand.TryLead(Mine.transform.position, out Vector3 next))
                {
                    RideTheRoad(next);
                    return;
                }

                GoTo(_errand.Before, Mine.transform.forward, _thoughtFor, hurry: true); // he shoots as he goes: circling he would block the gate
                return;
            }

            if (_self.HasBow)
            {
                Circle();
                return;
            }

            Transform mount = Mine.transform;
            Vector3 to = ToOpponent();
            float distance = to.magnitude;
            float bearing = Vector3.SignedAngle(mount.forward, to, Vector3.up);
            if (PushesOn)
            {
                PressOn(to, distance, bearing);
                return;
            }

            switch (_pass)
            {
                // Past him, or he is on this one's tail: away first, then round. One who has just
                // ridden out turns whatever happens, or two riders would chase each other for ever.
                case Pass.Charge when Mathf.Abs(bearing) > 95f && distance < (Time.time < _turnUntil ? 3f : 12f):
                    _pass = Pass.RideOut;
                    _passUntil = Time.time + RideOutSeconds;
                    _sideChosen = false;
                    _lanceDecided = false;
                    _self.LowerLance();
                    if (_leansOutFor == opponent && _rodeAtHim)
                    {
                        LeaveAlone(opponent, RidesOnFor); // once past one whom his horse does not get to, and on to the next
                        _nextSearch = 0f;
                    }

                    break;
                case Pass.RideOut when distance > Mathf.Clamp(_room, RideOutAtLeast, RideOutTo) || Time.time > _passUntil:
                    _pass = Pass.Charge;
                    _turnUntil = Time.time + TurnSeconds;
                    break;
            }

            // On the tail of a mount as fast as his own he never gets there: he leaves it and
            // makes room, so that they can come at each other again.
            bool tailing = _pass == Pass.Charge && Theirs != null && distance < 14f && Mathf.Abs(Closing) < 2.5f
                && Mine.Motor.Speed > ChargeSpeed && Vector3.Angle(mount.forward, Theirs.transform.forward) < 60f && Mathf.Abs(bearing) < 60f;
            _tailing = tailing ? _tailing + _thoughtFor : 0f;
            if (_tailing > (opponent.HasBow ? TailSeconds * 2f : TailSeconds))
            {
                _tailing = 0f;
                _breakingOff = true;
                _pass = Pass.RideOut;
                _passUntil = Time.time + RideOutSeconds;
                _sideChosen = false;
                _lanceDecided = false;
                _self.LowerLance();
            }

            _breakingOff &= _pass == Pass.RideOut;
            if (_breakingOff)
            {
                Head(-to, 1f, Mathf.Abs(bearing) > 120f);
                return;
            }

            if (_pass == Pass.RideOut)
            {
                Head(Quaternion.AngleAxis(-_side * 8f, Vector3.up) * mount.forward, 1f, _room > OpenField);
                return;
            }

            if (_leansOutFor == opponent && !_rodeAtHim && distance < IsThere && Mathf.Abs(bearing) < 60f)
            {
                (_rodeAtHim, _leansOutUntil) = (true, Time.time + LeansOutFor);
            }

            if (!_sideChosen && Mathf.Abs(bearing) < 45f)
            {
                _sideChosen = true;
                _side = bearing > -12f ? 1f : -1f; // the sword hand's side unless he is well to the left
                _rideDown = Theirs == null && !_self.CanCouch && Roll() < 0.4f;
            }

            float closing = Closing;
            float lead = closing > 3f ? Mathf.Min(0.8f, distance / closing) : 0.2f;
            Vector3 theirs = Theirs != null ? Theirs.Velocity : _opponentVelocity;
            theirs.y = 0f;
            Vector3 meet = to + theirs * lead;
            Vector3 way = meet.normalized;
            float beside = Theirs != null ? PassRider : _rideDown ? 0f : _self.Weapon.Couchable ? LanceFootman : PassFootman;
            meet -= Vector3.Cross(Vector3.up, way) * (_side * beside);
            float off = Mathf.Abs(Vector3.SignedAngle(mount.forward, meet, Vector3.up));
            // Turning round he slows down, to turn short; then flat out.
            Head(meet, off > 70f ? 0.7f : 1f, off < 30f);
        }

        /// <summary>
        /// He storms a place with the others: straight at whoever holds it, and over him. Before a wall of shields
        /// he stays and strikes, behind his own he waits until there is room; he does not turn away from it.
        /// </summary>
        private void PressOn(Vector3 to, float distance, float bearing)
        {
            (_pass, _breakingOff, _tailing) = (Pass.Charge, false, 0f);
            _queues = false;
            float turn = Mathf.Clamp(bearing / 25f, -1f, 1f);
            if (distance > ComesToBlows && _errand != null && _errand.TryLead(Mine.transform.position, out Vector3 next))
            {
                RideTheRoad(next);
            }
            else if (Testudo.Withstands(opponent.transform, Mine) && distance < Mine.Definition.Length * 0.5f + (Mine.Shoves ? InThePress : BeforeShields))
            {
                Mine.Motor.Steer(0f, turn, false);
                _stuckFor = 0f;
            }
            else if (_errand is { MeetsShields: false })
            {
                Vector3 way = distance > ComesToBlows ? RoundHisOwn(to, distance) : to;
                Head(way, Mathf.Abs(bearing) > 70f ? 0.7f : 1f, Mathf.Abs(bearing) < 30f);
            }
            else if (BehindAFriend(to / Mathf.Max(0.01f, distance), WaitsHisTurn))
            {
                Mine.Motor.Steer(0f, turn, false);
                _stuckFor = 0f;
                Brandish(0.6f); // there is no room for him yet
            }
            else
            {
                Head(to, Mathf.Abs(bearing) > 70f ? 0.7f : 1f, Mathf.Abs(bearing) < 30f);
            }
        }

        /// <summary>Storming a place he does not turn round for one he has ridden past.</summary>
        private bool HasPassed(MeleeCombatant one, Vector3 at)
        {
            if (Mine == null || !PushesOn)
            {
                return false;
            }

            Vector3 to = Flat(one.transform.position - at);
            return to.sqrMagnitude > OwnSkin * OwnSkin && Vector3.Angle(Mine.transform.forward, to) > 100f && (_errand != null || Mine.Motor.Speed > ChargeSpeed * 0.5f);
        }

        /// <summary>How much room there is where they fight: he rides out and circles no wider than that.</summary>
        private void LookRound()
        {
            if (Time.time < _nextRoom)
            {
                return;
            }

            _nextRoom = Time.time + RoomEvery;
            const int ways = 8;
            Vector3 from = opponent.transform.position + Vector3.up;
            float sum = 0f;
            for (int i = 0; i < ways; i++)
            {
                sum += ClearFor(from, Quaternion.AngleAxis(i * 360f / ways, Vector3.up) * Vector3.forward, RoomSeen);
            }

            _room = sum / ways;
        }

        /// <summary>Round and round him, nearer or further to keep the range; the other way now and then.</summary>
        private void Circle()
        {
            if (Time.time > _nextCircleChange)
            {
                _nextCircleChange = Time.time + Mathf.Lerp(7f, 14f, Roll());
                _circle = Roll() < 0.5f ? -_circle : _circle;
            }

            Vector3 to = ToOpponent();
            float distance = to.magnitude;
            Vector3 way = to.normalized;
            Vector3 round = Vector3.Cross(Vector3.up, way) * _circle;
            float at = Mathf.Clamp(_room * 0.7f, CircleAtLeast, CircleAt);
            float nearer = Mathf.Clamp((distance - at) / 8f, -1.5f, 1.5f);
            // One on his tail he keeps where he can still turn and shoot at him.
            Vector3 heading = Vector3.RotateTowards(way, (round + way * nearer).normalized, ShootBehind * Mathf.Deg2Rad, 0f);
            Head(heading, 1f, distance < at * 0.5f || Closing > 8f);
        }

        /// <summary>In a squad that skirmishes: he rides on with the others and shoots from the saddle at whoever he sees, on the ground or up on a wall.</summary>
        private bool ShootsRiding(float dt)
        {
            if (Mine == null || !_self.HasBow || Squad == null || !Squad.Skirmishes || _errand != null)
            {
                return false;
            }

            if ((opponent != null && opponent.IsDead) || Time.time >= _nextSearch) // with nobody in sight not all of them every time either
            {
                _nextSearch = Time.time + Mathf.Lerp(0.5f, 0.9f, Roll());
                Engage(BestBelow(null));
            }

            (_behindSomething, _pass, _breakingOff) = (false, Pass.Charge, false);
            LowerBlock();
            Vector3 place = Squad.PlaceOf(this);
            Astray = Flat(place - transform.position).magnitude;
            GoTo(place, Squad.Facing, dt, hurry: true);
            if (opponent == null)
            {
                _self.CancelDraw();
                LookAhead(dt);
                return true;
            }

            _fighting = true;
            WatchOpponent(dt);
            Face(_self.Beat.DeltaTime);
            Shoot();
            return true;
        }

        /// <summary>
        /// Rides this way, or as near to it as is clear: a wall or tree on the way is seen from as
        /// far off as he needs to turn away from it. What is beyond <paramref name="noFurther"/> is not in his way.
        /// </summary>
        /// <param name="noFaster">He reins in when he goes faster than this (m/s).</param>
        private void Head(Vector3 way, float drive, bool full, float noFurther = float.PositiveInfinity, float noFaster = float.PositiveInfinity)
        {
            MountMotor motor = Mine.Motor;
            Transform mount = Mine.transform;
            way.y = 0f;
            way = way.sqrMagnitude > 1e-4f ? way.normalized : mount.forward;
            if (Time.time < _backUntil)
            {
                motor.Steer(-1f, _blockedWay >= 0f ? -1f : 1f, false);
                return;
            }

            float look = Mathf.Min(noFurther, 5f + Mathf.Abs(motor.Speed) * 1.7f);
            Vector3 from = mount.position + Vector3.up * (Mine.Definition.Height * 0.6f);
            float best = 0f, longest = -1f;
            foreach (float turn in Ways)
            {
                // Once he has begun to go round one side he keeps to it.
                float angle = _blockedWay < 0f ? -turn : turn;
                float clear = ClearFor(from, Quaternion.AngleAxis(angle, Vector3.up) * way, look);
                if (clear >= look)
                {
                    best = angle;
                    longest = clear;
                    break;
                }

                if (clear > longest)
                {
                    longest = clear;
                    best = angle;
                }
            }

            _blockedWay = Mathf.Abs(best) > 1f ? Mathf.Sign(best) : 0f;
            Vector3 heading = Quaternion.AngleAxis(best, Vector3.up) * way;
            float bearing = Vector3.SignedAngle(mount.forward, heading, Vector3.up);
            float ahead = ClearFor(from, mount.forward, look);
            if (ahead < look * 0.6f)
            {
                full = false;
                drive = Mathf.Min(drive, 0.6f); // turns shorter
            }

            full &= ahead >= Mathf.Min(look, GallopRoom);
            if (noFaster < float.PositiveInfinity)
            {
                (drive, full) = AsFastAs(noFaster, drive, full);
            }

            motor.Steer(motor.Speed > noFaster + 1f ? -1f : drive, Mathf.Clamp(bearing / 25f, -1f, 1f), full); // letting it run out takes far too long

            // Held up against something: back off and try the other side.
            bool presses = Mine.Shoves && (Mine.Leans || (motor.HeldBy != null && motor.HeldBy.GetComponentInParent<Mount>() is { Rider: null })); // he does not back out of it
            _stuckFor = Mathf.Abs(motor.Speed) < 0.8f && !presses ? _stuckFor + _thoughtFor : 0f;
            if (_stuckFor > 1.2f)
            {
                _stuckFor = 0f;
                _backUntil = Time.time + 1f;
            }
        }

        /// <summary>How hard he drives it so that it goes no faster than this (m/s).</summary>
        private (float drive, bool full) AsFastAs(float most, float drive, bool full)
        {
            float cruise = Mine.Definition.CruiseSpeed, top = Mine.Definition.TopSpeed;
            if ((full ? top : cruise) * drive <= most)
            {
                return (drive, full);
            }

            return most > cruise ? (most / top, true) : (most / cruise, false);
        }

        /// <summary>
        /// How fast he may ride to get to a place (m/s): the further round to his side it lies, and the nearer, the tighter
        /// the circle that leads through it, and at a gallop a mount turns in a wide one. Any faster and he would ride round and round it.
        /// </summary>
        private float SpeedToTurnTo(Vector3 to, float far)
        {
            const float well = 0.75f, atLeast = 1.6f;
            float off = Mathf.Min(90f, Vector3.Angle(Mine.transform.forward, to)) * Mathf.Deg2Rad;
            float circle = far / (2f * Mathf.Max(0.02f, Mathf.Sin(off)));
            float turns = Mathf.Min(Mine.Definition.TurnSpeed * Mathf.Deg2Rad * circle, Mathf.Sqrt(Mine.Definition.Grip * circle));
            return Mathf.Max(atLeast, well * turns);
        }

        /// <summary>In his place: the horse stands, and turns on the spot to where the others look.</summary>
        private void StandInPlace(Vector3 facing)
        {
            if (Mathf.Abs(Mine.Motor.Speed) > 1f)
            {
                Mine.Motor.Steer(Mine.Motor.Speed > 0f ? -1f : 0f, 0f, false);
                return;
            }

            float turn = Vector3.SignedAngle(Mine.transform.forward, Flat(facing), Vector3.up);
            Mine.Motor.Steer(0f, Mathf.Abs(turn) > 12f ? Mathf.Clamp(turn / 25f, -1f, 1f) : 0f, false);
            _stuckFor = 0f;
        }

        private static float ClearFor(Vector3 from, Vector3 way, float far)
        {
            if (NavGround.Current != null && NavGround.Current.TryPlace(from, true, out Vector3 start, 3f))
            {
                // It knows more than there is to bump into: water, doorways too low, gaps too narrow.
                NavGround.Current.IsStraight(start, start + way * far, true, out Vector3 until);
                return Mathf.Min(far, Flat(until - start).magnitude);
            }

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

        // ------------------------------------------------------------------ striking on the move

        /// <summary>From the saddle, or at someone in one: the blow is begun so that it arrives as they meet.</summary>
        /// <returns>True when this was the way to fight now.</returns>
        private bool StrikeOnTheMove()
        {
            if (Mine == null && (Theirs == null || Theirs.Motor.Speed < ChargeSpeed * 0.6f))
            {
                return false;
            }

            if (Mine != null && LevelLance())
            {
                return true;
            }

            if (!_self.CanAttack || _defending || Time.time < _nextAttackAt)
            {
                return true;
            }

            WeaponDefinition weapon = _self.Weapon;
            Vector3 to = ToOpponent();
            Vector3 relative = RelativeVelocity;
            float body = Mine == null ? 0.55f : 0.1f; // from the ground he meets the mount before the man
            float swingIn = (weapon.WindupTime + weapon.ReleaseTime * 0.5f) * _judgement;
            float thrustIn = (weapon.ThrustWindupTime + weapon.ThrustReleaseTime * 0.6f) * _judgement;
            bool swing = Meets(to, relative, swingIn, _self.ApproximateReach - 0.25f + body);
            bool thrust = _self.CanThrust && Meets(to, relative, thrustIn, _self.ApproximateThrustReach - 0.2f + body);
            if (!swing && !thrust)
            {
                return true;
            }

            float odds = Mathf.Max(profile.thrustChance, weapon.ThrustPreference);
            bool stab = thrust && (!swing || Roll() < odds);
            SwingDirection direction = PickDirection();
            if (stab ? _self.TryStartThrust() : _self.TryStartAttack(direction))
            {
                AttacksStarted++;
                if (stab)
                {
                    ThrustsStarted++;
                }
                else
                {
                    _lastDirection = direction;
                }

                _nextAttackAt = Time.time + Range(profile.attackInterval) * 0.6f;
                Judge();
            }

            return true;
        }

        /// <summary>
        /// Whether a blow begun now arrives when they are together. Riding by, they are nearest for
        /// a tenth of a second and either may still swerve, so what counts is when that comes; that
        /// it will be near enough he only judges roughly.
        /// </summary>
        private static bool Meets(Vector3 to, Vector3 relative, float arrivesIn, float reach)
        {
            float speed = relative.magnitude;
            if (speed > ChargeSpeed)
            {
                float nearestIn = -Vector3.Dot(to, relative) / (speed * speed);
                return nearestIn > arrivesIn * 0.4f && nearestIn <= arrivesIn + 0.02f
                    && (to + relative * nearestIn).magnitude <= reach + Swerve;
            }

            return (to + relative * arrivesIn).magnitude <= reach;
        }

        /// <summary>How he times the next blow, and what he aims it at.</summary>
        private void Judge()
        {
            float error = Mathf.Lerp(0.3f, 0.08f, profile.punishChance);
            _judgement = 1f + (Roll() * 2f - 1f) * error;
            float odds = Theirs == null ? 0f
                : Mine != null ? 0.15f
                : _self.HasBow || _self.Weapon.ThrustPreference > 0.3f ? 0.55f : 0.65f;
            _aimAtMount = Roll() < odds;
        }

        private bool LevelLance()
        {
            if (_self.IsCouching)
            {
                return true; // Ride() lowers it once he is past
            }

            if (!_self.CanCouch || _pass != Pass.Charge)
            {
                return false;
            }

            float distance = Distance;
            if (!_lanceDecided && distance < 24f && distance > 8f)
            {
                _lanceDecided = true;
                _lancePlanned = Roll() < 0.75f || (Squad != null && (Squad.GuardsGate || Squad.Wedge != null)); // that charge is what they waited for
                Judge();
            }

            if (!_lancePlanned || distance > 18f || distance < 5f
                || Vector3.Angle(Mine.transform.forward, ToOpponent()) > 35f || !_self.TryCouchLance())
            {
                return _lancePlanned && distance > 5f && distance < 24f; // waits for it rather than strike the air
            }

            _lancePlanned = false;
            LancesLevelled++;
            AttacksStarted++;
            return true;
        }

        // ------------------------------------------------------------------ on foot against a rider

        /// <returns>True when there is a rider to deal with rather than a man on foot.</returns>
        private bool MoveAgainstRider()
        {
            if (Theirs == null)
            {
                return false;
            }

            Vector3 to = ToOpponent();
            float distance = to.magnitude;
            Vector3 riding = Theirs.Velocity;
            riding.y = 0f;
            float speed = riding.magnitude;
            if (speed < ChargeSpeed)
            {
                return false; // standing or walking: he is attacked like anyone else
            }

            bool charged = Vector3.Angle(riding, -to) < 40f && distance / speed < 1.6f;
            if (!charged)
            {
                // No use in running after a mount: he turns with it and lets it come.
                Walk(new Vector2(0f, distance > 30f ? 0.5f : 0f), false);
                return true;
            }

            bool braced = _self.Weapon.ThrustPreference >= 0.5f && _self.CanThrust && !Theirs.Rider.GetComponent<MeleeCombatant>().IsCouching;
            // Out of its path, to the side he already stands on; a spear only as far as it must.
            Vector3 line = riding / speed;
            Vector3 across = Vector3.Cross(Vector3.up, line);
            float beside = Vector3.Dot(-to, across);
            float side = Mathf.Abs(beside) < 0.15f ? _dodge : Mathf.Sign(beside);
            float room = braced ? 1f : 1.7f;
            Vector3 step = Mathf.Abs(beside) < room && distance / speed < (braced ? 0.8f : 1.1f) ? across * side : Vector3.zero;
            Vector3 local = transform.InverseTransformDirection(step);
            Walk(new Vector2(local.x, local.z), !_self.IsBlocking);
            return true;
        }
    }
}
