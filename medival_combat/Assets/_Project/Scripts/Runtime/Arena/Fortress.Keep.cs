using System;
using MedievalCombat.Combat;
using UnityEngine;
using L = MedievalCombat.Arena.FortressLayout;

namespace MedievalCombat.Arena
{
    /// <summary>
    /// The keep, to be walked through from its door to its roof. Two storeys of four rooms west of a
    /// stair hall: great hall, kitchen and armoury below; council room, the lord's bedchamber, a chapel
    /// and a scribe's room above. Its own space has the door to -Z.
    /// </summary>
    public sealed partial class Fortress
    {
        public const float KeepGround = 0.4f, KeepUpper = 5f, KeepRoof = 9.6f;

        // Half the keep outside and inside, and the strip in the east where the stairs lie one above the other.
        private const float KeepX = 10f, KeepZ = 8f, RoomX = 8.6f, RoomZ = 6.6f;
        private const float HallEnd = 5f, NorthRooms = 2.6f, Between = -2.5f, Partition = 0.4f;
        private const float StairEdge = 6.9f, StairFoot = -4.2f, StairHead = 2.4f, WellSouth = -1.9f;
        private const float DoorX = -1f, HearthX = -1f;
        private const float RoomLight = 0.42f;

        private enum Facing { North, East, South, West }

        private void BuildKeep()
        {
            Stand(L.Keep.Position, L.Keep.Yaw, L.Keep.Width, L.Keep.Depth);
            At(L.Keep.Position, L.Keep.Rotation);
            KeepShell();
            KeepFloors();
            KeepPartitions();
            KeepStairs();
            KeepTop();
            KeepFront();
            Indoors(RoomLight, () =>
            {
                GreatHall();
                KeepKitchen();
                Armoury();
                StairHall();
                CouncilRoom();
                Bedchamber();
                Chapel();
                ScribesRoom();
            });
            AtTown();
        }

        // ------------------------------------------------------------------ the shell

        private static Opening Lancet(float x, float sill, float half = 0.32f, float height = 1.6f) => new Opening(x, sill, half, height, true);

        private void KeepShell()
        {
            // How far along each wall is in the keep's own x or z.
            KeepWall(Facing.South, 0f, KeepUpper, Part.StoneWall, new Opening(DoorX, KeepGround, 1.15f, 3.1f, true), Lancet(-6.4f, 2.2f), Lancet(3f, 2.2f), Lancet(6.7f, 2.2f));
            KeepWall(Facing.North, 0f, KeepUpper, Part.StoneWall, Lancet(-5.6f, 2.2f), Lancet(-0.6f, 2.2f), Lancet(3.1f, 2.2f));
            KeepWall(Facing.West, 0f, KeepUpper, Part.StoneWall, Lancet(-5f, 2.3f), Lancet(0.2f, 2.3f));
            KeepWall(Facing.East, 0f, KeepUpper, Part.StoneWall, Lancet(-5.4f, 2.2f), Lancet(4.6f, 2.2f));
            KeepWall(Facing.South, KeepUpper, KeepRoof, Part.Plaster, Lancet(-7f, 6.1f, 0.42f, 2f), Lancet(-4.9f, 6.1f, 0.42f, 2f), Lancet(-0.2f, 6.1f, 0.42f, 2f), Lancet(3.1f, 6.1f, 0.42f, 2f), Lancet(6.7f, 6.1f));
            KeepWall(Facing.North, KeepUpper, KeepRoof, Part.Plaster, Lancet(-5.6f, 6.4f, 0.5f, 2.2f), Lancet(-0.6f, 6.1f, 0.42f, 1.9f), Lancet(2.8f, 6.1f, 0.42f, 1.9f));
            KeepWall(Facing.West, KeepUpper, KeepRoof, Part.Plaster, Lancet(-5f, 6.1f, 0.42f, 2f), Lancet(0.8f, 6.1f, 0.42f, 2f), Lancet(4.7f, 6.3f, 0.36f, 1.7f));
            KeepWall(Facing.East, KeepUpper, KeepRoof, Part.Plaster, Lancet(-5.4f, 6.1f), Lancet(4.6f, 6.1f));

            TownMesh stone = Fine(Part.StoneWall);
            stone.Box(new Vector3(-KeepX - 0.16f, -0.6f, -KeepZ - 0.16f), new Vector3(KeepX + 0.16f, 0.34f, KeepZ + 0.16f), Tone(0.95f, 0.03f));
            for (int side = 0; side < 4; side++)
            {
                float half = side % 2 == 0 ? KeepX : KeepZ, face = side % 2 == 0 ? KeepZ : KeepX;
                Within(Vector3.zero, Quaternion.Euler(0f, side * 90f, 0f), () =>
                {
                    Fine(Part.StoneWall).Box(new Vector3(-half - 0.08f, KeepUpper - 0.12f, face - 0.1f), new Vector3(half + 0.08f, KeepUpper + 0.1f, face + 0.08f), Tone(1.14f, 0.04f));
                });
            }

            foreach (float x in new[] { -1f, 1f })
            {
                foreach (float z in new[] { -1f, 1f })
                {
                    Quoins(new Vector3(x * KeepX, 0f, z * KeepZ), x, z, KeepRoof);
                }
            }
        }

