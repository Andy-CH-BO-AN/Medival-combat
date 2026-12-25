using System;
using System.Collections.Generic;
using UnityEngine;

namespace MedievalCombat.Arena
{
    /// <summary>
    /// The tools of the trade, and houses. Each house stands in its own space: ridge along X, front to
    /// -Z, ground at 0. Plaster lies between hewn posts that are never quite straight, upper floors jut
    /// out over the street, and old roofs dip in the middle.
    /// </summary>
    public abstract partial class MedievalPlace
    {
        // ------------------------------------------------------------------ medieval houses & key buildings

        protected readonly struct HouseSpec
        {
            public readonly float X, Z, Yaw, Width, Depth, WallH, RoofH;
            public readonly WallKind Wall;
            public readonly RoofKind Roof;
            public readonly bool Chimney;
            public readonly bool Smoke;
            public readonly bool TwoStory;
            /// <summary>The end that is built on to another house, -1 or 1 along X: no eaves there, which would hang in the room behind.</summary>
            public readonly float Joins;

            public HouseSpec(float x, float z, float yaw, float w, float d, float wallH, float roofH,
                WallKind wall, RoofKind roof, bool chimney = false, bool smoke = false, bool twoStory = false, float joins = 0f)
            {
                X = x; Z = z; Yaw = yaw; Width = w; Depth = d; WallH = wallH; RoofH = roofH;
                Wall = wall; Roof = roof; Chimney = chimney; Smoke = smoke; TwoStory = twoStory; Joins = joins;
            }
        }
        protected enum RoofKind { Thatch, ClayTile, ClayDark, Slate }
        protected enum WallKind { Plaster, PlasterWarm, Stone, WoodBarn }

        protected const float Plinth = 0.55f;

        protected static readonly Color[] ShutterPaints =
        {
            new Color(0.95f, 0.85f, 0.72f), new Color(0.66f, 0.82f, 0.68f), new Color(0.62f, 0.76f, 0.9f),
            new Color(1.15f, 0.62f, 0.5f), new Color(0.85f, 0.8f, 0.74f),
        };

        protected Matrix4x4 _place = Matrix4x4.identity;
        protected System.Random _detail;
        private float _shade = 1f, _weather = 1f;

        // ------------------------------------------------------------------ the tools of the trade

        protected float Next(float from, float to) => Mathf.Lerp(from, to, (float)_detail.NextDouble());

        protected void At(Vector3 position, Quaternion rotation) => _place = Matrix4x4.TRS(position, rotation, Vector3.one);

        protected void AtTown() => _place = Matrix4x4.identity;

        /// <summary>Builds something in its own space within the present one.</summary>
        protected void Within(Vector3 position, Quaternion rotation, Action build)
        {
            Matrix4x4 before = _place;
            _place = before * Matrix4x4.TRS(position, rotation, Vector3.one);
            build();
            _place = before;
        }

        /// <summary>A tint near <paramref name="level"/>; <paramref name="age"/> is how much dirt, streaks and moss show.</summary>
        protected Color32 Tone(float level, float spread = 0.1f, float age = 1f)
        {
            float l = level * _shade * Next(1f - spread, 1f + spread), warm = Next(-0.035f, 0.035f);
            return TownMesh.Paint(new Color(l * (1f + warm), l, l * (1f - warm)), age * _weather);
        }

        protected Color32 Dye(Color color, float age = 1f) => TownMesh.Paint(color * _shade, age * _weather);

        /// <summary>
        /// Builds what is under a roof: out of the rain, so nothing has aged it, and as dark as
        /// <paramref name="shade"/> says, because light from the sky reaches everything alike.
        /// </summary>
        protected void Indoors(float shade, Action build)
        {
            (float shade, float weather) before = (_shade, _weather);
            (_shade, _weather) = (shade, 0f);
            build();
            (_shade, _weather) = before;
        }

        /// <summary>A surface that faces <paramref name="facing"/>, whichever way its U and V run.</summary>
        protected static void Sheet(TownMesh mesh, int nu, int nv, Func<float, float, Vector3> f, Color32 color, Vector3 facing)
        {
            Vector3 du = f(0.6f, 0.5f) - f(0.4f, 0.5f), dv = f(0.5f, 0.6f) - f(0.5f, 0.4f);
            mesh.Surface(nu, nv, f, (_, __) => color, Vector3.Dot(Vector3.Cross(dv, du), facing) < 0f);
        }

        /// <summary>A flat triangle seen from both sides, its texture upright and in metres.</summary>
        protected static void Triangle(TownMesh mesh, Vector3 a, Vector3 b, Vector3 top, Color32 color)
        {
            Vector3 n = Vector3.Cross(b - a, top - a).normalized, along = (b - a).normalized, up = Vector3.Cross(n, along);
            foreach (float side in new[] { 1f, -1f })
            {
                int i = mesh.Vertex(a, n * side, Vector2.zero, color);
                mesh.Vertex(b, n * side, new Vector2(Vector3.Distance(a, b), 0f), color);
                mesh.Vertex(top, n * side, new Vector2(Vector3.Dot(top - a, along), Vector3.Dot(top - a, up)), color);
                if (side > 0f)
                {
                    mesh.Triangle(i, i + 1, i + 2);
                }
                else
                {
                    mesh.Triangle(i, i + 2, i + 1);
                }
            }
        }

