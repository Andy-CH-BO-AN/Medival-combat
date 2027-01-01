using System.Collections.Generic;
using MedievalCombat.Characters;
using MedievalCombat.Climbing;
using MedievalCombat.Combat;
using MedievalCombat.Mounts;
using UnityEngine;

namespace MedievalCombat.AI
{
    /// <summary>
    /// The duelist among many. With a <see cref="Squad"/> he looks for an enemy near him rather than being
    /// given one; with none about he keeps his place in the ranks. He sooner goes for one whom few others are
    /// at, but whoever can reach a man strikes, however many they are. He finds his way round walls, and keeps clear of his
    /// friends. Against the man he has picked he fights as in a duel.
    /// </summary>
    public sealed partial class DuelistBrain
    {
        /// <summary>How far he looks for an enemy (m): on foot, with a bow, with one at somebody a floor or more below him, and in the saddle.</summary>
        private const float FootSight = 16f, BowSight = 100f, BowSightDown = 150f, RidingSight = 60f;
        /// <summary>Who sees further looks this far about him first, then twice as far, and so on (m); and his opponent may be so much further off than another before he turns to that one (m).</summary>
        private const float NearRing = 14f, KeepsTo = 1.5f;
        /// <summary>How near his friends may come to him before he makes room (m).</summary>
        private const float ElbowRoom = 1.1f;
        /// <summary>An archer in a battle walks closer than this (m).</summary>
        private const float BattleRange = BowSight;
        /// <summary>A rider stays with the one he picked this long, unless he has ridden past him (s).</summary>
        private const float RiderKeeps = 8f;
        /// <summary>One who stands more than this above or below him is on another floor (m), and he sooner goes for one on his own who is so much further away (m).</summary>
        private const float OutOfReach = 2.4f, StairsAreWorth = 15f;

        /// <summary>So near to a place that no horse gets to he gets off (m).</summary>
        private const float GetsOffWithin = 24f;
        /// <summary>With nobody to fight he goes about his place, so far from it (m).</summary>
        private const float StepsOnFoot = 1.8f;
        /// <summary>Whom he cannot get to he forgets for so long (s).</summary>
        private const float ForgetsHim = 4f;
        /// <summary>Unless he comes this near by himself (m).</summary>
        private const float ComesToHim = 6f;

        private Vector3 _stepsAside;
        private float _nextStep, _nextBrandish;
        private readonly List<(MeleeCombatant one, float until)> _leftAlone = new List<(MeleeCombatant one, float until)>();

        private static readonly List<MeleeCombatant> Around = new List<MeleeCombatant>();

        private readonly List<Vector3> _way = new List<Vector3>();
        private Vector3 _wayGoal;
        private bool _askedTheWay, _asksAnew, _hasNoWay;
        private float _askedAt = float.NegativeInfinity, _asksAgainAt;
        private Vector3 _straightUntil;
        private bool _straight = true;
        private float _nextStraight;
        private float _nextSearch;
        private float _pickedAt;
        private bool _claims;
        private bool _waits;            // others are on the ladder to him already
        private bool _behindSomething;  // the one he picked cannot be walked to straight
        private bool _friendInWay;
        /// <summary>He holds his shield over his head because his squad waits under arrows.</summary>
        private bool _shelters;
        private Vector3 _strayedFrom;
        private float _strayedAt;
        private float _queuedAt;
        private float _sidestepUntil;
        private float _sidestep = 1f;
        private float _sinceThought;
        private float _thoughtFor;      // the time between his last thought and this one
        private bool _fighting;

        /// <summary>Those he goes with; null: he fights only whom he is given.</summary>
        public Squad Squad { get; private set; }
        public Host Host { get; set; }
        /// <summary>He makes up his mind this often (s); 0: every frame. His eyes follow the enemy all the while.</summary>
        public float ThinkEvery { get; set; }
        internal MeleeCombatant Self => _self;
        /// <summary>How far he was from his place in the ranks when he last looked (m).</summary>
        internal float Astray { get; private set; }

