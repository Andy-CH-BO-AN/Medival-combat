using System.Collections.Generic;
using UnityEngine;
using C = MedievalCombat.Arena.RomanCityLayout;
using L = MedievalCombat.Arena.ColosseumLayout;

namespace MedievalCombat.Arena
{
    /// <summary>
    /// The ground of the town, the plaza round the arena with its bollards and fountain, the market, and the
    /// small things that lie about in the streets: jars, baskets, crates, carts.
    /// </summary>
    public sealed partial class Colosseum
    {
        // ------------------------------------------------------------------ the ground

        /// <summary>
        /// All that has to be there the moment the arena is: what one walks on, as far as one can walk, and the
        /// land out to the horizon.
        /// </summary>
        private void LayGround()
        {
            MeshBuilder flags = Mesh(Part.Facade), basalt = Mesh(Part.Road), kerb = Mesh(Part.Trim);
            // Flagstones round the arena, a gutter, then the basalt of the streets out to the wall.
            flags.Tint = new Color(0.98f, 0.95f, 0.90f);
            Ring(flags, L.OuterD - 0.25f, 44f, 0.015f, 0.95f);
            flags.Tint = new Color(0.90f, 0.87f, 0.82f);
            Ring(flags, 44f, 51f, 0.015f, 0.95f);
            kerb.Tint = new Color(0.80f, 0.77f, 0.72f);
            Ring(kerb, 50.95f, 51.5f, 0.03f, 1f);
            Sweep(kerb, 50.95f, 0f, 50.95f, 0.03f, Vector2.left); // or the light shows under it
            Sweep(kerb, 51.5f, -0.02f, 51.5f, 0.03f, Vector2.right);
            kerb.Tint = Color.white;
            basalt.Tint = new Color(1.16f, 1.12f, 1.06f);
            float[] rings = { 50.9f, 57f, C.PlazaD, 72f, 80f, 88f, 96f, C.InnerD, C.RingStreetD, 120f, 130f, 138f, C.OuterD, C.WallD, C.WallD + 5f };
            for (int i = 0; i < rings.Length - 1; i++)
            {
                basalt.Tint = Color.white * (i < 2 ? 1.16f : i % 2 == 0 ? 1.02f : 0.96f);
                Ring(basalt, rings[i], rings[i + 1], 0f, 1f);
            }

            basalt.Tint = Color.white;
            Sweep(_collision, L.OuterD - 0.25f, 0.02f, 51.4f, 0.02f, Vector2.up);
            float paved = rings[rings.Length - 1]; // beyond it grass is drawn
            Sweep(_collision, 51.4f, 0f, paved, 0f, Vector2.up);
            Sweep(_earth, paved, 0f, C.PlateauD, 0f, Vector2.up);

            Land();

            // Nobody gets farther than a few steps out of the gates, unless the country is open, or the roads in it.
            if (CountryOpen)
            {
                Sweep(_unseen, C.OpenD, -20f, C.OpenD, 200f, Vector2.left);
            }
            else if (roadsOpen)
            {
                FenceTheRoads();
            }
            else
            {
                Sweep(_unseen, C.WalkD, -2f, C.WalkD, 40f, Vector2.left);
            }
        }

        /// <summary>A flat ring between two offsets, its texture lying in the world's own metres.</summary>
        private void Ring(MeshBuilder ground, float d0, float d1, float y, float scale)
        {
            int count = sectors;
            for (int i = 0; i < count; i++)
            {
                float t0 = i * Mathf.PI * 2f / count, t1 = (i + 1) * Mathf.PI * 2f / count;
                Level(ground, L.Point(t0, d0, y), L.Point(t1, d0, y), L.Point(t1, d1, y), L.Point(t0, d1, y), Vector3.up, scale);
            }
        }

        /// <summary>
        /// The land outside, in rings that widen towards the horizon. Its colours are what TownGround reads: bare
        /// earth, dug soil, wet and dry. Fields lie on it in patches, each its own colour. Where one can walk all
        /// over it the rings stay narrow, and only the nearest are laid here (<see cref="BuildLand"/>).
        /// </summary>
        private void Land()
        {
            if (CountryOpen)
            {
                Land(NarrowRings, LandAround, 0, FirstRings, 0, LandAround);
                return;
            }

            var rings = new List<float> { 158f, C.PlateauD };
            for (float d = C.PlateauD + 8f; d < C.LandRadius; d += Mathf.Max(8f, (d - 150f) * 0.085f))
            {
                rings.Add(d);
            }

            Land(rings, 176, 0, rings.Count - 1, 0, 176);
        }

