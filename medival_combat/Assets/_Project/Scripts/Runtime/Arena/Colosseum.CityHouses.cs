using System.Collections.Generic;
using UnityEngine;
using C = MedievalCombat.Arena.RomanCityLayout;

namespace MedievalCombat.Arena
{
    /// <summary>
    /// The blocks of houses. A tenement is a ring of houses round a court: each side is divided into houses of
    /// their own height and paint, with shops under arches or lintels below, windows with shutters above and
    /// one tiled roof after another. From afar the same walls stand with the openings painted on.
    /// </summary>
    public sealed partial class Colosseum
    {
        private const float GroundStorey = 4.3f, UpperStorey = 3.05f;
        private const float RoofSlope = 0.42f, Overhang = 0.5f;

        // Limewash as it was coloured with earth, faded; and what it wears below, where hands and carts rub.
        private static readonly Color[] Limewash =
        {
            new Color(1.04f, 1.00f, 0.92f), new Color(1.03f, 0.86f, 0.60f), new Color(1.00f, 0.70f, 0.52f), new Color(1.02f, 0.98f, 0.90f), new Color(0.92f, 0.90f, 0.86f),
            new Color(1.06f, 0.92f, 0.70f), new Color(0.86f, 0.55f, 0.42f), new Color(1.04f, 0.96f, 0.84f), new Color(0.98f, 0.80f, 0.68f),
        };

        private static readonly Color[] Dados = { new Color(0.52f, 0.20f, 0.15f), new Color(0.60f, 0.26f, 0.18f), new Color(0.72f, 0.50f, 0.28f), new Color(0.46f, 0.38f, 0.34f) };
        private static readonly Color[] Paints = { new Color(0.42f, 0.52f, 0.46f), new Color(0.58f, 0.44f, 0.30f), new Color(0.40f, 0.46f, 0.56f), new Color(0.62f, 0.32f, 0.24f) };
        private static readonly Color Gloom = new Color(0.10f, 0.085f, 0.07f);

        private sealed class House
        {
            public float From, To;
            public int Storeys;
            public Color Paint, Dado, Shutters;
            public bool Arched, Plain, Balcony;
            /// <summary>A way through to the court instead of a shop.</summary>
            public bool Passage;
            /// <summary>Built by somebody else (rooms one can enter): only its roof and its neighbours' walls here.</summary>
            public bool Open;
            /// <summary>How much of its ends belongs to the shops round the corner (m): their rooms reach in there.</summary>
            public float ClearFrom, ClearTo;
            /// <summary>Furnishes a room below that is open to the court.</summary>
            public System.Action<Bay, float, float> Yard;

            public float Eaves => GroundStorey + (Storeys - 1) * UpperStorey;
            public float Wide => To - From;
        }

        private void BuildBlock(C.Block block)
        {
            Pavement(block);
            switch (block.Kind)
            {
                case C.BlockKind.Ludus:
                    BuildLudus(block);
                    break;
                case C.BlockKind.Baths:
                    BuildBaths(block);
                    break;
                case C.BlockKind.Cottages:
                    BuildCottages(block);
                    break;
                default:
                    if (block.Index == C.VillaBlock)
                    {
                        BuildVilla(block);
                    }
                    else
                    {
                        BuildInsula(block);
                    }

                    break;
            }
        }

        /// <summary>The raised footway round a block, with its kerb.</summary>
        private void Pavement(C.Block block)
        {
            const float high = 0.16f;
            float broad = block.Inner ? 1.15f : 0.85f;
            Vector3[] house = block.Corners, kerb = Widened(house, broad);
            MeshBuilder slab = Mesh(Part.Walkway), edge = Mesh(Part.Trim);
            slab.Tint = new Color(0.86f, 0.84f, 0.80f);
            for (int i = 0; i < 4; i++)
            {
                int j = (i + 1) % 4;
                Vector3 up = Vector3.up * high;
                Level(slab, house[i] + up, house[j] + up, kerb[j] + up, kerb[i] + up, Vector3.up);
                Vector3 n = -On(house[i], house[j]).Out;
                edge.NewPiece();
                edge.Quad(kerb[i], kerb[j], kerb[j] + up, kerb[i] + up, n);
                _collision.Quad(house[i] + up, house[j] + up, kerb[j] + up, kerb[i] + up, Vector3.up);
                // A slope at the kerb, so that horses and carts get up it too.
                _collision.Quad(kerb[i] + n * 0.22f, kerb[j] + n * 0.22f, kerb[j] + up, kerb[i] + up, n + Vector3.up);
            }

            slab.Tint = Color.white;
        }

        /// <summary>The corners moved out (or, with a negative distance, in) so that every side is that much farther off.</summary>
        private static Vector3[] Widened(Vector3[] corners, float by)
        {
            var moved = new Vector3[corners.Length];
            for (int i = 0; i < corners.Length; i++)
            {
                Bay before = On(corners[(i + corners.Length - 1) % corners.Length], corners[i]), after = On(corners[i], corners[(i + 1) % corners.Length]);
                Vector3 n0 = -before.Out, n1 = -after.Out;
                moved[i] = corners[i] + (n0 + n1) * (by / (1f + Vector3.Dot(n0, n1)));
            }

            return moved;
        }

        // ------------------------------------------------------------------ tenements

        private void BuildInsula(C.Block block)
        {
            bool low = block.Kind == C.BlockKind.Domus;
            float deep = low ? 7.2f : block.Inner ? 9.2f : 8.4f;
            Vector3[] outer = block.Corners, inner = Widened(outer, -deep);
            var sides = new List<House>[4];
            // The houses at a corner go round it: one height, one paint.
            var corners = new House[4];
            for (int i = 0; i < 4; i++)
            {
                corners[i] = NewHouse(block, low);
            }

            int tavern = block.Index == C.TavernBlock ? 0 : -1, passage = block.Kind == C.BlockKind.Insula && (block.Index % 3 == 1 || tavern >= 0) ? (block.Inner ? 0 : 2) : -1;
            for (int i = 0; i < 4; i++)
            {
                float length = Vector3.Distance(outer[i], outer[(i + 1) % 4]);
                Bay side = On(outer[i], outer[(i + 1) % 4]);
                // How far the slanted ends of this side reach along it, at the eaves over the court.
                float from = Vector3.Dot(inner[i] - side.Foot, side.Along) * (1f + Overhang / deep), to = (length - Vector3.Dot(inner[(i + 1) % 4] - side.Foot, side.Along)) * (1f + Overhang / deep);
                sides[i] = Divide(block, low, length, corners[i], corners[(i + 1) % 4], from, to, passage == i, tavern == i);
            }

            for (int i = 0; i < 4; i++)
            {
                Row(block, On(outer[i], outer[(i + 1) % 4]), deep, inner[i], inner[(i + 1) % 4], sides[i], i);
            }

            Court(block, inner, low, passage >= 0);
        }

