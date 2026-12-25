using System;
using MedievalCombat.AI;
using UnityEngine;
using L = MedievalCombat.Arena.MedievalTownLayout;

namespace MedievalCombat.Arena
{
    /// <summary>
    /// The parish church, to walk into: in by the west door under the tower, where the bell rope hangs, through the
    /// tower's arch into the nave, and up a step to the altar in the chancel. Its own space has the altar to +X.
    /// </summary>
    public sealed partial class MedievalTown
    {
        // Half the nave and the chancel, outside, and how high their walls and roofs are; the tower.
        private const float NaveX = 5.6f, NaveZ = 3.4f, NaveWall = 5.2f, NaveRise = 3.5f;
        private const float ChancelX = 2.1f, ChancelZ = 2.3f, ChancelWall = 3.8f, ChancelRise = 2.4f, ChancelMiddle = NaveX + ChancelX, East = NaveX + ChancelX * 2f;
        private const float TowerHalf = 2.2f, TowerTop = 10.6f, Spire = 4.8f, TowerMiddle = -NaveX - TowerHalf * 0.84f, West = TowerMiddle - TowerHalf;
        private const float NaveThick = 0.6f, ChancelThick = 0.5f, TowerThick = 0.7f;
        private const float ChancelFloor = RoomFloor + 0.17f, TowerCeiling = 4.9f;
        private const float ChurchShade = 0.5f, ChurchYaw = 12f;
        /// <summary>So many numbers did the solid church that stood here take from the town's random.</summary>
        private const int DrawnForTheChurch = 4082;

        private static readonly Color Ochre = new Color(1f, 0.42f, 0.26f);

        private void BuildChurchAndGraveyard()
        {
            Vector3 c = L.ChurchCenter;
            Quaternion rot = Quaternion.Euler(0f, ChurchYaw, 0f);
            Vector3 nave = c + rot * Vector3.right * 0.6f;
            Stand(nave + rot * Vector3.right * 0.4f, ChurchYaw, 19f, 7.4f);
            OnItsOwn(1, DrawnForTheChurch, () =>
            {
                At(nave, rot);
                ChurchWalls();
                ChurchRoofs();
                ChurchOutside();
                Within(new Vector3(TowerMiddle, 0f, 0f), Quaternion.identity, ChurchTower);
                Indoors(ChurchShade, ChurchFloors);
                Furnish("Church", new Vector3(0f, 2f, 0f), 27f, () => Indoors(ChurchShade, () =>
                {
                    UnderTheTower();
                    InTheNave();
                    InTheChancel();
                }));
                Close(new Vector3(0f, 2.6f, 0f), new Vector3(NaveX * 2f + 0.2f, 5.6f, NaveZ * 2f + 0.2f));
                Close(new Vector3(ChancelMiddle, 2f, 0f), new Vector3(ChancelX * 2f + 0.2f, 4.4f, ChancelZ * 2f + 0.2f));
                Close(new Vector3(TowerMiddle, 5f, 0f), new Vector3(TowerHalf * 2f + 0.2f, 10.4f, TowerHalf * 2f + 0.2f));
            });
            AtTown();
            BuildChurchyard(c, rot, nave);
        }

        // ------------------------------------------------------------------ walls and roofs

        private static float NaveWindow(int i) => i * 3.4f + 0.1f;

        private static Opening Lancet(float x, float sill, float half, float height) => new Opening(x, sill, half, height, pointed: true);

        /// <summary>A wall of the church from a to b, its outside on the left of that way: stone, and limewashed within.</summary>
        private void ChurchWall(Vector3 a, Vector3 b, float y0, float y1, float thick, params Opening[] openings) =>
            Wall(Part.StoneWall, Part.Plaster, a, b, y0, y1, thick, 1f, ChurchShade * 1.12f, _colStone, openings);

        private void ChurchWalls()
        {
            const float foot = -0.3f, side = NaveZ - NaveThick * 0.5f, end = NaveX - NaveThick * 0.5f, inner = NaveZ - NaveThick, middle = 1.9f;
            foreach (float z in new[] { 1f, -1f })
            {
                var windows = new Opening[3];
                for (int i = -1; i <= 1; i++)
                {
                    windows[i + 1] = Lancet(NaveWindow(i) * z, 1.75f, 0.46f, 2.35f);
                }

                ChurchWall(new Vector3(-NaveX * z, 0f, side * z), new Vector3(NaveX * z, 0f, side * z), foot, NaveWall, NaveThick, windows);
                const float aisle = ChancelZ - ChancelThick * 0.5f;
                ChurchWall(new Vector3(ChancelMiddle - ChancelX * z, 0f, aisle * z), new Vector3(ChancelMiddle + ChancelX * z, 0f, aisle * z), foot, ChancelWall, ChancelThick, Lancet(0f, 1.4f, 0.4f, 1.8f));
                // Beside the arches at both ends of the nave.
                ChurchWall(new Vector3(end, 0f, z > 0f ? inner : -middle), new Vector3(end, 0f, z > 0f ? middle : -inner), foot, NaveWall, NaveThick);
                ChurchWall(new Vector3(-end, 0f, z > 0f ? middle : -inner), new Vector3(-end, 0f, z > 0f ? inner : -middle), foot, NaveWall, NaveThick);
            }

            const float shade = ChurchShade * 1.12f;
            Wall(Part.Plaster, Part.Plaster, new Vector3(end, 0f, middle), new Vector3(end, 0f, -middle), foot, ChancelWall, NaveThick, shade, shade, _colStone, Lancet(0f, RoomFloor, 1.45f, 3.4f));
            ChurchWall(new Vector3(end, 0f, middle), new Vector3(end, 0f, -middle), ChancelWall, NaveWall, NaveThick);
            Wall(Part.StoneWall, Part.Plaster, new Vector3(-end, 0f, -middle), new Vector3(-end, 0f, middle), foot, NaveWall, NaveThick, ChurchShade * 0.9f, shade, _colStone, Lancet(0f, RoomFloor, 1.05f, 3.5f));
            const float across = ChancelZ - ChancelThick;
            ChurchWall(new Vector3(East - ChancelThick * 0.5f, 0f, across), new Vector3(East - ChancelThick * 0.5f, 0f, -across), foot, ChancelWall, ChancelThick, Lancet(0f, 1.3f, 0.75f, 2.36f));
        }

        private void ChurchRoofs()
        {
            foreach (float x in new[] { -NaveX, NaveX })
            {
                Triangle(Fine(Part.StoneWall), new Vector3(x, NaveWall, -NaveZ), new Vector3(x, NaveWall, NaveZ), new Vector3(x, NaveWall + NaveRise, 0f), Tone(1f, 0.02f));
            }

            Triangle(Fine(Part.StoneWall), new Vector3(East, ChancelWall, -ChancelZ), new Vector3(East, ChancelWall, ChancelZ), new Vector3(East, ChancelWall + ChancelRise, 0f), Tone(1f, 0.02f));
            InnerGables(NaveX - NaveThick, NaveZ, NaveWall, NaveRise);
            Within(new Vector3(ChancelMiddle, 0f, 0f), Quaternion.identity, () => InnerGables(ChancelX - 0.02f, ChancelZ, ChancelWall, ChancelRise));
            Within(new Vector3(0f, NaveWall, 0f), Quaternion.identity, () => GableRoof(Part.RoofSlate, Vector3.zero, Vector3.right, NaveX * 2f, NaveZ * 2f, NaveRise, 0.35f, 0.18f));
            GableRoof(Part.RoofSlate, new Vector3(ChancelMiddle, ChancelWall, 0f), Vector3.right, ChancelX * 2f, ChancelZ * 2f, ChancelRise, 0.3f, 0.2f);
            RoofSolids(NaveX, NaveZ, NaveWall, NaveRise, 0.35f, 0.1f);
            Within(new Vector3(ChancelMiddle, 0f, 0f), Quaternion.identity, () => RoofSolids(ChancelX, ChancelZ, ChancelWall, ChancelRise, 0.3f, 0.1f));
        }