        /// <summary>The land between two of these rings and two of the <paramref name="around"/> spokes.</summary>
        private void Land(IReadOnlyList<float> rings, int around, int r0, int r1, int i0, int i1)
        {
            TownMesh ground = Grown(Part.Grass);
            int inner = Mathf.Max(0, r0 - 1), outer = Mathf.Min(rings.Count - 1, r1 + 1);
            var points = new Vector3[outer - inner + 1, i1 - i0 + 3]; // and one more all round, for the slope at the edges
            for (int r = inner; r <= outer; r++)
            {
                for (int i = i0 - 1; i <= i1 + 1; i++)
                {
                    Vector3 p = L.Point((i + around) % around * Mathf.PI * 2f / around, rings[r]);
                    p.y = C.Height(p.x, p.z, rings[r]) - (r == 0 ? 0.05f : 0.02f);
                    points[r - inner, i - i0 + 1] = p;
                }
            }

            Vector3 At(int r, int i) => points[Mathf.Clamp(r, inner, outer) - inner, i - i0 + 1];
            int first = ground.VertexCount, wide = i1 - i0 + 1;
            for (int r = r0; r <= r1; r++)
            {
                for (int i = i0; i <= i1; i++)
                {
                    Vector3 p = At(r, i), n = Vector3.Cross(At(r + 1, i) - At(r - 1, i), At(r, i + 1) - At(r, i - 1)).normalized;
                    n = n.y < 0f ? -n : n;
                    ground.Vertex(p, n, new Vector2(p.x, p.z), LandColour(p, rings[r], n));
                }
            }

            for (int r = r0; r < r1; r++)
            {
                for (int i = i0; i < i1; i++)
                {
                    int a = first + (r - r0) * wide + i - i0;
                    ground.Triangle(a, a + 1, a + wide + 1);
                    ground.Triangle(a, a + wide + 1, a + wide);
                    BearRiders(At(r, i), At(r, i + 1), At(r + 1, i + 1), At(r + 1, i));
                }
            }
        }

        private static Color32 LandColour(Vector3 p, float d, Vector3 n)
        {
            float off = C.FromLine(C.River, new Vector2(p.x, p.z), out _);
            float broad = Mathf.PerlinNoise(p.x * 0.011f + 9f, p.z * 0.011f + 3f), fine = Mathf.PerlinNoise(p.x * 0.05f + 70f, p.z * 0.05f + 20f);
            float dry = 0.22f + 0.75f * Mathf.SmoothStep(0f, 1f, (broad - 0.30f) / 0.45f) + (fine - 0.5f) * 0.3f;
            // Under the wall the ground is trodden; the banks are damp.
            float bare = Mathf.Max(Mathf.Clamp01(1f - Mathf.Abs(d - 164f) / 13f) * (0.45f + 0.5f * fine), Mathf.Clamp01((fine - 0.66f) * 2.5f) * 0.5f);
            bare = Mathf.Max(bare, Mathf.Clamp01((0.93f - n.y) * 6f) * 0.7f);
            float wet = Mathf.Clamp01(1f - (off - C.RiverHalf) / 9f);
            return new Color(Mathf.Clamp01(bare * (1f - wet) + wet * 0.7f), 0f, wet * 0.6f, Mathf.Clamp01(dry * (1f - wet)));
        }

        /// <summary>A bed of earth and rough grass between four corners.</summary>
        private void Earth(Vector3[] c, float y, float bare, float dry)
        {
            TownMesh ground = Grown(Part.Grass);
            const int steps = 5;
            int first = ground.VertexCount;
            for (int v = 0; v <= steps; v++)
            {
                for (int u = 0; u <= steps; u++)
                {
                    Vector3 p = Vector3.Lerp(Vector3.Lerp(c[0], c[1], u / (float)steps), Vector3.Lerp(c[3], c[2], u / (float)steps), v / (float)steps);
                    p.y = c[0].y + y;
                    float patch = Mathf.PerlinNoise(p.x * 0.21f + 5f, p.z * 0.21f + 8f);
                    ground.Vertex(p, Vector3.up, new Vector2(p.x, p.z), new Color(Mathf.Clamp01(bare + (patch - 0.5f) * 1.2f), 0f, 0f, Mathf.Clamp01(dry + (0.5f - patch))));
                }
            }

            for (int v = 0; v < steps; v++)
            {
                for (int u = 0; u < steps; u++)
                {
                    int a = first + v * (steps + 1) + u;
                    if (Vector3.Cross(c[1] - c[0], c[3] - c[0]).y > 0f)
                    {
                        ground.Triangle(a, a + 1, a + steps + 2);
                        ground.Triangle(a, a + steps + 2, a + steps + 1);
                    }
                    else
                    {
                        ground.Triangle(a, a + steps + 2, a + 1);
                        ground.Triangle(a, a + steps + 1, a + steps + 2);
                    }
                }
            }
        }

        // ------------------------------------------------------------------ the plaza

        /// <summary>Where the public goes in: two arches of the ground storey beside each open tunnel and the main gate (angles).</summary>
        public static readonly float[] EntranceDegrees = { 33.5f, 146.5f, 256f, 284f };

