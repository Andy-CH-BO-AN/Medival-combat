using System;
using System.Collections.Generic;
using UnityEngine;
using C = MedievalCombat.Arena.RomanCityLayout;
using L = MedievalCombat.Arena.ColosseumLayout;

namespace MedievalCombat.Arena
{
    /// <summary>
    /// What lies outside the city wall: roads, the river with its bridge, the aqueduct, farms among their fields
    /// and vineyards, woods on the hills. It is only looked at, unless the country is open
    /// (<c>Colosseum.OpenCountry</c>). Also the trees, in the town too.
    /// </summary>
    public sealed partial class Colosseum
    {
        private enum Growth
        {
            /// <summary>Broad and shady.</summary>
            Oak,
            Fig,
            Cypress,
            /// <summary>An umbrella pine: a bare trunk and a flat crown.</summary>
            Pine,
            Bush,
        }

        /// <summary>A tree as it is copied into the mesh of its lot.</summary>
        private sealed class Sapling
        {
            public Vector3[] Points, Normals;
            public Vector2[] Uvs;
            public Color32[] Colours;
            public int[] Corners;

            public static Sapling From(Mesh mesh)
            {
                var it = new Sapling { Points = mesh.vertices, Normals = mesh.normals, Uvs = mesh.uv, Colours = mesh.colors32, Corners = mesh.triangles };
                DestroyAsset(mesh);
                return it;
            }

            public void Plant(TownMesh into, Vector3 at, Quaternion turn, Vector3 size, float tint, float dim)
            {
                int first = into.VertexCount;
                for (int i = 0; i < Points.Length; i++)
                {
                    Color32 c = Colours.Length > i ? Colours[i] : new Color32(128, 128, 128, 255);
                    c.r = (byte)Mathf.Clamp(c.r + tint * 255f, 0f, 255f);
                    c.g = (byte)Mathf.Clamp(c.g * dim, 0f, 255f);
                    into.Vertex(at + turn * Vector3.Scale(Points[i], size), turn * Normals[i], Uvs[i], c);
                }

                for (int i = 0; i < Corners.Length; i += 3)
                {
                    into.Triangle(first + Corners[i], first + Corners[i + 1], first + Corners[i + 2]);
                }
            }
        }

        private const int TreeVariants = 2;
        private static readonly Dictionary<int, (Sapling wood, Sapling leaves)> Saplings = new Dictionary<int, (Sapling, Sapling)>();

        private static (Sapling wood, Sapling leaves) SaplingOf(Growth kind, int variant, int level)
        {
            int key = (int)kind * 100 + variant * 10 + level;
            if (Saplings.TryGetValue(key, out (Sapling, Sapling) known))
            {
                return known;
            }

            (Sapling wood, Sapling leaves) made;
            switch (kind)
            {
                case Growth.Cypress:
                    made = Cypress(variant, level);
                    break;
                case Growth.Pine:
                    made = Pine(variant, level);
                    break;
                default:
                    TownTreeMesh.Build(kind == Growth.Bush ? TownTreeMesh.Kind.Bush : TownTreeMesh.Kind.Oak, 700 + variant * 31, level, out Mesh wood, out Mesh leaves);
                    made = (kind == Growth.Bush ? null : Sapling.From(wood), Sapling.From(leaves));
                    if (kind == Growth.Bush)
                    {
                        DestroyAsset(wood);
                    }

                    break;
            }

            return Saplings[key] = made;
        }

        /// <summary>One of each, made beforehand: that takes meshes, and those only this thread can make.</summary>
        private static IEnumerable<bool> GrowSaplings()
        {
            foreach (Growth kind in (Growth[])Enum.GetValues(typeof(Growth)))
            {
                for (int variant = 0; variant < TreeVariants; variant++)
                {
                    for (int level = 1; level <= 2; level++)
                    {
                        SaplingOf(kind, variant, level);
                        yield return true;
                    }
                }
            }
        }

        /// <summary>A tree in the lot being drawn: with its twigs near by, a rough one from afar.</summary>
        private void Tree(Growth kind, Vector3 at, float scale)
        {
            int variant = _luck.Next(TreeVariants);
            Quaternion turn = Quaternion.Euler(0f, Next(0f, 360f), 0f);
            float tint = Next(-0.12f, 0.12f), tall = scale * Next(0.92f, 1.12f);
            For(Detail.Near, () => Plant(kind, variant, 1, at, turn, new Vector3(scale, tall, scale), tint));
            For(Detail.Far, () => Plant(kind, variant, 2, at, turn, new Vector3(scale, tall, scale), tint));
        }

