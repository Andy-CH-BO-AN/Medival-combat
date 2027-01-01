using System.Collections;
using System.Linq;
using System.Runtime.CompilerServices;
using MedievalCombat.AI;
using MedievalCombat.App;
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
    /// <summary>With a troop of riders after those who roam outside.</summary>
    public class SweepTests
    {
        private Scene _scene;
        private bool _hardcore;

        [SetUp]
        public void SetUp()
        {
            _hardcore = BattleSettings.Hardcore;
            BattleSettings.Hardcore = false;
        }

        [UnityTearDown]
        public IEnumerator TearDown()
        {
            BattleSettings.Hardcore = _hardcore;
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
        public IEnumerator WhoIsLeftOfABand_RunsToTheLastOne_AndItIsWonWhenNobodyIsLeft()
        {
            Job job = JobBook.Find("scouts_fortress").With(10, null);
            yield return SetOut(job);
            var sweep = Object.FindAnyObjectByType<SweepRun>();
            yield return Until(() => sweep.IsReady, 60f);
            Assert.That((sweep.Bands, sweep.EnemiesStanding, sweep.Mates.Count), Is.EqualTo((2, job.Theirs, job.Mine - 1)));
            MeleeCombatant player = Object.FindAnyObjectByType<PlayerCombatInput>().GetComponent<MeleeCombatant>();
            Assert.That(sweep.Mates.Concat(sweep.Enemies).Append(player).Select(man => man.Ride), Is.All.Not.Null, "all of them ride");
            var light = sweep.GetComponent<AllegianceLight>();
            yield return null;
            Assert.That(sweep.Mates.Any(man => light.IsLit(man, friend: true)), Is.True, "nobody tells him which riders are his");

            MeleeCombatant[] first = sweep.Enemies.Take(job.Theirs / sweep.Bands).ToArray();
            MeleeCombatant runs = first[^1];
            foreach (MeleeCombatant man in first.SkipLast(1))
            {
                Fell(man);
            }

            Vector3 from = runs.transform.position;
            yield return Until(() => runs.IsDead || Vector3.Distance(from, runs.transform.position) > 15f, 20f);
            Assert.That(runs.GetComponent<DuelistBrain>().Station?.Races, Is.True, "he is off to tell the others");
            while (sweep.EnemiesStanding > 0)
            {
                foreach (MeleeCombatant man in sweep.Enemies.Where(man => man != null && !man.IsDead).ToArray())
                {
                    Fell(man);
                }

                yield return null;
            }

            yield return Until(() => sweep.IsOver, 2f);
            Assert.That(PlayerCareer.Current.HasDone(job.Id), Is.True);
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