        internal void Join(Squad squad)
        {
            Squad = squad;
            Engage(null);
            _nextSearch = Time.time + Roll() * 0.5f; // not all in the same frame
        }

        private void Engage(MeleeCombatant enemy, bool waits = false)
        {
            if (enemy == opponent && waits == _waits)
            {
                return;
            }

            if (_claims)
            {
                Crowd.Besiege(opponent, -1);
            }

            if (enemy != opponent)
            {
                _defense = Defense.Undecided;
                _opponentWasWinding = false;
                _opponentKnown = false;
                _goesForLegs = _kickPlanned = _bashPlanned = _kickDecided = _bashDecided = false;
                _lastBlockedDirection = null;
                _lastBlockedThrust = false;
                _pickedAt = Time.time;
                _way.Clear();
            }

            opponent = enemy;
            _waits = waits;
            _claims = enemy != null && !waits && _self.Ride == null && !_self.HasBow;
            if (_claims)
            {
                Crowd.Besiege(enemy, 1);
            }
        }

        /// <summary>So much higher or lower no weapon gets at him, however near he looks from above: he has to go up or down to him.</summary>
        private bool OnAnotherFloor(MeleeCombatant one) => Mathf.Abs(one.transform.position.y - transform.position.y) > OutOfReach;

        /// <returns>True when there is somebody to fight here and now; otherwise he is on his way.</returns>
        private bool FindsAFight(float dt)
        {
            if (Mine != null)
            {
                Mine.Shoves = _errand is { PushesOn: true };
            }

            if (BreaksOff())
            {
                Engage(null);
            }
            else if (opponent == null || opponent.IsDead || Time.time >= _nextSearch)
            {
                _nextSearch = Time.time + Mathf.Lerp(0.35f, 0.6f, Roll());
                if (RunsBehind)
                {
                    LooksOut();
                }
                else
                {
                    Search();
                }
            }

            if (GetsOff())
            {
                return false;
            }

            bool shelters = opponent == null && Mine == null && Station == null && _errand == null && !Aloft && Squad.UnderShields && _self.ShieldActive;
            if (shelters || _shelters)
            {
                _self.HoldShieldOverhead(shelters);
                _shelters = shelters;
            }

            if (opponent == null)
            {
                Vector3 place = Station != null ? Station.Place : _errand != null ? (Mine != null ? _errand.Before : _errand.Place) : Squad.PlaceOf(this);
                Astray = Aloft || _errand != null ? 0f : Flat(place - transform.position).magnitude;
                bool hurry = (place - transform.position).sqrMagnitude > 9f;
                if (_errand != null)
                {
                    hurry = true;
                }
                else if (Station == null && Squad.Restless && Mine != null)
                {
                    Brandish(Squad.Halts ? 0.4f : 0f); // a horse stands in its rank: it cannot shift about without upsetting the others
                }
                else if (Station == null && Squad.Restless && Squad.Halts && !Aloft && Squad.Shell == null)
                {
                    (place, hurry) = (AboutHisPlace(place), Astray > 9f);
                }

                if (Mine != null && _errand != null && _errand.TryLead(Mine.transform.position, out Vector3 next))
                {
                    RideTheRoad(next);
                    return false;
                }

                _queues = false;
                if (KeepsWithThem(dt))
                {
                    return false;
                }

                if (LetsItCome(place))
                {
                    return false;
                }

                GoTo(place, Station != null ? Station.Facing : _errand != null && _errand.Facing != Vector3.zero ? _errand.Facing : Squad.WaitsFacing ?? Squad.Facing, dt, hurry);
                return false;
            }

            if (_behindSomething && (Distance > 2f || OnAnotherFloor(opponent) || Blocked(Eye, Chest(opponent) - Eye)))
            {
                GoTo(WayTo(opponent), transform.forward, dt, hurry: true);
                return false;
            }

            return true;
        }

