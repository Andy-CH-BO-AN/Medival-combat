using System;
using System.Collections.Generic;
using MedievalCombat.AI;
using UnityEngine;
using L = MedievalCombat.Arena.MedievalTownLayout;

namespace MedievalCombat.Arena
{
    /// <summary>
    /// The houses of the town whose doors stand open: the tavern, a merchant's stone house, a farmhouse with its
    /// byre, a barn and the watermill. Each has its door to -Z of its own space.
    /// </summary>
    public sealed partial class MedievalTown
    {
        // So many numbers did the solid buildings that stood here take from the town's random.
        private const int DrawnForTheTavern = 1393, DrawnForTheFarmhouse = 1294, DrawnForTheMerchant = 1403, DrawnForTheBarn = 806, DrawnForTheMill = 2152;
        private const int DrawnForTheTavernsWing = 694, DrawnForTheVeranda = 256, DrawnForTheFarmsWing = 1345;

        private readonly List<(int look, Vector3 at, float yaw, Chore chore)> _indoors = new List<(int, Vector3, float, Chore)>();

        /// <summary>Somebody belongs here, in the room being built: which of the <see cref="villagerPrefabs"/>, where, which way he looks and at what.</summary>
        private void Somebody(int look, Vector3 at, float yaw, Chore chore) =>
            _indoors.Add((look, _place.MultiplyPoint3x4(at), _place.rotation.eulerAngles.y + yaw, chore));

        // ------------------------------------------------------------------ the tavern

        private void BuildTavern(HouseSpec h) => OnItsOwn(2, DrawnForTheTavern, () =>
        {
            const float y = RoomFloor;
            float half = h.Width * 0.5f - 0.27f, deep = h.Depth * 0.5f - 0.27f;
            // The door is in the bay beside the wing, which covers the rest of the front.
            OpenHouse("Tavern", h, -2.3f, _ => true, new Vector2(half - 0.4f, 0.55f), () =>
            {
                Planks(-half, half, -deep, deep, y, 0.95f);
                TieBeams(deep, h.WallH, h.RoofH, -4.2f, -1.1f, 2f);
            }, () =>
            {
                Hearth(new Vector3(half, y, 0.55f), -90f, 1.9f, h.WallH + 0.55f - y, 9.5f, 4.4f, true);
                Firewood(new Vector3(half - 0.5f, y, 2.1f), 0.85f, 0.6f);
                Table(new Vector3(1.15f, y, 1.6f), 0f, 2.5f, 0.85f);
                Table(new Vector3(1.6f, y, -1.5f), 0f, 2.1f, 0.85f);
                Settle(new Vector3(4.1f, y, -1.75f), -12f);
                Bar(new Vector3(-3f, y, 1.15f), 2.6f);

                // Ale on a rack behind the counter, and what is drunk from.
                for (int i = 0; i < 2; i++)
                {
                    LyingCask(new Vector3(-half + 0.55f, y, 0.2f + i * 0.86f), 90f);
                }

                Shelves(new Vector3(-half + 0.02f, y, deep - 0.55f), 90f, 1f, false);
                Cask(new Vector3(-half + 0.5f, y, -deep + 0.5f), 1f);
                Solid(_colWood, new Vector3(-half + 0.15f, y, -deep + 0.15f), new Vector3(-half + 0.85f, y + 0.92f, -deep + 0.85f));
                HangingFood(new Vector3(-4.2f, h.WallH - 0.22f, -0.9f), 4);
                HangingFood(new Vector3(2f, h.WallH - 0.22f, 1.5f), 5);
                Lantern(new Vector3(-1.1f, h.WallH - 0.22f, 0.7f), 0.75f);
                Lantern(new Vector3(2f, h.WallH - 0.22f, -1.3f), 0.75f);
                Lantern(new Vector3(-4.2f, h.WallH - 0.22f, 1.3f), 0.75f);
                OnWall(new Vector3(0f, 0f, deep + 0.02f), 180f, () =>
                {
                    Shield(new Vector3(-0.75f, 2.3f, 0f), 0.36f, 1);
                    Antlers(new Vector3(0.75f, 2.35f, 0.02f));
                });
                Straw(-half + 1.6f, half - 0.3f, -deep + 0.2f, deep - 0.9f, y, 90);
                Somebody(6, new Vector3(-3.75f, y, 1.05f), 90f, Chore.Sell);
                Somebody(5, new Vector3(-2.15f, y, 1.5f), -100f, Chore.Talk);
                Somebody(7, new Vector3(3.5f, y, 0.5f), 90f, Chore.Warm);
            }, 172f);
            At(new Vector3(h.X, 0f, h.Z), Quaternion.Euler(0f, h.Yaw, 0f));
            Firewood(new Vector3(0.6f, 0f, h.Depth * 0.5f + 0.42f), 1.9f, 1f);
            AtTown();
        });

        /// <summary>A table in the open beside the tavern, under canvas on four poles, behind low walls.</summary>
        private void BuildTavernYard(HouseSpec h) => OnItsOwn(7, DrawnForTheVeranda, () =>
        {
            At(new Vector3(h.X, 0f, h.Z), Quaternion.Euler(0f, h.Yaw, 0f));
            Within(new Vector3(-6.55f, 0f, -3.95f), Quaternion.Euler(0f, 180f, 0f), () =>
            {
                foreach (float x in new[] { -1.15f, 1.15f })
                {
                    Post(new Vector3(x, 0f, 0.95f), 2.4f, 0.13f);
                    Post(new Vector3(x, 0f, -0.95f), 2.85f, 0.13f);
                    Beam(new Vector3(x, 2.88f, -1.05f), new Vector3(x, 2.4f, 1.05f), 0.1f, 0.1f, Vector3.right, Tone(1f));
                    foreach (float z in new[] { -0.95f, 0.95f })
                    {
                        Solid(_colWood, new Vector3(x - 0.07f, 0f, z - 0.07f), new Vector3(x + 0.07f, 2.4f, z + 0.07f));
                    }
                }

                Beam(new Vector3(-1.35f, 2.42f, 0.95f), new Vector3(1.35f, 2.42f, 0.95f), 0.12f, 0.12f, Vector3.forward, Tone(1f));
                Beam(new Vector3(-1.35f, 2.87f, -0.95f), new Vector3(1.35f, 2.87f, -0.95f), 0.12f, 0.12f, Vector3.forward, Tone(1f));
                Canopy(Part.ClothCream, 1.42f, -1.1f, 3f, 1.2f, 2.5f, new Color(0.95f, 0.9f, 0.8f));
            });
            Table(new Vector3(-6.55f, 0f, -3.95f), 0f, 1.7f, 0.8f);
            Bench(new Vector3(-0.75f, 0f, -h.Depth * 0.5f - 0.4f), 0f, 1.3f);
            Vector3 On(float x) => _place.MultiplyPoint3x4(new Vector3(x, 0f, -5.4f));
            (Vector3 a, Vector3 b, Vector3 c, Vector3 d) = (On(-7.9f), On(-5.2f), On(-3.2f), On(-0.7f));
            AtTown();
            RubbleWall(a, b, 0.85f, 0.42f);
            RubbleWall(c, d, 0.85f, 0.42f);
        });

        /// <summary>A bench with a high back that keeps the draught off, for two by the fire.</summary>
        private void Settle(Vector3 at, float yaw) => Piece(at, yaw, () =>
        {
            const float half = 0.62f, back = 1.3f;
            Beam(new Vector3(-half, 0.45f, 0f), new Vector3(half, 0.45f, 0f), 0.42f, 0.05f, Vector3.up, Tone(1.3f));
            for (int i = 0; i < 6; i++)
            {
                float x = -half + (i + 0.5f) * half / 3f;
                Beam(new Vector3(x, 0.05f, -0.21f), new Vector3(x, back, -0.25f), half / 3f - 0.008f, 0.035f, Vector3.forward, Tone(1.1f, 0.12f));
            }

            foreach (float x in new[] { -half, half })
            {
                Fine(Part.WoodPlanks).Box(new Vector3(x - 0.025f, 0f, -0.25f), new Vector3(x + 0.025f, 0.72f, 0.21f), Tone(1.1f), x);
                Fine(Part.WoodPlanks).Box(new Vector3(x - 0.025f, 0.72f, -0.25f), new Vector3(x + 0.025f, back + 0.02f, -0.02f), Tone(1.1f), x);
            }

            Solid(_colWood, new Vector3(-half, 0f, -0.25f), new Vector3(half, 0.48f, 0.21f));
            Solid(_colWood, new Vector3(-half, 0.48f, -0.27f), new Vector3(half, back, -0.2f));
        });

        /// <summary>The counter the ale is served over, along Z, with mugs and a jug on it.</summary>
        private void Bar(Vector3 at, float length) => Piece(at, 90f, () =>
        {
            float half = length * 0.5f;
            BoardWall(new Vector3(-half + 0.03f, 0f, 0.2f), new Vector3(half - 0.03f, 0f, 0.2f), 0.03f, 1.02f, 1.05f, 0f);
            foreach (float x in new[] { -half + 0.03f, half - 0.03f })
            {
                Fine(Part.WoodPlanks).Box(new Vector3(x - 0.025f, 0f, -0.22f), new Vector3(x + 0.025f, 1.02f, 0.2f), Tone(1f), x);
            }

            Beam(new Vector3(-half - 0.07f, 1.05f, 0f), new Vector3(half + 0.07f, 1.05f, 0f), 0.58f, 0.07f, Vector3.up, Tone(1.4f));
            Beam(new Vector3(-half, 0.42f, -0.02f), new Vector3(half, 0.42f, -0.02f), 0.4f, 0.03f, Vector3.up, Tone(0.9f));
            foreach (float x in new[] { -1.15f, -0.93f, -0.98f, 0.35f, 0.55f })
            {
                Mug(new Vector3(x, 1.085f, Next(-0.12f, 0.14f)));
            }

            Fine(Part.Goods).Lathe(new Vector3(-0.35f, 1.085f, 0.02f), new[] { new Vector2(0.001f, 0f), new Vector2(0.075f, 0f), new Vector2(0.11f, 0.1f), new Vector2(0.09f, 0.2f), new Vector2(0.055f, 0.26f), new Vector2(0.065f, 0.3f), new Vector2(0.05f, 0.3f), new Vector2(0.04f, 0.25f) }, 14, Dye(new Color(0.7f, 0.46f, 0.28f)));
            Loaf(new Vector3(1.05f, 1.085f, 0.03f), 30f, 0.15f);
            Candle(new Vector3(0.05f, 1.085f, 0.12f), 0.17f);
            Solid(_colWood, new Vector3(-half - 0.07f, 0f, -0.29f), new Vector3(half + 0.07f, 1.09f, 0.29f));
        });

