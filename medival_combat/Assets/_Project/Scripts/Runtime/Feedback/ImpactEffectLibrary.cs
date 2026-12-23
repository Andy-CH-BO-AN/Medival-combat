using System;
using MedievalCombat.Combat;
using UnityEngine;

namespace MedievalCombat.Feedback
{
    /// <summary>Which particle effects play when a blade strikes each surface.</summary>
    [CreateAssetMenu(menuName = "Medieval Combat/Impact Effect Library", fileName = "ImpactEffects")]
    public sealed class ImpactEffectLibrary : ScriptableObject
    {
        [Serializable]
        public struct Entry
        {
            public SurfaceKind surface;
            public ParticleSystem[] effects;
        }

        [SerializeField] private Entry[] entries = Array.Empty<Entry>();
        [Tooltip("Blade on blade: blocks, parries, clashes.")]
        [SerializeField] private ParticleSystem[] weaponContact = Array.Empty<ParticleSystem>();

        [Tooltip("Where a hoof or paw throws up the ground at speed.")]
        [SerializeField] private ParticleSystem[] hoof = Array.Empty<ParticleSystem>();

        public ParticleSystem[] WeaponContact => weaponContact;
        public ParticleSystem[] Hoof
        {
            get => hoof;
            set => hoof = value;
        }

        public ParticleSystem[] For(SurfaceKind surface)
        {
            foreach (Entry entry in entries)
            {
                if (entry.surface == surface)
                {
                    return entry.effects;
                }
            }

            return Array.Empty<ParticleSystem>();
        }

        public void Set(Entry[] surfaceEntries, ParticleSystem[] bladeOnBlade)
        {
            entries = surfaceEntries;
            weaponContact = bladeOnBlade;
        }
    }
}
