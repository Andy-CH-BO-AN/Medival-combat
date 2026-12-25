using System.Collections;
using System.IO;
using MedievalCombat.App;
using MedievalCombat.Characters;
using MedievalCombat.Combat;
using MedievalCombat.Feedback;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.Controls;
using UnityEngine.Rendering.Universal;
using UnityEngine.TestTools;

namespace MedievalCombat.Tests
{
    /// <summary>Mouse flick + click on the real Player prefab picks the swing direction.</summary>
    public sealed class PlayerCombatInputTests : InputTestFixture
    {
        private const string PlayerPrefabPath = "Assets/_Project/Prefabs/Player.prefab";
        private const string HintsKey = "MedievalCombat.HintsSeen";
        private const string ActionsPath = "Assets/InputSystem_Actions.inputactions";

        private Mouse _mouse;
        private Keyboard _keyboard;
        private InputActionAsset _actions;
        private GameObject _player;
        private MeleeCombatant _attacker;
        private PlayerCombatInput _input;
        private int _previousTargetFrameRate;
        private int _hints;

        public override void Setup()
        {
            base.Setup();
            _hints = PlayerPrefs.GetInt(HintsKey, 0); // what the player does here for the first time is written down
            // On the wall clock, not TestClock.Fast: the flick, scroll and block buffers count real time.
            _previousTargetFrameRate = Application.targetFrameRate;
            Application.targetFrameRate = 60;
            _keyboard = InputSystem.AddDevice<Keyboard>();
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

            _attacker = _player.GetComponent<MeleeCombatant>();
            _input = _player.GetComponent<PlayerCombatInput>();
            _input.RequireLockedCursor = false;
            _input.Bind(_actions);
        }

