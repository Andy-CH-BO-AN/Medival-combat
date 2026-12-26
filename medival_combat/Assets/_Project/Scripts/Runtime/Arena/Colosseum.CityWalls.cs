using System.Collections.Generic;
using UnityEngine;
using C = MedievalCombat.Arena.RomanCityLayout;
using L = MedievalCombat.Arena.ColosseumLayout;

namespace MedievalCombat.Arena
{
    /// <summary>
    /// The city wall. One can climb it by the stairs beside each gate and walk along it, through the guard
    /// rooms in the towers and the chamber over each gate, all the way round but for the forum side.
    /// Places on it are given by a bay whose x runs along the wall and whose depth runs from the country (minus) into the town.
    /// </summary>
    public sealed partial class Colosseum
    {
        private const float WalkY = 7.2f, TowerHalf = 3.6f, TowerFront = -4.4f, TowerBack = 2.1f, TowerRoof = 11.1f, WallThick = 0.75f;
        /// <summary>The outer face of a gate, and how far in from it the slot of its grating is.</summary>
        private const float GateFront = -3.2f, SlotIn = 1.25f;
        private const float WallOut = -C.WallHalf, WallIn = C.WallHalf;
        private static readonly Color Tufa = new Color(0.80f, 0.70f, 0.58f), TufaDark = new Color(0.70f, 0.60f, 0.49f);

        /// <summary>A straight run of wall between two towers.</summary>
        private readonly struct Run
        {
            public readonly float From, To;
            /// <summary>The run begins at a gate; or a tower stands where it begins.</summary>
            public readonly int Gate;
            public readonly bool Stairs, StairsAtEnd;

            public Run(float from, float to, int gate, bool stairs, bool stairsAtEnd) => (From, To, Gate, Stairs, StairsAtEnd) = (from, to, gate, stairs, stairsAtEnd);
        }

        private static List<Run> _runs;
        private static int WallStretches => (Runs.Count + 1) / 2;

        private static float GateHalf(int gate) => C.MainStreets[gate].Width * 0.5f + 0.4f + TowerHalf * 2f;

        private static List<Run> Runs
        {
            get
            {
                if (_runs != null)
                {
                    return _runs;
                }

                _runs = new List<Run>();
                int gates = C.MainStreets.Length;
                for (int g = 0; g < gates; g++)
                {
                    int next = (g + 1) % gates;
                    float from = C.Step(C.MainStreets[g].Theta, GateHalf(g), C.WallD);
                    float to = C.Step(C.MainStreets[next].Theta + (next == 0 ? Mathf.PI * 2f : 0f), -GateHalf(next), C.WallD);
                    int count = Mathf.RoundToInt(C.Arc(from, to, C.WallD) / 34f);
                    float each = C.Arc(from, to, C.WallD) / count, at = from;
                    for (int i = 0; i < count; i++)
                    {
                        float end = i == count - 1 ? to : C.Step(at, each, C.WallD);
                        _runs.Add(new Run(at, end, i == 0 ? g : -1, i == 0, i == count - 1));
                        at = end;
                    }
                }

                return _runs;
            }
        }

        /// <summary>Where one stands on the wall: for guards and tests. t runs from 0 to 1 along a run.</summary>
        public static Vector3 OnTheWall(int run, float t)
        {
            Run r = Runs[run];
            return Vector3.Lerp(L.Point(r.From, C.WallD), L.Point(r.To, C.WallD), t) + Vector3.up * WalkY;
        }

        public static int WallRuns => Runs.Count;

        /// <summary>The part of a run between the towers at its ends, along it (m).</summary>
        private static (float x0, float x1) Between(Run run, float length) => (run.Gate >= 0 ? 0f : TowerHalf - 0.15f, run.StairsAtEnd ? length : length - TowerHalf + 0.15f);

        /// <summary>A way through one of the city's gates: where its grating comes down, the way it looks (to the country), its width and the height of its crown (m).</summary>
        public readonly struct GateWay
        {
            public readonly Vector3 Foot, Outward;
            public readonly float Wide, High;

            public GateWay(Vector3 foot, Vector3 outward, float wide, float high) => (Foot, Outward, Wide, High) = (foot, outward, wide, high);
        }

        /// <summary>The ways through a gate: one, or in the broad ones three.</summary>
        public static IEnumerable<GateWay> WaysOf(int gate) => WaysOf(gate, SlotIn - 0.12f); // before the grating that hangs there

        /// <summary>The doors of a gate that is attacked hang so far in from its outer face (m).</summary>
        public const float DoorsIn = 0.42f;

        /// <summary>The same ways, where these doors hang.</summary>
        public static IEnumerable<GateWay> DoorwaysOf(int gate) => WaysOf(gate, DoorsIn);

        /// <summary>The middle of a gate, on the ground at its outer face.</summary>
        public static Vector3 FaceOf(int gate) => AtWall(C.MainStreets[gate].Theta).At(0f, 0f, GateFront);

        private static IEnumerable<GateWay> WaysOf(int gate, float inwards)
        {
            C.Street street = C.MainStreets[gate];
            Bay bay = AtWall(street.Theta);
            foreach (Hole hole in WaysThrough(street.Width * 0.5f + 0.4f))
            {
                yield return new GateWay(bay.At(hole.X, 0f, GateFront + inwards), -bay.Out, hole.Half * 2f, hole.Top);
            }
        }

        /// <summary>The ropes of a grating run down so far to the side of the middle of its drum (m), before it, from as high as it is.</summary>
        public static readonly float[] RopesAt = { -0.9f, -0.75f, 0.75f, 0.9f };
        public const float RopesBefore = 0.15f, DrumHigh = 1.25f;

