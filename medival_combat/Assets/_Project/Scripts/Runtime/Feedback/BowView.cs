using MedievalCombat.Characters;
using MedievalCombat.Combat;
using Unity.Cinemachine;
using UnityEngine;

namespace MedievalCombat.Feedback
{
    /// <summary>
    /// What drawing a bow does to the player's view: it narrows towards full draw (and the look
    /// slows with it, so aiming is as fine as it looks), and the player walks slowly.
    /// </summary>
    [RequireComponent(typeof(MeleeCombatant))]
    public sealed class BowView : MonoBehaviour
    {
        [Tooltip("The field of view at full draw, as a share of the usual one.")]
        [SerializeField, Range(0.3f, 1f)] private float fullDrawZoom = 0.8f;
        [SerializeField, Min(1f)] private float sharpness = 9f;

        private MeleeCombatant _combatant;
        private FirstPersonMotor _motor;
        private PlayerInputReader _reader;
        private CinemachineCamera _camera;
        private float _usualFov;
        private float _zoom = 1f;

        /// <summary>The field of view now, as a share of the usual one.</summary>
        public float Zoom => _zoom;

        private void Awake()
        {
            _combatant = GetComponent<MeleeCombatant>();
            _motor = GetComponent<FirstPersonMotor>();
            _reader = GetComponent<PlayerInputReader>();
        }

        private void Start()
        {
            foreach (CinemachineCamera candidate in FindObjectsByType<CinemachineCamera>())
            {
                if (_combatant.ViewAnchor != null && candidate.Follow == _combatant.ViewAnchor)
                {
                    _camera = candidate;
                    _usualFov = candidate.Lens.FieldOfView;
                }
            }
        }

        private void OnDisable()
        {
            if (_camera != null)
            {
                _camera.Lens.FieldOfView = _usualFov; // the camera may go on to another body
            }
        }

        private void Update()
        {
            float wanted = Mathf.Lerp(1f, fullDrawZoom, SwingMath.SmoothStep01(_combatant.Draw));
            _zoom = Mathf.Lerp(_zoom, wanted, 1f - Mathf.Exp(-sharpness * Time.deltaTime));
            if (_camera != null)
            {
                _camera.Lens.FieldOfView = _usualFov * _zoom;
            }

            if (_motor != null)
            {
                _motor.SpeedScale = _combatant.MoveScale;
            }

            if (_reader != null)
            {
                _reader.LookScale = _zoom;
            }
        }
    }
}