        protected void Beam(Vector3 a, Vector3 b, float width, float depth, Vector3 face, Color32 color, float taper = 1f) =>
            Fine(Part.Timber).Beam(a, b, width, depth, face, color, Next(0f, 9f), taper);

        // ------------------------------------------------------------------ houses

        protected void BuildHouse(HouseSpec h)
        {
            Quaternion turn = Quaternion.Euler(0f, h.Yaw, 0f);
            var foot = new Vector3(h.X, 0f, h.Z);
            Stand(foot, h.Yaw, h.Width, h.Depth);
            At(foot, turn);
            float half = h.Width * 0.5f, deep = h.Depth * 0.5f;
            bool stone = h.Wall == WallKind.Stone, barn = h.Wall == WallKind.WoodBarn;
            Part plaster = h.Wall == WallKind.PlasterWarm ? Part.PlasterWarm : Part.Plaster;
            float timber = Next(0.8f, 1.15f);
            Color paint = ShutterPaints[_detail.Next(ShutterPaints.Length)];
            Fine(Part.StoneWall).Box(new Vector3(-half - 0.09f, -0.3f, -deep - 0.09f), new Vector3(half + 0.09f, Plinth, deep + 0.09f), Tone(0.95f));

            float upper = deep;
            if (stone)
            {
                StoneWalls(half, deep, h.WallH, h.RoofH);
                foreach (float side in new[] { -1f, 1f })
                {
                    foreach (float x in new[] { -half * 0.6f, half * 0.6f })
                    {
                        Window(new Vector3(x, 1.9f, side * deep), side, 0.7f, 0.95f, true, paint, true);
                        Window(new Vector3(x, h.WallH - 1.15f, side * deep), side, 0.7f, 0.95f, true, paint, true);
                    }
                }

                Window(new Vector3(0f, h.WallH - 1.15f, -deep), -1f, 0.7f, 0.95f, true, paint, true);
            }
            else if (barn)
            {
                Boards(half, deep, h.WallH, h.RoofH, timber);
            }
            else if (h.TwoStory)
            {
                float floor = Plinth + (h.WallH - Plinth) * 0.5f;
                upper = deep + 0.34f;
                Storey(plaster, half, deep, Plinth, floor, timber, paint, true);
                Fine(Part.WoodPlanks).Box(new Vector3(-half, floor - 0.05f, -upper), new Vector3(half, floor + 0.02f, upper), Tone(0.5f));
                for (float x = -half + 0.12f; x < half; x += 0.52f)
                {
                    Beam(new Vector3(x, floor - 0.12f, -upper - 0.05f), new Vector3(x, floor - 0.12f, upper + 0.05f), 0.14f, 0.17f, Vector3.up, Tone(timber));
                }

                Storey(plaster, half, upper, floor, h.WallH, timber, paint, false);
            }
            else
            {
                Storey(plaster, half, deep, Plinth, h.WallH, timber, paint, true);
            }

            if (!stone && !barn)
            {
                Gables(plaster, half, upper, h.WallH, h.RoofH, timber);
            }

            Door(new Vector3(0f, 0f, -deep), timber, stone);
            bool thatch = h.Roof == RoofKind.Thatch;
            float verge = thatch ? 0.45f : 0.38f, less = verge * Mathf.Abs(h.Joins);
            GableRoof(RoofPart(h.Roof), new Vector3(-0.5f * verge * h.Joins, h.WallH, 0f), Vector3.right, h.Width - less, upper * 2f, h.RoofH, thatch ? 0.6f : 0.42f, verge);
            if (h.Chimney)
            {
                var at = new Vector3(half * 0.56f, h.WallH, deep * 0.3f);
                float top = h.WallH + h.RoofH + 0.95f;
                Chimney(at, top);
                if (h.Smoke)
                {
                    _chimneyTops.Add(_place.MultiplyPoint3x4(new Vector3(at.x, top + 0.35f, at.z)));
                }
            }

            AgainstTheWalls(half, deep, barn);
            AtTown();
            MeshBuilder col = stone ? _colStone : _colWood;
            col.Box(foot + Vector3.up * ((h.WallH + h.RoofH * 0.5f) * 0.5f), new Vector3(h.Width + 0.2f, h.WallH + h.RoofH * 0.5f, h.Depth + 0.2f), turn);
        }

        protected static Part RoofPart(RoofKind roof) => roof switch
        {
            RoofKind.ClayTile => Part.RoofTile,
            RoofKind.ClayDark => Part.RoofTileDark,
            RoofKind.Slate => Part.RoofSlate,
            _ => Part.RoofThatch,
        };

        /// <summary>One floor of a timber-framed house: four plastered walls between posts, rails and braces.</summary>
        protected void Storey(Part plaster, float half, float deep, float y0, float y1, float timber, Color paint, bool ground)
        {
            for (int k = 0; k < 4; k++)
            {
                bool side = k < 2; // the long sides, front first; then the gable ends
                float turn = k == 0 ? 180f : k == 1 ? 0f : k == 2 ? 90f : -90f;
                float reach = side ? half : deep, outwards = side ? deep : half;
                bool front = k == 0;
                Within(Vector3.zero, Quaternion.Euler(0f, turn, 0f), () => FramedWall(plaster, reach, outwards, y0, y1, timber, paint, ground, front, side));
            }
        }

