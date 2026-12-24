using System;
using MedievalCombat.Combat;
using UnityEngine;
using L = MedievalCombat.Arena.FortressLayout;

namespace MedievalCombat.Arena
{
    /// <summary>What a garrison lives from, round the open yard: stable, smithy, stores, field kitchen, garden, tents and the training ground.</summary>
    public sealed partial class Fortress
    {
        private void BuildYard()
        {
            BuildWell(L.Well);
            BuildStable();
            BuildSmithy();
            BuildStores();
            BuildFieldKitchen();
            Garden(L.Garden.Position, L.Garden.Yaw, L.Garden.Width, L.Garden.Depth);
            BuildTraining();
            Tent(new Vector3(-3.6f, 0f, 33.6f), 168f, 4.4f, 5f, 2.7f);
            Tent(new Vector3(-3.4f, 0f, 26f), 190f, 3.6f, 4.2f, 2.3f);
            Tent(new Vector3(-9.6f, 0f, 38.6f), 160f, 3.6f, 4.2f, 2.3f);
            Campfire(new Vector3(-7.6f, 0f, 28.8f));
            BuildCart(new Vector3(20.6f, 0f, -8.6f), 118f);
            BuildCart(new Vector3(-15.4f, 0f, 14.2f), 20f);
            Bales(new Vector3(29.8f, 0f, 13.2f), 12f, 3);
            Bales(new Vector3(-29.6f, 0f, -10.6f), 70f, 2);
            Goods(new Vector3(24.4f, 0f, 16f), 30f);
            Goods(new Vector3(-20f, 0f, 21.4f), -30f);
            Goods(new Vector3(-6.4f, 0f, -25.2f), 60f);
            foreach (Vector3 at in new[] { new Vector3(-8.6f, 0f, 9.4f), new Vector3(-9.8f, 0f, -9.4f), new Vector3(10.6f, 0f, -10f) })
            {
                Brazier(at);
            }
        }

        // ------------------------------------------------------------------ sheds

        /// <summary>A roof on posts, open to -Z, with boards on the other sides.</summary>
        private void OpenShed(L.Plot plot, float front, float rise, Part roof, Action inside)
        {
            Stand(plot.Position, plot.Yaw, plot.Width, plot.Depth, false);
            At(plot.Position, plot.Rotation);
            float half = plot.Width * 0.5f, deep = plot.Depth * 0.5f;
            int bays = Mathf.Max(2, Mathf.RoundToInt(plot.Width / 2.8f));
            for (int i = 0; i <= bays; i++)
            {
                float x = Mathf.Lerp(-half, half, i / (float)bays);
                foreach (float z in new[] { -deep, deep })
                {
                    Post(new Vector3(x, 0f, z), front, 0.2f);
                    Solid(_colWood, new Vector3(x - 0.1f, 0f, z - 0.1f), new Vector3(x + 0.1f, front, z + 0.1f));
                    foreach (float way in new[] { -1f, 1f })
                    {
                        if (i + way >= 0f && i + way <= bays)
                        {
                            Beam(new Vector3(x + way * 0.06f, front - 0.7f, z), new Vector3(x + way * 0.65f, front - 0.08f, z), 0.12f, 0.1f, Vector3.forward, Tone(1f));
                        }
                    }
                }

                Beam(new Vector3(x, front, -deep - 0.15f), new Vector3(x, front, deep + 0.15f), 0.18f, 0.18f, Vector3.up, Tone(1f));
                Beam(new Vector3(x, front, 0f), new Vector3(x, front + rise - 0.15f, 0f), 0.14f, 0.14f, Vector3.right, Tone(1f));
            }

            foreach (float z in new[] { -deep, deep })
            {
                Beam(new Vector3(-half - 0.2f, front - 0.02f, z), new Vector3(half + 0.2f, front - 0.02f, z), 0.2f, 0.18f, Vector3.forward, Tone(1f));
            }

            BoardWall(new Vector3(-half, 0f, deep), new Vector3(half, 0f, deep), 0.08f, front - 0.1f);
            Solid(_colWood, new Vector3(-half, 0f, deep - 0.06f), new Vector3(half, front, deep + 0.06f));
            foreach (float x in new[] { -half, half })
            {
                BoardWall(new Vector3(x, 0f, -deep), new Vector3(x, 0f, deep), 0.08f, front - 0.1f);
                RoofTruss(x, front, deep, rise);
                Solid(_colWood, new Vector3(x - 0.06f, 0f, -deep), new Vector3(x + 0.06f, front, deep));
            }

            GableRoof(roof, new Vector3(0f, front, 0f), Vector3.right, plot.Width, plot.Depth, rise, 0.5f, 0.4f);
            float slope = rise / deep;
            foreach (float turn in new[] { 0f, 180f })
            {
                Within(Vector3.zero, Quaternion.Euler(0f, turn, 0f), () => Slope(_colWood, half + 0.35f, -deep - 0.45f, front - slope * 0.45f + 0.12f, 0f, front + rise + 0.12f, 0.2f));
            }

            Indoors(0.75f, inside);
            AtTown();
        }

