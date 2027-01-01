using System.Collections.Generic;
using UnityEngine;
using C = MedievalCombat.Arena.RomanCityLayout;
using L = MedievalCombat.Arena.ColosseumLayout;

namespace MedievalCombat.Arena
{
    /// <summary>
    /// What is under the stands where one can walk about there, after the real one: behind the arches of the outer wall a
    /// vaulted corridor runs all the way round, and from it the two tunnels lead straight to the sand, across a second,
    /// narrower corridor further in. Stairs go up from both to the doorways among the seats (Colosseum.Stairways.cs).
    /// Every arch stands open but the one behind the Imperial box. On the day the Germans come the gates of the sand are
    /// ways through as well; on others their doors are shut, for they lead to other places. (In a battle the arches are blind.)
    /// </summary>
    public sealed partial class Colosseum
    {
        /// <summary>The corridor behind the arches: from here (m from the edge of the sand) out to the back of the arches.</summary>
        public const float RingIn = 31.5f;
        public static float RingOut => L.OuterD - ArcadeDepth;
        /// <summary>The second corridor, under the walk behind the lowest seats.</summary>
        public const float InnerRingIn = 13f, InnerRingOut = 16.5f;
        private const float InnerRingSpring = 4.8f, InnerRingRise = 0.9f; // higher than the two tunnels that cross it
        /// <summary>Where the vault of the first springs, over the arches and the main gate, and how much higher it is in the middle (m).</summary>
        private const float RingSpring = 6f, RingRise = 0.85f;
        /// <summary>The walls reach up into the vault, and it out over them: no crack between them to see the sky through (m).</summary>
        private const float Overlap = 0.1f, OverTheWalls = 0.04f;
        /// <summary>The dressed stones of a mouth reach so far into it, and there its brick begins (m).</summary>
        private const float JambDepth = 0.1f;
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

        /// <summary>Those that are open now, the two tunnels always first.</summary>
        private IEnumerable<float> OpenWays => _stormed ? WaysToTheSand : L.ExitTunnelDegrees;

        /// <summary>How many of <see cref="WaysToTheSand"/>, from the first on, are open.</summary>
        public int OpenWayCount => _stormed ? OpenGates.Length - 1 + L.ExitTunnelDegrees.Length : L.ExitTunnelDegrees.Length;

        /// <summary>One can walk about under the stands.</summary>
        public bool RingOpen => roadsOpen;

        /// <summary>Under the seats, where one can walk about there.</summary>
        /// <param name="from">So far in from the sand it begins (m).</param>
        /// <param name="beyond">And so far before the outer wall it ends (m).</param>
        public bool IsUnderTheStands(Vector3 local, float from = 0.5f, float beyond = 0f)
        {
            if (!RingOpen || local.y < -0.5f || local.y > L.GalleryY)
            {
                return false;
            }

            C.Locate(local.x, local.z, out _, out float d);
            return d > from && d < L.OuterD + beyond && (local.y < L.StandHeight(d) || IsBehindADoorway(local));
        }

        /// <summary>On the seats, the walks between them or the terrace, and not below in the corridors or on the stairs up from them.</summary>
        public bool IsInTheStands(Vector3 local)
        {
            const float below = 1f; // he may still be stepping up to the next row
            if (local.y < L.PodiumHeight - 0.6f)
            {
                return false;
            }

            C.Locate(local.x, local.z, out _, out float d);
            return d > 0f && d < L.OuterD && (!RingOpen || (local.y > L.StandHeight(d) - below && !IsBehindADoorway(local)));
        }

        /// <summary>A way to a gate of the sand, where there is more room than under the terrace.</summary>
        private static ArchLine WayVault => new ArchLine(L.WayHalfWidth * 2f, 0f, 1.95f, L.WayVaultHeight - 1.95f);

        /// <summary>One of the two broad tunnels out to the city.</summary>
        private static ArchLine TunnelVault => new ArchLine(L.TunnelHalfWidth * 2f, 0f, 2.6f, L.TunnelVaultHeight - 2.6f);

        private static bool IsTunnel(float degrees) => System.Array.IndexOf(L.ExitTunnelDegrees, degrees) >= 0;

        /// <summary>Where something opens into a corridor, and the line of its arch.</summary>
        private readonly struct Mouth
        {
            public readonly float Theta;
            public readonly ArchLine Arch;
            public Mouth(float degrees, ArchLine arch) => (Theta, Arch) = (degrees * Mathf.Deg2Rad, arch);
        }