        private House NewHouse(C.Block block, bool low)
        {
            int most = low ? 2 : block.Inner ? 4 : 3;
            return new House
            {
                Storeys = Mathf.Max(low ? 1 : 2, most - _luck.Next(2)), Paint = Any(Limewash) * Next(0.90f, 1.04f), Dado = Any(Dados), Shutters = Any(Paints),
                Arched = Chance(0.45f), Balcony = !low && Chance(0.3f), Plain = low && Chance(0.6f),
            };
        }

        private List<House> Divide(C.Block block, bool low, float length, House first, House last, float slantFrom, float slantTo, bool passage, bool tavern)
        {
            House Part(House like, float from, float to) => new House
            {
                From = from, To = to, Storeys = like.Storeys, Paint = like.Paint, Dado = like.Dado, Shutters = like.Shutters, Arched = like.Arched, Balcony = like.Balcony, Plain = like.Plain,
            };

            var row = new List<House>();
            float corner = Mathf.Max(6f, slantFrom + Next(0.8f, 2.6f)), end = length - Mathf.Max(6f, slantTo + Next(0.8f, 2.6f));
            float middle = end - corner;
            int count = Mathf.Max(1, Mathf.RoundToInt(middle / (low ? 11f : 9.5f)));
            if (passage)
            {
                count = tavern ? 2 : Mathf.Max(count, 2);
            }

            if (middle < 5f)
            {
                float cut = (corner + end) * 0.5f;
                row.Add(Part(first, 0f, cut));
                row.Add(Part(last, cut, length));
                return row;
            }

            row.Add(Part(first, 0f, corner));
            float at = corner;
            int through = passage ? count / 2 : -1;
            for (int i = 0; i < count; i++)
            {
                float to = i == count - 1 ? end : tavern ? end - 4.4f : corner + middle * (i + 1f) / count + Next(-0.8f, 0.8f);
                House house = Part(NewHouse(block, low), at, to);
                house.Passage = i == through;
                if (tavern && i == through - 1)
                {
                    house.Open = true;
                    house.Storeys = 3;
                }

                row.Add(house);
                at = to;
            }

            row.Add(Part(last, end, length));
            return row;
        }

        /// <summary>One side of a block: its houses, their roofs, and the walls that show where a neighbour is lower.</summary>
        private void Row(C.Block block, Bay bay, float deep, Vector3 innerFrom, Vector3 innerTo, List<House> houses, int side)
        {
            float length = houses[houses.Count - 1].To;
            float mitreFrom = Vector3.Dot(innerFrom - bay.Foot, bay.Along), mitreTo = Vector3.Dot(innerTo - bay.Foot, bay.Along);
            bool main = (side == 0 && block.Inner) || (side == 1 && block.MainAt1) || (side == 3 && block.MainAt3);
            for (int i = 0; i < houses.Count; i++)
            {
                House house = houses[i];
                bool first = i == 0, last = i == houses.Count - 1;
                // Where the house begins and ends at a depth of t (0 the street, 1 the court): the ends of a side are cut to a mitre.
                float A(float t) => first ? Mathf.LerpUnclamped(0f, mitreFrom, t) : house.From;
                float B(float t) => last ? Mathf.LerpUnclamped(length, mitreTo, t) : house.To;
                Vector3 At(float x, float t, float y) => bay.At(x, y, t * deep);
                float eaves = house.Eaves, rise = deep * 0.5f * RoofSlope, over = Overhang / deep, drop = Overhang * RoofSlope;
                if (first)
                {
                    house.ClearFrom = RoundTheCorner(mitreFrom / deep);
                }

                if (last)
                {
                    house.ClearTo = RoundTheCorner((length - mitreTo) / deep);
                }

                // The roof: a slope to the street and one to the court.
                MeshBuilder tiles = Mesh(Part.RoofTile);
                tiles.Tint = Color.white * Next(0.86f, 1.1f);
                tiles.NewPiece();
                float lift = 0.14f;
                Slope(tiles, At(A(-over), -over, eaves - drop + lift), At(B(-over), -over, eaves - drop + lift), At(B(0.5f), 0.5f, eaves + rise + lift), At(A(0.5f), 0.5f, eaves + rise + lift));
                Slope(tiles, At(B(1f + over), 1f + over, eaves - drop + lift), At(A(1f + over), 1f + over, eaves - drop + lift), At(A(0.5f), 0.5f, eaves + rise + lift), At(B(0.5f), 0.5f, eaves + rise + lift));
                foreach (float t in new[] { -over, 1f + over })
                {
                    tiles.Quad(At(A(t), t, eaves - drop + lift), At(B(t), t, eaves - drop + lift), At(B(t), t, eaves - drop), At(A(t), t, eaves - drop), t < 0f ? -bay.Out : bay.Out);
                }

                MeshBuilder wood = Mesh(Part.Wood);
                wood.Tint = OldOak * 0.62f;
                wood.Quad(At(A(-over), -over, eaves - drop), At(B(-over), -over, eaves - drop), At(B(0f), 0f, eaves), At(A(0f), 0f, eaves), Vector3.down - bay.Out * 0.3f);
                wood.Quad(At(A(1f + over), 1f + over, eaves - drop), At(B(1f + over), 1f + over, eaves - drop), At(B(1f), 1f, eaves), At(A(1f), 1f, eaves), Vector3.down + bay.Out * 0.3f);
                wood.Tint = Color.white;
                For(Detail.Near, () =>
                {
                    MeshBuilder cap = Mesh(Part.RoofTile);
                    cap.Tint = new Color(0.84f, 0.78f, 0.76f);
                    Vector3 r0 = At(A(0.5f), 0.5f, eaves + rise + 0.2f), r1 = At(B(0.5f), 0.5f, eaves + rise + 0.2f);
                    cap.Cylinder(r0, r1 - r0, 0.13f, 0.13f, Vector3.Distance(r0, r1), 5);
                    cap.Tint = Color.white;
                    MeshBuilder rafters = Mesh(Part.Wood);
                    rafters.Tint = OldOak * 0.8f;
                    for (float x = house.From + 0.35f; x < house.To - 0.1f; x += 0.95f)
                    {
                        rafters.Box(bay.At(x, eaves - drop * 0.62f - 0.02f, -Overhang * 0.46f), new Vector3(0.09f, 0.11f, Overhang * 0.95f), bay.FacingOut * Quaternion.Euler(-Mathf.Atan(RoofSlope) * Mathf.Rad2Deg, 0f, 0f));
                    }

                    rafters.Tint = Color.white;
                });

                // Where the next house is lower its neighbour's wall shows, and the end of its roof.
                MeshBuilder plaster = Mesh(Part.Plaster);
                for (int e = 0; e < 2; e++)
                {
                    if (e == 0 ? first : last)
                    {
                        continue;
                    }

                    House next = houses[e == 0 ? i - 1 : i + 1];
                    if (next.Storeys == house.Storeys)
                    {
                        continue;
                    }

                    float x = e == 0 ? house.From : house.To, foot = next.Eaves;
                    Vector3 n = bay.Along * (e == 0 ? -1f : 1f);
                    foreach ((float edge, float head) in new[] { (-over, 0f), (1f + over, 1f) }) // the eaves end in the air there
                    {
                        tiles.Quad(At(x, edge, eaves - drop), At(x, head, eaves), At(x, head, eaves + lift), At(x, edge, eaves - drop + lift), n);
                    }

                    if (next.Storeys > house.Storeys)
                    {
                        continue;
                    }

                    plaster.Tint = house.Paint * 0.93f;
                    plaster.Quad(At(x, 0f, foot), At(x, 1f, foot), At(x, 1f, eaves + lift), At(x, 0f, eaves + lift), n);
                    plaster.Triangle(At(x, 0f, eaves + lift), At(x, 1f, eaves + lift), At(x, 0.5f, eaves + rise + lift), n);
                }

                plaster.Tint = Color.white;

                CourtFront(bay, house, deep, A(1f), B(1f), eaves);
                if (house.Open)
                {
                    BuildTavern(bay, house, deep);
                    continue;
                }

                StreetFront(bay, house, main, first, last);
                PlainFront(bay, house, deep, A(1f), B(1f));
            }
        }

