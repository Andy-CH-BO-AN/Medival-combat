using System.Collections;
using System.Collections.Generic;
using MedievalCombat.Combat;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;

namespace MedievalCombat.Tests
{
    /// <summary>
    /// The real hand axe and great axe on minimal fighters. A attacks from the origin facing +Z;
    /// B stands 0.9 m away facing A, past the parry window when it blocks.
    /// </summary>
    public class AxeTests
    {
        private const string SwordPath = "Assets/_Project/Data/Weapons/W_ArmingSword.asset";
        private const string LongswordPath = "Assets/_Project/Data/Weapons/W_Longsword.asset";
        private const string HandAxePath = "Assets/_Project/Data/Weapons/W_HandAxe.asset";
        private const string GreatAxePath = "Assets/_Project/Data/Weapons/W_GreatAxe.asset";
        private const string ShieldPath = "Assets/_Project/Data/Weapons/S_Shield.asset";

        private readonly List<Object> _spawned = new List<Object>();
        private readonly List<CombatContact> _contacts = new List<CombatContact>();
        private readonly List<HitInfo> _hits = new List<HitInfo>();
        private WeaponDefinition _sword;
        private WeaponDefinition _longsword;
        private WeaponDefinition _handAxe;
        private WeaponDefinition _greatAxe;
        private ShieldDefinition _shield;

        [SetUp]
        public void SetUp()
        {
            TestClock.Fast();
            _sword = Load<WeaponDefinition>(SwordPath);
            _longsword = Load<WeaponDefinition>(LongswordPath);
            _handAxe = Load<WeaponDefinition>(HandAxePath);
            _greatAxe = Load<WeaponDefinition>(GreatAxePath);
            _shield = Load<ShieldDefinition>(ShieldPath);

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
            TestClock.Restore();
        }

        private void OnContact(CombatContact contact) => _contacts.Add(contact);

        private void OnHit(MeleeCombatant attacker, HitInfo hit, HitZone zone) => _hits.Add(hit);

        [UnityTest]
        public IEnumerator HandAxe_HooksARaisedShieldAside()
        {
            MeleeCombatant a = Fighter("A", Vector3.zero, 0f, _handAxe);
            MeleeCombatant b = Fighter("B", new Vector3(0f, 0f, 0.9f), 180f, _sword);
            Assert.That(b.SetShield(_shield), Is.True);
            Assert.That(b.TryStartBlock(), Is.True);
            yield return new WaitForSeconds(0.4f);

            Assert.That(a.TryStartAttack(SwingDirection.Left), Is.True);
            yield return WaitForContact(1.5f);

            Assert.That(_contacts[0].Type, Is.EqualTo(ContactType.GuardBroken));
            Assert.That(b.IsBlocking, Is.False);
            Assert.That(b.IsStunned, Is.True, "the shield is dragged aside: an opening");
            Assert.That(b.Stamina.Current, Is.EqualTo(b.Stamina.Max - _shield.BlockStaminaCost * _handAxe.ShieldStaminaScale).Within(0.5f),
                "the axe bites deeper into a shield");
            Assert.That(_hits, Is.Empty, "the blow itself was still stopped");
        }

        [UnityTest]
        public IEnumerator GreatAxe_BlockedByTwoHandedWeapon_DrainsMoreStamina()
        {
            MeleeCombatant a = Fighter("A", Vector3.zero, 0f, _greatAxe);
            MeleeCombatant b = Fighter("B", new Vector3(0f, 0f, 1.1f), 180f, _longsword);
            float baseBlock = b.BlockStaminaCost;
            Assert.That(b.TryStartBlock(), Is.True);
            yield return new WaitForSeconds(0.4f);

            Assert.That(a.TryStartAttack(SwingDirection.Left), Is.True);
            yield return WaitForContact(2f);
            Assert.That(_contacts[0].Type, Is.EqualTo(ContactType.Blocked));
            Assert.That(b.Stamina.Current, Is.EqualTo(b.Stamina.Max - baseBlock * _greatAxe.BlockStaminaScale).Within(0.5f));
            Assert.That(_hits, Is.Empty);
        }

