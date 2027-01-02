using System.Collections;
using System.Linq;
using MedievalCombat.AI;
using MedievalCombat.App;
using MedievalCombat.Arena;
using MedievalCombat.Combat;
using MedievalCombat.Environment;
using MedievalCombat.Invasions;
using NUnit.Framework;
using NUnit.Framework.Interfaces;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;

namespace MedievalCombat.Tests
{
    /// <summary>The generated Roman colosseum: plan numbers, statues, and that it holds the duel in.</summary>
    public class ColosseumTests
    {
        private const string DuelPath = "Assets/_Project/Scenes/Duel_Colosseum.unity";

        private WeatherKind _savedWeather;
        private bool _savedRandom;
        /// <summary>The scene is not as it was: whoever needs it next has it loaded anew.</summary>
        private bool _spoilt;

        [SetUp]
        public void ClearWeather()
        {
            _savedWeather = WeatherSettings.Selected;
            _savedRandom = WeatherSettings.Random;
            WeatherSettings.Selected = WeatherKind.Clear; // rain and snow lay the dust
        }

        [TearDown]
        public void RestoreWeather()
        {
            WeatherSettings.Selected = _savedWeather;
            WeatherSettings.Random = _savedRandom;
        }

        [UnityTest]
        public IEnumerator Duel_ColosseumHasMarbleStatuesAndHoldsTheFightIn()
        {
            yield return Arena();
            Colosseum colosseum = Object.FindAnyObjectByType<Colosseum>();
            Assert.That(colosseum, Is.Not.Null);

            Assert.That(colosseum.Statues.Count, Is.EqualTo(4), "two by the Imperial box, two at the main gate");
            foreach (Transform statue in colosseum.Statues)
            {
                Mesh mesh = statue.GetComponent<MeshFilter>().sharedMesh;
                Assert.That(mesh, Is.Not.Null);
                Assert.That(mesh.vertexCount, Is.GreaterThan(1000), "the reference figures, not a placeholder");
                Assert.That(statue.GetComponent<MeshRenderer>().sharedMaterial.name, Is.EqualTo("M_Marble"));
                Assert.That(statue.GetComponent<MeshRenderer>().bounds.size.y, Is.GreaterThan(2.2f), "heroic size");
            }

            Assert.That(colosseum.Generated.childCount, Is.GreaterThan(15));

            // No 2D paper cutouts: the public on the benches is 3D figures, wired by the scene. Dust over the sand.
            Assert.That(colosseum.Generated.Find("Crowd"), Is.Null, "no 2D cutout crowd");
            Transform seated = colosseum.Generated.Find("Public");
            Assert.That(seated, Is.Not.Null, "a public on the benches");
            Assert.That(seated.GetComponentsInChildren<MeshRenderer>().All(r => r.sharedMaterial != null && r.GetComponent<MeshFilter>().sharedMesh != null), Is.True);
            Assert.That(seated.GetComponentsInChildren<MeshRenderer>(), Is.Not.Empty, "the scene knows the figures to seat");
            ParticleSystem dust = colosseum.GetComponentsInChildren<ParticleSystem>().FirstOrDefault(p => p.name == "Dust");
            Assert.That(dust, Is.Not.Null, "dust over the sand");
            Assert.That(dust.isPlaying, Is.True);

            // Sand underfoot, a wall all round.
            Assert.That(Physics.Raycast(new Vector3(3f, 5f, 2f), Vector3.down, out RaycastHit floor, 10f), Is.True);
            Assert.That(floor.point.y, Is.EqualTo(0f).Within(0.01f));
            Assert.That(Surface.Of(floor.collider), Is.EqualTo(SurfaceKind.Dirt));
            for (int i = 0; i < 24; i++)
            {
                float angle = i * Mathf.PI * 2f / 24f;
                var direction = new Vector3(Mathf.Cos(angle), 0f, Mathf.Sin(angle));
                // Nearest colosseum surface along the ray (the fighters stand in the way along Z).
                float nearest = Physics.RaycastAll(new Vector3(0f, 1.2f, 0f), direction, 40f, ~0, QueryTriggerInteraction.Ignore)
                    .Where(h => h.collider.transform.IsChildOf(colosseum.transform))
                    .Select(h => h.distance).DefaultIfEmpty(float.PositiveInfinity).Min();
                Assert.That(nearest, Is.LessThan(ColosseumLayout.ArenaA + 4f), $"wall, door or bar at {i * 15}°");
                Assert.That(nearest, Is.GreaterThan(ColosseumLayout.ArenaB - 0.5f), $"wall at {i * 15}°");
            }

            // Rebuilding replaces, never stacks.
            colosseum.Rebuild();
            yield return null;
            Assert.That(colosseum.transform.childCount, Is.EqualTo(1));
            Assert.That(colosseum.Statues.Count, Is.EqualTo(4));

            // Real 3D spectators baked into the instanced pool (zero runtime Animators / SkinnedMeshRenderers).
            Assert.That(colosseum.SpectatorPool, Is.Not.Null, "real 3D spectator pool");
            Assert.That(colosseum.SpectatorPool.Count, Is.InRange(40, 110), "the ones close enough to be seen moving");
            Assert.That(colosseum.SpectatorPool.GetComponentsInChildren<Animator>(true).Length, Is.EqualTo(0), "no runtime Animators");
            Assert.That(colosseum.SpectatorPool.GetComponentsInChildren<SkinnedMeshRenderer>(true).Length, Is.EqualTo(0), "no runtime SkinnedMeshRenderers");
            MeshRenderer firstSpec = colosseum.SpectatorPool.GetComponentInChildren<MeshRenderer>();
            Assert.That(firstSpec, Is.Not.Null);
            Assert.That(firstSpec.bounds.size.y, Is.InRange(1.2f, 2.3f), "human-sized baked spectator");

            // Podium stairs climb smoothly (< 45° slope) from sand to terrace, and radial aisles climb the stands.
            (float footDeg, float topDeg, float landDeg) = ColosseumLayout.PodiumStairs[0];
            Vector3 midStair = ColosseumLayout.Point(((footDeg + topDeg) * 0.5f) * Mathf.Deg2Rad, -ColosseumLayout.PodiumStairWidth * 0.5f, 4f);
            Assert.That(Physics.Raycast(midStair, Vector3.down, out RaycastHit stairHit, 6f), Is.True, "podium stair collider");
            Assert.That(stairHit.point.y, Is.InRange(0.6f, ColosseumLayout.PodiumHeight), "mid-stair height");
            Assert.That(Vector3.Angle(stairHit.normal, Vector3.up), Is.LessThan(40f), "walkable stair slope");

            Vector3 landProbe = ColosseumLayout.Point(((topDeg + landDeg) * 0.5f) * Mathf.Deg2Rad, -0.5f, 5f);
            Assert.That(Physics.Raycast(landProbe, Vector3.down, out RaycastHit landHit, 5f), Is.True, "stair top landing");
            Assert.That(landHit.point.y, Is.EqualTo(ColosseumLayout.PodiumHeight).Within(0.08f));

            // Opening gates opens the vaulted exit tunnel cleanly to the walkable city.
            colosseum.SetGatesOpen(true);
            yield return null;
            float tunnelRad = ColosseumLayout.ExitTunnelDegrees[0] * Mathf.Deg2Rad;
            Vector3 tunnelStart = ColosseumLayout.Point(tunnelRad, -1f, 1.2f);
            Vector3 tunnelDir = ColosseumLayout.Normal(tunnelRad);
            bool blocked = Physics.Raycast(tunnelStart, tunnelDir, out RaycastHit tunnelHit, ColosseumLayout.OuterD + 2f, ~0, QueryTriggerInteraction.Ignore)
                && tunnelHit.collider.transform.IsChildOf(colosseum.transform);
            Assert.That(blocked, Is.False, "open exit tunnel should be unobstructed all the way outside");

            Vector3 exteriorSpot = ColosseumLayout.Point(tunnelRad, ColosseumLayout.OuterD + 24f, 15f);
            Assert.That(Physics.Raycast(exteriorSpot, Vector3.down, out RaycastHit extHit, 25f), Is.True, "walkable exterior ground");
            Assert.That(extHit.point.y, Is.EqualTo(RomanCityLayout.Height(exteriorSpot.x, exteriorSpot.z)).Within(0.5f));
            colosseum.BarTheTunnels(); // building it anew has taken the bars away
        }

