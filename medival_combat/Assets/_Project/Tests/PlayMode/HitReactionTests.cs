using System.Collections;
using System.Collections.Generic;
using MedievalCombat.Characters;
using MedievalCombat.Combat;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;

namespace MedievalCombat.Tests
{
    /// <summary>
    /// The four hit reactions (flinch, eight-way stagger, knockdown with get-up, ragdoll death) on
    /// the jointed mannequin built by <see cref="MannequinFactory"/>, and on the player prefab.
    /// Most blows are applied straight to Health with a hand-made HitInfo so the outcome is exact.
    /// </summary>
    public class HitReactionTests
    {
        private const string SwordPath = "Assets/_Project/Data/Weapons/W_ArmingSword.asset";
        private const string PlayerPrefabPath = "Assets/_Project/Prefabs/Player.prefab";

        private readonly List<Object> _spawned = new List<Object>();
        private WeaponDefinition _sword;

        [SetUp]
        public void SetUp()
        {
            TestClock.Fast();
            _sword = Load<WeaponDefinition>(SwordPath);

            var floor = GameObject.CreatePrimitive(PrimitiveType.Cube);
            floor.transform.position = new Vector3(0f, -0.5f, 0f);
            floor.transform.localScale = new Vector3(30f, 1f, 30f);
            _spawned.Add(floor);
        }

        [TearDown]
        public void TearDown()
        {
            foreach (Object o in _spawned)
            {
                Object.Destroy(o);
            }

            _spawned.Clear();
            Time.timeScale = 1f;
            TestClock.Restore();
        }

        // ------------------------------------------------------------------ rules

        [TestCase(10f, false, false, HitReactionTier.Flinch)]
        [TestCase(30f, false, false, HitReactionTier.Stagger)]
        [TestCase(50f, false, false, HitReactionTier.Knockdown)]
        [TestCase(30f, false, true, HitReactionTier.Knockdown)]
        [TestCase(10f, false, true, HitReactionTier.Flinch)]
        [TestCase(5f, true, false, HitReactionTier.Death)]
        public void Classify_PicksTheTier(float damage, bool lethal, bool staggered, HitReactionTier expected)
        {
            Assert.That(HitReactionRules.Classify(damage, lethal, staggered, 20f, 45f), Is.EqualTo(expected));
        }

        [TestCase(0f, 0f, -1f, StaggerDirection.Back)]
        [TestCase(0f, 1f, 0f, StaggerDirection.Right)]
        [TestCase(0f, 1f, 1f, StaggerDirection.ForwardRight)]
        [TestCase(0f, -1f, -1f, StaggerDirection.BackLeft)]
        [TestCase(90f, -1f, 0f, StaggerDirection.Back)] // facing +X, pushed towards -X
        [TestCase(90f, 0f, -1f, StaggerDirection.Right)]
        public void ToStagger_UsesTheVictimsOwnFacing(float yaw, float x, float z, StaggerDirection expected)
        {
            Assert.That(HitReactionRules.ToStagger(new Vector3(x, 0f, z), Quaternion.Euler(0f, yaw, 0f)), Is.EqualTo(expected));
        }

        [Test]
        public void PushDirection_FollowsTheBlade_AndNeverPullsTowardsTheAttacker()
        {
            // Attacker in front (+Z of the victim at the origin), cutting right to left (-X).
            Vector3 push = HitReactionRules.PushDirection(Vector3.left, new Vector3(0f, 0f, 1f), Vector3.zero, Vector3.forward);
            Assert.That(push.x, Is.LessThan(-0.3f), "along the cut");
            Assert.That(push.z, Is.LessThan(-0.3f), "away from the attacker");
            Assert.That(push.y, Is.EqualTo(0f));

            // A cut that travels straight at the attacker still pushes away from them.
            Vector3 back = HitReactionRules.PushDirection(Vector3.forward, new Vector3(0f, 0f, 1f), Vector3.zero, Vector3.forward);
            Assert.That(back.z, Is.LessThanOrEqualTo(0f));
        }

        // ------------------------------------------------------------------ mannequin