        private const float ShopDeep = 1.9f;

        /// <summary>
        /// Two rows of shops meet at a corner, and each reaches into the block behind the other's front. How far from
        /// the corner a row's first shop must begin; <paramref name="mitre"/> is the cotangent of half the corner's angle.
        /// </summary>
        private static float RoundTheCorner(float mitre)
        {
            float cot = (mitre * mitre - 1f) / (2f * mitre), one = (mitre * mitre + 1f) / (2f * mitre); // of the whole angle, and one over its sine
            return (ShopDeep + 0.1f) * one + ShopDeep * Mathf.Max(0f, cot);
        }

        /// <summary>The openings of a house on the street, below and above.</summary>
        private void Openings(House house, bool main, out List<Hole> shops, out List<Hole> windows, out int door)
        {
            shops = new List<Hole>();
            windows = new List<Hole>();
            door = -1;
            float wide = house.Wide;
            if (house.Passage)
            {
                shops.Add(new Hole((house.From + house.To) * 0.5f, 3.0f, 0.16f, 2.3f, 1.3f));
                if (wide > 9f)
                {
                    shops.Insert(0, new Hole(house.From + (wide - 3f) * 0.25f, 1.0f, 0.18f, 2.35f));
                }
            }
            else if (house.Plain && !main)
            {
                door = 0;
                shops.Add(new Hole(house.From + wide * 0.5f, 1.35f, 0.18f, 2.65f));
            }
            else
            {
                float free = wide - 0.7f - house.ClearFrom - house.ClearTo;
                int count = Mathf.Max(1, Mathf.FloorToInt(free / 3.4f));
                float each = free / count;
                door = count > 1 ? _luck.Next(count) : -1;
                for (int i = 0; i < count; i++)
                {
                    float x = house.From + house.ClearFrom + 0.35f + (i + 0.5f) * each;
                    if (i == door)
                    {
                        shops.Add(new Hole(x, 1.25f, 0.18f, 2.45f, house.Arched ? 0.5f : 0f));
                    }
                    else
                    {
                        float broad = Mathf.Min(2.7f, each - 0.75f);
                        shops.Add(house.Arched ? new Hole(x, broad, 0.18f, 2.95f - broad * 0.5f + 0.35f, broad * 0.5f) : new Hole(x, broad, 0.18f, 3.0f));
                    }
                }
            }

            int rows = house.Storeys - 1, across = Mathf.Max(1, Mathf.FloorToInt((wide - 0.6f) / 2.35f));
            float gap = (wide - 0.6f) / across;
            for (int s = 0; s < rows; s++)
            {
                float foot = GroundStorey + s * UpperStorey + 0.95f;
                for (int i = 0; i < across; i++)
                {
                    if ((i * 5 + s * 3 + rows) % 11 != 4)
                    {
                        windows.Add(new Hole(house.From + 0.3f + (i + 0.5f) * gap, 0.86f, foot, foot + 1.28f - 0.12f * s, house.Arched && s == 0 ? 0.3f : 0f));
                    }
                }
            }

            if (rows == 0 && house.Plain)
            {
                foreach (float t in new[] { 0.2f, 0.8f })
                {
                    if (wide * 0.3f > 1.6f)
                    {
                        windows.Add(new Hole(house.From + wide * t, 0.6f, 2.35f, 3.15f));
                    }
                }
            }
        }

        private void StreetFront(Bay bay, House house, bool main, bool first, bool last)
        {
            Openings(house, main, out List<Hole> shops, out List<Hole> windows, out int door);
            const float dado = 1.25f;
            For(Detail.Near, () =>
            {
                MeshBuilder wall = Mesh(Part.Plaster), stone = Mesh(Part.Trim);
                wall.Tint = house.Dado;
                Panel(wall, bay, house.From, house.To, 0f, dado, shops);
                wall.Tint = house.Paint;
                List<Hole> below = new List<Hole>(shops);
                foreach (Hole w in windows)
                {
                    if (w.Foot < GroundStorey)
                    {
                        below.Add(w);
                    }
                }

                below.Sort((a, b) => a.X.CompareTo(b.X));
                Panel(wall, bay, house.From, house.To, dado, GroundStorey, below);
                for (int s = 1; s < house.Storeys; s++)
                {
                    float y = GroundStorey + (s - 1) * UpperStorey;
                    wall.Tint = house.Paint * (1f - 0.03f * s);
                    Panel(wall, bay, house.From, house.To, y, y + UpperStorey, windows);
                }

                for (int i = 0; i < shops.Count; i++)
                {
                    if (house.Passage && shops[i].Half > 1.2f)
                    {
                        ArchStones(stone, new Bay(bay.Foot + bay.Along * shops[i].X, bay.Along, bay.Out), shops[i].Arch, 0f, 0.05f, 0.28f, 11);
                    }
                    else if (shops[i].Half < 0.9f)
                    {
                        HouseDoor(bay, shops[i], house);
                    }
                    else
                    {
                        Shop(bay, shops[i], house);
                    }
                }

                foreach (Hole w in windows)
                {
                    Window(bay, w, house);
                }

                // A string course over the shops, and a strip of stone at the foot and up each end of the house.
                stone.Tint = new Color(0.94f, 0.92f, 0.88f);
                stone.Box(bay.At((house.From + house.To) * 0.5f, GroundStorey - 0.05f, -0.05f), new Vector3(house.Wide, 0.16f, 0.18f), bay.FacingOut);
                stone.Box(bay.At((house.From + house.To) * 0.5f, GroundStorey - 0.17f, -0.02f), new Vector3(house.Wide, 0.1f, 0.1f), bay.FacingOut);
                if (house.Arched)
                {
                    foreach (float x in new[] { house.From + 0.17f, house.To - 0.17f })
                    {
                        stone.Box(bay.At(x, GroundStorey * 0.5f - 0.1f, -0.03f), new Vector3(0.32f, GroundStorey - 0.2f, 0.14f), bay.FacingOut);
                    }
                }

                stone.Tint = Color.white;
                if (house.Balcony && house.Storeys > 2)
                {
                    Balcony(bay, house);
                }
            });

            // Cloth over some of the shops, from near and far alike, or it would come and go.
            for (int i = 0; i < shops.Count; i++)
            {
                if (shops[i].Half > 0.9f && !house.Passage && Chance(main ? 0.6f : 0.25f))
                {
                    Awning(bay, shops[i].X, shops[i].Half * 2f + 0.5f, 3.3f, main ? 1.75f : 0.95f);
                }
            }

            For(Detail.Far, () => PaintedFront(bay, house, shops, windows, dado));
        }

