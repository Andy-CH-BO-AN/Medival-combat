using System.Collections.Generic;
using UnityEngine;

namespace MedievalCombat.Arena
{
    /// <summary>
    /// What the houses of the city are put together from: straight walls with doors, windows and arches cut out
    /// of them, walls with two faces that one can walk round, tiled roofs, stairs and plain solids to bump into.
    /// A <see cref="Bay"/> is a place on a wall: x along it, y up, and depth behind its face.
    /// </summary>
    public sealed partial class Colosseum
    {
        /// <summary>An opening: from its foot up to the spring of its head, which is level or an arch.</summary>
        private readonly struct Hole
        {
            public readonly float X, Half, Foot, Spring, Rise;

            public Hole(float x, float width, float foot, float spring, float rise = 0f) => (X, Half, Foot, Spring, Rise) = (x, width * 0.5f, foot, spring, rise);

            public float Top => Spring + Rise;
            public ArchLine Arch => new ArchLine(Half * 2f, Foot, Spring, Mathf.Max(0.01f, Rise));
        }

        /// <summary>How bright walls and things are in a room, against the same in the open.</summary>
        private const float Indoors = 0.68f;

        private static Bay On(Vector3 from, Vector3 to)
        {
            Vector3 along = (to - from).normalized;
            return new Bay(from, along, new Vector3(along.z, 0f, -along.x)); // inwards, to the right of whoever walks along it
        }

        private static readonly Hole[] NoHoles = new Hole[0];

        /// <summary>
        /// One face of a straight wall from x0 to x1 with holes in it (none above another, in order of x),
        /// <paramref name="depth"/> behind the bay's face. It looks out of the wall, or with <paramref name="inside"/> into the house.
        /// </summary>
        private static void Panel(MeshBuilder wall, Bay bay, float x0, float x1, float y0, float y1, IReadOnlyList<Hole> holes, float depth = 0f, bool inside = false, int steps = 6)
        {
            Vector3 n = inside ? bay.Out : -bay.Out;
            void Piece(float a, float low0, float high0, float b, float low1, float high1)
            {
                if (b - a < 1e-3f || (high0 - low0 < 1e-3f && high1 - low1 < 1e-3f))
                {
                    return;
                }

                wall.Slab(bay.At(a, low0, depth), bay.At(b, low1, depth), bay.At(b, high1, depth), bay.At(a, high0, depth), n,
                    new Vector2(a, low0), new Vector2(b, low1), new Vector2(b, high1), new Vector2(a, high0));
            }

            float at = x0;
            for (int i = 0; i < holes.Count; i++)
            {
                Hole hole = holes[i];
                float left = hole.X - hole.Half, right = hole.X + hole.Half;
                if (right <= x0 || left >= x1 || hole.Foot >= y1 || hole.Top <= y0)
                {
                    continue; // of another storey or another stretch
                }

                left = Mathf.Max(left, x0);
                right = Mathf.Min(right, x1);
                Piece(at, y0, y1, left, y0, y1);
                if (hole.Foot > y0)
                {
                    Piece(left, y0, hole.Foot, right, y0, hole.Foot);
                }

                if (hole.Rise <= 0f || hole.Spring >= y1)
                {
                    if (hole.Spring < y1)
                    {
                        Piece(left, Mathf.Max(y0, hole.Spring), y1, right, Mathf.Max(y0, hole.Spring), y1);
                    }
                }
                else
                {
                    ArchLine arch = hole.Arch;
                    for (int k = 0; k < steps; k++)
                    {
                        Vector2 p = arch.Head(k / (float)steps), q = arch.Head((k + 1) / (float)steps);
                        Piece(hole.X + p.x, Mathf.Clamp(p.y, y0, y1), y1, hole.X + q.x, Mathf.Clamp(q.y, y0, y1), y1);
                    }
                }

                at = right;
            }

            Piece(at, y0, y1, x1, y0, y1);
        }