        private void BuildStable()
        {
            L.Plot plot = L.Stable;
            float half = plot.Width * 0.5f, deep = plot.Depth * 0.5f;
            OpenShed(plot, 2.7f, 1.6f, Part.RoofThatch, () =>
            {
                int stalls = 4;
                for (int i = 1; i < stalls; i++)
                {
                    float x = Mathf.Lerp(-half, half, i / (float)stalls);
                    foreach (float y in new[] { 0.45f, 0.85f, 1.25f })
                    {
                        Beam(new Vector3(x, y, -deep + 0.9f), new Vector3(x, y, deep), 0.18f, 0.06f, Vector3.right, Tone(1.1f, 0.14f));
                    }

                    Post(new Vector3(x, 0f, -deep + 0.9f), 1.5f, 0.15f);
                    Solid(_colWood, new Vector3(x - 0.06f, 0f, -deep + 0.85f), new Vector3(x + 0.06f, 1.4f, deep));
                }

                // The manger along the back, full of hay.
                Beam(new Vector3(-half + 0.1f, 0.75f, deep - 0.7f), new Vector3(half - 0.1f, 0.75f, deep - 0.7f), 0.34f, 0.05f, Vector3.forward, Tone(1.1f));
                Fine(Part.WoodPlanks).Box(new Vector3(-half + 0.1f, 0.5f, deep - 0.7f), new Vector3(half - 0.1f, 0.56f, deep), Tone(0.9f));
                Hay(new Vector3(0f, 0.7f, deep - 0.38f), half - 0.2f, 0.3f, 0.26f);
                Solid(_colWood, new Vector3(-half, 0f, deep - 0.75f), new Vector3(half, 0.95f, deep));
                Straw(new Vector3(0f, 0f, 0.3f), half - 0.3f, deep - 0.8f);
            });

            L.Plot field = L.Paddock;
            float fx = field.Width * 0.5f, fz = field.Depth * 0.5f;
            Vector3 a = field.ToWorld(-fx, 0f, -fz), b = field.ToWorld(fx, 0f, -fz), c = field.ToWorld(fx, 0f, fz), d = field.ToWorld(-fx, 0f, fz);
            BuildFenceRun(a, b, 1.2f);
            BuildFenceRun(b, c, 1.2f);
            BuildFenceRun(c, d, 1.2f);
            BuildFenceRun(d, field.ToWorld(-fx, 0f, 0.6f), 1.2f);
            Trough(field.ToWorld(1.6f, 0f, fz - 0.8f), field.Yaw);
            Haystack(field.ToWorld(fx - 1.5f, 0f, -fz + 1.5f), 1.15f, 1.7f);
        }

        /// <summary>Hay in a long heap along X.</summary>
        private void Hay(Vector3 at, float half, float deep, float tall)
        {
            float wave = Next(0f, 90f);
            Sheet(Fine(Part.RoofThatch), Mathf.CeilToInt(half * 6f), 8, (u, v) =>
            {
                float x = Mathf.Lerp(-half, half, u), off = v * 2f - 1f;
                return at + new Vector3(x, tall * Mathf.Sqrt(Mathf.Max(0f, 1f - off * off)) * (0.6f + 0.8f * Noise(x + wave, off, 0.4f)), off * deep);
            }, Tone(1.5f, 0.05f, 0f), Vector3.up);
        }

        private void Straw(Vector3 at, float half, float deep)
        {
            float wave = Next(0f, 90f);
            Sheet(Fine(Part.RoofThatch), 24, 12, (u, v) =>
            {
                float x = (u * 2f - 1f) * half, z = (v * 2f - 1f) * deep, edge = Mathf.Min(half - Mathf.Abs(x), deep - Mathf.Abs(z));
                return at + new Vector3(x, -0.03f + 0.07f * Mathf.Clamp01(edge * 2f) * (0.5f + Noise(x + wave, z, 0.5f)), z);
            }, Tone(1.35f, 0.05f, 0f), Vector3.up);
        }

