using System.Collections;
using System.Collections.Generic;
using System.Linq;
using MedievalCombat.AI;
using MedievalCombat.Combat;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;

namespace MedievalCombat.Tests
{
    /// <summary>
    /// The skinned soldier worn over an NPC's mannequin: the models import as valid humanoids,
    /// the NPC prefabs wear one, the mannequin's hit zones stay while its looks are hidden, the
    /// hands close on the weapon, shield and two-handed support grips, and the body follows the
    /// ragdoll down.
    /// </summary>
    public class SoldierBodyTests
    {
        private const string DuelistPrefabPath = "Assets/_Project/Prefabs/Duelist.prefab";
        /// <summary>Everyone the menu offers.</summary>
        private static GameObject[] Soldiers => Load<SoldierRoster>("Assets/_Project/Data/SoldierRoster.asset").Prefabs;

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

        /// <summary>Two men do the same, one of them posed only four times a second for as long as he just stands there.</summary>
        [UnityTest]
        public IEnumerator SparedWhileHeStands_HeStrikesAsFastAsAnyone()
        {
            var world = new MountTestWorld();
            try
            {
                MeleeCombatant[] strikers = { world.Fighter(Vector3.zero, 0f), world.Fighter(new Vector3(8f, 0f, 0f), 0f) };
                MeleeCombatant[] struck = strikers.Select(s => world.Fighter(s.transform.position + Vector3.forward * 1.5f, 0f)).ToArray();
                SoldierBody spared = strikers[1].GetComponent<SoldierBody>();
                spared.PoseEvery = 0.25f;
                float end = Time.time + 2f;
                while (!spared.IsSpared || !strikers[1].Rests)
                {
                    Assert.That(Time.time, Is.LessThan(end), "he is posed every frame all the same");
                    yield return null;
                }

                Assert.That(strikers.All(s => s.TryStartAttack(SwingDirection.Right)), Is.True, "the blow did not start");
                var hurtAt = new float[2];
                end = Time.time + 2f;
                while (hurtAt.Any(t => t == 0f))
                {
                    Assert.That(Time.time, Is.LessThan(end), "not both of them were hit");
                    yield return null;
                    for (int i = 0; i < 2; i++)
                    {
                        hurtAt[i] = hurtAt[i] == 0f && struck[i].Health.Current < struck[i].Health.Max ? Time.time : hurtAt[i];
                    }
                }

                Assert.That(hurtAt[1], Is.EqualTo(hurtAt[0]).Within(0.05f), "his blow comes sooner or later than the other's");
            }
            finally
            {
                world.Clear();
            }
        }

        [Test]
        public void SoldierPrefabs_AreValidHumanoidsAboutManHigh()
        {
            foreach (GameObject prefab in Soldiers)
            {
                string path = prefab.name;
                var animator = prefab.GetComponentInChildren<Animator>();
                Assert.That(animator, Is.Not.Null, path);
                Assert.That(animator.avatar != null && animator.avatar.isValid && animator.avatar.isHuman, Is.True, $"{path}: humanoid avatar");

                GameObject go = Object.Instantiate(prefab);
                try
                {
                    var a = go.GetComponentInChildren<Animator>();
                    float head = a.GetBoneTransform(HumanBodyBones.Head).position.y;
                    Assert.That(head, Is.InRange(1.45f, 1.75f), $"{path}: head height");
                    Vector3 right = a.GetBoneTransform(HumanBodyBones.RightUpperLeg).position - a.GetBoneTransform(HumanBodyBones.LeftUpperLeg).position;
                    Assert.That(Vector3.Dot(right.normalized, Vector3.right), Is.GreaterThan(0.95f), $"{path}: faces +Z");
                    foreach (HumanBodyBones finger in new[]
                    {
                        HumanBodyBones.RightThumbDistal, HumanBodyBones.RightIndexDistal, HumanBodyBones.RightLittleDistal,
                        HumanBodyBones.LeftThumbDistal, HumanBodyBones.LeftIndexDistal, HumanBodyBones.LeftLittleDistal,
                    })
                    {
                        Assert.That(a.GetBoneTransform(finger), Is.Not.Null, $"{path}: {finger} mapped");
                    }

                    Assert.That(go.GetComponentInChildren<SkinnedMeshRenderer>().sharedMaterial.GetTexture("_BaseMap"), Is.Not.Null, $"{path}: textured");
                }
                finally
                {
                    Object.DestroyImmediate(go);
                }
            }
        }

