using System.Collections;
using System.Collections.Generic;
using MedievalCombat.Combat;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;

namespace MedievalCombat.Tests
{
    /// <summary>
    /// Swings the real arming sword asset at the real training dummy prefab. The attacker's eye
    /// height picks which body part the swing plane crosses (the plane passes 0.12 m below the eye
    /// for horizontal swings).
    /// </summary>
    public class MeleeAttackTests
    {
        private const string SwordPath = "Assets/_Project/Data/Weapons/W_ArmingSword.asset";
        private const string DummyPath = "Assets/_Project/Prefabs/TrainingDummy.prefab";
        private const float DummyDistance = 0.9f;

        private readonly List<Object> _spawned = new List<Object>();
        private MeleeCombatant _attacker;
        private Transform _eye;
        private Health _dummyHealth;
        private TrainingDummy _dummy;
        private readonly List<HitInfo> _hits = new List<HitInfo>();

        [SetUp]
        public void SetUp()
        {
            TestClock.Fast();

            GameObject floor = GameObject.CreatePrimitive(PrimitiveType.Cube);
            floor.transform.position = new Vector3(0f, -0.5f, 0f);
            floor.transform.localScale = new Vector3(20f, 1f, 20f);
            _spawned.Add(floor);

            var attackerGo = new GameObject("Attacker");
            _spawned.Add(attackerGo);
            _eye = new GameObject("Eye").transform;
            _eye.SetParent(attackerGo.transform, false);
            _attacker = attackerGo.AddComponent<MeleeCombatant>();
            _attacker.Configure(Load<WeaponDefinition>(SwordPath), _eye);
            _attacker.HitLanded += (hit, _) => _hits.Add(hit);

            var dummyGo = Object.Instantiate(Load<GameObject>(DummyPath), new Vector3(0f, 0f, DummyDistance),
                Quaternion.Euler(0f, 180f, 0f));
            _spawned.Add(dummyGo);
            _dummyHealth = dummyGo.GetComponent<Health>();
            _dummy = dummyGo.GetComponent<TrainingDummy>();
        }

        [TearDown]
        public void TearDown()
        {
            foreach (Object o in _spawned)
            {
                Object.Destroy(o);
            }

            _spawned.Clear();
            _hits.Clear();
            Morale.Reset();
            TestClock.Restore();
        }

        [Test]
        public void Health_HeadHitKillsFromFull_TorsoHitOnlyHurts()
        {
            var go = new GameObject("health");
            try
            {
                var health = go.AddComponent<Health>();
                int deaths = 0;
                health.Died += (_, _) => deaths++;

                health.ApplyHit(new HitInfo(BodyZone.Torso, 30f, false, Vector3.zero, Vector3.left, 10f, null, null));
                Assert.That(health.Current, Is.EqualTo(health.Max - 30f));
                Assert.That(health.IsDead, Is.False);

                health.ApplyHit(new HitInfo(BodyZone.Head, float.PositiveInfinity, true, Vector3.zero, Vector3.left, 1f, null, null));
                Assert.That(health.IsDead, Is.True);
                Assert.That(deaths, Is.EqualTo(1));

                health.ApplyHit(new HitInfo(BodyZone.Torso, 30f, false, Vector3.zero, Vector3.left, 10f, null, null));
                Assert.That(deaths, Is.EqualTo(1), "a dead target is not hit again");

                health.Revive();
                Assert.That(health.Current, Is.EqualTo(health.Max));
            }
            finally
            {
                Object.DestroyImmediate(go);
            }
        }

        [UnityTest]
        public IEnumerator HorizontalSwingAtChestHeight_HitsTorso_DamagesWithoutKilling()
        {
            yield return Swing(eyeHeight: 1.42f, SwingDirection.Left);

            Assert.That(_hits.Count, Is.EqualTo(1), "exactly one hit per target per swing");
            Assert.That(_hits[0].Zone, Is.EqualTo(BodyZone.Torso));
            Assert.That(_hits[0].Lethal, Is.False);
            Assert.That(_dummyHealth.IsDead, Is.False);
            Assert.That(_dummyHealth.Current, Is.EqualTo(_dummyHealth.Max - _hits[0].Damage).Within(1e-3f));
            AssertDamageMatchesRules(_hits[0]);
        }

