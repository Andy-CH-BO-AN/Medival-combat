using System.Collections.Generic;
using UnityEngine;
using C = MedievalCombat.Arena.RomanCityLayout;
using L = MedievalCombat.Arena.ColosseumLayout;

namespace MedievalCombat.Arena
{
    /// <summary>
    /// What is under the stands on the day the Germans come, after the real one: behind the arches of the outer wall a
    /// vaulted corridor runs all the way round, and from it eight ways lead straight to the sand. Every arch stands
    /// open but the one behind the Imperial box. (On other days the arches are blind and only the two tunnels go through.)
    /// </summary>
    public sealed partial class Colosseum
    {
        /// <summary>The corridor behind the arches: from here (m from the edge of the sand) out to the back of the arches.</summary>
        public const float RingIn = 31.5f;
        public static float RingOut => L.OuterD - ArcadeDepth;
        /// <summary>Where its vault springs, over the arches and the main gate, and how much higher it is in the middle (m).</summary>
        private const float RingSpring = 6f, RingRise = 0.85f;
        /// <summary>The walls reach up into the vault, and it out over them: no crack between them to see the sky through (m).</summary>
        private const float Overlap = 0.1f, OverTheWalls = 0.04f;
        /// <summary>In the ways from the sand gates the vault stays low until here (m): the floor of a doorway among the seats lies over it.</summary>
        private const float LowUntil = 5.6f;

        /// <summary>The openings through the back of the arches, each with the stretch of wall it stands in (angles), and the stretches that have none.</summary>
        private readonly List<(float theta, ArchLine arch, float from, float to)> _archways = new List<(float theta, ArchLine arch, float from, float to)>();
        private readonly List<(float from, float to)> _blind = new List<(float from, float to)>();

        /// <summary>The angles (degrees) at which a way leads from the corridor straight to the sand: the two tunnels, and then every gate of the sand but the one under the Imperial box.</summary>
        public static IEnumerable<float> WaysToTheSand
        {
            get
            {
                foreach (float degrees in L.ExitTunnelDegrees)
                {
                    yield return degrees;
                }

                foreach (float degrees in OpenGates)
                {
                    if (degrees != ShutGate)
                    {
                        yield return degrees;
                    }
                }
            }
        }

        /// <summary>One can walk round behind the arches.</summary>
        public bool RingOpen => roadsOpen;

        /// <summary>A tunnel or a way to the sand, where there is more room than under the terrace.</summary>
        private static ArchLine HighVault => new ArchLine(L.TunnelHalfWidth * 2f, 0f, 1.95f, 1.3f);

        private static bool IsInTheRing(Vector3 local)
        {
            if (local.y < -0.5f || local.y > RingSpring + RingRise)
            {
                return false;
            }

            C.Locate(local.x, local.z, out _, out float d);
            return d > RingIn - 0.3f && d < L.OuterD;
        }

        private void BuildCorridor()
        {
            if (!roadsOpen)
            {
                return;
            }

            MeshBuilder brick = Mesh(Part.Brick), paving = Mesh(Part.Paving);
            paving.Tint = Color.white * 0.62f;
            Sweep(paving, RingIn - 0.06f, 0.012f, RingOut + 0.06f, 0.012f, Vector2.up);
            paving.Tint = Color.white;
            Sweep(_collision, RingIn - 0.1f, 0.012f, RingOut + 0.1f, 0.012f, Vector2.up);

            // The back of the arches: daylight comes in by them, and falls on the wall across.
            brick.Tint = Color.white * 0.5f;
            foreach ((float theta, ArchLine arch, float from, float to) in _archways)
            {
                WallWithArch(brick, theta, RingOut, from, to, 0f, RingSpring + Overlap, arch, -1f, 8);
                WallWithArch(_collision, theta, RingOut, from, to, 0f, RingSpring, arch, -1f, 4);
            }

            foreach ((float from, float to) in _blind)
            {
                Sweep(brick, RingOut, 0f, RingOut, RingSpring + Overlap, Vector2.left, from, to);
                Sweep(_collision, RingOut, 0f, RingOut, RingSpring, Vector2.left, from, to);
            }

            brick.Tint = Color.white * 0.66f;
            InnerWall(brick);
            brick.Tint = Color.white * 0.46f;
            float middle = (RingIn + RingOut) * 0.5f;
            var vault = new ArchLine(RingOut - RingIn + OverTheWalls * 2f, 0f, RingSpring, RingRise);
            const int steps = 8;
            for (int i = 0; i < steps; i++)
            {
                Vector2 a = vault.Head(i / (float)steps), b = vault.Head((i + 1) / (float)steps), way = new Vector2(0f, vault.Centre) - (a + b) * 0.5f;
                Sweep(brick, middle + a.x, a.y, middle + b.x, b.y, way);
            }

            brick.Tint = Color.white;
            Sweep(_collision, RingIn, RingSpring, RingOut, RingSpring, Vector2.down);
            BuildRibs(vault);
        }

