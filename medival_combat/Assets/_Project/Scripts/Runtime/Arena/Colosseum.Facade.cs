using System.Collections.Generic;
using UnityEngine;
using L = MedievalCombat.Arena.ColosseumLayout;

namespace MedievalCombat.Arena
{
    /// <summary>
    /// The outside: three storeys of open arcades between half-columns, an attic with small windows and the
    /// brackets that carry the masts of the awning, and the marble porch of the main entrance.
    /// </summary>
    public sealed partial class Colosseum
    {
        private const float ArcadeDepth = 2.4f;
        /// <summary>Angles of the piers of the outer wall; a mast of the awning stands on each.</summary>
        private float[] _piers;

        private void BuildFacade()
        {
            float outer = L.OuterD;
            int bays = 4 * Mathf.RoundToInt(L.Perimeter(outer) / 5.6f / 4f);
            float[] fine = L.ArcParameters(outer, bays * 2, Mathf.PI * 1.5f);
            _piers = new float[bays];
            for (int b = 0; b < bays; b++)
            {
                _piers[b] = fine[b * 2 + 1]; // the pier after bay b, whose middle is fine[b * 2]
            }

            var mouths = new List<float>();
            foreach (float degrees in L.ExitTunnelDegrees)
            {
                mouths.Add(degrees * Mathf.Deg2Rad + (degrees * Mathf.Deg2Rad < fine[0] ? Mathf.PI * 2f : 0f));
            }

            _archways.Clear();
            _blind.Clear();
            BuildGroundStorey(bays, fine, mouths);
            for (int s = 1; s < 3; s++)
            {
                float y0 = L.Storeys[s], y1 = L.Storeys[s + 1];
                for (int b = 0; b < bays; b++)
                {
                    float center = fine[b * 2], width = s == 1 ? 3.3f : 3.1f;
                    // The top storey's vaults stay under the floor of the gallery, which reaches out over them.
                    float crown = s == 2 ? L.GalleryY - 0.12f : y1 - 0.95f;
                    var arch = new ArchLine(width, y0 + 1.05f, crown - width * 0.5f, width * 0.5f);
                    Arcade(center, fine[Mathf.Max(0, b * 2 - 1)] - (b == 0 ? fine[1] - fine[0] : 0f), fine[b * 2 + 1], y0, y1, arch, false);
                    var bay = Outside(center);
                    // A parapet across the foot of the arch.
                    Mesh(Part.Trim).Box(bay.At(0f, y0 + 1.0f, 0f), new Vector3(width + 0.3f, 0.16f, 0.36f), bay.FacingOut);
                }
            }

            BuildAttic(bays, fine);

            // Plinth, and a cornice at each storey.
            for (int s = 1; s < L.Storeys.Length; s++)
            {
                float y = L.Storeys[s];
                Cornice(Part.Trim, outer, 1f, new[]
                {
                    new Vector2(0f, y - 0.62f), new Vector2(0.16f, y - 0.62f), new Vector2(0.16f, y - 0.3f), new Vector2(0.3f, y - 0.22f),
                    new Vector2(0.55f, y - 0.16f), new Vector2(0.55f, y), new Vector2(0f, y + 0.05f),
                }, 0f, Mathf.PI * 2f);
            }

            // Half-columns on the piers, plainer below and leafier above, as the Romans stacked the orders.
            MeshBuilder wall = Mesh(Part.Facade), trim = Mesh(Part.Trim);
            for (int b = 0; b < bays; b++)
            {
                var bay = Outside(_piers[b]);
                for (int s = 0; s < 3; s++)
                {
                    float y0 = s == 0 ? 0f : L.Storeys[s] + 0.05f, y1 = L.Storeys[s + 1] - 0.62f;
                    if (s == 0 && NearMouth(_piers[b], mouths, L.TunnelHalfWidth + 1.1f))
                    {
                        continue;
                    }

                    float r = 0.44f - 0.03f * s, plinth = s == 0 ? 0.7f : 0.5f;
                    trim.Box(bay.At(0f, y0 + plinth * 0.5f, -0.14f), new Vector3(1.24f, plinth, 0.72f), bay.FacingOut);
                    if (s == 0)
                    {
                        _collision.Box(bay.At(0f, 2f, -0.14f), new Vector3(1.1f, 4f, 0.72f), bay.FacingOut);
                    }

                    wall.Lathe(bay.At(0f, 0f, -0.1f), new[]
                    {
                        new Vector2(r * 1.2f, y0 + plinth), new Vector2(r * 1.2f, y0 + plinth + 0.14f), new Vector2(r, y0 + plinth + 0.2f), new Vector2(r * 0.86f, y1 - 0.62f),
                        new Vector2(r * 1.02f, y1 - 0.56f), new Vector2(r * 0.88f, y1 - 0.48f), new Vector2(r * (1.1f + 0.1f * s), y1 - 0.2f),
                    }, 12);
                    trim.Box(bay.At(0f, y1 - 0.1f, -0.12f), new Vector3(1.14f, 0.2f, 0.84f), bay.FacingOut);
                }
            }

            // Tall banners on every sixth pier of the ground storey.
            for (int b = 3; b < bays; b += 6)
            {
                if (!NearMouth(_piers[b], mouths, 5f))
                {
                    HangCloth(Outside(_piers[b]), 0f, 6.05f, -0.62f, 1.05f, 3.6f, 4, Madder);
                }
            }
        }

