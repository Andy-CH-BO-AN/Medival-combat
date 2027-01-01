using System.Collections.Generic;
using UnityEngine;
using L = MedievalCombat.Arena.ColosseumLayout;

namespace MedievalCombat.Arena
{
    /// <summary>The vaulted ways under the stands: the two tunnels from the sand out into the city, and in an invasion more of them, from the gates of the sand to the corridor (Colosseum.Corridors.cs).</summary>
    public sealed partial class Colosseum
    {
        /// <summary>True when <paramref name="local"/> is inside one of the open vaulted ways under the stands.</summary>
        private bool IsInExitTunnel(Vector3 local)
        {
            if (!gatesOpen || local.y < -0.5f || local.y > L.TunnelVaultHeight + 0.5f)
            {
                return false;
            }

            foreach (float deg in OpenWays)
            {
                bool tunnel = IsTunnel(deg);
                if (local.y > (tunnel ? L.TunnelVaultHeight : L.WayVaultHeight) + 0.5f)
                {
                    continue;
                }

                float rad = deg * Mathf.Deg2Rad;
                Vector3 origin = L.Point(rad, 0f);
                Vector3 n = L.Normal(rad), t = L.Tangent(rad);
                Vector3 rel = local - origin;
                float along = Vector3.Dot(rel, n);
                float across = Mathf.Abs(Vector3.Dot(rel, t));
                if (along >= (tunnel ? L.PortalFront : -0.5f) && along <= L.OuterD + 0.5f && across <= (tunnel ? L.TunnelHalfWidth : L.WayHalfWidth) + 0.3f)
                {
                    return true;
                }
            }

            return false;
        }

        // ------------------------------------------------------------------ exit tunnels

        /// <summary>The step up in a way behind a gate of the sand follows the bend of the stands: this much nearer the sand at its edges, at the most (m).</summary>
        private const float StepBend = 0.12f;

        /// <summary>
        /// The open tunnels: a brick vault on stone ribs all the way under the stands, as high at the sand as behind it. (Their mouths, and the doors that shut them for a battle, are with the
        /// gates and the outer wall.) Where there is a corridor they open into it, and go on behind it.
        /// </summary>
        private void BuildExitTunnels()
        {
            if (!gatesOpen)
            {
                return;
            }

            const float ribsFrom = 4.4f;
            foreach (float deg in L.ExitTunnelDegrees)
            {
                var opening = new Opening(deg, true);
                var bay = new Bay(opening.Theta, 0f);
                Portcullis(bay, opening.Arch, 0.5f, opening.Arch.Crown - 0.08f); // drawn up all the way for riders
                WayFloor(bay, L.TunnelHalfWidth, -0.4f, roadsOpen ? InnerRingIn : L.OuterD + 0.4f); // the stone runs out a little onto the sand and the apron
                BuildWay(opening, 0.12f, ribsFrom, roadsOpen ? RingIn - JambDepth : L.OuterD - 0.1f);
                TunnelCollision(bay, L.PortalFront, roadsOpen ? InnerRingIn : L.OuterD, L.TunnelHalfWidth, L.TunnelVaultHeight);
                if (roadsOpen)
                {
                    WayFloor(bay, L.TunnelHalfWidth, InnerRingOut, RingIn);
                    TunnelCollision(bay, InnerRingOut, RingIn, L.TunnelHalfWidth, L.TunnelVaultHeight);
                    WayFloor(bay, L.TunnelHalfWidth, RingOut, L.OuterD + 0.4f);
                    Mesh(Part.Brick).Tint = Color.white * 0.62f;
                    Passage(Mesh(Part.Brick), bay, TunnelVault, RingOut - 0.05f, L.OuterD - 0.1f);
                    Mesh(Part.Brick).Tint = Color.white;
                    TunnelCollision(bay, RingOut, L.OuterD, L.TunnelHalfWidth, L.TunnelVaultHeight);
                }
            }

            foreach (Opening opening in _stormed ? Openings() : new List<Opening>())
            {
                if (opening.Tunnel || IsShut(opening))
                {
                    continue;
                }

                // Behind the gate's own passage; where it gets higher it also gets broader.
                var bay = new Bay(opening.Theta, 0f);
                WayFloor(bay, opening.Arch.HalfWidth, GateDepth - 0.1f, LowUntil - StepBend);
                WayFloor(bay, L.WayHalfWidth, LowUntil - StepBend, InnerRingIn);
                WayFloor(bay, L.WayHalfWidth, InnerRingOut, RingIn);
                BuildWay(opening, GateDepth, LowUntil, RingIn - JambDepth);
                TunnelCollision(bay, GateDepth, LowUntil, opening.Arch.HalfWidth, opening.Arch.Crown);
                TunnelCollision(bay, LowUntil, InnerRingIn, L.WayHalfWidth, L.WayVaultHeight);
                TunnelCollision(bay, InnerRingOut, RingIn, L.WayHalfWidth, L.WayVaultHeight);
                WallWithArch(_collision, opening.Theta, LowUntil, Along(opening.Theta, -L.WayHalfWidth, LowUntil), Along(opening.Theta, L.WayHalfWidth, LowUntil), 0f, L.WayVaultHeight, opening.Arch, 1f, 4);
            }
        }

