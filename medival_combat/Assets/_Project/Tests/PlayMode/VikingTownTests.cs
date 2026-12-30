using System.Collections;
using System.Linq;
using MedievalCombat.AI;
using MedievalCombat.App;
using MedievalCombat.Arena;
using MedievalCombat.Characters;
using MedievalCombat.Combat;
using MedievalCombat.Environment;
using MedievalCombat.Modes;
using MedievalCombat.Raids;
using NUnit.Framework;
using NUnit.Framework.Interfaces;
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

        /// <summary>The explore scene is not as it was: whoever needs it next has it loaded anew.</summary>
        private bool _spoilt;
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
            TestClock.Restore();
            DuelSettings.Field = _savedField;
            WeatherSettings.Selected = _savedWeather;
            WeatherSettings.Random = _savedRandom;
            yield return Unload(DuelPath);
            if (_spoilt || TestContext.CurrentContext.Result.Outcome.Status == TestStatus.Failed)
            {
                _spoilt = false;
                yield return Unload(ExplorePath);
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

        private static IEnumerator Unload(string path)
        {
            Scene scene = SceneManager.GetSceneByPath(path);
            if (scene.isLoaded)
            {
                yield return SceneManager.UnloadSceneAsync(scene);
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
            DuelSettings.PlayerMount = DuelSettings.OpponentMount = 0;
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

        // ------------------------------------------------------------------ the duel

        [UnityTest]
        public IEnumerator Duel_HasTwoFighters_InsideAClosedRing()
        {
            yield return Unload(ExplorePath); // there is only to be one town
            yield return Load(DuelPath);
            var town = Object.FindAnyObjectByType<VikingTown>();
            Assert.That(town.HasRing, Is.True);
            Transform weaponProps = town.Generated.Find("WeaponProps");
            Assert.That(weaponProps, Is.Not.Null, "real Viking shields and smithy weapons placed");
            Assert.That(weaponProps.GetComponentsInChildren<MeshFilter>().Count(mf => mf.sharedMesh != null), Is.GreaterThan(100), "gates, hall, longships and smithy use real weapon models");
            Assert.That(Object.FindAnyObjectByType<DuelMatch>(), Is.Not.Null);
            Assert.That(Object.FindObjectsByType<MeleeCombatant>().Length, Is.EqualTo(2), "those who watch are no fighters");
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
        public IEnumerator Explore_HasYouAndTheTownsfolk_AtPeace()
        {
            yield return Explore();
            TestClock.Fast();
            var town = Object.FindAnyObjectByType<VikingTown>();
            var player = Object.FindAnyObjectByType<PlayerCombatInput>();
            Assert.That(player, Is.Not.Null);
            Assert.That(Object.FindAnyObjectByType<DuelistBrain>(), Is.Null);
            Assert.That(Object.FindAnyObjectByType<DuelMatch>(), Is.Null);
            Assert.That(town.HasRing, Is.False);

            var folk = Object.FindAnyObjectByType<TownFolk>().All;
            TownVillagerBrain[] guards = folk.Select(v => v.GetComponent<TownVillagerBrain>()).Where(b => b != null && b.IsArmed).ToArray();
            Assert.That(guards.Length, Is.EqualTo(50), "explore Viking town has 50 armed guards");
            Assert.That(guards.Count(g => g.GetComponent<MeleeCombatant>().HasBow && g.HoldsPost), Is.EqualTo(6), "6 watchtower archers");
            Assert.That(guards.Count(g => g.GetComponent<MeleeCombatant>().Ride != null), Is.EqualTo(6), "6 mounted cavalry patrol");

            Villager[] walkers = folk.Where(v => v.Walks).ToArray();
            Assert.That(walkers.Length, Is.GreaterThan(5));
            Vector3[] before = walkers.Select(v => v.transform.position).ToArray();
            yield return new WaitForSeconds(2f); // time for each to walk more than a metre

            Assert.That(walkers.Where((v, i) => (v.transform.position - before[i]).magnitude > 1f).Count(), Is.GreaterThan(walkers.Length / 2), "people walk");
            foreach (Villager one in folk)
            {
                TownVillagerBrain brain = one.GetComponent<TownVillagerBrain>();
                MeleeCombatant combatant = one.GetComponent<MeleeCombatant>();
                Vector3 p = one.transform.position;
                if (brain != null && brain.HoldsPost)
                {
                    Assert.That(p.y, Is.GreaterThan(town.GroundHeight(p) + 4.5f), $"{one.name} stands on a watchtower");
                }
                else if (combatant != null && combatant.Ride != null)
                {
                    Assert.That(p.y, Is.InRange(town.GroundHeight(p) + 0.2f, town.GroundHeight(p) + 2.2f), $"{one.name} sits in the saddle");
                }
                else
                {
                    Assert.That(p.y, Is.InRange(town.GroundHeight(p) - 0.15f, Mathf.Max(town.GroundHeight(p), TownLayout.PierHeight) + 0.7f), $"{one.name} at {p} floats or sinks");
                }

                if (brain == null || !brain.IsArmed)
                {
                    foreach (HumanBodyBones hand in new[] { HumanBodyBones.LeftHand, HumanBodyBones.RightHand })
                    {
                        Vector3 at = one.transform.InverseTransformPoint(one.Animator.GetBoneTransform(hand).position);
                        Assert.That(Mathf.Abs(at.x), Is.LessThan(0.5f), $"{one.name} holds an arm out");
                    }
                }
            }

            Vector3 me = player.transform.position;
            Assert.That(me.y, Is.EqualTo(town.GroundHeight(me)).Within(0.3f), "you stand on the snow");
        }

        [UnityTest]
        public IEnumerator Fires_BurnAtNight()
        {
            yield return Explore();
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

        /// <summary>A crowd presses men under the eaves. One behind a house of every height, at the same time.</summary>
        [UnityTest]
        public IEnumerator PressedUnderTheEaves_AManGetsOutAgain()
        {
            yield return Explore();
            TestClock.Fast();
            var prefab = MountTestWorld.Load<GameObject>("Assets/_Project/Prefabs/Duelist.prefab");
            TownLayout.House[] houses = TownLayout.Houses.GroupBy(h => h.Wall).Select(g => g.First()).ToArray();
            FirstPersonMotor[] men = houses.Select(house =>
            {
                Vector3 at = house.Position + house.Rotation * new Vector3(-0.9f, 0.05f, -house.Width * 0.5f - 0.4f);
                GameObject man = Object.Instantiate(prefab, at, house.Rotation * Quaternion.Euler(0f, 180f, 0f), Object.FindAnyObjectByType<VikingTown>().transform);
                man.GetComponent<DuelistBrain>().enabled = false;
                return man.GetComponent<FirstPersonMotor>();
            }).ToArray();
            float FromWall(int i) => houses[i].Distance(men[i].transform.position.x, men[i].transform.position.z);

            float end = Time.time + 2f;
            yield return null;
            while (Enumerable.Range(0, men.Length).Any(i => FromWall(i) < 1.5f))
            {
                Assert.That(Time.time, Is.LessThan(end), "held fast: "
                    + string.Join(", ", Enumerable.Range(0, men.Length).Select(i => $"{FromWall(i):0.0} m from a wall {houses[i].Wall} m high")));
                foreach (FirstPersonMotor man in men)
                {
                    man.SetMoveInput(Vector2.up, false);
                }

                yield return null;
            }

            foreach (FirstPersonMotor man in men)
            {
                Object.Destroy(man.gameObject);
            }

            yield return null;
        }

        /// <summary>One blow, and those near come: the people with their fists, the guards with what they carry.</summary>
        [UnityTest]
        public IEnumerator StrikingAVillager_BringsTheTownDownOnYou_AndTheGuardsArmed()
        {
            yield return Explore();
            _spoilt = true; // half the town is up and about
            TestClock.Fast();
            var player = Object.FindAnyObjectByType<PlayerCombatInput>();
            TownVillagerBrain[] town = Object.FindObjectsByType<TownVillagerBrain>();
            Assert.That(town.Any(b => b.IsProvoked), Is.False, "at peace until someone is struck");
            TownVillagerBrain[] guards = town.Where(b => !b.GetComponent<MeleeCombatant>().Weapon.IsBareHanded).ToArray();
            Assert.That(guards, Is.Not.Empty, "the guards carry weapons");
            Assert.That(town.Length, Is.GreaterThan(guards.Length), "the people do not");

            TownVillagerBrain guard = guards.Where(g => !g.HoldsPost && g.GetComponent<MeleeCombatant>().Ride == null).OrderBy(b => b.transform.position.sqrMagnitude).First();
            Vector3 before = guard.transform.position + guard.transform.forward * 4f;
            player.GetComponent<FirstPersonMotor>().Teleport(before + Vector3.up * 0.1f, guard.transform.eulerAngles.y + 180f);
            var mine = player.GetComponent<Health>();
            TownVillagerBrain victim = town.Where(b => b != guard && !guards.Contains(b)).OrderBy(b => Vector3.Distance(b.transform.position, before)).First();
            Health hurt = victim.GetComponent<Health>();
            hurt.ApplyHit(new HitInfo(BodyZone.Torso, 10f, false, victim.transform.position + Vector3.up, Vector3.forward, 0f, player.gameObject, null));
            Assert.That(hurt.Current, Is.LessThan(hurt.Max), "they can be hurt");
            Assert.That(victim.IsProvoked && guard.IsProvoked, Is.True, "both turn on you");

            float end = Time.time + 8f;
            while (guard.AttacksStarted == 0 || mine.Current >= mine.Max)
            {
                Assert.That(Time.time, Is.LessThan(end), $"nobody hurt the player in time; the guard struck {guard.AttacksStarted} times");
                yield return null;
            }

            mine.ApplyHit(new HitInfo(BodyZone.Head, 1000f, true, player.transform.position, Vector3.forward, 0f, null, null));
            end = Time.time + 2.8f; // before the player is back on their feet
            while (town.Any(b => b.IsProvoked))
            {
                Assert.That(Time.time, Is.LessThan(end), "the town does not calm down");
                yield return null;
            }
        }

        private static void AssertBuilt(string scene)
        {
#if UNITY_EDITOR
            Assert.That(UnityEditor.EditorBuildSettings.scenes.Any(s => s.enabled && s.path.EndsWith($"/{scene}.unity")), Is.True, $"{scene} is not in the build");
#endif
        }

        /// <summary>Loaded once for all who walk about in it; each finds it on a clear day, with nobody struck.</summary>
        private IEnumerator Explore()
        {
            if (SceneManager.GetSceneByPath(ExplorePath).isLoaded)
            {
                Object.FindAnyObjectByType<WeatherController>().Apply(WeatherKind.Clear);
                yield return null;
                yield break;
            }

            yield return Load(ExplorePath);
        }

        private IEnumerator Load(string path)
        {
#if UNITY_EDITOR
            yield return UnityEditor.SceneManagement.EditorSceneManager.LoadSceneAsyncInPlayMode(path, new LoadSceneParameters(LoadSceneMode.Additive));
            SceneManager.SetActiveScene(SceneManager.GetSceneByPath(path));
            Object.DestroyImmediate(Object.FindAnyObjectByType<TownRaids>()); // before it begins to work out the ground; TownRaidTests has the raids
            yield return null;
            yield return null;
#else
            Assert.Ignore("needs the editor to load scenes by path");
            yield break;
#endif
        }
    }
}
