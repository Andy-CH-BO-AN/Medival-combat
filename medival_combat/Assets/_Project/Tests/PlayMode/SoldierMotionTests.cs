using System.Collections;
using System.Collections.Generic;
using System.Linq;
using MedievalCombat.AI;
using MedievalCombat.Characters;
using MedievalCombat.Combat;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;

namespace MedievalCombat.Tests
{
    /// <summary>
    /// How a soldier moves its weapon and arms: weapons stay out of its own body and within its
    /// arms' reach, no bone turns over from one frame to the next, the hands stay on their grips,
    /// each weapon attacks the way it can (fists punch, a one-handed spear stabs, axes do not
    /// cut upwards), two-handed cuts are swung with the whole body and whole wrists, a windup never starts inside the floor, the shield and the spear rest where
    /// a soldier holds them, a kick lands only where the foot gets, and running feet point ahead.
    /// </summary>
    public class SoldierMotionTests
    {
        private const string DuelistPrefabPath = "Assets/_Project/Prefabs/Duelist.prefab";
        /// <summary>Everyone the menu offers.</summary>
        private static GameObject[] Soldiers => Load<SoldierRoster>("Assets/_Project/Data/SoldierRoster.asset").Prefabs;

        private static readonly HumanBodyBones[] TrackedBones =
        {
            HumanBodyBones.RightUpperArm, HumanBodyBones.RightLowerArm, HumanBodyBones.RightHand,
            HumanBodyBones.LeftUpperArm, HumanBodyBones.LeftLowerArm, HumanBodyBones.LeftHand,
            HumanBodyBones.Spine, HumanBodyBones.Chest,
        };

        private GameObject _holder;
        private readonly List<GameObject> _spawned = new List<GameObject>();
        private readonly List<CombatContact> _contacts = new List<CombatContact>();
        private readonly List<MeleeCombatant> _hitters = new List<MeleeCombatant>();
        private readonly List<string> _hitLog = new List<string>();
        private Mesh _baked;
        private readonly List<Vector3> _drawn = new List<Vector3>();

        [SetUp]
        public void SetUp()
        {
            _contacts.Clear();
            _hitters.Clear();
            _hitLog.Clear();
            _baked = new Mesh();
            TestClock.Fast();
            var floor = GameObject.CreatePrimitive(PrimitiveType.Cube);
            floor.name = "Floor";
            floor.transform.position = new Vector3(-25f, -0.5f, 60f);
            floor.transform.localScale = new Vector3(110f, 1f, 30f);
            _spawned.Add(floor);
            MeleeCombatant.AnyContact += OnContact;
            MeleeCombatant.AnyHitLanded += OnHit;
        }

        [TearDown]
        public void TearDown()
        {
            MeleeCombatant.AnyContact -= OnContact;
            MeleeCombatant.AnyHitLanded -= OnHit;
            TestClock.Restore();
            Object.Destroy(_baked);
            if (_holder != null)
            {
                Object.Destroy(_holder);
            }

            foreach (GameObject go in _spawned)
            {
                if (go != null)
                {
                    Object.Destroy(go);
                }
            }

            foreach (MeleeCombatant f in Object.FindObjectsByType<MeleeCombatant>())
            {
                Object.Destroy(f.gameObject);
            }
        }

        private void OnContact(CombatContact contact) => _contacts.Add(contact);

        private void OnHit(MeleeCombatant attacker, HitInfo hit, HitZone zone)
        {
            _hitters.Add(attacker);
            _hitLog.Add($"{(attacker != null ? attacker.Weapon.name : "?")} hit {(zone.Owner != null ? zone.Owner.name : "?")} {zone.Zone} at {hit.Point}");
        }

        // ------------------------------------------------------------------ body clearance

        [Test]
        public void BodyClearance_PushesABladeThroughTheHeadOutInFront()
        {
            BodyClearance body = BodyClearance.Soldier();
            // A blade lying level across the face, grip at the right shoulder.
            var pose = new Pose(new Vector3(0.25f, -0.1f, 0f), Quaternion.LookRotation(Vector3.left, Vector3.up));
            Pose cleared = body.Clear(pose, -0.1f, 0.9f, 0f, null);

            Assert.That(cleared.position.z, Is.GreaterThan(pose.position.z + 0.1f), "pushed forward");
            Assert.That(cleared.rotation, Is.EqualTo(pose.rotation), "turned no differently");
            Vector3 along = cleared.rotation * Vector3.forward;
            for (float z = -0.1f; z <= 0.9f; z += 0.05f)
            {
                Vector3 p = cleared.position + along * z;
                Assert.That(Vector3.Distance(p, new Vector3(0f, -0.07f, -0.05f)), Is.GreaterThan(0.18f), $"blade at {z:F2} out of the head");
            }
        }

        [Test]
        public void BodyClearance_PushesNoFurtherThanItMust_AndNeverJumps()
        {
            BodyClearance body = BodyClearance.Soldier();
            // A blade carried level across the chest, slid from the right side to the left: the
            // push grows and shrinks smoothly, a little per step.
            float last = float.NaN;
            for (float x = 0.8f; x >= -0.8f; x -= 0.01f)
            {
                var pose = new Pose(new Vector3(x, -0.45f, 0.05f), Quaternion.LookRotation(Vector3.left, Vector3.up));
                float push = body.Clear(pose, -0.1f, 0.8f, 0f, null).position.z - pose.position.z;
                Assert.That(push, Is.GreaterThanOrEqualTo(0f));
                if (!float.IsNaN(last))
                {
                    Assert.That(Mathf.Abs(push - last), Is.LessThan(0.05f), $"push jumped at x {x:F2}");
                }

                last = push;
            }

            var clear = new Pose(new Vector3(0.3f, -0.4f, 0.6f), Quaternion.LookRotation(Vector3.forward, Vector3.up));
            Assert.That(body.Clear(clear, -0.1f, 0.8f, 0f, null).position, Is.EqualTo(clear.position), "a pose already clear stays");
        }