        /// <summary>The drum in the chamber over a gate from which its grating hangs.</summary>
        public static Vector3 WindlassOf(int gate) => AtWall(C.MainStreets[gate].Theta).At(0f, WalkY + DrumHigh, GateFront + SlotIn);

        private static int MerlonsAlong(float metres) => Mathf.Max(1, Mathf.RoundToInt(metres / 2f));

        /// <summary>
        /// A place on the walk beside a gate, and the way one looks from there to the country: before the gap in the
        /// battlements with this number, counted from the gate's tower; with a half between two of them, behind a merlon.
        /// </summary>
        /// <param name="flank">0: on the side of the greater angles; 1: on the other.</param>
        public static (Vector3 at, Vector3 facing) BesideGate(int gate, int flank, float gap)
        {
            int after = Runs.FindIndex(r => r.Gate == gate);
            Run run = Runs[flank == 0 ? after : (after + Runs.Count - 1) % Runs.Count];
            return Gap(run, flank == 0 ? gap : Gaps(run) - gap);
        }

        /// <summary>From where one stands at a gap out to the wall's outer face, on the ground (m).</summary>
        public static Vector3 FootOfTheWall((Vector3 at, Vector3 facing) gap) => gap.at + gap.facing * (C.WallHalf - (WallIn - 0.75f)) + Vector3.down * WalkY;

        /// <summary>A ladder set against this wall, in the space of <see cref="Climbing.Ladder"/>: the wall's outer face at z = 0.</summary>
        public static Climbing.Ladder.Plan WallLadder => new Climbing.Ladder.Plan { Deck = WalkY + 0.95f, Walk = WalkY, Breastwork = 0.5f, Foot = 2.1f, Together = 26f };

        /// <summary>All such places so near to this one (m), the nearest first.</summary>
        public static List<(Vector3 at, Vector3 facing)> GapsNear(Vector3 place, float within)
        {
            var near = new List<(Vector3 at, Vector3 facing)>();
            foreach (Run run in Runs)
            {
                for (int gap = 1; gap < Gaps(run); gap++)
                {
                    (Vector3 at, Vector3 facing) one = Gap(run, gap);
                    if ((one.at - place).sqrMagnitude < within * within)
                    {
                        near.Add(one);
                    }
                }
            }

            near.Sort((a, b) => (a.at - place).sqrMagnitude.CompareTo((b.at - place).sqrMagnitude));
            return near;
        }

        /// <summary>He is up on the walk along the city's wall.</summary>
        public static bool IsOnTheWalk(Vector3 at)
        {
            C.Locate(at.x, at.z, out _, out float d);
            return Mathf.Abs(at.y - WalkY) < 1.2f && Mathf.Abs(d - C.WallD) < C.WallHalf + 1f;
        }

        private static int Gaps(Run run) => MerlonsAlong(Length(run, out float x0, out _, out _) - x0);

        /// <returns>Where it ends, along it (m).</returns>
        private static float Length(Run run, out float x0, out Vector3 a, out Vector3 along)
        {
            a = L.Point(run.From, C.WallD);
            Vector3 b = L.Point(run.To, C.WallD);
            along = (b - a).normalized;
            float x1;
            (x0, x1) = Between(run, Vector3.Distance(a, b));
            return x1;
        }

        private static (Vector3 at, Vector3 facing) Gap(Run run, float gap)
        {
            float x1 = Length(run, out float x0, out Vector3 a, out Vector3 along), x = Mathf.Lerp(x0, x1, gap / (float)Gaps(run));
            var outward = new Vector3(along.z, 0f, -along.x);
            return (a + along * x + outward * (WallIn - 0.75f) + Vector3.up * WalkY, outward);
        }

        private static Bay AtWall(float theta) => new Bay(L.Point(theta, C.WallD), L.Tangent(theta), -L.Normal(theta));

        private void BuildCityWall(int stretch)
        {
            for (int i = stretch * 2; i < Mathf.Min(Runs.Count, stretch * 2 + 2); i++)
            {
                Run run = Runs[i];
                Curtain(run);
                if (run.Gate >= 0)
                {
                    CityGate(run.Gate);
                }
                else
                {
                    Tower(AtWall(run.From), 0f, i);
                }
            }
        }