        /// <summary>A tree in the country: a rough one, unless one can go up to it. On the way of riders there is none.</summary>
        private void FarTree(Growth kind, Vector3 at, float scale)
        {
            (int variant, float yaw, float tall, float tint) = (_luck.Next(TreeVariants), Next(0f, 360f), Next(0.9f, 1.15f), Next(-0.14f, 0.14f));
            if (_elsewhere)
            {
                return; // it stands in another piece of the country
            }

            if (CountryOpen)
            {
                PlantInTheOpen(kind, variant, at, Quaternion.Euler(0f, yaw, 0f), new Vector3(scale, scale * tall, scale), tint);
            }
            else if (!OnTheRoads(at, 1.5f))
            {
                Plant(kind, variant, 2, at, Quaternion.Euler(0f, yaw, 0f), new Vector3(scale, scale * tall, scale), tint);
            }
        }

        private void Plant(Growth kind, int variant, int level, Vector3 at, Quaternion turn, Vector3 size, float tint)
        {
            (Sapling wood, Sapling leaves) = SaplingOf(kind, variant, level);
            wood?.Plant(Grown(Part.Bark), at, turn, size, 0f, 1f);
            // The rough crown has fewer and larger twigs farther in: a little larger, it looks as big as the fine one.
            leaves.Plant(Grown(kind == Growth.Cypress ? Part.Needles : Part.Leaves), at, turn, level == 2 ? size * 1.07f : size, tint, kind == Growth.Pine ? 0.78f : 1f);
        }

        /// <summary>A sheet of twigs: a card with its middle bent forward, so that it does not vanish from the side.</summary>
        private static void Spray(TownMesh into, Vector3 root, Vector3 right, Vector3 up, Vector3 normal, float tint, float light, Vector2 uv, float uvSize)
        {
            var colour = new Color(tint, light, 0f, 0.6f);
            int a = into.Vertex(root - right, normal, uv, colour);
            into.Vertex(root + right, normal, uv + new Vector2(uvSize, 0f), colour);
            into.Vertex(root + right + up, normal, uv + new Vector2(uvSize, uvSize), colour);
            into.Vertex(root - right + up, normal, uv + new Vector2(0f, uvSize), colour);
            into.Triangle(a, a + 1, a + 2);
            into.Triangle(a, a + 2, a + 3);
        }

        /// <summary>The cypress: a dark flame ten metres high, its twigs all pointing up.</summary>
        private static (Sapling, Sapling) Cypress(int variant, int level)
        {
            var random = new System.Random(71 + variant);
            float Rnd(float a, float b) => a + (float)random.NextDouble() * (b - a);
            var trunk = new TownMesh();
            var wood = new MeshBuilder { Vary = new System.Random(71) };
            wood.Cylinder(Vector3.zero, Vector3.up, 0.2f, 0.06f, 6f, level < 2 ? 7 : 4, caps: false);
            var leaves = new TownMesh();
            int tiers = level < 2 ? 15 : 6, around = level < 2 ? 8 : 4;
            for (int t = 0; t < tiers; t++)
            {
                float f = t / (float)(tiers - 1), y = Mathf.Lerp(0.35f, 8.6f, f);
                float radius = 1.0f * Mathf.Pow(Mathf.Sin(Mathf.Pow(Mathf.Lerp(0.1f, 0.98f, f), 0.62f) * Mathf.PI), 0.75f);
                for (int i = 0; i < around; i++)
                {
                    float a = (i + t * 0.41f + Rnd(-0.2f, 0.2f)) * Mathf.PI * 2f / around;
                    var way = new Vector3(Mathf.Cos(a), 0f, Mathf.Sin(a));
                    var right = new Vector3(-way.z, 0f, way.x);
                    float tall = (level < 2 ? 1.7f : 2.9f) * Rnd(0.85f, 1.2f), half = Mathf.Max(0.2f, radius) * (level < 2 ? 0.62f : 0.95f);
                    right = (right + way * Rnd(-0.35f, 0.35f)).normalized * half;
                    Vector3 up = (Vector3.up + way * Rnd(-0.05f, 0.12f)).normalized * tall;
                    Spray(leaves, way * (radius * Rnd(0.55f, 0.85f)) + Vector3.up * y, right, up, (way + Vector3.up * 0.25f).normalized, 0.42f + Rnd(-0.1f, 0.1f), Mathf.Lerp(0.5f, 0.95f, f) * Rnd(0.85f, 1f), Vector2.zero, 1f);
                }
            }

            return (Sapling.From(wood.ToMesh("Rome_Cypress", tangents: false)), Sapling.From(leaves.ToMesh("Rome_CypressLeaves")));
        }

