using System.Collections;
using System.Linq;
using MedievalCombat.AI;
using MedievalCombat.App;
using MedievalCombat.Arena;
using MedievalCombat.Characters;
using MedievalCombat.Combat;
using MedievalCombat.Environment;
using MedievalCombat.Jobs;
using MedievalCombat.Modes;
using MedievalCombat.Mounts;
using NUnit.Framework;
using NUnit.Framework.Interfaces;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;

namespace MedievalCombat.Tests
{
    /// <summary>The fortress: its barracks and its keep are walked through on the player's own feet, and it can be fought in.</summary>
    public class FortressTests
    {
        private const string DuelPath = "Assets/_Project/Scenes/Duel_Fortress.unity";
        private const string ExplorePath = "Assets/_Project/Scenes/Explore_Fortress.unity";

        private string _loaded;
        /// <summary>Where the player is when the explore scene begins.</summary>
        private Vector3 _start;
        private WeatherKind _savedWeather;
        private bool _savedRandom;

        [SetUp]
        public void SetUp()
        {
            _savedWeather = WeatherSettings.Selected;
            _savedRandom = WeatherSettings.Random;
            WeatherSettings.Selected = WeatherKind.Clear;
            TestClock.Fast();
        }

        [UnityTearDown]
        public IEnumerator TearDown()
        {
            GamePause.Reset();
            TestClock.Restore();
            WeatherSettings.Selected = _savedWeather;
            WeatherSettings.Random = _savedRandom;
            ShowGarrison(true);
            if (_loaded == null && TestContext.CurrentContext.Result.Outcome.Status == TestStatus.Failed)
            {
                _loaded = ExplorePath; // whoever comes next does not find it as this one left it
            }

            yield return Unload(_loaded);
            _loaded = null;
        }

        private static IEnumerator Unload(string path)
        {
            Scene scene = SceneManager.GetSceneByPath(path);
            if (scene.isLoaded)
            {
                yield return SceneManager.UnloadSceneAsync(scene);
            }
        }

