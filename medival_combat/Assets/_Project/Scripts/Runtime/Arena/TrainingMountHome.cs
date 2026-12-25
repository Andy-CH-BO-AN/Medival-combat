using MedievalCombat.Mounts;
using UnityEngine;

namespace MedievalCombat.Arena
{
    /// <summary>
    /// A paddock mount: after the rider gets off, it walks itself back to its stall on the rail.
    /// </summary>
    public sealed class TrainingMountHome : MonoBehaviour
    {
        [SerializeField] private Vector3 home;
        [SerializeField] private float yaw;
        [SerializeField] private float slack = 1.15f;

        private Mount _mount;
        private bool _wasRidden;

        public void Configure(Vector3 stall, float stallYaw)
        {
            home = stall;
            yaw = stallYaw;
        }

        private void Awake() => _mount = GetComponent<Mount>();

        private void Update()
        {
            if (_mount == null || _mount.IsDead)
            {
                return;
            }

            if (_mount.Rider != null)
            {
                _wasRidden = true;
                return;
            }

            if (!_wasRidden)
            {
                return;
            }

            Vector3 apart = transform.position - home;
            apart.y = 0f;
            if (apart.magnitude <= slack)
            {
                _wasRidden = false;
                return;
            }

            _mount.Motor.Place(home, yaw);
            _wasRidden = false;
        }
    }
}
