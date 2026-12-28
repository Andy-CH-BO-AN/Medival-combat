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

            foreach (float deg in roadsOpen ? WaysToTheSand : L.ExitTunnelDegrees)
            {
                float rad = deg * Mathf.Deg2Rad;
                Vector3 origin = L.Point(rad, 0f);
                Vector3 n = L.Normal(rad), t = L.Tangent(rad);
                Vector3 rel = local - origin;
                float along = Vector3.Dot(rel, n);
                float across = Mathf.Abs(Vector3.Dot(rel, t));
                if (along >= -0.5f && along <= L.OuterD + 0.5f && across <= L.TunnelHalfWidth + 0.3f)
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
        /// The open tunnels: a brick vault on stone ribs all the way under the stands, low under the terrace
        /// and higher under the seats. (Their mouths, and the doors that shut them for a duel, are with the
        /// gates and the outer wall.) Where there is a corridor they open into it, and go on behind it.
        /// </summary>
        private void BuildExitTunnels()
        {
            if (!gatesOpen)
            {
                return;
            }

            const float splitD = 4.4f; // low under the terrace (2.45 m), taller under the seating (3.25 m)
            foreach (float deg in L.ExitTunnelDegrees)
            {
                var opening = new Opening(deg, true);
                var bay = new Bay(opening.Theta, 0f);
                Portcullis(bay, opening.Arch, 0.5f, opening.Arch.Crown - (roadsOpen ? 0.08f : 0.3f)); // drawn up all the way for riders
                WayFloor(bay, L.TunnelHalfWidth, -0.4f, roadsOpen ? InnerRingIn : L.OuterD + 0.4f); // the stone runs out a little onto the sand and the apron
                BuildWay(opening, 0.12f, splitD, roadsOpen ? RingIn - JambDepth : L.OuterD - 0.1f);
                TunnelCollision(bay, 0f, splitD, L.TunnelHalfWidth, L.TunnelPodiumHeight);
                TunnelCollision(bay, splitD, roadsOpen ? InnerRingIn : L.OuterD, L.TunnelHalfWidth, L.TunnelVaultHeight);
                if (roadsOpen)
                {
                    WayFloor(bay, L.TunnelHalfWidth, InnerRingOut, RingIn);
                    TunnelCollision(bay, InnerRingOut, RingIn, L.TunnelHalfWidth, L.TunnelVaultHeight);
                    WayFloor(bay, L.TunnelHalfWidth, RingOut, L.OuterD + 0.4f);
                    Mesh(Part.Brick).Tint = Color.white * 0.62f;
                    Passage(Mesh(Part.Brick), bay, HighVault, RingOut - 0.05f, L.OuterD - 0.1f);
                    Mesh(Part.Brick).Tint = Color.white;
                    TunnelCollision(bay, RingOut, L.OuterD, L.TunnelHalfWidth, L.TunnelVaultHeight);
                }
            }

            foreach (Opening opening in roadsOpen ? Openings() : new List<Opening>())
            {
                if (opening.Tunnel || IsShut(opening))
                {
                    continue;
                }

                // Behind the gate's own passage; where it gets higher it also gets broader.
                var bay = new Bay(opening.Theta, 0f);
                WayFloor(bay, opening.Arch.HalfWidth, GateDepth - 0.1f, LowUntil - StepBend);
                WayFloor(bay, L.TunnelHalfWidth, LowUntil - StepBend, InnerRingIn);
                WayFloor(bay, L.TunnelHalfWidth, InnerRingOut, RingIn);
                BuildWay(opening, GateDepth, LowUntil, RingIn - JambDepth);
                TunnelCollision(bay, GateDepth, LowUntil, opening.Arch.HalfWidth, opening.Arch.Crown);
                TunnelCollision(bay, LowUntil, InnerRingIn, L.TunnelHalfWidth, L.TunnelVaultHeight);
                TunnelCollision(bay, InnerRingOut, RingIn, L.TunnelHalfWidth, L.TunnelVaultHeight);
                WallWithArch(_collision, opening.Theta, LowUntil, Along(opening.Theta, -L.TunnelHalfWidth, LowUntil), Along(opening.Theta, L.TunnelHalfWidth, LowUntil), 0f, L.TunnelVaultHeight, opening.Arch, 1f, 4);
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

        /// <summary>The vault of a way from one depth under the stands to another, as low as its gate up to <paramref name="split"/>, and its ribs and torches.</summary>
        private void BuildWay(Opening opening, float begin, float split, float end)
        {
            MeshBuilder trim = Mesh(Part.Trim), brick = Mesh(Part.Brick), bronze = Mesh(Part.Bronze);
            const float hw = L.TunnelHalfWidth;
            var bay = new Bay(opening.Theta, 0f);
            ArchLine low = opening.Arch, high = HighVault;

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
            if (opening.Tunnel)
            {
                for (int i = 0; i < 10; i++)
                {
                    Vector2 l0 = low.Head(i / 10f), l1 = low.Head((i + 1) / 10f), h0 = high.Head(i / 10f), h1 = high.Head((i + 1) / 10f);
                    brick.Quad(bay.At(l0.x, l0.y, split), bay.At(l1.x, l1.y, split), bay.At(h1.x, h1.y, split), bay.At(h0.x, h0.y, split), bay.Out);
                }
            }
            else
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