        private void BuildPlaza()
        {
            // The ring of stone posts that kept the carts off: ropes ran between them on the days of the games.
            MeshBuilder stone = Mesh(Part.Trim);
            const float line = 49.6f, beside = C.SideWay + C.SideWayWide * 0.5f + 0.8f; // nothing stands before the three ways of the arch
            float[] at = L.ArcParameters(line, 88, 0f);
            for (int i = 0; i < 88; i++)
            {
                float degrees = Mathf.Repeat(at[i] * Mathf.Rad2Deg, 360f);
                if (L.Distance(at[i], C.MainStreets[0].Theta, line) < beside || NearAny(at[i], 157.5f, 4.2f) || NearAny(at[i], 270f, 5.5f) || NearAny(at[i], 90f, 7f) || System.Array.Exists(EntranceDegrees, e => Mathf.Abs(Mathf.DeltaAngle(e, degrees)) < 2.6f))
                {
                    continue;
                }

                Vector3 foot = L.Point(at[i], line);
                stone.Lathe(foot, new[] { new Vector2(0.27f, 0f), new Vector2(0.25f, 1.0f), new Vector2(0.21f, 1.22f), new Vector2(0.1f, 1.34f), new Vector2(0.01f, 1.38f) }, 8);
                _collision.Cylinder(foot, Vector3.up, 0.27f, 0.22f, 1.35f, 6);
            }

            // Dark ways in behind the arches where people queue. (Real ones, when every arch stands open.)
            foreach (float degrees in EntranceDegrees)
            {
                float theta = EntranceArch(degrees);
                Bay bay = Outside(theta);
                if (!RingOpen)
                {
                    Mesh(Part.Opening).Arch(bay.At(0f, 0.02f, ArcadeDepth - 0.05f), bay.Along, -bay.Out, 2.3f, 3.4f, 8);
                    ArchStones(stone, new Bay(bay.At(0f, 0f, ArcadeDepth), bay.Along, bay.Out), new ArchLine(2.3f, 0f, 2.25f, 1.15f), 0f, 0.07f, 0.26f, 9);
                }

                foreach (float s in new[] { -1f, 1f })
                {
                    HangCloth(bay, s * 2.35f, 4.4f, -0.5f, 0.8f, 2.5f, 3, Madder);
                }
            }

            Sweater(L.Point(196f * Mathf.Deg2Rad, 54.4f));
            Trough(L.Point(338f * Mathf.Deg2Rad, 55f), 338f);
            Colossus(L.Point(43f * Mathf.Deg2Rad, 55f));
            BuildTriumphalArch();
            BuildColonnade();
            BuildAvenue();
        }

        /// <summary>The angle of the middle of the arch of the arcade nearest to an entrance.</summary>
        public static float EntranceArch(float degrees)
        {
            int bays = 4 * Mathf.RoundToInt(L.Perimeter(L.OuterD) / 5.6f / 4f);
            float[] fine = L.ArcParameters(L.OuterD, bays * 2, Mathf.PI * 1.5f);
            float best = 0f, off = 999f;
            for (int b = 1; b < bays; b++)
            {
                float away = Mathf.Abs(Mathf.DeltaAngle(fine[b * 2] * Mathf.Rad2Deg, degrees));
                if (away < off)
                {
                    (best, off) = (fine[b * 2], away);
                }
            }

            return best;
        }

        /// <summary>The Meta Sudans, the "sweating post": a tall cone that water ran down, in a wide round basin.</summary>
        private void Sweater(Vector3 at)
        {
            MeshBuilder marble = Mesh(Part.Marble), stone = Mesh(Part.Trim), water = Mesh(Part.Water);
            stone.Lathe(at, new[]
            {
                new Vector2(5.3f, 0f), new Vector2(5.3f, 0.18f), new Vector2(5.0f, 0.2f), new Vector2(4.95f, 0.72f), new Vector2(5.08f, 0.78f), new Vector2(5.08f, 0.9f), new Vector2(4.5f, 0.9f), new Vector2(4.5f, 0.3f),
            }, 32);
            marble.Lathe(at, new[]
            {
                new Vector2(2.0f, 0.2f), new Vector2(1.95f, 1.3f), new Vector2(2.1f, 1.45f), new Vector2(1.75f, 1.6f), new Vector2(0.95f, 7.4f), new Vector2(1.08f, 7.55f), new Vector2(0.9f, 7.8f), new Vector2(0.55f, 8.3f), new Vector2(0.2f, 8.75f), new Vector2(0.01f, 8.9f),
            }, 24);
            for (int i = 0; i < 10; i++)
            {
                float a = i * Mathf.PI * 0.2f;
                Vector3 way = new Vector3(Mathf.Cos(a), 0f, Mathf.Sin(a));
                Mesh(Part.Opening).Box(at + way * 1.96f + Vector3.up * 0.85f, new Vector3(0.5f, 0.75f, 0.08f), Quaternion.LookRotation(way));
            }

            Disc(water, at + Vector3.up * 0.74f, 4.52f, 28);
            _collision.Cylinder(at, Vector3.up, 5.2f, 5.05f, 0.92f, 20);
            _collision.Cylinder(at + Vector3.up * 0.9f, Vector3.up, 2.1f, 1.2f, 6f, 12);
        }

        private static void Disc(MeshBuilder mesh, Vector3 middle, float radius, int around)
        {
            for (int i = 0; i < around; i++)
            {
                float a = i * Mathf.PI * 2f / around, b = (i + 1) * Mathf.PI * 2f / around;
                mesh.Triangle(middle, middle + new Vector3(Mathf.Cos(b), 0f, Mathf.Sin(b)) * radius, middle + new Vector3(Mathf.Cos(a), 0f, Mathf.Sin(a)) * radius, Vector3.up);
            }
        }

