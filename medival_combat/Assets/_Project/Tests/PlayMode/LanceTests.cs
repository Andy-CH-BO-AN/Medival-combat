using System.Collections;
using MedievalCombat.Combat;
using MedievalCombat.Mounts;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;

namespace MedievalCombat.Tests
{
    /// <summary>The couched lance: when it can be levelled, what drops it, and what it does to whoever it meets.</summary>
    public class LanceTests
    {
        private MountTestWorld _world;

        [SetUp]
        public void SetUp() => _world = new MountTestWorld();

        [TearDown]
        public void TearDown() => _world.Clear();

        private static Health HealthOf(MeleeCombatant man) => man.GetComponent<Health>();

        private static void Aim(MeleeCombatant man, Vector3 at)
        {
            Transform eye = man.transform.Find("ViewAnchor") ?? man.transform.GetChild(0);
            Vector3 to = at - eye.position;
            man.transform.rotation = Quaternion.LookRotation(new Vector3(to.x, 0f, to.z));
            eye.localRotation = Quaternion.Euler(-Mathf.Atan2(to.y, new Vector2(to.x, to.z).magnitude) * Mathf.Rad2Deg, 0f, 0f);
        }

        [UnityTest]
        public IEnumerator OnlyALongWeapon_AtSpeed_InTheSaddle()
        {
            MeleeCombatant onFoot = _world.Fighter(new Vector3(-10f, 0f, 0f), 0f, "W_Spear_TwoHand");
            MeleeCombatant sword = _world.Fighter(new Vector3(10f, 0f, 0f), 0f, "W_Longsword", 1);
            MeleeCombatant spear = _world.Fighter(Vector3.zero, 0f, "W_Spear_TwoHand", 1);
            yield return null;
            Assert.That(onFoot.TryCouchLance(), Is.False, "on foot");
            Assert.That(spear.TryCouchLance(), Is.False, "standing still");
            for (float t = 0f; t < 2.2f; t += Time.deltaTime)
            {
                sword.Ride.Motor.Steer(1f, 0f, true);
                spear.Ride.Motor.Steer(1f, 0f, true);
                yield return null;
            }

            Assert.That(sword.TryCouchLance(), Is.False, "a sword is too short");
            Assert.That(spear.TryCouchLance(), Is.True);
            yield return MountTestWorld.Drive(spear.Ride, 1f);
            Assert.That(spear.IsCouching, Is.True, "it stays level as long as he rides and holds it");
            Assert.That(spear.CurrentPhase, Is.EqualTo(MeleeCombatant.Phase.Release));
            yield return MountTestWorld.Drive(spear.Ride, 1.6f, -1f);
            Assert.That(spear.IsCouching, Is.False, "too slow: it comes up");
        }

        [UnityTest]
        public IEnumerator LetGo_ItComesUp_AndATapIsAThrust()
        {
            MeleeCombatant man = _world.Fighter(Vector3.zero, 0f, "W_BannerLance", 1);
            yield return MountTestWorld.Drive(man.Ride, 2.2f);
            Assert.That(man.TryCouchLance(), Is.True);
            yield return MountTestWorld.Drive(man.Ride, 0.6f);
            man.LowerLance();
            Assert.That(man.CurrentPhase, Is.EqualTo(MeleeCombatant.Phase.Recovery));
            yield return MountTestWorld.Drive(man.Ride, 1f);
            Assert.That(man.CurrentPhase, Is.EqualTo(MeleeCombatant.Phase.Idle));

            Assert.That(man.TryCouchLance(), Is.True);
            yield return null;
            man.LowerLance();
            Assert.That(man.CurrentAttack, Is.EqualTo(AttackKind.Thrust));
            Assert.That(man.CurrentPhase, Is.EqualTo(MeleeCombatant.Phase.Windup));
        }

        /// <summary>Rides at each other or at a man on foot, lance level, until it strikes or he is past.</summary>
        private IEnumerator Charge(MeleeCombatant rider, MeleeCombatant target, System.Action<HitInfo> struck)
        {
            rider.HitLanded += (hit, _) =>
            {
                if (hit.Kind == AttackKind.Lance)
                {
                    struck(hit);
                }
            };
            for (float t = 0f; t < 6f && rider.Ride != null; t += Time.deltaTime)
            {
                rider.Ride.Motor.Steer(1f, 0f, true);
                if (target.Ride != null)
                {
                    target.Ride.Motor.Steer(1f, 0f, false);
                }

                Vector3 chest = target.transform.position + Vector3.up * 1.15f;
                if (rider.Ride.transform.InverseTransformPoint(chest).z < -1f)
                {
                    break;
                }

                Aim(rider, chest);
                if (rider.CanCouch)
                {
                    rider.TryCouchLance();
                }

                yield return null;
            }
        }

