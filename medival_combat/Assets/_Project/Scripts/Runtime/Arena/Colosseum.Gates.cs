using System.Collections.Generic;
using UnityEngine;
using L = MedievalCombat.Arena.ColosseumLayout;

namespace MedievalCombat.Arena
{
    /// <summary>
    /// The wall round the sand and the gates in it. The wall is squared travertine with what is left of
    /// its marble facing; every gate is a vaulted passage cut through it, with a timber grating that slides
    /// up into the vault and a pair of plank doors at the back.
    /// </summary>
    public sealed partial class Colosseum
    {
        /// <summary>Where the wall's facing stops and the cornice under the balustrade starts (m).</summary>
        private const float PodiumCornice = 2.34f;
        /// <summary>From the face of the wall to the doors of a gate (m).</summary>
        private const float GateDepth = 2.2f;
        private const float GateWidth = 3f;

        private static readonly Color OldOak = new Color(0.52f, 0.41f, 0.32f);

        private readonly struct Opening
        {
            public readonly float Theta;
            public readonly ArchLine Arch;
            public readonly bool Tunnel;

            public Opening(float degrees, bool tunnel)
            {
                Theta = degrees * Mathf.Deg2Rad;
                Tunnel = tunnel;
                Arch = tunnel ? TunnelVault : new ArchLine(GateWidth, 0f, 1.5f, 0.68f);
            }

            /// <summary>From its middle to where the plain wall goes on (m along the wall).</summary>
            public float Reach => Tunnel ? BesideTheTunnel : Arch.HalfWidth + 0.5f;
        }

        /// <summary>
        /// Gates at the four compass points, the main one under the main entrance (-Z), and the two exit
        /// tunnels. Opened, the arena has more gates on the side of the main one, for more places to go to.
        /// </summary>
        private List<Opening> Openings()
        {
            var list = new List<Opening>();
            foreach (float degrees in gatesOpen ? OpenGates : new[] { 0f, 90f, 180f, 270f })
            {
                list.Add(new Opening(degrees, false));
            }

            foreach (float degrees in L.ExitTunnelDegrees)
            {
                list.Add(new Opening(degrees, true));
            }

            list.Sort((a, b) => a.Theta.CompareTo(b.Theta));
            return list;
        }

        /// <summary>The gate under the Imperial box stays shut.</summary>
        private const float ShutGate = 90f;
        private static readonly float[] OpenGates = { 0f, ShutGate, 180f, 240f, 270f, 300f, FortressGate };

        /// <summary>In the passages of the gates that can be walked into when they are open: a place before the doors, and the way on to the sand.</summary>
        public static IEnumerable<(Vector3 at, Vector3 inward)> Passages()
        {
            foreach (float degrees in OpenGates)
            {
                if (degrees != ShutGate)
                {
                    float theta = degrees * Mathf.Deg2Rad;
                    yield return (L.Point(theta, GateDepth - 0.7f), -L.Normal(theta));
                }
            }
        }

        /// <summary>The stretches of plain wall between the openings, kept <paramref name="margin"/> metres off each.</summary>
        private static List<(float from, float to)> Between(List<Opening> openings, float margin)
        {
            var list = new List<(float, float)>();
            for (int i = 0; i < openings.Count; i++)
            {
                Opening a = openings[i], b = openings[(i + 1) % openings.Count];
                float next = b.Theta + (i == openings.Count - 1 ? Mathf.PI * 2f : 0f);
                list.Add((Along(a.Theta, a.Reach + margin, 0f), Along(next, -b.Reach - margin, 0f)));
            }

            return list;
        }

        /// <summary>Hidden behind the stairs that climb along the wall.</summary>
        private static bool BehindStairs(float theta, float margin = 0f)
        {
            float deg = Mathf.Repeat(theta * Mathf.Rad2Deg, 360f);
            foreach ((float foot, float _, float end) in L.PodiumStairs)
            {
                if (deg > Mathf.Min(foot, end) - margin && deg < Mathf.Max(foot, end) + margin)
                {
                    return true;
                }
            }

            return false;
        }

