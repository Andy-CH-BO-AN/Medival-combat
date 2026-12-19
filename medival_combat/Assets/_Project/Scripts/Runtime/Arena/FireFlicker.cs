using UnityEngine;

namespace MedievalCombat.Arena
{
    /// <summary>Makes a point light flicker like an open flame (smooth noise on intensity and range).</summary>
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

        private void Update()
        {
            float n = Mathf.PerlinNoise(_seed, Time.time * speed) * 2f - 1f;
            _light.intensity = _baseIntensity * (1f + n * amount);
        }
    }
}
