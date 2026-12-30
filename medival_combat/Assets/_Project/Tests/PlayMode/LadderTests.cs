using System.Collections;
using System.Collections.Generic;
using System.Linq;
using MedievalCombat.AI;
using MedievalCombat.Arena;
using MedievalCombat.Characters;
using MedievalCombat.Climbing;
using MedievalCombat.Combat;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;

namespace MedievalCombat.Tests
{
    /// <summary>Watchtowers and gatehouses: up and down their ladders, the fight over them, and what soldiers do with them by themselves.</summary>
    public class LadderTests
    {
        private static readonly Ladder.Plan Plan = new Ladder.Plan { Deck = 4.4f, Rail = 1.75f, Foot = 2.6f };

        private MountTestWorld _world;
        private readonly List<GameObject> _made = new List<GameObject>();
        private Scene _scene;

        [SetUp]
        public void SetUp() => _world = new MountTestWorld();

        [UnityTearDown]
        public IEnumerator TearDown()
        {
            foreach (GameObject one in _made.Where(o => o != null))
            {
                Object.Destroy(one);
            }

            _made.Clear();
            NavGround.Clear();
            _world.Clear();
            if (_scene.isLoaded)
            {
                yield return SceneManager.UnloadSceneAsync(_scene);
            }
        }

        /// <summary>A bare tower: what there is to stand on, and its ladder on the side away from +Z.</summary>
        private Ladder Tower(Vector3 at)
        {
            foreach (Ladder.Piece piece in Ladder.Solids(Plan))
            {
                _world.Box("Tower", at + piece.Middle, piece.Size).transform.rotation = piece.Turned;
            }

            Ladder ladder = Ladder.Raise(null, at, Quaternion.identity, Plan);
            _made.Add(ladder.gameObject);
            return ladder;
        }

        private static IEnumerator Climb(Climber[] men, float way, System.Func<Climber, bool> there, float seconds, string where)
        {
            float end = Time.time + seconds;
            while (!men.All(there))
            {
                Assert.That(Time.time, Is.LessThan(end), $"not {where}: " + string.Join(", ", men.Where(m => !there(m)).Select(m => m.transform.position)));
                foreach (Climber man in men.Where(m => m.Current != null))
                {
                    man.Steer(way);
                }

                yield return null;
            }
        }

        [UnityTest]
        public IEnumerator WhoStandsAtTheTop_KicksTheClimberDown_AndTheFallHurts()
        {
            Ladder ladder = Tower(Vector3.zero);
            MeleeCombatant climber = _world.Fighter(ladder.Foot, 0f), keeper = _world.Fighter(ladder.Mouth, 180f);
            yield return null;
            yield return null;
            Climber hands = Climber.Of(climber);
            Assert.That(hands.TryTake(ladder), Is.True, "he did not take hold of it");
            yield return Climb(new[] { hands }, 1f, m => m.Height >= ladder.Highest - 0.02f, 9f, "at the top");
            Assert.That(climber.TryStartAttack(SwingDirection.Down) || climber.TryStartKick(), Is.False, "he fights with both hands on the rungs");
            Assert.That(climber.Health.Current, Is.EqualTo(climber.Health.Max));

            Assert.That(keeper.TryStartKick(), Is.True, "the kick did not start");
            float end = Time.time + 1.5f;
            while (climber.OnLadder != null)
            {
                Assert.That(Time.time, Is.LessThan(end), "the kick did not throw him off");
                yield return null;
            }

            float kicked = climber.Health.Current;
            end = Time.time + 3f;
            while (climber.transform.position.y > 0.2f || climber.Health.Current >= kicked)
            {
                Assert.That(Time.time, Is.LessThan(end), $"at {climber.transform.position} with {climber.Health.Current:0} of {kicked:0}: he did not fall, or it did not hurt");
                yield return null;
            }

            Assert.That(ladder.Climbers, Is.Empty, "the ladder is not free again");
        }

        [UnityTest]
        public IEnumerator TwoClimbOneBehindTheOther_AndBothGetOnTheDeck()
        {
            Ladder ladder = Tower(Vector3.zero);
            MeleeCombatant first = _world.Fighter(ladder.Foot, 0f), second = _world.Fighter(ladder.Foot + Vector3.back * 1.2f, 0f);
            yield return null;
            yield return null;
            Climber upper = Climber.Of(first), lower = Climber.Of(second);
            Assert.That(upper.TryTake(ladder), Is.True, "he did not take hold of it");
            Assert.That(ladder.HasRoomBelow, Is.False, "room for another in the same place");
            yield return Climb(new[] { upper }, 1f, _ => ladder.HasRoomBelow, 4f, "out of the way");
            second.GetComponent<FirstPersonMotor>().Teleport(ladder.Foot + Vector3.up * 0.03f, 0f);
            yield return null;
            Assert.That(lower.TryTake(ladder), Is.True, "there is no room below him");
            Climber[] both = { upper, lower };
            yield return Climb(both, 1f, m => m.Current == null && ladder.Holds(m.transform.position), 14f, "on the deck");
        }

