using System;
using MedievalCombat.Combat;
using UnityEngine;
using L = MedievalCombat.Arena.FortressLayout;

namespace MedievalCombat.Arena
{
    /// <summary>The soldiers' long houses: timber frame on stone, under thatch, with bunks, a hearth and a table inside.</summary>
    public sealed partial class Fortress
    {
        public const float BarracksFloor = 0.14f;
        private const float BarracksWall = 2.9f, BarracksRise = 3.3f, BarracksLight = 0.46f;

        private void BuildBarracks(L.Plot plot)
        {
            Stand(plot.Position, plot.Yaw, plot.Width, plot.Depth);
            At(plot.Position, plot.Rotation);
            float half = plot.Width * 0.5f, deep = plot.Depth * 0.5f;
            const float stone = 0.36f, wall = 0.2f;
            float timber = Next(0.85f, 1.05f);
            var door = new Opening(0f, 0f, 0.68f, 2.15f);
            Opening[] front = { new Opening(-3.9f, 1.35f, 0.3f, 0.85f), new Opening(2f, 1.35f, 0.4f, 0.85f), new Opening(4.75f, 1.35f, 0.35f, 0.85f) };
            Opening[] back = { new Opening(-3.7f, 1.35f, 0.4f, 0.85f), new Opening(-0.7f, 1.35f, 0.36f, 0.85f), new Opening(2.6f, 1.35f, 0.4f, 0.85f) };
            Opening[] west = { new Opening(0f, 1.35f, 0.4f, 0.85f) };

            for (int k = 0; k < 4; k++)
            {
                // Front, right, back, left; along each, x runs the way it does seen from outside.
                int side = k;
                bool lengthwise = side % 2 == 0;
                float reach = lengthwise ? half : deep, face = lengthwise ? deep : half;
                Opening[] seen = side == 0 ? front : side == 2 ? back : side == 3 ? west : Array.Empty<Opening>();
                float way = side == 0 ? -1f : 1f; // given along the house's own x
                Opening[] windows = Array.ConvertAll(seen, o => new Opening(o.X * way, o.Sill, o.Half, o.Height));
                Within(Vector3.zero, Quaternion.Euler(0f, side == 0 ? 180f : side == 1 ? 90f : side == 2 ? 0f : -90f, 0f), () =>
                {
                    float full = lengthwise ? reach : reach - stone; // the long walls take the corners
                    Opening[] ways = side == 0 ? new[] { door } : Array.Empty<Opening>();
                    Wall(Part.StoneWall, Part.StoneWall, new Vector3(-full, 0f, face - stone * 0.5f), new Vector3(full, 0f, face - stone * 0.5f), -0.35f, 0.6f, stone, 1f, BarracksLight, _colStone, ways);
                    var holes = new Opening[windows.Length + ways.Length];
                    windows.CopyTo(holes, 0);
                    ways.CopyTo(holes, windows.Length);
                    full = lengthwise ? reach - 0.06f : reach - 0.06f - wall;
                    float line = face - 0.06f - wall * 0.5f;
                    Wall(Part.Plaster, Part.Plaster, new Vector3(-full, 0f, line), new Vector3(full, 0f, line), 0.6f, BarracksWall, wall, 1f, BarracksLight * 1.05f, _colWood, holes);
                    LongFrame(reach - 0.06f, face - 0.03f, 1f, holes, timber);
                    Within(new Vector3(0f, 0f, 2f * line), Quaternion.Euler(0f, 180f, 0f), () => Indoors(BarracksLight, () =>
                        LongFrame(reach - 0.3f, line + wall * 0.5f + 0.02f, -1f, holes, timber)));
                    foreach (Opening o in windows)
                    {
                        Casement(o, line, wall);
                    }
                });
            }

            Gables(Part.Plaster, half - 0.06f, deep - 0.06f, BarracksWall, BarracksRise, timber);
            Indoors(BarracksLight, () =>
            {
                foreach (float x in new[] { -1f, 1f })
                {
                    float at = x * (half - 0.2f);
                    Triangle(Fine(Part.Plaster), new Vector3(at, BarracksWall - 0.05f, -deep), new Vector3(at, BarracksWall - 0.05f, deep), new Vector3(at, BarracksWall + BarracksRise, 0f), Tone(1f, 0.03f));
                }
            });
            GableRoof(Part.RoofThatch, new Vector3(0f, BarracksWall, 0f), Vector3.right, plot.Width, plot.Depth, BarracksRise, 0.65f, 0.5f);
            float slope = BarracksRise / deep;
            foreach (float turn in new[] { 0f, 180f })
            {
                Within(Vector3.zero, Quaternion.Euler(0f, turn, 0f), () =>
                    Slope(_colWood, half + 0.4f, -deep - 0.6f, BarracksWall - slope * 0.6f + 0.2f, 0f, BarracksWall + BarracksRise + 0.2f, 0.35f));
            }

            foreach (float x in new[] { -1f, 1f })
            {
                Solid(_colWood, new Vector3(x * half - 0.15f, BarracksWall, -deep * 0.5f), new Vector3(x * half + 0.15f, BarracksWall + BarracksRise * 0.5f, deep * 0.5f));
            }

            // Out of doors: the step, a bench, firewood, the leaf thrown back.
            Fine(Part.Rock).Box(new Vector3(-0.95f, -0.3f, -deep - 0.55f), new Vector3(0.95f, 0.08f, -deep + 0.3f), Tone(1.05f));
            Solid(_colStone, new Vector3(-0.95f, -0.3f, -deep - 0.55f), new Vector3(0.95f, 0.08f, -deep + 0.4f));
            Leaf(new Vector3(-0.72f, 0.05f, -deep - 0.04f), 174f, 1.3f, 2.1f);
            Bench(new Vector3(2f, 0f, -deep - 0.42f), 0f, 1.7f);
            Firewood(new Vector3(-3.2f, 0f, deep + 0.42f), 2.4f, 1f);
            Cask(new Vector3(-half + 0.8f, 0f, -deep - 0.5f), 1f);
            Solid(_colWood, new Vector3(-half + 0.45f, 0f, -deep - 0.85f), new Vector3(-half + 1.15f, 0.92f, -deep - 0.15f));
            Within(new Vector3(0f, 0f, -deep), Quaternion.Euler(0f, 180f, 0f), () =>
            {
                Shield(new Vector3(0f, 2.62f, 0f), 0.24f, _detail.Next(6));
                Torch(new Vector3(1.05f, 2.05f, 0.03f), 7f, 1.8f, true);
            });

            Indoors(BarracksLight, () => InTheBarracks(half - stone, deep - stone));
            Chimney(new Vector3(half - 0.85f, BarracksWall, 0f), BarracksWall + BarracksRise + 1.15f);
            _chimneyTops.Add(_place.MultiplyPoint3x4(new Vector3(half - 0.85f, BarracksWall + BarracksRise + 1.5f, 0f)));
            AtTown();
        }

