using System.Collections;
using System.Collections.Generic;
using MedievalCombat.Combat;
using MedievalCombat.Feedback;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;

namespace MedievalCombat.Tests
{
    /// <summary>Blows show on the body they landed on, and only near the eye.</summary>
    public class WoundsTests
    {
        private readonly List<Object> _spawned = new List<Object>();

        [TearDown]
        public void TearDown()
        {
            foreach (Object o in _spawned)
            {
                Object.Destroy(o);
            }

            _spawned.Clear();
        }

        [UnityTest]
        public IEnumerator ABlow_LeavesAWound_SeenOnlyNearBy_UntilHeRisesAgain()
        {
            var eye = new GameObject("Eye") { tag = "MainCamera" };
            _spawned.Add(eye);
            eye.AddComponent<Camera>();
            var wounds = new GameObject("Wounds").AddComponent<Wounds>();
            _spawned.Add(wounds.gameObject);
            var man = new GameObject("Man");
            _spawned.Add(man);
            man.transform.position = new Vector3(0f, 0f, 3f);
            var health = man.AddComponent<Health>();
            var skin = new GameObject("Skin").AddComponent<SkinnedMeshRenderer>();
            skin.transform.SetParent(man.transform, false);
            skin.bones = new[] { skin.transform };
            int plain = skin.sharedMaterials.Length;
            yield return null;

            health.ApplyHit(new HitInfo(BodyZone.Torso, 40f, false, man.transform.position + Vector3.back * 0.1f, Vector3.right, 5f, null, null));
            yield return null;
            Assert.That(wounds.Count(man), Is.EqualTo(1));
            Assert.That(skin.sharedMaterials.Length, Is.EqualTo(plain + 1), "drawn over him");

            man.transform.position = new Vector3(0f, 0f, 50f);
            yield return null;
            Assert.That(skin.sharedMaterials.Length, Is.EqualTo(plain), "not far off");

            health.Revive();
            Assert.That(wounds.Count(man), Is.Zero, "whole again");
        }
    }
}
