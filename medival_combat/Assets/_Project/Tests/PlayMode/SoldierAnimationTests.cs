using System.Collections;
using System.Linq;
using MedievalCombat.AI;
using MedievalCombat.Combat;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;

namespace MedievalCombat.Tests
{
    /// <summary>
    /// The soldiers' KayKit animation: which clip shows which attack, clip time following the
    /// fighter's own phases, the upper-body and kick layers, the hit zones following the animated
    /// body, and the blend back from the ragdoll.
    /// </summary>
    public class SoldierAnimationTests
    {
        private const string DuelistPrefabPath = "Assets/_Project/Prefabs/Duelist.prefab";
        private const string SoldierPrefab = "Assets/_Project/Prefabs/Soldiers/Soldier_VikingSoldierA.prefab";

        private GameObject _holder;
        private GameObject _floor;

        [SetUp]
        public void SetUp() => TestClock.Fast();

        [TearDown]
        public void TearDown()
        {
            TestClock.Restore();
            if (_holder != null)
            {
                Object.Destroy(_holder);
            }

            if (_floor != null)
            {
                Object.Destroy(_floor);
            }

            foreach (MeleeCombatant f in Object.FindObjectsByType<MeleeCombatant>())
            {
                Object.Destroy(f.gameObject);
            }
        }

        [Test]
        public void Pick_MapsTheFighterPhasesOntoTheClip()
        {
            var pick = new SoldierAnimation.Pick(SoldierAnimation.Chop1H);
            Assert.That(pick.Time(0f), Is.EqualTo(0f).Within(1e-4f));
            Assert.That(pick.Time(1f), Is.EqualTo(SoldierAnimation.Chop1H.WindupEnd).Within(1e-4f), "windup ends where the clip's does");
            Assert.That(pick.Time(2f), Is.EqualTo(SoldierAnimation.Chop1H.StrikeEnd).Within(1e-4f), "strike ends where the clip's does");
            Assert.That(pick.Time(3f), Is.GreaterThan(0.99f));
            float last = -1f;
            for (float p = 0f; p <= 3f; p += 0.05f)
            {
                Assert.That(pick.Time(p), Is.GreaterThanOrEqualTo(last), "clip time only moves forward");
                last = pick.Time(p);
            }

            // Backwards (a rising cut): starts at the clip's end and strikes back through its blow.
            var rising = new SoldierAnimation.Pick(SoldierAnimation.Chop1H, reversed: true);
            Assert.That(rising.Time(0f), Is.GreaterThan(0.99f));
            Assert.That(rising.Time(1f), Is.EqualTo(SoldierAnimation.Chop1H.StrikeEnd).Within(2e-3f));
            Assert.That(rising.Time(2f), Is.EqualTo(SoldierAnimation.Chop1H.WindupEnd).Within(2e-3f));
            Assert.That(rising.Time(3f), Is.LessThan(0.01f));
        }