        /// <summary>The wall itself: a battered foot, a walk with battlements towards the country and a low wall towards the town.</summary>
        private void Curtain(Run run)
        {
            Vector3 a = L.Point(run.From, C.WallD), b = L.Point(run.To, C.WallD);
            Vector3 along = (b - a).normalized;
            var bay = new Bay(a, along, new Vector3(-along.z, 0f, along.x));
            float length = Vector3.Distance(a, b);
            (float x0, float x1) = Between(run, length);
            MeshBuilder wall = Mesh(Part.Facade), trim = Mesh(Part.Trim);
            wall.Tint = Tufa;
            void Face(MeshBuilder m, float y0, float d0, float y1, float d1, Vector3 n)
            {
                m.Slab(bay.At(x0, y0, d0), bay.At(x1, y0, d0), bay.At(x1, y1, d1), bay.At(x0, y1, d1), n, new Vector2(x0, y0), new Vector2(x1, y0), new Vector2(x1, y1), new Vector2(x0, y1));
            }

            Face(wall, -1f, WallOut - 0.75f, 1.6f, WallOut, (-bay.Out + Vector3.up * 0.25f).normalized);
            Face(wall, 1.6f, WallOut, WalkY + 0.9f, WallOut, -bay.Out);
            Face(wall, 0f, WallIn, WalkY, WallIn, bay.Out); // the low wall on top of it: below, for the stairs come up through it
            wall.Tint = TufaDark;
            Face(wall, WalkY, WallOut + 0.5f, WalkY + 0.9f, WallOut + 0.5f, bay.Out);
            trim.Tint = Tufa * 1.02f;
            trim.Quad(bay.At(x0, WalkY + 0.9f, WallOut), bay.At(x1, WalkY + 0.9f, WallOut), bay.At(x1, WalkY + 0.9f, WallOut + 0.5f), bay.At(x0, WalkY + 0.9f, WallOut + 0.5f), Vector3.up);
            trim.Box(bay.At((x0 + x1) * 0.5f, WalkY - 0.25f, WallOut - 0.08f), new Vector3(x1 - x0, 0.22f, 0.3f), bay.FacingOut);
            MeshBuilder walk = Mesh(Part.Walkway);
            walk.Tint = new Color(0.78f, 0.74f, 0.68f);
            Level(walk, bay.At(x0, WalkY, WallOut), bay.At(x1, WalkY, WallOut), bay.At(x1, WalkY, WallIn), bay.At(x0, WalkY, WallIn), Vector3.up);
            walk.Tint = Color.white;
            // The gap in the low wall where the stairs come up.
            var gap = new List<Hole>();
            const float run0 = 2.2f, climb = 11.2f;
            if (run.Stairs)
            {
                gap.Add(new Hole(x0 + run0 + climb + 0.8f, 1.5f, WalkY, WalkY + 2f));
            }

            if (run.StairsAtEnd)
            {
                gap.Add(new Hole(x1 - run0 - climb - 0.8f, 1.5f, WalkY, WalkY + 2f));
            }

            wall.Tint = TufaDark;
            Panel(wall, bay, x0, x1, WalkY, WalkY + 0.95f, gap, WallIn - 0.35f);
            foreach (Hole h in gap)
            {
                foreach (float s in new[] { -1f, 1f })
                {
                    float x = h.X + s * h.Half;
                    wall.Quad(bay.At(x, WalkY, WallIn - 0.35f), bay.At(x, WalkY, WallIn), bay.At(x, WalkY + 0.95f, WallIn), bay.At(x, WalkY + 0.95f, WallIn - 0.35f), bay.Along * -s);
                }
            }

            wall.Tint = Tufa;
            Panel(wall, bay, x0, x1, WalkY, WalkY + 0.95f, gap, WallIn, inside: true);
            float at = x0;
            foreach (Hole h in gap)
            {
                trim.Box(bay.At((at + h.X - h.Half) * 0.5f, WalkY + 0.98f, WallIn - 0.17f), new Vector3(h.X - h.Half - at, 0.1f, 0.46f), bay.FacingOut);
                at = h.X + h.Half;
            }

            trim.Box(bay.At((at + x1) * 0.5f, WalkY + 0.98f, WallIn - 0.17f), new Vector3(x1 - at, 0.1f, 0.46f), bay.FacingOut);
            Merlons(bay, x0, x1, WalkY + 0.9f, WallOut + 0.25f);
            wall.Tint = trim.Tint = Color.white;

            _collision.Box(bay.At((x0 + x1) * 0.5f, WalkY * 0.5f - 0.5f, 0f), new Vector3(x1 - x0, WalkY + 1f, C.WallHalf * 2f), bay.FacingOut);
            // One sees and shoots between the merlons, but nobody climbs out there.
            _collision.Box(bay.At((x0 + x1) * 0.5f, WalkY + 0.45f, WallOut + 0.25f), new Vector3(x1 - x0, 0.9f, 0.5f), bay.FacingOut);
            _unseen.Box(bay.At((x0 + x1) * 0.5f, WalkY + 0.9f, WallOut + 0.25f), new Vector3(x1 - x0, 1.8f, 0.5f), bay.FacingOut);
            _collision.Quad(bay.At(x0, -1f, WallOut - 0.75f), bay.At(x1, -1f, WallOut - 0.75f), bay.At(x1, 1.6f, WallOut), bay.At(x0, 1.6f, WallOut), -bay.Out);
            Stop(bay, x0, x1, WalkY, WalkY + 1.03f, 0.35f, gap, WallIn - 0.35f);
            _lot.OnFoot.Add(new RomanCityView.Box(bay.At((x0 + x1) * 0.5f, WalkY + 1f, 0f), bay.FacingOut, new Vector3(x1 - x0, 2.6f, C.WallHalf * 2f + 0.2f)));
            if (run.Stairs)
            {
                WallStairs(bay, x0 + run0, 1f, climb);
            }

            if (run.StairsAtEnd)
            {
                WallStairs(bay, x1 - run0, -1f, climb);
            }
        }

        private void Merlons(Bay bay, float x0, float x1, float y, float depth)
        {
            MeshBuilder wall = Mesh(Part.Facade), cap = Mesh(Part.Trim);
            int count = MerlonsAlong(x1 - x0);
            wall.Tint = Tufa;
            cap.Tint = Tufa * 1.05f;
            for (int i = 0; i < count; i++)
            {
                float x = Mathf.Lerp(x0, x1, (i + 0.5f) / count);
                wall.Box(bay.At(x, y + 0.42f, depth), new Vector3(1.12f, 0.84f, 0.5f), bay.FacingOut);
                _collision.Box(bay.At(x, y + 0.42f, depth), new Vector3(1.12f, 0.84f, 0.5f), bay.FacingOut);
                cap.Box(bay.At(x, y + 0.88f, depth), new Vector3(1.24f, 0.1f, 0.6f), bay.FacingOut);
            }

            wall.Tint = cap.Tint = Color.white;
        }

