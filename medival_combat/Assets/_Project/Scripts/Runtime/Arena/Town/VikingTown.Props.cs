using System;
using MedievalCombat.Climbing;
using MedievalCombat.Combat;
using UnityEngine;
using UnityEngine.Rendering;
using L = MedievalCombat.Arena.TownLayout;

namespace MedievalCombat.Arena
{
    /// <summary>Market, yards, smithy, palisade, the duelling ring, fire and smoke.</summary>
    public sealed partial class VikingTown
    {
        // ------------------------------------------------------------------ small things

        private void Barrel(Vector3 foot, float size)
        {
            float r = 0.3f * size, h = 0.88f * size;
            Mesh(Part.Planks).Lathe(foot, new[] { new Vector2(r * 0.86f, 0f), new Vector2(r * 1.02f, h * 0.27f), new Vector2(r * 1.06f, h * 0.5f), new Vector2(r * 1.02f, h * 0.73f), new Vector2(r * 0.86f, h) }, 14, Tone(1.15f, 0.2f, 0.3f, 0.06f));
            Mesh(Part.Planks).Lathe(foot + Vector3.up * (h - 0.05f), new[] { new Vector2(r * 0.85f, 0f), new Vector2(0.01f, 0.001f) }, 14, Tone(1f));
            foreach (float y in new[] { 0.14f, 0.34f, 0.66f, 0.86f })
            {
                float wide = r * (1.07f - 0.75f * Sq(y - 0.5f)) + 0.012f;
                Mesh(Part.Iron).Lathe(foot + Vector3.up * (h * y - 0.02f), new[] { new Vector2(wide, 0f), new Vector2(wide, 0.045f) }, 14, Plain);
            }

            Mesh(Part.Snow).Lathe(foot + Vector3.up * (h - 0.05f), new[] { new Vector2(r * 0.84f, 0f), new Vector2(r * 0.7f, 0.07f), new Vector2(r * 0.3f, 0.12f), new Vector2(0.01f, 0.13f) }, 12, Plain);
            Solid().Box(foot + new Vector3(-r, 0f, -r) * 0.85f, foot + new Vector3(r * 0.85f, h, r * 0.85f), Plain);
        }

        private void Crate(Vector3 foot, float yaw, float w, float h, float d, bool open = false)
        {
            Within(foot, yaw, () =>
            {
                Color32 tone = Tone(1.2f, 0.25f, 0.8f, 0.05f);
                TownMesh planks = Mesh(Part.Planks);
                float x = w * 0.5f, z = d * 0.5f;
                planks.Box(new Vector3(-x, 0.02f, -z), new Vector3(-x + 0.03f, h, z), tone);
                planks.Box(new Vector3(x - 0.03f, 0.02f, -z), new Vector3(x, h, z), tone, 1f);
                planks.Box(new Vector3(-x, 0.02f, -z), new Vector3(x, h, -z + 0.03f), tone, 2f);
                planks.Box(new Vector3(-x, 0.02f, z - 0.03f), new Vector3(x, h, z), tone, 3f);
                planks.Box(new Vector3(-x, 0.02f, -z), new Vector3(x, open ? 0.05f : h - 0.02f, z), tone, 4f);
                foreach (float cx in new[] { -x, x })
                {
                    foreach (float cz in new[] { -z, z })
                    {
                        Mesh(Part.Wood).Box(new Vector3(cx - 0.03f, 0f, cz - 0.03f), new Vector3(cx + 0.03f, h + 0.02f, cz + 0.03f), Tone(0.9f));
                    }
                }

                Solid().Box(new Vector3(-x, 0f, -z), new Vector3(x, h, z), Plain);
            });
        }

        private void Sack(Vector3 foot, float size)
        {
            Mesh(Part.Wool).Lathe(foot, new[] { new Vector2(0.24f, 0f), new Vector2(0.31f, 0.12f), new Vector2(0.29f, 0.34f), new Vector2(0.17f, 0.52f), new Vector2(0.07f, 0.6f), new Vector2(0.11f, 0.7f), new Vector2(0.02f, 0.72f) }.Scaled(size), 11, Dyed(0.72f, 0.6f, 0.43f, 0.8f));
        }

        private void Within(Vector3 at, float yaw, Action build)
        {
            Matrix4x4 place = _place;
            _place = place * Matrix4x4.TRS(at, Quaternion.Euler(0f, yaw, 0f), Vector3.one);
            build();
            _place = place;
        }

        private void FirewoodStack(Vector3 foot, Quaternion turned, float length, float height)
        {
            Matrix4x4 place = _place;
            _place = place * Matrix4x4.TRS(foot, turned, Vector3.one);
            int rows = Mathf.Max(3, Mathf.RoundToInt(height / 0.17f)), across = Mathf.RoundToInt(length / 0.19f);
            for (int r = 0; r < rows; r++)
            {
                for (int i = 0; i < across - r % 2; i++)
                {
                    float x = -length * 0.5f + (i + 0.5f + r % 2 * 0.5f) * 0.19f, y = 0.1f + r * 0.165f, d = Next(-0.05f, 0.05f);
                    Mesh(Part.Bark).Log(new Vector3(x, y, -0.27f + d), new Vector3(x, y, 0.27f + d), 0.09f, Next(0.07f, 0.095f), 6, Tone(0.95f, 0.2f, 0.7f), Next(0f, 3f), 0f, Tone(1.9f, 0.15f, 0f, 0.12f));
                }
            }

            foreach (float x in new[] { -length * 0.5f - 0.04f, length * 0.5f + 0.04f })
            {
                Mesh(Part.Wood).Log(new Vector3(x, -0.2f, 0f), new Vector3(x, height + 0.2f, 0f), 0.05f, 0.045f, 6, Tone(0.9f));
            }

            float noise = Next(0f, 200f), top = rows * 0.165f + 0.03f;
            Mesh(Part.Snow).Surface(Mathf.CeilToInt(length / 0.2f), 5, (u, v) =>
                new Vector3((u - 0.5f) * (length + 0.1f), top + 0.16f * Mathf.Sin(v * Mathf.PI) * (0.5f + L.Noise(u * length, 0f, 0.7f, noise)) * Mathf.Sin(Mathf.Clamp(u * length, 0.12f, length - 0.12f) / length * Mathf.PI * 0.98f + 0.03f), Mathf.Lerp(-0.32f, 0.32f, v)),
                (_, __) => Plain);
            Solid().Box(new Vector3(-length * 0.5f, 0f, -0.3f), new Vector3(length * 0.5f, height, 0.3f), Plain);
            _place = place;
        }

        private void Table(Vector3 foot, float length, float width, bool benches)
        {
            Color32 tone = Tone(1.1f, 0.1f, 0f, 0.08f); // they stand under a roof
            Mesh(Part.Planks).Beam(foot + new Vector3(-length * 0.5f, 0.78f, 0f), foot + new Vector3(length * 0.5f, 0.78f, 0f), width, 0.07f, Vector3.up, tone, Next(0f, 3f));
            foreach (float x in new[] { -length * 0.5f + 0.35f, length * 0.5f - 0.35f })
            {
                foreach (float side in new[] { -1f, 1f })
                {
                    Mesh(Part.Wood).Beam(foot + new Vector3(x, 0f, side * width * 0.42f), foot + new Vector3(x, 0.76f, side * width * 0.2f), 0.09f, 0.09f, Vector3.right, Tone(0.9f));
                }
            }

            Solid().Box(foot + new Vector3(-length * 0.5f, 0f, -width * 0.5f), foot + new Vector3(length * 0.5f, 0.82f, width * 0.5f), Plain);
            if (!benches)
            {
                return;
            }

            foreach (float side in new[] { -1f, 1f })
            {
                float z = side * (width * 0.5f + 0.35f);
                Mesh(Part.Planks).Beam(foot + new Vector3(-length * 0.5f, 0.44f, z), foot + new Vector3(length * 0.5f, 0.44f, z), 0.32f, 0.06f, Vector3.up, tone, Next(0f, 3f));
                foreach (float x in new[] { -length * 0.4f, length * 0.4f })
                {
                    Mesh(Part.Wood).Box(foot + new Vector3(x - 0.04f, 0f, z - 0.12f), foot + new Vector3(x + 0.04f, 0.42f, z + 0.12f), Tone(0.9f));
                }

                Solid().Box(foot + new Vector3(-length * 0.5f, 0f, z - 0.16f), foot + new Vector3(length * 0.5f, 0.46f, z + 0.16f), Plain);
            }

            for (int i = 0; i < 4; i++)
            {
                // Cups, bowls and jugs.
                Vector3 p = foot + new Vector3(Next(-0.45f, 0.45f) * length, 0.815f, Next(-0.3f, 0.3f) * width);
                float s = Next(0.7f, 1.2f);
                Mesh(Part.Wood).Lathe(p, new[] { new Vector2(0.05f, 0f), new Vector2(0.08f, 0.05f), new Vector2(0.075f, 0.12f), new Vector2(0.06f, 0.115f), new Vector2(0.01f, 0.03f) }.Scaled(s), 9, Tone(1.4f, 0.3f, 0f, 0.2f));
            }
        }

