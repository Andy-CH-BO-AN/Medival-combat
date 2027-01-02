using System.Collections.Generic;
using MedievalCombat.Arena;
using MedievalCombat.Combat;
using MedievalCombat.Feedback;
using MedievalCombat.Lobby;
using MedievalCombat.Mounts;
using MedievalCombat.Sieges;
using UnityEngine;
using UnityEngine.AI;

namespace MedievalCombat.Jobs
{
    /// <summary>
    /// A two-wheeled cart with a horse before it and crates on it. It is drawn along a <see cref="CartWay"/>: its
    /// horse goes on the way, and the axle follows behind. Its origin is the ground under the axle, +Z ahead.
    /// </summary>
    public sealed class Wagon : MonoBehaviour
    {
        /// <summary>From the axle to the middle of the horse (m).</summary>
        public const float Shafts = 3.5f;
        /// <summary>From the nose of the horse to the tail of the cart (m).</summary>
        public const float Long = 6.4f;
        /// <summary>Half its breadth over the wheels (m).</summary>
        public const float HalfWide = 1.05f;
        public const int Crates = 6;

        private const float Wheel = 0.6f, Floor = 0.84f;
        /// <summary>Over a step it climbs no faster than this (m/s), or it would jump.</summary>
        private const float Climbs = 1.6f;
        private static readonly Color Oak = new Color(1.10f, 0.98f, 0.86f), Pale = new Color(1.15f, 1.02f, 0.84f);
        private static readonly RaycastHit[] Hits = new RaycastHit[16];

        /// <summary>A wheel is so far from the middle (m). The cart leans no more than this (degrees), and comes to it so fast (degrees/s).</summary>
        private const float WheelsApart = 0.92f, LeansAtMost = 25f, LeansBy = 30f;

        private readonly List<GameObject> _crates = new List<GameObject>();
        private readonly List<Transform> _wheels = new List<Transform>();
        private PropMaterials _materials;
        private Transform _horse;
        private Animator _animator;
        private MountDefinition _gait;
        private float _axleAt, _horseAt, _leans, _creaksAt;
        private bool _stood;

        /// <summary>How many crates are on it.</summary>
        public int Cargo { get; private set; } = Crates;
        public Transform Horse => _horse;

        public static Wagon Make(string name, Transform parent, PropMaterials materials, Mount horse)
        {
            var wagon = new GameObject(name).AddComponent<Wagon>();
            wagon.transform.SetParent(parent, false);
            wagon._materials = materials;
            wagon.Build(horse);
            return wagon;
        }

        // ------------------------------------------------------------------ what it is made of

        private static MeshBuilder Stuff(int seed, Color tint) => new MeshBuilder { Vary = new System.Random(seed), Spread = 0.08f, Tint = tint };

        private void Build(Mount horse)
        {
            MeshBuilder wood = Stuff(3, Oak), iron = Stuff(4, Color.white);
            for (int i = 0; i < 6; i++)
            {
                wood.Box(new Vector3(-0.625f + i * 0.25f, Floor, 0f), new Vector3(0.24f, 0.05f, 2.5f));
            }

            foreach (float s in new[] { -1f, 1f })
            {
                wood.Box(new Vector3(s * 0.74f, 1.16f, 0f), new Vector3(0.05f, 0.14f, 2.5f));
                wood.Box(new Vector3(s * 0.74f, 1.42f, 0f), new Vector3(0.05f, 0.14f, 2.5f));
                for (int i = 0; i < 4; i++)
                {
                    wood.Box(new Vector3(s * 0.79f, 1.17f, -1.15f + i * 0.766f), new Vector3(0.06f, 0.7f, 0.07f));
                }

                // The shafts go along both sides of the horse.
                Vector3 from = new Vector3(s * 0.5f, 0.78f, 0.9f), to = new Vector3(s * 0.42f, 1.08f, Shafts + 0.75f);
                wood.Box((from + to) * 0.5f, new Vector3(0.08f, 0.08f, (to - from).magnitude), Quaternion.LookRotation(to - from));
                _wheels.Add(MakeWheel(s));
            }

            wood.Box(new Vector3(0f, 1.15f, 1.24f), new Vector3(1.5f, 0.6f, 0.05f));
            wood.Box(new Vector3(0f, 1.0f, -1.24f), new Vector3(1.5f, 0.28f, 0.05f)); // low at the back: they load it there
            wood.Box(new Vector3(0f, 0.74f, 0f), new Vector3(0.14f, 0.14f, 2.3f));
            iron.Box(new Vector3(0f, Wheel, 0f), new Vector3(1.9f, 0.08f, 0.08f));
            // The yoke over its back, and the strap about its breast.
            iron.Box(new Vector3(0f, 1.1f, Shafts + 0.72f), new Vector3(0.86f, 0.05f, 0.05f));
            Props.Piece(transform, "Cart", wood, _materials.Planks);
            Props.Piece(transform, "Fittings", iron, _materials.Iron);
            for (int i = 0; i < Crates; i++)
            {
                GameObject crate = MakeCrate(transform, _materials, i);
                crate.transform.localPosition = new Vector3(i % 2 == 0 ? -0.35f : 0.35f, Floor + 0.03f, -0.8f + i / 2 * 0.76f);
                crate.transform.localRotation = Quaternion.Euler(0f, i * 37 % 9 - 4, 0f);
                _crates.Add(crate);
            }

            var body = gameObject.AddComponent<Rigidbody>();
            body.isKinematic = true;
            Props.Solid(gameObject, new Vector3(0f, 0.95f, 0f), new Vector3(HalfWide * 2f - 0.1f, 1.3f, 2.55f), SurfaceKind.Wood);
            // While it stands in a fight they go round it; on the move it is not worth working the ground out again.
            var obstacle = gameObject.AddComponent<NavMeshObstacle>();
            obstacle.shape = NavMeshObstacleShape.Box;
            obstacle.center = new Vector3(0f, 0.9f, Shafts * 0.5f);
            obstacle.size = new Vector3(HalfWide * 2f, 2f, Long - 0.2f);
            obstacle.carving = true;
            obstacle.carveOnlyStationary = true;
            obstacle.carvingTimeToStationary = 0.7f;
            obstacle.carvingMoveThreshold = 0.3f;

            _horse = new GameObject("Horse").transform;
            _horse.SetParent(transform, false);
            _horse.localPosition = Vector3.forward * Shafts;
            if (horse != null)
            {
                Armoury.Figure(horse, _horse);
                _animator = _horse.GetComponentInChildren<Animator>();
                _gait = horse.GetComponent<MountMotor>().Definition;
            }
        }

