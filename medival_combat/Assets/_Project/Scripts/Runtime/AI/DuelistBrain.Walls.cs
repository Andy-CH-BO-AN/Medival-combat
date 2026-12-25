using MedievalCombat.Climbing;
using MedievalCombat.Combat;
using UnityEngine;

namespace MedievalCombat.AI
{
    /// <summary>
    /// The duelist and ladders set against a wall. When his way leads up one he takes the one of several beside
    /// each other where the fewest wait; where too many do already he stays back, out of the press at its foot.
    /// Up on the wall he strikes at whoever comes over the edge.
    /// </summary>
    public sealed partial class DuelistBrain
    {
        /// <summary>Ladders no further apart than this belong together (m).</summary>
        private const float SamePlace = 7f;
        /// <summary>He makes up his mind which one to take from here (m), and stays back this far where there is no room.</summary>
        private const float ChoosesFrom = 16f, StaysBack = 12.5f;
        /// <summary>Each man before him is worth as much as walking so far (m).</summary>
        private const float PerMan = 1.8f;
        /// <summary>From up on the wall he strikes at one on a ladder whose feet are no lower than this below its top (m), from so near (m).</summary>
        private const float ShowsOverTheEdge = 1.25f, GuardsTheEdge = 5f;
        /// <summary>He hangs on this long where he does not get on, and then lets go (s).</summary>
        private const float HangsOn = 14f;

        private Ladder _wallLadder;

        /// <summary>The ladder his way leads up next; null: none.</summary>
        private Ladder LadderOnHisWay()
        {
            if (_way.Count == 0 || Ladder.All.Count == 0)
            {
                return null;
            }

            foreach (Ladder ladder in Ladder.All)
            {
                if (!ladder.Shape.OnWall)
                {
                    continue;
                }

                Vector3 top = ladder.Mouth;
                for (int i = 0; i < 2 && i < _way.Count; i++)
                {
                    // Up there next, or first to its foot and then up there.
                    bool leads = (_way[i] - top).sqrMagnitude < 1.4f * 1.4f && transform.position.y < top.y - SameLevel;
                    if (leads && (i == 0 || Flat(_way[0] - ladder.Foot).sqrMagnitude < 1.4f * 1.4f))
                    {
                        return ladder;
                    }
                }
            }

            return null;
        }

        /// <summary>Goes to the best of the ladders there and climbs it.</summary>
        /// <param name="next">Where he has to walk to now.</param>
        /// <returns>True when there is nowhere to walk: he has hold of it, or waits.</returns>
        private bool TakesAWallLadder(ref Vector3 next)
        {
            Ladder there = LadderOnHisWay();
            if (there == null)
            {
                return false;
            }

            Vector3 at = transform.position;
            if (Flat(there.Foot - at).sqrMagnitude > ChoosesFrom * ChoosesFrom)
            {
                return false;
            }

            Ladder best = null;
            float least = float.PositiveInfinity;
            foreach (Ladder ladder in Ladder.All)
            {
                if (!ladder.Shape.OnWall || Flat(ladder.Foot - there.Foot).sqrMagnitude > SamePlace * SamePlace)
                {
                    continue;
                }

                float cost = Flat(ladder.Foot - at).magnitude + PerMan * ladder.WaitingBut(_self) - (ladder == _wallLadder ? 2f : 0f);
                if (cost < least)
                {
                    least = cost;
                    best = ladder;
                }
            }

            if (!best.WaitsFor(_self))
            {
                _wallLadder = null;
                next = best.Foot;
                return Flat(best.Foot - at).sqrMagnitude < StaysBack * StaysBack;
            }

            _wallLadder = best;
            next = best.Foot;
            return best.InReachBelow(at) && (!best.HasRoomBelow || Take(best, true));
        }

        /// <summary>Up, over whatever holds him up for a while; with an enemy above him, under his shield.</summary>
        private void ClimbTheWall(Ladder ladder, float dt)
        {
            ladder.WaitsFor(_self);
            if (Mathf.Abs(_climber.Height - _climbedTo) > 0.05f || !_climber.HasHold)
            {
                (_stuckSince, _climbedTo) = (Time.time, _climber.Height);
            }
            else if (Time.time - _stuckSince > HangsOn)
            {
                _climber.LetGo();
                return;
            }

            if (Time.time >= _nextSearch)
            {
                _nextSearch = Time.time + 0.5f;
                _enemyAbove = GuardAt(ladder);
            }

            _self.HoldShieldOverhead(_enemyAbove);
            _climber.Steer(1f);
            float yaw = Vector3.SignedAngle(transform.forward, ladder.Facing, Vector3.up), pitch = _motor.Pitch + 25f;
            _motor.AddLook(new Vector2(Mathf.Clamp(yaw, -120f * dt, 120f * dt), Mathf.Clamp(pitch, -90f * dt, 90f * dt)));
        }

        private bool _enemyAbove;

        private bool GuardAt(Ladder ladder)
        {
            Vector3 mouth = ladder.Mouth;
            Crowd.Near(mouth, 2.2f, Around);
            foreach (MeleeCombatant one in Around)
            {
                if (Mathf.Abs(one.transform.position.y - mouth.y) < 1f && Sides.AreEnemies(_self, one))
                {
                    return true;
                }
            }

            return false;
        }

        /// <summary>He stands on the wall by a ladder, and this one is about to come over the edge: there is no wall between them any more.</summary>
        private bool ComesOverTheEdge(MeleeCombatant one)
        {
            Ladder ladder = one.OnLadder;
            if (ladder == null || !ladder.Shape.OnWall)
            {
                return false;
            }

            Vector3 mouth = ladder.Mouth, at = transform.position;
            return one.transform.position.y > ladder.transform.position.y + ladder.Highest - ShowsOverTheEdge
                && Mathf.Abs(at.y - mouth.y) < 1f && Flat(at - mouth).sqrMagnitude < GuardsTheEdge * GuardsTheEdge;
        }
    }
}