        /// <summary>A barrel on its side on a cradle, with a tap in the end towards +Z.</summary>
        private void LyingCask(Vector3 at, float yaw) => Piece(at, yaw, () =>
        {
            foreach (float z in new[] { -0.28f, 0.28f })
            {
                Beam(new Vector3(-0.36f, 0.2f, z), new Vector3(0.36f, 0.2f, z), 0.12f, 0.1f, Vector3.up, Tone(1f));
                foreach (float x in new[] { -0.32f, 0.32f })
                {
                    Beam(new Vector3(x, 0f, z), new Vector3(x, 0.3f, z), 0.1f, 0.1f, Vector3.forward, Tone(1f));
                }
            }

            Within(new Vector3(0f, 0.6f, -0.46f), Quaternion.Euler(90f, 0f, 0f), () => Cask(Vector3.zero, 1f));
            Fine(Part.Timber).Log(new Vector3(0f, 0.42f, 0.4f), new Vector3(0f, 0.42f, 0.58f), 0.022f, 0.02f, 8, Tone(1.5f));
            Fine(Part.Timber).Log(new Vector3(0f, 0.4f, 0.53f), new Vector3(0f, 0.5f, 0.53f), 0.012f, 0.018f, 7, Tone(1.5f));
            Solid(_colWood, new Vector3(-0.36f, 0f, -0.46f), new Vector3(0.36f, 0.95f, 0.46f));
        });

        /// <summary>Hams, onions and herbs hung from a beam along Z to dry in the smoke.</summary>
        private void HangingFood(Vector3 from, int count)
        {
            for (int i = 0; i < count; i++)
            {
                Vector3 at = from + new Vector3(0f, -Next(0.16f, 0.3f), (i - (count - 1) * 0.5f) * 0.3f);
                Fine(Part.Goods).Log(new Vector3(at.x, from.y, at.z), at, 0.004f, 0.004f, 4, Dye(new Color(1f, 0.85f, 0.6f)));
                switch (i % 3)
                {
                    case 0: // a ham
                        Fine(Part.Goods).Stone(at + Vector3.down * 0.17f, new Vector3(0.075f, 0.17f, 0.1f), Next(0f, 9f), Dye(new Color(0.75f, 0.32f, 0.2f)), 7, 0.18f);
                        break;
                    case 1: // onions, plaited
                        for (int k = 0; k < 7; k++)
                        {
                            float a = k * 2.2f;
                            Fine(Part.Goods).Stone(at + new Vector3(Mathf.Cos(a) * 0.045f, -0.05f * k, Mathf.Sin(a) * 0.045f), Vector3.one * 0.042f, k, Dye(new Color(1.15f, 0.62f, 0.3f) * Next(0.85f, 1.1f)), 5, 0.06f);
                        }

                        break;
                    default: // a bundle of herbs
                        for (int k = 0; k < 9; k++)
                        {
                            float a = k * 0.7f;
                            Fine(Part.Goods).Log(at, at + new Vector3(Mathf.Cos(a) * 0.07f, -Next(0.22f, 0.32f), Mathf.Sin(a) * 0.07f), 0.006f, 0.016f, 5, Dye(new Color(0.5f, 0.62f, 0.3f) * Next(0.8f, 1.1f)));
                        }

                        break;
                }
            }
        }

        private void Antlers(Vector3 at)
        {
            Fine(Part.WoodPlanks).Box(at + new Vector3(-0.09f, -0.16f, 0f), at + new Vector3(0.09f, 0.1f, 0.03f), Tone(0.9f));
            Color32 bone = Dye(new Color(1.35f, 1.15f, 0.85f));
            foreach (float s in new[] { -1f, 1f })
            {
                Vector3 last = at + new Vector3(s * 0.03f, 0.02f, 0.04f);
                foreach ((Vector2 p, Vector2 tine) in new[] { (new Vector2(0.14f, 0.12f), new Vector2(0.1f, 0.28f)), (new Vector2(0.28f, 0.26f), new Vector2(0.2f, 0.46f)), (new Vector2(0.33f, 0.44f), new Vector2(0.45f, 0.5f)), (new Vector2(0.3f, 0.62f), new Vector2(0.38f, 0.66f)) })
                {
                    Vector3 to = at + new Vector3(s * p.x, p.y, 0.1f + p.x * 0.25f);
                    Fine(Part.Goods).Log(last, to, 0.02f, 0.016f, 6, bone);
                    Fine(Part.Goods).Log(to, at + new Vector3(s * tine.x, tine.y, 0.16f + p.x * 0.3f), 0.013f, 0.003f, 5, bone);
                    last = to;
                }
            }
        }

        /// <summary>Rushes and straw trodden into a floor.</summary>
        private void Straw(float x0, float x1, float z0, float z1, float y, int stalks)
        {
            for (int i = 0; i < stalks; i++)
            {
                var p = new Vector3(Next(x0, x1), y + 0.007f, Next(z0, z1));
                Vector3 way = Quaternion.Euler(0f, Next(0f, 180f), 0f) * Vector3.right * Next(0.07f, 0.19f);
                Fine(Part.Goods).Beam(p - way, p + way + Vector3.up * Next(0f, 0.008f), 0.005f, 0.003f, Vector3.up, Dye(new Color(1.05f, 0.82f, 0.42f) * Next(0.7f, 1.05f)));
            }
        }

        /// <summary>What a household leaves outside: firewood behind the house, a bench and a barrel beside the door.</summary>
        private void HouseLeavings(HouseSpec h, float wood, bool bench, bool cask)
        {
            float half = h.Width * 0.5f, deep = h.Depth * 0.5f;
            Firewood(new Vector3(wood * half, 0f, deep + 0.42f), 1.9f, 1f);
            if (bench)
            {
                Bench(new Vector3(half * 0.62f, 0f, -deep - 0.36f), 0f, 1.4f);
            }

            if (cask)
            {
                var at = new Vector3(-half * 0.72f, 0f, -deep - 0.5f);
                Cask(at, 0.95f);
                Solid(_colWood, at + new Vector3(-0.3f, 0f, -0.3f), at + new Vector3(0.3f, 0.87f, 0.3f));
            }
        }

        // ------------------------------------------------------------------ the merchant's house

        private void BuildMerchantsHouse(HouseSpec h) => OnItsOwn(3, DrawnForTheMerchant, () =>
        {
            const float y = RoomFloor, upper = 2.9f, stairs = 0.66f, foot = -0.95f, run = 3.4f;
            float half = h.Width * 0.5f - 0.55f, deep = h.Depth * 0.5f - 0.55f, edge = half - stairs * 2f;
            OpenHouse("MerchantsHouse", h, -1.25f, null, new Vector2(-half + 0.35f, 1.15f), () =>
            {
                Flags(-half, half, -deep, deep, y, 0.95f, 0.6f);
                // The upper floor on its joists, open over the stairs.
                Planks(-half, edge, -deep, deep, upper, 0.95f);
                Planks(edge, half, -deep, foot, upper, 0.95f);
                Planks(edge, half, foot + run - 0.05f, deep, upper, 0.95f);
                for (float z = -deep + 0.3f; z < deep; z += 0.62f)
                {
                    bool open = z > foot && z < foot + run;
                    Beam(new Vector3(-half - 0.05f, upper - 0.15f, z), new Vector3(open ? edge : half + 0.05f, upper - 0.15f, z), 0.14f, 0.18f, Vector3.up, Tone(0.95f));
                }

                Beam(new Vector3(edge + 0.02f, upper - 0.14f, foot - 0.1f), new Vector3(edge + 0.02f, upper - 0.14f, foot + run + 0.1f), 0.12f, 0.24f, Vector3.up, Tone(1f));
                Within(new Vector3(half - stairs, y, foot), Quaternion.identity, () => Stairs(stairs, run, upper - y, false, false));
                Railing(new Vector3(edge + 0.02f, upper, foot), new Vector3(edge + 0.02f, upper, foot + run - 0.35f), 0.95f);
                Railing(new Vector3(edge + 0.02f, upper, foot), new Vector3(half, upper, foot), 0.95f);
                TieBeams(deep, h.WallH + 0.35f, h.RoofH - 0.35f, 0.1f);
            }, () =>
            {
                // Below, the shop: a counter with scales, cloth and spices on the shelves, goods in from the road.
                Counter(new Vector3(-1.05f, y, 0.55f));
                ClothShelves(new Vector3(-half + 0.02f, y, 1.2f), 90f, 2f);
                Shelves(new Vector3(-half + 0.02f, y, -1.1f), 90f, 1.1f, false);
                Shelves(new Vector3(-0.6f, y, deep - 0.02f), 180f, 1.5f, true);
                Chest(new Vector3(-half + 0.32f, y, -2.45f), 90f, 1.05f);
                Crate(new Vector3(half - 0.4f, y, -3.15f), 8f, 0.62f, 0.55f);
                Crate(new Vector3(half - 0.38f, y + 0.56f, -3.18f), -12f, 0.48f, 0.36f);
                Solid(_colWood, new Vector3(half - 0.74f, y, -3.5f), new Vector3(half - 0.06f, y + 0.92f, -2.8f));
                Sack(new Vector3(0.35f, y, -3.2f), 0.62f, true);
                Sack(new Vector3(0.95f, y, -3.25f), 0.6f, false);
                Sack(new Vector3(0.75f, y, -2.7f), 0.5f, true);
                Solid(_colWood, new Vector3(0.1f, y, -3.5f), new Vector3(1.2f, y + 0.5f, -2.5f));
                Lantern(new Vector3(-0.3f, upper - 0.22f, -1.4f), 0.35f);
                Lantern(new Vector3(-0.9f, upper - 0.22f, 2.2f), 0.35f);

                Somebody(3, new Vector3(-1.05f, y, 1.25f), 180f, Chore.Sell);
                Somebody(2, new Vector3(-0.7f, y, -0.2f), 0f, Chore.Browse);

                // Above, where the family lives: the great bed, the fire, and the desk with the accounts.
                Hearth(new Vector3(-half, upper, 1.15f), 90f, 1.5f, h.WallH + 0.5f - upper, 7.5f, 3.4f);
                LordsBed(new Vector3(-half + 1.02f, upper, -deep + 1.2f), 0f, Part.ClothBlue);
                Chest(new Vector3(-half + 2.55f, upper, -deep + 0.32f), 0f, 0.95f);
                Table(new Vector3(0.7f, upper, 0.95f), 90f, 1.6f, 0.75f, false);
                Chair(new Vector3(-0.05f, upper, 0.95f), 90f);
                Chair(new Vector3(0.7f, upper, -0.15f), 0f);
                Shelves(new Vector3(-0.9f, upper, deep - 0.02f), 180f, 1.3f, true);
                Rug(new Vector3(0.35f, upper, -1.3f), 0f, 1.7f, 1.2f, Part.ClothRed, Part.ClothBlue);
                Lantern(new Vector3(0.1f, h.WallH + 0.12f, -1.5f), 0.4f);
                OnWall(new Vector3(half - 0.02f, 0f, -2.3f), -90f, () => Banner(new Vector3(0f, 4.95f, 0f), 1.1f, 1.35f, Part.ClothRed));
            });
            At(new Vector3(h.X, 0f, h.Z), Quaternion.Euler(0f, h.Yaw, 0f));
            HouseLeavings(h, -0.3f, false, false);
            AtTown();
        });

