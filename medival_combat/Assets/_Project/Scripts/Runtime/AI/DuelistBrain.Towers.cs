using System.Collections.Generic;
using MedievalCombat.Climbing;
using MedievalCombat.Combat;
using MedievalCombat.Mounts;
using UnityEngine;

namespace MedievalCombat.AI
{
    /// <summary>
    /// The duelist and towers. In a battle an archer with nobody near him takes a free one and shoots
    /// from its rail until there is nobody left to shoot at, or somebody has come up. Whoever has no bow
    /// climbs up to an enemy there, one close behind the other, his shield over his head if he has one; the
    /// others look for somebody else, or wait under the deck where no arrow finds them. Who stands on the
    /// deck kicks down whoever comes up the ladder.
    /// </summary>
    public sealed partial class DuelistBrain
    {
        /// <summary>An archer goes to a tower this near (m), with no enemy nearer to him than that, if his opponent is within a bowshot of it (m).</summary>
        private const float TowerWithin = 45f, TowerQuiet = 12f;
        private const float Bowshot = 50f;
        /// <summary>Nobody to shoot at for this long: he comes down (s), and leaves towers alone for a while (s).</summary>
        private const float WatchSeconds = 7f, TowerPause = 25f;
        /// <summary>Thrown off or turned back, he tries again after this long (s).</summary>
        private static readonly Vector2 TryAgain = new Vector2(2f, 4.5f);
        /// <summary>Two are on one level when neither stands higher than this above the other (m).</summary>
        private const float SameLevel = 1.5f;
        /// <summary>From the rail he sees nobody who is so much further down than off.</summary>
        private const float TooSteep = 0.55f;

        /// <summary>From this far off a man behind the rail shows over it (m), and nearer than that he soon does not.</summary>
        private const float ShootsUpFrom = 19f, HiddenWithin = 15f;

        private Vector3 _lookout;
        private Ladder _lookoutFor;
        private float _nextLookout;

        private Climber _climber;
        private bool _goesUp;
        /// <summary>He has got no further since then; and how high he was.</summary>
        private float _stuckSince;
        private float _climbedTo;
        /// <summary>He gives up behind another on the ladder after this long, and before the full deck (s).</summary>
        private const float StuckBehind = 6f, StuckAtTheTop = 3f;
        /// <summary>Somebody below him does not make way: he drops after this long, and from where it would hurt after that (s).</summary>
        private const float DropsAfter = 3f, DropsFarAfter = 8f;
        private Ladder _post;            // the tower he keeps, or is on his way to
        private float _nextTower;
        private float _lastTarget;
        private bool _comesDown;
        private float _mayClimbAt;
        private int _shelter = -1;

        /// <summary>He climbs, keeps a tower or is on his way to one.</summary>
        internal bool Aloft => _self.OnLadder != null || _post != null || Ladder.Under(transform.position) != null;

        /// <summary>He and his opponent stand about as high.</summary>
        private bool Level => Mathf.Abs(opponent.transform.position.y - transform.position.y) < SameLevel;

        /// <summary>How far off he really is, up or down as well.</summary>
        private float Apart => Level ? Distance : Vector3.Distance(opponent.transform.position, transform.position);

        /// <summary>The tower his opponent is up on, or the ladder he is on, out of reach from here; null: he is not.</summary>
        private Ladder Above
        {
            get
            {
                if (opponent == null || opponent.transform.position.y - transform.position.y < SameLevel)
                {
                    return null;
                }

                return TowerOf(opponent);
            }
        }

        /// <summary>Where one has to walk to get at him: before his ladder, or with a bow, back to where he shows over the rail.</summary>
        private Vector3 WayTo(MeleeCombatant one)
        {
            Ladder ladder = TowerOf(one);
            if (ladder == null || one.transform.position.y - transform.position.y < SameLevel)
            {
                return one.transform.position;
            }

            return _self.HasBow ? PlaceToShootUp(ladder, one) : ladder.Foot;
        }