        /// <summary>One storey of an outer wall, its openings measured along the keep's own x or z.</summary>
        private void KeepWall(Facing facing, float y0, float y1, Part inside, params Opening[] openings)
        {
            const float mx = (KeepX + RoomX) * 0.5f, mz = (KeepZ + RoomZ) * 0.5f, thick = KeepX - RoomX;
            (Vector3 a, Vector3 b) = facing switch
            {
                Facing.North => (new Vector3(-KeepX, 0f, mz), new Vector3(KeepX, 0f, mz)),
                Facing.South => (new Vector3(KeepX, 0f, -mz), new Vector3(-KeepX, 0f, -mz)),
                Facing.East => (new Vector3(mx, 0f, RoomZ), new Vector3(mx, 0f, -RoomZ)),
                _ => (new Vector3(-mx, 0f, -RoomZ), new Vector3(-mx, 0f, RoomZ)),
            };
            float way = facing == Facing.South || facing == Facing.East ? -1f : 1f;
            Opening[] turned = Array.ConvertAll(openings, o => new Opening(o.X * way, o.Sill, o.Half, o.Height, o.Arched));
            Wall(Part.StoneWall, inside, a, b, y0, y1, thick, 1f, inside == Part.Plaster ? RoomLight * 1.05f : RoomLight, _colStone, turned);
            Within((a + b) * 0.5f, Quaternion.LookRotation(Vector3.Cross((b - a).normalized, Vector3.up), Vector3.up), () =>
            {
                foreach (Opening o in turned)
                {
                    Within(new Vector3(0f, 0f, thick * 0.5f), Quaternion.identity, () => Surround(o, y0));
                    if (o.IsWindow(y0))
                    {
                        Within(new Vector3(0f, 0f, thick * 0.18f), Quaternion.identity, () => Grille(o));
                    }
                }
            });
        }

        // ------------------------------------------------------------------ floors and the walls between rooms

        private void KeepFloors()
        {
            Indoors(RoomLight, () =>
            {
                Flags(-RoomX, RoomX, -RoomZ, RoomZ, KeepGround, 1.05f);
                foreach (float y in new[] { KeepUpper, KeepRoof - 0.13f })
                {
                    Planks(-RoomX, StairEdge, -RoomZ, RoomZ, y, 1f);
                    Planks(StairEdge, RoomX, -RoomZ, WellSouth, y, 1f);
                    Planks(StairEdge, RoomX, StairHead, RoomZ, y, 1f);
                    for (float z = -RoomZ + 0.35f; z < RoomZ; z += 0.62f)
                    {
                        bool open = z > WellSouth - 0.1f && z < StairHead + 0.1f;
                        Beam(new Vector3(-RoomX, y - 0.14f, z), new Vector3(open ? StairEdge : RoomX, y - 0.14f, z), 0.14f, 0.16f, Vector3.up, Tone(0.95f));
                    }

                    foreach (float x in new[] { -6.6f, -4.5f, -0.3f, 1.7f, 3.6f })
                    {
                        Beam(new Vector3(x, y - 0.38f, -RoomZ), new Vector3(x, y - 0.38f, RoomZ), 0.26f, 0.34f, Vector3.up, Tone(0.85f));
                        foreach (float z in new[] { -1f, 1f })
                        {
                            Beam(new Vector3(x, y - 1.15f, z * RoomZ), new Vector3(x, y - 0.5f, z * (RoomZ - 0.65f)), 0.18f, 0.16f, Vector3.right, Tone(0.85f));
                        }
                    }

                    // Trimmers round the stairwell.
                    Beam(new Vector3(StairEdge - 0.08f, y - 0.16f, WellSouth - 0.1f), new Vector3(StairEdge - 0.08f, y - 0.16f, StairHead + 0.1f), 0.18f, 0.24f, Vector3.up, Tone(0.95f));
                }
            });
            Flags(-RoomX, StairEdge, -RoomZ, RoomZ, KeepRoof, 0.95f);
            Flags(StairEdge, RoomX, -RoomZ, WellSouth, KeepRoof, 0.95f);
            Flags(StairEdge, RoomX, StairHead, RoomZ, KeepRoof, 0.95f);
        }

