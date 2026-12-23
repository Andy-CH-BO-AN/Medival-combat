using System.Collections;
using System.Collections.Generic;
using System.Linq;
using MedievalCombat.App;
using MedievalCombat.Combat;
using MedievalCombat.Feedback;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;

namespace MedievalCombat.Tests
{
    /// <summary>
    /// Two minimal fighters (eyes, a torso hit zone, the real arming sword) face each other.
    /// A attacks, B defends. Eye height 1.42 puts horizontal swings at torso height.
    /// </summary>
    public class MeleeDefenseTests
    {
        private const string SwordPath = "Assets/_Project/Data/Weapons/W_ArmingSword.asset";
        private const string EffectsPath = "Assets/_Project/Prefabs/Effects/ImpactEffects.asset";
        private const string SparringPath = "Assets/_Project/Prefabs/SparringDummy.prefab";

        private readonly List<Object> _spawned = new List<Object>();
        private readonly List<CombatContact> _contacts = new List<CombatContact>();
        private readonly List<HitInfo> _hits = new List<HitInfo>();
        private WeaponDefinition _sword;
        private GameObject _floor;
        private int _previousFrameRate;
        private bool _bloodWas;

        [SetUp]
        public void SetUp()
        {
            _bloodWas = EffectSettings.Blood;
            EffectSettings.Blood = true;
            _previousFrameRate = Application.targetFrameRate;
            Application.targetFrameRate = 60;
            _sword = Load<WeaponDefinition>(SwordPath);

            _floor = GameObject.CreatePrimitive(PrimitiveType.Cube);
            _floor.transform.position = new Vector3(0f, -0.5f, 0f);
            _floor.transform.localScale = new Vector3(20f, 1f, 20f);
            _floor.AddComponent<Surface>().Kind = SurfaceKind.Dirt;
            _spawned.Add(_floor);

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
            Time.timeScale = 1f;
            Application.targetFrameRate = _previousFrameRate;
            EffectSettings.Blood = _bloodWas;
        }

        private void OnContact(CombatContact contact) => _contacts.Add(contact);

        private void OnHit(MeleeCombatant attacker, HitInfo hit, HitZone zone) => _hits.Add(hit);

        // ------------------------------------------------------------------ block / parry

        [UnityTest]
        public IEnumerator HeldBlock_StopsTheBlow_CostsStamina_AndBouncesTheAttacker()
        {
            MeleeCombatant a = Fighter("A", Vector3.zero, 0f);
            MeleeCombatant b = Fighter("B", new Vector3(0f, 0f, 0.9f), 180f);

            Assert.That(b.TryStartBlock(), Is.True);
            yield return new WaitForSeconds(0.4f); // well past the parry window
            Assert.That(a.TryStartAttack(SwingDirection.Left), Is.True);
            yield return WaitForContact(1.5f);

            Assert.That(_contacts[0].Type, Is.EqualTo(ContactType.Blocked));
            Assert.That(_contacts[0].Defender, Is.EqualTo(b));
            Assert.That(b.Stamina.Current, Is.EqualTo(b.Stamina.Max - b.BlockStaminaCost).Within(0.5f));
            Assert.That(a.CurrentPhase, Is.EqualTo(MeleeCombatant.Phase.Recovery), "the swing stopped on the block");
            Assert.That(b.IsBlocking, Is.True);

            yield return WaitIdle(a);
            Assert.That(_hits, Is.Empty);
            Assert.That(b.Health.Current, Is.EqualTo(b.Health.Max));
        }

