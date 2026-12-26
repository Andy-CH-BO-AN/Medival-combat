using System;
using System.Collections;
using System.Linq;
using MedievalCombat.App;
using MedievalCombat.Arena;
using MedievalCombat.Characters;
using MedievalCombat.Combat;
using MedievalCombat.Invasions;
using MedievalCombat.Mounts;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;

namespace MedievalCombat.Tests
{
#if UNITY_EDITOR
    /// <summary>The Germans in the Roman city, from the horn to the player's fall. That the roads lead there is in <see cref="ColosseumTests"/>.</summary>
    public class InvasionTests
    {
        private Scene _scene;

        [UnityTearDown]
        public IEnumerator TearDown()
        {
            TestClock.Restore();
            GamePause.Reset();
            Invasion.Prepare(null);
            Cursor.lockState = CursorLockMode.None;
            if (_scene.isLoaded)
            {
                yield return SceneManager.UnloadSceneAsync(_scene);
            }
        }

        private static T Load<T>(string path) where T : UnityEngine.Object => UnityEditor.AssetDatabase.LoadAssetAtPath<T>("Assets/_Project/" + path);

        private IEnumerator LoadInvasion(string post, int riders)
        {
            Invasion.Prepare(new InvasionPlan
            {
                Post = Posts.Of(post), Riders = riders, Warning = 1f, Seed = 1,
                FighterPrefab = Load<GameObject>("Prefabs/Duelist.prefab"), Soldiers = Load<SoldierRoster>("Data/SoldierRoster.asset"),
                Weapons = Load<WeaponCatalog>("Data/Weapons/WeaponCatalog.asset"), Mounts = Load<MountRoster>("Data/MountRoster.asset"),
            });
            string path = $"Assets/_Project/Scenes/{InvasionPlan.Scene}.unity";
            yield return UnityEditor.SceneManagement.EditorSceneManager.LoadSceneAsyncInPlayMode(path, new LoadSceneParameters(LoadSceneMode.Additive));
            _scene = SceneManager.GetSceneByPath(path);
        }

        /// <summary>They ride 180 m before they are through the gate: about 25 s.</summary>
        [UnityTest]
        public IEnumerator Riders_ComeThroughTheGates_AreMadeUpFor_AndTheClockStopsWithThePlayer()
        {
            yield return LoadInvasion("wall", 12);
            TestClock.Fast();
            bool decided = false;
            Invasion invasion = Invasion.Active;
            Assert.That(invasion, Is.Not.Null);
            yield return Until(() => invasion.Current == Invasion.State.Horn, 60f, "they are drawn up");
            Assert.That(invasion.Horde.Standing, Is.EqualTo(12));
            Assert.That(invasion.Horde.Men.Select(m => D(m.transform.position)), Is.All.GreaterThan(RomanCityLayout.PlateauD), "out in the country");
            Assert.That(Vector3.Distance(invasion.Player.transform.position, invasion.Plan.Post.Place), Is.LessThan(1f), "the player is at his post, where no horse gets to");

            invasion.Player.Health.SetMax(100000f); // he only looks on
            yield return Until(() => invasion.Horde.Men.Count(m => D(m.transform.position) < RomanCityLayout.OuterD) >= 8, 45f, "most are in the streets");
            MeleeCombatant rider = invasion.Horde.Men[0];
            Fell(rider);
            Assert.That(invasion.Horde.Standing, Is.EqualTo(11));
            yield return Until(() => invasion.Horde.Standing == 12, 20f, "another came for him");
            yield return Until(() => invasion.Horde.Men.Any(m => !m.IsDead && m.Ride == null && m.transform.position.y > 6f), 60f, "they got off and came up on the wall");

            invasion.Decided += () => decided = true;
            Fell(invasion.Player);
            float held = invasion.Held;
            yield return new WaitForSeconds(0.2f);
            Assert.That((decided, invasion.Held), Is.EqualTo((true, held)));
            Assert.That(held, Is.GreaterThan(5f));
        }

        private static float D(Vector3 at)
        {
            RomanCityLayout.Locate(at.x, at.z, out _, out float d);
            return d;
        }

        private static void Fell(MeleeCombatant man) =>
            man.Health.ApplyHit(new HitInfo(BodyZone.Torso, 1000000f, true, man.transform.position + Vector3.up, Vector3.back, 5f, null, null));

        private static IEnumerator Until(Func<bool> done, float seconds, string what)
        {
            for (float end = Time.time + seconds; !done();)
            {
                Assert.That(Time.time, Is.LessThan(end), what);
                yield return null;
            }
        }
    }
#endif
}
