using System.Collections;
using System.Collections.Generic;
using MedievalCombat.Combat;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;

namespace MedievalCombat.Tests
{
    /// <summary>
    /// Bare fists and the kick on minimal fighters. A attacks from the origin facing +Z; B stands
    /// facing A.
    /// </summary>
    public class UnarmedKickTests
    {
        private const string SwordPath = "Assets/_Project/Data/Weapons/W_ArmingSword.asset";
        private const string ShieldPath = "Assets/_Project/Data/Weapons/S_Shield.asset";
        private const string FistsPath = "Assets/_Project/Data/Weapons/W_Fists.asset";

        private readonly List<Object> _spawned = new List<Object>();
        private readonly List<CombatContact> _contacts = new List<CombatContact>();
        private readonly List<HitInfo> _hits = new List<HitInfo>();
        private WeaponDefinition _sword;
        private ShieldDefinition _shield;
        private WeaponDefinition _fists;

        [SetUp]
        public void SetUp()
        {
            TestClock.Fast();
            _sword = Load<WeaponDefinition>(SwordPath);
            _shield = Load<ShieldDefinition>(ShieldPath);
            _fists = Load<WeaponDefinition>(FistsPath);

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
        public IEnumerator APunchToTheHead_Hurts_ButDoesNotKill()
        {
            MeleeCombatant a = Fighter("A", Vector3.zero, 0f, _fists);
            MeleeCombatant b = Fighter("B", new Vector3(0f, 0f, 0.75f), 180f, _sword);
            b.GetComponentInChildren<HitZone>().Configure(BodyZone.Head, SurfaceKind.Flesh);
            var health = b.GetComponent<Health>();

            Assert.That(a.TryStartAttack(SwingDirection.Left), Is.True);
            yield return WaitIdle(a);
            Assert.That(_hits.Count, Is.EqualTo(1), "the hook landed");
            Assert.That(_hits[0].Zone, Is.EqualTo(BodyZone.Head));
            Assert.That(_hits[0].Lethal, Is.False);
            Assert.That(health.IsDead, Is.False);
            Assert.That(health.Current, Is.LessThan(health.Max));
        }

        [UnityTest]
        public IEnumerator BareFists_AlternateLeftAndRight_UnlessCarryingAShield()
        {
            MeleeCombatant a = Fighter("A", Vector3.zero, 0f, _fists);
            MeleeCombatant b = Fighter("B", new Vector3(0f, 0f, 0.75f), 180f, _sword);

            Assert.That(a.TryStartAttack(SwingDirection.Left), Is.True);
            bool firstLeft = a.PunchingLeft;
            yield return WaitIdle(a);
            Assert.That(_hits.Count, Is.EqualTo(1), "first punch landed");

            Assert.That(a.TryStartAttack(SwingDirection.Left), Is.True);
            bool secondLeft = a.PunchingLeft;
            Assert.That(secondLeft, Is.Not.EqualTo(firstLeft), "second punch uses the other hand");
            yield return WaitIdle(a);
            Assert.That(_hits.Count, Is.EqualTo(2), "second punch landed");

            Assert.That(a.TryStartAttack(SwingDirection.Right), Is.True);
            Assert.That(a.PunchingLeft, Is.EqualTo(firstLeft), "third punch alternates back");
            yield return WaitIdle(a);

            Assert.That(a.SetShield(_shield), Is.True);
            Assert.That(a.TryStartAttack(SwingDirection.Left), Is.True);
            Assert.That(a.PunchingLeft, Is.False, "carrying a shield punches with the right hand only");
            yield return WaitIdle(a);
            Assert.That(a.TryStartAttack(SwingDirection.Left), Is.True);
            Assert.That(a.PunchingLeft, Is.False, "still right hand with a shield");
            yield return WaitIdle(a);
        }

        [UnityTest]
        public IEnumerator BareFists_CannotBlockOrParryAColdWeapon_ButCanBlockBareFists()
        {
            MeleeCombatant a = Fighter("A", Vector3.zero, 0f, _sword);
            MeleeCombatant b = Fighter("B", new Vector3(0f, 0f, 0.9f), 180f, _fists);
            Assert.That(b.TryStartBlock(), Is.True);
            yield return new WaitForSeconds(0.4f);

            // Held block against a sword: goes straight through.
            Assert.That(a.TryStartAttack(SwingDirection.Left), Is.True);
            yield return WaitIdle(a);
            Assert.That(_contacts, Is.Empty, "bare fists cannot block a sword");
            Assert.That(_hits.Count, Is.EqualTo(1));
            Assert.That(b.Health.Current, Is.LessThan(b.Health.Max));

            // Timed parry against a sword: still goes straight through.
            _hits.Clear();
            yield return new WaitForSeconds(0.5f); // b's flinch ends
            b.EndBlock();
            yield return new WaitForSeconds(b.BlockCooldown + 0.05f);
            float healthBeforeParry = b.Health.Current;
            Assert.That(a.TryStartAttack(SwingDirection.Left), Is.True);
            float releaseEnd = Time.time + 1f;
            while (a.CurrentPhase != MeleeCombatant.Phase.Release)
            {
                Assert.That(Time.time, Is.LessThan(releaseEnd), "sword never entered release");
                yield return null;
            }

            Assert.That(b.TryStartBlock(), Is.True);
            yield return WaitIdle(a);
            Assert.That(_contacts, Is.Empty, "bare fists cannot parry a sword");
            Assert.That(_hits.Count, Is.EqualTo(1));
            Assert.That(b.Health.Current, Is.LessThan(healthBeforeParry));

            // Against bare fists, blocking still works.
            _hits.Clear();
            yield return new WaitForSeconds(0.5f);
            Assert.That(a.TryChangeWeapon(_fists), Is.True);
            yield return new WaitForSeconds(a.WeaponChangeTime + 0.1f);
            b.EndBlock();
            yield return new WaitForSeconds(b.BlockCooldown + 0.05f);
            b.transform.position = new Vector3(0f, 0f, 0.75f);
            Assert.That(b.TryStartBlock(), Is.True);
            yield return new WaitForSeconds(0.4f);
            Assert.That(a.TryStartAttack(SwingDirection.Left), Is.True);
            yield return WaitForContact(1.5f);
            Assert.That(_contacts[0].Type, Is.EqualTo(ContactType.Blocked));
            Assert.That(b.Stamina.Current, Is.EqualTo(b.Stamina.Max - b.BlockStaminaCost * _fists.DefendStaminaScale).Within(0.5f));
            Assert.That(_hits, Is.Empty);
        }

        [UnityTest]
        public IEnumerator AKick_BreaksARaisedGuard()
        {
            MeleeCombatant a = Fighter("A", Vector3.zero, 0f, _sword);
            MeleeCombatant b = Fighter("B", new Vector3(0f, 0f, 0.8f), 180f, _sword);
            Assert.That(b.TryStartBlock(), Is.True);
            yield return new WaitForSeconds(0.4f);

            Assert.That(a.TryStartKick(), Is.True);
            Assert.That(a.CurrentAttack, Is.EqualTo(AttackKind.Kick));
            yield return WaitForContact(1f);
            Assert.That(_contacts[0].Type, Is.EqualTo(ContactType.GuardBroken));
            Assert.That(b.IsBlocking, Is.False);
            Assert.That(b.IsStunned, Is.True);
            Assert.That(_hits, Is.Empty, "a guarded kick does no harm");
        }

        [UnityTest]
        public IEnumerator AKick_ToAnOpenFighter_Staggers_WithAnyWeapon()
        {
            MeleeCombatant a = Fighter("A", Vector3.zero, 0f, _fists);
            MeleeCombatant b = Fighter("B", new Vector3(0f, 0f, 0.8f), 180f, _sword);
            float before = a.Stamina.Current;

            Assert.That(a.TryStartKick(), Is.True);
            Assert.That(a.Stamina.Current, Is.LessThan(before), "kicking costs stamina");
            Assert.That(a.TryStartKick(), Is.False, "one kick at a time");
            float end = Time.time + 1f;
            while (_hits.Count == 0)
            {
                Assert.That(Time.time, Is.LessThan(end), "the kick never landed");
                yield return null;
            }

            Assert.That(_hits[0].Kind, Is.EqualTo(AttackKind.Kick));
            Assert.That(_hits[0].Lethal, Is.False);
            Assert.That(b.IsStunned, Is.True);
            yield return WaitIdle(a);
        }

        [UnityTest]
        public IEnumerator AKick_FallsShort_FromSwordDistance()
        {
            MeleeCombatant a = Fighter("A", Vector3.zero, 0f, _sword);
            Fighter("B", new Vector3(0f, 0f, 1.6f), 180f, _sword);
            Assert.That(a.TryStartKick(), Is.True);
            yield return WaitIdle(a);
            Assert.That(_hits, Is.Empty);
            Assert.That(_contacts, Is.Empty);
            Assert.That(a.ApproximateKickReach, Is.LessThan(1.6f));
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
