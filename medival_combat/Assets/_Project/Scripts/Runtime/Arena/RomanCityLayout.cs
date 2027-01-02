using System;
using System.Collections.Generic;
using UnityEngine;
using L = MedievalCombat.Arena.ColosseumLayout;

namespace MedievalCombat.Arena
{
    /// <summary>
    /// The plan of the Roman city round the colosseum. It is drawn in the arena's own coordinates, an angle
    /// and the metres outward from the wall round the sand (<see cref="ColosseumLayout.Point"/>), so streets run
    /// straight away from the arena and rings run round it:
    ///
    ///   38 to 64     the plaza round the arena, with the market
    ///   64 to 104    the inner blocks, up to four storeys
    ///   104 to 110   the ring street
    ///   110 to 146   the outer blocks
    ///   146 to 153   the lane behind the wall
    ///   155          the city wall, with a gate where a main street meets it
    ///
    /// North, behind the Imperial box, a wedge is left open for the forum. Beyond the wall lies the country:
    /// a river in the west and north with a bridge, an aqueduct from the northern hills, fields and farms.
    /// How far one can walk outside the gates is up to the arena: a few steps, along the roads, or all over it.
    /// </summary>
    public static class RomanCityLayout
    {
        public const float PlazaD = 64f, InnerD = 104f, RingStreetD = 110f, OuterD = 146f, WallD = 155f;
        /// <summary>Half the thickness of the city wall.</summary>
        public const float WallHalf = 1.5f;
        public const float WallHeight = 8.6f;
        /// <summary>Where the way out into the country is barred.</summary>
        public const float WalkD = 172f;
        /// <summary>The level ground the city stands on ends here.</summary>
        public const float PlateauD = 176f;
        /// <summary>How far the land is drawn from the middle of the arena.</summary>
        public const float LandRadius = 920f;
        /// <summary>Where the country ends for whoever may walk all over it: up in the hills, in the woods.</summary>
        public const float OpenD = 850f;
        /// <summary>All of the ground then, the city included.</summary>
        public static Bounds Country => new Bounds(new Vector3(0f, 65f, 0f), new Vector3(2f * (L.ArenaA + OpenD + 3f), 160f, 2f * (L.ArenaB + OpenD + 3f)));
        /// <summary>The forum lies between these two angles.</summary>
        public const float ForumFrom = 52f, ForumTo = 128f;

        public readonly struct Street
        {
            public readonly float Degrees, Width;
            /// <summary>Columns along both sides.</summary>
            public readonly bool Colonnade;

            public Street(float degrees, float width, bool colonnade = false) => (Degrees, Width, Colonnade) = (degrees, width, colonnade);

            public float Theta => Degrees * Mathf.Deg2Rad;
        }

        /// <summary>On both sides of the middle of the first street there is a way of its own for riders through the triumphal arch and the gate: so far from the middle, and so broad (m).</summary>
        public const float SideWay = 7f, SideWayWide = 3.4f;

        /// <summary>
        /// The streets that lead to a gate. The two that meet the arena's exit tunnels go on in the line of the
        /// tunnel, so whoever comes out looks down a street.
        /// </summary>
        public static readonly Street[] MainStreets =
        {
            new Street(22.5f, 22f, colonnade: true),
            new Street(157.5f, 11f),
            new Street(222f, 9f),
            new Street(270f, 13f),
            new Street(318f, 9f),
        };

        public enum BlockKind
        {
            /// <summary>Tall tenements round a court, with shops below.</summary>
            Insula,
            /// <summary>Lower: town houses with a garden court.</summary>
            Domus,
            /// <summary>Small houses and gardens under the city wall.</summary>
            Cottages,
            /// <summary>The gladiators' school: a yard one can walk into.</summary>
            Ludus,
            /// <summary>The public baths, with the dome.</summary>
            Baths,
        }

        /// <summary>A piece of ground between streets. Corners run round it: the side towards the arena first.</summary>
        public sealed class Block
        {
            public int Index;
            public BlockKind Kind;
            public bool Inner;
            public float Theta0, Theta1, D0, D1;
            public Vector3[] Corners;
            /// <summary>Lies on a main street with its side 1 (the greater angle) or 3.</summary>
            public bool MainAt1, MainAt3;