        [OneTimeTearDown]
        public void LeaveTheScene()
        {
            Scene scene = SceneManager.GetSceneByPath(ExplorePath);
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

        /// <summary>A hundred guards take many times as long as the one who walks, and he meets none of them. Those in the saddle stay there: switched off they would get down.</summary>
        private static void ShowGarrison(bool shown)
        {
            var fortress = Object.FindAnyObjectByType<Fortress>();
            if (fortress == null)
            {
                return;
            }

            foreach (Transform guard in fortress.Garrison.Where(g => g != null && (!g.TryGetComponent(out MeleeCombatant man) || man.Ride == null)))
            {
                guard.gameObject.SetActive(shown);
            }
        }

        /// <summary>The player where the explore scene begins, with nobody else in the fortress. The test steers him.</summary>
        private FirstPersonMotor Alone()
        {
            ShowGarrison(false);
            FirstPersonMotor player = Object.FindAnyObjectByType<PlayerCombatInput>().GetComponent<FirstPersonMotor>();
            player.GetComponent<PlayerInputReader>().enabled = false;
            player.Teleport(_start, 0f);
            return player;
        }

        /// <summary>About 25 s of play: from the bridge into every barracks, then through the keep's rooms and up both stairs onto its roof.</summary>
        [UnityTest]
        public IEnumerator ThePlayer_WalksIntoTheBarracks_AndThroughTheKeep_UpToTheRoof()
        {
            yield return Explore();
            FirstPersonMotor player = Alone();

            FortressLayout.Gate gate = FortressLayout.MainGate;
            yield return Walk(player, "through the main gate", gate.Out(0f), gate.Out(-6f));

            foreach (FortressLayout.Plot barracks in FortressLayout.Barracks)
            {
                player.Teleport(barracks.ToWorld(0f, 0.1f, -6f), 0f);
                yield return Walk(player, "into the barracks", barracks.ToWorld(0f, 0f, -1.7f), barracks.ToWorld(-1.4f, 0f, -1.4f), barracks.ToWorld(-1.5f, 0f, 0.4f));
                Assert.That(player.transform.position.y, Is.EqualTo(Fortress.BarracksFloor).Within(0.12f), "on its floor");
                Assert.That(Roofed(player), Is.True, "under its roof");
            }

            FortressLayout.Plot keep = FortressLayout.Keep;
            Vector3 In(float x, float z) => keep.ToWorld(x, 0f, z);
            player.Teleport(keep.ToWorld(-1f, 0.1f, -10.5f), 0f);
            yield return Walk(player, "up the steps into the great hall", In(-1f, -8f), In(-1f, -5.4f));
            Assert.That(player.transform.position.y, Is.EqualTo(Fortress.KeepGround).Within(0.12f));
            yield return Walk(player, "to the foot of the stairs", In(4f, -5.4f), In(5.8f, -5.4f), In(7.75f, -5.2f));
            yield return Walk(player, "up to the rooms above", In(7.75f, 3.2f));
            Assert.That(player.transform.position.y, Is.EqualTo(Fortress.KeepUpper).Within(0.12f));
            yield return Walk(player, "into the council room and the bedchamber", In(6f, 3.4f), In(6f, -5.4f), In(3.9f, -5.4f), In(-0.4f, -4.7f), In(-4f, -4.7f));
            Assert.That(Roofed(player), Is.True);
            yield return Walk(player, "back and up onto the roof", In(-0.4f, -4.7f), In(3.9f, -5.4f), In(6f, -5.4f), In(7.75f, -5.2f), In(7.75f, 3.55f), In(4.5f, 3.55f));
            Assert.That(player.transform.position.y, Is.EqualTo(Fortress.KeepRoof).Within(0.12f));
            Assert.That(Roofed(player), Is.False, "out in the open");
        }

        /// <summary>
        /// About 45 s of play: from the yard up two stairs onto the wall-walk and to the top of the square tower,
        /// then up a watchtower and a tower of each gate, whose stairs are all of another size.
        /// </summary>
        [UnityTest]
        public IEnumerator ThePlayer_ClimbsTheTowers_FromTheYard_ToTheirTops()
        {
            yield return Explore();
            FirstPersonMotor player = Alone();
            var fortress = Object.FindAnyObjectByType<Fortress>();

            Vector3[] To(Vector3 near) => fortress.TowerStairs.OrderBy(way => Vector3.Distance(way[0], near)).First();
            Vector3[] square = To(CornerWith(FortressLayout.Tower.Square));

            const float walk = -FortressLayout.WallThick - FortressLayout.WalkWide * 0.5f, stairs = -FortressLayout.WallThick - FortressLayout.WalkWide - 0.68f;
            // The stairs behind the stable, which once stood in their way.
            FortressLayout.Side side = FortressLayout.Sides[3];
            player.Teleport(side.At(4.2f, stairs, 0.1f), 0f);
            yield return Walk(player, "up the stairs behind the stable", side.At(11.4f, stairs), side.At(11.4f, walk));
            Assert.That(player.transform.position.y, Is.EqualTo(FortressLayout.WallTop).Within(0.12f), "on the wall-walk");

            // Up the stairs by the wall west of the square tower.
            side = FortressLayout.Sides[7];
            player.Teleport(side.At(4f, stairs, 0.1f), 0f);
            yield return Walk(player, "up onto the wall-walk", side.At(11.2f, stairs), side.At(11.2f, walk), side.At(side.Length - 1.5f, walk));
            Assert.That(player.transform.position.y, Is.EqualTo(FortressLayout.WallTop).Within(0.12f), "on the wall-walk");

            foreach (Vector3[] way in new[] { square, To(CornerWith(FortressLayout.Tower.Roofed)), To(FortressLayout.MainGate.Position), To(FortressLayout.EastGate.Position) })
            {
                if (way != square)
                {
                    player.Teleport(way[0] + Vector3.up * 0.1f, 0f);
                }

                yield return Walk(player, "up the tower", way);
                Assert.That(player.transform.position.y, Is.EqualTo(way[^1].y).Within(0.12f), "on its top");
                Assert.That(way[^1].y, Is.GreaterThan(FortressLayout.WallTop + 3f), "well above the wall");
            }
        }

        private static Vector3 CornerWith(FortressLayout.Tower tower)
        {
            Vector2 at = FortressLayout.Corners.First(c => c.Tower == tower).At;
            return new Vector3(at.x, FortressLayout.WallTop, at.y);
        }

        [UnityTest]
        public IEnumerator TheHorsesInTheStable_HaveNobodyOnThem_AndCanBeRidden()
        {
            yield return Explore();
            var fortress = Object.FindAnyObjectByType<Fortress>();
            TownVillagerBrain[] armed = fortress.Garrison.Select(t => t.GetComponent<TownVillagerBrain>()).Where(b => b != null && b.IsArmed).ToArray();
            Assert.That(armed.Length, Is.EqualTo(100), "explore fortress has 100 armed guards");
            Assert.That(armed.Count(b => b.GetComponent<MeleeCombatant>().HasBow && b.HoldsPost), Is.EqualTo(48), "48 elevated archers (16 tower + 8 keep roof + 16 wall + 8 gatehouse)");
            Assert.That(armed.Count(b => b.GetComponent<MeleeCombatant>().Ride != null), Is.EqualTo(8), "8 mounted cavalry patrols");
            Assert.That(armed.Count(b => b.name.EndsWith(TownBook.Knight.Look)), Is.EqualTo(1), "the knight watches over the fortress");

            Mount[] freeHorses = Mount.All.Where(h => h.Rider == null).ToArray();
            Assert.That(freeHorses.Length, Is.EqualTo(5), "three in the stable and two in the paddock");
            Assert.That(freeHorses.Count(horse => FortressLayout.Stable.Holds(horse.transform.position)), Is.EqualTo(3), "three in the stable");
            Assert.That(freeHorses.Count(horse => FortressLayout.Paddock.Holds(horse.transform.position)), Is.EqualTo(2), "two in the paddock");

            MeleeCombatant player = Object.FindAnyObjectByType<PlayerCombatInput>().GetComponent<MeleeCombatant>();
            Assert.That(player.Ride, Is.Null);
            Mount horse = freeHorses[0];
            Vector3 beside = horse.transform.position + horse.transform.right * 1.3f;
            player.GetComponent<FirstPersonMotor>().Teleport(beside + Vector3.up * 0.05f, horse.transform.eulerAngles.y);
            yield return null;
            Rider rider = Rider.Of(player);
            Mount found = rider.FindMount();
            Assert.That(freeHorses, Does.Contain(found));
            (Vector3 stall, float yaw) = (found.transform.position, found.transform.eulerAngles.y);
            Assert.That(rider.Mount(found), Is.True);
            yield return new WaitForSeconds(1.2f);
            Assert.That(rider.IsRiding, Is.True);

            foreach (TownVillagerBrain g in armed)
            {
                Vector3 p = g.transform.position;
                Assert.That(p.y, Is.GreaterThan(-0.35f), $"{g.name} fell into the ditch at {p}");
                if (g.HoldsPost)
                {
                    Assert.That(p.y, Is.GreaterThan(FortressLayout.WallTop - 0.2f), $"{g.name} fell off elevated post at {p}");
                }
            }

            Assert.That(rider.TryDismount(), Is.True); // the scene is not his alone
            float down = Time.time + 3f;
            while (player.Ride != null) // he is no longer riding while he swings his leg over
            {
                Assert.That(Time.time, Is.LessThan(down), "he does not get off");
                yield return null;
            }

            found.Motor.Place(stall, yaw); // else it stands in the way of whoever goes up the stairs behind the stable
        }

        [UnityTest]
        public IEnumerator TheDuel_IsFoughtInTheYard_ByTwo_WhileTheGarrisonLooksOn()
        {
            yield return Unload(ExplorePath); // there is only to be one fortress
            yield return Load(DuelPath);
            DuelMatch match = Object.FindAnyObjectByType<DuelMatch>();
            Assert.That(match, Is.Not.Null);
            var fortress = Object.FindAnyObjectByType<Fortress>();
            Transform weaponProps = fortress.Generated.Find("WeaponProps");
            Assert.That(weaponProps, Is.Not.Null, "real weapon and shield models placed in fortress");
            Assert.That(weaponProps.GetComponentsInChildren<MeshFilter>().Count(mf => mf.sharedMesh != null), Is.GreaterThan(30), "fortress racks, walls, smithy and targets use real weapon models");
            Assert.That(fortress.Garrison.Count, Is.EqualTo(20), "duel fortress keeps the 16-guard + 4-servant garrison");
            MeleeCombatant[] fighters = Object.FindObjectsByType<MeleeCombatant>().Where(f => !f.transform.IsChildOf(fortress.transform)).ToArray();
            Assert.That(fighters.Length, Is.EqualTo(2));
            foreach (MeleeCombatant fighter in fighters)
            {
                Vector3 p = fighter.transform.position;
                Assert.That(new Vector2(p.x, p.z).magnitude, Is.LessThan(FortressLayout.YardRadius));
                Assert.That(p.y, Is.EqualTo(fortress.GroundHeight(p)).Within(0.25f), fighter.name + " stands on the ground");
            }

            Vector3 chest = Vector3.up * 1.2f;
            Assert.That(Physics.Linecast(new Vector3(0f, 0f, -7.5f) + chest, new Vector3(0f, 0f, 7.5f) + chest, out RaycastHit between, ~0, QueryTriggerInteraction.Ignore)
                && between.collider.GetComponentInParent<MeleeCombatant>() == null, Is.False, "nothing stands between them");
        }

        private static bool Roofed(Component player) =>
            Physics.Raycast(player.transform.position + Vector3.up * 1.9f, Vector3.up, 12f, ~0, QueryTriggerInteraction.Ignore);

        /// <summary>Walks from point to point, the height being whatever he stands on, and fails where he gets stuck.</summary>
        private static IEnumerator Walk(FirstPersonMotor player, string where, params Vector3[] way)
        {
            foreach (Vector3 to in way)
            {
                Vector3 Left()
                {
                    Vector3 left = to - player.transform.position;
                    left.y = 0f;
                    return left;
                }

                float end = Time.time + 1.5f + Left().magnitude / player.WalkSpeed * 1.6f;
                while (Left().magnitude > 0.25f)
                {
                    Vector3 way2 = player.transform.InverseTransformDirection(Left().normalized);
                    player.SetMoveInput(new Vector2(way2.x, way2.z), false);
                    Assert.That(Time.time, Is.LessThan(end), $"stuck on the way {where}, at {player.transform.position}, {Left().magnitude:0.0} m short of {to}");
                    yield return null;
                }
            }

            player.SetMoveInput(Vector2.zero, false);
            yield return null;
        }

        /// <summary>Loaded once for all who explore it, because nobody changes it for good: who gets on a horse gets off again.</summary>
        private IEnumerator Explore()
        {
            if (SceneManager.GetSceneByPath(ExplorePath).isLoaded)
            {
                yield break;
            }

            yield return Load(ExplorePath);
            _loaded = null; // it stays for the others
            _start = Object.FindAnyObjectByType<PlayerCombatInput>().transform.position;
        }

        private IEnumerator Load(string path)
        {
            _loaded = path;
#if UNITY_EDITOR
            yield return UnityEditor.SceneManagement.EditorSceneManager.LoadSceneAsyncInPlayMode(path, new LoadSceneParameters(LoadSceneMode.Additive));
#else
            Assert.Ignore("needs the editor to load the scene by path");
#endif
            yield return null;
            yield return null;
        }
    }
}
