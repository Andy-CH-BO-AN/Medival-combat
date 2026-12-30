using System.Collections;
using System.Collections.Generic;
using MedievalCombat.Combat;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;

namespace MedievalCombat.Tests
{
    /// <summary>
    /// The real shield asset on minimal fighters (eyes, a torso hit zone, the arming sword).
    /// A attacks from the origin facing +Z; B stands 0.9 m away facing A.
    /// </summary>
    public class ShieldTests
    {
        private const string SwordPath = "Assets/_Project/Data/Weapons/W_ArmingSword.asset";
        private const string ShieldPath = "Assets/_Project/Data/Weapons/S_Shield.asset";
        private const string SpearOneHandPath = "Assets/_Project/Data/Weapons/W_Spear_OneHand.asset";
        private const string SpearTwoHandPath = "Assets/_Project/Data/Weapons/W_Spear_TwoHand.asset";

        private readonly List<Object> _spawned = new List<Object>();
        private readonly List<CombatContact> _contacts = new List<CombatContact>();
        private readonly List<HitInfo> _hits = new List<HitInfo>();
        private WeaponDefinition _sword;
        private ShieldDefinition _shield;

        [SetUp]
        public void SetUp()
        {
            TestClock.Fast();
            _sword = Load<WeaponDefinition>(SwordPath);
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

        [Test]
        public void TheShield_HasAModel_WithAFaceThatBladesStrike()
        {
            Assert.That(_shield.ModelPrefab, Is.Not.Null);
            var face = _shield.ModelPrefab.GetComponentInChildren<ShieldFace>();
            Assert.That(face, Is.Not.Null);
            var box = face.GetComponent<BoxCollider>();
            Assert.That(box.isTrigger, Is.True);
            Assert.That(box.size.y, Is.EqualTo(0.9f).Within(0.1f), "about 0.9 m tall");

            MeleeCombatant b = Fighter("B", Vector3.zero, 0f, withShield: true);
            Assert.That(b.ShieldActive, Is.True);
            Assert.That(b.ShieldRig, Is.Not.Null);
            Assert.That(b.ShieldRig.GetComponentInChildren<ShieldFace>().Owner, Is.EqualTo(b));
            Assert.That(b.TryGetLeftHandTarget(out Vector3 hand), Is.True, "the left hand holds the shield");
            Assert.That(hand, Is.EqualTo(b.ShieldRig.position));
        }

        [UnityTest]
        public IEnumerator RaisedShield_BlocksEvenAtTheLastMoment_ButNeverParries()
        {
            MeleeCombatant a = Fighter("A", Vector3.zero, 0f);
            MeleeCombatant b = Fighter("B", new Vector3(0f, 0f, 0.9f), 180f, withShield: true);

            Assert.That(a.TryStartAttack(SwingDirection.Left), Is.True);
            yield return WaitPhase(a, MeleeCombatant.Phase.Release, 1f);
            Assert.That(b.TryStartBlock(), Is.True, "raised just before impact: a parry with a sword");
            yield return WaitForContact(1f);

            Assert.That(_contacts[0].Type, Is.EqualTo(ContactType.Blocked));
            Assert.That(_contacts[0].Surface, Is.EqualTo(SurfaceKind.Wood));
            Assert.That(a.IsStunned, Is.False);
            Assert.That(b.CanRiposte, Is.False);
            Assert.That(b.Stamina.Current, Is.EqualTo(b.Stamina.Max - _shield.BlockStaminaCost).Within(0.5f));
            Assert.That(_shield.BlockStaminaCost, Is.LessThan(a.BlockStaminaCost), "cheaper than a sword block");
            Assert.That(_hits, Is.Empty);
        }

        [UnityTest]
        public IEnumerator AShieldOfIron_IsStruckAsMetal()
        {
            _shield = Load<ShieldDefinition>("Assets/_Project/Data/Weapons/S_IronShield.asset");
            MeleeCombatant a = Fighter("A", Vector3.zero, 0f);
            MeleeCombatant b = Fighter("B", new Vector3(0f, 0f, 0.9f), 180f, withShield: true);
            Assert.That(b.TryStartBlock(), Is.True);
            Assert.That(a.TryStartAttack(SwingDirection.Left), Is.True);
            yield return WaitForContact(1.5f);
            Assert.That(_contacts[0].Type, Is.EqualTo(ContactType.Blocked));
            Assert.That(_contacts[0].Surface, Is.EqualTo(SurfaceKind.Metal));
        }

        [UnityTest]
        public IEnumerator RaisedShield_CoversAWiderArc_ThanASword()
        {
            // The attacker stands 70° off to the side: outside a sword's block cone.
            Vector3 side = Quaternion.Euler(0f, 70f, 0f) * Vector3.forward * 0.9f;
            MeleeCombatant b = Fighter("B", Vector3.zero, 0f, withShield: true);
            MeleeCombatant a = Fighter("A", side, Quaternion.LookRotation(-side).eulerAngles.y);
            Assert.That(b.IsInBlockCone(a.transform.position + Vector3.up * 1.42f), Is.True);

            b.SetShield(null);
            Assert.That(b.IsInBlockCone(a.transform.position + Vector3.up * 1.42f), Is.False, "a sword alone does not cover it");
            yield return null;
        }

        [UnityTest]
        public IEnumerator LoweredShield_StillStopsABlowThatReachesIt()
        {
            // A stands off to B's left and thrusts straight ahead: past B's body, into the shield
            // B holds lowered at its side.
            MeleeCombatant b = Fighter("B", new Vector3(0f, 0f, 0.9f), 180f, withShield: true);
            MeleeCombatant a = Fighter("A", new Vector3(0.35f, 0f, 0f), 0f, eyeHeight: 1.2f);
            yield return new WaitForFixedUpdate();
            yield return null;

            Assert.That(b.IsBlocking, Is.False);
            Assert.That(a.TryStartThrust(), Is.True);
            yield return WaitForContact(1.5f);

            Assert.That(_contacts[0].Type, Is.EqualTo(ContactType.Blocked));
            Assert.That(_contacts[0].Defender, Is.EqualTo(b));
            Assert.That(_contacts[0].Surface, Is.EqualTo(SurfaceKind.Wood));
            Assert.That(b.Stamina.Current, Is.LessThan(b.Stamina.Max), "the shield took the blow");
            Assert.That(_hits, Is.Empty);
        }

        /// <summary>In a shield wall an arrow through a gap hits; a raised guard would stop everything that comes from before him.</summary>
        [Test]
        public void HeldHighOrOverhead_ItStopsWhatMeetsIt_ButGuardsNothingElse([Values(ShieldHold.High, ShieldHold.Overhead)] ShieldHold hold)
        {
            var bow = Load<WeaponDefinition>("Assets/_Project/Data/Weapons/W_Bow.asset");
            MeleeCombatant b = Fighter("B", Vector3.zero, 0f, withShield: true);
            Vector3 archer = new Vector3(0f, 1.5f, 20f);
            Assert.That(b.TryStartBlock(), Is.True);
            Assert.That(b.ResolveArrow(bow, archer, onShield: false), Is.EqualTo(MeleeCombatant.DefenseResult.Blocked), "his guard does not stop it");

            Assert.That(b.HoldShieldUp(hold), Is.True, "it does not go up");
            Assert.That(b.IsBlocking || b.TryStartBlock(), Is.False, "he blocks with it as well");
            Assert.That(b.ResolveArrow(bow, archer, onShield: false), Is.EqualTo(MeleeCombatant.DefenseResult.None), "it stops an arrow that passes it");
            Assert.That(b.ResolveArrow(bow, archer, onShield: true), Is.EqualTo(MeleeCombatant.DefenseResult.Blocked), "it does not stop one that meets it");

            b.Stun(0.5f);
            Assert.That(b.ShieldHold, Is.EqualTo(ShieldHold.AtHisSide), "beaten back, he still holds it up");
        }

        /// <summary>The blow that breaks it still does not hurt him; then he guards with his sword, until he has it back.</summary>
        [Test]
        public void WornOut_ItBreaks_AndHeGoesOnWithoutIt_UntilHeIsRevived()
        {
            MeleeCombatant a = Fighter("A", Vector3.zero, 0f);
            MeleeCombatant b = Fighter("B", new Vector3(0f, 0f, 0.9f), 180f, withShield: true);
            GameObject model = b.ShieldModel;
            var last = MeleeCombatant.DefenseResult.None;
            int blows = 0;
            while (b.ShieldActive)
            {
                Assert.That(++blows, Is.LessThan(200), "it never breaks");
                b.Stamina.Refill();
                last = b.ResolveShieldContact(a);
                Assert.That(last, Is.EqualTo(b.ShieldActive ? MeleeCombatant.DefenseResult.Blocked : MeleeCombatant.DefenseResult.GuardBroken));
            }

            Assert.That(blows, Is.GreaterThan(1), "the first blow of a sword breaks it");
            Assert.That(b.ShieldBroken, Is.True);
            Assert.That(b.IsStunned, Is.True, "it leaves him open");
            Assert.That(model.activeSelf, Is.False, "he still holds it");
            Assert.That(b.ResolveShieldContact(a), Is.EqualTo(MeleeCombatant.DefenseResult.None));

            b.Health.Revive();
            Assert.That(b.ShieldActive, Is.True);
            Assert.That(b.ShieldLeft, Is.EqualTo(1f));
            Assert.That(model.activeSelf, Is.True);
        }

        [UnityTest]
        public IEnumerator WithoutHisBrokenShield_HeTakesTheSpearInBothHands_UntilItIsMended()
        {
            var oneHand = Load<WeaponDefinition>(SpearOneHandPath);
            MeleeCombatant a = Fighter("A", new Vector3(0f, 0f, 9f), 180f);
            MeleeCombatant b = Fighter("B", Vector3.zero, 0f, withShield: true);
            Assert.That(b.Equip(oneHand), Is.True);
            Assert.That(b.CanSwitchGrip, Is.False);
            for (int blows = 0; b.ShieldActive; blows++)
            {
                Assert.That(blows, Is.LessThan(200), "it never breaks");
                b.ResolveShieldContact(a);
            }

            yield return WaitPhase(b, MeleeCombatant.Phase.Idle, 3f);
            Assert.That(b.TrySwitchGrip(), Is.True, "his left hand is free");
            Assert.That(b.Weapon, Is.EqualTo(oneHand.AlternateGrip));
            yield return WaitPhase(b, MeleeCombatant.Phase.Idle, 3f);

            b.MendShield();
            Assert.That(b.Weapon, Is.EqualTo(oneHand));
            Assert.That(b.ShieldActive, Is.True);
        }

        [UnityTest]
        public IEnumerator Bash_BreaksARaisedGuard_WithoutHurting()
        {
            MeleeCombatant a = Fighter("A", Vector3.zero, 0f, withShield: true);
            MeleeCombatant b = Fighter("B", new Vector3(0f, 0f, 0.9f), 180f);
            Assert.That(b.TryStartBlock(), Is.True);
            yield return new WaitForSeconds(0.3f);

            Assert.That(a.TryStartBash(), Is.True);
            Assert.That(a.CurrentAttack, Is.EqualTo(AttackKind.Bash));
            Assert.That(a.Stamina.Current, Is.EqualTo(a.Stamina.Max - _shield.BashStaminaCost).Within(0.5f));
            yield return WaitForContact(1f);

            Assert.That(_contacts[0].Type, Is.EqualTo(ContactType.GuardBroken));
            Assert.That(_contacts[0].Attacker, Is.EqualTo(a));
            Assert.That(b.IsBlocking, Is.False);
            Assert.That(b.IsStunned, Is.True);
            Assert.That(b.Health.Current, Is.EqualTo(b.Health.Max));
            yield return WaitPhase(a, MeleeCombatant.Phase.Idle, 2f);
        }

        [UnityTest]
        public IEnumerator Bash_OnAnOpenFighter_HurtsALittle_AndStuns()
        {
            MeleeCombatant a = Fighter("A", Vector3.zero, 0f, withShield: true);
            MeleeCombatant b = Fighter("B", new Vector3(0f, 0f, 0.9f), 180f);

            Assert.That(a.TryStartBash(), Is.True);
            float end = Time.time + 1f;
            while (_hits.Count == 0)
            {
                Assert.That(Time.time, Is.LessThan(end), "the bash never struck");
                yield return null;
            }

            Assert.That(_hits[0].Kind, Is.EqualTo(AttackKind.Bash));
            Assert.That(b.Health.Current, Is.EqualTo(b.Health.Max - _shield.BashDamage).Within(0.01f));
            Assert.That(b.IsStunned, Is.True);
        }

        [UnityTest]
        public IEnumerator Bash_OutOfReach_StrikesNothing()
        {
            MeleeCombatant a = Fighter("A", Vector3.zero, 0f, withShield: true);
            MeleeCombatant b = Fighter("B", new Vector3(0f, 0f, 2.2f), 180f);
            Assert.That(a.ApproximateBashReach, Is.LessThan(2.0f));

            Assert.That(a.TryStartBash(), Is.True);
            yield return WaitPhase(a, MeleeCombatant.Phase.Idle, 2f);
            Assert.That(_hits, Is.Empty);
            Assert.That(_contacts, Is.Empty);
            Assert.That(b.IsStunned, Is.False);
        }

        [Test]
        public void WithAShield_TheSpearIsHeldInOneHand()
        {
            var oneHand = Load<WeaponDefinition>(SpearOneHandPath);
            var twoHand = Load<WeaponDefinition>(SpearTwoHandPath);
            MeleeCombatant f = Fighter("F", Vector3.zero, 0f);
            Assert.That(f.CanBash, Is.False, "no shield, no bash");
            Assert.That(f.Equip(twoHand), Is.True);

            Assert.That(f.SetShield(_shield), Is.True);
            Assert.That(f.Weapon, Is.EqualTo(oneHand), "taking up a shield moves the spear to one hand");
            Assert.That(f.ShieldActive, Is.True);
            Assert.That(f.CanSwitchGrip, Is.False, "F cannot take it back to two hands");
            Assert.That(f.TrySwitchGrip(), Is.False);

            Assert.That(f.Equip(twoHand), Is.True);
            Assert.That(f.Weapon, Is.EqualTo(oneHand));
            Assert.That(f.Equip(_sword), Is.True);
            Assert.That(f.TryChangeWeapon(twoHand), Is.True);
            Assert.That(f.Weapon, Is.EqualTo(oneHand), "changing to the spear takes the one-handed grip");

            Assert.That(f.ShieldRig.GetChild(0).gameObject.activeSelf, Is.True);
        }

        // ------------------------------------------------------------------ helpers

        private MeleeCombatant Fighter(string name, Vector3 feet, float yaw, bool withShield = false, float eyeHeight = 1.42f)
        {
            var go = new GameObject(name);
            _spawned.Add(go);
            go.transform.SetPositionAndRotation(feet, Quaternion.Euler(0f, yaw, 0f));

            var eye = new GameObject("Eye").transform;
            eye.SetParent(go.transform, false);
            eye.localPosition = new Vector3(0f, eyeHeight, 0f);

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
            combatant.Configure(_sword, eye);
            if (withShield)
            {
                Assert.That(combatant.SetShield(_shield), Is.True);
            }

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

        private static IEnumerator WaitPhase(MeleeCombatant combatant, MeleeCombatant.Phase phase, float timeout)
        {
            float end = Time.time + timeout;
            while (combatant.CurrentPhase != phase)
            {
                Assert.That(Time.time, Is.LessThan(end), $"{combatant.name} never reached {phase}");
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
