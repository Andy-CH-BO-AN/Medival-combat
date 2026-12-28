using System.Collections.Generic;
using MedievalCombat.Arena;
using UnityEngine;

namespace MedievalCombat.Invasions
{
    /// <summary>Black smoke over every place that has been given up, to be seen from all over the city, until it is taken back.</summary>
    public sealed class LostPlaces : MonoBehaviour
    {
        /// <summary>What still hangs over a place after its fire is out (s).</summary>
        private const float Clears = 18f;

        private readonly Dictionary<Vector3, ParticleSystem> _smoke = new Dictionary<Vector3, ParticleSystem>();
        private Material _haze;

        public LostPlaces Take(Colosseum city)
        {
            _haze = city.Haze;
            return this;
        }

        public void Burn(Vector3 place)
        {
            if (_haze == null || _smoke.ContainsKey(place))
            {
                return;
            }

            // From the top of whatever stands there; a roof may be only to look at.
            float top = Physics.Raycast(new Vector3(place.x, 60f, place.z), Vector3.down, out RaycastHit roof, 80f, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore) ? Mathf.Max(roof.point.y, place.y + 8f) : place.y + 8f;
            var go = new GameObject("Smoke") { hideFlags = HideFlags.DontSave };
            go.transform.SetParent(transform, false);
            go.transform.SetPositionAndRotation(new Vector3(place.x, top, place.z), Quaternion.Euler(-90f, 0f, 0f));
            var system = go.AddComponent<ParticleSystem>();
            system.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
            ParticleSystem.MainModule main = system.main;
            main.loop = true;
            main.duration = 10f;
            main.startLifetime = new ParticleSystem.MinMaxCurve(11f, 16f);
            main.startSpeed = new ParticleSystem.MinMaxCurve(2.2f, 3.4f);
            main.startSize = new ParticleSystem.MinMaxCurve(2.2f, 3.6f);
            main.startRotation = new ParticleSystem.MinMaxCurve(0f, Mathf.PI * 2f);
            main.startColor = new ParticleSystem.MinMaxGradient(new Color(0.09f, 0.08f, 0.075f, 0.6f), new Color(0.17f, 0.155f, 0.145f, 0.45f));
            main.simulationSpace = ParticleSystemSimulationSpace.World;
            main.maxParticles = 70;
            ParticleSystem.EmissionModule emission = system.emission;
            emission.rateOverTime = 4.5f;
            ParticleSystem.ShapeModule shape = system.shape;
            shape.shapeType = ParticleSystemShapeType.Cone;
            shape.angle = 7f;
            shape.radius = 1.4f;
            ParticleSystem.VelocityOverLifetimeModule drift = system.velocityOverLifetime;
            drift.enabled = true;
            drift.space = ParticleSystemSimulationSpace.World;
            drift.x = new ParticleSystem.MinMaxCurve(0.7f, 1.1f);
            drift.y = new ParticleSystem.MinMaxCurve(0f, 0.2f);
            drift.z = new ParticleSystem.MinMaxCurve(0.3f, 0.6f);
            ParticleSystem.SizeOverLifetimeModule size = system.sizeOverLifetime;
            size.enabled = true;
            size.size = new ParticleSystem.MinMaxCurve(1f, AnimationCurve.Linear(0f, 0.7f, 1f, 3.6f));
            ParticleSystem.ColorOverLifetimeModule fade = system.colorOverLifetime;
            fade.enabled = true;
            var gradient = new Gradient();
            gradient.SetKeys(
                new[] { new GradientColorKey(Color.white, 0f), new GradientColorKey(Color.white, 1f) },
                new[] { new GradientAlphaKey(0f, 0f), new GradientAlphaKey(1f, 0.08f), new GradientAlphaKey(0.6f, 0.6f), new GradientAlphaKey(0f, 1f) });
            fade.color = gradient;
            var renderer = go.GetComponent<ParticleSystemRenderer>();
            renderer.sharedMaterial = _haze;
            renderer.maxParticleSize = 1f;
            renderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            renderer.receiveShadows = false;
            system.Play();
            _smoke[place] = system;
        }

        public void PutOut(Vector3 place)
        {
            if (_smoke.Remove(place, out ParticleSystem smoke))
            {
                smoke.Stop(true, ParticleSystemStopBehavior.StopEmitting);
                Destroy(smoke.gameObject, Clears);
            }
        }
    }
}
