using MedievalCombat.Mounts;
using UnityEngine;

namespace MedievalCombat.Arena
{
    /// <summary>A piece of something broken: it flies, tumbles and comes to lie on the ground, in nobody's way.</summary>
    public sealed class Debris : MonoBehaviour
    {
        private Vector3 _velocity, _spin;

        public static void Throw(Transform piece, Vector3 velocity)
        {
            var debris = piece.TryGetComponent(out Debris there) ? there : piece.gameObject.AddComponent<Debris>();
            debris._velocity = velocity;
            debris._spin = Random.insideUnitSphere * 420f;
            debris.enabled = true;
        }

        private void Update()
        {
            float dt = Time.deltaTime;
            _velocity += Physics.gravity * dt;
            Vector3 at = transform.position + _velocity * dt;
            transform.Rotate(_spin * dt, Space.World);
            if (_velocity.y < 0f && MountGround.Below(at, out Vector3 ground, 0.6f, 12f) && at.y < ground.y + 0.05f)
            {
                at.y = ground.y + 0.03f;
                transform.rotation = Quaternion.Euler(Random.Range(-4f, 4f), transform.eulerAngles.y, 0f);
                enabled = false;
            }

            transform.position = at;
        }
    }
}