        /// <summary>Drawn from both sides, the inside of armour that comes through in a pose shows as white patches.</summary>
        [Test]
        public void SoldierMaterials_DrawFrontsOnly()
        {
            foreach (GameObject prefab in Soldiers)
            {
                foreach (Material m in prefab.GetComponentsInChildren<SkinnedMeshRenderer>().SelectMany(r => r.sharedMaterials))
                {
                    Assert.That(m.GetFloat("_Cull"), Is.EqualTo((float)UnityEngine.Rendering.CullMode.Back), $"{prefab.name}: {m.name}");
                }
            }
        }

        [UnityTest]
        public IEnumerator Duelist_WearsSoldier_KeepsHitZones_HidesPrimitives()
        {
            MeleeCombatant npc = Spawn(0, "W_ArmingSword", false);
            yield return null;
            yield return null;

            var body = npc.GetComponent<SoldierBody>();
            Assert.That(body, Is.Not.Null);
            Assert.That(body.Model, Is.Not.Null);
            Assert.That(npc.GetComponentsInChildren<SkinnedMeshRenderer>().Length, Is.GreaterThan(0));
            Assert.That(npc.GetComponentsInChildren<SkinnedMeshRenderer>().All(r => r.shadowCastingMode == UnityEngine.Rendering.ShadowCastingMode.TwoSided),
                Is.True, "fronts alone let light through the shadow");
            Assert.That(npc.GetComponentsInChildren<HitZone>().Length, Is.EqualTo(11), "the mannequin's bones are still the hit zones");
            Assert.That(npc.GetComponentsInChildren<MeshRenderer>().Where(r => r.name == "Look").All(r => !r.enabled), Is.True,
                "primitive looks hidden");
        }

        [UnityTest]
        public IEnumerator EveryLook_ClosesRightHandOnTheSword()
        {
            for (int look = 0; look < Soldiers.Length; look++)
            {
                MeleeCombatant npc = Spawn(look, "W_ArmingSword", false);
                yield return null;
                yield return null;
                var body = npc.GetComponent<SoldierBody>();
                Assert.That(body.LookIndex, Is.EqualTo(look));
                Assert.That(Vector3.Distance(body.RightGripPoint, npc.WeaponRig.position), Is.LessThan(0.02f), $"look {look}: fist on the grip");
                Object.Destroy(npc.gameObject);
                yield return null;
            }
        }

        /// <summary>In a crowd the hands of those out of sight are not brought to their weapons: they must be there in the first picture he is in.</summary>
        [UnityTest]
        public IEnumerator WhoWasOutOfSight_HasHisSwordInHisFist_AsSoonAsTheCameraTurnsToHim()
        {
            MeleeCombatant npc = Spawn(0, "W_ArmingSword", false);
            yield return null;
            yield return null;
            var body = npc.GetComponent<SoldierBody>();
            float Off() => Vector3.Distance(body.RightGripPoint, npc.WeaponRig.position);
            var eye = new GameObject("Eye") { tag = "MainCamera" }.AddComponent<Camera>();
            eye.transform.SetParent(npc.transform); // goes with him
            eye.transform.SetPositionAndRotation(npc.transform.position + new Vector3(0f, 1.6f, -14f), Quaternion.Euler(0f, 180f, 0f));
            npc.Beat.Every = 3;
            float end = Time.time + 1f;
            while (Off() < 0.05f)
            {
                Assert.That(Time.time, Is.LessThan(end), "his hand still follows the sword though nobody sees it");
                yield return null;
            }

            eye.transform.rotation = Quaternion.identity;
            yield return null;
            Assert.That(Off(), Is.LessThan(0.02f), "fist on the grip");
        }