        /// <summary>The merchant's counter along X: scales, a pile of coins, an open book and a bolt of blue cloth. He stands at +Z.</summary>
        private void Counter(Vector3 at) => Piece(at, 0f, () =>
        {
            const float half = 0.95f;
            BoardWall(new Vector3(-half, 0f, -0.27f), new Vector3(half, 0f, -0.27f), 0.03f, 0.9f, 1.1f, 0f);
            foreach (float x in new[] { -half + 0.03f, half - 0.03f })
            {
                Fine(Part.WoodPlanks).Box(new Vector3(x - 0.025f, 0f, -0.27f), new Vector3(x + 0.025f, 0.9f, 0.25f), Tone(1.05f), x);
            }

            Beam(new Vector3(-half - 0.06f, 0.93f, 0f), new Vector3(half + 0.06f, 0.93f, 0f), 0.68f, 0.06f, Vector3.up, Tone(1.4f));
            const float top = 0.96f;
            Color32 brass = Dye(new Color(1.7f, 1.15f, 0.42f));
            Fine(Part.Goods).Lathe(new Vector3(-0.5f, top, 0f), new[] { new Vector2(0.001f, 0f), new Vector2(0.09f, 0f), new Vector2(0.07f, 0.025f), new Vector2(0.012f, 0.04f), new Vector2(0.01f, 0.42f), new Vector2(0.001f, 0.44f) }, 10, brass);
            Fine(Part.Goods).Beam(new Vector3(-0.72f, top + 0.42f, 0f), new Vector3(-0.28f, top + 0.38f, 0f), 0.014f, 0.012f, Vector3.forward, brass);
            foreach ((float x, float up) in new[] { (-0.72f, 0.42f), (-0.28f, 0.38f) })
            {
                foreach (float a in new[] { 0f, 2.1f, 4.2f })
                {
                    Fine(Part.Iron).Log(new Vector3(x, top + up, 0f), new Vector3(x + Mathf.Cos(a) * 0.07f, top + up - 0.24f, Mathf.Sin(a) * 0.07f), 0.0025f, 0.0025f, 4, Dye(Color.white));
                }

                Fine(Part.Goods).Lathe(new Vector3(x, top + up - 0.27f, 0f), new[] { new Vector2(0.001f, 0f), new Vector2(0.06f, 0.012f), new Vector2(0.08f, 0.035f), new Vector2(0.055f, 0.02f), new Vector2(0.001f, 0.01f) }, 14, brass);
            }

            for (int i = 0; i < 14; i++)
            {
                var p = new Vector3(-0.05f + Next(-0.07f, 0.07f), top + 0.003f + (i < 9 ? 0f : 0.006f), -0.12f + Next(-0.06f, 0.06f));
                Fine(Part.Goods).Lathe(p, new[] { new Vector2(0.001f, 0.004f), new Vector2(0.017f, 0.004f), new Vector2(0.017f, 0f) }, 9, brass);
            }

            Within(new Vector3(0.2f, top, 0.12f), Quaternion.Euler(0f, 180f, 0f), () => OpenBook(Vector3.zero, 0.34f));
            Fine(Part.ClothBlue).Log(new Vector3(0.55f, top + 0.075f, -0.3f), new Vector3(0.55f, top + 0.075f, 0.28f), 0.075f, 0.075f, 14, Dye(Color.white * 1.8f));
            Sheet(Fine(Part.ClothBlue), 6, 12, (u, v) => new Vector3(0.55f + v * 0.36f, top + 0.012f + 0.02f * (1f - v) + 0.008f * Mathf.Sin(u * 9f + v * 7f), Mathf.Lerp(-0.29f, 0.27f, u)), Dye(Color.white * 1.8f), Vector3.up);
            Solid(_colWood, new Vector3(-half - 0.06f, 0f, -0.34f), new Vector3(half + 0.06f, 0.97f, 0.34f));
        });

        /// <summary>Shelves of cloth, folded and rolled, in all the colours the town can pay for; their back is at -Z.</summary>
        private void ClothShelves(Vector3 at, float yaw, float wide) => Piece(at, yaw, () =>
        {
            float half = wide * 0.5f;
            const float deep = 0.42f, tall = 1.95f;
            Color[] dyes = { new Color(1.05f, 0.4f, 0.3f), new Color(0.48f, 0.62f, 0.85f), new Color(1.3f, 0.95f, 0.42f), new Color(0.62f, 0.75f, 0.42f), new Color(1.5f, 1.4f, 1.2f), new Color(0.7f, 0.42f, 0.55f) };
            foreach (float x in new[] { -half, 0f, half })
            {
                Fine(Part.WoodPlanks).Box(new Vector3(x - 0.025f, 0f, 0f), new Vector3(x + 0.025f, tall, deep), Tone(1f), x);
            }

            Fine(Part.WoodPlanks).Box(new Vector3(-half, 0.05f, 0f), new Vector3(half, tall, 0.02f), Tone(0.55f), 2f);
            foreach (float y in new[] { 0.12f, 0.6f, 1.05f, 1.5f, 1.93f })
            {
                Beam(new Vector3(-half, y, deep * 0.5f), new Vector3(half, y, deep * 0.5f), deep, 0.035f, Vector3.up, Tone(1.15f));
                for (float x = -half + 0.2f; x < half - 0.1f && y < 1.9f; x += 0.4f)
                {
                    Color dye = dyes[_detail.Next(dyes.Length)] * Next(0.85f, 1.1f);
                    if (Mathf.Abs(x) < 0.14f)
                    {
                        continue;
                    }

                    if (_detail.Next(3) == 0)
                    {
                        for (int k = 0; k < 3; k++)
                        {
                            var p = new Vector3(x + (k == 2 ? 0f : k == 0 ? -0.075f : 0.075f), y + 0.09f + (k == 2 ? 0.125f : 0f), 0.05f);
                            Fine(Part.ClothCream).Log(p, p + Vector3.forward * 0.36f, 0.072f, 0.072f, 12, Dye(dyes[_detail.Next(dyes.Length)] * Next(0.85f, 1.1f)));
                        }
                    }
                    else
                    {
                        for (int k = 0, folds = 2 + _detail.Next(3); k < folds; k++)
                        {
                            Fine(Part.ClothCream).Box(new Vector3(x - 0.155f + Next(0f, 0.015f), y + 0.02f + k * 0.07f, 0.05f), new Vector3(x + 0.155f - Next(0f, 0.015f), y + 0.02f + k * 0.07f + 0.062f, 0.38f), Dye((k % 2 == 0 ? dye : dyes[_detail.Next(dyes.Length)]) * Next(0.9f, 1.05f)));
                        }
                    }
                }
            }

            Solid(_colWood, new Vector3(-half, 0f, 0f), new Vector3(half, tall, deep));
        });

        // ------------------------------------------------------------------ the farmhouse

        private void BuildFarmhouse(HouseSpec h) => OnItsOwn(4, DrawnForTheFarmhouse, () =>
        {
            const float y = RoomFloor, byre = -2.35f, gap0 = -1.95f, gap1 = -0.65f, fire = 0.95f;
            float half = h.Width * 0.5f - 0.27f, deep = h.Depth * 0.5f - 0.27f;
            // The wing stands before the byre and the middle of the front.
            OpenHouse("Farmhouse", h, 2.24f, _ => true, new Vector2(byre + 0.4f, fire), () =>
            {
                // Beaten earth, cobbles in the byre.
                Floor(Part.Dirt, byre, half, -deep, deep, y, 0.95f);
                Flags(-half, byre, -deep, deep, y, 0.8f, 0.42f);
                // The boards between the people and the beasts, with a way through.
                foreach ((float from, float to) in new[] { (-deep, gap0), (gap1, deep) })
                {
                    BoardWall(new Vector3(byre, 0f, from), new Vector3(byre, 0f, to), y, 2.35f, 0.95f, 0.02f);
                    Solid(_colWood, new Vector3(byre - 0.04f, y, from), new Vector3(byre + 0.04f, 2.35f, to));
                }

                foreach (float z in new[] { -deep + 0.08f, gap0, gap1, deep - 0.08f })
                {
                    Beam(new Vector3(byre, y, z), new Vector3(byre, h.WallH - 0.1f, z), 0.15f, 0.15f, Vector3.right, Tone(1f));
                }

                Beam(new Vector3(byre, 2.38f, -deep), new Vector3(byre, 2.38f, deep), 0.14f, 0.14f, Vector3.up, Tone(1f));
                TieBeams(deep, h.WallH, h.RoofH, byre, 0.75f, 3.5f);
            }, () =>
            {
                Hearth(new Vector3(byre + 0.05f, y, fire), 90f, 1.7f, h.WallH + 0.9f - y, 9f, 4.2f, true);
                Table(new Vector3(1.05f, y, 0.75f), 90f, 1.9f, 0.8f);
                Within(new Vector3(half - 1.05f, y, deep - 0.5f), Quaternion.Euler(0f, 180f, 0f), CountryBed);
                Cradle(new Vector3(half - 2.6f, y, deep - 0.55f), -12f);
                Loom(new Vector3(half - 1.1f, y, -deep + 0.2f));
                Shelves(new Vector3(-0.75f, y, deep - 0.02f), 180f, 1.1f, false);
                Chest(new Vector3(half - 0.32f, y, -0.1f), -90f, 0.95f);
                Pail(new Vector3(byre + 0.35f, y, 2.25f));
                HangingFood(new Vector3(0.75f, h.WallH - 0.22f, 1.2f), 6);
                Lantern(new Vector3(3.5f, h.WallH - 0.22f, 0.1f), 0.7f);
                Lantern(new Vector3(0.75f, h.WallH - 0.22f, -1.2f), 0.7f);
                Straw(byre + 1.4f, half - 0.3f, -deep + 0.3f, deep - 0.3f, y, 60);

                // The byre: a manger along the end wall, a stall, hay, a pail and a yoke on the boards.
                Manger(new Vector3(-half + 0.32f, y, 1.1f), 90f, 2.6f);
                BoardWall(new Vector3(-half + 0.55f, 0f, 0.9f), new Vector3(-half + 1.7f, 0f, 0.9f), y, 1.15f, 0.95f, 0.02f);
                Beam(new Vector3(-half + 1.72f, y, 0.9f), new Vector3(-half + 1.72f, 1.3f, 0.9f), 0.13f, 0.13f, Vector3.forward, Tone(1f));
                Solid(_colWood, new Vector3(-half + 0.55f, y, 0.85f), new Vector3(-half + 1.8f, 1.17f, 0.95f));
                HayHeap(new Vector3(-half + 0.8f, y, -deep + 0.75f), 0.75f, 0.8f);
                Pail(new Vector3(byre - 0.4f, y, deep - 0.4f));
                Pail(new Vector3(byre - 0.75f, y, deep - 0.3f));
                OnWall(new Vector3(byre - 0.05f, 0f, 1.3f), -90f, () => Yoke(new Vector3(0f, 1.65f, 0f)));
                Lantern(new Vector3(byre - 1.3f, h.WallH + 0.2f, -0.3f), 0.95f, 6f, 1.8f);
                Straw(-half + 0.3f, byre - 0.15f, -deep + 0.2f, deep - 0.2f, y, 120);
                Somebody(0, new Vector3(-1.15f, y, fire), -90f, Chore.Stir);
            });
            At(new Vector3(h.X, 0f, h.Z), Quaternion.Euler(0f, h.Yaw, 0f));
            Firewood(new Vector3(0.35f * h.Width * 0.5f, 0f, h.Depth * 0.5f + 0.42f), 1.9f, 1f);
            Bench(new Vector3(4.25f, 0f, -h.Depth * 0.5f - 0.38f), 0f, 1.3f);
            AtTown();
        });