        [UnityTest]
        public IEnumerator City_IsDrawnAndMovesOnlyForWhoeverCanSeeIt()
        {
            yield return Arena();
            Colosseum colosseum = Object.FindAnyObjectByType<Colosseum>();
            colosseum.FinishCity();
            RomanCityView city = colosseum.City;
            Renderer bench = colosseum.Generated.Find("Public").GetComponentInChildren<MeshRenderer>(true);
            city.Look(new Vector3(5f, 1.7f, 0f), Vector3.forward);
            (int fine, int plain, int hidden) = city.Count();
            Assert.That(hidden, Is.GreaterThan(0), "there is a city to hide");
            Assert.That(fine + plain, Is.EqualTo(0), "from the sand the city is not drawn");
            Assert.That(city.CityMoves, Is.False, "nor does it move");
            Assert.That(bench.enabled, Is.True);
            city.Look(ColosseumLayout.Point(Mathf.PI * 1.5f, 60f, 1.7f), Vector3.left);
            Assert.That(city.Count().hidden, Is.EqualTo(0), "out in the city it is all there");
            Assert.That(city.CityMoves, Is.True);
            Assert.That(city.ArenaMoves, Is.False, "and the public rests");
            Assert.That(bench.enabled, Is.False);
            city.Look(ColosseumLayout.Point(1f, ColosseumLayout.GalleryEndD - 1f, ColosseumLayout.GalleryY + 1.7f), ColosseumLayout.Normal(1f));
            Assert.That(city.CityMoves && city.ArenaMoves && bench.enabled, Is.True, "both, from the windows of the gallery");
            Assert.That(city.Count().hidden, Is.EqualTo(0));
            fine = city.Count().fine;
            FarSight.Open(70f, 16f / 9f);
            city.Look(ColosseumLayout.Point(1f, ColosseumLayout.GalleryEndD - 1f, ColosseumLayout.GalleryY + 1.7f), ColosseumLayout.Normal(1f));
            Assert.That(city.Count().fine, Is.GreaterThan(fine), "houses farther off are fine too for whoever looks far over his bow");
        }