        private void KeepPartitions()
        {
            foreach (float floor in new[] { KeepGround, KeepUpper })
            {
                bool upper = floor > 1f;
                Part face = upper ? Part.Plaster : Part.StoneWall;
                float top = upper ? KeepRoof - 0.2f : KeepUpper - 0.04f;
                Opening Door(float x) => new Opening(x, floor, 0.62f, 2.35f, true);
                void Between2(Vector3 a, Vector3 b, params Opening[] doors)
                {
                    Wall(face, face, a, b, floor, top, Partition, RoomLight, RoomLight, _colStone, doors);
                    // Dressed stone round the doors on both faces.
                    Within((a + b) * 0.5f, Quaternion.LookRotation(Vector3.Cross((b - a).normalized, Vector3.up), Vector3.up), () => Indoors(RoomLight, () =>
                    {
                        foreach (Opening o in doors)
                        {
                            Within(new Vector3(0f, 0f, Partition * 0.5f), Quaternion.identity, () => Surround(o, floor));
                            Within(new Vector3(0f, 0f, -Partition * 0.5f), Quaternion.Euler(0f, 180f, 0f), () => Surround(new Opening(-o.X, o.Sill, o.Half, o.Height, o.Arched), floor));
                        }
                    }));
                }

                Between2(new Vector3(HallEnd, 0f, -RoomZ), new Vector3(HallEnd, 0f, RoomZ), Door(-5.4f), Door(4.6f));
                const float west = -RoomX, east = HallEnd - Partition * 0.5f, middle = (west + east) * 0.5f;
                Between2(new Vector3(west, 0f, NorthRooms), new Vector3(east, 0f, NorthRooms), Door(-5.4f - middle), Door(2.5f - middle));
                Between2(new Vector3(Between, 0f, NorthRooms + Partition * 0.5f), new Vector3(Between, 0f, RoomZ));
                if (upper)
                {
                    const float south = -RoomZ, north = NorthRooms - Partition * 0.5f;
                    Between2(new Vector3(Between, 0f, south), new Vector3(Between, 0f, north), Door(-4.7f - (south + north) * 0.5f));
                }
            }

            Indoors(RoomLight, () =>
            {
                // Doors stand open, back against the walls.
                Leaf(new Vector3(HallEnd + 0.24f, KeepGround, -4.76f), -82f, 1.2f, 2.3f);
                Leaf(new Vector3(HallEnd + 0.24f, KeepGround, 3.96f), 82f, 1.2f, 2.3f);
                Leaf(new Vector3(-6.04f, KeepGround, NorthRooms + 0.24f), 187f, 1.2f, 2.3f);
                Leaf(new Vector3(3.14f, KeepGround, NorthRooms + 0.24f), -7f, 1.2f, 2.3f);
                Leaf(new Vector3(HallEnd - 0.24f, KeepUpper, -4.76f), 262f, 1.2f, 2.3f);
                Leaf(new Vector3(HallEnd - 0.24f, KeepUpper, 3.96f), 98f, 1.2f, 2.3f);
                Leaf(new Vector3(Between - 0.24f, KeepUpper, -4.06f), 262f, 1.2f, 2.3f);
                Leaf(new Vector3(-4.76f, KeepUpper, NorthRooms + 0.24f), -7f, 1.2f, 2.3f);
                Leaf(new Vector3(3.14f, KeepUpper, NorthRooms + 0.24f), -7f, 1.2f, 2.3f);
            });
        }

        private void KeepStairs()
        {
            const float half = (RoomX - StairEdge) * 0.5f, middle = (RoomX + StairEdge) * 0.5f, run = StairHead - StairFoot;
            Indoors(RoomLight, () =>
            {
                foreach (float floor in new[] { KeepGround, KeepUpper })
                {
                    float rise = (floor < 1f ? KeepUpper : KeepRoof) - floor;
                    Within(new Vector3(middle, floor, StairFoot), Quaternion.identity, () => Stairs(half, run, rise, true, floor < 1f));
                    Railing(new Vector3(StairEdge + 0.06f, floor, StairFoot), new Vector3(StairEdge + 0.06f, floor + rise, StairHead));
                }

                // Round the opening in the upper floor.
                Railing(new Vector3(StairEdge - 0.07f, KeepUpper, StairFoot + 0.7f), new Vector3(StairEdge - 0.07f, KeepUpper, StairHead));
            });
        }

        // ------------------------------------------------------------------ the top

