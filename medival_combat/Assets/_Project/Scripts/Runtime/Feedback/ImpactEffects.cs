using System.Collections.Generic;
using MedievalCombat.Combat;
using UnityEngine;

namespace MedievalCombat.Feedback
{
    /// <summary>
    /// Plays impact particles for every hit and blade contact in the scene: blood on flesh,
    /// chaff on straw, splinters on wood, sparks on metal and stone, dust on the ground.
    /// Effects are pooled per prefab.
    /// </summary>
    public sealed class ImpactEffects : MonoBehaviour
    {
        [SerializeField] private ImpactEffectLibrary library;

        private readonly Dictionary<ParticleSystem, List<ParticleSystem>> _pools =
            new Dictionary<ParticleSystem, List<ParticleSystem>>();

        public ImpactEffectLibrary Library
        {
            get => library;
            set => library = value;
        }

        /// <summary>Number of effect instances started so far (for tests and debugging).</summary>
        public int PlayedCount { get; private set; }

        private void OnEnable()
        {
            MeleeCombatant.AnyHitLanded += OnHitLanded;
            MeleeCombatant.AnyContact += OnContact;
        }

        private void OnDisable()
        {
            MeleeCombatant.AnyHitLanded -= OnHitLanded;
            MeleeCombatant.AnyContact -= OnContact;
        }

        private void OnHitLanded(MeleeCombatant attacker, HitInfo hit, HitZone zone)
        {
            int repeats = hit.Lethal ? 2 : 1;
            for (int i = 0; i < repeats; i++)
            {
                PlayAll(library != null ? library.For(zone.Surface) : null, hit.Point, hit.Direction);
            }
        }

        private void OnContact(CombatContact contact)
        {
            if (library == null)
            {
                return;
            }

            // Sparks fly back towards the attacker; dust and chips follow the blade.
            Vector3 back = -contact.Direction;
            if (contact.ByArrow)
            {
                // No steel meets steel: chips or dust where it sticks.
                PlayAll(library.For(contact.Surface), contact.Point, back);
                return;
            }

            switch (contact.Type)
            {
                case ContactType.Environment:
                    PlayAll(library.For(contact.Surface), contact.Point, back);
                    break;
                case ContactType.Parried:
                case ContactType.GuardBroken:
                    PlayAll(library.WeaponContact, contact.Point, back);
                    PlayAll(library.WeaponContact, contact.Point, back);
                    break;
                default:
                    PlayAll(library.WeaponContact, contact.Point, back);
                    break;
            }
        }

        private void PlayAll(ParticleSystem[] prefabs, Vector3 point, Vector3 direction)
        {
            if (prefabs == null)
            {
                return;
            }

            Quaternion rotation = direction.sqrMagnitude > 1e-6f ? Quaternion.LookRotation(direction) : Quaternion.identity;
            foreach (ParticleSystem prefab in prefabs)
            {
                if (prefab == null)
                {
                    continue;
                }

                ParticleSystem instance = Rent(prefab);
                instance.transform.SetPositionAndRotation(point, rotation);
                instance.Play(true);
                PlayedCount++;
            }
        }

        private ParticleSystem Rent(ParticleSystem prefab)
        {
            if (!_pools.TryGetValue(prefab, out List<ParticleSystem> pool))
            {
                pool = new List<ParticleSystem>();
                _pools.Add(prefab, pool);
            }

            foreach (ParticleSystem candidate in pool)
            {
                if (!candidate.IsAlive(true))
                {
                    candidate.Clear(true);
                    return candidate;
                }
            }

            ParticleSystem created = Instantiate(prefab, transform);
            pool.Add(created);
            return created;
        }
    }
}
