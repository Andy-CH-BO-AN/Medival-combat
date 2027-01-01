using System.Collections.Generic;
using UnityEngine;
using L = MedievalCombat.Arena.ColosseumLayout;

namespace MedievalCombat.Arena
{
    /// <summary>
    /// The seating: stone benches with a lip that throws a shadow, the doorways the public came in by
    /// (vomitoria), and the colonnade with a tiled roof along the top.
    /// </summary>
    public sealed partial class Colosseum
    {
        /// <summary>Top of the wall behind the colonnade (m), a windowed attic over the three storeys of arches.</summary>
        public const float AtticTopY = 23.2f;
        private const float DoorwayWidth = 1.3f, DoorwayHalf = 1.1f, DoorwayTall = 2.42f, DoorwayBack = 4.3f, DoorwayDepth = 1.1f;

        /// <summary>Angles (degrees) of the doorways at the foot of each tier: midway between two aisles, not behind the Imperial box.</summary>
        private static IEnumerable<float> Doorways(int tier)
        {
            for (int k = 0; k < AisleCount / 2; k++)
            {
                float degrees = (k * 2 + 1 - tier % 2) * 360f / AisleCount; // the bottom ones clear of the braziers
                if (Mathf.Abs(Mathf.DeltaAngle(degrees, 90f)) > 22f && !(tier == 0 && L.IsAtAPortal(L.Point(degrees * Mathf.Deg2Rad, L.TerraceDepth), DoorwayHalf)))
                {
                    yield return degrees;
                }
            }
        }

        /// <summary>True on the block of a doorway standing in the seats, where nobody can sit.</summary>
        private static bool InDoorway(float theta, int tier, float intoTier, float d)
        {
            if (intoTier > DoorwayBack + 0.3f)
            {
                return false;
            }

            foreach (float degrees in Doorways(tier))
            {
                if (Vector3.Distance(L.Point(theta, d), L.Point(degrees * Mathf.Deg2Rad, d)) < DoorwayHalf + 0.35f)
                {
                    return true;
                }
            }

            return false;
        }

        private void BuildStands()
        {
            float y = L.PodiumHeight, d = L.TerraceDepth;
            // Each walk runs on under the lip of the bench behind it, the terrace also under its parapet: no slit to look down into.
            const float lip = 0.06f;
            foreach ((float from, float to) in BetweenTunnels(0f))
            {
                Sweep(Mesh(Part.Walkway), 0f, y, d + lip, y, Vector2.up, from, to);
                Sweep(_collision, 0f, y, d + lip, y, Vector2.up, from, to);
            }

            for (int tier = 0; tier < L.Tiers.Length; tier++)
            {
                (int rows, float walkway) = L.Tiers[tier];
                float start = d;
                var doors = new List<float>(Doorways(tier));
                for (int r = 0; r < rows; r++)
                {
                    List<float> hollow = HollowBehind(doors, tier, d - start);
                    BuildRow(d, y, hollow);
                    RowCollision(d, y, hollow, tier);
                    y += L.RowRise;
                    d += L.RowRun;
                }

                foreach (float degrees in doors)
                {
                    BuildDoorway(degrees * Mathf.Deg2Rad, start, y - rows * L.RowRise, IsStairway(tier, degrees));
                }

                Sweep(Part.Walkway, d, y, d + walkway + (tier < L.Tiers.Length - 1 ? lip : 0f), y, Vector2.up, collide: true);
                d += walkway;
            }

            BuildGallery();
            // Radial aisles: walkable stairs with intermediate half-steps and smooth sloped ramp colliders.
            BuildAisleStairs();
        }