        private void RoundShield(Vector3 at, Quaternion turned, bool red)
        {
            if (shieldPrefabs != null && shieldPrefabs.Length > 0)
            {
                GameObject prefab = shieldPrefabs[(red ? 0 : 1) % shieldPrefabs.Length];
                if (prefab != null)
                {
                    PropDisplay.PlaceShield(prefab, WeaponProps, _place, at, turned, 0.88f, clearance: 0.012f, cullHeight: 0.012f);
                    return;
                }
            }

            Matrix4x4 place = _place;
            _place = place * Matrix4x4.TRS(at, turned * Quaternion.Euler(90f, 0f, 0f), Vector3.one);
            const int slices = 16;
            for (int i = 0; i < slices; i++)
            {
                float a0 = i * Mathf.PI * 2f / slices, a1 = (i + 1) * Mathf.PI * 2f / slices;
                Color32 paint = (i / 4) % 2 == 0 ? red ? Dyed(1.5f, 0.32f, 0.24f, 0.1f) : Dyed(0.45f, 0.75f, 1.05f, 0.1f) : Dyed(2f, 1.8f, 1.45f, 0.1f);
                TownMesh board = Mesh(Part.Planks);
                Vector3 P(float a, float r, float y) => new Vector3(Mathf.Cos(a) * r, y, Mathf.Sin(a) * r);
                board.Quad(P(a0, 0.09f, 0.05f), P(a1, 0.09f, 0.05f), P(a1, 0.43f, 0.03f), P(a0, 0.43f, 0.03f), paint);
                Mesh(Part.Iron).Quad(P(a0, 0.42f, 0.04f), P(a1, 0.42f, 0.04f), P(a1, 0.455f, 0.0f), P(a0, 0.455f, 0.0f), Plain);
            }

            Mesh(Part.Iron).Lathe(new Vector3(0f, 0.04f, 0f), new[] { new Vector2(0.12f, 0f), new Vector2(0.09f, 0.02f), new Vector2(0.07f, 0.07f), new Vector2(0.01f, 0.1f) }, 12, Plain);
            _place = place;
        }

        private void Banner(Vector3 top, Vector3 along, float width, float drop, bool red)
        {
            Color32 cloth = red ? Dyed(0.62f, 0.09f, 0.07f, 0.1f) : Dyed(0.12f, 0.2f, 0.33f, 0.1f), trim = Dyed(0.85f, 0.68f, 0.32f, 0.1f);
            Vector3 face = Vector3.Cross(along, Vector3.up).normalized;
            Vector3 P(float u, float v) => top + along * ((u - 0.5f) * width) + Vector3.down * (v * drop - (v > 0.99f ? Mathf.Abs(u - 0.5f) * -0.7f : 0f)) + face * (0.05f * Mathf.Sin(u * 9f + v * 2.5f) * v);
            Color32 Paint(float u, float v) => u < 0.09f || u > 0.91f || v > 0.93f ? trim : cloth;
            Mesh(Part.Wool).Surface(12, 12, P, Paint);
            Mesh(Part.Wool).Surface(12, 12, P, Paint, true);
            Mesh(Part.Wood).Log(top - along * (width * 0.6f), top + along * (width * 0.6f), 0.035f, 0.035f, 8, Tone(0.8f));
        }

        // ------------------------------------------------------------------ fire and smoke

        private void TorchStand(Vector3 foot, bool light)
        {
            foreach (float a in new[] { 0f, 120f, 240f })
            {
                Vector3 way = Quaternion.Euler(0f, a, 0f) * Vector3.forward;
                Mesh(Part.Iron).Log(foot + way * 0.42f + Vector3.down * 0.1f, foot + Vector3.up * 1.15f - way * 0.05f, 0.025f, 0.022f, 6, Plain);
            }

            Mesh(Part.Iron).Lathe(foot + Vector3.up * 1f, new[] { new Vector2(0.1f, 0f), new Vector2(0.27f, 0.1f), new Vector2(0.33f, 0.26f), new Vector2(0.29f, 0.26f), new Vector2(0.05f, 0.14f) }, 14, Plain);
            for (int i = 0; i < 4; i++)
            {
                Vector3 way = Quaternion.Euler(0f, i * 45f + 10f, 0f) * Vector3.forward * 0.24f;
                Mesh(Part.Bark).Log(foot + Vector3.up * 1.2f - way, foot + Vector3.up * 1.32f + way, 0.045f, 0.04f, 6, Tone(0.4f, 0.1f, 0f));
            }

            Solid(SurfaceKind.Metal).Box(foot + new Vector3(-0.22f, 0f, -0.22f), foot + new Vector3(0.22f, 1.25f, 0.22f), Plain);
            Fire(_place.MultiplyPoint3x4(foot + Vector3.up * 1.3f), 0.26f, light, 9f);
        }

        /// <summary>Flames at a place in the town's space, with a flickering light if asked.</summary>
        private void Fire(Vector3 position, float radius, bool light, float reach)
        {
            GameObject go = Child("Fire");
            go.transform.localPosition = position;
            go.transform.localRotation = Quaternion.Euler(-90f, 0f, 0f);
            ParticleSystem system = Particles(go, fireMaterial, 60);
            ParticleSystem.MainModule main = system.main;
            main.startLifetime = new ParticleSystem.MinMaxCurve(0.45f, 0.9f);
            main.startSpeed = new ParticleSystem.MinMaxCurve(0.5f, 1.3f);
            main.startSize = new ParticleSystem.MinMaxCurve(radius * 0.7f, radius * 1.4f);
            main.startColor = new ParticleSystem.MinMaxGradient(new Color(1f, 0.55f, 0.12f, 0.9f), new Color(1f, 0.82f, 0.35f, 0.9f));
            main.gravityModifier = -0.15f;
            ParticleSystem.EmissionModule emission = system.emission;
            emission.rateOverTime = 36f;
            ParticleSystem.ShapeModule shape = system.shape;
            shape.shapeType = ParticleSystemShapeType.Cone;
            shape.angle = 8f;
            shape.radius = radius * 0.6f;
            Fade(system, new Color(1f, 0.85f, 0.4f), new Color(1f, 0.35f, 0.08f), 0.9f);
            ParticleSystem.SizeOverLifetimeModule size = system.sizeOverLifetime;
            size.enabled = true;
            size.size = new ParticleSystem.MinMaxCurve(1f, AnimationCurve.Linear(0f, 1f, 1f, 0.3f));
            Play(system);
            if (!light)
            {
                return;
            }

            GameObject lamp = Child("FireLight");
            lamp.transform.localPosition = position + Vector3.up * 0.55f;
            var glow = lamp.AddComponent<Light>();
            glow.type = LightType.Point;
            glow.color = new Color(1f, 0.6f, 0.27f);
            glow.range = reach;
            glow.intensity = 1.8f;
            glow.shadows = LightShadows.None;
            lamp.AddComponent<FireFlicker>();
            _lights.Add(glow);
        }

