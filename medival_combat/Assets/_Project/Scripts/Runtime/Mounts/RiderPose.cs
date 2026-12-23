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

        private void Awake()
        {
            _rider = GetComponent<Rider>();
            _body = GetComponent<SoldierBody>();
            _fighter = GetComponent<MeleeCombatant>();
        }

        private void LateUpdate()
        {
            Mount mount = _rider.Current;
            if (mount == null || _rider.Seated <= 0f)
            {
                return;
            }

            MountDefinition d = mount.Definition;
            _body.Sit(mount.Saddle, mount.QuietSaddle, new Vector3(0f, d.HipHeight, d.HipForward), d.Foot, d.KneesOut, _rider.Twist, _fighter.SaddleTurn, _rider.Seated);
        }
    }
}