        /// <summary>What is on the walls from the churchyard: buttresses, stone round the windows, corbels and quoins.</summary>
        private void ChurchOutside()
        {
            foreach (float z in new[] { -1f, 1f })
            {
                Quaternion facing = Quaternion.Euler(0f, z > 0f ? 0f : 180f, 0f);
                // The foot of the walls stands out a little; in front of them only, because the floor is behind.
                Fine(Part.StoneWall).Box(new Vector3(-NaveX - 0.12f, -0.2f, z > 0f ? NaveZ - 0.2f : -NaveZ - 0.12f), new Vector3(NaveX + 0.12f, 0.6f, z > 0f ? NaveZ + 0.12f : -NaveZ + 0.2f), Tone(0.9f));
                Fine(Part.StoneWall).Box(new Vector3(NaveX, -0.2f, z > 0f ? ChancelZ - 0.2f : -ChancelZ - 0.12f), new Vector3(East + 0.12f, 0.6f, z > 0f ? ChancelZ + 0.12f : -ChancelZ + 0.2f), Tone(0.9f));
                for (int i = -1; i <= 2; i++)
                {
                    // Buttresses in two steps, their tops sloped to shed the rain.
                    Within(new Vector3(i * 3.4f - 1.6f, 0f, z * NaveZ), facing, () =>
                    {
                        Fine(Part.StoneWall).Box(new Vector3(-0.32f, -0.2f, -0.1f), new Vector3(0.32f, 2.5f, 0.72f), Tone(1.04f));
                        Fine(Part.StoneWall).Box(new Vector3(-0.28f, 2.5f, -0.1f), new Vector3(0.28f, 4.1f, 0.4f), Tone(1.04f));
                        Fine(Part.StoneWall).Beam(new Vector3(0f, 2.42f, 0.8f), new Vector3(0f, 2.98f, 0.3f), 0.7f, 0.12f, new Vector3(0f, 0.7f, 0.7f), Tone(1.15f));
                        Fine(Part.StoneWall).Beam(new Vector3(0f, 4.02f, 0.48f), new Vector3(0f, 4.6f, -0.02f), 0.62f, 0.12f, new Vector3(0f, 0.7f, 0.7f), Tone(1.15f));
                        Solid(_colStone, new Vector3(-0.32f, -0.2f, -0.1f), new Vector3(0.32f, 2.5f, 0.72f));
                        Solid(_colStone, new Vector3(-0.28f, 2.5f, -0.1f), new Vector3(0.28f, 4.1f, 0.4f));
                    });
                    if (i < 2)
                    {
                        GothicOpening(new Vector3(NaveWindow(i), 1.75f, z * NaveZ), facing, 0.46f, 2.35f, Part.Glass, true);
                    }
                }

                GothicOpening(new Vector3(ChancelMiddle, 1.4f, z * ChancelZ), facing, 0.4f, 1.8f, Part.Glass, true);
                for (float x = -NaveX + 0.2f; x < NaveX; x += 0.52f)
                {
                    Fine(Part.StoneWall).Box(new Vector3(x - 0.09f, NaveWall - 0.3f, Mathf.Min(z * NaveZ, z * (NaveZ + 0.16f))), new Vector3(x + 0.09f, NaveWall - 0.08f, Mathf.Max(z * NaveZ, z * (NaveZ + 0.16f))), Tone(1.1f));
                }

                Quoins(new Vector3(NaveX, 0f, z * NaveZ), 1f, z, NaveWall);
                Quoins(new Vector3(East, 0f, z * ChancelZ), 1f, z, ChancelWall);
            }

            Fine(Part.StoneWall).Box(new Vector3(East - 0.2f, -0.2f, -ChancelZ - 0.12f), new Vector3(East + 0.12f, 0.6f, ChancelZ + 0.12f), Tone(0.9f));
            GothicOpening(new Vector3(East, 1.3f, 0f), Quaternion.Euler(0f, 90f, 0f), 0.75f, 2.36f, Part.Glass, true);
        }

        // ------------------------------------------------------------------ the tower

