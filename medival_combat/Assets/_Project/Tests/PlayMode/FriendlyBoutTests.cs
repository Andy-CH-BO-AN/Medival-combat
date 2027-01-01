using System.Collections;
using System.Linq;
using System.Runtime.CompilerServices;
using MedievalCombat.App;
using MedievalCombat.Battles;
using MedievalCombat.Combat;
using MedievalCombat.Jobs;
using MedievalCombat.Modes;
using MedievalCombat.Sieges;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;

namespace MedievalCombat.Tests
{
#if UNITY_EDITOR
    /// <summary>A fight among friends, which is a battle that nobody dies in.</summary>
    public class FriendlyBoutTests
    {
        private Scene _scene;

        [UnityTearDown]
        public IEnumerator TearDown()
        {
            TestClock.Restore();
            GamePause.Reset();
            BattleMatch.Prepare(null);
            Cursor.lockState = CursorLockMode.None;
            if (_scene.isLoaded)
            {
                yield return SceneManager.UnloadSceneAsync(_scene);
            }
        }

        /// <summary>In the yard of the fortress, where a battle would be a siege.</summary>
        [UnityTest]
        public IEnumerator AmongFriends_WhoFallsIsOnlyOut_AndAllOfThemGetUpAgain()
        {
            var bout = new FriendlyBout
            {
                Mates = new[] { new Foe("Soldier_RomanSoldierB", "W_Spear_TwoHand") }, Rivals = new[] { new Foe("Soldier_RomanInfantry", "W_ArmingSword", "S_Shield"), new Foe("Soldier_Bandit", "W_Longsword") },
            };
            Stock stock = Stock.Found;
            BattleMatch.Prepare(new BattlePlan
            {
                Field = DuelField.Fortress, MySize = 2, TheirSize = 2, MyShares = new[] { 1, 0, 0, 0 }, TheirShares = new[] { 1, 0, 0, 0 }, Bout = bout, Seed = 1,
                FighterPrefab = stock.FighterPrefab, Soldiers = stock.Soldiers, Weapons = stock.Weapons, Mounts = stock.Mounts,
            });
            string path = $"Assets/_Project/Scenes/{BattleSettings.SceneOf(DuelField.Fortress)}.unity";
            yield return UnityEditor.SceneManagement.EditorSceneManager.LoadSceneAsyncInPlayMode(path, new LoadSceneParameters(LoadSceneMode.Additive));
            _scene = SceneManager.GetSceneByPath(path);
            TestClock.Fast();
            BattleMatch match = BattleMatch.Active;
            yield return Until(() => match.Current == BattleMatch.State.Fighting, 10f);
            Assert.That((match.Siege, match.Standing(true), match.Standing(false), match.Civilians.Count), Is.EqualTo(((Siege)null, 2, 2, 0)));
            Assert.That(match.Men(false).Concat(match.Men(true)).Select(man => man.transform.position.magnitude), Is.All.LessThan(12f), "face to face, not at the gates");
            Assert.That(match.GetComponentsInChildren<Animator>().Length, Is.GreaterThan(3 + 5), "people have come to look on");

            Fell(match.Player);
            foreach (MeleeCombatant rival in match.Men(false))
            {
                Fell(rival);
            }

            Assert.That((match.Current, match.Won), Is.EqualTo((BattleMatch.State.Over, true)));
            yield return Until(() => match.ShowingResult, 5f);
            Assert.That(match.Men(true).Concat(match.Men(false)).Select(man => man.IsDead), Is.All.False);
            Assert.That(match.Spectator.enabled, Is.False, "he sees with his own eyes");
        }

        private static void Fell(MeleeCombatant man) =>
            man.Health.ApplyHit(new HitInfo(BodyZone.Torso, 10000f, true, man.transform.position + Vector3.up, Vector3.back, 5f, null, null));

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