        private Transform MakeWheel(float side)
        {
            MeshBuilder wood = Stuff(5, Oak * 0.9f), iron = Stuff(6, Color.white);
            const int rim = 14;
            for (int i = 0; i < rim; i++)
            {
                float a = i * Mathf.PI * 2f / rim, b = (i + 1) * Mathf.PI * 2f / rim;
                Vector3 p = new Vector3(0f, Mathf.Sin(a), Mathf.Cos(a)) * Wheel, q = new Vector3(0f, Mathf.Sin(b), Mathf.Cos(b)) * Wheel;
                Quaternion lie = Quaternion.LookRotation(q - p, (p + q).normalized);
                wood.Box((p + q) * 0.47f, new Vector3(0.09f, 0.1f, Vector3.Distance(p, q)), lie);
                iron.Box((p + q) * 0.5f, new Vector3(0.08f, 0.025f, Vector3.Distance(p, q) * 1.03f), lie);
                if (i % 2 == 0)
                {
                    wood.Box(p * 0.5f, new Vector3(0.05f, 0.06f, Wheel * 0.9f), Quaternion.LookRotation(p));
                }
            }

            wood.Cylinder(Vector3.left * 0.13f, Vector3.right, 0.11f, 0.11f, 0.26f, 8);
            Transform wheel = new GameObject("Wheel").transform;
            wheel.SetParent(transform, false);
            wheel.localPosition = new Vector3(side * WheelsApart, Wheel, 0f);
            Props.Piece(wheel, "Spokes", wood, _materials.Planks);
            Props.Piece(wheel, "Tyre", iron, _materials.Iron);
            return wheel;
        }

        /// <summary>A crate of goods that stands on its origin; one man can just carry it.</summary>
        public static GameObject MakeCrate(Transform parent, PropMaterials materials, int seed)
        {
            MeshBuilder wood = Stuff(20 + seed, Pale * (0.86f + seed % 3 * 0.07f));
            const float wide = 0.58f, tall = 0.44f, deep = 0.62f;
            wood.Box(new Vector3(0f, tall * 0.5f, 0f), new Vector3(wide - 0.04f, tall - 0.04f, deep - 0.04f));
            wood.Tint = Oak * 0.85f;
            foreach (float y in new[] { 0.035f, tall - 0.035f })
            {
                foreach (float s in new[] { -1f, 1f })
                {
                    wood.Box(new Vector3(s * (wide * 0.5f - 0.02f), y, 0f), new Vector3(0.05f, 0.07f, deep));
                    wood.Box(new Vector3(0f, y, s * (deep * 0.5f - 0.02f)), new Vector3(wide, 0.07f, 0.05f));
                }
            }

            foreach (float x in new[] { -1f, 1f })
            {
                foreach (float z in new[] { -1f, 1f })
                {
                    wood.Box(new Vector3(x * (wide * 0.5f - 0.02f), tall * 0.5f, z * (deep * 0.5f - 0.02f)), new Vector3(0.055f, tall, 0.055f));
                }
            }

            return Props.Piece(parent, "Crate", wood, materials.Planks);
        }