        /// <summary>A bay of the outer wall for someone standing outside: "out" of it is into the building.</summary>
        private static Bay Outside(float theta) => new Bay(L.Point(theta, L.OuterD), L.Tangent(theta), -L.Normal(theta));

        private static bool NearMouth(float theta, List<float> mouths, float within)
        {
            foreach (float mouth in mouths)
            {
                if (Vector3.Distance(L.Point(theta, L.OuterD), L.Point(mouth, L.OuterD)) < within)
                {
                    return true;
                }
            }

            return false;
        }

        /// <summary>One arch of the arcades: the wall round it, its stones, and a dim vaulted bay behind.</summary>
        /// <param name="through">The bay has no back: it opens into the corridor behind it.</param>
        private void Arcade(float center, float from, float to, float y0, float y1, ArchLine arch, bool collide, bool through = false)
        {
            MeshBuilder wall = Mesh(Part.Facade), brick = Mesh(Part.Brick);
            var bay = Outside(center);
            wall.NewPiece();
            WallWithArch(wall, center, L.OuterD, from, to, y0, y1, arch, 1f, 8);
            ArchStones(Mesh(Part.Trim), bay, arch, 0f, Bulge(center, arch.HalfWidth, L.OuterD) * -1f + 0.06f, 0.34f, 9, jambs: false);
            foreach (float s in new[] { -1f, 1f })
            {
                Mesh(Part.Trim).Box(bay.At(s * (arch.HalfWidth + 0.22f), arch.Spring - 0.1f, 0.02f), new Vector3(0.54f, 0.2f, 0.3f), bay.FacingOut);
            }

            float edge = Bulge(center, arch.HalfWidth, L.OuterD);
            foreach (float s in new[] { -1f, 1f }) // the end of the wall; in the head its stones close it
            {
                float x = s * arch.HalfWidth;
                wall.Quad(bay.At(x, arch.Foot, edge), bay.At(x, arch.Foot, 0.1f), bay.At(x, arch.Spring, 0.1f), bay.At(x, arch.Spring, edge), bay.Along * -s);
            }

            brick.Tint = Color.white * 0.7f;
            Passage(brick, bay, arch, 0.1f, 0.9f, 8);
            brick.Tint = Color.white * (through ? 0.58f : 0.42f);
            Passage(brick, bay, arch, 0.9f, ArcadeDepth + (through ? 0.05f : 0f), 8);
            if (!through)
            {
                brick.Tint = Color.white * 0.26f;
                brick.NewPiece();
                brick.Quad(bay.At(-arch.HalfWidth, arch.Foot, ArcadeDepth), bay.At(arch.HalfWidth, arch.Foot, ArcadeDepth), bay.At(arch.HalfWidth, arch.Crown, ArcadeDepth),
                    bay.At(-arch.HalfWidth, arch.Crown, ArcadeDepth), -bay.Out);
            }

            brick.Tint = Color.white * (through ? 0.6f : 0.4f);
            brick.NewPiece();
            brick.Quad(bay.At(-arch.HalfWidth, arch.Foot + 0.01f, 0f), bay.At(arch.HalfWidth, arch.Foot + 0.01f, 0f), bay.At(arch.HalfWidth, arch.Foot + 0.01f, ArcadeDepth),
                bay.At(-arch.HalfWidth, arch.Foot + 0.01f, ArcadeDepth), Vector3.up);
            brick.Tint = Color.white;
            if (!collide)
            {
                return;
            }

            // One can step in under the arches of the ground storey.
            WallWithArch(_collision, center, L.OuterD, from, to, y0, y1, arch, 1f, 4);
            foreach (float s in new[] { -1f, 1f })
            {
                float x = s * arch.HalfWidth;
                _collision.Quad(bay.At(x, y0, 0f), bay.At(x, y0, ArcadeDepth), bay.At(x, arch.Crown, ArcadeDepth), bay.At(x, arch.Crown, 0f), bay.Along * -s);
            }

            if (!through)
            {
                _collision.Quad(bay.At(-arch.HalfWidth, y0, ArcadeDepth), bay.At(arch.HalfWidth, y0, ArcadeDepth), bay.At(arch.HalfWidth, arch.Crown, ArcadeDepth),
                    bay.At(-arch.HalfWidth, arch.Crown, ArcadeDepth), -bay.Out);
            }

            // The ground outside ends at the wall.
            _collision.Quad(bay.At(-arch.HalfWidth, y0 + 0.01f, -0.5f), bay.At(arch.HalfWidth, y0 + 0.01f, -0.5f), bay.At(arch.HalfWidth, y0 + 0.01f, ArcadeDepth),
                bay.At(-arch.HalfWidth, y0 + 0.01f, ArcadeDepth), Vector3.up);
        }