        /// <summary>The nearest place in a ring round the tower from which nothing hides him; without any, before the ladder.</summary>
        private Vector3 PlaceToShootUp(Ladder ladder, MeleeCombatant one)
        {
            if (Time.time < _nextLookout && _lookoutFor == ladder)
            {
                return _lookout;
            }

            _nextLookout = Time.time + 1.5f;
            _lookoutFor = ladder;
            _lookout = ladder.Foot;
            float least = float.PositiveInfinity;
            NavGround ground = NavGround.Current;
            Vector3 middle = ladder.Base;
            for (int i = 0; i < 12 && ground != null; i++)
            {
                Vector3 away = Quaternion.Euler(0f, i * 30f, 0f) * ladder.Facing * ShootsUpFrom;
                if (!ground.TryPlace(middle + away, false, out Vector3 place))
                {
                    continue;
                }

                float far = Flat(place - transform.position).sqrMagnitude;
                Vector3 eye = place + Vector3.up * EyeHeight;
                if (far < least && !Blocked(eye, Chest(one) - eye) && ground.IsReachable(transform.position, place, false))
                {
                    least = far;
                    _lookout = place;
                }
            }

            return _lookout;
        }

        /// <returns>True when a tower is what he is busy with; otherwise he goes on as on any ground.</returns>
        private bool MindsTowers(float dt)
        {
            if (Ladder.All.Count == 0)
            {
                return false;
            }

            if (_self.OnLadder != null)
            {
                Climb(dt);
                return true;
            }

            Ladder deck = Ladder.Under(transform.position);
            if (deck != null)
            {
                return KeepsDeck(deck, dt);
            }

            if (_self.HasBow && Mine == null)
            {
                return GoesToPost(dt);
            }

            Ladder above = opponent != null && !opponent.IsDead ? Above : null;
            if (above == null)
            {
                GiveUpTurn();
                return false;
            }

            return GoesAfterHim(above, dt);
        }

        private void GiveUpTurn()
        {
            _shelter = -1;
            if (_nextUp != null && _nextUp.Next == _self)
            {
                _nextUp.Next = null;
            }

            _nextUp = null;
        }

        private Ladder _nextUp; // it is his turn on this one

        // ------------------------------------------------------------------ up and down

        private bool Take(Ladder ladder, bool up)
        {
            _climber ??= Climber.Of(_self);
            _self.CancelDraw();
            LowerBlock();
            if (!_climber.TryTake(ladder))
            {
                return false;
            }

            _goesUp = up;
            _stuckSince = Time.time;
            _climbedTo = _climber.Height;
            return true;
        }

        private void Climb(float dt)
        {
            Ladder ladder = _self.OnLadder;
            if (ladder.Shape.OnWall)
            {
                ClimbTheWall(ladder, dt);
                return;
            }

            if (_goesUp && _post == null && (opponent == null || opponent.IsDead || Ladder.Of(opponent) != ladder))
            {
                MeleeCombatant another = EnemyOn(ladder);
                if (another != null)
                {
                    Engage(another);
                }
                else
                {
                    TurnBack(); // nobody up there any more
                }
            }

            float still = Time.time - _stuckSince;
            if (Mathf.Abs(_climber.Height - _climbedTo) > 0.05f || !_climber.HasHold)
            {
                (_stuckSince, _climbedTo) = (Time.time, _climber.Height);
            }
            else if (_goesUp && (ladder.ComesDownFrom(_climber.Height) || still > (_climber.Height < ladder.Highest - 0.05f ? StuckBehind : StuckAtTheTop)))
            {
                TurnBack(); // they stand in the gap, or he before him does not get on
                _mayClimbAt = Time.time + Range(TryAgain);
            }
            else if (!_goesUp && still > (_climber.Height < MeleeCombatant.SafeFall ? DropsAfter : DropsFarAfter))
            {
                _climber.LetGo();
                return;
            }

            _self.HoldShieldOverhead(_goesUp && _post == null);
            _climber.Steer(_goesUp ? 1f : -1f);
            float yaw = Vector3.SignedAngle(transform.forward, ladder.Facing, Vector3.up), pitch = _motor.Pitch - (_goesUp ? -25f : 30f);
            _motor.AddLook(new Vector2(Mathf.Clamp(yaw, -120f * dt, 120f * dt), Mathf.Clamp(pitch, -90f * dt, 90f * dt)));
        }

        private void TurnBack()
        {
            _goesUp = false;
            (_stuckSince, _climbedTo) = (Time.time, _climber.Height);
        }

        // ------------------------------------------------------------------ on the deck

