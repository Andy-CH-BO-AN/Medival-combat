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
    /// <summary>The open field: its shape, its levels of detail, that it holds people in, and that a duel there gets going.</summary>
    public class GrasslandTests
    {
        private const string FieldPath = "Assets/_Project/Scenes/Duel_Grassland.unity";

        private DuelField _savedField;
        private int _savedPlayerWeapon, _savedOpponentWeapon, _savedPlayerShield, _savedOpponentShield, _savedPlayerMount, _savedOpponentMount;
        private bool _savedRandom;

        [SetUp]
        public void SetUp()
        {
            _savedField = DuelSettings.Field;
            (_savedPlayerWeapon, _savedOpponentWeapon) = (DuelSettings.PlayerWeapon, DuelSettings.OpponentWeapon);
            (_savedPlayerShield, _savedOpponentShield) = (DuelSettings.PlayerShield, DuelSettings.OpponentShield);
            (_savedPlayerMount, _savedOpponentMount) = (DuelSettings.PlayerMount, DuelSettings.OpponentMount);
            _savedRandom = DuelSettings.OpponentRandom;
            DuelSettings.PlayerWeapon = DuelSettings.OpponentWeapon = 0;
            DuelSettings.PlayerShield = DuelSettings.OpponentShield = 0;
            DuelSettings.PlayerMount = DuelSettings.OpponentMount = 0;
            DuelSettings.OpponentRandom = false;
            TestClock.Fast();
        }

        [UnityTearDown]
        public IEnumerator TearDown()
        {
            TestClock.Restore();
            GamePause.Reset();
            DuelSettings.Field = _savedField;
            (DuelSettings.PlayerWeapon, DuelSettings.OpponentWeapon) = (_savedPlayerWeapon, _savedOpponentWeapon);
            (DuelSettings.PlayerShield, DuelSettings.OpponentShield) = (_savedPlayerShield, _savedOpponentShield);
            (DuelSettings.PlayerMount, DuelSettings.OpponentMount) = (_savedPlayerMount, _savedOpponentMount);
            DuelSettings.OpponentRandom = _savedRandom;
            Scene scene = SceneManager.GetSceneByPath(FieldPath);
            if (scene.isLoaded)
            {
                yield return SceneManager.UnloadSceneAsync(scene);
            }
        }

        [Test]
        public void Layout_IsGentleToRideOn_AndHidesItsEdgeBehindHills()
        {
            for (float x = -198f; x <= 198f; x += 2f)
            {
                for (float z = -198f; z <= 198f; z += 2f)
                {
                    float height = GrasslandLayout.Height(x, z);
                    Assert.That(height, Is.InRange(0f, GrasslandLayout.MaxHeight));
                    Assert.That(GrasslandLayout.Grass(x, z), Is.InRange(0f, 1f));
                    if (GrasslandLayout.Reach(x, z) > GrasslandLayout.PlayRadius)
                    {
                        continue;
                    }

                    float rise = new Vector2(GrasslandLayout.Height(x + 1f, z) - height, GrasslandLayout.Height(x, z + 1f) - height).magnitude;
                    Assert.That(Mathf.Atan(rise) * Mathf.Rad2Deg, Is.LessThan(25f), $"too steep to ride at ({x}, {z})");
                }
            }

            for (float edge = -200f; edge <= 200f; edge += 5f)
            {
                foreach (float side in new[] { -200f, 200f })
                {
                    Assert.That(GrasslandLayout.Height(side, edge), Is.GreaterThan(8f), "the hills hide the end of the world");
                    Assert.That(GrasslandLayout.Height(edge, side), Is.GreaterThan(8f));
                }
            }
        }

        [Test]
        public void Layout_KeepsTreesOffTheStart_AndIsTheSameEveryTime()
        {
            var plants = GrasslandLayout.Plants();
            Assert.That(plants.Count, Is.GreaterThan(600));
            foreach (GrasslandLayout.Plant plant in plants)
            {
                Assert.That(new Vector2(plant.Position.x, plant.Position.z).magnitude, Is.GreaterThan(45f), "the middle is open");
                Assert.That(plant.Position.y, Is.EqualTo(GrasslandLayout.Height(plant.Position.x, plant.Position.z)).Within(1e-3f));
            }

            Assert.That(GrasslandLayout.Plants().Select(p => p.Position), Is.EqualTo(plants.Select(p => p.Position)));
        }

        [Test]
        public void Settings_TheFieldPickedDecidesTheScene()
        {
            DuelSettings.Field = DuelField.Grassland;
            Assert.That(DuelSettings.Scene, Is.EqualTo(GameScenes.FieldDuel));
            DuelSettings.Field = DuelField.Colosseum;
            Assert.That(DuelSettings.Scene, Is.EqualTo(GameScenes.Duel));
#if UNITY_EDITOR
            Assert.That(UnityEditor.EditorBuildSettings.scenes.Select(s => s.path), Has.Member(FieldPath), "in the build");
#endif
        }

        [UnityTest]
        public IEnumerator Field_Is400MetresWide_WithThreeLevelsOfDetail()
        {
            yield return Load();
            var field = Object.FindAnyObjectByType<Grassland>();
            Assert.That(field.Ground.terrainData.size.x, Is.EqualTo(400f));
            Assert.That(field.Ground.terrainData.size.z, Is.EqualTo(400f));
            foreach (Vector3 at in new[] { GrasslandLayout.OnGround(3f, 7f), GrasslandLayout.OnGround(-120f, 88f), GrasslandLayout.OnGround(150f, -140f) })
            {
                Assert.That(Physics.Raycast(at + Vector3.up * 1.5f, Vector3.down, out RaycastHit hit, 3f), Is.True);
                Assert.That(hit.point.y, Is.EqualTo(at.y).Within(0.05f), "the collider follows the layout");
            }

            LODGroup[] groups = field.GetComponentsInChildren<LODGroup>();
            Assert.That(groups.Count(g => g.name == "Grass"), Is.EqualTo(1600), "10 m chunks over the whole field");
            Assert.That(groups.Length, Is.EqualTo(1600 + GrasslandLayout.Plants().Count));
            foreach (LODGroup group in groups)
            {
                LOD[] levels = group.GetLODs();
                Assert.That(levels.Length, Is.EqualTo(3));
                Assert.That(group.fadeMode, Is.EqualTo(LODFadeMode.CrossFade), "no popping");
                Assert.That(levels[0].screenRelativeTransitionHeight, Is.GreaterThan(levels[1].screenRelativeTransitionHeight));
                int near = Triangles(levels[0]), middle = Triangles(levels[1]), far = Triangles(levels[2]);
                Assert.That(middle, Is.LessThan(near * 0.6f), group.name);
                Assert.That(far, Is.LessThan(middle * 0.6f), group.name);
            }
        }

        [UnityTest]
        public IEnumerator Field_HoldsPeopleIn_ButNotArrows()
        {
            yield return Load();
            Object.FindAnyObjectByType<DuelMatch>().enabled = false;
            Object.FindAnyObjectByType<DuelistBrain>().enabled = false;
            var motor = Object.FindAnyObjectByType<PlayerCombatInput>().GetComponent<FirstPersonMotor>();
            motor.enabled = false;
            var body = motor.GetComponent<CharacterController>();
            for (int i = 0; i < 24; i++)
            {
                float angle = i * Mathf.PI / 12f + 0.05f;
                var way = new Vector3(Mathf.Cos(angle), 0f, Mathf.Sin(angle));
                Vector3 start = way * (GrasslandLayout.PlayRadius - 6f) / GrasslandLayout.Reach(way.x, way.z);
                body.enabled = false;
                body.transform.position = GrasslandLayout.OnGround(start.x, start.z) + Vector3.up * 0.1f;
                body.enabled = true;
                Physics.SyncTransforms();
                for (int step = 0; step < 100; step++)
                {
                    body.Move(way * 0.25f + Vector3.down * 0.15f);
                }

                Vector3 end = body.transform.position;
                Assert.That(GrasslandLayout.Reach(end.x, end.z), Is.LessThan(GrasslandLayout.PlayRadius + 0.5f), $"out through the wall at {angle * Mathf.Rad2Deg:0}°");
                Assert.That(end.y, Is.GreaterThan(GrasslandLayout.Height(end.x, end.z) - 0.1f), "through the ground");
            }

            // From where he was stopped last, an arrow flies on and sticks in the slope beyond.
            Vector3 from = body.transform.position, outward = new Vector3(from.x, 0f, from.z).normalized;
            WeaponDefinition bow = MountTestWorld.Load<WeaponDefinition>("Assets/_Project/Data/Weapons/W_Bow.asset");
            Arrow arrow = Object.Instantiate(bow.ArrowPrefab);
            try
            {
                arrow.Launch(null, bow, from + Vector3.up * 1.6f, (outward + Vector3.up * 0.2f).normalized * 50f);
                float end = Time.time + 5f;
                while (arrow.StuckIn == null)
                {
                    Assert.That(Time.time, Is.LessThan(end), $"it hits nothing, and is at {arrow.transform.position}");
                    yield return null;
                }

                Vector3 at = arrow.transform.position;
                Assert.That(GrasslandLayout.Reach(at.x, at.z), Is.GreaterThan(GrasslandLayout.PlayRadius + 2f), $"stopped by the wall nobody sees, in {arrow.StuckIn.name}");
            }
            finally
            {
                Object.Destroy(arrow.gameObject);
            }

            var ground = Object.FindAnyObjectByType<Grassland>().GetComponentInChildren<TerrainCollider>();
            Assert.That(Surface.Of(ground), Is.EqualTo(SurfaceKind.Dirt), "soft underfoot");
        }

        [UnityTest]
        public IEnumerator Duel_StartsFarApart_AndTheOpponentComes()
        {
            yield return Load();
            var match = Object.FindAnyObjectByType<DuelMatch>();
            match.CountdownSeconds = 0f;
            yield return null;
            var brain = Object.FindAnyObjectByType<DuelistBrain>();
            Transform player = Object.FindAnyObjectByType<PlayerCombatInput>().transform;
            float apart = Vector3.Distance(brain.transform.position, player.position);
            Assert.That(apart, Is.EqualTo(60f).Within(2f));
            float end = Time.time + 8f;
            while (Time.time < end && Vector3.Distance(brain.transform.position, player.position) > apart - 12f)
            {
                yield return null;
            }

            Assert.That(Vector3.Distance(brain.transform.position, player.position), Is.LessThan(apart - 11f), "sees the player from the far end and closes in");
            Vector3 at = brain.transform.position;
            Assert.That(at.y, Is.EqualTo(GrasslandLayout.Height(at.x, at.z)).Within(0.25f), "on the ground");
        }

        private static int Triangles(LOD level) => level.renderers.Sum(r => (int)(r.GetComponent<MeshFilter>().sharedMesh.GetIndexCount(0) / 3));

        /// <summary>The menu's weather works out here too, and clear weather is the light the field was built with.</summary>
        [UnityTest]
        public IEnumerator Weather_ReachesTheField_AndClearKeepsItsOwnLight()
        {
            WeatherKind saved = WeatherSettings.Selected;
            bool random = WeatherSettings.Random;
            WeatherSettings.Selected = WeatherKind.Clear;
            yield return Load();
            SceneManager.SetActiveScene(SceneManager.GetSceneByPath(FieldPath));
            yield return null;
            WeatherController weather = Object.FindAnyObjectByType<WeatherController>();
            WeatherSettings.Selected = saved;
            WeatherSettings.Random = random;
            Assert.That(weather, Is.Not.Null);
            Light sun = Object.FindObjectsByType<Light>().First(l => l.type == LightType.Directional && l.gameObject.scene == weather.gameObject.scene);
            weather.Apply(WeatherKind.Clear);
            float height = sun.transform.eulerAngles.x, ambient = RenderSettings.ambientIntensity;
            Assert.That(height, Is.EqualTo(38f).Within(0.5f));

            weather.Apply(WeatherKind.Rain);
            Assert.That(weather.RainSystem.gameObject.activeSelf, Is.True);
            Assert.That(RenderSettings.fogDensity, Is.LessThan(WeatherPreset.For(WeatherKind.Rain).FogDensity), "the far woods still show");

            weather.Apply(WeatherKind.Clear);
            Assert.That(sun.transform.eulerAngles.x, Is.EqualTo(height).Within(0.01f));
            Assert.That(RenderSettings.ambientIntensity, Is.EqualTo(ambient).Within(0.001f));
        }

        private static IEnumerator Load()
        {
#if UNITY_EDITOR
            yield return UnityEditor.SceneManagement.EditorSceneManager.LoadSceneAsyncInPlayMode(FieldPath, new LoadSceneParameters(LoadSceneMode.Additive));
            yield return null;
#else
            Assert.Ignore("needs the editor to load the scene by path");
            yield break;
#endif
        }
    }
}