        private void Haystack(Vector3 at, float r, float tall)
        {
            Fine(Part.RoofThatch).Surface(22, 12, (u, v) =>
            {
                float a = u * Mathf.PI * 2f, w = r * (v < 0.55f ? 0.86f + 0.2f * Mathf.Sin(v / 0.55f * Mathf.PI * 0.6f) : 1.04f * Mathf.Cos((v - 0.55f) / 0.45f * Mathf.PI * 0.5f));
                w *= 0.93f + 0.14f * Noise(Mathf.Cos(a) * 1.4f + at.x, Mathf.Sin(a) * 1.4f + v * 2f + at.z, 0.5f);
                return at + new Vector3(Mathf.Cos(a) * w, v * tall, Mathf.Sin(a) * w);
            }, (_, __) => Tone(1.35f, 0.04f), true);
            Fine(Part.Bark).Log(at + Vector3.up * (tall - 0.2f), at + Vector3.up * (tall + 0.4f), 0.035f, 0.03f, 6, Tone(1f));
            Stand(at, 0f, r * 1.6f, r * 1.6f);
            _colWood.Cylinder(at, Vector3.up, r, r * 0.55f, tall, 10);
        }

        private void Trough(Vector3 at, float yaw)
        {
            Stand(at, yaw, 2.2f, 0.7f);
            At(at, Quaternion.Euler(0f, yaw, 0f));
            foreach (float z in new[] { -0.3f, 0.3f })
            {
                Fine(Part.WoodPlanks).Box(new Vector3(-1.05f, 0.12f, z - 0.035f), new Vector3(1.05f, 0.6f, z + 0.035f), Tone(1f), Next(0f, 9f));
            }

            foreach (float x in new[] { -1f, 1f })
            {
                Fine(Part.WoodPlanks).Box(new Vector3(x - 0.035f, 0.12f, -0.3f), new Vector3(x + 0.035f, 0.6f, 0.3f), Tone(1f), Next(0f, 9f));
                Beam(new Vector3(x * 0.75f, 0.06f, -0.38f), new Vector3(x * 0.75f, 0.06f, 0.38f), 0.12f, 0.12f, Vector3.up, Tone(1f));
            }

            Fine(Part.Glass).Quad(new Vector3(-1f, 0.5f, 0.28f), new Vector3(1f, 0.5f, 0.28f), new Vector3(1f, 0.5f, -0.28f), new Vector3(-1f, 0.5f, -0.28f), Tone(1.2f));
            Solid(_colWood, new Vector3(-1.05f, 0f, -0.35f), new Vector3(1.05f, 0.6f, 0.35f));
            AtTown();
        }