        private void ChurchTower()
        {
            const float line = TowerHalf - TowerThick * 0.5f, ends = TowerHalf - TowerThick, dark = ChurchShade * 0.9f;
            foreach (float z in new[] { 1f, -1f })
            {
                Wall(Part.StoneWall, Part.StoneWall, new Vector3(-TowerHalf * z, 0f, line * z), new Vector3(TowerHalf * z, 0f, line * z), -0.3f, TowerTop, TowerThick, 1f, dark, _colStone);
                // The splayed foot, to both sides of the door and along the flanks.
                Fine(Part.StoneWall).Box(new Vector3(-TowerHalf - 0.14f, -0.2f, z > 0f ? TowerHalf - 0.2f : -TowerHalf - 0.14f), new Vector3(TowerHalf, 0.7f, z > 0f ? TowerHalf + 0.14f : -TowerHalf + 0.2f), Tone(0.9f));
                Fine(Part.StoneWall).Box(new Vector3(-TowerHalf - 0.14f, -0.2f, z > 0f ? 1.05f : -TowerHalf), new Vector3(-TowerHalf + 0.2f, 0.7f, z > 0f ? TowerHalf : -1.05f), Tone(0.9f));
            }

            var door = new Opening(0f, 0f, 0.8f, 3.02f, pointed: true);
            Wall(Part.StoneWall, Part.StoneWall, new Vector3(-line, 0f, -ends), new Vector3(-line, 0f, ends), -0.3f, TowerTop, TowerThick, 1f, dark, _colStone, door);
            // Its side towards the nave shows only above that roof.
            Wall(Part.StoneWall, Part.StoneWall, new Vector3(line, 0f, ends), new Vector3(line, 0f, -ends), NaveWall, TowerTop, TowerThick, 1f, dark, _colStone);
            Solid(_colStone, new Vector3(-TowerHalf, TowerTop - 0.3f, -TowerHalf), new Vector3(TowerHalf, TowerTop + Spire * 0.4f, TowerHalf));
            foreach ((float y, float grow) in new[] { (5.2f, 0.1f), (7.35f, 0.08f), (TowerTop - 0.3f, 0.16f), (TowerTop - 0.12f, 0.26f) })
            {
                Fine(Part.StoneWall).Box(new Vector3(-TowerHalf - grow, y, -TowerHalf - grow), new Vector3(TowerHalf + grow, y + 0.18f, TowerHalf + grow), Tone(1.12f));
            }

            foreach (float x in new[] { -1f, 1f })
            {
                foreach (float z in new[] { -1f, 1f })
                {
                    Quoins(new Vector3(x * TowerHalf, 0f, z * TowerHalf), x, z, TowerTop - 0.4f);
                }
            }

            for (int k = 0; k < 4; k++)
            {
                Quaternion facing = Quaternion.Euler(0f, k * 90f, 0f);
                foreach (float x in new[] { -0.62f, 0.62f })
                {
                    GothicOpening(facing * new Vector3(x, 7.7f, TowerHalf), facing, 0.4f, 1.95f, Part.Opening);
                }

                GothicOpening(facing * new Vector3(0f, 5.65f, TowerHalf), facing, 0.16f, 0.95f, Part.Opening);
                // The spire flares at its foot, and each side dips a little.
                float edge = TowerHalf + 0.45f;
                Vector3 On(float u, float v)
                {
                    float s = 1f - v, up = s * Spire, w = edge * (v < 0.82f ? v * 0.93f / 0.82f * 0.88f : Mathf.Lerp(0.818f, 1f, (v - 0.82f) / 0.18f));
                    return facing * new Vector3((u * 2f - 1f) * w, TowerTop + up * 1f, w);
                }

                Sheet(Fine(Part.RoofSlate), 6, 12, (u, v) => On(u, 1f - v), Tone(1f, 0.05f), facing * new Vector3(0f, 0.5f, 1f));
                Fine(Part.RoofSlate).Beam(On(1f, 0.02f), On(1f, 0.82f), 0.14f, 0.1f, facing * new Vector3(1f, 0.6f, 1f), Tone(0.85f));
                Fine(Part.RoofSlate).Beam(On(1f, 0.82f), On(1f, 1f), 0.14f, 0.1f, facing * new Vector3(1f, 0.6f, 1f), Tone(0.85f));
            }

            Within(new Vector3(-TowerHalf, 0f, 0f), Quaternion.Euler(0f, -90f, 0f), () =>
            {
                GothicOpening(new Vector3(0f, 0.12f, 0f), Quaternion.identity, door.Half, door.Height - 0.12f, Part.WoodPlanks, true);
                Threshold(door.Half, TowerThick, 0.95f);
                Indoors(0.62f, () =>
                {
                    foreach (float x in new[] { -1f, 1f })
                    {
                        PointedLeaf(new Vector3(x * (door.Half - 0.02f), RoomFloor, -TowerThick - 0.02f), x, 100f, door);
                    }
                });
            });
            float tip = TowerTop + Spire;
            Fine(Part.Iron).Log(new Vector3(0f, tip - 0.3f, 0f), new Vector3(0f, tip + 1.25f, 0f), 0.04f, 0.03f, 8, Dye(Color.white));
            Fine(Part.Iron).Log(new Vector3(-0.32f, tip + 0.85f, 0f), new Vector3(0.32f, tip + 0.85f, 0f), 0.03f, 0.03f, 8, Dye(Color.white));
            Fine(Part.Iron).Stone(new Vector3(0f, tip, 0f), Vector3.one * 0.11f, 0f, Dye(Color.white), 5, 0f);
        }

        /// <summary>One of the two leaves of a pointed door that looks to +Z, hinged on the side <paramref name="hand"/> and opened inwards.</summary>
        private void PointedLeaf(Vector3 hinge, float hand, float open, Opening door)
        {
            Within(hinge, Quaternion.Euler(0f, -hand * open, 0f), () =>
            {
                const int boards = 4;
                float wide = door.Half - 0.03f, each = wide / boards;
                for (int i = 0; i < boards; i++)
                {
                    float x = each * (i + 0.5f);
                    Fine(Part.WoodPlanks).Beam(new Vector3(-hand * x, 0.03f, 0f), new Vector3(-hand * x, door.Edge(door.Half - x + each * 0.5f) - RoomFloor - 0.06f, 0f), each - 0.007f, 0.06f, Vector3.forward, Tone(0.95f, 0.12f), Next(0f, 9f));
                }

                foreach (float y in new[] { 0.45f, 1.55f })
                {
                    foreach (float z in new[] { -0.037f, 0.037f })
                    {
                        Fine(Part.Iron).Beam(new Vector3(0f, y, z), new Vector3(-hand * wide * 0.9f, y, z), 0.08f, 0.016f, Vector3.forward, Dye(Color.white * 1.2f), 0f, 0.5f);
                    }
                }

                foreach (float z in new[] { -0.05f, 0.05f })
                {
                    Fine(Part.Iron).Lathe(new Vector3(-hand * wide * 0.84f, 1.02f, z), new[] { new Vector2(0.05f, 0f), new Vector2(0.062f, 0.008f), new Vector2(0.05f, 0.016f) }, 10, Dye(Color.white * 1.3f));
                }

                Solid(_colWood, new Vector3(Mathf.Min(0f, -hand * wide), 0f, -0.04f), new Vector3(Mathf.Max(0f, -hand * wide), 2.1f, 0.04f));
            });
        }

        // ------------------------------------------------------------------ inside

        private void ChurchFloors()
        {
            const float x0 = -NaveX, x1 = NaveX, z = NaveZ - NaveThick;
            Flags(West + TowerThick - 0.05f, x0 + NaveThick + 0.02f, -TowerHalf + TowerThick, TowerHalf - TowerThick, RoomFloor, 0.95f);
            Flags(x0 + NaveThick, x1 - NaveThick, -z, z, RoomFloor, 1f);
            // Up a step under the chancel arch.
            Flags(x1 - NaveThick + 0.12f, x1, -1.45f, 1.45f, ChancelFloor, 1.08f, 0.5f);
            Flags(x1, East - ChancelThick, -ChancelZ + ChancelThick, ChancelZ - ChancelThick, ChancelFloor, 1.05f, 0.5f);
            foreach (float at in new[] { -1.6f, 1.8f })
            {
                Within(new Vector3(at, 0f, 0f), Quaternion.identity, () =>
                {
                    // A tie beam on wall posts and a crown post with its four braces, under the rafters' collars.
                    const float beam = NaveWall - 0.12f;
                    Beam(new Vector3(0f, beam, -z - 0.15f), new Vector3(0f, beam, z + 0.15f), 0.26f, 0.28f, Vector3.up, Tone(0.95f));
                    Beam(new Vector3(0f, beam, 0f), new Vector3(0f, NaveWall + 2.1f, 0f), 0.2f, 0.2f, Vector3.right, Tone(1f));
                    Fine(Part.Timber).Lathe(new Vector3(0f, NaveWall + 0.9f, 0f), new[] { new Vector2(0.13f, 0f), new Vector2(0.18f, 0.05f), new Vector2(0.18f, 0.1f), new Vector2(0.13f, 0.15f) }, 8, Tone(1.1f));
                    Beam(new Vector3(0f, NaveWall + 2.15f, -1.4f), new Vector3(0f, NaveWall + 2.15f, 1.4f), 0.16f, 0.16f, Vector3.up, Tone(0.95f));
                    foreach (float s in new[] { -1f, 1f })
                    {
                        Beam(new Vector3(0f, NaveWall + 1.1f, 0f), new Vector3(0f, NaveWall + 2.1f, s * 0.95f), 0.13f, 0.12f, Vector3.right, Tone(0.95f));
                        Beam(new Vector3(0f, NaveWall + 1.1f, 0f), new Vector3(s * 0.95f, NaveWall + 1.98f, 0f), 0.12f, 0.12f, Vector3.forward, Tone(0.95f));
                        Beam(new Vector3(0f, 3.3f, s * (z - 0.06f)), new Vector3(0f, beam - 0.1f, s * (z - 0.06f)), 0.2f, 0.16f, Vector3.right, Tone(0.95f));
                        Beam(new Vector3(0f, 3.75f, s * (z - 0.1f)), new Vector3(0f, beam - 0.1f, s * (z - 0.95f)), 0.16f, 0.14f, Vector3.right, Tone(0.95f));
                        Fine(Part.StoneWall).Box(new Vector3(-0.15f, 3.08f, s > 0f ? z - 0.2f : -z), new Vector3(0.15f, 3.32f, s > 0f ? z : -z + 0.2f), Tone(1.2f));
                    }

                    Solid(_colWood, new Vector3(-0.13f, beam - 0.14f, -z), new Vector3(0.13f, beam + 0.14f, z));
                });
            }

            Beam(new Vector3(-NaveX + NaveThick, NaveWall + 1.98f, 0f), new Vector3(NaveX - NaveThick, NaveWall + 1.98f, 0f), 0.14f, 0.16f, Vector3.up, Tone(0.95f));

            // The ringers' ceiling.
            const float reach = TowerHalf - TowerThick;
            Within(new Vector3(TowerMiddle, 0f, 0f), Quaternion.identity, () =>
            {
                Planks(-reach, reach + TowerThick, -reach, reach, TowerCeiling, 0.8f);
                for (float x = -reach + 0.25f; x < reach + 0.3f; x += 0.62f)
                {
                    Beam(new Vector3(x, TowerCeiling - 0.15f, -reach - 0.05f), new Vector3(x, TowerCeiling - 0.15f, reach + 0.05f), 0.13f, 0.18f, Vector3.up, Tone(0.95f));
                }
            });
        }