        /// <summary>Stairs against the inner face of the wall, from the lane up to the walk.</summary>
        private void WallStairs(Bay bay, float x, float way, float climb)
        {
            const float half = 0.75f;
            var up = new Bay(bay.At(x, 0f, WallIn + half), Vector3.Cross(Vector3.up, bay.Along * way), bay.Along * way);
            Mesh(Part.Walkway).Tint = new Color(0.82f, 0.77f, 0.70f);
            Flight(Part.Walkway, up, half, 0f, WalkY, climb, 34);
            Mesh(Part.Walkway).Tint = Color.white;
            // The landing at the top, level with the walk.
            Mesh(Part.Facade).Tint = Tufa;
            Solid(Part.Facade, up.At(0f, WalkY * 0.5f, climb + 0.85f), new Vector3(half * 2f, WalkY, 1.72f), up.FacingOut);
            Mesh(Part.Facade).Tint = Color.white;
            _lot.OnFoot.Add(new RomanCityView.Box(up.At(0f, WalkY * 0.5f + 1f, climb * 0.5f + 1f), up.FacingOut, new Vector3(half * 2f, WalkY + 2f, climb + 1.6f)));
            // A low wall on its open side, stepping up with it.
            MeshBuilder stone = Mesh(Part.Trim);
            Vector3 aside = bay.Out * (half - 0.07f); // a hair proud of the steps
            Vector3 foot = up.At(0f, 0.75f, 0.2f) + aside, head = up.At(0f, WalkY + 0.75f, climb) + aside;
            stone.Tint = Tufa;
            Vector3 thick = bay.Out * 0.09f, tall = Vector3.up * 0.28f, deep = Vector3.down * 0.95f; // down into the steps
            stone.Block(foot - thick + deep, foot + thick + deep, foot + thick + tall, foot - thick + tall, head - thick + deep, head + thick + deep, head + thick + tall, head - thick + tall);
            stone.Box(up.At(0f, WalkY + 0.55f, climb + 0.85f) + aside, new Vector3(0.18f, 1.1f, 1.72f), up.FacingOut);
            stone.Box(up.At(0f, WalkY + 0.55f, climb + 1.65f), new Vector3(half * 2f, 1.1f, 0.18f), up.FacingOut);
            stone.Tint = Color.white;
            _collision.Box(up.At(0f, WalkY + 0.55f, climb + 0.85f) + aside, new Vector3(0.18f, 1.1f, 1.72f), up.FacingOut);
            _collision.Box(up.At(0f, WalkY + 0.55f, climb + 1.63f), new Vector3(half * 2f, 1.1f, 0.18f), up.FacingOut);
            Vector3 low = Vector3.up * 0.1f + aside, high = Vector3.up * 1.05f + aside;
            _collision.Quad(up.At(0f, 0f, 0.2f) + low, up.At(0f, WalkY, climb) + low, up.At(0f, WalkY, climb) + high, up.At(0f, 0f, 0.2f) + high, -bay.Out);
            _collision.Quad(up.At(0f, 0f, 0.2f) + low, up.At(0f, WalkY, climb) + low, up.At(0f, WalkY, climb) + high, up.At(0f, 0f, 0.2f) + high, bay.Out);
        }

