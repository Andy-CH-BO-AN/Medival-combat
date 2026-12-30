using System.Collections;
using System.Collections.Generic;
using MedievalCombat.Combat;
using MedievalCombat.Mounts;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;

namespace MedievalCombat.Tests
{
    /// <summary>Fighting from the saddle: what a blow gains from the ride, who it lands on, being thrown, and running people down.</summary>
    public class MountedCombatTests
    {
        private MountTestWorld _world;

        [SetUp]
        public void SetUp() => _world = new MountTestWorld();

        [TearDown]
        public void TearDown() => _world.Clear();

        private static Health HealthOf(MeleeCombatant man) => man.GetComponent<Health>();

        // ------------------------------------------------------------------ speed in a blow

        private static float Factor(Vector3 relative, Vector3 travel, Vector3 toTarget, bool thrust) =>
            MeleeCombatant.RideDamageFactor(MeleeCombatant.RideSpeed(relative, travel, toTarget, thrust));

        [Test]
        public void TheRideCountsOnlyAlongTheBlow()
        {
            Vector3 ahead = Vector3.forward;
            Assert.That(Factor(Vector3.zero, ahead, ahead, true), Is.EqualTo(1f), "on foot nothing changes");
            float charge = Factor(ahead * 10f, ahead, ahead, true);
            float headOn = Factor(ahead * 20f, ahead, ahead, true);
            float fleeing = Factor(ahead * -6f, ahead, ahead, true);
            Assert.That(charge, Is.EqualTo(1.6f).Within(0.01f));
            Assert.That(headOn, Is.GreaterThan(charge), "two mounts meeting hit harder");
            Assert.That(headOn, Is.LessThanOrEqualTo(1.8f), "within bounds");
            Assert.That(fleeing, Is.InRange(0.5f, 0.99f), "chasing someone who rides away is weaker");
            Assert.That(Factor(ahead * 10f, Vector3.right, new Vector3(1f, 0f, 1f), false), Is.InRange(1.2f, 1.6f),
                "a sideways cut gains what closes on the target");
            Assert.That(Factor(ahead * 10f, Vector3.right, Vector3.right, false), Is.EqualTo(1f).Within(0.01f),
                "level with him there is nothing to gain");
        }

        // ------------------------------------------------------------------ the bow

        [UnityTest]
        public IEnumerator AtFullDraw_TheBowArmIsOut_WhicheverWayHeTurns(
            [Values(0, 1)] int mount, [Values(-150f, -45f, 0f, 90f, 150f)] float twist)
        {
            MeleeCombatant archer = _world.Fighter(Vector3.zero, 0f, "W_Bow", mount);
            archer.SwayScale = 0f;
            var body = archer.GetComponent<SoldierBody>();
            float yaw = archer.transform.eulerAngles.y + twist;
            yield return new WaitForSeconds(0.5f);
            Assert.That(archer.TryStartDraw(), Is.True);
            while (archer.HeldAtFullDraw < 0.4f)
            {
                archer.transform.rotation = Quaternion.Euler(0f, yaw, 0f);
                yield return null;
            }

            Animator animator = body.GetComponentInChildren<Animator>();
            Vector3 Bone(HumanBodyBones bone) => animator.GetBoneTransform(bone).position;
            Vector3 shoulder = Bone(HumanBodyBones.LeftUpperArm);
            Vector3 elbow = Bone(HumanBodyBones.LeftLowerArm);
            Vector3 hand = Bone(HumanBodyBones.LeftHand);
            float out01 = Vector3.Distance(shoulder, hand) / (Vector3.Distance(shoulder, elbow) + Vector3.Distance(elbow, hand));
            Assert.That(out01, Is.GreaterThan(0.95f), "the arm that holds the bow is all but straight");
            Vector3 Across(HumanBodyBones left, HumanBodyBones right) => Vector3.ProjectOnPlane(Bone(right) - Bone(left), Vector3.up);
            Vector3 shoulders = Across(HumanBodyBones.LeftUpperArm, HumanBodyBones.RightUpperArm);
            float waist = Vector3.Angle(shoulders, Across(HumanBodyBones.LeftUpperLeg, HumanBodyBones.RightUpperLeg));
            Assert.That(waist, Is.LessThan(125f), "he does not wring himself round at the waist");
            Vector3 localShoulders = archer.transform.InverseTransformDirection(shoulders);
            float shoulderYaw = Mathf.Atan2(-localShoulders.z, localShoulders.x) * Mathf.Rad2Deg;
            Assert.That(shoulderYaw, Is.GreaterThan(55f), "turns side on to draw, whichever way he aims");
        }

