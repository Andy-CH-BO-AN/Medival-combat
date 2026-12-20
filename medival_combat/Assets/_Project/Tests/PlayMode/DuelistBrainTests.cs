using System.Collections;
using System.Collections.Generic;
using MedievalCombat.AI;
using MedievalCombat.Combat;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;

namespace MedievalCombat.Tests
{
    /// <summary>
    /// M3 duel AI on the real Duelist prefab (mannequin, CharacterController, motor, sword).
    /// The opponent is a minimal fighter built in code that only swings when the test says so;
    /// profiles are pinned so each test exercises one decision.
    /// </summary>
    public class DuelistBrainTests
    {
        private const string SwordPath = "Assets/_Project/Data/Weapons/W_ArmingSword.asset";
        private const string ShieldPath = "Assets/_Project/Data/Weapons/S_Shield.asset";
        private const string DuelistPath = "Assets/_Project/Prefabs/Duelist.prefab";

        private readonly List<Object> _spawned = new List<Object>();
        private readonly List<CombatContact> _contacts = new List<CombatContact>();
        private readonly List<HitInfo> _hits = new List<HitInfo>();
        private WeaponDefinition _sword;
        private int _previousFrameRate;

        [SetUp]
        public void SetUp()
        {
            _previousFrameRate = Application.targetFrameRate;
            Application.targetFrameRate = 60;
            _sword = Load<WeaponDefinition>(SwordPath);

            var floor = GameObject.CreatePrimitive(PrimitiveType.Cube);
            floor.transform.position = new Vector3(0f, -0.5f, 0f);
            floor.transform.localScale = new Vector3(40f, 1f, 40f);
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
            Time.timeScale = 1f;
            Application.targetFrameRate = _previousFrameRate;
        }

        private void OnContact(CombatContact contact) => _contacts.Add(contact);

        private void OnHit(MeleeCombatant attacker, HitInfo hit, HitZone zone) => _hits.Add(hit);

        // ------------------------------------------------------------------ movement

        [UnityTest]
        public IEnumerator ClosesInOnAnOpponentOutOfReach_AndFacesIt()
        {
            MeleeCombatant target = Fighter("Target", new Vector3(0f, 0f, 6f), 180f);
            DuelistBrain brain = Duelist(Vector3.zero, 90f, target, Passive());
            yield return new WaitForSeconds(3f);

            Vector3 to = target.transform.position - brain.transform.position;
            to.y = 0f;
            Assert.That(to.magnitude, Is.LessThan(brain.Profile.preferredDistance + 0.5f), "walked up to it");
            Assert.That(Vector3.Angle(brain.transform.forward, to), Is.LessThan(10f), "faces it");
            Assert.That(brain.GetComponent<Mannequin>().IsLimp, Is.False);
        }

        // ------------------------------------------------------------------ defense

        [UnityTest]
        public IEnumerator ReadsAWindup_AndBlocks()
        {
            DuelistProfile p = Passive();
            p.defendChance = 1f;
            p.parryChance = 0f;
            yield return DefendAgainstOneSwing(p);

            Assert.That(_contacts.Count, Is.GreaterThan(0), "the swing was stopped");
            Assert.That(_contacts[0].Type, Is.EqualTo(ContactType.Blocked));
            Assert.That(_hits, Is.Empty);
        }

        [UnityTest]
        public IEnumerator ReadsAWindup_AndParries_ThenRipostes()
        {
            DuelistProfile p = Passive();
            p.defendChance = 1f;
            p.parryChance = 1f;
            p.punishChance = 1f;
            yield return DefendAgainstOneSwing(p);

            Assert.That(_contacts.Count, Is.GreaterThan(0));
            Assert.That(_contacts[0].Type, Is.EqualTo(ContactType.Parried));
            Assert.That(_attacker.IsStunned, Is.True, "the parried attacker is stunned");

            float end = Time.time + 1.5f;
            while (_hits.Count == 0 && Time.time < end)
            {
                yield return null;
            }

            Assert.That(_brain.AttacksStarted, Is.GreaterThan(0), "struck back");
            Assert.That(_hits.Count, Is.GreaterThan(0), "and the riposte landed on the stunned attacker");
            Assert.That(_hits[0].Attacker, Is.EqualTo(_brain.gameObject));
        }

        [UnityTest]
        public IEnumerator Misreading_LetsTheSwingLand()
        {
            DuelistProfile p = Passive();
            p.defendChance = 0f;
            yield return DefendAgainstOneSwing(p);

            Assert.That(_hits.Count, Is.EqualTo(1), "it did nothing and was hit");
            Assert.That(_hits[0].Attacker, Is.EqualTo(_attacker.gameObject));
        }