        /// <summary>A plume that leans with the wind and thins out over the roofs.</summary>
        private void Smoke(Vector3 position, float size)
        {
            GameObject go = Child("Smoke");
            go.transform.localPosition = position;
            go.transform.localRotation = Quaternion.Euler(-90f, 0f, 0f);
            ParticleSystem system = Particles(go, smokeMaterial, 60);
            ParticleSystem.MainModule main = system.main;
            main.prewarm = true;
            main.duration = 11f;
            main.startLifetime = new ParticleSystem.MinMaxCurve(8f, 11f);
            main.startSpeed = new ParticleSystem.MinMaxCurve(0.7f, 1f);
            main.startSize = new ParticleSystem.MinMaxCurve(0.7f * size, 1.1f * size);
            main.startRotation = new ParticleSystem.MinMaxCurve(0f, Mathf.PI * 2f);
            main.startColor = new ParticleSystem.MinMaxGradient(new Color(0.62f, 0.64f, 0.68f, 0.2f), new Color(0.78f, 0.79f, 0.82f, 0.28f));
            ParticleSystem.EmissionModule emission = system.emission;
            emission.rateOverTime = 4.5f;
            ParticleSystem.ShapeModule shape = system.shape;
            shape.shapeType = ParticleSystemShapeType.Cone;
            shape.angle = 5f;
            shape.radius = 0.18f * size;
            ParticleSystem.VelocityOverLifetimeModule wind = system.velocityOverLifetime;
            wind.enabled = true;
            wind.space = ParticleSystemSimulationSpace.World;
            wind.x = new ParticleSystem.MinMaxCurve(1f, AnimationCurve.EaseInOut(0f, 0.1f, 1f, 0.9f));
            wind.y = new ParticleSystem.MinMaxCurve(1f, AnimationCurve.Linear(0f, 0.1f, 1f, 0f));
            wind.z = new ParticleSystem.MinMaxCurve(1f, AnimationCurve.EaseInOut(0f, 0.05f, 1f, 0.4f));
            ParticleSystem.SizeOverLifetimeModule grow = system.sizeOverLifetime;
            grow.enabled = true;
            grow.size = new ParticleSystem.MinMaxCurve(1f, AnimationCurve.Linear(0f, 0.6f, 1f, 4.2f));
            Fade(system, Color.white, Color.white, 1f);
            Play(system);
        }

        private ParticleSystem Particles(GameObject go, Material material, int most)
        {
            var system = go.AddComponent<ParticleSystem>();
            system.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
            system.useAutoRandomSeed = false;
            system.randomSeed = (uint)_random.Next(1, 100000);
            ParticleSystem.MainModule main = system.main;
            main.loop = true;
            main.duration = 1f;
            main.simulationSpace = ParticleSystemSimulationSpace.World;
            main.maxParticles = most;
            var shown = go.GetComponent<ParticleSystemRenderer>();
            shown.sharedMaterial = material;
            shown.shadowCastingMode = ShadowCastingMode.Off;
            shown.receiveShadows = false;
            return system;
        }

        private static void Fade(ParticleSystem system, Color first, Color last, float alpha)
        {
            ParticleSystem.ColorOverLifetimeModule colour = system.colorOverLifetime;
            colour.enabled = true;
            var gradient = new Gradient();
            gradient.SetKeys(new[] { new GradientColorKey(first, 0f), new GradientColorKey(last, 0.7f) },
                new[] { new GradientAlphaKey(0f, 0f), new GradientAlphaKey(alpha, 0.15f), new GradientAlphaKey(0f, 1f) });
            colour.color = gradient;
        }

        private static void Play(ParticleSystem system)
        {
            if (Application.isPlaying)
            {
                system.Play();
            }
        }

        // ------------------------------------------------------------------ the market

        /// <summary>Where the stalls stand round the square, degrees from east towards north.</summary>
        public static readonly float[] StallAngles = { 32f, 52f, 98f, 122f, 176f, 224f, 262f, 316f, 344f };

        public float StallRadius => HasRing ? 16.6f : 14.2f;

        /// <summary>Stalls round the edge of the square; the middle stays free.</summary>
        private void BuildMarket()
        {
            int n = 0;
            foreach (float angle in StallAngles)
            {
                float a = angle * Mathf.Deg2Rad, r = StallRadius;
                Stall(Mathf.Cos(a) * r, Mathf.Sin(a) * r, 270f - angle, n++);
            }

            Cart(20.5f, -8.5f, 75f);
            Cart(-14f, -14.5f, 200f);
            Well(-13f, 5.2f);
            At(9f, 16.5f, 0f);
            TorchStand(Vector3.zero, true);
            At(-15f, -8.5f, 0f);
            TorchStand(Vector3.zero, true);
            RuneStone(-13.5f, 13f, 140f);
            At(17.5f, 13f, 20f);
            Within(Vector3.zero, 0f, () =>
            {
                Barrel(new Vector3(0f, 0f, 0f), 1f);
                Barrel(new Vector3(0.75f, 0f, 0.15f), 0.9f);
                Barrel(new Vector3(0.3f, 0f, 0.8f), 1.05f);
                Sack(new Vector3(-0.7f, 0f, 0.3f), 1f);
                Sack(new Vector3(-0.6f, 0f, -0.35f), 0.9f);
            });
        }

        private void Stall(float x, float z, float yaw, int kind)
        {
            // The counter faces local +Z, towards the square.
            At(x, z, yaw);
            const float w = 3.2f, d = 2.1f;
            Color32 a = (kind % 3) switch { 0 => Dyed(0.66f, 0.14f, 0.1f, 0.7f), 1 => Dyed(0.8f, 0.72f, 0.56f, 0.7f), _ => Dyed(0.26f, 0.34f, 0.4f, 0.7f) };
            Color32 b = Dyed(0.86f, 0.8f, 0.68f, 0.7f);
            foreach (float px in new[] { -w * 0.5f, w * 0.5f })
            {
                Mesh(Part.Wood).Log(new Vector3(px, -0.3f, d * 0.5f), new Vector3(px, 2.25f, d * 0.5f), 0.055f, 0.05f, 7, Tone(1f));
                Mesh(Part.Wood).Log(new Vector3(px, -0.3f, -d * 0.5f), new Vector3(px, 2.75f, -d * 0.5f), 0.055f, 0.05f, 7, Tone(1f));
                Mesh(Part.Wood).Log(new Vector3(px, 2.72f, -d * 0.5f - 0.2f), new Vector3(px, 2.12f, d * 0.5f + 0.35f), 0.045f, 0.04f, 7, Tone(1f));
                Solid().Box(new Vector3(px - 0.06f, 0f, d * 0.5f - 0.06f), new Vector3(px + 0.06f, 2.2f, d * 0.5f + 0.06f), Plain);
                Solid().Box(new Vector3(px - 0.06f, 0f, -d * 0.5f - 0.06f), new Vector3(px + 0.06f, 2.7f, -d * 0.5f + 0.06f), Plain);
            }

            // The awning sags between its poles, with a hem hanging down in front.
            Vector3 Cloth(float u, float v)
            {
                float sag = 0.16f * Mathf.Sin(u * Mathf.PI) * Mathf.Sin(Mathf.Min(1f, v * 1.1f) * Mathf.PI) + 0.035f * Mathf.Sin(u * 21f);
                return v < 0.9f
                    ? new Vector3((u - 0.5f) * (w + 0.35f), Mathf.Lerp(2.78f, 2.18f, v / 0.9f) - sag, Mathf.Lerp(-d * 0.5f - 0.2f, d * 0.5f + 0.38f, v / 0.9f))
                    : new Vector3((u - 0.5f) * (w + 0.35f), 2.18f - (v - 0.9f) * 2.6f - 0.03f * Mathf.Cos(u * 21f), d * 0.5f + 0.4f + 0.02f * Mathf.Sin(u * 21f));
            }

            Color32 Stripe(float u, float v) => kind % 3 == 1 || Mathf.FloorToInt(u * 7.999f) % 2 == 0 ? a : b;
            Mesh(Part.Wool).Surface(24, 10, Cloth, Stripe, false);
            Mesh(Part.Wool).Surface(24, 10, (u, v) => Cloth(u, v) + Vector3.down * 0.012f, (u, v) => { Color32 c = Stripe(u, v); c.a = 0; return c; }, true);

            Mesh(Part.Planks).Beam(new Vector3(-w * 0.5f, 0.86f, d * 0.32f), new Vector3(w * 0.5f, 0.86f, d * 0.32f), 0.75f, 0.06f, Vector3.up, Tone(1.2f, 0.1f, 0.3f), Next(0f, 4f));
            Mesh(Part.Planks).Beam(new Vector3(-w * 0.5f + 0.05f, 0.45f, d * 0.32f + 0.3f), new Vector3(w * 0.5f - 0.05f, 0.45f, d * 0.32f + 0.3f), 0.78f, 0.04f, Vector3.forward, Tone(1f, 0.1f, 0.3f), Next(0f, 4f));
            Solid().Box(new Vector3(-w * 0.5f, 0f, d * 0.32f - 0.37f), new Vector3(w * 0.5f, 0.9f, d * 0.32f + 0.37f), Plain);
            Vector3 On(int i, int of) => new Vector3(Mathf.Lerp(-w * 0.42f, w * 0.42f, (i + 0.5f) / of), 0.89f, d * 0.32f + Next(-0.1f, 0.12f));
            switch (kind % 4)
            {
                case 0: // furs and cloth
                    for (int i = 0; i < 5; i++)
                    {
                        Vector3 p = On(i, 5);
                        // Bolts of cloth in the dyes they had, and rolled furs.
                        for (int k = 0; k < 3; k++)
                        {
                            Color32 dye = _random.Next(5) switch
                            {
                                0 => Dyed(0.4f, 0.13f, 0.09f, 0f), 1 => Dyed(0.2f, 0.25f, 0.32f, 0f), 2 => Dyed(0.52f, 0.43f, 0.3f, 0f), 3 => Dyed(0.26f, 0.18f, 0.12f, 0f),
                                _ => Dyed(0.3f, 0.31f, 0.2f, 0f),
                            };
                            float at = k == 2 ? 0f : -0.1f + k * 0.2f, y = k == 2 ? 0.25f : 0.09f, r = Next(0.07f, 0.09f);
                            Mesh(Part.Wool).Log(p + new Vector3(at, y, -0.27f), p + new Vector3(at + Next(-0.03f, 0.03f), y, 0.27f), r, r, 14, dye, Next(0f, 3f));
                        }
                    }

                    break;
                case 1: // pots
                    for (int i = 0; i < 9; i++)
                    {
                        Mesh(Part.Wool).Lathe(On(i, 9), new[] { new Vector2(0.07f, 0f), new Vector2(0.14f, 0.1f), new Vector2(0.13f, 0.2f), new Vector2(0.07f, 0.27f), new Vector2(0.09f, 0.31f), new Vector2(0.06f, 0.3f), new Vector2(0.01f, 0.1f) }.Scaled(Next(0.7f, 1.15f)), 12,
                            Dyed(Next(0.4f, 0.62f), Next(0.24f, 0.36f), 0.2f, 0f));
                    }

                    break;
                case 2: // bread, cheese, apples
                    for (int i = 0; i < 4; i++)
                    {
                        Vector3 p = On(i, 4);
                        Crate(p + Vector3.down * 0.02f, Next(-8f, 8f), 0.55f, 0.16f, 0.4f, true);
                        for (int k = 0; k < 7; k++)
                        {
                            Color32 food = i % 2 == 0 ? Dyed(0.72f, 0.42f, 0.17f, 0f) : Dyed(0.62f, 0.14f, 0.08f, 0f);
                            Mesh(Part.Wool).Stone(p + new Vector3(Next(-0.2f, 0.2f), 0.1f + k * 0.012f, Next(-0.13f, 0.13f)), Vector3.one * Next(0.05f, 0.085f), k, food, 5, 0.15f);
                        }
                    }

                    break;
                default: // fish
                    for (int i = 0; i < 12; i++)
                    {
                        Vector3 p = On(i, 12);
                        Mesh(Part.Iron).Stone(p + Vector3.up * 0.04f, new Vector3(0.05f, 0.04f, Next(0.17f, 0.26f)), i, Dyed(1.5f, 1.6f, 1.7f, 0f), 5, 0.1f);
                    }

                    break;
            }

            Crate(new Vector3(-w * 0.5f - 0.5f, 0f, -0.1f), Next(-15f, 15f), 0.7f, 0.5f, 0.55f, kind % 2 == 0);
            if (kind % 2 == 0)
            {
                Barrel(new Vector3(w * 0.5f + 0.55f, 0f, 0.2f), 0.9f);
            }
            else
            {
                Sack(new Vector3(w * 0.5f + 0.5f, 0f, 0.1f), 1f);
                Sack(new Vector3(w * 0.5f + 0.6f, 0f, -0.5f), 0.85f);
            }
        }