        private void BuildSmithy()
        {
            L.Plot plot = L.Smithy;
            float half = plot.Width * 0.5f, deep = plot.Depth * 0.5f;
            OpenShed(plot, 2.75f, 1.5f, Part.RoofTileDark, () =>
            {
                TownMesh stone = Fine(Part.StoneWall);
                stone.Box(new Vector3(0.6f, 0f, deep - 1.5f), new Vector3(2.5f, 0.82f, deep - 0.25f), Tone(1.2f));
                stone.Box(new Vector3(0.5f, 0.82f, deep - 1.58f), new Vector3(2.6f, 0.92f, deep - 0.2f), Tone(1.35f));
                stone.Beam(new Vector3(1.55f, 1.95f, deep - 0.72f), new Vector3(1.55f, 2.9f, deep - 0.5f), 1.9f, 1.2f, Vector3.forward, Tone(1.1f), 0f, 0.55f);
                Fine(Part.Rock).Stone(new Vector3(1.55f, 0.92f, deep - 0.85f), new Vector3(0.62f, 0.13f, 0.42f), 3f, Dye(new Color(0.35f, 0.3f, 0.28f)), 7);
                Fine(Part.Goods).Stone(new Vector3(1.55f, 0.97f, deep - 0.85f), new Vector3(0.36f, 0.12f, 0.25f), 8f, Dye(new Color(2.6f, 0.9f, 0.25f)), 7);
                Solid(_colStone, new Vector3(0.5f, 0f, deep - 1.58f), new Vector3(2.6f, 0.92f, deep));
                Burn(new Vector3(1.55f, 1f, deep - 0.85f), 0.24f, 10f, 5f, true, true);

                // The bellows, the anvil on its stump, the slack tub, and tools on the wall.
                Within(new Vector3(-0.05f, 0.85f, deep - 0.85f), Quaternion.identity, () =>
                {
                    Fine(Part.Hide).Surface(14, 6, (u, v) =>
                    {
                        float a = u * Mathf.PI * 2f, w = Mathf.Lerp(0.3f, 0.06f, v);
                        return new Vector3(Mathf.Lerp(-0.45f, 0.5f, v), Mathf.Sin(a) * w * 0.7f, Mathf.Cos(a) * w);
                    }, (_, __) => Dye(new Color(0.42f, 0.25f, 0.15f)));
                    Beam(new Vector3(-0.5f, 0.24f, 0f), new Vector3(0.45f, 0.06f, 0f), 0.5f, 0.03f, Vector3.up, Tone(1.2f), 0.3f);
                    Beam(new Vector3(-0.5f, -0.24f, 0f), new Vector3(0.45f, -0.06f, 0f), 0.5f, 0.03f, Vector3.up, Tone(1.2f), 0.3f);
                    Post(new Vector3(-0.2f, -0.85f, 0f), 0.62f, 0.12f);
                });
                Fine(Part.Bark).Log(new Vector3(0.5f, 0f, -0.2f), new Vector3(0.5f, 0.52f, -0.2f), 0.27f, 0.25f, 12, Tone(1.1f), 0f, 0f, Tone(1.9f));
                Fine(Part.Iron).Box(new Vector3(0.37f, 0.52f, -0.28f), new Vector3(0.63f, 0.6f, -0.12f), Dye(Color.white * 1.4f));
                Fine(Part.Iron).Box(new Vector3(0.43f, 0.6f, -0.25f), new Vector3(0.57f, 0.7f, -0.15f), Dye(Color.white * 1.4f));
                Fine(Part.Iron).Box(new Vector3(0.28f, 0.7f, -0.28f), new Vector3(0.74f, 0.8f, -0.12f), Dye(Color.white * 1.7f));
                Fine(Part.Iron).Log(new Vector3(0.28f, 0.75f, -0.2f), new Vector3(0.02f, 0.77f, -0.2f), 0.055f, 0.012f, 8, Dye(Color.white * 1.7f));
                Solid(_colStone, new Vector3(0.22f, 0f, -0.48f), new Vector3(0.78f, 0.8f, 0.08f));
                Cask(new Vector3(-0.75f, 0f, 0.15f), 0.72f);
                Solid(_colWood, new Vector3(-1f, 0f, -0.1f), new Vector3(-0.5f, 0.66f, 0.4f));
                Table(new Vector3(-half + 0.65f, 0f, 0.3f), 90f, 2.6f, 0.75f, false, false);
                Sword(new Vector3(-half + 0.6f, 0.82f, -0.5f), new Vector3(0.1f, 0f, 1f), Vector3.up);
                Sword(new Vector3(-half + 0.8f, 0.82f, 0.6f), new Vector3(-0.05f, 0f, 1f), Vector3.up);
                if (kit.rackSwords != null && kit.rackSwords.Length > 0)
                {
                    int[] wallOrder = { 0, 1, 2, 1, 0 }; // arming sword, hand axe, longsword, hand axe, arming sword
                    for (int i = 0; i < wallOrder.Length; i++)
                    {
                        GameObject prefab = kit.rackSwords[wallOrder[i] % kit.rackSwords.Length];
                        if (prefab == null)
                        {
                            continue;
                        }

                        float x = -2.02f + i * 0.42f;
                        Bounds box = PropDisplay.BoundsOf(prefab);
                        float depth = Mathf.Min(box.size.x, box.size.y) * 0.5f;
                        Vector3 top = new Vector3(x, 2.08f, deep - 0.11f - depth);
                        PropDisplay.PlaceWeaponFromButt(prefab, WeaponProps, _place, top, Vector3.down, Vector3.back, cullHeight: 0.01f);
                    }

                    if (kit.rackSwords.Length > 3 && kit.rackSwords[3] != null)
                    {
                        PropDisplay.PlaceWeaponFromButt(kit.rackSwords[3], WeaponProps, _place,
                            new Vector3(-half + 0.36f, 0.02f, -1.25f), new Vector3(-0.14f, 1f, 0.04f), Vector3.right, cullHeight: 0.01f);
                    }
                }
                else
                {
                    for (int i = 0; i < 7; i++)
                    {
                        float x = -2f + i * 0.28f;
                        Fine(Part.Iron).Log(new Vector3(x, 2.1f, deep - 0.09f), new Vector3(x + 0.03f, Next(1.45f, 1.65f), deep - 0.09f), 0.012f, 0.012f, 5, Dye(Color.white * 1.5f));
                        Fine(Part.Iron).Box(new Vector3(x - 0.03f, 1.38f, deep - 0.12f), new Vector3(x + 0.08f, 1.46f, deep - 0.06f), Dye(Color.white * 1.5f));
                    }
                }

                Beam(new Vector3(-2.2f, 2.1f, deep - 0.06f), new Vector3(0f, 2.1f, deep - 0.06f), 0.08f, 0.05f, Vector3.forward, Tone(1.1f));
            });
            At(plot.Position, plot.Rotation);
            Chimney(new Vector3(1.55f, 2.6f, deep - 0.5f), 5.6f);
            _chimneyTops.Add(_place.MultiplyPoint3x4(new Vector3(1.55f, 5.95f, deep - 0.5f)));
            AtTown();
        }

