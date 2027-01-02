using System.Collections;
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
    /// <summary>Shooting at targets against three others.</summary>
    public class ButtsTests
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

        [Test]
        public void TheNearerTheMiddle_TheMoreItIsWorth()
        {
            Assert.That(ArcheryButt.WorthAt(0f), Is.EqualTo(5));
            Assert.That(ArcheryButt.WorthAt(0.4f), Is.EqualTo(3));
            Assert.That(ArcheryButt.WorthAt(0.95f), Is.EqualTo(1));
        }

        [UnityTest]
        public IEnumerator EverybodyShootsAtHisOwnTarget_AndThePlaceDecidesThePay()
        {
            yield return SetOut(JobBook.Find("butts"));
            var match = Object.FindAnyObjectByType<ButtsRun>();
            yield return Until(() => match.IsOpen, 90f);
            MeleeCombatant player = Object.FindAnyObjectByType<PlayerCombatInput>().GetComponent<MeleeCombatant>();
            Assert.That(player.Arrows.Left(ArrowKind.Plain), Is.EqualTo(2));
            ArcheryButt mine = match.TargetOf(match.PlayersLane);
            WeaponDefinition bow = player.Weapon;
            Arrow arrow = Object.Instantiate(bow.ArrowPrefab);
            arrow.Launch(player, bow, mine.Middle + mine.transform.forward * 3f, -mine.transform.forward * 50f);
            yield return Until(() => !arrow.IsFlying, 2f);
            Assert.That(mine.Holds(arrow), Is.True, "it sticks in the target");
            Assert.That(mine.Worth(arrow), Is.EqualTo(5));

            yield return Until(() => match.IsOver, 300f); // he does not shoot, and they do not wait for him for ever
            Assert.That(match.PointsOf(2) + match.PointsOf(3) + match.PointsOf(0), Is.GreaterThan(40), "the others know how to shoot");
            Assert.That(match.PointsOf(3), Is.GreaterThan(match.PointsOf(0)), "the marksman better than the recruit");
            Assert.That(match.Place, Is.EqualTo(4));
            Assert.That(Duty.Score.Share, Is.Zero);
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