        private void Cart(float x, float z, float yaw)
        {
            At(x, z, yaw);
            const float bed = 0.72f, half = 1.15f, wide = 0.55f;
            Mesh(Part.Planks).Beam(new Vector3(-half, bed, 0f), new Vector3(half, bed, 0f), wide * 2f, 0.06f, Vector3.up, Tone(1.1f, 0.1f, 0.8f), 1f);
            foreach (float side in new[] { -1f, 1f })
            {
                Mesh(Part.Planks).Beam(new Vector3(-half, bed + 0.2f, side * wide), new Vector3(half, bed + 0.24f, side * (wide + 0.05f)), 0.4f, 0.04f, Vector3.forward, Tone(1.1f, 0.1f, 0.4f), 2f);
                Mesh(Part.Wood).Beam(new Vector3(-half, bed - 0.07f, side * 0.35f), new Vector3(half + 1.7f, bed - 0.32f, side * 0.38f), 0.09f, 0.09f, Vector3.up, Tone(0.9f));
                Wheel(new Vector3(-0.1f, 0.52f, side * (wide + 0.17f)), 0.54f);
            }

            Mesh(Part.Wood).Log(new Vector3(-0.1f, 0.52f, -wide - 0.25f), new Vector3(-0.1f, 0.52f, wide + 0.25f), 0.05f, 0.05f, 8, Tone(0.8f));
            float noise = Next(0f, 99f);
            Mesh(Part.Thatch).Surface(12, 8, (u, v) => new Vector3(Mathf.Lerp(-half, half, u), bed + 0.05f + (0.5f + 0.35f * L.Noise(u * 3f, v * 2f, 0.6f, noise)) * Mathf.Sqrt(Mathf.Sin(u * 3.1f + 0.02f)) * Mathf.Sin(v * 3.1f + 0.02f), Mathf.Lerp(-wide, wide, v)), (_, __) => Tone(0.85f, 0f, 0.7f));
            Solid().Box(new Vector3(-half, 0.3f, -wide - 0.2f), new Vector3(half, bed + 0.5f, wide + 0.2f), Plain);
        }

        private void Wheel(Vector3 hub, float radius)
        {
            const int parts = 14;
            Color32 tone = Tone(0.95f, 0.05f, 0.5f);
            for (int i = 0; i < parts; i++)
            {
                float a0 = i * Mathf.PI * 2f / parts, a1 = (i + 1.05f) * Mathf.PI * 2f / parts;
                Vector3 p0 = hub + new Vector3(Mathf.Cos(a0), Mathf.Sin(a0), 0f) * radius, p1 = hub + new Vector3(Mathf.Cos(a1), Mathf.Sin(a1), 0f) * radius;
                Mesh(Part.Wood).Beam(p0, p1, 0.07f, 0.08f, Vector3.forward, tone);
                if (i % 2 == 0)
                {
                    Mesh(Part.Wood).Beam(hub, p0, 0.045f, 0.04f, Vector3.forward, tone);
                }
            }

            Mesh(Part.Wood).Log(hub + Vector3.back * 0.1f, hub + Vector3.forward * 0.1f, 0.1f, 0.1f, 10, tone);
        }

        private void Well(float x, float z)
        {
            At(x, z, 20f);
            for (int r = 0; r < 4; r++)
            {
                for (int i = 0; i < 11; i++)
                {
                    float a = (i + r % 2 * 0.5f) * Mathf.PI * 2f / 11f;
                    Vector3 p = new Vector3(Mathf.Cos(a), 0f, Mathf.Sin(a)) * 0.85f + Vector3.up * (0.1f + r * 0.23f);
                    Matrix4x4 place = _place;
                    _place = place * Matrix4x4.TRS(p, Quaternion.Euler(0f, -a * Mathf.Rad2Deg, 0f), Vector3.one);
                    Mesh(Part.Rock).Stone(Vector3.zero, new Vector3(0.24f, 0.19f, 0.36f), Next(0f, 90f), Tone(0.75f, 0.2f), 5);
                    _place = place;
                }
            }

            foreach (float side in new[] { -1f, 1f })
            {
                Mesh(Part.Wood).Beam(new Vector3(side * 1f, -0.2f, 0f), new Vector3(side * 1f, 2.3f, 0f), 0.13f, 0.13f, Vector3.forward, Tone(0.9f));
                Mesh(Part.Shingle).Beam(new Vector3(0f, 2.75f, 0f), new Vector3(0f, 2.15f, side * 0.85f), 2.7f, 0.07f, new Vector3(0f, 0.8f, side * 0.6f), Tone(1f));
                Mesh(Part.Snow).Beam(new Vector3(0f, 2.84f, side * 0.02f), new Vector3(0f, 2.32f, side * 0.74f), 2.5f, 0.1f, new Vector3(0f, 0.8f, side * 0.6f), Plain);
            }

            Mesh(Part.Wood).Log(new Vector3(-1.15f, 1.6f, 0f), new Vector3(1.15f, 1.6f, 0f), 0.08f, 0.08f, 9, Tone(1f));
            Mesh(Part.Planks).Lathe(new Vector3(0.1f, 1f, 0f), new[] { new Vector2(0.13f, 0f), new Vector2(0.17f, 0.28f), new Vector2(0.15f, 0.27f), new Vector2(0.01f, 0.05f) }, 12, Tone(1.1f));
            Mesh(Part.Wool).Log(new Vector3(0.1f, 1.27f, 0f), new Vector3(0.1f, 1.55f, 0f), 0.014f, 0.014f, 5, Dyed(0.6f, 0.5f, 0.35f));
            Solid(SurfaceKind.Stone).Log(new Vector3(0f, -0.2f, 0f), new Vector3(0f, 0.95f, 0f), 1.05f, 1.05f, 10, Plain);
        }