        /// <summary>The umbrella pine of Rome: a bare leaning trunk that forks high up under a flat, dense crown.</summary>
        private static (Sapling, Sapling) Pine(int variant, int level)
        {
            var random = new System.Random(171 + variant);
            float Rnd(float a, float b) => a + (float)random.NextDouble() * (b - a);
            var wood = new MeshBuilder { Vary = new System.Random(71) };
            var leaves = new TownMesh();
            Vector3 fork = new Vector3(Rnd(-0.5f, 0.5f), 6.4f, Rnd(-0.5f, 0.5f));
            wood.Cylinder(Vector3.zero, fork, 0.34f, 0.2f, fork.magnitude, level < 2 ? 8 : 4, caps: false);
            int lobes = level < 2 ? 9 : 6, cards = level < 2 ? 26 : 7;
            for (int i = 0; i < lobes; i++)
            {
                float a = i * 2.4f, off = i == 0 ? 0f : 2.6f * Mathf.Sqrt(i / (float)lobes) + 0.6f;
                Vector3 lobe = fork + new Vector3(Mathf.Cos(a) * off, 2.9f - off * 0.16f + Rnd(-0.2f, 0.2f), Mathf.Sin(a) * off);
                if (level < 2)
                {
                    wood.Cylinder(fork, lobe - fork, 0.11f, 0.03f, Vector3.Distance(lobe, fork), 5, caps: false);
                }

                for (int k = 0; k < cards; k++)
                {
                    float b = k * 2.4f + Rnd(0f, 0.8f), high = Mathf.Lerp(-0.45f, 1f, (k + 0.5f) / cards), flat = Mathf.Sqrt(Mathf.Max(0.05f, 1f - high * high));
                    var skin = new Vector3(Mathf.Cos(b) * flat, high, Mathf.Sin(b) * flat);
                    float half = (level < 2 ? 0.62f : 1.15f) * Rnd(0.8f, 1.2f);
                    Vector3 up = (skin + Vector3.up * 0.7f + new Vector3(Rnd(-0.4f, 0.4f), 0f, Rnd(-0.4f, 0.4f))).normalized;
                    Vector3 right = Vector3.Cross(up, new Vector3(Rnd(-1f, 1f), Rnd(-0.3f, 0.3f), Rnd(-1f, 1f))).normalized * half;
                    int cell = random.Next(4);
                    Spray(leaves, lobe + Vector3.Scale(skin, new Vector3(1.35f, 0.62f, 1.35f)) * 0.8f - up * half, right, up * half * 2f, (skin + Vector3.up * 0.6f).normalized,
                        0.36f + Rnd(-0.12f, 0.12f), Mathf.Lerp(0.42f, 1f, (high + 0.45f) / 1.45f), new Vector2(cell % 2 * 0.5f, cell / 2 * 0.5f), 0.5f);
                }
            }

            return (Sapling.From(wood.ToMesh("Rome_Pine", tangents: false)), Sapling.From(leaves.ToMesh("Rome_PineLeaves")));
        }

        // ------------------------------------------------------------------ lots

        private IEnumerable<(string name, Action build)> CountryLots()
        {
            yield return ("Roads", BuildRoads);
            yield return ("River", BuildRiver);
            yield return ("Aqueduct", BuildAqueduct);
            if (CountryOpen)
            {
                foreach ((string, Action) piece in Pieces())
                {
                    yield return piece;
                }

                yield break;
            }

            for (int i = 0; i < 4; i++)
            {
                int quarter = i;
                yield return ("Farms" + i + new string('.', i), () => BuildFarms(quarter));
                yield return ("Woods" + i + new string(',', i), () => BuildWoods(quarter));
            }
        }

        private static Vector3 OnLand(float x, float z, float above = 0f) => new Vector3(x, C.Height(x, z) + above, z);

        /// <summary>Earth roads that follow the land, a little above it.</summary>
        private void BuildRoads()
        {
            foreach (Vector2[] road in C.Roads)
            {
                var way = new List<Vector2>();
                for (int i = 0; i < road.Length - 1; i++)
                {
                    int pieces = Mathf.Max(1, Mathf.CeilToInt((road[i + 1] - road[i]).magnitude / 9f));
                    for (int k = 0; k < pieces; k++)
                    {
                        way.Add(C.Bend(road, i + k / (float)pieces));
                    }
                }

                way.Add(road[road.Length - 1]);
                Ribbon(way, 3.6f, i => new Color(0.92f, 0f, 0f, 0.35f), 0.14f);
            }
        }

        /// <summary>A strip over the land, its edges frayed into the grass.</summary>
        private void Ribbon(List<Vector2> way, float half, Func<int, Color> colour, float above)
        {
            TownMesh ground = Grown(Part.Grass);
            int first = ground.VertexCount;
            Vector3[] now = new Vector3[4], before = new Vector3[4];
            for (int i = 0; i < way.Count; i++)
            {
                Vector2 along = (way[Mathf.Min(way.Count - 1, i + 1)] - way[Mathf.Max(0, i - 1)]).normalized;
                var side = new Vector2(along.y, -along.x);
                for (int k = 0; k < 4; k++)
                {
                    float off = (k == 0 ? -1.6f : k == 1 ? -1f : k == 2 ? 1f : 1.6f) * half * (0.9f + 0.2f * Mathf.PerlinNoise(way[i].x * 0.13f, way[i].y * 0.13f + k * 7f));
                    Vector2 p = way[i] + side * off;
                    bool edge = k == 0 || k == 3;
                    now[k] = OnLand(p.x, p.y, edge ? -0.25f : above);
                    ground.Vertex(now[k], Vector3.up, p, colour(i));
                }

                if (i > 0)
                {
                    int b = first + (i - 1) * 4;
                    for (int k = 0; k < 3; k++)
                    {
                        ground.Triangle(b + k, b + k + 4, b + k + 5);
                        ground.Triangle(b + k, b + k + 5, b + k + 1);
                        if (CountryOpen || OnTheRoads(now[k], 4f))
                        {
                            _collision.Triangle(before[k], now[k], now[k + 1], Vector3.up);
                            _collision.Triangle(before[k], now[k + 1], before[k + 1], Vector3.up);
                        }
                    }
                }

                (now, before) = (before, now);
            }
        }

