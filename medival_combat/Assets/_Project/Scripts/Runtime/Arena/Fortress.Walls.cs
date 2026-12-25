using System.Collections.Generic;
using MedievalCombat.Combat;
using UnityEngine;
using L = MedievalCombat.Arena.FortressLayout;

namespace MedievalCombat.Arena
{
    /// <summary>The curtain wall and its walk, the towers, the gatehouses with their bridges, and the staked ditch.</summary>
    public sealed partial class Fortress
    {
        private const float WalkInner = L.WallThick + L.WalkWide;
        /// <summary>The towers: half as wide as they are, and how far out from their corner of the wall they stand.</summary>
        private const float SquareHalf = 2.75f, SquareOut = 1.1f, RoundBody = 2.5f, RoundOut = 0.95f, CrownJut = 0.34f;

        /// <summary>Where stairs go up to the walk: the side of the wall, and where along it their foot and head are.</summary>
        private static readonly (int side, float foot, float head)[] WalkStairs = { (10, 27.4f, 33f), (7, 5f, 10.6f), (3, 5.2f, 10.8f), (5, 4.4f, 10f) };

        private void BuildCurtain()
        {
            for (int i = 0; i < L.Sides.Length; i++)
            {
                L.Side side = L.Sides[i];
                At(side.Origin, side.Rotation);
                _building = i;
                L.Gate? gate = null;
                int next = (i + 1) % L.Corners.Length; // the side starts there, and ends at its own corner
                foreach (L.Gate g in L.Gates)
                {
                    gate = g.Side == i ? g : gate;
                }

                if (gate is L.Gate through)
                {
                    float left = through.Along - through.Reach, right = through.Along + through.Reach;
                    Curtain(z => side.Start(z), _ => left, ClearOfTower(next), 0.02f);
                    Curtain(_ => right, z => side.End(z), 0.02f, ClearOfTower(i));
                }
                else
                {
                    Curtain(z => side.Start(z), z => side.End(z), ClearOfTower(next), ClearOfTower(i));
                }

                Walk(i, side, gate);
                AtTown();
            }

            for (int i = 0; i < L.Corners.Length; i++)
            {
                L.Corner corner = L.Corners[i];
                if (corner.Tower == L.Tower.None)
                {
                    continue;
                }

                Quaternion a = L.Sides[i].Rotation, b = L.Sides[(i + L.Sides.Length - 1) % L.Sides.Length].Rotation;
                Quaternion turn = Quaternion.Slerp(a, b, 0.5f);
                bool square = corner.Tower == L.Tower.Square;
                Vector3 at = new Vector3(corner.At.x, 0f, corner.At.y) + turn * Vector3.forward * (square ? SquareOut : RoundOut);
                At(at, turn);
                if (square)
                {
                    SquareTower(SquareHalf, 9.6f);
                }
                else
                {
                    RoofedTower(i);
                }

                AtTown();
            }

            foreach (L.Gate gate in L.Gates)
            {
                Gatehouse(gate);
            }

            BuildStakes();
        }

        /// <summary>A stretch of wall in the space of its side; its ends are given for each distance outwards, and how far from them the breastwork keeps.</summary>
        private void Curtain(System.Func<float, float> start, System.Func<float, float> end, float clearAtStart, float clearAtEnd)
        {
            const float foot = -0.7f, batter = 1.5f, spread = 0.38f, thick = L.WallThick, top = L.WallTop;
            TownMesh stone = Fine(Part.StoneWall);
            Color32 tone = Tone(0.98f, 0.04f);
            float s0 = start(0f), e0 = end(0f);
            // The outer face leans out at its foot.
            Stretch(spread, foot, 0f, batter, new Vector3(0f, 0.3f, 1f), tone);
            Stretch(0f, batter, 0f, top, Vector3.forward, tone);
            Stretch(-thick, foot, -thick, top, Vector3.back, tone);
            Face(stone, new Vector3(start(0f), top, 0f), new Vector3(end(0f), top, 0f), new Vector3(end(-thick), top, -thick), new Vector3(start(-thick), top, -thick), Vector3.up, Tone(1.1f, 0.03f));

            void Stretch(float z0, float y0, float z1, float y1, Vector3 facing, Color32 color) =>
                Face(stone, new Vector3(start(z0), y0, z0), new Vector3(end(z0), y0, z0), new Vector3(end(z1), y1, z1), new Vector3(start(z1), y1, z1), facing, color, new Vector2(0f, y0));

            // Flat buttresses, their tops sloped to shed the rain.
            int count = Mathf.Max(1, Mathf.RoundToInt((e0 - s0) / 6.5f));
            for (int i = 1; i < count; i++)
            {
                float x = Mathf.Lerp(s0, e0, i / (float)count);
                stone.Box(new Vector3(x - 0.55f, foot, -0.1f), new Vector3(x + 0.55f, 3.1f, 0.5f), Tone(1.03f, 0.05f), i);
                stone.Beam(new Vector3(x, 3.02f, 0.56f), new Vector3(x, 3.62f, -0.02f), 1.16f, 0.14f, new Vector3(0f, 0.7f, 0.7f), Tone(1.12f));
                Solid(_colStone, new Vector3(x - 0.55f, foot, -0.1f), new Vector3(x + 0.55f, 3.1f, 0.5f));
            }

            Battlement(s0 + clearAtStart, e0 - clearAtEnd, top);
            NoteCrenels(s0 + clearAtStart, e0 - clearAtEnd);
            float from = Mathf.Min(s0, start(-thick)), to = Mathf.Max(e0, end(-thick));
            Solid(_colStone, new Vector3(from, foot, -thick), new Vector3(to, top, 0f));
        }