        private void KeepTop()
        {
            const float room = 0.5f, west = 6.3f, south = -2.5f, north = 5.2f, top = 12.4f;
            void Along(Facing side, float from, float to)
            {
                float face = side == Facing.North || side == Facing.South ? KeepZ : KeepX;
                Within(Vector3.zero, Quaternion.Euler(0f, (int)side * 90f, 0f), () => Within(new Vector3(0f, 0f, face), Quaternion.identity, () => Battlement(from, to, KeepRoof, 0.55f)));
            }

            const float turret = 1.05f;
            Along(Facing.North, -KeepX + turret, KeepX - turret);
            Along(Facing.South, -KeepX + turret, KeepX - turret);
            Along(Facing.West, -KeepZ + turret, KeepZ - turret);
            Along(Facing.East, -KeepZ + turret, -north); // seen from the east, x runs south
            Along(Facing.East, -south, KeepZ - turret);

            foreach (float x in new[] { -1f, 1f })
            {
                foreach (float z in new[] { -1f, 1f })
                {
                    Within(new Vector3(x * (KeepX - 0.8f), KeepRoof - 1.6f, z * (KeepZ - 0.8f)), Quaternion.identity, () =>
                    {
                        const float half = 1.02f, tall = 4.1f;
                        // Below the roof only what juts out of the walls: the rest would stand in the rooms.
                        const float inner = -0.55f, below = 1.6f;
                        var from = new Vector3(x < 0f ? -half : inner, 0f, z < 0f ? -half : inner);
                        var to = new Vector3(x < 0f ? -inner : half, below, z < 0f ? -inner : half);
                        var tuck = new Vector3(0.12f, 0f, 0.12f);
                        Fine(Part.StoneWall).Box(new Vector3(-half, below, -half), new Vector3(half, tall, half), Tone(1.02f, 0.04f));
                        Fine(Part.StoneWall).Box(from, to, Tone(1.02f, 0.04f));
                        Fine(Part.StoneWall).Box(from + tuck + Vector3.down * 0.4f, to - tuck + Vector3.down * below, Tone(1.1f));
                        Solid(_colStone, from, to);
                        Solid(_colStone, new Vector3(-half, below, -half), new Vector3(half, tall, half));
                        Crown(half, tall);
                        if (x < 0f || z < 0f)
                        {
                            Flag(new Vector3(0f, tall, 0f), 4.2f, 1.9f, 1.05f, x * z > 0f ? Part.ClothRed : Part.ClothBlue);
                        }
                    });
                }
            }

            // The turret over the stairs.
            const float ix = west + room, ex = KeepX - room, sz = south + room, nz = north - room, r = room * 0.5f;
            Wall(Part.StoneWall, Part.StoneWall, new Vector3(west + r, 0f, south), new Vector3(west + r, 0f, north), KeepRoof, top, room, 1f, RoomLight, _colStone,
                new Opening(3.55f - (south + north) * 0.5f, KeepRoof, 0.62f, 2.2f, true));
            Within(new Vector3(west, 0f, 0f), Quaternion.Euler(0f, -90f, 0f), () => Surround(new Opening(3.55f, KeepRoof, 0.62f, 2.2f, true), KeepRoof));
            Wall(Part.StoneWall, Part.StoneWall, new Vector3(ex + r, 0f, north), new Vector3(ex + r, 0f, south), KeepRoof, top, room, 1f, RoomLight, _colStone);
            Wall(Part.StoneWall, Part.StoneWall, new Vector3(ix, 0f, nz + r), new Vector3(ex, 0f, nz + r), KeepRoof, top, room, 1f, RoomLight, _colStone);
            Wall(Part.StoneWall, Part.StoneWall, new Vector3(ex, 0f, sz - r), new Vector3(ix, 0f, sz - r), KeepRoof, top, room, 1f, RoomLight, _colStone);
            Indoors(RoomLight, () => Planks(ix, ex, sz, nz, top - 0.1f, 0.8f));
            Within(new Vector3((west + KeepX) * 0.5f, 0f, (south + north) * 0.5f), Quaternion.identity, () =>
            {
                const float hx = (KeepX - west) * 0.5f, hz = (north - south) * 0.5f;
                Fine(Part.StoneWall).Box(new Vector3(-hx, top - 0.08f, -hz), new Vector3(hx, top, hz), Tone(1f));
                CrownOver(hx - 0.3f, hz - 0.3f, top);
                Flag(new Vector3(0f, top, 0f), 6f, 2.8f, 1.6f, Part.ClothRed);
            });
            Piece(new Vector3(ex, KeepRoof + 1.9f, 3.4f), -90f, () => Indoors(RoomLight, () => Torch(Vector3.zero, 6f, 2f)));

            // The stack of the hall's and the council room's hearths, and the kitchen's in the wall.
            foreach (Vector3 at in new[] { new Vector3(HearthX, KeepRoof, 1.9f), new Vector3(-KeepX + 0.75f, KeepRoof, 4.7f) })
            {
                Chimney(at, 12.2f);
                Solid(_colStone, at + new Vector3(-0.48f, 0f, -0.4f), at + new Vector3(0.48f, 2.8f, 0.4f));
                _chimneyTops.Add(_place.MultiplyPoint3x4(at + Vector3.up * 2.95f));
            }

            Cask(new Vector3(-7.4f, KeepRoof, -5.4f), 1f);
            Crate(new Vector3(-6.4f, KeepRoof, -5.6f), 12f, 0.8f, 0.6f);
            Solid(_colWood, new Vector3(-7.8f, KeepRoof, -6f), new Vector3(-6f, KeepRoof + 0.8f, -5.1f));
        }

        private void KeepFront()
        {
            // Two broad steps, then the threshold.
            var wide = new Vector3(2f, 0f, 0f);
            var step = new Vector3(DoorX, 0f, -KeepZ);
            Fine(Part.Rock).Box(step - wide + new Vector3(0f, -0.3f, -1.1f), step + wide + new Vector3(0f, 0.13f, 0f), Tone(1.05f));
            Fine(Part.Rock).Box(step - wide * 0.8f + new Vector3(0f, -0.3f, -0.62f), step + wide * 0.8f + new Vector3(0f, 0.27f, 0f), Tone(1.12f));
            Solid(_colStone, step - wide + new Vector3(0f, -0.3f, -1.1f), step + wide + new Vector3(0f, 0.13f, 0f));
            Solid(_colStone, step - wide * 0.8f + new Vector3(0f, -0.3f, -0.62f), step + wide * 0.8f + new Vector3(0f, 0.27f, 0f));
            Within(new Vector3(0f, 0f, -KeepZ), Quaternion.Euler(0f, 180f, 0f), () =>
            {
                // From here x runs the other way.
                foreach (float x in new[] { -DoorX - 2.5f, -DoorX + 2.5f })
                {
                    Banner(new Vector3(x, 9f, 0f), 1.3f, 4.2f, Part.ClothRed);
                }

                Shield(new Vector3(-DoorX, 4.45f, 0.02f), 0.45f, 1);
                Torch(new Vector3(-DoorX - 1.95f, 2.5f, 0.02f), 9f, 2.2f, true);
                Torch(new Vector3(-DoorX + 1.95f, 2.5f, 0.02f), 9f, 2.2f, true);
            });
            Indoors(RoomLight, () =>
            {
                Leaf(new Vector3(DoorX - 1.2f, KeepGround, -RoomZ + 0.1f), 176f, 1.12f, 3f);
                Leaf(new Vector3(DoorX + 1.2f, KeepGround, -RoomZ + 0.1f), 4f, 1.12f, 3f);
            });
        }

        // ------------------------------------------------------------------ the rooms below

