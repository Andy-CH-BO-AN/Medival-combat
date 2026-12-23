using System.Collections;
using System.Linq;
using MedievalCombat.AI;
using MedievalCombat.Characters;
using MedievalCombat.Combat;
using MedievalCombat.Mounts;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.TestTools;

namespace MedievalCombat.Tests
{
    /// <summary>
    /// The player's own body: a soldier without a head to its own eyes (but with one in its
    /// shadow), its hands on the weapon wherever it looks, and hands that close properly on every
    /// soldier: fingers round the handle, the wrist's turn spread along the forearm.
    /// </summary>
    public class FirstPersonBodyTests
    {
        private GameObject _floor;

        [SetUp]
        public void SetUp()
        {
            _floor = GameObject.CreatePrimitive(PrimitiveType.Plane);
            Time.captureFramerate = 60;
        }

        [TearDown]
        public void TearDown()
        {
            Time.captureFramerate = 0;
            Object.Destroy(_floor);
            foreach (MeleeCombatant f in Object.FindObjectsByType<MeleeCombatant>())
            {
                Object.Destroy(f.gameObject);
            }
        }

        [UnityTest]
        public IEnumerator Player_WearsASoldier_HeadlessToItsOwnEyesButNotInItsShadow()
        {
            SoldierBody body = Player();
            yield return Frames(3);

            Assert.That(body.IsFirstPerson, Is.True);
            Assert.That(body.GetComponent<Mannequin>().Bones.SelectMany(b => b.GetComponentsInChildren<MeshRenderer>())
                .Where(r => r.name == "Look").All(r => !r.enabled), Is.True, "no mannequin in sight");
            SkinnedMeshRenderer[] skins = body.Model.GetComponentsInChildren<SkinnedMeshRenderer>();
            SkinnedMeshRenderer seen = skins.Single(s => s.shadowCastingMode == ShadowCastingMode.Off);
            SkinnedMeshRenderer shadow = skins.Single(s => s.shadowCastingMode == ShadowCastingMode.ShadowsOnly);
            Assert.That(shadow.sharedMaterial.GetFloat("_Cull"), Is.EqualTo((float)CullMode.Off), "fronts alone let light through the shadow");
            Assert.That(seen.sharedMaterial.GetFloat("_Cull"), Is.EqualTo((float)CullMode.Back));
            int[] drawn = seen.sharedMesh.triangles;
            int outside = drawn.Length / 2; // each face, then its inside: the wearer looks into the open neck
            Assert.That(outside, Is.LessThan(shadow.sharedMesh.triangles.Length), "the head is left out");
            Assert.That(outside, Is.GreaterThan(shadow.sharedMesh.triangles.Length / 2), "only the head");
            Vector3[] at = seen.sharedMesh.vertices, normals = seen.sharedMesh.normals;
            for (int i = 0; i < outside; i += 3)
            {
                Assert.That(new[] { at[drawn[outside + i]], at[drawn[outside + i + 2]], at[drawn[outside + i + 1]] },
                    Is.EqualTo(new[] { at[drawn[i]], at[drawn[i + 1]], at[drawn[i + 2]] }), "the same face the other way round");
                Assert.That(normals[drawn[outside + i]], Is.EqualTo(-normals[drawn[i]]), "lit from its own side");
            }
        }

        [UnityTest]
        public IEnumerator Player_ShowsItsHeadToAnOutsideCamera_OnlyWhileAsked()
        {
            SoldierBody body = Player();
            yield return Frames(3);
            SkinnedMeshRenderer[] skins = body.Model.GetComponentsInChildren<SkinnedMeshRenderer>();
            SkinnedMeshRenderer seen = skins.Single(s => s.shadowCastingMode == ShadowCastingMode.Off);
            SkinnedMeshRenderer whole = skins.Single(s => s.shadowCastingMode == ShadowCastingMode.ShadowsOnly);

            body.ShowsOwnHead = true;
            Assert.That(seen.forceRenderingOff, Is.True, "not drawn twice");
            Assert.That(whole.shadowCastingMode, Is.EqualTo(ShadowCastingMode.TwoSided), "drawn, and still casting");
            Assert.That(whole.sharedMaterial, Is.SameAs(seen.sharedMaterial), "drawn like any soldier");

            body.ShowsOwnHead = false;
            Assert.That(seen.forceRenderingOff, Is.False);
            Assert.That(whole.shadowCastingMode, Is.EqualTo(ShadowCastingMode.ShadowsOnly), "never to its own eyes");
            Assert.That(whole.sharedMaterial.GetFloat("_Cull"), Is.EqualTo((float)CullMode.Off));
        }

