using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using MedievalCombat.AI;
using MedievalCombat.Characters;
using MedievalCombat.Combat;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;
using Object = UnityEngine.Object;

namespace MedievalCombat.Tests
{
    /// <summary>Those who run through a city behind one of them: when all of them fight, when they run on, and who leads.</summary>
    public class PackTests
    {
        private static readonly Vector3 Goal = new Vector3(0f, 0f, 45f);

        private MountTestWorld _world;
        private GameObject _host;
        private Pack _pack;
        private List<DuelistBrain> _men;
        private readonly List<(MeleeCombatant one, float life)> _enemies = new List<(MeleeCombatant one, float life)>();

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
            _enemies.Clear();
            _world.Clear();
        }

        /// <summary>So many of them, two abreast behind the first, and he is on his way to the goal. What is to be in the way has to stand there before.</summary>
        private IEnumerator SetOff(int count, Vector3 goal)
        {
            var men = new List<MeleeCombatant>();
            for (int i = 0; i < count; i++)
            {
                men.Add(_world.Fighter(new Vector3(i == 0 ? 0f : i % 2 * 1.6f - 0.8f, 0f, 1f - 1.6f * ((i + 1) / 2)), 0f, look: i));
            }

            yield return null;
            foreach ((MeleeCombatant one, float life) in _enemies)
            {
                one.Health.SetMax(life); // not before he has got his own by nature
            }

            NavGround.Build(new Bounds(new Vector3(0f, 5f, 20f), new Vector3(100f, 30f, 110f)));
            _host = new GameObject("Host");
            _host.AddComponent<Host>().Enlist(Sides.Second, men);
            _men = men.Select(m => m.GetComponent<DuelistBrain>()).ToList();
            for (int i = 0; i < count; i++)
            {
                _men[i].Seed = i + 1;
                _men[i].Errand = new Errand { Before = goal, Place = goal, OnFoot = true };
                _men[i].enabled = true;
            }

            _pack = new Pack(_men[0]);
            Assert.That(_men.Skip(1).All(_pack.TryTake), Is.True, "somebody who stands right behind the first is not taken along");
        }

        /// <summary>One of the others, who only stands there.</summary>
        private MeleeCombatant Enemy(Vector3 at, float life)
        {
            MeleeCombatant one = _world.Fighter(at, 180f);
            (one.Side, one.name) = (Sides.First, "Enemy at " + at);
            _enemies.Add((one, life));
            foreach (HitZone head in one.GetComponentsInChildren<HitZone>().Where(z => z.Zone == BodyZone.Head))
            {
                head.Configure(BodyZone.Head, head.Surface, 1f); // or the first blow there ends it, whatever life he has
            }

            return one;
        }

        private IEnumerator Until(Func<bool> done, float seconds, string what)
        {
            float end = Time.time + seconds;
            while (!done())
            {
                Assert.That(Time.time, Is.LessThan(end), $"{what}; they are at {string.Join(", ", _men.Select(m => m.transform.position.ToString("0.0")))}");
                _pack.Tick();
                yield return null;
            }
        }

        private static bool IsThere(DuelistBrain man, Vector3 goal, float within) => (man.transform.position - goal).sqrMagnitude < within * within;

        /// <summary>All stay behind one another where there is room for one, and only he who leads has asked for a way.</summary>
        [UnityTest]
        public IEnumerator ThroughADoorForOne_AndUpTheStairs_TheyAllGetBehindTheFirst()
        {
            const float step = 0.25f, deep = 0.4f;
            const int steps = 12;
            _world.Box("Wall", new Vector3(-20f, 2f, 12f), new Vector3(35f, 4f, 0.6f)); // open for 1.4 m at x = -1.8
            _world.Box("Wall", new Vector3(24f, 2f, 12f), new Vector3(50.2f, 4f, 0.6f));
            for (int i = 0; i < steps; i++)
            {
                _world.Box("Step", new Vector3(3f, step * (i + 1) * 0.5f, 18f + deep * i), new Vector3(2f, step * (i + 1), deep));
            }

            const float top = step * steps;
            _world.Box("Landing", new Vector3(3f, top * 0.5f, 18f + deep * steps + 5f - deep * 0.5f), new Vector3(8f, top, 10f));
            var goal = new Vector3(3f, top, 18f + deep * steps + 7f);
            yield return SetOff(10, goal);
            yield return Until(() => _men.All(m => m.transform.position.y > top * 0.5f), 30f, "somebody has not got up there");
            Assert.That(_host.GetComponent<Host>().Ways, Is.LessThan(_men.Count), "they have asked for ways of their own");
        }

        /// <summary>An arrow in one of them is enough for all of them to look about, but with nobody there they are not kept by it.</summary>
        [UnityTest]
        public IEnumerator AnArrowInOneOfThem_TurnsAllOfThemTo_AndTheyRunOnWhenNobodyIsThere()
        {
            yield return SetOff(6, Goal);
            yield return Until(() => _men[5].transform.position.z > 4f, 6f, "the last has not set off");
            Assert.That(_pack.Fights, Is.False, "they fight with nobody");
            _men[5].GetComponent<Health>().ApplyHit(new HitInfo(BodyZone.Torso, 1f, false, _men[5].transform.position, Vector3.back, 40f, null, null, AttackKind.Shot));
            Assert.That(_pack.Fights, Is.True, "one of them is shot, and the others do not mind");
            yield return Until(() => !_pack.Fights, 2.5f, "they fight on with nobody there");
            yield return Until(() => _men.All(m => IsThere(m, Goal, 12f)), 15f, "they do not run on");
        }