        /// <summary>Where <see cref="FramedWall"/> has windows, along it.</summary>
        protected static List<Opening> WindowsIn(float reach, float y0, float y1, bool ground, bool front, bool side)
        {
            var windows = new List<Opening>();
            int bays = BaysOf(reach, side);
            float bay = reach * 2f / bays, tall = WindowHeight(y0, y1);
            for (int i = 0; i < bays; i++)
            {
                if (HasWindow(i, bays, ground, front, side))
                {
                    windows.Add(new Opening(-reach + bay * (i + 0.5f), y1 - 0.42f - tall, 0.31f, tall));
                }
            }

            return windows;
        }

        private static int BaysOf(float reach, bool side) => side && reach > 3.9f ? 5 : 3;

        private static float WindowHeight(float y0, float y1) => Mathf.Min(0.95f, y1 - y0 - 0.85f);

        private static bool HasWindow(int i, int bays, bool ground, bool front, bool side)
        {
            bool end = i == 0 || i == bays - 1, centre = i == bays / 2;
            return !(centre && front && ground) && (side ? (bays == 3 ? !centre || !ground : !end && (!centre || !ground)) : centre && !ground);
        }

        /// <summary>A framed wall facing +Z, <paramref name="outwards"/> from the middle.</summary>
        /// <param name="holes">The doors and windows of the wall behind, which is there already: only the timber is drawn, and what is in the windows.</param>
        protected void FramedWall(Part plaster, float reach, float outwards, float y0, float y1, float timber, Color paint, bool ground, bool front, bool side, List<Opening> holes = null)
        {
            float seed = Next(0f, 900f);
            bool pierced = holes != null;
            int way = pierced ? holes.FindIndex(o => o.Sill < y0) : -1; // in
            if (!pierced)
            {
                Sheet(Fine(plaster), Mathf.CeilToInt(reach * 2f / 0.55f), 5, (u, v) =>
                {
                    float x = Mathf.Lerp(-reach, reach, u), y = Mathf.Lerp(y1, y0, v);
                    return new Vector3(x, y, outwards + (Noise(x + seed, y * 1.3f, 0.8f) - 0.5f) * 0.045f);
                }, Tone(1f, 0.05f), Vector3.forward);
            }

            int bays = BaysOf(reach, side);
            float bay = reach * 2f / bays, face = outwards + 0.035f;
            for (int i = 0; i <= bays; i++)
            {
                float x = -reach + bay * i;
                bool corner = i == 0 || i == bays;
                float wide = corner ? 0.24f : Next(0.15f, 0.2f), lean = Next(-0.03f, 0.03f);
                Beam(new Vector3(x - lean, y0 - 0.02f, face), new Vector3(x + lean, y1, face), wide, corner ? 0.24f : 0.13f, Vector3.forward, Tone(timber));
            }

            foreach (float y in new[] { y0 + 0.09f, y1 - 0.09f })
            {
                if (way >= 0 && y < y1 - 0.5f)
                {
                    // The sill beam runs on both sides of the way in.
                    foreach (float s in new[] { -1f, 1f })
                    {
                        Beam(new Vector3(holes[way].X + s * (holes[way].Half + 0.02f), y, face + 0.012f), new Vector3(s * (reach + 0.05f), y, face + 0.012f), 0.2f, 0.15f, Vector3.forward, Tone(timber));
                    }

                    continue;
                }

                Beam(new Vector3(-reach - 0.05f, y + Next(-0.015f, 0.015f), face + 0.012f), new Vector3(reach + 0.05f, y + Next(-0.015f, 0.015f), face + 0.012f), 0.2f, 0.15f, Vector3.forward, Tone(timber));
            }

            float middle = (y0 + y1) * 0.5f, window = WindowHeight(y0, y1);
            for (int i = 0; i < bays; i++)
            {
                float x = -reach + bay * (i + 0.5f), hand = i < bays / 2 ? 1f : -1f;
                bool end = i == 0 || i == bays - 1, centre = i == bays / 2;
                if (pierced ? way >= 0 && Mathf.Abs(holes[way].X - x) < bay * 0.5f : centre && front && ground)
                {
                    continue; // the door
                }

                bool open = pierced ? holes.Exists(o => Mathf.Abs(o.X - x) < bay * 0.5f) : HasWindow(i, bays, ground, front, side);
                float mid = y1 - 0.42f - window * 0.5f;
                if (open)
                {
                    float sill = mid - window * 0.5f - 0.1f;
                    Beam(new Vector3(x - bay * 0.5f, sill, face), new Vector3(x + bay * 0.5f, sill, face), 0.14f, 0.13f, Vector3.forward, Tone(timber));
                    if (sill - y0 > 0.6f)
                    {
                        // A cross of short braces under the sill.
                        Beam(new Vector3(x - bay * 0.42f, y0 + 0.12f, face - 0.012f), new Vector3(x + bay * 0.42f, sill, face - 0.012f), 0.11f, 0.12f, Vector3.forward, Tone(timber));
                        Beam(new Vector3(x + bay * 0.42f, y0 + 0.12f, face - 0.02f), new Vector3(x - bay * 0.42f, sill, face - 0.02f), 0.11f, 0.12f, Vector3.forward, Tone(timber));
                    }

                    Window(new Vector3(x, mid, outwards), 1f, 0.62f, window, bay > 1.45f, paint, pierced || !ground || _detail.Next(3) > 0, false, pierced);
                }
                else
                {
                    Beam(new Vector3(x - bay * 0.5f, middle, face), new Vector3(x + bay * 0.5f, middle, face), 0.13f, 0.13f, Vector3.forward, Tone(timber));
                    if (end)
                    {
                        // The long brace that keeps the corner from racking.
                        Beam(new Vector3(x + hand * bay * 0.46f, y0 + 0.1f, face - 0.01f), new Vector3(x - hand * bay * 0.42f, y1 - 0.12f, face - 0.01f), 0.16f, 0.12f, Vector3.forward, Tone(timber));
                    }
                }
            }
        }