        /// <summary>A thumb folded at its last joints to reach the handle looks broken: it lies round the handle instead.</summary>
        [UnityTest]
        public IEnumerator EveryLook_LaysTheThumbRoundTheHandle([Values("W_ArmingSword", "W_GreatAxe")] string weapon)
        {
            for (int look = 0; look < Soldiers.Length; look++)
            {
                Animator rest = Soldiers[look].GetComponentInChildren<Animator>();
                MeleeCombatant npc = Spawn(look, weapon, false);
                yield return null;
                yield return null;
                var body = npc.GetComponent<SoldierBody>();
                foreach (HumanBodyBones joint in new[] { HumanBodyBones.RightThumbIntermediate, HumanBodyBones.RightThumbDistal })
                {
                    Transform posed = body.Bone(joint);
                    Transform open = rest.GetComponentsInChildren<Transform>(true).First(t => t.name == posed.name);
                    Assert.That(Quaternion.Angle(open.localRotation, posed.localRotation), Is.LessThan(50f), $"look {look}: {joint} folded");
                }

                Object.Destroy(npc.gameObject);
                yield return null;
            }
        }

        /// <summary>
        /// Every soldier clenches both bare fists without curling the fingers past the palm or
        /// poking the thumb out, and tracks alternating left and right punches on the weapon rig.
        /// </summary>
        [UnityTest]
        public IEnumerator EveryLook_ClenchesBothBareFists_AndTracksAlternatingPunches()
        {
            var fighters = new MeleeCombatant[Soldiers.Length];
            for (int look = 0; look < Soldiers.Length; look++)
            {
                fighters[look] = Spawn(look, "W_Fists", false);
            }

            yield return null;
            yield return null;

            for (int punch = 0; punch < 2; punch++)
            {
                foreach (MeleeCombatant f in fighters)
                {
                    Assert.That(f.TryStartAttack(SwingDirection.Left), Is.True, $"{f.name}: punch {punch}");
                }

                float end = Time.time + 2f;
                while (fighters.Any(f => f.IsAttacking))
                {
                    Assert.That(Time.time, Is.LessThan(end), $"punch {punch} never finished");
                    yield return null;
                    for (int look = 0; look < fighters.Length; look++)
                    {
                        MeleeCombatant f = fighters[look];
                        if (!f.IsAttacking)
                        {
                            continue;
                        }

                        var body = f.GetComponent<SoldierBody>();
                        Vector3 activeGrip = f.PunchingLeft ? body.LeftGripPoint : body.RightGripPoint;
                        Assert.That(Vector3.Distance(activeGrip, f.WeaponRig.position), Is.LessThan(0.03f),
                            $"{Soldiers[look].name} punch {punch} (left={f.PunchingLeft}): punching fist tracks weapon rig");

                        // Neither hand's distal fingers curl back out past the back of the hand.
                        foreach (bool right in new[] { true, false })
                        {
                            Transform hand = body.Bone(right ? HumanBodyBones.RightHand : HumanBodyBones.LeftHand);
                            Transform idx = body.Bone(right ? HumanBodyBones.RightIndexProximal : HumanBodyBones.LeftIndexProximal);
                            Transform mid = body.Bone(right ? HumanBodyBones.RightMiddleProximal : HumanBodyBones.LeftMiddleProximal);
                            Transform lit = body.Bone(right ? HumanBodyBones.RightLittleProximal : HumanBodyBones.LeftLittleProximal);
                            Transform tip = body.Bone(right ? HumanBodyBones.RightMiddleDistal : HumanBodyBones.LeftMiddleDistal);
                            Vector3 fDir = (mid.position - hand.position).normalized;
                            Vector3 across = lit.position - idx.position;
                            Vector3 palm = (right ? Vector3.Cross(across, fDir) : Vector3.Cross(fDir, across)).normalized;
                            float backOut = Vector3.Dot(tip.position - mid.position, -palm);
                            Assert.That(backOut, Is.LessThan(0.015f),
                                $"{Soldiers[look].name} {(right ? "R" : "L")}: distal finger folded out through back of hand");
                        }
                    }
                }
            }
        }

        [UnityTest]
        public IEnumerator GreatAxe_BothHandsOnTheShaft_AndShieldInTheLeftHand()
        {
            MeleeCombatant axe = Spawn(2, "W_GreatAxe", false);
            MeleeCombatant shield = Spawn(1, "W_ArmingSword", true);
            shield.transform.position += Vector3.right * 2f;
            yield return null;
            yield return null;

            var axeBody = axe.GetComponent<SoldierBody>();
            Assert.That(axe.TryGetLeftHandTarget(out Vector3 support), Is.True);
            // Held head up: the right hand nearer the head (the support grip), the left at the end of the haft.
            Assert.That(axe.Weapon.RightHandOnSupportGrip, Is.True);
            Assert.That(Vector3.Distance(axeBody.RightGripPoint, support), Is.LessThan(0.02f), "right hand on the upper grip");
            Assert.That(Vector3.Distance(axeBody.LeftGripPoint, axe.WeaponRig.position), Is.LessThan(0.02f), "left hand on the lower grip");
            Assert.That(axeBody.RightGripPoint.y, Is.GreaterThan(axeBody.LeftGripPoint.y), "right hand above the left");

            var shieldBody = shield.GetComponent<SoldierBody>();
            Assert.That(Vector3.Distance(shieldBody.LeftGripPoint, shield.ShieldRig.position), Is.LessThan(0.02f), "left hand on the shield handle");
        }