        /// <summary>A few steps this way or that from his place, somewhere else every few seconds; now and then he shakes his weapon.</summary>
        private Vector3 AboutHisPlace(Vector3 place)
        {
            if (Time.time >= _nextStep)
            {
                _nextStep = Time.time + Mathf.Lerp(1.5f, 4f, Roll());
                if (_shelters)
                {
                    return place + (_stepsAside = Vector3.zero); // close together, and nobody lets his shield down
                }

                float way = Roll() * Mathf.PI * 2f;
                _stepsAside = new Vector3(Mathf.Cos(way), 0f, Mathf.Sin(way)) * (Mathf.Lerp(0.4f, 1f, Roll()) * StepsOnFoot);
                Brandish(0.5f);
                if (NavGround.Current != null && !NavGround.Current.IsStraight(place, place + _stepsAside, false, out Vector3 until))
                {
                    _stepsAside = Flat(until - place); // into no wall and off no bridge
                }
            }

            return place + _stepsAside;
        }

        /// <summary>He swings his weapon over his head, at nobody: with this chance, and not again for a while.</summary>
        private void Brandish(float chance)
        {
            if (Time.time < _nextBrandish)
            {
                return;
            }

            _nextBrandish = Time.time + Mathf.Lerp(2f, 5f, Roll());
            if (Roll() < chance && !_self.HasBow && _self.CurrentPhase == MeleeCombatant.Phase.Idle)
            {
                _self.TryStartAttack(SwingDirection.Up);
            }
        }

        /// <summary>The squad has to go on where no horse gets to: he gets off, unless there is one here whom he can ride at.</summary>
        private bool GetsOff()
        {
            if (Mine == null)
            {
                return false;
            }

            if (_errand is { PushesOn: true })
            {
                return false; // his horse would stand in everybody's way
            }

            Vector3? there = _errand == null ? Squad.GetsOff : _errand.OnFoot ? _errand.Before : (Vector3?)null;
            if (!(there is Vector3 goal) || (opponent != null && !_behindSomething)
                || Flat(goal - Mine.transform.position).sqrMagnitude > GetsOffWithin * GetsOffWithin)
            {
                return false;
            }

            StopRiding();
            if (Mine.Motor.Speed > 1f)
            {
                Mine.Motor.Steer(-1f, 0f, false); // letting it run out takes far too long
            }

            _leftAlone.Clear(); // on foot he gets at others
            Rider.Of(_self).TryDismount();
            return true;
        }

        /// <summary>In a duel among houses: he goes round them to where he sees his opponent.</summary>
        /// <returns>True while something is between them.</returns>
        private bool GoesRound(float dt)
        {
            if (NavGround.Current == null)
            {
                return false;
            }

            if (Time.time >= _nextSearch)
            {
                _nextSearch = Time.time + 0.3f;
                bool riding = Mine != null;
                _behindSomething = (Distance > (riding ? 5f : 2f) || OnAnotherFloor(opponent))
                    && !(_self.HasBow && Above != null ? !Blocked(Eye, Chest(opponent) - Eye) : NavGround.Current.IsStraight(transform.position, WayTo(opponent), riding, out _));
            }

            if (_behindSomething)
            {
                GoTo(WayTo(opponent), transform.forward, dt, hurry: true);
            }

            return _behindSomething;
        }

