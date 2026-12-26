using System.Collections.Generic;
using MedievalCombat.Combat;
using UnityEngine;

namespace MedievalCombat.Mounts
{
    /// <summary>What the mount itself does to whoever is in front of it: ridden into at a trot or faster, he goes down.</summary>
    public sealed partial class Mount
    {
        /// <summary>The same person is not run down again sooner than this.</summary>
        private const float TrampleAgainAfter = 1.5f;
        /// <summary>How far past its nose and flanks it catches someone (m).</summary>
        private const float TrampleAhead = 0.35f, TrampleBeside = 0.2f;

        /// <summary>Further than anybody and the mount come together between two looks at where they are (m).</summary>
        private const float Moment = 1.5f;

        private static readonly Collider[] Ahead = new Collider[96];
        private static readonly List<MeleeCombatant> Fighters = new List<MeleeCombatant>();

        /// <summary>
        /// Everybody who can be ridden down here is a <see cref="MeleeCombatant"/>, no straw man among them: with
        /// hundreds of riders most have only each other about them, and need not look at every limb of it.
        /// </summary>
        public static bool MeetsOnlyFighters { get; set; }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetOnDomainLoad() => MeetsOnlyFighters = false;

        private readonly Dictionary<Health, float> _trampled = new Dictionary<Health, float>();
        private readonly List<Health> _passed = new List<Health>();
        private CapsuleCollider[] _neck = new CapsuleCollider[0];
        private CharacterController _controller;

        private void FindNeck()
        {
            _controller = GetComponent<CharacterController>();
            var found = new List<CapsuleCollider>();
            foreach (HitZone zone in GetComponentsInChildren<HitZone>())
            {
                if (zone.name is ("Zone_Neck" or "Zone_Head") && zone.TryGetComponent(out CapsuleCollider capsule))
                {
                    found.Add(capsule);
                }
            }

            _neck = found.ToArray();
        }

        /// <summary>A weapon held from here to there would pass through its neck or head.</summary>
        public bool IsNeckNear(Vector3 from, Vector3 to)
        {
            foreach (CapsuleCollider c in _neck)
            {
                Transform t = c.transform;
                Vector3 half = t.up * Mathf.Max(0f, c.height * 0.5f - c.radius);
                Vector3 middle = t.TransformPoint(c.center);
                float near = c.radius * 0.85f;
                if (SwingMath.SegmentSegmentClosest(from, to, middle - half, middle + half, out _, out _) < near * near)
                {
                    return true;
                }
            }

            return false;
        }

        private void Update()
        {
            using FrameCosts.Span cost = FrameCosts.Of(FrameCosts.Part.Mounts);
            LetPassed();
            if (!IsDead && Motor.Speed >= Definition.TrampleFrom && (!MeetsOnlyFighters || IsAnybodyOnFootNear()))
            {
                Trample();
            }
        }

        private bool IsAnybodyOnFootNear()
        {
            AI.Crowd.Near(transform.position, Definition.Length * 0.5f + TrampleAhead + Moment * 2f, Fighters);
            foreach (MeleeCombatant one in Fighters)
            {
                if (one.Ride == null)
                {
                    return true;
                }
            }

            return false;
        }

        private void Trample()
        {
            // Bringing every body's colliders up to date is dear with hundreds of them: only when, going by
            // where they were a moment ago, somebody is about to be ridden into.
            int count = LookAhead(Moment);
            bool any = count == Ahead.Length; // more than can be told: look properly
            for (int i = 0; i < count && !any; i++)
            {
                any = CanBeRunDown(Ahead[i], out _, out _);
            }

            if (!any)
            {
                return;
            }

            MeleeCombatant.SyncBodies();
            count = LookAhead(0f);
            for (int i = 0; i < count; i++)
            {
                if (!CanBeRunDown(Ahead[i], out Health who, out HitZone zone))
                {
                    continue;
                }

                if (Rider != null && Sides.AreFriends(Rider.GetComponent<MeleeCombatant>(), who))
                {
                    MakeWay(who);
                    continue;
                }

                if (!AI.Testudo.Withstands(who.transform, this))
                {
                    RunDown(who, zone);
                }
            }
        }

