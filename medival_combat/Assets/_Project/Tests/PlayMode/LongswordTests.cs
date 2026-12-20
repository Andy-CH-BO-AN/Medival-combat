using System.Collections;
using System.Collections.Generic;
using MedievalCombat.Combat;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;

namespace MedievalCombat.Tests
{
    /// <summary>
    /// The real longsword on minimal fighters. A attacks from the origin facing +Z; B stands
    /// facing A.
    /// </summary>
    public class LongswordTests
    {
        private const string SwordPath = "Assets/_Project/Data/Weapons/W_ArmingSword.asset";
        private const string ShieldPath = "Assets/_Project/Data/Weapons/S_Shield.asset";
        private const string LongswordPath = "Assets/_Project/Data/Weapons/W_Longsword.asset";

        private readonly List<Object> _spawned = new List<Object>();
        private readonly List<CombatContact> _contacts = new List<CombatContact>();
        private readonly List<HitInfo> _hits = new List<HitInfo>();
        private WeaponDefinition _sword;
        private ShieldDefinition _shield;
        private WeaponDefinition _longsword;
        private int _previousFrameRate;

        [SetUp]
        public void SetUp()
        {
            _previousFrameRate = Application.targetFrameRate;
            Application.targetFrameRate = 60;
            _sword = Load<WeaponDefinition>(SwordPath);
            _shield = Load<ShieldDefinition>(ShieldPath);
            _longsword = Load<WeaponDefinition>(LongswordPath);

            GameObject floor = GameObject.CreatePrimitive(PrimitiveType.Cube);
            floor.transform.position = new Vector3(0f, -0.5f, 0f);
            floor.transform.localScale = new Vector3(20f, 1f, 20f);
            _spawned.Add(floor);

            MeleeCombatant.AnyContact += OnContact;
            MeleeCombatant.AnyHitLanded += OnHit;
        }

        [TearDown]
        public void TearDown()
        {
            MeleeCombatant.AnyContact -= OnContact;
            MeleeCombatant.AnyHitLanded -= OnHit;
            foreach (Object o in _spawned)
            {
                Object.Destroy(o);
            }

            _spawned.Clear();
            _contacts.Clear();
            _hits.Clear();
            Application.targetFrameRate = _previousFrameRate;
        }

        private void OnContact(CombatContact contact) => _contacts.Add(contact);

        private void OnHit(MeleeCombatant attacker, HitInfo hit, HitZone zone) => _hits.Add(hit);

        [Test]
        public void TheLongsword_IsATwoHandedSword_ThatReachesFurther()
        {
            Assert.That(_longsword.IsTwoHanded, Is.True);
            Assert.That(_longsword.CanThrust, Is.True, "it cuts and thrusts");
            Assert.That(_longsword.SupportGrip, Is.GreaterThan(0f));
            Assert.That(_longsword.ModelPrefab, Is.Not.Null);
            Assert.That(_longsword.ParryWindowScale, Is.GreaterThan(1f));

            MeleeCombatant f = Fighter("F", Vector3.zero, 0f, _sword);
            float swordReach = f.ApproximateReach;
            float swordThrust = f.ApproximateThrustReach;
            Assert.That(f.Equip(_longsword), Is.True);
            Assert.That(f.ApproximateReach, Is.GreaterThan(swordReach + 0.25f));
            Assert.That(f.ApproximateThrustReach, Is.GreaterThan(swordThrust));
            Assert.That(f.SetShield(_shield), Is.True);
            Assert.That(f.ShieldActive, Is.False, "no shield with two hands on the hilt");
        }

        [UnityTest]
        public IEnumerator ALateBlock_IsStillAParry_WithTheLongsword_ButNotWithTheSword()
        {
            MeleeCombatant a = Fighter("A", Vector3.zero, 0f, _sword);
            MeleeCombatant withSword = Fighter("S", new Vector3(-2f, 0f, 0.9f), 180f, _sword);
            MeleeCombatant withLongsword = Fighter("L", new Vector3(2f, 0f, 0.9f), 180f, _longsword);
            Assert.That(withLongsword.CurrentParryWindow, Is.EqualTo(withSword.ParryWindow * _longsword.ParryWindowScale).Within(1e-4f));

            Assert.That(withSword.TryStartBlock(), Is.True);
            Assert.That(withLongsword.TryStartBlock(), Is.True);
            // Between the sword's window (0.25 s) and the longsword's (0.375 s).
            yield return new WaitForSeconds(0.3f);
            Assert.That(withSword.ResolveIncoming(a, bladeContact: true), Is.EqualTo(MeleeCombatant.DefenseResult.Blocked));
            Assert.That(withLongsword.ResolveIncoming(a, bladeContact: true), Is.EqualTo(MeleeCombatant.DefenseResult.Parried));
        }

        [UnityTest]
        public IEnumerator Longsword_LandsFromWhereTheSwordFallsShort()
        {
            MeleeCombatant a = Fighter("A", Vector3.zero, 0f, _sword);
            Fighter("B", new Vector3(0f, 0f, 1.7f), 180f, _sword);
            Assert.That(a.TryStartAttack(SwingDirection.Left), Is.True);
            yield return WaitIdle(a);
            Assert.That(_hits, Is.Empty, "the arming sword falls short at 1.7 m");

            Assert.That(a.Equip(_longsword), Is.True);
            Assert.That(a.TryStartAttack(SwingDirection.Left), Is.True);
            yield return WaitIdle(a);
            Assert.That(_hits.Count, Is.EqualTo(1), "the longsword lands");
            Assert.That(_hits[0].Weapon, Is.EqualTo(_longsword));
        }

        private static IEnumerator WaitIdle(MeleeCombatant combatant)
        {
            float end = Time.time + 3f;
            while (combatant.CurrentPhase != MeleeCombatant.Phase.Idle)
            {
                Assert.That(Time.time, Is.LessThan(end), "never went idle");
                yield return null;
            }
        }

        // ------------------------------------------------------------------ helpers

        private MeleeCombatant Fighter(string name, Vector3 feet, float yaw, WeaponDefinition weapon)
        {
            var go = new GameObject(name);
            _spawned.Add(go);
            go.transform.SetPositionAndRotation(feet, Quaternion.Euler(0f, yaw, 0f));

            var eye = new GameObject("Eye").transform;
            eye.SetParent(go.transform, false);
            eye.localPosition = new Vector3(0f, 1.42f, 0f);

            go.AddComponent<Health>();
            go.AddComponent<Stamina>();

            var torso = new GameObject("Torso");
            torso.transform.SetParent(go.transform, false);
            torso.transform.localPosition = new Vector3(0f, 1.3f, 0f);
            var capsule = torso.AddComponent<CapsuleCollider>();
            capsule.radius = 0.2f;
            capsule.height = 0.8f;
            capsule.isTrigger = true;
            torso.AddComponent<HitZone>();

            var combatant = go.AddComponent<MeleeCombatant>();
            combatant.Configure(weapon, eye);
            return combatant;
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