        /// <summary>A floor of one stuff: beaten earth or clay.</summary>
        private void Floor(Part part, float x0, float x1, float z0, float z1, float y, float level)
        {
            int nx = Mathf.CeilToInt((x1 - x0) / 0.5f), nz = Mathf.CeilToInt((z1 - z0) / 0.5f);
            Fine(part).Surface(nx, nz, (u, v) =>
            {
                float x = Mathf.Lerp(x0, x1, u), z = Mathf.Lerp(z0, z1, v);
                return new Vector3(x, y + 0.012f * (Noise(x, z, 0.9f) - 0.8f), z);
            }, (u, v) => Tone(level, 0.07f));
            Solid(_colDirt, new Vector3(x0, y - 0.4f, z0), new Vector3(x1, y, z1));
        }

        /// <summary>A box bed with a woollen cover, head at -X.</summary>
        private void CountryBed()
        {
            const float half = 1f, deep = 0.48f;
            foreach (float x in new[] { -half, half })
            {
                Fine(Part.WoodPlanks).Box(new Vector3(x - 0.03f, 0f, -deep), new Vector3(x + 0.03f, x < 0f ? 0.95f : 0.62f, deep), Tone(1.05f), x);
            }

            foreach (float z in new[] { -deep, deep })
            {
                Fine(Part.WoodPlanks).Box(new Vector3(-half, 0.16f, z - 0.025f), new Vector3(half, 0.48f, z + 0.025f), Tone(1.1f), z);
            }

            Mattress(new Vector3(0f, 0.4f, 0f), half - 0.04f, deep - 0.03f, 0.16f, Part.ClothOchre);
            Solid(_colWood, new Vector3(-half, 0f, -deep), new Vector3(half, 0.58f, deep));
        }

        private void Cradle(Vector3 at, float yaw) => Piece(at, yaw, () =>
        {
            foreach (float x in new[] { -0.36f, 0.36f })
            {
                Fine(Part.WoodPlanks).Beam(new Vector3(x, 0.08f, 0f), new Vector3(x, x < 0f ? 0.62f : 0.46f, 0f), 0.4f, 0.025f, Vector3.right, Tone(1.2f), 0f, 1.2f);
                for (int i = 0; i < 6; i++)
                {
                    // Its rockers.
                    float a = Mathf.Lerp(-0.5f, 0.5f, i / 6f), b = Mathf.Lerp(-0.5f, 0.5f, (i + 1f) / 6f);
                    Beam(new Vector3(x, 0.62f - Mathf.Cos(a) * 0.6f, Mathf.Sin(a) * 0.6f), new Vector3(x, 0.62f - Mathf.Cos(b) * 0.6f, Mathf.Sin(b) * 0.6f), 0.03f, 0.05f, Vector3.right, Tone(1f));
                }
            }

            foreach (float z in new[] { -1f, 1f })
            {
                Fine(Part.WoodPlanks).Beam(new Vector3(-0.36f, 0.27f, z * 0.215f), new Vector3(0.36f, 0.27f, z * 0.215f), 0.34f, 0.022f, new Vector3(0f, -0.15f, z), Tone(1.2f), z);
            }

            Mattress(new Vector3(0f, 0.2f, 0f), 0.33f, 0.17f, 0.1f, Part.ClothRed);
            Solid(_colWood, new Vector3(-0.4f, 0f, -0.27f), new Vector3(0.4f, 0.5f, 0.27f));
        });

        /// <summary>A loom that leans on the wall behind it at -Z, with a cloth begun on it, its threads held down by clay rings.</summary>
        private void Loom(Vector3 at) => Piece(at, 0f, () =>
        {
            const float half = 0.72f, tall = 1.95f, lean = 0.5f;
            Vector3 On(float x, float y, float off = 0f) => new Vector3(x, y, lean * (1f - y / tall) + off);
            foreach (float x in new[] { -half - 0.06f, half + 0.06f })
            {
                Beam(On(x, 0f), On(x, tall), 0.1f, 0.07f, Vector3.right, Tone(1.1f));
                Beam(On(x, 1.05f), On(x, 1.05f) + new Vector3(0f, 0.04f, 0.26f), 0.06f, 0.05f, Vector3.right, Tone(1.1f));
            }

            Fine(Part.Bark).Log(On(-half - 0.16f, tall - 0.05f, 0.05f), On(half + 0.16f, tall - 0.05f, 0.05f), 0.05f, 0.05f, 10, Tone(1.6f));
            Fine(Part.Bark).Log(On(-half - 0.1f, 1.02f, 0.2f), On(half + 0.1f, 1.02f, 0.2f), 0.024f, 0.024f, 8, Tone(1.6f));
            Beam(On(-half, 0.42f, 0.03f), On(half, 0.42f, 0.03f), 0.07f, 0.05f, Vector3.forward, Tone(1f));
            Sheet(Fine(Part.ClothRed), 8, 8, (u, v) => On(Mathf.Lerp(-half + 0.08f, half - 0.08f, u), Mathf.Lerp(tall - 0.08f, 1.32f, v), 0.075f), Dye(Color.white * 1.7f), Vector3.forward);
            foreach (float y in new[] { 1.5f, 1.72f })
            {
                Sheet(Fine(Part.ClothOchre), 8, 1, (u, v) => On(Mathf.Lerp(-half + 0.08f, half - 0.08f, u), y + v * 0.05f, 0.08f), Dye(Color.white * 1.9f), Vector3.forward);
            }

            Color32 thread = Dye(new Color(1.6f, 1.5f, 1.25f));
            for (int i = 0; i <= 26; i++)
            {
                float x = Mathf.Lerp(-half + 0.09f, half - 0.09f, i / 26f);
                Vector3 to = i % 2 == 0 ? On(x, 0.34f, 0.1f) : new Vector3(x, 0.34f, lean * 0.62f);
                Fine(Part.Goods).Beam(On(x, 1.33f, 0.07f), to, 0.005f, 0.005f, Vector3.forward, thread);
                if (i % 2 == 0)
                {
                    Fine(Part.Goods).Lathe(to + Vector3.down * 0.075f, new[] { new Vector2(0.018f, 0f), new Vector2(0.04f, 0.02f), new Vector2(0.04f, 0.05f), new Vector2(0.018f, 0.07f), new Vector2(0.018f, 0f) }, 9, Dye(new Color(0.72f, 0.46f, 0.32f)));
                }
            }

            Solid(_colWood, new Vector3(-half - 0.12f, 0f, -0.05f), new Vector3(half + 0.12f, tall, 0.52f));
        });

        /// <summary>A trough of hay on legs along X, its back to -Z.</summary>
        private void Manger(Vector3 at, float yaw, float wide) => Piece(at, yaw, () =>
        {
            float half = wide * 0.5f;
            foreach (float x in new[] { -half + 0.08f, 0f, half - 0.08f })
            {
                Beam(new Vector3(x, 0f, -0.16f), new Vector3(x, 0.78f, -0.2f), 0.09f, 0.08f, Vector3.right, Tone(1f));
                Beam(new Vector3(x, 0f, 0.16f), new Vector3(x, 0.78f, 0.24f), 0.09f, 0.08f, Vector3.right, Tone(1f));
            }

            foreach (float z in new[] { -1f, 1f })
            {
                Beam(new Vector3(-half, 0.6f, z * 0.2f), new Vector3(half, 0.6f, z * 0.2f), 0.36f, 0.03f, new Vector3(0f, -0.2f, z), Tone(1.1f));
            }

            Beam(new Vector3(-half, 0.42f, 0f), new Vector3(half, 0.42f, 0f), 0.36f, 0.03f, Vector3.up, Tone(0.9f));
            float wave = Next(0f, 50f);
            Sheet(Fine(Part.RoofThatch), 26, 6, (u, v) =>
            {
                float x = Mathf.Lerp(-half + 0.04f, half - 0.04f, u), z = Mathf.Lerp(-0.23f, 0.23f, v);
                return new Vector3(x, 0.68f + 0.16f * Noise(x + wave, z, 0.3f) * Mathf.Sin(v * Mathf.PI), z);
            }, Tone(1.5f), Vector3.up);
            Wisps(new Vector3(0f, 0.75f, 0f), new Vector3(half - 0.1f, 0.04f, 0.2f), 60);
            Solid(_colWood, new Vector3(-half, 0f, -0.25f), new Vector3(half, 0.8f, 0.26f));
        });

        /// <summary>Stalks that stick out of hay.</summary>
        private void Wisps(Vector3 middle, Vector3 reach, int count)
        {
            for (int i = 0; i < count; i++)
            {
                Vector3 p = middle + new Vector3(Next(-reach.x, reach.x), Next(-reach.y, reach.y), Next(-reach.z, reach.z));
                var way = new Vector3(Next(-0.14f, 0.14f), Next(0.02f, 0.13f), Next(-0.14f, 0.14f));
                Fine(Part.Goods).Beam(p - way * 0.4f, p + way, 0.009f, 0.004f, Vector3.up, Dye(new Color(1.1f, 0.88f, 0.44f) * Next(0.7f, 1.1f)));
            }
        }

