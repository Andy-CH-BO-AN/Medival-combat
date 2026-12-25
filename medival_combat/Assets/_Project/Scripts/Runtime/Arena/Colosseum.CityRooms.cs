using System;
using System.Collections.Generic;
using UnityEngine;
using C = MedievalCombat.Arena.RomanCityLayout;
using Act = MedievalCombat.Arena.RomanStreetFolk.Act;
using Look = MedievalCombat.Arena.RomanStreetFolk.Look;

namespace MedievalCombat.Arena
{
    /// <summary>
    /// Houses of the city one can go into: the tavern with its rooms upstairs, the town house round its garden,
    /// the gladiators' school and the baths. (The temple and the basilica are with the forum, the guard rooms
    /// with the wall.) Their walls stand like any other; what is in them is drawn for those near by only.
    /// </summary>
    public sealed partial class Colosseum
    {
        /// <summary>Someone with something to do here; the street folk are put there once the city stands.</summary>
        private void Someone(Act act, Look look, Vector3 at, Vector3 towards, float seat = 0f)
        {
            Vector3 way = towards - at;
            _lot.People.Add(new RomanStreetFolk.Post { Act = act, Look = look, At = at, Yaw = Mathf.Atan2(way.x, way.z) * Mathf.Rad2Deg, Seat = seat, Indoors = _detail == Detail.Inside });
        }

        /// <summary>The inside of a room: three walls (the front one is the house's), floor and ceiling, all solid.</summary>
        private void Room(Bay bay, float x0, float x1, float d0, float d1, float y0, float y1, Color paint, Color dado, Color floor, Part ground = Part.Walkway, bool ceiling = true, Hole? through = null, bool floored = true)
        {
            var walls = new[]
            {
                (new Bay(bay.At(x0, 0f, d0), bay.Out, -bay.Along), d1 - d0), (new Bay(bay.At(x0, 0f, d1), bay.Along, bay.Out), x1 - x0), (new Bay(bay.At(x1, 0f, d0), bay.Out, bay.Along), d1 - d0),
            };
            (paint, dado, floor) = (paint * Indoors, dado * Indoors, floor * Indoors);
            MeshBuilder wall = Mesh(Part.Plaster);
            for (int i = 0; i < walls.Length; i++)
            {
                (Bay side, float length) = walls[i];
                Hole[] holes = i == 1 && through.HasValue ? new[] { through.Value } : NoHoles; // a way on, in the back wall
                wall.Tint = dado;
                Panel(wall, side, 0f, length, y0, y0 + 1.1f, holes);
                wall.Tint = Gloom * 2f;
                Panel(wall, side, 0f, length, y0 + 1.1f, y0 + 1.17f, holes);
                wall.Tint = paint;
                Panel(wall, side, 0f, length, y0 + 1.17f, y1, holes);
                Stop(side, 0f, length, y0, y1, 0.25f, holes);
            }

            wall.Tint = Color.white;
            if (floored)
            {
                MeshBuilder tiles = Mesh(ground);
                tiles.Tint = floor;
                Level(tiles, bay.At(x0, y0 + 0.01f, d0 - 0.3f), bay.At(x1, y0 + 0.01f, d0 - 0.3f), bay.At(x1, y0 + 0.01f, d1), bay.At(x0, y0 + 0.01f, d1), Vector3.up);
                tiles.Tint = Color.white;
                _collision.Quad(bay.At(x0, y0, d0 - 0.5f), bay.At(x1, y0, d0 - 0.5f), bay.At(x1, y0, d1), bay.At(x0, y0, d1), Vector3.up);
            }

            if (!ceiling)
            {
                return;
            }

            MeshBuilder wood = Mesh(Part.Wood);
            wood.Tint = OldOak * 0.7f;
            Level(wood, bay.At(x0, y1, d0), bay.At(x1, y1, d0), bay.At(x1, y1, d1), bay.At(x0, y1, d1), Vector3.down);
            wood.Tint = OldOak * 0.85f;
            for (float x = x0 + 0.5f; x < x1; x += 1.25f)
            {
                wood.Box(bay.At(x, y1 - 0.1f, (d0 + d1) * 0.5f), new Vector3(0.16f, 0.2f, d1 - d0), bay.FacingOut);
            }

            wood.Tint = Color.white;
        }

        // ------------------------------------------------------------------ the tavern

        /// <summary>
        /// The tavern: a counter to the street, tables, wine; stairs up to a room with beds whose windows look
        /// at the arena. Another storey above that is let to somebody.
        /// </summary>
        private void BuildTavern(Bay bay, House house, float deep)
        {
            const float ground = 0.16f, first = GroundStorey, wall = 0.35f, stair = 1.3f;
            float x0 = house.From + 0.2f, x1 = house.To - 0.2f, back = deep - 0.3f, middle = (house.From + house.To) * 0.5f;
            house.Paint = new Color(1.02f, 0.84f, 0.62f);
            house.Dado = new Color(0.56f, 0.2f, 0.15f);
            Color inside = new Color(0.98f, 0.86f, 0.66f);
            var below = new List<Hole> { new Hole(house.From + 2.3f, 3.0f, 1.08f, 3.1f), new Hole(house.From + 5.3f, 1.7f, ground, 3.1f) };
            float across = (house.Wide - 0.6f) / 4f;
            var above = new List<Hole>();
            var attic = new List<Hole>();
            for (int i = 0; i < 4; i++)
            {
                float x = house.From + 0.3f + (i + 0.5f) * across;
                above.Add(new Hole(x, 1.0f, first + 0.9f, first + 2.25f));
                attic.Add(new Hole(x, 0.86f, first + UpperStorey + 0.9f, first + UpperStorey + 2.05f));
            }

            Wall(bay, house.From, house.To, 0f, first, wall, below, Part.Plaster, house.Paint, inside, house.Dado, 1.1f);
            Wall(bay, house.From, house.To, first, first + UpperStorey, wall, above, Part.Plaster, house.Paint * 0.97f, new Color(0.94f, 0.90f, 0.82f));
            MeshBuilder plaster = Mesh(Part.Plaster), wood = Mesh(Part.Wood), stone = Mesh(Part.Trim);
            plaster.Tint = house.Paint * 0.94f;
            Panel(plaster, bay, house.From, house.To, first + UpperStorey, house.Eaves, attic);
            plaster.Tint = Color.white;
            foreach (Hole h in attic)
            {
                Window(bay, h, house);
            }

            foreach (Hole h in above) // shutters thrown open
            {
                wood.Tint = new Color(0.36f, 0.5f, 0.46f);
                foreach (float s in new[] { -1f, 1f })
                {
                    wood.Box(bay.At(h.X + s * (h.Half + 0.25f), (h.Foot + h.Spring) * 0.5f, -0.05f), new Vector3(0.48f, h.Spring - h.Foot, 0.05f), bay.FacingOut);
                }

                wood.Tint = Color.white;
            }

            stone.Box(bay.At(middle, first - 0.05f, -0.05f), new Vector3(house.Wide, 0.16f, 0.18f), bay.FacingOut);
            Awning(bay, house.From + 3.6f, 6.8f, 3.45f, 2.0f);
            Room(bay, x0, x1, wall, back, ground, first - 0.25f, inside, house.Dado, new Color(0.74f, 0.62f, 0.52f), ceiling: false);

            // The counter in the window, faced with odd bits of marble, jars let into its top.
            MeshBuilder marble = Mesh(Part.Marble);
            Hole counter = below[0];
            for (int i = 0; i < 6; i++)
            {
                marble.Tint = Any(WhiteMarble, YellowMarble, PurpleMarble, GreenMarble, Porphyry * 1.6f);
                marble.Box(bay.At(counter.X - 1.5f + (i + 0.5f) * 0.5f, 0.6f, 0.2f), new Vector3(0.49f, 0.9f, 0.5f), bay.FacingOut);
            }

            marble.Tint = WhiteMarble * 0.95f;
            marble.Box(bay.At(counter.X, 1.07f, 0.28f), new Vector3(3.0f, 0.08f, 0.8f), bay.FacingOut);
            marble.Tint = Color.white;
            _collision.Box(bay.At(counter.X, 0.6f, 0.3f), new Vector3(3f, 1.1f, 0.8f), bay.FacingOut);

            // The floor above, with the stair's opening along the right wall.
            float sx = x1 - stair, from = 1.5f, run = 5.0f;
            foreach ((float a, float b, float d, float e) in new[] { (x0, sx, wall, back), (sx, x1, from + run - 0.05f, back), (sx, x1, wall, from - 0.35f) })
            {
                Floor(Part.Wood, OldOak * 1.05f, Part.Wood, OldOak * 0.6f, bay.At(a, first, d), bay.At(b, first, d), bay.At(b, first, e), bay.At(a, first, e), 0.24f);
            }

            wood.Tint = OldOak * 0.8f;
            for (float x = x0 + 0.6f; x < sx; x += 1.3f)
            {
                wood.Box(bay.At(x, first - 0.32f, (wall + back) * 0.5f), new Vector3(0.18f, 0.2f, back - wall), bay.FacingOut);
            }

            wood.Tint = OldOak;
            Flight(Part.Wood, new Bay(bay.At((sx + x1) * 0.5f, 0f, from), bay.Along, bay.Out), stair * 0.5f - 0.04f, ground, first, run, 20, open: true);
            wood.Tint = OldOak * 0.9f;
            // A rail up the stair and round its opening.
            Vector3 r0 = bay.At(sx, ground + 1f, from), r1 = bay.At(sx, first + 0.6f, from + run * 0.9f);
            wood.Cylinder(r0, r1 - r0, 0.035f, 0.035f, Vector3.Distance(r0, r1), 6);
            wood.Box(bay.At(sx - 0.04f, first + 0.95f, from + run * 0.5f - 0.2f), new Vector3(0.08f, 0.08f, run), bay.FacingOut);
            wood.Box(bay.At((sx + x1) * 0.5f, first + 0.95f, from - 0.35f), new Vector3(stair, 0.08f, 0.08f), bay.FacingOut);
            for (int i = 0; i <= 5; i++)
            {
                wood.Box(bay.At(sx - 0.04f, first + 0.47f, from - 0.3f + (run - 0.1f) * i / 5f), new Vector3(0.07f, 0.95f, 0.07f), bay.FacingOut);
            }

            wood.Tint = Color.white;
            _collision.Box(bay.At(sx - 0.04f, first + 0.5f, from + run * 0.5f - 0.3f), new Vector3(0.08f, 1f, run - 0.2f), bay.FacingOut);
            _collision.Box(bay.At((sx + x1) * 0.5f, first + 0.5f, from - 0.35f), new Vector3(stair, 1f, 0.08f), bay.FacingOut);
            Room(bay, x0, x1, wall, back, first, first + UpperStorey - 0.1f, new Color(0.94f, 0.90f, 0.82f), new Color(0.80f, 0.62f, 0.44f), OldOak, floored: false); // its floor has the stair's opening

            For(Detail.Inside, () => FurnishTavern(new Bay(bay.At(0f, 0f, 0f), bay.Along, bay.Out), x0, sx, wall, back, ground, first, counter.X));
            _lot.Rooms.Add(new RomanCityView.Box(bay.At(middle, 3.6f, deep * 0.5f), bay.FacingOut, new Vector3(house.Wide, 7.2f, deep)));
            _lot.Fires.Add((bay.At(x0 + 0.65f, ground + 0.62f, back - 0.7f), 0.24f, true));
        }