        /// <summary>The floor of a way, to see and to stand on.</summary>
        private void WayFloor(Bay bay, float half, float from, float to)
        {
            MeshBuilder paving = Mesh(Part.Paving);
            paving.Tint = Color.white * 0.6f;
            paving.NewPiece();
            Vector3 a = bay.At(-half, 0.015f, from), b = bay.At(half, 0.015f, from), c = bay.At(half, 0.015f, to), d = bay.At(-half, 0.015f, to);
            paving.Quad(a, b, c, d, Vector3.up);
            paving.Tint = Color.white;
            _collision.Quad(a, b, c, d, Vector3.up);
        }

        /// <summary>The vault of a way from one depth under the stands to another, of a gate's way as low as the gate up to <paramref name="split"/>, and its ribs and torches from there on.</summary>
        private void BuildWay(Opening opening, float begin, float split, float end)
        {
            MeshBuilder trim = Mesh(Part.Trim), brick = Mesh(Part.Brick), bronze = Mesh(Part.Bronze);
            ArchLine low = opening.Arch, high = opening.Tunnel ? TunnelVault : WayVault;
            float hw = high.HalfWidth;
            var bay = new Bay(opening.Theta, 0f);

            // Darkest in the middle, where no daylight reaches from either end.
            float Shade(float at) => 0.38f + 0.42f * Mathf.Exp(-Mathf.Min(at, end - at) / 3.5f);
            void Vault(ArchLine arch, float from, float to)
            {
                int pieces = Mathf.CeilToInt((to - from) / 2.2f);
                for (int i = 0; i < pieces; i++)
                {
                    float p = Mathf.Lerp(from, to, i / (float)pieces), q = Mathf.Lerp(from, to, (i + 1) / (float)pieces);
                    brick.Tint = Color.white * Shade((p + q) * 0.5f);
                    Passage(brick, bay, arch, p, q);
                }
            }

            Vault(low, begin, split);
            Vault(high, opening.Tunnel ? split : split - StepBend, roadsOpen ? InnerRingIn - JambDepth : end);
            if (roadsOpen)
            {
                Vault(high, InnerRingOut + JambDepth, end); // beyond the inner corridor
            }

            // The step up between the two vaults.
            brick.Tint = Color.white * Shade(split);
            brick.NewPiece();
            if (!opening.Tunnel)
            {
                WallWithArch(brick, opening.Theta, split, Along(opening.Theta, -hw - 0.05f, split), Along(opening.Theta, hw + 0.05f, split), 0f, high.Crown + 0.05f, low, 1f);
            }

            brick.Tint = Color.white;

            // Stone ribs, with a torch on every other one.
            int rib = 0;
            for (float at = split + 1.4f; at < end - 1.4f; at += 4.6f, rib++)
            {
                if (roadsOpen && at > InnerRingIn - 0.7f && at < InnerRingOut + 0.7f)
                {
                    continue; // the inner corridor goes across here
                }

                trim.Tint = Color.white * (Shade(at) + 0.12f);
                var line = new ArchLine(hw * 2f - 0.24f, 0f, high.Spring, high.Rise - 0.1f);
                for (int i = 0; i < 9; i++)
                {
                    Vector2 p = line.Head(i / 9f), q = line.Head((i + 1) / 9f), r = line.Head((i + 1) / 9f, 0.2f), t = line.Head(i / 9f, 0.2f);
                    trim.Block(bay.At(p.x, p.y, at - 0.22f), bay.At(q.x, q.y, at - 0.22f), bay.At(r.x, r.y, at - 0.22f), bay.At(t.x, t.y, at - 0.22f),
                        bay.At(p.x, p.y, at + 0.22f), bay.At(q.x, q.y, at + 0.22f), bay.At(r.x, r.y, at + 0.22f), bay.At(t.x, t.y, at + 0.22f));
                }

                foreach (float s in new[] { -1f, 1f })
                {
                    trim.Box(bay.At(s * (hw - 0.05f), high.Spring * 0.5f, at), new Vector3(0.24f, high.Spring, 0.5f), bay.FacingOut);
                }

                if (rib % 2 == 0)
                {
                    Vector3 sconce = bay.At(hw - 0.3f, 1.75f, at);
                    bronze.Cylinder(sconce, Vector3.up, 0.04f, 0.12f, 0.24f, 10);
                    bronze.Box(sconce + bay.Along * 0.1f + Vector3.up * 0.06f, new Vector3(0.22f, 0.04f, 0.04f), bay.FacingOut);
                    Fire(sconce + Vector3.up * 0.28f, 0.2f, opening.Tunnel); // in the others the light of the inner corridor is enough
                }
            }

            trim.Tint = Color.white;
        }