        // ------------------------------------------------------------------ on the way

        /// <summary>Puts it where its horse is so many metres along the way, and turns its wheels by what it has gone since (m).</summary>
        public void Follow(CartWay way, float far, float gone, float speed, float dt)
        {
            Vector3 horse = way.At(far), nose = way.At(far + 0.7f), axle = way.At(far - Shafts);
            float climbs = _stood ? Climbs * Mathf.Max(1f, speed * 0.5f) * dt : float.PositiveInfinity;
            bool first = !_stood;
            _stood = true;
            horse.y = _horseAt = Mathf.MoveTowards(_horseAt, GroundAt(horse), climbs);
            // Each wheel stands on its own ground: across a slope the whole cart leans.
            Vector3 aside = CartWay.Right(Vector3.ProjectOnPlane(horse - axle, Vector3.up)) * WheelsApart;
            float middle = GroundAt(axle), right = UnderWheel(axle + aside, middle), left = UnderWheel(axle - aside, middle);
            axle.y = _axleAt = Mathf.MoveTowards(_axleAt, (right + left) * 0.5f, climbs);
            float leans = Mathf.Clamp(Mathf.Atan2(right - left, WheelsApart * 2f) * Mathf.Rad2Deg, -LeansAtMost, LeansAtMost);
            _leans = first ? leans : Mathf.MoveTowards(_leans, leans, LeansBy * Mathf.Max(1f, speed * 0.5f) * dt);
            nose.y = horse.y + (horse.y - axle.y) * (0.7f / Shafts);
            transform.SetPositionAndRotation(axle, Quaternion.LookRotation(horse - axle, Vector3.up) * Quaternion.Euler(0f, 0f, _leans));
            _horse.SetPositionAndRotation(horse, Quaternion.LookRotation(nose - horse, Vector3.up));
            foreach (Transform wheel in _wheels)
            {
                wheel.Rotate(gone / Wheel * Mathf.Rad2Deg, 0f, 0f, Space.Self);
            }

            if (_animator != null)
            {
                _animator.SetFloat(MountBody.SpeedId, speed);
                _animator.SetFloat(MountBody.RateId, _gait.ClipRate(speed));
            }

            if (speed > 0.5f && Time.time >= _creaksAt)
            {
                _creaksAt = Time.time + Random.Range(1.6f, 3f);
                SiegeSounds.Play(SoundId.CartCreak, axle + Vector3.up * 0.6f, 0.55f, Random.Range(1f, 1.2f));
            }
        }

        /// <summary>The ground under a wheel; not the top of a wall it goes along, nor the ditch beside a bridge.</summary>
        private static float UnderWheel(Vector3 at, float middle)
        {
            float y = GroundAt(at);
            return Mathf.Abs(y - middle) > 0.6f ? middle : y;
        }

        /// <summary>The ground there, or a bridge laid over it; no man, mount or cart.</summary>
        private static float GroundAt(Vector3 at)
        {
            const float above = 2.5f;
            int count = Physics.RaycastNonAlloc(at + Vector3.up * above, Vector3.down, Hits, 9f, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore);
            float nearest = float.PositiveInfinity, y = at.y;
            for (int i = 0; i < count; i++)
            {
                if (Hits[i].distance < nearest && Hits[i].rigidbody == null && MeleeCombatant.IsEnvironment(Hits[i].collider))
                {
                    (nearest, y) = (Hits[i].distance, Hits[i].point.y);
                }
            }

            return y;
        }

        /// <summary>How far this is from its boards (m), level.</summary>
        public float FarFrom(Vector3 at)
        {
            Vector3 own = transform.InverseTransformPoint(at);
            return new Vector2(Mathf.Max(0f, Mathf.Abs(own.x) - HalfWide), Mathf.Max(0f, Mathf.Abs(own.z) - 1.3f)).magnitude;
        }

        /// <summary>A place on the ground beside it: so far to the right of its middle, and ahead of its axle (m).</summary>
        public Vector3 Beside(float right, float ahead) => transform.TransformPoint(new Vector3(right, 0f, ahead));

        /// <summary>Behind its tail, where they get at the crates.</summary>
        public Vector3 Tail => Beside(0f, -2.1f);

        // ------------------------------------------------------------------ what it carries

        /// <summary>One crate less. False: there is none.</summary>
        public bool Take()
        {
            if (Cargo == 0)
            {
                return false;
            }

            _crates[Crates - Cargo].SetActive(false); // those at the back first
            Cargo--;
            return true;
        }

        /// <summary>One is put back.</summary>
        public void GiveBack()
        {
            if (Cargo < Crates)
            {
                Cargo++;
                _crates[Crates - Cargo].SetActive(true);
            }
        }
    }
}