        [UnityTest]
        public IEnumerator ReadsAThrust_AndBlocks()
        {
            DuelistProfile p = Passive();
            p.defendChance = 1f;
            p.parryChance = 0f;
            // A thrust's point is already forward when the windup ends, so it meets the guard
            // sooner than a swing does: react at once, or the fresh block is still a parry.
            p.reactionTime = 0f;
            yield return DefendAgainstOneSwing(p, thrust: true);

            Assert.That(_contacts.Count, Is.GreaterThan(0), "the thrust was stopped");
            Assert.That(_contacts[0].Type, Is.EqualTo(ContactType.Blocked));
            Assert.That(_hits, Is.Empty);
        }

        [UnityTest]
        public IEnumerator WithAShield_BlocksInsteadOfParrying()
        {
            DuelistProfile p = Passive();
            p.defendChance = 1f;
            p.parryChance = 1f; // would always parry with a sword
            _attacker = Fighter("Attacker", new Vector3(0f, 0f, 1.3f), 180f);
            _brain = Duelist(Vector3.zero, 0f, _attacker, p);
            var self = _brain.GetComponent<MeleeCombatant>();
            Assert.That(self.SetShield(Load<ShieldDefinition>(ShieldPath)), Is.True);
            yield return new WaitForSeconds(0.6f);

            Assert.That(_attacker.TryStartAttack(SwingDirection.Left), Is.True);
            float end = Time.time + 1.5f;
            while (_contacts.Count == 0 && _hits.Count == 0 && Time.time < end)
            {
                yield return null;
            }

            Assert.That(_contacts.Count, Is.GreaterThan(0), "the swing was stopped");
            Assert.That(_contacts[0].Type, Is.EqualTo(ContactType.Blocked));
            Assert.That(_hits, Is.Empty);
        }

        // ------------------------------------------------------------------ offense

        [UnityTest]
        public IEnumerator BashesAnOpponentWhoKeepsBlocking()
        {
            MeleeCombatant target = Fighter("Target", new Vector3(0f, 0f, 1.2f), 180f);
            DuelistProfile p = DuelistProfile.Normal;
            p.attackInterval = new Vector2(100f, 100f); // no ordinary attacks
            p.feintChance = 0f;
            p.bashChance = 1f;
            DuelistBrain brain = Duelist(Vector3.zero, 0f, target, p);
            var self = brain.GetComponent<MeleeCombatant>();
            Assert.That(self.SetShield(Load<ShieldDefinition>(ShieldPath)), Is.True);
            yield return new WaitForSeconds(0.3f);
            Assert.That(target.TryStartBlock(), Is.True);

            float end = Time.time + 4f;
            while (brain.BashesStarted == 0 && Time.time < end)
            {
                yield return null;
            }

            Assert.That(brain.BashesStarted, Is.GreaterThan(0), "it bashed the guard");
            end = Time.time + 1.5f;
            while (_contacts.Count == 0 && Time.time < end)
            {
                yield return null;
            }

            Assert.That(_contacts.Count, Is.GreaterThan(0));
            Assert.That(_contacts[0].Type, Is.EqualTo(ContactType.GuardBroken));
            Assert.That(target.IsBlocking, Is.False);
        }

        [UnityTest]
        public IEnumerator Thrusts_WhenItsProfileSaysSo()
        {
            MeleeCombatant target = Fighter("Target", new Vector3(0f, 0f, 1.4f), 180f);
            DuelistProfile p = DuelistProfile.Normal;
            p.attackInterval = new Vector2(0.2f, 0.3f);
            p.feintChance = 0f;
            p.thrustChance = 1f;
            DuelistBrain brain = Duelist(Vector3.zero, 0f, target, p);

            float end = Time.time + 4f;
            while (_hits.Count == 0 && Time.time < end)
            {
                yield return null;
            }

            Assert.That(brain.ThrustsStarted, Is.GreaterThan(0));
            Assert.That(_hits.Count, Is.GreaterThan(0), "a thrust landed");
            Assert.That(_hits[0].Kind, Is.EqualTo(AttackKind.Thrust));
        }