        private void Search()
        {
            bool alive = opponent != null && !opponent.IsDead;
            if (alive && Mine != null && _leansOutFor == opponent && Time.time > _leansOutUntil)
            {
                LeaveAlone(opponent, RidesOnFor); // he does not ride up and down before him
                alive = false;
            }

            if (alive && Mine != null && _pass == Pass.Charge && Time.time < _pickedAt + RiderKeeps && Distance < RidingSight && !BeyondHisPost(opponent) && !HasPassed(opponent, transform.position))
            {
                return;
            }

            float sight = Mine != null ? _errand is { Sight: > 0f } ? _errand.Sight : RidingSight : _self.HasBow ? BowSight : _errand != null ? ErrandSight : Mathf.Max(FootSight, Squad.Leash ?? 0f);
            bool withThem = Pack is { Fights: true };
            if (withThem)
            {
                sight = Mathf.Min(sight, Reaches(Pack.FightsWithin)); // the others would have to wait until he is back
            }
            else if (Squad.Engaged && Mine == null && !_self.HasBow) // further than that he does not shoot
            {
                sight *= 2f;
            }

            Vector3 at = transform.position;
            float ring = Mathf.Min(sight, NearRing); // whoever is this near costs less than anybody further off: mostly nobody need go through those
            MeleeCombatant best = null, hidden = null, another = null;
            bool bestWaits = false, hiddenWaits = false;
            float least = float.PositiveInfinity;
            // The nearest few are looked at closely: is there a wall between them and him?
            bool ridesOn = _errand != null && Mine != null;
            if (ridesOn)
            {
                best = FirstHeCanRideAt(at, sight, out hidden, out bestWaits, out hiddenWaits);
            }
            else
            {
                Crowd.Foes(_self, at, ring, Around);
            }

            for (int look = 0; look < 3 && best == null && !ridesOn; look++)
            {
                MeleeCombatant pick = null;
                bool pickWaits = false;
                least = float.PositiveInfinity;
                foreach (MeleeCombatant one in Around)
                {
                    if (one == hidden || one == another || IsLeftAlone(one, at) || BeyondHisPost(one) || AcrossTheWall(one) || HasPassed(one, at))
                    {
                        continue;
                    }

                    float cost = Cost(one, at, out bool waits);
                    if (cost < least)
                    {
                        least = cost;
                        pick = one;
                        pickWaits = waits;
                    }
                }

                if (ring < sight && least > ring - KeepsTo)
                {
                    ring = Mathf.Min(sight, ring * 2f);
                    Crowd.Foes(_self, at, ring, Around);
                    look--; // the same again among more of those he sees
                    continue;
                }

                if (pick == null)
                {
                    break;
                }

                if (GetsAt(pick, at))
                {
                    best = pick;
                    bestWaits = pickWaits;
                }
                else if (hidden == null)
                {
                    hidden = pick;
                    hiddenWaits = pickWaits;
                }
                else if (another == null && Station != null)
                {
                    another = pick; // at his post he goes for nobody he does not see: there may be one more whom he does
                }
                else
                {
                    break;
                }
            }

            _behindSomething = best == null && hidden != null;
            bool sentForHim = hidden != null && Station?.Only != null && Station.Only(hidden.transform.position); // round a table, if one is in the way
            if (_behindSomething && Station != null && !sentForHim)
            {
                _behindSomething = false;
                hidden = null; // he does not leave his post for one he does not see
            }

            if (_behindSomething && _errand != null && ((Mine != null && _errand.PushesOn) || !FindsAWayTo(hidden, at)))
            {
                _behindSomething = false;
                hidden = null;
            }

            if (_behindSomething && _errand == null && !sentForHim && !Squad.Engaged && (hidden.transform.position - at).sqrMagnitude > 100f)
            {
                _behindSomething = false;
                hidden = null; // on the other side of a house: the squad will come to him
            }

            // Behind a wall or shut gate that nobody can get round yet: he does not stand at its foot and strike at the stones.
            if (_behindSomething && _errand == null && TowerOf(hidden) == null && !sentForHim && !HasAWayTo(hidden, at))
            {
                LeaveAlone(hidden, ForgetsHim);
                _behindSomething = false;
                hidden = null;
            }

            _helps = null;
            if (withThem && best == null && hidden == null)
            {
                best = Helps(at);
            }

            Engage(best != null ? best : hidden, best != null ? bestWaits : hiddenWaits);
            _leansOutFor = _leansOutFor == opponent ? _leansOutFor : null;
        }