        private bool KeepsDeck(Ladder deck, float dt)
        {
            Climber guest = deck.EnemyOf(_self);
            MeleeCombatant intruder = EnemyOn(deck);
            if (intruder != null)
            {
                Engage(intruder);
                _behindSomething = false;
                _lastTarget = Time.time;
                bool nearerOut = (deck.Mouth - transform.position).sqrMagnitude < (deck.Mouth - intruder.transform.position).sqrMagnitude;
                if (_self.HasBow && _post != null && nearerOut && !IsPostedOn(deck) && deck.Climbers.Count == 0 && !_self.IsAttacking)
                {
                    _comesDown = true; // the tower is lost
                }
                else
                {
                    return false; // up here they fight as anywhere
                }
            }
            else if (guest != null && NearestToTheMouth(deck))
            {
                Engage(guest.Fighter);
                KickDown(deck, guest, dt);
                return true;
            }

            bool shoots = _self.HasBow && (Squad == null || _post == deck) && !_comesDown;
            if (shoots)
            {
                if (Squad != null)
                {
                    if (opponent == null || opponent.IsDead || Time.time >= _nextSearch)
                    {
                        _nextSearch = Time.time + Mathf.Lerp(0.4f, 0.8f, Roll());
                        LookBelow(deck);
                    }
                }

                if (opponent != null && !opponent.IsDead && (Squad != null || Sees(deck, opponent)))
                {
                    _lastTarget = Time.time;
                    ShootFrom(deck, dt);
                    return true;
                }

                if (IsPostedOn(deck))
                {
                    LowerBlock();
                    _self.CancelDraw();
                    Vector3 ahead = transform.position + Station.Facing * 20f;
                    WalkOnDeck(deck, deck.AtTheRail(ahead, _self), ahead, dt);
                    return true;
                }

                if (Time.time < _lastTarget + WatchSeconds)
                {
                    LowerBlock();
                    _self.CancelDraw();
                    WalkOnDeck(deck, transform.position, deck.transform.position - deck.Facing * 20f, dt);
                    return true;
                }
            }

            // Nothing to do up here.
            _comesDown = true;
            Vector3 mouth = deck.Mouth;
            LowerBlock();
            _self.CancelDraw();
            if (deck.Climbers.Count == 0 && deck.InReach(transform.position) && Take(deck, false))
            {
                LeavePost(TowerPause);
                return true;
            }

            WalkOnDeck(deck, mouth, mouth + deck.Facing * 5f, dt);
            return true;
        }

        /// <summary>Of several up here one keeps the ladder; the others shoot on.</summary>
        private bool NearestToTheMouth(Ladder deck)
        {
            float mine = (deck.Mouth - transform.position).sqrMagnitude;
            foreach (MeleeCombatant one in deck.Keepers)
            {
                if (one != _self && one != null && !one.IsDead && deck.Holds(one.transform.position)
                    && (deck.Mouth - one.transform.position).sqrMagnitude < mine
                    && !(one.TryGetComponent(out HitReactions reactions) && reactions.IsDown))
                {
                    return false;
                }
            }

            return true;
        }

        private void LeavePost(float pause)
        {
            if (_post != null)
            {
                _post.LeavePost(_self);
            }

            _post = null;
            _comesDown = false;
            _nextTower = Time.time + pause;
        }

        private MeleeCombatant EnemyOn(Ladder deck)
        {
            Crowd.Near(deck.Deck, deck.Span + 0.3f, Around);
            foreach (MeleeCombatant one in Around)
            {
                if (one != _self && !one.IsDead && one.OnLadder == null && deck.Holds(one.transform.position)
                    && (Squad != null ? Sides.AreEnemies(_self, one) : one == opponent))
                {
                    return one;
                }
            }

            return null;
        }

        /// <summary>At the gap, his back to the deck: as soon as the head of whoever comes up is within reach he kicks.</summary>
        private void KickDown(Ladder deck, Climber guest, float dt)
        {
            _fighting = true;
            _lastTarget = Time.time;
            _self.CancelDraw();
            LowerBlock();
            Vector3 mouth = deck.Mouth;
            bool there = Flat(mouth - transform.position).sqrMagnitude < 0.05f;
            WalkOnDeck(deck, mouth, mouth - deck.Facing * 5f, dt, keepOff: false);
            if (there && guest.Height > deck.Highest - 0.9f && Vector3.Angle(transform.forward, -deck.Facing) < 25f && Time.time >= _nextAttackAt && _self.TryStartKick())
            {
                KicksStarted++;
                AttacksStarted++;
                _nextAttackAt = Time.time + Range(profile.attackInterval) * 0.4f;
            }
        }

