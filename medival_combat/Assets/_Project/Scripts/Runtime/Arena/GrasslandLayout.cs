using System.Collections.Generic;
using UnityEngine;

namespace MedievalCombat.Arena
{
    /// <summary>
    /// The shape of the open field, as plain functions of the place (x, z from the middle, metres):
    /// 400 × 400 m of ground, gently rolling where people ride and fight, with a ring of wooded
    /// hills round it. The same numbers shape the terrain, the grass, the trees and the tests.
    /// </summary>
    public static class GrasslandLayout
    {
        public const float Size = 400f;
        public const float HalfSize = Size * 0.5f;
        /// <summary>Riders and fighters are held inside this (measured with <see cref="Reach"/>).</summary>
        public const float PlayRadius = 168f;
        /// <summary>No point of the field is higher than this (m), and none is below 0.</summary>
        public const float MaxHeight = 32f;

        private const float HillsFrom = 165f;
        private const float HillsFull = 198f;

        public enum PlantKind
        {
            Oak,
            TallOak,
            Bush,
        }

        public readonly struct Plant
        {
            public readonly PlantKind Kind;
            public readonly Vector3 Position;
            public readonly float Yaw;
            public readonly float Scale;

            public Plant(PlantKind kind, Vector3 position, float yaw, float scale)
            {
                Kind = kind;
                Position = position;
                Yaw = yaw;
                Scale = scale;
            }
        }

        /// <summary>
        /// How far out a place is: the distance from the middle, but along a square with round
        /// corners, so that the field uses its corners and still has none to get stuck in.
        /// </summary>
        public static float Reach(float x, float z)
        {
            float a = x * x, b = z * z;
            return Mathf.Sqrt(Mathf.Sqrt(a * a + b * b));
        }

        public static float Height(float x, float z)
        {
            float rolling = 3.2f * Noise(x, z, 95f, 11f) + 0.7f * Noise(x, z, 31f, 37f);
            float rim = Smooth(HillsFrom, HillsFull, Reach(x, z));
            float hills = rim * (11f + 12f * Noise(x, z, 58f, 71f));
            return Mathf.Clamp(rolling + hills, 0f, MaxHeight);
        }

        public static Vector3 OnGround(float x, float z) => new Vector3(x, Height(x, z), z);

        /// <summary>How well grass grows here: 0 on bare earth, 1 at its tallest.</summary>
        public static float Grass(float x, float z)
        {
            float bare = Smooth(0.70f, 0.78f, 0.75f * Noise(x, z, 24f, 113f) + 0.25f * Noise(x, z, 5.5f, 151f));
            return (1f - bare) * Mathf.Lerp(0.55f, 1f, Noise(x, z, 17f, 191f));
        }

        /// <summary>How dry and yellow the grass is: 0 green, 1 straw.</summary>
        public static float Dryness(float x, float z) => (1f - 0.8f * Smooth(150f, 180f, Reach(x, z))) *
            Smooth(0.38f, 0.78f, 0.7f * Noise(x, z, 46f, 223f) + 0.3f * Noise(x, z, 9f, 251f));

        /// <summary>The wood on the hills, and a few trees and bushes out on the field.</summary>
        public static List<Plant> Plants(int seed = 1066)
        {
            var random = new System.Random(seed);
            var plants = new List<Plant>();
            float Range(float from, float to) => Mathf.Lerp(from, to, (float)random.NextDouble());

            void Scatter(int wanted, float from, float to, float apart, System.Func<PlantKind> kind)
            {
                int first = plants.Count;
                for (int tries = wanted * 12; tries > 0 && plants.Count - first < wanted; tries--)
                {
                    float x = Range(-HalfSize + 2f, HalfSize - 2f), z = Range(-HalfSize + 2f, HalfSize - 2f);
                    float reach = Reach(x, z);
                    if (reach < from || reach > to || Crowded(plants, x, z, apart))
                    {
                        continue;
                    }

                    PlantKind k = kind();
                    float scale = k == PlantKind.Bush ? Range(0.8f, 1.6f) * (reach > PlayRadius ? 1.5f : 1f) : Range(0.8f, 1.3f);
                    plants.Add(new Plant(k, OnGround(x, z), Range(0f, 360f), scale));
                }
            }

            PlantKind Tree() => random.NextDouble() < 0.6 ? PlantKind.Oak : PlantKind.TallOak;
            Scatter(16, 55f, 150f, 26f, Tree);
            Scatter(18, 50f, 155f, 9f, () => PlantKind.Bush);
            Scatter(560, 174f, 222f, 5.2f, Tree);
            Scatter(420, 169f, 205f, 2.6f, () => PlantKind.Bush);
            return plants;
        }

        private static bool Crowded(List<Plant> plants, float x, float z, float apart)
        {
            foreach (Plant other in plants)
            {
                float dx = other.Position.x - x, dz = other.Position.z - z;
                if (dx * dx + dz * dz < apart * apart)
                {
                    return true;
                }
            }

            return false;
        }

        /// <summary>Smooth noise from 0 to 1 whose hills are about <paramref name="metres"/> apart.</summary>
        private static float Noise(float x, float z, float metres, float offset) =>
            Mathf.Clamp01(Mathf.PerlinNoise(1000f + offset + x / metres, 1000f + offset * 1.7f + z / metres));

        private static float Smooth(float from, float to, float value)
        {
            float t = Mathf.Clamp01((value - from) / (to - from));
            return t * t * (3f - 2f * t);
        }
    }
}