        private void FurnishTavern(Bay bay, float x0, float x1, float front, float back, float y, float up, float counter)
        {
            MeshBuilder wall = Mesh(Part.Plaster), wood = Mesh(Part.Wood);
            // Hearth in the corner, a pot on it.
            wall.Tint = new Color(0.72f, 0.56f, 0.44f);
            wall.Box(bay.At(x0 + 0.65f, y + 0.28f, back - 0.7f), new Vector3(1.2f, 0.56f, 1.2f), bay.FacingOut);
            wall.Tint = Color.white;
            _collision.Box(bay.At(x0 + 0.65f, y + 0.28f, back - 0.7f), new Vector3(1.2f, 0.56f, 1.2f), bay.FacingOut);
            // Shelves of jars behind the counter's keeper, wine along the back wall.
            wood.Tint = OldOak;
            foreach (float h in new[] { 1.35f, 1.85f })
            {
                wood.Box(bay.At(x0 + 0.17f, y + h, 2.8f), new Vector3(0.32f, 0.05f, 2.8f), bay.FacingOut);
                for (int i = 0; i < 7; i++)
                {
                    Jar(bay.At(x0 + 0.17f, y + h + 0.03f, 1.6f + i * 0.4f), Next(0.2f, 0.34f));
                }
            }

            wood.Tint = Color.white;
            for (int i = 0; i < 7; i++)
            {
                Amphora(bay.At(x0 + 1.7f + i * 0.42f, y, back - 0.22f - 0.05f * (i % 2)), Next(0.85f, 1.0f));
            }

            for (int i = 0; i < 3; i++)
            {
                Mesh(Part.Opening).Cylinder(bay.At(counter - 0.9f + i * 0.9f, 1.112f, 0.3f), Vector3.up, 0.17f, 0.17f, 0.004f, 12);
                Loaves(bay.At(counter - 0.45f + i * 0.8f, 1.115f, 0.2f));
            }

            Someone(Act.Sell, Look.Woman, bay.At(counter, y, 1.05f), bay.At(counter, y, -2f));
            Someone(Act.Talk, Look.Man, bay.At(counter + 0.4f, 0.16f, -0.75f), bay.At(counter, y, 1f));
            // Tables with guests.
            var tables = new[] { new Vector2(x0 + 3.0f, 3.9f), new Vector2(x0 + 5.4f, 3.0f), new Vector2(x0 + 4.4f, 6.2f) };
            for (int i = 0; i < tables.Length; i++)
            {
                if (tables[i].x > x1 - 1.0f)
                {
                    continue;
                }

                Vector3 at = bay.At(tables[i].x, y, tables[i].y);
                Table(at, bay.FacingOut, 1.4f, 0.8f, 0.72f);
                _collision.Box(at + Vector3.up * 0.36f, new Vector3(1.4f, 0.72f, 0.8f), bay.FacingOut);
                Jar(at + Vector3.up * 0.72f, 0.26f);
                Vessel(at + Vector3.up * 0.72f + bay.Along * 0.35f, 0.09f);
                Vessel(at + Vector3.up * 0.72f - bay.Along * 0.4f, 0.12f);
                foreach (float s in new[] { -1f, 1f })
                {
                    Bench(at + bay.Out * (s * 0.72f), bay.FacingOut, 1.3f);
                    if (i != 1 || s < 0f)
                    {
                        Someone(Act.Sit, i == 2 && s > 0f ? Look.Statesman : Look.Man, at + bay.Out * (s * 0.72f) + bay.Along * (0.3f * s), at, 0.47f);
                    }
                }
            }

            LampStand(bay.At(x0 + 2.0f, y, back - 1.2f));
            // Upstairs: three beds, a chest, a table by the window.
            for (int i = 0; i < 3; i++)
            {
                Bed(bay.At(x0 + 0.95f + i * 1.9f, up, back - 1.15f), bay.FacingOut);
            }

            Table(bay.At(x0 + 2.2f, up, front + 1.0f), bay.FacingOut, 1.2f, 0.7f);
            Stool(bay.At(x0 + 1.2f, up, front + 1.1f));
            Stool(bay.At(x0 + 3.2f, up, front + 1.0f));
            Jar(bay.At(x0 + 2.4f, up + 0.75f, front + 1.0f), 0.24f);
            Chest(bay.At(x1 - 0.8f, up, front + 0.7f), bay.FacingOut);
            Someone(Act.Idle, Look.Woman, bay.At(x0 + 4.6f, up, front + 0.55f), bay.At(x0 + 4.6f, up, -10f));
        }