        /// <summary>A stretch of the fortress's wall with its breastwork, and a ladder set against it.</summary>
        [UnityTest]
        public IEnumerator UpAgainstAWall_HeClimbsOverTheBreastwork_AndStandsOnTheWalk()
        {
            Ladder.Plan plan = Fortress.WallLadder;
            _world.Box("Wall", new Vector3(0f, plan.Walk * 0.5f, 1.4f), new Vector3(6f, plan.Walk, 2.8f));
            _world.Box("Breastwork", new Vector3(0f, plan.Deck - (plan.Deck - plan.Walk) * 0.5f, plan.Breastwork * 0.5f), new Vector3(6f, plan.Deck - plan.Walk, plan.Breastwork));
            Ladder ladder = Ladder.Raise(null, Vector3.zero, Quaternion.identity, plan);
            _made.Add(ladder.gameObject);
            MeleeCombatant man = _world.Fighter(ladder.Foot, 0f);
            yield return null;
            yield return null;
            Climber hands = Climber.Of(man);
            Assert.That(hands.TryTake(ladder), Is.True, "he did not take hold of it");
            yield return Climb(new[] { hands }, 1f, m => m.Current == null && m.transform.position.z > plan.Breastwork, 14f, "over the wall");
            float end = Time.time + 2f;
            while (!man.GetComponent<CharacterController>().isGrounded || Mathf.Abs(man.transform.position.y - plan.Walk) > 0.15f)
            {
                Assert.That(Time.time, Is.LessThan(end), $"at {man.transform.position}: he does not stand on the walk");
                yield return null;
            }

            Assert.That(man.Health.Current, Is.EqualTo(man.Health.Max), "getting over it hurt him");
        }

        /// <summary>The enemy stands far along the wall, out of their sight, so that nobody goes up for having seen him.</summary>
        [UnityTest]
        public IEnumerator ASquadWhoseWayLeadsUpALadder_GoesUp_WithNoEnemyInSight()
        {
            Ladder.Plan plan = Fortress.WallLadder;
            _world.Box("Wall", new Vector3(20f, plan.Walk * 0.5f, 1.4f), new Vector3(50f, plan.Walk, 2.8f));
            _world.Box("Breastwork", new Vector3(20f, (plan.Deck + plan.Walk) * 0.5f, plan.Breastwork * 0.5f), new Vector3(50f, plan.Deck - plan.Walk, plan.Breastwork));
            Ladder ladder = Ladder.Raise(null, Vector3.zero, Quaternion.identity, plan);
            _made.Add(ladder.gameObject);
            MeleeCombatant[] men = Enumerable.Range(0, 3).Select(i => _world.Fighter(new Vector3(i * 1.7f - 1.7f, 0f, -7f), 0f, look: i)).ToArray();
            MeleeCombatant enemy = _world.Fighter(new Vector3(40f, plan.Walk + 0.05f, 1.6f), 180f);
            yield return null;
            NavGround.Build(new Bounds(new Vector3(20f, 2f, 0f), new Vector3(100f, 20f, 60f)));
            NavGround.Current.AddClimb(ladder.Foot, ladder.Mouth, 1f);
            var host = new GameObject("Host").AddComponent<Host>();
            _made.Add(host.gameObject);
            host.Enlist(Sides.First, men);
            host.Enlist(Sides.Second, new[] { enemy });
            foreach (MeleeCombatant man in men)
            {
                var brain = man.GetComponent<DuelistBrain>();
                brain.Seed = System.Array.IndexOf(men, man) + 1;
                brain.enabled = true;
            }

            // One behind the other, and the first is four metres up: some ten seconds for three.
            float end = Time.time + 20f;
            while (men.Any(m => m.OnLadder != null || m.transform.position.y < plan.Walk - 0.3f))
            {
                Assert.That(Time.time, Is.LessThan(end), "not up on the wall: " + string.Join(", ", men.Select(m => m.transform.position)));
                yield return null;
            }
        }

        [UnityTest]
        public IEnumerator AShieldOverheadTakesTheKickFromAbove()
        {
            Ladder ladder = Tower(Vector3.zero);
            MeleeCombatant climber = _world.Fighter(ladder.Foot, 0f, shield: 1), keeper = _world.Fighter(ladder.Mouth, 180f);
            yield return null;
            yield return null;
            Climber hands = Climber.Of(climber);
            Assert.That(hands.TryTake(ladder), Is.True, "he did not take hold of it");
            Assert.That(climber.HoldShieldOverhead(true), Is.True, "his shield does not go up");
            yield return Climb(new[] { hands }, 1f, m => m.Height >= ladder.Highest - 0.1f, 14f, "at the top");
            hands.Steer(0f);

            float health = climber.Health.Current;
            bool stopped = false;
            void Met(CombatContact c) => stopped |= c.Type == ContactType.Blocked && c.Defender == climber;
            MeleeCombatant.AnyContact += Met;
            try
            {
                Assert.That(keeper.TryStartKick(), Is.True, "the kick did not start");
                float end = Time.time + 2f;
                while (!stopped)
                {
                    Assert.That(Time.time, Is.LessThan(end), "the kick did not meet the shield");
                    yield return null;
                }
            }
            finally
            {
                MeleeCombatant.AnyContact -= Met;
            }

            Assert.That(climber.OnLadder, Is.EqualTo(ladder), "the kick threw him off all the same");
            Assert.That(climber.Health.Current, Is.EqualTo(health), "the shield let the kick through");
        }

