using System;
using System.Collections.Generic;
using MedievalCombat.Combat;
using UnityEngine;

namespace MedievalCombat.AI
{
    /// <summary>
    /// About ten who go together. The squad has one way to go, worked out for all of them; each has a place
    /// in its ranks, beside and behind the point that moves along that way. Who meets an enemy fights him;
    /// afterwards he falls in again.
    /// </summary>
    public sealed class Squad
    {
        /// <summary>The point waits when its men are further from their places than this (m).</summary>
        private const float Patience = 4f;
        private const float FootSpacing = 1.7f, RidingSpacing = 4f;

        private readonly List<DuelistBrain> _members = new List<DuelistBrain>();
        private readonly List<Vector3> _way = new List<Vector3>();
        private Vector3 _point;
        /// <summary>Where the point has been, a metre apart, the newest last.</summary>
        private readonly List<Vector3> _trail = new List<Vector3>();
        private float _astray;
        private bool _started;

        public Squad(int side)
        {
            Side = side;
        }

        public int Side { get; }
        public IReadOnlyList<DuelistBrain> Members => _members;
        /// <summary>The first who still stands; null when none does.</summary>
        public DuelistBrain Leader { get; private set; }
        public bool Riding { get; private set; }
        /// <summary>The enemies it goes for.</summary>
        public Squad Target { get; private set; }
        /// <summary>The middle of those who still stand, without the men on towers.</summary>
        public Vector3 Centre { get; private set; }
        public Vector3 Facing { get; private set; } = Vector3.forward;
        public int Standing { get; private set; }
        /// <summary>Where one has to go to get at these enemies; null: not now. Unset: to where they are.</summary>
        public Func<Squad, Vector3?> WayTo { get; set; }
        /// <summary>Where it waits while there is nobody it could get at; null: where it is.</summary>
        public Vector3? Waits { get; set; }
        /// <summary>A third of them are fighting: the squad halts, and the rest look further round for somebody to fight.</summary>
        public bool Engaged { get; private set; }

        /// <summary>Takes him in; his rank is the order of joining.</summary>
        public void Add(DuelistBrain man)
        {
            _members.Add(man);
            man.Join(this);
        }

        internal void Count()
        {
            Standing = 0;
            Leader = null;
            int riding = 0, fighting = 0, afoot = 0;
            DuelistBrain aloft = null;
            Vector3 sum = Vector3.zero;
            _astray = 0f;
            foreach (DuelistBrain man in _members)
            {
                if (man == null || man.Self.IsDead)
                {
                    continue;
                }

                Standing++;
                riding += man.Self.Ride != null ? 1 : 0;
                if (man.Aloft || man.HasOwnTask)
                {
                    aloft ??= man; // the others go on without him
                    continue;
                }

                Leader ??= man;
                afoot++;
                fighting += man.Opponent != null ? 1 : 0;
                sum += man.transform.position;
                _astray += Mathf.Min(man.Astray, 2f * Patience); // one who is lost does not hold up the rest
            }

            if (Standing == 0)
            {
                return;
            }

            Leader ??= aloft;
            Centre = afoot > 0 ? sum / afoot : Leader.transform.position;
            _astray /= Mathf.Max(1, afoot);
            Riding = riding * 2 > Standing;
            Engaged = fighting * 3 >= Mathf.Max(1, afoot);
            if (!_started)
            {
                _started = true;
                _point = Centre;
                Facing = Leader.transform.forward;
            }
        }

