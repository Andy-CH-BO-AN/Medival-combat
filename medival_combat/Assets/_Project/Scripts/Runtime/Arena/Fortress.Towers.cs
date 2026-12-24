using System;
using System.Collections.Generic;
using UnityEngine;
using L = MedievalCombat.Arena.FortressLayout;

namespace MedievalCombat.Arena
{
    /// <summary>The inside of the towers: a door from the wall-walk, a winding stair round a pier, and a floor on top with a way out.</summary>
    public sealed partial class Fortress
    {
        /// <summary>Where the towers are solid up to: a finger above the wall-walk, which leads to their doors.</summary>
        private const float TowerFloor = L.WallTop + 0.03f;
        private const float DoorHalf = 0.5f, DoorHeight = 2.05f;
        /// <summary>
        /// From the steps to the floor above where the hatch begins: at least a man's height and what one who
        /// climbs needs before him; more where there is floor to spare, for who brushes along the pier on his way down.
        /// </summary>
        private const float LeastHeadroom = 2.5f, Headroom = 2.9f;

        /// <summary>
        /// How far the pier rises above the upper floor. If it ended there, who brushes along it would try
        /// to step onto its edge, and hang there.
        /// </summary>
        private const float NewelTop = 1f;

        private readonly List<Vector3[]> _towerStairs = new List<Vector3[]>();
        private readonly List<(Matrix4x4 into, Outline inside, float top)> _towerRooms = new List<(Matrix4x4, Outline, float)>();

        /// <summary>The way up each tower: from the wall-walk before its door, along its stairs, onto its top.</summary>
        public IReadOnlyList<Vector3[]> TowerStairs => _towerStairs;

        /// <summary>The ground plan of a tower: a rectangle, or an octagon. Angles are degrees from +Z towards +X.</summary>
        private readonly struct Outline
        {
            private readonly float _x, _z;
            private readonly bool _eight;

            private Outline(float x, float z, bool eight) => (_x, _z, _eight) = (x, z, eight);

            public static Outline Rectangle(float halfX, float halfZ) => new Outline(halfX, halfZ, false);
            public static Outline Octagon(float inradius) => new Outline(inradius, inradius, true);

            public float Narrowest => Mathf.Min(_x, _z);
            public Outline Grown(float by) => new Outline(_x + by, _z + by, _eight);

            public float Edge(float degrees)
            {
                if (_eight)
                {
                    return _x / Mathf.Cos((Mathf.Repeat(degrees + 22.5f, 45f) - 22.5f) * Mathf.Deg2Rad);
                }

                float sin = Mathf.Abs(Mathf.Sin(degrees * Mathf.Deg2Rad)), cos = Mathf.Abs(Mathf.Cos(degrees * Mathf.Deg2Rad));
                return Mathf.Min(_x / Mathf.Max(sin, 1e-4f), _z / Mathf.Max(cos, 1e-4f));
            }

            /// <summary>From one angle to another in steps of at most <paramref name="step"/>, with a stop at every corner.</summary>
            public List<float> Stops(float from, float to, float step)
            {
                var stops = new List<float>();
                int count = Mathf.Max(1, Mathf.CeilToInt((to - from) / step));
                for (int i = 0; i <= count; i++)
                {
                    stops.Add(Mathf.Lerp(from, to, i / (float)count));
                }

                float slant = Mathf.Atan2(_x, _z) * Mathf.Rad2Deg;
                float[] corners = _eight ? new[] { 22.5f, 67.5f, 112.5f, 157.5f, 202.5f, 247.5f, 292.5f, 337.5f } : new[] { slant, 180f - slant, 180f + slant, 360f - slant };
                foreach (float corner in corners)
                {
                    for (float at = corner + 360f * Mathf.Floor((from - corner) / 360f); at < to; at += 360f)
                    {
                        if (at > from + 0.2f && at < to - 0.2f && !stops.Exists(s => Mathf.Abs(s - at) < 0.2f))
                        {
                            stops.Add(at);
                        }
                    }
                }

                stops.Sort();
                return stops;
            }
        }

        private static Vector3 Around(float degrees, float radius, float y) =>
            new Vector3(Mathf.Sin(degrees * Mathf.Deg2Rad) * radius, y, Mathf.Cos(degrees * Mathf.Deg2Rad) * radius);

