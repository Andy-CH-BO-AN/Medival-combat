using System.Collections.Generic;
using System.Runtime.CompilerServices;
using MedievalCombat.Combat;
using UnityEngine;

namespace MedievalCombat.AI
{
    /// <summary>
    /// Where one man goes by himself, though he still belongs to a squad: he keeps no rank, waits for nobody, and
    /// takes on whomever he meets on the way.
    /// </summary>
    public class Errand
    {
        /// <summary>As far as he gets in the saddle, and where he wants to get to.</summary>
        public Vector3 Before, Place;
        /// <summary>No horse gets to it.</summary>
        public bool OnFoot;
        /// <summary>He is in a narrow place that others have to get through after him: straight on, and he does not turn round for anybody.</summary>
        public bool PushesOn;
        /// <summary>A wall of shields stands in the way: behind his own he waits until there is room.</summary>
        public bool MeetsShields;
        /// <summary>He only wants to get away: he strikes at nobody who is not at him.</summary>
        public bool Leaves;
        /// <summary>In the saddle he looks no further round for somebody than this (m); 0: as far as he sees.</summary>
        public float Sight;
        /// <summary>On the road he rides no faster than this (m/s); 0: he stands and waits.</summary>
        public float Pace = float.PositiveInfinity;
        /// <summary>His lane winds between walls and is known to be clear: he looks no further ahead than its next point, or he would turn away from what lies beyond the bend.</summary>
        public bool Winds;
        /// <summary>At the end of it he comes to a stand and waits, looking this way; zero: he does not.</summary>
        public Vector3 Facing;
        /// <summary>There is room on both sides of the road: behind one who has stopped he does not wait, whatever that one waits for.</summary>
        public bool IsInTheOpen;
        /// <summary>On the road he does not wait behind this one, and his horse goes by him however narrow it is. Null: nobody.</summary>
        public MeleeCombatant PassesBy;

        /// <summary>He rides along a road with others before and behind him: the next point of his lane from here. False: straight to where he wants to go.</summary>
        public virtual bool TryLead(Vector3 at, out Vector3 next)
        {
            next = Before;
            return false;
        }
    }

    /// <summary>The duelist on an <see cref="Errand"/>.</summary>
    public sealed partial class DuelistBrain
    {
        /// <summary>Alone he goes round a house to somebody no further off than this (m).</summary>
        private const float GoesRoundTo = 35f;
        /// <summary>On foot he looks round for somebody so far (m).</summary>
        private const float ErrandSight = 30f;
        /// <summary>From the saddle he gets at somebody so far beside the ground his horse can stand on (m).</summary>
        private const float LeansOut = 2.2f;
        /// <summary>He strikes at him as he rides by: he gives himself so long to get there, and once he is there so long to have done with him (s).</summary>
        private const float GetsThereIn = 15f, LeansOutFor = 6f;
        private const float IsThere = 10f;
        /// <summary>Then he leaves him alone for so long and rides on (s).</summary>
        private const float RidesOnFor = 8f;
        /// <summary>So many he looks at closely, the nearest first, until there is one he can get at.</summary>
        private const int LooksAt = 6;
        /// <summary>So much higher he leaves people alone (m).</summary>
        private const float TooHigh = 3.5f;
        /// <summary>That there is a way to somebody he believes for so long (s).</summary>
        private const float KnowsTheWay = 2f;

        /// <summary>What another has found out about the way to somebody holds for him too, if he could walk over to where that one stood (m).</summary>
        private const float AsGoodAsThere = 6f;
        private const int MostFindings = 512;
        private static readonly Dictionary<MeleeCombatant, (Vector3 from, bool rides, bool there, float until)> Findings = new Dictionary<MeleeCombatant, (Vector3 from, bool rides, bool there, float until)>();

        private const int WaysInAFrame = 3;
        private static readonly List<(MeleeCombatant one, float cost, bool waits)> Nearest = new List<(MeleeCombatant one, float cost, bool waits)>();
        private static readonly List<MeleeCombatant> LookedAt = new List<MeleeCombatant>();
        private static int _waysIn = -1, _ways;

