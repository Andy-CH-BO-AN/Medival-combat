using System.Collections.Generic;
using MedievalCombat.Combat;
using UnityEngine;

namespace MedievalCombat.AI
{
    /// <summary>
    /// The duelist in a <see cref="AI.Pack"/>. While nobody of it fights he runs behind the one who leads: he asks for
    /// no way, looks for nobody further off than a few steps, and only keeps to the trail. When they fight he takes the
    /// nearest as he always does, and with nobody left near him goes to help the next who is still at it.
    /// </summary>
    public sealed partial class DuelistBrain
    {
        /// <summary>So many at one man are enough: whoever comes to help takes another, if there is one.</summary>
        private const int Enough = 4;
        /// <summary>Pushed off the trail, or held up on it, he looks for his own way for so long (s).</summary>
        private const float GoesHisOwnWay = 3f;

        /// <summary>Every so often it is seen how far he has got behind the others (s): not even so far (m), with him who leads further off than this (m), and he goes for himself for so long (s).</summary>
        private const float StandsFor = 2.5f, GetsNoFurther = 1.2f, LeftBehind = 3f, GoesAloneFor = 5f;

        private Pack _pack;
        private DuelistBrain _helps;
        private int _heldUp;
        private Vector3 _stoodAt;
        private float _stoodSince;

        /// <summary>Those he runs with; null: he goes for himself.</summary>
        public Pack Pack
        {
            get => _pack;
            internal set
            {
                _pack = value;
                (_stoodAt, _stoodSince) = (transform.position, Time.time);
            }
        }

        /// <summary>The mark on the trail he has got to; below nought: he is not on it.</summary>
        internal int OnTrail { get; set; } = -1;
        internal float LooksForTrailAt { get; set; }
        /// <summary>When he last got to another mark (s).</summary>
        internal float GotOnAt { get; set; }
        /// <summary>Until then he runs behind nobody (s): where they are they stand in each other's way.</summary>
        internal float GoesAloneUntil { get; private set; }
        /// <summary>He runs where the one who leads has run, and has not lost him.</summary>
        internal bool IsOnTheTrail => OnTrail >= 0;
        /// <summary>When a blow of his met somebody, or somebody's met him (s). An arrow does not count.</summary>
        internal float StruckAt { get; private set; } = float.NegativeInfinity;

        /// <summary>He is one to run with others: on his feet, alive and on his own errand.</summary>
        internal bool RunsInPack => isActiveAndEnabled && !_self.IsDead && _errand != null && Mine == null;
        private bool RunsBehind => Pack != null && !Pack.Fights && Pack.Leader != this;

        /// <summary>So near he fights with somebody: with a bow, as far as he shoots (m).</summary>
        internal float Reaches(float onFoot) => _self.HasBow ? BattleRange : onFoot;

        /// <summary>He has somebody so near, and gets at him.</summary>
        internal bool IsAtHim(float within) =>
            opponent != null && !opponent.IsDead && !_behindSomething && Distance < Reaches(within) && (_self.HasBow || !OnAnotherFloor(opponent));

        /// <summary>He has somewhere to run to, and knows how.</summary>
        internal bool WantsOn
        {
            get
            {
                if (_askedTheWay && _way.Count == 0)
                {
                    return false; // it is not his turn yet: another would have to ask again
                }

                return opponent != null ? Distance > Pack.Meets : _errand != null && (_errand.Place - transform.position).sqrMagnitude > Pack.Meets;
            }
        }

        /// <summary>One of them has met somebody: he looks who is nearest to him.</summary>
        internal void TurnsTo() => _nextSearch = 0f;

        /// <summary>Nobody fights any more: he lets go of whomever he was after, and runs on with the others.</summary>
        internal void LetsGo()
        {
            Engage(null);
            _helps = null;
            (_stoodAt, _stoodSince) = (transform.position, Time.time); // not since before the fight
            _nextSearch = Pack != null && Pack.Leader == this ? 0f : Time.time + Roll() * 0.5f;
        }

        /// <summary>He leads from now on: he goes where the other was going, by the way that one knew, and leaves alone whom he could not get at.</summary>
        internal void TakeOver(DuelistBrain other)
        {
            (_errand, other._errand) = (other._errand ?? _errand, _errand);
            _way.Clear();
            _way.AddRange(other._way);
            _wayGoal = other._wayGoal;
            _leftAlone.AddRange(other._leftAlone);
            _hasNoWay = _askedTheWay = false;
            _nextStraight = _asksAgainAt = 0f;
            _asksAnew = _way.Count > 0 && NavGround.Current != null && !NavGround.Current.IsStraight(transform.position, _way[0], false, out _);
            if (opponent == null)
            {
                _nextSearch = 0f;
            }
        }