        /// <summary>Two dummies would not stand quite alike: the same is struck twice.</summary>
        [UnityTest]
        public IEnumerator InHighSpirits_HeStrikesATenthHarder()
        {
            _attacker.Side = Sides.First;
            yield return Swing(eyeHeight: 1.42f, SwingDirection.Left);
            Morale.Raise(Sides.First, 5f);
            yield return Swing(eyeHeight: 1.42f, SwingDirection.Left);

            Assert.That(_hits.Count, Is.EqualTo(2));
            Assert.That(_hits[1].Zone, Is.EqualTo(_hits[0].Zone));
            Assert.That(_hits[1].Damage / _hits[0].Damage, Is.EqualTo(Morale.High).Within(0.03f), "the two swings are not quite the same");
        }

        [UnityTest]
        public IEnumerator HorizontalSwingAtHeadHeight_KillsInstantly_AndTopplesAlongTheSwing()
        {
            Vector3 headBefore = _dummyHealth.transform.Find("Head").position;

            yield return Swing(eyeHeight: 1.98f, SwingDirection.Left);

            Assert.That(_hits.Count, Is.EqualTo(1));
            Assert.That(_hits[0].Zone, Is.EqualTo(BodyZone.Head));
            Assert.That(_hits[0].Lethal, Is.True);
            Assert.That(_dummyHealth.IsDead, Is.True);
            Assert.That(_dummy.IsToppled, Is.True);

            yield return new WaitForSeconds(1f);
            Vector3 headAfter = _dummyHealth.transform.Find("Head").position;
            Assert.That(headAfter.y, Is.LessThan(headBefore.y - 0.3f), "the dummy fell over");
            Assert.That(headAfter.x, Is.LessThan(headBefore.x - 0.2f), "a right-to-left cut knocks it to the attacker's left");
        }

        [UnityTest]
        public IEnumerator SwingAtShoulderHeight_HitsTheArmFirst()
        {
            yield return Swing(eyeHeight: 1.62f, SwingDirection.Left);

            Assert.That(_hits.Count, Is.EqualTo(1));
            Assert.That(_hits[0].Zone, Is.EqualTo(BodyZone.Arm));
            AssertDamageMatchesRules(_hits[0]);
        }

        [UnityTest]
        public IEnumerator LowSwing_HitsLeg()
        {
            yield return Swing(eyeHeight: 0.72f, SwingDirection.Left);

            Assert.That(_hits.Count, Is.EqualTo(1));
            Assert.That(_hits[0].Zone, Is.EqualTo(BodyZone.Leg));
            AssertDamageMatchesRules(_hits[0]);
        }

        [UnityTest]
        public IEnumerator Overhead_OnTheHead_Kills()
        {
            // Look slightly down at the head so the vertical swing plane passes through it.
            yield return Swing(eyeHeight: 2.1f, SwingDirection.Down, pitchDown: 10f);

            Assert.That(_hits.Count, Is.EqualTo(1));
            Assert.That(_hits[0].Zone, Is.EqualTo(BodyZone.Head));
            Assert.That(_dummyHealth.IsDead, Is.True);
            Assert.That(_hits[0].Direction.y, Is.LessThan(-0.5f), "an overhead cuts downwards");
        }

        [UnityTest]
        public IEnumerator TargetOutOfReach_TakesNoDamage()
        {
            // Move through the Rigidbody: it is interpolated, so a transform write alone is undone.
            var far = new Vector3(0f, 0f, 2.5f);
            _dummyHealth.GetComponent<Rigidbody>().position = far;
            _dummyHealth.transform.position = far;
            yield return new WaitForFixedUpdate();

            yield return Swing(eyeHeight: 1.42f, SwingDirection.Left);

            Assert.That(_hits, Is.Empty);
            Assert.That(_dummyHealth.Current, Is.EqualTo(_dummyHealth.Max));
        }

        [UnityTest]
        public IEnumerator WeaponInItsScabbard_CannotStrike_UntilItIsDrawn()
        {
            _attacker.Configure(Load<WeaponDefinition>("Assets/_Project/Data/Weapons/W_Gladius.asset"), _eye);
            Assert.That(_attacker.Sheathe(atOnce: true), Is.True, "it has a scabbard to go into");
            Assert.That(_attacker.TryStartAttack(SwingDirection.Left), Is.False);

            _attacker.Unsheathe();
            float end = Time.time + 2f * MeleeCombatant.DrawSeconds;
            while (!_attacker.TryStartAttack(SwingDirection.Left))
            {
                Assert.That(Time.time, Is.LessThan(end), "he never got it out");
                yield return null;
            }

            Assert.That(_attacker.InHand, Is.EqualTo(1f), "not before it is all the way out");
        }