        private void Bed(Vector3 foot, Quaternion turn)
        {
            MeshBuilder wood = Mesh(Part.Wood), cloth = Mesh(Any(Part.ClothOchre, Part.Cloth)), sheet = Mesh(Part.ClothLight);
            wood.Tint = OldOak * 1.05f;
            wood.Box(foot + Vector3.up * 0.36f, new Vector3(0.95f, 0.1f, 2.0f), turn);
            wood.Box(foot + turn * new Vector3(0f, 0.5f, 0.98f), new Vector3(0.95f, 0.7f, 0.07f), turn);
            foreach (float x in new[] { -0.42f, 0.42f })
            {
                foreach (float z in new[] { -0.9f, 0.92f })
                {
                    wood.Box(foot + turn * new Vector3(x, 0.17f, z), new Vector3(0.08f, 0.34f, 0.08f), turn);
                }
            }

            wood.Tint = Color.white;
            sheet.Box(foot + Vector3.up * 0.47f, new Vector3(0.88f, 0.12f, 1.88f), turn);
            cloth.Tint = Color.white * 0.85f;
            cloth.Box(foot + turn * new Vector3(0f, 0.5f, -0.3f), new Vector3(0.94f, 0.12f, 1.3f), turn);
            cloth.Tint = Color.white;
            sheet.Ellipsoid(foot + turn * new Vector3(0f, 0.58f, 0.72f), new Vector3(0.3f, 0.09f, 0.2f), 4, 8);
            _collision.Box(foot + Vector3.up * 0.28f, new Vector3(0.95f, 0.56f, 2.0f), turn);
        }

        private void Chest(Vector3 foot, Quaternion turn)
        {
            MeshBuilder wood = Mesh(Part.Wood), iron = Mesh(Part.Iron);
            wood.Tint = OldOak * 0.9f;
            wood.Box(foot + Vector3.up * 0.28f, new Vector3(1.0f, 0.56f, 0.55f), turn);
            wood.Tint = Color.white;
            foreach (float x in new[] { -0.34f, 0.34f })
            {
                iron.Box(foot + turn * new Vector3(x, 0.29f, 0f), new Vector3(0.06f, 0.58f, 0.57f), turn);
            }

            _collision.Box(foot + Vector3.up * 0.28f, new Vector3(1.0f, 0.56f, 0.55f), turn);
        }

        // ------------------------------------------------------------------ houses round a yard one can enter

        /// <summary>
        /// A ring of houses with a way in from the plaza and one room opposite it that is open to the yard.
        /// Returns the corners of the yard.
        /// </summary>
        private Vector3[] YardBlock(C.Block block, int storeys, float deep, Color paint, Color dado, Action<Bay, float, float> room)
        {
            Vector3[] outer = block.Corners, inner = Widened(outer, -deep);
            House Like() => new House { Storeys = storeys, Paint = paint * Next(0.97f, 1.02f), Dado = dado, Shutters = Paints[1], Plain = true };
            for (int i = 0; i < 4; i++)
            {
                float length = Vector3.Distance(outer[i], outer[(i + 1) % 4]), middle = length * 0.5f, half = i == 0 ? 3.2f : 4.6f;
                var row = new List<House>();
                House a = Like(), b = Like(), c = Like();
                (a.From, a.To, b.From, b.To, c.From, c.To) = (0f, middle - half, middle - half, middle + half, middle + half, length);
                b.Passage = i == 0;
                b.Yard = i == 2 ? room : null;
                row.AddRange(new[] { a, b, c });
                Row(block, On(outer[i], outer[(i + 1) % 4]), deep, inner[i], inner[(i + 1) % 4], row, i);
            }

            return inner;
        }

        /// <summary>The room itself: x runs along its open front, seen from the yard.</summary>
        private void YardRoom(Bay street, House house, float deep)
        {
            const float ground = 0.16f, wall = 0.35f;
            var bay = new Bay(street.At(house.To, 0f, deep), -street.Along, -street.Out);
            float wide = house.Wide, back = deep - 2.3f;
            var way = new[] { new Hole(wide * 0.5f, 4.4f, ground, 3.2f) };
            Color inside = new Color(0.72f, 0.24f, 0.18f);
            Wall(bay, 0f, wide, 0f, GroundStorey, wall, way, Part.Plaster, house.Paint, inside);
            Mesh(Part.Trim).Box(bay.At(wide * 0.5f, 3.35f, -0.03f), new Vector3(5.2f, 0.3f, 0.3f), bay.FacingOut);
            Room(bay, 0.2f, wide - 0.2f, wall, back, ground, 3.95f, inside, new Color(0.20f, 0.13f, 0.12f), new Color(0.9f, 0.86f, 0.78f));
            For(Detail.Inside, () => house.Yard(new Bay(bay.At(wide * 0.5f, ground, wall), bay.Along, bay.Out), wide * 0.5f - 0.2f, back - wall));
            _lot.Rooms.Add(new RomanCityView.Box(bay.At(wide * 0.5f, 2f, back * 0.5f), bay.FacingOut, new Vector3(wide, 4f, back)));
        }

        /// <summary>A covered walk round all four sides of a yard.</summary>
        private void Peristyle(Vector3[] c, float y, float walk, bool marble, Color floor)
        {
            Vector3[] line = Widened(c, -walk);
            MeshBuilder wood = Mesh(Part.Wood), paving = Mesh(Part.Walkway), trim = Mesh(Part.Trim);
            for (int i = 0; i < 4; i++)
            {
                int j = (i + 1) % 4;
                Vector3 up = Vector3.up;
                Mesh(Part.RoofTile).NewPiece();
                Roof(line[j] + up * 3.05f, line[i] + up * 3.05f, c[i] + up * 3.95f, c[j] + up * 3.95f);
                wood.Tint = OldOak;
                Vector3 along = line[j] - line[i];
                wood.Box((line[i] + line[j]) * 0.5f + up * 2.92f, new Vector3(0.22f, 0.24f, along.magnitude + 0.2f), Quaternion.LookRotation(along));
                wood.Tint = Color.white;
                paving.Tint = floor;
                Level(paving, c[i] + up * y, c[j] + up * y, line[j] + up * y, line[i] + up * y, up);
                paving.Tint = Color.white;
                trim.Box((line[i] + line[j]) * 0.5f + up * (y - 0.04f), new Vector3(0.4f, 0.14f, along.magnitude), Quaternion.LookRotation(along));
                int columns = Mathf.Max(2, Mathf.RoundToInt(along.magnitude / 2.7f));
                for (int k = 0; k < columns; k++)
                {
                    Vector3 foot = Vector3.Lerp(line[i], line[j], k / (float)columns) + up * y;
                    if (i == 0 && Mathf.Abs(k / (float)columns - 0.5f) * along.magnitude < 1.5f || i == 2 && Mathf.Abs(k / (float)columns - 0.5f) * along.magnitude < 1.5f)
                    {
                        continue; // the way in and the open room stay clear
                    }

                    if (marble)
                    {
                        int kk = k;
                        For(Detail.Near, () => Column(foot, 0.2f, 2.8f - y + 0.0f, 1, kk % 2 == 0 ? WhiteMarble : YellowMarble, Quaternion.LookRotation(along)));
                        For(Detail.Far, () => Column(foot, 0.2f, 2.8f - y, 0, WhiteMarble, Quaternion.LookRotation(along)));
                    }
                    else
                    {
                        MeshBuilder post = Mesh(Part.Plaster);
                        post.Tint = new Color(0.60f, 0.24f, 0.18f);
                        post.Cylinder(foot, up, 0.2f, 0.19f, 1.1f, 8, caps: false);
                        post.Tint = new Color(0.98f, 0.95f, 0.88f);
                        post.Cylinder(foot + up * 1.1f, up, 0.185f, 0.16f, 1.72f - y, 8, caps: false);
                        post.Tint = Color.white;
                    }

                    _collision.Box(foot + up * 1.4f, new Vector3(0.4f, 2.8f, 0.4f), Quaternion.identity);
                }
            }

            _collision.Quad(c[0] + Vector3.up * y, c[1] + Vector3.up * y, c[2] + Vector3.up * y, c[3] + Vector3.up * y, Vector3.up);
        }