        private void BuildStores()
        {
            L.Plot store = L.Store;
            BuildHouse(new HouseSpec(store.Position.x, store.Position.z, store.Yaw, store.Width, store.Depth, 3.3f, 3f, WallKind.WoodBarn, RoofKind.ClayDark));
            Goods(store.ToWorld(-3.9f, 0f, -store.Depth * 0.5f - 1f), store.Yaw);
            At(store.Position, store.Rotation);
            Firewood(new Vector3(3.6f, 0f, -store.Depth * 0.5f - 0.4f), 3.2f, 1.25f);
            AtTown();
            OpenShed(L.Shed, 2.5f, 1.2f, Part.RoofTileDark, () =>
            {
                Firewood(new Vector3(2.6f, 0f, 1.6f), 3f, 1.6f);
                Solid(_colWood, new Vector3(1f, 0f, 1.25f), new Vector3(4.2f, 1.6f, 2f));
                foreach ((float x, float z) in new[] { (-3.8f, 1.5f), (-3.1f, 1.55f), (-3.5f, 0.85f), (-2.3f, 1.5f) })
                {
                    Cask(new Vector3(x, 0f, z), 1f);
                }

                Solid(_colWood, new Vector3(-4.2f, 0f, 0.5f), new Vector3(-1.95f, 0.92f, 1.95f));
                Crate(new Vector3(-0.9f, 0f, 1.4f), 5f, 0.85f, 0.7f);
                Crate(new Vector3(-0.1f, 0f, 1.5f), -8f, 0.7f, 0.55f);
                Solid(_colWood, new Vector3(-1.4f, 0f, 0.95f), new Vector3(0.3f, 0.7f, 1.95f));
            });
        }

        /// <summary>Barrels, crates and sacks that wait to be carried in.</summary>
        private void Goods(Vector3 at, float yaw)
        {
            Stand(at, yaw, 2.2f, 1.4f);
            At(at, Quaternion.Euler(0f, yaw, 0f));
            Cask(new Vector3(-0.75f, 0f, 0.2f), 1f);
            Cask(new Vector3(-0.1f, 0f, 0.35f), 0.95f);
            Crate(new Vector3(0.65f, 0f, 0.2f), 8f, 0.72f, 0.55f);
            Crate(new Vector3(0.62f, 0.55f, 0.22f), -14f, 0.5f, 0.4f);
            Sack(new Vector3(-0.45f, 0f, -0.4f), 0.68f, false);
            Sack(new Vector3(0.1f, 0f, -0.45f), 0.6f, true);
            Solid(_colWood, new Vector3(-1.08f, 0f, -0.7f), new Vector3(1.05f, 0.9f, 0.65f));
            AtTown();
        }

        private void Bales(Vector3 at, float yaw, int count)
        {
            Stand(at, yaw, 1.3f * count, 1f);
            At(at, Quaternion.Euler(0f, yaw, 0f));
            for (int i = 0; i < count + 1; i++)
            {
                bool top = i == count;
                float x = top ? -0.1f : (i - (count - 1) * 0.5f) * 1.15f;
                Bale(new Vector3(x, top ? 0.52f : 0f, Next(-0.05f, 0.05f)), Next(-6f, 6f));
            }

            Solid(_colWood, new Vector3(-0.58f * count, 0f, -0.32f), new Vector3(0.58f * count, 0.55f, 0.32f));
            AtTown();
        }

        private void Bale(Vector3 at, float yaw) => Within(at, Quaternion.Euler(0f, yaw, 0f), () =>
        {
            Fine(Part.RoofThatch).Box(new Vector3(-0.53f, 0f, -0.3f), new Vector3(0.53f, 0.52f, 0.3f), Tone(1.45f, 0.06f), Next(0f, 5f));
            foreach (float x in new[] { -0.26f, 0.26f })
            {
                Fine(Part.Goods).Box(new Vector3(x - 0.012f, -0.01f, -0.31f), new Vector3(x + 0.012f, 0.53f, 0.31f), Dye(new Color(0.45f, 0.36f, 0.22f)));
            }
        });

        // ------------------------------------------------------------------ fires