        /// <summary>Picks whom to go for, and the way there.</summary>
        internal void Plan(IReadOnlyList<Squad> all)
        {
            if (Standing == 0)
            {
                return;
            }

            Squad best = null;
            Vector3 goal = default;
            float least = float.PositiveInfinity;
            foreach (Squad other in all)
            {
                if (other.Side == Side || other.Standing == 0)
                {
                    continue;
                }

                Vector3? there = WayTo == null ? other.Centre : WayTo(other);
                if (there == null)
                {
                    continue;
                }

                float cost = Vector3.Distance(Centre, there.Value) - (other == Target ? 8f : 0f);
                foreach (Squad friend in all)
                {
                    cost += friend != this && friend.Side == Side && friend.Standing > 0 && friend.Target == other ? 15f : 0f;
                }

                if (cost < least)
                {
                    least = cost;
                    best = other;
                    goal = there.Value;
                }
            }

            Target = best;
            if (best == null && Waits != null)
            {
                goal = Waits.Value;
            }
            else if (best == null && !FindSomebody(out goal))
            {
                _way.Clear();
                return;
            }

            // Behind a fight the point waits among its men, and goes on from there.
            if (Engaged || (_point - Centre).sqrMagnitude > 900f)
            {
                _point = Leader.transform.position;
                _trail.Clear();
            }

            if (NavGround.Current == null || !NavGround.Current.TryFindWay(_point, goal, Riding, _way))
            {
                _way.Clear();
                _way.Add(goal);
            }
        }

        /// <summary>An enemy who goes with no squad: the player, when he is the last of his side.</summary>
        private bool FindSomebody(out Vector3 where)
        {
            where = default;
            float least = float.PositiveInfinity;
            foreach (MeleeCombatant one in MeleeCombatant.All)
            {
                float distance = Vector3.Distance(one.transform.position, Centre);
                if (!one.IsDead && Sides.AreEnemies(Leader.Self, one) && distance < least)
                {
                    least = distance;
                    where = one.transform.position;
                }
            }

            return least < float.PositiveInfinity;
        }

        /// <summary>The point goes on along the way, and waits for its men.</summary>
        internal void March(float dt)
        {
            if (Standing == 0 || Engaged || _way.Count == 0 || _astray > (Riding ? 1.5f : 1f) * Patience)
            {
                return;
            }

            float left = (Riding ? 6f : 3.8f) * dt;
            while (left > 0f && _way.Count > 0)
            {
                Vector3 to = _way[0] - _point;
                float distance = to.magnitude;
                if (distance <= left)
                {
                    _point = _way[0];
                    _way.RemoveAt(0);
                    left -= distance;
                    continue;
                }

                _point += to * (left / distance);
                to.y = 0f;
                if (to.sqrMagnitude > 1e-4f)
                {
                    Facing = Vector3.RotateTowards(Facing, to.normalized, 1.5f * dt, 0f);
                }

                left = 0f;
            }

            if (_trail.Count == 0 || (_trail[_trail.Count - 1] - _point).sqrMagnitude > 1f)
            {
                _trail.Add(_point);
                if (_trail.Count > 60)
                {
                    _trail.RemoveAt(0);
                }
            }
        }

        private int Files => Mathf.Clamp(Mathf.CeilToInt(Mathf.Sqrt(_members.Count * 2f)), 1, 6);
        private float Spacing => Riding ? RidingSpacing : FootSpacing;

        /// <summary>Where this one belongs now: in ranks behind the point, or where there is no room for them, one behind the other the way it came.</summary>
        internal Vector3 PlaceOf(DuelistBrain man)
        {
            int rank = 0;
            foreach (DuelistBrain other in _members) // the ranks close up
            {
                if (other == man)
                {
                    break;
                }

                rank += other != null && !other.Self.IsDead && !other.HasOwnTask ? 1 : 0;
            }

            int files = Files;
            Vector3 right = Vector3.Cross(Vector3.up, Facing);
            Vector3 place = _point + right * ((rank % files - (files - 1) * 0.5f) * Spacing) - Facing * (rank / files * Spacing);
            if (rank == 0 || NavGround.Current == null || NavGround.Current.IsStraight(_point, place, Riding, out Vector3 until))
            {
                return rank == 0 && files % 2 == 0 ? _point : place;
            }

            int back = Mathf.RoundToInt(rank * Spacing);
            return _trail.Count > 0 ? _trail[Mathf.Max(0, _trail.Count - 1 - back)] : until;
        }
    }
}
