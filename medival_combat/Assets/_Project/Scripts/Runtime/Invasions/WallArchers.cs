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
    /// they follow him; told to go for the enemy they stay where they are, for from up there they get at him best.
    /// Anywhere else they are archers like all others.
    /// </summary>
    public sealed class WallArchers : MonoBehaviour
    {
        private const float LooksEvery = 0.5f;
        /// <summary>So far along the wall they spread at most (m), and leave this much room for the player.</summary>
        private const float Spread = 40f, HisRoom = 1.3f;
        /// <summary>No more gaps than this are theirs: the nearest.</summary>
        private const int Most = 12;
        /// <summary>From this near he goes to his gap by himself (m); until then he goes with his squad.</summary>
        private const float GoesFrom = 35f;
        /// <summary>He has to go this far for them to come after him (m).</summary>
        private const float ComesAfter = 7f;
        /// <summary>A gap is somebody else's when he has his place this near to it (m).</summary>
        private const float Theirs = 1f;

        private readonly List<(Vector3 at, Vector3 facing)> _gaps = new List<(Vector3, Vector3)>();
        private Squad _squad;
        private Levy _levy;
        private Func<IReadOnlyList<MeleeCombatant>> _garrison;
        private Vector3? _about;
        private float _nextLook;

        /// <param name="garrison">Everybody who may have a place up there already.</param>
        public void Take(Squad squad, Levy levy, Func<IReadOnlyList<MeleeCombatant>> garrison) => (_squad, _levy, _garrison) = (squad, levy, garrison);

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

            Vector3 at = _squad.Order switch
            {
                SquadOrder.Hold => _squad.Post,
                SquadOrder.Follow => _levy.Player.transform.position,
                _ => _about ?? _squad.Leader.transform.position,
            };
            return Colosseum.IsOnTheWalk(at) ? at : (Vector3?)null;
        }

        private void FindGaps(Vector3 about)
        {
            _gaps.Clear();
            foreach ((Vector3 at, Vector3 facing) in Colosseum.GapsNear(about, Spread))
            {
                if (_gaps.Count < Most && (at - about).sqrMagnitude > HisRoom * HisRoom && !IsTheirs(at) && _levy.Ground.TryPlace(at, false, out Vector3 stand, 0.8f))
                {
                    _gaps.Add((stand, facing));
                }
            }
        }

        private bool IsTheirs(Vector3 at)
        {
            foreach (MeleeCombatant man in _garrison())
            {
                if (man != null && !man.IsDead && man.TryGetComponent(out DuelistBrain brain) && brain.Squad != _squad && brain.Station != null
                    && (brain.Station.Place - at).sqrMagnitude < Theirs * Theirs)
                {
                    return true;
                }
            }

            return false;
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
