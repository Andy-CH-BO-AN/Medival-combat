using System.Collections.Generic;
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
            }
        }

        /// <summary>He goes about on his own.</summary>
        public bool IsOnHisOwn => _errand != null;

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
            bool rides = Mine != null, there = rides
                ? ground.TryPlace(to, true, out Vector3 beside, LeansOut + 1f) && Flat(beside - to).sqrMagnitude < LeansOut * LeansOut && ground.IsReachable(at, beside, true)
                : ground.IsReachable(at, to, false);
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

        /// <summary>In the saddle: past those whom no horse gets to, to the nearest he can ride at. Everybody is weighed only once.</summary>
        private MeleeCombatant FirstHeCanRideAt(Vector3 at, float sight, out MeleeCombatant hidden, out bool waits, out bool hiddenWaits)
        {
            (hidden, waits, hiddenWaits) = (null, false, false);
            LookedAt.Clear();
            for (float ring = Mathf.Min(sight, NearRing);; ring = sight)
            {
                bool all = ring >= sight;
                Crowd.Near(at, ring, Around);
                Nearest.Clear();
                foreach (MeleeCombatant one in Around)
                {
                    if (one == null || one.IsDead || LookedAt.Contains(one) || !Sides.AreEnemies(_self, one) || BeyondHisPost(one) || AcrossTheWall(one) || HasPassed(one, at) || IsLeftAlone(one, at))
                    {
                        continue;
                    }

                    float cost = Cost(one, at, out bool his);
                    int place = Nearest.Count;
                    while (place > 0 && Nearest[place - 1].cost > cost)
                    {
                        place--;
                    }

                    if (place < LooksAt && (all || cost <= NearRing - KeepsTo)) // somebody outside the ring may cost less than the rest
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
        private void LeaveAlone(MeleeCombatant one, float seconds)
        {
            _leftAlone.RemoveAll(left => left.one == one || Time.time >= left.until);
            _leftAlone.Add((one, Time.time + seconds));
            _leansOutFor = _leansOutFor == one ? null : _leansOutFor;
        }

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
