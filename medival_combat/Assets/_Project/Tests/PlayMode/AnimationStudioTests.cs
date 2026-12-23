using System.Collections;
using System.Linq;
using MedievalCombat.AI;
using MedievalCombat.App;
using MedievalCombat.Combat;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;

namespace MedievalCombat.Tests
{
    /// <summary>
    /// The animation studio scene: a row per soldier look and a column per weapon (and per
    /// one-handed weapon with the shield), every fighter animated and without a brain; a move
    /// picked plays on all of them, walking stays in place, and fighters return to their spots.
    /// </summary>
    public class AnimationStudioTests
    {
        private const string StudioPath = "Assets/_Project/Scenes/AnimationStudio.unity";

        private bool _loaded;

        [UnityTearDown]
        public IEnumerator TearDown()
        {
            GamePause.Reset();
            if (_loaded)
            {
                Scene scene = SceneManager.GetSceneByPath(StudioPath);
                if (scene.isLoaded)
                {
                    yield return SceneManager.UnloadSceneAsync(scene);
                }

                _loaded = false;
            }
        }

        [UnityTest]
        public IEnumerator Studio_ShowsEveryLookWithEveryWeapon()
        {
            AnimationStudio studio = null;
            yield return Load(s => studio = s);

            var catalog = UnityEditor.AssetDatabase.LoadAssetAtPath<WeaponCatalog>("Assets/_Project/Data/Weapons/WeaponCatalog.asset");
            int withShield = catalog.Weapons.Count(w => !w.IsTwoHanded && !w.IsBareHanded);
            Assert.That(studio.Columns, Is.EqualTo(catalog.Count + withShield));
            Assert.That(studio.Slots.Count, Is.EqualTo(AnimationStudio.RowsAtOnce * studio.Columns), "the first rows of soldiers");

            foreach (AnimationStudio.Slot slot in studio.Slots)
            {
                Assert.That(slot.Fighter.GetComponent<DuelistBrain>().enabled, Is.False, slot.Label);
                Assert.That(slot.Fighter.GetComponent<SoldierBody>().LookIndex, Is.EqualTo(slot.Look), slot.Label);
                Assert.That(slot.Fighter.GetComponent<SoldierBody>().IsAnimated, Is.True, slot.Label);
                Assert.That(slot.Label, Does.StartWith(slot.Fighter.Weapon.DisplayName));
                Assert.That(slot.Fighter.ShieldActive, Is.EqualTo(slot.Label.Contains("＋")), slot.Label);
            }

            // Every weapon of the menu is there, alone and (one-handed) with the shield.
            foreach (WeaponDefinition weapon in catalog.Weapons)
            {
                Assert.That(studio.Slots.Any(s => s.Fighter.Weapon == weapon && !s.Fighter.ShieldActive), Is.True, weapon.name);
            }
        }

        [UnityTest]
        public IEnumerator PickingAnySoldier_BringsItsRowOntoTheFloor()
        {
            AnimationStudio studio = null;
            yield return Load(s => studio = s);

            var roster = UnityEditor.AssetDatabase.LoadAssetAtPath<SoldierRoster>("Assets/_Project/Data/SoldierRoster.asset");
            studio.Play(AnimationStudio.MoveKind.Walk);
            foreach (int look in new[] { roster.Count - 1, 6, 0 })
            {
                studio.ShowLook(look);
                for (int i = 0; i < 5; i++)
                {
                    yield return null;
                }

                AnimationStudio.Slot[] row = studio.Slots.Where(s => s.Look == look).ToArray();
                Assert.That(row.Length, Is.EqualTo(studio.Columns), roster.Name(look));
                Assert.That(row.All(s => s.Fighter.gameObject.activeSelf && s.Fighter.GetComponent<SoldierBody>().LookIndex == look
                    && s.Fighter.GetComponent<SoldierBody>().IsAnimated), Is.True, roster.Name(look));
                Assert.That(row.All(s => s.Mannequin.TreadmillVelocity?.z > 0f), Is.True, "the move goes on");
                Assert.That(Object.FindObjectsByType<MeleeCombatant>().Length, Is.LessThanOrEqualTo(AnimationStudio.RowsAtOnce * studio.Columns), "the old rows are gone");
            }
        }

        [UnityTest]
        public IEnumerator Walking_PlaysInPlace()
        {
            AnimationStudio studio = null;
            yield return Load(s => studio = s);

            studio.Play(AnimationStudio.MoveKind.Walk);
            yield return new WaitForSeconds(1.2f);
            foreach (AnimationStudio.Slot slot in studio.Slots.Take(10))
            {
                Animator animator = slot.Fighter.GetComponent<SoldierBody>().Animator;
                Assert.That(animator.GetFloat(SoldierAnimation.MoveZ), Is.EqualTo(1.6f).Within(0.2f), slot.Label + " walks");
                Vector3 at = slot.Fighter.transform.position;
                Assert.That(new Vector2(at.x - slot.Home.x, at.z - slot.Home.z).magnitude, Is.LessThan(0.05f), slot.Label + " stays on its spot");
            }

            studio.Play(AnimationStudio.MoveKind.Idle);
            yield return new WaitForSeconds(0.8f);
            Animator first = studio.Slots[0].Fighter.GetComponent<SoldierBody>().Animator;
            Assert.That(first.GetFloat(SoldierAnimation.MoveZ), Is.EqualTo(0f).Within(0.1f), "stops walking");
        }