        // ------------------------------------------------------------------ the town house

        private void BuildVilla(C.Block block)
        {
            Vector3[] c = YardBlock(block, 2, 8.6f, new Color(1.02f, 0.94f, 0.80f), new Color(0.58f, 0.2f, 0.15f), DiningRoom);
            const float y = 0.16f, walk = 2.7f;
            Peristyle(c, y, walk, true, new Color(0.94f, 0.88f, 0.80f));
            Vector3[] garden = Widened(c, -walk - 0.2f);
            Earth(garden, 0.17f, 0.12f, 0.1f);
            // Painted panels round the walk, as in Pompeii: red fields in ochre frames over a black foot.
            for (int i = 0; i < 4; i++)
            {
                Bay wall = On(c[(i + 1) % 4], c[i]); // its depth runs into the house
                float length = Vector3.Distance(c[i], c[(i + 1) % 4]);
                int fields = Mathf.RoundToInt(length / 2.3f);
                MeshBuilder paint = Mesh(Part.Plaster);
                for (int k = 0; k < fields; k++)
                {
                    float a = length * k / fields, b = length * (k + 1) / fields;
                    if ((i == 0 || i == 2) && Mathf.Abs((a + b) * 0.5f - length * 0.5f) < 3.6f)
                    {
                        continue;
                    }

                    void Patch(float x0, float x1, float y0, float y1, float off, Color colour)
                    {
                        paint.Tint = colour;
                        paint.Quad(wall.At(x0, y0, off), wall.At(x1, y0, off), wall.At(x1, y1, off), wall.At(x0, y1, off), -wall.Out);
                    }

                    Patch(a, b, y, 0.9f, -0.012f, new Color(0.16f, 0.12f, 0.12f));
                    Patch(a, b, 0.9f, 2.85f, -0.012f, new Color(0.98f, 0.70f, 0.32f));
                    Patch(a + 0.18f, b - 0.18f, 1.05f, 2.7f, -0.02f, k % 2 == 0 ? new Color(0.66f, 0.17f, 0.13f) : new Color(0.20f, 0.36f, 0.42f));
                    paint.Tint = Color.white;
                    if (k % 2 == 0)
                    {
                        For(Detail.Near, () => Wreath(Mesh(Part.Gold), wall.At((a + b) * 0.5f, 1.9f, -0.04f), wall.Along, -wall.Out, 0.24f));
                    }
                }
            }

            // The pool, statues and beds of box round it.
            Vector3 middle = (c[0] + c[1] + c[2] + c[3]) * 0.25f;
            Bay axis = On(c[0], c[1]);
            var bay = new Bay(middle, axis.Along, axis.Out);
            MeshBuilder marble = Mesh(Part.Marble), trim = Mesh(Part.Trim);
            const float half = 2.1f, reach = 4.6f;
            foreach (float s in new[] { -1f, 1f })
            {
                marble.Box(bay.At(s * half, 0.34f, 0f), new Vector3(0.42f, 0.42f, reach * 2f + 0.42f), bay.FacingOut);
                marble.Box(bay.At(0f, 0.34f, s * reach), new Vector3(half * 2f, 0.42f, 0.42f), bay.FacingOut);
                _collision.Box(bay.At(s * half, 0.34f, 0f), new Vector3(0.42f, 0.42f, reach * 2f), bay.FacingOut);
                _collision.Box(bay.At(0f, 0.34f, s * reach), new Vector3(half * 2f, 0.42f, 0.42f), bay.FacingOut);
                foreach (float e in new[] { -1f, 1f })
                {
                    Vector3 foot = bay.At(s * (half + 1.6f), 0.17f, e * (reach - 0.6f));
                    marble.Box(foot + Vector3.up * 0.4f, new Vector3(0.6f, 0.8f, 0.6f), bay.FacingOut);
                    Figure(s * e > 0f ? oratorStatue : legionaryStatue, Part.Statue, foot + Vector3.up * 0.8f, Quaternion.LookRotation(bay.Along * -s), 1.35f, e > 0f);
                    _collision.Box(foot + Vector3.up * 0.8f, new Vector3(0.6f, 1.6f, 0.6f), bay.FacingOut);
                    Tree(Growth.Bush, bay.At(s * (half + 1.7f), 0.17f, e * 1.3f), 0.7f);
                    Tree(Growth.Bush, bay.At(s * (half + 1.5f), 0.17f, e * 2.7f), 0.6f);
                }
            }

            Mesh(Part.Water).Quad(bay.At(-half, 0.45f, -reach), bay.At(half, 0.45f, -reach), bay.At(half, 0.45f, reach), bay.At(-half, 0.45f, reach), Vector3.up);
            trim.Lathe(bay.At(0f, 0.2f, 0f), new[] { new Vector2(0.3f, 0f), new Vector2(0.18f, 0.4f), new Vector2(0.16f, 0.9f), new Vector2(0.75f, 1.12f), new Vector2(0.8f, 1.22f), new Vector2(0.62f, 1.2f), new Vector2(0.01f, 1.05f) }, 14);
            _collision.Cylinder(bay.At(0f, 0.2f, 0f), Vector3.up, 0.3f, 0.6f, 1.2f, 7);
            foreach (float s in new[] { -1f, 1f })
            {
                Tree(Growth.Cypress, bay.At(s * (half + 3.2f), 0.17f, reach + 0.2f), 0.55f);
                _collision.Cylinder(bay.At(s * (half + 3.2f), 0.17f, reach + 0.2f), Vector3.up, 0.2f, 0.2f, 2f, 6);
            }

            Someone(Act.Talk, Look.Statesman, bay.At(-0.6f, y, -reach - 1.6f), bay.At(0.7f, y, -reach - 1.4f));
            Someone(Act.Talk, Look.Statesman, bay.At(0.7f, y, -reach - 1.3f), bay.At(-0.6f, y, -reach - 1.6f));
            Someone(Act.Idle, Look.Woman, bay.At(half + 1.0f, 0.17f, 1.2f), bay.At(0f, y, 0f));
        }

