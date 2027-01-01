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
        public IEnumerator TheyRideOutBehindHim_AndWhenAllCampsAreDown_ItIsDoneOnlyOnceHeIsHome()
        {
            Job job = JobBook.Find("march_rome").With(30, null);
            yield return SetOut(job);
            var march = Object.FindAnyObjectByType<MarchRun>();
            yield return Until(() => march.IsReady, 240f);
            Assert.That((march.Bands, march.EnemiesStanding, march.Mates.Count), Is.EqualTo((3, job.Theirs, job.Mine - 1)));
            Assert.That(march.Mates.Select(man => man.Ride), Is.All.Not.Null, "horses only");
            Assert.That(march.Mates.Count(man => man.IsArcher), Is.EqualTo((job.Mine - 1) / 3));

            MeleeCombatant player = Object.FindAnyObjectByType<PlayerCombatInput>().GetComponent<MeleeCombatant>();
            yield return RideOut(player, RomanCityLayout.WallD + 60f);
            int with = march.Mates.Count(man => Vector3.Distance(man.transform.position, player.transform.position) < 110f);
            Assert.That(with, Is.GreaterThanOrEqualTo(march.Mates.Count * 4 / 5), "they keep up through the street and the gate");

            foreach (MeleeCombatant man in march.Enemies.ToArray())
            {
                Fell(man);
            }

            yield return new WaitForSeconds(1f);
            Assert.That(march.IsOver, Is.False, "he is not home yet: he is outside the gate");
            player.Ride.Motor.Place(march.Home + Vector3.up * 0.1f, 0f);
            yield return Until(() => march.IsOver, 3f);
            Assert.That(PlayerCareer.Current.HasDone(job.Id), Is.True);
        }

        /// <summary>At a canter down the main street and out at the gate, so far from the sand (m).</summary>
        private static IEnumerator RideOut(MeleeCombatant player, float far)
        {
            float street = RomanCityLayout.MainStreets[0].Theta, end = Time.time + 90f;
            for (float d = 60f; d <= far; )
            {
                Assert.That(Time.time, Is.LessThan(end), $"he got no further than {d} m");
                Transform horse = player.Ride.transform;
                Vector3 to = ColosseumLayout.Point(street, d) - horse.position;
                to.y = 0f;
                if (to.magnitude < 8f)
                {
                    d += 10f;
                    continue;
                }

                player.Ride.Motor.Steer(0.8f, Mathf.Clamp(Vector3.SignedAngle(horse.forward, to, Vector3.up) / 25f, -1f, 1f), false);
                yield return null;
            }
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