        /// <summary>A round heap of hay.</summary>
        private void HayHeap(Vector3 at, float r, float tall)
        {
            float wave = Next(0f, 90f);
            Vector3 On(float u, float v)
            {
                float a = u * Mathf.PI * 2f, d = Mathf.Sin(v * Mathf.PI * 0.5f);
                float wide = r * d * (1f + 0.25f * (Noise(Mathf.Cos(a) * 1.5f + wave, Mathf.Sin(a) * 1.5f, 0.6f) - 0.5f));
                return at + new Vector3(Mathf.Cos(a) * wide, tall * Mathf.Pow(Mathf.Max(0f, Mathf.Cos(v * Mathf.PI * 0.5f)), 0.8f) * (0.9f + 0.25f * Noise(a * 2f + wave, v * 4f, 0.5f)), Mathf.Sin(a) * wide);
            }

            Sheet(Fine(Part.RoofThatch), 22, 9, On, Tone(1.5f), On(0.5f, 0.5f) - at);
            for (int i = 0; i < Mathf.RoundToInt(r * 110f); i++)
            {
                Vector3 p = On(Next(0f, 1f), Next(0.1f, 0.95f)), way = Vector3.Scale(p - at, new Vector3(0.12f, 0.1f, 0.12f)) + new Vector3(Next(-0.12f, 0.12f), Next(-0.05f, 0.08f), Next(-0.12f, 0.12f));
                Fine(Part.Goods).Beam(p - way * 0.5f, p + way, 0.01f, 0.004f, Vector3.up, Dye(new Color(1.1f, 0.88f, 0.44f) * Next(0.7f, 1.1f)));
            }

            // Two boxes, because one is more than a man can step onto and the other he bumps against.
            Solid(_colWood, at + new Vector3(-r * 0.72f, 0f, -r * 0.72f), at + new Vector3(r * 0.72f, tall * 0.55f, r * 0.72f));
            Solid(_colWood, at + new Vector3(-r * 0.4f, 0f, -r * 0.4f), at + new Vector3(r * 0.4f, tall * 0.9f, r * 0.4f));
        }

        private void Pail(Vector3 at)
        {
            Fine(Part.Timber).Lathe(at, new[] { new Vector2(0.001f, 0f), new Vector2(0.12f, 0f), new Vector2(0.15f, 0.27f), new Vector2(0.135f, 0.27f), new Vector2(0.11f, 0.04f), new Vector2(0.001f, 0.04f) }, 14, Tone(1.4f));
            foreach (float y in new[] { 0.05f, 0.21f })
            {
                Fine(Part.Iron).Lathe(at, new[] { new Vector2(0.121f + y * 0.11f, y - 0.012f), new Vector2(0.127f + y * 0.11f, y), new Vector2(0.121f + y * 0.11f, y + 0.012f) }, 14, Dye(Color.white));
            }

            for (int i = 0; i < 8; i++)
            {
                float a = Mathf.PI * i / 8f, b = Mathf.PI * (i + 1f) / 8f;
                Fine(Part.Iron).Log(at + new Vector3(Mathf.Cos(a) * 0.145f, 0.25f + Mathf.Sin(a) * 0.12f, 0.02f), at + new Vector3(Mathf.Cos(b) * 0.145f, 0.25f + Mathf.Sin(b) * 0.12f, 0.02f), 0.005f, 0.005f, 5, Dye(Color.white));
            }
        }

        /// <summary>An ox yoke hung on a wall that faces +Z.</summary>
        private void Yoke(Vector3 at)
        {
            Vector3 last = default;
            for (int i = 0; i <= 14; i++)
            {
                float u = i / 7f - 1f;
                Vector3 p = at + new Vector3(u * 0.62f, 0.07f * Mathf.Cos(u * Mathf.PI * 2f), 0.09f);
                if (i > 0)
                {
                    Fine(Part.Bark).Log(last, p, 0.055f, 0.055f, 8, Tone(1.6f));
                }

                last = p;
            }

            foreach (float s in new[] { -1f, 1f })
            {
                for (int i = 0; i < 10; i++)
                {
                    float a = Mathf.PI * i / 10f, b = Mathf.PI * (i + 1f) / 10f;
                    Fine(Part.Bark).Log(at + new Vector3(s * 0.31f + Mathf.Cos(a) * 0.15f, -0.06f - Mathf.Sin(a) * 0.36f, 0.09f), at + new Vector3(s * 0.31f + Mathf.Cos(b) * 0.15f, -0.06f - Mathf.Sin(b) * 0.36f, 0.09f), 0.014f, 0.014f, 6, Tone(1.8f));
                }
            }

            Fine(Part.Iron).Beam(at + new Vector3(0f, 0.02f, 0f), at + new Vector3(0f, 0.02f, 0.12f), 0.03f, 0.03f, Vector3.up, Dye(Color.white));
        }

        // ------------------------------------------------------------------ the barn

        private void BuildBarn(HouseSpec h) => OnItsOwn(5, DrawnForTheBarn, () =>
        {
            Quaternion turn = Quaternion.Euler(0f, h.Yaw, 0f);
            var foot = new Vector3(h.X, 0f, h.Z);
            Stand(foot, h.Yaw, h.Width, h.Depth);
            At(foot, turn);
            const float y = 0.1f, way = 1.05f, tall = 2.3f;
            float half = h.Width * 0.5f, deep = h.Depth * 0.5f, wall = h.WallH, rise = h.RoofH, timber = Next(0.85f, 1.05f);
            BarnWalls(half, deep, wall, rise, timber, way, tall);
            GableRoof(Part.RoofThatch, new Vector3(0f, wall, 0f), Vector3.right, h.Width, h.Depth, rise, 0.6f, 0.45f);
            RoofSolids(half, deep, wall, rise, 0.6f, 0.3f);
            Indoors(RoomShade * 1.1f, () =>
            {
                Floor(Part.Dirt, -half + 0.05f, half - 0.05f, -deep, deep - 0.05f, y, 1f);
                TieBeams(deep - 0.12f, wall, rise, -1.5f, 1.5f);
            });

            // A ramp of trodden earth before the doors, which stand open against the front.
            Within(Vector3.zero, Quaternion.identity, () => Slope(_colDirt, way + 0.15f, -deep - 0.9f, -0.02f, -deep + 0.05f, y, 0.3f));
            Sheet(Fine(Part.Dirt), 4, 3, (u, v) => new Vector3(Mathf.Lerp(-way - 0.15f, way + 0.15f, u), Mathf.Lerp(-0.02f, y, v), Mathf.Lerp(-deep - 0.9f, -deep + 0.05f, v)), Tone(0.95f), Vector3.up);
            foreach (float s in new[] { -1f, 1f })
            {
                BarnLeaf(new Vector3(s * (way + 0.06f), 0.06f, -deep - 0.12f), s, way, tall - 0.1f);
            }

            Furnish("Barn", Vector3.up * 1.5f, 22f, () => Indoors(RoomShade * 1.1f, () => InTheBarn(half - 0.14f, deep - 0.14f, y, wall)));
            Firewood(new Vector3(-0.6f, 0f, deep + 0.42f), 2f, 0.9f);
            Close(Vector3.up * wall * 0.5f, new Vector3(h.Width + 0.3f, wall + 0.4f, h.Depth + 0.3f));
            AtTown();
        });

        private void BarnWalls(float half, float deep, float wall, float rise, float timber, float way, float tall)
        {
            EachSide(half, deep, (side, reach, face) =>
            {
                bool front = side == 0, gable = side > 1;
                float Top(float x) => gable ? wall + rise * (1f - Mathf.Abs(x) / reach) - 0.03f : wall;
                foreach (bool within in new[] { false, true })
                {
                    // Two skins of boards that do not lie joint on joint: weathered outside, dark inside.
                    float at = within ? face - 0.09f : face;
                    Indoors(within ? RoomShade : 1f, () =>
                    {
                        for (float x = -reach; x < reach - 0.03f;)
                        {
                            float wide = Mathf.Min(Next(0.17f, 0.29f), reach - x), c = x + wide * 0.5f, foot = front && Mathf.Abs(c) < way ? tall + 0.05f : Plinth - 0.12f + Next(-0.04f, 0.04f);
                            Color32 tone = Tone(timber * 1.12f, 0.16f);
                            Beam(new Vector3(c, foot, at + Next(-0.012f, 0.012f)), new Vector3(c, Top(c), at), wide - 0.012f, 0.05f, Vector3.forward, tone);
                            x += wide;
                        }
                    });
                }

                float inner = face - 0.13f;
                foreach ((float from, float to) in front ? new[] { (-reach, -way), (way, reach) } : new[] { (-reach, reach) })
                {
                    Fine(Part.StoneWall).Box(new Vector3(from - (from <= -reach ? 0.09f : 0f), -0.3f, inner - 0.05f), new Vector3(to + (to >= reach ? 0.09f : 0f), Plinth, face + 0.09f), Tone(0.95f));
                    Solid(_colStone, new Vector3(from, -0.3f, inner - 0.05f), new Vector3(to, Plinth, face + 0.09f));
                    Solid(_colWood, new Vector3(from, Plinth, inner), new Vector3(to, wall, face + 0.04f));
                }

                if (front)
                {
                    Solid(_colWood, new Vector3(-way, tall, inner), new Vector3(way, wall, face + 0.04f));
                    Beam(new Vector3(-way - 0.3f, tall + 0.08f, face + 0.03f), new Vector3(way + 0.3f, tall + 0.08f, face + 0.03f), 0.2f, 0.2f, Vector3.forward, Tone(timber * 0.9f));
                    foreach (float s in new[] { -1f, 1f })
                    {
                        Beam(new Vector3(s * (way + 0.09f), -0.05f, face - 0.03f), new Vector3(s * (way + 0.09f), tall, face - 0.03f), 0.18f, 0.24f, Vector3.forward, Tone(timber * 0.9f));
                    }
                }

                Beam(new Vector3(-reach - 0.1f, wall - 0.1f, face + 0.05f), new Vector3(reach + 0.1f, wall - 0.1f, face + 0.05f), 0.18f, 0.12f, Vector3.forward, Tone(timber * 0.9f));
                Beam(new Vector3(reach, 0f, face), new Vector3(reach, wall, face), 0.24f, 0.24f, Vector3.forward, Tone(timber * 0.9f));
                Indoors(RoomShade, () =>
                {
                    // The frame the boards are nailed to.
                    foreach (float y in new[] { Plinth + 0.05f, 1.6f, wall - 0.12f })
                    {
                        foreach ((float from, float to) in front && y < tall ? new[] { (-reach + 0.1f, -way), (way, reach - 0.1f) } : new[] { (-reach + 0.1f, reach - 0.1f) })
                        {
                            Beam(new Vector3(from, y, inner - 0.04f), new Vector3(to, y, inner - 0.04f), 0.14f, 0.1f, Vector3.forward, Tone(timber));
                        }
                    }

                    for (float x = -reach + 0.12f; x <= reach; x += (reach * 2f - 0.24f) / 3f)
                    {
                        if (!front || Mathf.Abs(x) > way)
                        {
                            Beam(new Vector3(x, 0f, inner - 0.05f), new Vector3(x, wall, inner - 0.05f), 0.17f, 0.15f, Vector3.forward, Tone(timber));
                        }
                    }
                });
            });
        }

