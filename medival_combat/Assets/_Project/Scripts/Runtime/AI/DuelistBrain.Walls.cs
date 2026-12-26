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
        /// <summary>He hangs on this long where he does not get on, and then goes down again (s).</summary>
        private const float HangsOn = 14f;

        /// <summary>He thinks again about which one to take this often (s).</summary>
        private const float ChoosesEvery = 0.4f;

        private Ladder _wallLadder;
        private float _nextChoice;

        /// <summary>The ladder his way leads up next; null: none.</summary>
        private Ladder LadderOnHisWay()
        {
            if (_way.Count == 0 || Ladder.All.Count == 0)
            {
                return null;
            }

            for (int l = 0; l < Ladder.All.Count; l++)
            {
                Ladder ladder = Ladder.All[l];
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
            float together = Mathf.Max(SamePlace, there.Shape.Together);
            bool hasChosen = _wallLadder != null && Time.time < _nextChoice + ChoosesEvery && Flat(_wallLadder.Foot - there.Foot).sqrMagnitude < together * together;
            if (!hasChosen && Flat(there.Foot - at).sqrMagnitude > ChoosesFrom * ChoosesFrom) // on his way to another one he may get further from this
            {
                return false;
            }

            if (Time.time >= _nextChoice || _wallLadder == null)
            {
                _nextChoice = Time.time + ChoosesEvery;
                _wallLadder = Shortest(there, at);
            }

            if (_wallLadder == null || !_wallLadder.WaitsFor(_self))
            {
                _wallLadder = null; // too many at every one of them
                next = there.Foot;
                return Flat(there.Foot - at).sqrMagnitude < StaysBack * StaysBack;
            }

            next = _wallLadder.Foot;
            if (!_wallLadder.InReachBelow(at))
            {
                return false;
            }

            if (_wallLadder.HasRoomBelow && Take(_wallLadder, true))
            {
                _way.Clear(); // up there he looks round anew
            }

            return true;
        }

        /// <summary>The one with room where he gets on soonest; null: there is no room at any. Others than that on his way only if he can walk straight to them.</summary>
        private Ladder Shortest(Ladder there, Vector3 at)
        {
            Ladder best = null;
            float least = float.PositiveInfinity, together = Mathf.Max(SamePlace, there.Shape.Together);
            for (int i = 0; i < Ladder.All.Count; i++)
            {
                Ladder ladder = Ladder.All[i];
                if (!ladder.Shape.OnWall || Flat(ladder.Foot - there.Foot).sqrMagnitude > together * together || !ladder.HasTurnFor(_self))
                {
                    continue;
                }

                float cost = Flat(ladder.Foot - at).magnitude + PerMan * ladder.WaitingBut(_self) - (ladder == _wallLadder ? 2f : 0f);
                if (cost < least && (ladder == there || NavGround.Current.IsStraight(at, ladder.Foot, false, out _)))
                {
                    least = cost;
                    best = ladder;
                }
            }

            return best;
        }

        /// <summary>Up, and down again where he does not get on for a while; with an enemy above him, under his shield.</summary>
        private void ClimbTheWall(Ladder ladder, float dt)
        {
            if (_goesUp)
            {
                ladder.WaitsFor(_self);
            }

            if (Mathf.Abs(_climber.Height - _climbedTo) > 0.05f || !_climber.HasHold)
            {
                (_stuckSince, _climbedTo) = (Time.time, _climber.Height);
            }
            else if (_goesUp && Time.time - _stuckSince > HangsOn)
            {
                TurnBack();
            }
            else if (!_goesUp && Time.time - _stuckSince > (_climber.Height < MeleeCombatant.SafeFall ? DropsAfter : DropsFarAfter))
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
            _climber.Steer(_goesUp ? 1f : -1f);
            float yaw = Vector3.SignedAngle(transform.forward, ladder.Facing, Vector3.up), pitch = _motor.Pitch - (_goesUp ? -25f : 30f);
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

        /// <summary>The tower he is up on, or the ladder to it. One that leans on a wall is no tower: nobody goes after him there from below.</summary>
        private static Ladder TowerOf(MeleeCombatant one)
        {
            Ladder ladder = Ladder.Of(one);
            return ladder != null && ladder.Shape.OnWall ? null : ladder;
        }

        /// <summary>
        /// He cannot get at him, however near he looks from above: this one is still on his way up the outside of
        /// the wall, or stands at the foot of the one whose post is up here.
        /// </summary>
        private bool AcrossTheWall(MeleeCombatant one)
        {
            if (_self.HasBow)
            {
                return false;
            }

            float higher = one.transform.position.y - transform.position.y;
            bool climbs = one.OnLadder != null && one.OnLadder.Shape.OnWall && higher > SameLevel;
            return (climbs || (Station != null && higher < -SameLevel)) && !ComesOverTheEdge(one);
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