        private readonly List<(int side, float along)> _crenels = new List<(int, float)>();
        private int _building;

        /// <summary>The gaps between the merlons of a stretch of breastwork (see <see cref="MedievalPlace.Battlement"/>).</summary>
        private void NoteCrenels(float from, float to)
        {
            int count = MerlonsOn(to - from);
            for (int i = 1; i < count; i++)
            {
                _crenels.Add((_building, Mathf.Lerp(from, to, i / (float)count)));
            }
        }

        /// <summary>The gaps between merlons nearest to a breach, in their order along the wall: a ladder fits into each.</summary>
        public List<float> CrenelsAt(L.Breach breach, int number)
        {
            var here = new List<float>();
            foreach ((int side, float along) in _crenels)
            {
                if (side == breach.Side)
                {
                    here.Add(along);
                }
            }

            here.Sort((a, b) => Mathf.Abs(a - breach.Along).CompareTo(Mathf.Abs(b - breach.Along)));
            here.RemoveRange(Mathf.Min(number, here.Count), Mathf.Max(0, here.Count - number));
            here.Sort();
            return here;
        }

        /// <summary>The boarded walk on posts inside the wall, with a rail, and the stairs up to it.</summary>
        private void Walk(int index, L.Side side, L.Gate? gate)
        {
            const float top = L.WallTop, inner = -WalkInner, outer = -L.WallThick;
            float s0 = side.Start(inner), e0 = side.End(inner), low = top - 0.16f;
            Solid(_colWood, new Vector3(side.Start(outer), top - 0.2f, inner), new Vector3(side.End(outer), top, outer));
            // Boards across the walk, those at the corners cut on the slant.
            for (float x = side.Start(outer); x < side.End(outer) - 0.03f;)
            {
                float wide = Mathf.Min(Next(0.2f, 0.29f), side.End(outer) - x), c = x + wide * 0.5f;
                float reach = inner - 0.12f;
                while (reach < outer - 0.2f && (c < side.Start(reach) - 0.05f || c > side.End(reach) + 0.05f))
                {
                    reach += 0.1f;
                }

                Fine(Part.WoodPlanks).Beam(new Vector3(c, top - 0.03f, outer + 0.03f), new Vector3(c, top - 0.03f, reach + Next(-0.04f, 0.04f)), wide - 0.01f, 0.06f, Vector3.up, Tone(1f, 0.16f), Next(0f, 9f));
                x += wide;
            }

            Beam(new Vector3(s0 - 0.1f, low - 0.1f, inner + 0.14f), new Vector3(e0 + 0.1f, low - 0.1f, inner + 0.14f), 0.22f, 0.2f, Vector3.forward, Tone(1f));
            Beam(new Vector3(side.Start(outer), low - 0.05f, outer - 0.08f), new Vector3(side.End(outer), low - 0.05f, outer - 0.08f), 0.2f, 0.14f, Vector3.forward, Tone(1f));
            int bays = Mathf.Max(1, Mathf.RoundToInt((e0 - s0) / 2.9f));
            for (int i = 0; i <= bays; i++)
            {
                float x = Mathf.Lerp(s0, e0, i / (float)bays);
                Beam(new Vector3(x, low, outer), new Vector3(x, low, inner - 0.05f), 0.16f, 0.16f, Vector3.up, Tone(1f));
                if (gate is L.Gate g && Mathf.Abs(x - g.Along) < g.ClearHalf + 0.35f)
                {
                    continue; // the way through
                }

                Post(new Vector3(x, 0f, inner + 0.14f), low - 0.15f, 0.2f);
                Solid(_colWood, new Vector3(x - 0.1f, 0f, inner + 0.04f), new Vector3(x + 0.1f, low, inner + 0.24f));
                foreach (float way in new[] { -1f, 1f })
                {
                    if ((i > 0 || way > 0f) && (i < bays || way < 0f))
                    {
                        Beam(new Vector3(x + way * 0.08f, low - 1f, inner + 0.14f), new Vector3(x + way * 0.8f, low - 0.15f, inner + 0.14f), 0.13f, 0.11f, Vector3.forward, Tone(1f));
                    }
                }
            }

            float railed = s0;
            foreach ((int on, float foot, float head) in WalkStairs)
            {
                if (on != index)
                {
                    continue;
                }

                const float half = 0.62f, landing = 1.3f;
                float middle = inner - half - 0.06f, run = head - foot;
                Within(new Vector3(foot, 0f, middle), Quaternion.Euler(0f, 90f, 0f), () =>
                {
                    Stairs(half, run, top, false, false);
                    Railing(new Vector3(half - 0.05f, 0f, 0f), new Vector3(half - 0.05f, top, run));
                    Within(new Vector3(0f, 0f, run), Quaternion.identity, () =>
                    {
                        Planks(-half, half, -0.02f, landing, top);
                        Railing(new Vector3(half - 0.05f, top, 0f), new Vector3(half - 0.05f, top, landing));
                        Railing(new Vector3(half - 0.05f, top, landing - 0.05f), new Vector3(-half, top, landing - 0.05f));
                        foreach (float z in new[] { 0.08f, landing - 0.1f })
                        {
                            Post(new Vector3(half - 0.1f, 0f, z), top - 0.06f, 0.18f);
                            Beam(new Vector3(-half, top - 0.18f, z), new Vector3(half, top - 0.18f, z), 0.16f, 0.18f, Vector3.up, Tone(1f));
                        }
                    });
                });
                Railing(new Vector3(railed, top, inner + 0.04f), new Vector3(head - 0.05f, top, inner + 0.04f));
                railed = head + landing;
            }

            Railing(new Vector3(railed, top, inner + 0.04f), new Vector3(e0, top, inner + 0.04f));
        }