        [UnityTest]
        public IEnumerator Flinch_OnlyLeans()
        {
            Rig rig = Mannequin(Vector3.zero, 0f);
            yield return null;

            Hit(rig, 10f, Vector3.left, new Vector3(0f, 0f, 1.2f));
            Assert.That(rig.Reactions.LastReaction.Tier, Is.EqualTo(HitReactionTier.Flinch));
            Assert.That(rig.Combatant.IsStunned, Is.False);

            yield return new WaitForSeconds(0.06f);
            Assert.That(rig.Body.CurrentLeanDegrees, Is.GreaterThan(1f), "leans away");
            yield return new WaitForSeconds(0.4f);
            Assert.That(rig.Root.transform.position.magnitude, Is.LessThan(0.01f), "stays put");
            Assert.That(rig.Body.CurrentLeanDegrees, Is.EqualTo(0f).Within(0.01f), "and straightens up");
        }

        [UnityTest]
        public IEnumerator Stagger_SlidesAlongThePush_LeansAndStuns()
        {
            Rig rig = Mannequin(Vector3.zero, 0f);
            yield return null;

            // Attacker in front, cut travelling to the mannequin's left: pushed back and left.
            Hit(rig, 30f, Vector3.left, new Vector3(0f, 0f, 1.2f));
            HitReaction reaction = rig.Reactions.LastReaction;
            Assert.That(reaction.Tier, Is.EqualTo(HitReactionTier.Stagger));
            Assert.That(reaction.Direction, Is.EqualTo(StaggerDirection.BackLeft));
            Assert.That(rig.Combatant.IsStunned, Is.True, "a stagger interrupts");
            Assert.That(rig.Combatant.CanAttack, Is.False);

            yield return new WaitForSeconds(0.1f);
            Assert.That(rig.Body.CurrentLeanDegrees, Is.GreaterThan(10f));

            yield return new WaitForSeconds(0.7f);
            Vector3 moved = rig.Root.transform.position;
            Assert.That(moved.magnitude, Is.InRange(0.4f, 0.55f), "slid about staggerDistance");
            Assert.That(Vector3.Dot(moved.normalized, reaction.Push), Is.GreaterThan(0.99f));
            Assert.That(rig.Combatant.CanAttack, Is.True, "recovered");
            Assert.That(rig.Body.IsLimp, Is.False);
        }

        [UnityTest]
        public IEnumerator SecondStaggerWhileReeling_KnocksDown()
        {
            Rig rig = Mannequin(Vector3.zero, 0f);
            yield return null;

            Hit(rig, 30f, Vector3.left, new Vector3(0f, 0f, 1.2f));
            yield return new WaitForSeconds(0.3f);
            Hit(rig, 30f, Vector3.right, new Vector3(0f, 0f, 1.2f));

            Assert.That(rig.Reactions.LastReaction.Tier, Is.EqualTo(HitReactionTier.Knockdown));
            Assert.That(rig.Body.IsLimp, Is.True);
        }

        [UnityTest]
        public IEnumerator Knockdown_GoesRagdoll_ThenGetsUpWhereItLanded()
        {
            Rig rig = Mannequin(Vector3.zero, 0f);
            yield return null;
            float standingHead = HeadHeight(rig);

            // From behind (attacker at -Z), cutting to the right: thrown forwards and right.
            Hit(rig, 50f, Vector3.right, new Vector3(0f, 0f, -1.2f));
            HitReaction reaction = rig.Reactions.LastReaction;
            Assert.That(reaction.Tier, Is.EqualTo(HitReactionTier.Knockdown));
            Assert.That(rig.Reactions.IsDown, Is.True);
            Assert.That(rig.Body.IsLimp, Is.True);
            foreach (Rigidbody bone in rig.Body.Bones)
            {
                Assert.That(bone.isKinematic, Is.False, $"{bone.name} is ragdoll");
            }

            Assert.That(rig.Combatant.WeaponPoseSuspended, Is.True);
            Assert.That(rig.Combatant.WeaponRig.parent, Is.EqualTo(rig.Body.HandRight), "the sword goes down with the hand");

            yield return new WaitForSeconds(rig.Reactions.DownSeconds - 0.2f);
            Assert.That(HeadHeight(rig), Is.LessThan(0.8f), "lies on the ground");
            Vector3 pelvisDown = rig.Body.Pelvis.transform.position;
            Assert.That(Vector3.Dot(new Vector3(pelvisDown.x, 0f, pelvisDown.z), reaction.Push), Is.GreaterThan(0.15f),
                "fell the way it was pushed");

            yield return new WaitForSeconds(0.35f);
            Assert.That(rig.Reactions.IsGettingUp, Is.True);
            Assert.That(rig.Body.IsLimp, Is.False);

            yield return new WaitForSeconds(rig.Reactions.GetUpSeconds + 0.2f);
            Assert.That(rig.Reactions.IsDown, Is.False);
            Assert.That(HeadHeight(rig), Is.EqualTo(standingHead).Within(0.03f), "stands straight again");
            Vector3 root = rig.Root.transform.position;
            Assert.That(Vector3.Distance(new Vector3(root.x, 0f, root.z), new Vector3(pelvisDown.x, 0f, pelvisDown.z)),
                Is.LessThan(0.35f), "got up where it landed");
            foreach (Rigidbody bone in rig.Body.Bones)
            {
                Assert.That(bone.isKinematic, Is.True);
            }

            Assert.That(rig.Combatant.WeaponPoseSuspended, Is.False);
            Assert.That(rig.Combatant.WeaponRig.parent, Is.EqualTo(rig.Combatant.ViewAnchor), "sword back in guard");
            yield return new WaitForSeconds(0.1f);
            Assert.That(rig.Combatant.CanAttack, Is.True);
        }

