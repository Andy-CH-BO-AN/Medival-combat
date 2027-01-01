using System.Collections;
using System.Linq;
using System.Runtime.CompilerServices;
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
    /// <summary>Six with bare hands, each against all the others.</summary>
    public class FreeForAllTests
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
        public IEnumerator EverybodyFightsEverybody_AndHeHasWonOnlyWhenHeIsTheLast()
        {
            Job job = Bouts.Brawl(GameScenes.ExploreFortress, null, 10, false);
            Stock stock = Stock.Found;
            BattleMatch.Prepare(new BattlePlan
            {
                Field = DuelField.Fortress, MySize = 1, TheirSize = job.Bout.Rivals.Length, MyShares = new[] { 1, 0, 0, 0 }, TheirShares = new[] { 1, 0, 0, 0 }, Bout = job.Bout, Seed = 1,
                FighterPrefab = stock.FighterPrefab, Soldiers = stock.Soldiers, Weapons = stock.Weapons, Mounts = stock.Mounts,
            });
            string path = $"Assets/_Project/Scenes/{BattleSettings.SceneOf(DuelField.Fortress)}.unity";
            yield return UnityEditor.SceneManagement.EditorSceneManager.LoadSceneAsyncInPlayMode(path, new LoadSceneParameters(LoadSceneMode.Additive));
            _scene = SceneManager.GetSceneByPath(path);
            TestClock.Fast();
            BattleMatch match = BattleMatch.Active;
            yield return Until(() => match.Current == BattleMatch.State.Fighting, 10f);
            MeleeCombatant[] all = match.Men(true).Concat(match.Men(false)).ToArray();
            Assert.That(all.Length, Is.EqualTo(6));
            Assert.That(all.SelectMany(one => all.Where(other => other != one), Sides.AreEnemies), Is.All.True);

            match.Player.Health.SetMax(1000000f);
            MeleeCombatant[] rivals = match.Men(false).ToArray();
            yield return Until(() => rivals.Any(one => one.Health.Current < one.Health.Max), 30f); // the player has not raised a hand: they are at each other
            foreach (MeleeCombatant rival in rivals)
            {
                Assert.That(match.Current, Is.EqualTo(BattleMatch.State.Fighting), "one is left");
                Fell(rival);
            }

            Assert.That((match.Current, match.Won), Is.EqualTo((BattleMatch.State.Over, true)));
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