        private void UnderTheTower()
        {
            const float y = RoomFloor;
            // The rope of the bell that is rung when bandits come, with its woollen grip.
            var top = new Vector3(TowerMiddle + 0.35f, TowerCeiling - 0.05f, 0.95f);
            Color32 rope = Dye(new Color(1.1f, 0.92f, 0.62f));
            Fine(Part.Goods).Log(top, new Vector3(top.x, 1.1f, top.z), 0.014f, 0.014f, 7, rope);
            Fine(Part.ClothRed).Log(new Vector3(top.x, 1.95f, top.z), new Vector3(top.x, 1.35f, top.z), 0.03f, 0.03f, 9, Dye(Color.white * 1.6f));
            for (int i = 0; i < 3; i++)
            {
                float a = i * 2.1f;
                Fine(Part.Goods).Lathe(new Vector3(top.x + Mathf.Cos(a) * 0.02f, y + 0.012f + i * 0.024f, top.z), new[] { new Vector2(0.13f, 0f), new Vector2(0.145f, 0.012f), new Vector2(0.13f, 0.024f), new Vector2(0.118f, 0.012f), new Vector2(0.13f, 0f) }, 18, rope);
            }

            Fine(Part.Goods).Log(new Vector3(top.x, 1.1f, top.z), new Vector3(top.x + 0.12f, y + 0.05f, top.z), 0.014f, 0.014f, 7, rope);

            // The sexton's things: spade, bier against the wall, a chest for the poor.
            Bier(new Vector3(TowerMiddle + 0.15f, y, -TowerHalf + TowerThick + 0.16f));
            Chest(new Vector3(West + TowerThick + 1.35f, y, TowerHalf - TowerThick - 0.3f), 180f, 0.7f);
            OnWall(new Vector3(TowerMiddle + 0.9f, 0f, TowerHalf - TowerThick), 180f, () => Torch(new Vector3(0f, 2.05f, 0f), 5.5f, 2f));
        }

        /// <summary>The litter the dead are carried on, leant up against a wall behind it at -Z.</summary>
        private void Bier(Vector3 at) => Within(at, Quaternion.Euler(-8f, 0f, 0f), () =>
        {
            foreach (float x in new[] { -0.27f, 0.27f })
            {
                Fine(Part.Bark).Log(new Vector3(x, 0f, 0f), new Vector3(x, 2.15f, 0f), 0.026f, 0.026f, 7, Tone(1.5f), Next(0f, 9f));
            }

            for (int i = 0; i < 7; i++)
            {
                Beam(new Vector3(-0.29f, 0.35f + i * 0.24f, 0.01f), new Vector3(0.29f, 0.35f + i * 0.24f, 0.01f), 0.09f, 0.025f, Vector3.forward, Tone(1.2f));
            }
        });

        private void InTheNave()
        {
            const float y = RoomFloor, z = NaveZ - NaveThick, x = NaveX - NaveThick;
            for (int i = 0; i < 4; i++)
            {
                foreach (float s in new[] { -1f, 1f })
                {
                    Pew(new Vector3(-1.75f + i * 1.15f, y, s * 1.72f));
                }
            }

            Font(new Vector3(-3.7f, y, -1.65f));
            Pulpit(new Vector3(x - 0.75f, y, -z + 0.75f));
            Votive(new Vector3(x - 0.32f, y, 2.3f));
            Slab(new Vector3(0.4f, y, 0f));
            Chest(new Vector3(-x + 0.36f, y, z - 0.75f), 90f, 0.95f);

            // Candles on a wheel that hangs from the ridge between the tie beams, and torches by the tower's arch.
            Chandelier(new Vector3(0.1f, 3.25f, 0f), 0.62f, NaveWall + 1.95f - 3.25f, 9.5f, 3.4f);
            foreach (float s in new[] { -1f, 1f })
            {
                OnWall(new Vector3(-x, 0f, s * 1.62f), 90f, () => Torch(new Vector3(0f, 2.15f, 0f), 5.5f, 1.8f));
                OnWall(new Vector3(-1.6f, 0f, s * z), s > 0f ? 180f : 0f, () => Banner(new Vector3(0f, 3f, 0f), 0.62f, 1.5f, s > 0f ? Part.ClothBlue : Part.ClothRed, Part.ClothOchre));
            }

            Somebody(4, new Vector3(2.75f, y, -1.5f), 90f, Chore.Pray);
            Somebody(0, new Vector3(x - 1.15f, y, 2.25f), 90f, Chore.Pray);
            Rood();
            foreach (float s in new[] { -1f, 1f })
            {
                OnWall(new Vector3(0f, 0f, s * z), s > 0f ? 180f : 0f, () => PaintedWall(-x, x, 0.9f, at => Mathf.Abs(Mathf.Repeat(at * -s - 0.1f + 1.7f, 3.4f) - 1.7f) < 0.5f && Mathf.Abs(at) < 4.4f));
            }

            OnWall(new Vector3(x, 0f, 0f), -90f, () => PaintedArch(1.45f, 3.4f + RoomFloor));
        }

