using System.Collections;
using MedievalCombat.Combat;
using MedievalCombat.Feedback;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;

namespace MedievalCombat.Tests
{
    /// <summary>
    /// Loads the generated arena and lets it run. Any error or exception logged meanwhile fails
    /// the test (Unity Test Framework default), which catches broken scene wiring. The arena is
    /// loaded additively and unloaded afterwards so it cannot leak into other tests.
    /// </summary>
    public class ArenaSmokeTests
    {
        private const string ScenePath = "Assets/_Project/Scenes/M0_Arena.unity";

        [UnityTest]
        public IEnumerator Arena_LoadsAndRunsWithoutErrors()
        {
            TestClock.Fast();
#if UNITY_EDITOR
            yield return UnityEditor.SceneManagement.EditorSceneManager.LoadSceneAsyncInPlayMode(ScenePath,
                new LoadSceneParameters(LoadSceneMode.Additive));
#else
            Assert.Ignore("needs the editor to load the scene by path");
#endif
            yield return new WaitForSeconds(2f); // whatever goes wrong in the first moments of play

            var player = Object.FindAnyObjectByType<PlayerCombatInput>();
            Assert.That(player, Is.Not.Null);
            Assert.That(player.GetComponent<Health>().IsDead, Is.False);
            Assert.That(Object.FindObjectsByType<TrainingDummy>().Length, Is.EqualTo(6),
                "three straw dummies, the sparring and training mannequins and the duellist");
            Mannequin[] mannequins = Object.FindObjectsByType<Mannequin>();
            Assert.That(mannequins.Length, Is.EqualTo(4), "three mannequin NPCs and the player's own body");
            foreach (Mannequin mannequin in mannequins)
            {
                Assert.That(mannequin.BoneCount, Is.EqualTo(11));
                Assert.That(mannequin.IsLimp, Is.False);
                Assert.That(mannequin.GetComponent<HitReactions>(), Is.Not.Null);
            }

            Assert.That(player.GetComponent<HitReactions>(), Is.Not.Null);
            Assert.That(Object.FindAnyObjectByType<MedievalCombat.AI.DuelistBrain>(), Is.Not.Null);
            Assert.That(Object.FindAnyObjectByType<SparringPartner>(), Is.Not.Null);
            var effects = Object.FindAnyObjectByType<ImpactEffects>();
            Assert.That(effects, Is.Not.Null);
            Assert.That(effects.Library, Is.Not.Null);
            Assert.That(Object.FindAnyObjectByType<HitStop>(), Is.Not.Null);
            Assert.That(Time.timeScale, Is.EqualTo(1f));
        }

        [UnityTearDown]
        public IEnumerator UnloadArena()
        {
            TestClock.Restore();
            Scene arena = SceneManager.GetSceneByPath(ScenePath);
            if (arena.isLoaded)
            {
                yield return SceneManager.UnloadSceneAsync(arena);
            }

            Time.timeScale = 1f;
        }
    }
}
