using System;
using MedievalCombat.Combat;
using MedievalCombat.Feedback;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;
using Object = UnityEngine.Object;

namespace MedievalCombat.EditorTools
{
    /// <summary>
    /// Generates the impact particle prefabs (sparks, blood, dust, straw chaff, splinters) and the
    /// library that maps surfaces to them. Effects burst along their local +Z, which ImpactEffects
    /// points along the blade (or back at the attacker for sparks). Re-running overwrites them.
    /// </summary>
    public static class ImpactEffectsBuilder
    {
        internal const string UrpParticleMaterial = "Packages/com.unity.render-pipelines.universal/Runtime/Materials/ParticlesUnlit.mat";

        private struct Spec
        {
            public string Name;
            public bool Additive;
            public bool Stretch;
            public int Count;
            public Vector2 Speed;
            public Vector2 Lifetime;
            public Vector2 Size;
            public Color ColorA;
            public Color ColorB;
            public float Gravity;
            public float ConeAngle;
            public float GrowTo;
        }

        public static ImpactEffectLibrary Build(string prefabFolder, string materialFolder)
        {
            EnsureFolder(prefabFolder);
            Material additive = ParticleMaterial($"{materialFolder}/M_FX_Additive.mat", additive: true);
            Material alpha = ParticleMaterial($"{materialFolder}/M_FX_Alpha.mat", additive: false);

            ParticleSystem sparks = Effect(prefabFolder, additive, new Spec
            {
                Name = "FX_Sparks", Additive = true, Stretch = true, Count = 18,
                Speed = new Vector2(3f, 7f), Lifetime = new Vector2(0.12f, 0.35f), Size = new Vector2(0.012f, 0.025f),
                ColorA = new Color(1f, 0.85f, 0.45f), ColorB = new Color(1f, 0.55f, 0.15f), Gravity = 1.5f, ConeAngle = 40f,
            });
            ParticleSystem blood = Effect(prefabFolder, alpha, new Spec
            {
                Name = "FX_Blood", Count = 22,
                Speed = new Vector2(1.5f, 4f), Lifetime = new Vector2(0.4f, 0.8f), Size = new Vector2(0.025f, 0.06f),
                ColorA = new Color(0.5f, 0.02f, 0.02f), ColorB = new Color(0.3f, 0.0f, 0.0f), Gravity = 2.5f, ConeAngle = 25f,
            });
            ParticleSystem dust = Effect(prefabFolder, alpha, new Spec
            {
                Name = "FX_Dust", Count = 10,
                Speed = new Vector2(0.3f, 1f), Lifetime = new Vector2(0.8f, 1.4f), Size = new Vector2(0.2f, 0.4f),
                ColorA = new Color(0.58f, 0.5f, 0.4f, 0.55f), ColorB = new Color(0.45f, 0.4f, 0.33f, 0.4f), Gravity = -0.05f,
                ConeAngle = 60f, GrowTo = 2.2f,
            });
            ParticleSystem straw = Effect(prefabFolder, alpha, new Spec
            {
                Name = "FX_StrawChaff", Count = 20,
                Speed = new Vector2(1.5f, 3.5f), Lifetime = new Vector2(0.6f, 1.2f), Size = new Vector2(0.025f, 0.055f),
                ColorA = new Color(0.9f, 0.8f, 0.42f), ColorB = new Color(0.7f, 0.58f, 0.28f), Gravity = 1.2f, ConeAngle = 45f,
            });
            ParticleSystem splinters = Effect(prefabFolder, alpha, new Spec
            {
                Name = "FX_Splinters", Count = 14,
                Speed = new Vector2(2f, 4f), Lifetime = new Vector2(0.4f, 0.8f), Size = new Vector2(0.02f, 0.045f),
                ColorA = new Color(0.5f, 0.34f, 0.2f), ColorB = new Color(0.36f, 0.24f, 0.13f), Gravity = 2f, ConeAngle = 35f,
            });

            string libraryPath = $"{prefabFolder}/ImpactEffects.asset";
            var library = AssetDatabase.LoadAssetAtPath<ImpactEffectLibrary>(libraryPath);
            if (library == null)
            {
                library = ScriptableObject.CreateInstance<ImpactEffectLibrary>();
                AssetDatabase.CreateAsset(library, libraryPath);
            }

            library.Set(new[]
            {
                Entry(SurfaceKind.Flesh, blood),
                Entry(SurfaceKind.Straw, straw, dust),
                Entry(SurfaceKind.Wood, splinters, dust),
                Entry(SurfaceKind.Metal, sparks),
                Entry(SurfaceKind.Stone, sparks, dust),
                Entry(SurfaceKind.Dirt, dust),
            }, new[] { sparks });
            EditorUtility.SetDirty(library);
            BuildHoof(prefabFolder, materialFolder);
            return library;
        }