        [UnityTest]
        public IEnumerator AttacksAnOpponentInReach()
        {
            MeleeCombatant target = Fighter("Target", new Vector3(0f, 0f, 1.4f), 180f);
            DuelistProfile p = DuelistProfile.Normal;
            p.attackInterval = new Vector2(0.2f, 0.3f);
            p.feintChance = 0f;
            DuelistBrain brain = Duelist(Vector3.zero, 0f, target, p);

            float end = Time.time + 4f;
            while (target.Health.Current >= target.Health.Max && Time.time < end)
            {
                yield return null;
            }

            Assert.That(brain.AttacksStarted, Is.GreaterThan(0));
            Assert.That(target.Health.Current, Is.LessThan(target.Health.Max), "a swing landed");
        }

        [UnityTest]
        public IEnumerator DoesNothingWhileKnockedDown()
        {
            MeleeCombatant target = Fighter("Target", new Vector3(0f, 0f, 1.4f), 180f);
            DuelistProfile p = DuelistProfile.Normal;
            p.attackInterval = new Vector2(0.1f, 0.2f);
            DuelistBrain brain = Duelist(Vector3.zero, 0f, target, p);
            yield return null;

            var hit = new HitInfo(BodyZone.Torso, 1f, false, brain.transform.position + Vector3.up * 1.2f, Vector3.back, 10f,
                target.gameObject, _sword);
            brain.GetComponent<HitReactions>().React(HitReactionTier.Knockdown, hit);
            int started = brain.AttacksStarted;
            yield return new WaitForSeconds(1f);

            Assert.That(brain.GetComponent<HitReactions>().IsDown, Is.True);
            Assert.That(brain.AttacksStarted, Is.EqualTo(started));
        }

        [UnityTest]
        public IEnumerator TwoDuelists_TradeBlowsAndDefenses()
        {
            DuelistBrain a = Duelist(new Vector3(0f, 0f, -1.5f), 0f, null, DuelistProfile.Normal, 11);
            DuelistBrain b = Duelist(new Vector3(0f, 0f, 1.5f), 180f, null, DuelistProfile.Normal, 23);
            a.Opponent = b.GetComponent<MeleeCombatant>();
            b.Opponent = a.GetComponent<MeleeCombatant>();

            float end = Time.time + 25f;
            while (Time.time < end && !a.GetComponent<Health>().IsDead && !b.GetComponent<Health>().IsDead)
            {
                yield return null;
            }

            Assert.That(a.AttacksStarted + b.AttacksStarted, Is.GreaterThan(4), "both pressed");
            Assert.That(_hits.Count, Is.GreaterThan(0), "blows landed");
            Assert.That(_contacts.Count, Is.GreaterThan(0), "and some were blocked, parried or clashed");
        }

        // ------------------------------------------------------------------ helpers

        private MeleeCombatant _attacker;
        private DuelistBrain _brain;

        /// <summary>A fighter 1.3 m in front of the duellist swings once from the side.</summary>
        private IEnumerator DefendAgainstOneSwing(DuelistProfile profile, bool thrust = false)
        {
            _attacker = Fighter("Attacker", new Vector3(0f, 0f, 1.3f), 180f);
            _brain = Duelist(Vector3.zero, 0f, _attacker, profile);
            yield return new WaitForSeconds(0.6f); // settles: faces, aims, holds its distance

            Assert.That(thrust ? _attacker.TryStartThrust() : _attacker.TryStartAttack(SwingDirection.Left), Is.True);
            float end = Time.time + 1.5f;
            while (_contacts.Count == 0 && _hits.Count == 0 && Time.time < end)
            {
                yield return null;
            }
        }

        /// <summary>Never attacks on its own (very long interval), never feints, no backsteps.</summary>
        private static DuelistProfile Passive()
        {
            DuelistProfile p = DuelistProfile.Normal;
            p.reactionTime = 0.1f;
            p.attackInterval = new Vector2(100f, 100f);
            p.feintChance = 0f;
            p.backstepChance = 0f;
            p.punishChance = 0f;
            return p;
        }

        private DuelistBrain Duelist(Vector3 feet, float yaw, MeleeCombatant opponent, DuelistProfile profile, int seed = 7)
        {
            var go = Object.Instantiate(Load<GameObject>(DuelistPath), feet, Quaternion.Euler(0f, yaw, 0f));
            _spawned.Add(go);
            var brain = go.GetComponent<DuelistBrain>();
            brain.Opponent = opponent;
            brain.Profile = profile;
            brain.Seed = seed;
            return brain;
        }

        private MeleeCombatant Fighter(string name, Vector3 feet, float yaw)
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
            combatant.Configure(_sword, eye);
            return combatant;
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