        private static List<Vector2> AlongTheRiver()
        {
            var way = new List<Vector2>();
            for (int i = 0; i < C.River.Length - 1; i++)
            {
                for (int k = 0; k < 10; k++)
                {
                    way.Add(Vector2.Lerp(C.River[i], C.River[i + 1], k / 10f));
                }
            }

            way.Add(C.River[C.River.Length - 1]);
            return way;
        }

        private void BuildRiver()
        {
            MeshBuilder water = Mesh(Part.Water);
            List<Vector2> way = AlongTheRiver();
            for (int i = 0; i < way.Count - 1; i++)
            {
                Vector3 Edge(int k, float s)
                {
                    Vector2 along = (way[Mathf.Min(way.Count - 1, k + 1)] - way[Mathf.Max(0, k - 1)]).normalized, p = way[k] + new Vector2(along.y, -along.x) * (s * (C.RiverHalf + 3f));
                    return new Vector3(p.x, C.RiverLevel, p.y);
                }

                Level(water, Edge(i, -1f), Edge(i, 1f), Edge(i + 1, 1f), Edge(i + 1, -1f), Vector3.up);
            }

            // Where the western road crosses, a bridge of three arches.
            Bridge(C.Crossing.at, C.Crossing.way);
            if (CountryOpen)
            {
                Ford(way);
            }
            else
            {
                Willows(way);
            }
        }

        /// <summary>Willows and reeds along the water.</summary>
        private void Willows(List<Vector2> way)
        {
            for (int i = 6; i < way.Count - 12; i++)
            {
                if ((way[i] - new Vector2(0f, 0f)).magnitude > 520f)
                {
                    continue;
                }

                foreach (float s in new[] { -1f, 1f })
                {
                    Vector2 along = (way[i + 1] - way[i]).normalized, p = way[i] + new Vector2(along.y, -along.x) * (s * (C.RiverHalf + Next(5f, 13f))) + along * Next(-6f, 6f);
                    if (Chance(0.6f))
                    {
                        _elsewhere = !IsHere(p);
                        FarTree(Chance(0.5f) ? Growth.Fig : Growth.Bush, OnLand(p.x, p.y, -0.1f), Next(0.6f, 1.1f));
                        _elsewhere = false;
                    }
                }
            }
        }