        /// <summary>
        /// A square tower: solid up to the walk, there a guard room the walk goes through, and a battlement on
        /// top. <paramref name="x"/> is its middle along the bay.
        /// </summary>
        private void Tower(Bay wallBay, float x, int number, float roof = TowerRoof)
        {
            var bay = new Bay(wallBay.At(x, 0f, 0f), wallBay.Along, wallBay.Out);
            MeshBuilder stone = Mesh(Part.Facade), trim = Mesh(Part.Trim);
            Color shade = Tufa * (0.94f + 0.12f * ((number * 37) % 10) / 10f);
            float mid = (TowerFront + TowerBack) * 0.5f, deep = TowerBack - TowerFront;
            stone.Tint = shade;
            stone.Box(bay.At(0f, WalkY * 0.5f - 0.5f, mid), new Vector3(TowerHalf * 2f, WalkY + 1f, deep), bay.FacingOut);
            stone.Box(bay.At(0f, 0.2f, mid), new Vector3(TowerHalf * 2f + 0.7f, 2.4f, deep + 0.7f), bay.FacingOut);
            _collision.Box(bay.At(0f, WalkY * 0.5f - 0.5f, mid), new Vector3(TowerHalf * 2f, WalkY + 1f, deep), bay.FacingOut);
            _collision.Box(bay.At(0f, 0.2f, mid), new Vector3(TowerHalf * 2f + 0.7f, 2.4f, deep + 0.7f), bay.FacingOut);
            stone.Tint = Color.white;
            trim.Tint = shade;
            trim.Box(bay.At(0f, WalkY - 0.1f, mid), new Vector3(TowerHalf * 2f + 0.3f, 0.24f, deep + 0.3f), bay.FacingOut);

            // The room: a door on each side in line with the walk, a window to the town and slits to the country.
            Color plaster = new Color(0.66f, 0.60f, 0.52f);
            var front = new Bay(bay.At(0f, 0f, TowerFront), bay.Along, bay.Out);
            var slits = new[] { new Hole(-1.7f, 0.5f, WalkY + 1.1f, WalkY + 2.1f, 0.2f), new Hole(0f, 0.5f, WalkY + 1.1f, WalkY + 2.1f, 0.2f), new Hole(1.7f, 0.5f, WalkY + 1.1f, WalkY + 2.1f, 0.2f) };
            Wall(front, -TowerHalf, TowerHalf, WalkY, roof, WallThick, slits, Part.Facade, shade, plaster);
            var back = new Bay(bay.At(0f, 0f, TowerBack), -bay.Along, -bay.Out);
            Wall(back, -TowerHalf, TowerHalf, WalkY, roof, WallThick, new[] { new Hole(0f, 1.0f, WalkY + 1.0f, WalkY + 2.0f, 0.45f) }, Part.Facade, shade, plaster);
            float walk = -mid; // the middle of the walk, measured from the middle of the tower's side
            foreach (float s in new[] { -1f, 1f })
            {
                var side = new Bay(bay.At(s * TowerHalf, 0f, mid), bay.Out * -s, bay.Along * -s);
                Wall(side, -deep * 0.5f + WallThick, deep * 0.5f - WallThick, WalkY, roof, WallThick, new[] { new Hole(walk * -s + 0f, 1.25f, WalkY, WalkY + 2.0f, 0.5f) }, Part.Facade, shade, plaster);
            }

            Floor(Part.Walkway, new Color(0.60f, 0.56f, 0.5f), Part.Wood, OldOak * 0.5f, bay.At(-TowerHalf, WalkY + 0.012f, TowerFront), bay.At(TowerHalf, WalkY + 0.012f, TowerFront), bay.At(TowerHalf, WalkY + 0.012f, TowerBack), bay.At(-TowerHalf, WalkY + 0.012f, TowerBack), 0.01f);
            Floor(Part.Walkway, new Color(0.74f, 0.70f, 0.64f), Part.Wood, OldOak * 0.55f, bay.At(-TowerHalf, roof, TowerFront), bay.At(TowerHalf, roof, TowerFront), bay.At(TowerHalf, roof, TowerBack), bay.At(-TowerHalf, roof, TowerBack), 0.3f);
            trim.Tint = shade * 1.03f;
            trim.Box(bay.At(0f, roof - 0.12f, mid), new Vector3(TowerHalf * 2f + 0.4f, 0.26f, deep + 0.4f), bay.FacingOut);
            trim.Tint = Color.white;
            Battlement(bay, TowerHalf, TowerFront, TowerBack, roof, shade);
            For(Detail.Inside, () => GuardRoom(bay, number));
            _lot.Rooms.Add(new RomanCityView.Box(bay.At(0f, WalkY + 1.8f, mid), bay.FacingOut, new Vector3(TowerHalf * 2f, 4f, deep)));
            if (number % 3 == 0)
            {
                _lot.Fires.Add((bay.At(2.2f, WalkY + 1.02f, 0.9f), 0.2f, true));
            }
        }

        private void Battlement(Bay bay, float half, float front, float back, float y, Color shade)
        {
            MeshBuilder stone = Mesh(Part.Facade);
            stone.Tint = shade;
            foreach ((Vector3 p, Vector3 q) in new[]
            {
                (bay.At(-half, 0f, front), bay.At(half, 0f, front)), (bay.At(half, 0f, back), bay.At(-half, 0f, back)),
                (bay.At(half, 0f, front), bay.At(half, 0f, back)), (bay.At(-half, 0f, back), bay.At(-half, 0f, front)),
            })
            {
                float length = Vector3.Distance(p, q);
                Vector3 along = (q - p).normalized, middle = (p + q) * 0.5f, inwards = (bay.At(0f, 0f, (front + back) * 0.5f) - middle).normalized * 0.24f;
                Quaternion turn = Quaternion.LookRotation(inwards);
                stone.Box(middle + inwards + Vector3.up * (y + 0.32f), new Vector3(length, 0.64f, 0.46f), turn);
                int count = Mathf.RoundToInt(length / 1.75f);
                for (int i = 0; i < count; i++)
                {
                    stone.Box(p + along * (length * (i + 0.5f) / count) + inwards + Vector3.up * (y + 1.0f), new Vector3(0.95f, 0.75f, 0.46f), turn);
                }
            }

            stone.Tint = Color.white;
        }

        /// <summary>A table with dice and a jug, a bunk, spears in a rack, a brazier.</summary>
        private void GuardRoom(Bay bay, int number)
        {
            MeshBuilder wood = Mesh(Part.Wood), iron = Mesh(Part.Iron), cloth = Mesh(Part.Cloth), bronze = Mesh(Part.Bronze);
            var room = new Bay(bay.At(0f, WalkY + 0.02f, 0f), bay.Along, bay.Out);
            Table(room.At(-0.9f, 0f, -2.6f), bay.FacingOut, 1.5f, 0.8f);
            Stool(room.At(-1.9f, 0f, -2.7f));
            Stool(room.At(0.1f, 0f, -2.4f));
            Jar(room.At(-0.6f, 0.76f, -2.6f), 0.28f);
            Vessel(room.At(-1.2f, 0.76f, -2.5f), 0.1f);
            wood.Tint = OldOak;
            // Bunk against the front.
            wood.Box(room.At(1.75f, 0.32f, -2.9f), new Vector3(1.9f, 0.1f, 0.85f), bay.FacingOut);
            cloth.Box(room.At(1.75f, 0.43f, -2.9f), new Vector3(1.8f, 0.12f, 0.78f), bay.FacingOut);
            foreach (float x in new[] { 0.9f, 2.6f })
            {
                wood.Box(room.At(x, 0.16f, -2.9f), new Vector3(0.1f, 0.32f, 0.8f), bay.FacingOut);
            }

            // Spears and shields along the back wall.
            foreach (float y in new[] { 0.5f, 1.35f })
            {
                wood.Box(room.At(-1.85f, y, 1.22f), new Vector3(1.5f, 0.08f, 0.1f), bay.FacingOut);
            }

            for (int i = 0; i < 5; i++)
            {
                Vector3 foot = room.At(-2.45f + i * 0.3f, 0f, 1.0f), tip = room.At(-2.45f + i * 0.3f, 2.1f, 1.18f);
                wood.Cylinder(foot, tip - foot, 0.018f, 0.016f, Vector3.Distance(foot, tip), 5, caps: false);
                iron.Cylinder(tip, tip - foot, 0.03f, 0f, 0.24f, 5);
            }

            wood.Tint = Color.white;
            bronze.Cylinder(room.At(2.2f, 0f, 0.9f), Vector3.up, 0.24f, 0.05f, 0.7f, 8);
            bronze.Cylinder(room.At(2.2f, 0.7f, 0.9f), Vector3.up, 0.1f, 0.3f, 0.24f, 10);
            Mesh(Part.Opening).Cylinder(room.At(2.2f, 0.9f, 0.9f), Vector3.up, 0.24f, 0.2f, 0.06f, 8);
            _collision.Box(room.At(-0.9f, 0.4f, -2.6f), new Vector3(1.5f, 0.8f, 0.8f), bay.FacingOut);
            _collision.Box(room.At(1.75f, 0.25f, -2.9f), new Vector3(1.9f, 0.5f, 0.85f), bay.FacingOut);
            _collision.Box(room.At(2.2f, 0.5f, 0.9f), new Vector3(0.5f, 1f, 0.5f), bay.FacingOut);
        }