        /// <summary>He sees him, and nothing is between them.</summary>
        private bool GetsAt(MeleeCombatant one, Vector3 at)
        {
            bool up = one.transform.position.y - at.y > SameLevel && (_self.HasBow ? Ladder.Of(one) : TowerOf(one)) != null;
            return NavGround.Current == null || ComesOverTheEdge(one) || (up ? !_self.HasBow || !Blocked(Eye, Chest(one) - Eye) : HasAStraightWayTo(at, one));
        }

        /// <summary>How little he wants to go for this one: mostly how far he is, and how many are at him already.</summary>
        private float Cost(MeleeCombatant one, Vector3 at, out bool waits)
        {
            Vector3 to = one.transform.position - at;
            to.y = 0f;
            float distance = to.magnitude;
            float cost = distance;
            waits = false;
            if (one == opponent)
            {
                cost -= KeepsTo;
            }

            Ladder tower = one.transform.position.y - at.y > SameLevel ? TowerOf(one) : null;
            if (tower != null && !_self.HasBow)
            {
                // Up a tower, where they get one after the other: sooner somebody down here.
                waits = !tower.HasRoomBelow || !MayFollow(tower);
                return cost + (waits ? 24f : 10f) + (Mine != null ? 20f : 0f);
            }

            if (tower == null && !_self.HasBow && OnAnotherFloor(one))
            {
                cost += StairsAreWorth; // the way there is much longer than it looks
            }

            if (Mine != null)
            {
                // Ahead of him rather than behind: a mount turns in a wide circle.
                return cost + Vector3.Angle(Mine.transform.forward, to) * 0.1f;
            }

            if (one.CurrentPhase is MeleeCombatant.Phase.Windup or MeleeCombatant.Phase.Release && distance < 3.5f
                && Vector3.Dot(one.transform.forward, -to) > distance * 0.7f)
            {
                cost -= 3f; // he is striking at him this moment
            }

            if (!_self.HasBow)
            {
                int others = Crowd.BesiegersOf(one) - (_claims && one == opponent ? 1 : 0);
                cost += others * 1.5f;
            }

            return cost;
        }

        // ------------------------------------------------------------------ on the way

        /// <summary>
        /// In the saddle behind somebody: his place moves and changes sides whenever that one turns. As long as it lies close behind him he
        /// reins in until it has come up, and where he stands near enough to it he stays: a horse would have to go round in a circle for it.
        /// </summary>
        private bool LetsItCome(Vector3 place)
        {
            const float comesUp = 25f, nearEnough = 8f, stands = 1.5f;
            if (Mine == null || Station != null || _errand != null || Squad.Order != SquadOrder.Follow)
            {
                return false;
            }

            Vector3 to = Flat(place - Mine.transform.position);
            float far = to.magnitude, speed = Mine.Motor.Speed;
            if (!(far < nearEnough && speed < stands) && !(far < comesUp && Vector3.Angle(Mine.transform.forward, to) > 90f))
            {
                return false;
            }

            const float makesRoom = 7f;
            Crowd.Near(Mine.transform.position, makesRoom, Around);
            foreach (MeleeCombatant one in Around)
            {
                if (one != _self && one.Ride != null && Sides.AreFriends(_self, one) && !one.TryGetComponent(out DuelistBrain _))
                {
                    return false; // the one he follows wants to get through here
                }
            }

            Mine.Motor.Steer(speed > 1f ? -1f : 0f, 0f, false);
            _self.LowerLance();
            _stuckFor = 0f;
            return true;
        }