            public Vector3 Middle => (Corners[0] + Corners[1] + Corners[2] + Corners[3]) * 0.25f;
        }

        private static List<Block> _blocks;
        public static IReadOnlyList<Block> Blocks => _blocks ??= Divide();

        private static List<Block> Divide()
        {
            var blocks = new List<Block>();
            // The streets in order round the town, with the forum as a gap between 52 and 128.
            var cuts = new List<(float degrees, float width)> { (ForumTo, 7f) };
            foreach (Street s in new[] { MainStreets[1], MainStreets[2], MainStreets[3], MainStreets[4] })
            {
                cuts.Add((s.Degrees, s.Width));
            }

            cuts.Add((MainStreets[0].Degrees + 360f, MainStreets[0].Width));
            cuts.Add((ForumFrom + 360f, 7f));
            for (int c = 0; c < cuts.Count - 1; c++)
            {
                foreach (bool inner in new[] { true, false })
                {
                    float d0 = inner ? PlazaD : RingStreetD, d1 = inner ? InnerD : OuterD, middle = (d0 + d1) * 0.5f;
                    float from = cuts[c].degrees * Mathf.Deg2Rad, to = cuts[c + 1].degrees * Mathf.Deg2Rad;
                    float arc = Arc(from, to, middle);
                    int count = Mathf.Max(1, Mathf.RoundToInt(arc / (inner ? 45f : 41f)));
                    // Equal lengths, not equal angles.
                    var at = new float[count + 1];
                    at[0] = from;
                    at[count] = to;
                    for (int i = 1; i < count; i++)
                    {
                        at[i] = Step(at[i - 1], arc / count, middle);
                    }

                    for (int i = 0; i < count; i++)
                    {
                        float lane = inner ? 5.5f : 4.6f;
                        float w0 = i == 0 ? cuts[c].width : lane, w1 = i == count - 1 ? cuts[c + 1].width : lane;
                        var block = new Block
                        {
                            Index = blocks.Count, Inner = inner, Theta0 = at[i], Theta1 = at[i + 1], D0 = d0, D1 = d1,
                            MainAt3 = i == 0, MainAt1 = i == count - 1,
                            Corners = new[]
                            {
                                L.Point(Step(at[i], w0 * 0.5f, d0), d0), L.Point(Step(at[i + 1], -w1 * 0.5f, d0), d0),
                                L.Point(Step(at[i + 1], -w1 * 0.5f, d1), d1), L.Point(Step(at[i], w0 * 0.5f, d1), d1),
                            },
                        };
                        block.Kind = Use(block, c, i, count);
                        blocks.Add(block);
                    }
                }
            }

            return blocks;
        }

        /// <summary>The town house one can go into, and the tenement with the tavern; both open on the plaza.</summary>
        public static int VillaBlock => Pick(270f, 0);
        public static int TavernBlock => Pick(318f, 1);
        /// <summary>The angle at which the tavern's door is (degrees).</summary>
        public static float TavernDoor => (Blocks[TavernBlock].Theta0 + Blocks[TavernBlock].Theta1) * 0.5f * Mathf.Rad2Deg;

        /// <summary>The inner block so many places on from a main street (its angle).</summary>
        private static int Pick(float from, int place)
        {
            int at = 0;
            foreach (Block block in Blocks)
            {
                if (block.Inner && Mathf.Repeat(block.Theta0 * Mathf.Rad2Deg, 360f) >= from - 0.5f && at++ == place)
                {
                    return block.Index;
                }
            }

            return -1;
        }

        private static BlockKind Use(Block block, int sector, int i, int count)
        {
            if (block.Inner)
            {
                // The school stands across the plaza from the western tunnel, as it stood beside the Colosseum in Rome.
                return sector == 1 && i == count - 1 ? BlockKind.Ludus : BlockKind.Insula;
            }

            if (sector == 5 && i == count - 1)
            {
                return BlockKind.Baths; // beside the forum
            }

            return block.MainAt1 || block.MainAt3 || (block.Index * 7) % 5 < 2 ? BlockKind.Insula : (block.Index * 7) % 5 < 4 ? BlockKind.Domus : BlockKind.Cottages;
        }

        // ------------------------------------------------------------------ the market

