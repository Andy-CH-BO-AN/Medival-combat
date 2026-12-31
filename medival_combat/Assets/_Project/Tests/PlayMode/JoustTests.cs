using System.Collections;
using System.Runtime.CompilerServices;
using MedievalCombat.AI;
using MedievalCombat.App;
using MedievalCombat.Battles;
using MedievalCombat.Career;
using MedievalCombat.Combat;
using MedievalCombat.Jobs;
using MedievalCombat.Modes;
using MedievalCombat.Mounts;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;

namespace MedievalCombat.Tests
{
#if UNITY_EDITOR
    /// <summary>Along the rail with blunt lances.</summary>
    public class JoustTests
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
        public IEnumerator TheJudgeCountsWhatALanceStrikes_AndWhoStrikesAHorseTwiceHasLost()
        {
            yield return SetOut(JobBook.Find("joust"));
            var joust = Object.FindAnyObjectByType<JoustRun>();
            yield return Until(() => joust.IsRiding, 90f);
            MeleeCombatant player = Object.FindAnyObjectByType<PlayerCombatInput>().GetComponent<MeleeCombatant>(), other = joust.Opponent;
            Assert.That(new[] { player.Ride, other.Ride }, Is.All.Not.Null, "both ride");
            Assert.That(player.ShieldActive && other.ShieldActive, Is.True, "a lance in one hand, a shield in the other");

            float health = other.Health.Current;
            Assert.That(player.Blunt(other.Health, Struck(other, BodyZone.Arm)), Is.False, "nobody falls from a blow on the shield");
            Assert.That(joust.Points.mine, Is.EqualTo(1));
            player.Blunt(other.Health, Struck(other, BodyZone.Head));
            Assert.That(joust.Points.mine, Is.EqualTo(4));
            Health horse = other.Ride.GetComponent<Health>();
            player.Blunt(horse, Struck(other, BodyZone.Torso));
            player.Blunt(horse, Struck(other, BodyZone.Torso));
            Assert.That(joust.Points.mine, Is.EqualTo(2));
            yield return Until(() => joust.IsOver, 40f);
            Assert.That(other.Health.Current, Is.EqualTo(health));
            Assert.That(PlayerCareer.Current.HasDone("joust"), Is.False);
        }

        private static HitInfo Struck(MeleeCombatant man, BodyZone zone) =>
            new HitInfo(zone, 0f, false, man.transform.position + Vector3.up, Vector3.back, 5f, null, null);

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