        /// <summary>The front as it is seen from the end of the street: walls with dark patches for openings.</summary>
        private void PaintedFront(Bay bay, House house, List<Hole> shops, List<Hole> windows, float dado)
        {
            MeshBuilder wall = Mesh(Part.Plaster);
            void Patch(float x0, float x1, float y0, float y1, float depth)
            {
                wall.NewPiece();
                wall.Quad(bay.At(x0, y0, depth), bay.At(x1, y0, depth), bay.At(x1, y1, depth), bay.At(x0, y1, depth), -bay.Out);
            }

            wall.Tint = house.Dado;
            Patch(house.From, house.To, 0f, dado, 0f);
            wall.Tint = house.Paint;
            Patch(house.From, house.To, dado, house.Eaves, 0f);
            wall.Tint = Gloom * 1.4f;
            foreach (Hole hole in shops)
            {
                Patch(hole.X - hole.Half, hole.X + hole.Half, 0.1f, hole.Spring + hole.Rise * 0.6f, -0.04f);
            }

            foreach (Hole hole in windows)
            {
                Patch(hole.X - hole.Half, hole.X + hole.Half, hole.Foot, hole.Spring + hole.Rise * 0.6f, -0.04f);
            }

            wall.Tint = Color.white;
        }

        /// <summary>The wall on the court: plain, with small windows, and what stops whoever walks into the house.</summary>
        private void CourtFront(Bay bay, House house, float deep, float from, float to, float eaves)
        {
            MeshBuilder wall = Mesh(Part.Plaster);
            wall.Tint = house.Paint * 0.95f;
            wall.NewPiece();
            if (house.Passage)
            {
                var way = new[] { new Hole((house.From + house.To) * 0.5f, 3.0f, 0.16f, 2.3f, 1.3f) };
                Panel(wall, bay, from, to, 0f, eaves, way, deep, inside: true);
            }
            else if (house.Yard == null)
            {
                wall.Quad(bay.At(from, 0f, deep), bay.At(to, 0f, deep), bay.At(to, eaves, deep), bay.At(from, eaves, deep), bay.Out);
            }
            else
            {
                wall.Quad(bay.At(from, GroundStorey, deep), bay.At(to, GroundStorey, deep), bay.At(to, eaves, deep), bay.At(from, eaves, deep), bay.Out);
            }

            wall.Tint = Gloom;
            for (int s = house.Open || house.Passage || house.Yard != null ? 1 : 0; s < house.Storeys; s++)
            {
                float y = s == 0 ? 1.1f : GroundStorey + (s - 1) * UpperStorey + 1f;
                for (float x = from + 1.6f; x < to - 1.2f; x += 2.9f)
                {
                    wall.NewPiece();
                    wall.Quad(bay.At(x - 0.38f, y, deep + 0.03f), bay.At(x + 0.38f, y, deep + 0.03f), bay.At(x + 0.38f, y + 1.15f, deep + 0.03f), bay.At(x - 0.38f, y + 1.15f, deep + 0.03f), bay.Out);
                }
            }

            wall.Tint = Color.white;
        }

        /// <summary>What a house is to someone who walks into it: four walls, or two with a way between them.</summary>
        private void PlainFront(Bay bay, House house, float deep, float from, float to)
        {
            float high = house.Eaves + 3f;
            if (!house.Passage)
            {
                _collision.Quad(bay.At(house.From, 0f, 0f), bay.At(house.To, 0f, 0f), bay.At(house.To, high, 0f), bay.At(house.From, high, 0f), -bay.Out);
                if (house.Yard != null)
                {
                    YardRoom(bay, house, deep);
                }
                else
                {
                    _collision.Quad(bay.At(from, 0f, deep), bay.At(to, 0f, deep), bay.At(to, high, deep), bay.At(from, high, deep), bay.Out);
                }

                return;
            }

            var way = new[] { new Hole((house.From + house.To) * 0.5f, 3.0f, 0f, 2.3f, 1.3f) };
            Hole hole = way[0];
            Stop(bay, house.From, house.To, 0f, high, 0.3f, way);
            Stop(bay, house.From, house.To, 0f, high, 0.3f, way, deep - 0.3f);
            foreach (float s in new[] { -1f, 1f })
            {
                _collision.Quad(bay.At(hole.X + s * hole.Half, 0f, 0f), bay.At(hole.X + s * hole.Half, 0f, deep), bay.At(hole.X + s * hole.Half, 3.6f, deep), bay.At(hole.X + s * hole.Half, 3.6f, 0f), bay.Along * -s);
            }

            _collision.Quad(bay.At(hole.X - hole.Half, 0.16f, 0f), bay.At(hole.X + hole.Half, 0.16f, 0f), bay.At(hole.X + hole.Half, 0.16f, deep + 0.1f), bay.At(hole.X - hole.Half, 0.16f, deep + 0.1f), Vector3.up);
            MeshBuilder brick = Mesh(Part.Brick), floor = Mesh(Part.Walkway);
            var here = new Bay(bay.Foot + bay.Along * hole.X, bay.Along, bay.Out);
            var arch = new Hole(0f, 3.0f, 0.16f, 2.3f, 1.3f).Arch;
            for (int i = 0; i < 4; i++)
            {
                brick.Tint = Color.white * (i == 0 || i == 3 ? 0.72f : 0.46f);
                Passage(brick, here, arch, deep * i / 4f, deep * (i + 1) / 4f, 8);
            }

            brick.Tint = Color.white;
            floor.Tint = Color.white * 0.6f;
            Level(floor, here.At(-1.5f, 0.165f, 0f), here.At(1.5f, 0.165f, 0f), here.At(1.5f, 0.165f, deep), here.At(-1.5f, 0.165f, deep), Vector3.up);
            floor.Tint = Color.white;
        }

        // ------------------------------------------------------------------ what opens on the street