        /// <summary>The thickness of the wall seen in an opening: its sides, its head and its sill.</summary>
        private static void Reveal(MeshBuilder lining, Bay bay, Hole hole, float from, float to, bool sill = true, int steps = 6)
        {
            lining.NewPiece();
            var here = new Bay(bay.Foot + bay.Along * hole.X, bay.Along, bay.Out);
            if (hole.Rise > 0f)
            {
                Passage(lining, here, hole.Arch, from, to, steps);
            }
            else
            {
                foreach (float s in new[] { -1f, 1f })
                {
                    float x = s * hole.Half;
                    lining.Quad(here.At(x, hole.Foot, from), here.At(x, hole.Foot, to), here.At(x, hole.Spring, to), here.At(x, hole.Spring, from), here.Along * -s);
                }

                lining.Quad(here.At(-hole.Half, hole.Spring, from), here.At(hole.Half, hole.Spring, from), here.At(hole.Half, hole.Spring, to), here.At(-hole.Half, hole.Spring, to), Vector3.down);
            }

            if (sill)
            {
                lining.Quad(here.At(-hole.Half, hole.Foot, from), here.At(hole.Half, hole.Foot, from), here.At(hole.Half, hole.Foot, to), here.At(-hole.Half, hole.Foot, to), Vector3.up);
            }
        }

        /// <summary>
        /// A wall with two faces, its openings lined, and solid but for them. Its outer face is the bay's; the
        /// paint of the inner one may differ, up to a dado and above it.
        /// </summary>
        private void Wall(Bay bay, float x0, float x1, float y0, float y1, float thick, IReadOnlyList<Hole> holes, Part part, Color outer, Color inner, Color? dado = null, float dadoTop = 1.05f)
        {
            MeshBuilder wall = Mesh(part);
            Color before = wall.Tint;
            wall.Tint = outer;
            Panel(wall, bay, x0, x1, y0, y1, holes);
            inner *= Indoors;
            wall.Tint = inner;
            if (dado.HasValue)
            {
                Panel(wall, bay, x0, x1, y0 + dadoTop, y1, holes, thick, inside: true);
                wall.Tint = dado.Value * Indoors;
                Panel(wall, bay, x0, x1, y0, y0 + dadoTop, holes, thick, inside: true);
                wall.Tint = inner;
            }
            else
            {
                Panel(wall, bay, x0, x1, y0, y1, holes, thick, inside: true);
            }

            foreach (Hole hole in holes)
            {
                if (hole.X > x0 && hole.X < x1 && hole.Foot < y1 && hole.Foot >= y0 - 0.01f)
                {
                    Reveal(wall, bay, hole, 0f, thick, sill: hole.Foot > y0 + 0.05f);
                }
            }

            wall.Quad(bay.At(x0, y1, 0f), bay.At(x1, y1, 0f), bay.At(x1, y1, thick), bay.At(x0, y1, thick), Vector3.up);
            if (y0 > 0.1f)
            {
                wall.Quad(bay.At(x0, y0, 0f), bay.At(x1, y0, 0f), bay.At(x1, y0, thick), bay.At(x0, y0, thick), Vector3.down); // it stands on columns
            }

            wall.Quad(bay.At(x0, y0, 0f), bay.At(x0, y0, thick), bay.At(x0, y1, thick), bay.At(x0, y1, 0f), -bay.Along);
            wall.Quad(bay.At(x1, y0, 0f), bay.At(x1, y0, thick), bay.At(x1, y1, thick), bay.At(x1, y1, 0f), bay.Along);
            wall.Tint = before;
            Stop(bay, x0, x1, y0, y1, thick, holes);
        }

        /// <summary>The same wall for whoever bumps into it. An arch is as high as it is at its shoulder.</summary>
        private void Stop(Bay bay, float x0, float x1, float y0, float y1, float thick, IReadOnlyList<Hole> holes, float depth = 0f)
        {
            void Piece(float a, float b, float low, float high)
            {
                if (b - a > 0.01f && high - low > 0.01f)
                {
                    _collision.Box(bay.At((a + b) * 0.5f, (low + high) * 0.5f, depth + thick * 0.5f), new Vector3(b - a, high - low, thick), bay.FacingOut);
                }
            }

            float at = x0;
            foreach (Hole hole in holes)
            {
                if (hole.X + hole.Half <= x0 || hole.X - hole.Half >= x1 || hole.Foot >= y1 || hole.Top <= y0)
                {
                    continue;
                }

                float left = Mathf.Max(x0, hole.X - hole.Half), right = Mathf.Min(x1, hole.X + hole.Half);
                Piece(at, left, y0, y1);
                Piece(left, right, y0, hole.Foot);
                Piece(left, right, Mathf.Min(y1, hole.Spring + hole.Rise * 0.7f), y1);
                at = right;
            }

            Piece(at, x1, y0, y1);
        }