        // ------------------------------------------------------------------ towers

        private void SquareTower(float half, float top)
        {
            TownMesh stone = Fine(Part.StoneWall);
            stone.Box(new Vector3(-half - 0.25f, -0.9f, -half - 0.05f), new Vector3(half + 0.25f, 1.1f, half + 0.25f), Tone(0.95f, 0.04f));
            stone.Box(new Vector3(-half, 1.1f, -half), new Vector3(half, L.WallTop, half), Tone(1f, 0.04f));
            TowerWalls(half, half, 0.5f, top - 0.14f, k => 6.4f);
            foreach (float x in new[] { -1f, 1f })
            {
                foreach (float z in new[] { -1f, 1f })
                {
                    Within(new Vector3(0f, 1.1f, 0f), Quaternion.identity, () => Quoins(new Vector3(x * half, 0f, z * half), x, z, top - 1.4f));
                }
            }

            Solid(_colStone, new Vector3(-half, -0.9f, -half), new Vector3(half, TowerFloor, half));
            Crown(half, top, false);
            TowerInside(Outline.Rectangle(half - 0.5f, half - 0.5f), 0.8f, top + 0.02f, Outline.Rectangle(half + CrownJut - 0.05f, half + CrownJut - 0.05f), false, 0.5f);
            for (int k = 0; k < 4; k++)
            {
                Within(Vector3.zero, Quaternion.Euler(0f, k * 90f, 0f), () =>
                {
                    if (k != 2)
                    {
                        Slit(new Vector3(0f, 2.6f, half));
                    }
                });
            }
        }

        /// <summary>A crenellated top that stands out on corbels; <paramref name="floored"/> unless stairs come up through it.</summary>
        private void Crown(float half, float top, bool floored = true)
        {
            const float jut = CrownJut;
            for (int k = 0; k < 4; k++)
            {
                Within(Vector3.zero, Quaternion.Euler(0f, k * 90f, 0f), () =>
                {
                    int corbels = Mathf.RoundToInt(half * 2f / 0.62f);
                    for (int i = 0; i <= corbels; i++)
                    {
                        float x = Mathf.Lerp(-half + 0.1f, half - 0.1f, i / (float)corbels);
                        Fine(Part.StoneWall).Beam(new Vector3(x, top - 0.52f, half - 0.1f), new Vector3(x, top - 0.1f, half + jut * 0.72f), 0.2f, 0.24f, new Vector3(0f, -0.6f, 0.8f), Tone(1.08f, 0.1f), Next(0f, 5f));
                    }

                    float reach = half + jut;
                    Within(new Vector3(0f, 0f, reach), Quaternion.identity, () => Battlement(-reach + (k % 2 == 0 ? 0f : 0.5f), reach - (k % 2 == 0 ? 0f : 0.5f), top, 0.5f, 0.75f, 0.7f));
                });
            }

            if (floored)
            {
                Fine(Part.StoneWall).Box(new Vector3(-half - jut + 0.05f, top - 0.14f, -half - jut + 0.05f), new Vector3(half + jut - 0.05f, top + 0.02f, half + jut - 0.05f), Tone(0.95f));
            }
        }

