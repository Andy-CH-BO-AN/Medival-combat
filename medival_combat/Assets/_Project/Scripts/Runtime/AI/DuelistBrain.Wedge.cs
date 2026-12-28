using MedievalCombat.Combat;
using UnityEngine;

namespace MedievalCombat.AI
{
    /// <summary>
    /// The rider in a <see cref="Wedge"/>. He keeps his place in it on the move, levels his lance before they meet
    /// the enemy, rides on to where they gather when they are through, and in between fights as any rider does.
    /// </summary>
    public sealed partial class DuelistBrain
    {
        /// <summary>He steers for a point so far before his place (m), further the faster they go (s).</summary>
        private const float SteersAhead = 7f, SteersAheadFor = 0.9f;
        /// <summary>For every metre he is behind his place he rides so much faster (1/s).</summary>
        private const float CatchesUp = 0.7f;
        /// <summary>He looks for somebody to level his lance at no further than this (m), and so far to the side (degrees).</summary>
        private const float LanceSight = 26f, LanceAside = 30f;
        /// <summary>Behind him who leads he takes one who is this near for his own affair (m).</summary>
        private const float OwnAffair = 9f;

        /// <summary>Slower than this he who leads as good as stands (m/s).</summary>
        private const float Stands = 1.2f;
        /// <summary>On his way to where they gather he does not get past one who is this near while he is slow (m).</summary>
        private const float HeldUpWithin = 5f;

        /// <summary>He rides in a wedge just now.</summary>
        public bool InWedge => Squad?.Wedge != null && Squad.Wedge.PlaceOf(this) >= 0;

        /// <returns>True while he rides with the others; false: everybody for himself.</returns>
        private bool RidesInWedge(float dt)
        {
            Wedge wedge = Squad.Wedge;
            int place = wedge.PlaceOf(this);
            if (place < 0)
            {
                return false;
            }

            if (wedge.Now == Wedge.Phase.Through)
            {
                return RidesOnThrough(wedge, dt);
            }

            Vector3 off = Flat(wedge.At(place) - Mine.transform.position);
            Astray = off.magnitude;
            _behindSomething = false;
            if (wedge.Now == Wedge.Phase.Rally)
            {
                if (Mine.Motor.Speed < ChargeSpeed && IsHeldUp())
                {
                    return false; // he fights his way out first
                }

                Engage(null);
                _self.LowerLance();
                WaitInPlace(off, wedge.Facing, 4f, dt);
                return true;
            }

            TakeWhoIsAhead(wedge.Facing);

            if (wedge.Now == Wedge.Phase.Led && opponent != null && Distance < OwnAffair)
            {
                return false;
            }

            if (wedge.Now == Wedge.Phase.Led && wedge.Speed < Stands && opponent == null)
            {
                WaitInPlace(Astray > 1.8f ? Flat(wedge.WayTo(place, Mine.transform.position) - Mine.transform.position) : off, wedge.Facing, 1.8f, dt);
                return true;
            }

            float along = Vector3.Dot(off, wedge.Facing);
            Vector3 way = off - wedge.Facing * Mathf.Min(0f, along) + wedge.Facing * (SteersAhead + wedge.Speed * SteersAheadFor); // the place comes up to him if he is before it
            float speed = Mathf.Max(0f, wedge.Speed + along * CatchesUp);
            RideAt(way, speed);
            if (opponent != null && !opponent.IsDead)
            {
                _fighting = true;
                WatchOpponent(dt);
                Face(_self.Beat.DeltaTime);
                StrikeOnTheMove();
            }
            else
            {
                LowerBlock();
                LookAhead(dt);
            }

            return true;
        }

        /// <summary>He rides to his place, turns the way the others look, and stops.</summary>
        private void WaitInPlace(Vector3 off, Vector3 facing, float nearEnough, float dt)
        {
            LowerBlock();
            if (Astray > nearEnough)
            {
                Head(off, Mathf.Clamp(Astray / 4f, 0.35f, 1f), Astray > GallopsBack, Astray + 1f);
            }
            else if (Vector3.Angle(Mine.transform.forward, facing) > 30f)
            {
                Head(facing, 0.35f, false);
            }
            else
            {
                StopRiding();
            }

            LookAhead(dt);
        }

        /// <summary>He does not turn about among them: past his man he takes on whoever comes next before him, and rides on until he is out on the far side.</summary>
        private bool RidesOnThrough(Wedge wedge, float dt)
        {
            TakeWhoIsAhead(wedge.Facing);
            if (opponent != null)
            {
                _nextSearch = Time.time + 0.1f; // or he would look round for somebody nearer
                return false;
            }

            _behindSomething = false;
            LowerBlock();
            _self.LowerLance();
            Head(wedge.Facing, 1f, true);
            LookAhead(dt);
            return true;
        }

        /// <summary>Whoever is before him, until he is past him or the man is down: he does not change his mind about a man he has levelled his lance at.</summary>
        private void TakeWhoIsAhead(Vector3 facing)
        {
            bool stillAhead = opponent != null && !opponent.IsDead && _pass == Pass.Charge && !(opponent.TryGetComponent(out HitReactions fallen) && fallen.IsDown)
                && Vector3.Angle(facing, ToOpponent()) < 2f * LanceAside;
            if (stillAhead || Time.time < _nextSearch)
            {
                return;
            }

            _nextSearch = Time.time + Mathf.Lerp(0.1f, 0.2f, Roll());
            _self.LowerLance();
            Engage(Ahead(facing));
            (_pass, _sideChosen, _lanceDecided) = (Pass.Charge, false, false);
        }

        private void RideAt(Vector3 way, float speed)
        {
            float cruise = Mine.Definition.CruiseSpeed;
            if (speed < 0.4f)
            {
                StopRiding();
            }
            else if (speed <= cruise)
            {
                Head(way, speed / cruise, false);
            }
            else
            {
                Head(way, Mathf.Min(1f, speed / Mine.Definition.TopSpeed), true);
            }
        }

        private void LookAhead(float dt)
        {
            float yaw = Mathf.Clamp(TurnInSaddle(Mine.transform.forward), -turnSpeed * dt, turnSpeed * dt);
            _motor.AddLook(new Vector2(yaw, Mathf.Clamp(_motor.Pitch, -90f * dt, 90f * dt)));
        }

        /// <summary>One of the enemies is at him.</summary>
        private bool IsHeldUp()
        {
            Crowd.Near(Mine.transform.position, HeldUpWithin, Around);
            return Around.Exists(one => !one.IsDead && Sides.AreEnemies(_self, one));
        }

        /// <summary>The one he will meet if everybody rides on like this; null: nobody yet.</summary>
        private MeleeCombatant Ahead(Vector3 facing)
        {
            Vector3 at = Mine.transform.position;
            Crowd.Near(at, LanceSight, Around);
            MeleeCombatant best = null;
            float least = float.PositiveInfinity;
            foreach (MeleeCombatant one in Around)
            {
                Vector3 to = Flat(one.transform.position - at);
                float aside = Vector3.Angle(facing, to);
                float cost = to.magnitude + aside * 0.4f;
                cost += Crowd.BesiegersOf(one) * 4f; // each his own
                if (!one.IsDead && aside < LanceAside && cost < least && !OnAnotherFloor(one) && Sides.AreEnemies(_self, one))
                {
                    least = cost;
                    best = one;
                }
            }

            return best;
        }
    }
}
