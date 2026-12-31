using System;
using System.Collections.Generic;
using UnityEngine;
using C = MedievalCombat.Arena.RomanCityLayout;
using L = MedievalCombat.Arena.ColosseumLayout;

namespace MedievalCombat.Arena
{
    /// <summary>
    /// The country when one can walk and ride all over it, up into the hills (<see cref="C.OpenD"/>): when the city
    /// stands open and nobody storms it. All that is drawn bears him or bars his way, and it is cut into squares, each a
    /// lot of its own, so that only what is round him is drawn finely. The river can be waded, but not on a mount.
    /// </summary>
    public sealed partial class Colosseum
    {
        /// <summary>The side of a square (m), and so many of them from the middle to the edge.</summary>
        private const float Square = 150f;
        private const int Squares = 6;
        /// <summary>The land: so many spokes, of which so many pieces are made; the first rings are laid with the ground of the city.</summary>
        private const int LandAround = 704, LandParts = 16, FirstRings = 8, FirstLand = 700;
        /// <summary>The land rises this far from ring to ring (m).</summary>
        private const float RingStep = 8f;
        /// <summary>The floor of the river lies this deep under the water for whoever wades it (m).</summary>
        private const float WadeD = 1.1f;

        private static List<float> _narrowRings;
        private static List<float> NarrowRings
        {
            get
            {
                if (_narrowRings == null)
                {
                    var rings = new List<float> { 158f };
                    for (float d = C.PlateauD; d < C.LandRadius; d += RingStep)
                    {
                        rings.Add(d);
                    }

                    _narrowRings = rings;
                }

                return _narrowRings;
            }
        }

        /// <summary>Which square is being drawn; none: all of the country is.</summary>
        private Rect? _square;
        /// <summary>What is planted now belongs to another square. It is reckoned through all the same, so that every square sees the same country.</summary>
        private bool _elsewhere;
        /// <summary>The fields of the quarter being drawn, and how far they reach.</summary>
        private List<(Vector2 at, float size)> _fields;

        /// <summary>One can go anywhere outside the walls.</summary>
        public bool CountryOpen => roadsOpen && !_stormed;

        private bool IsHere(Vector2 p) => _square == null || _square.Value.Contains(p);

        private void BuildLand(int part)
        {
            const int each = LandAround / LandParts;
            Land(NarrowRings, LandAround, FirstRings, NarrowRings.Count - 1, part * each, (part + 1) * each);
        }

        private IEnumerable<(string name, Action build)> Pieces()
        {
            for (int i = -Squares; i < Squares; i++)
            {
                for (int k = -Squares; k < Squares; k++)
                {
                    var square = new Rect(i * Square, k * Square, Square, Square);
                    if (new Vector2(Mathf.Max(square.xMin, -square.xMax), Mathf.Max(square.yMin, -square.yMax)).magnitude > C.LandRadius)
                    {
                        continue; // beyond the horizon
                    }

                    int number = (i + Squares) * 2 * Squares + k + Squares;
                    yield return ($"Country{i},{k}", () => BuildSquare(square, number));
                }
            }
        }

        private void BuildSquare(Rect square, int number)
        {
            _square = square;
            try
            {
                Vector2 middle = square.center;
                int quarter = middle.y > 0f ? (middle.x > 0f ? 0 : 1) : middle.x < 0f ? 2 : 3;
                System.Random Luck(int of) => new System.Random(5000 + of * 131 + treeSeed);
                _luck = Luck(quarter);
                BuildFarms(quarter);
                _luck = Luck(4 + quarter);
                BuildWoods(quarter);
                _luck = Luck(8);
                Willows(AlongTheRiver());
                _luck = Luck(20 + number);
                Wilderness(square);
            }
            finally
            {
                (_square, _elsewhere, _fields) = (null, false, null);
            }
        }

        /// <summary>Boulders and scrub between the fields, and a thick wood up where the country ends.</summary>
        private void Wilderness(Rect square)
        {
            Vector2 Somewhere() => new Vector2(Next(square.xMin, square.xMax), Next(square.yMin, square.yMax));
            for (int i = 0; i < 9; i++)
            {
                Vector2 p = Somewhere();
                float size = Next(0.5f, 1.5f), yaw = Next(0f, 360f);
                if (IsWild(p, size + 1f))
                {
                    Boulder(OnLand(p.x, p.y, size * 0.2f), size, yaw);
                }
            }

            for (int i = 0; i < 40; i++)
            {
                Vector2 p = Somewhere();
                float scale = Next(0.25f, 0.6f), yaw = Next(0f, 360f), tint = Next(-0.12f, 0.12f);
                int variant = _luck.Next(TreeVariants);
                if (IsWild(p, 0.5f))
                {
                    For(Detail.Near, () => Plant(Growth.Bush, variant, 1, OnLand(p.x, p.y, -0.05f), Quaternion.Euler(0f, yaw, 0f), Vector3.one * scale, tint));
                }
            }

            for (int i = 0; i < 110; i++)
            {
                Vector2 p = Somewhere();
                C.Locate(p.x, p.y, out _, out float d);
                Growth kind = Chance(0.65f) ? Growth.Oak : Growth.Pine;
                float scale = Next(0.8f, 1.25f);
                if (d > C.OpenD - 60f && d < C.OpenD + 25f && Clear(p, 1f))
                {
                    FarTree(kind, OnLand(p.x, p.y, -0.15f), scale);
                }
            }
        }