        /// <summary>The dressed stones of an arrow loop, and the dark behind it unless there is a real opening.</summary>
        private void Slit(Vector3 at, float height = 1.15f, bool open = false)
        {
            Within(at, Quaternion.identity, () =>
            {
                if (!open)
                {
                    Fine(Part.Opening).Quad(new Vector3(-0.07f, -height * 0.5f, 0.012f), new Vector3(0.07f, -height * 0.5f, 0.012f), new Vector3(0.07f, height * 0.5f, 0.012f), new Vector3(-0.07f, height * 0.5f, 0.012f), Tone(1f));
                    Fine(Part.Opening).Quad(new Vector3(-0.2f, -0.06f, 0.013f), new Vector3(0.2f, -0.06f, 0.013f), new Vector3(0.2f, 0.06f, 0.013f), new Vector3(-0.2f, 0.06f, 0.013f), Tone(1f));
                }

                foreach (float x in new[] { -1f, 1f })
                {
                    Fine(Part.StoneWall).Box(new Vector3(x * 0.15f - 0.08f, -height * 0.5f - 0.1f, -0.02f), new Vector3(x * 0.15f + 0.08f, -0.1f, 0.05f), Tone(1.12f, 0.1f), Next(0f, 5f));
                    Fine(Part.StoneWall).Box(new Vector3(x * 0.15f - 0.08f, 0.1f, -0.02f), new Vector3(x * 0.15f + 0.08f, height * 0.5f + 0.1f, 0.05f), Tone(1.12f, 0.1f), Next(0f, 5f));
                }
            });
        }

        /// <summary>An eight-sided tower with a boarded gallery to look out from, under a pointed roof of shingles.</summary>
        private void RoofedTower(int index)
        {
            const int sides = 8;
            const float body = RoundBody, thick = 0.4f;
            float top = 8.4f + index % 3 * 0.55f, gallery = body + 0.72f, eave = top + 2.5f, rise = 4.3f + index % 2 * 0.5f, reach = gallery + 0.62f;
            float corner = 1f / Mathf.Cos(Mathf.PI / sides), side = Mathf.Tan(Mathf.PI / sides) * 2f;
            for (int k = 0; k < sides; k++)
            {
                int face = k;
                Within(Vector3.zero, Quaternion.Euler(0f, k * 360f / sides, 0f), () =>
                {
                    float half = body * side * 0.5f, broad = (body + 0.3f) * side * 0.5f;
                    Vector2 uv = new Vector2(face * body * side, 0f);
                    Face(Fine(Part.StoneWall), new Vector3(-broad, -0.9f, body + 0.3f), new Vector3(broad, -0.9f, body + 0.3f), new Vector3(half, 1.4f, body), new Vector3(-half, 1.4f, body), Vector3.forward, Tone(0.95f, 0.04f), uv);
                    Face(Fine(Part.StoneWall), new Vector3(-half, 1.4f, body), new Vector3(half, 1.4f, body), new Vector3(half, L.WallTop, body), new Vector3(-half, L.WallTop, body), Vector3.forward, Tone(1f, 0.04f), uv + Vector2.up * 1.4f);
                    TowerWall(half, body, thick, top + 0.14f, face == 4, face % 2 == 0 ? 6.3f : 0f);
                    if (face != 4)
                    {
                        Fine(Part.StoneWall).Box(new Vector3(-half - 0.04f, 4.1f, body - 0.1f), new Vector3(half + 0.04f, 4.3f, body + 0.08f), Tone(1.12f));
                    }

                    if (face == 1 || face == 7)
                    {
                        Slit(new Vector3(0f, 2.9f, body));
                    }

                    // The gallery: struts, floor beams, boards with gaps to shoot through, and posts under the eaves.
                    float g = gallery * side * 0.5f;
                    foreach (float x in new[] { -0.6f, 0.6f })
                    {
                        Beam(new Vector3(x, top - 0.95f, body - 0.02f), new Vector3(x * 1.1f, top + 0.02f, gallery - 0.06f), 0.15f, 0.14f, Vector3.right, Tone(1f));
                        Beam(new Vector3(x * 1.1f, top + 0.08f, body - thick + 0.02f), new Vector3(x * 1.1f, top + 0.08f, gallery + 0.12f), 0.17f, 0.17f, Vector3.up, Tone(1f));
                    }

                    BoardWall(new Vector3(-g, 0f, gallery), new Vector3(g, 0f, gallery), top + 0.1f, top + 1.25f, 1.05f, 0.02f);
                    foreach (float x in new[] { -1f, 1f })
                    {
                        BoardWall(new Vector3(x < 0f ? -g : g - 0.62f, 0f, gallery), new Vector3(x < 0f ? -g + 0.62f : g, 0f, gallery), top + 1.25f, eave, 1.05f, 0.01f);
                    }

                    Beam(new Vector3(-g, top + 1.25f, gallery + 0.03f), new Vector3(g, top + 1.25f, gallery + 0.03f), 0.13f, 0.1f, Vector3.forward, Tone(1f));
                    Beam(new Vector3(-g, eave - 0.06f, gallery), new Vector3(g, eave - 0.06f, gallery), 0.2f, 0.2f, Vector3.forward, Tone(1f));
                    Beam(new Vector3(g, top, gallery), new Vector3(g, eave, gallery), 0.19f, 0.19f, Vector3.forward, Tone(1f));
                    Solid(_colWood, new Vector3(-g, top, gallery - 0.05f), new Vector3(g, top + 1.3f, gallery + 0.08f));
                    foreach (float x in new[] { -1f, 1f })
                    {
                        Solid(_colWood, new Vector3(x < 0f ? -g : g - 0.62f, top + 1.3f, gallery - 0.05f), new Vector3(x < 0f ? -g + 0.62f : g, eave, gallery + 0.08f));
                    }


                    PointedRoof(sides, reach, eave - 0.25f, rise);
                });
            }

            Crest(eave - 0.25f + rise, index % 2 == 0);
            Vector3 king = new Vector3(0f, top + 0.1f, 0f);
            Fine(Part.Timber).Log(king, new Vector3(0f, eave + rise - 0.7f, 0f), 0.13f, 0.1f, 9, Tone(0.95f));
            _colWood.Cylinder(_place.MultiplyPoint3x4(king), Vector3.up, 0.13f, 0.13f, 3f, 8);
            TowerInside(Outline.Octagon(body - thick), 0.8f, top + 0.2f, Outline.Octagon(gallery), true, thick);
            _colStone.Cylinder(_place.MultiplyPoint3x4(new Vector3(0f, -0.9f, 0f)), Vector3.up, body * corner, body * corner, TowerFloor + 0.9f, sides);
            _colWood.Cylinder(_place.MultiplyPoint3x4(new Vector3(0f, eave - 0.25f, 0f)), Vector3.up, reach * corner, 0.05f, rise, sides, false);
        }