        // ------------------------------------------------------------------ their mouths on the sand

        /// <summary>The wall, the terrace and the rows end inside the masonry on both sides of a tunnel: so far from its middle at the edge of the sand, and further up (m).</summary>
        private const float BesideTheTunnel = 3.1f, BesideTheRows = 3.35f;

        private static readonly (float from, float to)[] None = new (float from, float to)[0];

        /// <summary>The pieces of the curve this far from the sand that the blocks over the tunnels take up (angles).</summary>
        private static (float from, float to)[] TunnelGaps(float d)
        {
            float half = d > 0f ? BesideTheRows : BesideTheTunnel;
            return System.Array.ConvertAll(L.ExitTunnelDegrees, degrees => (Along(degrees * Mathf.Deg2Rad, -half, d), Along(degrees * Mathf.Deg2Rad, half, d)));
        }

        /// <summary>And the pieces between them, all the way round.</summary>
        private static IEnumerable<(float from, float to)> BetweenTunnels(float d)
        {
            (float from, float to)[] gaps = TunnelGaps(d);
            for (int i = 0; i < gaps.Length; i++)
            {
                yield return (gaps[i].to, i + 1 < gaps.Length ? gaps[i + 1].from : gaps[0].from + Mathf.PI * 2f);
            }
        }

        /// <summary>No parapet stands here along the terrace: the stairs come up, or the block over a tunnel has its own.</summary>
        private static bool NoBalustrade(float theta)
        {
            const float within = BesideTheTunnel + 0.3f; // a whole sector at a time, which ends inside the masonry
            foreach (float degrees in L.ExitTunnelDegrees)
            {
                if (Vector3.Distance(L.Point(theta, 0f), L.Point(degrees * Mathf.Deg2Rad, 0f)) < within)
                {
                    return true;
                }
            }

            return SkipStairLandings(theta);
        }