        /// <summary>A street fountain: a basin of four slabs and a spout, where the women fetch water.</summary>
        private void Trough(Vector3 at, float degrees)
        {
            var turn = Quaternion.Euler(0f, 90f - degrees, 0f);
            MeshBuilder stone = Mesh(Part.Trim);
            foreach (float s in new[] { -1f, 1f })
            {
                stone.Box(at + turn * new Vector3(s * 1.1f, 0.42f, 0f), new Vector3(0.22f, 0.84f, 1.9f), turn);
                stone.Box(at + turn * new Vector3(0f, 0.42f, s * 0.85f), new Vector3(2.2f, 0.84f, 0.22f), turn);
            }

            stone.Box(at + turn * new Vector3(0f, 0.95f, 1.05f), new Vector3(0.6f, 1.9f, 0.4f), turn);
            Mesh(Part.Bronze).Cylinder(at + turn * new Vector3(0f, 1.35f, 0.85f), turn * Vector3.back, 0.05f, 0.04f, 0.3f, 7);
            Vector3 x = turn * Vector3.right * 1f, z = turn * Vector3.forward * 0.75f, y = Vector3.up * 0.7f;
            Mesh(Part.Water).Quad(at - x - z + y, at + x - z + y, at + x + z + y, at - x + z + y, Vector3.up);
            _collision.Box(at + Vector3.up * 0.45f, new Vector3(2.4f, 0.9f, 1.95f), turn);
            _collision.Box(at + turn * new Vector3(0f, 0.95f, 1.05f), new Vector3(0.6f, 1.9f, 0.4f), turn);
        }

        /// <summary>The gilded giant that gave the Colosseum its name.</summary>
        private void Colossus(Vector3 at)
        {
            Quaternion turn = Quaternion.LookRotation(-new Vector3(at.x, 0f, at.z));
            MeshBuilder marble = Mesh(Part.Marble), stone = Mesh(Part.Trim);
            stone.Box(at + Vector3.up * 0.25f, new Vector3(6.6f, 0.5f, 6.6f), turn);
            stone.Box(at + Vector3.up * 0.7f, new Vector3(5.6f, 0.4f, 5.6f), turn);
            marble.Tint = PurpleMarble;
            marble.Box(at + Vector3.up * 2.4f, new Vector3(4.4f, 3.1f, 4.4f), turn);
            marble.Tint = Color.white;
            stone.Box(at + Vector3.up * 4.1f, new Vector3(5f, 0.35f, 5f), turn);
            _collision.Box(at + Vector3.up * 0.45f, new Vector3(6.4f, 0.9f, 6.4f), turn);
            _collision.Box(at + Vector3.up * 2.6f, new Vector3(4.6f, 4.4f, 4.6f), turn);
            Figure(oratorStatue, Part.Gold, at + Vector3.up * 4.28f, turn, 11.5f, false);
        }

        /// <summary>Columns and a roof along both sides of the street that leads on from the eastern tunnel.</summary>
        private void BuildColonnade()
        {
            C.Street street = C.MainStreets[0];
            foreach ((float from, float to) in new[] { (C.PlazaD + 14f, C.InnerD - 0.6f), (C.RingStreetD + 0.6f, C.OuterD - 0.6f) })
            {
                foreach (float s in new[] { -1f, 1f })
                {
                    // Along the street, its depth towards the houses.
                    Vector3 foot = L.Point(street.Theta, from) + L.Tangent(street.Theta) * (s * (street.Width * 0.5f - 2.5f));
                    var bay = new Bay(foot, L.Normal(street.Theta), L.Tangent(street.Theta) * s);
                    float length = to - from;
                    int count = Mathf.RoundToInt(length / 3.1f);
                    for (int i = 0; i <= count; i++)
                    {
                        float x = Mathf.Lerp(0.4f, length - 0.4f, i / (float)count);
                        For(Detail.Near, () => Column(bay.At(x, 0.16f, 0f), 0.24f, 3.75f, 1, i % 3 == 1 ? GreenMarble : WhiteMarble, bay.FacingIn));
                        For(Detail.Far, () => Column(bay.At(x, 0.16f, 0f), 0.24f, 3.75f, 0, i % 3 == 1 ? GreenMarble : WhiteMarble, bay.FacingIn));
                        _collision.Box(bay.At(x, 2f, 0f), new Vector3(0.5f, 4f, 0.5f), bay.FacingIn);
                    }

                    MeshBuilder stone = Mesh(Part.Trim), wood = Mesh(Part.Wood);
                    stone.Box(bay.At(length * 0.5f, 4.08f, 0f), new Vector3(length, 0.36f, 0.5f), bay.FacingOut);
                    stone.Box(bay.At(length * 0.5f, 4.33f, -0.05f), new Vector3(length + 0.1f, 0.14f, 0.7f), bay.FacingOut);
                    Roof(bay.At(-0.2f, 4.42f, -0.45f), bay.At(length + 0.2f, 4.42f, -0.45f), bay.At(length + 0.2f, 5.25f, 2.55f), bay.At(-0.2f, 5.25f, 2.55f));
                    wood.Tint = OldOak * 0.5f;
                    wood.Quad(bay.At(0f, 4.3f, 0.2f), bay.At(length, 4.3f, 0.2f), bay.At(length, 5.0f, 2.5f), bay.At(0f, 5.0f, 2.5f), Vector3.down);
                    wood.Tint = Color.white;
                    Solid(Part.Walkway, bay.At(length * 0.5f, 0.06f, 0.65f), new Vector3(length + 0.6f, 0.2f, 1.9f), bay.FacingOut);
                }
            }
        }