        [UnityTest]
        public IEnumerator Public_AroundThePlayerArePeopleAndGoBackIntoTheCrowd()
        {
            yield return Arena();
            ColosseumNearPublic near = Object.FindAnyObjectByType<Colosseum>().NearPublic;
            Vector3 among = ColosseumLayout.Point(3.6f, 12f, ColosseumLayout.PodiumHeight + 6.5f);
            near.Look(among, true);
            Assert.That(near.Count, Is.GreaterThan(0), "someone sits there");
            for (int frame = 0; frame < 2; frame++) // or they take turns from frame to frame
            {
                near.Folk.Advance(1f / 60f, among, ColosseumLayout.Normal(3.6f));
                Assert.That(near.Folk.Whole, Is.GreaterThan(0), "the nearest is a whole model");
            }

            near.Look(among, false);
            Assert.That(near.Count, Is.EqualTo(0));

            var sand = new Vector3(0f, 1.7f, 0f);
            Vector3 aim = (among - sand).normalized;
            near.Look(sand, true, aim);
            Assert.That(near.Count, Is.EqualTo(0), "from the middle of the sand nobody is near");
            FarSight.Open(70f, 16f / 9f);
            near.Look(sand, true, aim);
            Assert.That(near.Count, Is.GreaterThan(0), "but whoever he looks at over his bow comes out");
        }