        private void RuneStone(float x, float z, float yaw)
        {
            At(x, z, yaw);
            Mesh(Part.Rock).Stone(new Vector3(0f, 0.75f, 0f), new Vector3(0.68f, 1.75f, 0.2f), 4.2f, Tone(0.9f, 0f), 12, 0.42f);
            // A worm biting its tail, with runes down the middle, in worn red paint.
            Color32 red = Dyed(0.62f, 0.14f, 0.1f, 0.15f);
            Vector3 P(float a, float r) => new Vector3(Mathf.Cos(a) * 0.4f * r, 1.15f + Mathf.Sin(a) * 0.72f * r, 0.19f + 0.03f * (1f - r));
            for (int i = 0; i < 26; i++)
            {
                float a0 = i * 0.23f, a1 = (i + 1.1f) * 0.23f;
                Mesh(Part.Wool).Beam(P(a0, 1f), P(a1, 1f), 0.045f, 0.06f, Vector3.forward, red);
            }

            for (int i = 0; i < 6; i++)
            {
                float y = 0.72f + i * 0.17f;
                Mesh(Part.Wool).Beam(new Vector3(-0.09f, y, 0.22f), new Vector3(-0.09f, y + 0.13f, 0.22f), 0.022f, 0.05f, Vector3.forward, red);
                Mesh(Part.Wool).Beam(new Vector3(-0.09f, y + 0.12f, 0.22f), new Vector3(0.05f, y + 0.05f * (i % 3), 0.22f), 0.022f, 0.05f, Vector3.forward, red);
            }

            Solid(SurfaceKind.Stone).Box(new Vector3(-0.65f, 0f, -0.2f), new Vector3(0.65f, 2.2f, 0.2f), Plain);
        }

        // ------------------------------------------------------------------ the ring

        /// <summary>
        /// The duelling ground: hazel posts with ropes between them. The posts and ropes are for the
        /// eye; what holds the fighters is one smooth wall just inside.
        /// </summary>
        private void BuildRing()
        {
            const int posts = 24;
            const float r = L.RingRadius + 0.35f;
            At(Vector3.zero, Quaternion.identity);
            Vector3 P(int i, float y) => new Vector3(Mathf.Cos(i * Mathf.PI * 2f / posts) * r, y, Mathf.Sin(i * Mathf.PI * 2f / posts) * r);
            for (int i = 0; i < posts; i++)
            {
                Mesh(Part.Bark).Log(P(i, -0.3f), P(i, 1.2f) + new Vector3(Next(-0.05f, 0.05f), 0f, Next(-0.05f, 0.05f)), 0.06f, 0.05f, 8, Tone(0.95f), Next(0f, 4f), 0.12f, Tone(1.8f, 0.1f, 0.4f, 0.1f));
                foreach (float y in new[] { 0.55f, 1.02f })
                {
                    Vector3 a = P(i, y), b = P(i + 1, y);
                    for (int k = 0; k < 5; k++)
                    {
                        float t0 = k / 5f, t1 = (k + 1) / 5f;
                        Vector3 Hang(float t) => Vector3.Lerp(a, b, t) + Vector3.down * (0.14f * Mathf.Sin(t * Mathf.PI));
                        Mesh(Part.Wool).Log(Hang(t0), Hang(t1), 0.017f, 0.017f, 6, Dyed(0.62f, 0.5f, 0.34f, 0.4f), k);
                    }
                }

                if (i % 6 == 3)
                {
                    Banner(P(i, 3.2f), Vector3.Cross(Vector3.up, P(i, 0f)).normalized, 0.7f, 1.5f, i % 12 == 3);
                    Mesh(Part.Wood).Log(P(i, -0.3f), P(i, 3.4f), 0.05f, 0.04f, 8, Tone(0.9f));
                }
            }

            var wall = new TownMesh();
            for (int i = 0; i < 64; i++)
            {
                float a0 = i * Mathf.PI / 32f, a1 = (i + 1) * Mathf.PI / 32f;
                Fence(wall, new Vector2(Mathf.Cos(a0), Mathf.Sin(a0)) * L.RingRadius, new Vector2(Mathf.Cos(a1), Mathf.Sin(a1)) * L.RingRadius, -1f, 6f);
            }

            Wall("Ring", wall);
        }

        // ------------------------------------------------------------------ smithy and yards