        [Test]
        public void For_PicksTheClipForEachAttack()
        {
            var sword = Load<WeaponDefinition>("Assets/_Project/Data/Weapons/W_ArmingSword.asset");
            var axe = Load<WeaponDefinition>("Assets/_Project/Data/Weapons/W_GreatAxe.asset");
            var fists = Load<WeaponDefinition>("Assets/_Project/Data/Weapons/W_Fists.asset");

            SoldierAnimation.Pick down = SoldierAnimation.For(AttackKind.Swing, SwingDirection.Down, sword);
            Assert.That(down.Move.State, Is.EqualTo(SoldierAnimation.Chop1H.State));
            Assert.That(down.Mirrored || down.Reversed, Is.False);

            // KayKit's slices travel to the character's right: leftward swings are mirrored.
            Assert.That(SoldierAnimation.For(AttackKind.Swing, SwingDirection.Right, sword).Mirrored, Is.False);
            Assert.That(SoldierAnimation.For(AttackKind.Swing, SwingDirection.Left, sword).Mirrored, Is.True);
            Assert.That(SoldierAnimation.For(AttackKind.Swing, SwingDirection.DownLeft, sword).Mirrored, Is.True);
            Assert.That(SoldierAnimation.For(AttackKind.Swing, SwingDirection.Up, sword).Reversed, Is.True);
            Assert.That(SoldierAnimation.For(AttackKind.Swing, SwingDirection.UpLeft, sword).Reversed, Is.True);

            Assert.That(SoldierAnimation.For(AttackKind.Swing, SwingDirection.Down, axe).Move.State, Is.EqualTo(SoldierAnimation.AxeChop2H.State));
            // The axe chop's own cut goes down to the left: rightward cuts mirror it.
            Assert.That(SoldierAnimation.For(AttackKind.Swing, SwingDirection.DownLeft, axe).Mirrored, Is.False);
            Assert.That(SoldierAnimation.For(AttackKind.Swing, SwingDirection.DownRight, axe).Mirrored, Is.True);
            var longsword = Load<WeaponDefinition>("Assets/_Project/Data/Weapons/W_Longsword.asset");
            Assert.That(SoldierAnimation.For(AttackKind.Swing, SwingDirection.DownLeft, longsword).Move.State, Is.EqualTo(SoldierAnimation.AxeChop2H.State));
            Assert.That(SoldierAnimation.For(AttackKind.Swing, SwingDirection.UpLeft, longsword).Move.State, Is.Not.EqualTo(SoldierAnimation.AxeChop2H.State), "the chop only cuts down or level");
            Assert.That(SoldierAnimation.For(AttackKind.Thrust, SwingDirection.Down, sword).Move.State, Is.EqualTo(SoldierAnimation.Stab1H.State));
            Assert.That(SoldierAnimation.For(AttackKind.Thrust, SwingDirection.Down, axe).Move.State, Is.EqualTo(SoldierAnimation.Stab2H.State));
            Assert.That(SoldierAnimation.For(AttackKind.Swing, SwingDirection.Left, fists).Move.State, Is.EqualTo(SoldierAnimation.Punch.State));
            Assert.That(SoldierAnimation.For(AttackKind.Thrust, SwingDirection.Down, fists, leftHand: true).Mirrored, Is.False, "punch clip is left natively");
            Assert.That(SoldierAnimation.For(AttackKind.Thrust, SwingDirection.Down, fists, leftHand: false).Mirrored, Is.True, "right punch mirrors it");
            Assert.That(SoldierAnimation.For(AttackKind.Bash, SwingDirection.Down, sword).Move.State, Is.EqualTo(SoldierAnimation.Bash.State));
            Assert.That(SoldierAnimation.For(AttackKind.Kick, SwingDirection.Down, sword).Move.State, Is.EqualTo(SoldierAnimation.Kick.State));
        }

        [UnityTest]
        public IEnumerator StandingSoldier_IsAnimated_AndTheHitZonesFollowIt()
        {
            MeleeCombatant npc = Spawn("W_ArmingSword", false);
            yield return Settle(npc);
            var body = npc.GetComponent<SoldierBody>();
            var mannequin = npc.GetComponent<Mannequin>();
            Assert.That(body.IsAnimated, Is.True);
            Assert.That(body.Animator.runtimeAnimatorController, Is.Not.Null);

            Transform hips = body.Bone(HumanBodyBones.Hips);
            Assert.That(Vector3.Distance(hips.position, mannequin.Pelvis.position), Is.LessThan(0.15f),
                "pelvis hit zone on the hips");
            Transform lower = body.Bone(HumanBodyBones.RightLowerArm);
            Transform hand = body.Bone(HumanBodyBones.RightHand);
            Transform forearm = mannequin.Bones[6].transform;
            Assert.That(Vector3.Angle(-forearm.up, hand.position - lower.position), Is.LessThan(10f), "forearm hit zone along the soldier's forearm");
            Assert.That(Vector3.Distance(body.RightGripPoint, npc.WeaponRig.position), Is.LessThan(0.02f), "the hand stays on the grip");
        }