        [UnityTest]
        public IEnumerator Player_LookingDownFromTheSaddle_DoesNotLookIntoItsOwnNeck()
        {
            SoldierBody body = Player();
            var fighter = body.GetComponent<MeleeCombatant>();
            var motor = body.GetComponent<FirstPersonMotor>();
            Transform neck = body.Bone(HumanBodyBones.Neck);
            // How far behind the eyes the open neck is, along the way he faces.
            float Behind() => Vector3.Dot(fighter.ViewAnchor.position - neck.position, body.transform.forward);
            yield return Frames(3);
            // How far along the saddle he sits.
            Mount mount = null;
            float OnSaddle() => (Quaternion.Inverse(mount.Saddle.rotation) * (body.Bone(HumanBodyBones.Hips).position - mount.Saddle.position)).z;
            motor.AddLook(new Vector2(0f, -60f));
            yield return Frames(30);
            float onFoot = Behind();

            mount = Load<MountRoster>("Assets/_Project/Data/MountRoster.asset").GiveMount(fighter, 1);
            yield return Frames(40);
            float inTheSaddle = Behind();
            float hips = OnSaddle();
            motor.AddLook(new Vector2(0f, motor.Pitch));
            yield return Frames(30);
            float hipsLookingAhead = OnSaddle();
            Object.Destroy(mount.gameObject);

            Debug.Log($"neck behind the eyes: on foot {onFoot:0.000}, mounted {inTheSaddle:0.000}");
            Assert.That(inTheSaddle, Is.GreaterThan(onFoot - 0.05f), "as far back as on foot");
            Assert.That(hips, Is.EqualTo(hipsLookingAhead).Within(0.02f), "without sliding off the saddle");
        }

        /// <summary>His back takes the gait's jolts as his eyes do, or his chest would flash up in front of them.</summary>
        [UnityTest]
        public IEnumerator Player_ChestStaysBelowItsEyes_AtAGallop([Values(1, 3, 6)] int number)
        {
            _floor.transform.localScale = Vector3.one * 40f;
            SoldierBody body = Player();
            var fighter = body.GetComponent<MeleeCombatant>();
            Transform neck = body.Bone(HumanBodyBones.Neck);
            Mount mount = Load<MountRoster>("Assets/_Project/Data/MountRoster.asset").GiveMount(fighter, number);
            yield return Frames(10);
            float lowest = float.PositiveInfinity, highest = float.NegativeInfinity;
            for (int i = 0; i < 260; i++)
            {
                mount.Motor.Steer(1f, 0f, true);
                yield return null;
                if (i > 180)
                {
                    float below = fighter.ViewAnchor.position.y - neck.position.y;
                    lowest = Mathf.Min(lowest, below);
                    highest = Mathf.Max(highest, below);
                }
            }

            Object.Destroy(mount.gameObject);
            Debug.Log($"mount {number}: neck {lowest:0.000} to {highest:0.000} below the eyes");
            Assert.That(highest - lowest, Is.LessThan(0.03f));
        }

        /// <summary>His mount shot from under him at full speed, he flies on, and his eyes with him, not after him.</summary>
        [UnityTest]
        public IEnumerator Player_ThrownAtAGallop_KeepsItsEyesInItsHead()
        {
            _floor.transform.localScale = Vector3.one * 40f;
            SoldierBody body = Player();
            var fighter = body.GetComponent<MeleeCombatant>();
            var mannequin = body.GetComponent<Mannequin>();
            Mount mount = Load<MountRoster>("Assets/_Project/Data/MountRoster.asset").GiveMount(fighter, 1);
            yield return Frames(10);
            for (int i = 0; i < 180; i++)
            {
                mount.Motor.Steer(1f, 0f, true);
                yield return null;
            }

            mount.Health.ApplyHit(new HitInfo(BodyZone.Torso, 500f, false, mount.transform.position, Vector3.forward, 0f, null, null));
            Assert.That(mannequin.IsLimp, Is.True);
            float furthest = 0f;
            for (int i = 0; i < 60; i++)
            {
                yield return null;
                furthest = Mathf.Max(furthest, Vector3.Distance(fighter.ViewAnchor.position, mannequin.HeadCenter));
            }

            Object.Destroy(mount.gameObject);
            Assert.That(furthest, Is.LessThan(0.4f));
        }