        /// <summary>So many he looks at closely each time; whoever cannot be hit is passed over, and the next time he goes on with those further off.</summary>
        private const int LooksAtOnce = 8;

        /// <summary>Whom he could not hit since he last had somebody to shoot at, or had looked at everyone.</summary>
        private readonly HashSet<MeleeCombatant> _passedOver = new HashSet<MeleeCombatant>();

        /// <summary>Whom he looks at in this frame, the best first, and whom he was aiming at when he did.</summary>
        private readonly List<MeleeCombatant> _looksAt = new List<MeleeCombatant>();
        private MeleeCombatant _aimedAt;
        private bool _mayKeep;
        private float? _thenShootsFor;

        private static readonly List<float> Costs = new List<float>();
        private static readonly List<(Vector3 from, Vector3 way)> Lines = new List<(Vector3 from, Vector3 way)>();

        /// <summary>
        /// Looks for who can be hit from the rail: the nearest, sooner one with a bow, on a ladder or at work on an engine,
        /// sooner the one he has. Of those right under the wall and of those behind his back a battlement mostly hides
        /// everybody: they come last. What stands in the way he is told at the end of the frame, with all the other archers
        /// (<see cref="EndLook"/>), and until then he goes on with the one he has.
        /// </summary>
        /// <param name="deck">Null: from where he stands.</param>
        /// <param name="thenShootsFor">From his place, as soon as he is told, for so long (s); null: not before he thinks again.</param>
        private void LookBelow(Ladder deck, float? thenShootsFor = null)
        {
            _thenShootsFor = thenShootsFor;
            if (opponent != null && opponent.IsDead)
            {
                Engage(null);
            }

            Vector3 at = transform.position;
            Crowd.Foes(_self, at, BowSightDown, Around);
            Vector3? outwards = deck == null && Station != null ? Station.Facing : (Vector3?)null;
            _looksAt.Clear();
            Costs.Clear();
            foreach (MeleeCombatant one in Around)
            {
                Vector3 to = one.transform.position - at;
                float far = Flat(to).magnitude;
                float cost = far - (one == opponent ? 6f : 0f) - (one.HasBow ? 8f : 0f) - (one.AtWork != null || one.OnLadder != null ? 10f : 0f)
                    + ((one.GetHashCode() ^ Seed) & 7); // not all of them at the same man
                if (outwards is Vector3 way)
                {
                    cost += (to.y < -3f && -to.y > far * TooSteep ? 60f : 0f) + (Vector3.Dot(to, way) < 0f ? 60f : 0f);
                }

                int place = Costs.Count;
                while (place > 0 && cost < Costs[place - 1])
                {
                    place--;
                }

                if (place >= LooksAtOnce || far > SightTo(one, at) || _passedOver.Contains(one) || IsNotHisToShoot(one))
                {
                    continue;
                }

                Costs.Insert(place, cost);
                _looksAt.Insert(place, one);
                if (Costs.Count > LooksAtOnce)
                {
                    Costs.RemoveAt(LooksAtOnce);
                    _looksAt.RemoveAt(LooksAtOnce);
                }
            }

            _aimedAt = opponent;
            if (_looksAt.Count == 0)
            {
                EndLook(null, 0);
                return;
            }

            _mayKeep = opponent != null && !IsNotHisToShoot(opponent) && Flat(opponent.transform.position - at).magnitude < SightTo(opponent, at);
            Lines.Clear();
            foreach (MeleeCombatant one in _looksAt)
            {
                Lines.Add(LineTo(deck, one));
            }

            if (_mayKeep)
            {
                Lines.Add(LineTo(deck, opponent));
            }

            Sights.Ask(this, Lines);

            bool IsNotHisToShoot(MeleeCombatant one) => Station?.Only != null && (deck == null || IsPostedOn(deck)) && !Station.Only(one.transform.position);
        }

        /// <summary>How far off he shoots at this one (m): further from a wall or a tower.</summary>
        private static float SightTo(MeleeCombatant one, Vector3 at)
        {
            const float aFloor = 3f;
            return at.y - one.transform.position.y > aFloor ? BowSightDown : BowSight;
        }