        /// <summary>The way from the main gate south: columns that carry banners, statues between them.</summary>
        private void BuildAvenue()
        {
            float front = -(L.ArenaB + 54f);
            for (int i = 0; i < 2; i++)
            {
                foreach (float side in new[] { -1f, 1f })
                {
                    var foot = new Vector3(side * 8.2f, 0f, front + i * 9f);
                    Mesh(Part.Trim).Box(foot + Vector3.up * 0.45f, new Vector3(1.3f, 0.9f, 1.3f));
                    Column(foot + Vector3.up * 0.9f, 0.42f, 6.2f, 1, PurpleMarble, Quaternion.identity);
                    _collision.Box(foot + Vector3.up * 3f, new Vector3(1.3f, 6f, 1.3f));
                    HangCloth(new Bay(foot, Vector3.forward, new Vector3(side, 0f, 0f)), 0f, 6.3f, -0.66f, 0.95f, 2.7f, 3, Madder);
                    Figure(legionaryStatue, Part.Bronze, foot + Vector3.up * 7.1f, Quaternion.LookRotation(Vector3.back), 1.9f, side > 0f);
                }
            }
        }

        // ------------------------------------------------------------------ the market

        /// <summary>Stalls along the outer edge of the plaza, one quarter of them.</summary>
        private void BuildMarket(int quarter)
        {
            IReadOnlyList<C.Stall> stalls = C.Stalls;
            for (int i = stalls.Count * quarter / 4; i < stalls.Count * (quarter + 1) / 4; i++)
            {
                C.Stall stall = stalls[i];
                // Seen from the arena; "in" is behind the stall, where the seller stands.
                Vector3 foot = L.Point(stall.Theta, stall.D);
                var bay = new Bay(foot, L.Tangent(stall.Theta), L.Normal(stall.Theta));
                StallTable(bay, stall.Trade);
            }

            // Carts that brought the goods, unhitched, and heaps of what came on them.
            for (int k = 0; k < 2; k++)
            {
                float degrees = 178f + quarter * 45f + k * 21f, theta = degrees * Mathf.Deg2Rad;
                if (NearAny(degrees * Mathf.Deg2Rad, 270f, 9f) || NearAny(degrees * Mathf.Deg2Rad, 196f, 9f) || NearAny(degrees * Mathf.Deg2Rad, 338f, 6f)
                    || System.Array.Exists(C.MainStreets, street => NearAny(theta, street.Degrees, 3.5f)))
                {
                    continue;
                }

                Vector3 at = L.Point(theta, 52.8f);
                Quaternion turn = Quaternion.LookRotation(L.Tangent(theta)) * Quaternion.Euler(0f, Next(-25f, 25f), 0f);
                Cart(at, turn, k % 2 == 0);
                Crates(at + turn * new Vector3(1.9f, 0f, -0.6f), Next(0f, 90f));
            }
        }

