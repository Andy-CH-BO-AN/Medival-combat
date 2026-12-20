using System.Collections;
using System.Collections.Generic;
using MedievalCombat.Combat;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;

namespace MedievalCombat.Tests
{
    /// <summary>
    /// The spear assets on the real training dummy: two grips that switch into each other, the
    /// two-handed grip reaching furthest, and the shaft hitting weakly when the target is too close.
    /// </summary>
    public class SpearTests
    {
        private const string OneHandPath = "Assets/_Project/Data/Weapons/W_Spear_OneHand.asset";
        private const string TwoHandPath = "Assets/_Project/Data/Weapons/W_Spear_TwoHand.asset";
        private const string SwordPath = "Assets/_Project/Data/Weapons/W_ArmingSword.asset";
        private const string DummyPath = "Assets/_Project/Prefabs/TrainingDummy.prefab";

        private readonly List<Object> _spawned = new List<Object>();
        private readonly List<HitInfo> _hits = new List<HitInfo>();
        private int _previousFrameRate;
        private WeaponDefinition _oneHand;
        private WeaponDefinition _twoHand;
        private MeleeCombatant _fighter;
        private Transform _eye;
        private Transform _rig;
        private Health _dummy;

        [SetUp]
        public void SetUp()
        {
            _previousFrameRate = Application.targetFrameRate;
            Application.targetFrameRate = 60;
            _oneHand = Load<WeaponDefinition>(OneHandPath);
            _twoHand = Load<WeaponDefinition>(TwoHandPath);

            GameObject floor = GameObject.CreatePrimitive(PrimitiveType.Cube);
            floor.transform.position = new Vector3(0f, -0.5f, 0f);
            floor.transform.localScale = new Vector3(20f, 1f, 20f);
            _spawned.Add(floor);

            var go = new GameObject("Spearman");
            _spawned.Add(go);
            _eye = new GameObject("Eye").transform;
            _eye.SetParent(go.transform, false);
            _eye.localPosition = new Vector3(0f, 1.42f, 0f);
            _rig = new GameObject("WeaponRig").transform;
            _rig.SetParent(_eye, false);
            _fighter = go.AddComponent<MeleeCombatant>();
            _fighter.Configure(_oneHand, _eye, _rig);
            _fighter.HitLanded += (hit, _) => _hits.Add(hit);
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
            Application.targetFrameRate = _previousFrameRate;
        }

        [Test]
        public void TheTwoGrips_AreOneWeapon_WithTheTwoHandedReachingFurthest()
        {
            Assert.That(_oneHand.AlternateGrip, Is.EqualTo(_twoHand));
            Assert.That(_twoHand.AlternateGrip, Is.EqualTo(_oneHand));
            Assert.That(_oneHand.IsTwoHanded, Is.False);
            Assert.That(_twoHand.IsTwoHanded, Is.True);
            Assert.That(_twoHand.SupportGrip, Is.GreaterThan(0f), "the left hand has somewhere to hold");
            Assert.That(_oneHand.ModelPrefab, Is.Not.Null);
            Assert.That(_twoHand.ModelPrefab, Is.EqualTo(_oneHand.ModelPrefab), "one model, held at two places");

            float oneHandReach = _fighter.ApproximateThrustReach;
            Assert.That(oneHandReach, Is.EqualTo(2.0f).Within(0.15f));
            var sword = Load<WeaponDefinition>(SwordPath);
            Assert.That(sword.AlternateGrip, Is.Null, "the sword has one grip");
            Assert.That(oneHandReach, Is.GreaterThan(sword.ThrustExtension + sword.BladeEnd + 0.1f + 0.1f));

            Assert.That(_fighter.Equip(_twoHand), Is.True);
            Assert.That(_fighter.ApproximateThrustReach, Is.EqualTo(2.6f).Within(0.15f));
        }

        [UnityTest]
        public IEnumerator SwitchingGrip_TakesTime_ThenTheOtherGripIsHeld()
        {
            Assert.That(_fighter.CanSwitchGrip, Is.True);
            Transform model = _rig.Find(_oneHand.ModelPrefab.name);
            Assert.That(model, Is.Not.Null, "the spear model was put in hand");
            Assert.That(model.localPosition, Is.EqualTo(_oneHand.ModelOffset));

            Assert.That(_fighter.TrySwitchGrip(), Is.True);
            Assert.That(_fighter.CurrentPhase, Is.EqualTo(MeleeCombatant.Phase.ChangingWeapon));
            Assert.That(_fighter.Weapon, Is.EqualTo(_twoHand));
            Assert.That(_fighter.TryStartThrust(), Is.False, "no attack while changing hands");
            Assert.That(_fighter.TryStartBlock(), Is.False, "no block either");

            yield return new WaitForSeconds(_twoHand.GripSwitchTime + 0.1f);
            Assert.That(_fighter.CurrentPhase, Is.EqualTo(MeleeCombatant.Phase.Idle));
            Assert.That(_rig.childCount, Is.EqualTo(1), "the old model was replaced, not added to");
            Assert.That(_rig.GetChild(0).localPosition, Is.EqualTo(_twoHand.ModelOffset), "held further back");
            Assert.That(_fighter.TryGetSupportGrip(out _), Is.True);

            Assert.That(_fighter.TrySwitchGrip(), Is.True);
            yield return new WaitForSeconds(_oneHand.GripSwitchTime + 0.1f);
            Assert.That(_fighter.Weapon, Is.EqualTo(_oneHand));
            Assert.That(_fighter.TryGetSupportGrip(out _), Is.False);
        }