        /// <param name="free">What nothing stands in the way of, his from the first on: those he looked at, then the one he had.</param>
        internal void EndLook(List<bool> free, int first)
        {
            if (opponent == _aimedAt) // he has not thought of something else since
            {
                Engage(BestOf(free, first));
            }

            if (_thenShootsFor is float dt && Station != null)
            {
                ShootOrLookOut(dt);
            }
        }

        /// <summary>
        /// The best of those he looked at whom nothing hides. Null: none of them; asked again he goes on until he has tried
        /// everyone in range, and then begins anew.
        /// </summary>
        private MeleeCombatant BestOf(List<bool> free, int first)
        {
            for (int i = 0; i < _looksAt.Count; i++)
            {
                MeleeCombatant one = _looksAt[i];
                if (free[first + i] && CanShootAt(one))
                {
                    _passedOver.Clear(); // the next time from the nearest on again
                    return one;
                }

                _passedOver.Add(one);
            }

            if (_looksAt.Count < LooksAtOnce)
            {
                _passedOver.Clear();
                return null;
            }

            // Nobody better so far: he does not let go of the one he is aiming at.
            return _mayKeep && free[first + _looksAt.Count] && CanShootAt(opponent) ? opponent : null;

            bool CanShootAt(MeleeCombatant one) => one != null && !one.IsDead && !(Mine != null && IsAmongHisOwn(one));
        }

        /// <summary>From the place at the rail nearest to him nothing stands in the way of an arrow.</summary>
        private bool Sees(Ladder deck, MeleeCombatant one)
        {
            (Vector3 eye, Vector3 way) = LineTo(deck, one);
            return !Blocked(eye, way);
        }

        /// <summary>From his eye, at the place at the rail nearest to him, to what he would aim at.</summary>
        private (Vector3 eye, Vector3 way) LineTo(Ladder deck, MeleeCombatant one)
        {
            Vector3 eye = deck != null ? deck.AtTheRail(one.transform.position, _self) + Vector3.up * EyeHeight : Eye;
            return (eye, (Mine != null ? Chest(one) : one.transform.position + Vector3.up * aimHeight) - eye);
        }

        /// <summary>Friends of his are at this one, or on the ladder that leads up to him: from below he would shoot them in the back.</summary>
        private bool IsAmongHisOwn(MeleeCombatant one)
        {
            const float near = 3.5f;
            Crowd.Near(one.transform.position, near, AtHim);
            return AtHim.Exists(other => other != null && other != _self && !other.IsDead && Sides.AreFriends(_self, other) && Mathf.Abs(other.transform.position.y - one.transform.position.y) < near);
        }

        private static readonly List<MeleeCombatant> AtHim = new List<MeleeCombatant>();

        private float EyeHeight => _self.ViewAnchor != null ? _self.ViewAnchor.position.y - transform.position.y : 1.6f;

        private void ShootFrom(Ladder deck, float dt)
        {
            _fighting = true;
            _friendInWay = false;
            WatchOpponent(dt);
            Face(_self.Beat.DeltaTime);
            Vector3 place = deck.AtTheRail(opponent.transform.position, _self);
            Vector3 to = Flat(place - transform.position);
            _motor.SpeedScale = _self.MoveScale;
            StepOnDeck(deck, to.magnitude < 0.12f ? Vector3.zero : Vector3.ClampMagnitude(to * 2f, 1f), true);
            if (to.magnitude < 0.6f || _self.IsDrawing)
            {
                Shoot();
            }
        }

        private void WalkOnDeck(Ladder deck, Vector3 place, Vector3 lookAt, float dt, bool keepOff = true)
        {
            Vector3 to = Flat(place - transform.position);
            float yaw = Vector3.SignedAngle(transform.forward, Flat(lookAt - transform.position), Vector3.up);
            _motor.AddLook(new Vector2(Mathf.Clamp(yaw, -turnSpeed * dt, turnSpeed * dt), Mathf.Clamp(_motor.Pitch - 20f, -90f * dt, 90f * dt)));
            _motor.SpeedScale = _self.MoveScale;
            StepOnDeck(deck, to.magnitude < 0.08f ? Vector3.zero : Vector3.ClampMagnitude(to * 2f, 0.8f), keepOff);
        }

        private void StepOnDeck(Ladder deck, Vector3 step, bool keepOff)
        {
            Vector3 local = transform.InverseTransformDirection(keepOff ? deck.KeepOffTheGap(transform.position, step) : step);
            _motor.SetMoveInput(new Vector2(local.x, local.z), false);
        }