        /// <summary>Posts, rails and braces on a wall towards +Z, clear of its openings, whose x runs the other way when <paramref name="hand"/> is -1.</summary>
        private void LongFrame(float reach, float face, float hand, Opening[] openings, float timber)
        {
            const float low = 0.68f, high = BarracksWall - 0.1f;
            bool Free(float a, float b)
            {
                foreach (Opening o in openings)
                {
                    float x = o.X * hand;
                    if (b > x - o.Half - 0.05f && a < x + o.Half + 0.05f)
                    {
                        return false;
                    }
                }

                return true;
            }

            int bays = Mathf.RoundToInt(reach * 2f / 1.45f);
            float bay = reach * 2f / bays;
            for (int i = 0; i <= bays; i++)
            {
                float x = -reach + bay * i, wide = i == 0 || i == bays ? 0.24f : 0.17f;
                if (Free(x - wide * 0.5f, x + wide * 0.5f))
                {
                    Beam(new Vector3(x + Next(-0.02f, 0.02f), low - 0.08f, face), new Vector3(x, high, face), wide, 0.12f, Vector3.forward, Tone(timber));
                }

                if (i < bays && Free(x, x + bay))
                {
                    if (i == 0 || i == bays - 1)
                    {
                        Beam(new Vector3(i == 0 ? x + bay * 0.95f : x + bay * 0.05f, low, face - 0.01f), new Vector3(i == 0 ? x + bay * 0.05f : x + bay * 0.95f, high, face - 0.01f), 0.15f, 0.1f, Vector3.forward, Tone(timber));
                    }
                    else
                    {
                        Beam(new Vector3(x, 1.72f, face - 0.006f), new Vector3(x + bay, 1.72f, face - 0.006f), 0.13f, 0.11f, Vector3.forward, Tone(timber));
                    }
                }
            }

            Beam(new Vector3(-reach - 0.05f, high, face + 0.012f), new Vector3(reach + 0.05f, high, face + 0.012f), 0.2f, 0.14f, Vector3.forward, Tone(timber));
            // The sill beam runs on both sides of a door.
            float from = -reach;
            foreach (Opening o in openings)
            {
                if (o.Sill < 0.5f)
                {
                    Beam(new Vector3(from, low, face + 0.012f), new Vector3(o.X * hand - o.Half, low, face + 0.012f), 0.18f, 0.14f, Vector3.forward, Tone(timber));
                    from = o.X * hand + o.Half;
                }

                foreach (float s in new[] { -1f, 1f })
                {
                    Beam(new Vector3(o.X * hand + s * (o.Half + 0.07f), Mathf.Max(o.Sill, 0.05f) - 0.05f, face), new Vector3(o.X * hand + s * (o.Half + 0.07f), o.Top + 0.06f, face), 0.15f, 0.15f, Vector3.forward, Tone(timber));
                }

                Beam(new Vector3(o.X * hand - o.Half - 0.2f, o.Top + 0.08f, face + 0.01f), new Vector3(o.X * hand + o.Half + 0.2f, o.Top + 0.08f, face + 0.01f), 0.16f, 0.17f, Vector3.forward, Tone(timber));
                if (o.Sill > 0.5f)
                {
                    Beam(new Vector3(o.X * hand - o.Half - 0.2f, o.Sill - 0.05f, face + 0.02f), new Vector3(o.X * hand + o.Half + 0.2f, o.Sill - 0.05f, face + 0.02f), 0.1f, 0.19f, Vector3.forward, Tone(timber));
                }
            }

            Beam(new Vector3(from, low, face + 0.012f), new Vector3(reach, low, face + 0.012f), 0.18f, 0.14f, Vector3.forward, Tone(timber));
        }

