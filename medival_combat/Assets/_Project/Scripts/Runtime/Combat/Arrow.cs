using System.Collections.Generic;
using UnityEngine;

namespace MedievalCombat.Combat
{
    /// <summary>
    /// An arrow in flight, then stuck in what it struck. It falls and is slowed by the air; every
    /// frame the way its tip went is swept, so it cannot pass through anything. A shield stops it, a
    /// body is wounded by the same rules as a blade (a bare head hit kills), and scenery holds it. Off
    /// plate it glances and falls to the ground.
    /// The tip is at the origin, pointing along +Z. Runs after the bodies were posed.
    /// </summary>
    [DefaultExecutionOrder(130)]
    public sealed class Arrow : MonoBehaviour
    {
        [SerializeField, Min(0.1f)] private float length = 0.76f;
        [Tooltip("Slowed by drag × speed² (1/m).")]
        [SerializeField, Min(0f)] private float drag = 0.0022f;
        [SerializeField] private float gravity = -9.81f;
        [SerializeField] private LayerMask hitMask = ~0;
        [Tooltip("How deep it goes (m) into a body, into wood and straw, into sand, and into stone or metal.")]
        [SerializeField] private Vector4 depth = new Vector4(0.13f, 0.09f, 0.16f, 0.03f);
        [SerializeField] private TrailRenderer trail;

        private const float MaxStep = 1f / 60f;
        private const float MaxFlight = 12f; // longer than the heaviest bow's furthest shot
        private const int MaxStuck = 40;
        /// <summary>Off plate: how much of its speed it keeps, and how fast it tumbles (degrees per second).</summary>
        private const float GlanceSpeed = 0.07f, TumbleRate = 900f;

        private static readonly RaycastHit[] Hits = new RaycastHit[48];
        private static int s_synced = -1; // the last frame whose bodies the arrows have waited for
        private static readonly List<Arrow> Stuck = new List<Arrow>();
        private static readonly List<Arrow> Flying = new List<Arrow>();
        private static readonly Comparer<RaycastHit> ByDistance =
            Comparer<RaycastHit>.Create((a, b) => a.distance.CompareTo(b.distance));

        private Vector3 _from;
        private Vector3 _swept;
        private float _flight;
        private Health _heldBy;
        private bool _tumbling;
        private Vector3 _tumbleAxis;

        /// <summary>Arrows in the air, for fighters to see them coming.</summary>
        public static IReadOnlyList<Arrow> InFlight => Flying;

        public MeleeCombatant Shooter { get; private set; }
        public WeaponDefinition Weapon { get; private set; }
        public ArrowKind Kind { get; private set; }
        public Vector3 Velocity { get; private set; }
        public bool IsFlying { get; private set; }
        public float Length => length;
        public float Drag => drag;
        /// <summary>What it stuck in; null while it flies.</summary>
        public Collider StuckIn { get; private set; }

        /// <summary>Sends the arrow from where its nock is.</summary>
        public void Launch(MeleeCombatant shooter, WeaponDefinition weapon, Vector3 nock, Vector3 velocity, ArrowKind kind = ArrowKind.Plain)
        {
            Kind = kind;
            if (kind != ArrowKind.Plain && TryGetComponent(out MeshFilter model))
            {
                model.sharedMesh = ArrowRules.Model(model.sharedMesh, kind, length);
            }

            Shooter = shooter;
            Weapon = weapon;
            Velocity = velocity;
            _from = nock;
            _swept = nock; // the first sweep covers the arrow's own length: point blank it still strikes
            transform.SetPositionAndRotation(nock + velocity.normalized * length, Quaternion.LookRotation(velocity));
            IsFlying = true;
            Flying.Add(this);
            if (trail != null)
            {
                trail.Clear();
            }
        }

        /// <summary>
        /// How far an arrow at this speed falls below its line over a distance (m), for aiming.
        /// Ignores the little the air slows it.
        /// </summary>
        public static float Drop(float speed, float distance)
        {
            float t = distance / Mathf.Max(1f, speed);
            return 0.5f * 9.81f * t * t;
        }

        /// <summary>
        /// Straight above or below a place: where an arrow at this speed has to be aimed to come down there, though the air
        /// slows it. Good to some 150 m; further off than it can fly it is aimed at half a right angle.
        /// </summary>
        public static Vector3 AimFor(Vector3 from, Vector3 at, float speed, float drag)
        {
            const int tries = 6; // the steeper it leaves the longer it flies, and falls the more
            float far = Mathf.Max(0.1f, new Vector2(at.x - from.x, at.z - from.z).magnitude), straight = (at.y - from.y) / far, slope = straight;
            for (int i = 0; i < tries; i++)
            {
                float steep = slope * slope, slowed = 2f * drag * far * (1f + 0.3f * steep);
                float falls = 9.81f * far * far * (1f + steep) / (speed * speed) * (0.5f + slowed * (1f / 6f + slowed * (1f / 24f + slowed / 120f)));
                slope = Mathf.Min(straight + falls / far, Mathf.Max(1f, straight));
            }

            return new Vector3(at.x, from.y + slope * far, at.z);
        }