        protected void Gables(Part plaster, float half, float deep, float wall, float rise, float timber)
        {
            foreach (float side in new[] { -1f, 1f })
            {
                float x = side * half, face = side * (half + 0.035f);
                Triangle(Fine(plaster), new Vector3(x, wall, -deep), new Vector3(x, wall, deep), new Vector3(x, wall + rise, 0f), Tone(1f, 0.05f));
                float collar = rise * 0.46f, reach = deep * (1f - 0.46f);
                Beam(new Vector3(face, wall + collar, -reach), new Vector3(face, wall + collar, reach), 0.16f, 0.13f, Vector3.right, Tone(timber));
                Beam(new Vector3(face, wall, 0f), new Vector3(face, wall + rise - 0.05f, 0f), 0.17f, 0.13f, Vector3.right, Tone(timber));
                foreach (float z in new[] { -1f, 1f })
                {
                    Beam(new Vector3(face, wall, z * deep), new Vector3(face, wall + rise, 0f), 0.2f, 0.12f, Vector3.right, Tone(timber));
                    Beam(new Vector3(face, wall, z * deep * 0.52f), new Vector3(face, wall + collar, z * deep * 0.3f), 0.14f, 0.12f, Vector3.right, Tone(timber));
                }
            }
        }

        protected void StoneWalls(float half, float deep, float wall, float rise)
        {
            TownMesh stone = Fine(Part.StoneWall);
            Color32 tone = Tone(1f, 0.04f);
            stone.Box(new Vector3(-half, 0f, -deep), new Vector3(half, wall, deep), tone);
            stone.Box(new Vector3(-half - 0.06f, wall * 0.52f, -deep - 0.06f), new Vector3(half + 0.06f, wall * 0.52f + 0.16f, deep + 0.06f), Tone(1.1f));
            foreach (float side in new[] { -1f, 1f })
            {
                Triangle(stone, new Vector3(side * half, wall, -deep), new Vector3(side * half, wall, deep), new Vector3(side * half, wall + rise, 0f), tone);
                Window(new Vector3(side * half, wall + rise * 0.3f, 0f), side, 0.5f, 0.7f, false, Color.white, true, true);
                foreach (float z in new[] { -1f, 1f })
                {
                    Quoins(new Vector3(side * half, 0f, z * deep), side, z, wall);
                }
            }
        }

        /// <summary>Dressed blocks up a corner, long and short by turns.</summary>
        protected void Quoins(Vector3 corner, float sideX, float sideZ, float height)
        {
            bool turn = false;
            for (float y = 0f; y < height - 0.1f; y += 0.36f)
            {
                turn = !turn;
                float x = turn ? 0.56f : 0.32f, z = turn ? 0.32f : 0.56f, top = Mathf.Min(height, y + 0.34f);
                var a = new Vector3(corner.x + sideX * 0.03f, y, corner.z + sideZ * 0.03f);
                var b = new Vector3(corner.x - sideX * x, top, corner.z - sideZ * z);
                Fine(Part.StoneWall).Box(Vector3.Min(a, b), Vector3.Max(a, b), Tone(1.12f, 0.12f), Next(0f, 5f));
            }
        }