        /// <summary>Everything in its way, and <paramref name="further"/> (m) to every side of that.</summary>
        private int LookAhead(float further)
        {
            float half = Definition.Length * 0.5f;
            Vector3 size = new Vector3(Definition.Width * 0.5f + TrampleBeside, Definition.Height * 0.5f, (half + TrampleAhead) * 0.5f);
            Vector3 middle = transform.position + transform.forward * size.z + Vector3.up * (size.y + 0.1f);
            return Physics.OverlapBoxNonAlloc(middle, size + Vector3.one * further, Ahead, transform.rotation, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Collide);
        }

        /// <summary>Somebody alive and on foot, not its own rider, whom it has not just run down.</summary>
        private bool CanBeRunDown(Collider met, out Health who, out HitZone zone)
        {
            who = null;
            if (!met.TryGetComponent(out zone))
            {
                return false;
            }

            who = zone.Owner;
            return who != null && !who.IsDead && who != Health && (Rider == null || who.gameObject != Rider.gameObject)
                && !who.TryGetComponent(out Mount _) && !(_trampled.TryGetValue(who, out float at) && Time.time < at + TrampleAgainAfter)
                && !(who.TryGetComponent(out MeleeCombatant fighter) && fighter.Ride != null);
        }

        /// <summary>One of the rider's own: he jumps aside, and the mount goes by without touching him.</summary>
        private void MakeWay(Health who)
        {
            _trampled[who] = Time.time;
            _passed.Add(who);
            LetThrough(who, true);
            if (who.TryGetComponent(out Characters.FirstPersonMotor motor))
            {
                float side = Mathf.Sign(Vector3.Dot(who.transform.position - transform.position, transform.right));
                motor.AddKnockback(transform.right * (side * 4f), 4f);
            }
        }

        private void RunDown(Health who, HitZone zone)
        {
            _trampled[who] = Time.time;
            who.TryGetComponent(out HitReactions reactions);
            if (reactions != null && reactions.IsDown)
            {
                return; // already on the ground: it steps over him
            }

            // Thrown on ahead, and to the side he stood on.
            float side = Mathf.Sign(Vector3.Dot(who.transform.position - transform.position, transform.right));
            Vector3 way = (transform.forward + transform.right * (side * 0.6f)).normalized;
            Vector3 point = who.transform.position + Vector3.up * 1.1f;
            var hit = new HitInfo(BodyZone.Torso, Definition.TrampleDamage(Motor.Speed), false, point, way, Motor.Speed,
                Rider != null ? Rider.gameObject : gameObject, null, AttackKind.Trample);
            LetThrough(who, true);
            _passed.Add(who);
            who.ApplyHit(hit);
            if (reactions != null && !who.IsDead && !reactions.IsDown)
            {
                reactions.React(HitReactionTier.Knockdown, hit);
            }

            if (Rider != null)
            {
                Rider.GetComponent<MeleeCombatant>().ReportHit(hit, zone);
            }

            Motor.Check(Definition.TrampleSlowdown);
        }

        /// <summary>Whoever was run down no longer bars the way, until it has gone past him.</summary>
        private void LetPassed()
        {
            for (int i = _passed.Count - 1; i >= 0; i--)
            {
                Health who = _passed[i];
                bool gone = who == null;
                if (!gone && (Time.time < _trampled[who] + TrampleAgainAfter
                              || (who.transform.position - transform.position).magnitude < Definition.Length * 0.5f + 0.7f))
                {
                    continue;
                }

                if (!gone)
                {
                    LetThrough(who, false);
                }

                _passed.RemoveAt(i);
            }
        }

        private void LetThrough(Health who, bool pass)
        {
            foreach (Collider theirs in who.GetComponentsInChildren<Collider>(true))
            {
                if (theirs.isTrigger)
                {
                    continue;
                }

                Physics.IgnoreCollision(_controller, theirs, pass);
                if (bulk != null)
                {
                    Physics.IgnoreCollision(bulk, theirs, pass);
                }
            }
        }
    }
}
