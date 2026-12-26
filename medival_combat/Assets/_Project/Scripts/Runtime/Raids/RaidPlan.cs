using System.Collections.Generic;
using MedievalCombat.Arena;
using UnityEngine;

namespace MedievalCombat.Raids
{
    /// <summary>A way into a town, and where those who fall upon it come from.</summary>
    public sealed class Entrance
    {
        public Vector3 Gate;
        /// <summary>From the gate out into the country.</summary>
        public Vector3 Outward;
        /// <summary>Where those who hold it on foot stand across the way in.</summary>
        public Vector3 Inside;
        /// <summary>Where bands gather, as far off as one can go.</summary>
        public Vector3[] From;
    }

    /// <summary>What a raid has to know of a town: its ways in, where the bell hangs and where people hide.</summary>
    public sealed class RaidPlan
    {
        public Bounds Ground;
        public Vector3 Middle;
        public Vector3 Bell;
        public Entrance[] Entrances;
        /// <summary>Where bandits live, far outside.</summary>
        public CampSite Camp;
        /// <summary>Places to hide, the best first, and the way one looks there.</summary>
        public List<(Vector3 at, Vector3 facing)> Refuges;

        public static RaidPlan Of(GameObject town) =>
            town.TryGetComponent(out MedievalTown _) ? MedievalTown() : town.TryGetComponent(out VikingTown _) ? VikingTown() : null;

        private static RaidPlan MedievalTown()
        {
            // Along the roads, as far as the country goes; from the south-east on this side of the river.
            (int gate, Vector2[] from)[] roads =
            {
                (0, new[] { new Vector2(-82f, -112f), new Vector2(-70f, -99f) }),
                (1, new[] { new Vector2(50f, -110f), new Vector2(45f, -92f) }),
                (2, new[] { new Vector2(140f, 16.5f), new Vector2(122f, 17.5f) }),
                (3, new[] { new Vector2(-103f, 93f), new Vector2(-88f, 84f) }),
            };
            var entrances = new List<Entrance>();
            foreach ((int number, Vector2[] from) in roads)
            {
                float theta = MedievalTownLayout.Gates[number].AngleDeg * Mathf.Deg2Rad;
                entrances.Add(new Entrance
                {
                    Gate = MedievalTownLayout.PalisadePoint(theta),
                    Outward = MedievalTownLayout.PalisadeNormal(theta),
                    // Behind the north-west gate stands a house: the way in turns aside before it, to the open ground beside.
                    Inside = number == 3 ? new Vector3(-25.5f, 0f, 27f) : MedievalTownLayout.PalisadePoint(theta, -5f),
                    From = System.Array.ConvertAll(from, p => new Vector3(p.x, MedievalTownLayout.TerrainHeight(p.x, p.y), p.y)),
                });
            }

            // Under the south wall of the church, in rows, looking out.
            Vector3 church = MedievalTownLayout.ChurchCenter;
            Quaternion turned = Quaternion.Euler(0f, 12f, 0f);
            var refuges = new List<(Vector3, Vector3)>();
            for (int i = 0; i < 40; i++)
            {
                Vector3 at = church + turned * new Vector3((i % 8 - 3.5f) * 1.3f, 0f, -4.6f - i / 8 * 1.2f);
                refuges.Add((new Vector3(at.x, 0f, at.z), turned * Vector3.back));
            }

            return new RaidPlan
            {
                Ground = new Bounds(new Vector3(-54f, 5f, -74f), new Vector3(408f, 60f, 448f)),
                Middle = Vector3.zero,
                Camp = CampSite.Medieval,
                Bell = church + turned * new Vector3(-6.85f, 9f, 0f),
                Entrances = entrances.ToArray(),
                Refuges = refuges,
            };
        }

        private static RaidPlan VikingTown()
        {
            static Vector3 At(Vector2 p) => new Vector3(p.x, TownLayout.Height(p.x, p.y), p.y);

            // Out of the woods on both sides of the two roads; behind the houses there is only the sea.
            Vector2[][] from =
            {
                new[] { new Vector2(-145f, -3f), new Vector2(-138f, -34f), new Vector2(-137f, 36f) },
                new[] { new Vector2(-32f, 123f), new Vector2(-60f, 114f), new Vector2(3f, 121f) },
            };
            Vector3[] outward = { Vector3.left, new Vector3(-0.15f, 0f, 1f).normalized };
            var entrances = new List<Entrance>();
            for (int i = 0; i < TownLayout.Gates.Length; i++)
            {
                Vector3 gate = At(TownLayout.Gates[i]);
                entrances.Add(new Entrance { Gate = gate, Outward = outward[i], Inside = gate - outward[i] * 5f, From = System.Array.ConvertAll(from[i], At) });
            }

            // In the mead hall, first in the aisles beside the hearth.
            TownLayout.House hall = TownLayout.Hall;
            float floor = TownLayout.Height(hall.Centre.x, hall.Centre.y);
            var refuges = new List<(Vector3, Vector3)>();
            foreach (float z in new[] { 2f, -2f, 3.4f, -3.4f, 5.4f, -5.4f })
            {
                for (float x = -12f; x <= 11f; x += 1.5f)
                {
                    refuges.Add((hall.Position + Vector3.up * (floor + 0.2f) + hall.Rotation * new Vector3(x, 0f, z), hall.Rotation * Vector3.right));
                }
            }

            return new RaidPlan
            {
                Ground = new Bounds(new Vector3(-86f, 25f, 64f), new Vector3(432f, 100f, 388f)),
                Middle = At(Vector2.zero),
                Camp = CampSite.Viking,
                Bell = hall.Position + Vector3.up * (floor + 9f),
                Entrances = entrances.ToArray(),
                Refuges = refuges,
            };
        }
    }
}
