using System.Collections.Generic;
using MedievalCombat.App;
using MedievalCombat.Combat;
using MedievalCombat.Environment;
using MedievalCombat.Mounts;
using UnityEngine;

namespace MedievalCombat.Feedback
{
    /// <summary>
    /// Plays impact particles for every hit and blade contact in the scene: blood on flesh,
    /// chaff on straw, splinters on wood, sparks on metal (armour too) and stone, dust on the ground.
    /// Effects are pooled per prefab. Flesh plays nothing while the player has blood switched off.
    /// </summary>
    public sealed class ImpactEffects : MonoBehaviour
    {
        [SerializeField] private ImpactEffectLibrary library;

        /// <summary>The instances of each prefab, the one played longest ago first.</summary>
        private readonly Dictionary<ParticleSystem, Queue<ParticleSystem>> _pools =
            new Dictionary<ParticleSystem, Queue<ParticleSystem>>();

        public ImpactEffectLibrary Library
        {
            get => library;
            set => library = value;
        }

        /// <summary>A mount faster than this throws up dust and clods (m/s).</summary>
        private const float DustFrom = 5f;
        /// <summary>Nobody sees dust, sparks or blood in the air further off than this (m).</summary>
        private const float Seen = 70f;
        /// <summary>So many of one kind at once; past that the oldest is cut short for the newest.</summary>
        private const int MostOfAKind = 32;
        /// <summary>Dust lies in the air for about a second: of a whole cavalry only so many hoofs a quarter of a second raise any, or each would cut another's short.</summary>
        private const int HoofsAQuarter = MostOfAKind / 4;
        /// <summary>The player's own mount, and whoever rides beside it, always do (m).</summary>
        private const float Beside = 6f;

        private float _quarterEnds;
        private int _hoofs;

        /// <summary>Number of effect instances started so far (for tests and debugging).</summary>
        public int PlayedCount { get; private set; }

        private void OnEnable()
        {
            MeleeCombatant.AnyHitLanded += OnHitLanded;
            MeleeCombatant.AnyContact += OnContact;
            MeleeCombatant.ShieldWorn += OnShieldWorn;
            MountSteps.Any += OnMountStep;
            EffectSettings.BloodChanged += OnBloodChanged;
        }

        private void OnDisable()
        {
            MeleeCombatant.AnyHitLanded -= OnHitLanded;
            MeleeCombatant.AnyContact -= OnContact;
            MeleeCombatant.ShieldWorn -= OnShieldWorn;
            MountSteps.Any -= OnMountStep;
            EffectSettings.BloodChanged -= OnBloodChanged;
        }

        /// <summary>Blood still in the air goes too when it is switched off (from the pause menu, where time stands still).</summary>
        private void OnBloodChanged(bool on)
        {
            if (on || library == null)
            {
                return;
            }

            foreach (ParticleSystem prefab in library.For(SurfaceKind.Flesh))
            {
                if (prefab == null || !_pools.TryGetValue(prefab, out Queue<ParticleSystem> pool))
                {
                    continue;
                }

                foreach (ParticleSystem instance in pool)
                {
                    instance.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
                }
            }
        }

        private void OnHitLanded(MeleeCombatant attacker, HitInfo hit, HitZone zone)
        {
            SurfaceKind struck = hit.SurfaceOn(zone);
            if (struck != zone.Surface)
            {
                // Sparks off the metal, back at the attacker, and blood only from what came through.
                PlaySurface(struck, hit.Point, -hit.Direction);
                if (hit.Damage < ArmourRules.BleedsFrom)
                {
                    return;
                }
            }

            int repeats = hit.Lethal ? 2 : 1;
            for (int i = 0; i < repeats; i++)
            {
                PlaySurface(zone.Surface, hit.Point, hit.Direction);
            }
        }

        private void OnMountStep(MountSteps.Step step)
        {
            Camera eye = Camera.main;
            bool wet = WeatherController.Active != null && WeatherController.Active.CurrentPreset.SuppressDust;
            float off = eye != null ? Vector3.Distance(eye.transform.position, step.Point) : 0f;
            if (library == null || wet || step.Speed < DustFrom || off > Seen)
            {
                return;
            }

            if (Time.time >= _quarterEnds)
            {
                (_quarterEnds, _hoofs) = (Time.time + 0.25f, 0);
            }

            if ((off > Beside && _hoofs >= HoofsAQuarter) // asked before the ground is looked at: a cavalry has thousands of hoofs
                || !Physics.Raycast(step.Point + Vector3.up * 0.25f, Vector3.down, out RaycastHit ground, 0.8f, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore)
                || Surface.Of(ground.collider) != SurfaceKind.Dirt)
            {
                return;
            }

            _hoofs++;
            PlayAll(library.Hoof, ground.point, Vector3.up * 1.2f - step.Mount.transform.forward);
        }

        /// <summary>Splinters fly when a shield breaks; sparks from an iron one.</summary>
        private void OnShieldWorn(MeleeCombatant bearer, float before, float now)
        {
            for (int i = 0; i < 3 && now <= 0f; i++)
            {
                PlaySurface(bearer.ShieldSurface, bearer.ShieldRig.position, bearer.ShieldRig.forward);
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
                PlaySurface(contact.Surface, contact.Point, back);
                return;
            }

            switch (contact.Type)
            {
                case ContactType.Environment:
                    PlaySurface(contact.Surface, contact.Point, back);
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

        private void PlaySurface(SurfaceKind surface, Vector3 point, Vector3 direction)
        {
            if (library != null && (surface != SurfaceKind.Flesh || EffectSettings.Blood))
            {
                PlayAll(library.For(surface), point, direction);
            }
        }

        private void PlayAll(ParticleSystem[] prefabs, Vector3 point, Vector3 direction)
        {
            Camera eye = Camera.main;
            if (prefabs == null || (eye != null && FarSight.Seems(point - eye.transform.position, eye.transform.forward) > Seen))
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
            if (!_pools.TryGetValue(prefab, out Queue<ParticleSystem> pool))
            {
                pool = new Queue<ParticleSystem>();
                _pools.Add(prefab, pool);
            }

            ParticleSystem instance;
            if (pool.Count > 0 && (pool.Count >= MostOfAKind || !pool.Peek().IsAlive(true)))
            {
                instance = pool.Dequeue();
                instance.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
            }
            else
            {
                instance = Instantiate(prefab, transform);
            }

            pool.Enqueue(instance);
            return instance;
        }
    }
}
