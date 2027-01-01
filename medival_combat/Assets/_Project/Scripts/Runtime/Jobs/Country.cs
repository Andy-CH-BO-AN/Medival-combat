using System.Collections;
using System.Linq;
using MedievalCombat.AI;
using MedievalCombat.App;
using MedievalCombat.Arena;
using MedievalCombat.Battles;
using MedievalCombat.Modes;
using MedievalCombat.Raids;
using UnityEngine;

namespace MedievalCombat.Jobs
{
    /// <summary>
    /// A place with the land all about it, for what begins in its square and leads far outside: where one sets out,
    /// how high the land lies, and how the ways through it become known. There is one for each <see cref="DuelField"/>.
    /// </summary>
    public sealed class Country
    {
        /// <summary>A place named on the map is looked for this far about (m): a tree or a rock may stand on it.</summary>
        private const float About = 14f;

        public DuelField Field { get; private set; }
        /// <summary>What the place is called when somebody says where he goes from.</summary>
        public string Name { get; private set; }
        /// <summary>The scene whose people set out from here (<see cref="Bouts.MenOf"/>).</summary>
        public string Town { get; private set; }
        /// <summary>The middle of the first rank of those who set out, and the way they look; X and Z.</summary>
        public Vector2 Square { get; private set; }
        public Vector2 Facing { get; private set; }
        /// <summary>A long way round outside and back, corner by corner; the square is not among them.</summary>
        public Vector2[] Round { get; private set; }
        /// <summary>The gates of the place; none where there is no wall.</summary>
        public Vector2[] Gates { get; private set; } = System.Array.Empty<Vector2>();

        private System.Func<float, float, float> _height;
        private Bounds _bounds;

        /// <summary>Outside the gate, out at the edge, from there across the country, and in by another gate. All of it can be ridden.</summary>
        private static readonly Country[] All =
        {
            new Country
            {
                Field = DuelField.MedievalTown, Name = "小鎮", Town = GameScenes.TownExplore, Square = Vector2.zero, Facing = new Vector2(-0.4f, -1f).normalized,
                Round = new[] { new Vector2(-62f, -92f), new Vector2(-150f, -152f), new Vector2(-95.5f, -172f), new Vector2(0f, -165f), new Vector2(108f, -118f), new Vector2(46f, -88f) },
                Gates = MedievalTownLayout.Gates.Select(gate => Flat(MedievalTownLayout.PalisadePoint(gate.AngleDeg * Mathf.Deg2Rad))).ToArray(),
                _height = MedievalTownLayout.TerrainHeight,
            },
            new Country
            {
                Field = DuelField.VikingTown, Name = "維京城鎮", Town = GameScenes.ExploreVikingTown, Square = Vector2.zero, Facing = Vector2.left,
                Round = new[] { new Vector2(-150f, -2f), new Vector2(-137f, 36f), new Vector2(-171f, 146f), new Vector2(-202f, 178.5f), new Vector2(-106f, 119f), new Vector2(-32f, 118f) },
                Gates = TownLayout.Gates, _height = TownLayout.Height,
            },
            new Country
            {
                Field = DuelField.Fortress, Name = "堡壘", Town = GameScenes.ExploreFortress, Square = Vector2.zero, Facing = Flat(FortressLayout.MainGate.Position).normalized,
                Gates = FortressLayout.Gates.Select(gate => Flat(gate.Position)).ToArray(),
                Round = RoundTheFortress(), _bounds = BattleGround.Of(DuelField.Fortress),
            },
            new Country
            {
                Field = DuelField.Grassland, Name = "草地", Town = GameScenes.TownExplore, Square = new Vector2(0f, -30f), Facing = Vector2.up,
                Round = new[] { new Vector2(20f, 145f), new Vector2(125f, 75f), new Vector2(140f, -50f), new Vector2(30f, -145f), new Vector2(-110f, -95f), new Vector2(-145f, 20f) },
                _height = GrasslandLayout.Height, _bounds = BattleGround.Of(DuelField.Grassland),
            },
            new Country
            {
                Field = DuelField.Colosseum, Name = "羅馬城", Town = GameScenes.MainMenu, Square = InRome(48f), Facing = (InRome(100f) - InRome(48f)).normalized,
                // Out by the north-eastern gate, 600 metres from the arena, and home by the south-eastern one.
                Round = new[] { RomanCityLayout.Roads[0][2], RomanCityLayout.Roads[0][4], new Vector2(590f, 60f), RomanCityLayout.Roads[4][4], RomanCityLayout.Roads[4][2] },
                Gates = RomanCityLayout.MainStreets.Select(street => Flat(ColosseumLayout.Point(street.Theta, RomanCityLayout.WallD))).ToArray(),
                _height = RomanCityLayout.Height, _bounds = RomanCityLayout.Country,
            },
        };

        public static Country Of(DuelField field) => All.First(one => one.Field == field);

        private static Vector2 Flat(Vector3 v) => new Vector2(v.x, v.z);

        /// <summary>So far out in the street that leads to the north-eastern gate, the broadest.</summary>
        private static Vector2 InRome(float metres) => Flat(ColosseumLayout.Point(RomanCityLayout.MainStreets[0].Theta, metres));

        /// <summary>Over the bridge of the main gate, all the way round outside the ditch, and in again at the eastern one.</summary>
        private static Vector2[] RoundTheFortress()
        {
            const float far = 100f;
            const int legs = 4;
            Vector2 main = Flat(FortressLayout.MainGate.Position), east = Flat(FortressLayout.EastGate.Position);
            float from = Mathf.Atan2(main.y, main.x), turn = Mathf.DeltaAngle(from * Mathf.Rad2Deg, Mathf.Atan2(east.y, east.x) * Mathf.Rad2Deg) * Mathf.Deg2Rad;
            turn -= Mathf.Sign(turn) * 2f * Mathf.PI; // the long way
            return Enumerable.Range(0, legs + 1).Select(i => from + turn * i / legs).Select(a => new Vector2(Mathf.Cos(a), Mathf.Sin(a)) * far)
                .Append(Flat(FortressLayout.EastGate.Out(24f))).ToArray();
        }

        /// <summary>In the lie of the land, whatever stands there.</summary>
        public Vector3 On(Vector2 p) => _height != null ? new Vector3(p.x, _height(p.x, p.y), p.y) : BattleGround.Above(new Vector3(p.x, 0f, p.y));

        /// <summary>Near there somebody can stand (or sit in the saddle) who comes from the square. False if there is no such place.</summary>
        public bool TryPlace(NavGround ground, Vector2 p, bool riding, out Vector3 place)
        {
            Vector3 home = On(Square);
            place = On(p);
            return ground.TryPlace(place, riding, out place, About) && ground.TryPlace(home, riding, out home, About) && ground.IsReachable(home, place, riding);
        }

        /// <summary>Finds out where one can walk and ride: all over the land, not only where a battle would be.</summary>
        public IEnumerator Learn()
        {
            var raids = Object.FindAnyObjectByType<TownRaids>();
            if (raids != null && raids.isActiveAndEnabled)
            {
                while (NavGround.Current == null)
                {
                    yield return null; // whoever falls upon the town finds it out by himself
                }

                yield break;
            }

            bool rome = Field == DuelField.Colosseum;
            yield return NavGround.Prepare(_bounds, grain: rome ? 0.19f : 0f, ducking: rome);
        }
    }
}