        [UnityTest]
        public IEnumerator Death_FallsTheWayTheBlowPushed_AndReviveStandsUp()
        {
            Rig rig = Mannequin(Vector3.zero, 0f);
            yield return null;
            Vector3 headBefore = rig.Body.Head.transform.position;

            // Head cut travelling +X from an attacker at -X: falls towards +X.
            var hit = new HitInfo(BodyZone.Head, 30f, true, headBefore, Vector3.right, 15f, Attacker(new Vector3(-1.2f, 0f, 0f)), _sword);
            rig.Health.ApplyHit(hit);
            Assert.That(rig.Health.IsDead, Is.True);
            Assert.That(rig.Reactions.LastReaction.Tier, Is.EqualTo(HitReactionTier.Death));
            Assert.That(rig.Body.IsLimp, Is.True);

            yield return new WaitForSeconds(1.5f);
            Vector3 headAfter = rig.Body.Head.transform.position;
            Assert.That(headAfter.y, Is.LessThan(0.6f), "on the ground");
            Assert.That(headAfter.x, Is.GreaterThan(headBefore.x + 0.5f), "toppled along the push");
            Assert.That(rig.Reactions.IsDown, Is.True, "stays down: no get-up when dead");

            rig.Health.Revive();
            yield return null;
            Assert.That(rig.Body.IsLimp, Is.False);
            Assert.That(rig.Reactions.IsDown, Is.False);
            Assert.That(HeadHeight(rig), Is.EqualTo(headBefore.y).Within(0.03f));
        }

        /// <summary>Whichever way a body falls, knees fold back and elbows forwards, never the other way.</summary>
        [UnityTest]
        public IEnumerator Ragdoll_KneesAndElbowsNeverFoldTheWrongWay(
            [Values("Duelist", "Player", "SparringDummy", "TrainingMannequin")] string prefab)
        {
            Vector3[] pushes = { Vector3.back, Vector3.forward, Vector3.left, Vector3.right };
            var bodies = new List<Mannequin>();
            for (int i = 0; i < pushes.Length; i++)
            {
                GameObject go = Object.Instantiate(Load<GameObject>($"Assets/_Project/Prefabs/{prefab}.prefab"),
                    new Vector3(5f * i - 7.5f, 0.02f, 0f), Quaternion.identity);
                _spawned.Add(go);
                bodies.Add(go.GetComponent<Mannequin>());
            }

            yield return new WaitForSeconds(0.2f);
            for (int i = 0; i < pushes.Length; i++)
            {
                bodies[i].GoLimp(pushes[i], 3.6f, bodies[i].Chest.position + Vector3.up * 0.2f);
            }

            // Landing on an arm can press it past its limit for a frame or two; a joint that is
            // really broken stays that way.
            var wrongFor = new float[pushes.Length, 11];
            float end = Time.time + 1.5f;
            while (Time.time < end)
            {
                yield return null;
                for (int i = 0; i < pushes.Length; i++)
                {
                    Rigidbody[] b = bodies[i].Bones; // 4, 6: forearms; 8, 10: shins
                    foreach (int k in new[] { 4, 6, 8, 10 })
                    {
                        float wrong = k < 8 ? BackwardBend(b[k]) : -BackwardBend(b[k]);
                        wrongFor[i, k] = wrong > 35f && wrong < 145f ? wrongFor[i, k] + Time.deltaTime : 0f;
                        Assert.That(wrongFor[i, k], Is.LessThan(0.15f), $"{b[k].name} folded {wrong:F0} degrees the wrong way, pushed {pushes[i]}");
                    }
                }
            }
        }