        /// <summary>A stall of the market: it looks at the arena, and whoever sells stands behind it.</summary>
        public readonly struct Stall
        {
            public readonly float Theta, D;
            /// <summary>What is sold: jars, fruit, bread, cloth or pots.</summary>
            public readonly int Trade;

            public Stall(float theta, float d, int trade) => (Theta, D, Trade) = (theta, d, trade);
        }

        public const float StallD = 57.6f;
        private static List<Stall> _stalls;
        public static IReadOnlyList<Stall> Stalls => _stalls ??= SetUpMarket();

        private static List<Stall> SetUpMarket()
        {
            var random = new System.Random(11);
            var stalls = new List<Stall>();
            // From the western tunnel round the south to the eastern one, but for the mouths of the streets.
            for (float theta = 133f * Mathf.Deg2Rad; theta < (360f + 48f) * Mathf.Deg2Rad;)
            {
                theta = Step(theta, 4.6f + (float)random.NextDouble() * 1.6f, StallD);
                bool clear = random.NextDouble() > 0.16;
                foreach (Street street in MainStreets)
                {
                    float off = Mathf.Abs(Mathf.DeltaAngle(theta * Mathf.Rad2Deg, street.Degrees)) * Mathf.Deg2Rad * 84f;
                    clear &= off > street.Width * 0.5f + (street.Colonnade ? 8f : 4.5f);
                }

                // The fountain at 196 degrees and the giant at 43.
                clear &= Mathf.Abs(Mathf.DeltaAngle(theta * Mathf.Rad2Deg, 196f)) * Mathf.Deg2Rad * 84f > 8.5f && Mathf.Abs(Mathf.DeltaAngle(theta * Mathf.Rad2Deg, 43f)) * Mathf.Deg2Rad * 84f > 6f;
                foreach (float door in OpenDoors)
                {
                    clear &= Mathf.Abs(Mathf.DeltaAngle(theta * Mathf.Rad2Deg, door)) * Mathf.Deg2Rad * 80f > 5.5f;
                }

                if (clear)
                {
                    stalls.Add(new Stall(theta, StallD + (float)(random.NextDouble() - 0.5) * 0.9f, random.Next(5)));
                }
            }

            return stalls;
        }

        /// <summary>Angles at which a house that can be entered has its door on the plaza: no stall stands before it.</summary>
        public static IReadOnlyList<float> OpenDoors => _openDoors ??= FindDoors();
        private static List<float> _openDoors;

        private static List<float> FindDoors()
        {
            var doors = new List<float>();
            foreach (Block block in Blocks)
            {
                if (block.Kind == BlockKind.Ludus || block.Index == VillaBlock || block.Index == TavernBlock)
                {
                    doors.Add((block.Theta0 + block.Theta1) * 0.5f * Mathf.Rad2Deg);
                }
            }

            return doors;
        }

        // ------------------------------------------------------------------ the arena's coordinates

        /// <summary>The angle <paramref name="metres"/> farther along the curve at offset <paramref name="d"/>.</summary>
        public static float Step(float theta, float metres, float d)
        {
            const int pieces = 6;
            for (int i = 0; i < pieces; i++)
            {
                float speed = Vector3.Distance(L.Point(theta - 0.005f, d), L.Point(theta + 0.005f, d)) * 100f;
                theta += metres / pieces / speed;
            }

            return theta;
        }

        /// <summary>Metres along the curve at offset <paramref name="d"/> between two angles.</summary>
        public static float Arc(float from, float to, float d)
        {
            const int pieces = 24;
            float total = 0f;
            for (int i = 0; i < pieces; i++)
            {
                total += Vector3.Distance(L.Point(Mathf.Lerp(from, to, i / (float)pieces), d), L.Point(Mathf.Lerp(from, to, (i + 1) / (float)pieces), d));
            }

            return total;
        }