        [Test]
        public void BodyClearance_DrawsBothGripsIntoReach()
        {
            BodyClearance body = BodyClearance.Soldier();
            body.RightReach = 0.6f;
            body.LeftReach = 0.6f;
            // A two-handed haft held far out to the right: the left hand could not get there.
            var pose = new Pose(new Vector3(0.9f, -0.3f, 0.5f), Quaternion.LookRotation(Vector3.right, Vector3.up));
            Pose held = body.Clear(pose, -0.2f, 1.2f, 0f, 0.4f);
            Vector3 along = held.rotation * Vector3.forward;
            Assert.That(Vector3.Distance(held.position, body.RightShoulder), Is.LessThanOrEqualTo(0.61f), "right grip in reach");
            Assert.That(Vector3.Distance(held.position + along * 0.4f, body.LeftShoulder), Is.LessThanOrEqualTo(0.61f), "left grip in reach");
        }

        // ------------------------------------------------------------------ swings

        [UnityTest]
        public IEnumerator Swings_EveryDirection_NoBoneTurnsOver_AndTheHandsStayOnTheGrips()
        {
            string[] weapons = { "W_ArmingSword", "W_HandAxe", "W_GreatAxe", "W_Longsword", "W_Spear_TwoHand" };
            var fighters = weapons.Select((w, i) => Spawn(0, w, false, i)).ToArray();
            yield return null;
            yield return null;

            for (int d = 0; d < 8; d++)
            {
                var direction = (SwingDirection)d;
                foreach (MeleeCombatant f in fighters)
                {
                    Assert.That(f.TryStartAttack(direction), Is.True, $"{f.Weapon.name} {direction}");
                }

                var last = new Dictionary<(int, HumanBodyBones), Quaternion>();
                for (int frame = 0; frame < 240 && fighters.Any(f => f.IsAttacking); frame++)
                {
                    yield return null;
                    for (int i = 0; i < fighters.Length; i++)
                    {
                        MeleeCombatant f = fighters[i];
                        var body = f.GetComponent<SoldierBody>();
                        foreach (HumanBodyBones b in TrackedBones)
                        {
                            Quaternion local = Quaternion.Inverse(f.transform.rotation) * body.Bone(b).rotation;
                            if (last.TryGetValue((i, b), out Quaternion before))
                            {
                                Assert.That(Quaternion.Angle(before, local), Is.LessThan(60f),
                                    $"{f.Weapon.name} {direction}: {b} turned over in one frame (frame {frame}, {f.CurrentPhase}; contacts: "
                                    + string.Join(", ", _contacts.Where(c => c.Attacker == f).Select(c => $"{c.Type} {(c.Defender != null ? c.Defender.name : "-")}"))
                                    + "; hits: " + string.Join(", ", _hitLog) + ")");
                            }

                            last[(i, b)] = local;
                        }

                        AssertOnGrips(f, body, $"{f.Weapon.name} {direction} frame {frame}");
                    }
                }

                // Back to the guard before the next direction.
                for (int frame = 0; frame < 30; frame++)
                {
                    yield return null;
                }
            }
        }

        private static readonly string[] WholeBodyWeapons = { "W_GreatAxe", "W_Longsword" };

        private static readonly SwingDirection[] ChopCuts =
        {
            SwingDirection.Down, SwingDirection.DownLeft, SwingDirection.Left, SwingDirection.DownRight, SwingDirection.Right,
        };

        [UnityTest]
        public IEnumerator TwoHandedCuts_SwingWithTheWholeBody_AndTheWristsStayWhole([ValueSource(nameof(WholeBodyWeapons))] string weapon)
        {
            MeleeCombatant[] fighters = ChopCuts.Select((d, i) => Spawn(i % Soldiers.Length, weapon, false, i)).ToArray();
            yield return new WaitForSeconds(0.6f); // settled into the guard
            var hips = fighters.Select(f => f.GetComponent<SoldierBody>().Bone(HumanBodyBones.Hips).position.y).ToArray();
            var lowest = (float[])hips.Clone();
            var struck = new bool[fighters.Length];
            for (int i = 0; i < fighters.Length; i++)
            {
                Assert.That(fighters[i].TryStartAttack(ChopCuts[i]), Is.True, $"{ChopCuts[i]}");
            }

            Vector3 Tip(MeleeCombatant f) => f.transform.InverseTransformPoint(f.WeaponRig.TransformPoint(0f, 0f, f.Weapon.BladeEnd));
            Vector3[] last = fighters.Select(Tip).ToArray();
            while (fighters.Any(f => f.IsAttacking))
            {
                yield return null;
                for (int i = 0; i < fighters.Length; i++)
                {
                    MeleeCombatant f = fighters[i];
                    var body = f.GetComponent<SoldierBody>();
                    string at = $"{ChopCuts[i]} at {f.AttackProgress:F2}";
                    AssertOnGrips(f, body, at);
                    Assert.That(WristBend(body, true), Is.LessThan(75f), $"{at}: right wrist");
                    Assert.That(WristBend(body, false), Is.LessThan(75f), $"{at}: left wrist");
                    Assert.That(Vector3.Distance(Tip(f), last[i]), Is.LessThan(0.5f), $"{at}: the weapon jumped");
                    last[i] = Tip(f);
                    lowest[i] = Mathf.Min(lowest[i], body.Bone(HumanBodyBones.Hips).position.y);
                    if (!struck[i] && f.CurrentPhase == MeleeCombatant.Phase.Recovery)
                    {
                        struck[i] = true;
                        Vector3 haft = f.transform.InverseTransformDirection(f.WeaponRig.forward);
                        Assert.That(Vector3.Angle(haft, Vector3.down), Is.GreaterThan(35f), $"{at}: ends pointing ahead, not straight down");
                        float side = ChopCuts[i].ToVector().x;
                        if (Mathf.Abs(side) > 0.1f)
                        {
                            Assert.That(Tip(f).x * Mathf.Sign(side), Is.GreaterThan(0.2f), $"{at}: ends on the side it cuts to");
                        }
                    }
                }
            }

            for (int i = 0; i < fighters.Length; i++)
            {
                Assert.That(struck[i], Is.True, $"{ChopCuts[i]}: struck");
                Assert.That(hips[i] - lowest[i], Is.GreaterThan(0.15f), $"{ChopCuts[i]}: the body goes down into the cut");
            }
        }