        private void BuildPodium()
        {
            List<Opening> openings = Openings();
            MeshBuilder wall = Mesh(Part.Facade);
            foreach ((float from, float to) in Between(openings, 0f))
            {
                Sweep(wall, 0f, 0f, 0f, PodiumCornice, Vector2.left, from, to);
                Cornice(Part.Trim, 0f, -1f, new[] { new Vector2(0.15f, 0f), new Vector2(0.15f, 0.26f), new Vector2(0.10f, 0.32f), new Vector2(0.10f, 0.37f), new Vector2(0f, 0.42f) }, from, to);
                // The drain that runs round the foot of the wall.
                Sweep(Mesh(Part.Paving), -0.45f, 0.03f, -0.14f, 0.03f, Vector2.up, from, to);
                Sweep(Mesh(Part.Riser), -0.45f, 0f, -0.45f, 0.03f, Vector2.left, from, to);
            }

            BuildFacing(openings);
            foreach (Opening opening in openings)
            {
                if (opening.Tunnel)
                {
                    TunnelPortal(opening);
                }
                else
                {
                    WallWithArch(wall, opening.Theta, 0f, Along(opening.Theta, -opening.Reach, 0f), Along(opening.Theta, opening.Reach, 0f),
                        0f, PodiumCornice, opening.Arch, -1f);
                    Portal(opening);
                }

                if (!opening.Tunnel || !gatesOpen)
                {
                    Gateway(opening);
                }
            }

            foreach ((float from, float to) in BetweenTunnels(0f))
            {
                Cornice(Part.Trim, 0f, -1f, new[]
                {
                    new Vector2(0f, PodiumCornice), new Vector2(0.05f, PodiumCornice + 0.03f), new Vector2(0.05f, PodiumCornice + 0.09f), new Vector2(0.14f, PodiumCornice + 0.15f),
                    new Vector2(0.18f, PodiumCornice + 0.15f), new Vector2(0.18f, L.PodiumHeight + 0.02f), new Vector2(0f, L.PodiumHeight + 0.02f),
                }, from, to);
            }

            BuildBalustrade();
            BuildPodiumCollision(openings);
        }

        /// <summary>
        /// Panels of coloured marble between pilasters. Four hundred years of games have knocked some of
        /// them off, and the travertine shows.
        /// </summary>
        private void BuildFacing(List<Opening> openings)
        {
            var random = new System.Random(411);
            MeshBuilder marble = Mesh(Part.Marble), stone = Mesh(Part.Trim);
            Color[] kinds = { YellowMarble, WhiteMarble, PurpleMarble, WhiteMarble, GreenMarble, WhiteMarble };
            int kind = 0;
            foreach ((float from, float to) in Between(openings, 0.35f))
            {
                float length = ArcLength(from, to, 0f);
                int panels = Mathf.Max(1, Mathf.RoundToInt(length / 2.9f));
                for (int i = 0; i <= panels; i++)
                {
                    float at = Mathf.Lerp(from, to, i / (float)panels);
                    if (!BehindStairs(at, 0.5f))
                    {
                        var bay = new Bay(at, 0f);
                        stone.Box(bay.At(0f, 1.32f, 0f), new Vector3(0.36f, 1.84f, 0.16f), bay.FacingIn);
                        stone.Box(bay.At(0f, 0.47f, 0f), new Vector3(0.44f, 0.14f, 0.24f), bay.FacingIn);
                        stone.Box(bay.At(0f, 2.27f, 0f), new Vector3(0.46f, 0.14f, 0.26f), bay.FacingIn);
                    }

                    float end = Mathf.Lerp(from, to, (i + 1) / (float)panels);
                    double luck = random.NextDouble();
                    kind++;
                    if (i == panels || luck < 0.3 || BehindStairs(at, 1f) || BehindStairs(end, 1f))
                    {
                        continue;
                    }

                    // A slab of coloured marble in a frame of white, all a few centimetres proud of the wall.
                    float a = Along(at, 0.26f, 0f), b = Along(end, -0.26f, 0f), y0 = 0.56f, y1 = 2.12f;
                    marble.Tint = WhiteMarble;
                    marble.NewPiece();
                    foreach ((float x0, float x1, float low, float high) in new[]
                        { (a, b, y0, y0 + 0.13f), (a, b, y1 - 0.13f, y1), (a, Along(a, 0.13f, 0f), y0 + 0.13f, y1 - 0.13f), (Along(b, -0.13f, 0f), b, y0 + 0.13f, y1 - 0.13f) })
                    {
                        Sweep(marble, -0.05f, low, -0.05f, high, Vector2.left, x0, x1, x1 - x0 > 0.03f ? 4 : 1);
                    }

                    Sweep(marble, 0f, y1, -0.05f, y1, Vector2.up, a, b, 4);
                    marble.Tint = kinds[kind % kinds.Length];
                    marble.NewPiece();
                    Sweep(marble, -0.022f, y0 + 0.13f, -0.022f, y1 - 0.13f, Vector2.left, Along(a, 0.13f, 0f), Along(b, -0.13f, 0f), 4);
                    marble.Tint = Color.white;
                }
            }
        }