        /// <summary>How far a limb's lower half points behind its upper half, degrees (negative: in front).</summary>
        private static float BackwardBend(Rigidbody lower)
        {
            Vector3 along = lower.transform.localRotation * Vector3.down;
            return Mathf.Atan2(-along.z, -along.y) * Mathf.Rad2Deg;
        }

        [UnityTest]
        public IEnumerator BlowOnALimpBody_ShovesItWithoutAnotherReaction()
        {
            Rig rig = Mannequin(Vector3.zero, 0f);
            yield return null;
            Hit(rig, 50f, Vector3.right, new Vector3(0f, 0f, -1.2f));
            int reactions = 0;
            rig.Reactions.Reacted += _ => reactions++;

            yield return new WaitForSeconds(0.5f);
            Hit(rig, 30f, Vector3.left, new Vector3(0f, 0f, 1.2f));
            Assert.That(reactions, Is.EqualTo(0));
            Assert.That(rig.Body.IsLimp, Is.True);
        }

        [UnityTest]
        public IEnumerator SwordSwing_PushesTheMannequinAway()
        {
            MeleeCombatant attacker = Fighter("A", Vector3.zero, 0f);
            Rig rig = Mannequin(new Vector3(0f, 0f, 0.95f), 180f);
            rig.Reactions.FlinchBelow = 0f; // whichever limb the blade meets first, it is more than a flinch
            yield return null;
            float pelvisZ = rig.Body.Pelvis.transform.position.z;

            Assert.That(attacker.TryStartAttack(SwingDirection.Left), Is.True);
            float end = Time.time + 1.5f;
            while (!rig.Reactions.HasReacted && Time.time < end)
            {
                yield return null;
            }

            Assert.That(rig.Reactions.HasReacted, Is.True, "the swing landed");
            Assert.That(rig.Reactions.LastReaction.Tier, Is.EqualTo(HitReactionTier.Stagger).Or.EqualTo(HitReactionTier.Knockdown));
            yield return new WaitForSeconds(0.5f);
            Assert.That(rig.Body.Pelvis.transform.position.z, Is.GreaterThan(pelvisZ + 0.1f), "pushed away from the attacker");
        }

        // ------------------------------------------------------------------ player

        [UnityTest]
        public IEnumerator Player_KnockedDown_LosesControl_ViewDrops_ThenGetsUp()
        {
            GameObject player = Object.Instantiate(Load<GameObject>(PlayerPrefabPath), new Vector3(0f, 0.05f, 0f), Quaternion.identity);
            _spawned.Add(player);
            yield return new WaitForSeconds(0.2f);

            var motor = player.GetComponent<FirstPersonMotor>();
            var reader = player.GetComponent<PlayerInputReader>();
            var combatInput = player.GetComponent<PlayerCombatInput>();
            var vitals = player.GetComponent<PlayerVitals>();
            var reactions = player.GetComponent<HitReactions>();
            var health = player.GetComponent<Health>();
            Vector3 eye = motor.CameraAnchor.localPosition;
            Vector3 start = player.transform.position;

            health.ApplyHit(new HitInfo(BodyZone.Torso, 50f, false, start + Vector3.up * 1.2f, Vector3.right, 15f,
                Attacker(start + new Vector3(0f, 0f, 1.2f)), _sword));
            Assert.That(reactions.LastReaction.Tier, Is.EqualTo(HitReactionTier.Knockdown));
            Assert.That(reader.Suppressed, Is.True);
            Assert.That(combatInput.Suppressed, Is.True);

            yield return new WaitForSeconds(0.8f);
            Assert.That(vitals.ViewDown, Is.EqualTo(1f));
            Assert.That(motor.CameraAnchor.localPosition.y, Is.LessThan(0.6f), "view on the ground");
            Assert.That(Quaternion.Angle(motor.CameraAnchor.localRotation, Quaternion.identity), Is.GreaterThan(30f), "tipped over");
            var body = player.GetComponent<Mannequin>();
            Assert.That(body.IsLimp, Is.True, "the player's own body goes ragdoll too");
            AssertLooksOutOf(body, motor);
            Vector3 pelvis = body.Pelvis.transform.position - start;
            Assert.That(new Vector2(pelvis.x, pelvis.z).magnitude, Is.GreaterThan(0.2f), "knocked over along the push");

            yield return new WaitForSeconds(reactions.DownSeconds + reactions.GetUpSeconds - 0.8f + 0.2f);
            Assert.That(reactions.IsDown, Is.False);
            Assert.That(reader.Suppressed, Is.False);
            Assert.That(combatInput.Suppressed, Is.False);
            Assert.That(motor.CameraAnchor.localPosition.y, Is.EqualTo(eye.y).Within(0.01f));
            Assert.That(Quaternion.Angle(motor.CameraAnchor.localRotation, Quaternion.Euler(motor.Pitch, 0f, 0f)), Is.LessThan(0.5f));
        }