        /// <summary>Something plain and solid, drawn and in the way.</summary>
        private void Solid(Part part, Vector3 middle, Vector3 size, Quaternion turn)
        {
            Mesh(part).Box(middle, size, turn);
            _collision.Box(middle, size, turn);
        }

        /// <summary>
        /// A flight of steps from the bay's foot up behind it: <paramref name="steps"/> of them, solid below, with a slope to walk on.
        /// </summary>
        private void Flight(Part part, Bay bay, float half, float y0, float y1, float run, int steps, bool open = false)
        {
            MeshBuilder stone = Mesh(part);
            float rise = (y1 - y0) / steps, deep = run / steps;
            for (int i = 0; i < steps; i++)
            {
                float top = y0 + (i + 1) * rise, foot = open ? top - rise - 0.12f : y0;
                stone.Box(bay.At(0f, (top + foot) * 0.5f, (i + 0.5f) * deep + (open ? 0f : 0.001f)), new Vector3(half * 2f, top - foot, deep + 0.02f), bay.FacingOut);
            }

            // The slope starts a step early, so that nobody trips over the first one.
            _collision.Quad(bay.At(-half, y0, -deep), bay.At(half, y0, -deep), bay.At(half, y1, run - deep), bay.At(-half, y1, run - deep), Vector3.up - bay.Out * 0.1f);
            _collision.Quad(bay.At(-half, y1, run - deep), bay.At(half, y1, run - deep), bay.At(half, y1, run + 0.05f), bay.At(-half, y1, run + 0.05f), Vector3.up);
            if (!open)
            {
                foreach (float s in new[] { -1f, 1f })
                {
                    _collision.Quad(bay.At(s * half, y0, 0f), bay.At(s * half, y0, run), bay.At(s * half, y1, run), bay.At(s * half, y0 + rise, 0f), bay.Along * s);
                }
            }
        }

        /// <summary>
        /// A floor or ceiling between four corners, solid from both sides: the upper face of one part, the lower of another.
        /// </summary>
        private void Floor(Part above, Color tint, Part below, Color shade, Vector3 a, Vector3 b, Vector3 c, Vector3 d, float thick = 0.22f)
        {
            MeshBuilder top = Mesh(above);
            top.Tint = tint;
            Level(top, a, b, c, d, Vector3.up);
            top.Tint = Color.white;
            Vector3 down = Vector3.down * thick;
            MeshBuilder under = Mesh(below);
            under.Tint = shade;
            Level(under, a + down, b + down, c + down, d + down, Vector3.down);
            under.Tint = Color.white;
            _collision.Quad(a, b, c, d, Vector3.up);
            _collision.Quad(a + down, b + down, c + down, d + down, Vector3.down);
        }

        /// <summary>A level face with the metres of the ground for UVs, so that neighbours run on into each other.</summary>
        private static void Level(MeshBuilder builder, Vector3 a, Vector3 b, Vector3 c, Vector3 d, Vector3 normal, float scale = 1f)
        {
            Vector2 Uv(Vector3 p) => new Vector2(p.x, p.z) * scale;
            builder.Slab(a, b, c, d, normal, Uv(a), Uv(b), Uv(c), Uv(d));
        }

        // ------------------------------------------------------------------ roofs

        /// <summary>One slope of tiles between two points of the eaves and two of the ridge.</summary>
        private static void Slope(MeshBuilder tiles, Vector3 eaves0, Vector3 eaves1, Vector3 ridge1, Vector3 ridge0)
        {
            Vector3 along = (eaves1 - eaves0).normalized, n = Vector3.Cross(eaves1 - eaves0, ridge0 - eaves0).normalized;
            n = n.y < 0f ? -n : n;
            Vector3 up = Vector3.Cross(n, along).normalized;
            up = up.y < 0f ? -up : up;
            Vector2 Uv(Vector3 p) => new Vector2(Vector3.Dot(p - eaves0, along), Vector3.Dot(p - eaves0, up));
            tiles.Slab(eaves0, eaves1, ridge1, ridge0, n, Uv(eaves0), Uv(eaves1), Uv(ridge1), Uv(ridge0));
        }

