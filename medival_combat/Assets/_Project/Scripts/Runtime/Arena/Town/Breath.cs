using System.Collections.Generic;
using MedievalCombat.Combat;
using UnityEngine;

namespace MedievalCombat.Arena
{
    /// <summary>
    /// The breath of the people near the camera, seen in the frost. One particle system serves the whole town:
    /// everybody lends it his mouth for a puff every few seconds.
    /// </summary>
    public sealed class Breath : MonoBehaviour
    {
        /// <summary>Farther off (m) a breath is too small to be seen.</summary>
        private const float Reach = 14f;
        private const int Wisps = 6;
        private const float Shortest = 3.1f, Longest = 4.6f;

        private struct One
        {
            public Transform Body, Head;
            public Health Health;
            public float Next;
        }

        private readonly List<One> _people = new List<One>();
        private VikingTown _town;
        private IReadOnlyList<Villager> _all;
        private ParticleSystem _air;
        private Transform _camera;

        public void Configure(VikingTown town, IReadOnlyList<Villager> people)
        {
            _town = town;
            _all = people;
        }

        private void Start()
        {
            foreach (Villager villager in _all)
            {
                Transform head = villager.Animator != null && villager.Animator.isHuman ? villager.Animator.GetBoneTransform(HumanBodyBones.Head) : null;
                if (head != null)
                {
                    _people.Add(new One { Body = villager.transform, Head = head, Health = villager.GetComponent<Health>(), Next = Time.time + Random.Range(0f, Longest) });
                }
            }

            _air = Air();
        }

        private void Update()
        {
            if (_camera == null)
            {
                Camera seen = Camera.main;
                if (seen == null)
                {
                    return;
                }

                _camera = seen.transform;
            }

            Vector3 eye = _camera.position;
            for (int i = 0; i < _people.Count; i++)
            {
                One one = _people[i];
                if (Time.time < one.Next)
                {
                    continue;
                }

                one.Next = Time.time + Random.Range(Shortest, Longest);
                _people[i] = one;
                if (one.Head == null || (one.Health != null && one.Health.IsDead) || (one.Head.position - eye).sqrMagnitude > Reach * Reach || _town.Sheltered(one.Head.position))
                {
                    continue;
                }

                Exhale(one);
            }
        }

        private void Exhale(One one)
        {
            Vector3 ahead = one.Body.forward, mouth = one.Head.position + ahead * 0.14f + Vector3.up * 0.03f;
            for (int k = 0; k < Wisps; k++)
            {
                float late = k / (float)Wisps;
                _air.Emit(new ParticleSystem.EmitParams
                {
                    position = mouth + ahead * (0.05f * late),
                    velocity = ahead * Mathf.Lerp(0.55f, 0.2f, late) + Vector3.down * 0.06f + Random.insideUnitSphere * 0.07f,
                    startLifetime = Random.Range(0.8f, 1.5f),
                    startSize = Random.Range(0.05f, 0.09f),
                    rotation = Random.Range(0f, 360f),
                }, 1);
            }
        }

        private ParticleSystem Air()
        {
            var go = new GameObject("Breath") { hideFlags = HideFlags.DontSave };
            go.transform.SetParent(transform, false);
            var system = go.AddComponent<ParticleSystem>();
            system.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
            ParticleSystem.MainModule main = system.main;
            main.loop = true;
            main.simulationSpace = ParticleSystemSimulationSpace.World;
            main.maxParticles = 240;
            main.startSpeed = 0f;
            main.startColor = new Color(0.92f, 0.95f, 1f, 0.3f);
            ParticleSystem.EmissionModule emission = system.emission;
            emission.rateOverTime = 0f;
            ParticleSystem.ShapeModule shape = system.shape;
            shape.enabled = false;
            ParticleSystem.SizeOverLifetimeModule size = system.sizeOverLifetime;
            size.enabled = true;
            size.size = new ParticleSystem.MinMaxCurve(1f, AnimationCurve.EaseInOut(0f, 0.8f, 1f, 4f));
            ParticleSystem.LimitVelocityOverLifetimeModule drag = system.limitVelocityOverLifetime;
            drag.enabled = true;
            drag.limit = 0.12f;
            drag.dampen = 0.06f;
            ParticleSystem.ColorOverLifetimeModule colour = system.colorOverLifetime;
            colour.enabled = true;
            var gradient = new Gradient();
            gradient.SetKeys(new[] { new GradientColorKey(Color.white, 0f), new GradientColorKey(Color.white, 1f) },
                new[] { new GradientAlphaKey(0f, 0f), new GradientAlphaKey(1f, 0.12f), new GradientAlphaKey(0f, 1f) });
            colour.color = gradient;
            var shown = go.GetComponent<ParticleSystemRenderer>();
            shown.sharedMaterial = _town.Vapour;
            shown.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            shown.receiveShadows = false;
            system.Play();
            return system;
        }
    }
}