        /// <summary>He comes to his place in a line no faster than this (m/s): at a gallop he rode past it and had to come round again.</summary>
        private const float TakesHisPlaceAt = 5.5f;
        /// <summary>Once he has come to it he stands, though his horse runs on a little: for so few metres he does not ride round in a circle.</summary>
        private const float NearEnoughToStand = 6.5f;
        private Vector3 _stoodFor = Vector3.positiveInfinity;

        /// <summary>Goes there, round what stands in between; once there he turns the way the others face.</summary>
        private void GoTo(Vector3 goal, Vector3 facing, float dt, bool hurry)
        {
            Vector3 at = transform.position;
            bool riding = Mine != null;
            if (Time.time >= _nextStraight)
            {
                _nextStraight = Time.time + 0.3f;
                _straight = NavGround.Current == null || NavGround.Current.IsStraight(at, goal, riding, out _straightUntil);
            }

            Vector3 next = goal;
            if (_straight)
            {
                _way.Clear();
                _hasNoWay = false;
            }
            else
            {
                // The further off somebody is, the further he may go before the way to him is another one.
                bool isElsewhere = (goal - _wayGoal).sqrMagnitude > Mathf.Max(9f, (goal - at).sqrMagnitude * 0.04f);
                if (!_askedTheWay && (_way.Count == 0 || isElsewhere || _asksAnew) && (isElsewhere || Time.time >= _asksAgainAt))
                {
                    (_askedTheWay, _asksAnew, _askedAt) = (true, false, Time.time);
                    _wayGoal = goal;
                    if (Host != null)
                    {
                        Host.AskTheWay(this);
                    }
                    else
                    {
                        FindWay(); // he is the only one to ask
                    }
                }

                float near = riding ? 2.5f : 0.6f;
                while (_way.Count > 0 && (Flat(_way[0] - at).sqrMagnitude < near * near || (riding && HasRiddenPast(at))))
                {
                    _way.RemoveAt(0);
                }

                next = _way.Count > 0 ? _way[0] : _askedTheWay && !riding ? _straightUntil : at; // until he knows the way he goes on as far as it is straight
                if (!riding && TakesAWallLadder(ref next))
                {
                    if (_self.OnLadder == null)
                    {
                        Vector3 to1 = Flat(next - at);
                        float turn = to1.sqrMagnitude > 0.01f ? Vector3.SignedAngle(transform.forward, to1, Vector3.up) : 0f;
                        _motor.AddLook(new Vector2(Mathf.Clamp(turn, -turnSpeed * dt, turnSpeed * dt), 0f));
                        Walk(Vector2.zero, false);
                    }

                    return;
                }
            }

            Vector3 to = Flat(next - at);
            float left = to.magnitude;
            if (riding)
            {
                bool presses = PushesOn, races = Station is { Races: true }, halts = (Station != null && !races) || (_errand != null && _errand.Facing != Vector3.zero) || (Squad != null && _errand == null && Squad.Halts), alone = _errand is { MeetsShields: false };
                bool inLine = (_errand != null && _errand.Facing != Vector3.zero) || (_errand == null && Squad != null && Squad.ComesInOneByOne);
                halts |= inLine;
                if (left < (inLine && (goal - _stoodFor).sqrMagnitude < 1f ? NearEnoughToStand : 3f) && _straight && halts)
                {
                    _stoodFor = goal;
                    _self.LowerLance();
                    StandInPlace(facing);
                }
                else if ((left < 3f && _straight) || left < 0.1f || (!alone && !races && (presses ? BehindAFriend(to / left, WaitsHisTurn) : BehindAFriend(to / left))))
                {
                    StopRiding();
                    _stuckFor = presses ? 0f : _stuckFor;
                }
                else
                {
                    Head(alone ? RoundHisOwn(to, left) : to, hurry ? 0.9f : 0.6f, (UnderOrders && left > GallopsBack) || (races && left > 3f) || (Station == null && (_errand != null || (Squad != null && Squad.Gallops)) && left > 3f), left + 1f,
                        // to where he is to stand he comes so that he can stop there
                        Mathf.Min(Mathf.Min(SpeedToTurnTo(to, left), Squad != null && _errand == null && Squad.ComesInOneByOne ? TakesHisPlaceAt : float.PositiveInfinity), halts && _straight ? Mathf.Sqrt(12f * Mathf.Max(0f, left - 2f)) + 1f : float.PositiveInfinity));
                }

                return;
            }

            StepTo(to, facing, dt, hurry);
        }