        /// <summary>A plain bench with a back, for four; who sits in it looks to +X.</summary>
        private void Pew(Vector3 at) => Piece(at, 90f, () =>
        {
            const float half = 0.92f;
            Beam(new Vector3(-half, 0.45f, 0f), new Vector3(half, 0.45f, 0f), 0.32f, 0.05f, Vector3.up, Tone(1.35f));
            Beam(new Vector3(-half, 0.8f, -0.2f), new Vector3(half, 0.8f, -0.2f), 0.18f, 0.035f, new Vector3(0f, 0.12f, 1f), Tone(1.25f));
            foreach (float x in new[] { -half, half })
            {
                Fine(Part.WoodPlanks).Box(new Vector3(x - 0.03f, 0f, -0.23f), new Vector3(x + 0.03f, 0.5f, 0.19f), Tone(1.1f), Next(0f, 9f));
                Beam(new Vector3(x, 0.45f, -0.2f), new Vector3(x, 0.93f, -0.23f), 0.1f, 0.06f, Vector3.right, Tone(1.1f));
                Fine(Part.Timber).Stone(new Vector3(x, 0.97f, -0.235f), new Vector3(0.045f, 0.06f, 0.05f), x, Tone(1.2f), 5, 0.05f); // a poppyhead
            }

            Solid(_colWood, new Vector3(-half, 0f, -0.23f), new Vector3(half, 0.48f, 0.18f));
            Solid(_colWood, new Vector3(-half, 0.48f, -0.25f), new Vector3(half, 0.92f, -0.17f));
        });

        /// <summary>The font: an eight-sided bowl of water on a foot, its lid leant beside it.</summary>
        private void Font(Vector3 at) => Piece(at, 0f, () =>
        {
            Fine(Part.Rock).Lathe(Vector3.zero, new[] { new Vector2(0.001f, 0f), new Vector2(0.52f, 0f), new Vector2(0.52f, 0.13f), new Vector2(0.4f, 0.15f), new Vector2(0.4f, 0.24f), new Vector2(0.21f, 0.3f), new Vector2(0.19f, 0.62f), new Vector2(0.4f, 0.72f), new Vector2(0.43f, 1.02f), new Vector2(0.34f, 1.03f), new Vector2(0.32f, 0.86f), new Vector2(0.001f, 0.84f) }, 8, Tone(1.25f));
            Fine(Part.Glass).Lathe(new Vector3(0f, 0.93f, 0f), new[] { new Vector2(0.33f, 0f), new Vector2(0.001f, 0.001f) }, 16, TownMesh.Paint(Color.white, 0f));
            Within(new Vector3(-0.62f, 0.31f, -0.32f), Quaternion.Euler(0f, 20f, 76f), () =>
            {
                Fine(Part.WoodPlanks).Lathe(Vector3.zero, new[] { new Vector2(0.001f, 0f), new Vector2(0.4f, 0f), new Vector2(0.4f, 0.05f), new Vector2(0.08f, 0.13f), new Vector2(0.001f, 0.2f) }, 8, Tone(1.2f));
            });
            Solid(_colStone, new Vector3(-0.42f, 0f, -0.42f), new Vector3(0.42f, 1.02f, 0.42f));
        });

        /// <summary>A wooden pulpit on a post in the corner, with three steps up to it.</summary>
        private void Pulpit(Vector3 at) => Piece(at, 22.5f, () =>
        {
            const float floor = 0.72f, rail = 1.78f, r = 0.52f;
            Beam(new Vector3(0f, 0f, 0f), new Vector3(0f, floor, 0f), 0.26f, 0.26f, Vector3.forward, Tone(1f));
            Fine(Part.WoodPlanks).Lathe(new Vector3(0f, floor - 0.12f, 0f), new[] { new Vector2(0.1f, -0.2f), new Vector2(r + 0.04f, 0f), new Vector2(r + 0.04f, 0.12f), new Vector2(0.001f, 0.12f) }, 8, Tone(1.05f));
            for (int i = 0; i < 8; i++)
            {
                if (i == 5)
                {
                    continue; // the way in
                }

                Within(Vector3.zero, Quaternion.Euler(0f, i * 45f, 0f), () =>
                {
                    float face = r * Mathf.Cos(Mathf.PI / 8f), half = r * Mathf.Sin(Mathf.PI / 8f);
                    Fine(Part.WoodPlanks).Box(new Vector3(-half, floor, face - 0.03f), new Vector3(half, rail, face), Tone(1.15f, 0.08f), i * 0.7f);
                    Fine(Part.Timber).Box(new Vector3(-half - 0.02f, rail, face - 0.07f), new Vector3(half + 0.02f, rail + 0.05f, face + 0.04f), Tone(1.3f));
                    foreach (float x in new[] { -half + 0.03f, half - 0.03f })
                    {
                        Beam(new Vector3(x, floor, face + 0.01f), new Vector3(x, rail, face + 0.01f), 0.05f, 0.03f, Vector3.forward, Tone(0.95f));
                    }

                    // A little blind arch in each panel.
                    for (int k = 0; k < 8; k++)
                    {
                        float a = Mathf.PI * k / 8f, b = Mathf.PI * (k + 1f) / 8f, w = half - 0.07f;
                        Beam(new Vector3(Mathf.Cos(a) * w, rail - 0.36f + Mathf.Sin(a) * 0.2f, face + 0.012f), new Vector3(Mathf.Cos(b) * w, rail - 0.36f + Mathf.Sin(b) * 0.2f, face + 0.012f), 0.03f, 0.025f, Vector3.forward, Tone(0.95f));
                    }
                });
            }

            // The Bible on its slope.
            Within(new Vector3(0f, rail + 0.07f, r * 0.72f), Quaternion.Euler(-24f, 0f, 0f), () => OpenBook(Vector3.zero, 0.44f));
            Within(Vector3.zero, Quaternion.Euler(0f, 225f, 0f), () =>
            {
                for (int i = 0; i < 3; i++)
                {
                    Fine(Part.WoodPlanks).Box(new Vector3(-0.24f, 0f, r + 0.02f + (2 - i) * 0.24f), new Vector3(0.24f, 0.2f * (i + 1), r + 0.26f + (2 - i) * 0.24f), Tone(1.05f, 0.1f), i * 1.3f);
                }
            });
            Solid(_colWood, new Vector3(-0.46f, 0f, -0.46f), new Vector3(0.46f, rail, 0.46f));
            Matrix4x4 before = _place;
            _place = before * Matrix4x4.Rotate(Quaternion.Euler(0f, 225f, 0f));
            Solid(_colWood, new Vector3(-0.24f, 0f, r), new Vector3(0.24f, 0.4f, r + 0.74f));
            _place = before;
        });

        private void OpenBook(Vector3 at, float wide)
        {
            Fine(Part.Goods).Box(at + new Vector3(-wide * 0.5f, 0f, -wide * 0.34f), at + new Vector3(wide * 0.5f, 0.012f, wide * 0.34f), Dye(new Color(0.42f, 0.16f, 0.1f)));
            foreach (float s in new[] { -1f, 1f })
            {
                Sheet(Fine(Part.Goods), 6, 1, (u, v) => at + new Vector3(s * u * wide * 0.48f, 0.014f + 0.035f * Mathf.Sin(Mathf.Sqrt(u) * Mathf.PI * 0.95f), (v - 0.5f) * wide * 0.63f), Dye(new Color(1.75f, 1.6f, 1.25f)), Vector3.up);
                for (int i = 0; i < 9; i++)
                {
                    float line = (0.5f - (i + 1.5f) / 12f) * wide * 0.63f, up = 0.053f;
                    Fine(Part.Goods).Quad(at + new Vector3(s * wide * 0.27f - wide * 0.15f, up, line), at + new Vector3(s * wide * 0.27f - wide * 0.15f, up, line + 0.006f), at + new Vector3(s * wide * 0.27f + wide * 0.15f, up, line + 0.006f), at + new Vector3(s * wide * 0.27f + wide * 0.15f, up, line), Dye(new Color(0.3f, 0.2f, 0.15f)));
                }
            }
        }