        [UnityTest]
        public IEnumerator Country_BearsWhoeverGoesOutAllOverItAndMountsCrossTheRiverByTheBridge()
        {
            yield return Arena();
            Colosseum colosseum = Object.FindAnyObjectByType<Colosseum>();
            Assume.That(colosseum.CountryOpen, Is.True, "nobody storms the city");
            colosseum.FinishCity();
            yield return null;
            int land = 0;
            foreach (float far in new[] { 168f, 190f, 420f, 700f })
            {
                for (int i = 0; i < 12; i++)
                {
                    Vector3 at = ColosseumLayout.Point(i * Mathf.PI / 6f, far);
                    Assert.That(Physics.Raycast(at + Vector3.up * 200f, Vector3.down, out RaycastHit ground, 230f), Is.True, $"no ground {far} m out at {i * 30} degrees");
                    if (Mathf.Abs(ground.point.y - RomanCityLayout.Height(at.x, at.z)) < 0.5f) // and no roof, tree or boulder
                    {
                        land++;
                        Assert.That(Surface.Of(ground.collider), Is.EqualTo(SurfaceKind.Dirt), $"hoofs ring as on stone {far} m out at {i * 30} degrees");
                    }
                }
            }

            Assert.That(land, Is.GreaterThan(24), "most of it is open land");
            (Vector2 middle, Vector2 way) = RomanCityLayout.Crossing;
            SurfaceKind Under(Vector3 at) => Physics.Raycast(at + Vector3.up * 8f, Vector3.down, out RaycastHit hit, 20f) ? Surface.Of(hit.collider) : default;
            Vector2 road = RomanCityLayout.Roads[0][3];
            Assert.That(Under(new Vector3(road.x, RomanCityLayout.Height(road.x, road.y), road.y)), Is.EqualTo(SurfaceKind.Dirt), "the roads are of earth");
            Assert.That(Under(ColosseumLayout.Point(RomanCityLayout.MainStreets[0].Theta, 130f)), Is.EqualTo(SurfaceKind.Stone), "the streets are paved");
            Assert.That(Under(new Vector3(middle.x, 0f, middle.y)), Is.EqualTo(SurfaceKind.Stone), "the bridge is of stone");
            Vector3 On(float along, float aside)
            {
                Vector2 p = middle + way * along + new Vector2(way.y, -way.x) * aside;
                return new Vector3(p.x, RomanCityLayout.Height(p.x, p.y), p.y);
            }

            yield return NavGround.Prepare(new Bounds(On(0f, 0f), new Vector3(200f, 60f, 200f)), ducking: true);
            Vector3 near = On(-50f, 0f), over = On(50f, 0f);
            Assert.That(NavGround.Current.IsReachable(near, over, riding: true), Is.True, "over the bridge");
            Assert.That(NavGround.Current.IsStraight(On(-45f, 25f), On(45f, 25f), riding: true, out _), Is.False, "no horse goes into the water beside it");
            NavGround.Clear();
        }

        [UnityTest]
        public IEnumerator Roads_BringRidersFromTheCountryToThePlazaAndTheSand()
        {
            yield return Arena();
            Colosseum colosseum = Object.FindAnyObjectByType<Colosseum>();
            _spoilt = true; // the roads cannot be closed again
            colosseum.OpenTheRoads();
            colosseum.FinishCity();
            yield return null; // the old colliders are gone
            yield return NavGround.Prepare(InvasionRoads.Ground, grain: 0.19f, ducking: true, onFoot: colosseum.SeatSlopes);
            for (int gate = 0; gate < InvasionRoads.All.Count; gate++)
            {
                (Vector3 start, _) = InvasionRoads.From(gate, InvasionRoads.Length - 10f);
                Assert.That(Physics.Raycast(start + Vector3.up * 5f, Vector3.down, out RaycastHit land, 10f), Is.True, $"the country before gate {gate} bears him");
                Assert.That(land.point.y, Is.EqualTo(start.y).Within(1f));
                foreach (Vector3 goal in new[] { ColosseumLayout.Point(RomanCityLayout.MainStreets[gate].Theta, 46f), Vector3.zero })
                {
                    Assert.That(NavGround.Current.IsReachable(land.point, goal, riding: true), Is.True, $"from gate {gate} to {goal}");
                }
            }

            // From the plaza through an arch into the corridor, half way round it, and by every way to the sand; and the arch behind the Imperial box is blind.
            Vector3 plaza = ColosseumLayout.Point(Mathf.PI * 1.25f, ColosseumLayout.OuterD + 6f), behindTheBox = ColosseumLayout.Point(Mathf.PI * 0.5f, (Colosseum.RingIn + Colosseum.RingOut) * 0.5f);
            Assert.That(NavGround.Current.TryPlace(behindTheBox, false, out Vector3 corridor, 1f), Is.True, "there is a corridor");
            Assert.That(NavGround.Current.IsReachable(plaza, corridor, riding: false), Is.True, "and it can be walked into");
            foreach (float degrees in Colosseum.WaysToTheSand)
            {
                Vector3 from = ColosseumLayout.Point(degrees * Mathf.Deg2Rad, Colosseum.RingIn + 1f), to = ColosseumLayout.Point(degrees * Mathf.Deg2Rad, -2f);
                Assert.That(NavGround.Current.IsStraight(from, to, riding: false, out Vector3 until), Is.True, $"the way at {degrees} degrees ends at {until}");
            }

            foreach ((int tier, float degrees) in Colosseum.Stairways)
            {
                (float d, float y) = Colosseum.FootOfTier(tier);
                float theta = degrees * Mathf.Deg2Rad;
                Vector3 below = ColosseumLayout.Point(theta, (tier == 0 ? Colosseum.InnerRingIn : Colosseum.RingIn) + 1f), behind = ColosseumLayout.Point(theta, d + 1f, y), before = ColosseumLayout.Point(theta, d - 1f, y);
                Assert.That(NavGround.Current.IsStraight(below, behind, riding: false, out Vector3 until), Is.True, $"the stairs to the doorway at {degrees} degrees of tier {tier} end at {until}");
                Assert.That(NavGround.Current.IsStraight(behind, before, riding: false, out _), Is.True, "and the doorway is open");
            }

            for (int gate = 0; gate < InvasionRoads.All.Count; gate++)
            {
                Vector3 street = ColosseumLayout.Point(RomanCityLayout.MainStreets[gate].Theta, 140f);
                foreach ((Vector3 at, _) in Colosseum.InTheGatehouse(gate).Concat(Colosseum.OnTheGatehouse(gate)))
                {
                    Assert.That(NavGround.Current.TryPlace(at, false, out Vector3 stand, 0.8f), Is.True, $"no room at {at} over gate {gate}");
                    Assert.That(NavGround.Current.IsReachable(street, stand, riding: false), Is.True, $"no way up to {stand} over gate {gate}");
                }

                foreach (float side in new[] { 1f, -1f })
                {
                    (Vector3 foot, Vector3 top) = Colosseum.StairsToTheRoof(gate, side);
                    Assert.That(NavGround.Current.IsReachable(street, foot, riding: false), Is.True, $"no door to the stairs on side {side} of gate {gate}");
                    Assert.That(NavGround.Current.IsStraight(foot, top, riding: false, out Vector3 until), Is.True, $"the stairs on side {side} to the roof of gate {gate} end at {until}");
                }

                for (int flank = 0; InvasionRoads.HasField(gate) && flank < Escalade.Flanks; flank++)
                {
                    foreach (float metres in new[] { 4f, 60f, 118f }) // before the wall, on the way, and where the last of them start
                    {
                        (Vector3 at, Vector3 facing) gap = Colosseum.BesideGate(gate, flank, Escalade.Gaps[Escalade.Gaps.Length - 1]);
                        Vector3 place = Colosseum.FootOfTheWall(gap) + gap.facing * metres;
                        Assert.That(Physics.Raycast(place + Vector3.up * 30f, Vector3.down, out RaycastHit land, 60f), Is.True, $"the field before gate {gate} bears him");
                        Assert.That(NavGround.Current.IsReachable(land.point, ColosseumLayout.Point(RomanCityLayout.MainStreets[gate].Theta, 46f), riding: false), Is.True, $"from {metres} m before the wall on flank {flank} of gate {gate}");
                    }
                }
            }
        }