        private void LateUpdate()
        {
            if (_tumbling)
            {
                Tumble(Time.deltaTime);
            }

            if (!IsFlying)
            {
                return;
            }

            float dt = Time.deltaTime;
            if (s_synced != Time.frameCount)
            {
                s_synced = Time.frameCount;
                MeleeCombatant.SyncForArrows(); // strike the bodies where they are drawn this frame; all arrows fly after them
            }

            const float falls = 0.5f; // below the straight line, in the longest frame (m)
            Mannequin.RouseAlong(transform.position, transform.position + Velocity * dt, falls, Shooter);
            while (dt > 1e-6f && IsFlying)
            {
                float step = Mathf.Min(dt, MaxStep);
                dt -= step;
                Fly(step);
            }
        }

        private void Fly(float dt)
        {
            Vector3 pull = Vector3.up * gravity - Velocity * (Velocity.magnitude * drag);
            Vector3 tip = transform.position + Velocity * dt + pull * (0.5f * dt * dt);
            Velocity += pull * dt;
            _flight += dt;
            if (Sweep(_swept, tip))
            {
                return;
            }

            _swept = tip;
            transform.SetPositionAndRotation(tip, Quaternion.LookRotation(Velocity));
            if (_flight > MaxFlight)
            {
                Destroy(gameObject);
            }
        }

        /// <returns>True when something stopped it.</returns>
        private bool Sweep(Vector3 from, Vector3 to)
        {
            Vector3 way = to - from;
            float distance = way.magnitude;
            if (distance < 1e-5f)
            {
                return false;
            }

            MeleeCombatant.SyncBodies();
            Vector3 along = way / distance;
            int count = Physics.RaycastNonAlloc(from, along, Hits, distance, hitMask, QueryTriggerInteraction.Collide);
            System.Array.Sort(Hits, 0, count, ByDistance);
            for (int i = 0; i < count; i++)
            {
                Collider other = Hits[i].collider;
                if (Shooter != null && Shooter.IsOwn(other.transform))
                {
                    continue;
                }

                if (Strike(other, Hits[i].point, along))
                {
                    return true;
                }
            }

            return false;
        }

        private bool Strike(Collider other, Vector3 point, Vector3 along)
        {
            if (other.TryGetComponent(out ShieldFace face))
            {
                return !Sides.AreFriends(Shooter, face.Owner) && face.Owner != null && StoppedBy(face.Owner, other, point, along, onShield: true);
            }

            if (!other.TryGetComponent(out HitZone zone))
            {
                if (!MeleeCombatant.IsEnvironment(other))
                {
                    return false;
                }

                SurfaceKind surface = Surface.Of(other);
                Stick(other, point, along, surface);
                Contact(ContactType.Environment, point, along, null, surface);
                return true;
            }

            Health owner = zone.Owner;
            if (owner == null || Sides.AreFriends(Shooter, owner))
            {
                return false;
            }

            if (owner.IsDead)
            {
                Stick(other, point, along, zone.Surface);
                return true;
            }

            if (owner.TryGetComponent(out MeleeCombatant defender) && defender.ShieldActive
                && StoppedBy(defender, null, point, along, onShield: false))
            {
                return true;
            }

            float speed = Velocity.magnitude;
            HitZone.Verdict verdict = zone.Judge(Weapon, AttackKind.Shot, point, along, arrow: Kind);
            float practice = Shooter != null ? Shooter.Practice.Damage(Weapon, AttackKind.Shot, Shooter.Ride != null) * Shooter.Fare.Damage * Morale.Of(Shooter) : 1f;
            float damage = verdict.Lethal
                ? float.PositiveInfinity
                : Weapon.ArrowDamage * ArrowRules.Damage(Kind) * verdict.Multiplier * Weapon.ArrowSpeedFactor(speed) * practice;
            var hit = new HitInfo(zone.Zone, damage, verdict.Lethal, point, along, speed,
                Shooter != null ? Shooter.gameObject : null, Weapon, AttackKind.Shot, armour: verdict.Armour, strength: practice);
            if (verdict.Armour.TurnsArrows(Kind))
            {
                Glance(point, along, point - other.bounds.center);
            }
            else
            {
                // Held by the bone before the blow: a body that falls takes the arrow with it.
                Stick(other, point, along, zone.Surface);
                _heldBy = owner;
                owner.Revived += OnRevived;
            }

            owner.ApplyHit(hit);
            if (Shooter != null)
            {
                Shooter.ReportHit(hit, zone);
            }

            return true;
        }