        [UnityTest]
        public IEnumerator Player_HandsStayOnEveryWeapon_WhereverItLooks()
        {
            SoldierBody body = Player();
            var fighter = body.GetComponent<MeleeCombatant>();
            var motor = body.GetComponent<FirstPersonMotor>();
            fighter.SwayScale = 0f;
            yield return Frames(3);
            foreach (string weapon in new[] { "W_ArmingSword", "W_HandAxe", "W_Longsword", "W_GreatAxe", "W_Spear_TwoHand" })
            {
                fighter.Equip(Load<WeaponDefinition>($"Assets/_Project/Data/Weapons/{weapon}.asset"));
                foreach (float turn in new[] { 0f, -60f, 110f, -50f })
                {
                    motor.AddLook(new Vector2(0f, turn));
                    yield return Frames(30);
                    Vector3 right = fighter.WeaponRig.position;
                    bool two = fighter.TryGetLeftHandTarget(out Vector3 left);
                    if (two && fighter.Weapon.RightHandOnSupportGrip)
                    {
                        (right, left) = (left, right);
                    }

                    Assert.That(Vector3.Distance(body.RightGripPoint, right), Is.LessThan(0.02f), $"{weapon}, looking {motor.Pitch}: right hand");
                    if (two)
                    {
                        // A spear may lie further back in the front hand, but always in it.
                        Vector3 off = Vector3.ProjectOnPlane(body.LeftGripPoint - left, fighter.WeaponRig.forward);
                        Assert.That(off.magnitude, Is.LessThan(0.03f), $"{weapon}, looking {motor.Pitch}: left hand");
                    }
                }
            }
        }

        [UnityTest]
        public IEnumerator EverySoldier_SpawnedMidFrame_ClosesItsFingersRoundTheHandle()
        {
            // A coroutine runs after Update: the animator poses the new body before it starts.
            var prefab = Load<GameObject>("Assets/_Project/Prefabs/Duelist.prefab");
            var roster = Load<SoldierRoster>("Assets/_Project/Data/SoldierRoster.asset");
            for (int i = 0; i < roster.Count; i++)
            {
                yield return null;
                GameObject go = Object.Instantiate(prefab, Vector3.right * (i * 3f), Quaternion.identity);
                go.GetComponent<DuelistBrain>().enabled = false;
                var body = go.GetComponent<SoldierBody>();
                roster.Dress(body, i);
                yield return Frames(30);
                Assert.That(body.LookIndex, Is.EqualTo(i));
                Vector3 shaft = go.GetComponent<MeleeCombatant>().WeaponRig.forward;
                foreach (HumanBodyBones tip in new[]
                {
                    HumanBodyBones.RightIndexDistal, HumanBodyBones.RightMiddleDistal, HumanBodyBones.RightRingDistal,
                    HumanBodyBones.RightLittleDistal, HumanBodyBones.RightThumbDistal,
                })
                {
                    float off = Vector3.ProjectOnPlane(body.Bone(tip).position - body.RightGripPoint, shaft).magnitude;
                    Assert.That(off, Is.LessThan(0.055f), $"{roster.Prefabs[i].name}: {tip} is on the handle");
                }
            }
        }

