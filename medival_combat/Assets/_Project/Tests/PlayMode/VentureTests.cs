using System.Collections;
using System.Linq;
using System.Runtime.CompilerServices;
using MedievalCombat.AI;
using MedievalCombat.App;
using MedievalCombat.Battles;
using MedievalCombat.Career;
using MedievalCombat.Characters;
using MedievalCombat.Combat;
using MedievalCombat.Jobs;
using MedievalCombat.Modes;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;

namespace MedievalCombat.Tests
{
#if UNITY_EDITOR
    /// <summary>Jobs that set out from the square of a place into all of its country.</summary>
    public class VentureTests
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

        /// <summary>A corner that nobody gets to would quietly be left out, and whoever does not find the way would stand in the square.</summary>
        [UnityTest]
        public IEnumerator ARace_LeadsRoundEveryCorner_OnARoadKeptClear_TheOthersSetOutToo_AndWhoeverIsHomeFirstIsPaidInFull()
        {
            Job job = JobBook.Find("run_viking");
            yield return SetOut(job);
            var race = Object.FindAnyObjectByType<RaceRun>();
            yield return Until(() => race.IsReady, 90f);
            Assert.That(race.Corners, Is.EqualTo(Country.Of(job.Field).Round.Length + 1), "every corner can be got to, and home is the last");
            var motor = Object.FindAnyObjectByType<PlayerCombatInput>().GetComponent<FirstPersonMotor>();
            motor.GetComponent<Health>().SetMax(1000000f); // it is not about the stragglers
            Vector3 start = motor.transform.position;
            yield return Until(() => race.Mates.Count(man => Vector3.Distance(man.transform.position, start) > 15f) > job.Racers / 2, 30f);
            Assert.That(race.Place, Is.GreaterThan(1), "he has not moved, and they are ahead of him");
            var cordon = race.GetComponent<Cordon>();
            Assert.That(cordon.Count, Is.EqualTo(race.Lane.Line.Count).And.GreaterThan(20), "soldiers line the road");
            string[] inTheWay = Object.FindObjectsByType<TownVillagerBrain>().Where(one => !one.HoldsPost && race.Lane.IsClosed(one.transform.position)).Select(one => one.name).ToArray();
            Assert.That(inTheWay, Is.Empty, "nobody of the town is on the road, nor has walked onto it since");
            var light = race.GetComponent<AllegianceLight>();
            Assert.That(race.Mates.Where(light.IsLit), Is.Empty, "whoever runs against him is not shown as his own");

            bool warned = false;
            int before = PlayerCareer.Current.Money;
            for (int corner = 0; corner < race.Corners; corner++)
            {
                Assert.That((race.Next, race.IsOver), Is.EqualTo((corner, false)));
                motor.Teleport(race.CornerAt(corner) + Vector3.up * 0.1f, 0f);
                yield return null;
                yield return null;
                warned |= race.Enemies.Any(man => light.IsLit(man, friend: false));
            }

            Assert.That(warned, Is.True, "the stragglers show as enemies");
            Assert.That(race.IsOver, Is.True);
            Assert.That(PlayerCareer.Current.Money - before, Is.EqualTo(job.Completion));
            Assert.That(PlayerCareer.Current.BestTime(job.Id), Is.GreaterThan(0f));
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
