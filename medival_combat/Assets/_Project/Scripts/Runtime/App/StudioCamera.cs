using System;
using UnityEngine;
using UnityEngine.InputSystem;

namespace MedievalCombat.App
{
    /// <summary>
    /// The animation studio's camera, made for a trackpad: drag to turn round the focus point,
    /// scroll (two fingers) to come closer or back off, WASD or the arrow keys to move the focus
    /// over the floor, and a click without dragging to pick what is under the pointer.
    /// Runs on unscaled time, so it still moves while the studio is paused or slowed down.
    /// </summary>
    public sealed class StudioCamera : MonoBehaviour
    {
        [SerializeField] private float yaw;
        [SerializeField, Range(-10f, 85f)] private float pitch = 16f;
        [SerializeField, Min(0.5f)] private float distance = 14f;
        [SerializeField] private Vector3 focus = new Vector3(0f, 1f, 0f);
        [Tooltip("Degrees turned per pixel dragged.")]
        [SerializeField] private float degreesPerPixel = 0.25f;
        [SerializeField, Min(0.5f)] private float minDistance = 1.5f;
        [SerializeField, Min(1f)] private float maxDistance = 60f;
        [Tooltip("How quickly the camera settles on a new focus or distance (1/s).")]
        [SerializeField, Min(0.1f)] private float settleRate = 8f;

        private Vector3 _focus;
        private float _distance;
        private bool _pressed;
        private bool _dragging;
        private Vector2 _pressedAt;

        /// <summary>A click (press and release without dragging), in screen pixels with y up.</summary>
        public event Action<Vector2> Clicked;

        /// <summary>Screen pixels (y up) where dragging and clicking should be left to the UI.</summary>
        public Func<Vector2, bool> IsOverUi { get; set; }

        public Vector3 Focus => focus;
        public float Distance => distance;

        private void Awake()
        {
            _focus = focus;
            _distance = distance;
            Place();
        }

        /// <summary>Turns to look at this point from this far away (eased).</summary>
        public void LookAt(Vector3 point, float fromDistance)
        {
            focus = point;
            distance = Mathf.Clamp(fromDistance, minDistance, maxDistance);
        }

        /// <summary>Backs off until the whole box fits in view (eased).</summary>
        public void Frame(Bounds bounds)
        {
            Camera view = GetComponent<Camera>();
            float halfFov = (view != null ? view.fieldOfView : 60f) * 0.5f * Mathf.Deg2Rad;
            float aspect = view != null ? Mathf.Max(0.5f, view.aspect) : 16f / 9f;
            float radius = bounds.extents.magnitude;
            float fit = Mathf.Max(radius / Mathf.Sin(halfFov), radius / Mathf.Sin(Mathf.Atan(Mathf.Tan(halfFov) * aspect)));
            LookAt(bounds.center, fit * 0.8f);
        }

        /// <summary>Jumps straight to the current focus and distance, without easing.</summary>
        public void Snap()
        {
            _focus = focus;
            _distance = distance;
            Place();
        }

        private void Update()
        {
            float dt = Time.unscaledDeltaTime;
            Mouse mouse = Mouse.current;
            if (mouse != null)
            {
                Vector2 pointer = mouse.position.ReadValue();
                if (mouse.leftButton.wasPressedThisFrame && (IsOverUi == null || !IsOverUi(pointer)))
                {
                    _pressed = true;
                    _dragging = false;
                    _pressedAt = pointer;
                }

                if (_pressed && mouse.leftButton.isPressed)
                {
                    _dragging |= (pointer - _pressedAt).sqrMagnitude > 25f;
                    if (_dragging)
                    {
                        Vector2 delta = mouse.delta.ReadValue();
                        yaw += delta.x * degreesPerPixel;
                        pitch = Mathf.Clamp(pitch - delta.y * degreesPerPixel, -10f, 85f);
                    }
                }

                if (_pressed && mouse.leftButton.wasReleasedThisFrame)
                {
                    if (!_dragging)
                    {
                        Clicked?.Invoke(pointer);
                    }

                    _pressed = _dragging = false;
                }

                float scroll = mouse.scroll.ReadValue().y;
                if (Mathf.Abs(scroll) > 10f)
                {
                    scroll /= 120f; // some platforms report wheel notches as 120
                }

                if (!Mathf.Approximately(scroll, 0f) && (IsOverUi == null || !IsOverUi(pointer)))
                {
                    distance = Mathf.Clamp(distance * Mathf.Exp(-Mathf.Clamp(scroll, -3f, 3f) * 0.12f), minDistance, maxDistance);
                }
            }

            Keyboard keyboard = Keyboard.current;
            if (keyboard != null)
            {
                Vector2 move = Vector2.zero;
                if (keyboard.wKey.isPressed || keyboard.upArrowKey.isPressed) move.y += 1f;
                if (keyboard.sKey.isPressed || keyboard.downArrowKey.isPressed) move.y -= 1f;
                if (keyboard.dKey.isPressed || keyboard.rightArrowKey.isPressed) move.x += 1f;
                if (keyboard.aKey.isPressed || keyboard.leftArrowKey.isPressed) move.x -= 1f;
                if (move != Vector2.zero)
                {
                    Quaternion heading = Quaternion.Euler(0f, yaw, 0f);
                    focus += heading * new Vector3(move.x, 0f, move.y).normalized * (Mathf.Max(2f, distance) * 0.8f * dt);
                }
            }

            float settle = 1f - Mathf.Exp(-settleRate * dt);
            _focus = Vector3.Lerp(_focus, focus, settle);
            _distance = Mathf.Lerp(_distance, distance, settle);
            Place();
        }

        private void Place()
        {
            Quaternion rotation = Quaternion.Euler(pitch, yaw, 0f);
            transform.SetPositionAndRotation(_focus + rotation * new Vector3(0f, 0f, -_distance), rotation);
        }
    }
}