        public override void TearDown()
        {
            Object.Destroy(_player);
            Object.Destroy(_actions);
            Application.targetFrameRate = _previousTargetFrameRate;
            PlayerPrefs.SetInt(HintsKey, _hints);
            PlayerPrefs.Save();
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
        public IEnumerator PressingQ_Thrusts()
        {
            Press(_keyboard.qKey, queueEventOnly: true);
            yield return null;
            Release(_keyboard.qKey, queueEventOnly: true);
            yield return null;
            Assert.That(_attacker.IsAttacking, Is.True);
            Assert.That(_attacker.CurrentAttack, Is.EqualTo(AttackKind.Thrust));
        }

        [UnityTest]
        public IEnumerator MiddleClick_Thrusts()
        {
            Press(_mouse.middleButton, queueEventOnly: true);
            yield return null;
            Release(_mouse.middleButton, queueEventOnly: true);
            yield return null;
            Assert.That(_attacker.CurrentAttack, Is.EqualTo(AttackKind.Thrust));
            Assert.That(_attacker.IsAttacking, Is.True);
        }

        [UnityTest]
        public IEnumerator HoldingAttack_DrawsTheBow_AndLettingGoShoots([Values(false, true)] bool withQ)
        {
            EquipBow();
            ButtonControl button = withQ ? _keyboard.qKey : _mouse.leftButton;
            int shots = 0;
            _attacker.ShotFired += _ => shots++;
            Press(button, queueEventOnly: true);
            yield return new WaitForSeconds(_attacker.Weapon.DrawTime + 0.3f);
            Assert.That(_attacker.IsDrawing, Is.True);
            Assert.That(_attacker.Draw, Is.EqualTo(1f));
            Assert.That(_player.GetComponent<BowView>().Zoom, Is.LessThan(0.9f), "the view narrows");
            Assert.That(_player.GetComponent<FirstPersonMotor>().SpeedScale, Is.LessThan(1f), "and it walks slowly");
            Release(button, queueEventOnly: true);
            yield return null;
            yield return null;
            Assert.That(shots, Is.EqualTo(1));
        }

        [UnityTest]
        public IEnumerator RightClick_LetsTheBowDown_WithoutShooting()
        {
            EquipBow();
            int shots = 0;
            _attacker.ShotFired += _ => shots++;
            Press(_mouse.leftButton, queueEventOnly: true);
            yield return new WaitForSeconds(_attacker.Weapon.DrawTime + 0.1f);
            Press(_mouse.rightButton, queueEventOnly: true);
            yield return null;
            yield return null;
            Assert.That(_attacker.IsDrawing, Is.False);
            yield return new WaitForSeconds(0.2f);
            Assert.That(_attacker.IsDrawing, Is.False, "the held button does not draw it again");
            Release(_mouse.leftButton, queueEventOnly: true);
            yield return null;
            Release(_mouse.rightButton, queueEventOnly: true);
            yield return null;
            Assert.That(shots, Is.EqualTo(0));
        }

        [UnityTest]
        public IEnumerator Shift_WithTheBowDrawn_ClosesTheViewIn_AndLettingItDownPutsEverythingBack()
        {
            EquipBow();
            var view = _player.GetComponent<BowView>();
            var reader = _player.GetComponent<PlayerInputReader>();
            float picture = UniversalRenderPipeline.asset.renderScale;
            Press(_mouse.leftButton, queueEventOnly: true);
            yield return Until(() => _attacker.HeldAtFullDraw > 0.1f, _attacker.Weapon.DrawTime + 1f, "the bow is drawn");
            float drawn = view.Zoom;
            Press(_keyboard.leftShiftKey, queueEventOnly: true);
            yield return Until(() => view.Zoom < drawn * 0.7f, 1f, "the view closes in much further than drawing alone does");
            Assert.That(_attacker.IsDrawing, Is.True, "it is still drawn");
            Assert.That(reader.LookScale, Is.LessThan(drawn), "the look slows with it");
            Assert.That(FarSight.IsOpen, Is.True, "what is far is drawn finely");

            Press(_mouse.rightButton, queueEventOnly: true); // Shift is held all the while
            yield return Until(() => view.Zoom > 0.98f && reader.LookScale > 0.98f, 2f, "the usual view is back");
            Assert.That(_attacker.IsDrawing, Is.False);
            Assert.That(FarSight.IsOpen, Is.False);
            Assert.That(UniversalRenderPipeline.asset.renderScale, Is.EqualTo(picture));
        }

        private static IEnumerator Until(System.Func<bool> happens, float seconds, string what)
        {
            float end = Time.time + seconds;
            while (!happens())
            {
                Assert.That(Time.time, Is.LessThan(end), "still waiting: " + what);
                yield return null;
            }
        }

        private void EquipBow()
        {
            WeaponDefinition bow = System.Array.Find(_input.Loadout, w => w.IsBow);
            Assert.That(bow, Is.Not.Null, "the player carries a bow");
            _attacker.Equip(bow);
        }

        [UnityTest]
        public IEnumerator ScrollingDown_TakesTheSpear_ThenF_SwitchesToTwoHands()
        {
            Assert.That(_input.Loadout.Length, Is.GreaterThanOrEqualTo(2), "the player carries a loadout");
            WeaponDefinition sword = _attacker.Weapon;
            yield return Scroll(-1f);
            Assert.That(_attacker.CurrentPhase, Is.EqualTo(MeleeCombatant.Phase.ChangingWeapon));
            Assert.That(_attacker.Weapon, Is.Not.EqualTo(sword));
            Assert.That(_attacker.Weapon.AlternateGrip, Is.Not.Null, "the spear can be held two ways");
            Assert.That(_attacker.Weapon.IsTwoHanded, Is.False);
            yield return new WaitForSeconds(_attacker.WeaponChangeTime + 0.1f);

            yield return Tap(_keyboard.fKey);
            Assert.That(_attacker.CurrentPhase, Is.EqualTo(MeleeCombatant.Phase.ChangingWeapon));
            Assert.That(_attacker.Weapon.IsTwoHanded, Is.True);
            yield return new WaitForSeconds(_attacker.Weapon.GripSwitchTime + 0.4f);

            yield return Scroll(1f);
            Assert.That(_attacker.Weapon, Is.EqualTo(sword), "scrolling steps back to the sword from either grip");
        }

        [UnityTest]
        public IEnumerator PressingR_WithAShield_Bashes()
        {
            yield return Tap(_keyboard.rKey);
            Assert.That(_attacker.CurrentPhase, Is.EqualTo(MeleeCombatant.Phase.Idle), "no shield, no bash");

#if UNITY_EDITOR
            var shield = UnityEditor.AssetDatabase.LoadAssetAtPath<ShieldDefinition>("Assets/_Project/Data/Weapons/S_Shield.asset");
#else
            ShieldDefinition shield = null;
#endif
            Assert.That(_attacker.SetShield(shield), Is.True);
            yield return Tap(_keyboard.rKey);
            Assert.That(_attacker.CurrentAttack, Is.EqualTo(AttackKind.Bash));
            Assert.That(_attacker.CurrentPhase, Is.Not.EqualTo(MeleeCombatant.Phase.Idle));
        }

        [UnityTest]
        public IEnumerator TrackpadScrolling_AddsUp_ToOneChange()
        {
            WeaponDefinition sword = _attacker.Weapon;
            for (int i = 0; i < 3; i++)
            {
                yield return Scroll(-0.2f);
            }

            Assert.That(_attacker.Weapon, Is.EqualTo(sword), "a little two-finger movement does not change weapon");
            for (int i = 0; i < 4; i++)
            {
                yield return Scroll(-0.2f);
            }

            Assert.That(_attacker.Weapon, Is.Not.EqualTo(sword), "a longer swipe does");
            WeaponDefinition spear = _attacker.Weapon;
            for (int i = 0; i < 6; i++)
            {
                yield return Scroll(-0.4f);
            }

            Assert.That(_attacker.Weapon, Is.EqualTo(spear), "one swipe is one change");
        }

        [UnityTest]
        public IEnumerator ScrollingWhileBlocking_DoesNotChangeWeapon()
        {
            WeaponDefinition sword = _attacker.Weapon;
            Press(_mouse.rightButton, queueEventOnly: true);
            yield return null;
            yield return null;
            Assert.That(_attacker.IsBlocking, Is.True);

            yield return Scroll(-2f);
            Assert.That(_attacker.Weapon, Is.EqualTo(sword), "two fingers resting for a two-finger click");
            Release(_mouse.rightButton, queueEventOnly: true);
            yield return null;
        }

        [UnityTest]
        public IEnumerator Scrolling_InTheMiddleOfASwing_ChangesWeapon()
        {
            yield return FlickAndClick(new Vector2(0f, -40f));
            Assert.That(_attacker.IsAttacking, Is.True);
            WeaponDefinition sword = _attacker.Weapon;

            yield return Scroll(-1f);
            Assert.That(_attacker.Weapon, Is.Not.EqualTo(sword));
            Assert.That(_attacker.IsAttacking, Is.False, "the swing was dropped");
        }

        private IEnumerator Scroll(float y)
        {
            Set(_mouse.scroll, new Vector2(0f, y), queueEventOnly: true);
            yield return null;
            yield return null;
        }

        private IEnumerator Tap(UnityEngine.InputSystem.Controls.KeyControl key)
        {
            Press(key, queueEventOnly: true);
            yield return null;
            Release(key, queueEventOnly: true);
            yield return null;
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

        [UnityTest]
        public IEnumerator HoldingRightMouse_Blocks_ReleasingLowersTheGuard()
        {
            Press(_mouse.rightButton, queueEventOnly: true);
            yield return null;
            yield return null;
            Assert.That(_attacker.IsBlocking, Is.True);

            Release(_mouse.rightButton, queueEventOnly: true);
            yield return null;
            yield return null;
            Assert.That(_attacker.IsBlocking, Is.False);
        }

        [UnityTest]
        public IEnumerator Clicking_WhileBlocking_AttacksOutOfTheBlock()
        {
            Press(_mouse.rightButton, queueEventOnly: true);
            yield return null;
            yield return null;
            Assert.That(_attacker.IsBlocking, Is.True);

            yield return FlickAndClick(new Vector2(0f, -40f));
            Assert.That(_attacker.CurrentPhase, Is.EqualTo(MeleeCombatant.Phase.Windup));
            Release(_mouse.rightButton, queueEventOnly: true);
            yield return null;
        }

        [UnityTest]
        public IEnumerator Death_LocksControls_ThenRespawnsAtFullHealth()
        {
            var health = _player.GetComponent<Health>();
            var vitals = _player.GetComponent<PlayerVitals>();
            vitals.RespawnDelay = 0.3f;
            yield return null; // Start() records the spawn point
            Vector3 spawn = _player.transform.position;

            health.ApplyHit(new HitInfo(BodyZone.Head, float.PositiveInfinity, true, spawn, Vector3.forward, 10f, null, null));
            Assert.That(health.IsDead, Is.True);
            Assert.That(_input.Suppressed, Is.True);

            yield return FlickAndClick(new Vector2(0f, -40f));
            Assert.That(_attacker.IsAttacking, Is.False, "dead players cannot swing");

            // Knocked away while dead; respawn brings the player back. (No floor here: compare XZ.)
            _player.GetComponent<FirstPersonMotor>().Teleport(new Vector3(5f, 0f, 5f), 0f);
            yield return new WaitForSeconds(0.5f);
            Assert.That(health.IsDead, Is.False);
            Assert.That(health.Current, Is.EqualTo(health.Max));
            Assert.That(_input.Suppressed, Is.False);
            Vector3 offset = _player.transform.position - spawn;
            Assert.That(new Vector2(offset.x, offset.z).magnitude, Is.LessThan(0.05f));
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
