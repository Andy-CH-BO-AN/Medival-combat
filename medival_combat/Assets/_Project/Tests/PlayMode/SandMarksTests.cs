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
    /// <summary>Blood and footprints on the sand: only on sand, only for flesh, never more than the pool.</summary>
    public class SandMarksTests
    {
        private const string SwordPath = "Assets/_Project/Data/Weapons/W_ArmingSword.asset";

        private readonly List<Object> _spawned = new List<Object>();
        private SandMarks _marks;
        private bool _bloodWas;

        /// <summary>The marks look for new fighters once a second; this is long enough to be noticed.</summary>
        private const float NoticeSeconds = 1.1f;

        [SetUp]
        public void SetUp()
        {
            TestClock.Fast();
            _bloodWas = EffectSettings.Blood;
            EffectSettings.Blood = true;
            // Sand from x = -10 to 10, stone from 10 to 30; both tops at y = 0.
            GameObject sand = GameObject.CreatePrimitive(PrimitiveType.Cube);
            sand.transform.position = new Vector3(0f, -0.5f, 0f);
            sand.transform.localScale = new Vector3(20f, 1f, 20f);
            sand.AddComponent<Surface>().Kind = SurfaceKind.Dirt;
            _spawned.Add(sand);
            GameObject stone = GameObject.CreatePrimitive(PrimitiveType.Cube);
            stone.transform.position = new Vector3(20f, -0.5f, 0f);
            stone.transform.localScale = new Vector3(20f, 1f, 20f);
            _spawned.Add(stone);
            Physics.SyncTransforms(); // or the rays may find the ground where it was made, not where it was put

            var lit = Shader.Find("Universal Render Pipeline/Lit");
            var blood = new Material(lit);
            var footprint = new Material(lit);
            _spawned.Add(blood);
            _spawned.Add(footprint);
            var go = new GameObject("Marks");
            _spawned.Add(go);
            _marks = go.AddComponent<SandMarks>();
            _marks.Configure(blood, footprint, 3, 4);
        }

        [TearDown]
        public void TearDown()
        {
            TestClock.Restore();
            EffectSettings.Blood = _bloodWas;
            foreach (Object o in _spawned)
            {
                Object.Destroy(o);
            }

            _spawned.Clear();
        }

        [UnityTest]
        public IEnumerator Cuts_LeaveBloodOnSand_OnlyForFlesh_AndRecycleTheOldest()
        {
            HitZone flesh = Zone(SurfaceKind.Flesh), metal = Zone(SurfaceKind.Metal);
            yield return null;

            _marks.Bleed(Hit(new Vector3(0f, 1.3f, 0f)), flesh);
            Assert.That(_marks.BloodCount, Is.EqualTo(1));
            Transform mark = GameObject.Find("SandMarks").transform.GetChild(0);
            Assert.That(mark.position.y, Is.InRange(0.001f, 0.02f), "lying just above the sand");
            Assert.That(mark.position.z, Is.GreaterThan(0.1f), "thrown along the blow");

            _marks.Bleed(Hit(new Vector3(0f, 1.3f, 0f)), metal);
            Assert.That(_marks.BloodCount, Is.EqualTo(1), "armour does not bleed");
            _marks.Bleed(Hit(new Vector3(20f, 1.3f, 0f)), flesh);
            Assert.That(_marks.BloodCount, Is.EqualTo(1), "stone takes no marks");
            _marks.Blood = false;
            _marks.Bleed(Hit(new Vector3(1f, 1.3f, 0f)), flesh);
            Assert.That(_marks.BloodCount, Is.EqualTo(1), "a bloodless fight");
            _marks.Blood = true;

            for (int i = 0; i < 5; i++)
            {
                _marks.Bleed(Hit(new Vector3(i - 2f, 1.3f, -3f)), flesh);
            }

            Assert.That(_marks.BloodCount, Is.EqualTo(3), "the pool holds three");
            Assert.That(GameObject.Find("SandMarks").transform.childCount, Is.EqualTo(3), "old marks are reused, not stacked");
        }

        [UnityTest]
        public IEnumerator BloodSwitchedOff_ClearsTheSand_AndKeepsItClean()
        {
            HitZone flesh = Zone(SurfaceKind.Flesh);
            yield return null;
            _marks.Bleed(Hit(new Vector3(0f, 1.3f, 0f)), flesh);
            _marks.Bleed(Hit(new Vector3(1f, 1.3f, 0f)), flesh);
            Transform root = GameObject.Find("SandMarks").transform;
            Assert.That(root.childCount, Is.EqualTo(2));

            EffectSettings.Blood = false;
            Assert.That(_marks.BloodCount, Is.Zero);
            yield return null; // Destroy waits for the end of the frame
            Assert.That(root.childCount, Is.Zero, "the blood lying there is gone");
            _marks.Bleed(Hit(new Vector3(0f, 1.3f, 0f)), flesh);
            Assert.That(_marks.BloodCount, Is.Zero);

            EffectSettings.Blood = true;
            _marks.Bleed(Hit(new Vector3(0f, 1.3f, 0f)), flesh);
            Assert.That(_marks.BloodCount, Is.EqualTo(1), "back on");
        }

        [UnityTest]
        public IEnumerator Walking_LeavesAlternatingFootprints_OnSandOnly()
        {
            MeleeCombatant walker = Fighter(new Vector3(0f, 0f, -6f));
            yield return new WaitForSeconds(NoticeSeconds);

            for (int i = 0; i < 15; i++)
            {
                walker.transform.position += new Vector3(0f, 0f, 0.3f);
                yield return null;
            }

            Assert.That(_marks.FootprintCount, Is.EqualTo(4), "a step every 0.75 m, capped at the pool of four");
            Transform[] prints = GameObject.Find("SandMarks").GetComponentsInChildren<Transform>()
                .Where(t => t.name == "Footprint").ToArray();
            Assert.That(prints.Length, Is.EqualTo(4));
            Assert.That(prints.Count(p => p.position.x < 0f), Is.EqualTo(2), "left and right feet alternate");
            foreach (Transform print in prints)
            {
                Assert.That(Vector3.Dot(print.forward, Vector3.forward), Is.GreaterThan(0.99f), "pointing the way the walker faces");
                Assert.That(print.position.y, Is.InRange(0.001f, 0.02f));
            }

            // Walking on stone leaves nothing.
            walker.transform.position = new Vector3(20f, 0f, -6f);
            yield return null;
            int before = _marks.FootprintCount;
            Vector3[] placed = prints.Select(p => p.position).ToArray();
            for (int i = 0; i < 15; i++)
            {
                walker.transform.position += new Vector3(0f, 0f, 0.3f);
                yield return null;
            }

            Assert.That(_marks.FootprintCount, Is.EqualTo(before));
            Assert.That(prints.Select(p => p.position), Is.EqualTo(placed), "no print moved onto the stone");
        }

        private HitZone Zone(SurfaceKind surface)
        {
            var go = new GameObject(surface.ToString());
            _spawned.Add(go);
            go.AddComponent<BoxCollider>().isTrigger = true;
            var zone = go.AddComponent<HitZone>();
            zone.Configure(BodyZone.Torso, surface);
            return zone;
        }

        private static HitInfo Hit(Vector3 point) =>
            new HitInfo(BodyZone.Torso, 20f, false, point, Vector3.forward, 5f, null, null);

        private MeleeCombatant Fighter(Vector3 feet)
        {
            var go = new GameObject("Walker");
            _spawned.Add(go);
            go.transform.position = feet;
            var eye = new GameObject("Eye").transform;
            eye.SetParent(go.transform, false);
            eye.localPosition = new Vector3(0f, 1.42f, 0f);
            go.AddComponent<Health>();
            go.AddComponent<Stamina>();
            var combatant = go.AddComponent<MeleeCombatant>();
            combatant.Configure(LoadSword(), eye);
            return combatant;
        }

        private static WeaponDefinition LoadSword()
        {
#if UNITY_EDITOR
            var sword = UnityEditor.AssetDatabase.LoadAssetAtPath<WeaponDefinition>(SwordPath);
            Assert.That(sword, Is.Not.Null, $"missing {SwordPath}");
            return sword;
#else
            Assert.Ignore("needs the editor asset database");
            return null;
#endif
        }
    }
}