        private void GreatHall()
        {
            const float y = KeepGround;
            // The high table on its dais in the west.
            Planks(-RoomX, -6.3f, -5.2f, 1.2f, y + 0.18f, 1.1f, true, 0.2f);
            Rug(new Vector3(-7.4f, y + 0.18f, -2f), 0f, 1.9f, 4.4f, Part.ClothRed, Part.ClothOchre);
            Chair(new Vector3(-8.05f, y + 0.18f, -2f), 90f, true);
            Chair(new Vector3(-8.1f, y + 0.18f, -3.4f), 90f);
            Chair(new Vector3(-8.1f, y + 0.18f, -0.6f), 90f);
            Table(new Vector3(-7f, y + 0.18f, -2f), 90f, 3.2f, 0.85f, false);
            OnWall(new Vector3(-RoomX, 0f, 0f), 90f, () =>
            {
                Banner(new Vector3(2f, 4.2f, 0f), 1.5f, 2.6f, Part.ClothRed);
                Shield(new Vector3(3.7f, 3.3f, 0.01f), 0.42f, 0);
                Shield(new Vector3(0.95f, 3.3f, 0.01f), 0.42f, 1);
            });

            Table(new Vector3(-3.7f, y, -2.2f), 90f, 4.6f);
            Table(new Vector3(2.2f, y, -2.1f), 90f, 4.4f);
            Rug(new Vector3(DoorX, y, -3.4f), 0f, 1.7f, 5.6f, Part.ClothRed, Part.ClothOchre);
            Hearth(new Vector3(HearthX, y, NorthRooms - Partition * 0.5f), 180f, 2.3f, KeepUpper - 0.55f - y, 11f, 5f);
            OnWall(new Vector3(HearthX, 0f, NorthRooms - Partition * 0.5f - 0.7f), 180f, () =>
            {
                Shield(new Vector3(0f, 3.05f, 0f), 0.4f, 2);
            });
            Firewood(new Vector3(0.85f, y, 1.95f), 0.9f, 0.7f);
            Chandelier(new Vector3(-3.7f, 3.35f, -2.2f), 0.72f, 1.2f, 10f, 3.6f);
            Chandelier(new Vector3(2.2f, 3.35f, -2.2f), 0.72f, 1.2f, 10f, 3.6f);
            OnWall(new Vector3(0f, 0f, -RoomZ), 0f, () =>
            {
                Torch(new Vector3(-3.4f, 2.35f, 0f), 7f, 2f);
                Banner(new Vector3(-4.6f, 4.1f, 0f), 1f, 2.4f, Part.ClothBlue);
                Banner(new Vector3(1.4f, 4.1f, 0f), 1f, 2.4f, Part.ClothBlue);
            });
            OnWall(new Vector3(HallEnd - Partition * 0.5f, 0f, 0f), -90f, () =>
            {
                Banner(new Vector3(-2.2f, 4.1f, 0f), 1.2f, 2.5f, Part.ClothRed);
                Shield(new Vector3(-0.6f, 3f, 0f), 0.42f, 1);
                Shield(new Vector3(-3.8f, 3f, 0f), 0.42f, 2);
            });
        }

        private void KeepKitchen()
        {
            const float y = KeepGround;
            Hearth(new Vector3(-RoomX, y, 4.7f), 90f, 1.9f, KeepUpper - 0.55f - y, 8f, 4f, true);
            Table(new Vector3(-5.3f, y, 5f), 0f, 1.9f, 0.85f, false, false);
            Within(new Vector3(-5.3f, y + 0.8f, 5f), Quaternion.identity, () =>
            {
                Loaf(new Vector3(-0.6f, 0f, 0.1f), 20f, 0.16f);
                Loaf(new Vector3(-0.3f, 0f, -0.15f), 70f, 0.15f);
                Basket(new Vector3(0.15f, 0f, 0.05f), 0.2f, new Color(0.75f, 0.2f, 0.12f), 0.05f);
                Pot(new Vector3(0.62f, 0f, 0.1f), 0.12f, 1);
                Candle(new Vector3(0.45f, 0f, -0.25f), 0.18f);
                Fine(Part.Iron).Beam(new Vector3(-0.1f, 0.01f, -0.28f), new Vector3(0.2f, 0.01f, -0.22f), 0.05f, 0.008f, Vector3.up, Dye(Color.white * 1.8f), 0f, 0.2f);
            });
            Shelves(new Vector3(-4f, y, RoomZ), 180f, 1.5f, false);
            foreach ((float x, float z, float s) in new[] { (-3.1f, 3.3f, 1f), (-3.2f, 4.15f, 0.9f), (-7.9f, 3.25f, 0.85f) })
            {
                Cask(new Vector3(x, y, z), s);
                Solid(_colWood, new Vector3(x - 0.32f, y, z - 0.32f), new Vector3(x + 0.32f, y + 0.92f * s, z + 0.32f));
            }

            Sack(new Vector3(-7.9f, y, 6.15f), 0.7f, false);
            Sack(new Vector3(-7.3f, y, 6.2f), 0.62f, true);
            Solid(_colWood, new Vector3(-8.2f, y, 5.95f), new Vector3(-7f, y + 0.55f, RoomZ));
            // Hams and herbs under the beams.
            foreach (float x in new[] { -6.3f, -5.7f, -4.9f, -4.2f })
            {
                float drop = Next(0.35f, 0.6f);
                Fine(Part.Goods).Log(new Vector3(x, 4.5f, 4f), new Vector3(x, 4.5f - drop, 4f), 0.007f, 0.007f, 5, Dye(new Color(0.5f, 0.4f, 0.25f)));
                Fine(Part.Goods).Stone(new Vector3(x, 4.3f - drop, 4f), new Vector3(0.12f, 0.22f, 0.1f), Next(0f, 90f), Dye(new Color(0.62f, 0.26f, 0.16f)), 6, 0.25f);
            }
        }