        /// <summary>Upright boards all round, up into the gables.</summary>
        protected void Boards(float half, float deep, float wall, float rise, float timber)
        {
            Fine(Part.WoodPlanks).Box(new Vector3(-half + 0.05f, 0f, -deep + 0.05f), new Vector3(half - 0.05f, wall, deep - 0.05f), Tone(0.35f));
            foreach (float side in new[] { -1f, 1f })
            {
                Row(-half, half, x => new Vector3(x, 0f, side * deep), _ => wall, Vector3.forward);
                Row(-deep, deep, z => new Vector3(side * half, 0f, z), z => wall + rise * (1f - Mathf.Abs(z) / deep) - 0.03f, Vector3.right);
                Triangle(Fine(Part.WoodPlanks), new Vector3(side * (half - 0.05f), wall, -deep), new Vector3(side * (half - 0.05f), wall, deep), new Vector3(side * (half - 0.05f), wall + rise, 0f), Tone(0.35f));
                foreach (float z in new[] { -1f, 1f })
                {
                    Beam(new Vector3(side * half, 0f, z * deep), new Vector3(side * half, wall, z * deep), 0.24f, 0.24f, Vector3.forward, Tone(timber * 0.9f));
                }

                Beam(new Vector3(-half - 0.1f, wall - 0.1f, side * (deep + 0.05f)), new Vector3(half + 0.1f, wall - 0.1f, side * (deep + 0.05f)), 0.18f, 0.12f, Vector3.forward, Tone(timber * 0.9f));
            }

            void Row(float from, float to, Func<float, Vector3> at, Func<float, float> top, Vector3 face)
            {
                for (float s = from; s < to - 0.03f;)
                {
                    float wide = Mathf.Min(Next(0.17f, 0.29f), to - s);
                    Vector3 p = at(s + wide * 0.5f) + face * Next(-0.015f, 0.015f);
                    Beam(p + Vector3.up * (Plinth - 0.12f + Next(-0.05f, 0.05f)), p + Vector3.up * top(s + wide * 0.5f), wide - 0.012f, 0.05f, face, Tone(timber * 1.12f, 0.16f));
                    s += wide;
                }
            }
        }

        /// <summary>A leaded window in a wall across Z (or across X with <paramref name="gable"/>), with shutters thrown open.</summary>
        /// <param name="pierced">The wall has a hole here, and daylight comes in through the glass.</param>
        protected void Window(Vector3 at, float side, float wide, float tall, bool shutters, Color paint, bool glazed, bool gable = false, bool pierced = false)
        {
            Within(at, Quaternion.Euler(0f, (side > 0f ? 0f : 180f) + (gable ? 90f : 0f), 0f), () =>
            {
                float w = wide * 0.5f, t = tall * 0.5f;
                if (pierced)
                {
                    LeadedPanes(w, t);
                }
                else
                {
                    Fine(glazed ? Part.Glass : Part.Opening).Quad(new Vector3(-w, -t, 0.03f), new Vector3(-w, t, 0.03f), new Vector3(w, t, 0.03f), new Vector3(w, -t, 0.03f), Tone(1f));
                    Fine(glazed ? Part.Glass : Part.Opening).Quad(new Vector3(w, -t, 0.03f), new Vector3(w, t, 0.03f), new Vector3(-w, t, 0.03f), new Vector3(-w, -t, 0.03f), Tone(1f));
                }

                foreach (float x in new[] { -1f, 1f })
                {
                    Beam(new Vector3(x * (w + 0.03f), -t - 0.06f, 0.06f), new Vector3(x * (w + 0.03f), t + 0.06f, 0.06f), 0.09f, 0.15f, Vector3.forward, Tone(0.95f));
                }

                Beam(new Vector3(-w - 0.13f, t + 0.06f, 0.07f), new Vector3(w + 0.13f, t + 0.06f, 0.07f), 0.12f, 0.18f, Vector3.forward, Tone(0.95f));
                Beam(new Vector3(-w - 0.16f, -t - 0.05f, 0.1f), new Vector3(w + 0.16f, -t - 0.05f, 0.1f), 0.08f, 0.26f, Vector3.forward, Tone(1.05f));
                Beam(new Vector3(0f, -t, 0.06f), new Vector3(0f, t, 0.06f), 0.055f, 0.09f, Vector3.forward, Tone(0.95f));
                if (glazed)
                {
                    Beam(new Vector3(-w, t * 0.3f, 0.06f), new Vector3(w, t * 0.3f, 0.06f), 0.05f, 0.08f, Vector3.forward, Tone(0.95f));
                    foreach (float pane in new[] { -0.5f, 0.5f })
                    {
                        for (int i = -2; i <= 2; i++)
                        {
                            // Lead between little diamond panes, cut off at the frame.
                            foreach (float lean in new[] { -1f, 1f })
                            {
                                float cx = pane * w, y = i * t * 0.42f, reach = Mathf.Min(w * 0.5f, (t - Mathf.Abs(y)) / 1.4f);
                                Fine(Part.Iron).Beam(new Vector3(cx - reach, y - lean * reach * 1.4f, 0.036f), new Vector3(cx + reach, y + lean * reach * 1.4f, 0.036f), 0.012f, 0.012f, Vector3.forward, Dye(Color.white));
                            }
                        }
                    }
                }

                if (!shutters)
                {
                    return;
                }

                foreach (float x in new[] { -1f, 1f })
                {
                    float open = Next(4f, 22f);
                    Within(new Vector3(x * (w + 0.09f), 0f, 0.13f), Quaternion.Euler(0f, -x * open, 0f), () =>
                    {
                        const int boards = 3;
                        float board = wide * 0.5f / boards;
                        for (int i = 0; i < boards; i++)
                        {
                            float c = x * board * (i + 0.5f), l = Next(0.86f, 1.08f);
                            Beam(new Vector3(c, -t - 0.02f, 0f), new Vector3(c, t + 0.02f, 0f), board - 0.008f, 0.03f, Vector3.forward, Dye(paint * (l * 1.25f)));
                        }

                        foreach (float y in new[] { -0.6f, 0.6f })
                        {
                            Beam(new Vector3(x * 0.01f, y * t, 0.025f), new Vector3(x * (wide * 0.5f - 0.01f), y * t, 0.025f), 0.07f, 0.025f, Vector3.forward, Dye(paint * 1.05f));
                        }
                    });
                }
            });
        }