        /// <summary>A barn door leaf thrown back flat against the front, to the side <paramref name="s"/>.</summary>
        private void BarnLeaf(Vector3 hinge, float s, float wide, float tall) => Within(hinge, Quaternion.Euler(0f, s * 6f, 0f), () =>
        {
            const int boards = 5;
            for (int i = 0; i < boards; i++)
            {
                float x = s * wide * (i + 0.5f) / boards;
                Beam(new Vector3(x, 0f, 0f), new Vector3(x, tall + Next(-0.02f, 0.02f), 0f), wide / boards - 0.01f, 0.045f, Vector3.forward, Tone(1.05f, 0.14f));
            }

            foreach (float y in new[] { 0.35f, tall - 0.35f })
            {
                Beam(new Vector3(0f, y, -0.045f), new Vector3(s * wide, y, -0.045f), 0.15f, 0.045f, Vector3.forward, Tone(0.95f));
                Fine(Part.Iron).Beam(new Vector3(0f, y, -0.073f), new Vector3(s * wide * 0.7f, y, -0.073f), 0.06f, 0.012f, Vector3.forward, Dye(Color.white), 0f, 0.5f);
            }

            Beam(new Vector3(s * 0.05f, 0.42f, -0.043f), new Vector3(s * (wide - 0.05f), tall - 0.42f, -0.043f), 0.13f, 0.04f, Vector3.forward, Tone(0.95f));
            Solid(_colWood, new Vector3(Mathf.Min(0f, s * wide), 0f, -0.07f), new Vector3(Mathf.Max(0f, s * wide), tall, 0.03f));
        });

        private void InTheBarn(float half, float deep, float y, float wall)
        {
            HayHeap(new Vector3(-half + 1.05f, y, deep - 0.95f), 1.05f, 1.65f);
            HayHeap(new Vector3(-half + 0.85f, y, -0.5f), 0.75f, 0.8f);
            for (int i = 0; i < 5; i++)
            {
                Sheaf(new Vector3(half - 0.35f, y + (i > 2 ? 0.36f : 0f), deep - 0.4f - i % 3 * 0.42f - (i > 2 ? 0.2f : 0f)));
            }

            Solid(_colWood, new Vector3(half - 0.85f, y, deep - 1.5f), new Vector3(half, y + 0.68f, deep - 0.15f));
            Sack(new Vector3(half - 0.4f, y, -0.35f), 0.7f, false);
            Sack(new Vector3(half - 0.45f, y, -0.98f), 0.66f, true);
            Sack(new Vector3(half - 0.98f, y, -0.62f), 0.6f, false);
            Solid(_colWood, new Vector3(half - 1.2f, y, -1.25f), new Vector3(half - 0.12f, y + 0.55f, -0.08f));
            Cask(new Vector3(half - 0.45f, y, -deep + 0.42f), 0.95f);
            Solid(_colWood, new Vector3(half - 0.78f, y, -deep + 0.1f), new Vector3(half - 0.12f, y + 0.87f, -deep + 0.75f));

            // Tools on the walls: a scythe, a rake, a flail and a spare cart wheel.
            OnWall(new Vector3(half - 0.08f, 0f, 0.35f), -90f, () => Scythe(new Vector3(0f, 1.55f, 0f)));
            OnWall(new Vector3(0f, 0f, deep - 0.08f), 180f, () =>
            {
                Rake(new Vector3(-0.55f, y, 0.06f));
                Flail(new Vector3(0.15f, 1.75f, 0.05f));
            });
            OnWall(new Vector3(-half + 0.02f, 0f, -deep + 0.75f), 90f, () => CartWheel(new Vector3(0f, y + 0.56f, 0.16f), 0.55f));
            Solid(_colWood, new Vector3(-half, y, -deep + 0.2f), new Vector3(-half + 0.34f, y + 1.1f, -deep + 1.3f));
            Lantern(new Vector3(1.5f, wall - 0.22f, -0.6f), 0.4f, 6f, 1.8f);
            Straw(-half + 0.3f, half - 0.3f, -deep + 0.1f, deep - 0.3f, y, 220);
            Somebody(1, new Vector3(-half + 2.05f, y, -0.45f), -90f, Chore.Fork);
        }

        /// <summary>A sheaf of corn that lies along X.</summary>
        private void Sheaf(Vector3 at)
        {
            for (int i = 0; i < 26; i++)
            {
                float a = i * 2.4f, d = Mathf.Sqrt((i + 0.5f) / 26f) * 0.1f;
                var on = new Vector3(0f, 0.17f + Mathf.Sin(a) * d, Mathf.Cos(a) * d);
                Vector3 foot = at + new Vector3(-0.4f, on.y + Mathf.Sin(a) * d * 0.7f, on.z * 1.8f), tip = at + new Vector3(0.36f, on.y + Mathf.Sin(a) * d * 0.9f, on.z * 2.1f), middle = at + on;
                Color32 straw = Dye(new Color(1.25f, 0.98f, 0.48f) * Next(0.75f, 1.1f));
                Fine(Part.Goods).Log(foot, middle, 0.014f, 0.014f, 4, straw);
                Fine(Part.Goods).Log(middle, tip, 0.014f, 0.013f, 4, straw);
                Fine(Part.Goods).Stone(tip, new Vector3(0.05f, 0.017f, 0.017f), i, Dye(new Color(1.35f, 1f, 0.42f)), 4, 0.2f);
            }

            Fine(Part.Goods).Log(at + new Vector3(-0.025f, 0.17f, 0f), at + new Vector3(0.025f, 0.17f, 0f), 0.125f, 0.125f, 12, Dye(new Color(1f, 0.75f, 0.35f)));
        }

        private void Scythe(Vector3 at)
        {
            Fine(Part.Bark).Log(at + new Vector3(-0.62f, 0.35f, 0.05f), at + new Vector3(0.62f, 0.05f, 0.05f), 0.018f, 0.02f, 7, Tone(1.8f));
            Vector3 last = at + new Vector3(-0.62f, 0.35f, 0.05f);
            for (int i = 1; i <= 10; i++)
            {
                float a = i / 10f;
                Vector3 p = at + new Vector3(-0.62f + 0.62f * a, 0.35f - 0.42f * Mathf.Sin(a * 1.9f), 0.05f);
                Fine(Part.Iron).Beam(last, p, 0.07f * (1.05f - a), 0.006f, Vector3.forward, Dye(Color.white * 1.7f));
                last = p;
            }

            Fine(Part.Bark).Log(at + new Vector3(0.1f, 0.18f, 0.05f), at + new Vector3(0.1f, 0.3f, 0.09f), 0.013f, 0.013f, 6, Tone(1.8f));
        }

        private void Rake(Vector3 at)
        {
            Fine(Part.Bark).Log(at, at + new Vector3(0.08f, 1.75f, 0f), 0.017f, 0.015f, 7, Tone(1.8f));
            Beam(at + new Vector3(-0.22f, 1.76f, 0f), at + new Vector3(0.38f, 1.72f, 0f), 0.045f, 0.035f, Vector3.forward, Tone(1.3f));
            for (int i = 0; i < 8; i++)
            {
                Vector3 p = at + new Vector3(-0.19f + i * 0.077f, 1.757f - i * 0.005f, 0f);
                Fine(Part.Bark).Log(p, p + new Vector3(0f, 0.01f, 0.11f), 0.008f, 0.005f, 5, Tone(1.8f));
            }
        }

        private void Flail(Vector3 at)
        {
            Fine(Part.Bark).Log(at, at + new Vector3(0.5f, -0.95f, 0f), 0.016f, 0.018f, 7, Tone(1.8f));
            Fine(Part.Goods).Log(at, at + new Vector3(-0.05f, -0.07f, 0.02f), 0.008f, 0.008f, 5, Dye(new Color(0.5f, 0.32f, 0.2f)));
            Fine(Part.Bark).Log(at + new Vector3(-0.05f, -0.07f, 0.02f), at + new Vector3(-0.1f, -0.72f, 0.02f), 0.024f, 0.026f, 7, Tone(1.8f));
        }

        /// <summary>A spoked wheel that leans on a wall that faces +Z.</summary>
        private void CartWheel(Vector3 at, float r) => Within(at, Quaternion.Euler(-9f, 0f, 0f), () =>
        {
            const int spokes = 10;
            for (int i = 0; i < spokes * 2; i++)
            {
                float a = i * Mathf.PI / spokes, b = (i + 1) * Mathf.PI / spokes;
                Vector3 On(float t, float reach) => new Vector3(Mathf.Cos(t), Mathf.Sin(t), 0f) * reach;
                Beam(On(a, r - 0.045f), On(b, r - 0.045f), 0.06f, 0.09f, Vector3.right, Tone(1.1f));
                Fine(Part.Iron).Beam(On(a, r - 0.008f), On(b, r - 0.008f), 0.06f, 0.012f, On((a + b) * 0.5f, 1f), Dye(Color.white * 1.2f));
                if (i % 2 == 0)
                {
                    Beam(On(a, 0.07f), On(a, r - 0.06f), 0.045f, 0.04f, Vector3.forward, Tone(1.15f));
                }
            }

            Fine(Part.Timber).Log(new Vector3(0f, 0f, -0.11f), new Vector3(0f, 0f, 0.11f), 0.1f, 0.08f, 12, Tone(1.1f));
        });

        // ------------------------------------------------------------------ the watermill

        // Its own space: the river and the wheel to +Z, the door in the gable at -X. Half its size outside, and its floors.
        private const float MillX = 4.82f, MillZ = 3.72f, MillThick = 0.6f, MillUpper = 2.75f, MillEave = 5.3f, MillYaw = -104f;
        /// <summary>The door is on the side of the gable away from the river, where the bank is level.</summary>
        private const float MillDoorZ = -1.9f;
        /// <summary>The wheel's axle, and how it turns the stone: the 48 pegs of the pit wheel reach between the 38 rungs of the gear under it.</summary>
        private const float AxleY = 1.55f, WheelZ = 4.4f, PitWheelZ = 2.35f, PitWheel = 0.86f, StoneZ = 1.67f, GearRatio = 48f / 38f;

        private Transform _millstone;

        private void BuildWatermill()
        {
            Vector3 mp = L.WatermillPosition;
            Quaternion house = Quaternion.Euler(0f, MillYaw, 0f);
            Stand(mp, MillYaw, 9.4f, 7.2f);
            Stand(mp + house * new Vector3(-1.6f, 0f, -5.8f), MillYaw, 5.4f, 4f);
            OnItsOwn(6, DrawnForTheMill, () =>
            {
                At(mp, house);
                MillWalls();
                Indoors(RoomShade, MillFloors);
                Furnish("Watermill", new Vector3(0f, 1.5f, 0f), 24f, () => Indoors(RoomShade, InTheMill));
                Close(new Vector3(0f, 3f, 0f), new Vector3(MillX * 2f + 0.3f, 6.4f, MillZ * 2f + 0.3f));
                AtTown();
            });
            BuildWaterwheel(mp + house * new Vector3(0f, AxleY, WheelZ), house * Quaternion.Euler(0f, 90f, 0f));
            BuildMillGears(mp, house);
        }

