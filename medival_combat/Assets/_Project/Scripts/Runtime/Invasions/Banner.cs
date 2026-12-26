using MedievalCombat.Arena;
using MedievalCombat.Combat;
using MedievalCombat.Lobby;
using UnityEngine;

namespace MedievalCombat.Invasions
{
    /// <summary>
    /// A chief's banner: a long spear with a torn cloth on a cross-piece, upright in his left hand; in the saddle its
    /// butt rests before him. It falls when he does, and stays where it fell.
    /// </summary>
    [DefaultExecutionOrder(130)] // after his body has been posed
    public sealed class Banner : MonoBehaviour
    {
        private const float Long = 3f, Bar = 2.42f, Wide = 0.7f, Deep = 0.62f;
        /// <summary>How far above its butt he holds it, on foot and in the saddle (m).</summary>
        private const float HeldAt = 1.05f, HeldRiding = 0.35f;
        private const float FallSeconds = 1.3f, LiesFor = 120f;

        private static readonly RaycastHit[] Hits = new RaycastHit[16];

        private MeleeCombatant _man;
        private HitReactions _reactions;
        private Transform _hand, _cloth;
        private Vector3 _before, _way;
        private float _heldAt = HeldRiding, _flutter, _fellAt = float.PositiveInfinity;
        private float _lying;
        private Quaternion _turn;
        private Vector3 _heldPoint;

        public static Banner Give(MeleeCombatant man, GermanDress dress)
        {
            Transform hand = man.GetComponent<SoldierBody>().Bone(HumanBodyBones.LeftHand);
            if (hand == null)
            {
                return null;
            }

            var banner = new GameObject("Banner").AddComponent<Banner>();
            banner.transform.SetParent(man.transform, false);
            (banner._man, banner._reactions, banner._hand, banner._before) = (man, man.GetComponent<HitReactions>(), hand, man.transform.position);
            banner.Sew(dress);
            man.Health.Died += (_, _) => banner.Drop();
            return banner;
        }

        private void Sew(GermanDress dress)
        {
            PropMaterials stuff = dress.Stuff;
            // The pole is a spear along +Z: stood up.
            Show("Pole", transform, dress.Shape("pole", () => GermanDress.Ash(Long)), stuff.Wood, stuff.Iron).localRotation = Quaternion.LookRotation(Vector3.up, Vector3.back);
            Show("Bar", transform, dress.Shape("bar", Bars), stuff.Wood);
            _cloth = new GameObject("Cloth").transform;
            _cloth.SetParent(transform, false);
            _cloth.localPosition = new Vector3(0f, Bar, 0.035f);
            Show("Cloth", _cloth, dress.Shape("cloth", Cloth), stuff.Cloth);
        }

        private static Transform Show(string name, Transform under, Mesh mesh, params Material[] materials)
        {
            var part = new GameObject(name);
            part.transform.SetParent(under, false);
            part.AddComponent<MeshFilter>().sharedMesh = mesh;
            part.AddComponent<MeshRenderer>().sharedMaterials = materials;
            return part.transform;
        }

        private static Mesh Bars()
        {
            var bar = new MeshBuilder { Vary = new System.Random(5), GrainAlong = true, Tint = new Color(0.52f, 0.41f, 0.32f) };
            bar.Cylinder(new Vector3(-Wide * 0.55f, Bar, 0.02f), Vector3.right, 0.013f, 0.013f, Wide * 1.1f, 7);
            return bar.ToMesh("Banner bar");
        }

        private static Mesh Cloth()
        {
            var random = new System.Random(23);
            const int columns = 14;
            var torn = new float[columns + 1];
            for (int i = 0; i <= columns; i++)
            {
                torn[i] = Deep * (0.9f + 0.2f * (float)random.NextDouble() + 0.06f * Mathf.Sin(i * 1.7f));
            }

            Color madder = new Color(0.30f, 0.12f, 0.10f), pale = new Color(0.58f, 0.50f, 0.36f);
            var cloth = new MeshBuilder { Vary = random, Spread = 0.06f };
            // Two pale stripes are woven into it; below the second it is in rags.
            foreach ((float from, float to, Color dye) in new[] { (0f, 0.06f, madder), (0.06f, 0.1f, pale), (0.1f, 0.38f, madder), (0.38f, 0.42f, pale), (0.42f, 1f, madder) })
            {
                cloth.Tint = dye;
                int rows = Mathf.Max(1, Mathf.CeilToInt((to - from) / 0.1f));
                cloth.Sheet(columns, rows, (c, r) =>
                {
                    float x = (c / (float)columns - 0.5f) * Wide, down = Mathf.Lerp(from, to, r / (float)rows);
                    down = to > 0.9f ? Mathf.Lerp(from, torn[c], r / (float)rows) : down;
                    return new Vector3(x * (1f - 0.08f * down), -down, 0.03f * Mathf.Sin(x * 17f + down * 4f) * Mathf.Clamp01(down * 2f));
                }, Vector3.forward);
            }

            return cloth.ToMesh("Banner cloth");
        }