        /// <summary>In the ranks, on the march: the front one behind a rim at his brow, the others under a roof, each with a fist that is not in the board.</summary>
        [UnityTest]
        public IEnumerator EveryLook_HoldsHisShieldHigh_AndOverHisHead_InHisHand([Values(ShieldHold.High, ShieldHold.Overhead)] ShieldHold hold)
        {
            var men = new List<MeleeCombatant>();
            for (int look = 0; look < Soldiers.Length; look++)
            {
                men.Add(Spawn(look, "W_ArmingSword", true));
            }

            yield return null;
            // Taken for another one, with another back: the hand goes by the one he has now.
            men.ForEach(man => man.SetShield(Load<ShieldDefinition>("Assets/_Project/Data/Weapons/S_BerserkerShield.asset")));
            yield return null;
            men.ForEach(man => man.SetShield(Load<ShieldDefinition>("Assets/_Project/Data/Weapons/S_Shield.asset")));
            yield return null;
            foreach (MeleeCombatant man in men)
            {
                Assert.That(man.HoldShieldUp(hold), Is.True, "it does not go up");
                man.GetComponent<Mannequin>().TreadmillVelocity = new Vector3(0f, 0f, 1.6f);
            }

            yield return new WaitForSeconds(0.7f);
            for (int frame = 0; frame < 8; frame++)
            {
                yield return new WaitForSeconds(0.1f);
                foreach (MeleeCombatant man in men)
                {
                    string who = $"{Soldiers[men.IndexOf(man)].name}, frame {frame}";
                    var body = man.GetComponent<SoldierBody>();
                    Transform rig = man.ShieldRig;
                    float eyes = man.ViewAnchor.position.y;
                    Bounds board = rig.GetComponentInChildren<MeshRenderer>().bounds;
                    if (hold == ShieldHold.High)
                    {
                        Assert.That(board.max.y - eyes, Is.InRange(-0.03f, 0.12f), $"{who}: the rim is not at his brow");
                        Assert.That(rig.forward.y, Is.LessThan(0.5f), $"{who}: it lies flat");
                    }
                    else
                    {
                        Assert.That(rig.position.y - eyes, Is.GreaterThan(0.08f), $"{who}: it is not over his head");
                        Assert.That(rig.forward.y, Is.GreaterThan(0.85f), $"{who}: it is not a roof");
                    }

                    Vector3 fist = rig.InverseTransformPoint(body.LeftGripPoint);
                    Assert.That(fist.z, Is.InRange(-0.08f, -0.02f), $"{who}: his fist is in the board, or not at it");
                    Assert.That(new Vector2(fist.x, fist.y).magnitude, Is.LessThan(0.03f), $"{who}: his fist is beside the handle");
                    Assert.That(Vector3.Distance(body.RightGripPoint, man.WeaponRig.position), Is.LessThan(0.03f), $"{who}: the other hand lost the sword");
                }
            }
        }

