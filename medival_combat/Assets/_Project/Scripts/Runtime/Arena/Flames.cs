using UnityEngine;

namespace MedievalCombat.Arena
{
    /// <summary>Open fire, for a brazier or a torch: the flames, and the light they give.</summary>
    public static class Flames
    {
        /// <param name="position">Where they rise from, in the parent's space.</param>
        /// <param name="radius">Of the fire (m).</param>
        /// <param name="material">Additive, for particles.</param>
        public static ParticleSystem Fire(Transform parent, Vector3 position, float radius, Material material)
        {
            var go = new GameObject("Fire");
            go.transform.SetParent(parent, false);
            go.transform.localPosition = position;
            go.transform.localRotation = Quaternion.Euler(-90f, 0f, 0f);
            var system = go.AddComponent<ParticleSystem>();
            system.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
            ParticleSystem.MainModule main = system.main;
            main.loop = true;
            main.playOnAwake = true;
            main.duration = 1f;
            main.startLifetime = new ParticleSystem.MinMaxCurve(0.45f, 0.9f);
            main.startSpeed = new ParticleSystem.MinMaxCurve(0.5f, 1.3f);
            main.startSize = new ParticleSystem.MinMaxCurve(radius * 0.7f, radius * 1.4f);
            main.startColor = new ParticleSystem.MinMaxGradient(new Color(1f, 0.55f, 0.12f, 0.9f), new Color(1f, 0.82f, 0.35f, 0.9f));
            main.simulationSpace = ParticleSystemSimulationSpace.World;
            main.maxParticles = 80;
            main.gravityModifier = -0.15f;
            ParticleSystem.EmissionModule emission = system.emission;
            emission.rateOverTime = 40f;
            ParticleSystem.ShapeModule shape = system.shape;
            shape.shapeType = ParticleSystemShapeType.Cone;
            shape.angle = 8f;
            shape.radius = radius * 0.6f;
            ParticleSystem.ColorOverLifetimeModule colour = system.colorOverLifetime;
            colour.enabled = true;
            var gradient = new Gradient();
            gradient.SetKeys(
                new[] { new GradientColorKey(new Color(1f, 0.85f, 0.4f), 0f), new GradientColorKey(new Color(1f, 0.35f, 0.08f), 0.6f), new GradientColorKey(new Color(0.3f, 0.1f, 0.05f), 1f) },
                new[] { new GradientAlphaKey(0f, 0f), new GradientAlphaKey(0.9f, 0.15f), new GradientAlphaKey(0f, 1f) });
            colour.color = gradient;
            ParticleSystem.SizeOverLifetimeModule size = system.sizeOverLifetime;
            size.enabled = true;
            size.size = new ParticleSystem.MinMaxCurve(1f, AnimationCurve.Linear(0f, 1f, 1f, 0.3f));
            go.GetComponent<ParticleSystemRenderer>().sharedMaterial = material;
            if (Application.isPlaying)
            {
                system.Play();
            }

            return system;
        }

        /// <summary>A flickering light without shadows, as bright as a fire this large.</summary>
        public static Light Glow(Transform parent, Vector3 position, float radius)
        {
            var go = new GameObject("FireLight");
            go.transform.SetParent(parent, false);
            go.transform.localPosition = position;
            var light = go.AddComponent<Light>();
            light.type = LightType.Point;
            light.color = new Color(1f, 0.62f, 0.28f);
            light.range = 6f + radius * 4f;
            light.intensity = 2.2f;
            light.shadows = LightShadows.None;
            go.AddComponent<FireFlicker>();
            return light;
        }
    }
}