        private void StallTable(Bay bay, int trade)
        {
            MeshBuilder wood = Mesh(Part.Wood);
            const float half = 1.6f;
            wood.Tint = OldOak * Next(0.85f, 1.15f);
            wood.Box(bay.At(0f, 0.86f, 0.1f), new Vector3(half * 2f, 0.07f, 1.15f), bay.FacingOut);
            wood.Box(bay.At(0f, 0.45f, 0.5f), new Vector3(half * 2f - 0.2f, 0.05f, 0.5f), bay.FacingOut);
            foreach (float x in new[] { -half + 0.12f, half - 0.12f })
            {
                foreach (float z in new[] { -0.38f, 0.58f })
                {
                    wood.Box(bay.At(x, 0.42f, z), new Vector3(0.09f, 0.84f, 0.09f), bay.FacingOut);
                }

                foreach (float z in new[] { -0.75f, 0.85f })
                {
                    wood.Cylinder(bay.At(x, 0f, z), Vector3.up, 0.05f, 0.04f, z < 0f ? 2.35f : 2.75f, 6, caps: false);
                }
            }

            wood.Tint = Color.white;
            // Cloth to the ground in front, and an awning over all of it.
            MeshBuilder skirt = Mesh(Any(Part.Cloth, Part.ClothOchre, Part.ClothLight)), roof = Mesh(Any(Part.ClothLight, Part.ClothOchre, Part.Cloth, Part.ClothLight));
            float wave = Next(0f, 6f), sag = Next(0.08f, 0.2f);
            skirt.Tint = Color.white * Next(0.75f, 1f);
            skirt.Sheet(9, 2, (c, r) => bay.At(Mathf.Lerp(-half, half, c / 9f), 0.88f - r * 0.4f, -0.5f - 0.05f * r * (1f + Mathf.Sin(c * 1.9f + wave) * 0.6f)), -bay.Out);
            skirt.Tint = Color.white;
            roof.Tint = Color.white * Next(0.85f, 1.08f);
            roof.Sheet(6, 5, (c, r) =>
            {
                float u = c / 6f, v = Mathf.Clamp01((r - 0.5f) / 4f), belly = 4f * u * (1f - u) * Mathf.Sin(v * Mathf.PI);
                float hem = r == 0 || r == 5 ? 0.24f + 0.03f * Mathf.Sin(c * 2.3f + wave) : 0f;
                return bay.At((u - 0.5f) * (half * 2f + 0.35f), Mathf.Lerp(2.36f, 2.76f, v) - sag * belly - hem, Mathf.Lerp(-0.95f, 1.0f, v));
            }, Vector3.up);
            roof.Tint = Color.white;
            _collision.Box(bay.At(0f, 0.5f, 0.1f), new Vector3(half * 2f, 1f, 1.2f), bay.FacingOut);
            For(Detail.Near, () =>
            {
                Goods(bay, -half + 0.1f, half - 0.1f, 0.9f, -0.15f, trade);
                Goods(bay, -half + 0.2f, half - 0.2f, 0.9f, 0.35f, trade);
                if (Chance(0.5f))
                {
                    for (int i = 0; i < 5; i++)
                    {
                        Hang(bay.At(-half + 0.5f + i * 0.55f, 2.22f, -0.6f), bay);
                    }
                }

                Vector3 jar = bay.At(half + 0.35f, 0f, Next(0.1f, 0.6f)), basket = bay.At(-half - 0.4f, 0f, Next(-0.2f, 0.5f));
                Amphora(jar, 0.85f);
                Basket(basket, 0.3f, trade);
                _collision.Cylinder(jar, Vector3.up, 0.16f, 0.16f, 0.85f, 5);
                _collision.Cylinder(basket, Vector3.up, 0.3f, 0.3f, 0.5f, 5);
            });
        }

        // ------------------------------------------------------------------ things

        /// <summary>A pot-bellied jar with a neck.</summary>
        private void Jar(Vector3 foot, float tall, float light = 1f)
        {
            MeshBuilder clay = Mesh(Part.Plaster);
            Color before = clay.Tint;
            clay.Tint = Any(new Color(0.70f, 0.38f, 0.24f), new Color(0.78f, 0.52f, 0.34f), new Color(0.40f, 0.24f, 0.18f)) * light;
            float r = tall * 0.36f;
            clay.Lathe(foot, new[] { new Vector2(r * 0.55f, 0f), new Vector2(r, tall * 0.42f), new Vector2(r * 0.86f, tall * 0.68f), new Vector2(r * 0.4f, tall * 0.82f), new Vector2(r * 0.56f, tall) }, 7);
            clay.Tint = before;
        }

        /// <summary>A flat dish or a small box of something dear.</summary>
        private void Vessel(Vector3 foot, float radius)
        {
            MeshBuilder metal = Mesh(Chance(0.5f) ? Part.Bronze : Part.Plaster);
            Color before = metal.Tint;
            metal.Tint = Color.white * 0.8f;
            metal.Lathe(foot, new[] { new Vector2(radius * 0.4f, 0f), new Vector2(radius * 0.9f, radius * 0.35f), new Vector2(radius, radius * 0.6f), new Vector2(radius * 0.82f, radius * 0.58f), new Vector2(0.01f, radius * 0.2f) }, 9);
            metal.Tint = before;
        }

        /// <summary>A shallow basket heaped with fruit.</summary>
        private void Heap(Vector3 foot, float radius, Color fruit)
        {
            MeshBuilder wicker = Mesh(Part.Wood), pile = Mesh(Part.Plaster);
            wicker.Tint = new Color(0.92f, 0.76f, 0.50f);
            wicker.Lathe(foot, new[] { new Vector2(radius * 0.75f, 0f), new Vector2(radius, radius * 0.6f), new Vector2(radius * 0.9f, radius * 0.6f) }, 9);
            wicker.Tint = Color.white;
            Color before = pile.Tint;
            for (int i = 0; i < 7; i++)
            {
                float a = i * 1.05f, off = i == 6 ? 0f : radius * 0.55f;
                pile.Tint = fruit * Next(0.82f, 1.15f);
                pile.Ellipsoid(foot + new Vector3(Mathf.Cos(a) * off, radius * (i == 6 ? 0.95f : 0.66f), Mathf.Sin(a) * off), Vector3.one * (radius * 0.34f), 3, 6);
            }

            pile.Tint = before;
        }

        private void Loaves(Vector3 foot)
        {
            MeshBuilder bread = Mesh(Part.Plaster);
            Color before = bread.Tint;
            for (int i = 0; i < 3; i++)
            {
                bread.Tint = new Color(0.78f, 0.52f, 0.27f) * Next(0.8f, 1.1f);
                bread.Ellipsoid(foot + new Vector3(Next(-0.05f, 0.05f), 0.05f + i * 0.075f, Next(-0.05f, 0.05f)), new Vector3(0.17f - i * 0.02f, 0.06f, 0.17f - i * 0.02f), 3, 8);
            }

            bread.Tint = before;
        }