        /// <summary>
        /// The ground storey: its arches, the main gate behind the porch, and the mouths of the exit
        /// tunnels, which fall between two piers and take the place of the arches there.
        /// </summary>
        private void BuildGroundStorey(int bays, float[] fine, List<float> mouths)
        {
            float y1 = L.Storeys[1];
            for (int b = 0; b < bays; b++)
            {
                float center = fine[b * 2], from = b == 0 ? fine[0] - (fine[1] - fine[0]) : fine[b * 2 - 1], to = fine[b * 2 + 1];
                bool taken = false;
                foreach (float mouth in mouths)
                {
                    float left = Along(mouth, -L.TunnelHalfWidth - 0.75f, L.OuterD), right = Along(mouth, L.TunnelHalfWidth + 0.75f, L.OuterD);
                    if (from >= right || to <= left)
                    {
                        continue;
                    }

                    // Plain wall on either side of the mouth, and the mouth's own piece of wall once.
                    taken = true;
                    foreach ((float a, float c) in new[] { (from, Mathf.Min(to, left)), (Mathf.Max(from, right), to) })
                    {
                        if (c > a)
                        {
                            Sweep(Mesh(Part.Facade), L.OuterD, 0f, L.OuterD, y1, Vector2.right, a, c);
                            Sweep(_collision, L.OuterD, 0f, L.OuterD, y1, Vector2.right, a, c);
                            _blind.Add((a, c));
                        }
                    }

                    if (mouth >= from && mouth < to)
                    {
                        TunnelMouth(mouth, left, right, y1);
                        _archways.Add((mouth, HighVault, left, right));
                    }
                }

                if (taken)
                {
                    continue;
                }

                if (b == 0)
                {
                    var gate = new ArchLine(4.4f, 0f, 3.9f, 2.0f);
                    var bay = Outside(center);
                    WallWithArch(Mesh(Part.Facade), center, L.OuterD, from, to, 0f, y1, gate, 1f, 14);
                    ArchStones(Mesh(Part.Trim), bay, gate, 0f, 0.1f, 0.42f, 15);
                    if (roadsOpen)
                    {
                        OpenGate(bay, center, from, to, y1, gate);
                        _archways.Add((center, gate, from, to));
                        continue;
                    }

                    Lining(bay, gate, 0.12f, 1.5f);
                    PassageFloor(bay, gate.HalfWidth, -0.2f, 1.5f, 0.03f);
                    PlankDoors(bay, gate, 1.5f, 0f);
                    Sweep(_collision, L.OuterD, 0f, L.OuterD, y1, Vector2.right, from, to);
                    continue;
                }

                var arch = new ArchLine(3.4f, 0f, 3.75f, 1.7f);
                bool through = roadsOpen && b != bays / 2; // that one is behind the Imperial box
                Arcade(center, from, to, 0f, y1, arch, true, through);
                if (through)
                {
                    _archways.Add((center, arch, from, to));
                }
                else
                {
                    _blind.Add((from, to));
                }
            }
        }

