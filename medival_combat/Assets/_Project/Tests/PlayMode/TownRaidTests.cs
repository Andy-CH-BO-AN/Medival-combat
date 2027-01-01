using System.Collections;
using System.Linq;
using MedievalCombat.AI;
using MedievalCombat.Battles;
using MedievalCombat.Characters;
using MedievalCombat.Climbing;
using MedievalCombat.Combat;
using MedievalCombat.Raids;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;

namespace MedievalCombat.Tests
{
    /// <summary>Bandits fall upon a town: the bell, who goes where, and that all is as before afterwards.</summary>
    public class TownRaidTests
    {
        private const string Town = "Assets/_Project/Scenes/MedievalTown.unity";

        private Scene _scene;
        private RaidSettings _settings;
        private bool _hardcore;

        [SetUp]
        public void SetUp()
        {
            _hardcore = BattleSettings.Hardcore;
            BattleSettings.Hardcore = false;
        }

        [TearDown]
        public void TearDown()
        {
            BattleSettings.Hardcore = _hardcore;
            TestClock.Restore();
            NavGround.Clear();
            Object.Destroy(_settings);
            if (_scene.isLoaded)
            {
                SceneManager.UnloadSceneAsync(_scene);
            }
        }

        /// <summary>
        /// The raid is cut short as soon as everybody is on his way. Longer than the usual five seconds: the
        /// ground of a whole town is worked out in the background first.
        /// </summary>
        [UnityTest]
        public IEnumerator TheBellCallsTheGuardsToTheGates_AndAfterwardsAllIsAsBefore()
        {
            yield return UnityEditor.SceneManagement.EditorSceneManager.LoadSceneAsyncInPlayMode(Town, new LoadSceneParameters(LoadSceneMode.Additive));
            _scene = SceneManager.GetSceneByPath(Town);
            var raids = Object.FindAnyObjectByType<TownRaids>();
            _settings = Object.Instantiate(raids.Settings);
            _settings.raidersPerGuard = 0.5f;
            _settings.bandAfterBell = Vector2.zero;
            raids.Settings = _settings;
            raids.Seed = 7;
            var decided = new System.Collections.Generic.List<bool>();
            raids.Decided += decided.Add;
            raids.RaidNow();
            MeleeCombatant player = Object.FindAnyObjectByType<PlayerCombatInput>().GetComponent<MeleeCombatant>();
            float end = Time.realtimeSinceStartup + 60f;
            while (raids.Raiders < 15)
            {
                Assert.That(Time.realtimeSinceStartup, Is.LessThan(end), $"{raids.Current} with {raids.Raiders} raiders");
                yield return null;
            }

            TestClock.Fast();
            Assert.That(raids.Strokes, Is.GreaterThan(0), "no bell");
            Assert.That(raids.Guards, Is.EqualTo(30));
            Assert.That(player.Side, Is.EqualTo(Sides.Townsfolk), "the town would strike the player who helps it");
            DuelistBrain[] called = MeleeCombatant.All.Select(m => m.GetComponent<DuelistBrain>()).Where(b => b != null && b.Station != null).ToArray();
            Assert.That(called.Length, Is.EqualTo(30), "every guard has a post");
            Assert.That(called.Count(b => b.Station.Tower != null), Is.EqualTo(11), "seven archers on the towers and four who go up");
            MeleeCombatant[] raiders = MeleeCombatant.All.Where(m => m.Side == Sides.Raiders).ToArray();
            Assert.That(raiders.Length, Is.EqualTo(15));

            player.GetComponent<FirstPersonMotor>().Teleport(raiders[0].transform.position + Vector3.right * 6f, 0f);
            var light = raids.GetComponent<AllegianceLight>();
            for (float until = Time.time + 1f; !light.IsLit(raiders[0], friend: false);)
            {
                Assert.That(Time.time, Is.LessThan(until), "nobody tells the player that this is a raider");
                yield return null;
            }

            foreach (MeleeCombatant raider in raiders)
            {
                raider.Health.ApplyHit(new HitInfo(BodyZone.Head, 1000f, true, raider.transform.position, Vector3.forward, 0f, null, null));
            }

            end = Time.time + 60f;
            while (raids.Current != TownRaids.State.Quiet)
            {
                Assert.That(Time.time, Is.LessThan(end), "not home: " + string.Join(", ", called.Where(b => b.enabled).Select(b => $"{b.name} at {b.transform.position}")));
                yield return null;
            }

            Assert.That(decided, Is.EqualTo(new[] { true }), "the town has held, and is told so once");
            Assert.That(player.Side, Is.EqualTo(Sides.None));
            Assert.That(called.All(b => !b.enabled && b.GetComponent<TownVillagerBrain>().enabled), Is.True, "a guard is still at war");
            Assert.That(called.Count(b => Ladder.Under(b.transform.position) != null), Is.EqualTo(7), "the archers who live up there are there again, and only they");
        }
    }
}
