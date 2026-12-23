using System.Collections;
using System.Linq;
using MedievalCombat.AI;
using MedievalCombat.App;
using MedievalCombat.Arena;
using MedievalCombat.Characters;
using MedievalCombat.Combat;
using MedievalCombat.Environment;
using MedievalCombat.Modes;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;

namespace MedievalCombat.Tests
{
    /// <summary>The snowbound Viking town: its plan, the duel in its square, and walking about in it.</summary>
    public class VikingTownTests
    {
        private const string DuelPath = "Assets/_Project/Scenes/Duel_VikingTown.unity";
        private const string ExplorePath = "Assets/_Project/Scenes/Explore_VikingTown.unity";
        private const string MenuPath = "Assets/_Project/Scenes/MainMenu.unity";

        private string _loaded;
        private DuelField _savedField;
        private WeatherKind _savedWeather;
        private bool _savedRandom;

        [SetUp]
        public void SetUp()
        {
            _savedField = DuelSettings.Field;
            _savedWeather = WeatherSettings.Selected;
            _savedRandom = WeatherSettings.Random;
            WeatherSettings.Selected = WeatherKind.Clear;
        }

        [UnityTearDown]
        public IEnumerator TearDown()
        {
            GamePause.Reset();
            DuelSettings.Field = _savedField;
            WeatherSettings.Selected = _savedWeather;
            WeatherSettings.Random = _savedRandom;
            if (_loaded != null)
            {
                Scene scene = SceneManager.GetSceneByPath(_loaded);
                _loaded = null;
                if (scene.isLoaded)
                {
                    yield return SceneManager.UnloadSceneAsync(scene);
                }
            }
        }

        // ------------------------------------------------------------------ the plan

        [Test]
        public void Layout_BuildingsStandApart_AndOffTheSquare()
        {
            TownLayout.House[] all = TownLayout.Houses.Append(TownLayout.Hall).Append(TownLayout.Smithy).ToArray();
            foreach (TownLayout.House house in all)
            {
                for (int i = 0; i <= 8; i++)
                {
                    for (int j = 0; j <= 4; j++)
                    {
                        Vector3 p = house.Position + house.Rotation * new Vector3((i / 8f - 0.5f) * house.Length, 0f, (j / 4f - 0.5f) * house.Width);
                        Assert.That(new Vector2(p.x, p.z).magnitude, Is.GreaterThan(TownLayout.RingRadius + 3f), $"{house.Centre} is on the square");
                        Assert.That(TownLayout.Inland(p.x, p.z), Is.GreaterThan(0f), $"{house.Centre} is in the sea");
                        foreach (TownLayout.House other in all)
                        {
                            if (other.Centre != house.Centre)
                            {
                                Assert.That(other.Distance(p.x, p.z), Is.GreaterThan(0.5f), $"{house.Centre} runs into {other.Centre}");
                            }
                        }
                    }
                }
            }
        }

        [Test]
        public void Layout_PiersAreWalkable_TheOpenSeaIsNot()
        {
            Assert.That(TownLayout.Walkable(0f, 0f), Is.GreaterThan(0f));
            foreach (TownLayout.Pier pier in TownLayout.Piers)
            {
                for (float t = 0f; t <= 1f; t += 0.1f)
                {
                    Vector2 p = Vector2.Lerp(pier.From, pier.To, t);
                    Assert.That(TownLayout.Walkable(p.x, p.y), Is.GreaterThan(0f), $"the pier at {p}");
                }

                Vector2 beyond = pier.To + (pier.To - pier.From).normalized * 6f;
                Assert.That(TownLayout.Walkable(beyond.x, beyond.y), Is.LessThan(0f), $"past the end at {beyond}");
            }
        }

        // ------------------------------------------------------------------ choosing it

        [Test]
        public void Field_IsRemembered_AndEveryFieldIsBuilt()
        {
            (int mine, int theirs) = (DuelSettings.PlayerMount, DuelSettings.OpponentMount);
            DuelSettings.PlayerMount = DuelSettings.OpponentMount = 0; // on foot: a rider always gets the grassland
            var scenes = new System.Collections.Generic.List<string>();
            foreach (DuelField field in DuelSettings.Fields)
            {
                DuelSettings.Field = field;
                Assert.That(DuelSettings.Field, Is.EqualTo(field));
                Assert.That(DuelSettings.Label(field), Is.Not.Empty);
                AssertBuilt(DuelSettings.Scene);
                scenes.Add(DuelSettings.Scene);
            }

            (DuelSettings.PlayerMount, DuelSettings.OpponentMount) = (mine, theirs);
            Assert.That(scenes.Distinct().Count(), Is.EqualTo(DuelSettings.Fields.Length));
            AssertBuilt(GameScenes.ExploreVikingTown);
        }

        [UnityTest]
        public IEnumerator Menu_ExplorePage_ShowsYouAlone()
        {
            yield return Load(MenuPath);
            var menu = Object.FindAnyObjectByType<MainMenu>();
            menu.Open(MainMenu.Page.VikingTown);
            yield return null;
            Assert.That(menu.Mine, Is.Not.Null);
            Assert.That(menu.Theirs, Is.Null);
            Assert.That(Object.FindObjectsByType<MeleeCombatant>().Length, Is.EqualTo(1));
        }