        /// <summary>
        /// Loaded once for all who need it. Whoever rebuilds the arena leaves it as it was, with its gates open and its
        /// tunnels barred; the two fighters stand still, so that nobody falls meanwhile.
        /// </summary>
        private static IEnumerator Arena()
        {
            if (!SceneManager.GetSceneByPath(DuelPath).isLoaded)
            {
#if UNITY_EDITOR
                yield return UnityEditor.SceneManagement.EditorSceneManager.LoadSceneAsyncInPlayMode(DuelPath,
                    new LoadSceneParameters(LoadSceneMode.Additive));
#else
                Assert.Ignore("needs the editor to load the scene by path");
#endif
                foreach (DuelistBrain brain in Object.FindObjectsByType<DuelistBrain>())
                {
                    brain.enabled = false;
                }
            }

            yield return null;
        }

        [UnityTearDown]
        public IEnumerator TearDown()
        {
            FarSight.Close();
            NavGround.Clear();
            Scene scene = SceneManager.GetSceneByPath(DuelPath);
            if (scene.isLoaded && (_spoilt || TestContext.CurrentContext.Result.Outcome.Status == TestStatus.Failed))
            {
                yield return SceneManager.UnloadSceneAsync(scene);
            }

            _spoilt = false;
        }

        [OneTimeTearDown]
        public void LeaveTheScene()
        {
            Scene scene = SceneManager.GetSceneByPath(DuelPath);
            if (!scene.isLoaded)
            {
                return;
            }

            foreach (GameObject root in scene.GetRootGameObjects())
            {
                root.SetActive(false); // it takes some frames to unload, and must not stand in the way of the next suite
            }

            SceneManager.UnloadSceneAsync(scene);
        }
    }
}
