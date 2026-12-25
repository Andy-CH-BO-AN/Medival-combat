using System.Collections.Generic;
using UnityEngine;

namespace MedievalCombat.AI
{
    /// <summary>Round walls and through doors: whoever hit him may be in a house by now, or he himself behind a counter.</summary>
    public sealed partial class TownVillagerBrain
    {
        /// <summary>Close enough to a corner to turn for the next (m), and how often he looks for a better way (s).</summary>
        private const float AtCorner = 0.35f, LooksEvery = 0.4f;
        /// <summary>So close to home he goes straight there, however tightly it stands between other things (m).</summary>
        private const float NearHome = 1.2f;
        /// <summary>From here he goes straight for somebody who has got up on a table or a cart, or they would all queue for the same spot beside it (m).</summary>
        private const float RoundTheTable = 3f;

        private readonly List<Vector3> _round = new List<Vector3>();
        private float _nextWayAt;

        /// <summary>Something stands between him and where he goes, and he goes round it.</summary>
        private bool GoesRound => _round.Count > 0;

        /// <summary>Where he has to go first to get to <paramref name="goal"/>; the goal itself where nothing is in the way or no ground is known.</summary>
        private Vector3 Toward(Vector3 goal)
        {
            NavGround ground = NavGround.Current;
            if (ground == null)
            {
                _round.Clear();
                return goal;
            }

            if (Time.time >= _nextWayAt)
            {
                _nextWayAt = Time.time + LooksEvery + InTurn;
                if (ground.IsStraight(transform.position, goal, false, out _) || IsUpOnSomethingNear(ground, goal))
                {
                    _round.Clear();
                }
                else
                {
                    ground.TryFindWay(transform.position, goal, false, _round);
                }
            }

            while (GoesRound && Vector3.ProjectOnPlane(_round[0] - transform.position, Vector3.up).sqrMagnitude < AtCorner * AtCorner)
            {
                _round.RemoveAt(0);
            }

            return GoesRound ? _round[0] : goal;
        }

        /// <summary>So that they do not all look in the same frame when the whole town is roused (s).</summary>
        private float InTurn => _slotIndex % 8 * 0.02f;

        private bool IsUpOnSomethingNear(NavGround ground, Vector3 goal)
        {
            Vector3 to = goal - transform.position, breast = Vector3.up * aimHeight;
            return to.sqrMagnitude < RoundTheTable * RoundTheTable && !ground.TryPlace(goal, false, out _, 0.45f) && !SightBlocked(transform.position + breast, to);
        }

        private void ForgetWay()
        {
            _round.Clear();
            _nextWayAt = Time.time + InTurn;
        }

        private bool IsBehindWall()
        {
            Vector3 eye = _self.ViewAnchor != null ? _self.ViewAnchor.position : transform.position + Vector3.up * 1.6f;
            return SightBlocked(eye, Target.position + Vector3.up * aimHeight - eye);
        }
    }
}