        protected void Door(Vector3 foot, float timber, bool stone)
        {
            Within(foot, Quaternion.Euler(0f, 180f, 0f), () =>
            {
                const float w = 0.52f, tall = 2.05f;
                foreach (float x in new[] { -1f, 1f })
                {
                    if (stone)
                    {
                        Fine(Part.StoneWall).Box(new Vector3(x * (w + 0.17f) - 0.17f, 0f, -0.1f), new Vector3(x * (w + 0.17f) + 0.17f, tall + 0.05f, 0.14f), Tone(1.12f));
                    }
                    else
                    {
                        Beam(new Vector3(x * (w + 0.1f), 0f, 0.05f), new Vector3(x * (w + 0.1f), tall + 0.1f, 0.05f), 0.2f, 0.24f, Vector3.forward, Tone(timber));
                    }
                }

                Beam(new Vector3(-w - 0.38f, tall + 0.14f, 0.07f), new Vector3(w + 0.38f, tall + 0.14f, 0.07f), 0.24f, 0.28f, Vector3.forward, Tone(timber));
                const int boards = 5;
                float board = w * 2f / boards;
                for (int i = 0; i < boards; i++)
                {
                    float x = -w + board * (i + 0.5f);
                    Beam(new Vector3(x, 0.14f, 0.05f), new Vector3(x, tall + 0.02f, 0.05f), board - 0.008f, 0.06f, Vector3.forward, Tone(timber * 1.25f, 0.12f));
                }

                foreach (float y in new[] { 0.5f, 1.65f })
                {
                    Fine(Part.Iron).Beam(new Vector3(-w, y, 0.09f), new Vector3(w * 0.72f, y, 0.09f), 0.065f, 0.014f, Vector3.forward, Dye(Color.white), 0f, 0.5f);
                }

                Fine(Part.Iron).Log(new Vector3(w * 0.72f, 1.02f, 0.08f), new Vector3(w * 0.72f, 1.02f, 0.15f), 0.018f, 0.045f, 8, Dye(Color.white));
                Fine(Part.StoneWall).Box(new Vector3(-w - 0.3f, -0.2f, -0.1f), new Vector3(w + 0.3f, 0.13f, 0.5f), Tone(1.05f));
                // Two short braces and a little roof keep the rain off.
                Fine(Part.WoodPlanks).Beam(new Vector3(0f, tall + 0.62f, 0.02f), new Vector3(0f, tall + 0.3f, 0.78f), w * 2f + 0.8f, 0.05f, new Vector3(0f, 0.9f, 0.4f), Tone(0.9f));
                foreach (float x in new[] { -1f, 1f })
                {
                    Beam(new Vector3(x * (w + 0.18f), tall - 0.32f, 0.1f), new Vector3(x * (w + 0.18f), tall + 0.32f, 0.66f), 0.1f, 0.1f, Vector3.right, Tone(timber));
                }
            });
        }

        protected void Chimney(Vector3 at, float top)
        {
            TownMesh stone = Fine(Part.StoneWall);
            stone.Beam(at, new Vector3(at.x, top, at.z), 0.95f, 0.8f, Vector3.forward, Tone(0.95f), 0f, 0.86f);
            stone.Box(new Vector3(at.x - 0.5f, top - 0.06f, at.z - 0.43f), new Vector3(at.x + 0.5f, top + 0.08f, at.z + 0.43f), Tone(1.05f));
            stone.Box(new Vector3(at.x - 0.42f, top + 0.08f, at.z - 0.35f), new Vector3(at.x + 0.42f, top + 0.16f, at.z + 0.35f), Tone(0.9f));
            foreach (float x in new[] { -0.19f, 0.19f })
            {
                Fine(Part.RoofTile).Log(new Vector3(at.x + x, top + 0.12f, at.z), new Vector3(at.x + x, top + 0.5f, at.z), 0.13f, 0.1f, 10, Tone(0.75f), Next(0f, 4f), 0f, Dye(Color.black));
            }
        }

        /// <summary>What a household leaves outside: firewood, a barrel, a bench.</summary>
        protected void AgainstTheWalls(float half, float deep, bool barn)
        {
            if (_detail.Next(3) > 0)
            {
                Firewood(new Vector3(Next(-0.4f, 0.2f) * half, 0f, deep + 0.42f), Next(1.4f, 2.4f), Next(0.7f, 1.15f));
            }

            if (!barn && _detail.Next(2) == 0)
            {
                float x = half * 0.62f, z = -deep - 0.36f;
                Beam(new Vector3(x - 0.65f, 0.46f, z), new Vector3(x + 0.65f, 0.46f, z), 0.06f, 0.32f, Vector3.forward, Tone(1.2f));
                foreach (float leg in new[] { -0.5f, 0.5f })
                {
                    Beam(new Vector3(x + leg, 0f, z), new Vector3(x + leg, 0.44f, z), 0.08f, 0.26f, Vector3.forward, Tone(1f));
                }
            }

            if (_detail.Next(2) == 0)
            {
                Cask(new Vector3(-half * 0.72f, 0f, -deep - 0.45f), Next(0.85f, 1.05f));
            }
        }