        private void BuildSmithy()
        {
            L.House smithy = L.Smithy;
            At(smithy.Position, smithy.Rotation);
            float half = smithy.Length * 0.5f, deep = smithy.Width * 0.5f, wall = smithy.Wall;
            const float rise = 3.3f, level = 0.8f;
            BoardWall(x => new Vector3(x, 0f, -deep), -half, half, _ => wall, Vector3.back, level, float.NaN);
            BoardWall(z => new Vector3(-half, 0f, z), -deep, deep, z => wall + rise * (1f - Mathf.Abs(z) / deep), Vector3.left, level, float.NaN);
            Solid().Box(new Vector3(-half, -0.3f, -deep - 0.08f), new Vector3(half, wall, -deep + 0.08f), Plain);
            Solid().Box(new Vector3(-half - 0.08f, -0.3f, -deep), new Vector3(-half + 0.08f, wall, deep), Plain);
            foreach (float side in new[] { -1f, 1f })
            {
                foreach (float x in new[] { -half, 0f, half })
                {
                    var foot = new Vector3(x, -0.3f, side * deep);
                    Mesh(Part.Wood).Log(foot, foot + Vector3.up * (wall + 0.3f), 0.15f, 0.13f, 10, Tone(level * 0.9f), Next(0f, 4f));
                    Solid().Box(foot + new Vector3(-0.13f, 0f, -0.13f), foot + new Vector3(0.13f, wall, 0.13f), Plain);
                }

                Mesh(Part.Wood).Beam(new Vector3(-half - 0.3f, wall, side * deep), new Vector3(half + 0.3f, wall, side * deep), 0.2f, 0.22f, Vector3.up, Tone(level * 0.8f));
                Roofing(new Pitch
                {
                    Top = x => new Vector3(x, wall + rise, 0f), Foot = x => new Vector3(x, wall - 0.3f, side * (deep + 0.6f)), Length = half + 0.6f, Snow = 0.13f,
                });
                GableBoards(new Vector3(side * (half + 0.6f), 0f, 0f), side, wall + rise + 0.12f, wall - 0.25f, deep + 0.6f, level, false);
                Mesh(Part.Wood).Beam(new Vector3(side * half, wall, -deep), new Vector3(side * half, wall, deep), 0.2f, 0.22f, Vector3.up, Tone(level * 0.8f));
            }

            RidgeCap(x => new Vector3(x, wall + rise + 0.14f, 0f), half + 0.5f, level);
            SolidRoof(half + 0.6f, deep + 0.6f, wall - 0.3f, wall + rise + 0.1f);

            // Forge, anvil on its block, trough, tools on the wall.
            for (int r = 0; r < 4; r++)
            {
                for (int i = 0; i < 6; i++)
                {
                    foreach (float z in new[] { -0.55f, 0.55f })
                    {
                        Mesh(Part.Rock).Stone(new Vector3(-2.9f + i * 0.33f, 0.12f + r * 0.2f, -1.7f + z), new Vector3(0.2f, 0.13f, 0.2f), Next(0f, 90f), Tone(0.55f, 0.2f, 0f), 4);
                    }
                }
            }

            Mesh(Part.Rock).Box(new Vector3(-3f, 0f, -2.2f), new Vector3(-1.2f, 0.72f, -1.2f), Tone(0.4f, 0f, 0f));
            Solid(SurfaceKind.Stone).Box(new Vector3(-3.1f, 0f, -2.4f), new Vector3(-1.1f, 0.85f, -1f), Plain);
            Fire(_place.MultiplyPoint3x4(new Vector3(-2.1f, 0.8f, -1.7f)), 0.34f, true, 8f);
            Smoke(_place.MultiplyPoint3x4(new Vector3(-2.1f, wall + rise + 0.2f, 0f)), 1f);
            Mesh(Part.Bark).Log(new Vector3(0.4f, -0.1f, -0.6f), new Vector3(0.4f, 0.55f, -0.6f), 0.29f, 0.27f, 12, Tone(0.9f, 0f, 0f), 0f, 0f, Tone(1.6f, 0f, 0f, 0.1f));
            Mesh(Part.Iron).Box(new Vector3(0.22f, 0.55f, -0.7f), new Vector3(0.58f, 0.66f, -0.5f), Plain);
            Mesh(Part.Iron).Box(new Vector3(0.3f, 0.66f, -0.67f), new Vector3(0.5f, 0.76f, -0.53f), Plain);
            Mesh(Part.Iron).Box(new Vector3(0.14f, 0.76f, -0.7f), new Vector3(0.62f, 0.87f, -0.5f), Plain);
            Mesh(Part.Iron).Log(new Vector3(0.62f, 0.82f, -0.6f), new Vector3(0.9f, 0.84f, -0.6f), 0.06f, 0.012f, 8, Plain);
            Solid(SurfaceKind.Metal).Box(new Vector3(0.12f, 0f, -0.85f), new Vector3(0.68f, 0.87f, -0.35f), Plain);
            Table(new Vector3(2.7f, 0f, -deep + 0.55f), 2.6f, 0.7f, false);
            if (smithyWeapons != null && smithyWeapons.Length > 0)
            {
                Mesh(Part.Wood).Beam(new Vector3(1.45f, 2.25f, -deep + 0.06f), new Vector3(3.95f, 2.25f, -deep + 0.06f), 0.08f, 0.05f, Vector3.forward, Tone(1.1f));
                int[] wallOrder = { 0, 1, 2, 1, 0 }; // hand axe, arming sword, longsword, arming sword, hand axe
                for (int i = 0; i < wallOrder.Length; i++)
                {
                    GameObject prefab = smithyWeapons[wallOrder[i] % smithyWeapons.Length];
                    if (prefab == null)
                    {
                        continue;
                    }

                    float x = 1.65f + i * 0.52f;
                    Bounds box = PropDisplay.BoundsOf(prefab);
                    float depth = Mathf.Min(box.size.x, box.size.y) * 0.5f;
                    PropDisplay.PlaceWeaponFromButt(prefab, WeaponProps, _place, new Vector3(x, 2.25f, -deep + 0.11f + depth), Vector3.down, Vector3.forward, cullHeight: 0.01f);
                }

                // A finished sword laid on the workbench, and heavier arms leaning beside it.
                if (smithyWeapons.Length > 1 && smithyWeapons[1] != null)
                {
                    PropDisplay.PlaceWeaponCentered(smithyWeapons[1], WeaponProps, _place, new Vector3(2.65f, 0.815f, -deep + 0.54f), new Vector3(1f, 0f, 0.08f), Vector3.up, restOnSurface: true, cullHeight: 0.01f);
                }

                if (smithyWeapons.Length > 3 && smithyWeapons[3] != null)
                {
                    PropDisplay.PlaceWeaponFromButt(smithyWeapons[3], WeaponProps, _place, new Vector3(0.85f, 0.02f, -deep + 0.38f), new Vector3(0.03f, 1f, -0.15f), Vector3.forward, cullHeight: 0.01f);
                }

                if (smithyWeapons.Length > 4 && smithyWeapons[4] != null)
                {
                    PropDisplay.PlaceWeaponFromButt(smithyWeapons[4], WeaponProps, _place, new Vector3(1.18f, 0.02f, -deep + 0.36f), new Vector3(-0.02f, 1f, -0.14f), Vector3.forward, cullHeight: 0.01f);
                }
            }
            else
            {
                for (int i = 0; i < 6; i++)
                {
                    float x = 1.6f + i * 0.42f;
                    Mesh(Part.Wood).Log(new Vector3(x, 1.35f, -deep + 0.12f), new Vector3(x, 1.95f, -deep + 0.12f), 0.018f, 0.018f, 6, Tone(1.3f));
                    Mesh(Part.Iron).Box(new Vector3(x - 0.09f, 1.92f, -deep + 0.08f), new Vector3(x + 0.09f, 2f, -deep + 0.17f), Plain);
                }
            }

            Barrel(new Vector3(-0.7f, 0f, -deep + 0.6f), 1f);
        }

        /// <summary>Hay, wood, fish racks and fences between the houses.</summary>
        private void BuildYards()
        {
            foreach ((float x, float z) in new[] { (-60f, 34f), (-80f, -4f), (-78f, 24f), (34f, 52f), (60f, 48f), (-46f, -28f), (66f, 20f), (-8f, 26f) })
            {
                Haystack(x, z, Next(0.8f, 1.2f));
            }

            foreach ((float x, float z, float yaw) in new[] { (-6f, -46f, 20f), (-14f, -40f, 60f), (22f, -40f, -25f), (54f, -34f, 5f), (62f, -30f, 10f), (90f, 44f, 70f) })
            {
                FishRack(x, z, yaw);
            }

            foreach ((float x, float z, float yaw, float length) in new[] { (-28f, -28f, 40f, 4f), (36f, 18f, 130f, 3.5f), (-44f, 38f, 90f, 4f), (12f, 47f, -10f, 3f), (76f, 10f, 80f, 4f), (-70f, -30f, 110f, 3.5f), (-10f, 42f, 100f, 3f) })
            {
                At(x, z, yaw);
                FirewoodStack(Vector3.zero, Quaternion.identity, length, 1.3f);
            }

            FenceLoop(new Vector2(-73f, 8f), 7.5f, 5.5f, 15f);
            FenceLoop(new Vector2(-46f, -58f), 6f, 5f, -20f);
            FenceLoop(new Vector2(32f, 66f), 7f, 5f, 80f);
            FenceLoop(new Vector2(92f, -6f), 8f, 6.5f, 10f);
            FenceLoop(new Vector2(-66f, 64f), 7f, 5.5f, 40f);
            FenceLoop(new Vector2(-18f, 74f), 6f, 4.5f, -10f);
            Sledge(-24f, 3f, 80f);
            Sledge(38f, 10f, 10f);
            Sledge(12f, 40f, 150f);
        }

        private void Haystack(float x, float z, float size)
        {
            if (!L.Free(x, z, 1.6f))
            {
                return;
            }

            At(x, z, Next(0f, 360f), 0.1f, size);
            Mesh(Part.Thatch).Lathe(Vector3.zero, new[] { new Vector2(1.35f, 0f), new Vector2(1.55f, 0.6f), new Vector2(1.45f, 1.2f), new Vector2(1.05f, 1.8f), new Vector2(0.5f, 2.3f), new Vector2(0.08f, 2.55f) }, 18, Tone(0.85f, 0.1f, 0.9f));
            Mesh(Part.Snow).Lathe(new Vector3(0f, 0.12f, 0f), new[] { new Vector2(1.2f, 1.42f), new Vector2(1.15f, 1.7f), new Vector2(0.72f, 2.17f), new Vector2(0.3f, 2.5f), new Vector2(0.02f, 2.6f) }, 18, Plain);
            Mesh(Part.Wood).Log(Vector3.zero, Vector3.up * 3.1f, 0.05f, 0.04f, 7, Tone(1f));
            Solid(SurfaceKind.Straw).Log(Vector3.zero, Vector3.up * 1.9f, 1.4f, 0.9f, 9, Plain);
        }

