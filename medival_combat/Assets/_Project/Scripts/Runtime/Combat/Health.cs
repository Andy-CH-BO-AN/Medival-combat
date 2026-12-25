using System;
using UnityEngine;

namespace MedievalCombat.Combat
{
    /// <summary>Hit points of one character or target. Hit zones on its children report into it.</summary>
    public sealed class Health : MonoBehaviour
    {
        [SerializeField, Min(1f)] private float maxHealth = 100f;

        public float Max => maxHealth;
        public float Current { get; private set; }
        public bool IsDead => Current <= 0f;
        public bool HasLastHit { get; private set; }
        public HitInfo LastHit { get; private set; }
        /// <summary>What the last hit really took; a deadly one says only that it kills.</summary>
        public float LastLoss { get; private set; }

        public event Action<Health, HitInfo> Damaged;
        public event Action<Health, HitInfo> Died;
        public event Action<Health> Revived;

        /// <summary>Anybody's blow, fall or trampling, once it has taken effect.</summary>
        public static event Action<Health, HitInfo> AnyDamaged;

        private void Awake() => Current = maxHealth;

        /// <summary>Another body with more or less in it. He stays as hurt as he was.</summary>
        public void SetMax(float max)
        {
            float share = maxHealth > 0f ? Current / maxHealth : 1f;
            maxHealth = Mathf.Max(1f, max);
            Current = maxHealth * share;
        }

        public void ApplyHit(in HitInfo hit)
        {
            if (IsDead)
            {
                return;
            }

            float before = Current;
            Current = hit.Lethal ? 0f : Mathf.Max(0f, Current - hit.Damage);
            LastLoss = before - Current;
            LastHit = hit;
            HasLastHit = true;

            Damaged?.Invoke(this, hit);
            AnyDamaged?.Invoke(this, hit);
            if (IsDead)
            {
                Died?.Invoke(this, hit);
            }
        }

        public void Revive()
        {
            Current = maxHealth;
            Revived?.Invoke(this);
        }
    }
}