        /// <summary>An iron stand of small candles that people have lit, before an image on a bracket.</summary>
        private void Votive(Vector3 at) => Piece(at, -90f, () =>
        {
            foreach (float x in new[] { -0.36f, 0.36f })
            {
                Fine(Part.Iron).Log(new Vector3(x, 0f, 0.1f), new Vector3(x, 0.9f, 0.1f), 0.014f, 0.012f, 7, Dye(Color.white));
            }

            for (int row = 0; row < 3; row++)
            {
                float y = 0.72f + row * 0.1f, z = 0.26f - row * 0.12f;
                Fine(Part.Iron).Box(new Vector3(-0.42f, y - 0.012f, z - 0.045f), new Vector3(0.42f, y, z + 0.045f), Dye(Color.white));
                for (int i = 0; i < 6; i++)
                {
                    if (_detail.Next(5) > 0)
                    {
                        Candle(new Vector3(-0.35f + i * 0.14f + Next(-0.01f, 0.01f), y, z), Next(0.05f, 0.15f));
                    }
                }
            }

            Solid(_colWood, new Vector3(-0.42f, 0f, -0.02f), new Vector3(0.42f, 0.95f, 0.3f));
            Burn(new Vector3(0f, 1.15f, 0.35f), 0.08f, 5f, 2.4f, false);
            // The saint: a robed figure of painted wood in a niche of its own.
            Fine(Part.StoneWall).Box(new Vector3(-0.24f, 1.28f, -0.32f), new Vector3(0.24f, 1.4f, 0.02f), Tone(1.3f));
            Fine(Part.Goods).Lathe(new Vector3(0f, 1.4f, -0.14f), new[] { new Vector2(0.12f, 0f), new Vector2(0.115f, 0.1f), new Vector2(0.09f, 0.3f), new Vector2(0.105f, 0.42f), new Vector2(0.1f, 0.5f), new Vector2(0.04f, 0.56f), new Vector2(0.001f, 0.57f) }, 14, Dye(new Color(0.45f, 0.62f, 1.25f)));
            Fine(Part.Goods).Lathe(new Vector3(0f, 1.4f, -0.125f), new[] { new Vector2(0.095f, 0.01f), new Vector2(0.085f, 0.3f), new Vector2(0.09f, 0.45f), new Vector2(0.001f, 0.5f) }, 12, Dye(new Color(1.5f, 0.45f, 0.36f)));
            Fine(Part.Goods).Stone(new Vector3(0f, 2.02f, -0.13f), new Vector3(0.05f, 0.066f, 0.055f), 3f, Dye(new Color(1.5f, 1.1f, 0.85f)), 6, 0.05f);
            Fine(Part.Goods).Lathe(new Vector3(0f, 1.93f, -0.15f), new[] { new Vector2(0.085f, 0f), new Vector2(0.075f, 0.1f), new Vector2(0.04f, 0.17f), new Vector2(0.001f, 0.18f) }, 12, Dye(new Color(1.45f, 1.4f, 1.25f)));
            foreach (float s in new[] { -1f, 1f })
            {
                Fine(Part.Goods).Log(new Vector3(s * 0.1f, 1.83f, -0.13f), new Vector3(s * 0.015f, 1.75f, -0.02f), 0.032f, 0.022f, 8, Dye(new Color(0.45f, 0.62f, 1.25f)));
            }
        });

        /// <summary>The slab over a knight in the middle of the nave, level with the floor: a cross and a sword cut into it, worn by feet.</summary>
        private void Slab(Vector3 at)
        {
            Fine(Part.Rock).Box(at + new Vector3(-1f, -0.1f, -0.42f), at + new Vector3(1f, 0.006f, 0.42f), Tone(0.72f));
            void Cut(float x0, float x1, float z0, float z1) =>
                Fine(Part.Rock).Quad(at + new Vector3(x0, 0.0085f, z0), at + new Vector3(x0, 0.0085f, z1), at + new Vector3(x1, 0.0085f, z1), at + new Vector3(x1, 0.0085f, z0), Tone(0.42f, 0.03f));

            Cut(-0.82f, 0.82f, -0.018f, 0.018f);
            Cut(0.38f, 0.42f, -0.24f, 0.24f);
            Cut(-0.6f, 0.2f, 0.17f, 0.2f);
            Cut(0.08f, 0.1f, 0.1f, 0.27f);
            foreach (float s in new[] { -1f, 1f })
            {
                Cut(-0.92f, 0.92f, s * 0.35f - 0.008f, s * 0.35f + 0.008f);
                Cut(s * 0.92f - 0.008f, s * 0.92f + 0.008f, -0.35f, 0.35f);
            }
        }

        /// <summary>The beam across the chancel arch, with the cross on it and a candle to each side.</summary>
        private void Rood()
        {
            const float x = NaveX - NaveThick - 0.16f, y = 3.72f;
            Beam(new Vector3(x, y, -2.4f), new Vector3(x, y, 2.4f), 0.2f, 0.18f, Vector3.right, Tone(1.05f));
            foreach (float z in new[] { -2.2f, 2.2f })
            {
                Fine(Part.StoneWall).Box(new Vector3(x - 0.08f, y - 0.36f, z - 0.12f), new Vector3(x + 0.17f, y - 0.1f, z + 0.12f), Tone(1.2f));
            }

            Color32 gilt = Dye(new Color(1.8f, 1.2f, 0.45f)), wood = Tone(0.8f);
            Beam(new Vector3(x, y + 0.08f, 0f), new Vector3(x, y + 1.5f, 0f), 0.13f, 0.07f, Vector3.right, wood);
            Beam(new Vector3(x, y + 1.08f, -0.46f), new Vector3(x, y + 1.08f, 0.46f), 0.13f, 0.07f, Vector3.right, wood);
            foreach (Vector3 end in new[] { new Vector3(x, y + 1.52f, 0f), new Vector3(x, y + 1.08f, -0.48f), new Vector3(x, y + 1.08f, 0.48f) })
            {
                Fine(Part.Goods).Stone(end, new Vector3(0.05f, 0.085f, 0.085f), 0f, gilt, 5, 0f);
            }

            foreach (float z in new[] { -1.35f, -0.85f, 0.85f, 1.35f })
            {
                Fine(Part.Iron).Lathe(new Vector3(x, y + 0.1f, z), new[] { new Vector2(0.06f, 0f), new Vector2(0.02f, 0.02f), new Vector2(0.05f, 0.05f), new Vector2(0.001f, 0.05f) }, 9, Dye(Color.white));
                Candle(new Vector3(x, y + 0.14f, z), 0.2f);
            }

            Burn(new Vector3(x - 0.5f, y + 0.6f, 0f), 0.08f, 6f, 2f, false);
        }