        private bool StoppedBy(MeleeCombatant bearer, Collider shield, Vector3 point, Vector3 along, bool onShield)
        {
            MeleeCombatant.DefenseResult result = bearer.ResolveArrow(Weapon, _from, onShield);
            if (result == MeleeCombatant.DefenseResult.None)
            {
                return false;
            }

            if (shield == null && bearer.ShieldActive)
            {
                // Caught by a raised shield the straight line passed beside: it sticks where the shield is nearest.
                ShieldFace face = bearer.ShieldRig != null ? bearer.ShieldRig.GetComponentInChildren<ShieldFace>() : null;
                shield = face != null ? face.GetComponent<Collider>() : null;
                point = shield != null ? shield.ClosestPoint(_from) : point;
            }

            if (bearer.ShieldActive && bearer.ShieldSurface == SurfaceKind.Wood)
            {
                Stick(shield, point, along, SurfaceKind.Wood);
            }
            else
            {
                Glance(point, along, -along); // it broke the shield, or that is iron: nothing to stick in
            }

            Contact(result == MeleeCombatant.DefenseResult.GuardBroken ? ContactType.GuardBroken : ContactType.Blocked,
                point, along, bearer, bearer.ShieldSurface);
            return true;
        }

        private void Contact(ContactType type, Vector3 point, Vector3 along, MeleeCombatant defender, SurfaceKind surface)
        {
            MeleeCombatant.ReportContact(new CombatContact(type, point, along, Shooter, defender, surface, byArrow: true));
        }

        private void Stick(Collider other, Vector3 point, Vector3 along, SurfaceKind surface)
        {
            float deep = surface switch
            {
                SurfaceKind.Flesh => depth.x,
                SurfaceKind.Wood => depth.y,
                SurfaceKind.Straw => depth.y,
                SurfaceKind.Dirt => depth.z,
                _ => depth.w,
            };
            IsFlying = false;
            Flying.Remove(this);
            Rest(other, point + along * deep, along);
        }

        /// <summary>From here on it goes where this goes. The oldest makes room.</summary>
        private void Rest(Collider other, Vector3 tip, Vector3 along)
        {
            StuckIn = other;
            transform.SetPositionAndRotation(tip, Quaternion.LookRotation(along));
            Transform holder = other != null ? other.transform : null;
            while (holder != null && !IsUniform(holder.lossyScale))
            {
                holder = holder.parent; // a stretched part would skew it
            }

            transform.SetParent(holder, true);
            Stuck.Add(this);
            if (Stuck.Count > MaxStuck)
            {
                Destroy(Stuck[0].gameObject);
                Stuck.RemoveAt(0);
            }
        }

        /// <summary>Thrown back off plate, end over end.</summary>
        private void Glance(Vector3 point, Vector3 along, Vector3 outward)
        {
            IsFlying = false;
            Flying.Remove(this);
            _tumbling = true;
            _flight = 0f;
            Vector3 normal = outward.sqrMagnitude > 1e-6f ? outward.normalized : -along;
            Velocity = Vector3.Reflect(along, normal) * (Velocity.magnitude * GlanceSpeed) + Vector3.up * 1.5f;
            _tumbleAxis = Vector3.Cross(Vector3.up, along).normalized;
            transform.position = point - along * 0.02f;
        }

        private void Tumble(float dt)
        {
            Velocity += Vector3.up * (gravity * dt);
            Vector3 step = Velocity * dt;
            _flight += dt;
            int count = Physics.RaycastNonAlloc(transform.position, step.normalized, Hits, step.magnitude + 0.02f, hitMask, QueryTriggerInteraction.Ignore);
            System.Array.Sort(Hits, 0, count, ByDistance);
            for (int i = 0; i < count; i++)
            {
                if (!MeleeCombatant.IsEnvironment(Hits[i].collider))
                {
                    continue;
                }

                if (Hits[i].normal.y < 0.5f)
                {
                    Velocity = Vector3.up * Mathf.Min(0f, Velocity.y); // down along a wall
                    return;
                }

                _tumbling = false;
                Lie(Hits[i]);
                return;
            }

            transform.position += step;
            transform.Rotate(_tumbleAxis, TumbleRate * dt, Space.World);
            if (_flight > MaxFlight)
            {
                Destroy(gameObject);
            }
        }

        /// <summary>Comes to rest flat on the ground.</summary>
        private void Lie(RaycastHit ground)
        {
            Vector3 flat = Vector3.ProjectOnPlane(transform.forward, ground.normal);
            flat = flat.sqrMagnitude > 1e-4f ? flat.normalized : Vector3.ProjectOnPlane(Vector3.forward, ground.normal).normalized;
            Rest(ground.collider, ground.point + ground.normal * 0.01f, flat);
        }

        private static bool IsUniform(Vector3 s) => Mathf.Abs(s.x - s.y) < 0.01f && Mathf.Abs(s.y - s.z) < 0.01f;

        /// <summary>Whoever it wounded stands up whole again: the arrow is gone.</summary>
        private void OnRevived(Health health) => Destroy(gameObject);

        private void OnDestroy()
        {
            Flying.Remove(this);
            Stuck.Remove(this);
            if (_heldBy != null)
            {
                _heldBy.Revived -= OnRevived;
            }
        }
    }
}
