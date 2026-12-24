using System.Collections;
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
    /// The animation studio scene: one fighter, animated and without a brain, who can wear every
    /// body, hold every weapon and shield, and play every move; walking stays in place, and he
    /// returns to his spot.
    /// </summary>
    public class AnimationStudioTests
    {
        private const string StudioPath = "Assets/_Project/Scenes/AnimationStudio.unity";

        private bool _loaded;
        private AnimationStudio _studio;
        private WeaponCatalog _weapons;
        private SoldierRoster _soldiers;

        private MeleeCombatant Fighter => _studio.Fighter;
        private SoldierBody Body => Fighter.GetComponent<SoldierBody>();
        private Mannequin Mannequin => Fighter.GetComponent<Mannequin>();

        [SetUp]
        public void SetUp() => TestClock.Fast();

        [UnityTearDown]
        public IEnumerator TearDown()
        {
            TestClock.Restore();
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
        public IEnumerator Studio_ShowsOneFighter_InEveryBody()
        {
            yield return Load();
            for (int look = 0; look < _soldiers.Count; look++)
            {
                yield return Show(look, 0, 0);
                Assert.That(Object.FindObjectsByType<MeleeCombatant>().Length, Is.EqualTo(1), "one fighter at a time");
                Assert.That(Body.LookIndex, Is.EqualTo(look), _soldiers.Name(look));
                Assert.That(Body.IsAnimated, Is.True, _soldiers.Name(look));
                Assert.That(Fighter.GetComponent<DuelistBrain>().enabled, Is.False);
            }
        }

        [UnityTest]
        public IEnumerator Studio_ArmsHim_WithEveryWeaponAndShield()
        {
            yield return Load();
            for (int i = 0; i < _weapons.Count; i++)
            {
                WeaponDefinition weapon = _weapons.Get(i);
                yield return Show(1, i, 0);
                Assert.That(Fighter.Weapon, Is.EqualTo(weapon));
                Assert.That(Fighter.ShieldActive, Is.False, weapon.name);
            }

            for (int number = 1; number <= _weapons.Shields.Count; number++)
            {
                yield return Show(1, 0, number);
                Assert.That(Fighter.Shield, Is.EqualTo(_weapons.Shield(number)));
                Assert.That(Fighter.ShieldActive, Is.True, _weapons.Shield(number).name);
            }
        }

        [UnityTest]
        public IEnumerator ChangingHisGear_GoesOnWithTheMove()
        {
            yield return Load();
            _studio.Play(AnimationStudio.MoveKind.Walk);
            yield return Show(5, 1, 2);
            Assert.That(_studio.CurrentMove, Is.EqualTo(AnimationStudio.MoveKind.Walk));
            Assert.That(Mannequin.TreadmillVelocity?.z, Is.GreaterThan(0f));

            _studio.Play(AnimationStudio.MoveKind.Swing, SwingDirection.Right);
            yield return Show(6, 0, 0);
            Assert.That(_studio.CurrentDirection, Is.EqualTo(SwingDirection.Right), "and with its direction");
            yield return new WaitForSeconds(0.5f);
            Assert.That(Fighter.IsAttacking, Is.True);
        }

        [UnityTest]
        public IEnumerator EveryMove_Plays_WhenHisGearAllowsIt()
        {
            yield return Load();
            int bow = 0;
            while (!_weapons.Get(bow).IsBow)
            {
                bow++;
            }

            yield return Show(0, 0, 1); // a sword and a shield
            Assert.That(_studio.CanPlay(AnimationStudio.MoveKind.Shot), Is.False, "nothing to shoot with");
            foreach ((AnimationStudio.MoveKind move, AttackKind kind) in new[]
                     {
                         (AnimationStudio.MoveKind.Swing, AttackKind.Swing), (AnimationStudio.MoveKind.AllSwings, AttackKind.Swing),
                         (AnimationStudio.MoveKind.Thrust, AttackKind.Thrust), (AnimationStudio.MoveKind.Bash, AttackKind.Bash),
                         (AnimationStudio.MoveKind.Kick, AttackKind.Kick),
                     })
            {
                Assert.That(_studio.CanPlay(move), Is.True, move.ToString());
                _studio.Play(move);
                yield return new WaitForSeconds(0.45f);
                Assert.That(Fighter.IsAttacking, Is.True, move.ToString());
                Assert.That(Fighter.CurrentAttack, Is.EqualTo(kind), move.ToString());
            }

            _studio.Play(AnimationStudio.MoveKind.Block);
            yield return new WaitForSeconds(0.6f);
            Assert.That(Fighter.IsBlocking, Is.True);

            yield return Show(0, bow, 0);
            Assert.That(_studio.CanPlay(AnimationStudio.MoveKind.Block), Is.False);
            Assert.That(_studio.CanPlay(AnimationStudio.MoveKind.Bash), Is.False);
            _studio.Play(AnimationStudio.MoveKind.Shot);
            yield return new WaitForSeconds(0.6f);
            Assert.That(Fighter.IsDrawing, Is.True);
        }

        [UnityTest]
        public IEnumerator Walking_PlaysInPlace()
        {
            yield return Load();
            _studio.Play(AnimationStudio.MoveKind.Walk);
            yield return new WaitForSeconds(1.2f);
            Assert.That(Body.Animator.GetFloat(SoldierAnimation.MoveZ), Is.EqualTo(1.6f).Within(0.2f), "walks");
            Assert.That(FromHome(), Is.LessThan(0.05f), "stays on his spot");

            _studio.Play(AnimationStudio.MoveKind.Idle);
            yield return new WaitForSeconds(0.8f);
            Assert.That(Body.Animator.GetFloat(SoldierAnimation.MoveZ), Is.EqualTo(0f).Within(0.1f), "stops walking");
        }

        [UnityTest]
        public IEnumerator Swing_PlaysWithEveryWeapon()
        {
            yield return Load();
            _studio.Play(AnimationStudio.MoveKind.Swing, SwingDirection.Left);
            for (int weapon = 0; weapon < _weapons.Count; weapon++)
            {
                yield return Show(2, weapon, 0);
                float shown = 0f;
                for (float waited = 0f; waited < 0.8f && shown <= 0.5f; waited += Time.deltaTime)
                {
                    yield return null;
                    if (Fighter.IsAttacking && Fighter.CurrentDirection == SwingDirection.Left)
                    {
                        // A whole-body swing plays on its own layer while the fighter stands still.
                        shown = Mathf.Max(shown, Body.Animator.GetLayerWeight(SoldierAnimation.UpperLayer), Body.Animator.GetLayerWeight(SoldierAnimation.WholeBodyLayer));
                    }
                }

                Assert.That(shown, Is.GreaterThan(0.5f), $"{_weapons.Get(weapon).DisplayName} swings to the left");
            }

            yield return Show(2, 0, 0);
            Assert.That(_studio.ClipLine(), Does.Contain("鏡像"), "a leftward swing plays the mirrored clip");
        }

        [UnityTest]
        public IEnumerator Knockdown_GetsUpAndReturnsToItsSpot()
        {
            yield return Load();
            _studio.Play(AnimationStudio.MoveKind.Knockdown);
            yield return new WaitForSeconds(0.8f);
            Assert.That(Mannequin.IsLimp, Is.True, "knocked down");

            // Down 1.4 s, up in 0.8 s, then back to the spot before the next blow.
            for (float waited = 0f; waited < 6f && (Mannequin.IsLimp || Mannequin.IsGettingUp); waited += Time.deltaTime)
            {
                yield return null;
            }

            yield return new WaitForSeconds(1.1f);
            Assert.That(FromHome(), Is.LessThan(0.05f), "back on his spot");

            _studio.Play(AnimationStudio.MoveKind.Idle);
            yield return new WaitForSeconds(0.6f);
            Assert.That(!Mannequin.IsLimp && Body.IsAnimated, Is.True, "standing and animated");
        }

        [UnityTest]
        public IEnumerator Death_RevivesForTheNextRound()
        {
            yield return Load();
            _studio.Play(AnimationStudio.MoveKind.Death);
            yield return new WaitForSeconds(0.5f);
            Assert.That(Fighter.IsDead, Is.True);
            yield return new WaitForSeconds(3.2f);
            Assert.That(Fighter.IsDead, Is.False, "revived after 3 s");
        }

        private float FromHome()
        {
            Vector3 off = Fighter.transform.position - _studio.Home;
            return new Vector2(off.x, off.z).magnitude;
        }

        private IEnumerator Show(int look, int weapon, int shield)
        {
            _studio.Show(new FighterPick { Look = look, Weapon = weapon, Shield = shield });
            for (int i = 0; i < 4; i++)
            {
                yield return null;
            }
        }

        private IEnumerator Load()
        {
#if UNITY_EDITOR
            _loaded = true;
            yield return UnityEditor.SceneManagement.EditorSceneManager.LoadSceneAsyncInPlayMode(StudioPath,
                new LoadSceneParameters(LoadSceneMode.Additive));
            yield return new WaitForSeconds(1f);
            _studio = Object.FindAnyObjectByType<AnimationStudio>();
            Assert.That(_studio, Is.Not.Null, "Missing the studio: run Medieval Combat > Build All Scenes");
            _weapons = UnityEditor.AssetDatabase.LoadAssetAtPath<WeaponCatalog>("Assets/_Project/Data/Weapons/WeaponCatalog.asset");
            _soldiers = UnityEditor.AssetDatabase.LoadAssetAtPath<SoldierRoster>("Assets/_Project/Data/SoldierRoster.asset");
#else
            Assert.Ignore("needs the editor to load scenes by path");
            yield break;
#endif
        }
    }
}
