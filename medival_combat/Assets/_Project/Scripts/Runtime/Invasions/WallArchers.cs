using System;
using System.Collections.Generic;
using MedievalCombat.AI;
using MedievalCombat.Arena;
using MedievalCombat.Combat;
using UnityEngine;

namespace MedievalCombat.Invasions
{
    /// <summary>
    /// The player's squad when he holds the wall. As long as it is up on the walk each of them stands at a gap in the
    /// battlements and shoots down from there: about the place they have been told to hold, or about the player when
    /// they follow him; told to go for the enemy they stay as long as they can shoot at him from up there, and once they
    /// have gone down to him they do not come back up, unless they are told to.
    /// Anywhere else they are archers like all others.
    /// </summary>
    public sealed class WallArchers : MonoBehaviour
    {
        private const float LooksEvery = 0.5f;
        /// <summary>After so long without anybody to shoot at they come down, if told to go for the enemy (s).</summary>
        private const float NobodyFor = 8f;
        /// <summary>So far along the wall they spread at most (m), and leave this much room for the player.</summary>
        private const float Spread = 40f, HisRoom = 1.3f;
        /// <summary>No more gaps than this are theirs: the nearest.</summary>
        private const int Most = 12;
        /// <summary>From this near he goes to his gap by himself (m); until then he goes with his squad.</summary>
        private const float GoesFrom = 35f;
        /// <summary>He has to go this far for them to come after him (m).</summary>
        private const float ComesAfter = 7f;
        /// <summary>A gap is a gate archer's when he has his place this near to it (m).</summary>
        private const float Theirs = 1f;

        private readonly List<(Vector3 at, Vector3 facing)> _gaps = new List<(Vector3, Vector3)>();
        private Squad _squad;
        private Levy _levy;
        private List<Vector3> _theirs;
        private Vector3? _about;
        private Func<Vector3, Vector3> _below;
        private float _nextLook;
        private bool _attacks; // down there, until they are given another order

        /// <param name="theirs">The places of a gate's own archers, whether anybody stands there just now or not.</param>
        /// <param name="below">Where in the city, near to this place, they stand ready when there is nobody left to go for.</param>
        public void Take(Squad squad, Levy levy, List<Vector3> theirs, Func<Vector3, Vector3> below) => (_squad, _levy, _theirs, _below) = (squad, levy, theirs, below);

        private void Update()
        {
            if (_squad == null || Time.time < _nextLook)
            {
                return;
            }

            _nextLook = Time.time + LooksEvery;
            Vector3? about = About();
            if (about == null)
            {
                _about = null;
                Leave(_ => true);
                return;
            }

            if (_about == null || (about.Value - _about.Value).sqrMagnitude > (_squad.Order == SquadOrder.Follow ? ComesAfter * ComesAfter : 1f))
            {
                _about = about;
                FindGaps(about.Value);
                Leave(man => !_gaps.Exists(g => g.at == man.Station.Place)); // who is at one of them already stays there
            }

            foreach (DuelistBrain man in _squad.Members)
            {
                if (man != null && !man.Self.IsDead && man.Station == null && FindGap(man, out (Vector3 at, Vector3 facing) gap)
                    && (man.transform.position - gap.at).sqrMagnitude < GoesFrom * GoesFrom)
                {
                    man.Hold(new Station { Place = gap.at, Facing = gap.facing, Rooted = true, WithHisSquad = true });
                }
            }
        }

        /// <summary>The place on the walk they are to stand about; null: they are not wanted up there.</summary>
        private Vector3? About()
        {
            if (_squad.Standing == 0)
            {
                return null;
            }

            if (_squad.Order != SquadOrder.None)
            {
                _attacks = false;
                Vector3 at = _squad.Order == SquadOrder.Hold ? _squad.Post : _levy.Player.transform.position;
                return Colosseum.IsOnTheWalk(at) ? at : (Vector3?)null;
            }

            // Told to go for the enemy: from the wall, as long as they see any; then down to those who are in the city.
            if (_about != null && !(SeesNobody() && IsAnybodyInTheCity()))
            {
                return _about;
            }

            if (_attacks || _about != null || _squad.Target != null || !Colosseum.IsOnTheWalk(_squad.Leader.transform.position))
            {
                if (!_attacks)
                {
                    _attacks = true;
                    _squad.Waits = _below(_squad.Leader.transform.position); // not up on the wall again
                }

                return null;
            }

            return _squad.Waits is Vector3 post && Colosseum.IsOnTheWalk(post) ? post : _squad.Leader.transform.position;
        }

        private bool SeesNobody()
        {
            foreach (DuelistBrain man in _squad.Members)
            {
                if (man != null && !man.Self.IsDead && man.OfNoUseFor < NobodyFor)
                {
                    return false;
                }
            }

            return true;
        }

        private bool IsAnybodyInTheCity()
        {
            foreach (Squad other in _levy.Host.Squads)
            {
                if (other.Side != _squad.Side && other.Standing > 0 && _squad.WayTo(other) != null)
                {
                    return true;
                }
            }

            return false;
        }

        private void FindGaps(Vector3 about)
        {
            _gaps.Clear();
            foreach ((Vector3 at, Vector3 facing) in Colosseum.GapsNear(about, Spread))
            {
                if (_gaps.Count < Most && (at - about).sqrMagnitude > HisRoom * HisRoom && !_theirs.Exists(t => (t - at).sqrMagnitude < Theirs * Theirs) && _levy.Ground.TryPlace(at, false, out Vector3 stand, 0.8f))
                {
                    _gaps.Add((stand, facing));
                }
            }
        }

        /// <summary>The nearest to the middle that nobody has.</summary>
        private bool FindGap(DuelistBrain man, out (Vector3 at, Vector3 facing) gap)
        {
            foreach ((Vector3 at, Vector3 facing) one in _gaps)
            {
                bool taken = false;
                foreach (DuelistBrain other in _squad.Members)
                {
                    taken |= other != null && other != man && !other.Self.IsDead && other.Station != null && other.Station.Place == one.at;
                }

                if (!taken)
                {
                    gap = one;
                    return true;
                }
            }

            gap = default;
            return false;
        }

        private void Leave(Predicate<DuelistBrain> who)
        {
            foreach (DuelistBrain man in _squad.Members)
            {
                if (man != null && !man.Self.IsDead && man.Station != null && who(man))
                {
                    man.Hold(null);
                }
            }
        }
    }
}