        // ------------------------------------------------------------------ the duel

        [UnityTest]
        public IEnumerator Duel_HasTwoFighters_InsideAClosedRing()
        {
            yield return Load(DuelPath);
            var town = Object.FindAnyObjectByType<VikingTown>();
            Assert.That(town.HasRing, Is.True);
            Assert.That(Object.FindAnyObjectByType<DuelMatch>(), Is.Not.Null);
            Assert.That(Object.FindObjectsByType<MeleeCombatant>().Length, Is.EqualTo(2));
            foreach (MeleeCombatant fighter in Object.FindObjectsByType<MeleeCombatant>())
            {
                Vector3 p = fighter.transform.position;
                Assert.That(new Vector2(p.x, p.z).magnitude, Is.LessThan(TownLayout.RingRadius));
                Assert.That(p.y, Is.EqualTo(town.GroundHeight(p)).Within(0.25f), "standing on the snow");
            }

            for (int i = 0; i < 36; i++)
            {
                Vector3 way = Quaternion.Euler(0f, i * 10f, 0f) * Vector3.forward;
                Vector3 from = way * (TownLayout.RingRadius - 1.5f);
                from.y = town.GroundHeight(from) + 1f;
                Assert.That(Physics.Raycast(from, way, 2.5f, ~0, QueryTriggerInteraction.Ignore), Is.True, $"a gap in the ring at {i * 10}°");
            }
        }

        // ------------------------------------------------------------------ walking about

        [UnityTest]
        public IEnumerator Explore_HasYouAndTheTownsfolk_AndNobodyToFight()
        {
            yield return Load(ExplorePath);
            var town = Object.FindAnyObjectByType<VikingTown>();
            var player = Object.FindAnyObjectByType<PlayerCombatInput>();
            Assert.That(player, Is.Not.Null);
            Assert.That(Object.FindAnyObjectByType<DuelistBrain>(), Is.Null);
            Assert.That(Object.FindAnyObjectByType<DuelMatch>(), Is.Null);
            Assert.That(town.HasRing, Is.False);

            var folk = Object.FindAnyObjectByType<TownFolk>().All;
            Assert.That(folk.Count, Is.GreaterThan(40));
            Villager[] walkers = folk.Where(v => v.Walks).ToArray();
            Assert.That(walkers.Length, Is.GreaterThan(5));
            Vector3[] before = walkers.Select(v => v.transform.position).ToArray();
            yield return new WaitForSeconds(2f);

            Assert.That(walkers.Where((v, i) => (v.transform.position - before[i]).magnitude > 1f).Count(), Is.GreaterThan(walkers.Length / 2), "people walk");
            foreach (Villager one in folk)
            {
                Vector3 p = one.transform.position;
                Assert.That(p.y, Is.InRange(town.GroundHeight(p) - 0.15f, Mathf.Max(town.GroundHeight(p), TownLayout.PierHeight) + 0.7f), $"{one.name} at {p} floats or sinks");
                foreach (HumanBodyBones hand in new[] { HumanBodyBones.LeftHand, HumanBodyBones.RightHand })
                {
                    Vector3 at = one.transform.InverseTransformPoint(one.Animator.GetBoneTransform(hand).position);
                    Assert.That(Mathf.Abs(at.x), Is.LessThan(0.5f), $"{one.name} holds an arm out");
                }
            }

            Vector3 me = player.transform.position;
            Assert.That(me.y, Is.EqualTo(town.GroundHeight(me)).Within(0.3f), "you stand on the snow");
        }

        [UnityTest]
        public IEnumerator Town_LightsItsFiresAtNight()
        {
            yield return Load(ExplorePath);
            var town = Object.FindAnyObjectByType<VikingTown>();
            Assert.That(town.BrazierLights.Count, Is.GreaterThan(3));
            Assert.That(town.Sheltered(TownLayout.Hall.Position + Vector3.up), Is.True, "no snow falls in the hall");
            Assert.That(town.Sheltered(Vector3.up), Is.False);
            float day = RenderSettings.ambientIntensity;
            Object.FindAnyObjectByType<WeatherController>().Apply(WeatherKind.Night);
            yield return null;
            Assert.That(RenderSettings.ambientIntensity, Is.LessThan(day));
            Assert.That(town.BrazierLights.Any(l => l.isActiveAndEnabled && l.intensity > 0f), Is.True);
        }

        private static void AssertBuilt(string scene)
        {
#if UNITY_EDITOR
            Assert.That(UnityEditor.EditorBuildSettings.scenes.Any(s => s.enabled && s.path.EndsWith($"/{scene}.unity")), Is.True, $"{scene} is not in the build");
#endif
        }

        private IEnumerator Load(string path)
        {
#if UNITY_EDITOR
            _loaded = path;
            yield return UnityEditor.SceneManagement.EditorSceneManager.LoadSceneAsyncInPlayMode(path, new LoadSceneParameters(LoadSceneMode.Additive));
            SceneManager.SetActiveScene(SceneManager.GetSceneByPath(path));
            yield return null;
            yield return null;
#else
            Assert.Ignore("needs the editor to load scenes by path");
            yield break;
#endif
        }
    }
}