        /// <summary>The angle and offset of a place outside the sand: the inverse of <see cref="ColosseumLayout.Point"/>.</summary>
        public static void Locate(float x, float z, out float theta, out float d)
        {
            // Far out the normal points at the place itself, close in the ellipse decides: start between the two and close in.
            theta = Mathf.Atan2(z * L.ArenaB, x * L.ArenaA);
            var place = new Vector3(x, 0f, z);
            for (int i = 0; i < 8; i++)
            {
                Vector3 off = place - L.Point(theta, 0f);
                d = Vector3.Dot(off, L.Normal(theta));
                float aside = Vector3.Dot(off, L.Tangent(theta));
                float speed = Vector3.Distance(L.Point(theta - 0.005f, Mathf.Max(0f, d)), L.Point(theta + 0.005f, Mathf.Max(0f, d))) * 100f;
                theta += aside / speed;
            }

            d = Vector3.Dot(place - L.Point(theta, 0f), L.Normal(theta));
        }

        // ------------------------------------------------------------------ the country

        public const float RiverHalf = 13f, RiverLevel = -3.6f;
        /// <summary>From the hills in the north round the western side of the town.</summary>
        public static readonly Vector2[] River =
        {
            new Vector2(420f, 900f), new Vector2(300f, 690f), new Vector2(176f, 520f), new Vector2(80f, 396f), new Vector2(-12f, 312f), new Vector2(-100f, 256f),
            new Vector2(-172f, 190f), new Vector2(-226f, 118f), new Vector2(-292f, 44f), new Vector2(-380f, -8f), new Vector2(-520f, -36f), new Vector2(-920f, -110f),
        };

        /// <summary>The aqueduct: where its water falls into the town, and the way it comes from.</summary>
        public static readonly Vector2 AqueductEnd = new Vector2(-66f, 149f), AqueductWay = new Vector2(-0.42f, 0.9075f);
        public const float AqueductTop = 17.5f, AqueductLength = 520f;

        /// <summary>Roads from the gates out into the country, first point at the gate.</summary>
        public static IReadOnlyList<Vector2[]> Roads => _roads ??= LayRoads();
        private static List<Vector2[]> _roads;

        private static List<Vector2[]> LayRoads()
        {
            Vector2 Out(int street, float d)
            {
                Vector3 p = L.Point(MainStreets[street].Theta, d);
                return new Vector2(p.x, p.z);
            }

            return new List<Vector2[]>
            {
                new[] { Out(0, 157f), Out(0, 200f), new Vector2(262f, 190f), new Vector2(330f, 268f), new Vector2(424f, 330f), new Vector2(560f, 420f), new Vector2(760f, 520f) },
                new[] { Out(1, 157f), Out(1, 190f), Out(1, 226f), Out(1, 262f), new Vector2(-330f, 226f), new Vector2(-420f, 330f), new Vector2(-600f, 430f), new Vector2(-820f, 420f) },
                new[] { Out(2, 157f), Out(2, 192f), new Vector2(-206f, -232f), new Vector2(-300f, -330f), new Vector2(-440f, -420f), new Vector2(-640f, -660f) },
                new[] { Out(3, 157f), Out(3, 200f), new Vector2(8f, -270f), new Vector2(-14f, -370f), new Vector2(30f, -520f), new Vector2(20f, -900f) },
                new[] { Out(4, 157f), Out(4, 192f), new Vector2(214f, -226f), new Vector2(330f, -280f), new Vector2(470f, -300f), new Vector2(880f, -380f) },
                // Round the outside of the wall, from gate to gate.
                Round(222f, 318f), Round(318f, 382.5f), Round(157.5f, 222f),
            };
        }

        /// <summary>The bridge's length, half its breadth and the height of its deck at either end.</summary>
        public const float BridgeLength = 58f, BridgeHalf = 4.2f, BridgeEnd = 0.4f, BridgeRise = 2.4f;
        private static (Vector2 at, Vector2 way)? _crossing;

        /// <summary>Where the western road crosses the river, in the middle of the bridge, and the way over it out of town.</summary>
        public static (Vector2 at, Vector2 way) Crossing => _crossing ??= FindCrossing();

        private static (Vector2 at, Vector2 way) FindCrossing()
        {
            Vector2[] road = Roads[1];
            for (int i = 0; i < road.Length - 1; i++)
            {
                for (int k = 0; k < River.Length - 1; k++)
                {
                    if (Cross(road[i], road[i + 1], River[k], River[k + 1], out Vector2 at))
                    {
                        return (at, (road[i + 1] - road[i]).normalized);
                    }
                }
            }

            throw new InvalidOperationException("the western road does not cross the river");
        }