        /// <summary>The side towards +Z of a pointed roof, flared at its foot.</summary>
        private void PointedRoof(int sides, float reach, float eave, float rise, Part cover = Part.RoofTileDark)
        {
            float half = Mathf.Tan(Mathf.PI / sides);
            Vector3 On(float u, float v)
            {
                float r = reach * (v < 0.8f ? v * 0.93f : Mathf.Lerp(0.744f, 1f, (v - 0.8f) / 0.2f));
                return new Vector3((u * 2f - 1f) * r * half, eave + rise * (1f - v), r);
            }

            var up = new Vector3(0f, 0.6f, 0.8f);
            Sheet(Fine(cover), 4, 12, (u, v) => On(u, 1f - v), Tone(0.95f, 0.06f), up);
            Sheet(Fine(Part.WoodPlanks), 2, 4, (u, v) => On(u, v) - up * 0.07f, Tone(0.5f), -up);
            Fine(cover).Beam(On(1f, 0.01f), On(1f, 0.8f), 0.17f, 0.09f, new Vector3(half, 0.6f, 0.8f), Tone(0.8f));
            Fine(cover).Beam(On(1f, 0.79f), On(1f, 1f), 0.17f, 0.09f, new Vector3(half, 0.9f, 0.6f), Tone(0.8f));
            Beam(On(0f, 1f) - up * 0.04f, On(1f, 1f) - up * 0.04f, 0.12f, 0.05f, Vector3.forward, Tone(0.9f));
        }

        /// <summary>What crowns a pointed roof: an iron spike, or a pole with a pennant.</summary>
        private void Crest(float tip, bool flag)
        {
            Fine(Part.Iron).Log(new Vector3(0f, tip - 0.5f, 0f), new Vector3(0f, tip + 0.7f, 0f), 0.06f, 0.02f, 8, Dye(Color.white));
            Fine(Part.Iron).Stone(new Vector3(0f, tip + 0.12f, 0f), Vector3.one * 0.11f, 1f, Dye(Color.white), 5, 0f);
            if (flag)
            {
                Flag(new Vector3(0f, tip, 0f), 2.6f, 1.5f, 0.8f, Part.ClothRed);
            }
        }