        /// <summary>A patrol's walk lifts the knees like a man's; only a run lifts them high.</summary>
        [UnityTest]
        public IEnumerator OnlyARun_LiftsTheKnees()
        {
            MeleeCombatant walker = Spawn("W_ArmingSword", false), runner = Spawn("W_ArmingSword", false);
            runner.transform.position += Vector3.right * 3f;
            yield return Settle(walker);
            walker.GetComponent<Mannequin>().TreadmillVelocity = new Vector3(0f, 0f, 1.5f);
            runner.GetComponent<Mannequin>().TreadmillVelocity = new Vector3(0f, 0f, 4.5f);
            yield return new WaitForSeconds(0.6f);

            float walking = 0f, running = 0f;
            for (float end = Time.time + 1.2f; Time.time < end;)
            {
                walking = Mathf.Max(walking, ThighForward(walker));
                running = Mathf.Max(running, ThighForward(runner));
                yield return null;
            }

            Assert.That(walking, Is.InRange(15f, 40f), "walking: the thighs swing, the knees stay low (degrees forward of straight down)");
            Assert.That(running, Is.GreaterThan(55f), "running still lifts them");
        }

        /// <summary>How far forward of straight down the more forward thigh is (degrees).</summary>
        private static float ThighForward(MeleeCombatant npc)
        {
            var body = npc.GetComponent<SoldierBody>();
            float Forward(HumanBodyBones upper, HumanBodyBones lower)
            {
                Vector3 thigh = npc.transform.InverseTransformDirection(body.Bone(lower).position - body.Bone(upper).position);
                return Mathf.Atan2(thigh.z, -thigh.y) * Mathf.Rad2Deg;
            }

            return Mathf.Max(Forward(HumanBodyBones.LeftUpperLeg, HumanBodyBones.LeftLowerLeg), Forward(HumanBodyBones.RightUpperLeg, HumanBodyBones.RightLowerLeg));
        }

        [UnityTest]
        public IEnumerator Swing_PlaysItsClipOnTheUpperBody_InStepWithTheBlade()
        {
            MeleeCombatant npc = Spawn("W_ArmingSword", false);
            yield return Settle(npc);
            var body = npc.GetComponent<SoldierBody>();
            Animator animator = body.Animator;

            Assert.That(npc.TryStartAttack(SwingDirection.Down), Is.True);
            while (npc.CurrentPhase == MeleeCombatant.Phase.Windup && npc.PhaseElapsed < npc.CurrentWindupTime * 0.7f)
            {
                yield return null;
            }

            yield return null;
            Assert.That(animator.GetLayerWeight(SoldierAnimation.UpperLayer), Is.GreaterThan(0.5f), "the upper body plays the attack");
            Assert.That(animator.GetCurrentAnimatorStateInfo(SoldierAnimation.UpperLayer).IsName(SoldierAnimation.Chop1H.State), Is.True);
            float windupTime = animator.GetFloat(SoldierAnimation.AttackTime);
            Assert.That(windupTime, Is.GreaterThan(0f).And.LessThanOrEqualTo(SoldierAnimation.Chop1H.WindupEnd + 1e-3f), "in the clip's windup");

            while (npc.CurrentPhase == MeleeCombatant.Phase.Windup)
            {
                yield return null;
            }

            yield return null;
            if (npc.CurrentPhase == MeleeCombatant.Phase.Release)
            {
                float strikeTime = animator.GetFloat(SoldierAnimation.AttackTime);
                Assert.That(strikeTime, Is.GreaterThanOrEqualTo(SoldierAnimation.Chop1H.WindupEnd - 1e-3f)
                    .And.LessThanOrEqualTo(SoldierAnimation.Chop1H.StrikeEnd + 1e-3f), "in the clip's strike while the blade strikes");
            }

            Assert.That(Vector3.Distance(body.RightGripPoint, npc.WeaponRig.position), Is.LessThan(0.02f), "the hand stays on the grip");

            while (npc.IsAttacking)
            {
                yield return null;
            }

            yield return new WaitForSeconds(0.3f);
            Assert.That(animator.GetLayerWeight(SoldierAnimation.UpperLayer), Is.LessThan(0.01f), "blended out after the attack");
        }