        [UnityTest]
        public IEnumerator TwoHandedCuts_StrikeWhoStandsInFront_AndRecoilWithoutAJump([ValueSource(nameof(WholeBodyWeapons))] string weapon)
        {
            MeleeCombatant[] fighters = ChopCuts.Select((d, i) => Spawn(i % Soldiers.Length, weapon, false, i)).ToArray();
            foreach (MeleeCombatant f in fighters)
            {
                Target(f.transform.position + f.transform.forward * 1.5f, f.transform.rotation);
            }

            yield return new WaitForSeconds(0.6f);
            for (int i = 0; i < fighters.Length; i++)
            {
                Assert.That(fighters[i].TryStartAttack(ChopCuts[i]), Is.True, $"{ChopCuts[i]}");
            }

            Vector3 Tip(MeleeCombatant f) => f.WeaponRig.TransformPoint(0f, 0f, f.Weapon.BladeEnd);
            Vector3[] last = fighters.Select(Tip).ToArray();
            while (fighters.Any(f => f.IsAttacking))
            {
                yield return null;
                for (int i = 0; i < fighters.Length; i++)
                {
                    Assert.That(Vector3.Distance(Tip(fighters[i]), last[i]), Is.LessThan(0.5f), $"{ChopCuts[i]} at {fighters[i].AttackProgress:F2}: the weapon jumped");
                    last[i] = Tip(fighters[i]);
                }
            }

            for (int i = 0; i < fighters.Length; i++)
            {
                Assert.That(_hitters.Contains(fighters[i]), Is.True, $"{ChopCuts[i]}: hit the one in front");
            }
        }

        private static readonly string[] HeldWeapons = { "W_ArmingSword", "W_GreatAxe" };

        [UnityTest]
        public IEnumerator Swings_EverySoldierAndDirection_BendNoWristTooFar([ValueSource(nameof(HeldWeapons))] string weapon)
        {
            MeleeCombatant[] fighters = Soldiers.Select((_, look) => Spawn(look, weapon, false)).ToArray();
            yield return new WaitForSeconds(0.6f); // settled into the guard
            bool twoHanded = fighters[0].Weapon.IsTwoHanded;
            var tooFar = new List<string>();
            for (int d = 0; d < 8; d++)
            {
                var direction = (SwingDirection)d;
                var worst = new float[fighters.Length];
                var when = new string[fighters.Length];
                foreach (MeleeCombatant f in fighters)
                {
                    Assert.That(f.TryStartAttack(direction), Is.True, $"{direction}");
                }

                while (fighters.Any(f => f.IsAttacking))
                {
                    yield return null;
                    for (int i = 0; i < fighters.Length; i++)
                    {
                        var body = fighters[i].GetComponent<SoldierBody>();
                        float right = WristBend(body, true);
                        float left = twoHanded ? WristBend(body, false) : 0f;
                        if (Mathf.Max(right, left) > worst[i])
                        {
                            worst[i] = Mathf.Max(right, left);
                            when[i] = $"{(right > left ? "right" : "left")} wrist at {fighters[i].AttackProgress:F2}";
                        }
                    }
                }

                for (int i = 0; i < fighters.Length; i++)
                {
                    string what = $"{Soldiers[i].name} {direction}: {when[i]} bent {worst[i]:F0} degrees";
                    TestContext.WriteLine(what);
                    if (worst[i] > MaxWristBend)
                    {
                        tooFar.Add(what);
                    }
                }

                // Back to the guard before the next direction.
                for (int frame = 0; frame < 30; frame++)
                {
                    yield return null;
                }
            }

            Assert.That(tooFar, Is.Empty, string.Join("\n", tooFar));
        }

        /// <summary>As far as a hand folds back or down without looking broken (degrees).</summary>
        private const float MaxWristBend = 85f;

        /// <summary>How far the hand is bent from the line of its forearm (degrees).</summary>
        private static float WristBend(SoldierBody body, bool right)
        {
            Vector3 elbow = body.Bone(right ? HumanBodyBones.RightLowerArm : HumanBodyBones.LeftLowerArm).position;
            Vector3 wrist = body.Bone(right ? HumanBodyBones.RightHand : HumanBodyBones.LeftHand).position;
            Vector3 knuckle = body.Bone(right ? HumanBodyBones.RightMiddleProximal : HumanBodyBones.LeftMiddleProximal).position;
            return Vector3.Angle(wrist - elbow, knuckle - wrist);
        }

        private static void AssertOnGrips(MeleeCombatant f, SoldierBody body, string what)
        {
            WeaponDefinition w = f.Weapon;
            Vector3 rightGrip = f.WeaponRig.position;
            Vector3 leftGrip = default;
            bool left = f.TryGetLeftHandTarget(out leftGrip);
            if (w.IsTwoHanded && w.RightHandOnSupportGrip)
            {
                (rightGrip, leftGrip) = (leftGrip, rightGrip);
            }

            if (body.HandSwap > 0f && body.HandSwap < 1f)
            {
                return; // changing hands on the haft: one of them is off it
            }

            if (body.HandSwap >= 1f)
            {
                (rightGrip, leftGrip) = (leftGrip, rightGrip);
            }

            Assert.That(Vector3.Distance(body.RightGripPoint, rightGrip), Is.LessThan(0.1f), $"{what}: right hand on its grip");
            if (left && w.IsTwoHanded)
            {
                // Cutting with a spear the front hand slides down the haft, but never off it.
                Vector3 haft = f.WeaponRig.forward;
                float slid = f.BodyClearance.PassesBeside ? f.BodyClearance.FrontHandSlide : 0f;
                leftGrip -= haft * Mathf.Clamp(Vector3.Dot(leftGrip - body.LeftGripPoint, haft), 0f, slid);
                Assert.That(Vector3.Distance(body.LeftGripPoint, leftGrip), Is.LessThan(0.1f), $"{what}: left hand on its grip");
            }
        }

        [UnityTest]
        public IEnumerator Fists_OnlyPunch_AndShowNoWeaponModel()
        {
            MeleeCombatant f = Spawn(0, "W_Fists", false);
            yield return null;
            yield return null;
            Assert.That(f.TryStartAttack(SwingDirection.UpLeft), Is.True);
            Assert.That(f.CurrentAttack, Is.EqualTo(AttackKind.Thrust), "a punch whatever the direction");
            if (f.WeaponModel != null)
            {
                Assert.That(f.WeaponModel.GetComponentsInChildren<Renderer>().All(r => !r.enabled), Is.True, "the fist's stand-in block is hidden");
            }
        }

