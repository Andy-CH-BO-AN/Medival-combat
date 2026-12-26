using MedievalCombat.Combat;
using UnityEngine;

namespace MedievalCombat.Mounts
{
    /// <summary>Sits the rider down once the gait has posed the mount and he has been animated, before he strikes.</summary>
    [DefaultExecutionOrder(90)] // before MeleeCombatant (100)
    [RequireComponent(typeof(Rider), typeof(SoldierBody))]
    public sealed class RiderPose : MonoBehaviour
    {
        private Rider _rider;
        private SoldierBody _body;
        private MeleeCombatant _fighter;

        /// <summary>He looks up this often (s), this far ahead (s), and as much further as his head then comes forward (m).</summary>
        private const float LooksEvery = 0.12f, LooksAhead = 0.45f, HeadForward = 0.7f;
        /// <summary>With so much over his hips (m) he need not bend, and with so little he bends as far as he can (degrees).</summary>
        private const float Free = 1.15f, Low = 0.85f, DeepestBow = 55f;
        private static readonly RaycastHit[] Hits = new RaycastHit[16];
        private float _nextLook, _wantedBow, _bow;
        private float _kept; // so long he has kept his pose (s)

        private void Awake()
        {
            _rider = GetComponent<Rider>();
            _body = GetComponent<SoldierBody>();
            _fighter = GetComponent<MeleeCombatant>();
        }

        private void LateUpdate()
        {
            using FrameCosts.Span cost = FrameCosts.Of(FrameCosts.Part.Mounts);
            Mount mount = _rider.Current;
            if (mount == null || _rider.Seated <= 0f)
            {
                _kept = 0f;
                return;
            }

            if (_body.KeepsPose)
            {
                _kept += Time.deltaTime; // his bones are as he sat last, and go along with him
                return;
            }

            Duck(mount);
            MountDefinition d = mount.Definition;
            _body.Sit(mount.Saddle, mount.QuietSaddle, new Vector3(0f, d.HipHeight, d.HipForward), d.Foot, d.KneesOut, _rider.Twist, _fighter.SaddleTurn, _rider.Seated, _bow);
        }

        /// <summary>Under a low vault he bends down over the neck of his mount.</summary>
        private void Duck(Mount mount)
        {
            if (Time.time >= _nextLook)
            {
                _nextLook = Time.time + LooksEvery * Random.Range(0.8f, 1.2f); // not all of them in one frame
                Vector3 hips = mount.QuietSaddle + Vector3.up * mount.Definition.HipHeight;
                Vector3 ahead = mount.Velocity * LooksAhead + mount.transform.forward * HeadForward;
                float room = Mathf.Min(Above(hips), Mathf.Min(Above(hips + ahead * 0.5f), Above(hips + ahead)));
                _wantedBow = Mathf.InverseLerp(Free, Low, room) * DeepestBow;
            }

            _bow = Mathf.MoveTowards(_bow, _wantedBow, 220f * (Time.deltaTime + _kept));
            _kept = 0f;
        }

        private static float Above(Vector3 hips)
        {
            float room = Free;
            int count = Physics.RaycastNonAlloc(hips, Vector3.up, Hits, Free, MountGround.Solid, QueryTriggerInteraction.Ignore);
            for (int i = 0; i < count; i++)
            {
                if (Hits[i].distance < room && MeleeCombatant.IsEnvironment(Hits[i].collider)) // not his own head
                {
                    room = Hits[i].distance;
                }
            }

            return room;
        }
    }
}