        /// <summary>
        /// Everything within the walls of a tower in the present space, whose door is in the middle of
        /// its -Z side: floor, pier, winding stair, and the floor on top with the hatch the stair comes
        /// out of and a rail round it.
        /// </summary>
        /// <param name="inside">Its walls' inner faces.</param>
        /// <param name="over">How far the upper floor reaches.</param>
        private void TowerInside(Outline inside, float pier, float upper, Outline over, bool boarded, float wall)
        {
            float rise = upper - TowerFloor, middle = (pier + inside.Narrowest) * 0.5f;
            // The nearer the pier, the steeper: who brushes along it still has 35 degrees. From 38 on he
            // gets stuck there, though the open slope may be up to 45.
            float climb = Mathf.Min(0.6f * middle, 0.7f * (pier + 0.33f));
            float turn = rise / climb * Mathf.Rad2Deg;
            const float start = 212f;
            float end = start + turn, headroom = Mathf.Clamp(3.8f * climb, LeastHeadroom, Headroom), hatch = end - headroom / climb * Mathf.Rad2Deg;

            Indoors(0.72f, () =>
            {
                Storey(inside.Grown(wall * 0.5f), TowerFloor, 0.05f, false, 0f, 0f, 0f, default, false);
                Fine(Part.StoneWall).Log(new Vector3(0f, TowerFloor - 0.05f, 0f), new Vector3(0f, upper + NewelTop, 0f), pier, pier, 24, Tone(1f, 0.03f));
                _colStone.Cylinder(_place.MultiplyPoint3x4(new Vector3(0f, TowerFloor - 0.05f, 0f)), Vector3.up, pier, pier, rise + 0.05f + NewelTop, 40);
                WindingStair(inside, pier, start, turn, rise, wall);
            });

            Fine(Part.StoneWall).Log(new Vector3(0f, upper + NewelTop - 0.02f, 0f), new Vector3(0f, upper + NewelTop + 0.1f, 0f), pier + 0.05f, pier + 0.03f, 24, Tone(1.12f, 0.03f));
            Color32 cap = Tone(1.05f, 0.03f);
            for (float a = 0f; a < 360f; a += 15f)
            {
                Level(Fine(Part.StoneWall), a, a + 15f, 0f, 0f, pier + 0.03f, pier + 0.03f, upper + NewelTop + 0.104f, true, cap);
            }

            Storey(over, upper, boarded ? 0.06f : 0.16f, boarded, pier, hatch, end, inside, true);

            // The rail leaves only the head of the stairs open; towards the middle the pier itself keeps people from falling in.
            Outline rail = inside.Grown(0.06f);
            var posts = new List<Vector3>();
            posts.Add(Around(hatch, pier + 0.02f, upper));
            foreach (float a in rail.Stops(hatch, end, 60f))
            {
                posts.Add(Around(a, rail.Edge(a), upper));
            }

            for (int i = 1; i < posts.Count; i++)
            {
                if (Vector3.Distance(posts[i - 1], posts[i]) > 0.12f)
                {
                    Railing(posts[i - 1], posts[i]);
                }
            }

            Within(new Vector3(0f, TowerFloor + 2f, 0f), Quaternion.Euler(0f, 180f, 0f), () => Torch(new Vector3(0f, 0f, pier - 0.01f), 7f, 1.9f));

            var way = new List<Vector3> { new Vector3(0f, L.WallTop, -inside.Edge(180f) - wall - 0.75f), Around(180f, middle, TowerFloor) };
            for (float a = start; a < end; a += 20f)
            {
                way.Add(Around(a, middle, TowerFloor + rise * (a - start) / turn));
            }

            way.Add(Around(end, middle, upper));
            way.Add(Around(end + 32f, middle, upper));
            _towerStairs.Add(way.ConvertAll(p => _place.MultiplyPoint3x4(p)).ToArray());
            _towerRooms.Add((_place.inverse, inside, upper));
        }