        [UnityTest]
        public IEnumerator OneHandedSpear_OnlyThrusts_TwoHandedSpearSwings()
        {
            MeleeCombatant oneHand = Spawn(0, "W_Spear_OneHand", false);
            MeleeCombatant twoHand = Spawn(1, "W_Spear_TwoHand", false);
            yield return null;
            yield return null;
            Assert.That(oneHand.TryStartAttack(SwingDirection.Left), Is.True);
            Assert.That(oneHand.CurrentAttack, Is.EqualTo(AttackKind.Thrust), "held at mid-shaft, it only stabs");
            Assert.That(twoHand.TryStartAttack(SwingDirection.Left), Is.True);
            Assert.That(twoHand.CurrentAttack, Is.EqualTo(AttackKind.Swing));
        }

        [UnityTest]
        public IEnumerator Axes_CutNoRisingSwings_SwordsDo()
        {
            MeleeCombatant axe = Spawn(0, "W_HandAxe", false);
            MeleeCombatant greatAxe = Spawn(1, "W_GreatAxe", false);
            MeleeCombatant sword = Spawn(2, "W_ArmingSword", false);
            yield return null;
            foreach (MeleeCombatant f in new[] { axe, greatAxe })
            {
                Assert.That(f.SwingFor(SwingDirection.UpLeft), Is.EqualTo(SwingDirection.Left));
                Assert.That(f.SwingFor(SwingDirection.UpRight), Is.EqualTo(SwingDirection.Right));
                Assert.That(f.SwingFor(SwingDirection.Up), Is.EqualTo(SwingDirection.Down));
                Assert.That(f.SwingFor(SwingDirection.DownLeft), Is.EqualTo(SwingDirection.DownLeft));
            }

            Assert.That(sword.SwingFor(SwingDirection.UpLeft), Is.EqualTo(SwingDirection.UpLeft));
        }

        [UnityTest]
        public IEnumerator RisingSwings_WindUpAboveTheGround()
        {
            string[] weapons = { "W_Spear_TwoHand", "W_Longsword", "W_ArmingSword" };
            var fighters = weapons.Select((w, i) => Spawn(0, w, false, i)).ToArray();
            yield return null;
            yield return null;
            foreach (SwingDirection d in new[] { SwingDirection.Up, SwingDirection.UpLeft, SwingDirection.UpRight })
            {
                foreach (MeleeCombatant f in fighters)
                {
                    Assert.That(f.TryStartAttack(d), Is.True);
                }

                while (fighters.Any(f => f.CurrentPhase == MeleeCombatant.Phase.Windup))
                {
                    foreach (MeleeCombatant f in fighters.Where(f => f.CurrentPhase == MeleeCombatant.Phase.Windup))
                    {
                        Vector2 extent = f.WeaponExtent;
                        float butt = f.WeaponRig.TransformPoint(0f, 0f, extent.x).y;
                        float tip = f.WeaponRig.TransformPoint(0f, 0f, extent.y).y;
                        Assert.That(Mathf.Min(butt, tip), Is.GreaterThan(f.transform.position.y + 0.03f), $"{f.Weapon.name} {d}: wound up into the floor");
                    }

                    yield return null;
                }

                while (fighters.Any(f => f.IsAttacking))
                {
                    yield return null;
                }
            }
        }

        // ------------------------------------------------------------------ guards

        [UnityTest]
        public IEnumerator Shield_RestsInFrontOfTheBody_FacingForward()
        {
            MeleeCombatant f = Spawn(0, "W_ArmingSword", true);
            yield return new WaitForSeconds(1f); // settled into the guard

            Vector3 at = f.transform.InverseTransformPoint(f.ShieldRig.position);
            Vector3 facing = f.transform.InverseTransformDirection(f.ShieldRig.forward);
            Assert.That(Mathf.Abs(at.x), Is.LessThan(0.15f), "across the middle of the body, not out at the side");
            Assert.That(at.z, Is.GreaterThan(0.2f), "in front of the chest");
            Assert.That(at.y, Is.InRange(0.9f, 1.3f), "from the belly up");
            Assert.That(facing.z, Is.GreaterThan(0.85f), "its face forward, not along the body");
        }

        [UnityTest]
        public IEnumerator RunningAndLookingDown_NoOneGoesThroughHisShield()
        {
            // Running he leans forward and his thighs come up; looking down must not swing it into him.
            IReadOnlyList<ShieldDefinition> shields = Load<WeaponCatalog>("Assets/_Project/Data/Weapons/WeaponCatalog.asset").Shields;
            var runners = new List<MeleeCombatant>();
            for (int look = 0; look < Soldiers.Length; look++)
            {
                MeleeCombatant f = Spawn(look, "W_ArmingSword", false);
                f.SetShield(shields[look % shields.Count]);
                runners.Add(f);
            }

            var bodies = runners.Select(WithoutArms).ToArray();
            float start = Time.time;
            bool lookedDown = false;
            for (int frame = 0; Time.time - start < 1.4f; frame++)
            {
                if (!lookedDown && Time.time - start > 0.9f)
                {
                    lookedDown = true;
                    runners.ForEach(f => f.GetComponent<FirstPersonMotor>().AddLook(new Vector2(0f, -20f)));
                }

                runners.ForEach(f => f.GetComponent<FirstPersonMotor>().SetMoveInput(Vector2.up, true));
                yield return null; // what is seen now is the frame before, posed to the end
                if (frame % 4 != 0 || Time.time - start < 0.4f) // under way
                {
                    continue;
                }

                for (int i = 0; i < runners.Count; i++)
                {
                    float through = BodyThroughShield(runners[i], bodies[i], out float up);
                    // A fold of cloth in the board's edge may go unseen; a chest or a thigh in front of it does not.
                    Assert.That(through, Is.LessThan(0.02f),
                        $"{Soldiers[i].name} with {runners[i].Shield.name}: his body {up:F1} m up is {through * 100f:F0} cm in front of it, {(lookedDown ? "looking down" : "looking ahead")}");
                }
            }

            Assert.That(runners.Max(f => f.transform.position.z), Is.LessThan(56f), "they ran");
        }