        [UnityTest]
        public IEnumerator TwoHandedThrust_ReachesWhereTheOneHandedFallsShort()
        {
            yield return PlaceDummy(2.4f);

            yield return Thrust(1.42f);
            Assert.That(_hits, Is.Empty, "one hand falls short at 2.4 m");

            _fighter.Equip(_twoHand);
            yield return Thrust(1.42f);
            Assert.That(_hits.Count, Is.EqualTo(1), "two hands reach");
            Assert.That(_hits[0].ShaftHit, Is.False, "with the head");
            Assert.That(_hits[0].Zone, Is.EqualTo(BodyZone.Torso));
            Assert.That(_hits[0].Damage, Is.GreaterThanOrEqualTo(_twoHand.ThrustDamage * _twoHand.SpeedFactorRange.x - 1e-3f));
        }

        [UnityTest]
        public IEnumerator TooClose_OnlyTheShaftHits_WeakAndNeverLethal()
        {
            _fighter.Equip(_twoHand);
            yield return PlaceDummy(0.9f);

            yield return Thrust(2.0f); // at head height: the head would be lethal with the spearhead
            Assert.That(_hits.Count, Is.EqualTo(1));
            HitInfo hit = _hits[0];
            Assert.That(hit.ShaftHit, Is.True);
            Assert.That(hit.Zone, Is.EqualTo(BodyZone.Head));
            Assert.That(hit.Lethal, Is.False);
            Assert.That(_dummy.IsDead, Is.False);
            Assert.That(hit.Damage, Is.LessThanOrEqualTo(_twoHand.ThrustDamage * _twoHand.ShaftDamageScale
                * _twoHand.SpeedFactorRange.y + 1e-3f));
        }

        [UnityTest]
        public IEnumerator ChangingWeapon_InterruptsAnAttack_ButNotAStun()
        {
            var sword = Load<WeaponDefinition>(SwordPath);
            Assert.That(_fighter.TryStartThrust(), Is.True);
            Assert.That(_fighter.TryChangeWeapon(sword), Is.True, "mid-windup");
            Assert.That(_fighter.CurrentPhase, Is.EqualTo(MeleeCombatant.Phase.ChangingWeapon));
            Assert.That(_fighter.TryChangeWeapon(_oneHand), Is.False, "one change at a time");
            yield return new WaitForSeconds(_fighter.WeaponChangeTime + 0.1f);
            Assert.That(_fighter.CurrentPhase, Is.EqualTo(MeleeCombatant.Phase.Idle));
            Assert.That(_fighter.Weapon, Is.EqualTo(sword));

            _fighter.Stun(1f);
            Assert.That(_fighter.TryChangeWeapon(_oneHand), Is.False, "not while stunned");
            Assert.That(_fighter.TrySwitchGrip(), Is.False);
        }

        [Test]
        public void TheSword_CannotSwitchGrip()
        {
            Assert.That(_fighter.Equip(Load<WeaponDefinition>(SwordPath)), Is.True);
            Assert.That(_fighter.CanSwitchGrip, Is.False);
            Assert.That(_fighter.TrySwitchGrip(), Is.False);
        }

        // ------------------------------------------------------------------ helpers

        private IEnumerator PlaceDummy(float distance)
        {
            var go = Object.Instantiate(Load<GameObject>(DummyPath), new Vector3(0f, 0f, distance), Quaternion.Euler(0f, 180f, 0f));
            _spawned.Add(go);
            _dummy = go.GetComponent<Health>();
            yield return new WaitForFixedUpdate();
        }

        private IEnumerator Thrust(float eyeHeight)
        {
            _eye.localPosition = new Vector3(0f, eyeHeight, 0f);
            Assert.That(_fighter.TryStartThrust(), Is.True);
            float end = Time.time + 3f;
            while (_fighter.CurrentPhase != MeleeCombatant.Phase.Idle)
            {
                Assert.That(Time.time, Is.LessThan(end), "the thrust never finished");
                yield return null;
            }
        }

        private static T Load<T>(string path) where T : Object
        {
#if UNITY_EDITOR
            var asset = UnityEditor.AssetDatabase.LoadAssetAtPath<T>(path);
            Assert.That(asset, Is.Not.Null, $"missing {path}: run Medieval Combat > Build All Scenes");
            return asset;
#else
            Assert.Ignore("needs the editor's AssetDatabase");
            return null;
#endif
        }
    }
}