        [UnityTest]
        public IEnumerator Ragdoll_SoldierFollowsTheBodyDown_ShieldGoesWithTheLeftHand()
        {
            MeleeCombatant npc = Spawn(3, "W_ArmingSword", true);
            yield return null;
            yield return null;
            var mannequin = npc.GetComponent<Mannequin>();
            var body = npc.GetComponent<SoldierBody>();
            mannequin.GoLimp(npc.transform.forward, 3f, npc.transform.position + Vector3.up * 1.4f);
            yield return new WaitForSeconds(1.5f);
            // Let the body come to rest, so the soldier (posed last frame) and the ragdoll agree.
            for (float waited = 0f; waited < 3f && mannequin.Pelvis.linearVelocity.magnitude > 0.05f; waited += Time.deltaTime)
            {
                yield return null;
            }

            yield return null;

            Transform hips = body.Bone(HumanBodyBones.Hips);
            Transform head = body.Bone(HumanBodyBones.Head);
            Assert.That(Vector3.Distance(hips.position, mannequin.Pelvis.position), Is.LessThan(0.15f), "hips on the pelvis");
            Assert.That(Vector3.Distance(head.position, mannequin.Head.position), Is.LessThan(0.2f), "head with the mannequin's head");
            Assert.That(head.position.y, Is.LessThan(0.6f), "lying down");
            Assert.That(npc.ShieldRig.IsChildOf(mannequin.Bones[4].transform), Is.True, "shield fell with the left forearm");

            mannequin.SnapToStand();
            yield return null;
            Assert.That(npc.ShieldRig.IsChildOf(npc.ViewAnchor), Is.True, "shield back on the view anchor");
        }

        [UnityTest]
        public IEnumerator Death_HandsLetGo_GearFallsFlat_AndReviveTakesItBack([Values(false, true)] bool knockedDownFirst)
        {
            MeleeCombatant swordsman = Spawn(3, "W_ArmingSword", true);
            MeleeCombatant axeman = Spawn(5, "W_GreatAxe", false);
            yield return new WaitForSeconds(0.3f);
            var fighters = new[] { swordsman, axeman };
            var sword = Load<WeaponDefinition>("Assets/_Project/Data/Weapons/W_ArmingSword.asset");
            foreach (MeleeCombatant f in fighters)
            {
                var hit = new HitInfo(BodyZone.Torso, 9999f, false, f.transform.position + Vector3.up * 1.3f, f.transform.forward, 15f, null, sword);
                if (knockedDownFirst)
                {
                    f.GetComponent<HitReactions>().React(HitReactionTier.Knockdown, hit);
                    Assert.That(f.HandsOpen, Is.False, "a fighter who will get up keeps hold");
                }

                f.Health.ApplyHit(hit);
                Assert.That(f.HandsOpen, Is.True);
                Assert.That(f.WeaponRig.GetComponentInParent<DroppedGear>(), Is.Not.Null, "the weapon falls by itself");
            }

            Assert.That(swordsman.ShieldRig.GetComponentInParent<DroppedGear>(), Is.Not.Null, "so does the shield");
            yield return new WaitForSeconds(3f); // what they dropped comes to rest
            foreach (MeleeCombatant f in fighters)
            {
                float tilt = Mathf.Abs(Mathf.Asin(f.WeaponRig.forward.y) * Mathf.Rad2Deg);
                Assert.That(tilt, Is.LessThan(35f), $"{f.Weapon.name} does not stand up in the air");
                Assert.That(f.WeaponRig.position.y, Is.InRange(-0.1f, 0.5f), $"{f.Weapon.name} is on the ground");
                f.Health.Revive();
            }

            yield return null;
            yield return null;
            foreach (MeleeCombatant f in fighters)
            {
                Assert.That(f.HandsOpen, Is.False);
                Assert.That(f.WeaponRig.parent, Is.EqualTo(f.ViewAnchor), "back in the hand");
                Assert.That(f.GetComponentsInChildren<DroppedGear>(), Is.Empty);
            }

            Assert.That(swordsman.ShieldRig.parent, Is.EqualTo(swordsman.ViewAnchor));
        }

        /// <summary>A duellist (brain off) wearing look <paramref name="look"/>, facing −Z, away from others.</summary>
        private MeleeCombatant Spawn(int look, string weapon, bool shield)
        {
            if (_holder == null)
            {
                _holder = new GameObject("Holder");
                _holder.SetActive(false);
            }

            if (_floor == null)
            {
                // Ground under where they stand, for a body to fall onto.
                _floor = GameObject.CreatePrimitive(PrimitiveType.Cube);
                _floor.name = "Floor";
                _floor.transform.position = new Vector3(-16f, -0.5f, 40f);
                _floor.transform.localScale = new Vector3(70f, 1f, 20f);
            }

            // Made where it stands: a character controller does not follow its transform being moved.
            var go = Object.Instantiate(Load<GameObject>(DuelistPrefabPath), new Vector3(look * 3f - 40f, 0f, 40f), Quaternion.Euler(0f, 180f, 0f), _holder.transform);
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
