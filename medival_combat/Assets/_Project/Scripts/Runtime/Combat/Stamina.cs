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

        public float Max => maxStamina;
        public float Current { get; private set; }

        private void Awake() => Current = maxStamina;

        /// <summary>Another body with more or less breath. The share that is left stays.</summary>
        public void SetMax(float max)
        {
            float share = maxStamina > 0f ? Current / maxStamina : 1f;
            maxStamina = Mathf.Max(1f, max);
            Current = maxStamina * share;
        }

        private void Update()
        {
            if (Time.time - _lastSpendTime >= regenDelay)
            {
                Current = Mathf.Min(maxStamina, Current + regenPerSecond * RegenScale * Time.deltaTime);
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

        public void SetCurrent(float value) => Current = Mathf.Clamp(value, 0f, maxStamina);

        public void Refill() => Current = maxStamina;
    }
}