        /// <summary>On foot straight there; once there he turns the way he is to face.</summary>
        /// <param name="to">From where he stands, along the ground.</param>
        private void StepTo(Vector3 to, Vector3 facing, float dt, bool hurry)
        {
            float left = to.magnitude;
            bool there = left < 0.5f;
            Vector3 look = there ? facing : to;
            float yaw = Vector3.SignedAngle(transform.forward, look, Vector3.up);
            _motor.AddLook(new Vector2(Mathf.Clamp(yaw, -turnSpeed * dt, turnSpeed * dt), Mathf.Clamp(_motor.Pitch, -90f * dt, 90f * dt)));
            _motor.SpeedScale = _self.MoveScale;
            if (there)
            {
                Walk(Vector2.zero, false);
                return;
            }

            Vector3 step = transform.InverseTransformDirection(to / left);
            Walk(new Vector2(step.x, step.z) * Mathf.Clamp(left, 0.35f, 1f), hurry && Mathf.Abs(yaw) < 30f);
        }

        /// <summary>He has ridden past the next point on his way, close by it: he does not turn round for it.</summary>
        private bool HasRiddenPast(Vector3 at)
        {
            const float closeBy = 9f;
            Vector3 to = Flat(_way[0] - at);
            return _way.Count > 1 && to.sqrMagnitude < closeBy * closeBy && Vector3.Dot(to, Flat(_way[1] - _way[0])) < 0f
                && (NavGround.Current == null || NavGround.Current.IsStraight(at, _way[1], true, out _)); // round a sharp corner the way leads back before he has got to it
        }

        /// <summary>The way he asked for, when it is his turn.</summary>
        internal void FindWay()
        {
            if (!_askedTheWay)
            {
                return; // he wants to go somewhere else since, and has not asked for that yet
            }

            _askedTheWay = false;
            if (!_self.IsDead)
            {
                Vector3 at = transform.position;
                const float hardlyOn = 2f, asksAgainAfter = 1f;
                bool whole = true, found = NavGround.Current != null && NavGround.Current.TryFindWay(at, _wayGoal, Mine != null, _way, out whole);
                _hasNoWay = !found || (!whole && Flat(_way[_way.Count - 1] - at).sqrMagnitude < hardlyOn * hardlyOn);
                _asksAgainAt = _hasNoWay ? Time.time + asksAgainAfter : 0f;
                if (Host != null)
                {
                    Host.Ways++;
                    Host.PartWays += found && whole ? 0 : 1;
                }
            }
        }

        /// <summary>Every step he takes goes through here: among friends he keeps a little room, and on a tower he keeps off the gap.</summary>
        private void Walk(Vector2 input, bool sprint)
        {
            Ladder deck = Ladder.All.Count > 0 ? Ladder.Under(transform.position) : null;
            if (deck != null)
            {
                StepOnDeck(deck, transform.TransformDirection(new Vector3(input.x, 0f, input.y)), true);
                return;
            }

            if (Squad != null)
            {
                bool inTestudo = InTestudo;
                Vector3 push = Vector3.zero;
                Vector3 at = transform.position;
                _heading = input.sqrMagnitude > 0.01f ? Flat(transform.TransformDirection(new Vector3(input.x, 0f, input.y))) : Vector3.zero;
                EndPassing(at);
                input = RoundWhatHoldsHim(input, at);
                Crowd.Near(at, ElbowRoom, Around);
                foreach (MeleeCombatant one in Around)
                {
                    if (one == _self || !Sides.AreFriends(_self, one) || (inTestudo && IsMate(one)) || (_passing.Count > 0 && _passing.Exists(p => p != null && p._self == one)))
                    {
                        continue;
                    }

                    Vector3 away = Flat(at - one.transform.position);
                    float distance = away.magnitude;
                    away = distance > 0.01f ? away / distance : transform.right * _sidestep;
                    push += away * (1f - distance / ElbowRoom);
                }

                if (push.sqrMagnitude > 0.01f)
                {
                    Vector3 local = transform.InverseTransformDirection(push);
                    input = Vector2.ClampMagnitude(input + new Vector2(local.x, local.z) * 1.5f, 1f);
                }
            }

            _motor.SetMoveInput(input, sprint);
        }