        /// <summary>In a crowd those out of sight do not keep their shields clear of their legs: they must be in the first picture they are in.</summary>
        [UnityTest]
        public IEnumerator WhoeverRunsOutOfSight_HasHisShieldClearOfHim_AsSoonAsTheCameraTurnsToHim()
        {
            IReadOnlyList<ShieldDefinition> shields = Load<WeaponCatalog>("Assets/_Project/Data/Weapons/WeaponCatalog.asset").Shields;
            var runners = new List<MeleeCombatant>();
            for (int i = 0; i < shields.Count; i++)
            {
                MeleeCombatant f = Spawn(0, "W_ArmingSword", false, i);
                f.SetShield(shields[i]);
                f.Beat.Every = 3;
                runners.Add(f);
            }

            var bodies = runners.Select(WithoutArms).ToArray();
            var eye = new GameObject("Eye") { tag = "MainCamera" }.AddComponent<Camera>();
            _spawned.Add(eye.gameObject);
            eye.transform.SetPositionAndRotation(runners[shields.Count / 2].transform.position + new Vector3(0f, 1.6f, 30f), Quaternion.identity); // they run away from it
            float start = Time.time;
            float Through(int i) => BodyThroughShield(runners[i], bodies[i], out _);
            while (Time.time < start + 0.4f || Enumerable.Range(0, runners.Count).Max(Through) < 0.05f)
            {
                Assert.That(Time.time, Is.LessThan(start + 1.4f), "their shields still give way to their legs though nobody sees it");
                runners.ForEach(f => f.GetComponent<FirstPersonMotor>().SetMoveInput(Vector2.up, true));
                yield return null;
            }

            eye.transform.rotation = Quaternion.Euler(0f, 180f, 0f);
            yield return null;
            for (int i = 0; i < runners.Count; i++)
            {
                Assert.That(Through(i), Is.LessThan(0.02f), $"{shields[i].name}: his body is in front of it");
                float off = Vector3.Distance(runners[i].GetComponent<SoldierBody>().LeftGripPoint, runners[i].ShieldRig.position);
                Assert.That(off, Is.LessThan(0.03f), $"{shields[i].name}: his hand is not on it");
            }
        }

        /// <summary>
        /// Out of sight the crew of a ladder lets its hands be, and the ladder goes on while they keep their pose: in the first
        /// picture they are in, their hands are on it. One of them has let go of it in that very frame.
        /// </summary>
        [UnityTest]
        public IEnumerator WhoeverCarriesALadderOutOfSight_HasHisHandsOnIt_AsSoonAsTheCameraTurnsToHim()
        {
            var crew = new List<MeleeCombatant>();
            for (int i = 0; i <= Soldiers.Length; i++)
            {
                MeleeCombatant f = Spawn(i % Soldiers.Length, "W_ArmingSword", false, i);
                var rail = new GameObject("Rail").transform;
                _spawned.Add(rail.gameObject);
                rail.SetPositionAndRotation(f.transform.TransformPoint(0.12f, 1f, 0f), f.transform.rotation);
                f.TakeHold(new Handhold { On = rail, Bar = Vector3.forward, Left = new Vector3(0f, 0f, 0.3f), Right = new Vector3(0f, 0f, 0.45f), Radius = 0.045f });
                crew.Add(f);
            }

            var eye = new GameObject("Eye") { tag = "MainCamera" }.AddComponent<Camera>();
            _spawned.Add(eye.gameObject);
            eye.transform.SetPositionAndRotation(crew[crew.Count / 2].transform.position + new Vector3(0f, 1.6f, 40f), Quaternion.identity);
            float OffTheRail(MeleeCombatant f, bool right)
            {
                SoldierBody body = f.GetComponent<SoldierBody>();
                Vector3 hand = right ? body.RightGripPoint : body.LeftGripPoint;
                return Vector3.Cross(hand - f.AtWork.At(right), f.AtWork.Along).magnitude;
            }

            float end = Time.time + 2f;
            while (crew.Any(f => OffTheRail(f, true) > 0.03f || OffTheRail(f, false) > 0.03f))
            {
                Assert.That(Time.time, Is.LessThan(end), "they never took hold of it");
                yield return null;
            }

            foreach (MeleeCombatant f in crew)
            {
                f.Beat.Every = 3;
                f.GetComponent<SoldierBody>().PoseEvery = 0.1f;
                Assert.That(f.GetComponent<Mannequin>().PutLimbsAway(), Is.True, "nothing comes near his limbs");
            }

            end = Time.time + 2f;
            while (crew.Any(f => OffTheRail(f, true) < 0.1f))
            {
                Assert.That(Time.time, Is.LessThan(end), "their hands still reach for it though nobody sees it");
                yield return null;
            }

            crew.ForEach(f => f.GetComponent<SoldierBody>().PoseEvery = 10f);
            yield return null;
            Assert.That(crew.All(f => f.GetComponent<SoldierBody>().KeepsPose), Is.True, "they are not posed in the frame in which the camera turns");
            crew.ForEach(f => f.AtWork.On.position += f.transform.forward * 0.4f);
            crew[^1].LetGoOfWork();
            eye.transform.rotation = Quaternion.Euler(0f, 180f, 0f);
            yield return null;
            foreach (MeleeCombatant f in crew.Where(f => f.AtWork != null))
            {
                Assert.That(OffTheRail(f, true), Is.LessThan(0.03f), $"{Soldiers[crew.IndexOf(f)].name}: his right hand is not on the rail");
                Assert.That(OffTheRail(f, false), Is.LessThan(0.03f), $"{Soldiers[crew.IndexOf(f)].name}: his left hand is not on the rail");
            }
        }