        private void Window(Bay bay, Hole hole, House house)
        {
            MeshBuilder wall = Mesh(Part.Plaster), dark = Mesh(Part.Opening), wood = Mesh(Part.Wood);
            const float deep = 0.24f;
            wall.Tint = house.Paint * 0.8f;
            Reveal(wall, bay, hole, 0f, deep, steps: 4);
            wall.Tint = Color.white;
            dark.Quad(bay.At(hole.X - hole.Half, hole.Foot, deep), bay.At(hole.X + hole.Half, hole.Foot, deep), bay.At(hole.X + hole.Half, hole.Top, deep), bay.At(hole.X - hole.Half, hole.Top, deep), -bay.Out);
            wood.Tint = house.Shutters;
            int way = _luck.Next(5);
            float tall = hole.Spring - hole.Foot, leaf = hole.Half - 0.02f;
            foreach (float s in new[] { -1f, 1f })
            {
                if (way == 0 || (way == 1 && s > 0f))
                {
                    wood.Box(bay.At(hole.X + s * hole.Half * 0.5f, hole.Foot + tall * 0.5f, 0.08f), new Vector3(leaf, tall, 0.045f), bay.FacingOut); // shut
                }
                else if (way < 4)
                {
                    float open = Next(0f, 16f);
                    wood.Box(bay.At(hole.X + s * (hole.Half + leaf * 0.5f), hole.Foot + tall * 0.5f, -0.05f - leaf * 0.5f * Mathf.Sin(open * Mathf.Deg2Rad)), new Vector3(leaf, tall, 0.045f),
                        bay.FacingOut * Quaternion.Euler(0f, s * open, 0f));
                }
            }

            wood.Tint = Color.white;
            Mesh(Part.Trim).Box(bay.At(hole.X, hole.Foot - 0.045f, -0.04f), new Vector3(hole.Half * 2f + 0.24f, 0.09f, 0.2f), bay.FacingOut);
        }

        /// <summary>A door that is plainly shut.</summary>
        private void HouseDoor(Bay bay, Hole hole, House house)
        {
            MeshBuilder wall = Mesh(Part.Plaster), stone = Mesh(Part.Trim), wood = Mesh(Part.Wood), bronze = Mesh(Part.Bronze);
            wall.Tint = house.Paint * 0.7f;
            Reveal(wall, bay, hole, 0f, 0.35f);
            wall.Tint = Color.white;
            foreach (float s in new[] { -1f, 1f })
            {
                stone.Box(bay.At(hole.X + s * (hole.Half + 0.1f), (hole.Foot + hole.Spring) * 0.5f, 0f), new Vector3(0.2f, hole.Spring - hole.Foot, 0.12f), bay.FacingOut);
                wood.Tint = house.Shutters * 0.72f;
                wood.Box(bay.At(hole.X + s * hole.Half * 0.5f, (hole.Foot + hole.Spring) * 0.5f, 0.32f), new Vector3(hole.Half - 0.015f, hole.Spring - hole.Foot, 0.07f), bay.FacingOut);
                wood.Tint = house.Shutters * 0.95f;
                foreach (float y in new[] { 0.28f, 0.74f })
                {
                    wood.Box(bay.At(hole.X + s * hole.Half * 0.5f, Mathf.Lerp(hole.Foot, hole.Spring, y), 0.275f), new Vector3(hole.Half * 0.66f, (hole.Spring - hole.Foot) * 0.36f, 0.03f), bay.FacingOut);
                }

                bronze.Box(bay.At(hole.X + s * 0.1f, hole.Foot + 1.05f, 0.25f), new Vector3(0.05f, 0.09f, 0.05f), bay.FacingOut);
            }

            wood.Tint = Color.white;
            stone.Box(bay.At(hole.X, hole.Spring + 0.1f, -0.03f), new Vector3(hole.Half * 2f + 0.55f, 0.2f, 0.2f), bay.FacingOut);
            stone.Box(bay.At(hole.X, hole.Foot - 0.02f, -0.14f), new Vector3(hole.Half * 2f + 0.4f, 0.1f, 0.42f), bay.FacingOut);
            if (hole.Rise > 0f)
            {
                Mesh(Part.Opening).Arch(bay.At(hole.X, hole.Spring + 0.2f, 0.3f), bay.Along, -bay.Out, hole.Half * 2f, hole.Rise, 6);
            }
        }

        /// <summary>
        /// A shop: a room two steps deep, dim at the back, with its counter across the front and its goods on it
        /// and behind it; or shut, its boards in their groove.
        /// </summary>
        private void Shop(Bay bay, Hole hole, House house)
        {
            MeshBuilder wall = Mesh(Part.Plaster), wood = Mesh(Part.Wood);
            const float deep = ShopDeep;
            var here = new Bay(bay.Foot + bay.Along * hole.X, bay.Along, bay.Out);
            float half = hole.Half;
            if (!house.Arched)
            {
                wood.Tint = OldOak * 0.8f;
                wood.Box(here.At(0f, hole.Spring + 0.12f, 0.02f), new Vector3(half * 2f + 0.6f, 0.26f, 0.16f), bay.FacingOut);
            }

            if (Chance(0.18f))
            {
                wall.Tint = house.Paint * 0.75f;
                Reveal(wall, bay, hole, 0f, 0.2f);
                int boards = Mathf.RoundToInt(half * 2f / 0.3f);
                for (int i = 0; i < boards; i++)
                {
                    float x = Mathf.Lerp(-half, half, (i + 0.5f) / boards), top = hole.Rise > 0f ? hole.Arch.HeightAt(x) : hole.Spring;
                    wood.Tint = OldOak * Next(0.75f, 1.1f);
                    wood.Box(here.At(x, (hole.Foot + top) * 0.5f, 0.2f + (i % 2) * 0.02f), new Vector3(half * 2f / boards - 0.012f, top - hole.Foot, 0.05f), bay.FacingOut);
                }

                wood.Tint = Color.white;
                wall.Tint = Color.white;
                return;
            }

            wall.Tint = house.Paint * 0.62f;
            Reveal(wall, bay, hole, 0f, 0.35f);
            // The room behind: walls, floor and ceiling, each darker than it would be, for no light of the sky is taken off in there.
            float room = half + 0.35f, high = Mathf.Max(hole.Top, hole.Spring) + 0.1f;
            Color dim = Any(new Color(0.50f, 0.26f, 0.19f), new Color(0.52f, 0.46f, 0.38f), new Color(0.50f, 0.38f, 0.22f));
            wall.Tint = dim * 0.62f;
            foreach (float s in new[] { -1f, 1f })
            {
                wall.Quad(here.At(s * room, 0.18f, 0.35f), here.At(s * room, 0.18f, deep), here.At(s * room, high, deep), here.At(s * room, high, 0.35f), bay.Along * -s);
            }

            wall.Tint = dim * 0.42f;
            wall.Quad(here.At(-room, 0.18f, deep), here.At(room, 0.18f, deep), here.At(room, high, deep), here.At(-room, high, deep), -bay.Out);
            wall.Tint = Color.white * 0.3f;
            wall.Quad(here.At(-room, high, 0.35f), here.At(room, high, 0.35f), here.At(room, high, deep), here.At(-room, high, deep), Vector3.down);
            wall.Tint = Color.white * 0.45f;
            wall.Quad(here.At(-room, 0.18f, 0f), here.At(room, 0.18f, 0f), here.At(room, 0.18f, deep), here.At(-room, 0.18f, deep), Vector3.up);
            wall.Tint = Color.white;

            float side = Chance(0.5f) ? 1f : -1f;
            Counter(here, -half + 0.05f, half - 0.75f, 0.42f, side);
            // The way in beside the counter is kept shut by a half door: nobody can go in, so nothing may look as if they could.
            wood.Tint = OldOak * 0.7f;
            wood.Box(here.At(side * (half - 0.36f), 0.65f, 0.14f), new Vector3(0.7f, 0.86f, 0.045f), bay.FacingOut);
            wood.Tint = OldOak * 0.95f;
            wood.Box(here.At(side * (half - 0.36f), 1.06f, 0.11f), new Vector3(0.72f, 0.07f, 0.07f), bay.FacingOut);
            // Shelves at the back, and what hangs under the lintel.
            wood.Tint = OldOak * 0.55f;
            for (int k = 0; k < 2; k++)
            {
                float y = 1.35f + k * 0.55f;
                wood.Box(here.At(0f, y, deep - 0.16f), new Vector3(room * 1.7f, 0.05f, 0.3f), bay.FacingOut);
                for (int i = 0; i < 5; i++)
                {
                    Jar(here.At(Mathf.Lerp(-room * 0.75f, room * 0.75f, i / 4f) + Next(-0.08f, 0.08f), y + 0.025f, deep - 0.17f), Next(0.2f, 0.34f), 0.55f);
                }
            }

            wood.Tint = Color.white;
            if (Chance(0.5f))
            {
                for (int i = 0; i < 4; i++)
                {
                    float x = Mathf.Lerp(-half * 0.7f, half * 0.7f, i / 3f);
                    Hang(here.At(x, hole.Spring - 0.1f, 0.3f), bay);
                }
            }
        }

