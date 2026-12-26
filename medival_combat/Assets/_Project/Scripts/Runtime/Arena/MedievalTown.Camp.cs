using UnityEngine;

namespace MedievalCombat.Arena
{
    public sealed partial class MedievalTown
    {
        private static CampSite Camp => CampSite.Medieval;

        /// <summary>The bandits' camp far out in the woods to the south-west. What stands elsewhere does not change with it.</summary>
        private void BuildCamp() => OnItsOwn(41, 0, () =>
        {
            BuildCampStream();
            At(Camp.Position, Camp.Rotation);
            Furnish("Camp", Vector3.zero, 175f, () => new CampBuilder(Tools(), closedToTheWest: false).Build());
            AtTown();
        });

        private void BuildCampSign() => OnItsOwn(45, 0, () =>
        {
            Vector2 at = Camp.Sign.At;
            At(new Vector3(at.x, Ground(at.x, at.y), at.y), Quaternion.Euler(0f, Camp.Sign.Yaw, 0f));
            CampSign.Build(Tools());
            AtTown();
        });

        private CampTools Tools() =>
            new CampTools
            {
                Mesh = stuff => Fine(stuff switch
                {
                    CampStuff.Round => Part.Bark,
                    CampStuff.Planks => Part.WoodPlanks,
                    CampStuff.Rock => Part.Rock,
                    CampStuff.Iron => Part.Iron,
                    CampStuff.Straw => Part.RoofThatch,
                    CampStuff.Rope => Part.Goods,
                    CampStuff.Fur => Part.RoofThatch,
                    _ => Part.ClothCream,
                }),
                Within = Within,
                Solid = (min, max, stone) => Solid(stone ? _colStone : _colWood, min, max),
                Next = Next,
                Dye = Dye,
                Fire = (at, radius, reach) => Burn(at, radius, Mathf.Max(reach, 2f), reach > 10f ? 3.2f : reach > 0f ? 2f : 0.6f),
                Smoke = at => _chimneyTops.Add(_place.MultiplyPoint3x4(at)),
                Ladder = LeanLadder,
                Barrel = (at, size) =>
                {
                    Cask(at, size);
                    Solid(_colWood, at + new Vector3(-0.27f, 0f, -0.27f) * size, at + new Vector3(0.27f, 0.92f, 0.27f) * size);
                },
                Sack = (at, tall) => Sack(at, tall, false),
                Crate = (at, yaw, wide, tall) =>
                {
                    Crate(at, yaw, wide, tall);
                    Within(at, Quaternion.Euler(0f, yaw, 0f), () => Solid(_colWood, new Vector3(-wide * 0.5f, 0f, -wide * 0.5f), new Vector3(wide * 0.5f, tall, wide * 0.5f)));
                },
                Stand = (at, yaw, wide, deep) => Stand(_place.MultiplyPoint3x4(at), _place.rotation.eulerAngles.y + yaw, wide, deep),
                Canvas = new Color(0.72f, 0.72f, 0.7f),
                Blanket = new Color(0.44f, 0.33f, 0.25f),
            };

        private void BuildCampStream()
        {
            MeshBuilder water = Mesh(Part.Water);
            Vector2[] line = CampSite.Stream;
            const float half = CampSite.StreamHalf + 1.6f; // it runs on under the banks
            float along = 0f;
            Vector3 Side(int i)
            {
                Vector2 way = (line[Mathf.Min(i + 1, line.Length - 1)] - line[Mathf.Max(i - 1, 0)]).normalized;
                return Camp.Rotation * new Vector3(way.y, 0f, -way.x) * half;
            }

            for (int i = 1; i < line.Length; i++)
            {
                Vector3 a = Camp.Place(line[i - 1]) + Vector3.down * CampSite.WaterBelow, b = Camp.Place(line[i]) + Vector3.down * CampSite.WaterBelow, p = Side(i - 1), q = Side(i);
                float next = along + Vector3.Distance(a, b);
                water.Quad(a - p, a + p, b + q, b - q, Vector3.up, Vector3.up, Vector3.up, Vector3.up, Vector3.up, new Vector2(0f, along), new Vector2(half * 2f, next));
                along = next;
            }
        }

        /// <summary>Oaks close round the clearing, and a few among the boulders at its way in.</summary>
        private void BuildCampWoods() => OnItsOwn(43, 0, () =>
        {
            foreach (Vector2 p in CampBuilder.Trees)
            {
                Vector2 at = Camp.World(p);
                PlacePlant(new Vector3(at.x, Ground(at.x, at.y), at.y), Next(0.8f, 1.05f), TownTreeMesh.Kind.Oak, collide: true);
                PlacePlant(new Vector3(at.x + 1.3f, Ground(at.x + 1.3f, at.y - 0.8f), at.y - 0.8f), Next(0.8f, 1.1f), TownTreeMesh.Kind.Bush, collide: false);
            }

            for (int i = 0; i < 90; i++)
            {
                float a = i * 2.39996f, r = Mathf.Lerp(CampSite.Radius + 5f, 62f, Mathf.Pow((i + 0.5f) / 90f, 0.8f)) + Next(-2.5f, 2.5f);
                Vector2 at = Camp.Centre + new Vector2(Mathf.Cos(a), Mathf.Sin(a)) * r;
                if (Camp.IsClear(at.x, at.y) || MedievalTownLayout.RoadGap(at.x, at.y) < 2f || MedievalTownLayout.RiverDistance(at.x, at.y) < 14f)
                {
                    continue;
                }

                var foot = new Vector3(at.x, Ground(at.x, at.y), at.y);
                bool bush = i % 5 == 4;
                PlacePlant(foot, bush ? Next(0.9f, 1.4f) : Next(1f, 1.55f), bush ? TownTreeMesh.Kind.Bush : i % 2 == 0 ? TownTreeMesh.Kind.Oak : TownTreeMesh.Kind.TallOak, collide: MedievalTownLayout.Walkable(at.x, at.y) > -2f);
            }
        });
    }
}
