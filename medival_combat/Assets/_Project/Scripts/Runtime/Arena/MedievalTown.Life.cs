using System;
using UnityEngine;
using L = MedievalCombat.Arena.MedievalTownLayout;

namespace MedievalCombat.Arena
{
    /// <summary>Gardens, fences and livestock.</summary>
    public sealed partial class MedievalTown
    {
        private void BuildFarmsAndPastures()
        {
            Garden(new Vector3(-25.5f, 0f, -24.5f), 20f, 7.2f, 4.8f);
            Garden(new Vector3(31.5f, 0f, -1.2f), 12f, 5.4f, 4.4f);
            Garden(new Vector3(-33.5f, 0f, 18.5f), -22f, 5.8f, 4.2f);

            // The sheep pen inside the south-east palisade.
            Vector3 a = new Vector3(11.5f, 0f, -33.5f), b = new Vector3(23.5f, 0f, -32.2f), c = new Vector3(24.8f, 0f, -24.5f), d = new Vector3(12.2f, 0f, -25.2f);
            BuildFenceRun(a, b);
            BuildFenceRun(b, c);
            BuildFenceRun(c, d);
            BuildFenceRun(d, a);
            for (int i = 0; i < 9; i++)
            {
                Sheep(new Vector3(13.6f + i % 3 * 3.6f + Next(-0.9f, 0.9f), 0f, -31.6f + i / 3 * 2.4f + Next(-0.6f, 0.6f)), Next(0f, 360f));
            }

            BuildFenceRun(new Vector3(-28f, 0f, -43f), new Vector3(-56f, 0f, -78f));
            BuildFenceRun(new Vector3(34f, 0f, -40f), new Vector3(64f, 0f, -76f));
            BuildFenceRun(new Vector3(-52f, 0f, -20f), new Vector3(-56f, 0f, 16f));

            var cattle = new (float x, float z, float yaw)[]
            {
                (66f, -32f, 40f), (72f, -27f, -25f), (75f, -38f, 120f), (62f, -44f, 80f),
                (74f, 26f, -40f), (80f, 30f, 15f), (76f, 36f, 110f), (85f, 24f, -85f),
            };
            foreach ((float x, float z, float yaw) in cattle)
            {
                if (L.RiverDistance(x, z) > L.RiverHalfWidth + L.BankWidth + 1.5f)
                {
                    Cow(new Vector3(x, Ground(x, z), z), yaw);
                }
            }

            for (int i = 0; i < 9; i++)
            {
                float x = Next(-84f, -62f), z = Next(28f, 52f);
                if (L.RoadGap(x, z) > 1f)
                {
                    Sheep(new Vector3(x, Ground(x, z), z), Next(0f, 360f));
                }
            }
        }
    }
}