        [UnityTest]
        public IEnumerator BlockRaisedJustBeforeImpact_IsAParry_StunsAttacker_AndAllowsAFastRiposte()
        {
            MeleeCombatant a = Fighter("A", Vector3.zero, 0f);
            MeleeCombatant b = Fighter("B", new Vector3(0f, 0f, 0.9f), 180f);

            Assert.That(a.TryStartAttack(SwingDirection.Left), Is.True);
            yield return WaitPhase(a, MeleeCombatant.Phase.Release, 1f);
            Assert.That(b.TryStartBlock(), Is.True);
            yield return WaitForContact(1f);

            Assert.That(_contacts[0].Type, Is.EqualTo(ContactType.Parried));
            Assert.That(a.IsStunned, Is.True);
            Assert.That(b.Stamina.Current, Is.EqualTo(b.Stamina.Max), "a parry is free");
            Assert.That(b.CanRiposte, Is.True);

            Assert.That(b.TryStartAttack(SwingDirection.Right), Is.True, "attack straight out of the block");
            Assert.That(b.CurrentWindupTime, Is.EqualTo(_sword.WindupTime * 0.5f).Within(1e-4f));

            // The stunned attacker cannot act until the stun ends.
            Assert.That(a.TryStartAttack(SwingDirection.Left), Is.False);
            Assert.That(a.TryStartBlock(), Is.False);
            yield return new WaitForSeconds(b.ParryStun + 0.1f);
            Assert.That(a.IsStunned, Is.False);
        }

        [UnityTest]
        public IEnumerator BlockingTheWrongWay_DoesNotProtect()
        {
            MeleeCombatant a = Fighter("A", Vector3.zero, 0f);
            MeleeCombatant b = Fighter("B", new Vector3(0f, 0f, 0.9f), 0f); // back turned to A

            Assert.That(b.TryStartBlock(), Is.True);
            yield return new WaitForSeconds(0.4f);
            a.TryStartAttack(SwingDirection.Left);
            yield return WaitIdle(a);

            Assert.That(_contacts, Is.Empty);
            Assert.That(_hits.Count, Is.EqualTo(1));
            Assert.That(b.Health.Current, Is.LessThan(b.Health.Max));
        }

        [UnityTest]
        public IEnumerator BlockingWithoutStamina_BreaksTheGuard()
        {
            MeleeCombatant a = Fighter("A", Vector3.zero, 0f);
            MeleeCombatant b = Fighter("B", new Vector3(0f, 0f, 0.9f), 180f);
            b.Stamina.SetCurrent(10f);

            Assert.That(b.TryStartBlock(), Is.True);
            yield return new WaitForSeconds(0.4f);
            b.Stamina.SetCurrent(10f); // no regen in between
            a.TryStartAttack(SwingDirection.Left);
            yield return WaitForContact(1.5f);

            Assert.That(_contacts[0].Type, Is.EqualTo(ContactType.GuardBroken));
            Assert.That(b.IsStunned, Is.True);
            Assert.That(b.Stamina.Current, Is.EqualTo(0f));
            Assert.That(b.Health.Current, Is.EqualTo(b.Health.Max), "the blow itself is still stopped");
        }

        [UnityTest]
        public IEnumerator Block_HasACooldownAfterLowering()
        {
            MeleeCombatant b = Fighter("B", Vector3.zero, 0f);

            Assert.That(b.TryStartBlock(), Is.True);
            yield return null;
            b.EndBlock();
            Assert.That(b.TryStartBlock(), Is.False, "no instant re-raise (parry spam)");
            yield return new WaitForSeconds(b.BlockCooldown + 0.05f);
            Assert.That(b.TryStartBlock(), Is.True);
        }

        [UnityTest]
        public IEnumerator BlockingDuringAWindup_IsAFeint_AndCostsStamina()
        {
            MeleeCombatant b = Fighter("B", Vector3.zero, 0f);

            Assert.That(b.TryStartAttack(SwingDirection.Down), Is.True);
            yield return null;
            Assert.That(b.TryStartBlock(), Is.True);
            Assert.That(b.IsBlocking, Is.True);
            Assert.That(b.Stamina.Current, Is.LessThan(b.Stamina.Max));
        }

        // ------------------------------------------------------------------ clash / flinch / environment