        [UnityTest]
        public IEnumerator Attack_RunsWindupReleaseRecovery_AndIgnoresClicksMeanwhile()
        {
            _eye.localPosition = new Vector3(0f, 1.42f, 0f);
            WeaponDefinition sword = _attacker.Weapon;

            Assert.That(_attacker.TryStartAttack(SwingDirection.Left), Is.True);
            Assert.That(_attacker.CurrentPhase, Is.EqualTo(MeleeCombatant.Phase.Windup));
            Assert.That(_attacker.TryStartAttack(SwingDirection.Down), Is.False, "no new swing while one is running");

            yield return new WaitForSeconds(sword.WindupTime * 0.5f);
            Assert.That(_hits, Is.Empty, "the windup cannot hit");

            yield return WaitForPhase(MeleeCombatant.Phase.Release, 1f);
            yield return WaitForPhase(MeleeCombatant.Phase.Recovery, 1f);
            Assert.That(_hits.Count, Is.EqualTo(1));
            yield return WaitForPhase(MeleeCombatant.Phase.Idle, 1f);

            Assert.That(_attacker.CanAttack, Is.True);
            Assert.That(_attacker.CurrentDirection, Is.EqualTo(SwingDirection.Left));
        }

        [UnityTest]
        public IEnumerator KilledDummy_StandsBackUpAtFullHealth()
        {
            _dummy.RespawnDelay = 0.5f;
            Vector3 home = _dummy.transform.position;

            yield return Swing(eyeHeight: 1.98f, SwingDirection.Left);
            Assert.That(_dummyHealth.IsDead, Is.True);

            yield return new WaitForSeconds(0.8f);
            Assert.That(_dummyHealth.IsDead, Is.False);
            Assert.That(_dummyHealth.Current, Is.EqualTo(_dummyHealth.Max));
            Assert.That(_dummy.IsToppled, Is.False);
            Assert.That(Vector3.Distance(_dummy.transform.position, home), Is.LessThan(1e-3f));
        }

        // ------------------------------------------------------------------ thrust

        [UnityTest]
        public IEnumerator ThrustAtChestHeight_HitsTorso_PushingStraightAway()
        {
            yield return Thrust(eyeHeight: 1.42f);

            Assert.That(_hits.Count, Is.EqualTo(1));
            HitInfo hit = _hits[0];
            Assert.That(hit.Kind, Is.EqualTo(AttackKind.Thrust));
            Assert.That(hit.Zone, Is.EqualTo(BodyZone.Torso));
            Assert.That(_dummyHealth.IsDead, Is.False);
            Assert.That(Vector3.Dot(hit.Direction, Vector3.forward), Is.GreaterThan(0.95f), "pushes along the thrust");

            WeaponDefinition sword = _attacker.Weapon;
            float multiplier = DamageRules.Multiplier(hit.Zone);
            Assert.That(hit.Damage, Is.InRange(sword.ThrustDamage * multiplier * sword.SpeedFactorRange.x - 1e-3f,
                sword.ThrustDamage * multiplier * sword.SpeedFactorRange.y + 1e-3f));
        }

        [UnityTest]
        public IEnumerator ThrustToTheHead_KillsInstantly()
        {
            yield return Thrust(eyeHeight: 2.0f);

            Assert.That(_hits.Count, Is.EqualTo(1));
            Assert.That(_hits[0].Zone, Is.EqualTo(BodyZone.Head));
            Assert.That(_dummyHealth.IsDead, Is.True);
        }

        [UnityTest]
        public IEnumerator Thrust_ReachesFurtherThanASwing()
        {
            var far = new Vector3(0f, 0f, 1.7f);
            _dummyHealth.GetComponent<Rigidbody>().position = far;
            _dummyHealth.transform.position = far;
            yield return new WaitForFixedUpdate();

            yield return Swing(eyeHeight: 1.42f, SwingDirection.Left);
            Assert.That(_hits, Is.Empty, "a swing falls short");

            yield return Thrust(eyeHeight: 1.42f);
            Assert.That(_hits.Count, Is.EqualTo(1), "the thrust reaches");
            Assert.That(_attacker.ApproximateThrustReach, Is.GreaterThan(_attacker.ApproximateReach));
        }