        private void Bridge(Vector2 at, Vector2 way)
        {
            const float length = C.BridgeLength, half = C.BridgeHalf, rise = C.BridgeRise;
            var along = new Vector3(way.x, 0f, way.y);
            var side = new Vector3(along.z, 0f, -along.x);
            var foot = new Vector3(at.x, 0f, at.y) - along * (length * 0.5f);
            MeshBuilder stone = Mesh(Part.Facade), trim = Mesh(Part.Trim);
            stone.Tint = Tufa * 1.1f;
            var arches = new List<Hole> { new Hole(12f, 9f, -9f, -3.2f, 3.6f), new Hole(29f, 12f, -9f, -3.2f, 4.9f), new Hole(46f, 9f, -9f, -3.2f, 3.6f) };
            // An arch, and before each end a ramp that runs down into the land, however low that lies there.
            float Top(float x) => x < 0f || x > length ? C.BridgeEnd - (x < 0f ? -x : x - length) * 0.2f : C.BridgeEnd + rise * (1f - Mathf.Pow(Mathf.Abs(x / length * 2f - 1f), 2f));
            foreach (float s in new[] { -1f, 1f })
            {
                var face = new Bay(foot + side * (s * half), along, side * -s);
                Panel(stone, face, 0f, length, -9f, 0.2f, arches, steps: 10);
                foreach (Hole arch in arches)
                {
                    ArchStones(trim, new Bay(face.At(arch.X, 0f, 0f), face.Along, face.Out), arch.Arch, 0f, 0.15f, 0.7f, 15, jambs: false);
                }

                for (int i = 0; i < 12; i++)
                {
                    float x0 = length * i / 12f, x1 = length * (i + 1) / 12f;
                    stone.Slab(face.At(x0, 0.2f, 0f), face.At(x1, 0.2f, 0f), face.At(x1, Top(x1) + 1f, 0f), face.At(x0, Top(x0) + 1f, 0f), -face.Out, new Vector2(x0, 0f), new Vector2(x1, 0f), new Vector2(x1, Top(x1) + 1f), new Vector2(x0, Top(x0) + 1f));
                    stone.Quad(face.At(x0, Top(x0), 0.4f), face.At(x1, Top(x1), 0.4f), face.At(x1, Top(x1) + 1f, 0.4f), face.At(x0, Top(x0) + 1f, 0.4f), face.Out);
                    trim.Block(face.At(x0, Top(x0) + 1f, -0.06f), face.At(x1, Top(x1) + 1f, -0.06f), face.At(x1, Top(x1) + 1f, 0.46f), face.At(x0, Top(x0) + 1f, 0.46f),
                        face.At(x0, Top(x0) + 1.16f, -0.06f), face.At(x1, Top(x1) + 1.16f, -0.06f), face.At(x1, Top(x1) + 1.16f, 0.46f), face.At(x0, Top(x0) + 1.16f, 0.46f));
                }

                foreach (float x in new[] { 20f, 38f }) // cutwaters
                {
                    stone.Block(face.At(x - 1.6f, -9f, 0f), face.At(x + 1.6f, -9f, 0f), face.At(x, -9f, -2.2f), face.At(x, -9f, -2.2f),
                        face.At(x - 1.6f, -0.6f, 0f), face.At(x + 1.6f, -0.6f, 0f), face.At(x, -0.6f, -2.2f), face.At(x, -0.6f, -2.2f));
                }
            }

            stone.Tint = Tufa * 0.7f;
            foreach (Hole arch in arches)
            {
                var here = new Bay(foot + along * arch.X - side * half, along, side);
                Passage(stone, here, arch.Arch, 0f, half * 2f, 8);
            }

            stone.Tint = Color.white;
            MeshBuilder road = Mesh(Part.Road);
            road.Tint = new Color(1.3f, 1.2f, 1.05f);
            const int ramp = 3;
            for (int i = -ramp; i < 12 + ramp; i++)
            {
                float x0 = length * i / 12f, x1 = length * (i + 1) / 12f;
                Vector3 a = foot + along * x0 + Vector3.up * Top(x0), b = foot + along * x1 + Vector3.up * Top(x1);
                road.Slab(a - side * half, a + side * half, b + side * half, b - side * half, Vector3.up, new Vector2(-half, x0), new Vector2(half, x0), new Vector2(half, x1), new Vector2(-half, x1));
                if (i < 0 || i >= 12)
                {
                    stone.Tint = Tufa * 0.9f;
                    foreach (float s in new[] { -1f, 1f })
                    {
                        Vector3 p = a + side * (s * half), q = b + side * (s * half);
                        stone.Quad(p + Vector3.down * 4f, q + Vector3.down * 4f, q, p, side * s);
                    }

                    stone.Tint = Color.white;
                }

                if (roadsOpen)
                {
                    _collision.Quad(a - side * half, a + side * half, b + side * half, b - side * half, Vector3.up);
                }
            }

            road.Tint = Color.white;
            if (CountryOpen) // else unseen walls keep everybody on it
            {
                Stop(new Bay(foot - side * half, along, side), 0f, length, -9f, 0.2f, half * 2f, arches);
                for (int i = -ramp; i < 12 + ramp; i++)
                {
                    float x0 = length * i / 12f, x1 = length * (i + 1) / 12f, low = i < 0 || i >= 12 ? -4f : 0f;
                    Vector3 On(float x, float across, float y) => foot + along * x + side * across + Vector3.up * y;
                    void Mass(float s0, float s1, float under0, float under1, float over) => _collision.Block(
                        On(x0, s0, under0), On(x1, s0, under1), On(x1, s1, under1), On(x0, s1, under0), On(x0, s0, Top(x0) + over), On(x1, s0, Top(x1) + over), On(x1, s1, Top(x1) + over), On(x0, s1, Top(x0) + over));
                    Mass(-half, half, low < 0f ? Top(x0) + low : 0.2f, low < 0f ? Top(x1) + low : 0.2f, 0f);
                    if (low == 0f)
                    {
                        Mass(half - 0.4f, half, Top(x0), Top(x1), 1.16f);
                        Mass(-half, -half + 0.4f, Top(x0), Top(x1), 1.16f);
                    }
                }
            }
        }