        /// <summary>The main gate without its doors: through to the corridor.</summary>
        private void OpenGate(Bay bay, float center, float from, float to, float top, ArchLine gate)
        {
            MeshBuilder brick = Mesh(Part.Brick);
            brick.Tint = Color.white * 0.7f;
            Passage(brick, bay, gate, 0.1f, ArcadeDepth + 0.05f);
            brick.Tint = Color.white;
            PassageFloor(bay, gate.HalfWidth, -0.2f, ArcadeDepth, 0.016f);
            WallWithArch(_collision, center, L.OuterD, from, to, 0f, top, gate, 1f, 4);
            foreach (float s in new[] { -1f, 1f })
            {
                float x = s * gate.HalfWidth;
                _collision.Quad(bay.At(x, 0f, 0f), bay.At(x, 0f, ArcadeDepth), bay.At(x, gate.Crown, ArcadeDepth), bay.At(x, gate.Crown, 0f), bay.Along * -s);
            }

            _collision.Quad(bay.At(-gate.HalfWidth, 0.01f, -0.5f), bay.At(gate.HalfWidth, 0.01f, -0.5f), bay.At(gate.HalfWidth, 0.01f, ArcadeDepth), bay.At(-gate.HalfWidth, 0.01f, ArcadeDepth), Vector3.up);
        }

        private void TunnelMouth(float theta, float from, float to, float top)
        {
            var arch = new ArchLine(L.TunnelHalfWidth * 2f, 0f, 1.95f, 1.3f);
            var bay = Outside(theta);
            WallWithArch(Mesh(Part.Facade), theta, L.OuterD, from, to, 0f, top, arch, 1f);
            ArchStones(Mesh(Part.Trim), bay, arch, 0f, 0.12f, 0.42f, 13);
            Sweep(_collision, L.OuterD, gatesOpen ? L.TunnelVaultHeight : 0f, L.OuterD, top, Vector2.right, from, to);
            if (!gatesOpen)
            {
                Lining(bay, arch, 0.12f, 1.4f);
                PassageFloor(bay, arch.HalfWidth, -0.2f, 1.4f, 0.03f);
                PlankDoors(bay, arch, 1.4f, 0f);
                return;
            }

            foreach ((float a, float b) in new[] { (from, Along(theta, -L.TunnelHalfWidth, L.OuterD)), (Along(theta, L.TunnelHalfWidth, L.OuterD), to) })
            {
                Sweep(_collision, L.OuterD, 0f, L.OuterD, L.TunnelVaultHeight, Vector2.right, a, b);
            }
        }