        /// <summary>Held up by something he does not see (a friend, a cart): a few steps to the side.</summary>
        private Vector2 RoundWhatHoldsHim(Vector2 input, Vector3 at)
        {
            if (input.sqrMagnitude < 0.1f || (opponent != null && Distance < 4f))
            {
                _strayedFrom = at;
                _strayedAt = Time.time;
                return input;
            }

            if (Time.time >= _strayedAt + 1.2f)
            {
                if (Flat(at - _strayedFrom).sqrMagnitude < 0.16f)
                {
                    _sidestepUntil = Time.time + 0.6f;
                    _sidestep = Roll() < 0.5f ? -1f : 1f;
                    _asksAnew |= Time.time > _askedAt + 4f; // on the old one until then: he does not stand and wait for it
                    SqueezePast(at);
                    IsHeldUpOnTheTrail();
                }
                else
                {
                    _heldUp = 0;
                }

                _strayedFrom = at;
                _strayedAt = Time.time;
            }

            return Time.time < _sidestepUntil ? new Vector2(input.x + _sidestep, input.y * 0.3f) : input;
        }

        /// <summary>The mount of one of his own is close in front, going the same way: he waits his turn (at a gate).</summary>
        private bool BehindAFriend(Vector3 way, float patience = 2f)
        {
            Vector3 at = Mine.transform.position;
            float near = Mine.Definition.Length + 0.8f;
            Crowd.Near(at, near, Around);
            foreach (MeleeCombatant one in Around)
            {
                if (one == _self || one.Ride == null || !Sides.AreFriends(_self, one))
                {
                    continue;
                }

                Vector3 to = Flat(one.Ride.transform.position - at);
                if (Vector3.Angle(way, to) < 40f && Vector3.Angle(one.Ride.transform.forward, way) < 90f)
                {
                    // Not for ever: the other may have got where he wants to be.
                    return Time.time < _queuedAt + patience;
                }
            }

            _queuedAt = Time.time;
            return false;
        }

        /// <summary>One of his own stands close before his bow.</summary>
        private bool FriendBefore(Vector3 eye, Vector3 way)
        {
            if (Squad == null)
            {
                return false;
            }

            const float far = 8f, beside = 0.45f, tall = 2.1f;
            float rises = way.y / Mathf.Max(0.1f, Flat(way).magnitude);
            way = Flat(way);
            float distance = Mathf.Min(way.magnitude, far);
            way.Normalize();
            Crowd.Near(eye, far, Around);
            foreach (MeleeCombatant one in Around)
            {
                if (one == _self || !Sides.AreFriends(_self, one))
                {
                    continue;
                }

                Vector3 to = Flat(one.transform.position - eye);
                float along = Vector3.Dot(to, way);
                if (along > 0.3f && along < distance && (to - way * along).sqrMagnitude < beside * beside
                    && (one.Ride != null || eye.y + rises * along < one.transform.position.y + tall)) // at somebody up on a wall he shoots over their heads
                {
                    return true;
                }
            }

            return false;
        }

        private static Vector3 Flat(Vector3 v) => new Vector3(v.x, 0f, v.z);
    }
}