        /// <summary>A flag blown out from a pole.</summary>
        private void Flag(Vector3 foot, float tall, float length, float drop, Part cloth)
        {
            Fine(Part.Timber).Log(foot, foot + Vector3.up * tall, 0.045f, 0.03f, 7, Tone(1.2f), Next(0f, 9f));
            float wave = Next(0f, 6f);
            // All of them down the same wind, whichever way their tower faces.
            Vector3 wind = Quaternion.Inverse(_place.rotation) * new Vector3(0.9f, 0f, 0.42f).normalized, aside = Vector3.Cross(Vector3.up, wind);
            Sheet(Fine(cloth), 16, 5, (u, v) => foot + Vector3.up * (tall - 0.05f - v * drop * (1f - 0.45f * u) - 0.2f * u * u - drop * 0.2f * u)
                + wind * (u * length) + aside * (Mathf.Sin(u * 7f + v * 0.8f + wave) * 0.13f * u), Dye(Color.white * Next(0.85f, 1.05f), 0.4f), aside);
        }

        /// <summary>A long banner hung flat on a wall towards +Z, with a cross on it.</summary>
        private void Banner(Vector3 top, float wide, float drop, Part cloth, Part mark = Part.ClothOchre)
        {
            Fine(Part.Timber).Log(top + new Vector3(-wide * 0.5f - 0.12f, 0f, 0.09f), top + new Vector3(wide * 0.5f + 0.12f, 0f, 0.09f), 0.03f, 0.03f, 7, Tone(1.1f), Next(0f, 9f));
            float wave = Next(0f, 9f);
            Vector3 On(float u, float v)
            {
                float x = (u - 0.5f) * wide, tail = v > 0.8f ? (v - 0.8f) / 0.2f * (0.5f - Mathf.Abs(u - 0.5f)) * wide * 0.7f : 0f;
                return top + new Vector3(x, -v * drop + tail, 0.09f + 0.025f * Mathf.Sin(u * 9f + wave) * (0.3f + v) + 0.03f * v);
            }

            Color32 dye = Dye(Color.white * Next(0.9f, 1.05f), 0.4f);
            Sheet(Fine(cloth), 14, 16, On, dye, Vector3.forward);
            Color32 gold = Dye(new Color(1.15f, 1.1f, 0.9f), 0.2f);
            Vector3 out1 = Vector3.forward * 0.012f;
            Sheet(Fine(mark), 2, 8, (u, v) => On(Mathf.Lerp(0.43f, 0.57f, u), Mathf.Lerp(0.14f, 0.66f, v)) + out1, gold, Vector3.forward);
            Sheet(Fine(mark), 8, 2, (u, v) => On(Mathf.Lerp(0.2f, 0.8f, u), Mathf.Lerp(0.29f, 0.29f + 0.14f * wide / drop, v)) + out1 * 1.2f, gold, Vector3.forward);
        }

        // ------------------------------------------------------------------ gatehouses