        /// <summary>
        /// One bench all the way round, in wedges as they were laid between two aisles, each a little
        /// lighter or darker. The seat overhangs its riser by a hand's breadth.
        /// </summary>
        private void BuildRow(float d, float y, List<float> doors)
        {
            const float lip = 0.06f, slab = 0.11f;
            MeshBuilder riser = Mesh(Part.Riser), edge = Mesh(Part.Walkway), tread = Mesh(Part.Tread);
            float top = y + L.RowRise, wedge = Mathf.PI * 2f / AisleCount;
            void Piece(float from, float to)
            {
                float shift = from * 11.3f + y * 5.7f;
                Sweep(riser, d + lip, y, d + lip, top - slab, Vector2.left, from, to, shift: shift);
                Sweep(riser, d + lip, top - slab, d, top - slab, Vector2.down, from, to, shift: shift);
                Sweep(edge, d, top - slab, d, top, Vector2.left, from, to, shift: shift);
                Sweep(tread, d, top, d + L.RowRun + lip, top, Vector2.up, from, to, shift: shift);
            }

            for (int w = 0; w < AisleCount; w++)
            {
                riser.NewPiece();
                edge.NewPiece();
                tread.NewPiece();
                float from = (w - 0.5f) * wedge, to = (w + 0.5f) * wedge, door = w * wedge;
                foreach ((float begin, float end) in d < L.PortalBack - 0.1f ? TunnelGaps(d) : None)
                {
                    // The mouth of a tunnel lies on an aisle, between two wedges.
                    from = from > begin && from < end ? end : from;
                    to = to > begin && to < end ? begin : to;
                }

                if (doors.Exists(deg => Mathf.Abs(deg * Mathf.Deg2Rad - door) < 0.01f))
                {
                    Piece(from, Along(door, -DoorwayHalf + 0.1f, d));
                    Piece(Along(door, DoorwayHalf - 0.1f, d), to);
                }
                else
                {
                    Piece(from, to);
                }
            }
        }

        /// <summary>A doorway set into the seats: an arch in a block of masonry whose flat top is railed by a low wall. <paramref name="open"/>: stairs come up behind it.</summary>
        private void BuildDoorway(float theta, float d, float y, bool open)
        {
            MeshBuilder wall = Mesh(Part.Facade), stone = Mesh(Part.Trim);
            var bay = new Bay(theta, d - 0.06f);
            ArchLine arch = open ? StairArch(y) : new ArchLine(DoorwayWidth, y, y + 1.5f, 0.5f);
            wall.NewPiece();
            float top = y + DoorwayTall;
            WallWithArch(wall, theta, d - 0.06f, Along(theta, -DoorwayHalf, d), Along(theta, DoorwayHalf, d), y, top, arch, -1f, 8);
            ArchStones(stone, bay, arch, 0f, 0.05f, 0.2f, 9);
            if (open)
            {
                Mesh(Part.Trim).Tint = Color.white * 0.8f;
                Passage(Mesh(Part.Trim), bay, arch, 0.12f, 0.3f);
                Mesh(Part.Trim).Tint = Color.white;
            }
            else
            {
                Lining(bay, arch, 0.12f, DoorwayDepth);
                PassageFloor(bay, arch.HalfWidth, -0.02f, DoorwayDepth, y + 0.012f);
                PlankDoors(bay, arch, DoorwayDepth, 0f);
            }

            foreach (float s in new[] { -1f, 1f })
            {
                wall.Quad(bay.At(s * DoorwayHalf, y, 0f), bay.At(s * DoorwayHalf, y, DoorwayBack), bay.At(s * DoorwayHalf, top, DoorwayBack), bay.At(s * DoorwayHalf, top, 0f), bay.Along * s);
                stone.Box(bay.At(s * (DoorwayHalf - 0.1f), top + 0.3f, DoorwayBack * 0.5f), new Vector3(0.24f, 0.46f, DoorwayBack), bay.FacingOut);
            }

            Mesh(Part.Walkway).Box(bay.At(0f, top + 0.035f, DoorwayBack * 0.5f - 0.05f), new Vector3(DoorwayHalf * 2f + 0.16f, 0.07f, DoorwayBack + 0.1f), bay.FacingOut);
            stone.Box(bay.At(0f, top + 0.3f, 0.1f), new Vector3(DoorwayHalf * 2f + 0.06f, 0.46f, 0.24f), bay.FacingOut);
            if (open)
            {
                float jamb = DoorwayHalf - arch.HalfWidth, lintel = top + 0.07f - arch.Crown;
                foreach (float s in new[] { -1f, 1f })
                {
                    _collision.Box(bay.At(s * (arch.HalfWidth + jamb * 0.5f), y + (DoorwayTall + 0.07f) * 0.5f, DoorwayBack * 0.5f), new Vector3(jamb, DoorwayTall + 0.07f, DoorwayBack), bay.FacingOut);
                }

                _collision.Box(bay.At(0f, arch.Crown + lintel * 0.5f, DoorwayBack * 0.5f), new Vector3(arch.HalfWidth * 2f, lintel, DoorwayBack), bay.FacingOut);
            }
            else
            {
                _collision.Box(bay.At(0f, y + (DoorwayTall + 0.07f) * 0.5f, DoorwayBack * 0.5f), new Vector3(DoorwayHalf * 2f, DoorwayTall + 0.07f, DoorwayBack), bay.FacingOut);
            }

            // Where men step up as high as a seat, the low wall is higher than it looks: they do not walk over it.
            float rail = roadsOpen ? 0.6f : 0.46f;
            _collision.Box(bay.At(0f, top + 0.07f + rail * 0.5f, 0.1f), new Vector3(DoorwayHalf * 2f, rail, 0.24f), bay.FacingOut);
            foreach (float s in new[] { -1f, 1f })
            {
                _collision.Box(bay.At(s * (DoorwayHalf - 0.1f), top + 0.07f + rail * 0.5f, DoorwayBack * 0.5f), new Vector3(0.24f, rail, DoorwayBack), bay.FacingOut);
            }
        }

