using System.Collections;
using System.Collections.Generic;
using System.Linq;
using MedievalCombat.AI;
using MedievalCombat.Characters;
using MedievalCombat.Combat;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;

namespace MedievalCombat.Tests
{
    /// <summary>Fighters with a side: who can be hurt by whom, and squads that find their way to the enemy.</summary>
    public class SquadTests
    {
        private MountTestWorld _world;
        private GameObject _host;

        [SetUp]
        public void SetUp() => _world = new MountTestWorld();

        [TearDown]
        public void TearDown()
        {
            if (_host != null)
            {
                Object.Destroy(_host);
            }

            NavGround.Clear();
            _world.Clear();
        }

        private MeleeCombatant Fighter(int side, Vector3 at, float yaw, string weapon = "W_ArmingSword", int mount = 0)
        {
            MeleeCombatant one = _world.Fighter(at, yaw, weapon, mount);
            one.Side = side;
            return one;
        }

        private static bool Hurt(MeleeCombatant one) => one.Health.Current < one.Health.Max;

        /// <summary>A blade, an arrow and a horse each meet a friend first, and an enemy right behind him.</summary>
        [UnityTest]
        public IEnumerator BladeArrowAndHorse_PassAFriend_AndStrikeTheEnemyBehindHim()
        {
            MeleeCombatant spear = Fighter(Sides.First, new Vector3(-20f, 0f, 0f), 0f, "W_Spear_TwoHand");
            MeleeCombatant spearFriend = Fighter(Sides.First, new Vector3(-20f, 0f, 1f), 0f);
            MeleeCombatant spearEnemy = Fighter(Sides.Second, new Vector3(-20f, 0f, 1.9f), 0f);

            MeleeCombatant archer = Fighter(Sides.First, Vector3.zero, 0f, "W_Bow");
            archer.SwayScale = 0f;
            MeleeCombatant archerFriend = Fighter(Sides.First, new Vector3(0f, 0f, 4f), 0f);
            MeleeCombatant archerEnemy = Fighter(Sides.Second, new Vector3(0f, 0f, 6f), 0f);

            MeleeCombatant rider = Fighter(Sides.First, new Vector3(20f, 0f, -15f), 0f, mount: 1);
            MeleeCombatant riderFriend = Fighter(Sides.First, new Vector3(20f, 0f, 0f), 0f);
            MeleeCombatant riderEnemy = Fighter(Sides.Second, new Vector3(20f, 0f, 8f), 0f);
            yield return null;
            yield return null;

            Assert.That(spear.TryStartThrust(), Is.True, "the thrust did not start");
            // At the chest, not the helmet.
            archer.GetComponent<FirstPersonMotor>().AddLook(new Vector2(0f, -Mathf.Atan2(0.45f, 6f) * Mathf.Rad2Deg));
            Assert.That(archer.TryStartDraw(), Is.True, "the draw did not start");
            float end = Time.time + 5f;
            while (!Hurt(spearEnemy) || !Hurt(archerEnemy) || !Hurt(riderEnemy))
            {
                Assert.That(Time.time, Is.LessThan(end),
                    $"an enemy was not struck: spear {Hurt(spearEnemy)}, arrow {Hurt(archerEnemy)}, horse {Hurt(riderEnemy)}");
                if (archer.Draw >= 1f)
                {
                    archer.ReleaseShot();
                }

                rider.Ride.Motor.Steer(1f, 0f, true);
                yield return null;
            }

            Assert.That(Hurt(spearFriend), Is.False, "the spear hurt a friend");
            Assert.That(Hurt(archerFriend), Is.False, "the arrow hurt a friend");
            Assert.That(Hurt(riderFriend), Is.False, "the horse ran down a friend");
        }

        /// <summary>
        /// Longer than the usual five seconds: they walk 40 m. A wall with one gate stands between a squad and
        /// its enemy: all of them get through, and nobody ends up on top of another.
        /// </summary>
        [UnityTest]
        public IEnumerator ASquadGoesThroughTheOnlyGate_AndNobodyIsLeftBehind()
        {
            // A wall from side to side, open for 3 m at x = 16.
            _world.Box("Wall", new Vector3(-22.75f, 2f, 0f), new Vector3(74.5f, 4f, 1f));
            _world.Box("Wall", new Vector3(38.75f, 2f, 0f), new Vector3(42.5f, 4f, 1f));
            var squad = new List<MeleeCombatant>();
            for (int i = 0; i < 10; i++)
            {
                squad.Add(_world.Fighter(new Vector3(i % 5 * 1.7f - 3.4f, 0f, -12f - i / 5 * 1.7f), 0f, look: i));
            }

            MeleeCombatant enemy = _world.Fighter(new Vector3(0f, 0f, 14f), 180f);
            yield return null;
            enemy.Health.SetMax(100000f);
            NavGround.Build(new Bounds(Vector3.zero, new Vector3(120f, 20f, 80f)));
            _host = new GameObject("Host");
            var host = _host.AddComponent<Host>();
            host.Enlist(Sides.First, squad);
            host.Enlist(Sides.Second, new[] { enemy });
            foreach (MeleeCombatant man in squad)
            {
                var brain = man.GetComponent<DuelistBrain>();
                brain.Seed = squad.IndexOf(man) + 1;
                brain.enabled = true;
            }

            float end = Time.time + 25f;
            while (squad.Any(m => m.transform.position.z < 2f))
            {
                Assert.That(Time.time, Is.LessThan(end),
                    "still before the wall: " + string.Join(", ", squad.Where(m => m.transform.position.z < 2f).Select(m => m.transform.position)));
                Assert.That(squad.Max(m => m.transform.position.y), Is.LessThan(0.6f), "one stands on another");
                yield return null;
            }
        }

        [UnityTest]
        public IEnumerator WhoComesDownOnSomeonesHead_SlidesToTheGround()
        {
            MeleeCombatant under = _world.Fighter(Vector3.zero, 0f);
            MeleeCombatant over = _world.Fighter(new Vector3(0.05f, 2.2f, 0f), 0f);
            float end = Time.time + 2f;
            yield return null;
            while (over.transform.position.y > 0.1f)
            {
                Assert.That(Time.time, Is.LessThan(end), $"he still stands {over.transform.position.y:0.0} m up");
                yield return null;
            }

            Assert.That(under.transform.position.y, Is.LessThan(0.1f));
        }
    }
}
