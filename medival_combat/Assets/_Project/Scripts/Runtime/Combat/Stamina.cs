using UnityEngine;

namespace MedievalCombat.Combat
{
    /// <summary>Spent by blocking and feinting; refills after a short pause.</summary>
    public sealed class Stamina : MonoBehaviour
    {
        [SerializeField, Min(1f)] private float maxStamina = 100f;
        [SerializeField, Min(0f)] private float regenPerSecond = 25f;
        [Tooltip("Seconds after spending before regeneration starts.")]
        [SerializeField, Min(0f)] private float regenDelay = 1f;

        /// <summary>How fast he gets his breath back under what he wears (1: unburdened).</summary>
        public float RegenScale { get; set; } = 1f;

        private float _lastSpendTime = float.NegativeInfinity;

        private float _growth = 1f, _fed = 1f;

        public float Max => maxStamina * _growth * _fed;
        public float Current { get; private set; }

        private void Awake() => Current = Max;

        /// <summary>Another body with more or less breath. The share that is left stays.</summary>
        public void SetMax(float max)
        {
            float share = Current / Max;
            maxStamina = Mathf.Max(1f, max);
            Current = Max * share;
        }

        /// <summary>Times the breath his body has by nature: what he has gained by practice. The share that is left stays.</summary>
        public float Growth
        {
            get => _growth;
            set
            {
                float share = Current / Max;
                _growth = Mathf.Max(0.01f, value);
                Current = Max * share;
            }
        }

        /// <summary>Times all that, for what he has eaten; it wears off. The share that is left stays.</summary>
        public float Fed
        {
            get => _fed;
            set
            {
                float share = Current / Max;
                _fed = Mathf.Max(0.01f, value);
                Current = Max * share;
            }
        }

        /// <summary>How fast he gets it back for what he has drunk, on top of <see cref="RegenScale"/>.</summary>
        public float Warmth { get; set; } = 1f;

        private void Update()
        {
            if (Time.time - _lastSpendTime >= regenDelay)
            {
                Current = Mathf.Min(Max, Current + regenPerSecond * RegenScale * Warmth * Time.deltaTime);
            }
        }

        /// <summary>
        /// Pays the cost. Returns false, and leaves stamina at zero, when there was not enough:
        /// that is a guard break.
        /// </summary>
        public bool TrySpend(float amount)
        {
            _lastSpendTime = Time.time;
            if (Current < amount)
            {
                Current = 0f;
                return false;
            }

            Current -= amount;
            return true;
        }

        /// <summary>Pays only if affordable; used for optional actions like feints.</summary>
        public bool TrySpendIfAffordable(float amount)
        {
            if (Current < amount)
            {
                return false;
            }

            _lastSpendTime = Time.time;
            Current -= amount;
            return true;
        }

        public void SetCurrent(float value) => Current = Mathf.Clamp(value, 0f, Max);

        public void Refill() => Current = Max;
    }
}