        [UnityTest]
        public IEnumerator Forearm_TurnsAlongItsLength_NotAllAtTheWrist()
        {
            SoldierBody body = Player();
            yield return Frames(3);
            Transform lower = body.Bone(HumanBodyBones.RightLowerArm);
            Transform[] twist = Enumerable.Range(1, 4).Select(i => lower.Find($"{lower.name}_twist_{i}")).ToArray();
            Assert.That(twist, Has.None.Null);
            var skin = body.Model.GetComponentInChildren<SkinnedMeshRenderer>();
            Assert.That(twist.All(t => skin.bones.Contains(t)), Is.True, "the skin hangs on them");

            var fighter = body.GetComponent<MeleeCombatant>();
            Assert.That(fighter.TryStartAttack(SwingDirection.Right), Is.True);
            float most = 0f;
            while (fighter.IsAttacking)
            {
                yield return null;
                float whole = Quaternion.Angle(Quaternion.identity, twist[3].localRotation);
                float half = Quaternion.Angle(Quaternion.identity, twist[1].localRotation);
                most = Mathf.Max(most, whole);
                Assert.That(half, Is.LessThan(105f), "halfway along, about half the turn");
            }

            Assert.That(most, Is.GreaterThan(20f), "the forearm turns with the hand");
        }

        /// <summary>
        /// His shoulders hang where his body has them: taken all the way to their place under his
        /// eyes, the one holding a weapon came up beside his ear, most of all in the saddle.
        /// </summary>
        [UnityTest]
        public IEnumerator Player_HoldingAWeapon_DoesNotShrug([Values(false, true)] bool mounted)
        {
            SoldierBody body = Player();
            var fighter = body.GetComponent<MeleeCombatant>();
            fighter.SwayScale = 0f;
            yield return Frames(3);
            Mount mount = mounted ? Load<MountRoster>("Assets/_Project/Data/MountRoster.asset").GiveMount(fighter, 1) : null;
            Animator rest = Load<SoldierRoster>("Assets/_Project/Data/SoldierRoster.asset").Prefabs[body.LookIndex].GetComponentInChildren<Animator>();

            // How far a shoulder joint is from where the soldier's own chest has it at rest.
            Vector3 Moved(HumanBodyBones upper)
            {
                Transform chest = body.Bone(HumanBodyBones.UpperChest) ?? body.Bone(HumanBodyBones.Chest);
                Transform restChest = rest.GetBoneTransform(HumanBodyBones.UpperChest) ?? rest.GetBoneTransform(HumanBodyBones.Chest);
                Vector3 now = chest.InverseTransformPoint(body.Bone(upper).position);
                Vector3 then = restChest.InverseTransformPoint(rest.GetBoneTransform(upper).position);
                return restChest.rotation * Vector3.Scale(now - then, restChest.lossyScale);
            }

            foreach (string weapon in new[] { "W_ArmingSword", "W_HandAxe", "W_Longsword", "W_GreatAxe", "W_Spear_OneHand", "W_Bow" })
            {
                fighter.Equip(Load<WeaponDefinition>($"Assets/_Project/Data/Weapons/{weapon}.asset"));
                yield return Frames(60);
                Vector3 right = Moved(HumanBodyBones.RightUpperArm), left = Moved(HumanBodyBones.LeftUpperArm);
                Assert.That(right.y, Is.LessThan(0.035f), $"{weapon}: right shoulder lifted");
                Assert.That(left.y, Is.LessThan(0.035f), $"{weapon}: left shoulder lifted");
                if (weapon == "W_ArmingSword" || weapon == "W_HandAxe")
                {
                    Assert.That(right.x, Is.LessThan(0.05f), $"{weapon}: right shoulder pushed out");
                }
            }

            if (mount != null)
            {
                Object.Destroy(mount.gameObject);
            }
        }

        private static SoldierBody Player()
        {
            var go = Object.Instantiate(Load<GameObject>("Assets/_Project/Prefabs/Player.prefab"));
            go.GetComponent<PlayerInputReader>().enabled = false;
            go.GetComponent<PlayerCombatInput>().enabled = false;
            return go.GetComponent<SoldierBody>();
        }

        private static IEnumerator Frames(int count)
        {
            for (int i = 0; i < count; i++)
            {
                yield return null;
            }
        }

        private static T Load<T>(string path) where T : Object
        {
#if UNITY_EDITOR
            var asset = UnityEditor.AssetDatabase.LoadAssetAtPath<T>(path);
            Assert.That(asset, Is.Not.Null, path);
            return asset;
#else
            return null;
#endif
        }
    }
}