        /// <summary>Open land, beside no road, field or water.</summary>
        private bool IsWild(Vector2 p, float from)
        {
            C.Locate(p.x, p.y, out _, out float d);
            if (d < C.PlateauD + 10f || !Clear(p, from))
            {
                return false;
            }

            foreach ((Vector2 at, float size) in _fields)
            {
                if ((p - at).magnitude < size * 1.5f + from)
                {
                    return false;
                }
            }

            return true;
        }

        private void Boulder(Vector3 at, float size, float yaw)
        {
            MeshBuilder stone = Mesh(Part.Facade);
            stone.Tint = Color.Lerp(Tufa, Color.gray, 0.5f) * Next(0.75f, 1f);
            Vector3 way = Quaternion.Euler(0f, yaw, 0f) * Vector3.forward * (size * 0.55f);
            var bulk = new Vector3(size, size * 0.75f, size * 0.85f);
            stone.Ellipsoid(at, bulk, 5, 8);
            stone.Ellipsoid(at + way + Vector3.down * (size * 0.15f), bulk * 0.7f, 4, 7);
            stone.Tint = Color.white;
            _collision.Ellipsoid(at, bulk, 5, 8);
            _collision.Ellipsoid(at + way + Vector3.down * (size * 0.15f), bulk * 0.7f, 4, 7);
        }

        /// <summary>A tree one can go up to: its trunk is in the way. None grows on a road.</summary>
        private void PlantInTheOpen(Growth kind, int variant, Vector3 at, Quaternion turn, Vector3 size, float tint)
        {
            var p = new Vector2(at.x, at.z);
            foreach (Vector2[] road in C.Roads)
            {
                if (C.FromLine(road, p, out _) < 4.5f)
                {
                    return;
                }
            }

            For(Detail.Near, () => Plant(kind, variant, 1, at, turn, size, tint));
            For(Detail.Far, () => Plant(kind, variant, 2, at, turn, size, tint));
            if (kind != Growth.Bush)
            {
                float thick = (kind == Growth.Cypress ? 0.22f : 0.32f) * size.x;
                _collision.Cylinder(at + Vector3.down * 0.3f, Vector3.up, thick, thick * 0.8f, 4f * size.y, 6);
            }
        }

        /// <summary>Under the water there is firm ground, from bank to bank: up to a man's belt.</summary>
        private void Ford(List<Vector2> way)
        {
            Vector3 Edge(int k, float s)
            {
                Vector2 along = (way[Mathf.Min(way.Count - 1, k + 1)] - way[Mathf.Max(0, k - 1)]).normalized, p = way[k] + new Vector2(along.y, -along.x) * (s * C.RiverHalf);
                return new Vector3(p.x, C.RiverLevel - WadeD, p.y);
            }

            for (int i = 0; i < way.Count - 1; i++)
            {
                _collision.Triangle(Edge(i, -1f), Edge(i, 1f), Edge(i + 1, 1f), Vector3.up);
                _collision.Triangle(Edge(i, -1f), Edge(i + 1, 1f), Edge(i + 1, -1f), Vector3.up);
            }
        }

        /// <summary>What shows of a farmhouse only near by: a door in the middle, and shutters beside its windows.</summary>
        private void FitOut(Vector3 foot, Quaternion turn, float wide, float deep, float high)
        {
            MeshBuilder wood = Mesh(Part.Wood), stone = Mesh(Part.Trim);
            foreach (float s in new[] { -1f, 1f })
            {
                float face = s * (deep * 0.5f + 0.04f);
                wood.Tint = OldOak;
                wood.Box(foot + turn * new Vector3(0f, 1.05f, face), new Vector3(1.2f, 2.1f, 0.1f), turn);
                wood.Tint = OldOak * 1.2f;
                foreach (float y in new[] { 0.4f, 1.7f })
                {
                    wood.Box(foot + turn * new Vector3(0f, y, face + s * 0.06f), new Vector3(1.1f, 0.12f, 0.04f), turn);
                }

                stone.Box(foot + turn * new Vector3(0f, 2.22f, face), new Vector3(1.7f, 0.24f, 0.2f), turn);
                stone.Box(foot + turn * new Vector3(0f, 0.04f, face + s * 0.25f), new Vector3(1.6f, 0.16f, 0.5f), turn);
                for (float x = -wide * 0.5f + 1.6f; x < wide * 0.5f - 1f; x += 3.1f)
                {
                    foreach (float side in new[] { -1f, 1f })
                    {
                        wood.Box(foot + turn * new Vector3(x + side * 0.62f, high - 1.5f, face), new Vector3(0.4f, 1.15f, 0.06f), turn);
                    }

                    stone.Box(foot + turn * new Vector3(x, high - 2.12f, face), new Vector3(1.1f, 0.12f, 0.18f), turn);
                }
            }

            wood.Tint = Color.white;
        }

        /// <summary>The yard of a farm: its wall is solid, and a well, a cart and the harvest stand about.</summary>
        private void Yard(Vector3 middle, Quaternion turn)
        {
            foreach (float s in new[] { -1f, 1f })
            {
                _collision.Box(middle + turn * new Vector3(s * 4.2f, 0.4f, -9f), new Vector3(5f, 3.2f, 0.4f), turn);
            }

            Vector3 On(float x, float z)
            {
                Vector3 p = middle + turn * new Vector3(x, 0f, z);
                return OnLand(p.x, p.z);
            }

            For(Detail.Near, () =>
            {
                WellHead(On(-1.5f, -1f));
                Crates(On(3.6f, 2.6f), turn.eulerAngles.y + 80f);
                Crates(On(15f, -4f), turn.eulerAngles.y);
                Cart(On(14f, -10f), turn * Quaternion.Euler(0f, 60f, 0f), Chance(0.5f));
            });
        }
    }
}
