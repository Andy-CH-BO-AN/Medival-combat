using System.Collections;
using System.Linq;
using System.Runtime.CompilerServices;
using MedievalCombat.AI;
using MedievalCombat.App;
using MedievalCombat.Career;
using MedievalCombat.Combat;
using MedievalCombat.Jobs;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;

namespace MedievalCombat.Tests
{
#if UNITY_EDITOR
    /// <summary>With a merchant and his wagons past those who lie in wait.</summary>
    public class EscortTests
    {
        private Scene _scene;
        private EscortRun _escort;
        private MeleeCombatant _player;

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
        public IEnumerator TheyStandWhileThereAreRobbers_AThiefStruckDownGivesBackHisCrate_AndHeIsPaidWhenTheyGetThere()
        {
            Job job = JobBook.Find("escort_town");
            yield return SetOut(job);
            _escort = Object.FindAnyObjectByType<EscortRun>();
            yield return Until(() => _escort.IsReady, 60f);
            _player = Object.FindAnyObjectByType<PlayerCombatInput>().GetComponent<MeleeCombatant>();
            _player.Health.SetMax(100000f);
            _player.Health.Revive();
            _escort.Merchant.Health.SetMax(100000f);
            _escort.Merchant.Health.Revive();
            Strike(_escort.Merchant);
            Assert.That(_escort.Merchant.IsDead, Is.False, "nobody kills him with one blow");
            for (float far = 0f; far < _escort.Way.Length; far += 2f)
            {
                Vector3 at = _escort.Way.At(far);
                Assert.That(NavGround.Current.TryPlace(at, true, out Vector3 on, 1.5f) ? Mathf.Abs(on.y - at.y) : float.NaN, Is.LessThan(0.5f), $"the way lies on the ground at {far} m");
            }

            Assert.That(_escort.EnemiesStanding, Is.GreaterThan(job.Raiders * 2 / 3), "there is room for them beside the way");

            yield return Until(() => _escort.Sprung == 1, 120f, follows: true);
            float stood = _escort.Head;
            foreach (MeleeCombatant guard in _escort.Mates.Where(man => man != _escort.Merchant).ToArray())
            {
                Strike(guard); // or the thieves may never get that far
            }

            bool lost = false;
            yield return Until(() =>
            {
                Fell(one => one.Errand != null && !one.Errand.Leaves); // those who fight; the thieves get at the crates
                return lost = _escort.Cargo < _escort.CargoAtFirst;
            }, 60f);
            Assert.That(lost, Is.True);
            Assert.That(_escort.Head - stood, Is.LessThan(25f), "they do not go on while somebody robs them");
            yield return Until(() =>
            {
                Fell(one => one.Errand != null);
                return _escort.Cargo == _escort.CargoAtFirst;
            }, 3f);

            yield return Until(() =>
            {
                Fell(one => one.Errand != null);
                return _escort.IsOver;
            }, 260f, follows: true);
            Assert.That(_escort.Sprung, Is.EqualTo(3));
            Assert.That(PlayerCareer.Current.HasDone(job.Id), Is.True);
        }

        private void Fell(System.Func<DuelistBrain, bool> which)
        {
            foreach (MeleeCombatant man in _escort.Enemies.Where(man => man != null && !man.IsDead && which(man.GetComponent<DuelistBrain>())).ToArray())
            {
                Strike(man);
            }
        }

        private static void Strike(MeleeCombatant man) => man.Health.ApplyHit(new HitInfo(BodyZone.Torso, 10000f, true, man.transform.position + Vector3.up, Vector3.back, 5f, null, null));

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

        /// <param name="follows">He rides along behind the wagons.</param>
        private IEnumerator Until(System.Func<bool> done, float within, bool follows = false, [CallerLineNumber] int line = 0)
        {
            float end = Time.time + within, next = 0f;
            bool isDone = false;
            while (!(isDone = done()) && Time.time < end)
            {
                if (follows && Time.time >= next && _player.Ride != null)
                {
                    next = Time.time + 2f;
                    float at = Mathf.Max(0f, _escort.Head - 30f);
                    _player.Ride.Motor.Place(_escort.Way.At(at) + Vector3.up * 0.1f, Quaternion.LookRotation(_escort.Way.Ahead(at)).eulerAngles.y);
                }

                yield return null;
            }

            Assert.That(isDone, Is.True, $"in time: what line {line} waits for. {(_escort != null && _escort.Way != null ? $"Head {_escort.Head:0} of {_escort.Way.Length:0} m, {_escort.Stands}" : "")}");
        }
    }
#endif
}