        private void LateUpdate()
        {
            float dt = Time.deltaTime;
            if (!float.IsPositiveInfinity(_fellAt))
            {
                Fall();
                return;
            }

            if (_man == null || _hand == null || dt <= 0f)
            {
                return;
            }

            Transform root = _man.Ride != null ? _man.Ride.transform : _man.transform;
            Vector3 at = root.position, velocity = (at - _before) / dt;
            _before = at;
            _way = Vector3.Lerp(_way, velocity.sqrMagnitude < 900f ? velocity : Vector3.zero, 1f - Mathf.Exp(-4f * dt));
            _heldAt = Mathf.MoveTowards(_heldAt, _man.Ride != null ? HeldRiding : HeldAt, dt);
            Vector3 forward = Vector3.ProjectOnPlane(root.forward, Vector3.up).normalized;
            float speed = Mathf.Max(0f, Vector3.Dot(_way, forward));
            // It leans a little back against the wind of his ride, and the cloth much more.
            Quaternion turn = Quaternion.LookRotation(forward) * Quaternion.Euler(-Mathf.Min(speed, 10f) * 0.9f, 0f, 3f);
            // Thrown down he still holds it, lying beside him.
            _lying = Mathf.MoveTowards(_lying, _reactions != null && _reactions.IsDown ? 1f : 0f, dt * 2.5f);
            Lay(_hand.position, turn, _lying);
            _flutter += dt * (2f + speed * 1.2f);
            float wind = Mathf.Clamp01(speed / 9f);
            _cloth.localRotation = Quaternion.Euler(wind * 48f + Mathf.Sin(_flutter) * (3f + wind * 7f), 0f, Mathf.Sin(_flutter * 0.7f) * 2f);
        }

        private void Drop()
        {
            if (float.IsPositiveInfinity(_fellAt))
            {
                if (_heldPoint == default)
                {
                    Lay(_hand.position, _man.transform.rotation, 0f); // he had not moved yet
                }

                _fellAt = Time.time;
                transform.SetParent(_man.transform.parent, true);
                Destroy(gameObject, LiesFor);
            }
        }

        /// <summary>Over to his left, turning about where it is held, and no part of it under the ground.</summary>
        private void Fall()
        {
            float t = Mathf.Clamp01((Time.time - _fellAt) / FallSeconds);
            Vector3 held = Vector3.MoveTowards(_heldPoint, new Vector3(_heldPoint.x, Ground(_heldPoint) + 0.04f, _heldPoint.z), 4f * Time.deltaTime);
            Lay(held, _turn, Mathf.Max(_lying, t * t));
            _cloth.localRotation = Quaternion.Slerp(_cloth.localRotation, Quaternion.identity, t);
            enabled = t < 1f || _heldPoint.y > Ground(_heldPoint) + 0.05f;
        }

        /// <param name="lying">0: upright, 1: flat on the ground.</param>
        private void Lay(Vector3 held, Quaternion turn, float lying)
        {
            (_heldPoint, _turn) = (held, turn);
            Quaternion laid = turn * Quaternion.Euler(0f, 0f, 88f * lying);
            Vector3 butt = held - laid * Vector3.up * _heldAt;
            if (lying > 0f)
            {
                butt.y = Mathf.Max(butt.y, Ground(held) + 0.04f);
            }

            transform.SetPositionAndRotation(butt, laid);
        }

        /// <summary>The height of what is solid under this place, whoever or whatever lives standing there not counted.</summary>
        private static float Ground(Vector3 at)
        {
            int count = Physics.RaycastNonAlloc(at + Vector3.up * 0.5f, Vector3.down, Hits, 6f, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore);
            float highest = float.NegativeInfinity;
            for (int i = 0; i < count; i++)
            {
                if (Hits[i].point.y > highest && MeleeCombatant.IsEnvironment(Hits[i].collider))
                {
                    highest = Hits[i].point.y;
                }
            }

            return float.IsNegativeInfinity(highest) ? at.y : highest;
        }
    }
}