        /// <summary>
        /// Where a tunnel comes out on the sand: a block of masonry across the terrace and the first rows, as high as riders
        /// with their lances need it, with columns before it. One gets on to its flat top from the row behind it.
        /// </summary>
        private void TunnelPortal(Opening opening)
        {
            const float half = L.PortalHalf, front = L.PortalFront, back = L.PortalBack, top = L.PortalTop, deep = back - front, middle = (front + back) * 0.5f;
            const float jamb = half - L.TunnelHalfWidth, rail = 0.95f, thick = 0.3f, columns = 3.42f, plinth = 0.9f, capital = 4.64f;
            MeshBuilder wall = Mesh(Part.Facade), stone = Mesh(Part.Trim);
            var bay = new Bay(opening.Theta, 0f);
            ArchLine arch = opening.Arch;
            wall.NewPiece();
            Panel(wall, bay, -half, half, 0f, top, new[] { new Hole(0f, arch.HalfWidth * 2f, 0f, arch.Spring, arch.Rise) }, front, steps: 10);
            stone.Tint = Color.white * 0.8f;
            Passage(stone, bay, arch, front, 0.12f);
            stone.Tint = Color.white;
            ArchStones(stone, new Bay(bay.At(0f, 0f, front), bay.Along, bay.Out), arch, 0f, 0.12f, 0.3f, 15);
            foreach (float s in new[] { -1f, 1f })
            {
                wall.Quad(bay.At(s * half, 0f, front), bay.At(s * half, 0f, back), bay.At(s * half, top, back), bay.At(s * half, top, front), bay.Along * s);
                _collision.Box(bay.At(s * (half - jamb * 0.5f), top * 0.5f, middle), new Vector3(jamb, top, deep), bay.FacingOut);

                // A column on a pedestal on each side, under one entablature.
                stone.Box(bay.At(s * columns, plinth * 0.5f, front - 0.28f), new Vector3(0.7f, plinth, 0.62f), bay.FacingOut);
                stone.Box(bay.At(s * columns, plinth - 0.05f, front - 0.28f), new Vector3(0.78f, 0.1f, 0.7f), bay.FacingOut);
                Column(bay.At(s * columns, plinth, front - 0.28f), 0.2f, capital - plinth, 1, YellowMarble, bay.FacingIn);
                _collision.Box(bay.At(s * columns, capital * 0.5f, front - 0.28f), new Vector3(0.7f, capital, 0.62f), bay.FacingOut);

                // The low wall along the side of its top, as far as the row one comes from.
                float along = deep - L.RowRun;
                Solid(Part.Trim, bay.At(s * (half - thick * 0.5f), top + rail * 0.5f, front + along * 0.5f), new Vector3(thick, rail, along), bay.FacingOut);
            }

            Entablature(bay, half, capital, front - 0.5f, front + 0.05f, 0.7f, PurpleMarble);
            Solid(Part.Trim, bay.At(0f, top + rail * 0.5f, front + thick * 0.5f), new Vector3(half * 2f, rail, thick), bay.FacingOut);
            stone.Box(bay.At(0f, top + rail + 0.05f, front + thick * 0.5f), new Vector3(half * 2f + 0.1f, 0.1f, thick + 0.14f), bay.FacingOut);
            Wreath(Mesh(Part.Gold), bay.At(0f, top + rail * 0.5f, front - 0.03f), bay.Along, -bay.Out, 0.34f);
            Mesh(Part.Walkway).Box(bay.At(0f, top, middle), new Vector3(half * 2f, 0.04f, deep), bay.FacingOut);
            _collision.Box(bay.At(0f, (arch.Crown + top + 0.02f) * 0.5f, middle), new Vector3(L.TunnelHalfWidth * 2f, top + 0.02f - arch.Crown, deep), bay.FacingOut);
        }

        private void TunnelCollision(Bay bay, float d0, float d1, float hw, float h)
        {
            foreach (float s in new[] { -1f, 1f })
            {
                _collision.Quad(bay.At(s * hw, 0f, d0), bay.At(s * hw, 0f, d1), bay.At(s * hw, h, d1), bay.At(s * hw, h, d0), bay.Along * -s);
            }

            _collision.Quad(bay.At(-hw, h, d0), bay.At(hw, h, d0), bay.At(hw, h, d1), bay.At(-hw, h, d1), Vector3.down);
        }
    }
}