        // ------------------------------------------------------------------ whose body

        [UnityTest]
        public IEnumerator HisOwnMountIsNeverHit_WhicheverWayHeStrikes()
        {
            // The first two mounts; the rest share the rule, and their shapes are checked by eye. All strike at once, each in a lane of his own.
            var men = new List<(MeleeCombatant man, Mount mount, string what)>();
            for (int i = 1; i <= Mathf.Min(2, _world.Mounts.Count); i++)
            {
                foreach (string weapon in new[] { "W_ArmingSword", "W_GreatAxe", "W_Spear_TwoHand" })
                {
                    MeleeCombatant man = _world.Fighter(new Vector3(men.Count * 8f, 0f, 0f), 0f, weapon, i);
                    men.Add((man, man.Ride, $"{_world.Mounts.Name(i)}, {weapon}"));
                }
            }

            yield return new WaitForSeconds(0.2f);
            for (int d = 0; d < 8; d++)
            {
                foreach ((MeleeCombatant man, _, string what) in men)
                {
                    man.GetComponent<Stamina>()?.Refill();
                    Assert.That(man.TryStartAttack((SwingDirection)d), Is.True, $"{what} {d}");
                }

                while (men.Exists(m => m.man.IsAttacking))
                {
                    yield return null;
                }
            }

            men.ForEach(m => m.man.TryStartThrust());
            while (men.Exists(m => m.man.IsAttacking))
            {
                yield return null;
            }

            foreach ((_, Mount mount, string what) in men)
            {
                Assert.That(mount.Health.Current, Is.EqualTo(mount.Health.Max), what);
            }
        }

        [UnityTest]
        public IEnumerator ACutStraightAhead_GoesBesideTheMountsNeck()
        {
            MeleeCombatant man = _world.Fighter(Vector3.zero, 0f, "W_ArmingSword", 1);
            yield return new WaitForSeconds(0.3f);
            foreach (float look in new[] { 0f, -30f, 80f })
            {
                man.transform.rotation = Quaternion.Euler(0f, look, 0f);
                yield return null;
                Assert.That(man.TryStartAttack(SwingDirection.Down), Is.True);
                while (man.CurrentPhase == MeleeCombatant.Phase.Windup)
                {
                    yield return null;
                }

                while (man.CurrentPhase == MeleeCombatant.Phase.Release)
                {
                    man.GetBladeSegment(out Vector3 from, out Vector3 to);
                    Assert.That(man.Ride.IsNeckNear(from, to), Is.False, $"looking {look}");
                    yield return null;
                }

                float side = look < 0f ? -1f : 1f;
                man.GetBladeSegment(out Vector3 _, out Vector3 tip);
                Assert.That(man.Ride.transform.InverseTransformPoint(tip).x * side, Is.GreaterThan(0.1f), $"looking {look}: the nearer side");
                while (man.IsAttacking)
                {
                    yield return null;
                }
            }

            yield return new WaitForSeconds(0.4f);
            Assert.That(man.SaddleTurn, Is.EqualTo(0f).Within(1f), "his shoulders come back");
        }

        [UnityTest]
        public IEnumerator OneBlowNeverCountsForBothRiderAndMount()
        {
            MeleeCombatant rider = _world.Fighter(Vector3.zero, 90f, mount: 1);
            MeleeCombatant footman = _world.Fighter(new Vector3(0f, 0f, -2.1f), 0f, "W_Spear_TwoHand");
            var hits = new List<HitInfo>();
            footman.HitLanded += (hit, _) => hits.Add(hit);
            yield return new WaitForSeconds(0.3f);
            footman.TryStartThrust();
            while (footman.IsAttacking)
            {
                yield return null;
            }

            Assert.That(hits.Count, Is.EqualTo(1));
            float lost = HealthOf(rider).Max - HealthOf(rider).Current + rider.Ride?.Health.Max - rider.Ride?.Health.Current ?? hits[0].Damage;
            Assert.That(lost, Is.EqualTo(hits[0].Damage).Within(0.5f));
        }