        /// <summary>Three couches round a low table, wine and fruit, lamps: a dinner that is about to begin.</summary>
        private void DiningRoom(Bay bay, float half, float deep)
        {
            MeshBuilder wood = Mesh(Part.Wood), marble = Mesh(Part.Marble), gold = Mesh(Part.Gold);
            void Couch(Vector3 at, Quaternion turn, float wide)
            {
                wood.Tint = new Color(0.50f, 0.28f, 0.20f);
                wood.Box(at + Vector3.up * 0.25f, new Vector3(wide, 0.18f, 1.0f), turn);
                wood.Box(at + turn * new Vector3(0f, 0.55f, 0.52f), new Vector3(wide, 0.5f, 0.08f), turn);
                foreach (float s in new[] { -1f, 1f })
                {
                    gold.Cylinder(at + turn * new Vector3(s * (wide * 0.5f - 0.1f), 0f, -0.42f), Vector3.up, 0.05f, 0.08f, 0.18f, 7);
                    gold.Cylinder(at + turn * new Vector3(s * (wide * 0.5f - 0.1f), 0f, 0.42f), Vector3.up, 0.05f, 0.08f, 0.18f, 7);
                }

                wood.Tint = Color.white;
                Mesh(Part.Cloth).Box(at + Vector3.up * 0.41f, new Vector3(wide - 0.06f, 0.16f, 0.94f), turn);
                int cushions = Mathf.RoundToInt(wide / 0.9f);
                for (int i = 0; i < cushions; i++)
                {
                    Mesh(i % 2 == 0 ? Part.ClothOchre : Part.ClothLight).Ellipsoid(at + turn * new Vector3(Mathf.Lerp(-wide * 0.5f, wide * 0.5f, (i + 0.5f) / cushions), 0.58f, 0.3f), new Vector3(0.28f, 0.14f, 0.18f), 5, 9);
                }

                _collision.Box(at + Vector3.up * 0.25f, new Vector3(wide, 0.5f, 1f), turn);
                _collision.Box(at + turn * new Vector3(0f, 0.4f, 0.52f), new Vector3(wide, 0.8f, 0.08f), turn);
            }

            Couch(bay.At(0f, 0f, deep - 0.75f), bay.FacingOut, 3.4f);
            Couch(bay.At(-2.65f, 0f, deep - 2.4f), Quaternion.LookRotation(-bay.Along), 2.6f);
            Couch(bay.At(2.65f, 0f, deep - 2.4f), Quaternion.LookRotation(bay.Along), 2.6f);
            marble.Tint = YellowMarble;
            marble.Lathe(bay.At(0f, 0f, deep - 2.4f), new[] { new Vector2(0.4f, 0f), new Vector2(0.12f, 0.1f), new Vector2(0.12f, 0.48f), new Vector2(0.72f, 0.52f), new Vector2(0.72f, 0.58f), new Vector2(0.01f, 0.58f) }, 20);
            marble.Tint = Color.white;
            _collision.Box(bay.At(0f, 0.3f, deep - 2.4f), new Vector3(1.2f, 0.6f, 1.2f), bay.FacingOut);
            Vessel(bay.At(-0.3f, 0.58f, deep - 2.3f), 0.2f);
            Heap(bay.At(0.25f, 0.58f, deep - 2.6f), 0.2f, new Color(0.62f, 0.2f, 0.32f));
            Jar(bay.At(0.3f, 0.58f, deep - 2.1f), 0.3f);
            LampStand(bay.At(-half + 0.5f, 0f, deep - 0.5f));
            LampStand(bay.At(half - 0.5f, 0f, deep - 0.5f));
            for (int i = 0; i < 6; i++) // a floor of black and white stones
            {
                for (int k = 0; k < 6; k++)
                {
                    marble.Tint = (i + k) % 2 == 0 ? Color.white * 0.95f : new Color(0.24f, 0.22f, 0.22f);
                    Level(marble, bay.At(Mathf.Lerp(-half, half, i / 6f), 0.018f, deep * k / 6f), bay.At(Mathf.Lerp(-half, half, (i + 1) / 6f), 0.018f, deep * k / 6f), bay.At(Mathf.Lerp(-half, half, (i + 1) / 6f), 0.018f, deep * (k + 1) / 6f), bay.At(Mathf.Lerp(-half, half, i / 6f), 0.018f, deep * (k + 1) / 6f), Vector3.up);
                }
            }

            marble.Tint = Color.white;
            Someone(Act.Sit, Look.Statesman, bay.At(-0.6f, 0f, deep - 0.95f), bay.At(-0.3f, 0f, 0f), 0.5f);
            Someone(Act.Sit, Look.Man, bay.At(0.7f, 0f, deep - 0.95f), bay.At(0f, 0f, 0f), 0.5f);
            Someone(Act.Idle, Look.Man, bay.At(-half + 1.0f, 0f, 0.8f), bay.At(0f, 0f, deep));
        }

        // ------------------------------------------------------------------ the gladiators' school

        private void BuildLudus(C.Block block)
        {
            Vector3[] c = YardBlock(block, 2, 6.6f, new Color(0.98f, 0.88f, 0.72f), new Color(0.50f, 0.22f, 0.17f), Armoury);
            const float y = 0.16f, walk = 2.4f;
            Peristyle(c, y, walk, false, new Color(0.78f, 0.72f, 0.64f));
            Vector3[] yard = Widened(c, -walk - 0.2f);
            Earth(yard, 0.17f, 1.0f, 0.75f);
            Vector3 middle = (c[0] + c[1] + c[2] + c[3]) * 0.25f;
            Bay axis = On(c[0], c[1]);
            var bay = new Bay(middle, axis.Along, axis.Out);
            MeshBuilder wood = Mesh(Part.Wood), sack = Mesh(Part.ClothLight);

            // A ring of posts and rails to practise in, open on two sides.
            const int posts = 22;
            const float a = 5.2f, b = 6.4f;
            Vector3 Ring(int i) => bay.At(Mathf.Cos(i * Mathf.PI * 2f / posts) * a, 0.17f, Mathf.Sin(i * Mathf.PI * 2f / posts) * b);
            for (int i = 0; i < posts; i++)
            {
                wood.Tint = OldOak * Next(0.85f, 1.1f);
                wood.Cylinder(Ring(i), Vector3.up, 0.09f, 0.08f, 1.15f, 7);
                if (i % 11 == 5)
                {
                    continue;
                }

                foreach (float h in new[] { 0.5f, 0.98f })
                {
                    Vector3 p = Ring(i) + Vector3.up * h, q = Ring(i + 1) + Vector3.up * h;
                    wood.Box((p + q) * 0.5f, new Vector3(0.05f, 0.14f, Vector3.Distance(p, q) + 0.1f), Quaternion.LookRotation(q - p));
                }

                Vector3 m = (Ring(i) + Ring(i + 1)) * 0.5f;
                _collision.Box(m + Vector3.up * 0.6f, new Vector3(0.12f, 1.2f, Vector3.Distance(Ring(i), Ring(i + 1))), Quaternion.LookRotation(Ring(i + 1) - Ring(i)));
            }

            // Posts to strike at, hacked and wrapped in straw, with a man at each.
            foreach ((float x, float z, bool dummy) in new[] { (-1.9f, -3.2f, false), (2.2f, -2.6f, true), (-2.3f, 2.4f, true), (1.9f, 3.0f, false) })
            {
                Vector3 foot = bay.At(x, 0.17f, z);
                wood.Tint = OldOak * 0.95f;
                wood.Cylinder(foot, Vector3.up, 0.13f, 0.11f, 1.9f, 9);
                wood.Tint = Hemp;
                wood.Cylinder(foot + Vector3.up * 0.75f, Vector3.up, 0.17f, 0.17f, 0.6f, 9);
                if (dummy)
                {
                    wood.Tint = OldOak * 0.9f;
                    wood.Box(foot + Vector3.up * 1.42f, new Vector3(1.3f, 0.09f, 0.09f), bay.FacingOut);
                    sack.Tint = new Color(0.80f, 0.68f, 0.46f);
                    sack.Ellipsoid(foot + Vector3.up * 1.2f, new Vector3(0.28f, 0.42f, 0.22f), 6, 9);
                    sack.Ellipsoid(foot + Vector3.up * 1.8f, Vector3.one * 0.15f, 5, 8);
                    sack.Tint = Color.white;
                }

                _collision.Cylinder(foot, Vector3.up, 0.18f, 0.18f, 1.9f, 7);
                Someone(Act.Strike, Look.Fighter, foot + bay.Along * (x > 0f ? -1.05f : 1.05f), foot);
            }

            Someone(Act.Idle, Look.Man, bay.At(0f, 0.17f, 0f), bay.At(-2f, 0f, -3f));
            wood.Tint = Color.white;
            // Racks of wooden swords and wicker shields, water, benches where the others wait.
            foreach (float s in new[] { -1f, 1f })
            {
                Vector3 rack = bay.At(s * (a + 1.3f), 0.17f, -1f);
                Quaternion turn = Quaternion.LookRotation(bay.Along * s);
                wood.Tint = OldOak;
                foreach (float x in new[] { -1f, 1f })
                {
                    wood.Box(rack + turn * new Vector3(x, 0.6f, 0f), new Vector3(0.09f, 1.2f, 0.09f), turn);
                }

                wood.Box(rack + Vector3.up * 1.05f, new Vector3(2.2f, 0.08f, 0.12f), turn);
                wood.Box(rack + Vector3.up * 0.3f, new Vector3(2.2f, 0.08f, 0.12f), turn);
                for (int i = 0; i < 6; i++)
                {
                    Vector3 low = rack + turn * new Vector3(-0.85f + i * 0.34f, 0.32f, 0.02f);
                    wood.Tint = OldOak * 1.25f;
                    wood.Box(low + Vector3.up * 0.45f, new Vector3(0.05f, 0.8f, 0.025f), turn);
                    wood.Box(low + Vector3.up * 0.76f, new Vector3(0.16f, 0.04f, 0.05f), turn);
                }

                wood.Tint = Color.white;
                _collision.Box(rack + Vector3.up * 0.6f, new Vector3(2.2f, 1.2f, 0.3f), turn);
                Vector3 bench = bay.At(s * (a + 1.6f), 0.17f, 3.4f);
                Bench(bench, turn, 2.4f);
                Someone(Act.Sit, Look.Fighter, bench + bay.Out * 0.5f, middle, 0.47f);
                if (s > 0f)
                {
                    Someone(Act.Sit, Look.Fighter, bench - bay.Out * 0.6f, middle, 0.47f);
                }
            }

            wood.Tint = OldOak * 0.8f;
            wood.Lathe(bay.At(-a - 1.4f, 0.17f, -4.2f), new[] { new Vector2(0.42f, 0f), new Vector2(0.52f, 0.45f), new Vector2(0.46f, 0.9f), new Vector2(0.4f, 0.9f), new Vector2(0.42f, 0.7f) }, 12);
            _collision.Cylinder(bay.At(-a - 1.4f, 0.17f, -4.2f), Vector3.up, 0.5f, 0.46f, 0.9f, 8);
            wood.Tint = Color.white;
        }