        private void Armoury()
        {
            const float y = KeepGround;
            ArmsRack(new Vector3(-0.6f, y, RoomZ), 180f, 2.2f, true);
            ArmsRack(new Vector3(3.1f, y, RoomZ), 180f, 2.4f, false);
            OnWall(new Vector3(0f, 0f, RoomZ), 180f, () =>
            {
                Shield(new Vector3(-1.3f, 2.9f, 0f), 0.42f, 0);
                Shield(new Vector3(1.4f, 2.6f, 0f), 0.42f, 1);
                Shield(new Vector3(-4.2f, 2.9f, 0f), 0.42f, 2);
            });
            ArmourStand(new Vector3(-1.75f, y, 4.1f), 90f);
            ArmourStand(new Vector3(-1.75f, y, 5.1f), 90f);
            ArmourStand(new Vector3(-1.75f, y, 3.25f), 60f);
            Table(new Vector3(0.65f, y, 4.55f), 0f, 1.8f, 0.8f, false, false);
            Within(new Vector3(0.65f, y + 0.82f, 4.55f), Quaternion.identity, () =>
            {
                Sword(new Vector3(-0.5f, 0f, 0.1f), new Vector3(1f, 0f, 0.1f), Vector3.up);
                Sword(new Vector3(0.6f, 0f, -0.15f), new Vector3(-1f, 0f, -0.05f), Vector3.up);
                Candle(new Vector3(0.75f, -0.02f, 0.22f), 0.18f);
            });
            Chest(new Vector3(0.2f, y, 3.12f), 0f, 1.1f);
            Burn(new Vector3(0.9f, y + 2.3f, 4.6f), 0.08f, 6.5f, 1.8f, false);
            OnWall(new Vector3(HallEnd - Partition * 0.5f, 0f, 0f), -90f, () => Torch(new Vector3(3.3f, 2.4f, 0f), 6f, 2f));
        }

        private void StairHall()
        {
            foreach (float floor in new[] { KeepGround, KeepUpper })
            {
                OnWall(new Vector3(HallEnd + Partition * 0.5f, floor, 0f), 90f, () => Torch(new Vector3(3f, 2.1f, 0f), 8f, 2.4f));
                OnWall(new Vector3(0f, floor, RoomZ), 180f, () => Torch(new Vector3(-6.8f, 2.1f, 0f), 7f, 2.2f));
            }

            OnWall(new Vector3(HallEnd + Partition * 0.5f, 0f, 0f), 90f, () => Banner(new Vector3(0.4f, 3.9f, 0f), 1f, 2.3f, Part.ClothBlue));
            Chest(new Vector3(8.2f, KeepUpper, 6.2f), 225f, 0.9f);
        }

        // ------------------------------------------------------------------ the rooms above

        private void CouncilRoom()
        {
            const float y = KeepUpper;
            Rug(new Vector3(1.4f, y, -2.6f), 0f, 4.4f, 3.4f, Part.ClothBlue, Part.ClothOchre);
            Table(new Vector3(1.4f, y, -2.6f), 0f, 3f, 1.3f, false, false);
            Within(new Vector3(1.4f, y + 0.81f, -2.6f), Quaternion.identity, () =>
            {
                // The map they argue over.
                Sheet(Fine(Part.ClothCream), 10, 8, (u, v) => new Vector3((u - 0.5f) * 1.5f, 0.006f + 0.02f * Mathf.Pow(Mathf.Abs(u - 0.5f) * 2f, 6f), (v - 0.5f) * 0.85f), Dye(new Color(1.25f, 1.12f, 0.82f)), Vector3.up);
                Vector3 last = new Vector3(-0.6f, 0.016f, -0.3f);
                for (int i = 1; i <= 7; i++)
                {
                    var next = new Vector3(-0.6f + i * 0.17f, 0.016f, -0.3f + 0.35f * Mathf.Sin(i * 0.9f));
                    Fine(Part.Goods).Beam(last, next, 0.014f, 0.003f, Vector3.up, Dye(new Color(0.25f, 0.35f, 0.55f)));
                    last = next;
                }

                foreach ((float x, float z) in new[] { (-0.35f, 0.2f), (0.1f, 0.1f), (0.42f, -0.2f), (0.3f, 0.26f), (-0.2f, -0.22f) })
                {
                    Fine(Part.Timber).Box(new Vector3(x - 0.02f, 0.01f, z - 0.02f), new Vector3(x + 0.02f, 0.07f, z + 0.02f), Tone(1.6f));
                }

                Candle(new Vector3(-1f, -0.01f, 0.3f), 0.22f);
                Candle(new Vector3(1.05f, -0.01f, -0.3f), 0.2f);
                Mug(new Vector3(1.1f, -0.01f, 0.35f));
                Mug(new Vector3(-1.1f, -0.01f, -0.35f));
            });
            Chair(new Vector3(3.35f, y, -2.6f), -90f, true);
            foreach (float x in new[] { 0.5f, 1.4f, 2.3f })
            {
                Chair(new Vector3(x, y, -1.6f), 180f + Next(-14f, 14f));
                Chair(new Vector3(x, y, -3.6f), Next(-14f, 14f));
            }

            Hearth(new Vector3(HearthX, y, NorthRooms - Partition * 0.5f), 180f, 2f, KeepRoof - 0.7f - y, 9f, 4f);
            Chandelier(new Vector3(1.4f, y + 2.75f, -2.6f), 0.62f, 1.4f, 9f, 3.2f);
            Shelves(new Vector3(1.3f, y, -RoomZ), 0f, 1.5f, true);
            OnWall(new Vector3(HallEnd - Partition * 0.5f, 0f, 0f), -90f, () => Banner(new Vector3(-0.6f, y + 3.6f, 0f), 1.6f, 2.5f, Part.ClothRed));
            OnWall(new Vector3(Between + Partition * 0.5f, 0f, 0f), 90f, () =>
            {
                Shield(new Vector3(2.2f, y + 2.3f, 0f), 0.42f, 0);
                Shield(new Vector3(1f, y + 2.3f, 0f), 0.42f, 2);
            });
        }