        [UnityTest]
        public IEnumerator Thrust_RunsItsOwnPhases_AndIgnoresAttacksMeanwhile()
        {
            _eye.localPosition = new Vector3(0f, 1.42f, 0f);
            Assert.That(_attacker.TryStartThrust(), Is.True);
            Assert.That(_attacker.CurrentAttack, Is.EqualTo(AttackKind.Thrust));
            Assert.That(_attacker.CurrentPhase, Is.EqualTo(MeleeCombatant.Phase.Windup));
            Assert.That(_attacker.TryStartAttack(SwingDirection.Down), Is.False);
            Assert.That(_attacker.TryStartThrust(), Is.False);

            yield return WaitForPhase(MeleeCombatant.Phase.Release, 1f);
            yield return WaitForPhase(MeleeCombatant.Phase.Recovery, 1f);
            Assert.That(_hits.Count, Is.EqualTo(1));
            yield return WaitForPhase(MeleeCombatant.Phase.Idle, 1f);

            Assert.That(_attacker.TryStartAttack(SwingDirection.Left), Is.True);
            Assert.That(_attacker.CurrentAttack, Is.EqualTo(AttackKind.Swing), "a later swing is a swing again");
        }

        /// <summary>Castle walls and hills are meshes that are not convex: the blade used to ring off at its own grip there, with an error for every frame it was looked for.</summary>
        [UnityTest]
        public IEnumerator BladeAgainstAWallOfAnyShape_RingsOffWhereItTouches()
        {
            const float wallAt = 0.8f;
            _dummyHealth.gameObject.SetActive(false);
            GameObject wall = GameObject.CreatePrimitive(PrimitiveType.Quad); // it comes with a mesh for a collider
            _spawned.Add(wall);
            wall.transform.position = new Vector3(0f, 1.5f, wallAt);
            wall.transform.localScale = new Vector3(6f, 3f, 1f);
            Assert.That(wall.GetComponent<MeshCollider>().convex, Is.False);
            Physics.SyncTransforms();
            var touched = new List<CombatContact>();
            void Note(CombatContact contact) => touched.Add(contact);
            MeleeCombatant.AnyContact += Note;
            try
            {
                yield return Swing(eyeHeight: 1.42f, SwingDirection.Left);
                yield return Thrust(eyeHeight: 1.42f);
            }
            finally
            {
                MeleeCombatant.AnyContact -= Note;
            }

            Assert.That(touched.ConvertAll(c => c.Type), Is.EqualTo(new[] { ContactType.Environment, ContactType.Environment }), "once for the swing and once for the thrust");
            foreach (CombatContact contact in touched)
            {
                Assert.That(contact.Point.z, Is.EqualTo(wallAt).Within(0.02f), $"not on the wall: {contact.Point}");
            }
        }

        // ------------------------------------------------------------------ helpers

        private IEnumerator Thrust(float eyeHeight)
        {
            _eye.localPosition = new Vector3(0f, eyeHeight, 0f);
            _eye.localRotation = Quaternion.identity;
            Assert.That(_attacker.TryStartThrust(), Is.True);
            yield return WaitForPhase(MeleeCombatant.Phase.Idle, 3f);
        }

        private IEnumerator Swing(float eyeHeight, SwingDirection direction, float pitchDown = 0f)
        {
            _eye.localPosition = new Vector3(0f, eyeHeight, 0f);
            _eye.localRotation = Quaternion.Euler(pitchDown, 0f, 0f);
            Assert.That(_attacker.TryStartAttack(direction), Is.True);
            yield return WaitForPhase(MeleeCombatant.Phase.Idle, 3f);
        }

        private IEnumerator WaitForPhase(MeleeCombatant.Phase phase, float timeout)
        {
            float end = Time.time + timeout;
            while (_attacker.CurrentPhase != phase)
            {
                Assert.That(Time.time, Is.LessThan(end), $"attacker never reached {phase}");
                yield return null;
            }
        }

        private void AssertDamageMatchesRules(HitInfo hit)
        {
            WeaponDefinition sword = _attacker.Weapon;
            float min = sword.CutDamage * DamageRules.Multiplier(hit.Zone) * sword.SpeedFactorRange.x;
            float max = sword.CutDamage * DamageRules.Multiplier(hit.Zone) * sword.SpeedFactorRange.y;
            Assert.That(hit.Damage, Is.InRange(min - 1e-3f, max + 1e-3f));
            Assert.That(hit.Speed, Is.GreaterThan(1f), "the blade was moving at contact");
        }

        private static T Load<T>(string path) where T : Object
        {
#if UNITY_EDITOR
            var asset = UnityEditor.AssetDatabase.LoadAssetAtPath<T>(path);
            Assert.That(asset, Is.Not.Null, $"missing {path}: run Medieval Combat > Build M0 Arena");
            return asset;
#else
            Assert.Ignore("needs the editor asset database");
            return null;
#endif
        }
    }
}