        private void Gatehouse(L.Gate gate)
        {
            const float back = -L.WallThick, front = 2.9f;
            float clear = gate.ClearHalf, tower = gate.TowerHalf, reach = gate.Reach, middle = (back + front) * 0.5f, deep = (front - back) * 0.5f;
            bool main = clear > 2f;
            float arch = main ? 3.95f : 3.4f, floor = arch + 0.45f;
            At(gate.Position, gate.Rotation);
            foreach (float side in new[] { -1f, 1f })
            {
                Within(new Vector3(side * (clear + tower), 0f, middle), Quaternion.identity, () =>
                {
                    TownMesh stone = Fine(Part.StoneWall);
                    stone.Box(new Vector3(-tower - 0.02f, -0.7f, -deep), new Vector3(tower + 0.02f, 1.2f, deep + 0.22f), Tone(0.95f, 0.04f));
                    stone.Box(new Vector3(-tower, 1.2f, -deep), new Vector3(tower, L.WallTop, deep), Tone(1f, 0.04f));
                    TowerWalls(tower, deep, 0.45f, gate.TowerTop - 0.14f, k => k == 0 ? gate.TowerTop - 1.9f : 0f);
                    foreach (float x in new[] { -1f, 1f })
                    {
                        Within(new Vector3(0f, 1.2f, 0f), Quaternion.identity, () => Quoins(new Vector3(x * tower, 0f, deep), x, 1f, gate.TowerTop - 1.6f));
                    }

                    Solid(_colStone, new Vector3(-tower, -0.7f, -deep), new Vector3(tower, TowerFloor, deep));
                    CrownOver(tower, deep, gate.TowerTop, false);
                    TowerInside(Outline.Rectangle(tower - 0.45f, deep - 0.45f), main ? 0.78f : 0.5f, gate.TowerTop + 0.02f, Outline.Rectangle(tower + 0.25f, deep + 0.25f), false, 0.45f);
                    Slit(new Vector3(0f, 2.4f, deep + 0.0f));
                    if (main)
                    {
                        Banner(new Vector3(0f, 6.3f, deep), 1.25f, 2.7f, Part.ClothRed);
                    }

                    Torch(new Vector3(-side * (tower - 0.45f), 2.35f, deep + 0.22f), 9f, 2.2f, true);
                });
            }

            // The room over the way through, between the towers.
            var way = new Opening(0f, -0.7f, clear - 0.15f, arch + 0.7f, true);
            var rear = new Opening(0f, -0.7f, clear - 0.02f, arch + 0.7f, true);
            Wall(Part.StoneWall, Part.StoneWall, new Vector3(-clear, 0f, front - 0.75f), new Vector3(clear, 0f, front - 0.75f), -0.7f, gate.RoomTop, 0.9f, 1f, 0.75f, _colStone, way);
            Wall(Part.StoneWall, Part.StoneWall, new Vector3(clear, 0f, back + 0.4f), new Vector3(-clear, 0f, back + 0.4f), -0.7f, gate.RoomTop, 0.8f, 1f, 0.75f, _colStone, rear);
            Within(new Vector3(0f, 0f, front - 0.3f), Quaternion.identity, () => Surround(new Opening(0f, 1.2f, way.Half, arch - 1.2f, true), 1.2f));
            Within(new Vector3(0f, 0f, back), Quaternion.Euler(0f, 180f, 0f), () => Surround(new Opening(0f, 0f, rear.Half, arch, true)));
            Indoors(0.6f, () => Planks(-clear, clear, back + 0.7f, front - 1.1f, floor + 0.05f, 0.9f, false));
            foreach (float x in new[] { -0.8f, 0.8f })
            {
                Within(new Vector3(x, floor + 1.3f, front - 0.3f), Quaternion.identity, () => Slit(Vector3.zero, 0.95f));
            }

            if (main)
            {
                GableRoof(Part.RoofTileDark, new Vector3(0f, gate.RoomTop, middle), Vector3.right, clear * 2f - 0.75f, deep * 2f - 0.2f, 2.1f, 0.45f, 0.35f);
                Within(new Vector3(0f, 6.45f, front - 0.3f), Quaternion.identity, () => Shield(Vector3.zero, 0.42f, 0));
            }
            else
            {
                Fine(Part.StoneWall).Box(new Vector3(-clear, gate.RoomTop - 0.05f, back), new Vector3(clear, gate.RoomTop, front - 0.3f), Tone(1f));
                Within(new Vector3(0f, 0f, front - 0.3f), Quaternion.identity, () => Battlement(-clear, clear, gate.RoomTop));
            }

            HangGate(gate, front, arch);
            Bridge(clear + 0.25f, L.DrawTo, L.DitchTo + 0.8f);
            AtTown();
        }

        /// <summary>Like <see cref="Crown"/>, for a tower that is not square.</summary>
        private void CrownOver(float half, float deep, float top, bool floored = true)
        {
            for (int k = 0; k < 4; k++)
            {
                float reach = (k % 2 == 0 ? deep : half) + 0.3f, along = (k % 2 == 0 ? half : deep) + 0.3f;
                Within(Vector3.zero, Quaternion.Euler(0f, k * 90f, 0f), () =>
                {
                    int corbels = Mathf.RoundToInt(along * 2f / 0.6f);
                    for (int i = 0; i <= corbels; i++)
                    {
                        float x = Mathf.Lerp(-along + 0.35f, along - 0.35f, i / (float)corbels);
                        Fine(Part.StoneWall).Beam(new Vector3(x, top - 0.5f, reach - 0.4f), new Vector3(x, top - 0.1f, reach - 0.08f), 0.2f, 0.24f, new Vector3(0f, -0.6f, 0.8f), Tone(1.08f, 0.1f), Next(0f, 5f));
                    }

                    float cut = k % 2 == 0 ? 0f : 0.5f;
                    Within(new Vector3(0f, 0f, reach), Quaternion.identity, () => Battlement(-along + cut, along - cut, top, 0.5f, 0.75f, 0.7f));
                });
            }

            if (floored)
            {
                Fine(Part.StoneWall).Box(new Vector3(-half - 0.25f, top - 0.14f, -deep - 0.25f), new Vector3(half + 0.25f, top + 0.02f, deep + 0.25f), Tone(0.95f));
            }
        }