        private void FishRack(float x, float z, float yaw)
        {
            At(x, z, yaw);
            const float half = 2.2f, high = 2f;
            foreach (float px in new[] { -half, half })
            {
                foreach (float side in new[] { -1f, 1f })
                {
                    Mesh(Part.Bark).Log(new Vector3(px, -0.3f, side * 0.75f), new Vector3(px, high + 0.25f, -side * 0.1f), 0.05f, 0.035f, 7, Tone(1f));
                }

                Solid().Box(new Vector3(px - 0.08f, 0f, -0.5f), new Vector3(px + 0.08f, high, 0.5f), Plain);
            }

            foreach (float y in new[] { high, high - 0.75f })
            {
                float off = y < high ? 0.27f : 0f;
                foreach (float side in y < high ? new[] { -1f, 1f } : new[] { 0f })
                {
                    Mesh(Part.Bark).Log(new Vector3(-half - 0.3f, y, side * off), new Vector3(half + 0.3f, y, side * off), 0.03f, 0.025f, 7, Tone(1f));
                    for (int i = 0; i < 13; i++)
                    {
                        var p = new Vector3(Mathf.Lerp(-half + 0.15f, half - 0.15f, i / 12f), y - 0.27f, side * off);
                        Mesh(Part.Wool).Stone(p, new Vector3(0.055f, Next(0.2f, 0.27f), 0.018f), i, Dyed(Next(0.6f, 0.8f), 0.62f, 0.5f, 0.2f), 4, 0.2f);
                    }
                }
            }
        }

        private void FenceLoop(Vector2 centre, float a, float b, float yaw)
        {
            Quaternion turned = Quaternion.Euler(0f, yaw, 0f);
            const int posts = 22;
            Vector3 P(int i)
            {
                float t = i * Mathf.PI * 2f / posts;
                float square = 1f / Mathf.Pow(Mathf.Pow(Mathf.Abs(Mathf.Cos(t)), 3f) + Mathf.Pow(Mathf.Abs(Mathf.Sin(t)), 3f), 1f / 3f);
                Vector3 p = turned * new Vector3(Mathf.Cos(t) * a * square, 0f, Mathf.Sin(t) * b * square) + new Vector3(centre.x, 0f, centre.y);
                p.y = L.Height(p.x, p.z);
                return p;
            }

            At(new Vector3(centre.x, 0f, centre.y), Quaternion.identity);
            _place = Matrix4x4.identity;
            for (int i = 0; i < posts; i++)
            {
                Vector3 p = P(i), q = P(i + 1);
                if (!Clear(p) || !Clear((p + q) * 0.5f) || !Clear(q) || i == 4)
                {
                    continue; // the gate, and where a road or a house is in the way
                }

                Mesh(Part.Bark).Log(p + Vector3.down * 0.3f, p + new Vector3(Next(-0.06f, 0.06f), 1.25f, Next(-0.06f, 0.06f)), 0.06f, 0.05f, 7, Tone(0.95f), Next(0f, 4f));
                Mesh(Part.Bark).Log(q + Vector3.down * 0.3f, q + Vector3.up * 1.2f, 0.06f, 0.05f, 7, Tone(0.95f), Next(0f, 4f));
                foreach (float y in new[] { 0.35f, 0.72f, 1.06f })
                {
                    Mesh(Part.Bark).Log(p + Vector3.up * (y + Next(-0.05f, 0.05f)), q + Vector3.up * (y + Next(-0.05f, 0.05f)), 0.04f, 0.033f, 6, Tone(1f), Next(0f, 4f));
                }

                Solid().Sheet(p, q, q + Vector3.up * 1.15f, p + Vector3.up * 1.15f, Plain);
            }
        }

        private static bool Clear(Vector3 p) => L.Free(p.x, p.z, 0.6f) && L.Inland(p.x, p.z) > 6f;

        private void Sledge(float x, float z, float yaw)
        {
            At(x, z, yaw);
            foreach (float side in new[] { -0.4f, 0.4f })
            {
                Mesh(Part.Wood).Beam(new Vector3(-1.1f, 0.06f, side), new Vector3(0.9f, 0.06f, side), 0.08f, 0.1f, Vector3.up, Tone(1f));
                Mesh(Part.Wood).Beam(new Vector3(0.88f, 0.05f, side), new Vector3(1.4f, 0.5f, side), 0.08f, 0.1f, Vector3.forward, Tone(1f));
                foreach (float px in new[] { -0.9f, 0f, 0.8f })
                {
                    Mesh(Part.Wood).Box(new Vector3(px - 0.04f, 0.08f, side - 0.04f), new Vector3(px + 0.04f, 0.36f, side + 0.04f), Tone(0.9f));
                }
            }

            Mesh(Part.Planks).Beam(new Vector3(-1.1f, 0.38f, 0f), new Vector3(1f, 0.38f, 0f), 0.95f, 0.05f, Vector3.up, Tone(1.1f, 0.1f, 1f));
            for (int i = 0; i < 3; i++)
            {
                Mesh(Part.Bark).Log(new Vector3(-1.3f, 0.53f + (i == 2 ? 0.22f : 0f), i == 2 ? 0f : -0.16f + i * 0.32f), new Vector3(1f, 0.53f + (i == 2 ? 0.22f : 0f), i == 2 ? 0f : -0.16f + i * 0.32f), 0.14f, 0.12f, 9, Tone(1f), i, 0f, Tone(1.7f, 0.1f, 0f, 0.1f));
            }

            Solid().Box(new Vector3(-1.2f, 0f, -0.5f), new Vector3(1.1f, 0.75f, 0.5f), Plain);
        }

        // ------------------------------------------------------------------ the palisade

        private void BuildPalisade()
        {
            Vector2[] line = L.Palisade;
            for (int k = 1; k < line.Length; k++)
            {
                Vector2 a = line[k - 1], b = line[k];
                float length = Vector2.Distance(a, b);
                int logs = Mathf.RoundToInt(length / 0.42f);
                Vector2 way = (b - a) / length;
                for (int i = 0; i < logs; i++)
                {
                    Vector2 p = Vector2.Lerp(a, b, (i + 0.5f) / logs);
                    if (NearGate(p) < 2.6f)
                    {
                        continue;
                    }

                    At(p.x, p.y, Mathf.Atan2(-way.y, way.x) * Mathf.Rad2Deg, 0.5f);
                    float top = 3.9f + Next(-0.22f, 0.25f);
                    var lean = new Vector3(Next(-0.04f, 0.04f), top, Next(-0.05f, 0.05f));
                    Mesh(Part.Bark).Log(new Vector3(0f, 0f, Next(-0.04f, 0.04f)), lean, Next(0.19f, 0.225f), Next(0.16f, 0.2f), 8, Tone(0.95f, 0.15f, 0.7f), Next(0f, 9f), 0.45f, Tone(1.5f, 0.15f, 0.9f, 0.08f));
                }

                // Rails on the inner side, a drift at the foot, and one flat face to walk against.
                int steps = Mathf.CeilToInt(length / 4f);
                for (int i = 0; i < steps; i++)
                {
                    Vector2 p = Vector2.Lerp(a, b, (float)i / steps), q = Vector2.Lerp(a, b, (i + 1f) / steps), m = (p + q) * 0.5f;
                    if (NearGate(m) < 4.2f)
                    {
                        continue;
                    }

                    At(new Vector3(m.x, 0f, m.y), Quaternion.identity);
                    _place = Matrix4x4.identity;
                    var inward = new Vector2(way.y, -way.x);
                    Vector3 In(Vector2 v, float y, float off) => new Vector3(v.x + inward.x * off, L.Height(v.x, v.y) + y, v.y + inward.y * off);
                    foreach (float y in new[] { 1f, 2.7f })
                    {
                        Mesh(Part.Wood).Beam(In(p, y, 0.27f), In(q, y, 0.27f), 0.17f, 0.13f, Vector3.up, Tone(0.85f), Next(0f, 5f));
                    }

                    Solid().Sheet(In(p, -1f, 0.2f), In(q, -1f, 0.2f), In(q, 3.6f, 0.2f), In(p, 3.6f, 0.2f), Plain);
                    float noise = Next(0f, 300f);
                    foreach (float side in new[] { -1f, 1f })
                    {
                        Mesh(Part.Snow).Surface(8, 3, (u, v) =>
                        {
                            Vector2 at = Vector2.Lerp(p, q, u) + inward * (side * (0.15f + v * 1.3f));
                            return new Vector3(at.x, L.Height(at.x, at.y) + (0.25f + 0.55f * L.Noise(u * 4f, 0f, 1.5f, noise)) * Sq(1f - v) * Mathf.Sin(u * 3f + 0.07f) - 0.05f, at.y);
                        }, (_, __) => Plain, side > 0f);
                    }
                }
            }

            foreach (Vector2 gate in L.Gates)
            {
                Gate(gate);
            }

            foreach ((float x, float z, float yaw) in L.Watchtowers)
            {
                Tower(x, z, yaw);
            }
        }