        /// <summary>An unglazed window: two bars across it, and shutters folded back outside.</summary>
        private void Casement(Opening o, float line, float wall)
        {
            Beam(new Vector3(o.X, o.Sill, line), new Vector3(o.X, o.Top, line), 0.055f, 0.055f, Vector3.forward, Tone(0.8f));
            Beam(new Vector3(o.X - o.Half, (o.Sill + o.Top) * 0.5f, line), new Vector3(o.X + o.Half, (o.Sill + o.Top) * 0.5f, line), 0.05f, 0.05f, Vector3.forward, Tone(0.8f));
            foreach (float x in new[] { -1f, 1f })
            {
                Within(new Vector3(o.X + x * (o.Half + 0.14f), o.Sill, line + wall * 0.5f + 0.16f), Quaternion.Euler(0f, -x * Next(6f, 18f), 0f), () =>
                {
                    float wide = o.Half * 0.95f;
                    for (int i = 0; i < 3; i++)
                    {
                        float c = x * wide * (i + 0.5f) / 3f;
                        Beam(new Vector3(c, 0f, 0f), new Vector3(c, o.Height, 0f), wide / 3f - 0.006f, 0.03f, Vector3.forward, Tone(1.25f, 0.12f));
                    }

                    foreach (float y in new[] { 0.16f, o.Height - 0.16f })
                    {
                        Beam(new Vector3(0f, y, 0.025f), new Vector3(x * wide, y, 0.025f), 0.06f, 0.025f, Vector3.forward, Tone(1.1f));
                    }
                });
            }
        }