        /// <summary>What a mount throws up at speed: a little dust and clods of turf.</summary>
        public static void BuildHoof(string prefabFolder, string materialFolder)
        {
            var alpha = AssetDatabase.LoadAssetAtPath<Material>($"{materialFolder}/M_FX_Alpha.mat");
            ParticleSystem dust = Effect(prefabFolder, alpha, new Spec
            {
                Name = "FX_HoofDust", Count = 4,
                Speed = new Vector2(0.4f, 1.3f), Lifetime = new Vector2(0.5f, 1.1f), Size = new Vector2(0.14f, 0.32f),
                ColorA = new Color(0.55f, 0.49f, 0.38f, 0.3f), ColorB = new Color(0.45f, 0.42f, 0.33f, 0.18f), Gravity = -0.03f,
                ConeAngle = 45f, GrowTo = 2.8f,
            });
            ParticleSystem clods = Effect(prefabFolder, alpha, new Spec
            {
                Name = "FX_HoofClods", Count = 5,
                Speed = new Vector2(1.5f, 4f), Lifetime = new Vector2(0.4f, 0.75f), Size = new Vector2(0.02f, 0.055f),
                ColorA = new Color(0.2f, 0.15f, 0.09f), ColorB = new Color(0.2f, 0.25f, 0.1f), Gravity = 1.6f, ConeAngle = 28f,
            });
            var library = AssetDatabase.LoadAssetAtPath<ImpactEffectLibrary>($"{prefabFolder}/ImpactEffects.asset");
            library.Hoof = new[] { dust, clods };
            EditorUtility.SetDirty(library);
        }

        private static ImpactEffectLibrary.Entry Entry(SurfaceKind surface, params ParticleSystem[] effects)
        {
            return new ImpactEffectLibrary.Entry { surface = surface, effects = effects };
        }

        private static Material ParticleMaterial(string path, bool additive)
        {
            var source = AssetDatabase.LoadAssetAtPath<Material>(UrpParticleMaterial);
            if (source == null)
            {
                throw new InvalidOperationException($"URP particle material not found at {UrpParticleMaterial}");
            }

            var material = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (material == null)
            {
                material = new Material(source);
                AssetDatabase.CreateAsset(material, path);
            }
            else
            {
                material.shader = source.shader;
                material.CopyPropertiesFromMaterial(source);
            }

            if (additive)
            {
                material.SetFloat("_Blend", 2f);
                material.SetFloat("_SrcBlend", (float)BlendMode.SrcAlpha);
                material.SetFloat("_DstBlend", (float)BlendMode.One);
            }

            EditorUtility.SetDirty(material);
            return material;
        }

        private static ParticleSystem Effect(string folder, Material material, Spec spec)
        {
            var go = new GameObject(spec.Name);
            try
            {
                var ps = go.AddComponent<ParticleSystem>();
                ps.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);

                ParticleSystem.MainModule main = ps.main;
                main.playOnAwake = false;
                main.loop = false;
                main.duration = 0.2f;
                main.simulationSpace = ParticleSystemSimulationSpace.World;
                main.startSpeed = new ParticleSystem.MinMaxCurve(spec.Speed.x, spec.Speed.y);
                main.startLifetime = new ParticleSystem.MinMaxCurve(spec.Lifetime.x, spec.Lifetime.y);
                main.startSize = new ParticleSystem.MinMaxCurve(spec.Size.x, spec.Size.y);
                main.startColor = new ParticleSystem.MinMaxGradient(spec.ColorA, spec.ColorB);
                main.startRotation = new ParticleSystem.MinMaxCurve(0f, Mathf.PI * 2f);
                main.gravityModifier = spec.Gravity;
                main.maxParticles = Mathf.Max(64, spec.Count * 4);

                ParticleSystem.EmissionModule emission = ps.emission;
                emission.rateOverTime = 0f;
                emission.SetBursts(new[] { new ParticleSystem.Burst(0f, (short)spec.Count) });

                ParticleSystem.ShapeModule shape = ps.shape;
                shape.shapeType = ParticleSystemShapeType.Cone;
                shape.angle = spec.ConeAngle;
                shape.radius = 0.02f;

                ParticleSystem.ColorOverLifetimeModule fade = ps.colorOverLifetime;
                fade.enabled = true;
                var gradient = new Gradient();
                gradient.SetKeys(
                    new[] { new GradientColorKey(Color.white, 0f), new GradientColorKey(Color.white, 1f) },
                    new[] { new GradientAlphaKey(1f, 0f), new GradientAlphaKey(1f, 0.6f), new GradientAlphaKey(0f, 1f) });
                fade.color = gradient;

                if (spec.GrowTo > 0f)
                {
                    ParticleSystem.SizeOverLifetimeModule grow = ps.sizeOverLifetime;
                    grow.enabled = true;
                    grow.size = new ParticleSystem.MinMaxCurve(1f, AnimationCurve.Linear(0f, 1f, 1f, spec.GrowTo));
                }

                var renderer = go.GetComponent<ParticleSystemRenderer>();
                renderer.sharedMaterial = material;
                renderer.shadowCastingMode = ShadowCastingMode.Off;
                renderer.receiveShadows = false;
                if (spec.Stretch)
                {
                    renderer.renderMode = ParticleSystemRenderMode.Stretch;
                    renderer.velocityScale = 0.04f;
                    renderer.lengthScale = 2f;
                }

                GameObject prefab = PrefabUtility.SaveAsPrefabAsset(go, $"{folder}/{spec.Name}.prefab");
                return prefab.GetComponent<ParticleSystem>();
            }
            finally
            {
                Object.DestroyImmediate(go);
            }
        }

        private static void EnsureFolder(string path)
        {
            if (AssetDatabase.IsValidFolder(path))
            {
                return;
            }

            string parent = System.IO.Path.GetDirectoryName(path).Replace('\\', '/');
            EnsureFolder(parent);
            AssetDatabase.CreateFolder(parent, System.IO.Path.GetFileName(path));
        }
    }
}