        /// <summary>Where the arms are kept: shields on the wall, helmets on a shelf, a bunk for the man who guards them.</summary>
        private void Armoury(Bay bay, float half, float deep)
        {
            MeshBuilder wood = Mesh(Part.Wood), bronze = Mesh(Part.Bronze), iron = Mesh(Part.Iron), hide = Mesh(Part.Cloth);
            for (int i = 0; i < 5; i++)
            {
                Vector3 at = bay.At(-half + 1.0f + i * (half * 2f - 2f) / 4f, 2.1f, deep - 0.12f);
                MeshBuilder face = i % 2 == 0 ? hide : bronze;
                face.Ellipsoid(at, Vector3.one * (i % 2 == 0 ? 0.42f : 0.38f), 6, 14); // the wall takes the back half
                bronze.Ellipsoid(at - bay.Out * 0.40f, Vector3.one * 0.09f, 5, 9);
            }

            wood.Tint = OldOak;
            foreach (float s in new[] { -1f, 1f })
            {
                wood.Box(bay.At(s * (half - 0.25f), 1.3f, deep * 0.55f), new Vector3(0.45f, 0.06f, deep * 0.6f), bay.FacingOut);
                wood.Box(bay.At(s * (half - 0.25f), 0.65f, deep * 0.55f), new Vector3(0.45f, 0.06f, deep * 0.6f), bay.FacingOut);
                _collision.Box(bay.At(s * (half - 0.25f), 0.7f, deep * 0.55f), new Vector3(0.5f, 1.4f, deep * 0.6f), bay.FacingOut);
                for (int i = 0; i < 4; i++)
                {
                    // Gladiators' helmets: a dome, a broad brim, a crest.
                    Vector3 foot = bay.At(s * (half - 0.25f), 1.33f, deep * (0.33f + i * 0.15f));
                    bronze.Lathe(foot, new[] { new Vector2(0.11f, 0f), new Vector2(0.13f, 0.13f), new Vector2(0.21f, 0.15f), new Vector2(0.21f, 0.165f), new Vector2(0.13f, 0.17f), new Vector2(0.11f, 0.26f), new Vector2(0.01f, 0.31f) }, 12);
                    bronze.Box(foot + Vector3.up * 0.33f, new Vector3(0.24f, 0.12f, 0.03f), bay.FacingOut);
                    Vector3 low = bay.At(s * (half - 0.25f), 0.7f, deep * (0.33f + i * 0.15f));
                    iron.Box(low, new Vector3(0.05f, 0.02f, 0.62f), bay.FacingOut * Quaternion.Euler(0f, 90f + i * 9f, 0f));
                    wood.Box(low + bay.Along * (s * 0.0f), new Vector3(0.14f, 0.05f, 0.06f), bay.FacingOut * Quaternion.Euler(0f, 90f + i * 9f, 0f));
                }
            }

            wood.Tint = Color.white;
            Table(bay.At(0f, 0f, deep * 0.55f), bay.FacingOut, 1.8f, 0.85f);
            _collision.Box(bay.At(0f, 0.4f, deep * 0.55f), new Vector3(1.8f, 0.8f, 0.85f), bay.FacingOut);
            iron.Box(bay.At(-0.3f, 0.77f, deep * 0.55f), new Vector3(0.06f, 0.02f, 0.66f), bay.FacingOut * Quaternion.Euler(0f, 70f, 0f));
            Jar(bay.At(0.6f, 0.75f, deep * 0.6f), 0.26f);
            Chest(bay.At(1.4f, 0f, deep - 0.5f), bay.FacingOut);
            Someone(Act.Idle, Look.Guard, bay.At(-0.2f, 0f, deep * 0.55f + 0.85f), bay.At(0f, 0f, 0f));
        }

        // ------------------------------------------------------------------ the baths

