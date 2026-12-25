using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

namespace MedievalCombat.Arena
{
    /// <summary>
    /// Houses to walk into: walls with real doorways and windows in them, glass that daylight comes in through,
    /// and rooms whose furniture is only drawn for who is near.
    /// </summary>
    public abstract partial class MedievalPlace
    {
        /// <summary>The upper face of a floor at ground level, one low step above the street.</summary>
        protected const float RoomFloor = 0.14f;
        /// <summary>Half as wide and as high as the way into a house: a tall man with a helmet and a spear on his shoulder gets through.</summary>
        protected const float DoorHalf = 0.7f, DoorTall = 2.25f;
        /// <summary>How light walls and furniture are in a room with small windows (see <see cref="Indoors"/>).</summary>
        protected const float RoomShade = 0.5f;
        private const float Sill = 0.36f, Infill = 0.2f;

        private TownMesh _panesOutside, _panesInside;

        /// <summary>Glass as it is from the street, dark; and from the room, with the day behind it. Neither throws a shadow.</summary>
        private TownMesh PanesOutside => Placed(ref _panesOutside);
        private TownMesh PanesInside => Placed(ref _panesInside);

        private TownMesh Placed(ref TownMesh mesh)
        {
            mesh ??= new TownMesh();
            mesh.Place = _place;
            return mesh;
        }

        // ------------------------------------------------------------------ building what others do not notice

        /// <summary>
        /// Builds something with a random of its own, and lets the place's own pass over as many numbers as were
        /// drawn for what stood there before: what is built after it, and where, stays as it was.
        /// </summary>
        protected void OnItsOwn(int its, int before, Action build)
        {
            System.Random common = _detail;
            for (int i = 0; i < before; i++)
            {
                common.NextDouble();
            }

            _detail = new System.Random(seed + its);
            build();
            _detail = common;
        }

        /// <summary>
        /// Puts furniture and fires into a room of the present space. They are drawn by objects of their own, which are
        /// there only while the camera is within <paramref name="near"/> of <paramref name="middle"/>; what one
        /// bumps into goes with the rest of the place.
        /// </summary>
        protected void Furnish(string name, Vector3 middle, float near, Action build)
        {
            (Dictionary<Part, MeshBuilder> parts, Dictionary<Part, TownMesh> fine) drawn = (_parts, _fine);
            (List<(Vector3, float, float, float, bool, bool)> fires, List<Vector3> wicks, Transform props) lit = (_fires, _wicks, _weaponProps);
            (_parts, _fine) = (new Dictionary<Part, MeshBuilder>(), new Dictionary<Part, TownMesh>());
            (_fires, _wicks, _weaponProps) = (new List<(Vector3, float, float, float, bool, bool)>(), new List<Vector3>(), null);

            Transform room = Group($"Room_{name}");
            var things = new GameObject("Things") { hideFlags = HideFlags.DontSave };
            things.transform.SetParent(room, false);
            build();
            Draw(things.transform);
            BuildFires(things.transform);
            BuildWicks(things.transform);
            if (_weaponProps != null)
            {
                _weaponProps.SetParent(things.transform, false);
            }

            room.gameObject.AddComponent<SeenFromNear>().Watch(things, _place.MultiplyPoint3x4(middle), near);
            (_parts, _fine) = drawn;
            (_fires, _wicks, _weaponProps) = lit;
        }

        // ------------------------------------------------------------------ glass

        /// <summary>Makes objects of the panes that have been set in windows.</summary>
        private void Glaze()
        {
            Material glass = MaterialFor(Part.Glass);
            if (_panesOutside != null && _panesOutside.VertexCount > 0)
            {
                Pane("PanesOutside", _panesOutside, glass);
            }

            if (_panesInside != null && _panesInside.VertexCount > 0 && glass != null)
            {
                // White, dull, and the sun shines through it; bright by the light of the sky alone when it is on the other side.
                var daylight = new Material(glass) { name = "M_Town_Daylight", hideFlags = HideFlags.DontSave };
                daylight.SetColor("_BaseColor", new Color(1.12f, 1.12f, 1.12f));
                daylight.SetFloat("_Smoothness", 0.05f);
                daylight.SetFloat("_Through", 1f);
                _tinted[(glass, new Color(0f, 0f, 0f, 0f))] = daylight; // goes with the rest
                Pane("PanesInside", _panesInside, daylight);
            }

            void Pane(string name, TownMesh mesh, Material material)
            {
                MeshRenderer pane = Plant(name, mesh.ToMesh($"Town_{name}"), material, _generated);
                pane.reflectionProbeUsage = ReflectionProbeUsage.BlendProbes;
            }
        }