        private static bool Cross(Vector2 a, Vector2 b, Vector2 c, Vector2 d, out Vector2 at)
        {
            Vector2 r = b - a, s = d - c;
            float by = r.x * s.y - r.y * s.x;
            at = a;
            if (Mathf.Abs(by) < 1e-4f)
            {
                return false;
            }

            Vector2 off = c - a;
            float t = (off.x * s.y - off.y * s.x) / by, u = (off.x * r.y - off.y * r.x) / by;
            at = a + r * t;
            return t >= 0f && t <= 1f && u >= 0f && u <= 1f;
        }

        private static Vector2[] Round(float from, float to)
        {
            var points = new Vector2[13];
            for (int i = 0; i < points.Length; i++)
            {
                Vector3 p = L.Point(Mathf.Lerp(from, to, i / 12f) * Mathf.Deg2Rad, WallD + 22f);
                points[i] = new Vector2(p.x, p.z);
            }

            return points;
        }

        /// <summary>Metres from the nearest point of a line, and how far along it that is (in points).</summary>
        public static float FromLine(Vector2[] line, Vector2 p, out float at)
        {
            float best = float.PositiveInfinity;
            at = 0f;
            for (int i = 0; i < line.Length - 1; i++)
            {
                Vector2 way = line[i + 1] - line[i];
                float t = Mathf.Clamp01(Vector2.Dot(p - line[i], way) / way.sqrMagnitude), off = (line[i] + way * t - p).magnitude;
                if (off < best)
                {
                    best = off;
                    at = i + t;
                }
            }

            return best;
        }

        /// <summary>A place along a line of points, rounded where it bends.</summary>
        public static Vector2 Bend(Vector2[] line, float at)
        {
            int i = Mathf.Clamp(Mathf.FloorToInt(at), 0, line.Length - 2);
            float t = at - i;
            Vector2 a = line[Mathf.Max(0, i - 1)], b = line[i], c = line[i + 1], d = line[Mathf.Min(line.Length - 1, i + 2)];
            return 0.5f * (2f * b + (c - a) * t + (2f * a - 5f * b + 4f * c - d) * (t * t) + (3f * b - a - 3f * c + d) * (t * t * t));
        }

        /// <summary>The lie of the land: level under the town, a valley for the river, hills that rise to the horizon.</summary>
        public static float Height(float x, float z)
        {
            if (x * x + z * z < 160f * 160f)
            {
                return 0f; // inside the wall wherever it runs
            }

            Locate(x, z, out _, out float d);
            return Height(x, z, d);
        }

        /// <summary>The same for a place whose offset <paramref name="d"/> is known.</summary>
        public static float Height(float x, float z, float d)
        {
            if (d <= PlateauD)
            {
                return 0f;
            }

            float r = Mathf.Sqrt(x * x + z * z);
            float near = Mathf.SmoothStep(0f, 1f, (d - PlateauD) / 150f), far = Mathf.SmoothStep(0f, 1f, (d - 260f) / 560f);
            float roll = Mathf.PerlinNoise(x * 0.0085f + 31.7f, z * 0.0085f + 12.4f) * 13f - 3.5f + Mathf.PerlinNoise(x * 0.024f + 3.3f, z * 0.024f + 71.9f) * 3f;
            // Higher in the north and west, where the aqueduct comes from, lower towards the sea in the south-east.
            float side = 0.62f + 0.38f * Mathf.Clamp((z * 0.8f - x * 0.45f) / Mathf.Max(1f, r), -1f, 1f);
            float hills = (34f + 78f * Mathf.PerlinNoise(x * 0.0037f + 5.1f, z * 0.0037f + 44.2f)) * side;
            float land = near * Mathf.Max(-1f, roll) + far * hills;

            float off = FromLine(River, new Vector2(x, z), out _);
            float bed = off < RiverHalf ? RiverLevel - 2.2f * (1f - off / RiverHalf * (off / RiverHalf)) - 0.3f : RiverLevel - 0.3f + (off - RiverHalf) * 0.42f;
            // Banks that give way to the land: whichever is lower near the water, blended farther off.
            float valley = Mathf.SmoothStep(0f, 1f, (off - RiverHalf - 6f) / 60f);
            return Mathf.Lerp(Mathf.Min(land, bed), land, valley);
        }
    }
}
