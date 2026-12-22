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
        private float _seed;

        private void OnEnable()
        {
            _light = GetComponent<Light>();
            _baseIntensity = _light.intensity;
            _seed = Random.value * 100f;
        }

        // Back to the steady intensity, so the next OnEnable reads the real base and a disabled
        // flame (as during a comparison shot) shows it.
        private void OnDisable()
        {
            if (_light != null)
            {
                _light.intensity = _baseIntensity;
            }
        }

        private void Update()
        {
            float n = Mathf.PerlinNoise(_seed, Time.time * speed) * 2f - 1f;
            _light.intensity = _baseIntensity * (1f + n * amount);
        }
    }
}