        /// <summary>
        /// Red-ochre painting on the limewash of a wall at the origin that faces +Z: ashlar joints drawn with a brush up to
        /// <paramref name="top"/> above the floor, a band with a running scroll over them, and here and there a cross.
        /// </summary>
        /// <param name="taken">Where along the wall there is a window.</param>
        private void PaintedWall(float from, float to, float top, Func<float, bool> taken)
        {
            const float out1 = 0.004f, line = 0.009f, foot = RoomFloor, course = 0.3f;
            Color32 brush = Dye(Ochre, 0f), faint = Dye(Ochre * 1.35f, 0f);
            void Stroke(float x0, float x1, float y0, float y1, Color32 colour) =>
                Fine(Part.Plaster).Quad(new Vector3(x0, y0, out1), new Vector3(x1, y0, out1), new Vector3(x1, y1, out1), new Vector3(x0, y1, out1), colour);

            for (int i = 0; foot + course * i < top; i++)
            {
                float y = foot + course * (i + 1);
                Stroke(from, to, y - line, y + line, faint);
                for (float x = from + (i % 2 == 0 ? 0.35f : 0.7f); x < to; x += 0.7f)
                {
                    Stroke(x - line, x + line, y - course, y, faint);
                }
            }

            float band = foot + course * Mathf.Ceil((top - foot) / course);
            Stroke(from, to, band + 0.05f, band + 0.08f, brush);
            Stroke(from, to, band + 0.34f, band + 0.37f, brush);
            Vector3 last = default;
            for (float x = from; x <= to; x += 0.05f)
            {
                var p = new Vector3(x, band + 0.21f + 0.075f * Mathf.Sin(x * 7f), out1);
                if (x > from)
                {
                    Vector3 up = Vector3.Cross(Vector3.forward, (p - last).normalized) * 0.011f;
                    Fine(Part.Plaster).Quad(last - up, p - up, p + up, last + up, brush);
                }

                last = p;
            }

            for (float x = from + Mathf.PI / 14f; x < to - 0.1f; x += Mathf.PI / 7f)
            {
                // A leaf in each bend.
                float side = Mathf.Sin(x * 7f) > 0f ? -1f : 1f;
                Fine(Part.Plaster).Quad(new Vector3(x, band + 0.21f + side * 0.095f, out1), new Vector3(x + 0.05f, band + 0.21f + side * 0.045f, out1), new Vector3(x, band + 0.21f - side * 0.02f, out1), new Vector3(x - 0.05f, band + 0.21f + side * 0.045f, out1), side > 0f ? brush : faint);
                Fine(Part.Plaster).Quad(new Vector3(x - 0.05f, band + 0.21f + side * 0.045f, out1), new Vector3(x, band + 0.21f - side * 0.02f, out1), new Vector3(x + 0.05f, band + 0.21f + side * 0.045f, out1), new Vector3(x, band + 0.21f + side * 0.095f, out1), side > 0f ? brush : faint);
            }

            for (float x = from + 1.75f; x < to; x += 3.4f)
            {
                if (!taken(x))
                {
                    ConsecrationCross(new Vector3(x, 2.05f, out1), 0.2f, brush);
                }
            }
        }

        /// <summary>A cross in a ring, painted where the bishop blessed the wall.</summary>
        private void ConsecrationCross(Vector3 at, float r, Color32 brush)
        {
            for (int i = 0; i < 24; i++)
            {
                float a = i * Mathf.PI / 12f, b = (i + 1) * Mathf.PI / 12f;
                Vector3 On(float t, float reach) => at + new Vector3(Mathf.Cos(t), Mathf.Sin(t), 0f) * reach;
                Fine(Part.Plaster).Quad(On(a, r - 0.022f), On(a, r), On(b, r), On(b, r - 0.022f), brush);
            }

            for (int k = 0; k < 4; k++)
            {
                Vector3 way = Quaternion.Euler(0f, 0f, k * 90f) * Vector3.up, aside = Vector3.Cross(way, Vector3.forward);
                Fine(Part.Plaster).Quad(at - aside * 0.012f, at + way * (r - 0.03f) - aside * 0.055f, at + way * (r - 0.03f) + aside * 0.055f, at + aside * 0.012f, brush);
            }
        }

        /// <summary>A painted border round an arch in a wall at the origin that faces +Z: two lines with chevrons between them.</summary>
        private void PaintedArch(float half, float top)
        {
            Vector2[] arch = PointedArch(half, top);
            Color32 brush = Dye(Ochre, 0f), pale = Dye(new Color(1.2f, 0.85f, 0.45f), 0f);
            Vector3 Out(int i, float grow)
            {
                Vector2 way = arch[Mathf.Min(arch.Length - 1, i + 1)] - arch[Mathf.Max(0, i - 1)], p = arch[i];
                Vector2 n = i == 0 ? Vector2.left : i == arch.Length - 1 ? Vector2.right : new Vector2(-way.y, way.x).normalized;
                p += n * grow;
                return new Vector3(p.x, Mathf.Min(p.y, NaveWall - 0.1f), 0.004f);
            }

            for (int i = 0; i + 1 < arch.Length; i++)
            {
                foreach ((float from, float to, Color32 colour) in new[] { (0.06f, 0.09f, brush), (0.27f, 0.3f, brush) })
                {
                    Face(Fine(Part.Plaster), Out(i, from), Out(i + 1, from), Out(i + 1, to), Out(i, to), Vector3.forward, colour);
                }

                int teeth = Mathf.Max(1, Mathf.RoundToInt(Vector3.Distance(Out(i, 0.1f), Out(i + 1, 0.1f)) / 0.16f));
                for (int k = 0; k < teeth; k++)
                {
                    float a = k / (float)teeth, b = (k + 1f) / teeth, m = (a + b) * 0.5f;
                    Vector3 p = Vector3.Lerp(Out(i, 0.1f), Out(i + 1, 0.1f), a), q = Vector3.Lerp(Out(i, 0.1f), Out(i + 1, 0.1f), b), tip = Vector3.Lerp(Out(i, 0.26f), Out(i + 1, 0.26f), m);
                    Face(Fine(Part.Plaster), p, q, tip, tip, Vector3.forward, k % 2 == 0 ? brush : pale);
                }
            }
        }

        private void InTheChancel()
        {
            const float y = ChancelFloor, inner = East - ChancelThick, z = ChancelZ - ChancelThick;
            Altar(new Vector3(inner - 0.42f, y, 0f));
            Rug(new Vector3(inner - 1.55f, y, 0f), 0f, 1.1f, 1.7f, Part.ClothRed, Part.ClothOchre);
            Chair(new Vector3(inner - 1.3f, y, -z + 0.42f), 0f, true);
            Chest(new Vector3(NaveX + 0.75f, y, z - 0.3f), 180f, 0.95f);
            Bench(new Vector3(NaveX + 0.95f, y, -z + 0.2f), 0f, 1.4f);
            foreach (float s in new[] { -1f, 1f })
            {
                CandleStand(new Vector3(inner - 0.5f, y, s * 1.35f));
                OnWall(new Vector3(0f, 0f, s * z), s > 0f ? 180f : 0f, () => PaintedWall(s > 0f ? -inner : NaveX, s > 0f ? -NaveX : inner, 0.8f, _ => true));
            }

            Somebody(7, new Vector3(inner - 1.5f, y, 0f), 90f, Chore.Pray);

            // A lamp that is never let go out.
            Vector3 lamp = new Vector3(inner - 1.5f, 2.55f, 0f);
            Fine(Part.Iron).Log(lamp + Vector3.up * 0.3f, new Vector3(lamp.x, ChancelWall + ChancelRise - 0.1f, 0f), 0.006f, 0.006f, 5, Dye(Color.white));
            Fine(Part.Goods).Lathe(lamp, new[] { new Vector2(0.001f, -0.1f), new Vector2(0.07f, -0.06f), new Vector2(0.095f, 0.02f), new Vector2(0.09f, 0.07f), new Vector2(0.08f, 0.02f), new Vector2(0.001f, -0.02f) }, 12, Dye(new Color(1.7f, 1.15f, 0.4f)));
            for (int i = 0; i < 3; i++)
            {
                float a = i * Mathf.PI * 2f / 3f;
                Fine(Part.Iron).Log(lamp + new Vector3(Mathf.Cos(a) * 0.09f, 0.06f, Mathf.Sin(a) * 0.09f), lamp + Vector3.up * 0.32f, 0.004f, 0.004f, 5, Dye(Color.white));
            }

            Candle(lamp + Vector3.down * 0.01f, 0.05f);
            Burn(new Vector3(inner - 1f, y + 1.75f, 0f), 0.08f, 7f, 3f, false);
        }

