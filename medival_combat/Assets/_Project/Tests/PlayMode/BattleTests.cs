using System.Collections;
using System.Collections.Generic;
using System.Linq;
using MedievalCombat.AI;
using MedievalCombat.App;
using MedievalCombat.Battles;
using MedievalCombat.Combat;
using MedievalCombat.Modes;
using MedievalCombat.Mounts;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;

namespace MedievalCombat.Tests
{
#if UNITY_EDITOR
    /// <summary>The battle of squads: who takes the field, and how it goes from drawing up to its end. The row that leads to it is in <see cref="ArenaLobbyTests"/>.</summary>
    public class BattleTests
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
            BattleMatch.Prepare(null);
            Cursor.lockState = CursorLockMode.None;
            if (_scene.isLoaded)
            {
                yield return SceneManager.UnloadSceneAsync(_scene);
            }
        }

        private static T Load<T>(string path) where T : Object => UnityEditor.AssetDatabase.LoadAssetAtPath<T>("Assets/_Project/" + path);

        [Test]
        public void AnArmy_IsAsManyAsAsked_WithRidersApart_AndTheBestInTheLead()
        {
            var soldiers = Load<SoldierRoster>("Data/SoldierRoster.asset");
            var weapons = Load<WeaponCatalog>("Data/Weapons/WeaponCatalog.asset");
            var shares = new[] { 2, 1, 1, 1 };
            foreach (int size in BattleSettings.Sizes)
            {
                Assert.That(Army.Count(size, shares, int.MaxValue).Sum(), Is.EqualTo(size));
            }

            int[] few = Army.Count(50, shares, 5);
            Assert.That((few.Sum(), few[(int)TroopKind.Rider]), Is.EqualTo((50, 5)), "riders over the most go on foot");
            Assert.That(Army.Count(10, new int[4], 0)[(int)TroopKind.Sword], Is.EqualTo(10), "nothing picked: swords");

            List<List<FighterPick>> squads = Army.Muster(few, soldiers, weapons, new System.Random(1));
            Assert.That(squads.Sum(s => s.Count), Is.EqualTo(50));
            foreach (List<FighterPick> squad in squads)
            {
                Assert.That(squad.Select(man => man.Mount > 0).Distinct().Count(), Is.EqualTo(1), "all ride or none");
                Assert.That(soldiers.Stats(squad[0].Look).tier, Is.GreaterThanOrEqualTo(SoldierTier.Elite));
                Assert.That(squad.Skip(1).Select(man => soldiers.Stats(man.Look).tier), Is.All.InRange(SoldierTier.Soldier, SoldierTier.Veteran));
            }
        }

        /// <summary>Everybody falls by the test's own hand, long before the two sides meet, so it goes the same way every time.</summary>
        [UnityTest]
        public IEnumerator WhenYouFall_YouWatchAComrade_UntilOneSideIsGone()
        {
            var plan = new BattlePlan
            {
                Field = DuelField.Grassland, Size = 5, Shares = new[] { 1, 0, 0, 0 }, Seed = 1,
                FighterPrefab = Load<GameObject>("Prefabs/Duelist.prefab"), Soldiers = Load<SoldierRoster>("Data/SoldierRoster.asset"),
                Weapons = Load<WeaponCatalog>("Data/Weapons/WeaponCatalog.asset"), Mounts = Load<MountRoster>("Data/MountRoster.asset"),
            };
            BattleMatch.Prepare(plan);
            string path = $"Assets/_Project/Scenes/{plan.Scene}.unity";
            yield return UnityEditor.SceneManagement.EditorSceneManager.LoadSceneAsyncInPlayMode(path, new LoadSceneParameters(LoadSceneMode.Additive));
            _scene = SceneManager.GetSceneByPath(path);
            TestClock.Fast();
            BattleMatch match = BattleMatch.Active;
            Assert.That(match, Is.Not.Null);
            yield return Until(() => match.Current == BattleMatch.State.Fighting, 10f);
            Assert.That((match.Standing(true), match.Standing(false)), Is.EqualTo((5, 5)));
            Assert.That(match.Men(true), Has.Member(match.Player));
            Assert.That(match.Men(true).Select(m => m.Side), Is.All.EqualTo(Sides.First));
            Assert.That(match.Men(false).Select(m => m.Side), Is.All.EqualTo(Sides.Second));
            Assert.That(Object.FindObjectsByType<DuelistBrain>().Length, Is.EqualTo(9), "the opponent of the duel is not there");

            var lights = match.GetComponent<AllegianceLight>();
            MeleeCombatant mate = match.Men(true).First(m => m != match.Player);
            Assert.That(lights.IsLit(mate), Is.True, "a friend close by");
            Assert.That(match.Men(false).Any(lights.IsLit), Is.False, "too far off to tell");
            BattleSettings.Hardcore = true;
            yield return null;
            Assert.That(lights.IsLit(mate), Is.False, "nothing tells them apart in the hardcore mode");

            Fell(match.Player);
            yield return Until(() => match.Spectator.enabled, 5f);
            Assert.That(match.Current, Is.EqualTo(BattleMatch.State.Fighting), "the others fight on");
            Assert.That(match.Men(true).Where(m => !m.IsDead), Has.Member(match.Spectator.Watched));
            Assert.That(match.Player.GetComponent<SoldierBody>().ShowsOwnHead, Is.True, "he is seen from outside now");

            foreach (MeleeCombatant enemy in match.Men(false))
            {
                Fell(enemy);
            }

            Assert.That((match.Current, match.Won), Is.EqualTo((BattleMatch.State.Over, true)));
        }

        private static void Fell(MeleeCombatant man) =>
            man.Health.ApplyHit(new HitInfo(BodyZone.Torso, 10000f, true, man.transform.position + Vector3.up, Vector3.back, 5f, null, null));

        private static IEnumerator Until(System.Func<bool> done, float within)
        {
            float end = Time.time + within;
            while (!done() && Time.time < end)
            {
                yield return null;
            }

            Assert.That(done(), Is.True, "in time");
        }
    }
#endif
}