        private MeleeCombatant _knowsTheWayTo, _leansOutFor;
        private float _knowsTheWayUntil, _looksAgainAt, _leansOutUntil;
        private bool _rodeAtHim;
        private Errand _errand;

        /// <summary>Null: he goes with his squad.</summary>
        public Errand Errand
        {
            get => _errand;
            set
            {
                if ((_errand == null) != (value == null))
                {
                    (_nextSearch, _nextStraight, _leansOutFor) = (0f, 0f, null);
                }

                _errand = value;
                _hasNoWay = _askedTheWay = _queues = false;
                if (value == null)
                {
                    Pack?.Leave(this);
                }
            }
        }

        /// <summary>He goes about on his own.</summary>
        public bool IsOnHisOwn => _errand != null;

        /// <summary>He is as near to where his errand leads as he gets, and has nobody to fight: no way goes on from there.</summary>
        public bool HasNoWay => _hasNoWay && _errand != null && opponent == null;

        /// <summary>He storms a place, or is in the way there: straight on.</summary>
        private bool PushesOn => _errand != null ? _errand.PushesOn : Squad != null && Squad.Presses;

        private bool IsNoAffairOfHisErrand(Vector3 at)
        {
            float own = (at - transform.position).sqrMagnitude;
            return own > OwnSkin * OwnSkin && (_errand.Leaves || at.y > Mathf.Max(transform.position.y, _errand.Place.y) + TooHigh);
        }

        /// <summary>Nothing is between them; a rider need not get his horse to where the other stands, if he can reach him from beside it.</summary>
        private bool HasAStraightWayTo(Vector3 at, MeleeCombatant one)
        {
            Vector3 to = one.transform.position;
            NavGround ground = NavGround.Current;
            if (ground.IsStraight(at, to, Mine != null, out _))
            {
                _leansOutFor = _leansOutFor == one ? null : _leansOutFor;
                return true;
            }

            if (Mine == null || _errand == null)
            {
                return false;
            }

            if (_self.HasBow)
            {
                return !Blocked(Eye, Chest(one) - Eye);
            }

            if (_errand.PushesOn)
            {
                return false; // others have to get through behind him
            }

            bool leans = ground.TryPlace(to, true, out Vector3 beside, LeansOut + 1f) && Flat(beside - to).sqrMagnitude < LeansOut * LeansOut
                && Mathf.Abs(beside.y - to.y) < SameLevel && ground.IsStraight(at, beside, true, out _);
            if (leans && _leansOutFor != one)
            {
                (_leansOutFor, _leansOutUntil, _rodeAtHim) = (one, Time.time + GetsThereIn, false);
            }

            return leans;
        }

        /// <summary>
        /// On his own: whether he goes for one whom he cannot get at straight, in the saddle or on foot. Ways are dear: each looks
        /// for one only now and then, and all together for a few in a frame.
        /// </summary>
        private bool FindsAWayTo(MeleeCombatant one, Vector3 at)
        {
            if (one == _knowsTheWayTo && Time.time < _knowsTheWayUntil)
            {
                return true;
            }

            if ((one.transform.position - at).sqrMagnitude > GoesRoundTo * GoesRoundTo || Time.time < _looksAgainAt)
            {
                return false;
            }

            bool rides = Mine != null;
            if (!IsKnown(one, at, rides, out bool there))
            {
                if (_waysIn != Time.frameCount)
                {
                    (_waysIn, _ways) = (Time.frameCount, 0);
                }

                if (_ways++ >= WaysInAFrame)
                {
                    return false;
                }

                Vector3 to = one.transform.position;
                NavGround ground = NavGround.Current;
                there = rides
                    ? ground.TryPlace(to, true, out Vector3 beside, LeansOut + 1f) && Flat(beside - to).sqrMagnitude < LeansOut * LeansOut && ground.IsReachable(at, beside, true)
                    : ground.IsReachable(at, to, false);
                Tell(one, at, rides, there);
            }

            if (there)
            {
                (_knowsTheWayTo, _knowsTheWayUntil) = (one, Time.time + KnowsTheWay);
            }
            else
            {
                (_knowsTheWayTo, _looksAgainAt) = (null, Time.time + KnowsTheWay);
                LeaveAlone(one, ForgetsHim);
            }

            return there;
        }

