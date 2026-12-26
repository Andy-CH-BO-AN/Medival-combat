using UnityEngine;
using L = MedievalCombat.Arena.ColosseumLayout;

namespace MedievalCombat.Arena
{
    /// <summary>The two vaulted tunnels under the stands from the sand out into the city.</summary>
    public sealed partial class Colosseum
    {
        /// <summary>True when <paramref name="local"/> is inside one of the open vaulted exit tunnels.</summary>
        private bool IsInExitTunnel(Vector3 local)
        {
            if (!gatesOpen || local.y < -0.5f || local.y > L.TunnelVaultHeight + 0.5f)
            {
                return false;
            }

            foreach (float deg in L.ExitTunnelDegrees)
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

        /// <summary>
        /// The open tunnels: a brick vault on stone ribs all the way under the stands, low under the terrace
        /// and higher under the seats. (Their mouths, and the doors that shut them for a duel, are with the
        /// gates and the outer wall.)
        /// </summary>
        private void BuildExitTunnels()
        {
            if (!gatesOpen)
            {
                return;
            }

            MeshBuilder trim = Mesh(Part.Trim), paving = Mesh(Part.Paving), brick = Mesh(Part.Brick), bronze = Mesh(Part.Bronze);
            const float splitD = 4.4f; // low under the terrace (2.45 m), taller under the seating (3.25 m)
            const float hw = L.TunnelHalfWidth;
            foreach (float deg in L.ExitTunnelDegrees)
            {
                var bay = new Bay(deg * Mathf.Deg2Rad, 0f);
                float outer = L.OuterD;
                ArchLine low = new Opening(deg, true).Arch, high = new ArchLine(hw * 2f, 0f, 1.95f, 1.3f);
                Portcullis(bay, low, 0.5f, low.Crown - (roadsOpen ? 0.08f : 0.3f)); // drawn up all the way for riders

                // Floor (visual + collider): the stone runs out a little onto the sand and the apron.
                paving.Tint = Color.white * 0.6f;
                paving.NewPiece();
                Vector3 a = bay.At(-hw, 0.015f, -0.4f), b = bay.At(hw, 0.015f, -0.4f), c = bay.At(hw, 0.015f, outer + 0.4f), d = bay.At(-hw, 0.015f, outer + 0.4f);
                paving.Quad(a, b, c, d, Vector3.up);
                paving.Tint = Color.white;
                _collision.Quad(a, b, c, d, Vector3.up);

                // The vault, darkest in the middle, where no daylight reaches from either end.
                float Shade(float at) => 0.38f + 0.42f * Mathf.Exp(-Mathf.Min(at, outer - at) / 3.5f);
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

                Vault(low, 0.12f, splitD);
                Vault(high, splitD, outer - 0.1f);
                TunnelCollision(bay, 0f, splitD, hw, L.TunnelPodiumHeight);
                TunnelCollision(bay, splitD, outer, hw, L.TunnelVaultHeight);

                // The step up between the two vaults.
                brick.Tint = Color.white * Shade(splitD);
                brick.NewPiece();
                for (int i = 0; i < 10; i++)
                {
                    Vector2 l0 = low.Head(i / 10f), l1 = low.Head((i + 1) / 10f), h0 = high.Head(i / 10f), h1 = high.Head((i + 1) / 10f);
                    brick.Quad(bay.At(l0.x, l0.y, splitD), bay.At(l1.x, l1.y, splitD), bay.At(h1.x, h1.y, splitD), bay.At(h0.x, h0.y, splitD), bay.Out);
                }

                brick.Tint = Color.white;

                // Stone ribs, with a torch on every other one.
                int rib = 0;
                for (float at = splitD + 1.4f; at < outer - 1.5f; at += 4.6f, rib++)
                {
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
                        Fire(sconce + Vector3.up * 0.28f, 0.2f, true);
                    }
                }

                trim.Tint = Color.white;
            }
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