        private static readonly Color Ruby = new Color(1.5f, 0.16f, 0.12f), Cobalt = new Color(0.16f, 0.34f, 1.6f), Amber = new Color(1.9f, 1.25f, 0.3f), Leek = new Color(0.3f, 1f, 0.42f);

        /// <summary>
        /// Coloured glass on the inside of a pointed window at the origin that faces +Z: a border of red and blue,
        /// roundels up the middle, and pale panes between them, all in lead.
        /// </summary>
        private void StainedGlass(float half, float height)
        {
            var o = new Opening(0f, 0f, half, height, pointed: true);
            const float at = 0.012f, lead = 0.007f;
            float Reach(float y)
            {
                // The widest that is still under the arch at this height.
                float low = 0f, high = half;
                for (int i = 0; i < 14; i++)
                {
                    float middle = (low + high) * 0.5f;
                    (low, high) = o.Edge(middle) > y ? (middle, high) : (low, middle);
                }

                return low;
            }

            TownMesh panes = PanesInside;
            Color32 black = TownMesh.Paint(new Color(0.05f, 0.05f, 0.055f), 0f);
            int columns = Mathf.Max(6, Mathf.RoundToInt(half * 2f / 0.105f / 2f) * 2), rows = Mathf.RoundToInt(height / 0.125f);
            float wide = half * 2f / columns, tall = height / rows, roundel = half * 0.46f;
            for (int j = 0; j < rows; j++)
            {
                float y0 = j * tall, y1 = y0 + tall, w0 = Reach(y0), w1 = Reach(Mathf.Min(y1, height - 0.001f));
                panes.Quad(new Vector3(w0, y0, at + 0.004f), new Vector3(-w0, y0, at + 0.004f), new Vector3(-w1, y1, at + 0.004f), new Vector3(w1, y1, at + 0.004f), black);
                for (int i = 0; i < columns; i++)
                {
                    float x0 = -half + wide * i + lead, x1 = x0 + wide - lead * 2f;
                    float a0 = Mathf.Clamp(x0, -w0 + lead, w0 - lead), b0 = Mathf.Clamp(x1, -w0 + lead, w0 - lead), a1 = Mathf.Clamp(x0, -w1 + lead, w1 - lead), b1 = Mathf.Clamp(x1, -w1 + lead, w1 - lead);
                    if (w0 < lead * 2f || b0 - a0 + b1 - a1 < 0.01f)
                    {
                        continue;
                    }

                    var middle = new Vector2((a0 + b0 + a1 + b1) * 0.25f, (y0 + y1) * 0.5f);
                    Color hue = Hue(middle, i, j);
                    panes.Quad(new Vector3(b0, y0 + lead, at), new Vector3(a0, y0 + lead, at), new Vector3(a1, y1 - lead, at), new Vector3(b1, y1 - lead, at), TownMesh.Paint(hue * Next(0.8f, 1.05f), 0f));
                }
            }

            // The mullion, on this side too.
            Fine(Part.StoneWall).Beam(new Vector3(0f, 0f, -0.03f), new Vector3(0f, height * 0.72f, -0.03f), 0.08f, 0.08f, Vector3.forward, Dye(Color.white * 0.6f, 0f));

            Color Hue(Vector2 p, int i, int j)
            {
                if (half - Mathf.Abs(p.x) < wide || o.Edge(Mathf.Min(half, Mathf.Abs(p.x) + wide * 0.4f)) - p.y < tall)
                {
                    return (i + j) % 2 == 0 ? Ruby : Cobalt;
                }

                // Two lights beside the mullion, each with its roundels.
                float every = roundel * 3.1f, up = Mathf.Repeat(p.y, every) - every * 0.5f;
                float off = new Vector2(Mathf.Abs(p.x) - half * 0.47f, up).magnitude;
                if (off < roundel * 0.42f)
                {
                    return Amber;
                }

                if (off < roundel)
                {
                    return Mathf.FloorToInt(p.y / every) % 2 == 0 ? Cobalt : Ruby;
                }

                return (i * 3 + j * 5) % 11 == 0 ? Leek : new Color(1.55f, 1.6f, 1.3f);
            }
        }

