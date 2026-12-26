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
        /// <summary>For one whom no horse gets to he gets off, if he is this near (m) and no more than so many are at him.</summary>
        private const float GetsOffForHim = 22f;
        private const int EnoughForHim = 3;
        /// <summary>From the saddle he gets at somebody so far beside the ground his horse can stand on (m).</summary>
        private const float LeansOut = 2.2f;
        /// <summary>So much higher he leaves people alone (m).</summary>
        private const float TooHigh = 3.5f;
        /// <summary>That there is a way to somebody he believes for so long (s).</summary>
        private const float KnowsTheWay = 2f;

        private MeleeCombatant _knowsTheWayTo, _getsOffFor;
        private float _knowsTheWayUntil;
        private Errand _errand;

        /// <summary>Null: he goes with his squad.</summary>
        internal Errand Errand
        {
            get => _errand;
            set
            {
                if ((_errand == null) != (value == null))
                {
                    (_nextSearch, _nextStraight, _getsOffFor) = (0f, 0f, null);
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
                return true;
            }

            return Mine != null && _errand != null && ground.TryPlace(to, true, out Vector3 beside, LeansOut + 1f) && Flat(beside - to).sqrMagnitude < LeansOut * LeansOut
                && Mathf.Abs(beside.y - to.y) < SameLevel && ground.IsStraight(at, beside, true, out _);
        }

        /// <summary>On his own: whether he goes for one whom he cannot get at straight, in the saddle or on foot.</summary>
        private bool FindsAWayTo(MeleeCombatant one, Vector3 at)
        {
            if (one == _knowsTheWayTo && Time.time < _knowsTheWayUntil)
            {
                return true;
            }

            Vector3 to = one.transform.position;
            if ((to - at).sqrMagnitude > GoesRoundTo * GoesRoundTo)
            {
                return false;
            }

            NavGround ground = NavGround.Current;
            bool rides = Mine != null, there = rides
                ? ground.TryPlace(to, true, out Vector3 beside, LeansOut + 1f) && Flat(beside - to).sqrMagnitude < LeansOut * LeansOut && ground.IsReachable(at, beside, true)
                : ground.IsReachable(at, to, false);
            if (!there && rides && !_errand.PushesOn && Flat(to - at).sqrMagnitude < GetsOffForHim * GetsOffForHim && Crowd.BesiegersOf(one) < EnoughForHim && ground.IsReachable(at, to, false))
            {
                (there, _getsOffFor) = (true, one);
            }

            (_knowsTheWayTo, _knowsTheWayUntil) = there ? (one, Time.time + KnowsTheWay) : (null, 0f);
            return there;
        }

        /// <summary>Among his own he waits for nobody: if one of them stands in his way he goes round him, on the side where he is not.</summary>
        private Vector3 RoundHisOwn(Vector3 way)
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

                float off = Vector3.SignedAngle(way, Flat(one.Ride.transform.position - at), Vector3.up);
                if (Mathf.Abs(off) < 35f)
                {
                    return Quaternion.AngleAxis(off > 0f ? -round : round, Vector3.up) * way;
                }
            }

            return way;
        }
    }
}
