using MedievalCombat.App;
using UnityEngine;

namespace MedievalCombat.Arena
{
    /// <summary>
    /// What stands in a room, with its fires: nobody can make it out from across the town, so it is only there
    /// while the camera is near. What people bump into is not part of it and always stays.
    /// </summary>
    public sealed class SeenFromNear : MonoBehaviour
    {
        /// <summary>It goes away again from this much farther (m), so that it does not flicker at the edge.</summary>
        private const float Beyond = 3f;
        /// <summary>So often it is looked where the camera is (s).</summary>
        private const float Every = 0.25f;

        private GameObject _things;
        private Vector3 _middle;
        private float _near, _next;
        private Camera _camera;

        /// <param name="things">Switched on and off; not this object itself, which has to go on looking.</param>
        /// <param name="middle">In this object's space.</param>
        internal void Watch(GameObject things, Vector3 middle, float near)
        {
            (_things, _middle, _near) = (things, middle, near);
            _next = Time.time + Random.value * Every; // not all rooms in the same frame
        }

        private void Update()
        {
            if (_things == null || Time.time < _next)
            {
                return;
            }

            _next = Time.time + Every;
            if (_camera == null || !_camera.isActiveAndEnabled)
            {
                _camera = Camera.main;
            }

            if (_camera != null)
            {
                Look(_camera.transform.position, _camera.transform.forward);
            }
        }

        /// <summary>Shows or hides it for who looks from here, this way.</summary>
        public void Look(Vector3 eye, Vector3 gaze)
        {
            float reach = _things.activeSelf ? _near + Beyond : _near;
            bool seen = FarSight.Seems(transform.TransformPoint(_middle) - eye, gaze) < reach;
            if (_things.activeSelf != seen)
            {
                _things.SetActive(seen);
            }
        }
    }
}