        // ------------------------------------------------------------------ gates

        /// <summary>
        /// A gate between two towers: a way for carts and, in the broad ones, one for people on each side, with
        /// a chamber above where the portcullis is worked.
        /// </summary>
        private void CityGate(int gate)
        {
            C.Street street = C.MainStreets[gate];
            Bay bay = AtWall(street.Theta);
            float half = street.Width * 0.5f + 0.4f, front = GateFront, back = 2.1f;
            foreach (float s in new[] { -1f, 1f })
            {
                Tower(bay, s * (half + TowerHalf), gate * 7 + (s > 0f ? 3 : 0), TowerRoof + 1.3f);
            }

            List<Hole> holes = WaysThrough(half);
            MeshBuilder stone = Mesh(Part.Facade), trim = Mesh(Part.Trim), brick = Mesh(Part.Brick);
            stone.Tint = Tufa * 1.06f;
            List<Hole> toCountry = Windows(half, true), toTown = Windows(half, false);
            Panel(stone, bay, -half, half, 0f, WalkY, holes, front);
            Panel(stone, bay, -half, half, WalkY, WalkY + 3.9f, toCountry, front);
            Panel(stone, bay, -half, half, 0f, WalkY, holes, back, inside: true);
            Panel(stone, bay, -half, half, WalkY, WalkY + 3.9f, toTown, back, inside: true);
            stone.Tint = Color.white;
            foreach (Hole hole in holes)
            {
                var here = new Bay(bay.At(hole.X, 0f, front), bay.Along, bay.Out);
                float deep = back - front;
                stone.Tint = Tufa * 0.75f;
                Passage(stone, here, hole.Arch, 0f, 0.9f);
                Passage(stone, here, hole.Arch, deep - 0.9f, deep);
                stone.Tint = Color.white;
                brick.Tint = Color.white * 0.5f;
                Passage(brick, here, hole.Arch, 0.9f, deep - 0.9f);
                brick.Tint = Color.white;
                ArchStones(trim, here, hole.Arch, 0f, 0.1f, hole.Half > 1.5f ? 0.5f : 0.3f, hole.Half > 1.5f ? 15 : 9);
                var far = new Bay(bay.At(hole.X, 0f, back), -bay.Along, -bay.Out);
                ArchStones(trim, far, hole.Arch, 0f, 0.08f, hole.Half > 1.5f ? 0.45f : 0.28f, hole.Half > 1.5f ? 15 : 9);
                foreach (float s in new[] { -1f, 1f })
                {
                    _collision.Quad(here.At(s * hole.Half, 0f, 0f), here.At(s * hole.Half, 0f, deep), here.At(s * hole.Half, hole.Top, deep), here.At(s * hole.Half, hole.Top, 0f), bay.Along * -s);
                }
            }

            Hole main = holes[holes.Count / 2];
            bool shut = roadsOpen && gate >= InvasionRoads.Gates;
            // The grating hangs drawn up in its slot; its points show under the crown of the arch.
            var slot = new Bay(bay.At(0f, 0f, front), bay.Along, bay.Out);
            Portcullis(slot, main.Arch, SlotIn, shut ? 0.02f : main.Top - 1.1f);
            if (shut)
            {
                foreach (Hole hole in holes)
                {
                    ShutLeaves(bay, hole, front + 2f);
                }
            }

            // The leaves stand open against the sides of the passage; in an invasion doors hang there that a ram can break (CityDoors).
            foreach (float s in roadsOpen ? new float[0] : new[] { -1f, 1f })
            {
                MeshBuilder wood = Mesh(Part.Wood), iron = Mesh(Part.Iron);
                wood.Tint = OldOak * 0.85f;
                Vector3 leaf = slot.At(s * (main.Half - 0.09f), main.Spring * 0.5f + 0.35f, 2.0f + main.Half * 0.5f);
                wood.Box(leaf, new Vector3(0.12f, main.Spring + 0.5f, main.Half), bay.FacingOut);
                foreach (float y in new[] { 0.7f, 2.0f, 3.2f })
                {
                    iron.Box(leaf + Vector3.up * (y - main.Spring * 0.5f - 0.35f) - bay.Along * (s * 0.07f), new Vector3(0.03f, 0.13f, main.Half * 0.96f), bay.FacingOut);
                }

                wood.Tint = Color.white;
            }

            // Pilasters and cornices on both faces, as on the city gates of Rome.
            foreach ((float depth, float n) in new[] { (front, -1f), (back, 1f) })
            {
                foreach (float y in new[] { WalkY - 0.35f, WalkY + 3.7f })
                {
                    trim.Box(bay.At(0f, y, depth + n * 0.14f), new Vector3(half * 2f, 0.3f, 0.34f), bay.FacingOut);
                    trim.Box(bay.At(0f, y + 0.2f, depth + n * 0.2f), new Vector3(half * 2f, 0.12f, 0.5f), bay.FacingOut);
                }
            }

            // The chamber above, on the level of the walk.
            Stop(bay, -half, half, WalkY - 0.6f, WalkY + 3.9f, 0.6f, toCountry, front);
            Stop(bay, -half, half, WalkY - 0.6f, WalkY + 3.9f, 0.6f, toTown, back - 0.6f);
            Stop(bay, -half, half, 0f, WalkY - 0.6f, 0.6f, holes, front);
            Stop(bay, -half, half, 0f, WalkY - 0.6f, 0.6f, holes, back - 0.6f);
            stone.Tint = new Color(0.66f, 0.60f, 0.52f);
            Panel(stone, bay, -half, half, WalkY, WalkY + 3.9f, toCountry, front + 0.6f, inside: true);
            Panel(stone, bay, -half, half, WalkY, WalkY + 3.9f, toTown, back - 0.6f);
            foreach (Hole w in toCountry)
            {
                Reveal(stone, bay, w, front, front + 0.6f);
            }

            foreach (Hole w in toTown)
            {
                Reveal(stone, bay, w, back - 0.6f, back);
            }

            stone.Tint = Color.white;
            Floor(Part.Walkway, new Color(0.62f, 0.58f, 0.52f), Part.Wood, OldOak * 0.5f, bay.At(-half, WalkY + 0.012f, front), bay.At(half, WalkY + 0.012f, front), bay.At(half, WalkY + 0.012f, back), bay.At(-half, WalkY + 0.012f, back), 0.02f);
            Floor(Part.Walkway, new Color(0.74f, 0.70f, 0.64f), Part.Wood, OldOak * 0.55f, bay.At(-half, WalkY + 3.9f, front), bay.At(half, WalkY + 3.9f, front), bay.At(half, WalkY + 3.9f, back), bay.At(-half, WalkY + 3.9f, back), 0.3f);
            stone.Tint = Tufa;
            foreach (float depth in new[] { front + 0.24f, back - 0.24f })
            {
                int count = Mathf.RoundToInt(half * 2f / 1.75f);
                stone.Box(bay.At(0f, WalkY + 4.22f, depth), new Vector3(half * 2f, 0.64f, 0.46f), bay.FacingOut);
                for (int i = 0; i < count; i++)
                {
                    stone.Box(bay.At(Mathf.Lerp(-half, half, (i + 0.5f) / count), WalkY + 4.9f, depth), new Vector3(0.95f, 0.75f, 0.46f), bay.FacingOut);
                }
            }

            stone.Tint = Color.white;
            For(Detail.Inside, () => Windlass(bay, front, ropes: !roadsOpen || shut)); // elsewhere they are there to be cut
            _lot.Rooms.Add(new RomanCityView.Box(bay.At(0f, WalkY + 1.8f, (front + back) * 0.5f), bay.FacingOut, new Vector3(half * 2f, 4f, back - front)));
            foreach (float s in new[] { -1f, 1f })
            {
                HangCloth(new Bay(bay.At(0f, 0f, back), -bay.Along, -bay.Out), s * (half + TowerHalf), 6.6f, -0.42f, 1.5f, 4.1f, 4, Madder);
            }
        }