        protected void Firewood(Vector3 at, float wide, float tall)
        {
            const float r = 0.075f;
            for (int row = 0; row * r * 1.75f < tall; row++)
            {
                for (float x = -wide * 0.5f + (row % 2) * r; x < wide * 0.5f; x += r * 2f)
                {
                    float y = r + row * r * 1.75f, size = r * Next(0.8f, 1.05f), poke = Next(-0.05f, 0.05f);
                    Fine(Part.Bark).Log(at + new Vector3(x, y, -0.26f + poke), at + new Vector3(x, y, 0.24f + poke), size, size, 6, Tone(0.9f, 0.2f), Next(0f, 3f), 0f, Tone(1.7f, 0.12f, 0.4f));
                }
            }

            Solid(_colWood, at + new Vector3(-wide * 0.5f, 0f, -0.26f), at + new Vector3(wide * 0.5f, tall, 0.24f));
        }

        /// <summary>A barrel of staves, bellied, with iron hoops.</summary>
        protected void Cask(Vector3 at, float scale)
        {
            float h = 0.92f * scale, end = 0.27f * scale, belly = 0.35f * scale;
            float Radius(float t) => Mathf.Lerp(end, belly, Mathf.Sin(t * Mathf.PI));
            const int staves = 14;
            TownMesh wood = Fine(Part.Timber);
            for (int i = 0; i < staves; i++)
            {
                float a0 = i * Mathf.PI * 2f / staves, a1 = (i + 0.95f) * Mathf.PI * 2f / staves;
                Color32 tone = Tone(1.35f, 0.14f);
                Sheet(wood, 1, 6, (u, v) =>
                {
                    float a = Mathf.Lerp(a0, a1, u), r = Radius(v);
                    return at + new Vector3(Mathf.Cos(a) * r, h * (1f - v), Mathf.Sin(a) * r);
                }, tone, new Vector3(Mathf.Cos((a0 + a1) * 0.5f), 0f, Mathf.Sin((a0 + a1) * 0.5f)));
            }

            wood.Log(at + Vector3.up * (h * 0.02f), at + Vector3.up * (h * 0.96f), end * 0.97f, end * 0.97f, staves, Tone(1.1f));
            foreach (float t in new[] { 0.1f, 0.3f, 0.7f, 0.9f })
            {
                float r = Radius(t) + 0.006f;
                Fine(Part.Iron).Lathe(at, new[] { new Vector2(r, h * t - 0.025f), new Vector2(r + 0.004f, h * t), new Vector2(r, h * t + 0.025f) }, staves, Dye(Color.white));
            }
        }

        // ------------------------------------------------------------------ roofs