        /// <summary>The parapet of the terrace: slabs between posts under a coping, open at the head of the stairs.</summary>
        private void BuildBalustrade()
        {
            const float foot = L.PodiumHeight, top = foot + L.BalustradeHeight, back = L.BalustradeThickness;
            MeshBuilder stone = Mesh(Part.Trim);
            stone.NewPiece();
            SweepSkipping(Part.Facade, 0.05f, foot, 0.05f, top - 0.12f, Vector2.left, NoBalustrade);
            SweepSkipping(Part.Facade, back - 0.05f, top - 0.12f, back - 0.05f, foot, Vector2.right, NoBalustrade);
            SweepSkipping(Part.Trim, -0.05f, top - 0.12f, -0.05f, top, Vector2.left, NoBalustrade);
            SweepSkipping(Part.Trim, 0.05f, top - 0.12f, -0.05f, top - 0.12f, Vector2.down, NoBalustrade);
            SweepSkipping(Part.Trim, -0.05f, top, back + 0.05f, top, Vector2.up, NoBalustrade);
            SweepSkipping(Part.Trim, back + 0.05f, top, back + 0.05f, top - 0.12f, Vector2.right, NoBalustrade);
            float[] posts = L.ArcParameters(0f, 72, 0f);
            for (int i = 0; i < posts.Length - 1; i++)
            {
                if (SkipStairLandings(posts[i]) || L.IsAtAPortal(L.Point(posts[i], 0f), 0.2f))
                {
                    continue;
                }

                var bay = new Bay(posts[i], 0f);
                stone.Box(bay.At(0f, foot + 0.46f, back * 0.5f), new Vector3(0.34f, 0.86f, back + 0.02f), bay.FacingIn);
            }

            // Where it is open for the stairs it ends in a post on either side.
            float step = Mathf.PI * 2f / sectors;
            for (int i = 0; i < sectors; i++)
            {
                bool before = SkipStairLandings((i - 0.5f) * step), after = SkipStairLandings((i + 0.5f) * step);
                if (before != after)
                {
                    var bay = new Bay(i * step, 0f);
                    var size = new Vector3(0.36f, 1.04f, back + 0.16f);
                    stone.Box(bay.At(before ? 0.1f : -0.1f, foot + 0.5f, back * 0.5f), size, bay.FacingIn);
                    _collision.Box(bay.At(before ? 0.1f : -0.1f, foot + 0.5f, back * 0.5f), size, bay.FacingIn);
                }
            }
        }