        [UnityTest]
        public IEnumerator Player_Death_TheBodyFallsWithTheView_AndRespawnStandsItUp()
        {
            GameObject player = Object.Instantiate(Load<GameObject>(PlayerPrefabPath), new Vector3(0f, 0.05f, 0f), Quaternion.identity);
            _spawned.Add(player);
            yield return new WaitForSeconds(0.2f);
            var motor = player.GetComponent<FirstPersonMotor>();
            var body = player.GetComponent<Mannequin>();
            var vitals = player.GetComponent<PlayerVitals>();
            vitals.RespawnDelay = 2f;
            Vector3 start = player.transform.position;
            Vector3 eye = motor.CameraAnchor.localPosition;

            // Killed by a cut travelling +X from an attacker at -X: falls towards +X.
            player.GetComponent<Health>().ApplyHit(new HitInfo(BodyZone.Head, 30f, true, start + Vector3.up * 1.68f,
                Vector3.right, 15f, Attacker(start + new Vector3(-1.2f, 0f, 0f)), _sword));
            Assert.That(body.IsLimp, Is.True);

            yield return new WaitForSeconds(1.2f);
            Vector3 head = body.HeadCenter;
            Assert.That(head.y, Is.LessThan(0.5f), "the body lies on the ground");
            Assert.That(head.x, Is.GreaterThan(start.x + 0.5f), "fell along the push");
            AssertLooksOutOf(body, motor);

            yield return new WaitForSeconds(1.2f);
            Assert.That(player.GetComponent<Health>().IsDead, Is.False, "respawned");
            Assert.That(body.IsLimp, Is.False);
            Assert.That(body.HeadCenter.y - player.transform.position.y, Is.GreaterThan(1.6f), "standing again");
            Assert.That(Vector3.Distance(motor.CameraAnchor.localPosition, eye), Is.LessThan(0.001f));
        }

        [UnityTest]
        public IEnumerator Player_RevivedWhileDownOrGettingUp_SeesUprightAgain([Values(false, true)] bool gettingUp)
        {
            GameObject player = Object.Instantiate(Load<GameObject>(PlayerPrefabPath), new Vector3(0f, 0.05f, 0f), Quaternion.identity);
            _spawned.Add(player);
            yield return new WaitForSeconds(0.2f);
            var motor = player.GetComponent<FirstPersonMotor>();
            Vector3 eye = motor.CameraAnchor.localPosition;

            player.GetComponent<HitReactions>().React(HitReactionTier.Knockdown, new HitInfo(BodyZone.Torso, 1f, false,
                player.transform.position + Vector3.up * 1.2f, Vector3.right, 15f, Attacker(new Vector3(0f, 0f, 1.2f)), _sword));
            var reactions = player.GetComponent<HitReactions>();
            yield return new WaitForSeconds(gettingUp ? reactions.DownSeconds + reactions.GetUpSeconds * 0.5f : reactions.DownSeconds * 0.5f);
            Assert.That(reactions.IsDown, Is.True);
            Assert.That(reactions.IsGettingUp, Is.EqualTo(gettingUp));
            player.GetComponent<Health>().Revive(); // stands him straight up, without any getting up
            yield return new WaitForSeconds(0.2f);

            Assert.That(player.GetComponent<PlayerVitals>().ViewDown, Is.Zero);
            Assert.That(Vector3.Distance(motor.CameraAnchor.localPosition, eye), Is.LessThan(0.001f));
            Assert.That(Quaternion.Angle(motor.CameraAnchor.localRotation, Quaternion.Euler(motor.Pitch, 0f, 0f)), Is.LessThan(0.5f));
            Assert.That(player.GetComponent<PlayerInputReader>().Suppressed, Is.False);
            Assert.That(player.GetComponent<PlayerCombatInput>().Suppressed, Is.False);
        }