        /// <summary>There is a way to where this one is. Once found it is not asked for again at every look about him.</summary>
        private bool HasAWayTo(MeleeCombatant one, Vector3 at)
        {
            if (one == _knowsTheWayTo && Time.time < _knowsTheWayUntil)
            {
                return true;
            }

            if (!IsKnown(one, at, Mine != null, out bool there))
            {
                there = NavGround.Current.IsReachable(at, one.transform.position, Mine != null);
                Tell(one, at, Mine != null, there);
            }

            if (there)
            {
                (_knowsTheWayTo, _knowsTheWayUntil) = (one, Time.time + KnowsTheWay);
            }

            return there;
        }

        /// <summary>Somebody near him has only just found out whether there is a way to this one.</summary>
        private static bool IsKnown(MeleeCombatant one, Vector3 at, bool rides, out bool there)
        {
            there = false;
            if (!Findings.TryGetValue(one, out (Vector3 from, bool rides, bool there, float until) found) || found.rides != rides || Time.time >= found.until
                || (found.from - at).sqrMagnitude > AsGoodAsThere * AsGoodAsThere || !NavGround.Current.IsStraight(at, found.from, rides, out _))
            {
                return false;
            }

            there = found.there;
            return true;
        }

        private static void Tell(MeleeCombatant one, Vector3 at, bool rides, bool there)
        {
            if (Findings.Count >= MostFindings)
            {
                Findings.Clear();
            }

            Findings[one] = (at, rides, there, Time.time + KnowsTheWay);
        }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ForgetFindings() => Findings.Clear();

        /// <summary>In the saddle: past those whom no horse gets to, to the nearest he can ride at. Everybody is weighed only once.</summary>
        private MeleeCombatant FirstHeCanRideAt(Vector3 at, float sight, out MeleeCombatant hidden, out bool waits, out bool hiddenWaits)
        {
            (hidden, waits, hiddenWaits) = (null, false, false);
            LookedAt.Clear();
            for (float ring = Mathf.Min(sight, NearRing);; ring = Mathf.Min(sight, ring * 2f))
            {
                bool all = ring >= sight;
                Crowd.Foes(_self, at, ring, Around);
                Nearest.Clear();
                foreach (MeleeCombatant one in Around)
                {
                    if (LookedAt.Contains(one) || BeyondHisPost(one) || AcrossTheWall(one) || HasPassed(one, at) || IsLeftAlone(one, at))
                    {
                        continue;
                    }

                    float cost = Cost(one, at, out bool his);
                    int place = Nearest.Count;
                    while (place > 0 && Nearest[place - 1].cost > cost)
                    {
                        place--;
                    }

                    if (place < LooksAt && (all || cost <= ring - KeepsTo)) // somebody outside the ring may cost less than the rest
                    {
                        Nearest.Insert(place, (one, cost, his));
                        if (Nearest.Count > LooksAt)
                        {
                            Nearest.RemoveAt(LooksAt);
                        }
                    }
                }

                foreach ((MeleeCombatant one, _, bool his) in Nearest)
                {
                    if (LookedAt.Count >= LooksAt)
                    {
                        return null;
                    }

                    if (GetsAt(one, at))
                    {
                        waits = his;
                        return one;
                    }

                    LookedAt.Add(one);
                    (hidden, hiddenWaits) = hidden == null ? (one, his) : (hidden, hiddenWaits);
                }

                if (all)
                {
                    return null;
                }
            }
        }

        /// <summary>He leaves this one alone for so long (s), and takes the next.</summary>
        internal void LeaveAlone(MeleeCombatant one, float seconds)
        {
            _leftAlone.RemoveAll(left => left.one == one || Time.time >= left.until);
            _leftAlone.Add((one, Time.time + seconds));
            _leansOutFor = _leansOutFor == one ? null : _leansOutFor;
        }

        internal bool LeavesAlone(MeleeCombatant one) => _leftAlone.Exists(left => left.one == one && Time.time < left.until);