        [UnityTest]
        public IEnumerator TwoHandedBlock_KeepsEachHandOnItsOwnSide_EdgeToTheEnemy()
        {
            string[] weapons = { "W_GreatAxe", "W_Longsword", "W_Spear_TwoHand" };
            var fighters = weapons.Select((w, i) => Spawn(i, w, false, i)).ToArray();
            yield return null;
            yield return null;
            foreach (MeleeCombatant f in fighters)
            {
                Assert.That(f.TryStartBlock(), Is.True, f.Weapon.name);
            }

            yield return new WaitForSeconds(0.6f); // settled into the block
            foreach (MeleeCombatant f in fighters)
            {
                var body = f.GetComponent<SoldierBody>();
                Assert.That(f.IsBlocking, Is.True, f.Weapon.name);
                float right = f.transform.InverseTransformPoint(body.RightGripPoint).x;
                float left = f.transform.InverseTransformPoint(body.LeftGripPoint).x;
                Assert.That(right - left, Is.GreaterThan(0.1f), $"{f.Weapon.name}: arms crossed");
                AssertOnGrips(f, body, $"{f.Weapon.name} block");
                Assert.That(f.transform.InverseTransformDirection(f.WeaponRig.up).z, Is.GreaterThan(0.7f), $"{f.Weapon.name}: edge to the enemy");
            }
        }

        [UnityTest]
        public IEnumerator Spear_RestsInTheHandAtTheWaist_PointForward()
        {
            MeleeCombatant f = Spawn(0, "W_Spear_OneHand", false);
            yield return new WaitForSeconds(1f); // settled into the guard

            var body = f.GetComponent<SoldierBody>();
            float hips = body.Bone(HumanBodyBones.Hips).position.y;
            Assert.That(body.RightGripPoint.y, Is.InRange(hips - 0.15f, hips + 0.25f), "the hand hangs at the waist");
            Vector3 point = f.transform.InverseTransformDirection(f.WeaponRig.forward);
            Assert.That(point.z, Is.GreaterThan(0.9f), "point forward");
        }

        // ------------------------------------------------------------------ kick

        [UnityTest]
        public IEnumerator TwoHandedSpear_InTheGuardAndInAThrust_PassesBesideEverySoldiersBelly()
        {
            MeleeCombatant[] fighters = Soldiers.Select((_, look) => Spawn(look, "W_Spear_TwoHand", false)).ToArray();
            yield return new WaitForSeconds(0.6f); // settled into the guard
            var nearest = fighters.Select(f => HaftToSpine(f)).ToArray();
            foreach (MeleeCombatant f in fighters)
            {
                Assert.That(f.TryStartThrust(), Is.True, "a spear thrusts");
            }

            while (fighters.Any(f => f.IsAttacking))
            {
                yield return null;
                for (int i = 0; i < fighters.Length; i++)
                {
                    nearest[i] = Mathf.Min(nearest[i], HaftToSpine(fighters[i]));
                }
            }

            string[] inside = nearest.Select((d, i) => (d, name: Soldiers[i].name)).Where(n => n.d < BellyDepth)
                .Select(n => $"{n.name}: the haft comes within {n.d * 100f:F0} cm of the spine").ToArray();
            Assert.That(inside, Is.Empty, string.Join("\n", inside));
        }

        /// <summary>A haft nearer to the spine than this is inside the belly of even the slimmest soldier (m).</summary>
        private const float BellyDepth = 0.13f;

        /// <summary>How near the haft, from its butt to its middle, comes to the line from the hips to the chest (m).</summary>
        private static float HaftToSpine(MeleeCombatant f)
        {
            var body = f.GetComponent<SoldierBody>();
            Vector3 hips = body.Bone(HumanBodyBones.Hips).position;
            Vector3 chest = body.Bone(HumanBodyBones.Chest).position;
            float nearest = float.PositiveInfinity;
            for (int i = 0; i <= 20; i++)
            {
                Vector3 p = f.WeaponRig.TransformPoint(0f, 0f, Mathf.Lerp(f.WeaponExtent.x, f.Weapon.SupportGrip, i / 20f));
                float up = Mathf.Clamp01(Vector3.Dot(p - hips, chest - hips) / (chest - hips).sqrMagnitude);
                nearest = Mathf.Min(nearest, Vector3.Distance(p, Vector3.Lerp(hips, chest, up)));
            }

            return nearest;
        }

        [UnityTest]
        public IEnumerator Kick_LandsOnlyWhereTheFootGets()
        {
            MeleeCombatant near = Spawn(0, "W_ArmingSword", false, 0);
            MeleeCombatant far = Spawn(1, "W_ArmingSword", false, 1);
            Target(near.transform.position + near.transform.forward * 0.75f, near.transform.rotation);
            Target(far.transform.position + far.transform.forward * 1.6f, far.transform.rotation);
            yield return null;
            yield return null;
            Assert.That(near.KickFoot, Is.Not.Null, "the soldier kicks with its own foot");
            Assert.That(Vector3.Distance(near.transform.position, new Vector3(-60f, 0f, 60f)), Is.LessThan(0.1f), "stands where it was put");
            Assert.That(near.ApproximateKickReach, Is.LessThan(1.3f), "brains judge the kick by the foot's real reach");

            Assert.That(near.TryStartKick(), Is.True);
            Assert.That(far.TryStartKick(), Is.True);
            while (near.IsAttacking || far.IsAttacking)
            {
                yield return null;
            }

            Assert.That(_hitters.Contains(near) || _contacts.Any(c => c.Attacker == near), Is.True, "the foot reached the near one");
            Assert.That(_hitters.Contains(far) || _contacts.Any(c => c.Attacker == far), Is.False, "the far one was out of the foot's reach");
        }

        /// <summary>A fighter standing still: legs and torso a kick can land on.</summary>
        private void Target(Vector3 feet, Quaternion facingAway)
        {
            var go = new GameObject("Target");
            _spawned.Add(go);
            go.transform.SetPositionAndRotation(feet, facingAway * Quaternion.Euler(0f, 180f, 0f));
            go.AddComponent<Health>();
            go.AddComponent<Stamina>();
            var eye = new GameObject("Eye").transform;
            eye.SetParent(go.transform, false);
            eye.localPosition = new Vector3(0f, 1.6f, 0f);
            // As the training mannequin is built: two legs and a torso.
            foreach ((string name, Vector3 at, float radius, float height, BodyZone zone) in new[]
            {
                ("Leg_L", new Vector3(-0.1f, 0.45f, 0f), 0.08f, 0.9f, BodyZone.Leg),
                ("Leg_R", new Vector3(0.1f, 0.45f, 0f), 0.08f, 0.9f, BodyZone.Leg),
                ("Torso", new Vector3(0f, 1.3f, 0f), 0.21f, 0.8f, BodyZone.Torso),
            })
            {
                var part = new GameObject(name);
                part.transform.SetParent(go.transform, false);
                part.transform.localPosition = at;
                var capsule = part.AddComponent<CapsuleCollider>();
                capsule.radius = radius;
                capsule.height = height;
                capsule.isTrigger = true;
                part.AddComponent<HitZone>().Configure(zone, SurfaceKind.Flesh);
            }

            go.AddComponent<MeleeCombatant>().Configure(Load<WeaponDefinition>("Assets/_Project/Data/Weapons/W_ArmingSword.asset"), eye);
        }