        /// <summary>The attic: flat pilasters, an arched window in every bay for those who walk in the gallery behind it, and three brackets a bay under the masts.</summary>
        private void BuildAttic(int bays, float[] fine)
        {
            float outer = L.OuterD, foot = L.Storeys[3];
            MeshBuilder trim = Mesh(Part.Trim);
            Mesh(Part.Facade).NewPiece();
            Sweep(_collision, outer, foot, outer, AtticTopY, Vector2.right);
            Cornice(Part.Trim, outer, 1f, new[]
            {
                new Vector2(0f, AtticTopY - 0.45f), new Vector2(0.14f, AtticTopY - 0.4f), new Vector2(0.14f, AtticTopY - 0.2f), new Vector2(0.38f, AtticTopY - 0.1f),
                new Vector2(0.38f, AtticTopY + 0.06f), new Vector2(-0.75f, AtticTopY + 0.12f), new Vector2(-0.75f, AtticTopY - 0.4f),
            }, 0f, Mathf.PI * 2f);
            for (int b = 0; b < bays; b++)
            {
                var pier = Outside(_piers[b]);
                trim.Box(pier.At(0f, (foot + AtticTopY) * 0.5f, 0f), new Vector3(0.7f, AtticTopY - foot - 0.5f, 0.24f), pier.FacingOut);
                trim.Box(pier.At(0f, AtticTopY - 1.55f, -0.32f), new Vector3(0.42f, 0.4f, 0.66f), pier.FacingOut);
                var bay = Outside(fine[b * 2]);
                GalleryWindow(bay, fine[b * 2], b == 0 ? fine[0] - (fine[1] - fine[0]) : fine[b * 2 - 1], fine[b * 2 + 1]);

                foreach (float x in new[] { -1.8f, 1.8f })
                {
                    trim.Box(bay.At(x, AtticTopY - 1.55f, -0.2f), new Vector3(0.36f, 0.4f, 0.42f), bay.FacingOut);
                }
            }
        }

        /// <summary>
        /// A window through both faces of the wall behind the gallery: from up there one looks out over the city.
        /// (To bump into, the wall stays whole.)
        /// </summary>
        private void GalleryWindow(Bay bay, float center, float from, float to)
        {
            var arch = new ArchLine(2.1f, L.GalleryY + 1.15f, L.GalleryY + 2.45f, 0.75f);
            MeshBuilder wall = Mesh(Part.Facade), trim = Mesh(Part.Trim);
            WallWithArch(wall, center, L.OuterD, from, to, L.Storeys[3], AtticTopY, arch, 1f, 6);
            wall.Tint = GalleryPaint;
            WallWithArch(wall, center, L.GalleryEndD, from, to, L.GalleryY + GalleryDado, AtticTopY, arch, -1f, 6);
            wall.Tint = GalleryPaint * 0.9f;
            float edge = Bulge(center, arch.HalfWidth, L.OuterD); // the sides of the opening lie that much farther in than its middle
            Passage(wall, bay, arch, edge, L.ParapetThickness + edge, 6);
            wall.Tint = Color.white;
            trim.Box(bay.At(0f, arch.Foot - 0.05f, L.ParapetThickness * 0.5f), new Vector3(2.4f, 0.1f, L.ParapetThickness + 0.24f), bay.FacingOut);
            ArchStones(trim, bay, arch, 0f, 0.06f, 0.24f, 9);
        }

        private void BuildPortico()
        {
            const float columnX = 3.5f, radius = 0.52f, columnTop = 8.6f, front = -2.5f;
            var bay = new Bay(new Vector3(0f, 0f, -(L.ArenaB + L.OuterD)), Vector3.right, Vector3.forward);
            foreach (float side in new[] { -1f, 1f })
            {
                Solid(Part.Trim, bay.At(side * columnX, 0.3f, front + 0.75f), new Vector3(1.55f, 0.6f, 1.55f), Quaternion.identity);
                _collision.Box(bay.At(side * columnX, 2.4f, front + 0.75f), new Vector3(radius * 2f, 3.6f, radius * 2f));
                _collision.Box(bay.At(side * columnX, 2f, 0.05f), new Vector3(1.05f, 4f, 0.5f));
                Column(bay.At(side * columnX, 0.6f, front + 0.75f), radius, columnTop - 0.6f, 2, WhiteMarble, Quaternion.identity);
                Mesh(Part.Trim).Box(bay.At(side * columnX, columnTop * 0.5f, 0.05f), new Vector3(1.05f, columnTop, 0.5f)); // a pilaster on the wall behind
            }

            float top = Entablature(bay, columnX + 0.75f, columnTop, front, 0.2f, 1.25f, WhiteMarble);
            Pediment(bay, columnX + 1f, top, 1.75f, front - 0.25f, 0.1f, 0.42f);
            foreach (float side in new[] { -1f, 1f })
            {
                HangCloth(bay, side * (columnX - 1.35f), columnTop - 0.1f, front + 0.75f, 1.0f, 3.4f, 4, Madder);
            }
        }
    }
}