        /// <summary>Small diamond panes in a wooden frame, dark from the street and light from the room.</summary>
        private void LeadedPanes(float w, float t)
        {
            PanesOutside.Quad(new Vector3(-w, -t, 0.03f), new Vector3(w, -t, 0.03f), new Vector3(w, t, 0.03f), new Vector3(-w, t, 0.03f), TownMesh.Paint(Color.white, 0f));
            PanesInside.Quad(new Vector3(w, -t, 0.02f), new Vector3(-w, -t, 0.02f), new Vector3(-w, t, 0.02f), new Vector3(w, t, 0.02f), TownMesh.Paint(new Color(1.35f, 1.4f, 1.15f), 0f));
            Indoors(0.6f, () =>
            {
                Beam(new Vector3(0f, -t, 0f), new Vector3(0f, t, 0f), 0.05f, 0.05f, Vector3.forward, Tone(0.9f));
                Beam(new Vector3(-w, t * 0.3f, 0f), new Vector3(w, t * 0.3f, 0f), 0.05f, 0.045f, Vector3.forward, Tone(0.9f));
                float each = w * 0.5f;
                for (int i = -5; i <= 5; i++)
                {
                    foreach (float lean in new[] { -1f, 1f })
                    {
                        // From one side of the frame to the other, cut off at its top and foot.
                        float y = i * each, slope = lean * 1.3f, x0 = -w, x1 = w;
                        Cut(ref x0, y + x0 * slope, y, slope, t);
                        Cut(ref x1, y + x1 * slope, y, slope, t);
                        if (x1 - x0 > 0.02f)
                        {
                            Fine(Part.Iron).Beam(new Vector3(x0, y + x0 * slope, 0.014f), new Vector3(x1, y + x1 * slope, 0.014f), 0.011f, 0.011f, Vector3.forward, Dye(Color.white));
                        }
                    }
                }
            });

            static void Cut(ref float x, float there, float y, float slope, float t)
            {
                if (Mathf.Abs(there) > t)
                {
                    x = Mathf.Clamp((Mathf.Sign(there) * t - y) / slope, -10f, 10f);
                }
            }
        }

        // ------------------------------------------------------------------ the shell of a house