        private void MillWalls()
        {
            const float upper = MillZ + 0.1f, gable = 4.75f;
            float timber = 0.95f;
            Color paint = ShutterPaints[1];
            Fine(Part.StoneWall).Box(new Vector3(-MillX, -1.7f, MillZ - 0.4f), new Vector3(MillX, -0.3f, MillZ), Tone(0.95f)); // down into the river's bank
            EachSide(MillX, MillZ, (side, reach, face) =>
            {
                var holes = new List<Opening>();
                if (side == 0)
                {
                    holes.Add(new Opening(-2.6f, 1.1f, 0.3f, 0.8f));
                    holes.Add(new Opening(2.6f, 1.1f, 0.3f, 0.8f));
                }
                else if (side == 1)
                {
                    holes.Add(new Opening(-2.9f, 1.1f, 0.3f, 0.8f));
                    holes.Add(new Opening(2.9f, 1.1f, 0.3f, 0.8f));
                }
                else if (side == 3)
                {
                    holes.Add(new Opening(MillDoorZ, 0f, DoorHalf, DoorTall));
                }

                float along = side < 2 ? reach : reach - MillThick, line = face - MillThick * 0.5f;
                Wall(Part.StoneWall, Part.StoneWall, new Vector3(-along, 0f, line), new Vector3(along, 0f, line), side == 1 ? -1.7f : -0.3f, MillUpper - 0.15f, MillThick, 1f, RoomShade * 1.15f, _colStone, holes.ToArray());
                foreach (Opening o in holes)
                {
                    if (o.Sill > 0.5f)
                    {
                        Window(new Vector3(o.X, o.Sill + o.Height * 0.5f, face), 1f, o.Half * 2f, o.Height, true, paint, true, false, true);
                    }
                }
            });
            foreach (float x in new[] { -1f, 1f })
            {
                foreach (float z in new[] { -1f, 1f })
                {
                    Quoins(new Vector3(x * MillX, 0f, z * MillZ), x, z, MillUpper - 0.15f);
                }
            }

            for (float x = -MillX + 0.22f; x < MillX; x += 0.55f)
            {
                // Their ends under the storey that juts out.
                foreach (float z in new[] { -1f, 1f })
                {
                    Beam(new Vector3(x, MillUpper - 0.25f, z * (MillZ - 0.1f)), new Vector3(x, MillUpper - 0.25f, z * (MillZ + 0.18f)), 0.15f, 0.18f, Vector3.up, Tone(1f));
                }
            }

            Storey(Part.PlasterWarm, gable, upper, MillUpper - 0.15f, MillEave, timber, paint, false);
            Gables(Part.PlasterWarm, gable, upper, MillEave, 2.9f, timber);
            GableRoof(Part.RoofTileDark, new Vector3(0f, MillEave, 0f), Vector3.right, 9.4f, 7.64f, 2.9f, 0.45f, 0.4f);
            Chimney(new Vector3(1.8f, MillEave, -2.4f), 9f);
            _chimneyTops.Add(_place.MultiplyPoint3x4(new Vector3(1.8f, 9.35f, -2.4f)));
            Solid(_colWood, new Vector3(-gable, MillUpper - 0.02f, -upper), new Vector3(gable, MillEave + 0.8f, upper)); // the loft, which is shut
            RoofSolids(gable, upper, MillEave, 2.9f, 0.45f, 0.1f);
            Within(Vector3.zero, Quaternion.Euler(0f, 90f, 0f), () => OpenDoor(new Vector3(-MillDoorZ, 0f, -MillX), 1f, true, MillThick));

            // The lean-to on the side away from the water, where the carts are kept; it is locked.
            Within(new Vector3(-1.6f, 0f, -MillZ - 2.08f), Quaternion.identity, () =>
            {
                Boards(2.7f, 2f, 3f, 1.5f, 1f);
                Door(new Vector3(0f, 0f, -2f), 1f, false);
                GableRoof(Part.WoodPlanks, new Vector3(0f, 3f, 0f), Vector3.right, 5.4f, 4f, 1.5f, 0.4f, 0.35f);
                Solid(_colWood, new Vector3(-2.76f, 0f, -2.06f), new Vector3(2.76f, 3.6f, 2.06f));
            });
        }

        private void MillFloors()
        {
            const float x = MillX - MillThick, z = MillZ - MillThick, y = RoomFloor;
            // Boards, and flags by the wheel, where it is wet.
            Planks(-x, x, -z, 1.1f, y, 0.95f);
            Flags(-x, x, 1.1f, z, y, 0.85f, 0.5f);
            const float ceiling = MillUpper - 0.16f;
            Face(Fine(Part.WoodPlanks), new Vector3(-x, ceiling, z), new Vector3(x, ceiling, z), new Vector3(x, ceiling, -z), new Vector3(-x, ceiling, -z), Vector3.down, Tone(0.8f));
            for (float at = -MillX + 0.22f; at < MillX; at += 0.55f)
            {
                Beam(new Vector3(at, MillUpper - 0.25f, -z - 0.05f), new Vector3(at, MillUpper - 0.25f, z + 0.05f), 0.15f, 0.18f, Vector3.up, Tone(1f));
            }

            foreach (float at in new[] { -2.3f, 2.1f })
            {
                Beam(new Vector3(at, MillUpper - 0.42f, -z), new Vector3(at, MillUpper - 0.42f, z), 0.24f, 0.24f, Vector3.up, Tone(0.95f));
                Beam(new Vector3(at, y, -0.2f), new Vector3(at, MillUpper - 0.5f, -0.2f), 0.22f, 0.22f, Vector3.right, Tone(1f));
                Solid(_colWood, new Vector3(at - 0.11f, y, -0.31f), new Vector3(at + 0.11f, MillUpper - 0.5f, -0.09f));
                foreach (float s in new[] { -1f, 1f })
                {
                    Beam(new Vector3(at, 1.6f, -0.2f), new Vector3(at, MillUpper - 0.5f, -0.2f + s * 0.75f), 0.12f, 0.12f, Vector3.right, Tone(1f));
                }
            }
        }

        private void InTheMill()
        {
            const float x = MillX - MillThick, z = MillZ - MillThick, y = RoomFloor, deck = 1.18f;
            // The frame the stones lie on: four posts, a deck round the bedstone, and the hopper over the runner.
            foreach (float px in new[] { -0.95f, 0.95f })
            {
                foreach (float pz in new[] { 0.95f, 2.12f })
                {
                    Beam(new Vector3(px, y, pz), new Vector3(px, deck, pz), 0.18f, 0.18f, Vector3.forward, Tone(1f));
                }

                Beam(new Vector3(px, deck - 0.1f, 0.85f), new Vector3(px, deck - 0.1f, 2.2f), 0.18f, 0.18f, Vector3.up, Tone(1f));
            }

            Beam(new Vector3(-1.05f, deck - 0.1f, 0.95f), new Vector3(1.05f, deck - 0.1f, 0.95f), 0.18f, 0.18f, Vector3.up, Tone(1f));
            for (int i = 0; i < 6; i++)
            {
                float at = 0.86f + (i + 0.5f) * 0.045f * 5f;
                Beam(new Vector3(-1.06f, deck, at), new Vector3(1.06f, deck, at), 0.218f, 0.05f, Vector3.up, Tone(1.15f, 0.14f));
            }

            Fine(Part.Rock).Log(new Vector3(0f, deck + 0.02f, StoneZ), new Vector3(0f, deck + 0.2f, StoneZ), 0.56f, 0.56f, 28, Tone(1.25f, 0.05f));
            Solid(_colWood, new Vector3(-1.06f, y, 0.84f), new Vector3(1.06f, deck + 0.02f, 2.21f));
            Solid(_colStone, new Vector3(-0.6f, deck, StoneZ - 0.6f), new Vector3(0.6f, deck + 0.42f, StoneZ + 0.5f));
            Hopper(new Vector3(0f, deck + 0.46f, StoneZ));
            // Where the pit wheel turns nobody walks.
            Solid(_colWood, new Vector3(-PitWheel - 0.1f, y, 2.2f), new Vector3(PitWheel + 0.1f, AxleY + PitWheel, z));

            // The meal runs down a spout into the bin, and from there into sacks.
            Fine(Part.WoodPlanks).Beam(new Vector3(-0.42f, deck + 0.02f, 1f), new Vector3(-0.42f, 0.78f, 0.52f), 0.2f, 0.03f, new Vector3(0f, 0.7f, -0.6f), Tone(1.2f));
            foreach (float s in new[] { -0.1f, 0.1f })
            {
                Fine(Part.WoodPlanks).Beam(new Vector3(-0.42f + s, deck + 0.07f, 0.98f), new Vector3(-0.42f + s, 0.83f, 0.5f), 0.1f, 0.02f, Vector3.right, Tone(1.1f));
            }

            MealBin(new Vector3(-0.42f, y, 0.33f));
            (float x, float z, float tall, bool open)[] sacks = { (-x + 0.4f, z - 0.4f, 0.72f, false), (-x + 0.42f, z - 1f, 0.7f, false), (-x + 1f, z - 0.5f, 0.66f, true), (x - 0.4f, -0.9f, 0.74f, false), (x - 0.42f, -1.55f, 0.7f, false), (x - 0.95f, -1.2f, 0.68f, false), (x - 0.4f, -2.2f, 0.72f, true) };
            foreach ((float sx, float sz, float tall, bool open) in sacks)
            {
                Sack(new Vector3(sx, y, sz), tall, open);
                Solid(_colWood, new Vector3(sx - 0.22f, y, sz - 0.22f), new Vector3(sx + 0.22f, y + tall * 0.75f, sz + 0.22f));
            }

            Table(new Vector3(-1.2f, y, -z + 0.5f), 0f, 1.5f, 0.7f, false, false);
            Pot(new Vector3(-1.6f, y + 0.8f, -z + 0.45f), 0.13f, 0);
            Loaf(new Vector3(-1.2f, y + 0.8f, -z + 0.5f), 20f, 0.14f);
            Mug(new Vector3(-0.85f, y + 0.798f, -z + 0.55f));
            Candle(new Vector3(-0.65f, y + 0.798f, -z + 0.35f), 0.18f);
            Shelves(new Vector3(1.3f, y, -z + 0.02f), 0f, 1.1f, false);
            Chest(new Vector3(x - 0.32f, y, z - 0.75f), -90f, 0.9f);
            // A spare stone against the wall, with its furrows, and the bills to dress it with.
            OnWall(new Vector3(x, 0f, 0.75f), -90f, () => SpareStone(new Vector3(0f, y + 0.55f, 0.17f)));
            Solid(_colStone, new Vector3(x - 0.36f, y, 0.2f), new Vector3(x, y + 1.1f, 1.3f));
            Somebody(6, new Vector3(-0.42f, y, -0.5f), 0f, Chore.Browse); // the miller, who feels the meal
            // The hoist: a rope through the shut trap in the ceiling.
            Fine(Part.WoodPlanks).Box(new Vector3(2.7f, MillUpper - 0.2f, -0.45f), new Vector3(3.6f, MillUpper - 0.17f, 0.45f), Tone(1.2f), 1f);
            Fine(Part.Goods).Log(new Vector3(3.15f, MillUpper - 0.18f, 0f), new Vector3(3.15f, 1.15f, 0f), 0.013f, 0.013f, 6, Dye(new Color(1.1f, 0.92f, 0.62f)));
            Fine(Part.Iron).Log(new Vector3(3.15f, 1.15f, 0f), new Vector3(3.2f, 1.02f, 0f), 0.012f, 0.01f, 6, Dye(Color.white));
            Fine(Part.Iron).Log(new Vector3(3.2f, 1.02f, 0f), new Vector3(3.12f, 1.0f, 0f), 0.01f, 0.006f, 6, Dye(Color.white));
            Lantern(new Vector3(-2.3f, MillUpper - 0.54f, -1.6f), 0.2f, 7f, 2.4f);
            Lantern(new Vector3(2.1f, MillUpper - 0.54f, 0.9f), 0.2f, 7f, 2.4f);
            // Flour on the boards round the bin.
            for (int i = 0; i < 70; i++)
            {
                float a = Next(0f, Mathf.PI * 2f), off = Next(0.3f, 1.3f), r = Next(0.015f, 0.075f);
                var at = new Vector3(-0.42f + Mathf.Cos(a) * off * 1.3f, y + 0.003f + i * 0.0001f, 0.2f + Mathf.Sin(a) * off * 0.7f);
                Fine(Part.Goods).Lathe(at, new[] { new Vector2(r, 0f), new Vector2(r * 0.5f, 0.002f), new Vector2(0.001f, 0.003f) }, 7, Dye(new Color(1f, 0.95f, 0.82f) * Next(0.5f, 0.9f)));
            }
        }