        /// <summary>At a full charge the blade still finds whoever it passes through.</summary>
        [UnityTest]
        public IEnumerator AtAFullCharge_NothingSlipsThrough([Values(30, 60)] int frameRate)
        {
            TestClock.Fast(frameRate);
            MeleeCombatant rider = _world.Fighter(new Vector3(0f, 0f, -60f), 0f, "W_Spear_OneHand", 1);
            MeleeCombatant target = _world.Fighter(new Vector3(1.25f, 0f, 0f), 180f, mount: 0);
            int hits = 0;
            HitInfo last = default;
            float part = 1f;
            rider.HitLanded += (hit, zone) => { hits++; last = hit; part = zone.Multiplier; };
            Mount mount = rider.Ride;
            float reach = rider.ApproximateThrustReach;
            Transform eye = rider.GetComponentInChildren<MeleeCombatant>().transform;
            for (float t = 0f; t < 9f && hits == 0 && mount.transform.position.z < 4f; t += Time.deltaTime)
            {
                mount.Motor.Steer(1f, 0f, true);
                Aim(rider, target.transform.position + Vector3.up * 1.15f);
                // Begun early enough for the point to be out as he comes up.
                if (rider.CanAttack && -mount.transform.position.z < reach + mount.Motor.Speed * 0.45f)
                {
                    rider.TryStartThrust();
                }

                yield return null;
            }

            Assert.That(hits, Is.EqualTo(1));
            Assert.That(last.Damage, Is.GreaterThan(rider.Weapon.ThrustDamage * part * 1.4f).Or.EqualTo(float.PositiveInfinity), $"with the ride behind it: {last.Kind} {last.Zone} shaft {last.ShaftHit} at {last.Speed:0.0} m/s, riding {mount.Motor.Speed:0.0}, z {mount.transform.position.z:0.0}");
        }

        private static void Aim(MeleeCombatant man, Vector3 at)
        {
            Transform eye = man.transform.Find("ViewAnchor") ?? man.transform.GetChild(0);
            Vector3 to = at - eye.position;
            man.transform.rotation = Quaternion.LookRotation(new Vector3(to.x, 0f, to.z));
            eye.localRotation = Quaternion.Euler(-Mathf.Atan2(to.y, new Vector2(to.x, to.z).magnitude) * Mathf.Rad2Deg, 0f, 0f);
        }

        // ------------------------------------------------------------------ thrown

        [UnityTest]
        public IEnumerator WhenTheMountDies_HeFalls_GetsUp_AndFightsOnFoot()
        {
            MeleeCombatant man = _world.Fighter(Vector3.zero, 0f, mount: 1);
            Mount mount = man.Ride;
            var reactions = man.GetComponent<HitReactions>();
            yield return MountTestWorld.Drive(mount, 1.5f);
            mount.Health.ApplyHit(new HitInfo(BodyZone.Torso, 500f, false, mount.transform.position, Vector3.back, 5f, null, null));
            Assert.That(mount.IsDead, Is.True);
            Assert.That(man.Ride, Is.Null);
            Assert.That(reactions.IsDown, Is.True);
            Assert.That(HealthOf(man).Current, Is.EqualTo(HealthOf(man).Max - Rider.FallDamage).Within(0.1f), "a little hurt");
            for (float t = 0f; t < 6f && reactions.IsDown; t += Time.deltaTime)
            {
                yield return null;
            }

            Assert.That(reactions.IsDown, Is.False);
            yield return new WaitForSeconds(0.5f);
            Assert.That(man.transform.position.y, Is.InRange(-0.05f, 0.25f), "on the ground");
            Assert.That(man.GetComponent<CharacterController>().enabled, Is.True);
            Assert.That(man.TryStartAttack(SwingDirection.Down), Is.True);
            Assert.That(man.CanKick || man.IsAttacking, Is.True);
        }