        /// <summary>
        /// Shut, the wall is whole at every gate, which is what holds a battle in. Open, one can step into
        /// the passages as far as the doors (the gate under the Imperial box stays shut).
        /// </summary>
        private void BuildPodiumCollision(List<Opening> openings)
        {
            var solid = new List<Opening>();
            foreach (Opening opening in openings)
            {
                bool walkIn = gatesOpen && !IsShut(opening);
                if (!walkIn)
                {
                    continue;
                }

                solid.Add(opening);
                if (opening.Tunnel)
                {
                    continue; // BuildExitTunnels and TunnelPortal go on from here
                }

                float half = opening.Arch.HalfWidth, height = opening.Arch.Crown;
                float a = Along(opening.Theta, -half, 0f), b = Along(opening.Theta, half, 0f);
                Sweep(_collision, 0f, height, 0f, L.PodiumHeight, Vector2.left, a, b, 6);
                var bay = new Bay(opening.Theta, 0f);
                foreach (float s in new[] { -1f, 1f })
                {
                    _collision.Quad(bay.At(s * half, 0f, -0.2f), bay.At(s * half, 0f, GateDepth), bay.At(s * half, height, GateDepth), bay.At(s * half, height, -0.2f), bay.Along * -s);
                }

                if (!_stormed) // else a way goes on from here
                {
                    _collision.Quad(bay.At(-half, 0f, GateDepth), bay.At(half, 0f, GateDepth), bay.At(half, height, GateDepth), bay.At(-half, height, GateDepth), -bay.Out);
                }

                _collision.Quad(bay.At(-half, height, 0f), bay.At(half, height, 0f), bay.At(half, height, GateDepth), bay.At(-half, height, GateDepth), Vector3.down);
                _collision.Quad(bay.At(-half, 0f, -0.3f), bay.At(half, 0f, -0.3f), bay.At(half, 0f, GateDepth), bay.At(-half, 0f, GateDepth), Vector3.up); // the arena's own floor ends just behind the wall
            }

            if (solid.Count == 0)
            {
                Sweep(_collision, 0f, 0f, 0f, L.PodiumHeight, Vector2.left);
            }

            for (int i = 0; i < solid.Count; i++)
            {
                Opening one = solid[i], other = solid[(i + 1) % solid.Count];
                float next = other.Theta + (i == solid.Count - 1 ? Mathf.PI * 2f : 0f);
                Sweep(_collision, 0f, 0f, 0f, L.PodiumHeight, Vector2.left, Along(one.Theta, one.Tunnel ? BesideTheTunnel : one.Arch.HalfWidth, 0f), Along(next, -(other.Tunnel ? BesideTheTunnel : other.Arch.HalfWidth), 0f));
            }

            SweepSkipping(null, 0f, L.PodiumHeight, 0f, L.PodiumHeight + L.BalustradeHeight, Vector2.left, NoBalustrade, collide: true);
            SweepSkipping(null, L.BalustradeThickness, L.PodiumHeight + L.BalustradeHeight, L.BalustradeThickness, L.PodiumHeight, Vector2.right, NoBalustrade, collide: true);
        }

        private static bool IsShut(Opening opening) => !opening.Tunnel && Mathf.Abs(opening.Theta - ShutGate * Mathf.Deg2Rad) < 0.01f;

        /// <summary>How far the wall curves out in front of the flat plane of a bay, <paramref name="x"/> metres to its side.</summary>
        private static float Bulge(float theta, float x, float d)
        {
            Vector3 p = L.Point(Along(theta, x, d), d) - L.Point(theta, d);
            return -Vector3.Dot(p, L.Normal(theta));
        }

        /// <summary>The dressed stone round an opening; the main gate and the one under the Imperial box get a small temple front.</summary>
        private void Portal(Opening opening)
        {
            var bay = new Bay(opening.Theta, 0f);
            float bulge = Bulge(opening.Theta, opening.Arch.HalfWidth + 0.26f, 0f);
            ArchStones(Mesh(Part.Trim), bay, opening.Arch, 0f, bulge + 0.07f, 0.26f, 11);
            bool grand = !opening.Tunnel && (Mathf.Abs(opening.Theta - Mathf.PI * 0.5f) < 0.01f || Mathf.Abs(opening.Theta - Mathf.PI * 1.5f) < 0.01f);
            if (!grand)
            {
                return;
            }

            const float out0 = -0.46f, plinth = 0.42f;
            float x = opening.Arch.HalfWidth + 0.62f;
            foreach (float s in new[] { -1f, 1f })
            {
                Mesh(Part.Trim).Box(bay.At(s * x, plinth * 0.5f, out0 * 0.5f), new Vector3(0.5f, plinth, -out0 + 0.5f), bay.FacingIn);
                Column(bay.At(s * x, plinth, out0), 0.155f, 2.42f - plinth, 1, YellowMarble, bay.FacingIn);
                _collision.Box(bay.At(s * x, 1.2f, out0 * 0.5f), new Vector3(0.42f, 2.4f, -out0 + 0.42f), bay.FacingIn);
            }

            float top = Entablature(bay, x + 0.2f, 2.42f, out0 - 0.2f, 0.05f, 0.42f, PurpleMarble);
            Pediment(bay, x + 0.3f, top, 0.62f, out0 - 0.3f, 0.02f, 0.15f);
        }