        // ------------------------------------------------------------------ running

        [UnityTest]
        public IEnumerator Running_EverySoldiersFeetPointWhereHeRuns()
        {
            string[] weapons = { "W_ArmingSword", "W_GreatAxe", "W_Bow", "W_Spear_TwoHand" };
            HumanBodyBones[] feet = { HumanBodyBones.LeftFoot, HumanBodyBones.RightFoot };
            var men = Soldiers.Select((_, i) => Spawn(i, weapons[i % weapons.Length], i % weapons.Length == 0)).ToArray();
            var bodies = men.Select(m => m.GetComponent<SoldierBody>()).ToArray();
            var soles = bodies.Select(b => feet.Select(f => HeelToToes(b, f)).ToArray()).ToArray(); // not animated yet
            var steps = bodies.Select(_ => new[] { new List<(float height, float outwards)>(), new List<(float height, float outwards)>() }).ToArray();
            for (float t = 0f; t < 1.5f; t += Time.deltaTime)
            {
                foreach (MeleeCombatant man in men)
                {
                    man.GetComponent<FirstPersonMotor>().SetMoveInput(Vector2.up, false);
                }

                yield return null;
                for (int i = 0; i < men.Length && t > 0.6f; i++) // at full speed, for more than a stride
                {
                    for (int side = 0; side < 2; side++)
                    {
                        Transform foot = bodies[i].Bone(feet[side]);
                        Vector3 way = men[i].transform.InverseTransformDirection(foot.TransformDirection(soles[i][side]));
                        steps[i][side].Add((foot.position.y, Mathf.Atan2(side == 0 ? -way.x : way.x, way.z) * Mathf.Rad2Deg));
                    }
                }
            }

            var turnedOut = new List<string>();
            for (int i = 0; i < men.Length; i++)
            {
                Assert.That(men[i].GetComponent<FirstPersonMotor>().Velocity.magnitude, Is.GreaterThan(3f), $"{Soldiers[i].name} runs");
                for (int side = 0; side < 2; side++)
                {
                    float ground = steps[i][side].Min(s => s.height);
                    float outwards = steps[i][side].Where(s => s.height < ground + 0.03f).Average(s => s.outwards);
                    if (outwards > 8f || outwards < -12f) // straight ones measure 5 to -8: a forefoot's middle lies towards the big toe
                    {
                        turnedOut.Add($"{Soldiers[i].name} {feet[side]} {outwards:F0}");
                    }
                }
            }

            Assert.That(turnedOut, Is.Empty, "degrees the toes point outwards while the foot is on the ground");
        }

        [UnityTest]
        public IEnumerator BothHandsTaken_StandingAndRunning_NoArmGoesThroughTheTrunk([Values("W_Spear_TwoHand", "W_Longsword")] string weapon)
        {
            MeleeCombatant[] men = Soldiers.Select((_, i) => Spawn(i, weapon, false)).ToArray();
            yield return new WaitForSeconds(0.7f); // settled into the guard
            var nearest = men.Select(LeftArmToSpine).ToArray();
            for (float t = 0f; t < 1.5f; t += Time.deltaTime)
            {
                foreach (MeleeCombatant man in men)
                {
                    man.GetComponent<FirstPersonMotor>().SetMoveInput(Vector2.up, false);
                }

                yield return null;
                for (int i = 0; i < men.Length && t > 0.6f; i++)
                {
                    nearest[i] = Mathf.Min(nearest[i], LeftArmToSpine(men[i]));
                }
            }

            Assert.That(men.Min(m => m.GetComponent<FirstPersonMotor>().Velocity.magnitude), Is.GreaterThan(3f), "they run");
            string[] inside = nearest.Select((d, i) => (d, name: Soldiers[i].name)).Where(n => n.d < BellyDepth)
                .Select(n => $"{n.name}: the left arm comes within {n.d * 100f:F0} cm of the spine").ToArray();
            Assert.That(inside, Is.Empty, string.Join("\n", inside));
        }

        /// <summary>How near the left arm, from the middle of the upper arm to the wrist, comes to the line from the hips to the neck (m).</summary>
        private static float LeftArmToSpine(MeleeCombatant f)
        {
            var body = f.GetComponent<SoldierBody>();
            Vector3 At(HumanBodyBones bone) => body.Bone(bone).position;
            Vector3 hips = At(HumanBodyBones.Hips), neck = At(HumanBodyBones.Neck), elbow = At(HumanBodyBones.LeftLowerArm);
            float ToSpine(Vector3 p) => Vector3.Distance(p, Vector3.Lerp(hips, neck, Vector3.Dot(p - hips, neck - hips) / (neck - hips).sqrMagnitude));
            return Enumerable.Range(0, 11).Min(i => Mathf.Min(
                ToSpine(Vector3.Lerp(At(HumanBodyBones.LeftUpperArm), elbow, 0.5f + i * 0.05f)),
                ToSpine(Vector3.Lerp(elbow, At(HumanBodyBones.LeftHand), i * 0.1f))));
        }

