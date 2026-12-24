using System.Collections;
using System.Collections.Generic;
using MedievalCombat.App;
using MedievalCombat.Combat;
using MedievalCombat.Feedback;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;

namespace MedievalCombat.Tests
{
    /// <summary>What a body shows without words: the blows it took, and how weary it is; only near the eye.</summary>
    public class WoundsTests
    {
        private readonly List<Object> _spawned = new List<Object>();
        private CueStyle _styleBefore;

        [SetUp]
        public void SetUp()
        {
            TestClock.Fast();
            _styleBefore = CueSettings.Style;
            CueSettings.Style = CueStyle.Body;
        }

        [TearDown]
        public void TearDown()
        {
            TestClock.Restore();
            CueSettings.Style = _styleBefore;
            foreach (Object o in _spawned)
            {
                Object.Destroy(o);
            }

            _spawned.Clear();
        }

        [UnityTest]
        public IEnumerator ABlow_LeavesAWound_SeenOnlyNearBy_UntilHeRisesAgain()
        {
            Wounds wounds = Stage(out GameObject man, out Health health, out SkinnedMeshRenderer skin);
            int plain = skin.sharedMaterials.Length;
            yield return null;

            Hurt(health);
            yield return null;
            Assert.That(wounds.Count(man), Is.EqualTo(1));
            Assert.That(skin.sharedMaterials.Length, Is.EqualTo(plain + 1), "drawn over him");

            man.transform.position = new Vector3(0f, 0f, 50f);
            yield return null;
            Assert.That(skin.sharedMaterials.Length, Is.EqualTo(plain), "not far off");

            health.Revive();
            Assert.That(wounds.Count(man), Is.Zero, "whole again");
        }

        [UnityTest]
        public IEnumerator AHorsesSkin_IsWounded_NotItsSaddle()
        {
            Stage(out GameObject horse, out Health health, out SkinnedMeshRenderer skin);
            var mesh = new Mesh { vertices = new[] { Vector3.zero, Vector3.up, Vector3.right }, subMeshCount = 2 };
            _spawned.Add(mesh);
            mesh.SetTriangles(new[] { 0, 1, 2 }, 0);
            mesh.SetTriangles(new[] { 0, 2, 1 }, 1);
            var held = new BoneWeight { weight0 = 1f };
            mesh.boneWeights = new[] { held, held, held };
            mesh.bindposes = new[] { Matrix4x4.identity };
            skin.sharedMesh = mesh;
            yield return null;

            Hurt(health);
            yield return null;
            SkinnedMeshRenderer[] drawn = horse.GetComponentsInChildren<SkinnedMeshRenderer>();
            Assert.That(drawn.Length, Is.EqualTo(2), "a twin for the wounds");
            SkinnedMeshRenderer twin = drawn[0] == skin ? drawn[1] : drawn[0];
            Assert.That(twin.enabled, Is.True);
            Assert.That(twin.sharedMaterials.Length, Is.EqualTo(1), "one material draws the first part alone");
        }

        [UnityTest]
        public IEnumerator AWearyMan_LetsHisSwordSink_ButStrikesFromWhereHeDid()
        {
            Stage(out GameObject man, out _, out _);
            var view = new GameObject("View").transform;
            view.SetParent(man.transform, false);
            view.localPosition = new Vector3(0f, 1.6f, 0f);
            var rig = new GameObject("WeaponRig").transform;
            rig.SetParent(view, false);
            var stamina = man.AddComponent<Stamina>();
            var fighter = man.AddComponent<MeleeCombatant>();
            fighter.Configure(Sword(), view, rig);
            _spawned.Add(new GameObject("Body language", typeof(BodyLanguage)));
            yield return new WaitForSeconds(0.5f);
            fighter.GetBladeSegment(out Vector3 hilt, out _);
            float carried = fighter.WeaponRig.localPosition.y;

            float until = Time.time + 1f;
            while (Time.time < until)
            {
                stamina.SetCurrent(0f);
                yield return null;
            }

            fighter.GetBladeSegment(out Vector3 after, out _);
            Assert.That(fighter.WeaponRig.localPosition.y, Is.LessThan(carried - 0.03f), "it hangs");
            Assert.That(Vector3.Distance(hilt, after), Is.LessThan(0.001f), "a strike starts where it did");
        }

        private static WeaponDefinition Sword()
        {
#if UNITY_EDITOR
            return UnityEditor.AssetDatabase.LoadAssetAtPath<WeaponDefinition>("Assets/_Project/Data/Weapons/W_ArmingSword.asset");
#else
            Assert.Ignore("needs the editor asset database");
            return null;
#endif
        }

        private static void Hurt(Health health) =>
            health.ApplyHit(new HitInfo(BodyZone.Torso, 40f, false, health.transform.position + Vector3.back * 0.1f, Vector3.right, 5f, null, null));

        /// <summary>An eye, and somebody three metres before it with one bone.</summary>
        private Wounds Stage(out GameObject man, out Health health, out SkinnedMeshRenderer skin)
        {
            var eye = new GameObject("Eye") { tag = "MainCamera" };
            _spawned.Add(eye);
            eye.AddComponent<Camera>();
            Wounds wounds = new GameObject("Wounds").AddComponent<Wounds>();
            _spawned.Add(wounds.gameObject);
            man = new GameObject("Man");
            _spawned.Add(man);
            man.transform.position = new Vector3(0f, 0f, 3f);
            health = man.AddComponent<Health>();
            skin = new GameObject("Skin").AddComponent<SkinnedMeshRenderer>();
            skin.transform.SetParent(man.transform, false);
            skin.bones = new[] { skin.transform };
            return wounds;
        }
    }
}