        // ------------------------------------------------------------------ an archer goes up

        private bool GoesToPost(float dt)
        {
            if (Squad == null)
            {
                return false; // in a duel he keeps his distance on the ground
            }

            if (UnderOrders)
            {
                if (_post != null)
                {
                    LeavePost(0f); // he was on his way there
                }

                return false;
            }

            bool pressed = opponent != null && !opponent.IsDead && Apart < TowerQuiet;
            if (_post == null)
            {
                if (pressed || Time.time < _nextTower)
                {
                    return false;
                }

                _nextTower = Time.time + Mathf.Lerp(0.8f, 1.6f, Roll());
                _post = Station == null ? FreeTower() : HisTower();
                if (_post == null)
                {
                    return false;
                }

                _post.TakePost(_self, ordered: Station != null);
                _comesDown = false;
            }

            if (pressed || EnemyOn(_post) != null)
            {
                LeavePost(6f);
                return false;
            }

            Astray = 0f; // his squad does not wait for him
            _self.CancelDraw();
            if (_post.InReachBelow(transform.position))
            {
                if (Take(_post, true))
                {
                    _lastTarget = Time.time;
                }
                else
                {
                    Walk(Vector2.zero, false);
                }

                return true;
            }

            GoTo(_post.Foot, _post.Facing, dt, hurry: true);
            return true;
        }

        private Ladder FreeTower()
        {
            Ladder best = null;
            float least = TowerWithin;
            foreach (Ladder ladder in Ladder.All)
            {
                float distance = Flat(ladder.Foot - transform.position).magnitude;
                bool taken = !ladder.HasPost || ladder.EnemyOf(_self) != null;
                bool useful = opponent != null && Flat(opponent.transform.position - ladder.Foot).magnitude < Bowshot;
                if (distance < least && useful && !taken && EnemyOn(ladder) == null
                    && (NavGround.Current == null || NavGround.Current.IsReachable(transform.position, ladder.Foot, false)))
                {
                    least = distance;
                    best = ladder;
                }
            }

            return best;
        }

        // ------------------------------------------------------------------ after one who is up there

        /// <summary>His opponent is out of his reach: up after him, when it is his turn, or out of his sight.</summary>
        private bool GoesAfterHim(Ladder ladder, float dt)
        {
            if (Mine != null)
            {
                return RidesUpTo(ladder, dt);
            }

            if (_self.OnLadder == null && _reactions != null && _reactions.IsStaggered)
            {
                _mayClimbAt = Time.time + Range(TryAgain);
            }

            if (MayFollow(ladder) && ladder.HasRoomBelow && Time.time >= _mayClimbAt)
            {
                ladder.Next = _self;
                _nextUp = ladder;
                _shelter = -1;
                if (ladder.InReachBelow(transform.position))
                {
                    if (Take(ladder, true))
                    {
                        _mayClimbAt = Time.time + Range(TryAgain) + 1.5f; // should they throw him down
                    }
                    else
                    {
                        Walk(Vector2.zero, false);
                    }
                }
                else
                {
                    GoTo(ladder.Foot, ladder.Facing, dt, hurry: true);
                }

                return true;
            }

            if (_nextUp == ladder && ladder.HasRoomBelow)
            {
                GiveUpTurn(); // not yet: let another try
            }

            if (_shelter < 0)
            {
                _shelter = Mathf.FloorToInt(Roll() * 5f);
            }

            GoTo(ladder.Shelter(_shelter), ladder.Foot - transform.position, dt, hurry: true);
            return true;
        }

        /// <summary>It is nobody else's turn: whose it was is on his way up already, or up there.</summary>
        private bool MayFollow(Ladder ladder) =>
            ladder.Next == null || ladder.Next == _self || ladder.Next.IsDead || Ladder.Of(ladder.Next) == ladder;

        /// <summary>Nobody rides up a ladder: he gets off before it.</summary>
        private bool RidesUpTo(Ladder ladder, float dt)
        {
            if (Flat(ladder.Foot - Mine.transform.position).magnitude < 7f)
            {
                StopRiding();
                Rider.Of(_self).TryDismount();
                return true;
            }

            GoTo(ladder.Foot, ladder.Facing, dt, hurry: true);
            return true;
        }
    }
}