        /// <summary>A slope of tiles on boards, for a roof one gets to see from below: closed at the eaves and at both ends.</summary>
        private void Roof(Vector3 eaves0, Vector3 eaves1, Vector3 ridge1, Vector3 ridge0, float thick = 0.1f)
        {
            MeshBuilder tiles = Mesh(Part.RoofTile), wood = Mesh(Part.Wood);
            Slope(tiles, eaves0, eaves1, ridge1, ridge0);
            Vector3 under = Vector3.down * thick, along = (eaves1 - eaves0).normalized, n = Vector3.Cross(eaves1 - eaves0, ridge0 - eaves0).normalized;
            Vector3 front = eaves0 - ridge0;
            front.y = 0f;
            tiles.Quad(eaves0, eaves1, eaves1 + under, eaves0 + under, front.normalized);
            tiles.Quad(eaves0, ridge0, ridge0 + under, eaves0 + under, -along);
            tiles.Quad(eaves1, ridge1, ridge1 + under, eaves1 + under, along);
            wood.Tint = OldOak * 0.55f;
            wood.Quad(eaves0 + under, eaves1 + under, ridge1 + under, ridge0 + under, n.y > 0f ? -n : n);
            wood.Tint = Color.white;
        }

        /// <summary>
        /// A gabled roof over a rectangle, its ridge along <paramref name="turn"/>'s Z: tiles, their edge at the
        /// eaves and the gables of <paramref name="wall"/>.
        /// </summary>
        private void Gable(Vector3 middle, float width, float length, float rise, Quaternion turn, Part wall, Color paint, float over = 0.45f, bool ceiling = false)
        {
            MeshBuilder tiles = Mesh(Part.RoofTile), stone = Mesh(wall);
            Vector3 x = turn * Vector3.right, z = turn * Vector3.forward;
            float half = width * 0.5f, slope = rise / half, end = length * 0.5f;
            stone.Tint = paint;
            stone.NewPiece();
            tiles.NewPiece();
            Vector3 top = middle + Vector3.up * rise;
            foreach (float s in new[] { -1f, 1f })
            {
                stone.Triangle(middle - x * half + z * (s * end), middle + x * half + z * (s * end), top + z * (s * end), z * s);
                Vector3 eaves = middle + x * (s * (half + over)) - Vector3.up * (slope * over) + Vector3.up * 0.12f, ridge = top + Vector3.up * 0.12f, reach = z * (end + over * 0.8f);
                Slope(tiles, eaves - reach, eaves + reach, ridge + reach, ridge - reach);
                tiles.Quad(eaves - reach, eaves + reach, eaves + reach - Vector3.up * 0.13f, eaves - reach - Vector3.up * 0.13f, x * s);
                Vector3 under = Vector3.down * 0.13f, n = Vector3.Cross(z, eaves - ridge).normalized;
                n = n.y > 0f ? -n : n;
                MeshBuilder wood = Mesh(Part.Wood);
                wood.Tint = OldOak * 0.6f;
                wood.Quad(eaves - reach + under, eaves + reach + under, ridge + reach + under, ridge - reach + under, n); // past the gables one sees them right up to the ridge
                if (ceiling)
                {
                    stone.Triangle(middle - x * half + z * (s * end), middle + x * half + z * (s * end), top + z * (s * end), z * -s);
                }

                wood.Tint = Color.white;
                foreach (float e in new[] { -1f, 1f }) // the edge of the tiles along the gable
                {
                    tiles.Quad(eaves + reach * e, ridge + reach * e, ridge + reach * e + under, eaves + reach * e + under, z * e);
                }
            }

            tiles.Tint = new Color(0.86f, 0.80f, 0.78f);
            tiles.Cylinder(top - z * (end + over * 0.8f) + Vector3.up * 0.1f, z, 0.13f, 0.13f, length + over * 1.6f, 6, caps: false);
            tiles.Tint = Color.white;
            stone.Tint = Color.white;
        }
    }
}