        [UnityTest]
        public IEnumerator SwingsThatMeet_Clash_AndBothBounceUnhurt()
        {
            MeleeCombatant a = Fighter("A", Vector3.zero, 0f);
            MeleeCombatant b = Fighter("B", new Vector3(0f, 0f, 1.7f), 180f); // bodies just out of reach

            Assert.That(a.TryStartAttack(SwingDirection.Left), Is.True);
            Assert.That(b.TryStartAttack(SwingDirection.Left), Is.True);
            yield return WaitForContact(1.5f);

            Assert.That(_contacts[0].Type, Is.EqualTo(ContactType.Clash));
            Assert.That(a.CurrentPhase, Is.EqualTo(MeleeCombatant.Phase.Recovery));
            Assert.That(b.CurrentPhase, Is.EqualTo(MeleeCombatant.Phase.Recovery));
            yield return WaitIdle(a);
            Assert.That(_hits, Is.Empty);
        }

        [UnityTest]
        public IEnumerator HitDuringAWindup_InterruptsIt()
        {
            MeleeCombatant a = Fighter("A", Vector3.zero, 0f);
            MeleeCombatant b = Fighter("B", new Vector3(0f, 0f, 0.9f), 180f);

            a.TryStartAttack(SwingDirection.Left);
            yield return WaitPhase(a, MeleeCombatant.Phase.Release, 1f);
            Assert.That(b.TryStartAttack(SwingDirection.Down), Is.True);
            float end = Time.time + 1f;
            while (_hits.Count == 0)
            {
                Assert.That(Time.time, Is.LessThan(end), "a never hit b");
                yield return null;
            }

            Assert.That(b.IsStunned, Is.True, "b's windup was interrupted");
            yield return WaitIdle(b);
            Assert.That(_hits.Count, Is.EqualTo(1), "b's interrupted swing never landed");
        }

        [UnityTest]
        public IEnumerator SwingIntoTheGround_GlancesOff()
        {
            MeleeCombatant a = Fighter("A", Vector3.zero, 0f);
            a.ViewAnchor.localRotation = Quaternion.Euler(50f, 0f, 0f); // looking at the floor

            a.TryStartAttack(SwingDirection.Down);
            yield return WaitForContact(1.5f);

            Assert.That(_contacts[0].Type, Is.EqualTo(ContactType.Environment));
            Assert.That(_contacts[0].Surface, Is.EqualTo(SurfaceKind.Dirt));
            Assert.That(_contacts[0].Point.y, Is.EqualTo(0f).Within(0.08f));
            Assert.That(a.CurrentPhase, Is.EqualTo(MeleeCombatant.Phase.Recovery));
        }

        // ------------------------------------------------------------------ feedback

        [UnityTest]
        public IEnumerator HitStop_FreezesTimeBriefly_ThenRestoresIt()
        {
            var go = new GameObject("HitStop");
            _spawned.Add(go);
            go.AddComponent<HitStop>();

            HitStop.Request(0.1f);
            Assert.That(Time.timeScale, Is.LessThan(0.1f));
            Assert.That(HitStop.IsActive, Is.True);
            yield return new WaitForSecondsRealtime(0.2f);
            Assert.That(Time.timeScale, Is.EqualTo(1f));
            Assert.That(HitStop.IsActive, Is.False);
        }

        [UnityTest]
        public IEnumerator Hits_And_Blocks_PlayImpactEffects()
        {
            var go = new GameObject("Effects");
            _spawned.Add(go);
            var effects = go.AddComponent<ImpactEffects>();
            effects.Library = Load<ImpactEffectLibrary>(EffectsPath);

            MeleeCombatant a = Fighter("A", Vector3.zero, 0f);
            MeleeCombatant b = Fighter("B", new Vector3(0f, 0f, 0.9f), 180f);

            a.TryStartAttack(SwingDirection.Left);
            yield return WaitIdle(a);
            Assert.That(_hits.Count, Is.EqualTo(1));
            Assert.That(effects.PlayedCount, Is.GreaterThanOrEqualTo(1), "blood on flesh");

            int afterHit = effects.PlayedCount;
            yield return new WaitForSeconds(0.5f); // b's flinch ends
            Assert.That(b.TryStartBlock(), Is.True);
            yield return new WaitForSeconds(0.4f);
            a.TryStartAttack(SwingDirection.Left);
            yield return WaitForContact(1.5f);
            Assert.That(effects.PlayedCount, Is.GreaterThan(afterHit), "sparks on the block");
        }