        private void Bedchamber()
        {
            const float y = KeepUpper;
            Rug(new Vector3(-6f, y, -2.2f), 0f, 3.4f, 3f, Part.ClothRed, Part.ClothOchre);
            LordsBed(new Vector3(-7.4f, y, -2.2f), 90f, Part.ClothRed);
            Chest(new Vector3(-5.75f, y, -2.2f), 90f, 1.3f);
            Table(new Vector3(-7.9f, y, -4.3f), 90f, 0.9f, 0.6f, false, false);
            Candle(new Vector3(-7.9f, y + 0.8f, -4.3f), 0.2f);
            Pot(new Vector3(-7.85f, y + 0.8f, -4.05f), 0.08f, 0);
            Burn(new Vector3(-7.4f, y + 1.35f, -4.3f), 0.08f, 7f, 2.4f, false);
            Shelves(new Vector3(Between - Partition * 0.5f, y, -1.6f), -90f, 1.4f, true);
            Chair(new Vector3(-3.6f, y, 0.6f), 215f, true);
            ArmourStand(new Vector3(-3.4f, y, 1.8f), 215f);
            OnWall(new Vector3(-5.4f, y, -RoomZ), 0f, () => Banner(new Vector3(-0.55f, 3.5f, 0f), 0.7f, 2.1f, Part.ClothBlue));
            OnWall(new Vector3(0f, y, NorthRooms - Partition * 0.5f), 180f, () => Torch(new Vector3(7.4f, 2.1f, 0f), 7f, 2f));
        }

        private void Chapel()
        {
            const float y = KeepUpper, x = -5.6f;
            Fine(Part.StoneWall).Box(new Vector3(x - 0.95f, y, 5.55f), new Vector3(x + 0.95f, y + 0.95f, 6.2f), Tone(1.3f));
            Fine(Part.StoneWall).Box(new Vector3(x - 1.05f, y + 0.95f, 5.48f), new Vector3(x + 1.05f, y + 1.05f, 6.27f), Tone(1.45f));
            Solid(_colStone, new Vector3(x - 1.05f, y, 5.48f), new Vector3(x + 1.05f, y + 1.05f, 6.27f));
            Sheet(Fine(Part.ClothCream), 8, 14, (u, v) =>
            {
                float s = v * 1.5f, z = s < 0.35f ? 5.465f : 5.465f + (s - 0.35f) / 1.15f * 0.75f;
                return new Vector3(x + (u - 0.5f) * 0.9f, s < 0.35f ? y + 0.71f + s : y + 1.062f, z);
            }, Dye(new Color(1.35f, 1.3f, 1.2f)), new Vector3(0f, 1f, -0.4f));
            Beam(new Vector3(x, y + 1.06f, 5.95f), new Vector3(x, y + 1.75f, 5.95f), 0.06f, 0.05f, Vector3.forward, Dye(new Color(2f, 1.5f, 0.6f)));
            Beam(new Vector3(x - 0.2f, y + 1.52f, 5.95f), new Vector3(x + 0.2f, y + 1.52f, 5.95f), 0.06f, 0.05f, Vector3.forward, Dye(new Color(2f, 1.5f, 0.6f)));
            foreach (float side in new[] { -1f, 1f })
            {
                Candle(new Vector3(x + side * 0.55f, y + 1.06f, 5.85f), 0.26f);
                Candle(new Vector3(x + side * 0.72f, y + 1.06f, 5.95f), 0.2f);
                OnWall(new Vector3(x + side * 1.55f, y, RoomZ), 180f, () => Banner(new Vector3(0f, 3.4f, 0f), 0.7f, 2.2f, Part.ClothBlue));
            }

            Burn(new Vector3(x, y + 1.7f, 5.6f), 0.08f, 7f, 2.6f, false);
            Rug(new Vector3(x, y, 4.75f), 0f, 1.5f, 1.2f, Part.ClothRed, Part.ClothOchre);
            Bench(new Vector3(-7.4f, y, 4.3f), 90f, 1.8f);
            Bench(new Vector3(-3.7f, y, 4.5f), 90f, 1.8f);
        }