        [UnityTest]
        public IEnumerator BareHanded_RunningKeepsTheGuardOfStanding()
        {
            MeleeCombatant[] men = Soldiers.Select((_, i) => Spawn(i, "W_Fists", false)).ToArray();
            yield return new WaitForSeconds(0.7f);
            HumanBodyBones[] fists = { HumanBodyBones.RightHand, HumanBodyBones.LeftHand };
            // Where a fist is from between the shoulders, which is what a guard covers.
            Vector3 Guard(MeleeCombatant f, HumanBodyBones fist)
            {
                var body = f.GetComponent<SoldierBody>();
                Vector3 shoulders = (body.Bone(HumanBodyBones.LeftUpperArm).position + body.Bone(HumanBodyBones.RightUpperArm).position) * 0.5f;
                return f.transform.InverseTransformVector(body.Bone(fist).position - shoulders);
            }

            Vector3[][] standing = men.Select(m => fists.Select(f => Guard(m, f)).ToArray()).ToArray();
            var strayed = new float[men.Length];
            for (float t = 0f; t < 1.5f; t += Time.deltaTime)
            {
                foreach (MeleeCombatant man in men)
                {
                    man.GetComponent<FirstPersonMotor>().SetMoveInput(Vector2.up, false);
                }

                yield return null;
                for (int i = 0; i < men.Length && t > 0.6f; i++)
                {
                    strayed[i] = Mathf.Max(strayed[i], fists.Select((f, side) => Vector3.Distance(Guard(men[i], f), standing[i][side])).Max());
                }
            }

            Assert.That(men.Min(m => m.GetComponent<FirstPersonMotor>().Velocity.magnitude), Is.GreaterThan(3f), "they run");
            for (int i = 0; i < men.Length; i++)
            {
                Assert.That(strayed[i], Is.LessThan(0.1f), $"{Soldiers[i].name}: a fist leaves the guard he has standing (m)");
            }
        }

        /// <summary>Which way a sole points, in the foot bone's own space: the middle of its back third to that of its front third. The soldier must still stand in his rest pose.</summary>
        private static Vector3 HeelToToes(SoldierBody body, HumanBodyBones side)
        {
            Transform foot = body.Bone(side);
            var points = new List<Vector3>();
            foreach (SkinnedMeshRenderer skin in body.Model.GetComponentsInChildren<SkinnedMeshRenderer>())
            {
                var mesh = new Mesh();
                skin.BakeMesh(mesh, true);
                BoneWeight[] weights = skin.sharedMesh.boneWeights;
                points.AddRange(mesh.vertices.Where((_, v) => skin.bones[weights[v].boneIndex0].IsChildOf(foot)).Select(v => skin.transform.TransformPoint(v)));
                Object.Destroy(mesh);
            }

            float ground = points.Min(p => p.y);
            Vector3 ahead = body.transform.forward;
            Vector3[] sole = points.Where(p => p.y < ground + 0.03f).OrderBy(p => Vector3.Dot(p, ahead)).ToArray();
            float heel = Vector3.Dot(sole[0], ahead), third = (Vector3.Dot(sole[^1], ahead) - heel) / 3f;
            Vector3 Middle(IEnumerable<Vector3> part) => part.Aggregate(Vector3.zero, (a, b) => a + b) / part.Count();
            Vector3 way = Middle(sole.Where(p => Vector3.Dot(p, ahead) > heel + 2f * third)) - Middle(sole.Where(p => Vector3.Dot(p, ahead) < heel + third));
            return foot.InverseTransformDirection(Vector3.ProjectOnPlane(way, Vector3.up).normalized);
        }

        // ------------------------------------------------------------------ setup

        /// <summary>The soldier's skins with their vertices that are not on an arm: the left one holds the shield.</summary>
        private static (SkinnedMeshRenderer skin, int[] vertices)[] WithoutArms(MeleeCombatant fighter)
        {
            Animator animator = fighter.GetComponent<SoldierBody>().Animator;
            Transform left = animator.GetBoneTransform(HumanBodyBones.LeftUpperArm), right = animator.GetBoneTransform(HumanBodyBones.RightUpperArm);
            return animator.GetComponentsInChildren<SkinnedMeshRenderer>().Select(skin =>
            {
                bool[] ofAnArm = skin.bones.Select(b => b.IsChildOf(left) || b.IsChildOf(right)).ToArray();
                BoneWeight[] weights = skin.sharedMesh.boneWeights;
                return (skin, Enumerable.Range(0, weights.Length).Where(v => !ofAnArm[weights[v].boneIndex0]).ToArray());
            }).ToArray();
        }

        /// <summary>
        /// How far (m) the soldier's own body, as it is drawn this frame, comes out in front of the shield he
        /// carries; 0 when all of it is behind.
        /// </summary>
        private float BodyThroughShield(MeleeCombatant fighter, (SkinnedMeshRenderer skin, int[] vertices)[] body, out float up)
        {
            var box = fighter.ShieldRig.GetComponentInChildren<ShieldFace>().GetComponent<BoxCollider>();
            float most = 0f;
            up = 0f;
            foreach ((SkinnedMeshRenderer skin, int[] vertices) in body)
            {
                skin.BakeMesh(_baked, true);
                _baked.GetVertices(_drawn);
                Matrix4x4 toFace = box.transform.worldToLocalMatrix * skin.transform.localToWorldMatrix;
                foreach (int v in vertices)
                {
                    Vector3 p = toFace.MultiplyPoint3x4(_drawn[v]) - box.center;
                    float through = p.z - box.size.z * 0.5f;
                    // Well inside its outline: round shields have no corners.
                    if (through > most && Mathf.Abs(p.x) < box.size.x * 0.33f && Mathf.Abs(p.y) < box.size.y * 0.33f)
                    {
                        (most, up) = (through, box.transform.TransformPoint(p + box.center).y - fighter.transform.position.y);
                    }
                }
            }

            return most;
        }

        /// <summary>A duellist (brain off) wearing look <paramref name="look"/>, facing −Z, in its own lane.</summary>
        private MeleeCombatant Spawn(int look, string weapon, bool shield, int lane = -1)
        {
            if (_holder == null)
            {
                _holder = new GameObject("Holder");
                _holder.SetActive(false);
            }

            // Made where it stands: a character controller does not follow its transform being
            // moved afterwards, and would walk on from where it was made.
            int x = lane >= 0 ? lane : look;
            var go = Object.Instantiate(Load<GameObject>(DuelistPrefabPath), new Vector3(x * 4f - 60f, 0f, 60f), Quaternion.Euler(0f, 180f, 0f), _holder.transform);
            go.GetComponent<SoldierBody>().Configure(Soldiers, look);
            go.transform.SetParent(null, true);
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