        /// <summary>Stone steps that wind up round a pier from <see cref="TowerFloor"/>, clockwise seen from above.</summary>
        private void WindingStair(Outline inside, float pier, float start, float turn, float rise, float wall)
        {
            int steps = Mathf.CeilToInt(rise / 0.2f);
            float up = rise / steps, each = turn / steps;
            Outline into = inside.Grown(wall * 0.5f); // their ends are held by the wall
            for (int i = 0; i < steps; i++)
            {
                float a0 = start + each * i, a1 = a0 + each, top = TowerFloor + up * (i + 1), low = top - up - 0.12f;
                float r0 = into.Edge(a0), r1 = into.Edge(a1), r = pier * 0.9f;
                TownMesh stone = Fine(Part.StoneWall);
                Color32 tone = Tone(1f, 0.05f);
                Level(Fine(Part.Rock), a0, a1, r, r, r0, r1, top, true, Tone(1.12f, 0.08f));
                Level(stone, a0, a1, r, r, r0, r1, low, false, tone);
                Vector3 front = Around(a0 - 90f, 1f, 0f), back = Around(a1 + 90f, 1f, 0f);
                Face(stone, Around(a0, r, low), Around(a0, r0, low), Around(a0, r0, top), Around(a0, r, top), front, tone, new Vector2(i * 0.37f, 0f));
                Face(stone, Around(a1, r, low), Around(a1, r1, low), Around(a1, r1, top), Around(a1, r, top), back, tone, new Vector2(i * 0.37f, 0f));
            }

            // People walk on a slope over the edges of the steps.
            // Next to the pier it would be too steep, and hold up who brushes along it: left out, as nobody is thin enough to fall in.
            Outline reach = inside.Grown(0.1f);
            float Ring(int ring, float a) => ring switch { 0 => pier * 0.9f, 1 => pier + 0.27f, 2 => pier + 0.55f, _ => reach.Edge(a) };
            const int fine = 4; // pieces to a step, or its slant would show in the walk
            float Height(int i) => TowerFloor + up * Mathf.Clamp(i / (float)fine + 1f, 0f, steps);
            for (int i = -fine; i < steps * fine; i++)
            {
                float a0 = start + each * i / fine, a1 = a0 + each / fine, y0 = Height(i), y1 = Height(i + 1);
                foreach ((float down, Vector3 facing) in new[] { (0f, Vector3.up), (0.3f, Vector3.down) })
                {
                    for (int ring = down > 0f ? 0 : 1; ring < 3; ring++)
                    {
                        _colStone.Quad(P(a0, Ring(ring, a0), y0 - down), P(a0, Ring(ring + 1, a0), y0 - down), P(a1, Ring(ring + 1, a1), y1 - down), P(a1, Ring(ring, a1), y1 - down), facing);
                    }
                }
            }

            Vector3 P(float a, float r, float y) => _place.MultiplyPoint3x4(Around(a, r, y));
        }

        /// <summary>
        /// A floor over an outline, of flagstones or of boards that run outwards; with a hatch between two
        /// angles, from the pier to the walls of the stair below.
        /// </summary>
        private void Storey(Outline over, float y, float thick, bool boarded, float pier, float hatchFrom, float hatchTo, Outline hatch, bool solid)
        {
            TownMesh mesh = Fine(boarded ? Part.WoodPlanks : Part.StoneWall);
            MeshBuilder stops = boarded ? _colWood : _colStone;
            Color32 slab = Tone(1.02f, 0.03f), under = Tone(0.72f, 0.03f);
            float step = boarded ? 6f : 15f;
            Sector(hatchTo, hatchFrom + 360f, 0f, false);
            if (hatchTo > hatchFrom)
            {
                Sector(hatchFrom, hatchTo, 0f, true);
                Sector(hatchFrom, hatchTo, 1f, false);
                foreach ((float a, float way) in new[] { (hatchFrom, 90f), (hatchTo, -90f) })
                {
                    Face(mesh, Around(a, pier, y - thick), Around(a, hatch.Edge(a), y - thick), Around(a, hatch.Edge(a), y), Around(a, pier, y), Around(a + way, 1f, 0f), slab);
                }
            }

            // Over the pier only, or from the hatch (1) or the middle (0) outwards.
            void Sector(float from, float to, float inner, bool capOnly)
            {
                List<float> stopsAt = over.Stops(from, to, step);
                for (int i = 1; i < stopsAt.Count; i++)
                {
                    float a0 = stopsAt[i - 1], a1 = stopsAt[i];
                    float i0 = inner * hatch.Edge(a0), i1 = inner * hatch.Edge(a1), o0 = capOnly ? pier : over.Edge(a0), o1 = capOnly ? pier : over.Edge(a1);
                    if (boarded)
                    {
                        Color32 board = Tone(0.95f, 0.13f);
                        // The grain runs outwards.
                        Board(a0, a1, i0, i1, o0, o1, y, Vector3.up, board);
                        Board(a0, a1, i0, i1, o0, o1, y - thick, Vector3.down, board);
                    }
                    else
                    {
                        Level(mesh, a0, a1, i0, i1, o0, o1, y, true, slab);
                        Level(mesh, a0, a1, i0, i1, o0, o1, y - thick, false, under);
                    }

                    Face(mesh, Around(a0, o0, y - thick), Around(a1, o1, y - thick), Around(a1, o1, y), Around(a0, o0, y), Around((a0 + a1) * 0.5f, 1f, 0f), slab);
                    if (inner > 0f)
                    {
                        Face(mesh, Around(a0, i0, y - thick), Around(a1, i1, y - thick), Around(a1, i1, y), Around(a0, i0, y), Around((a0 + a1) * 0.5f, -1f, 0f), slab);
                    }

                    if (solid && !capOnly) // an edge that juts out of the pier by a hair would catch who brushes past
                    {
                        foreach ((float level, Vector3 facing) in new[] { (y, Vector3.up), (y - Mathf.Max(thick, 0.12f), Vector3.down) })
                        {
                            stops.Quad(_place.MultiplyPoint3x4(Around(a0, i0, level)), _place.MultiplyPoint3x4(Around(a0, o0, level)),
                                _place.MultiplyPoint3x4(Around(a1, o1, level)), _place.MultiplyPoint3x4(Around(a1, i1, level)), facing);
                        }
                    }
                }
            }

            void Board(float a0, float a1, float i0, float i1, float o0, float o1, float level, Vector3 facing, Color32 color) =>
                Face(mesh, Around(a0, o0, level), Around(a1, o1, level), Around(a1, i1, level), Around(a0, i0, level), facing, color, new Vector2(a0 * 0.37f, 0f));
        }