        private const float GalleryDado = 1.1f;
        private static readonly Color GalleryPaint = new Color(0.74f, 0.70f, 0.64f);

        /// <summary>The colonnade along the top gallery, under a tiled roof that leans against the attic wall.</summary>
        private void BuildGallery()
        {
            const float columns = 3.1f; // height
            float y = L.GalleryY, front = L.GalleryEndD - 2.7f, back = L.GalleryEndD, eaves = y + columns + 0.42f;
            // Plastered, with a red dado, and dim under the roof.
            MeshBuilder wall = Mesh(Part.Facade);
            wall.Tint = new Color(0.52f, 0.25f, 0.20f);
            wall.NewPiece();
            Sweep(wall, back, y, back, y + GalleryDado, Vector2.left); // above it: GalleryWindow

            wall.Tint = Color.white;
            wall.NewPiece();
            Sweep(_collision, back, y, back, AtticTopY, Vector2.left);
            Cornice(Part.Trim, front, -1f, new[]
            {
                new Vector2(-0.2f, y + columns), new Vector2(0.2f, y + columns), new Vector2(0.2f, y + columns + 0.2f), new Vector2(0.24f, y + columns + 0.22f),
                new Vector2(0.24f, eaves - 0.08f), new Vector2(0.42f, eaves), new Vector2(0.42f, eaves + 0.07f),
            }, 0f, Mathf.PI * 2f);
            Sweep(Part.Trim, front + 0.2f, Mathf.Lerp(eaves, AtticTopY - 0.5f, 0.2f / (back - front)), front + 0.2f, y + columns, Vector2.right);
            Mesh(Part.RoofTile).NewPiece();
            Sweep(Part.RoofTile, front - 0.42f, eaves + 0.07f, back, AtticTopY - 0.35f, new Vector2(-0.3f, 1f));
            Mesh(Part.Wood).Tint = OldOak * 0.6f;
            Mesh(Part.Wood).NewPiece();
            Sweep(Part.Wood, front, eaves, back, AtticTopY - 0.5f, new Vector2(0.3f, -1f));
            Mesh(Part.Wood).Tint = Color.white;

            float[] at = L.ArcParameters(front, 144, Mathf.PI * 1.5f);
            for (int i = 0; i < at.Length - 1; i++)
            {
                var bay = new Bay(at[i], front);
                Column(bay.At(0f, y, 0f), 0.17f, columns, 0, i % 3 == 0 ? PurpleMarble : WhiteMarble, bay.FacingIn);
                _collision.Box(bay.At(0f, y + 1.5f, 0f), new Vector3(0.42f, 3f, 0.42f), bay.FacingIn);
            }
        }
    }
}