        [UnityTest]
        public IEnumerator Kick_PlaysOnTheKickLayer()
        {
            MeleeCombatant npc = Spawn("W_ArmingSword", false);
            yield return Settle(npc);
            Animator animator = npc.GetComponent<SoldierBody>().Animator;
            Assert.That(npc.TryStartKick(), Is.True);
            yield return new WaitForSeconds(0.15f);
            Assert.That(animator.GetLayerWeight(SoldierAnimation.KickLayer), Is.GreaterThan(0.5f));
            Assert.That(animator.GetCurrentAnimatorStateInfo(SoldierAnimation.KickLayer).IsName(SoldierAnimation.KickState), Is.True);
            Assert.That(animator.GetLayerWeight(SoldierAnimation.UpperLayer), Is.LessThan(0.01f));
        }

        [UnityTest]
        public IEnumerator AfterTheRagdoll_TheSoldierIsAnimatedAgain()
        {
            MeleeCombatant npc = Spawn("W_ArmingSword", true);
            yield return Settle(npc);
            var body = npc.GetComponent<SoldierBody>();
            var mannequin = npc.GetComponent<Mannequin>();
            mannequin.GoLimp(npc.transform.forward, 3f, npc.transform.position + Vector3.up * 1.4f);
            yield return null;
            yield return null;
            Assert.That(body.IsAnimated, Is.False, "limp: the soldier copies the ragdoll");

            yield return new WaitForSeconds(1f);
            mannequin.SnapToStand();
            yield return new WaitForSeconds(0.6f);
            Assert.That(body.IsAnimated, Is.True);
            Transform head = body.Bone(HumanBodyBones.Head);
            Assert.That(head.position.y - npc.transform.position.y, Is.GreaterThan(1.3f), "standing again");
            Assert.That(Vector3.Distance(body.Bone(HumanBodyBones.Hips).position, mannequin.Pelvis.position), Is.LessThan(0.15f),
                "hit zones back on the body");
        }

        /// <summary>Waits until the duellist stands still on the floor and its soldier is animated.</summary>
        private static IEnumerator Settle(MeleeCombatant npc)
        {
            var controller = npc.GetComponent<CharacterController>();
            yield return new WaitForSeconds(0.3f);
            for (float waited = 0f; waited < 3f && controller != null && (!controller.isGrounded || controller.velocity.sqrMagnitude > 0.01f); waited += Time.deltaTime)
            {
                yield return null;
            }

            yield return new WaitForSeconds(0.4f);
        }

        /// <summary>A duellist (brain off) on a floor, facing −Z.</summary>
        private MeleeCombatant Spawn(string weapon, bool shield)
        {
            if (_holder == null)
            {
                _holder = new GameObject("Holder");
                _holder.SetActive(false);
            }

            if (_floor == null)
            {
                // Something to stand on: falling, the body and its hit zones are a frame apart.
                _floor = GameObject.CreatePrimitive(PrimitiveType.Cube);
                _floor.name = "Floor";
                _floor.transform.SetPositionAndRotation(new Vector3(-30f, -0.5f, 30f), Quaternion.identity);
                _floor.transform.localScale = new Vector3(140f, 1f, 140f);
            }

            var go = Object.Instantiate(Load<GameObject>(DuelistPrefabPath), _holder.transform);
            go.GetComponent<SoldierBody>().Configure(new[] { Load<GameObject>(SoldierPrefab) }, 0);
            go.transform.SetParent(null);
            go.transform.SetPositionAndRotation(new Vector3(-60f, 0f, 60f), Quaternion.Euler(0f, 180f, 0f));
            go.GetComponent<DuelistBrain>().enabled = false;
            var fighter = go.GetComponent<MeleeCombatant>();
            if (shield)
            {
                fighter.SetShield(Load<ShieldDefinition>("Assets/_Project/Data/Weapons/S_Shield.asset"));
            }

            fighter.Equip(Load<WeaponDefinition>($"Assets/_Project/Data/Weapons/{weapon}.asset"));
            return fighter;
        }

        private static T Load<T>(string path) where T : Object
        {
            var asset = UnityEditor.AssetDatabase.LoadAssetAtPath<T>(path);
            Assert.That(asset, Is.Not.Null, $"Missing {path}: run Medieval Combat > Build M0 Arena");
            return asset;
        }
    }
}