        [UnityTest]
        public IEnumerator GreatAxe_CrushesOneHandHeldBlock_ButCanBeParried()
        {
            MeleeCombatant a = Fighter("A", Vector3.zero, 0f, _greatAxe);
            MeleeCombatant b = Fighter("B", new Vector3(0f, 0f, 1.1f), 180f, _sword);
            Assert.That(b.TryStartBlock(), Is.True);
            yield return new WaitForSeconds(0.4f);

            Assert.That(a.TryStartAttack(SwingDirection.Left), Is.True);
            yield return WaitForContact(2f);
            float hitEnd = Time.time + 1f;
            while (_hits.Count == 0)
            {
                Assert.That(Time.time, Is.LessThan(hitEnd), "crush-through never landed damage");
                yield return null;
            }

            Assert.That(_contacts[0].Type, Is.EqualTo(ContactType.GuardBroken));
            Assert.That(b.IsStunned, Is.True);
            Assert.That(_hits[0].Lethal, Is.False);
            Assert.That(_hits[0].Damage, Is.GreaterThan(0f));
            Assert.That(_hits[0].Damage, Is.LessThan(_greatAxe.CutDamage * _greatAxe.SpeedFactorRange.y));

            // Timed parry with a one-handed sword still deflects the great axe.
            _contacts.Clear();
            _hits.Clear();
            float idleEnd = Time.time + 3f;
            while (a.CurrentPhase != MeleeCombatant.Phase.Idle || b.CurrentPhase != MeleeCombatant.Phase.Idle)
            {
                Assert.That(Time.time, Is.LessThan(idleEnd), "fighters never returned to idle");
                yield return null;
            }

            yield return new WaitForSeconds(b.BlockCooldown + 0.05f);
            Assert.That(a.TryStartAttack(SwingDirection.Left), Is.True);
            float releaseEnd = Time.time + 2f;
            while (a.CurrentPhase != MeleeCombatant.Phase.Release)
            {
                Assert.That(Time.time, Is.LessThan(releaseEnd), "great axe never entered release");
                yield return null;
            }

            Assert.That(b.TryStartBlock(), Is.True);
            yield return WaitForContact(1.5f);
            Assert.That(_contacts[0].Type, Is.EqualTo(ContactType.Parried));
            Assert.That(a.IsStunned, Is.True);
            Assert.That(_hits, Is.Empty);
        }

        [UnityTest]
        public IEnumerator GreatAxe_Hit_IsHeavyEnoughToKnockDown()
        {
            MeleeCombatant a = Fighter("A", Vector3.zero, 0f, _greatAxe);
            Fighter("B", new Vector3(0f, 0f, 1.1f), 180f, _sword);

            Assert.That(a.TryStartAttack(SwingDirection.Left), Is.True);
            float end = Time.time + 2f;
            while (_hits.Count == 0)
            {
                Assert.That(Time.time, Is.LessThan(end), "the great axe never landed");
                yield return null;
            }

            Assert.That(_hits[0].ShaftHit, Is.False);
            Assert.That(HitReactionRules.Classify(_hits[0].Damage, false, false, 20f, 45f), Is.EqualTo(HitReactionTier.Knockdown));
        }

        [Test]
        public void GreatAxe_CannotBeTakenUp_WithAShield()
        {
            MeleeCombatant f = Fighter("F", Vector3.zero, 0f, _handAxe);
            Assert.That(f.SetShield(_shield), Is.True);
            Assert.That(f.TryChangeWeapon(_greatAxe), Is.False);
            Assert.That(f.Weapon, Is.EqualTo(_handAxe));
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

        private IEnumerator WaitForContact(float timeout)
        {
            float end = Time.time + timeout;
            while (_contacts.Count == 0)
            {
                Assert.That(Time.time, Is.LessThan(end), $"no contact happened (hits: {_hits.Count})");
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