        /// <summary>A stone table under a white cloth and a red frontal, with the cross, candles, the book and the cup. Its front is to -X.</summary>
        private void Altar(Vector3 at) => Piece(at, -90f, () =>
        {
            const float half = 0.95f, deep = 0.36f, top = 1f;
            Fine(Part.Rock).Box(new Vector3(-half - 0.28f, 0f, -deep - 0.05f), new Vector3(half + 0.28f, 0.14f, deep + 0.4f), Tone(1.2f));
            Fine(Part.StoneWall).Box(new Vector3(-half + 0.08f, 0.14f, -deep + 0.04f), new Vector3(half - 0.08f, top - 0.1f, deep - 0.05f), Tone(1.3f));
            Fine(Part.Rock).Box(new Vector3(-half, top - 0.1f, -deep), new Vector3(half, top, deep), Tone(1.35f));
            // The frontal, pleated, with gold orphreys.
            Sheet(Fine(Part.ClothRed), 48, 4, (u, v) => new Vector3(Mathf.Lerp(-half + 0.1f, half - 0.1f, u), Mathf.Lerp(top - 0.12f, 0.17f, v), deep - 0.035f + 0.014f * Mathf.Sin(u * 62f) * v), Dye(Color.white * 1.9f), Vector3.forward);
            foreach (float x in new[] { -0.62f, 0f, 0.62f })
            {
                Fine(Part.ClothOchre).Box(new Vector3(x - 0.045f, 0.18f, deep - 0.03f), new Vector3(x + 0.045f, top - 0.12f, deep - 0.012f), Dye(Color.white * 2f));
            }

            Sheet(Fine(Part.ClothCream), 26, 16, (u, v) =>
            {
                float s = v * 1.1f, x = Mathf.Lerp(-half - 0.17f, half + 0.17f, u), over = Mathf.Max(0f, Mathf.Abs(x) - half - 0.012f);
                float y = over > 0f ? top + 0.012f - over * 2.4f : top + 0.012f, z = -deep + 0.03f + s;
                if (z > deep + 0.012f)
                {
                    (y, z) = (y - (z - deep - 0.012f), deep + 0.012f + 0.006f * Mathf.Sin(u * 50f));
                }

                return new Vector3(Mathf.Clamp(x, -half - 0.014f, half + 0.014f), y, z);
            }, Dye(new Color(1.75f, 1.75f, 1.7f)), new Vector3(0f, 1f, 0.5f));
            Color32 gilt = Dye(new Color(1.9f, 1.3f, 0.45f));
            Fine(Part.Goods).Lathe(new Vector3(0f, top + 0.015f, -0.18f), new[] { new Vector2(0.001f, 0f), new Vector2(0.1f, 0f), new Vector2(0.08f, 0.03f), new Vector2(0.02f, 0.06f), new Vector2(0.02f, 0.14f) }, 10, gilt);
            Fine(Part.Goods).Box(new Vector3(-0.022f, top + 0.12f, -0.2f), new Vector3(0.022f, top + 0.66f, -0.165f), gilt);
            Fine(Part.Goods).Box(new Vector3(-0.16f, top + 0.44f, -0.2f), new Vector3(0.16f, top + 0.485f, -0.165f), gilt);
            Fine(Part.Goods).Lathe(new Vector3(0.02f, top + 0.015f, 0.12f), new[] { new Vector2(0.001f, 0f), new Vector2(0.065f, 0f), new Vector2(0.05f, 0.015f), new Vector2(0.014f, 0.03f), new Vector2(0.024f, 0.065f), new Vector2(0.014f, 0.09f), new Vector2(0.052f, 0.12f), new Vector2(0.06f, 0.19f), new Vector2(0.052f, 0.19f), new Vector2(0.04f, 0.13f), new Vector2(0.001f, 0.12f) }, 14, gilt);
            Within(new Vector3(-0.42f, top + 0.05f, 0.05f), Quaternion.Euler(0f, 14f, 0f), () => OpenBook(Vector3.zero, 0.4f));
            foreach (float x in new[] { -0.72f, 0.72f })
            {
                Fine(Part.Goods).Lathe(new Vector3(x, top + 0.015f, -0.16f), new[] { new Vector2(0.001f, 0f), new Vector2(0.075f, 0f), new Vector2(0.055f, 0.025f), new Vector2(0.015f, 0.04f), new Vector2(0.026f, 0.13f), new Vector2(0.014f, 0.2f), new Vector2(0.05f, 0.23f), new Vector2(0.001f, 0.235f) }, 12, gilt);
                Candle(new Vector3(x, top + 0.24f, -0.16f), 0.26f);
            }

            Solid(_colStone, new Vector3(-half - 0.28f, 0f, -deep - 0.05f), new Vector3(half + 0.28f, 0.14f, deep + 0.4f));
            Solid(_colStone, new Vector3(-half, 0f, -deep - 0.05f), new Vector3(half, top, deep));
        });

        /// <summary>A tall iron candlestick on three feet.</summary>
        private void CandleStand(Vector3 at)
        {
            for (int i = 0; i < 3; i++)
            {
                float a = i * Mathf.PI * 2f / 3f;
                Fine(Part.Iron).Log(at + new Vector3(Mathf.Cos(a) * 0.17f, 0f, Mathf.Sin(a) * 0.17f), at + Vector3.up * 0.2f, 0.012f, 0.012f, 6, Dye(Color.white));
            }

            Fine(Part.Iron).Log(at + Vector3.up * 0.18f, at + Vector3.up * 1.3f, 0.016f, 0.014f, 8, Dye(Color.white));
            Fine(Part.Iron).Lathe(at + Vector3.up * 1.28f, new[] { new Vector2(0.015f, 0f), new Vector2(0.075f, 0.02f), new Vector2(0.08f, 0.035f), new Vector2(0.001f, 0.03f) }, 12, Dye(Color.white));
            Candle(at + Vector3.up * 1.31f, 0.34f);
            Solid(_colWood, at + new Vector3(-0.08f, 0f, -0.08f), at + new Vector3(0.08f, 1.32f, 0.08f));
        }
    }
}
