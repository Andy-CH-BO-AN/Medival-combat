using System.Collections.Generic;
using MedievalCombat.AI;
using MedievalCombat.Combat;
using UnityEngine;
using L = MedievalCombat.Arena.TownLayout;

namespace MedievalCombat.Arena
{
    /// <summary>Where the townspeople have something to do: chopping blocks, nets to mend, racks to fill, fires to stand at.</summary>
    public sealed partial class VikingTown
    {
        public readonly struct Workplace
        {
            public readonly Chore Chore;
            /// <summary>In the town's space, at the feet of whoever works here.</summary>
            public readonly Vector3 At;
            public readonly Vector3 Facing;

            public Workplace(Chore chore, Vector3 at, Vector3 facing)
            {
                Chore = chore;
                At = at;
                Facing = facing;
            }
        }

        /// <summary>From the feet to what an axe comes down on: ahead, and to the right.</summary>
        private const float AxeReach = 0.75f, AxeAside = 0.08f;

        private readonly List<Workplace> _workplaces = new List<Workplace>();

        public IReadOnlyList<Workplace> Workplaces => _workplaces;

        /// <summary>Built last: what is random here changes nothing of the rest of the town.</summary>
        private void BuildWorkplaces()
        {
            // By three of the firewood stacks, on the side where there is room.
            ChoppingBlock(-28f, -28f, 40f, -1.9f);
            ChoppingBlock(36f, 18f, 130f, 1.9f);
            ChoppingBlock(12f, 47f, -10f, -1.9f);

            NetRack(-13f, -49f, 25f);
            NetRack(46f, -33f, -10f);

            // At two of the racks where the fish dry.
            Work(Chore.Hang, -6f, -46f, 20f, new Vector3(0.7f, 0f, 0.78f), Vector3.back);
            Work(Chore.Hang, 54f, -34f, 5f, new Vector3(-0.8f, 0f, 0.78f), Vector3.back);

            // Round the braziers on the square, and at the hearth in the hall.
            foreach ((float x, float z, float yaw) in new[] { (9f, 16.5f, 200f), (9f, 16.5f, 310f), (-15f, -8.5f, 30f), (-15f, -8.5f, 140f) })
            {
                Work(Chore.Warm, x, z, yaw, new Vector3(0f, 0f, -1.02f), Vector3.forward);
            }

            Quaternion hall = L.Hall.Rotation;
            _workplaces.Add(new Workplace(Chore.Warm, L.Hall.Position + hall * new Vector3(2f, 0f, 1.45f), hall * Vector3.back));
            _workplaces.Add(new Workplace(Chore.Warm, L.Hall.Position + hall * new Vector3(-2.5f, 0f, -1.45f), hall * Vector3.forward));
            _workplaces.Add(new Workplace(Chore.Hammer, L.Smithy.Position + L.Smithy.Rotation * new Vector3(0.4f, 0f, 0.15f), L.Smithy.Rotation * Vector3.back));
        }

        private void Work(Chore chore, float x, float z, float yaw, Vector3 offset, Vector3 facing)
        {
            Quaternion turned = Quaternion.Euler(0f, yaw, 0f);
            _workplaces.Add(new Workplace(chore, new Vector3(x, 0f, z) + turned * offset, turned * facing));
        }