        private void OnDamaged(Health _, HitInfo hit)
        {
            StruckAt = hit.Kind == AttackKind.Shot ? StruckAt : Time.time;
            Pack?.Fight();
        }

        private void OnHitLanded(HitInfo hit, HitZone _) => StruckAt = hit.Kind == AttackKind.Shot ? StruckAt : Time.time;

        /// <summary>Running behind the others: is there somebody a few steps off whom he gets at? Then all of them turn to.</summary>
        private void LooksOut()
        {
            Engage(null);
            Vector3 at = transform.position;
            Crowd.Foes(_self, at, Pack.Meets, Around);
            foreach (MeleeCombatant one in Around)
            {
                if (!IsLeftAlone(one, at) && !OnAnotherFloor(one) && GetsAt(one, at))
                {
                    Pack.Fight();
                    Search();
                    return;
                }
            }
        }

        /// <summary>He has done with his own: whom he takes on of those around the nearest of them who has not. Null: nobody he gets to.</summary>
        private MeleeCombatant Helps(Vector3 at)
        {
            _helps = Pack.WhoNeedsHelp(this);
            if (_helps == null)
            {
                return null;
            }

            Crowd.Foes(_self, _helps.transform.position, Pack.Meets, Around);
            if (_helps.opponent != null && !Around.Contains(_helps.opponent))
            {
                Around.Add(_helps.opponent);
            }

            const float elsewhere = 100f;
            MeleeCombatant pick = null;
            float least = float.PositiveInfinity;
            foreach (MeleeCombatant one in Around)
            {
                if (one.IsDead || IsLeftAlone(one, at))
                {
                    continue;
                }

                int others = Crowd.BesiegersOf(one) - (_claims && one == opponent ? 1 : 0);
                float cost = Cost(one, at, out _) + (others >= Enough ? elsewhere : 0f); // with only this one left they all go for him
                (least, pick) = cost < least ? (cost, one) : (least, pick);
            }

            if (pick == null)
            {
                return null;
            }

            _behindSomething = !GetsAt(pick, at);
            if (_behindSomething && !FindsAWayTo(pick, at))
            {
                _behindSomething = false;
                return null;
            }

            return pick;
        }

        /// <summary>With nobody to fight he keeps with the others.</summary>
        /// <returns>False: he leads, and goes his own way.</returns>
        private bool KeepsWithThem(float dt)
        {
            if (Pack == null || _errand == null || Mine != null)
            {
                return false;
            }

            if (Pack.Fights && _helps != null && !_helps._self.IsDead && _helps != this)
            {
                GoTo(_helps.transform.position, transform.forward, dt, hurry: true); // he does not get at anybody there yet
                return true;
            }

            if (Pack.Leader == this || HasStoodTooLong())
            {
                return false;
            }

            if (!Pack.TryLead(this, out Vector3 next))
            {
                GoTo(Pack.Leader.transform.position, transform.forward, dt, hurry: true); // he has lost the trail: a way of his own, until he comes upon it
                return true;
            }

            _way.Clear();
            (_straight, _hasNoWay, _nextStraight) = (true, false, 0f);
            StepTo(Flat(next - transform.position), transform.forward, dt, hurry: true);
            return true;
        }

        /// <summary>
        /// Where many meet, those before him may stand for long. He does not wait behind them with nothing to do: he goes
        /// for himself, as whoever has nobody to run with does.
        /// </summary>
        private bool HasStoodTooLong()
        {
            Vector3 at = transform.position;
            if (Pack.Fights || (Pack.Leader.transform.position - at).sqrMagnitude < LeftBehind * LeftBehind)
            {
                (_stoodAt, _stoodSince) = (at, Time.time);
                return false;
            }

            if (Time.time < _stoodSince + StandsFor)
            {
                return false;
            }

            // Not the moment he has moved a little: in a press he is pushed from side to side.
            bool stands = Flat(at - _stoodAt).sqrMagnitude < GetsNoFurther * GetsNoFurther;
            (_stoodAt, _stoodSince) = (at, Time.time);
            if (!stands)
            {
                return false;
            }

            GoesAloneUntil = Time.time + GoesAloneFor;
            Pack.Leave(this);
            return true;
        }

        /// <summary>He has got no further for a while, a second time in a row: what he runs after goes where he does not get through.</summary>
        private void IsHeldUpOnTheTrail()
        {
            if (RunsBehind && ++_heldUp > 1)
            {
                (_heldUp, OnTrail, LooksForTrailAt) = (0, -1, Time.time + GoesHisOwnWay);
            }
        }
    }
}