        private void Brazier(Vector3 at)
        {
            Stand(at, 0f, 0.7f, 0.7f);
            At(at, Quaternion.Euler(0f, Next(0f, 120f), 0f));
            for (int i = 0; i < 3; i++)
            {
                Vector3 way = Quaternion.Euler(0f, i * 120f, 0f) * Vector3.forward;
                Fine(Part.Iron).Log(way * 0.34f, way * 0.2f + Vector3.up * 0.95f, 0.018f, 0.018f, 6, Dye(Color.white));
            }

            for (int i = 0; i < 12; i++)
            {
                Vector3 way = Quaternion.Euler(0f, i * 30f, 0f) * Vector3.forward;
                Fine(Part.Iron).Beam(way * 0.16f + Vector3.up * 0.66f, way * 0.3f + Vector3.up * 1.06f, 0.035f, 0.012f, way, Dye(Color.white));
            }

            foreach ((float r, float y) in new[] { (0.17f, 0.67f), (0.24f, 0.86f), (0.3f, 1.05f) })
            {
                Fine(Part.Iron).Lathe(Vector3.zero, new[] { new Vector2(r, y - 0.018f), new Vector2(r + 0.012f, y), new Vector2(r, y + 0.018f) }, 16, Dye(Color.white));
            }

            Fine(Part.Goods).Stone(new Vector3(0f, 0.86f, 0f), new Vector3(0.21f, 0.14f, 0.21f), 4f, Dye(new Color(0.8f, 0.28f, 0.1f)), 6);
            Solid(_colStone, new Vector3(-0.3f, 0f, -0.3f), new Vector3(0.3f, 1.05f, 0.3f));
            Burn(new Vector3(0f, 0.98f, 0f), 0.2f, 9f, 2.6f, true, true);
            AtTown();
        }

        private void Campfire(Vector3 at)
        {
            Stand(at, 0f, 1.4f, 1.4f);
            At(at, Quaternion.identity);
            for (int i = 0; i < 9; i++)
            {
                Vector3 way = Quaternion.Euler(0f, i * 40f, 0f) * Vector3.forward;
                Fine(Part.Rock).Stone(way * 0.55f + Vector3.up * 0.05f, new Vector3(0.16f, 0.12f, 0.14f), Next(0f, 90f), Tone(0.9f, 0.15f), 5);
            }

            for (int i = 0; i < 5; i++)
            {
                Vector3 way = Quaternion.Euler(0f, i * 72f, 0f) * Vector3.forward;
                Fine(Part.Bark).Log(way * 0.4f + Vector3.up * 0.05f, Vector3.up * 0.32f, 0.05f, 0.04f, 7, Tone(0.6f), Next(0f, 9f), 0f, Tone(1.3f));
            }

            Burn(new Vector3(0f, 0.12f, 0f), 0.28f, 10f, 2.8f, true, true);
            AtTown();
        }

        private void BuildFieldKitchen()
        {
            L.Plot plot = L.Kitchen;
            foreach (float x in new[] { -1.9f, 1.4f })
            {
                Vector3 fire = plot.ToWorld(x, 0f, 1.6f);
                Campfire(fire);
                At(fire, plot.Rotation);
                foreach (float s in new[] { -1f, 1f })
                {
                    Fine(Part.Bark).Log(new Vector3(s * 0.85f, -0.1f, -0.25f), new Vector3(s * 0.8f, 1.45f, 0.02f), 0.035f, 0.03f, 6, Tone(1.1f));
                    Fine(Part.Bark).Log(new Vector3(s * 0.85f, -0.1f, 0.25f), new Vector3(s * 0.8f, 1.45f, -0.02f), 0.035f, 0.03f, 6, Tone(1.1f));
                }

                Fine(Part.Bark).Log(new Vector3(-1f, 1.38f, 0f), new Vector3(1f, 1.38f, 0f), 0.03f, 0.03f, 6, Tone(1.1f));
                Fine(Part.Iron).Log(new Vector3(0f, 1.38f, 0f), new Vector3(0f, 0.95f, 0f), 0.012f, 0.012f, 5, Dye(Color.white));
                Cauldron(new Vector3(0f, 0.5f, 0f), 0.33f);
                Fine(Part.Goods).Stone(new Vector3(0f, 0.85f, 0f), new Vector3(0.24f, 0.03f, 0.24f), 2f, Dye(new Color(0.55f, 0.38f, 0.2f), 0f), 5, 0.1f);
                Solid(_colStone, new Vector3(-0.6f, 0f, -0.6f), new Vector3(0.6f, 0.9f, 0.6f));
                AtTown();
            }

            Stand(plot.ToWorld(0f, 0f, -1.4f), plot.Yaw, 7f, 3f);
            At(plot.Position, plot.Rotation);
            Table(new Vector3(-1.9f, 0f, -1.4f), 0f, 3f);
            Table(new Vector3(1.9f, 0f, -1.4f), 0f, 3f);
            AtTown();
        }

        // ------------------------------------------------------------------ canvas