        /// <summary>The wall between the corridor and what lies under the seats, with the mouths of the ways to the sand.</summary>
        private void InnerWall(MeshBuilder wall)
        {
            var mouths = new List<float>();
            foreach (float degrees in WaysToTheSand)
            {
                mouths.Add(degrees * Mathf.Deg2Rad);
            }

            mouths.Sort();
            const float beside = 0.6f;
            ArchLine arch = HighVault;
            for (int i = 0; i < mouths.Count; i++)
            {
                float theta = mouths[i], next = i + 1 < mouths.Count ? mouths[i + 1] : mouths[0] + Mathf.PI * 2f;
                float from = Along(theta, -arch.HalfWidth - beside, RingIn), to = Along(theta, arch.HalfWidth + beside, RingIn), then = Along(next, -arch.HalfWidth - beside, RingIn);
                WallWithArch(wall, theta, RingIn, from, to, 0f, RingSpring + Overlap, arch, 1f);
                WallWithArch(_collision, theta, RingIn, from, to, 0f, RingSpring, arch, 1f, 4);
                Sweep(wall, RingIn, 0f, RingIn, RingSpring + Overlap, Vector2.right, to, then);
                Sweep(_collision, RingIn, 0f, RingIn, RingSpring, Vector2.right, to, then);
                ArchStones(Mesh(Part.Trim), new Bay(L.Point(theta, RingIn), L.Tangent(theta), -L.Normal(theta)), arch, 0f, 0.1f, 0.36f, 11);
            }
        }

        /// <summary>Stone ribs under the vault between the arches, on every third pier, and a torch on the wall below each.</summary>
        private void BuildRibs(ArchLine vault)
        {
            MeshBuilder trim = Mesh(Part.Trim), bronze = Mesh(Part.Bronze);
            const float half = 0.24f, thick = 0.2f;
            float middle = (RingIn + RingOut) * 0.5f;
            var line = new ArchLine(RingOut - RingIn - 0.24f, 0f, RingSpring, RingRise - 0.1f);
            for (int pier = 0; pier < _piers.Length; pier += 3)
            {
                float theta = _piers[pier];
                Vector3 across = L.Normal(theta), along = L.Tangent(theta) * half;
                Vector3 At(Vector2 p) => L.Point(theta, middle) + across * p.x + Vector3.up * p.y;
                trim.Tint = Color.white * 0.6f;
                for (int i = 0; i < 9; i++)
                {
                    Vector3 a = At(line.Head(i / 9f)), b = At(line.Head((i + 1) / 9f)), c = At(line.Head((i + 1) / 9f, thick)), d = At(line.Head(i / 9f, thick));
                    trim.Block(a - along, b - along, c - along, d - along, a + along, b + along, c + along, d + along);
                }

                foreach (float side in new[] { -1f, 1f })
                {
                    float at = side * (vault.HalfWidth - OverTheWalls - 0.06f);
                    if (side > 0f ? !IsAt(L.ExitTunnelDegrees, theta, RingOut) : !IsAtAWay(theta))
                    {
                        trim.Box(At(new Vector2(at, RingSpring * 0.5f)), new Vector3(half * 2f, RingSpring, 0.24f), Quaternion.LookRotation(across));
                    }
                }

                if (!IsAtAWay(theta))
                {
                    Vector3 sconce = At(new Vector2(-vault.HalfWidth + OverTheWalls + 0.34f, 2.1f));
                    bronze.Cylinder(sconce, Vector3.up, 0.04f, 0.12f, 0.24f, 10);
                    bronze.Box(sconce - across * 0.1f + Vector3.up * 0.06f, new Vector3(0.04f, 0.04f, 0.22f), Quaternion.LookRotation(across));
                    Fire(sconce + Vector3.up * 0.28f, 0.2f, false);
                }
            }

            trim.Tint = Color.white;
        }

        /// <summary>The mouth of a way to the sand is here, or hardly beside it.</summary>
        private static bool IsAtAWay(float theta) => IsAt(WaysToTheSand, theta, RingIn);

        private static bool IsAt(IEnumerable<float> ways, float theta, float d)
        {
            foreach (float degrees in ways)
            {
                if (Vector3.Distance(L.Point(theta, d), L.Point(degrees * Mathf.Deg2Rad, d)) < L.TunnelHalfWidth + 0.8f)
                {
                    return true;
                }
            }

            return false;
        }
    }
}