        [UnityTest]
        public IEnumerator Player_Stagger_PushesBack_WithoutLockingControls()
        {
            GameObject player = Object.Instantiate(Load<GameObject>(PlayerPrefabPath), new Vector3(0f, 0.05f, 0f), Quaternion.identity);
            _spawned.Add(player);
            yield return new WaitForSeconds(0.2f);
            Vector3 start = player.transform.position;

            player.GetComponent<Health>().ApplyHit(new HitInfo(BodyZone.Torso, 30f, false, start + Vector3.up * 1.2f,
                Vector3.left, 15f, Attacker(start + new Vector3(0f, 0f, 1.2f)), _sword));
            Assert.That(player.GetComponent<HitReactions>().LastReaction.Tier, Is.EqualTo(HitReactionTier.Stagger));
            Assert.That(player.GetComponent<PlayerInputReader>().Suppressed, Is.False);
            Assert.That(player.GetComponent<MeleeCombatant>().IsStunned, Is.True);

            yield return new WaitForSeconds(0.6f);
            Vector3 moved = player.transform.position - start;
            moved.y = 0f;
            Assert.That(moved.magnitude, Is.InRange(0.35f, 0.6f));
            Assert.That(moved.z, Is.LessThan(-0.2f), "away from the attacker in front");
        }

        // ------------------------------------------------------------------ helpers

        /// <summary>The view lies where the eyes of the lying head are, only not in the ground if it lies on them.</summary>
        private static void AssertLooksOutOf(Mannequin body, FirstPersonMotor motor)
        {
            Vector3 view = motor.CameraAnchor.position, off = view - body.Eyes;
            Assert.That(new Vector2(off.x, off.z).magnitude, Is.LessThan(0.02f), "the view rides the eyes in the head");
            Assert.That(off.y, Is.InRange(-0.02f, 0.15f));
            Assert.That(view.y, Is.GreaterThan(0.1f), "out of the ground");
        }

        private sealed class Rig
        {
            public GameObject Root;
            public Health Health;
            public Mannequin Body;
            public MeleeCombatant Combatant;
            public HitReactions Reactions;
        }

        private Rig Mannequin(Vector3 feet, float yaw)
        {
            var go = new GameObject("Mannequin");
            _spawned.Add(go);
            go.transform.SetPositionAndRotation(feet, Quaternion.Euler(0f, yaw, 0f));
            var health = go.AddComponent<Health>();
            Mannequin body = MannequinFactory.Build(go, null, null, null);

            var eye = new GameObject("ViewAnchor").transform;
            eye.SetParent(go.transform, false);
            eye.localPosition = MannequinFactory.EyePosition;
            var weaponRig = new GameObject("WeaponRig").transform;
            weaponRig.SetParent(eye, false);
            var combatant = go.AddComponent<MeleeCombatant>();
            combatant.Configure(_sword, eye, weaponRig);

            var reactions = go.AddComponent<HitReactions>();
            return new Rig { Root = go, Health = health, Body = body, Combatant = combatant, Reactions = reactions };
        }

        private MeleeCombatant Fighter(string name, Vector3 feet, float yaw)
        {
            var go = new GameObject(name);
            _spawned.Add(go);
            go.transform.SetPositionAndRotation(feet, Quaternion.Euler(0f, yaw, 0f));
            var eye = new GameObject("Eye").transform;
            eye.SetParent(go.transform, false);
            eye.localPosition = new Vector3(0f, 1.5f, 0f);
            go.AddComponent<Health>();
            var combatant = go.AddComponent<MeleeCombatant>();
            combatant.Configure(_sword, eye);
            return combatant;
        }

        private GameObject Attacker(Vector3 position)
        {
            var go = new GameObject("Attacker");
            go.transform.position = position;
            _spawned.Add(go);
            return go;
        }

        private void Hit(Rig rig, float damage, Vector3 bladeTravel, Vector3 attackerPosition)
        {
            Vector3 point = rig.Body.Chest.transform.position + Vector3.up * 0.2f;
            rig.Health.ApplyHit(new HitInfo(BodyZone.Torso, damage, false, point, bladeTravel, 15f,
                Attacker(attackerPosition), _sword));
        }

        private static float HeadHeight(Rig rig) => rig.Body.Head.transform.position.y - rig.Root.transform.position.y;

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
