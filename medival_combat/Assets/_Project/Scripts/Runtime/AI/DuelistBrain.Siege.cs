using MedievalCombat.Characters;
using MedievalCombat.Combat;
using UnityEngine;

namespace MedievalCombat.AI
{
    /// <summary>
    /// The duelist at a siege. He keeps step with an engine of war, both hands on it, until somebody gets at
    /// him; or as an archer he stands at his place on a wall or behind the ranks and shoots at whom he sees
    /// from there, however far below or above that is.
    /// </summary>
    public sealed partial class DuelistBrain
    {
        /// <summary>He lays hands on it from here (m), and is at his place.</summary>
        private const float AtHand = 0.55f;
        /// <summary>So near to his place he goes straight for it, in step with the others (m).</summary>
        private const float InStep = 1.6f;
        /// <summary>An archer at his post takes one this near for his own affair (m).</summary>
        private const float TooNear = 3.5f;

        /// <summary>He has both hands on what he was sent to work at.</summary>
        public bool LendsHand => Station?.Work != null && _self.AtWork == Station.Work && !(_reactions != null && _reactions.IsDown);

        /// <summary>He has a place of his own away from his squad, which goes on without him.</summary>
        internal bool HasOwnTask => _errand != null || (Station != null && (Station.Rooted || Station.Work != null || !Station.WithHisSquad));

        /// <returns>True while he is busy with it; false: an enemy is upon him.</returns>
        private bool Works(float dt)
        {
            if (Time.time >= _nextSearch)
            {
                _nextSearch = Time.time + Mathf.Lerp(0.3f, 0.5f, Roll());
                MeleeCombatant near = Attacker(OwnSkin);
                // Not one on the other side of a door.
                Engage(near != null && (NavGround.Current == null || NavGround.Current.IsStraight(transform.position, near.transform.position, false, out _)) ? near : null);
            }

            if (opponent != null && !opponent.IsDead && Apart < OwnSkin + 0.5f)
            {
                _self.LetGoOfWork();
                _behindSomething = false;
                return false;
            }

            Vector3 off = Flat(Station.Place - transform.position);
            Astray = 0f; // his squad does not wait for him
            if (off.magnitude > InStep)
            {
                _self.LetGoOfWork();
                GoTo(Station.Place, Station.Facing, dt, hurry: true);
                return true;
            }

            if (off.magnitude < AtHand)
            {
                _self.TakeHold(Station.Work);
            }

            LowerBlock();
            float yaw = Vector3.SignedAngle(transform.forward, Station.Facing, Vector3.up);
            _motor.AddLook(new Vector2(Mathf.Clamp(yaw, -turnSpeed * dt, turnSpeed * dt), Mathf.Clamp(_motor.Pitch - 5f, -90f * dt, 90f * dt)));
            _motor.SpeedScale = 1f;
            Vector3 speed = Station.Velocity + off * 2.5f;
            Vector3 local = transform.InverseTransformDirection(speed) / Mathf.Max(0.5f, _motor.WalkSpeed);
            _motor.SetMoveInput(new Vector2(local.x, local.z), false);
            return true;
        }

        /// <summary>The nearest enemy on this level who is this near; null: nobody.</summary>
        private MeleeCombatant Attacker(float within)
        {
            Vector3 at = transform.position;
            Crowd.Foes(_self, at, within, Around);
            MeleeCombatant best = null;
            float least = float.PositiveInfinity;
            foreach (MeleeCombatant one in Around)
            {
                float far = (one.transform.position - at).sqrMagnitude;
                if (far < least && Mathf.Abs(one.transform.position.y - at.y) < SameLevel)
                {
                    least = far;
                    best = one;
                }
            }

            return best;
        }

        /// <returns>True while he shoots, looks out or is on his way to his place; false: he has to defend himself.</returns>
        private bool ShootsFromHisPlace(float dt)
        {
            Vector3 off = Station.Place - transform.position;
            bool there = Flat(off).sqrMagnitude < InStep * InStep && Mathf.Abs(off.y) < 1.2f;
            bool looks = false;
            if (opponent == null || opponent.IsDead || Time.time >= _nextSearch)
            {
                _nextSearch = Time.time + Mathf.Lerp(0.5f, 0.9f, Roll());
                MeleeCombatant near = Attacker(TooNear);
                if (near != null)
                {
                    Engage(near);
                    _behindSomething = false;
                    return false;
                }

                looks = there;
                if (!there)
                {
                    Engage(null);
                }
            }
            else if (Apart < TooNear)
            {
                return false;
            }

            Astray = 0f;
            if (!there)
            {
                _self.CancelDraw();
                LowerBlock();
                GoTo(Station.Place, Station.Facing, dt, hurry: true);
                return true;
            }

            _motor.SpeedScale = _self.MoveScale;
            if (looks)
            {
                LookBelow(null, thenShootsFor: dt);
            }
            else
            {
                ShootOrLookOut(dt);
            }

            Vector3 step = transform.InverseTransformDirection(Vector3.ClampMagnitude(Flat(off) * 1.5f, 0.6f));
            _motor.SetMoveInput(Flat(off).sqrMagnitude < 0.04f ? Vector2.zero : new Vector2(step.x, step.z), false);
            return true;
        }

        /// <summary>At his place: shoots at the one he has, or looks out over the field.</summary>
        private void ShootOrLookOut(float dt)
        {
            if (opponent == null || opponent.IsDead)
            {
                _self.CancelDraw();
                LowerBlock();
                float yaw = Vector3.SignedAngle(transform.forward, Station.Facing, Vector3.up);
                _motor.AddLook(new Vector2(Mathf.Clamp(yaw, -120f * dt, 120f * dt), Mathf.Clamp(_motor.Pitch, -90f * dt, 90f * dt)));
            }
            else
            {
                _fighting = true;
                _lastTarget = Time.time;
                WatchOpponent(dt);
                Face(_self.Beat.DeltaTime);
                Shoot();
            }
        }

        /// <summary>For so long he has seen nobody to shoot at from his place (s).</summary>
        internal float SeesNobodyFor => Time.time - _lastTarget;

        private float _hadUseAt;

        /// <summary>For so long he has not drawn his bow at anybody he sees, though he may (s): to catch sight of somebody for a moment does not count.</summary>
        internal float OfNoUseFor => Time.time - _hadUseAt;

        /// <summary>There is somebody whom he sees from where he is.</summary>
        internal bool SeesHisOpponent => opponent != null && !opponent.IsDead && _inSight;
    }
}