        [UnityTest]
        public IEnumerator ItThrowsARiderFromHisSaddle([Values("W_Spear_TwoHand", "W_Spear_OneHand")] string weapon)
        {
            MeleeCombatant rider = _world.Fighter(new Vector3(weapon == "W_Spear_OneHand" ? -1.35f : -1.7f, 0f, -35f), 0f, weapon, 1);
            MeleeCombatant target = _world.Fighter(new Vector3(0f, 0f, 30f), 180f, mount: 1);
            Mount mount = target.Ride;
            int blows = 0;
            HitInfo blow = default;
            yield return Charge(rider, target, hit => { blows++; blow = hit; });
            Assert.That(blows, Is.EqualTo(1));
            Assert.That(blow.Lethal || blow.Damage > 40f, Is.True, $"a heavy blow: {blow.Zone} {blow.Damage:0} shaft {blow.ShaftHit}");
            Assert.That(target.Ride, Is.Null, "out of the saddle");
            Assert.That(mount.IsDead, Is.False);
            Assert.That(rider.IsCouching, Is.False, "one lance, one blow");
        }

        [UnityTest]
        public IEnumerator ItKnocksDownAManOnFoot_AndTheMountDoesNotTrampleHimAsWell()
        {
            MeleeCombatant rider = _world.Fighter(new Vector3(-0.9f, 0f, -35f), 0f, "W_Spear_TwoHand", 1);
            MeleeCombatant target = _world.Fighter(Vector3.zero, 180f);
            int blows = 0, trampled = 0;
            HitInfo blow = default;
            HealthOf(target).Damaged += (_, hit) => trampled += hit.Kind == AttackKind.Trample ? 1 : 0;
            yield return Charge(rider, target, hit => { blows++; blow = hit; });
            yield return MountTestWorld.Drive(rider.Ride, 0.5f);
            Assert.That(blows, Is.EqualTo(1));
            Assert.That(target.GetComponent<HitReactions>().IsDown || HealthOf(target).IsDead, Is.True,
                $"{blow.Zone} {blow.Damage:0} shaft {blow.ShaftHit}, last {target.GetComponent<HitReactions>().LastReaction.Tier}, health {HealthOf(target).Current:0}");
            Assert.That(trampled, Is.EqualTo(0));
        }

        /// <summary>A shield keeps the point off him. If he is too tired to hold it, he is thrown down all the same.</summary>
        [UnityTest]
        public IEnumerator AShieldStopsIt_ButWhoeverCannotHoldItGoesDown([Values(true, false)] bool fresh)
        {
            MeleeCombatant rider = _world.Fighter(new Vector3(-0.9f, 0f, -35f), 0f, "W_Spear_TwoHand", 1);
            MeleeCombatant target = _world.Fighter(Vector3.zero, 180f, shield: 2); // a tall one, that no single lance breaks
            var reactions = target.GetComponent<HitReactions>();
            int blows = 0, lances = 0;
            ContactType met = default;
            bool down = false;
            float left = 1f;
            void OnContact(CombatContact contact)
            {
                if (contact.Attacker == rider && contact.Defender == target && lances++ == 0)
                {
                    (met, down, left) = (contact.Type, reactions.IsDown, target.ShieldLeft);
                }
            }

            MeleeCombatant.AnyContact += OnContact;
            try
            {
                yield return null;
                Assert.That(target.TryStartBlock(), Is.True);
                if (!fresh)
                {
                    target.Stamina.SetCurrent(0f);
                    target.Stamina.enabled = false; // he does not get his breath back while the horse is on its way
                }

                yield return Charge(rider, target, _ => blows++);
            }
            finally
            {
                MeleeCombatant.AnyContact -= OnContact;
            }

            Assert.That(lances, Is.GreaterThan(0), "the lance never met the shield");
            Assert.That(blows, Is.Zero, "it went through the shield");
            Assert.That(left, Is.InRange(0.01f, 0.99f), "it wears the shield");
            Assert.That(met, Is.EqualTo(fresh ? ContactType.Blocked : ContactType.GuardBroken));
            Assert.That(down, Is.EqualTo(!fresh));
        }
    }
}
