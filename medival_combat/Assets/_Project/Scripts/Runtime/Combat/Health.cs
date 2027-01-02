using System;
using UnityEngine;

namespace MedievalCombat.Combat
{
    /// <summary>Hit points of one character or target. Hit zones on its children report into it.</summary>
    public sealed class Health : MonoBehaviour
    {
        [SerializeField, Min(1f)] private float maxHealth = 100f;

        private float _growth = 1f;

        public float Max => maxHealth * _growth;
        public float Current { get; private set; }
        public bool IsDead => Current <= 0f;
        public bool HasLastHit { get; private set; }
        public HitInfo LastHit { get; private set; }
        /// <summary>What the last hit really took; a deadly one says only that it kills.</summary>
        public float LastLoss { get; private set; }

        /// <summary>
        /// No single blow takes more than this part of his whole life, not even a deadly one: for somebody who has to be looked
        /// after, so that there is time to. 1 or more: nothing holds a blow back.
        /// </summary>
        public float MostAtOnce { get; set; } = 1f;

        public event Action<Health, HitInfo> Damaged;
        public event Action<Health, HitInfo> Died;
        public event Action<Health> Revived;
        /// <summary>His wounds have been bound.</summary>
        public event Action<Health> Mended;

        /// <summary>Anybody's blow, fall or trampling, once it has taken effect.</summary>
        public static event Action<Health, HitInfo> AnyDamaged;

        private void Awake() => Current = Max;

        /// <summary>Another body with more or less in it. He stays as hurt as he was.</summary>
        public void SetMax(float max)
        {
            float share = Current / Max;
            maxHealth = Mathf.Max(1f, max);
            Current = Max * share;
        }

        /// <summary>Times the life his body has by nature: what he has gained by practice. The share that is left stays.</summary>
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

        public void ApplyHit(in HitInfo hit)
        {
            if (IsDead)
            {
                return;
            }

            float before = Current;
            bool spared = MostAtOnce < 1f;
            float loss = hit.Lethal ? Current : hit.Damage;
            Current = Mathf.Max(0f, Current - (spared ? Mathf.Min(loss, Max * MostAtOnce) : loss));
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

        /// <summary>His wounds are bound: he gets back so much, but no more than he has when he is whole.</summary>
        public void Mend(float amount)
        {
            if (!IsDead)
            {
                Current = Mathf.Min(Max, Current + Mathf.Max(0f, amount));
                Mended?.Invoke(this);
            }
        }

        public void Revive()
        {
            Current = Max;
            Revived?.Invoke(this);
        }
    }
}