        /// <summary>Between walls that are <paramref name="half"/> and <paramref name="deep"/> from the middle.</summary>
        private void InTheBarracks(float half, float deep)
        {
            const float y = BarracksFloor;
            Planks(-half, half, -deep, deep, y, 0.95f);
            // Tie beams on posts, and the rafters' collars above them.
            foreach (float x in new[] { -4.35f, -1.45f, 1.45f, 4.35f })
            {
                Beam(new Vector3(x, BarracksWall - 0.08f, -deep - 0.2f), new Vector3(x, BarracksWall - 0.08f, deep + 0.2f), 0.22f, 0.24f, Vector3.up, Tone(0.95f));
                Beam(new Vector3(x, BarracksWall, 0f), new Vector3(x, BarracksWall + BarracksRise - 0.25f, 0f), 0.17f, 0.17f, Vector3.right, Tone(0.95f));
                foreach (float z in new[] { -1f, 1f })
                {
                    Beam(new Vector3(x, BarracksWall + 0.2f, z * 0.1f), new Vector3(x, BarracksWall + 1.55f, z * 1.55f), 0.13f, 0.12f, Vector3.right, Tone(0.95f));
                    Beam(new Vector3(x, 1.95f, z * deep), new Vector3(x, BarracksWall - 0.15f, z * (deep - 0.75f)), 0.14f, 0.12f, Vector3.right, Tone(0.95f));
                }
            }

            foreach (float x in new[] { -5.05f, -2.2f, 0.8f })
            {
                Bunk(new Vector3(x, y, deep - 0.5f), 180f);
            }

            foreach (float x in new[] { -5.05f, -2.55f })
            {
                Bunk(new Vector3(x, y, -deep + 0.5f), 0f);
            }

            Chest(new Vector3(2.75f, y, deep - 0.36f), 180f, 1f);
            Chest(new Vector3(-3.7f, y, deep - 0.42f), 180f, 0.66f);
            Chest(new Vector3(-half + 0.4f, y, 0f), 90f, 1f);
            Table(new Vector3(0.9f, y, -0.05f), 0f, 3.6f, 0.85f);
            Rug(new Vector3(-2.9f, y, 0f), 0f, 2f, 1.3f, Part.ClothOchre, Part.ClothRed);
            Hearth(new Vector3(half, y, 0f), -90f, 1.8f, BarracksWall + 1.1f - y, 9f, 4.2f, true);
            Firewood(new Vector3(half - 0.7f, y, 1.55f), 0.9f, 0.55f);
            ArmsRack(new Vector3(3.35f, y, -deep), 0f, 1.7f, false);
            ArmourStand(new Vector3(5.4f, y, -deep + 0.45f), -20f);
            OnWall(new Vector3(0f, 0f, deep + 0.05f), 180f, () =>
            {
                Shield(new Vector3(-3.7f, 1.95f, 0f), 0.38f, _detail.Next(6));
                Shield(new Vector3(-4.7f, 1.95f, 0f), 0.38f, _detail.Next(6));
            });
            OnWall(new Vector3(-half - 0.05f, 0f, 0f), 90f, () =>
            {
                Shield(new Vector3(1.35f, 2f, 0f), 0.36f, _detail.Next(6));
                Shield(new Vector3(-1.35f, 2f, 0f), 0.36f, _detail.Next(6));
            });
            // Lanterns on the tie beams.
            foreach (float x in new[] { -4.35f, 1.45f })
            {
                Fine(Part.Iron).Log(new Vector3(x, 2.7f, 0f), new Vector3(x, 2.42f, 0f), 0.008f, 0.008f, 5, Dye(Color.white));
                foreach (float t in new[] { 2.17f, 2.41f })
                {
                    Fine(Part.Iron).Box(new Vector3(x - 0.08f, t, -0.08f), new Vector3(x + 0.08f, t + 0.018f, 0.08f), Dye(Color.white));
                }

                foreach (float a in new[] { -0.07f, 0.07f })
                {
                    foreach (float b in new[] { -0.07f, 0.07f })
                    {
                        Fine(Part.Iron).Box(new Vector3(x + a - 0.008f, 2.17f, b - 0.008f), new Vector3(x + a + 0.008f, 2.42f, b + 0.008f), Dye(Color.white));
                    }
                }

                Candle(new Vector3(x, 2.19f, 0f), 0.09f);
                Burn(new Vector3(x, 2.1f, 0f), 0.08f, 7f, 2.2f, false);
            }
        }
    }
}