        /// <summary>
        /// A gable roof that rests on walls whose top is at <paramref name="wallTop"/>: ridge along
        /// <paramref name="ridge"/>, meeting the gables' slopes and running out past the walls.
        /// </summary>
        protected void GableRoof(Part cover, Vector3 wallTop, Vector3 ridge, float length, float width, float rise, float eaves, float verge)
        {
            float deep = width * 0.5f, slope = rise / deep, reach = deep + eaves, half = length * 0.5f + verge;
            float height = slope * reach + 0.05f, sag = Mathf.Min(0.2f, length * 0.017f) * Next(0.6f, 1.2f), seed = Next(0f, 500f);
            bool thatch = cover == Part.RoofThatch, boards = cover == Part.WoodPlanks;
            Within(wallTop + Vector3.down * (slope * eaves), Quaternion.LookRotation(Vector3.Cross(ridge, Vector3.up), Vector3.up), () =>
            {
                float Dip(float x) => sag * (1f - x * x / (half * half));
                Vector3 On(float x, float v, float side) => new Vector3(x, Mathf.Lerp(height - Dip(x) * 0.6f, -Dip(x) * 0.15f, v), side * reach * v);
                foreach (float s in new[] { -1f, 1f })
                {
                    float side = s;
                    var up = new Vector3(0f, reach, side * height);
                    up.Normalize();
                    float down = Mathf.Sqrt(reach * reach + height * height);
                    float thick = thatch ? 0.3f : 0.06f;
                    int along = Mathf.CeilToInt(half * 2f / (thatch ? 0.3f : 0.5f));
                    float N(float x, float v, float size) => Noise(x + seed + side * 50f, v * down, size);

                    // Rafters and boards, seen under the eaves.
                    for (float x = -half + 0.12f; x <= half - 0.05f; x += 0.62f)
                    {
                        Beam(On(x, 0.02f, side) - up * 0.08f, On(x, 0.985f, side) - up * 0.08f, 0.1f, 0.13f, up, Tone(0.75f));
                    }

                    Sheet(Fine(Part.WoodPlanks), 4, 2, (u, v) => On(Mathf.Lerp(-half, half, u), v, side) - up * 0.01f, Tone(0.55f), -up);
                    if (boards)
                    {
                        for (float x = -half; x < half - 0.03f;)
                        {
                            float wide = Mathf.Min(Next(0.17f, 0.26f), half - x);
                            Beam(On(x + wide * 0.5f, 0f, side) + up * Next(0.02f, 0.05f), On(x + wide * 0.5f, 1f + Next(-0.01f, 0.03f), side) + up * Next(0.02f, 0.045f),
                                wide - 0.008f, 0.04f, up, Tone(1.1f, 0.18f));
                            x += wide;
                        }
                    }
                    else
                    {
                        Vector3 Coat(float u, float v)
                        {
                            float x = Mathf.Lerp(-half, half, u);
                            float lift = thatch ? thick * (0.78f + 0.4f * N(x, v, 1.1f) + 0.12f * N(x, v, 0.35f)) * (v > 0.96f ? 0.72f : 1f) : thick + 0.035f * (N(x, v, 0.9f) - 0.5f);
                            return On(x, v, side) + up * lift;
                        }

                        Color32 tone = Tone(1f, 0.06f), under = Tone(0.5f, 0.06f);
                        float Ragged(float u) => thatch ? 0.05f * N(u * half * 2f, 3f, 0.22f) : 0f;
                        Sheet(Fine(cover), along, thatch ? 12 : 9, (u, v) => Coat(u, 1f - v), tone, up); // from the eaves up, as the texture runs
                        Sheet(Fine(cover), along, 2, (u, v) => Vector3.Lerp(Coat(u, 1f), On(Mathf.Lerp(-half, half, u), 1f - Ragged(u), side) - up * (thatch ? 0.06f + Ragged(u) : 0f), v), under, new Vector3(0f, -0.3f, side));
                        foreach (float e in new[] { 0f, 1f })
                        {
                            float end = e;
                            Sheet(Fine(cover), 2, 12, (u, v) => Vector3.Lerp(Coat(end, v), On(end < 0.5f ? -half : half, v, side) - up * 0.03f, u), under, new Vector3(end - 0.5f, 0f, 0f));
                        }
                    }

                    // Barge boards along the gables.
                    foreach (float e in new[] { -1f, 1f })
                    {
                        if (!thatch)
                        {
                            Vector3 set = Vector3.right * (e * 0.035f) - up * 0.06f;
                            Beam(On(e * half, 1.01f, side) + set, On(e * half, 0f, side) + set, 0.05f, 0.24f, up, Tone(0.95f));
                        }
                    }
                }

                Vector3 Ridge(float x) => On(x, 0f, 1f);
                if (thatch)
                {
                    // A thick rolled ridge, pegged down with hazel rods.
                    int along = Mathf.CeilToInt(half * 2f / 0.3f);
                    float over = Mathf.Atan2(height, reach);
                    Sheet(Fine(cover), along, 8, (u, v) =>
                    {
                        float x = Mathf.Lerp(-half - 0.03f, half + 0.03f, u), z = Mathf.Lerp(-0.62f, 0.62f, v), a = Mathf.Abs(z);
                        float edge = Mathf.Abs(v - 0.5f) > 0.49f ? 0.26f : 0.4f;
                        return Ridge(x) + new Vector3(0f, edge / Mathf.Cos(over) * 0.86f - Mathf.Sqrt(a * a + 0.02f) * height / reach + 0.03f * Noise(x + seed, z, 0.3f), z);
                    }, Tone(0.82f, 0.05f), Vector3.up);
                    foreach (float z in new[] { -0.45f, 0.45f })
                    {
                        Vector3 last = default;
                        for (int i = 0; i <= along / 2; i++)
                        {
                            float x = Mathf.Lerp(-half, half, i / (float)(along / 2));
                            Vector3 p = Ridge(x) + new Vector3(0f, 0.4f / Mathf.Cos(over) * 0.9f - 0.45f * height / reach, z);
                            if (i > 0)
                            {
                                Beam(last, p, 0.03f, 0.03f, Vector3.up, Tone(1.1f));
                            }

                            last = p;
                        }
                    }
                }
                else if (boards)
                {
                    foreach (float side in new[] { -1f, 1f })
                    {
                        Beam(Ridge(-half - 0.04f) + new Vector3(0f, 0.03f, side * 0.09f), Ridge(half + 0.04f) + new Vector3(0f, 0.03f, side * 0.09f), 0.22f, 0.04f, new Vector3(0f, reach, side * height), Tone(1f));
                    }
                }
                else
                {
                    // Half-round tiles (or dressed stone) lapping along the ridge.
                    for (float x = -half - 0.02f; x < half; x += 0.33f)
                    {
                        float to = Mathf.Min(half + 0.02f, x + 0.36f);
                        Fine(cover).Log(Ridge(x) + Vector3.up * 0.01f, Ridge(to) + Vector3.up * 0.025f, 0.12f, 0.135f, 10, Tone(0.85f, 0.18f), Next(0f, 5f));
                    }
                }
            });
        }
    }
}
