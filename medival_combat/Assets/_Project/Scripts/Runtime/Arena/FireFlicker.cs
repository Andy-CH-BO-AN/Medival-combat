using UnityEngine;

namespace MedievalCombat.Arena
{
    /// <summary>Makes a point light flicker like an open flame (smooth noise on its intensity).</summary>
    [ExecuteAlways]
    [RequireComponent(typeof(Light))]
    public sealed class FireFlicker : MonoBehaviour
    {
        [SerializeField, Range(0f, 1f)] private float amount = 0.25f;
        [SerializeField, Min(0.1f)] private float speed = 7f;

        private Light _light;
        private float _baseIntensity;
        private bool _hasBase;
        private float _intensityScale = 1f;
        private float _seed;

        /// <summary>Multiplies the steady flame brightness (e.g. boosted at dusk or night by the weather system).</summary>
        public float IntensityScale
        {
            get => _intensityScale;
            set
            {
                _intensityScale = Mathf.Max(0f, value);
                if (_light != null && _hasBase)
                {
                    _light.intensity = _baseIntensity * _intensityScale;
                }
            }
        }

        private void OnEnable()
        {
            _light = GetComponent<Light>();
            if (!_hasBase)
            {
                _baseIntensity = _light.intensity;
                _hasBase = true;
            }

            _seed = Random.value * 100f;
        }

        // Back to the steady intensity, so the next OnEnable reads the real base and a disabled
        // flame (as during a comparison shot) shows it.
        private void OnDisable()
        {
            if (_light != null && _hasBase)
            {
                _light.intensity = _baseIntensity * _intensityScale;
            }
        }

        private void Update()
        {
            float n = Mathf.PerlinNoise(_seed, Time.time * speed) * 2f - 1f;
            _light.intensity = _baseIntensity * _intensityScale * (1f + n * amount);
        }
    }
}