        /// <summary>A flat piece between two angles, its texture laid out as if on a map.</summary>
        private static void Level(TownMesh mesh, float a0, float a1, float i0, float i1, float o0, float o1, float y, bool up, Color32 color)
        {
            Vector3[] corners = { Around(a0, i0, y), Around(a0, o0, y), Around(a1, o1, y), Around(a1, i1, y) };
            int first = -1;
            foreach (Vector3 p in corners)
            {
                int at = mesh.Vertex(p, up ? Vector3.up : Vector3.down, new Vector2(p.x, p.z), color);
                first = first < 0 ? at : first;
            }

            // Outwards, then on clockwise: that is clockwise seen from above.
            (int second, int third) = up ? (1, 2) : (2, 1);
            mesh.Triangle(first, first + second, first + third);
            (second, third) = up ? (2, 3) : (3, 2);
            mesh.Triangle(first, first + second, first + third);
        }

        /// <summary>One wall of a tower above the wall-walk, its outer face at <paramref name="out0"/> towards +Z: with the door, an arrow loop, or neither.</summary>
        private void TowerWall(float half, float out0, float thick, float top, bool door, float loop = 0f)
        {
            var openings = new List<Opening>();
            if (door)
            {
                openings.Add(new Opening(0f, TowerFloor, DoorHalf, DoorHeight, true));
            }
            else if (loop > 0f)
            {
                openings.Add(new Opening(0f, loop - 0.6f, 0.1f, 1.2f));
            }

            Wall(Part.StoneWall, Part.StoneWall, new Vector3(-half, 0f, out0 - thick * 0.5f), new Vector3(half, 0f, out0 - thick * 0.5f), L.WallTop, top, thick, 1f, 0.72f, _colStone, openings.ToArray());
            if (door)
            {
                Within(new Vector3(0f, 0f, out0), Quaternion.identity, () => Surround(openings[0], L.WallTop));
            }
            else if (loop > 0f)
            {
                Slit(new Vector3(0f, loop, out0), 1.15f, true);
            }
        }

        /// <summary>The four walls of a tower that is not eight-sided, its door towards -Z.</summary>
        private void TowerWalls(float halfX, float halfZ, float thick, float top, Func<int, float> loops)
        {
            for (int k = 0; k < 4; k++)
            {
                int side = k;
                // The walls along X have the corners.
                Within(Vector3.zero, Quaternion.Euler(0f, k * 90f, 0f), () =>
                    TowerWall(side % 2 == 0 ? halfX : halfZ - thick, side % 2 == 0 ? halfZ : halfX, thick, top, side == 2, loops(side)));
            }
        }

        /// <summary>How far from a corner the breastwork of the wall begins: where it comes out of the tower there.</summary>
        private static float ClearOfTower(int corner)
        {
            L.Tower tower = L.Corners[corner].Tower;
            if (tower == L.Tower.None)
            {
                return 0.02f;
            }

            int n = L.Corners.Length;
            Vector2 at = L.Corners[corner].At, before = at - L.Corners[(corner + n - 1) % n].At, after = L.Corners[(corner + 1) % n].At - at;
            float half = Vector2.Angle(before, after) * 0.5f * Mathf.Deg2Rad;
            if (tower == L.Tower.Square)
            {
                return (SquareHalf - 0.25f) / Mathf.Cos(half);
            }

            const float r = RoundBody - 0.2f;
            float outwards = RoundOut * Mathf.Cos(half);
            return Mathf.Sqrt(r * r - outwards * outwards) - RoundOut * Mathf.Sin(half);
        }

        private bool InATower(Vector3 p)
        {
            foreach ((Matrix4x4 into, Outline inside, float top) in _towerRooms)
            {
                Vector3 q = into.MultiplyPoint3x4(p);
                if (q.y > TowerFloor - 0.1f && q.y < top && new Vector2(q.x, q.z).magnitude < inside.Edge(Mathf.Atan2(q.x, q.z) * Mathf.Rad2Deg))
                {
                    return true;
                }
            }

            return false;
        }
    }
}