        [UnityTest]
        public IEnumerator BloodSwitchedOff_ClearsTheSpray_AndLaterHitsDrawNone()
        {
            var go = new GameObject("Effects");
            _spawned.Add(go);
            var effects = go.AddComponent<ImpactEffects>();
            effects.Library = Load<ImpactEffectLibrary>(EffectsPath);
            MeleeCombatant a = Fighter("A", Vector3.zero, 0f);
            Fighter("B", new Vector3(0f, 0f, 0.9f), 180f);

            a.TryStartAttack(SwingDirection.Left);
            float end = Time.time + 3f;
            while (_hits.Count == 0)
            {
                Assert.That(Time.time, Is.LessThan(end), "the swing never landed");
                yield return null;
            }

            Assert.That(Bleeding(effects), Is.True, "blood on flesh");
            EffectSettings.Blood = false;
            Assert.That(Bleeding(effects), Is.False, "the spray in the air is gone");

            yield return WaitIdle(a);
            yield return new WaitForSeconds(0.5f); // b's flinch ends
            int before = effects.PlayedCount;
            a.TryStartAttack(SwingDirection.Left);
            yield return WaitIdle(a);
            Assert.That(_hits.Count, Is.EqualTo(2), "it still hurts");
            Assert.That(effects.PlayedCount, Is.EqualTo(before), "but nothing sprays");
        }

        private static bool Bleeding(ImpactEffects effects) =>
            effects.GetComponentsInChildren<ParticleSystem>().Any(p => p.name.StartsWith("FX_Blood") && p.IsAlive(true));

        // ------------------------------------------------------------------ sparring dummy

        [UnityTest]
        public IEnumerator SparringDummy_TurnsToTheTarget_AndSwingsWhenInReach()
        {
            MeleeCombatant target = Fighter("Target", Vector3.zero, 0f);
            var sparring = Object.Instantiate(Load<GameObject>(SparringPath), new Vector3(0.6f, 0f, 1.1f),
                Quaternion.Euler(0f, 90f, 0f)); // starts facing sideways
            _spawned.Add(sparring);
            var partner = sparring.GetComponent<SparringPartner>();
            partner.Target = target.transform;
            partner.AttackInterval = new Vector2(0.1f, 0.2f);

            float end = Time.time + 4f;
            while (target.Health.Current >= target.Health.Max && Time.time < end)
            {
                yield return null;
            }

            Vector3 facing = sparring.transform.forward;
            Vector3 toTarget = Vector3.ProjectOnPlane(target.transform.position - sparring.transform.position, Vector3.up).normalized;
            Assert.That(Vector3.Angle(facing, toTarget), Is.LessThan(25f), "turned to face the target before swinging");
            Assert.That(target.Health.Current, Is.LessThan(target.Health.Max), "it hit the target");
        }

        // ------------------------------------------------------------------ helpers

        private MeleeCombatant Fighter(string name, Vector3 feet, float yaw, float eyeHeight = 1.42f)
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
            return combatant;
        }

        private IEnumerator WaitForContact(float timeout)
        {
            float end = Time.time + timeout;
            while (_contacts.Count == 0)
            {
                Assert.That(Time.time, Is.LessThan(end), "no block, parry, clash or glance happened");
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

        private static IEnumerator WaitIdle(MeleeCombatant combatant) => WaitPhase(combatant, MeleeCombatant.Phase.Idle, 3f);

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