        /// <summary>
        /// A house of <see cref="BuildHouse"/> that can be walked into through a door in its front: the same from
        /// the street, with walls as thick as they look, a floor, and the roof's rafters overhead.
        /// </summary>
        /// <param name="door">Where the door is along the front: the middle of one of its bays.</param>
        /// <param name="blind">Where along the front another house stands against it, so that it has no windows.</param>
        /// <param name="chimney">Where its chimney goes through the roof, over the hearth.</param>
        /// <param name="floors">What is walked on, and what carries the roof: always there.</param>
        /// <param name="inside">Furnishes it: seen only from near.</param>
        /// <param name="leaf">How far its door is open (degrees): straight into the room, or right round to the wall.</param>
        protected void OpenHouse(string name, HouseSpec h, float door, Predicate<float> blind, Vector2 chimney, Action floors, Action inside, float leaf = 97f)
        {
            Quaternion turn = Quaternion.Euler(0f, h.Yaw, 0f);
            var foot = new Vector3(h.X, 0f, h.Z);
            Stand(foot, h.Yaw, h.Width, h.Depth);
            At(foot, turn);
            float half = h.Width * 0.5f, deep = h.Depth * 0.5f, timber = Next(0.85f, 1.05f);
            bool stone = h.Wall == WallKind.Stone;
            Color paint = ShutterPaints[_detail.Next(ShutterPaints.Length)];
            if (stone)
            {
                OpenStoneWalls(half, deep, h.WallH, h.RoofH, paint, door);
            }
            else
            {
                OpenFramedWalls(h.Wall == WallKind.PlasterWarm ? Part.PlasterWarm : Part.Plaster, half, deep, h.WallH, h.RoofH, timber, paint, door, blind);
            }

            OpenDoor(new Vector3(door, 0f, -deep), timber, stone, stone ? 0.55f : Sill, leaf);
            bool thatch = h.Roof == RoofKind.Thatch;
            float eaves = thatch ? 0.6f : 0.42f;
            GableRoof(RoofPart(h.Roof), new Vector3(0f, h.WallH, 0f), Vector3.right, h.Width, h.Depth, h.RoofH, eaves, thatch ? 0.45f : 0.38f);
            RoofSolids(half, deep, h.WallH, h.RoofH, eaves, thatch ? 0.3f : 0.1f);
            if (h.Chimney)
            {
                float top = h.WallH + h.RoofH + 0.95f;
                Chimney(new Vector3(chimney.x, h.WallH, chimney.y), top);
                if (h.Smoke)
                {
                    _chimneyTops.Add(_place.MultiplyPoint3x4(new Vector3(chimney.x, top + 0.35f, chimney.y)));
                }
            }

            Indoors(RoomShade, floors);
            Furnish(name, Vector3.up * 1.5f, 24f, () => Indoors(RoomShade, inside));
            AtTown();
            _closed.Add((foot + Vector3.up * h.WallH * 0.5f, turn, new Vector3(h.Width + 0.3f, h.WallH + 0.4f, h.Depth + 0.3f)));
        }

        /// <summary>The buildings to walk into: nobody rides into them, and it does not rain there.</summary>
        private readonly List<(Vector3 middle, Quaternion turned, Vector3 size)> _closed = new List<(Vector3, Quaternion, Vector3)>();

        protected void Close(Vector3 middle, Vector3 size) => _closed.Add((_place.MultiplyPoint3x4(middle), _place.rotation, size));

        protected void KeepRidersOut(RidingLimits limits)
        {
            foreach ((Vector3 middle, Quaternion turned, Vector3 size) in _closed)
            {
                limits.Close(middle, turned, size);
            }
        }

        /// <summary>In one of the buildings that can be walked into, or its porch.</summary>
        protected bool InAHouse(Vector3 position)
        {
            Vector3 p = position - transform.position;
            foreach ((Vector3 middle, Quaternion turned, Vector3 size) in _closed)
            {
                Vector3 q = Quaternion.Inverse(turned) * (p - middle);
                if (Mathf.Abs(q.x) < size.x * 0.5f && Mathf.Abs(q.y) < size.y * 0.5f + 1.5f && Mathf.Abs(q.z) < size.z * 0.5f)
                {
                    return true;
                }
            }

            return false;
        }

        /// <summary>Does something for each side of a house, front, back and the two ends, in a space that looks out through it.</summary>
        protected void EachSide(float half, float deep, Action<int, float, float> build)
        {
            for (int k = 0; k < 4; k++)
            {
                int side = k;
                Within(Vector3.zero, Quaternion.Euler(0f, k == 0 ? 180f : k == 1 ? 0f : k == 2 ? 90f : -90f, 0f), () => build(side, side < 2 ? half : deep, side < 2 ? deep : half));
            }
        }