        /// <summary>A ridge tent, its mouth towards +Z of its own space.</summary>
        private void Tent(Vector3 at, float yaw, float wide, float length, float tall)
        {
            Stand(at, yaw, wide, length);
            At(at, Quaternion.Euler(0f, yaw, 0f));
            float half = wide * 0.5f, deep = length * 0.5f, wave = Next(0f, 90f);
            Color32 dye = Dye(new Color(1.05f, 1f, 0.92f) * Next(0.92f, 1.05f), 0.8f);
            foreach (float s in new[] { -1f, 1f })
            {
                float side = s;
                Sheet(Fine(Part.ClothCream), 16, 12, (u, v) =>
                {
                    float z = Mathf.Lerp(-deep, deep, u), sag = Mathf.Sin(v * Mathf.PI) * 0.09f + Mathf.Sin(u * Mathf.PI) * 0.07f * (1f - v);
                    float x = Mathf.Lerp(0f, half, v), y = Mathf.Lerp(tall, 0.05f, Mathf.Pow(v, 0.93f)) - sag;
                    return new Vector3(side * x, y + 0.03f * Noise(z + wave, v * 2f, 0.5f), z);
                }, dye, new Vector3(side, 1f, 0f));
                for (int i = 0; i < 4; i++)
                {
                    float z = Mathf.Lerp(-deep, deep, i / 3f);
                    var peg = new Vector3(side * (half + 0.75f), 0f, z);
                    Fine(Part.Goods).Log(new Vector3(side * half * 0.55f, tall * 0.47f, z), peg, 0.009f, 0.009f, 5, Dye(new Color(0.6f, 0.52f, 0.38f)));
                    Fine(Part.Timber).Log(peg + new Vector3(side * 0.04f, 0.14f, 0f), peg + new Vector3(-side * 0.04f, -0.12f, 0f), 0.02f, 0.012f, 5, Tone(1.2f));
                }

                // The mouth: a flap each side, drawn back.
                Sheet(Fine(Part.ClothCream), 8, 10, (u, v) =>
                {
                    float y = Mathf.Lerp(tall - 0.08f, 0.04f, v), edge = half * Mathf.Pow(1f - y / tall, 1.05f), x = Mathf.Lerp(edge, edge * (0.45f + 0.2f * v), u);
                    return new Vector3(side * x, y, deep + 0.02f + 0.06f * Mathf.Sin(u * 9f + v * 2f) * v + 0.22f * u * v);
                }, dye, Vector3.forward);
            }

            Triangle(Fine(Part.ClothCream), new Vector3(-half, 0.05f, -deep), new Vector3(half, 0.05f, -deep), new Vector3(0f, tall, -deep), dye);
            foreach (float z in new[] { -deep + 0.08f, deep - 0.08f })
            {
                Fine(Part.Timber).Log(new Vector3(0f, 0f, z), new Vector3(0f, tall + 0.32f, z), 0.045f, 0.035f, 7, Tone(1.1f), Next(0f, 9f));
            }

            Straw(new Vector3(0f, 0.02f, 0f), half * 0.8f, deep * 0.85f);
            Within(new Vector3(half * 0.42f, 0.05f, -deep * 0.25f), Quaternion.Euler(0f, 90f, 0f), () => Indoors(0.7f, () => Mattress(Vector3.zero, 0.9f, 0.36f, 0.14f, Part.ClothBlue)));
            foreach (float side in new[] { -1f, 1f })
            {
                Within(Vector3.zero, Quaternion.Euler(0f, side * 90f, 0f), () => Slope(_colWood, deep, half * -1f, 0f, 0f, tall, 0.12f));
            }

            Solid(_colWood, new Vector3(-half * 0.7f, 0f, -deep - 0.05f), new Vector3(half * 0.7f, tall * 0.6f, -deep + 0.05f));
            AtTown();
        }

        // ------------------------------------------------------------------ the training ground

        private void BuildTraining()
        {
            L.Plot ring = L.Training;
            float half = ring.Width * 0.5f;
            Vector3 P(float x, float z) => ring.ToWorld(x, 0f, z);
            BuildFenceRun(P(-half, -half), P(half, -half), 1.1f);
            BuildFenceRun(P(half, -half), P(half, -1.4f), 1.1f);
            BuildFenceRun(P(half, 1.4f), P(half, half), 1.1f);
            BuildFenceRun(P(half, half), P(-half, half), 1.1f);
            BuildFenceRun(P(-half, half), P(-half, -half), 1.1f);
            for (int i = 0; i < 3; i++)
            {
                Target(new Vector3(-37f + i * 2.3f, 0f, -11.6f - i * 3.4f), 62f, i);
            }

            Pell(P(-3.6f, 3.6f));
            Pell(P(-3.6f, -3.6f));
            Within(Vector3.zero, Quaternion.identity, () =>
            {
                At(P(half + 1.4f, -3.6f), Quaternion.Euler(0f, 90f, 0f));
                ArmsRack(Vector3.zero, 0f, 2f, false);
                AtTown();
                At(P(half + 1.4f, 3.8f), Quaternion.Euler(0f, 90f, 0f));
                ArmsRack(Vector3.zero, 0f, 1.8f, true);
            });
            AtTown();
        }