        /// <summary>He has left this one alone, and it is no use to look at him again yet: in the saddle, as long as he stays where no horse gets to.</summary>
        private bool IsLeftAlone(MeleeCombatant one, Vector3 at)
        {
            bool left = false;
            foreach ((MeleeCombatant other, float until) in _leftAlone)
            {
                left |= other == one && Time.time < until;
            }

            if (!left)
            {
                return false;
            }

            Vector3 to = one.transform.position;
            return _errand != null && Mine != null && NavGround.Current != null
                ? (_self.HasBow ? Blocked(Eye, Chest(one) - Eye) : !NavGround.Current.IsStraight(at, to, true, out _))
                : (to - at).sqrMagnitude > ComesToHim * ComesToHim || OnAnotherFloor(one);
        }

        /// <summary>Beside whoever rides this far to the side of him he goes by (m), and behind the one before him he leaves so much from nose to tail (m).</summary>
        private const float Lane = 1.1f, LeavesBetween = 1.2f;
        /// <summary>Waiting behind one of his own on the road.</summary>
        private bool _queues;
        /// <summary>And behind whom.</summary>
        private DuelistBrain _queuesBehind;
        /// <summary>Since when the one before him has stood there, though nobody is before that one (s).</summary>
        private float _heldSince = float.PositiveInfinity;

        /// <summary>In his lane, a horse's length behind the one before him and as fast as that lets him; at full gallop where it is free.</summary>
        private void RideTheRoad(Vector3 next)
        {
            if (_errand is { Pace: <= 0f })
            {
                (_queues, _heldSince, _stuckFor) = (true, float.PositiveInfinity, 0f);
                Mine.Motor.Steer(Mine.Motor.Speed > 1f ? -1f : 0f, 0f, false);
                return;
            }

            Transform mount = Mine.transform;
            bool open = _errand is { IsInTheOpen: true };
            float goesRoundAfter = open ? 0.4f : 1.5f, roundHim = open ? 5f : 3f;
            float speed = Mathf.Max(0f, Mine.Motor.Speed), length = Mine.Definition.Length, most = _errand?.Pace ?? float.PositiveInfinity;
            bool waitsToo = false;
            DuelistBrain behind = null;
            Crowd.Near(mount.position, length + 4f + speed, Around);
            foreach (MeleeCombatant one in Around)
            {
                if (one == _self || one.Ride == null || one == _errand?.PassesBy || !Sides.AreFriends(_self, one))
                {
                    continue;
                }

                Transform other = one.Ride.transform;
                Vector3 to = Flat(other.position - mount.position);
                float ahead = Vector3.Dot(to, mount.forward);
                if (ahead <= 0.3f || Mathf.Abs(Vector3.Dot(to, mount.right)) > Lane || Vector3.Dot(other.forward, mount.forward) < -0.3f)
                {
                    continue;
                }

                bool isBeforeHimToo = Vector3.Dot(-to, other.forward) > 0.3f && Mathf.Abs(Vector3.Dot(to, other.right)) < Lane;
                if (isBeforeHimToo && RuntimeHelpers.GetHashCode(_self) < RuntimeHelpers.GetHashCode(one))
                {
                    continue; // each has the other before him: one of them has to go first
                }

                float free = ahead - (length + one.Ride.Definition.Length) * 0.5f - LeavesBetween;
                float lets = Mathf.Max(0f, Vector3.Dot(one.Ride.Velocity, mount.forward) + free * 1.5f);
                if (lets < most)
                {
                    most = lets;
                    waitsToo = one.TryGetComponent(out behind) && behind._queues && !open && !WaitsForHim(behind);
                }
            }

            _heldSince = most < 1f && !waitsToo ? Mathf.Min(_heldSince, Time.time) : float.PositiveInfinity;
            if (Time.time > _heldSince + goesRoundAfter)
            {
                _queues = false;
                Head(RoundHisOwn(Flat(next - mount.position), float.PositiveInfinity), 0.6f, false, noFaster: roundHim); // whoever has stopped there may stay for good
                return;
            }

            _queues = most < 1f;
            if (_queues)
            {
                _queuesBehind = behind;
                Mine.Motor.Steer(speed > 1f ? -1f : 0f, 0f, false);
                _stuckFor = 0f; // he does not back into those behind him
                return;
            }

            Vector3 way = Flat(next - mount.position);
            const float sharp = 60f, turnsAt = 5f;
            if (open && Vector3.Angle(mount.forward, way) > sharp)
            {
                most = Mathf.Min(most, turnsAt); // a wide turn would take him into whatever stands beside the road
            }

            Head(way, 1f, true, _errand is { Winds: true } ? way.magnitude : float.PositiveInfinity, Mathf.Min(most, SpeedToTurnTo(way, way.magnitude)));
        }