        /// <summary>Two rows of arches from the northern hills into the town, the water in a channel on top.</summary>
        private void BuildAqueduct()
        {
            const float span = 8f, pier = 1.9f, half = 1.45f, middle = 9.2f;
            var way = new Vector3(C.AqueductWay.x, 0f, C.AqueductWay.y).normalized;
            var side = new Vector3(way.z, 0f, -way.x);
            // It starts inside the back of the nymphaeum, so far along that the middle of an arch stands over the city wall.
            Vector3 foot = new Vector3(C.AqueductEnd.x, 0f, C.AqueductEnd.y) + way * 1.4f;
            MeshBuilder stone = Mesh(Part.Facade), brick = Mesh(Part.Brick);
            int count = Mathf.RoundToInt(C.AqueductLength / span);
            for (int i = 0; i < count; i++)
            {
                Vector3 at = foot + way * (span * i);
                float land = Mathf.Min(C.Height(at.x, at.z), C.Height(at.x + way.x * span, at.z + way.z * span)) - 1f;
                if (land > C.AqueductTop - 1.5f)
                {
                    break; // the hill has come up to it: from here the channel runs in the ground
                }

                float open = span - pier;
                Vector3 mid = at + way * (span * 0.5f);
                C.Locate(mid.x, mid.z, out _, out float off);
                bool overWall = Mathf.Abs(off - C.WallD) < span * 0.5f; // one tall arch: the wall and its walk go through below
                stone.Tint = Tufa * (0.96f + 0.1f * ((i * 7) % 5) / 5f);
                var lower = new List<Hole>();
                var upper = new List<Hole>();
                if (land < middle - 5.6f && !overWall)
                {
                    lower.Add(new Hole(span * 0.5f, open, land, middle - open * 0.5f - 0.7f, open * 0.5f));
                }

                if (land < C.AqueductTop - 6f)
                {
                    float sill = overWall ? land : Mathf.Max(middle, land);
                    upper.Add(new Hole(span * 0.5f, open + 0.4f, sill, C.AqueductTop - 1.9f - (open + 0.4f) * 0.5f, (open + 0.4f) * 0.5f));
                }

                foreach (float s in new[] { -1f, 1f })
                {
                    // At the bend of the row above the wall draws in a little.
                    var low = new Bay(at + side * (s * (overWall ? half : half + 0.25f)), way, side * -s);
                    var up = new Bay(at + side * (s * half), way, side * -s);
                    Panel(stone, low, 0f, span, land, middle, overWall ? upper : lower);
                    Panel(stone, up, 0f, span, middle, C.AqueductTop, upper);
                    foreach (float x in overWall ? new[] { 0f, span } : new float[0]) // its neighbours are broader below
                    {
                        stone.Quad(up.At(x, land, 0f), up.At(x, land, -0.25f), up.At(x, middle, -0.25f), up.At(x, middle, 0f), way * (x > 0f ? -1f : 1f));
                    }

                    if (!overWall)
                    {
                        stone.Box(low.At(span * 0.5f, middle, 0f), new Vector3(span, 0.35f, 0.5f), low.FacingOut);
                    }

                    stone.Box(up.At(span * 0.5f, C.AqueductTop - 1.35f, 0f), new Vector3(span, 0.3f, 0.4f), low.FacingOut);
                    stone.Box(up.At(span * 0.5f, C.AqueductTop, 0.1f), new Vector3(span, 0.25f, 0.55f), low.FacingOut);
                }

                if (CountryOpen || off < C.WalkD + span) // as far as anybody can come
                {
                    var solid = new Bay(at - side * (half + 0.25f), way, side);
                    float slim = overWall ? 0.25f : 0f;
                    Stop(solid, 0f, span, land, middle, (half + 0.25f - slim) * 2f, overWall ? upper : lower, slim);
                    Stop(solid, 0f, span, middle, C.AqueductTop, half * 2f + 0.5f, upper);
                }

                brick.Tint = Color.white * 0.75f;
                foreach (Hole hole in lower)
                {
                    Passage(brick, new Bay(at + way * hole.X - side * (half + 0.25f), way, side), hole.Arch, 0f, half * 2f + 0.5f, 6);
                }

                foreach (Hole hole in upper)
                {
                    Passage(brick, new Bay(at + way * hole.X - side * half, way, side), hole.Arch, 0f, half * 2f, 6);
                }

                brick.Tint = Color.white;
                Mesh(Part.Trim).Box(at + way * (span * 0.5f) + Vector3.up * (C.AqueductTop + 0.02f), new Vector3(half * 2f, 0.12f, span), Quaternion.LookRotation(way));
            }

            stone.Tint = Color.white;
        }

        // ------------------------------------------------------------------ farms and woods

        private bool Clear(Vector2 p, float from)
        {
            if (OnTheRoads(new Vector3(p.x, 0f, p.y), 1f + from) || C.FromLine(C.River, p, out _) < C.RiverHalf + 6f + from)
            {
                return false;
            }

            foreach (Vector2[] road in C.Roads)
            {
                if (C.FromLine(road, p, out _) < 5f + from)
                {
                    return false;
                }
            }

            Vector2 off = p - C.AqueductEnd;
            float along = Vector2.Dot(off, C.AqueductWay.normalized);
            return along < -10f || along > C.AqueductLength || Mathf.Abs(off.x * C.AqueductWay.y - off.y * C.AqueductWay.x) > 5f + from;
        }