        [UnityTest]
        public IEnumerator Swing_PlaysOnEveryShownFighter()
        {
            AnimationStudio studio = null;
            yield return Load(s => studio = s);

            studio.ShowLook(2);
            Assert.That(studio.Slots.Where(s => s.Look != 2).All(s => !s.Fighter.gameObject.activeSelf), Is.True, "other rows hidden");
            studio.Play(AnimationStudio.MoveKind.Swing, SwingDirection.Left);
            AnimationStudio.Slot[] row = studio.Slots.Where(s => s.Look == 2).ToArray();
            var shown = new float[row.Length];
            for (float waited = 0f; waited < 0.6f; waited += Time.deltaTime)
            {
                yield return null;
                for (int i = 0; i < row.Length; i++)
                {
                    if (row[i].Fighter.IsAttacking && row[i].Fighter.CurrentDirection == SwingDirection.Left)
                    {
                        // A whole-body swing plays on its own layer while the fighter stands still.
                        Animator animator = row[i].Fighter.GetComponent<SoldierBody>().Animator;
                        shown[i] = Mathf.Max(shown[i], animator.GetLayerWeight(SoldierAnimation.UpperLayer), animator.GetLayerWeight(SoldierAnimation.WholeBodyLayer));
                    }
                }
            }

            for (int i = 0; i < row.Length; i++)
            {
                Assert.That(shown[i], Is.GreaterThan(0.5f), $"{row[i].Label} swings to the left");
            }

            AnimationStudio.Slot sword = studio.Slots.First(s => s.Look == 2 && !s.Fighter.Weapon.IsTwoHanded && !s.Fighter.Weapon.IsBareHanded);
            Assert.That(studio.ClipLine(sword), Does.Contain("鏡像"), "a leftward swing plays the mirrored clip");
        }

        [UnityTest]
        public IEnumerator Knockdown_GetsUpAndReturnsToItsSpot()
        {
            AnimationStudio studio = null;
            yield return Load(s => studio = s);

            studio.ShowLook(0);
            studio.Play(AnimationStudio.MoveKind.Knockdown);
            yield return new WaitForSeconds(0.8f);
            AnimationStudio.Slot[] row = studio.Slots.Where(s => s.Look == 0).ToArray();
            Assert.That(row.All(s => s.Mannequin.IsLimp), Is.True, "knocked down");

            // Down 1.4 s, up in 0.8 s, then back to the spot before the next blow.
            for (float waited = 0f; waited < 6f && row.Any(s => s.Mannequin.IsLimp || s.Mannequin.IsGettingUp); waited += Time.deltaTime)
            {
                yield return null;
            }

            yield return new WaitForSeconds(1.1f);
            foreach (AnimationStudio.Slot slot in row)
            {
                Vector3 at = slot.Fighter.transform.position;
                Assert.That(new Vector2(at.x - slot.Home.x, at.z - slot.Home.z).magnitude, Is.LessThan(0.05f), slot.Label + " back on its spot");
            }

            studio.Play(AnimationStudio.MoveKind.Idle);
            yield return new WaitForSeconds(0.6f);
            Assert.That(row.All(s => !s.Mannequin.IsLimp && s.Fighter.GetComponent<SoldierBody>().IsAnimated), Is.True, "standing and animated");
        }

        [UnityTest]
        public IEnumerator Death_RevivesForTheNextRound()
        {
            AnimationStudio studio = null;
            yield return Load(s => studio = s);

            studio.ShowLook(1);
            studio.Play(AnimationStudio.MoveKind.Death);
            yield return new WaitForSeconds(0.5f);
            AnimationStudio.Slot[] row = studio.Slots.Where(s => s.Look == 1).ToArray();
            Assert.That(row.All(s => s.Fighter.IsDead), Is.True);
            yield return new WaitForSeconds(3.2f);
            Assert.That(row.All(s => !s.Fighter.IsDead), Is.True, "revived after 3 s");
        }

        private IEnumerator Load(System.Action<AnimationStudio> got)
        {
#if UNITY_EDITOR
            _loaded = true;
            yield return UnityEditor.SceneManagement.EditorSceneManager.LoadSceneAsyncInPlayMode(StudioPath,
                new LoadSceneParameters(LoadSceneMode.Additive));
            yield return new WaitForSeconds(1f);
            var studio = Object.FindAnyObjectByType<AnimationStudio>();
            Assert.That(studio, Is.Not.Null, "Missing the studio: run Medieval Combat > Build All Scenes");
            got(studio);
#else
            Assert.Ignore("needs the editor to load scenes by path");
            yield break;
#endif
        }
    }
}
