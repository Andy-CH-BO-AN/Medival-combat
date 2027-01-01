using System.Collections;
using System.Runtime.CompilerServices;
using MedievalCombat.AI;
using MedievalCombat.App;
using MedievalCombat.Career;
using MedievalCombat.Characters;
using MedievalCombat.Combat;
using MedievalCombat.Jobs;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;

namespace MedievalCombat.Tests
{
#if UNITY_EDITOR
    /// <summary>Two with bows, and a rope between them.</summary>
    public class BowDuelTests
    {
        private Scene _scene;

        [UnityTearDown]
        public IEnumerator TearDown()
        {
            TestClock.Restore();
            GamePause.Reset();
            Duty.End();
            Duty.Travel = Blink.Into;
            Cursor.lockState = CursorLockMode.None;
            if (_scene.isLoaded)
            {
                yield return SceneManager.UnloadSceneAsync(_scene);
            }

            NavGround.Clear();
        }

        [UnityTest]
        public IEnumerator WhoFalls_MakesRoomForTheNext_AndWhoCrossesTheRopeHasLost()
        {
            yield return SetOut(JobBook.Find("bow_duel"));
            var duel = Object.FindAnyObjectByType<BowDuelRun>();
            yield return Until(() => duel.IsShooting, 90f);
            MeleeCombatant player = Object.FindAnyObjectByType<PlayerCombatInput>().GetComponent<MeleeCombatant>(), first = duel.Opponent;
            player.Health.SetMax(100000f);
            player.Health.Revive();
            Assert.That(player.HasBow && first.HasBow, Is.True, "both have a bow");
            DuelistBrain brain = first.GetComponent<DuelistBrain>();
            yield return Until(() => brain.ShotsLoosed > 0, 40f); // he comes out from behind his screen
            first.Health.ApplyHit(new HitInfo(BodyZone.Torso, 10000f, true, first.transform.position + Vector3.up, Vector3.back, 5f, null, null));
            yield return Until(() => duel.Round == 1 && duel.IsShooting, 30f);
            Assert.That(duel.Opponent != null && duel.Opponent != first && !duel.Opponent.IsDead, Is.True, "the next one has come");

            Vector3 beyond = Country.Of(JobBook.Find("bow_duel").Field).On(Country.Of(JobBook.Find("bow_duel").Field).Square + Country.Of(JobBook.Find("bow_duel").Field).Facing * 4f);
            player.GetComponent<FirstPersonMotor>().Teleport(beyond + Vector3.up * 0.1f, 0f);
            yield return Until(() => duel.IsOver, 10f);
            Assert.That(Duty.Score.Share, Is.EqualTo(1f / BowDuelRun.Archers.Length).Within(0.001f), "he is paid for the one he has beaten");
        }

        /// <summary>He takes the job, and is where it is done.</summary>
        private IEnumerator SetOut(Job job)
        {
            Duty.Travel = _ => { };
            Duty.Accept(job);
            string path = $"Assets/_Project/Scenes/{job.Scene}.unity";
            yield return UnityEditor.SceneManagement.EditorSceneManager.LoadSceneAsyncInPlayMode(path, new LoadSceneParameters(LoadSceneMode.Additive));
            _scene = SceneManager.GetSceneByPath(path);
            TestClock.Fast();
            yield return null;
        }

        private static IEnumerator Until(System.Func<bool> done, float within, [CallerLineNumber] int line = 0)
        {
            float end = Time.time + within;
            while (!done() && Time.time < end)
            {
                yield return null;
            }

            Assert.That(done(), Is.True, $"in time: what line {line} waits for");
        }
    }
#endif
}
