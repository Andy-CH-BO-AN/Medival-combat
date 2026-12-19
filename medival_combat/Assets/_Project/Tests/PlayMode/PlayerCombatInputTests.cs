using System.Collections;
using System.IO;
using MedievalCombat.Characters;
using MedievalCombat.Combat;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.TestTools;

namespace MedievalCombat.Tests
{
    /// <summary>Mouse flick + click on the real Player prefab picks the swing direction.</summary>
    public sealed class PlayerCombatInputTests : InputTestFixture
    {
        private const string PlayerPrefabPath = "Assets/_Project/Prefabs/Player.prefab";
        private const string ActionsPath = "Assets/InputSystem_Actions.inputactions";

        private Mouse _mouse;
        private InputActionAsset _actions;
        private GameObject _player;
        private MeleeAttacker _attacker;
        private PlayerCombatInput _input;
        private int _previousTargetFrameRate;

        public override void Setup()
        {
            base.Setup();
            _previousTargetFrameRate = Application.targetFrameRate;
            Application.targetFrameRate = 60;
            InputSystem.AddDevice<Keyboard>();
            _mouse = InputSystem.AddDevice<Mouse>();
            _actions = InputActionAsset.FromJson(File.ReadAllText(ActionsPath));

#if UNITY_EDITOR
            var prefab = UnityEditor.AssetDatabase.LoadAssetAtPath<GameObject>(PlayerPrefabPath);
#else
            GameObject prefab = null;
#endif
            Assert.That(prefab, Is.Not.Null, $"Missing {PlayerPrefabPath}: run Medieval Combat > Build M0 Arena");

            // Floating with gravity does not matter here: only the swing state is checked.
            _player = Object.Instantiate(prefab, new Vector3(0f, 0.05f, 0f), Quaternion.identity);
            var reader = _player.GetComponent<PlayerInputReader>();
            reader.ManageCursor = false;
            reader.Bind(_actions);

            _attacker = _player.GetComponent<MeleeAttacker>();
            _input = _player.GetComponent<PlayerCombatInput>();
            _input.RequireLockedCursor = false;
            _input.Bind(_actions);
        }

        public override void TearDown()
        {
            Object.Destroy(_player);
            Object.Destroy(_actions);
            Application.targetFrameRate = _previousTargetFrameRate;
            base.TearDown();
        }

        [UnityTest]
        public IEnumerator FlickDownThenClick_SwingsOverhead()
        {
            yield return FlickAndClick(new Vector2(0f, -40f));
            Assert.That(_attacker.IsAttacking, Is.True);
            Assert.That(_attacker.CurrentDirection, Is.EqualTo(SwingDirection.Down));
        }

        [UnityTest]
        public IEnumerator FlickLeftThenClick_SwingsRightToLeft()
        {
            yield return FlickAndClick(new Vector2(-40f, 0f));
            Assert.That(_attacker.CurrentDirection, Is.EqualTo(SwingDirection.Left));
        }

        [UnityTest]
        public IEnumerator FlickUpRightThenClick_SwingsRisingDiagonal()
        {
            yield return FlickAndClick(new Vector2(30f, 30f));
            Assert.That(_attacker.CurrentDirection, Is.EqualTo(SwingDirection.UpRight));
        }

        [UnityTest]
        public IEnumerator ClickWithoutMovement_ReusesTheLastDirection()
        {
            yield return FlickAndClick(new Vector2(0f, -40f));
            yield return WaitUntilIdle();

            yield return new WaitForSeconds(0.3f); // the flick is now older than the direction window
            yield return Click();
            Assert.That(_attacker.IsAttacking, Is.True);
            Assert.That(_attacker.CurrentDirection, Is.EqualTo(SwingDirection.Down));
        }

        [UnityTest]
        public IEnumerator ClickWhileCursorIsFree_DoesNotSwing()
        {
            _input.RequireLockedCursor = true;
            Cursor.lockState = CursorLockMode.None;

            yield return Click();
            yield return null;
            Assert.That(_attacker.IsAttacking, Is.False);
        }

        private IEnumerator FlickAndClick(Vector2 delta)
        {
            Set(_mouse.delta, delta, queueEventOnly: true);
            yield return null;
            yield return Click();
        }

        private IEnumerator Click()
        {
            Press(_mouse.leftButton, queueEventOnly: true);
            yield return null;
            Release(_mouse.leftButton, queueEventOnly: true);
            yield return null;
        }

        private IEnumerator WaitUntilIdle()
        {
            float end = Time.time + 3f;
            while (_attacker.IsAttacking)
            {
                Assert.That(Time.time, Is.LessThan(end), "swing never finished");
                yield return null;
            }
        }
    }
}