        /// <summary>A masonry counter with its goods, x0 to x1 (or mirrored) across a shop front.</summary>
        private void Counter(Bay here, float x0, float x1, float depth, float side)
        {
            float a = side > 0f ? x0 : -x1, b = side > 0f ? x1 : -x0, middle = (a + b) * 0.5f, wide = b - a;
            if (wide < 0.5f)
            {
                return;
            }

            MeshBuilder wall = Mesh(Part.Plaster), stone = Mesh(Part.Marble);
            wall.Tint = Any(new Color(0.60f, 0.24f, 0.18f), new Color(0.86f, 0.80f, 0.70f), new Color(0.72f, 0.52f, 0.30f));
            wall.Box(here.At(middle, 0.6f, depth), new Vector3(wide, 0.84f, 0.62f), here.FacingOut);
            wall.Tint = Color.white;
            stone.Tint = Any(WhiteMarble, YellowMarble, PurpleMarble);
            stone.Box(here.At(middle, 1.05f, depth), new Vector3(wide + 0.08f, 0.07f, 0.72f), here.FacingOut);
            stone.Tint = Color.white;
            Goods(here, a + 0.1f, b - 0.1f, 1.085f, depth);
        }

        /// <summary>A row of wares of one trade along a shelf or counter.</summary>
        private void Goods(Bay here, float x0, float x1, float y, float depth, int trade = -1)
        {
            trade = trade < 0 ? _luck.Next(5) : trade;
            float step = trade == 3 ? 0.62f : 0.46f;
            for (float x = x0 + step * 0.5f; x < x1 - step * 0.3f; x += step)
            {
                Vector3 at = here.At(x, y, depth + Next(-0.1f, 0.1f));
                switch (trade)
                {
                    case 0:
                        Jar(at, Next(0.24f, 0.42f));
                        break;
                    case 1:
                        Heap(at, 0.2f, Any(new Color(0.80f, 0.34f, 0.14f), new Color(0.44f, 0.60f, 0.22f), new Color(0.90f, 0.72f, 0.24f), new Color(0.40f, 0.18f, 0.30f)));
                        break;
                    case 2:
                        Loaves(at);
                        break;
                    case 3:
                        Bolts(at, here);
                        break;
                    default:
                        Vessel(at, Next(0.12f, 0.2f));
                        break;
                }
            }
        }

        private void Balcony(Bay bay, House house)
        {
            MeshBuilder wood = Mesh(Part.Wood);
            float y = GroundStorey + 0.02f, from = house.From + 0.6f, to = house.To - 0.6f, middle = (from + to) * 0.5f, wide = to - from;
            const float reach = 1.05f;
            wood.Tint = OldOak * 0.85f;
            wood.Box(bay.At(middle, y + 0.06f, -reach * 0.5f), new Vector3(wide, 0.09f, reach), bay.FacingOut);
            wood.Box(bay.At(middle, y + 0.98f, -reach + 0.05f), new Vector3(wide, 0.08f, 0.08f), bay.FacingOut);
            int posts = Mathf.CeilToInt(wide / 0.4f);
            for (int i = 0; i <= posts; i++)
            {
                wood.Box(bay.At(Mathf.Lerp(from + 0.04f, to - 0.04f, i / (float)posts), y + 0.52f, -reach + 0.05f), new Vector3(0.05f, 0.9f, 0.05f), bay.FacingOut);
            }

            for (float x = from + 0.2f; x < to; x += (wide - 0.4f) / Mathf.Max(1, Mathf.RoundToInt(wide / 2f)))
            {
                Vector3 foot = bay.At(x, y - 0.75f, 0f), head = bay.At(x, y, -reach + 0.15f);
                wood.Box((foot + head) * 0.5f, new Vector3(0.09f, 0.09f, Vector3.Distance(foot, head)), Quaternion.LookRotation(head - foot));
            }

            wood.Tint = Color.white;
            if (Chance(0.6f))
            {
                // Bedding out to air.
                MeshBuilder cloth = Mesh(Any(Part.ClothLight, Part.ClothOchre, Part.Cloth));
                float x = Next(from + 0.8f, to - 0.8f), half = Next(0.4f, 0.7f);
                cloth.NewPiece();
                cloth.Sheet(3, 4, (c, r) => bay.At(x + (c / 3f - 0.5f) * half * 2f, y + 1.03f - r * 0.2f, -reach - 0.01f - 0.02f * Mathf.Sin(c * 2f + r)), -bay.Out);
            }
        }

