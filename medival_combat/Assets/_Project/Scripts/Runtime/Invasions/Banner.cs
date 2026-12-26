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
        private const float FallSeconds = 1.3f;

        private MeleeCombatant _man;
        private Transform _hand, _cloth;
        private Vector3 _before, _way;
        private float _heldAt = HeldRiding, _flutter, _fellAt = float.PositiveInfinity;
        private Quaternion _stood;

        public static Banner Give(MeleeCombatant man, PropMaterials stuff)
        {
            Transform hand = man.GetComponent<SoldierBody>().Bone(HumanBodyBones.LeftHand);
            if (hand == null)
            {
                return null;
            }

            var banner = new GameObject("Banner").AddComponent<Banner>();
            banner.transform.SetParent(man.transform, false);
            (banner._man, banner._hand, banner._before) = (man, hand, man.transform.position);
            banner.Sew(stuff);
            man.Health.Died += (_, _) => banner.Drop();
            return banner;
        }

        private void Sew(PropMaterials stuff)
        {
            // The pole is a spear along +Z: stood up.
            var pole = new GameObject("Pole");
            pole.transform.SetParent(transform, false);
            pole.transform.localRotation = Quaternion.LookRotation(Vector3.up, Vector3.back);
            pole.AddComponent<MeshFilter>().sharedMesh = GermanDress.Ash(Long);
            pole.AddComponent<MeshRenderer>().sharedMaterials = new[] { stuff.Wood, stuff.Iron };

            var bar = new MeshBuilder { Vary = new System.Random(5), GrainAlong = true, Tint = new Color(0.52f, 0.41f, 0.32f) };
            bar.Cylinder(new Vector3(-Wide * 0.55f, Bar, 0.02f), Vector3.right, 0.013f, 0.013f, Wide * 1.1f, 7);
            Props.Piece(transform, "Bar", bar, stuff.Wood);

            _cloth = new GameObject("Cloth").transform;
            _cloth.SetParent(transform, false);
            _cloth.localPosition = new Vector3(0f, Bar, 0.035f);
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

            Props.Piece(_cloth, "Cloth", cloth, stuff.Cloth);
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
            transform.SetPositionAndRotation(_hand.position - turn * Vector3.up * _heldAt, turn);
            _flutter += dt * (2f + speed * 1.2f);
            float wind = Mathf.Clamp01(speed / 9f);
            _cloth.localRotation = Quaternion.Euler(wind * 48f + Mathf.Sin(_flutter) * (3f + wind * 7f), 0f, Mathf.Sin(_flutter * 0.7f) * 2f);
        }

        private void Drop()
        {
            if (float.IsPositiveInfinity(_fellAt))
            {
                _fellAt = Time.time;
                _stood = transform.rotation;
                transform.SetParent(_man.transform.parent, true);
            }
        }

        /// <summary>Over to his left, its butt down to the ground.</summary>
        private void Fall()
        {
            float t = Mathf.Clamp01((Time.time - _fellAt) / FallSeconds);
            Vector3 butt = transform.position;
            float ground = Physics.Raycast(butt + Vector3.up * 1.5f, Vector3.down, out RaycastHit hit, 6f, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore) && hit.collider.GetComponentInParent<Health>() == null
                ? hit.point.y + 0.04f : butt.y;
            butt.y = Mathf.Lerp(butt.y, ground, t);
            transform.SetPositionAndRotation(butt, _stood * Quaternion.Euler(0f, 0f, 88f * t * t));
            _cloth.localRotation = Quaternion.Slerp(_cloth.localRotation, Quaternion.identity, t);
            enabled = t < 1f;
        }
    }
}