        /// <summary>The baths: a hall to undress in behind a columned porch, then the round hot room under its dome, lit by the eye in the top.</summary>
        private void BuildBaths(C.Block block)
        {
            Vector3[] c = block.Corners;
            Bay front = On(c[0], c[1]);
            float wide = Vector3.Distance(c[0], c[1]), middle = wide * 0.5f;
            var bay = new Bay(front.At(middle, 0f, 0f), front.Along, front.Out);
            const float hall = 7f, inner = 9.6f, radius = 8.6f, low = 7.6f, drum = 8.4f, floor = 0.32f, start = 2.6f;
            Vector3 centre = bay.At(0f, 0f, start + inner + radius + 0.4f);
            Color outer = new Color(1.0f, 0.90f, 0.76f), dado = new Color(0.36f, 0.48f, 0.46f);
            MeshBuilder wall = Mesh(Part.Plaster), trim = Mesh(Part.Trim), marble = Mesh(Part.Marble), brick = Mesh(Part.Brick);

            // The undressing hall.
            var door = new Hole(0f, 2.8f, floor, 3.2f, 1.4f);
            var hallBay = new Bay(bay.At(0f, 0f, start), bay.Along, bay.Out);
            Solid(Part.Trim, bay.At(0f, floor * 0.5f, start * 0.5f - 0.2f), new Vector3(hall * 2f + 0.6f, floor, start + 0.6f), bay.FacingOut);
            Wall(hallBay, -hall, hall, 0f, low, 0.5f, new[] { new Hole(-4.6f, 1.6f, 2.8f, 5.0f, 0.8f), door, new Hole(4.6f, 1.6f, 2.8f, 5.0f, 0.8f) }, Part.Plaster, outer, new Color(0.92f, 0.82f, 0.66f), dado, 1.4f);
            Room(hallBay, -hall, hall, 0.5f, inner - 1.2f, floor, low - 0.3f, new Color(0.92f, 0.82f, 0.66f), dado, new Color(0.9f, 0.9f, 0.88f), Part.Marble, through: new Hole(hall, 2.2f, floor, 2.9f, 1.1f));
            wall.Tint = dado * 1.2f;
            Reveal(wall, new Bay(hallBay.At(0f, 0f, inner - 1.2f), bay.Along, bay.Out), new Hole(0f, 2.2f, floor, 2.9f, 1.1f), 0f, 1.1f, sill: false);
            wall.Tint = Color.white;
            foreach (float s in new[] { -1f, 1f }) // its sides are thick enough to stop at
            {
                _collision.Box(hallBay.At(s * 1.3f, floor + 1.5f, inner - 0.4f), new Vector3(0.4f, 3.2f, 1.7f), bay.FacingOut);
            }

            _collision.Box(hallBay.At(0f, floor + 3.6f, inner - 0.4f), new Vector3(2.6f, 1.4f, 1.7f), bay.FacingOut);
            const int across = 6;
            for (int i = 0; i < across; i++)
            {
                float x = Mathf.Lerp(-hall + 0.5f, hall - 0.5f, i / (float)(across - 1));
                Vector3 foot = bay.At(x, floor, 0.7f);
                For(Detail.Near, () => Column(foot, 0.36f, low - floor - 1.0f, 1, GreenMarble, bay.FacingIn));
                For(Detail.Far, () => Column(foot, 0.36f, low - floor - 1.0f, 0, GreenMarble, bay.FacingIn));
                _collision.Box(foot + Vector3.up * 2f, new Vector3(0.75f, 4f, 0.75f), bay.FacingOut);
            }

            float top = Entablature(bay, hall, low - 1.0f, 0.3f, start + 0.4f, 1.05f, new Color(0.84f, 0.74f, 0.64f));
            Pediment(bay, hall + 0.15f, top, 2.6f, 0.1f, start + 0.4f, 0.5f);

            // Shops on both sides of the porch.
            foreach (float s in new[] { -1f, 1f })
            {
                var house = new House { From = s < 0f ? 0f : middle + hall + 0.2f, To = s < 0f ? middle - hall - 0.2f : wide, Storeys = 2, Paint = outer, Dado = Dados[1], Shutters = Paints[2], Arched = true };
                StreetFront(front, house, true, s < 0f, s > 0f);
                _collision.Quad(front.At(house.From, 0f, 0f), front.At(house.To, 0f, 0f), front.At(house.To, 9f, 0f), front.At(house.From, 9f, 0f), -front.Out);
                float x = s < 0f ? house.To : house.From;
                wall.Tint = outer * 0.95f;
                wall.Quad(front.At(x, 0f, 0f), front.At(x, 0f, start + 0.3f), front.At(x, low, start + 0.3f), front.At(x, low, 0f), bay.Along * -s);
                _collision.Quad(front.At(x, 0f, 0f), front.At(x, 0f, start + 0.3f), front.At(x, low, start + 0.3f), front.At(x, low, 0f), bay.Along * -s);
                wall.Quad(front.At(house.From, house.Eaves, 0f), front.At(house.To, house.Eaves, 0f), front.At(house.To, low + 0.6f, 0f), front.At(house.From, low + 0.6f, 0f), -front.Out);
                wall.Tint = Color.white;
            }

            // The other sides: high blind walls with buttresses and lunettes.
            for (int i = 1; i < 4; i++)
            {
                Bay side = On(c[i], c[(i + 1) % 4]);
                float length = Vector3.Distance(c[i], c[(i + 1) % 4]);
                int count = Mathf.RoundToInt(length / 6f);
                var windows = new List<Hole>();
                for (int k = 0; k < count; k++)
                {
                    windows.Add(new Hole(length * (k + 0.5f) / count, 2.8f, 3.9f, 4.7f, 1.4f));
                }

                wall.Tint = outer * 0.98f;
                Panel(wall, side, 0f, length, 0f, low + 0.6f, windows);
                foreach (Hole w in windows)
                {
                    Reveal(wall, side, w, 0f, 0.4f);
                    wall.Tint = Gloom * 1.5f;
                    wall.Quad(side.At(w.X - w.Half, w.Foot, 0.4f), side.At(w.X + w.Half, w.Foot, 0.4f), side.At(w.X + w.Half, w.Top, 0.4f), side.At(w.X - w.Half, w.Top, 0.4f), -side.Out);
                    wall.Tint = outer * 0.98f;
                }

                wall.Tint = Color.white;
                for (int k = 0; k <= count; k++)
                {
                    Solid(Part.Brick, side.At(Mathf.Clamp(length * k / count, 0.5f, length - 0.5f), 3.2f, -0.1f), new Vector3(0.9f, 6.4f, 0.7f), side.FacingOut);
                }

                trim.Box(side.At(length * 0.5f, low + 0.6f, -0.05f), new Vector3(length + 0.3f, 0.3f, 0.5f), side.FacingOut);
                _collision.Quad(side.At(0f, 0f, 0f), side.At(length, 0f, 0f), side.At(length, 12f, 0f), side.At(0f, 12f, 0f), -side.Out);
            }

            // The flat roof between the walls and the drum.
            const int round = 20;
            MeshBuilder flat = Mesh(Part.Walkway);
            flat.Tint = new Color(0.86f, 0.78f, 0.68f);
            Vector3[] rim = Widened(c, 0f);
            Vector3 Reach(Vector3 way)
            {
                float best = 99f;
                for (int i = 0; i < 4; i++)
                {
                    Bay side = On(rim[i], rim[(i + 1) % 4]);
                    float towards = -Vector3.Dot(way, side.Out);
                    if (towards > 1e-3f)
                    {
                        best = Mathf.Min(best, Vector3.Dot(centre - rim[i], side.Out) / towards);
                    }
                }

                return centre + way * best;
            }

            for (int i = 0; i < round * 2; i++)
            {
                float a0 = i * Mathf.PI / round, a1 = (i + 1) * Mathf.PI / round;
                Vector3 w0 = new Vector3(Mathf.Cos(a0), 0f, Mathf.Sin(a0)), w1 = new Vector3(Mathf.Cos(a1), 0f, Mathf.Sin(a1));
                Vector3 up = Vector3.up * (low + 0.4f);
                Level(flat, centre + w0 * (radius + 0.6f) + up, centre + w1 * (radius + 0.6f) + up, Reach(w1) + up, Reach(w0) + up, Vector3.up);
            }

            flat.Tint = Color.white;

            // The round room: a wall of twenty flat pieces with niches between half columns, the first one open.
            float half = radius * Mathf.Tan(Mathf.PI / round);
            Color warm = new Color(0.74f, 0.65f, 0.53f);
            for (int i = 0; i < round; i++)
            {
                Vector3 way = Quaternion.AngleAxis(i * 360f / round, Vector3.up) * -bay.Out;
                // Looking from the middle outwards; its depth runs into the wall.
                var piece = new Bay(centre + way * radius, Vector3.Cross(Vector3.up, way), way);
                bool open = i == 0, niche = i % 5 == 0 || i % 5 == 2;
                var holes = open ? new[] { new Hole(0f, 2.2f, floor, 2.9f, 1.1f) } : niche ? new[] { new Hole(0f, 1.5f, 1.0f, 3.2f, 0.75f) } : NoHoles;
                marble.Tint = (i % 2 == 0 ? PurpleMarble : YellowMarble) * 0.75f;
                Panel(marble, piece, -half, half, floor, 1.9f, holes);
                marble.Tint = Color.white;
                wall.Tint = warm;
                Panel(wall, piece, -half, half, 1.9f, drum, holes);
                wall.Tint = Color.white;
                foreach (Hole hole in holes)
                {
                    wall.Tint = dado * 1.2f;
                    Reveal(wall, piece, hole, 0f, 0.8f, sill: niche && !open);
                    if (!open)
                    {
                        wall.Quad(piece.At(hole.X - hole.Half, hole.Foot, 0.8f), piece.At(hole.X + hole.Half, hole.Foot, 0.8f), piece.At(hole.X + hole.Half, hole.Top, 0.8f), piece.At(hole.X - hole.Half, hole.Top, 0.8f), -piece.Out);
                        Figure(i % 2 == 0 ? oratorStatue : legionaryStatue, Part.Statue, piece.At(0f, hole.Foot, 0.4f), Quaternion.LookRotation(-piece.Out), 1.9f, i > 10);
                    }

                    wall.Tint = Color.white;
                }

                Stop(piece, -half - 0.1f, half + 0.1f, 0f, drum, 0.4f, holes);
                // The drum outside, above the flat roof.
                var shell = new Bay(centre + way * (radius + 0.7f), piece.Along, -way);
                float shellHalf = (radius + 0.7f) * Mathf.Tan(Mathf.PI / round);
                brick.Quad(shell.At(-shellHalf, low, 0f), shell.At(shellHalf, low, 0f), shell.At(shellHalf, drum + 1.6f, 0f), shell.At(-shellHalf, drum + 1.6f, 0f), way);
                Vector3 post = piece.At(half, 0f, -0.1f);
                For(Detail.Inside, () => Column(post + Vector3.up * floor, 0.2f, drum - floor - 0.4f, 1, WhiteMarble, piece.FacingIn));
            }

            // Ring cornice, coffered dome inside, lead and tiles outside, the eye in the top.
            const float eye = 1.7f;
            var outside = new List<Vector2> { new Vector2(radius + 1.0f, drum + 1.5f), new Vector2(radius + 1.0f, drum + 1.8f) };
            var within = new List<Vector2>();
            const int bands = 11;
            for (int i = 0; i <= bands; i++)
            {
                float a = i / (float)bands * Mathf.Acos(eye / radius);
                within.Add(new Vector2(Mathf.Cos(a) * radius, drum + Mathf.Sin(a) * radius * 0.86f));
                if (i >= 2)
                {
                    outside.Add(new Vector2(Mathf.Cos(a) * (radius + 0.55f), drum + 0.55f + Mathf.Sin(a) * radius * 0.86f));
                }
            }

            outside.Add(new Vector2(eye, within[bands].y + 0.6f));
            outside.Add(new Vector2(eye, within[bands].y));
            MeshBuilder tiles = Mesh(Part.RoofTile);
            tiles.Tint = new Color(0.94f, 0.88f, 0.84f);
            tiles.Lathe(centre, outside.ToArray(), 36);
            tiles.Tint = Color.white;
            within.Reverse();
            wall.Tint = new Color(0.68f, 0.62f, 0.53f);
            wall.Lathe(centre, within.ToArray(), 40);
            wall.Tint = Color.white;
            trim.Lathe(centre, new[] { new Vector2(radius - 0.45f, drum + 0.1f), new Vector2(radius - 0.45f, drum - 0.2f), new Vector2(radius - 0.2f, drum - 0.4f), new Vector2(radius, drum - 0.5f) }, 40);

            // The floor, and the basin in the middle: three steps up, then hot water.
            Vector3 up2 = Vector3.up * floor;
            marble.Tint = new Color(0.72f, 0.70f, 0.68f);
            Disc(marble, centre + up2, radius + 0.1f, 40);
            Level(marble, bay.At(-1.2f, floor + 0.005f, start + inner - 1.6f), bay.At(1.2f, floor + 0.005f, start + inner - 1.6f), bay.At(1.2f, floor + 0.005f, start + inner + 1.6f), bay.At(-1.2f, floor + 0.005f, start + inner + 1.6f), Vector3.up);
            marble.Tint = Color.white;
            Disc(_collision, centre + up2, radius + 0.3f, 24);
            _collision.Quad(hallBay.At(-1.3f, floor, inner - 1.4f), hallBay.At(1.3f, floor, inner - 1.4f), hallBay.At(1.3f, floor, inner + 1.2f), hallBay.At(-1.3f, floor, inner + 1.2f), Vector3.up);
            marble.Lathe(centre + up2, new[]
            {
                new Vector2(5.4f, 0f), new Vector2(5.4f, 0.2f), new Vector2(5.05f, 0.2f), new Vector2(5.05f, 0.4f), new Vector2(4.7f, 0.4f), new Vector2(4.7f, 0.62f), new Vector2(4.25f, 0.62f), new Vector2(4.25f, 0.1f),
            }, 40);
            Disc(Mesh(Part.Water), centre + up2 + Vector3.up * 0.5f, 4.27f, 32);
            _collision.Lathe(centre + up2, new[] { new Vector2(5.4f, 0f), new Vector2(4.6f, 0.62f), new Vector2(4.25f, 0.62f), new Vector2(4.2f, 0f) }, 20);

            _lot.Rooms.Add(new RomanCityView.Box(centre + Vector3.up * 3f, bay.FacingOut, new Vector3(radius * 2f, 7f, radius * 2f)));
            _lot.Rooms.Add(new RomanCityView.Box(bay.At(0f, 3f, start + inner * 0.5f), bay.FacingOut, new Vector3(hall * 2f, 6f, inner)));
            For(Detail.Inside, () => FurnishBaths(hallBay, hall, inner - 1.2f, floor, centre, bay));
            foreach (float s in new[] { -1f, 1f })
            {
                _lot.Fires.Add((centre + bay.Along * (s * 6.7f) + bay.Out * 2.4f + Vector3.up * (floor + 1.25f), 0.24f, true));
            }
        }