        /// <summary>A cloth on two poles over a shop front or stall, sagging, its edge hanging down in front.</summary>
        private void Awning(Bay bay, float x, float wide, float top, float reach)
        {
            MeshBuilder cloth = Mesh(Any(Part.ClothLight, Part.ClothOchre, Part.Cloth, Part.ClothLight)), wood = Mesh(Part.Wood);
            cloth.Tint = Color.white * Next(0.82f, 1.05f);
            float fall = reach * 0.42f, sag = Next(0.05f, 0.14f);
            cloth.Sheet(5, 4, (c, r) =>
            {
                float u = c / 5f, v = Mathf.Min(1f, r / 3f), belly = 4f * u * (1f - u) * Mathf.Sin(v * Mathf.PI) + (r == 4 ? 0f : 0f);
                return bay.At(x + (u - 0.5f) * wide, top - fall * v - sag * belly - (r == 4 ? 0.26f + 0.03f * Mathf.Sin(c * 2.6f) : 0f), -reach * v - (r == 4 ? 0.02f : 0f));
            }, Vector3.up - bay.Out);
            cloth.Tint = Color.white;
            wood.Tint = OldOak;
            foreach (float s in new[] { -1f, 1f })
            {
                Vector3 foot = bay.At(x + s * wide * 0.47f, 0.1f, -reach), wallEnd = bay.At(x + s * wide * 0.47f, top - fall - 0.75f, 0f), head = bay.At(x + s * wide * 0.47f, top - fall - 0.02f, -reach);
                if (reach > 1.4f)
                {
                    wood.Cylinder(foot, Vector3.up, 0.045f, 0.04f, head.y - foot.y, 6, caps: false);
                    _collision.Box(foot + Vector3.up * 1f, new Vector3(0.1f, 2f, 0.1f), Quaternion.identity);
                }
                else
                {
                    wood.Cylinder(wallEnd, head - wallEnd, 0.03f, 0.03f, Vector3.Distance(head, wallEnd), 5, caps: false);
                }
            }

            wood.Tint = Color.white;
        }

        // ------------------------------------------------------------------ courts and cottages

        /// <summary>The court inside a block: a garden or a paved yard with a well, a walk under columns along one side.</summary>
        private void Court(C.Block block, Vector3[] c, bool garden, bool open)
        {
            const float y = 0.12f;
            Vector3 middle = (c[0] + c[1] + c[2] + c[3]) * 0.25f;
            if (garden || !open && Chance(0.5f))
            {
                Earth(c, y, 0.35f, 0.25f);
            }
            else
            {
                MeshBuilder paving = Mesh(Part.Walkway);
                paving.Tint = new Color(0.72f, 0.68f, 0.62f);
                Level(paving, c[0] + Vector3.up * y, c[1] + Vector3.up * y, c[2] + Vector3.up * y, c[3] + Vector3.up * y, Vector3.up);
                paving.Tint = Color.white;
            }

            if (open)
            {
                _collision.Quad(c[0] + Vector3.up * y, c[1] + Vector3.up * y, c[2] + Vector3.up * y, c[3] + Vector3.up * y, Vector3.up);
            }

            // Two sides of the court have a lean-to roof on columns.
            const float walk = 2.4f;
            Vector3[] line = Widened(c, -walk);
            for (int i = 1; i < 4; i += 2)
            {
                int j = (i + 1) % 4;
                Mesh(Part.RoofTile).NewPiece();
                Roof(line[i] + Vector3.up * 2.95f, line[j] + Vector3.up * 2.95f, c[j] + Vector3.up * 3.75f, c[i] + Vector3.up * 3.75f);
                float length = Vector3.Distance(line[i], line[j]);
                int columns = Mathf.Max(2, Mathf.RoundToInt(length / 3f));
                for (int k = 0; k <= columns; k++)
                {
                    Vector3 foot = Vector3.Lerp(line[i], line[j], k / (float)columns) + Vector3.up * y;
                    MeshBuilder post = Mesh(Part.Plaster);
                    post.Tint = new Color(0.62f, 0.27f, 0.2f);
                    post.Cylinder(foot, Vector3.up, 0.2f, 0.19f, 1.1f, 7, caps: false);
                    post.Tint = new Color(0.98f, 0.95f, 0.88f);
                    post.Cylinder(foot + Vector3.up * 1.1f, Vector3.up, 0.185f, 0.16f, 1.7f, 7, caps: false);
                    post.Tint = Color.white;
                    if (open)
                    {
                        _collision.Box(foot + Vector3.up * 1.4f, new Vector3(0.4f, 2.8f, 0.4f), Quaternion.identity);
                    }
                }
            }

            if (open)
            {
                WellHead(middle + Vector3.up * y);
                For(Detail.Near, () => Washing(c, y));
            }
            else
            {
                Tree(Any(Growth.Fig, Growth.Cypress, Growth.Pine, Growth.Fig), middle + new Vector3(Next(-2f, 2f), y, Next(-2f, 2f)), Next(0.55f, 0.8f));
            }

            int bushes = garden ? 9 : 3;
            for (int i = 0; i < bushes; i++)
            {
                Vector3 p = Vector3.Lerp(Vector3.Lerp(c[0], c[1], Next(0.2f, 0.8f)), Vector3.Lerp(c[3], c[2], Next(0.2f, 0.8f)), Next(0.18f, 0.82f));
                if ((p - middle).magnitude > 2.5f)
                {
                    Tree(Growth.Bush, p + Vector3.up * y, Next(0.6f, 1.1f));
                }
            }
        }

        /// <summary>Lines of washing across a court.</summary>
        private void Washing(Vector3[] c, float y)
        {
            for (int k = 0; k < 2; k++)
            {
                float t = 0.32f + 0.36f * k;
                Vector3 a = Vector3.Lerp(c[1], c[2], t) + Vector3.up * 4.4f, b = Vector3.Lerp(c[0], c[3], t) + Vector3.up * 4.4f;
                Vector3 On2(float u) => Vector3.Lerp(a, b, u) + Vector3.down * (0.5f * 4f * u * (1f - u));
                MeshBuilder wood = Mesh(Part.Wood);
                wood.Tint = Hemp;
                var points = new Vector3[9];
                for (int i = 0; i < points.Length; i++)
                {
                    points[i] = On2(i / 8f);
                }

                Rope(wood, points, 0.012f);
                wood.Tint = Color.white;
                float length = Vector3.Distance(a, b);
                for (float x = 1.5f; x < length - 2f; x += Next(1.1f, 2.3f))
                {
                    float wide = Next(0.5f, 0.95f), tall = Next(0.6f, 1.2f), u0 = x / length, u1 = (x + wide) / length, wave = Next(0f, 6f);
                    Vector3 aside = Vector3.Cross(Vector3.up, (b - a).normalized);
                    MeshBuilder cloth = Mesh(Any(Part.ClothLight, Part.ClothLight, Part.ClothOchre, Part.Cloth));
                    cloth.Tint = Color.white * Next(0.85f, 1.05f);
                    cloth.Sheet(4, 4, (i, j) => On2(Mathf.Lerp(u0, u1, i / 4f)) + Vector3.down * (tall * j / 4f) + aside * (0.05f * j * Mathf.Sin(i * 1.3f + wave)), aside);
                    cloth.Tint = Color.white;
                }
            }
        }