        private void Gateway(Opening opening)
        {
            var bay = new Bay(opening.Theta, 0f);
            ArchLine arch = opening.Arch;
            Lining(bay, arch, 0.12f, GateDepth);
            PassageFloor(bay, arch.HalfWidth, -0.3f, GateDepth, 0.012f);
            bool through = _stormed && !IsShut(opening);
            Portcullis(bay, arch, 0.5f, through ? arch.Crown - 0.08f : gatesOpen && !IsShut(opening) ? arch.Crown - 0.3f : 0.02f);
            if (!through)
            {
                PlankDoors(bay, arch, GateDepth, IsShut(opening) ? 0f : 16f);
            }
        }

        /// <summary>
        /// Stone where the passage begins, then brick, darker the farther in: the light in the sky does not
        /// reach in there, and nothing else in the renderer knows that.
        /// </summary>
        private void Lining(Bay bay, ArchLine arch, float from, float to)
        {
            MeshBuilder stone = Mesh(Part.Trim), brick = Mesh(Part.Brick);
            float first = Mathf.Min(from + 0.3f, to);
            stone.Tint = Color.white * 0.8f;
            Passage(stone, bay, arch, from, first);
            stone.Tint = Color.white;
            float[] shade = { 0.62f, 0.45f, 0.32f };
            for (int i = 0; i < shade.Length; i++)
            {
                brick.Tint = Color.white * shade[i];
                Passage(brick, bay, arch, Mathf.Lerp(first, to, i / (float)shade.Length), Mathf.Lerp(first, to, (i + 1) / (float)shade.Length));
            }

            brick.Tint = Color.white;
        }

        private void PassageFloor(Bay bay, float half, float from, float to, float y)
        {
            MeshBuilder paving = Mesh(Part.Paving);
            paving.Tint = Color.white * 0.62f;
            paving.NewPiece();
            paving.Quad(bay.At(-half, y, from), bay.At(half, y, from), bay.At(half, y, to), bay.At(-half, y, to), Vector3.up);
            paving.Tint = Color.white;
        }

        /// <summary>A grating of squared oak, pinned where the bars cross and shod with iron points.</summary>
        private void Portcullis(Bay bay, ArchLine arch, float depth, float foot)
        {
            MeshBuilder wood = Mesh(Part.Wood), iron = Mesh(Part.Iron);
            wood.Tint = OldOak * 0.9f;
            const float bar = 0.085f, point = 0.16f;
            int uprights = Mathf.RoundToInt(arch.HalfWidth * 2f / 0.27f);
            float head = arch.Crown + 0.05f;
            for (int i = 0; i <= uprights; i++)
            {
                float x = Mathf.Lerp(-arch.HalfWidth + 0.06f, arch.HalfWidth - 0.06f, i / (float)uprights);
                float top = Mathf.Min(head, arch.HeightAt(x) + 0.04f), low = Mathf.Min(foot + point, top - 0.02f);
                wood.Box(bay.At(x, (low + top) * 0.5f, depth), new Vector3(bar, top - low, bar), bay.FacingIn);
                Vector3 c = bay.At(x, low, depth), tip = bay.At(x, low - point, depth), a = bay.Along * (bar * 0.5f), b = bay.Out * (bar * 0.5f);
                iron.Block(c - a - b, c + a - b, c + a + b, c - a + b, tip, tip, tip, tip);
            }

            for (float y = foot + point + 0.12f; y < head; y += 0.34f)
            {
                float half = arch.HalfWidth;
                while (half > 0.2f && arch.HeightAt(half) < y + 0.02f && y > arch.Spring)
                {
                    half -= 0.05f;
                }

                wood.Box(bay.At(0f, y, depth + 0.05f), new Vector3(half * 2f, bar, 0.06f), bay.FacingIn);
                for (int i = 0; i <= uprights; i++)
                {
                    float x = Mathf.Lerp(-arch.HalfWidth + 0.06f, arch.HalfWidth - 0.06f, i / (float)uprights);
                    if (Mathf.Abs(x) < half)
                    {
                        iron.Box(bay.At(x, y, depth - bar * 0.5f - 0.008f), new Vector3(0.035f, 0.035f, 0.02f), bay.FacingIn);
                    }
                }
            }

            wood.Tint = Color.white;
        }