        /// <summary>Both leaves of a way through a gate shut and barred: nobody gets in or out.</summary>
        private void ShutLeaves(Bay bay, Hole hole, float depth)
        {
            MeshBuilder wood = Mesh(Part.Wood), iron = Mesh(Part.Iron);
            float leaf = hole.Half - 0.02f; // they reach up behind the crown of the arch, where nobody sees them
            foreach (float s in new[] { -1f, 1f })
            {
                wood.Tint = OldOak * (s > 0f ? 0.85f : 0.8f);
                wood.Box(bay.At(hole.X + s * (leaf * 0.5f + 0.01f), hole.Top * 0.5f, depth), new Vector3(leaf, hole.Top, 0.12f), bay.FacingOut);
                for (float y = 0.7f; y < hole.Spring; y += 1.2f)
                {
                    iron.Box(bay.At(hole.X + s * (leaf * 0.5f + 0.01f), y, depth - 0.07f), new Vector3(leaf * 0.94f, 0.13f, 0.03f), bay.FacingOut);
                }
            }

            wood.Tint = OldOak;
            wood.Box(bay.At(hole.X, 1.5f, depth + 0.16f), new Vector3(hole.Half * 2f, 0.22f, 0.2f), bay.FacingOut); // the bar, on the town's side
            wood.Tint = Color.white;
            _collision.Box(bay.At(hole.X, hole.Top * 0.5f, depth + 0.05f), new Vector3(hole.Half * 2f, hole.Top, 0.4f), bay.FacingOut);
        }

