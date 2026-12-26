using MedievalCombat.Climbing;
using MedievalCombat.Combat;
using UnityEngine;
using L = MedievalCombat.Arena.TownLayout;
using Random = System.Random;

namespace MedievalCombat.Arena
{
    public sealed partial class VikingTown
    {
        private static CampSite Camp => CampSite.Viking;

        /// <summary>The bandits' camp in the snow, far out in the woods to the north-west; the brook beside it is frozen.</summary>
        private void BuildCamp()
        {
            Random common = _random;
            _random = new Random(seed + 41); // the town does not change with it
            At(Camp.Position, Camp.Rotation);
            new CampBuilder(Tools(), closedToTheWest: true).Build();
            Vector2 sign = Camp.Sign.At;
            At(new Vector3(sign.x, L.Height(sign.x, sign.y), sign.y), Quaternion.Euler(0f, Camp.Sign.Yaw, 0f));
            CampSign.Build(Tools());
            BuildFrozenBrook();

            var grove = NewGrove();
            foreach (Vector2 p in CampBuilder.Trees)
            {
                Vector2 at = Camp.World(p);
                var foot = new Vector3(at.x, L.Height(at.x, at.y) - 0.25f, at.y);
                float height = Next(8f, 12f);
                grove.Add(foot, height, Next(0f, 360f));
                _place = Matrix4x4.Translate(foot);
                Solid().Log(Vector3.zero, Vector3.up * 5f, height * 0.017f, height * 0.013f, 6, Plain);
            }

            ShowGrove("Camp's grove", grove, _generated);
            _random = common;
        }

        private CampTools Tools() =>
            new CampTools
            {
                Mesh = stuff => Mesh(stuff switch
                {
                    CampStuff.Round => Part.Bark,
                    CampStuff.Planks => Part.Planks,
                    CampStuff.Rock => Part.Rock,
                    CampStuff.Iron => Part.Iron,
                    CampStuff.Straw => Part.Thatch,
                    CampStuff.Fur => Part.Thatch,
                    CampStuff.Snow => Part.Snow,
                    _ => Part.Wool,
                }),
                Within = (at, turned, build) =>
                {
                    Matrix4x4 place = _place;
                    _place = place * Matrix4x4.TRS(at, turned, Vector3.one);
                    build();
                    _place = place;
                },
                Solid = (min, max, stone) => Solid(stone ? SurfaceKind.Stone : SurfaceKind.Wood).Box(min, max, Plain),
                Next = Next,
                Dye = TownMesh.Paint,
                Fire = (at, radius, reach) => Fire(_place.MultiplyPoint3x4(at), radius, reach > 0f, reach),
                Smoke = at => Smoke(_place.MultiplyPoint3x4(at), 0.9f),
                Ladder = plan =>
                {
                    foreach (float side in new[] { -1f, 1f })
                    {
                        Vector3 pole = Vector3.right * (side * Ladder.HalfWidth);
                        Mesh(Part.Bark).Log(plan.On(-0.1f) + pole, plan.On(plan.Deck + 0.08f) + pole, 0.045f, 0.04f, 7, Tone(1f));
                    }

                    RaiseLadder(plan);
                },
                Barrel = Barrel,
                Sack = Sack,
                Crate = (at, yaw, wide, tall) => Crate(at, yaw, wide, tall, wide * 0.9f),
                Stand = (_, _, _, _) => { },
                BothSides = true,
                Snow = true,
                Northern = true,
                Canvas = new Color(0.86f, 0.77f, 0.62f),
                Blanket = new Color(0.42f, 0.27f, 0.17f),
            };

        private void BuildFrozenBrook()
        {
            Vector2[] line = CampSite.Stream;
            const float half = CampSite.StreamHalf + 1.5f;
            Vector3 Side(int i)
            {
                Vector2 way = (line[Mathf.Min(i + 1, line.Length - 1)] - line[Mathf.Max(i - 1, 0)]).normalized;
                return new Vector3(way.y, 0f, -way.x) * half;
            }

            for (int i = 1; i < line.Length; i++)
            {
                At(Camp.Position + Vector3.down * CampSite.WaterBelow, Camp.Rotation); // with the cell of the camp
                var a = new Vector3(line[i - 1].x, 0f, line[i - 1].y);
                var b = new Vector3(line[i].x, 0f, line[i].y);
                Vector3 p = Side(i - 1), q = Side(i);
                Mesh(Part.Ice).Sheet(a - p, a + p, b + q, b - q, Tone(1f, 0.04f, 0.4f));
                Solid(SurfaceKind.Stone).Quad(a - p, b - q, b + q, a + p, Plain);
            }
        }
    }
}