        /// <summary>The mouths of the ways to the sand and, with them, of the stairs to the doorways of a tier.</summary>
        private List<Mouth> Mouths(int stairsTo = -1)
        {
            var mouths = new List<Mouth>();
            foreach (float degrees in OpenWays)
            {
                mouths.Add(new Mouth(degrees, IsTunnel(degrees) ? TunnelVault : WayVault));
            }

            foreach ((int tier, float degrees) in Stairways)
            {
                if (tier == stairsTo)
                {
                    mouths.Add(new Mouth(degrees, StairArch(0f)));
                }
            }

            mouths.Sort((a, b) => a.Theta.CompareTo(b.Theta));
            return mouths;
        }

        private void BuildCorridors()
        {
            if (!roadsOpen)
            {
                return;
            }

            MeshBuilder brick = Mesh(Part.Brick);
            List<Mouth> ways = Mouths(), lower = Mouths(0), upper = Mouths(1);

            // The outer one. Daylight comes in by the arches, and falls on the wall across.
            brick.Tint = Color.white * 0.75f;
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

            brick.Tint = Color.white * 0.9f;
            WallOfMouths(brick, RingIn, 1f, RingSpring, upper);
            brick.Tint = Color.white * 0.72f;
            FloorAndVault(brick, RingIn, RingOut, RingSpring, RingRise);
            var tunnels = new List<Mouth>();
            foreach (float degrees in L.ExitTunnelDegrees)
            {
                tunnels.Add(new Mouth(degrees, TunnelVault));
            }

            for (int pier = 0; pier < _piers.Length; pier += 3)
            {
                bool free = !IsAt(upper, _piers[pier], RingIn);
                BuildRib(_piers[pier], RingIn, RingOut, RingSpring, RingRise, free, !IsAt(tunnels, _piers[pier], RingOut));
                if (free)
                {
                    Torch(new Bay(_piers[pier], RingIn), 0f, 0.3f, true);
                }
            }

            // The inner one: no daylight, only torches.
            brick.Tint = Color.white * 0.8f;
            WallOfMouths(brick, InnerRingIn, 1f, InnerRingSpring, lower);
            WallOfMouths(brick, InnerRingOut, -1f, InnerRingSpring, ways);
            brick.Tint = Color.white * 0.62f;
            FloorAndVault(brick, InnerRingIn, InnerRingOut, InnerRingSpring, InnerRingRise);
            brick.Tint = Color.white;
            float middle = (InnerRingIn + InnerRingOut) * 0.5f;
            const int ribs = 36;
            float[] at = L.ArcParameters(middle, ribs, 0f);
            for (int i = 0; i < ribs; i++)
            {
                if (IsAt(lower, at[i], InnerRingIn) || IsAt(ways, at[i], InnerRingOut))
                {
                    continue;
                }

                BuildRib(at[i], InnerRingIn, InnerRingOut, InnerRingSpring, InnerRingRise, true, true);
                if (i % 2 == 0)
                {
                    Torch(new Bay(at[i], InnerRingIn), 0f, 0.3f, true);
                }
            }

            foreach (Mouth way in ways)
            {
                var wall = new Bay(L.Point(way.Theta, InnerRingOut), L.Tangent(way.Theta), -L.Normal(way.Theta));
                Torch(wall, way.Arch.HalfWidth + 0.9f, 0.2f, true);
            }
        }

        private void FloorAndVault(MeshBuilder brick, float inner, float outer, float spring, float rise)
        {
            MeshBuilder paving = Mesh(Part.Paving);
            paving.Tint = Color.white * 0.85f;
            Sweep(paving, inner - 0.06f, 0.012f, outer + 0.06f, 0.012f, Vector2.up);
            paving.Tint = Color.white;
            Sweep(_collision, inner - 0.1f, 0.012f, outer + 0.1f, 0.012f, Vector2.up);

            float middle = (inner + outer) * 0.5f;
            var vault = new ArchLine(outer - inner + OverTheWalls * 2f, 0f, spring, rise);
            const int steps = 8;
            for (int i = 0; i < steps; i++)
            {
                Vector2 a = vault.Head(i / (float)steps), b = vault.Head((i + 1) / (float)steps), way = new Vector2(0f, vault.Centre) - (a + b) * 0.5f;
                Sweep(brick, middle + a.x, a.y, middle + b.x, b.y, way);
            }

            brick.Tint = Color.white;
            Sweep(_collision, inner, spring, outer, spring, Vector2.down);
        }