        /// <summary>
        /// An archer with a tower near him and his enemy far off shoots from up there. Whoever has only a sword
        /// goes up after the enemy on another tower. Longer than the usual five seconds: they walk there and climb.
        /// </summary>
        [UnityTest]
        public IEnumerator AnArcherShootsFromATower_AndASwordsmanClimbsUpToHisEnemy()
        {
            Ladder post = Tower(Vector3.zero), held = Tower(new Vector3(60f, 0f, 0f));
            MeleeCombatant archer = _world.Fighter(new Vector3(0f, 0f, -7f), 0f, "W_Bow"), below = _world.Fighter(new Vector3(-3f, 0f, -34f), 0f);
            MeleeCombatant swordsman = _world.Fighter(new Vector3(60f, 0f, -8f), 0f), above = _world.Fighter(held.Deck + Vector3.up * 0.05f, 180f);
            yield return null;
            NavGround.Build(new Bounds(new Vector3(30f, 2f, 0f), new Vector3(140f, 20f, 90f)));
            var host = new GameObject("Host").AddComponent<Host>();
            _made.Add(host.gameObject);
            host.Enlist(Sides.First, new[] { archer });
            host.Enlist(Sides.Second, new[] { below });
            archer.SwayScale = 0f;
            float shotFrom = float.NaN;
            archer.ShotFired += arrow =>
            {
                shotFrom = archer.transform.position.y;
                _made.Add(arrow.gameObject);
            };
            swordsman.GetComponent<DuelistBrain>().Opponent = above;
            foreach (MeleeCombatant one in new[] { archer, swordsman })
            {
                var brain = one.GetComponent<DuelistBrain>();
                brain.Seed = 7;
                brain.enabled = true;
            }

            float end = Time.time + 25f;
            while (float.IsNaN(shotFrom) || Ladder.Under(swordsman.transform.position) != held)
            {
                Assert.That(Time.time, Is.LessThan(end), $"shot from {shotFrom} m, archer at {archer.transform.position}, swordsman at {swordsman.transform.position}");
                yield return null;
            }

            Assert.That(shotFrom, Is.EqualTo(post.Deck.y).Within(0.3f), "he shot from the ground");
        }

        /// <summary>All of them at the same time, up and down again. Longer than the usual five seconds: that is how high they are.</summary>
        [UnityTest]
        public IEnumerator EveryTowerOfATown_CanBeClimbedAndLeftAgain([Values("MedievalTown", "Explore_VikingTown")] string town)
        {
            string path = $"Assets/_Project/Scenes/{town}.unity";
            yield return UnityEditor.SceneManagement.EditorSceneManager.LoadSceneAsyncInPlayMode(path, new LoadSceneParameters(LoadSceneMode.Additive));
            _scene = SceneManager.GetSceneByPath(path);
            yield return null;
            foreach (TownVillagerBrain one in Object.FindObjectsByType<TownVillagerBrain>())
            {
                one.gameObject.SetActive(false); // the whole town takes longer than those who climb
            }

            Ladder[] ladders = Ladder.All.ToArray();
            Assert.That(ladders, Is.Not.Empty, "there is no tower to climb");
            Climber[] men = ladders.Select(l => Climber.Of(_world.Fighter(l.Foot + Vector3.up * 0.4f, l.transform.eulerAngles.y))).ToArray();
            yield return new WaitForSeconds(0.4f);
            for (int i = 0; i < men.Length; i++)
            {
                Assert.That(men[i].TryTake(ladders[i]), Is.True, $"tower {i}: no hold of the ladder from {men[i].transform.position}, its foot is at {ladders[i].Foot}");
            }

            Ladder LadderOf(Climber man) => ladders[System.Array.IndexOf(men, man)];
            yield return Climb(men, 1f, m => m.Current == null && LadderOf(m).Holds(m.transform.position), 14f, "on the deck");
            yield return new WaitForSeconds(0.5f);
            for (int i = 0; i < men.Length; i++)
            {
                Assert.That(ladders[i].Holds(men[i].transform.position), Is.True, $"tower {i}: he fell through the deck");
                Assert.That(men[i].TryTake(ladders[i]), Is.True, $"tower {i}: no hold of the ladder from the deck");
            }

            yield return Climb(men, -1f, m => m.Current == null, 14f, "down again");
            foreach (Climber man in men)
            {
                Assert.That((man.transform.position - LadderOf(man).Foot).magnitude, Is.LessThan(1f), "he did not get off at the foot");
                var fighter = man.GetComponent<MeleeCombatant>();
                Assert.That(fighter.Health.Current, Is.EqualTo(fighter.Health.Max), "climbing down hurt him");
            }
        }
    }
}