        private void WellHead(Vector3 at)
        {
            MeshBuilder stone = Mesh(Part.Trim), dark = Mesh(Part.Opening), wood = Mesh(Part.Wood);
            stone.Lathe(at, new[] { new Vector2(0.72f, 0f), new Vector2(0.72f, 0.12f), new Vector2(0.62f, 0.16f), new Vector2(0.6f, 0.78f), new Vector2(0.68f, 0.84f), new Vector2(0.68f, 0.92f), new Vector2(0.46f, 0.92f), new Vector2(0.46f, 0.5f) }, 16);
            dark.Cylinder(at + Vector3.up * 0.5f, Vector3.up, 0.47f, 0.47f, 0.01f, 12);
            _collision.Cylinder(at, Vector3.up, 0.7f, 0.66f, 0.95f, 10);
            wood.Tint = OldOak;
            foreach (float s in new[] { -1f, 1f })
            {
                wood.Box(at + new Vector3(s * 0.8f, 1f, 0f), new Vector3(0.12f, 2f, 0.12f));
            }

            wood.Box(at + Vector3.up * 1.95f, new Vector3(1.9f, 0.12f, 0.12f));
            wood.Tint = Hemp;
            wood.Cylinder(at + Vector3.up * 1.1f, Vector3.up, 0.012f, 0.012f, 0.85f, 4, caps: false);
            wood.Tint = OldOak * 0.9f;
            wood.Cylinder(at + Vector3.up * 0.98f, Vector3.up, 0.12f, 0.15f, 0.24f, 9);
            wood.Tint = Color.white;
        }

        /// <summary>Small houses with their gardens: the poor quarter under the wall.</summary>
        private void BuildCottages(C.Block block)
        {
            Vector3[] c = Widened(block.Corners, -0.4f);
            Earth(block.Corners, 0.17f, 0.45f, 0.2f);
            _collision.Quad(c[0] + Vector3.up * 0.17f, c[1] + Vector3.up * 0.17f, c[2] + Vector3.up * 0.17f, c[3] + Vector3.up * 0.17f, Vector3.up);
            for (int side = 0; side < 4; side++)
            {
                Bay bay = On(c[side], c[(side + 1) % 4]);
                float length = Vector3.Distance(c[side], c[(side + 1) % 4]);
                int count = Mathf.Max(2, Mathf.RoundToInt(length / 11f));
                for (int i = 0; i < count; i++)
                {
                    if (side % 2 == 1 && (i == 0 || i == count - 1))
                    {
                        continue; // the corner is taken
                    }

                    float wide = Next(6.2f, 7.8f), deep = Next(5.2f, 6.6f), x = Mathf.Lerp(0f, length, (i + 0.5f) / count) + Next(-0.6f, 0.6f);
                    x = Mathf.Clamp(x, wide * 0.5f, length - wide * 0.5f);
                    SmallHouse(bay, x, wide, deep, Chance(0.35f) ? 2 : 1, Chance(0.5f));
                }
            }

            Vector3 middle = block.Middle;
            for (int i = 0; i < 14; i++)
            {
                Vector3 p = middle + new Vector3(Next(-10f, 10f), 0.17f, Next(-10f, 10f));
                Tree(i < 3 ? Growth.Fig : i == 3 ? Growth.Cypress : Growth.Bush, p, i < 4 ? Next(0.5f, 0.7f) : Next(0.5f, 1f));
                if (i < 4)
                {
                    _collision.Cylinder(p, Vector3.up, 0.2f, 0.2f, 2f, 6);
                }
            }
        }

        /// <summary>A house of one or two rooms with a gabled roof, its door on the bay's face.</summary>
        private void SmallHouse(Bay bay, float x, float wide, float deep, int storeys, bool turned)
        {
            var house = new House { From = x - wide * 0.5f, To = x + wide * 0.5f, Storeys = storeys, Paint = Any(Limewash) * Next(0.84f, 1f), Dado = Any(Dados) * 1.1f, Shutters = Any(Paints), Plain = true };
            float eaves = storeys == 1 ? 3.5f : 5.9f;
            var holes = new List<Hole> { new Hole(x - wide * 0.24f, 0.7f, 1.3f, 2.2f), new Hole(x + wide * 0.1f, 1.1f, 0.18f, 2.25f) };
            var above = new List<Hole>();
            if (storeys > 1)
            {
                above.Add(new Hole(x - wide * 0.22f, 0.8f, 3.9f, 4.9f));
                above.Add(new Hole(x + wide * 0.22f, 0.8f, 3.9f, 4.9f));
            }

            For(Detail.Near, () =>
            {
                MeshBuilder wall = Mesh(Part.Plaster);
                wall.Tint = house.Paint;
                Panel(wall, bay, house.From, house.To, 0f, 3.2f, holes);
                Panel(wall, bay, house.From, house.To, 3.2f, eaves, above);
                Window(bay, holes[0], house);
                HouseDoor(bay, holes[1], house);
                foreach (Hole hole in above)
                {
                    Window(bay, hole, house);
                }
            });
            For(Detail.Far, () =>
            {
                MeshBuilder wall = Mesh(Part.Plaster);
                wall.Tint = house.Paint;
                wall.Quad(bay.At(house.From, 0f, 0f), bay.At(house.To, 0f, 0f), bay.At(house.To, eaves, 0f), bay.At(house.From, eaves, 0f), -bay.Out);
                wall.Tint = Gloom * 1.4f;
                holes.AddRange(above);
                foreach (Hole h in holes)
                {
                    wall.Quad(bay.At(h.X - h.Half, h.Foot, -0.04f), bay.At(h.X + h.Half, h.Foot, -0.04f), bay.At(h.X + h.Half, h.Spring, -0.04f), bay.At(h.X - h.Half, h.Spring, -0.04f), -bay.Out);
                }

                wall.Tint = Color.white;
            });
            MeshBuilder rest = Mesh(Part.Plaster);
            rest.Tint = house.Paint * 0.95f;
            rest.Quad(bay.At(house.From, 0f, deep), bay.At(house.To, 0f, deep), bay.At(house.To, eaves, deep), bay.At(house.From, eaves, deep), bay.Out);
            rest.Quad(bay.At(house.From, 0f, 0f), bay.At(house.From, 0f, deep), bay.At(house.From, eaves, deep), bay.At(house.From, eaves, 0f), -bay.Along);
            rest.Quad(bay.At(house.To, 0f, 0f), bay.At(house.To, 0f, deep), bay.At(house.To, eaves, deep), bay.At(house.To, eaves, 0f), bay.Along);
            rest.Tint = Color.white;
            Quaternion along = Quaternion.LookRotation(turned ? bay.Out : bay.Along);
            Gable(bay.At(x, eaves, deep * 0.5f), turned ? wide : deep, turned ? deep : wide, (turned ? wide : deep) * 0.5f * RoofSlope, along, Part.Plaster, house.Paint);
            _collision.Box(bay.At(x, eaves * 0.5f, deep * 0.5f), new Vector3(wide, eaves + 1f, deep), bay.FacingOut);
        }
    }
}
