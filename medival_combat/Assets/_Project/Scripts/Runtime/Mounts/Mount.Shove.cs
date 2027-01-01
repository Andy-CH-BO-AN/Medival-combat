using System.Collections.Generic;
using MedievalCombat.AI;
using MedievalCombat.Characters;
using MedievalCombat.Combat;
using UnityEngine;

namespace MedievalCombat.Mounts
{
    /// <summary>
    /// Too slow to run anybody down it is still far heavier than a man: in a press, where its rider has to get through,
    /// it leans on whoever stands before it on foot, until he gives way and it is past him. One after the other, sooner
    /// the heavier it is and the more horses push behind it.
    /// </summary>
    public sealed partial class Mount
    {
        /// <summary>It leans on him so long until he gives way (s), for a common horse by itself.</summary>
        private const float GivesWayAfter = 0.7f;
        /// <summary>That heavy is a common horse (kg); each one behind it adds this much to it, and no more than so many count, so near (m).</summary>
        private const float Common = 500f, EachBehind = 0.6f;
        private const int BehindAtMost = 3;
        private const float Behind = 4.5f;
        /// <summary>It touches whoever is this near to its nose, and those further before it are pressed back with him (m).</summary>
        private const float Touches = 0.6f, PressedBack = 2.2f;
        /// <summary>How fast they are pressed back, and how he is thrown aside in the end (m/s).</summary>
        private const float PressSpeed = 1.3f, ThrownAside = 4.5f;
        /// <summary>A horse without a rider that stood in the way runs on for so long (s).</summary>
        private const float Bolts = 3f;

        private static readonly List<MeleeCombatant> Before = new List<MeleeCombatant>();
        private float _leansFor, _boltsUntil;
        private Vector3 _boltsTo;

        /// <summary>Its rider has to get through here, whoever stands in the way.</summary>
        public bool Shoves { get; set; }
        /// <summary>It leans on somebody on foot this moment.</summary>
        public bool Leans { get; private set; }

        /// <summary>It goes past him, or past that horse, without bumping into him.</summary>
        internal bool IsPassing(Collider met)
        {
            foreach (Health who in _passed)
            {
                if (who != null && met.transform.IsChildOf(who.transform))
                {
                    return true;
                }
            }

            return false;
        }

        private void PushThrough()
        {
            Leans = false;
            if (IsDead || Rider == null)
            {
                Shoves = false;
                Bolt();
                return;
            }

            if (!Shoves || !Motor.WantsOn || Motor.Speed >= Definition.TrampleFrom)
            {
                _leansFor = 0f;
                return;
            }

            MeleeCombatant own = Rider.Fighter;
            if (Motor.HeldBy != null && Motor.HeldBy.GetComponentInParent<Mount>() is { Rider: null, IsDead: false } loose)
            {
                Pass(loose.Health);
                (loose._boltsUntil, loose._boltsTo) = (Time.time + Bolts, transform.forward);
            }

            float half = Definition.Length * 0.5f, beside = Definition.Width * 0.5f + 0.35f;
            int behind = 0;
            MeleeCombatant met = null;
            float nearest = float.PositiveInfinity;
            Crowd.Near(transform.position, half + Mathf.Max(PressedBack, Behind), Before);
            foreach (MeleeCombatant one in Before)
            {
                if (one == own)
                {
                    continue;
                }

                Vector3 to = one.transform.position - transform.position;
                float along = Vector3.Dot(to, transform.forward);
                if (one.Ride != null)
                {
                    behind += along < 0f && Sides.AreFriends(own, one) && Vector3.Angle(one.Ride.transform.forward, transform.forward) < 60f ? 1 : 0;
                    continue;
                }

                if (along < 0f || along > half + PressedBack || Mathf.Abs(Vector3.Dot(to, transform.right)) > beside || Mathf.Abs(to.y) > Definition.Height
                    || _passed.Contains(one.Health))
                {
                    continue;
                }

                Press(one, to);
                if (along < half + Touches && along < nearest)
                {
                    (met, nearest) = (one, along);
                }
            }

            Leans = met != null;
            _leansFor = Leans ? _leansFor + Beat.DeltaTime * Definition.Weight / Common * (1f + EachBehind * Mathf.Min(behind, BehindAtMost)) : 0f;
            if (Leans && (_leansFor > GivesWayAfter || Sides.AreFriends(own, met)))
            {
                _leansFor = 0f;
                GiveWay(met, Sides.AreFriends(own, met));
            }
        }

        /// <summary>Back before it, and a little to the side he stands on.</summary>
        private Vector3 Away(Vector3 to) => (transform.forward + transform.right * (0.5f * Mathf.Sign(Vector3.Dot(to, transform.right)))).normalized;

        private void Press(MeleeCombatant one, Vector3 to)
        {
            if (one.TryGetComponent(out FirstPersonMotor motor) && motor.Shoved < PressSpeed) // else he has been thrown aside already
            {
                motor.AddKnockback(Away(to) * PressSpeed, 4f);
            }
        }

        /// <summary>He stumbles aside, and it goes by him; it hurts nobody.</summary>
        private void GiveWay(MeleeCombatant one, bool friend)
        {
            Vector3 way = Away(one.transform.position - transform.position);
            Pass(one.Health);
            if (!friend && one.TryGetComponent(out DuelistBrain _) && one.TryGetComponent(out HitReactions reactions) && !reactions.IsDown) // the player keeps his hands free
            {
                reactions.React(HitReactionTier.Stagger, new HitInfo(BodyZone.Torso, 0f, false, one.transform.position + Vector3.up * 1.1f, way, Motor.Speed, gameObject, null, AttackKind.Trample));
            }

            if (one.TryGetComponent(out FirstPersonMotor motor))
            {
                motor.AddKnockback(way * ThrownAside, 4f);
            }
        }

        /// <summary>It goes by that horse or that man without bumping into him, until it is past.</summary>
        internal void GoBy(Health who) => Pass(who);

        private void Pass(Health who)
        {
            _trampled[who] = Time.time;
            if (!_passed.Contains(who))
            {
                _passed.Add(who);
                LetThrough(who, true);
            }
        }

        /// <summary>Without a rider, and shouldered out of the way: it runs on ahead of them.</summary>
        private void Bolt()
        {
            if (_boltsUntil <= 0f || IsDead || Rider != null)
            {
                return;
            }

            bool runs = Time.time < _boltsUntil;
            Motor.Steer(runs ? 1f : 0f, runs ? Mathf.Clamp(Vector3.SignedAngle(transform.forward, _boltsTo, Vector3.up) / 25f, -1f, 1f) : 0f, false);
            _boltsUntil = runs ? _boltsUntil : 0f;
        }
    }
}