        private void OpenFramedWalls(Part plaster, float half, float deep, float wall, float rise, float timber, Color paint, float way, Predicate<float> blind)
        {
            EachSide(half, deep, (side, reach, face) =>
            {
                bool front = side == 0, lengthwise = side < 2; // the long walls take the corners
                Opening[] door = front ? new[] { new Opening(-way, 0f, DoorHalf, DoorTall) } : Array.Empty<Opening>();
                List<Opening> holes = WindowsIn(reach, Plinth, wall, true, false, lengthwise);
                if (front)
                {
                    holes.RemoveAll(o => Mathf.Abs(o.X + way) < 1.1f || blind != null && blind(-o.X));
                    holes.AddRange(door);
                }

                float line = face + 0.09f - Sill * 0.5f, along = lengthwise ? reach + 0.09f : reach + 0.09f - Sill;
                Wall(Part.StoneWall, Part.StoneWall, new Vector3(-along, 0f, line), new Vector3(along, 0f, line), -0.3f, Plinth, Sill, 0.95f, RoomShade, _colStone, door);
                line = face - Infill * 0.5f;
                along = lengthwise ? reach : reach - Infill;
                Wall(plaster, Part.Plaster, new Vector3(-along, 0f, line), new Vector3(along, 0f, line), Plinth, wall, Infill, 1f, RoomShade * 1.1f, _colWood, holes.ToArray());
                FramedWall(plaster, reach, face, Plinth, wall, timber, paint, true, front, lengthwise, holes);
                Within(new Vector3(0f, 0f, 2f * (face - Infill)), Quaternion.Euler(0f, 180f, 0f), () => Indoors(RoomShade, () =>
                    LongFrame(reach - Infill - 0.06f, face - Infill + 0.02f, -1f, holes.ToArray(), timber, Plinth + 0.07f, wall - 0.1f)));
            });
            Gables(plaster, half, deep, wall, rise, timber);
            InnerGables(half - Infill, deep, wall, rise);
        }

        private void OpenStoneWalls(float half, float deep, float wall, float rise, Color paint, float door)
        {
            const float thick = 0.55f;
            EachSide(half, deep, (side, reach, face) =>
            {
                var holes = new List<Opening>();
                if (side < 2)
                {
                    foreach (float x in new[] { -half * 0.6f, half * 0.6f })
                    {
                        if (side != 0 || Mathf.Abs(x + door) > 1.2f)
                        {
                            holes.Add(new Opening(x, 1.425f, 0.35f, 0.95f));
                        }

                        holes.Add(new Opening(x, wall - 1.625f, 0.35f, 0.95f));
                    }
                }

                if (side == 0)
                {
                    holes.Add(new Opening(-door, 0f, DoorHalf, DoorTall));
                    holes.Add(new Opening(0f, wall - 1.625f, 0.35f, 0.95f));
                }

                // In two courses, because a wall takes only openings that are side by side.
                float middle = wall * 0.52f, line = face - thick * 0.5f, along = side < 2 ? reach : reach - thick;
                foreach ((float from, float to) in new[] { (-0.3f, middle), (middle, wall) })
                {
                    Wall(Part.StoneWall, Part.Plaster, new Vector3(-along, 0f, line), new Vector3(along, 0f, line), from, to, thick, 1f, RoomShade * 1.1f, _colStone, holes.FindAll(o => o.Sill < middle == from < 0f).ToArray());
                }

                foreach (Opening o in holes)
                {
                    if (o.Sill > 0.5f)
                    {
                        Window(new Vector3(o.X, o.Sill + o.Height * 0.5f, face), 1f, o.Half * 2f, o.Height, true, paint, true, false, true);
                    }
                }

                Fine(Part.StoneWall).Box(new Vector3(-reach - 0.06f, middle, face - 0.1f), new Vector3(reach + 0.06f, middle + 0.16f, face + 0.06f), Tone(1.1f));
                foreach (float s in new[] { -1f, 1f })
                {
                    // The foot of the wall, on both sides of the door.
                    float from = side == 0 ? -door + s * (DoorHalf + 0.34f) : 0f;
                    Fine(Part.StoneWall).Box(new Vector3(s < 0f ? -reach - 0.09f : from, -0.3f, face - 0.1f), new Vector3(s < 0f ? from : reach + 0.09f, Plinth, face + 0.09f), Tone(0.95f));
                }
            });
            foreach (float side in new[] { -1f, 1f })
            {
                Triangle(Fine(Part.StoneWall), new Vector3(side * half, wall, -deep), new Vector3(side * half, wall, deep), new Vector3(side * half, wall + rise, 0f), Tone(1f, 0.04f));
                Window(new Vector3(side * half, wall + rise * 0.3f, 0f), side, 0.5f, 0.7f, false, Color.white, true, true);
                foreach (float z in new[] { -1f, 1f })
                {
                    Quoins(new Vector3(side * half, 0f, z * deep), side, z, wall);
                }
            }

            InnerGables(half - thick, deep, wall, rise);
        }