        /// <summary>A pair of plank doors filling an arch, on iron straps; one leaf may stand ajar on the dark behind.</summary>
        private void PlankDoors(Bay bay, ArchLine arch, float depth, float ajar)
        {
            MeshBuilder wood = Mesh(Part.Wood), iron = Mesh(Part.Iron);
            const int planks = 5;
            const float thick = 0.07f;
            Mesh(Part.Opening).Box(bay.At(0f, (arch.Foot + arch.Crown) * 0.5f, depth + 0.95f), new Vector3(arch.HalfWidth * 2.2f, arch.Crown - arch.Foot + 0.4f, 0.02f), bay.FacingIn);
            Mesh(Part.Opening).NewPiece();
            Passage(Mesh(Part.Opening), bay, arch, depth, depth + 0.95f, 6);
            Mesh(Part.Opening).Quad(bay.At(-arch.HalfWidth, arch.Foot + 0.01f, depth), bay.At(arch.HalfWidth, arch.Foot + 0.01f, depth),
                bay.At(arch.HalfWidth, arch.Foot + 0.01f, depth + 0.95f), bay.At(-arch.HalfWidth, arch.Foot + 0.01f, depth + 0.95f), Vector3.up);
            foreach (float s in new[] { -1f, 1f })
            {
                float swing = (s > 0f ? ajar : 0f) * Mathf.Deg2Rad;
                Vector3 hinge = bay.At(s * arch.HalfWidth, 0f, depth + 0.02f);
                Vector3 across = bay.Along * (-s * Mathf.Cos(swing)) + bay.Out * Mathf.Sin(swing), front = Vector3.Cross(Vector3.up, across).normalized;
                front = Vector3.Dot(front, bay.Out) > 0f ? -front : front;
                Quaternion turn = Quaternion.LookRotation(front);
                float wide = arch.HalfWidth / planks;
                for (int i = 0; i < planks; i++)
                {
                    float x = (i + 0.5f) * wide, top = arch.HeightAt(arch.HalfWidth - i * wide) - 0.01f; // no plank may reach into the vault
                    top = Mathf.Max(top, arch.Spring);
                    wood.Tint = OldOak * 0.72f;
                    wood.Box(hinge + across * x + Vector3.up * ((arch.Foot + 0.03f + top) * 0.5f), new Vector3(wide - 0.012f, top - arch.Foot - 0.03f, thick), turn);
                }

                float tall = arch.Spring - arch.Foot;
                foreach (float y in new[] { 0.22f, 0.82f })
                {
                    Vector3 middle = hinge + across * (arch.HalfWidth * 0.46f) + Vector3.up * (arch.Foot + tall * y) + front * (thick * 0.5f + 0.008f);
                    iron.Box(middle, new Vector3(arch.HalfWidth * 0.9f, 0.075f, 0.018f), turn);
                    for (int i = 0; i < planks; i++)
                    {
                        iron.Box(hinge + across * ((i + 0.5f) * wide) + Vector3.up * (arch.Foot + tall * y) + front * (thick * 0.5f + 0.02f), new Vector3(0.04f, 0.04f, 0.02f), turn);
                    }
                }

                // A ring to pull it by.
                Vector3 pull = hinge + across * (arch.HalfWidth - 0.18f) + Vector3.up * (arch.Foot + tall * 0.55f) + front * (thick * 0.5f + 0.02f);
                iron.Box(pull + Vector3.up * 0.1f, new Vector3(0.07f, 0.07f, 0.03f), turn);
                for (int i = 0; i < 8; i++)
                {
                    float a = i * Mathf.PI * 0.25f;
                    iron.Box(pull + (across * Mathf.Cos(a) + Vector3.up * Mathf.Sin(a)) * 0.075f, new Vector3(0.062f, 0.018f, 0.018f),
                        Quaternion.AngleAxis((a * Mathf.Rad2Deg + 90f) * Mathf.Sign(Vector3.Dot(turn * Vector3.right, across)), front) * turn);
                }
            }

            wood.Tint = Color.white;
        }
    }
}