        private void BuildFarms(int quarter)
        {
            // Fields first: patches of plough land, stubble and green corn, each with its own grain.
            List<(Vector2 at, float size)> taken = _fields = new List<(Vector2 at, float size)>();
            for (int tries = 0; tries < 90 && taken.Count < 15; tries++)
            {
                float a = (quarter + Next(0f, 1f)) * Mathf.PI * 0.5f, r = Next(225f, 540f);
                var at = new Vector2(Mathf.Cos(a) * r * 1.05f, Mathf.Sin(a) * r);
                float half = Next(17f, 34f);
                bool free = Clear(at, CountryOpen ? Mathf.Max(half * 1.35f, 32f) : half) && !OnTheRoads(new Vector3(at.x, 0f, at.y), Mathf.Max(half * 1.35f, 32f)); // to the corners of a field, or a farm's barn
                foreach ((Vector2 other, float size) in taken)
                {
                    free &= (other - at).magnitude > half + size;
                }

                if (!free || Mathf.Abs(C.Height(at.x + half, at.y) - C.Height(at.x - half, at.y)) > half * 0.75f)
                {
                    continue;
                }

                taken.Add((at, half));
                float yaw = Next(0f, 180f);
                System.Random luck = _luck;
                _luck = new System.Random(luck.Next()); // its own, so that all is the same whoever leaves this one out
                switch (IsHere(at) ? taken.Count % 5 : -1)
                {
                    case -1:
                        break;
                    case 0:
                        Farm(at, yaw);
                        break;
                    case 1:
                    case 3:
                        Vineyard(at, half * 0.8f, yaw);
                        break;
                    default:
                        Field(at, half * 0.82f, yaw, _luck.Next(3));
                        break;
                }

                _luck = luck;
            }
        }

        private void Field(Vector2 at, float half, float yaw, int crop)
        {
            TownMesh ground = Grown(Part.Grass);
            const int steps = 9;
            int first = ground.VertexCount;
            var points = new Vector3[(steps + 1) * (steps + 1)];
            Quaternion turn = Quaternion.Euler(0f, yaw, 0f);
            Color colour = crop == 0 ? new Color(0.75f, 0.8f, 0f, 0.1f) : crop == 1 ? new Color(0.1f, 0f, 0f, 1f) : new Color(0f, 0f, 0f, 0.05f);
            for (int v = 0; v <= steps; v++)
            {
                for (int u = 0; u <= steps; u++)
                {
                    Vector3 p = turn * new Vector3((u / (float)steps - 0.5f) * 2.6f * half, 0f, (v / (float)steps - 0.5f) * 1.9f * half) + new Vector3(at.x, 0f, at.y);
                    bool edge = u == 0 || v == 0 || u == steps || v == steps;
                    ground.Vertex(points[v * (steps + 1) + u] = OnLand(p.x, p.z, edge ? -0.4f : 0.22f), Vector3.up, new Vector2(p.x, p.z), colour);
                }
            }

            for (int v = 0; v < steps; v++)
            {
                for (int u = 0; u < steps; u++)
                {
                    int at0 = v * (steps + 1) + u, a = first + at0;
                    ground.Triangle(a, a + steps + 2, a + 1);
                    ground.Triangle(a, a + steps + 1, a + steps + 2);
                    BearRiders(points[at0], points[at0 + 1], points[at0 + steps + 2], points[at0 + steps + 1]);
                }
            }

            // A hedge or a few trees along one side.
            for (int i = 0; i < 6; i++)
            {
                Vector3 p = turn * new Vector3((i / 5f - 0.5f) * 2.6f * half, 0f, half) + new Vector3(at.x, 0f, at.y);
                FarTree(i % 3 == 0 ? Growth.Fig : Growth.Bush, OnLand(p.x, p.z), Next(0.6f, 1.1f));
            }
        }

        /// <summary>Rows of vines: leafy strips on bare soil.</summary>
        private void Vineyard(Vector2 at, float half, float yaw)
        {
            Field(at, half, yaw, 0);
            TownMesh vines = Grown(Part.Leaves);
            Quaternion turn = Quaternion.Euler(0f, yaw, 0f);
            int rows = Mathf.RoundToInt(half * 1.7f / 2.6f);
            for (int r = 0; r < rows; r++)
            {
                float z = ((r + 0.5f) / rows - 0.5f) * 1.7f * half;
                for (float x = -half * 1.2f; x < half * 1.2f; x += 1.9f)
                {
                    Vector3 p = turn * new Vector3(x, 0f, z + Next(-0.1f, 0.1f)) + new Vector3(at.x, 0f, at.y);
                    int cell = _luck.Next(4);
                    Vector3 root = OnLand(p.x, p.z, 0.3f);
                    Spray(vines, root, turn * new Vector3(1.05f, 0f, Next(-0.25f, 0.25f)), Vector3.up * Next(1.2f, 1.6f), (turn * Vector3.back + Vector3.up).normalized, Next(0.35f, 0.65f), 0.8f, new Vector2(cell % 2 * 0.5f, cell / 2 * 0.5f), 0.5f);
                }
            }
        }