        /// <summary>The outer part of the bridge, on its piers in the ditch; the inner part is drawn up (<see cref="CastleGate"/>).</summary>
        private void Bridge(float half, float from, float to)
        {
            const float top = 0.07f;
            for (float z = from + 0.02f; z < to;)
            {
                float wide = Next(0.2f, 0.29f), over = Next(-0.06f, 0.06f);
                Fine(Part.WoodPlanks).Beam(new Vector3(-half + over, top - 0.045f, z + wide * 0.5f), new Vector3(half + over, top - 0.045f, z + wide * 0.5f), wide - 0.012f, 0.09f, Vector3.up, Tone(1f, 0.16f), Next(0f, 9f));
                z += wide;
            }

            Solid(_colWood, new Vector3(-half, top - 0.3f, from), new Vector3(half, top, to));
            foreach (float x in new[] { -half + 0.2f, 0f, half - 0.2f })
            {
                Beam(new Vector3(x, top - 0.23f, from), new Vector3(x, top - 0.23f, to), 0.26f, 0.28f, Vector3.up, Tone(0.95f));
            }

            foreach (float z in new[] { from + 0.25f, 9.6f })
            {
                foreach (float x in new[] { -half + 0.15f, half - 0.15f })
                {
                    Fine(Part.Bark).Log(new Vector3(x * 1.12f, -L.DitchDepth - 0.7f, z), new Vector3(x, top - 0.36f, z), 0.16f, 0.14f, 9, Tone(1f), Next(0f, 9f));
                }

                Beam(new Vector3(-half - 0.1f, top - 0.46f, z), new Vector3(half + 0.1f, top - 0.46f, z), 0.24f, 0.24f, Vector3.up, Tone(0.95f));
                Beam(new Vector3(-half * 1.05f, -L.DitchDepth + 0.1f, z + 0.14f), new Vector3(half, top - 0.55f, z + 0.14f), 0.14f, 0.1f, Vector3.forward, Tone(0.95f));
            }

            foreach (float x in new[] { -half + 0.08f, half - 0.08f })
            {
                Railing(new Vector3(x, top, from + 0.1f), new Vector3(x, top, to - 0.1f));
            }
        }

        // ------------------------------------------------------------------ the ditch's outer edge

        /// <summary>Sharpened stakes that lean out over the far edge of the ditch, except on the roads. Those before a breach can be cleared away.</summary>
        private void BuildStakes()
        {
            var before = new List<(Vector3 at, Vector3 lean, float r)>();
            foreach (L.Side side in L.Sides)
            {
                float s0 = side.Start(L.StakesAt), e0 = side.End(L.StakesAt);
                int count = Mathf.RoundToInt((e0 - s0) / 0.62f);
                Vector3 last = default;
                bool run = false;
                for (int i = 0; i <= count; i++)
                {
                    float x = Mathf.Lerp(s0, e0, i / (float)count);
                    Vector3 at = side.At(x + Next(-0.08f, 0.08f), L.StakesAt + Next(-0.12f, 0.12f));
                    if (L.WayGap(at.x, at.z) < 0.7f)
                    {
                        run = false;
                        continue;
                    }

                    at.y = Ground(at.x, at.z);
                    Vector3 lean = side.Rotation * new Vector3(Next(-0.22f, 0.22f), Next(1.15f, 1.5f), Next(0.85f, 1.15f));
                    float r = Next(0.06f, 0.085f);
                    if (L.LaneGap(at.x, at.z) < 0.3f)
                    {
                        before.Add((at, lean, r));
                        run = false;
                        continue;
                    }

                    Fine(Part.Bark).Log(at - lean * 0.35f, at + lean, r, r * 0.8f, 7, Tone(1.15f, 0.2f), Next(0f, 9f), 0.34f, Tone(1.9f, 0.14f, 0.5f));
                    if (i % 3 == 0)
                    {
                        if (run)
                        {
                            Vector3 middle = (at + last) * 0.5f + side.Rotation * new Vector3(0f, 0.6f, 0.5f);
                            _colWood.Box(middle, new Vector3(Vector3.Distance(at, last) + 0.1f, 1.4f, 0.7f), side.Rotation);
                        }

                        last = at;
                        run = true;
                    }
                }
            }

            _stakesInTheWay = Apart("StakesBeforeTheBreaches", null, Vector3.zero, Quaternion.identity, () =>
            {
                for (int i = 0; i < before.Count; i++)
                {
                    (Vector3 at, Vector3 lean, float r) = before[i];
                    Fine(Part.Bark).Log(at - lean * 0.35f, at + lean, r, r * 0.8f, 7, Tone(1.15f, 0.2f), Next(0f, 9f), 0.34f, Tone(1.9f, 0.14f, 0.5f));
                    if (i > 0 && Vector3.Distance(at, before[i - 1].at) < 1f)
                    {
                        Vector3 along = before[i - 1].at - at;
                        _colWood.Box(at + along * 0.5f + lean * 0.5f, new Vector3(along.magnitude + 0.1f, 1.4f, 0.7f), Quaternion.LookRotation(Vector3.Cross(along, Vector3.up), Vector3.up));
                    }
                }
            });
        }
    }
}