        private void ScribesRoom()
        {
            const float y = KeepUpper;
            Within(new Vector3(-1.55f, y, 4.9f), Quaternion.Euler(0f, 90f, 0f), () => Bunk(Vector3.zero, 0f));
            Table(new Vector3(1.6f, y, 5.9f), 0f, 1.8f, 0.8f, false, false);
            Chair(new Vector3(1.5f, y, 5.1f), 8f);
            Within(new Vector3(1.6f, y + 0.8f, 5.9f), Quaternion.identity, () =>
            {
                Fine(Part.ClothCream).Box(new Vector3(-0.28f, 0f, -0.25f), new Vector3(0.02f, 0.012f, 0.12f), Dye(new Color(1.35f, 1.25f, 1f)));
                Fine(Part.Goods).Box(new Vector3(0.18f, 0f, -0.15f), new Vector3(0.42f, 0.06f, 0.18f), Dye(new Color(0.5f, 0.18f, 0.12f)));
                Fine(Part.Goods).Box(new Vector3(0.2f, 0.06f, -0.12f), new Vector3(0.42f, 0.1f, 0.16f), Dye(new Color(0.2f, 0.3f, 0.22f)));
                Candle(new Vector3(-0.55f, 0f, 0.05f), 0.2f);
                Pot(new Vector3(-0.42f, 0f, -0.1f), 0.035f, 0);
            });
            Shelves(new Vector3(4f, y, RoomZ), 180f, 1.4f, true);
            Chest(new Vector3(0.4f, y, 3.12f), 0f);
            Burn(new Vector3(1.2f, y + 1.6f, 5.4f), 0.08f, 7f, 2.4f, false);
        }

        /// <summary>Hangs things on a wall that faces <paramref name="yaw"/>; x runs along it.</summary>
        private void OnWall(Vector3 at, float yaw, Action build) => Within(at, Quaternion.Euler(0f, yaw, 0f), build);

        // ------------------------------------------------------------------ the court before the door

        private void BuildForecourt()
        {
            L.Plot court = L.Forecourt;
            At(court.Position, court.Rotation);
            const float thick = 0.7f, tall = 2.7f, gate = 2.7f;
            float hx = court.Width * 0.5f, hz = court.Depth * 0.5f, m = thick * 0.5f;
            void Low(Vector3 a, Vector3 b)
            {
                Wall(Part.StoneWall, Part.StoneWall, a, b, -0.5f, tall, thick, 1f, 1f, _colStone);
                Vector3 along = (b - a).normalized;
                float length = Vector3.Distance(a, b);
                Within((a + b) * 0.5f, Quaternion.LookRotation(Vector3.Cross(along, Vector3.up), Vector3.up), () =>
                {
                    Fine(Part.StoneWall).Box(new Vector3(-length * 0.5f - 0.05f, tall, -m - 0.08f), new Vector3(length * 0.5f + 0.05f, tall + 0.14f, m + 0.08f), Tone(1.14f, 0.05f));
                });
                Stand(court.Position + court.Rotation * ((a + b) * 0.5f), court.Yaw, Mathf.Abs(a.x - b.x) + thick, Mathf.Abs(a.z - b.z) + thick);
            }

            Low(new Vector3(-hx + m, 0f, -hz), new Vector3(-hx + m, 0f, hz));
            Low(new Vector3(hx - m, 0f, hz), new Vector3(hx - m, 0f, -hz));
            Low(new Vector3(-gate, 0f, -hz + m), new Vector3(-hx + thick, 0f, -hz + m));
            Low(new Vector3(hx - thick, 0f, -hz + m), new Vector3(gate, 0f, -hz + m));
            var arch = new Opening(0f, 0f, 1.6f, 3.3f, true);
            Wall(Part.StoneWall, Part.StoneWall, new Vector3(gate, 0f, -hz + m), new Vector3(-gate, 0f, -hz + m), 0f, 4.3f, 1.1f, 1f, 1f, _colStone, arch);
            Fine(Part.StoneWall).Box(new Vector3(-gate - 0.1f, -0.5f, -hz + m - 0.62f), new Vector3(-1.6f, 0.4f, -hz + m + 0.62f), Tone(0.95f));
            Fine(Part.StoneWall).Box(new Vector3(1.6f, -0.5f, -hz + m - 0.62f), new Vector3(gate + 0.1f, 0.4f, -hz + m + 0.62f), Tone(0.95f));
            Within(new Vector3(0f, 0f, -hz + m - 0.55f), Quaternion.Euler(0f, 180f, 0f), () =>
            {
                Surround(arch);
                Battlement(-gate, gate, 4.3f, 1.1f, 0.35f, 0.6f);
                Torch(new Vector3(-2.15f, 2.3f, 0f), 8f, 2f, true);
                Torch(new Vector3(2.15f, 2.3f, 0f), 8f, 2f, true);
            });
            Within(new Vector3(0f, 0f, -hz + m + 0.55f), Quaternion.identity, () => Surround(arch));
            foreach (float side in new[] { -1f, 1f })
            {
                Leaf(new Vector3(side * 1.62f, 0f, -hz + thick + 0.35f), side < 0f ? -84f : 264f, 1.55f, 2.9f);
            }

            foreach ((float x, float z, float s) in new[] { (-8.2f, 3.2f, 1f), (-8.25f, 2.4f, 0.92f), (8.2f, -3.2f, 1f) })
            {
                Cask(new Vector3(x, 0f, z), s);
                Solid(_colWood, new Vector3(x - 0.33f, 0f, z - 0.33f), new Vector3(x + 0.33f, 0.92f * s, z + 0.33f));
            }

            Crate(new Vector3(8.1f, 0f, -2.2f), 10f, 0.75f, 0.6f);
            Solid(_colWood, new Vector3(7.65f, 0f, -2.65f), new Vector3(8.55f, 0.6f, -1.75f));
            AtTown();
        }
    }
}
