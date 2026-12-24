using System.Collections;
using System.Collections.Generic;
using System.Linq;
using MedievalCombat.Characters;
using MedievalCombat.Combat;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;

namespace MedievalCombat.Tests
{
    /// <summary>Some soldiers are stronger than others.</summary>
    public class SoldierStatsTests
    {
        private MountTestWorld _world;
        private readonly Dictionary<MeleeCombatant, HitInfo> _hits = new Dictionary<MeleeCombatant, HitInfo>();

        [SetUp]
        public void SetUp()
        {
            _world = new MountTestWorld();
            MeleeCombatant.AnyHitLanded += OnHit;
        }

        [TearDown]
        public void TearDown()
        {
            MeleeCombatant.AnyHitLanded -= OnHit;
            _hits.Clear();
            _world.Clear();
        }

        private void OnHit(MeleeCombatant attacker, HitInfo hit, HitZone zone) => _hits.TryAdd(attacker, hit);

        private int Look(string name) => System.Array.FindIndex(_world.Soldiers.Prefabs, p => p.name == "Soldier_" + name);

        [UnityTest]
        public IEnumerator AStrongArmHurtsMore_ButThrowsNobodyDownAnyEasier()
        {
            MeleeCombatant common = _world.Fighter(Vector3.zero, 0f, look: Look("RomanSoldierA"));
            MeleeCombatant strong = _world.Fighter(Vector3.right * 5f, 0f, look: Look("IronbloodWarlord"));
            foreach (MeleeCombatant attacker in new[] { common, strong })
            {
                _world.Fighter(attacker.transform.position + Vector3.forward * 1.35f, 180f, look: Look("RomanStatesman"));
            }

            yield return new WaitForSeconds(0.3f);
            Assert.That(strong.Health.Current, Is.GreaterThan(common.Health.Max), "there is more in him, from the start");
            foreach (MeleeCombatant attacker in new[] { common, strong })
            {
                attacker.GetComponent<FirstPersonMotor>().AddLook(new Vector2(0f, -20f)); // at the chest
                Assert.That(attacker.TryStartThrust(), Is.True);
            }

            float end = Time.time + 1.5f;
            while (_hits.Count < 2)
            {
                Assert.That(Time.time, Is.LessThan(end), "both thrusts should land");
                yield return null;
            }

            Assert.That(_hits[strong].Damage, Is.GreaterThan(_hits[common].Damage * 1.1f));
            Assert.That(_hits[strong].Force, Is.EqualTo(_hits[common].Force).Within(_hits[common].Force * 0.1f), "it rocks him no more than the same thrust from anyone");
        }

        /// <summary>The run was made for a slower man: his steps have to keep up with him.</summary>
        [UnityTest]
        public IEnumerator TheFastestRunnersFeetDoNotSlide()
        {
            BodyStats[] all = Enumerable.Range(0, _world.Soldiers.Count).Select(_world.Soldiers.Stats).ToArray();
            int fastest = System.Array.FindIndex(all, s => s.speed == all.Max(o => o.speed));
            MeleeCombatant man = _world.Fighter(Vector3.back * 30f, 0f, look: fastest);
            yield return null;
            yield return null;
            var motor = man.GetComponent<FirstPersonMotor>();
            Animator animator = man.GetComponent<SoldierBody>().Model.GetComponentInChildren<Animator>();
            Transform[] feet = { animator.GetBoneTransform(HumanBodyBones.LeftFoot), animator.GetBoneTransform(HumanBodyBones.RightFoot) };
            var steps = new List<(float height, float speed)>();
            var last = new Vector3[2];
            for (float t = 0f; t < 4f; t += Time.deltaTime)
            {
                motor.SetMoveInput(Vector2.up, true);
                yield return null;
                for (int i = 0; i < 2; i++)
                {
                    if (t > 1f)
                    {
                        steps.Add((feet[i].position.y, (feet[i].position.z - last[i].z) / Time.deltaTime));
                    }

                    last[i] = feet[i].position;
                }
            }

            Assert.That(motor.Velocity.z, Is.GreaterThan(motor.SprintSpeed), "faster than the common soldier");
            float ground = steps.Min(s => s.height);
            float slide = steps.Where(s => s.height < ground + 0.02f).Average(s => s.speed);
            Assert.That(Mathf.Abs(slide), Is.LessThan(motor.Velocity.z * 0.12f), "a foot on the ground stays where it is");
        }
    }
}
