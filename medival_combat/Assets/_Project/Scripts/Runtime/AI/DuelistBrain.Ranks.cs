using MedievalCombat.Combat;
using UnityEngine;

namespace MedievalCombat.AI
{
    /// <summary>
    /// The duelist in a <see cref="Testudo"/>. He goes to his place and keeps it, in step with the others and his
    /// shield up as it is held there, and thrusts at who comes before him, or chops with an axe. Only
    /// one who gets at him while he is still on his way makes him forget about it.
    /// </summary>
    public sealed partial class DuelistBrain
    {
        /// <summary>So near to his place he keeps step (m), and so near he stands in it.</summary>
        private const float ToHisPlace = 1.3f, InHisPlace = 0.04f;
        /// <summary>He strikes at who is no further than this from straight ahead (degrees); past the man before him a little less.</summary>
        private const float StrikesAside = 40f, StrikesPast = 20f;

        /// <summary>Riders he keeps an eye on so much further out than he reaches (m): they are there at once.</summary>
        private const float SeesRiders = 7f;

        internal bool IsDown => _reactions != null && _reactions.IsDown;

        /// <summary>He is one of a shield wall just now.</summary>
        public bool InTestudo => Squad?.Shell != null && Squad.Shell.PlaceOf(this) >= 0;

        /// <summary>This one stands in the same shield wall as he.</summary>
        private bool IsMate(MeleeCombatant one)
        {
            foreach (DuelistBrain man in Squad.Members)
            {
                if (man != null && man._self == one)
                {
                    return man.InTestudo;
                }
            }

            return one == Squad.Shell.Guest;
        }

        /// <summary>The ranks open: he may do as he likes.</summary>
        internal void FallOut()
        {
            _self.HoldShieldUp(ShieldHold.AtHisSide);
            Engage(null);
            _nextSearch = 0f;
            _nextStraight = 0f;
            _way.Clear();
        }

        /// <returns>True while he is busy with keeping his place; false: he is none of them, or has to defend himself on the way.</returns>
        private bool InRanks(float dt)
        {
            Testudo shell = Squad.Shell;
            int place = shell.PlaceOf(this);
            if (place < 0)
            {
                return false;
            }

            Vector3 off = Flat(shell.At(place) - transform.position);
            float far = off.magnitude;
            Astray = far;
            if (far > ToHisPlace)
            {
                _self.HoldShieldUp(ShieldHold.AtHisSide);
                if (Attacker(OwnSkin) != null)
                {
                    return false;
                }

                Engage(null);
                LowerBlock();
                GoTo(shell.At(place), shell.FacingOf(place), dt, hurry: true);
                return true;
            }

            LowerBlock();
            _self.HoldShieldUp(shell.HoldOf(place));
            Vector3 facing = shell.FacingOf(place);
            if (Time.time >= _nextSearch)
            {
                _nextSearch = Time.time + Mathf.Lerp(0.2f, 0.35f, Roll());
                _behindSomething = false;
                Engage(_self.CanThrust || _self.ShieldActive ? BeforeHim(facing, shell.HoldOf(place) == ShieldHold.High ? StrikesAside : StrikesPast) : null);
            }

            if (opponent != null && !opponent.IsDead)
            {
                _fighting = true;
                WatchOpponent(dt);
                Face(_self.Beat.DeltaTime);
                StrikeFromTheRanks();
            }
            else
            {
                float yaw = Vector3.SignedAngle(transform.forward, facing, Vector3.up);
                _motor.AddLook(new Vector2(Mathf.Clamp(yaw, -turnSpeed * dt, turnSpeed * dt), Mathf.Clamp(_motor.Pitch, -90f * dt, 90f * dt)));
            }

            _motor.SpeedScale = 1f;
            Vector3 speed = shell.VelocityOf(place) + (far > InHisPlace ? off * 2.5f : Vector3.zero);
            Vector3 local = transform.InverseTransformDirection(speed) / Mathf.Max(0.5f, _motor.WalkSpeed);
            _motor.SetMoveInput(speed.sqrMagnitude < 0.0025f ? Vector2.zero : new Vector2(local.x, local.z), false);
            return true;
        }

        /// <summary>Whoever cannot thrust, with an axe in one hand, swings it, which does not reach as far (m).</summary>
        private float ReachInRanks => _self.CanThrust ? _self.ApproximateThrustReach : _self.ApproximateReach;

        /// <summary>The nearest enemy his weapon gets at from where he stands; null: nobody.</summary>
        private MeleeCombatant BeforeHim(Vector3 facing, float aside)
        {
            Vector3 at = transform.position;
            Crowd.Near(at, ReachInRanks + SeesRiders, Around);
            float near = ReachInRanks + 1.5f;
            MeleeCombatant best = null;
            float least = float.PositiveInfinity;
            foreach (MeleeCombatant one in Around)
            {
                Vector3 to = Flat(one.transform.position - at);
                if (!one.IsDead && to.sqrMagnitude < least && (one.Ride != null || to.sqrMagnitude < near * near) && Sides.AreEnemies(_self, one)
                    && Mathf.Abs(one.transform.position.y - at.y) < OutOfReach && Vector3.Angle(facing, to) < aside)
                {
                    least = to.sqrMagnitude;
                    best = one;
                }
            }

            return best;
        }

        private void StrikeFromTheRanks()
        {
            if (!_self.CanAttack || Time.time < _nextAttackAt)
            {
                return;
            }

            bool thrusts = _self.CanThrust;
            float arrivesIn = thrusts
                ? _self.Weapon.ThrustWindupTime + _self.Weapon.ThrustReleaseTime * 0.6f
                : _self.Weapon.WindupTime + _self.Weapon.ReleaseTime * 0.5f;
            float body = Theirs != null ? 0.55f : 0f; // he meets the mount before the man
            float reach = ReachInRanks - (thrusts ? 0.1f : 0f) + body;
            // One who rides at him is met with the weapon as far out as it goes, while he still comes on at full speed.
            bool meets = Theirs != null && Closing > ChargeSpeed
                ? Distance <= reach + Closing * arrivesIn
                : Meets(ToOpponent(), RelativeVelocity, arrivesIn, reach);
            if (!meets || !(thrusts ? _self.TryStartThrust() : _self.TryStartAttack(ChopInRanks())))
            {
                return;
            }

            AttacksStarted++;
            if (thrusts)
            {
                ThrustsStarted++;
                PickHeight(true);
            }
            else
            {
                _goesForLegs = false; // he cannot step in, and without that it falls short of them
            }

            Judge();
            _nextAttackAt = Time.time + Range(profile.attackInterval) * 0.8f;
        }

        /// <summary>Over the rim of a shield that he holds before him; level under one that is over his head.</summary>
        private SwingDirection ChopInRanks() =>
            _self.ShieldOverhead ? SwingDirection.Left : Roll() < 0.5f ? SwingDirection.Down : SwingDirection.DownLeft;
    }
}