        /// <summary>A wall of a corridor all the way round, with what opens into it. <paramref name="facing"/>: +1 when the corridor lies on its outer side, -1 on the side of the sand.</summary>
        private void WallOfMouths(MeshBuilder wall, float d, float facing, float spring, List<Mouth> mouths)
        {
            const float beside = 0.6f;
            for (int i = 0; i < mouths.Count; i++)
            {
                Mouth mouth = mouths[i], next = mouths[(i + 1) % mouths.Count];
                float theta = mouth.Theta, then = next.Theta + (i + 1 < mouths.Count ? 0f : Mathf.PI * 2f), half = mouth.Arch.HalfWidth + beside;
                float from = Along(theta, -half, d), to = Along(theta, half, d), on = Along(then, -next.Arch.HalfWidth - beside, d);
                WallWithArch(wall, theta, d, from, to, 0f, spring + Overlap, mouth.Arch, facing);
                WallWithArch(_collision, theta, d, from, to, 0f, spring, mouth.Arch, facing, 4);
                Sweep(wall, d, 0f, d, spring + Overlap, Vector2.right * facing, to, on);
                Sweep(_collision, d, 0f, d, spring, Vector2.right * facing, to, on);
                ArchStones(Mesh(Part.Trim), new Bay(L.Point(theta, d), L.Tangent(theta), L.Normal(theta) * -facing), mouth.Arch, 0f, 0.1f, 0.36f, 11);
            }
        }

        /// <summary>A stone rib across under the vault of a corridor, with a flat post at each end where nothing opens.</summary>
        private void BuildRib(float theta, float inner, float outer, float spring, float rise, bool postIn, bool postOut)
        {
            MeshBuilder trim = Mesh(Part.Trim);
            const float half = 0.24f, thick = 0.2f;
            float middle = (inner + outer) * 0.5f, wide = (outer - inner) * 0.5f;
            var line = new ArchLine(outer - inner - 0.24f, 0f, spring, rise - 0.1f);
            Vector3 across = L.Normal(theta), along = L.Tangent(theta) * half;
            Vector3 At(Vector2 p) => L.Point(theta, middle) + across * p.x + Vector3.up * p.y;
            trim.Tint = Color.white * 0.85f;
            for (int i = 0; i < 9; i++)
            {
                Vector3 a = At(line.Head(i / 9f)), b = At(line.Head((i + 1) / 9f)), c = At(line.Head((i + 1) / 9f, thick)), d = At(line.Head(i / 9f, thick));
                trim.Block(a - along, b - along, c - along, d - along, a + along, b + along, c + along, d + along);
            }

            foreach (float side in new[] { -1f, 1f })
            {
                if (side < 0f ? postIn : postOut)
                {
                    trim.Box(At(new Vector2(side * (wide - 0.06f), spring * 0.5f)), new Vector3(half * 2f, spring, 0.24f), Quaternion.LookRotation(across));
                }
            }

            trim.Tint = Color.white;
        }

        /// <summary>A torch in a bronze cup on a wall, <paramref name="off"/> metres before it (the bay's "out" is away from the wall).</summary>
        private void Torch(Bay wall, float x, float off, bool light)
        {
            MeshBuilder bronze = Mesh(Part.Bronze);
            Vector3 sconce = wall.At(x, 2.1f, off);
            bronze.Cylinder(sconce, Vector3.up, 0.04f, 0.12f, 0.24f, 10);
            bronze.Box(sconce - wall.Out * 0.1f + Vector3.up * 0.06f, new Vector3(0.04f, 0.04f, 0.22f), wall.FacingOut);
            Fire(sconce + Vector3.up * 0.28f, 0.2f, light);
        }

        /// <summary>One of these opens here, or hardly beside it.</summary>
        private static bool IsAt(List<Mouth> mouths, float theta, float d)
        {
            foreach (Mouth mouth in mouths)
            {
                if (Vector3.Distance(L.Point(theta, d), L.Point(mouth.Theta, d)) < mouth.Arch.HalfWidth + 0.8f)
                {
                    return true;
                }
            }

            return false;
        }
    }
}