        /// <summary>A round straw butt on a stand, painted in rings, facing <paramref name="yaw"/>.</summary>
        private void Target(Vector3 at, float yaw, int kind)
        {
            Stand(at, yaw, 1.4f, 0.8f);
            At(at, Quaternion.Euler(0f, yaw, 0f));
            foreach (float x in new[] { -0.5f, 0.5f })
            {
                Beam(new Vector3(x, -0.1f, 0.16f), new Vector3(x * 0.5f, 1.95f, -0.12f), 0.08f, 0.08f, Vector3.forward, Tone(1f));
            }

            Beam(new Vector3(0f, -0.1f, -0.8f), new Vector3(0f, 1.9f, -0.14f), 0.08f, 0.08f, Vector3.right, Tone(1f));
            Within(new Vector3(0f, 1.15f, 0.12f), Quaternion.Euler(-8f, 0f, 0f), () =>
            {
                Fine(Part.RoofThatch).Log(new Vector3(0f, 0f, -0.09f), new Vector3(0f, 0f, 0.09f), 0.62f, 0.62f, 26, Tone(1.4f), 0f, 0f, Tone(1.5f));
                float z = 0.094f;
                foreach ((float r, Part paint) in new[] { (0.56f, Part.ClothCream), (0.42f, Part.ClothRed), (0.27f, Part.ClothCream), (0.13f, Part.ClothRed) })
                {
                    z += 0.003f;
                    Vector3 middle = new Vector3(0f, 0f, z);
                    float ring = r;
                    Sheet(Fine(paint), 26, 1, (u, v) => middle + new Vector3(Mathf.Cos(u * Mathf.PI * 2f), Mathf.Sin(u * Mathf.PI * 2f), 0f) * (ring * v), Dye(Color.white * 1.15f, 0.5f), Vector3.forward);
                }

                for (int i = 0; i < 2 + kind; i++)
                {
                    Vector3 hit = new Vector3(Next(-0.35f, 0.35f), Next(-0.35f, 0.35f), 0.1f), way = new Vector3(Next(-0.1f, 0.1f), Next(0.02f, 0.18f), 1f).normalized;
                    if (kit.arrow != null)
                    {
                        Vector3 tipAt = _place.MultiplyPoint3x4(hit - way * 0.08f);
                        Quaternion rot = _place.rotation * Quaternion.LookRotation(-way, Vector3.up);
                        PropDisplay.Place(kit.arrow, WeaponProps, tipAt, rot, 1f, cullHeight: 0.006f);
                    }
                    else
                    {
                        Fine(Part.Timber).Log(hit, hit + way * 0.62f, 0.006f, 0.006f, 5, Tone(1.8f));
                        foreach (float a in new[] { 0f, 60f, 120f })
                        {
                            Fine(Part.ClothCream).Beam(hit + way * 0.48f, hit + way * 0.61f, 0.055f, 0.003f, Quaternion.Euler(0f, 0f, a) * Vector3.up, Dye(Color.white * 1.2f));
                        }
                    }
                }
            });
            Solid(_colWood, new Vector3(-0.6f, 0f, -0.2f), new Vector3(0.6f, 1.8f, 0.25f));
            AtTown();
        }

        /// <summary>A post dressed as a man, hacked at every day.</summary>
        private void Pell(Vector3 at)
        {
            Stand(at, 0f, 0.6f, 0.6f);
            At(at, Quaternion.Euler(0f, Next(60f, 120f), 0f));
            Fine(Part.Bark).Log(Vector3.down * 0.3f, Vector3.up * 1.75f, 0.09f, 0.08f, 9, Tone(1.1f), Next(0f, 9f), 0f, Tone(1.8f));
            Fine(Part.Bark).Log(new Vector3(-0.55f, 1.36f, 0f), new Vector3(0.55f, 1.36f, 0f), 0.045f, 0.04f, 7, Tone(1.1f), Next(0f, 9f), 0f, Tone(1.8f));
            Fine(Part.RoofThatch).Stone(new Vector3(0f, 1.1f, 0f), new Vector3(0.24f, 0.36f, 0.19f), Next(0f, 90f), Tone(1.4f), 8, 0.25f);
            Fine(Part.ClothCream).Stone(new Vector3(0f, 1.72f, 0f), new Vector3(0.13f, 0.16f, 0.13f), Next(0f, 90f), Dye(new Color(0.75f, 0.62f, 0.44f)), 7, 0.15f);
            foreach (float y in new[] { 0.95f, 1.22f })
            {
                Fine(Part.Goods).Lathe(new Vector3(0f, y, 0f), new[] { new Vector2(0.22f, -0.014f), new Vector2(0.245f, 0f), new Vector2(0.22f, 0.014f) }, 12, Dye(new Color(0.5f, 0.4f, 0.25f)));
            }

            Solid(_colWood, new Vector3(-0.2f, 0f, -0.2f), new Vector3(0.2f, 1.85f, 0.2f));
            AtTown();
        }
    }
}