        /// <summary>Folded cloth, piece on piece.</summary>
        private void Bolts(Vector3 foot, Bay bay)
        {
            for (int i = 0; i < 3; i++)
            {
                MeshBuilder cloth = Mesh(Any(Part.Cloth, Part.ClothOchre, Part.ClothLight));
                cloth.Tint = Any(Color.white, new Color(0.6f, 0.5f, 1.1f), new Color(0.7f, 0.9f, 0.7f)) * Next(0.8f, 1.05f);
                cloth.Box(foot + Vector3.up * (0.06f + i * 0.11f), new Vector3(0.52f, 0.1f, 0.38f), bay.FacingOut * Quaternion.Euler(0f, Next(-7f, 7f), 0f));
                cloth.Tint = Color.white;
            }
        }

        /// <summary>A bunch of something that hangs from a beam: herbs, onions, sausages.</summary>
        private void Hang(Vector3 top, Bay bay)
        {
            MeshBuilder bunch = Mesh(Part.Plaster);
            Color before = bunch.Tint;
            bunch.Tint = Any(new Color(0.42f, 0.50f, 0.24f), new Color(0.74f, 0.56f, 0.34f), new Color(0.52f, 0.22f, 0.16f)) * Next(0.7f, 1f);
            float tall = Next(0.28f, 0.42f);
            bunch.Lathe(top + Vector3.down * tall, new[] { new Vector2(0.02f, 0f), new Vector2(0.085f, tall * 0.3f), new Vector2(0.05f, tall * 0.7f), new Vector2(0.012f, tall) }, 6);
            bunch.Tint = before;
        }

        /// <summary>A tall two-handled jar, leaning or in a stand.</summary>
        private void Amphora(Vector3 foot, float tall)
        {
            MeshBuilder clay = Mesh(Part.Plaster);
            Color before = clay.Tint;
            clay.Tint = new Color(0.80f, 0.54f, 0.36f) * Next(0.8f, 1.1f);
            float r = tall * 0.17f;
            clay.Lathe(foot, new[] { new Vector2(r * 0.3f, 0f), new Vector2(r * 0.62f, tall * 0.14f), new Vector2(r, tall * 0.5f), new Vector2(r * 0.86f, tall * 0.68f), new Vector2(r * 0.38f, tall * 0.78f), new Vector2(r * 0.36f, tall * 0.95f), new Vector2(r * 0.5f, tall) }, 9);
            foreach (float s in new[] { -1f, 1f })
            {
                Vector3 low = foot + new Vector3(s * r * 0.8f, tall * 0.68f, 0f), bend = foot + new Vector3(s * r * 0.95f, tall * 0.9f, 0f), high = foot + new Vector3(s * r * 0.36f, tall * 0.93f, 0f);
                clay.Cylinder(low, bend - low, tall * 0.018f, tall * 0.018f, Vector3.Distance(low, bend), 5, caps: false);
                clay.Cylinder(bend, high - bend, tall * 0.018f, tall * 0.018f, Vector3.Distance(high, bend), 5, caps: false);
            }

            clay.Tint = before;
        }

        private void Basket(Vector3 foot, float radius, int trade)
        {
            MeshBuilder wicker = Mesh(Part.Wood);
            wicker.Tint = new Color(0.90f, 0.74f, 0.48f) * Next(0.8f, 1.05f);
            wicker.Lathe(foot, new[] { new Vector2(radius * 0.7f, 0f), new Vector2(radius, radius * 1.3f), new Vector2(radius * 1.04f, radius * 1.4f), new Vector2(radius * 0.9f, radius * 1.4f), new Vector2(radius * 0.8f, radius * 1.05f) }, 11);
            wicker.Tint = Color.white;
            Heap(foot + Vector3.up * radius * 0.8f, radius * 0.82f, trade == 2 ? new Color(0.78f, 0.52f, 0.27f) : Any(new Color(0.80f, 0.34f, 0.14f), new Color(0.44f, 0.60f, 0.22f), new Color(0.88f, 0.76f, 0.44f)));
        }

        /// <summary>Crates, sacks and a jar or two.</summary>
        private void Crates(Vector3 at, float yaw)
        {
            Quaternion turn = Quaternion.Euler(0f, yaw, 0f);
            MeshBuilder wood = Mesh(Part.Wood), sack = Mesh(Part.ClothLight);
            wood.Tint = OldOak * 1.1f;
            wood.Box(at + turn * new Vector3(0f, 0.3f, 0f), new Vector3(0.8f, 0.6f, 0.6f), turn);
            wood.Box(at + turn * new Vector3(0.1f, 0.82f, 0f), new Vector3(0.6f, 0.44f, 0.5f), turn * Quaternion.Euler(0f, 14f, 0f));
            wood.Tint = Color.white;
            foreach (Vector3 p in new[] { new Vector3(0.78f, 0f, 0.1f), new Vector3(0.62f, 0f, -0.55f), new Vector3(0.75f, 0.42f, -0.18f) })
            {
                sack.Tint = new Color(0.78f, 0.68f, 0.52f) * Next(0.85f, 1.1f);
                sack.Ellipsoid(at + turn * (p + Vector3.up * 0.24f), new Vector3(0.34f, 0.27f, 0.28f), 5, 8);
            }

            sack.Tint = Color.white;
            Amphora(at + turn * new Vector3(-0.68f, 0f, 0.1f), 0.9f);
            _collision.Box(at + turn * new Vector3(0.2f, 0.5f, -0.1f), new Vector3(1.9f, 1f, 1f), turn);
        }