        /// <summary>The gables as they are from under the roof.</summary>
        protected void InnerGables(float half, float deep, float wall, float rise, Part face = Part.Plaster) => Indoors(RoomShade, () =>
        {
            foreach (float x in new[] { -half, half })
            {
                Triangle(Fine(face), new Vector3(x, wall - 0.05f, -deep), new Vector3(x, wall - 0.05f, deep), new Vector3(x, wall + rise, 0f), Tone(1f, 0.03f));
            }
        });

        /// <summary>What stops arrows on a gable roof, and between it and the walls.</summary>
        protected void RoofSolids(float half, float deep, float wall, float rise, float eaves, float thick)
        {
            float slope = rise / deep;
            foreach (float turn in new[] { 0f, 180f })
            {
                Within(Vector3.zero, Quaternion.Euler(0f, turn, 0f), () =>
                    Slope(_colWood, half + 0.35f, -deep - eaves, wall - slope * eaves + thick, 0f, wall + rise + thick, thick + 0.1f));
            }

            // The gables, in steps under the slope.
            foreach (float x in new[] { -1f, 1f })
            {
                for (int i = 0; i < 4; i++)
                {
                    float z = deep * (1f - (i + 1f) / 4f) + 0.05f;
                    Solid(_colWood, new Vector3(x * (half - 0.1f) - 0.1f, wall + rise * i / 4f, -z), new Vector3(x * (half - 0.1f) + 0.1f, wall + rise * (i + 1f) / 4f, z));
                }
            }
        }

        /// <summary>
        /// A doorway in a wall whose outer face is at z of <paramref name="foot"/> and looks to -Z: posts and lintel, a step, a
        /// little roof, and its leaf, <paramref name="leaf"/> degrees open to the inside.
        /// </summary>
        protected void OpenDoor(Vector3 foot, float timber, bool stone, float thick, float leaf = 97f)
        {
            Within(foot, Quaternion.Euler(0f, 180f, 0f), () =>
            {
                const float w = DoorHalf, tall = DoorTall;
                foreach (float x in new[] { -1f, 1f })
                {
                    if (stone)
                    {
                        Fine(Part.StoneWall).Box(new Vector3(x * (w + 0.17f) - 0.17f, -0.2f, -0.1f), new Vector3(x * (w + 0.17f) + 0.17f, tall, 0.14f), Tone(1.12f));
                    }
                    else
                    {
                        Beam(new Vector3(x * (w + 0.1f), -0.1f, 0.04f), new Vector3(x * (w + 0.1f), tall + 0.05f, 0.04f), 0.2f, 0.24f, Vector3.forward, Tone(timber));
                    }

                    Solid(stone ? _colStone : _colWood, new Vector3(x * (w + 0.15f) - 0.15f, 0f, -0.1f), new Vector3(x * (w + 0.15f) + 0.15f, tall, 0.14f));
                }

                Beam(new Vector3(-w - 0.38f, tall + 0.12f, 0.06f), new Vector3(w + 0.38f, tall + 0.12f, 0.06f), 0.24f, 0.28f, Vector3.forward, Tone(timber));
                Solid(_colWood, new Vector3(-w - 0.38f, tall, -0.08f), new Vector3(w + 0.38f, tall + 0.24f, 0.2f));
                Threshold(w, thick);

                // Two short braces and a little roof keep the rain off.
                Fine(Part.WoodPlanks).Beam(new Vector3(0f, tall + 0.6f, 0.02f), new Vector3(0f, tall + 0.3f, 0.78f), w * 2f + 0.7f, 0.05f, new Vector3(0f, 0.9f, 0.4f), Tone(0.9f));
                foreach (float x in new[] { -1f, 1f })
                {
                    Beam(new Vector3(x * (w + 0.2f), tall - 0.32f, 0.1f), new Vector3(x * (w + 0.2f), tall + 0.3f, 0.64f), 0.1f, 0.1f, Vector3.right, Tone(timber));
                }

                Indoors(0.62f, () => SolidLeaf(new Vector3(-w + 0.02f, 0.15f, -thick + (leaf > 120f ? -0.08f : 0.06f)), leaf, w * 2f - 0.06f, tall - 0.17f));
            });
        }