        /// <summary>A farm of the rich: the house round a yard, a barn, cypresses along its drive.</summary>
        private void Farm(Vector2 at, float yaw)
        {
            Quaternion turn = Quaternion.Euler(0f, yaw, 0f);
            float y = 99f;
            foreach (Vector3 corner in new[] { new Vector3(-12f, 0f, -10f), new Vector3(12f, 0f, -10f), new Vector3(12f, 0f, 10f), new Vector3(-12f, 0f, 10f) })
            {
                Vector3 p = turn * corner;
                y = Mathf.Min(y, C.Height(at.x + p.x, at.y + p.z));
            }

            MeshBuilder wall = Mesh(Part.Plaster);
            var middle = new Vector3(at.x, y, at.y);
            Color paint = Any(Limewash) * 0.95f;
            void Wing(Vector3 off, float wide, float deep, float high, float more)
            {
                Vector3 m = middle + turn * off;
                Quaternion q = turn * Quaternion.Euler(0f, more, 0f);
                wall.Tint = paint;
                wall.Box(m + Vector3.up * (high * 0.5f - 1f), new Vector3(wide, high + 2f, deep), q);
                wall.Tint = Gloom * 1.4f;
                for (float x = -wide * 0.5f + 1.6f; x < wide * 0.5f - 1f; x += 3.1f)
                {
                    foreach (float s in new[] { -1f, 1f })
                    {
                        wall.Box(m + q * new Vector3(x, high - 1.5f, s * deep * 0.5f), new Vector3(0.8f, 1.1f, 0.08f), q);
                    }
                }

                wall.Tint = Color.white;
                Gable(m + Vector3.up * high, deep, wide, deep * 0.5f * RoofSlope, q * Quaternion.Euler(0f, 90f, 0f), Part.Plaster, paint);
                if (CountryOpen)
                {
                    _collision.Box(m + Vector3.up * (high * 0.5f - 1f), new Vector3(wide, high + 2f, deep), q);
                    For(Detail.Near, () => FitOut(m, q, wide, deep, high));
                }
            }

            Wing(new Vector3(0f, 0f, 8f), 24f, 7f, 6.6f, 0f);
            Wing(new Vector3(-9f, 0f, -2f), 14f, 6f, 4.2f, 90f);
            Wing(new Vector3(9f, 0f, -2f), 14f, 6f, 4.2f, 90f);
            Wing(new Vector3(22f, 0f, -7f), 13f, 7.5f, 4.6f, 25f);
            wall.Tint = paint * 0.9f;
            wall.Box(middle + turn * new Vector3(-4.2f, 0.4f, -9f), new Vector3(5f, 3.2f, 0.4f), turn);
            wall.Box(middle + turn * new Vector3(4.2f, 0.4f, -9f), new Vector3(5f, 3.2f, 0.4f), turn);
            wall.Tint = Color.white;
            if (CountryOpen)
            {
                Yard(middle, turn);
            }

            for (int i = 0; i < 6; i++)
            {
                foreach (float s in new[] { -1f, 1f })
                {
                    Vector3 p = middle + turn * new Vector3(s * 3.4f, 0f, -12f - i * 5.5f);
                    FarTree(Growth.Cypress, OnLand(p.x, p.z), Next(0.8f, 1.1f));
                }
            }

            for (int i = 0; i < 4; i++)
            {
                Vector3 p = middle + turn * new Vector3(Next(-20f, 20f), 0f, Next(14f, 20f));
                FarTree(i % 2 == 0 ? Growth.Pine : Growth.Fig, OnLand(p.x, p.z), Next(0.8f, 1.1f));
            }
        }

        /// <summary>Groves near the town, woods on the hills, single trees between.</summary>
        private void BuildWoods(int quarter)
        {
            for (int i = 0; i < 330; i++)
            {
                float a = (quarter + Next(0f, 1f)) * Mathf.PI * 0.5f, t = Next(0f, 1f), r = Mathf.Lerp(205f, 780f, Mathf.Pow(t, 1.25f));
                var at = new Vector2(Mathf.Cos(a) * r, Mathf.Sin(a) * r);
                float wood = Mathf.PerlinNoise(at.x * 0.0095f + 55f, at.y * 0.0095f + 21f);
                C.Locate(at.x, at.y, out _, out float d);
                if (d < C.PlateauD + 8f || !Clear(at, 2f) || (wood < 0.46f && !Chance(0.3f)))
                {
                    continue;
                }

                _elsewhere = !IsHere(at);
                Growth kind = r > 420f ? (Chance(0.6f) ? Growth.Oak : Growth.Pine) : Any(Growth.Oak, Growth.Cypress, Growth.Pine, Growth.Cypress, Growth.Fig);
                float scale = Next(0.75f, 1.15f) * (r > 480f && !CountryOpen ? 1.5f : 1f); // far off one crown stands for several
                FarTree(kind, OnLand(at.x, at.y, -0.15f), scale);
                if (kind == Growth.Cypress && r < 420f)
                {
                    for (int k = 0; k < 2; k++) // they stand in groups
                    {
                        FarTree(kind, OnLand(at.x + Next(-7f, 7f), at.y + Next(-7f, 7f), -0.15f), scale * Next(0.7f, 1.1f));
                    }
                }

                _elsewhere = false;
            }
        }
    }
}