        /// <summary>A two-wheeled cart, its shaft on the ground, along +Z of its turn.</summary>
        private void Cart(Vector3 at, Quaternion turn, bool loaded)
        {
            _collision.Box(at + Vector3.up * 0.8f, new Vector3(1.9f, 1.6f, 3f), turn);
            CartBody(Mesh(Part.Wood), Mesh(Part.Iron), at, turn * Quaternion.Euler(6f, 0f, 0f));
            foreach (float s in new[] { -1f, 1f })
            {
                Wheel(Mesh(Part.Wood), Mesh(Part.Iron), at + turn * new Vector3(s * 0.92f, 0.62f, 0f), turn);
            }

            if (loaded)
            {
                for (int i = 0; i < 6; i++)
                {
                    MeshBuilder sack = Mesh(Part.ClothLight);
                    sack.Tint = new Color(0.76f, 0.66f, 0.50f) * Next(0.85f, 1.1f);
                    sack.Ellipsoid(at + turn * new Vector3((i % 2 - 0.5f) * 0.75f, 1.12f + (i / 4) * 0.32f, (i % 4 / 2 - 0.5f) * 0.9f), new Vector3(0.4f, 0.24f, 0.46f), 5, 8);
                    sack.Tint = Color.white;
                }
            }
        }

        private static void CartBody(MeshBuilder wood, MeshBuilder iron, Vector3 at, Quaternion turn)
        {
            wood.Tint = OldOak * 1.05f;
            wood.Box(at + turn * new Vector3(0f, 0.84f, 0f), new Vector3(1.5f, 0.09f, 2.5f), turn);
            foreach (float s in new[] { -1f, 1f })
            {
                wood.Box(at + turn * new Vector3(s * 0.74f, 1.2f, 0f), new Vector3(0.06f, 0.1f, 2.5f), turn);
                wood.Box(at + turn * new Vector3(s * 0.74f, 1.45f, 0f), new Vector3(0.06f, 0.1f, 2.5f), turn);
                for (int i = 0; i < 5; i++)
                {
                    wood.Box(at + turn * new Vector3(s * 0.74f, 1.17f, -1.15f + i * 0.575f), new Vector3(0.07f, 0.65f, 0.07f), turn);
                }
            }

            wood.Box(at + turn * new Vector3(0f, 1.17f, -1.22f), new Vector3(1.5f, 0.6f, 0.05f), turn);
            wood.Box(at + turn * new Vector3(0f, 0.75f, 2.35f), new Vector3(0.1f, 0.1f, 2.6f), turn);
            iron.Box(at + turn * new Vector3(0f, 0.68f, 0f), new Vector3(1.9f, 0.09f, 0.09f), turn);
            wood.Tint = Color.white;
        }

        private static void Wheel(MeshBuilder wood, MeshBuilder iron, Vector3 hub, Quaternion turn)
        {
            const int rim = 14;
            const float r = 0.6f;
            wood.Tint = OldOak * 0.95f;
            for (int i = 0; i < rim; i++)
            {
                float a = i * Mathf.PI * 2f / rim, b = (i + 1) * Mathf.PI * 2f / rim;
                Vector3 p = new Vector3(0f, Mathf.Sin(a), Mathf.Cos(a)) * r, q = new Vector3(0f, Mathf.Sin(b), Mathf.Cos(b)) * r;
                Quaternion lie = turn * Quaternion.LookRotation(q - p, (p + q).normalized);
                wood.Box(hub + turn * ((p + q) * 0.5f * 0.94f), new Vector3(0.09f, 0.1f, Vector3.Distance(p, q)), lie);
                iron.Box(hub + turn * ((p + q) * 0.5f * 1.02f), new Vector3(0.075f, 0.022f, Vector3.Distance(p, q) * 1.03f), lie);
                if (i % 2 == 0)
                {
                    wood.Box(hub + turn * (p * 0.5f), new Vector3(0.05f, 0.06f, r * 0.9f), turn * Quaternion.LookRotation(p));
                }
            }

            wood.Cylinder(hub - turn * Vector3.right * 0.13f, turn * Vector3.right, 0.11f, 0.11f, 0.26f, 8);
            wood.Tint = Color.white;
        }

        /// <summary>A statue on what has been built for it; an object of its own, for its mesh is not ours to take apart.</summary>
        private void Figure(Mesh figure, Part part, Vector3 foot, Quaternion turn, float tall, bool mirror)
        {
            _lot.Figures.Add((figure, part, foot, turn, tall, mirror)); // whether there is one, Show asks: not on this thread
        }
    }
}