        /// <summary>He stands beside their way. If one of them gets at him all stop for him; if he is behind walls nobody does.</summary>
        [UnityTest]
        public IEnumerator SomebodyBesideTheirWay_StopsAllOfThem_UnlessNobodyGetsAtHim([Values] bool walledIn)
        {
            var at = new Vector3(4.5f, 0f, 20f);
            MeleeCombatant enemy = Enemy(at, 100000f);
            if (walledIn)
            {
                // A room without a door, close beside the way.
                _world.Box("Wall", new Vector3(2f, 2f, 20f), new Vector3(0.4f, 4f, 10.4f));
                _world.Box("Wall", new Vector3(12f, 2f, 20f), new Vector3(0.4f, 4f, 10.4f));
                _world.Box("Wall", new Vector3(7f, 2f, 15f), new Vector3(10.4f, 4f, 0.4f));
                _world.Box("Wall", new Vector3(7f, 2f, 25f), new Vector3(10.4f, 4f, 0.4f));
            }

            yield return SetOff(6, Goal);
            bool fought = false;
            if (walledIn)
            {
                yield return Until(() => (fought |= _pack.Fights) || _men.All(m => IsThere(m, Goal, 12f)), 20f, "they do not get past him");
                Assert.That(fought, Is.False, "they stop for one behind a wall");
                yield break;
            }

            yield return Until(() => _pack.Fights, 8f, "they run past him");
            yield return Until(() => _men.All(m => m.Opponent == enemy), 3f, "not all of them turn to him");
            // With only this one left nobody stands behind the others and looks on.
            var struck = new HashSet<DuelistBrain>();
            yield return Until(() =>
            {
                struck.UnionWith(_men.Where(m => m.GetComponent<MeleeCombatant>().IsAttacking));
                return struck.Count == _men.Count;
            }, 12f, "somebody only looks on");
        }

        /// <summary>He who leads has done with his own, the last of them have not: he and the others help them, and only then all run on.</summary>
        [UnityTest]
        public IEnumerator WhoHasDone_HelpsWhoHasNot_AndTheyRunOnWhenAllHaveDone()
        {
            MeleeCombatant before = Enemy(new Vector3(0f, 0f, 9f), 100000f), behind = Enemy(new Vector3(0f, 0f, -11f), 100000f);
            yield return SetOff(6, Goal);
            yield return Until(() => _pack.Leader.Opponent == before && _men.Any(m => m.Opponent == behind && IsThere(m, behind.transform.position, 4f)), 8f, "they are not at both of them");
            Strike(before.Health);
            yield return Until(() => _men.All(m => m.Opponent == behind), 6f, "somebody does not come to help");
            Assert.That(_pack.Fights, Is.True);
            Strike(behind.Health);
            yield return Until(() => _men.All(m => IsThere(m, Goal, 12f)), 20f, "they do not run on");
        }

        private static void Strike(Health one) => one.ApplyHit(new HitInfo(BodyZone.Torso, 1f, true, one.transform.position, Vector3.back, 5f, null, null));

        /// <summary>Whom they were at is suddenly far away: nobody waits for those who are still after him.</summary>
        [UnityTest]
        public IEnumerator WhoIsAfterSomebodyFarOff_DoesNotKeepTheOthers()
        {
            MeleeCombatant enemy = Enemy(new Vector3(0f, 0f, 12f), 100000f);
            yield return SetOff(6, Goal);
            yield return Until(() => _pack.Fights && _men.Count(m => m.Opponent == enemy) > 3, 8f, "they are not at him");
            enemy.GetComponent<FirstPersonMotor>().Teleport(new Vector3(40f, 0f, -20f), 0f);
            yield return Until(() => !_pack.Fights, 3f, "they all fight on because of one who is far away");
        }

        /// <summary>He who leads falls, or something nobody knew of holds him: another goes first, and they get there all the same.</summary>
        [UnityTest]
        public IEnumerator WithoutTheirLeader_AnotherGoesFirst([Values] bool falls)
        {
            yield return SetOff(6, Goal);
            DuelistBrain first = _pack.Leader;
            yield return Until(() => first.transform.position.z > 8f, 6f, "he has not set off");
            if (falls)
            {
                Strike(first.GetComponent<Health>());
                _pack.Tick();
                Assert.That(_pack.Leader, Is.Not.Null.And.Not.EqualTo(first), "nobody leads in the frame he falls");
                yield return Until(() => !_pack.Fights, 3f, "they fight with nobody");
            }
            else
            {
                Vector3 at = first.transform.position;
                for (int i = 0; i < 4; i++)
                {
                    Vector3 way = Quaternion.Euler(0f, 90f * i, 0f) * Vector3.forward;
                    _world.Box("Cage", at + way * 0.9f + Vector3.up, i % 2 == 0 ? new Vector3(2f, 2f, 0.2f) : new Vector3(0.2f, 2f, 2f));
                }

                yield return Until(() => _pack.Leader != first, 4f, "they wait behind one who is stuck");
            }

            yield return Until(() => _men.Where(m => m != first).All(m => IsThere(m, Goal, 12f)), 20f, "the others do not get there");
        }
    }
}
