using System.Collections;
using System.Collections.Generic;
using System.Linq;
using System.Runtime.CompilerServices;
using MedievalCombat.AI;
using MedievalCombat.App;
using MedievalCombat.Battles;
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
    /// <summary>Whom the player has hired, where the fortress is held.</summary>
    public class HiredInSiegeTests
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

        [UnityTest]
        public IEnumerator WhomHeHasHired_StandInHisOwnSquadOfTheGarrison_BesidesAllTheOthers()
        {
            var came = new Dictionary<int, MeleeCombatant>();
            Foe[] hired = Company.Kinds.Take(2).Select(kind => kind.Body).ToArray();
            Stock stock = Stock.Found;
            BattleMatch.Prepare(new BattlePlan
            {
                Field = DuelField.Fortress, Attackers = 10, Defenders = 10, Civilians = 1, MyShares = new[] { 1, 0, 0, 0 }, TheirShares = new[] { 1, 0, 0, 0 }, Seed = 1,
                Hired = hired, HiredCame = came.Add,
                FighterPrefab = stock.FighterPrefab, Soldiers = stock.Soldiers, Weapons = stock.Weapons, Mounts = stock.Mounts,
            });
            string path = $"Assets/_Project/Scenes/{BattleSettings.SceneOf(DuelField.Fortress)}.unity";
            yield return UnityEditor.SceneManagement.EditorSceneManager.LoadSceneAsyncInPlayMode(path, new LoadSceneParameters(LoadSceneMode.Additive));
            _scene = SceneManager.GetSceneByPath(path);
            TestClock.Fast();
            BattleMatch match = BattleMatch.Active;
            yield return Until(() => match.Current == BattleMatch.State.Fighting, 20f);
            Assert.That(match.Men(true).Count, Is.EqualTo(10 + hired.Length));
            Assert.That(came.OrderBy(one => one.Key).Select(one => one.Value.Weapon.name), Is.EqualTo(hired.Select(foe => foe.Weapon)), "each is told of by his own number");
            Squad his = match.Orders.Of(PlayerOrders.Group.Mine).Single();
            Assert.That(his.Members.Select(man => man.GetComponent<MeleeCombatant>()), Is.SupersetOf(came.Values));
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