        [UnityTest]
        public IEnumerator KnockedDown_HeIsThrown_AndTheMountRunsOut()
        {
            MeleeCombatant man = _world.Fighter(Vector3.zero, 0f, mount: 1);
            Mount mount = man.Ride;
            yield return MountTestWorld.Drive(mount, 1.5f);
            HealthOf(man).ApplyHit(new HitInfo(BodyZone.Torso, 20f, false, man.transform.position + Vector3.up, Vector3.back, 5f, null, null));
            Assert.That(man.Ride, Is.EqualTo(mount), "a lighter blow does not throw him");
            man.GetComponent<HitReactions>().React(HitReactionTier.Knockdown, HealthOf(man).LastHit);
            Assert.That(man.Ride, Is.Null);
            Assert.That(mount.IsDead, Is.False);
            Assert.That(mount.Rider, Is.Null);
            yield return new WaitForSeconds(5f); // it runs on without him, and must not start again
            Assert.That(mount.Motor.Speed, Is.EqualTo(0f).Within(0.05f), "it stands waiting");
        }

        [UnityTest]
        public IEnumerator TheFallNeverKills()
        {
            MeleeCombatant man = _world.Fighter(Vector3.zero, 0f, mount: 1);
            yield return null;
            HealthOf(man).ApplyHit(new HitInfo(BodyZone.Torso, HealthOf(man).Max - 4f, false, man.transform.position, Vector3.back, 5f, null, null));
            Assert.That(man.Ride, Is.Null, "a blow like that throws him");
            Assert.That(HealthOf(man).IsDead, Is.False);
        }

        // ------------------------------------------------------------------ running people down

        [UnityTest]
        public IEnumerator RiddenInto_HeGoesDownOnce_AndTheMountGoesOn()
        {
            MeleeCombatant rider = _world.Fighter(new Vector3(0f, 0f, -30f), 0f, mount: 1);
            MeleeCombatant footman = _world.Fighter(Vector3.zero, 180f);
            int blows = 0;
            HealthOf(footman).Damaged += (_, hit) => blows += hit.Kind == AttackKind.Trample ? 1 : 0;
            float slowest = float.PositiveInfinity;
            for (float t = 0f; t < 6f && rider.Ride.transform.position.z < 12f; t += Time.deltaTime)
            {
                rider.Ride.Motor.Steer(1f, 0f, true);
                slowest = rider.Ride.transform.position.z > -1f ? Mathf.Min(slowest, rider.Ride.Motor.Speed) : slowest;
                yield return null;
            }

            Assert.That(blows, Is.EqualTo(1));
            Assert.That(footman.GetComponent<HitReactions>().IsDown, Is.True);
            Assert.That(HealthOf(footman).Current, Is.InRange(HealthOf(footman).Max - 35f, HealthOf(footman).Max - 15f));
            Assert.That(rider.Ride.transform.position.z, Is.GreaterThan(11f), "it is through");
            Assert.That(slowest, Is.InRange(5f, 10f), "slowed, not stopped");
        }

        [UnityTest]
        public IEnumerator AtAWalk_ItStopsInFrontOfPeople_AndOfOtherMounts()
        {
            MeleeCombatant rider = _world.Fighter(new Vector3(0f, 0f, -6f), 0f, mount: 1);
            MeleeCombatant footman = _world.Fighter(Vector3.zero, 180f);
            MeleeCombatant fast = _world.Fighter(new Vector3(20f, 0f, -40f), 0f, mount: 1);
            Mount other = _world.Mount(2, new Vector3(20f, 0f, 0f), 90f);
            for (float t = 0f; t < 6f; t += Time.deltaTime)
            {
                rider.Ride.Motor.Steer(0.35f, 0f, false);
                fast.Ride.Motor.Steer(1f, 0f, true);
                yield return null;
            }

            Assert.That(HealthOf(footman).Current, Is.EqualTo(HealthOf(footman).Max));
            Assert.That(rider.Ride.transform.position.z, Is.LessThan(-1f), "the walker");
            Assert.That(fast.Ride.transform.position.z, Is.LessThan(-1f), "it does not run into another mount");
            Assert.That(other.Health.Current, Is.EqualTo(other.Health.Max));
        }
    }
}