        private static float NearGate(Vector2 p)
        {
            float nearest = float.PositiveInfinity;
            foreach (Vector2 gate in L.Gates)
            {
                nearest = Mathf.Min(nearest, Vector2.Distance(gate, p));
            }

            return nearest;
        }

        private void Gate(Vector2 at)
        {
            Vector2 way = Vector2.right;
            float best = float.PositiveInfinity;
            for (int k = 1; k < L.Palisade.Length; k++)
            {
                float d = Vector2.Distance(at, (L.Palisade[k] + L.Palisade[k - 1]) * 0.5f);
                if (d < best)
                {
                    best = d;
                    way = (L.Palisade[k] - L.Palisade[k - 1]).normalized;
                }
            }

            At(at.x, at.y, Mathf.Atan2(-way.y, way.x) * Mathf.Rad2Deg);
            foreach (float side in new[] { -1f, 1f })
            {
                Mesh(Part.Bark).Log(new Vector3(side * 2.5f, -0.5f, 0f), new Vector3(side * 2.5f, 5.4f, 0f), 0.34f, 0.29f, 12, Tone(0.95f), Next(0f, 4f), 0f, Tone(1.5f));
                Solid().Box(new Vector3(side * 2.5f - 0.3f, -0.5f, -0.3f), new Vector3(side * 2.5f + 0.3f, 5.2f, 0.3f), Plain);
                // The leaves stand open, inwards.
                Mesh(Part.Planks).Beam(new Vector3(side * 2.2f, 0.12f, -1.15f), new Vector3(side * 2.2f, 3.5f, -1.15f), 2.1f, 0.1f, Vector3.right, Tone(1.1f, 0.1f, 0.4f));
                Solid().Box(new Vector3(side * 2.2f - 0.08f, 0f, -2.2f), new Vector3(side * 2.2f + 0.08f, 3.5f, -0.1f), Plain);
                RoundShield(new Vector3(side * 2.5f, 3.7f, -0.36f), Quaternion.LookRotation(Vector3.back), side > 0f);
            }

            Mesh(Part.Bark).Log(new Vector3(-3.4f, 4.7f, 0f), new Vector3(3.4f, 4.7f, 0f), 0.24f, 0.22f, 10, Tone(0.95f));
            Mesh(Part.Snow).Beam(new Vector3(-3.2f, 4.98f, 0f), new Vector3(3.2f, 4.98f, 0f), 0.34f, 0.16f, Vector3.up, Plain);
        }

        private void Tower(float x, float z, float yaw)
        {
            At(x, z, yaw + 180f, 0.3f); // the ladder before it, on the side it faces
            const float w = 1.6f, deck = 6.2f, roof = 8.6f, level = 0.85f, edge = w + 0.25f, mouth = Ladder.HalfMouth;
            const float rail = Ladder.RailHeight - 0.04f; // the boards end a finger higher
            var plan = new Ladder.Plan { Deck = deck, Rail = edge, Foot = w + 0.98f };
            foreach (float sx in new[] { -1f, 1f })
            {
                foreach (float sz in new[] { -1f, 1f })
                {
                    Mesh(Part.Bark).Log(new Vector3(sx * (w + 0.45f), 0f, sz * (w + 0.45f)), new Vector3(sx * w, roof, sz * w), 0.19f, 0.15f, 9, Tone(0.95f), Next(0f, 5f));
                    Solid().Box(new Vector3(sx * (w + 0.25f) - 0.2f, 0f, sz * (w + 0.25f) - 0.2f), new Vector3(sx * (w + 0.25f) + 0.2f, deck, sz * (w + 0.25f) + 0.2f), Plain);
                    Solid().Box(new Vector3(sx * (w + 0.06f) - 0.16f, deck, sz * (w + 0.06f) - 0.16f), new Vector3(sx * (w + 0.06f) + 0.16f, roof, sz * (w + 0.06f) + 0.16f), Plain);
                }

                foreach ((float y0, float y1) in new[] { (0.7f, 3.2f), (3.4f, 5.9f) })
                {
                    Mesh(Part.Wood).Beam(new Vector3(-w - 0.3f, y0, sx * (w + 0.32f)), new Vector3(w + 0.2f, y1, sx * (w + 0.2f)), 0.13f, 0.1f, Vector3.forward, Tone(level));
                    Mesh(Part.Wood).Beam(new Vector3(w + 0.3f, y0, sx * (w + 0.36f)), new Vector3(-w - 0.2f, y1, sx * (w + 0.24f)), 0.13f, 0.1f, Vector3.forward, Tone(level));
                    Mesh(Part.Wood).Beam(new Vector3(sx * (w + 0.32f), y0, -w - 0.3f), new Vector3(sx * (w + 0.2f), y1, w + 0.2f), 0.13f, 0.1f, Vector3.right, Tone(level));
                }

                // The rail, boarded to the waist, with a gap where the ladder comes up.
                BoardWall(pz => new Vector3(sx * edge, deck, pz), -edge, edge, _ => rail, Vector3.right * sx, level, float.NaN, bottom: -0.1f);
                BoardWall(px => new Vector3(px, deck, -edge), sx > 0f ? mouth + 0.08f : -edge, sx > 0f ? edge : -mouth - 0.08f, _ => rail, Vector3.back, level, float.NaN, bottom: -0.1f);
                Vector3 post = new Vector3(sx * (mouth + Ladder.PostRadius), deck, -edge);
                Mesh(Part.Wood).Beam(post + Vector3.down * 0.3f, post + Vector3.up * Ladder.PostHeight, Ladder.PostRadius * 2f, Ladder.PostRadius * 2f, Vector3.forward, Tone(level));
                float side = sx;
                Roofing(new Pitch
                {
                    Top = px => new Vector3(px, roof + 1.7f, 0f), Foot = px => new Vector3(px, roof - 0.25f, side * (w + 0.75f)), Length = w + 0.7f, Snow = 0.15f,
                });
                Vector3 ridge = new Vector3(0f, roof + 1.7f, 0f), eaves = new Vector3(0f, roof - 0.25f, side * (w + 0.75f));
                Solid().Beam(ridge, eaves, w * 2f + 1.4f, 0.1f, new Vector3(0f, w + 0.75f, side * 1.95f).normalized, Plain); // stops an arrow
                GableBoards(new Vector3(sx * (w + 0.7f), 0f, 0f), sx, roof + 1.8f, roof - 0.2f, w + 0.75f, level, true);
                Vector3 pole = Vector3.right * (sx * Ladder.HalfWidth);
                Mesh(Part.Wood).Log(plan.On(-0.1f) + pole, plan.On(deck + 0.08f) + pole, 0.04f, 0.035f, 7, Tone(1f));
            }

            BoardWall(px => new Vector3(px, deck, edge), -edge, edge, _ => rail, Vector3.forward, level, float.NaN, bottom: -0.1f);
            Mesh(Part.Planks).Box(new Vector3(-edge, deck - 0.12f, -edge), new Vector3(edge, deck, edge), Tone(1f));
            RidgeCap(px => new Vector3(px, roof + 1.84f, 0f), w + 0.6f, level);
            RaiseLadder(plan);
        }

        /// <summary>The rungs of a ladder, what stands in the way, and what makes it one to climb.</summary>
        private void RaiseLadder(Ladder.Plan plan)
        {
            for (int i = 0; i < plan.Rungs; i++)
            {
                Vector3 rung = plan.Rung(i), half = Vector3.right * (Ladder.HalfWidth + 0.03f);
                Mesh(Part.Wood).Log(rung - half, rung + half, Ladder.RungRadius, Ladder.RungRadius, 6, Tone(1f));
            }

            foreach (Ladder.Piece piece in Ladder.Solids(plan))
            {
                Solid().Beam(piece.A, piece.B, piece.Width, piece.Depth, piece.Face, Plain);
            }

            Ladder.Raise(_generated, _place.GetPosition(), _place.rotation, plan);
        }
    }

    internal static class Profiles
    {
        public static Vector2[] Scaled(this Vector2[] profile, float size)
        {
            for (int i = 0; i < profile.Length; i++)
            {
                profile[i] *= size;
            }

            return profile;
        }
    }
}
