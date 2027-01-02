using System.Collections;
using System.Linq;
using System.Runtime.CompilerServices;
using MedievalCombat.AI;
using MedievalCombat.App;
using MedievalCombat.Arena;
using MedievalCombat.Battles;
using MedievalCombat.Career;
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
    /// <summary>Out of Rome at the head of the cavalry, and home again.</summary>
    public class MarchTests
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
        public IEnumerator TheyDrawUpOutside_RideOutOnceHeIsAtTheGate_AndWhenAllCampsAreDown_ItIsDoneOnlyOnceHeIsHome()
        {
            Job job = JobBook.Find("scouts_rome").With(30, null);
            yield return SetOut(job);
            var march = Object.FindAnyObjectByType<MarchRun>();
            yield return Until(() => march.IsReady, 240f);
            Assert.That((march.Bands, march.EnemiesStanding, march.Mates.Count), Is.EqualTo((3, job.Theirs, job.Mine - 1)));
            Assert.That(march.Mates.Select(man => man.Ride), Is.All.Not.Null, "horses only");
            Assert.That(march.Mates.Count(man => man.IsArcher), Is.EqualTo((job.Mine - 1) / 3));

            MeleeCombatant player = Object.FindAnyObjectByType<PlayerCombatInput>().GetComponent<MeleeCombatant>();
            yield return Until(() => march.AreDrawnUp, 180f);
            Assert.That(march.Mates.Count(IsOutside), Is.GreaterThanOrEqualTo(march.Mates.Count * 4 / 5), "they ride out by themselves");
            Assert.That(IsOutside(player), Is.False, "and he has not moved");
            Assert.That(march.HasSetOut, Is.False, "they wait for him");
            player.Ride.Motor.Place(march.Gate + Vector3.up * 0.1f, 0f);
            yield return Until(() => march.HasSetOut, 3f);
            Vector3 camp = march.GoesFor.Value;
            float before = march.Mates.Average(man => Vector3.Distance(man.transform.position, camp));
            yield return Until(() => march.Mates.Average(man => Vector3.Distance(man.transform.position, camp)) < before - 40f, 20f); // they go for the nearest camp without an order

            yield return Until(() => march.AreCharging, 120f);
            Assert.That(march.EnemiesStanding, Is.EqualTo(job.Theirs), "they gather out of sight of the camp, and nobody rides at it alone");
            Assert.That(march.Mates.Count(man => Vector3.Distance(man.transform.position, camp) < 220f), Is.GreaterThanOrEqualTo(march.Mates.Count * 4 / 5), "most have come when they charge");

            foreach (MeleeCombatant man in march.Enemies.ToArray())
            {
                Fell(man);
            }

            yield return new WaitForSeconds(1f);
            Assert.That(march.IsOver, Is.False, "he is not home yet: he stands at the gate");
            player.Ride.Motor.Place(march.Home + Vector3.up * 0.1f, 0f);
            yield return Until(() => march.IsOver, 3f);
            Assert.That(PlayerCareer.Current.HasDone(job.Id), Is.True);
        }

        private static bool IsOutside(MeleeCombatant man)
        {
            RomanCityLayout.Locate(man.transform.position.x, man.transform.position.z, out _, out float far);
            return far > RomanCityLayout.WallD;
        }

        private static void Fell(MeleeCombatant man) =>
            man.Health.ApplyHit(new HitInfo(BodyZone.Torso, 10000f, true, man.transform.position + Vector3.up, Vector3.back, 5f, null, null));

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