        /// <summary>The worn stone under a doorway that looks to +Z, from the room's floor out to one step before it.</summary>
        protected void Threshold(float w, float thick, float outwards = 0.55f)
        {
            Fine(Part.Rock).Box(new Vector3(-w - 0.3f, -0.25f, 0.02f), new Vector3(w + 0.3f, 0.1f, outwards), Tone(1.05f));
            Fine(Part.Rock).Box(new Vector3(-w, -0.2f, -thick - 0.05f), new Vector3(w, RoomFloor, 0.1f), Tone(0.95f));
            Solid(_colStone, new Vector3(-w - 0.3f, -0.25f, 0.02f), new Vector3(w + 0.3f, 0.1f, outwards));
            Solid(_colStone, new Vector3(-w, -0.25f, -thick - 0.15f), new Vector3(w, RoomFloor, 0.1f));
        }

        /// <summary>A door leaf that stands open and is in the way like any other board.</summary>
        protected void SolidLeaf(Vector3 hinge, float yaw, float wide, float tall)
        {
            Leaf(hinge, yaw, wide, tall, 0f);
            Within(hinge, Quaternion.Euler(0f, yaw, 0f), () => Solid(_colWood, new Vector3(0f, 0f, -0.035f), new Vector3(wide, tall, 0.035f)));
        }

        // ------------------------------------------------------------------ under the roof

        /// <summary>Tie beams across Z on the walls, each with a post to the ridge and braces.</summary>
        protected void TieBeams(float deep, float wall, float rise, params float[] at)
        {
            foreach (float x in at)
            {
                Beam(new Vector3(x, wall - 0.1f, -deep - 0.1f), new Vector3(x, wall - 0.1f, deep + 0.1f), 0.22f, 0.24f, Vector3.up, Tone(0.95f));
                Beam(new Vector3(x, wall, 0f), new Vector3(x, wall + rise - 0.25f, 0f), 0.17f, 0.17f, Vector3.right, Tone(0.95f));
                foreach (float z in new[] { -1f, 1f })
                {
                    Beam(new Vector3(x, wall + 0.1f, z * 0.1f), new Vector3(x, wall + rise * 0.48f, z * deep * 0.5f), 0.13f, 0.12f, Vector3.right, Tone(0.95f));
                    Beam(new Vector3(x, wall - 0.95f, z * deep), new Vector3(x, wall - 0.15f, z * (deep - 0.7f)), 0.14f, 0.12f, Vector3.right, Tone(0.95f));
                }

                Solid(_colWood, new Vector3(x - 0.11f, wall - 0.22f, -deep), new Vector3(x + 0.11f, wall + 0.02f, deep));
            }
        }

        /// <summary>A lantern that hangs on a chain from <paramref name="from"/>.</summary>
        protected void Lantern(Vector3 from, float drop, float reach = 7f, float power = 2.2f)
        {
            Vector3 top = from + Vector3.down * drop;
            Fine(Part.Iron).Log(from, top, 0.008f, 0.008f, 5, Dye(Color.white));
            foreach (float t in new[] { -0.24f, 0f })
            {
                Fine(Part.Iron).Box(top + new Vector3(-0.08f, t, -0.08f), top + new Vector3(0.08f, t + 0.018f, 0.08f), Dye(Color.white));
            }

            foreach (float a in new[] { -0.07f, 0.07f })
            {
                foreach (float b in new[] { -0.07f, 0.07f })
                {
                    Fine(Part.Iron).Box(top + new Vector3(a - 0.008f, -0.24f, b - 0.008f), top + new Vector3(a + 0.008f, 0.01f, b + 0.008f), Dye(Color.white));
                }
            }

            Candle(top + Vector3.down * 0.22f, 0.09f);
            Burn(top + Vector3.down * 0.3f, 0.08f, reach, power, false);
        }
    }
}