        /// <summary>This one waits behind another, and he behind the next, and so on round to himself: nobody in the ring would ever move.</summary>
        private bool WaitsForHim(DuelistBrain one)
        {
            const int most = 12;
            for (int i = 0; i < most && one != null && one._queues; i++)
            {
                one = one._queuesBehind;
                if (one == this)
                {
                    return true;
                }
            }

            return false;
        }

        /// <summary>What keeps him from getting on, for whoever wants to know; empty: nothing.</summary>
        internal string HeldUpBy
        {
            get
            {
                if (Mine == null)
                {
                    return WhatHoldsHimOnFoot;
                }

                if (Mathf.Abs(Mine.Motor.Speed) > 1f)
                {
                    return string.Empty;
                }

                Collider by = Mine.Motor.HeldBy;
                return _queues ? "a friend before him" : Mine.Leans ? "a man" : by == null ? Mine.Motor.HeldByWater ? "water" : Mine.Motor.WantsOn ? string.Empty : "he stands"
                    : by.GetComponentInParent<MedievalCombat.Mounts.Mount>() is { } mount ? mount.Rider != null ? "a horse" : "a loose horse"
                    : Characters.FirstPersonMotor.IsSomebody(by) ? by.TryGetComponent(out DuelistBrain one) && one.InTestudo ? "shields" : "a man" : "a wall";
            }
        }

        private string WhatHoldsHimOnFoot
        {
            get
            {
                const float goes = 0.7f, close = 1.3f;
                if (_self.OnLadder != null)
                {
                    return "on a ladder";
                }

                if (Speed > goes)
                {
                    return string.Empty;
                }

                if (Station != null || (opponent != null && Distance < 4f))
                {
                    return Station == null ? "fights" : Station.Work != null ? "at work" : opponent != null ? "shoots" : "at his place";
                }

                if (!_straight && _way.Count == 0 && _errand != null)
                {
                    return _askedTheWay ? "waits for a way" : "no way";
                }

                Vector3 to = _heading.sqrMagnitude > 0.01f ? _heading.normalized : transform.forward;
                Crowd.Near(transform.position, close, Around);
                foreach (MeleeCombatant one in Around)
                {
                    if (one != _self && !one.IsDead && Vector3.Dot(Flat(one.transform.position - transform.position).normalized, to) > 0.7f)
                    {
                        return Sides.AreFriends(_self, one) ? "a friend before him" : "a man";
                    }
                }

                return _heading.sqrMagnitude > 0.01f ? "a wall" : "he stands";
            }
        }

        /// <summary>How fast he gets on, in the saddle or on foot (m/s).</summary>
        internal float Speed => Mine != null ? Mine.Motor.Speed : Flat(_motor.Velocity).magnitude;

        /// <summary>Among his own he waits for nobody: if one of them stands in his way he goes round him, on the side where he is not.</summary>
        /// <param name="far">How far it is to where he wants to get to (m): who stands behind that is not in his way.</param>
        private Vector3 RoundHisOwn(Vector3 way, float far)
        {
            const float round = 45f, stands = 1.5f;
            Vector3 at = Mine.transform.position;
            Crowd.Near(at, Mine.Definition.Length + 1.5f, Around);
            foreach (MeleeCombatant one in Around)
            {
                if (one == _self || one.Ride == null || one.Ride.Motor.Speed > stands || !Sides.AreFriends(_self, one))
                {
                    continue;
                }

                Vector3 to = Flat(one.Ride.transform.position - at);
                float off = Vector3.SignedAngle(way, to, Vector3.up);
                if (Mathf.Abs(off) < 35f && to.magnitude < far)
                {
                    return Quaternion.AngleAxis(off > 0f ? -round : round, Vector3.up) * way;
                }
            }

            return way;
        }
    }
}
