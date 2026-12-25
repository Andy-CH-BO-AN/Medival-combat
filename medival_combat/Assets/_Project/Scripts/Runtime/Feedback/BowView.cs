using MedievalCombat.App;
using MedievalCombat.Characters;
using MedievalCombat.Combat;
using Unity.Cinemachine;
using UnityEngine;

namespace MedievalCombat.Feedback
{
    /// <summary>
    /// What drawing a bow does to the player's view: it narrows towards full draw (and the look
    /// slows with it, so aiming is as fine as it looks), what is far comes out of the blur, and the
    /// player walks slowly. While he looks far along his arrow (<see cref="PlayerCombatInput.LooksFar"/>)
    /// the view closes in much further, and what is in it is drawn as finely as from near by
    /// (<see cref="FarSight"/>). However that ends, the view and the picture go back to what they were.
    /// </summary>
    [RequireComponent(typeof(MeleeCombatant))]
    public sealed class BowView : MonoBehaviour
    {
        [Tooltip("The field of view at full draw, as a share of the usual one.")]
        [SerializeField, Range(0.3f, 1f)] private float fullDrawZoom = 0.8f;
        [SerializeField, Min(1f)] private float sharpness = 9f;

        /// <summary>The view closes in, and opens again, in this long (s).</summary>
        private const float ClosesIn = 0.22f;

        private MeleeCombatant _combatant;
        private FirstPersonMotor _motor;
        private PlayerInputReader _reader;
        private PlayerCombatInput _input;
        private CinemachineCamera _camera;
        private float _usualFov = 70f;
        private float _drawn = 1f; // the share of the field of view that drawing leaves
        private float _far; // how far the view has closed in beyond that (0 to 1)
        private float _zoom = 1f;

        /// <summary>The field of view now, as a share of the usual one.</summary>
        public float Zoom => _zoom;

        private void Awake()
        {
            _combatant = GetComponent<MeleeCombatant>();
            _motor = GetComponent<FirstPersonMotor>();
            _reader = GetComponent<PlayerInputReader>();
            _input = GetComponent<PlayerCombatInput>();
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

        private void OnDisable() => PutBack();

        /// <summary>The usual view and the usual picture, at once.</summary>
        private void PutBack()
        {
            if (_far > 0f)
            {
                FarSight.Close();
            }

            if (_far > 0f || _drawn < 1f)
            {
                EffectSettings.LookFar(0f);
            }

            (_drawn, _zoom, _far) = (1f, 1f, 0f);
            if (_camera != null)
            {
                _camera.Lens.FieldOfView = _usualFov; // the camera may go on to another body
            }

            if (_reader != null)
            {
                _reader.LookScale = 1f;
            }
        }

        private void Update()
        {
            if (GamePause.IsPaused)
            {
                PutBack(); // the bow is let down, and in the menu every switch has to show what it does
                return;
            }

            float wanted = Mathf.Lerp(1f, fullDrawZoom, SwingMath.SmoothStep01(_combatant.Draw));
            _drawn = Mathf.Lerp(_drawn, wanted, 1f - Mathf.Exp(-sharpness * Time.deltaTime));
            float closed = LookFar(_input != null && _input.LooksFar && !_combatant.IsDead);

            // Half of the way in, everything looks half as much nearer as at its end.
            _zoom = closed > 0f ? ShareFor(Mathf.Lerp(TimesFor(_drawn), FarSight.Magnifies, closed)) : _drawn;
            EffectSettings.LookFar(Mathf.Max(closed, Mathf.InverseLerp(1f, fullDrawZoom, _drawn)));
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
                _reader.LookScale = Mathf.Lerp(_drawn, 1f / FarSight.Magnifies, closed);
            }
        }

        /// <summary>Closes the view in or opens it again, a little more each frame.</summary>
        /// <returns>How far it has closed in (0 to 1).</returns>
        private float LookFar(bool looks)
        {
            if (!looks && _far <= 0f)
            {
                FarSight.Count(Time.unscaledDeltaTime);
                return 0f;
            }

            _far = Mathf.MoveTowards(_far, looks ? 1f : 0f, Time.deltaTime / ClosesIn);
            if (!looks && _far <= 0f)
            {
                FarSight.Close();
                return 0f;
            }

            if (looks)
            {
                FarSight.Open(_usualFov, (float)Screen.width / Mathf.Max(1, Screen.height));
            }

            FarSight.DrawFull(_far > 0.5f);
            return SwingMath.SmoothStep01(_far);
        }

        /// <summary>How many times nearer everything looks through this share of the usual field of view, and the other way round.</summary>
        private float TimesFor(float share) => HalfHeight(1f) / HalfHeight(share);

        private float ShareFor(float times) => Mathf.Atan(HalfHeight(1f) / times) * Mathf.Rad2Deg * 2f / _usualFov;

        private float HalfHeight(float share) => Mathf.Tan(_usualFov * share * 0.5f * Mathf.Deg2Rad);
    }
}