        /// <summary>The funnel the grain is poured in, on a stand over the runner stone, with its shoe that shakes.</summary>
        private void Hopper(Vector3 at)
        {
            const float low = 0.09f, high = 0.36f, foot = 0.2f, top = 0.62f;
            foreach (float s in new[] { -1f, 1f })
            {
                foreach (float t in new[] { -1f, 1f })
                {
                    Beam(at + new Vector3(s * 0.5f, -0.44f, t * 0.5f), at + new Vector3(s * 0.34f, top - 0.12f, t * 0.34f), 0.05f, 0.05f, Vector3.forward, Tone(1.1f));
                }
            }

            for (int k = 0; k < 4; k++)
            {
                Within(at, Quaternion.Euler(0f, k * 90f, 0f), () =>
                {
                    Color32 tone = Tone(1.2f, 0.06f);
                    Vector3 a = new Vector3(-low, foot, low), b = new Vector3(low, foot, low), c = new Vector3(high, top, high), d = new Vector3(-high, top, high);
                    Face(Fine(Part.WoodPlanks), a, b, c, d, new Vector3(0f, -0.4f, 1f), tone);
                    Face(Fine(Part.WoodPlanks), a, b, c, d, new Vector3(0f, 0.4f, -1f), tone);
                    Beam(d + Vector3.up * 0.015f, c + Vector3.up * 0.015f, 0.04f, 0.05f, Vector3.up, Tone(1f));
                });
            }

            Fine(Part.Goods).Stone(at + Vector3.up * (top - 0.1f), new Vector3(0.29f, 0.05f, 0.29f), 4f, Dye(new Color(1.3f, 0.95f, 0.5f)), 6, 0.15f);
            Fine(Part.WoodPlanks).Beam(at + new Vector3(0f, foot - 0.03f, -0.14f), at + new Vector3(0f, foot - 0.1f, 0.12f), 0.16f, 0.05f, Vector3.up, Tone(1.1f));
        }

        private void MealBin(Vector3 at) => Piece(at, 0f, () =>
        {
            const float half = 0.45f, deep = 0.26f, tall = 0.55f;
            foreach (float z in new[] { -deep, deep })
            {
                Fine(Part.WoodPlanks).Box(new Vector3(-half, 0.04f, z - 0.02f), new Vector3(half, tall, z + 0.02f), Tone(1.1f), z);
            }

            foreach (float x in new[] { -half, half })
            {
                Fine(Part.WoodPlanks).Box(new Vector3(x - 0.02f, 0f, -deep), new Vector3(x + 0.02f, tall, deep), Tone(1.05f), x);
            }

            Fine(Part.Goods).Stone(new Vector3(0f, 0.36f, 0.02f), new Vector3(half - 0.03f, 0.12f, deep - 0.03f), 2f, Dye(new Color(1.7f, 1.62f, 1.42f)), 7, 0.12f);
            Solid(_colWood, new Vector3(-half, 0f, -deep), new Vector3(half, tall, deep));
        });

        private void SpareStone(Vector3 at) => Within(at, Quaternion.Euler(-10f, 0f, 0f), () =>
        {
            Fine(Part.Rock).Log(new Vector3(0f, 0f, -0.08f), new Vector3(0f, 0f, 0.08f), 0.55f, 0.55f, 26, Tone(1.2f, 0.05f));
            Fine(Part.Opening).Log(new Vector3(0f, 0f, 0.078f), new Vector3(0f, 0f, 0.083f), 0.08f, 0.08f, 14, Tone(1f));
            for (int i = 0; i < 20; i++)
            {
                float a = i * Mathf.PI / 10f;
                Vector3 On(float t, float r) => new Vector3(Mathf.Cos(t) * r, Mathf.Sin(t) * r, 0.082f);
                Fine(Part.Rock).Beam(On(a, 0.12f), On(a + 0.35f, 0.53f), 0.018f, 0.004f, Vector3.forward, Tone(0.7f));
            }
        });

        /// <summary>What turns: the pit wheel on the water wheel's axle, and the runner stone with the gear under it.</summary>
        private void BuildMillGears(Vector3 mill, Quaternion house)
        {
            // In the wheel's space its axle runs along X, away from the river to +X.
            const float into = WheelZ - PitWheelZ;
            Apart("PitWheel", _waterwheel, Vector3.zero, Quaternion.identity, () => Indoors(RoomShade * 1.15f, () =>
            {
                Fine(Part.Timber).Log(new Vector3(0.6f, 0f, 0f), new Vector3(into + 0.2f, 0f, 0f), 0.17f, 0.17f, 12, Tone(1.1f));
                foreach (float x in new[] { 1.2f, into - 0.3f })
                {
                    Fine(Part.Iron).Log(new Vector3(x, 0f, 0f), new Vector3(x + 0.06f, 0f, 0f), 0.18f, 0.18f, 14, Dye(Color.white));
                }

                const int parts = 16;
                for (int i = 0; i < parts; i++)
                {
                    float a = i * Mathf.PI * 2f / parts, b = (i + 1) * Mathf.PI * 2f / parts;
                    Vector3 On(float t, float r, float x) => new Vector3(x, Mathf.Sin(t) * r, Mathf.Cos(t) * r);
                    Beam(On(a, PitWheel - 0.09f, into - 0.05f), On(b, PitWheel - 0.09f, into - 0.05f), 0.19f, 0.11f, Vector3.right, Tone(1.1f));
                    if (i % 4 == 0)
                    {
                        Beam(On(a, 0f, into - 0.1f), On(a, PitWheel - 0.1f, into - 0.1f), 0.14f, 0.07f, Vector3.right, Tone(1f));
                    }

                    for (int k = 0; k < 3; k++)
                    {
                        float t = a + (k + 0.5f) * Mathf.PI * 2f / parts / 3f;
                        Fine(Part.Timber).Log(On(t, PitWheel - 0.08f, into), On(t, PitWheel - 0.08f, into + 0.12f), 0.026f, 0.022f, 7, Tone(1.6f));
                    }
                }
            }));

            const float deck = 1.18f;
            _millstone = Apart("Millstone", null, mill + house * new Vector3(0f, 0f, StoneZ), house, () => Indoors(RoomShade * 1.15f, () =>
            {
                // The runner, with the eye the grain falls in; under the deck its spindle and the gear.
                Fine(Part.Rock).Lathe(Vector3.zero, new[] { new Vector2(0.09f, deck + 0.22f), new Vector2(0.53f, deck + 0.21f), new Vector2(0.53f, deck + 0.37f), new Vector2(0.47f, deck + 0.4f), new Vector2(0.1f, deck + 0.36f), new Vector2(0.09f, deck + 0.22f) }, 28, Tone(1.35f, 0.05f));
                for (int i = 0; i < 4; i++)
                {
                    float a = i * Mathf.PI * 0.5f;
                    Fine(Part.Rock).Box(new Vector3(Mathf.Cos(a) * 0.34f - 0.03f, deck + 0.375f, Mathf.Sin(a) * 0.34f - 0.03f), new Vector3(Mathf.Cos(a) * 0.34f + 0.03f, deck + 0.395f, Mathf.Sin(a) * 0.34f + 0.03f), Tone(0.8f));
                }

                Fine(Part.Iron).Log(new Vector3(0f, 0.3f, 0f), new Vector3(0f, deck + 0.42f, 0f), 0.03f, 0.03f, 10, Dye(Color.white * 1.3f));
                Fine(Part.Iron).Beam(new Vector3(-0.09f, deck + 0.38f, 0f), new Vector3(0.09f, deck + 0.38f, 0f), 0.04f, 0.02f, Vector3.up, Dye(Color.white * 1.3f));
                const float low = AxleY - PitWheel - 0.06f, high = AxleY - PitWheel + 0.24f, reach = 0.62f;
                const int rungs = 38;
                foreach (float at in new[] { low, high })
                {
                    Fine(Part.Timber).Log(new Vector3(0f, at, 0f), new Vector3(0f, at + 0.05f, 0f), reach + 0.035f, reach + 0.035f, 30, Tone(1.1f));
                }

                for (int i = 0; i < rungs; i++)
                {
                    float a = i * Mathf.PI * 2f / rungs;
                    Fine(Part.Timber).Log(new Vector3(Mathf.Cos(a) * reach, low, Mathf.Sin(a) * reach), new Vector3(Mathf.Cos(a) * reach, high + 0.04f, Mathf.Sin(a) * reach), 0.018f, 0.018f, 6, Tone(1.6f));
                }
            }));
        }
    }
}