        private void FurnishBaths(Bay hall, float half, float deep, float y, Vector3 centre, Bay axis)
        {
            MeshBuilder wood = Mesh(Part.Wood), bronze = Mesh(Part.Bronze), dark = Mesh(Part.Plaster);
            // Pigeon holes for clothes along the back wall, with benches below; a few are full.
            foreach (float s in new[] { -1f, 1f })
            {
                float x = s * (half - 2.6f);
                for (int i = 0; i < 6; i++)
                {
                    float at = x - 2.0f + i * 0.8f;
                    dark.Tint = Gloom * 3f;
                    dark.Quad(hall.At(at - 0.32f, y + 1.55f, deep - 0.015f), hall.At(at + 0.32f, y + 1.55f, deep - 0.015f), hall.At(at + 0.32f, y + 2.15f, deep - 0.015f), hall.At(at - 0.32f, y + 2.15f, deep - 0.015f), -hall.Out);
                    dark.Tint = Color.white;
                    if (Chance(0.6f))
                    {
                        MeshBuilder cloth = Mesh(Any(Part.ClothLight, Part.ClothOchre, Part.Cloth));
                        cloth.Box(hall.At(at, y + 1.64f, deep - 0.1f), new Vector3(0.44f, 0.16f, 0.18f), hall.FacingOut);
                    }
                }

                wood.Tint = OldOak * 1.1f;
                wood.Box(hall.At(x, y + 1.5f, deep - 0.15f), new Vector3(4.9f, 0.08f, 0.32f), hall.FacingOut);
                wood.Tint = Color.white;
                Bench(hall.At(x, y, deep - 0.55f), hall.FacingOut, 4.6f, Part.Marble);
                Bench(hall.At(s * (half - 0.5f), y, deep * 0.5f), Quaternion.LookRotation(hall.Along), 3.2f, Part.Marble);
                Someone(Act.Sit, s < 0f ? Look.Man : Look.Statesman, hall.At(x + s * 0.5f, y, deep - 0.6f), hall.At(x, y, 0f), 0.47f);
                LampStand(hall.At(s * 1.9f, y, deep - 0.6f));
                Vector3 bowl = centre + axis.Along * (s * 6.7f) + axis.Out * 2.4f + Vector3.up * y;
                bronze.Cylinder(bowl, Vector3.up, 0.24f, 0.06f, 0.9f, 8);
                bronze.Cylinder(bowl + Vector3.up * 0.9f, Vector3.up, 0.12f, 0.36f, 0.26f, 12);
                _collision.Cylinder(bowl, Vector3.up, 0.24f, 0.32f, 1.16f, 7);
                Vector3 rest = centre + axis.Along * (s * 7.2f) - axis.Out * 1.6f + Vector3.up * y;
                Bench(rest, Quaternion.LookRotation(axis.Along), 2.2f, Part.Marble);
                Someone(Act.Sit, Look.Man, rest - axis.Along * (s * 0.05f), centre, 0.47f);
            }

            Someone(Act.Talk, Look.Statesman, hall.At(-1.8f, y, 3.2f), hall.At(-0.4f, y, 3.6f));
            Someone(Act.Talk, Look.Man, hall.At(-0.3f, y, 3.7f), hall.At(-1.8f, y, 3.2f));
            Someone(Act.Sit, Look.Man, centre + axis.Out * 4.45f + Vector3.up * y, centre, 0.6f);
            Someone(Act.Sit, Look.Man, centre + (axis.Out * 0.6f + axis.Along).normalized * 4.45f + Vector3.up * y, centre, 0.6f);
            Someone(Act.Idle, Look.Man, centre - axis.Along * 5.9f + axis.Out * 0.6f + Vector3.up * y, centre);
        }
    }
}