        /// <summary>The ways through a gate of this half width: for carts in the middle, and beside it for people.</summary>
        private static List<Hole> WaysThrough(float half)
        {
            bool broad = half > 5f;
            float wide = broad ? 5.4f : 5.0f, rise = wide * 0.5f;
            var holes = new List<Hole>();
            if (broad)
            {
                float side = (half + wide * 0.5f) * 0.5f + 0.05f, narrow = Mathf.Min(1.9f, half - wide * 0.5f - 0.9f);
                holes.Add(new Hole(-side, narrow, 0f, 2.3f, narrow * 0.5f));
                holes.Add(new Hole(0f, wide, 0f, 3.2f, rise));
                holes.Add(new Hole(side, narrow, 0f, 2.3f, narrow * 0.5f));
            }
            else
            {
                holes.Add(new Hole(0f, wide, 0f, 3.2f, rise));
            }

            return holes;
        }

        /// <summary>The windows of the chamber over a gate.</summary>
        private static List<Hole> Windows(float half, bool outside)
        {
            var all = new List<Hole>();
            int count = Mathf.Max(3, Mathf.RoundToInt(half * 2f / 2.4f));
            for (int i = 0; i < count; i++)
            {
                all.Add(new Hole(Mathf.Lerp(-half, half, (i + 0.5f) / count), outside ? 0.8f : 1.1f, WalkY + 1.0f, WalkY + 2.2f, outside ? 0.4f : 0.5f));
            }

            return all;
        }

        /// <summary>The drum and ropes that lift the grating, and shields on the walls.</summary>
        private void Windlass(Bay bay, float front, bool ropes)
        {
            MeshBuilder wood = Mesh(Part.Wood);
            wood.Tint = OldOak;
            foreach (float s in new[] { -1f, 1f })
            {
                wood.Box(bay.At(s * 1.7f, WalkY + 0.75f, front + 1.25f), new Vector3(0.24f, 1.5f, 0.3f), bay.FacingOut);
                for (int i = 0; i < 4; i++)
                {
                    float a = i * Mathf.PI * 0.5f + 0.4f;
                    Vector3 hub = bay.At(s * 1.95f, WalkY + 1.25f, front + 1.25f);
                    wood.Box(hub + (Vector3.up * Mathf.Sin(a) + bay.Out * Mathf.Cos(a)) * 0.32f, new Vector3(0.07f, 0.07f, 0.64f), Quaternion.LookRotation(Vector3.up * Mathf.Sin(a) + bay.Out * Mathf.Cos(a)));
                }

                _collision.Box(bay.At(s * 1.8f, WalkY + 0.75f, front + 1.25f), new Vector3(0.6f, 1.5f, 1.0f), bay.FacingOut);
            }

            wood.Cylinder(bay.At(-1.75f, WalkY + 1.25f, front + 1.25f), bay.Along, 0.17f, 0.17f, 3.5f, 9);
            wood.Tint = Hemp;
            foreach (float x in RopesAt)
            {
                if (ropes)
                {
                    wood.Cylinder(bay.At(x, WalkY, front + 1.1f), Vector3.up, 0.03f, 0.03f, 1.25f, 5, caps: false);
                }

                wood.Cylinder(bay.At(x - 0.08f, WalkY + 1.25f, front + 1.25f), bay.Along, 0.2f, 0.2f, 0.16f, 9);
            }

            wood.Tint = Color.white;
            _collision.Box(bay.At(0f, WalkY + 1.1f, front + 1.25f), new Vector3(3.4f, 0.6f, 0.4f), bay.FacingOut);
        }

        // ------------------------------------------------------------------ simple furniture

        private void Table(Vector3 foot, Quaternion turn, float wide, float deep, float tall = 0.75f)
        {
            MeshBuilder wood = Mesh(Part.Wood);
            wood.Tint = OldOak * 1.1f;
            wood.Box(foot + Vector3.up * (tall - 0.035f), new Vector3(wide, 0.07f, deep), turn);
            foreach (float x in new[] { -1f, 1f })
            {
                foreach (float z in new[] { -1f, 1f })
                {
                    wood.Box(foot + turn * new Vector3(x * (wide * 0.5f - 0.08f), tall * 0.5f - 0.03f, z * (deep * 0.5f - 0.08f)), new Vector3(0.08f, tall - 0.07f, 0.08f), turn);
                }
            }

            wood.Tint = Color.white;
        }

        private void Stool(Vector3 foot)
        {
            MeshBuilder wood = Mesh(Part.Wood);
            wood.Tint = OldOak * 0.95f;
            wood.Cylinder(foot + Vector3.up * 0.4f, Vector3.up, 0.19f, 0.2f, 0.06f, 9);
            for (int i = 0; i < 3; i++)
            {
                float a = i * Mathf.PI * 2f / 3f;
                var way = new Vector3(Mathf.Cos(a), 0f, Mathf.Sin(a));
                wood.Cylinder(foot + way * 0.18f, Vector3.up - way * 0.18f, 0.025f, 0.03f, 0.42f, 5, caps: false);
            }

            wood.Tint = Color.white;
        }

        private void Bench(Vector3 foot, Quaternion turn, float wide, Part part = Part.Wood)
        {
            MeshBuilder m = Mesh(part);
            Color before = m.Tint;
            m.Tint = part == Part.Wood ? OldOak : before;
            m.Box(foot + Vector3.up * 0.43f, new Vector3(wide, 0.08f, 0.36f), turn);
            foreach (float s in new[] { -1f, 1f })
            {
                m.Box(foot + turn * new Vector3(s * (wide * 0.5f - 0.15f), 0.2f, 0f), new Vector3(0.12f, 0.4f, 0.32f), turn);
            }

            m.Tint = before;
            _collision.Box(foot + Vector3.up * 0.23f, new Vector3(wide, 0.46f, 0.36f), turn);
        }
    }
}