        /// <summary>A block with a log set up on it before a stack of firewood, and what has been split lying about.</summary>
        private void ChoppingBlock(float x, float z, float yaw, float away)
        {
            Vector3 at = new Vector3(x, 0f, z) + Quaternion.Euler(0f, yaw, 0f) * new Vector3(0.45f, 0f, away);
            At(at.x, at.z, yaw);
            Color32 cut = Tone(1.9f, 0.1f, 0f, 0.12f);
            Mesh(Part.Bark).Log(new Vector3(0f, -0.15f, 0f), new Vector3(0f, 0.42f, 0f), 0.29f, 0.26f, 14, Tone(0.95f, 0.1f, 0.3f), 0f, 0f, cut);
            Mesh(Part.Bark).Log(new Vector3(0.02f, 0.42f, 0.01f), new Vector3(0.03f, 0.72f, 0f), 0.085f, 0.08f, 8, Tone(1f, 0.1f, 0f), 0f, 0f, cut);
            Solid().Log(new Vector3(0f, -0.15f, 0f), new Vector3(0f, 0.42f, 0f), 0.28f, 0.26f, 8, Plain);
            for (int i = 0; i < 9; i++)
            {
                float a = Next(20f, 160f) * Mathf.Deg2Rad, far = Next(0.45f, 1.05f), turn = Next(0f, Mathf.PI);
                var middle = new Vector3(Mathf.Sin(a) * far, 0.05f, Mathf.Cos(a) * far); // not where he stands
                Vector3 half = new Vector3(Mathf.Cos(turn), Next(-0.08f, 0.08f), Mathf.Sin(turn)) * 0.17f;
                Mesh(Part.Bark).Log(middle - half, middle + half, 0.055f, 0.05f, 4, Tone(1.5f, 0.2f, 0.2f, 0.1f), Next(0f, 3f), 0f, cut);
            }

            Work(Chore.Chop, at.x, at.z, yaw, new Vector3(-AxeReach, 0f, AxeAside), Vector3.right);
        }

        /// <summary>A net hung over a pole between two trestles, to be mended.</summary>
        private void NetRack(float x, float z, float yaw)
        {
            At(x, z, yaw);
            const float half = 1.7f, high = 1.85f, low = 0.45f, mesh = 0.2f;
            Color32 pole = Tone(1f), twine = Dyed(0.5f, 0.42f, 0.3f, 0.15f);
            foreach (float side in new[] { -1f, 1f })
            {
                foreach (float leg in new[] { -1f, 1f })
                {
                    Mesh(Part.Bark).Log(new Vector3(side * half, -0.3f, leg * 0.5f), new Vector3(side * half, high + 0.2f, -leg * 0.08f), 0.045f, 0.035f, 7, pole);
                }

                Solid().Box(new Vector3(side * half - 0.07f, 0f, -0.35f), new Vector3(side * half + 0.07f, high, 0.35f), Plain);
            }

            Mesh(Part.Bark).Log(new Vector3(-half - 0.25f, high, 0f), new Vector3(half + 0.25f, high, 0f), 0.035f, 0.03f, 7, pole);

            // Two sets of slanting threads; the net sags between the trestles and swings out a little at its foot.
            Vector3 On(float across, float down)
            {
                float u = Mathf.Clamp01((across + half) / (2f * half)), sag = 0.1f * Mathf.Sin(u * Mathf.PI);
                return new Vector3(across * 0.94f, high - down * (1f + sag) - 0.02f, 0.03f + 0.07f * down * Mathf.Sin(across * 4f) + 0.05f * down);
            }

            const float drop = high - low;
            for (float from = -half - drop; from < half; from += mesh)
            {
                foreach (float way in new[] { 1f, -1f })
                {
                    float start = Mathf.Max(0f, -half - from), end = Mathf.Min(drop, half - from);
                    for (float d = start; d < end - 0.01f; d += 0.47f)
                    {
                        float to = Mathf.Min(d + 0.47f, end);
                        Mesh(Part.Wool).Log(On(way * (from + d), d), On(way * (from + to), to), 0.007f, 0.007f, 3, twine);
                    }
                }
            }

            for (int i = 0; i <= 8; i++)
            {
                Mesh(Part.Wood).Stone(On(Mathf.Lerp(-half, half, i / 8f), drop), new Vector3(0.05f, 0.03f, 0.03f), i, Tone(1.3f), 4, 0.2f); // floats
            }

            Work(Chore.Mend, x, z, yaw, new Vector3(-0.35f, 0f, 0.66f), Vector3.back);
        }
    }
}
