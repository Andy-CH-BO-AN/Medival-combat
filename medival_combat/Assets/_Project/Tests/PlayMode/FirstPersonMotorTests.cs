using System.Collections;
using System.IO;
using MedievalCombat.Characters;
using MedievalCombat.Climbing;
using MedievalCombat.Combat;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.TestTools;

namespace MedievalCombat.Tests
{
    /// <summary>
    /// Drives the real Player prefab with virtual devices on a flat floor.
    /// The prefab is produced by M0ArenaBuilder (Medieval Combat > Build M0 Arena).
    /// </summary>
    public sealed class FirstPersonMotorTests : InputTestFixture
    {
        private const string PlayerPrefabPath = "Assets/_Project/Prefabs/Player.prefab";
        private const string ActionsPath = "Assets/InputSystem_Actions.inputactions";

        private Keyboard _keyboard;
        private Mouse _mouse;
        private InputActionAsset _actions;
        private GameObject _floor;
        private GameObject _player;
        private FirstPersonMotor _motor;
        private PlayerInputReader _reader;

        public override void Setup()
        {
            base.Setup();
            TestClock.Fast();
            _keyboard = InputSystem.AddDevice<Keyboard>();
            _mouse = InputSystem.AddDevice<Mouse>();
            _actions = InputActionAsset.FromJson(File.ReadAllText(ActionsPath));

            _floor = GameObject.CreatePrimitive(PrimitiveType.Cube);
            _floor.transform.localScale = new Vector3(200f, 1f, 200f);
            _floor.transform.position = new Vector3(0f, -0.5f, 0f);

#if UNITY_EDITOR
            var prefab = UnityEditor.AssetDatabase.LoadAssetAtPath<GameObject>(PlayerPrefabPath);
#else
            GameObject prefab = null;
#endif
            Assert.That(prefab, Is.Not.Null, $"Missing {PlayerPrefabPath}: run Medieval Combat > Build M0 Arena");

            _player = Object.Instantiate(prefab, new Vector3(0f, 0.05f, 0f), Quaternion.identity);
            _motor = _player.GetComponent<FirstPersonMotor>();
            _reader = _player.GetComponent<PlayerInputReader>();
            _reader.ManageCursor = false;
            _reader.Bind(_actions);
        }

        public override void TearDown()
        {
            Object.Destroy(_player);
            Object.Destroy(_floor);
            Object.Destroy(_actions);
            TestClock.Restore();
            base.TearDown();
        }

        [UnityTest]
        public IEnumerator HoldingW_WalksForwardAtWalkSpeed()
        {
            yield return SettleOnGround();
            Vector3 start = _player.transform.position;

            Press(_keyboard.wKey);
            float elapsed = 0f;
            while (elapsed < 1f)
            {
                yield return null;
                elapsed += Time.deltaTime;
            }
            Release(_keyboard.wKey);

            Vector3 moved = _player.transform.position - start;
            Assert.That(moved.z, Is.GreaterThan(_motor.WalkSpeed * elapsed * 0.8f), "too slow");
            Assert.That(moved.z, Is.LessThan(_motor.WalkSpeed * elapsed * 1.05f), "faster than walk speed");
            Assert.That(Mathf.Abs(moved.x), Is.LessThan(0.05f), "drifted sideways");
        }

        [UnityTest]
        public IEnumerator HoldingShiftAndW_Sprints()
        {
            yield return SettleOnGround();
            Vector3 start = _player.transform.position;

            Press(_keyboard.leftShiftKey);
            Press(_keyboard.wKey);
            float elapsed = 0f;
            bool sawSprint = false;
            while (elapsed < 1f)
            {
                yield return null;
                elapsed += Time.deltaTime;
                sawSprint |= _motor.IsSprinting;
            }
            Release(_keyboard.wKey);
            Release(_keyboard.leftShiftKey);

            float distance = (_player.transform.position - start).z;
            Assert.That(sawSprint, Is.True);
            Assert.That(distance, Is.GreaterThan(_motor.WalkSpeed * elapsed * 1.2f), "no faster than walking");
            Assert.That(distance, Is.LessThan(_motor.SprintSpeed * elapsed * 1.05f), "faster than sprint speed");
        }

        [UnityTest]
        public IEnumerator Space_JumpsAboutJumpHeightAndLands()
        {
            yield return SettleOnGround();
            float startY = _player.transform.position.y;

            // Queue only, so the press lands in the frame's own input update (WasPressedThisFrame).
            Press(_keyboard.spaceKey, queueEventOnly: true);
            yield return null;
            Release(_keyboard.spaceKey, queueEventOnly: true);

            float peak = startY;
            float elapsed = 0f;
            while (elapsed < 1.5f)
            {
                yield return null;
                elapsed += Time.deltaTime;
                peak = Mathf.Max(peak, _player.transform.position.y);
            }

            Assert.That(peak - startY, Is.InRange(0.9f, 1.3f), "jump height");
            Assert.That(_motor.IsGrounded, Is.True, "did not land");
            Assert.That(_player.transform.position.y, Is.EqualTo(startY).Within(0.05f), "landed at a different height");
        }

        /// <summary>A frame may be longer than the time a jump asked for stays good.</summary>
        [UnityTest]
        public IEnumerator WithFiveFramesASecond_SpaceStillJumps()
        {
            TestClock.Fast(5);
            yield return SettleOnGround();
            float startY = _player.transform.position.y;
            Press(_keyboard.spaceKey, queueEventOnly: true);
            yield return null;
            Release(_keyboard.spaceKey, queueEventOnly: true);
            float peak = startY;
            for (int i = 0; i < 4; i++)
            {
                yield return null;
                peak = Mathf.Max(peak, _player.transform.position.y);
            }

            Assert.That(peak - startY, Is.GreaterThan(0.6f), "well off the ground: at 60 frames a second it is 1.1 m");
        }

        /// <summary>In a crowd whoever stands still does without his controller (Thrift): nobody may walk through him for that.</summary>
        [UnityTest]
        public IEnumerator WhoHasTakenRoot_StillBarsTheWay()
        {
            yield return TakeRoot();
            var walker = new GameObject("Walker").AddComponent<CharacterController>();
            try
            {
                (walker.height, walker.radius, walker.center) = (1.8f, 0.3f, Vector3.up * 0.9f);
                walker.enabled = false;
                walker.transform.position = _player.transform.position + Vector3.back * 1.5f;
                walker.enabled = true;
                for (int i = 0; i < 40; i++)
                {
                    walker.Move(Vector3.forward * 0.1f);
                    yield return null;
                }

                Assert.That(_motor.IsRooted, Is.True, "he stood there all the time");
                Assert.That(_player.transform.position.z - walker.transform.position.z, Is.GreaterThan(0.5f), "the other one came to a stop before him");
            }
            finally
            {
                Object.Destroy(walker.gameObject);
            }
        }

        [UnityTest]
        public IEnumerator WhoHasTakenRoot_WalksWhenHeWantsTo_AndFallsWhenTheGroundGoes()
        {
            yield return TakeRoot();
            Vector3 start = _player.transform.position;
            Press(_keyboard.wKey);
            float end = Time.time + 1f;
            while (_player.transform.position.z < start.z + 0.5f)
            {
                Assert.That(Time.time, Is.LessThan(end), "he does not get away from where he stood");
                yield return null;
            }

            Release(_keyboard.wKey);
            yield return TakeRoot();
            _floor.SetActive(false);
            end = Time.time + 1.5f;
            while (_player.transform.position.y > start.y - 0.5f)
            {
                Assert.That(Time.time, Is.LessThan(end), "he hangs in the air");
                yield return null;
            }
        }

        /// <summary>Who is not seen in a crowd is put a step further instead of walking there: not through a wall for that.</summary>
        [UnityTest]
        public IEnumerator WhoWalksUnseen_GetsOn_AndStopsAtAWall()
        {
            yield return TakeRoot();
            _motor.Beat = new Beat { Every = 3 };
            Vector3 start = _player.transform.position;
            GameObject wall = GameObject.CreatePrimitive(PrimitiveType.Cube);
            try
            {
                wall.transform.localScale = new Vector3(6f, 3f, 0.2f);
                wall.transform.position = start + new Vector3(0f, 1.5f, 4f);
                Physics.SyncTransforms();
                Press(_keyboard.wKey);
                float end = Time.time + 1.8f, furthest = 0f;
                bool lightly = false;
                while (Time.time < end)
                {
                    float before = _player.transform.position.z;
                    yield return null;
                    float now = _player.transform.position.z;
                    lightly |= _motor.IsRooted && now > before + 0.01f;
                    furthest = Mathf.Max(furthest, now - start.z);
                }

                Assert.That(lightly, Is.True, "he went without his controller");
                Assert.That(furthest, Is.InRange(3.3f, 3.7f), "up to the wall and no further");
                Assert.That(_player.transform.position.y, Is.EqualTo(start.y).Within(0.05f), "on the ground");
            }
            finally
            {
                Object.Destroy(wall);
            }
        }

        private IEnumerator TakeRoot()
        {
            yield return SettleOnGround();
            (_motor.RestEvery, _motor.MayTakeRoot) = (0.2f, true);
            float end = Time.time + 3f;
            while (!_motor.IsRooted)
            {
                Assert.That(Time.time, Is.LessThan(end), "he stands still and does not take root");
                yield return null;
            }
        }

        [UnityTest]
        public IEnumerator MouseDelta_TurnsBodyAndPitchesCameraOnly()
        {
            yield return SettleOnGround();

            Set(_mouse.delta, new Vector2(100f, -50f), queueEventOnly: true);
            yield return null;

            Assert.That(_motor.Yaw, Is.GreaterThan(1f), "mouse right should turn right");
            Assert.That(_motor.Pitch, Is.GreaterThan(1f), "mouse down should look down");
            Assert.That(_motor.CameraAnchor.localEulerAngles.y, Is.EqualTo(0f).Within(0.01f), "anchor must not yaw on its own");
        }

        [UnityTest]
        public IEnumerator Pitch_IsClampedSoTheViewNeverFlips()
        {
            yield return SettleOnGround();
            _reader.enabled = false;

            _motor.AddLook(new Vector2(0f, 1000f));
            Assert.That(_motor.Pitch, Is.EqualTo(_motor.MinPitch).Within(0.001f));

            _motor.AddLook(new Vector2(0f, -5000f));
            Assert.That(_motor.Pitch, Is.EqualTo(_motor.MaxPitch).Within(0.001f));
        }

        [UnityTest]
        public IEnumerator MotorApi_MovesWithoutAnyInputDevice()
        {
            // The NPC brain will drive the same motor through this API.
            yield return SettleOnGround();
            _reader.enabled = false;
            Vector3 start = _player.transform.position;

            _motor.SetMoveInput(Vector2.right, sprint: false);
            float elapsed = 0f;
            while (elapsed < 0.5f)
            {
                yield return null;
                elapsed += Time.deltaTime;
            }

            Assert.That(_player.transform.position.x - start.x, Is.GreaterThan(1f));
        }

        [UnityTest]
        public IEnumerator E_TakesTheLadder_WAndSClimb_AndSpaceLetsGo()
        {
            var plan = new Ladder.Plan { Deck = 4f, Rail = 1.7f, Foot = 2.6f };
            Ladder ladder = Ladder.Raise(null, new Vector3(0f, 0f, plan.Foot + 0.4f), Quaternion.identity, plan);
            try
            {
                yield return SettleOnGround();
                var fighter = _player.GetComponent<MeleeCombatant>();
                Press(_keyboard.eKey, queueEventOnly: true);
                yield return null;
                yield return null;
                Release(_keyboard.eKey, queueEventOnly: true);
                yield return null;
                Assert.That(fighter.OnLadder, Is.EqualTo(ladder), $"E did not take the ladder from {_player.transform.position}, its foot is at {ladder.Foot}");

                float low = _player.transform.position.y;
                Press(_keyboard.wKey, queueEventOnly: true);
                yield return new WaitForSeconds(1.5f);
                Release(_keyboard.wKey, queueEventOnly: true);
                yield return null;
                float high = _player.transform.position.y;
                Assert.That(high, Is.GreaterThan(low + 0.5f), "W did not climb");

                Press(_keyboard.sKey, queueEventOnly: true);
                yield return new WaitForSeconds(0.5f);
                Release(_keyboard.sKey, queueEventOnly: true);
                yield return null;
                Assert.That(_player.transform.position.y, Is.LessThan(high - 0.1f), "S did not climb down");

                Press(_keyboard.spaceKey, queueEventOnly: true);
                yield return null;
                yield return null;
                Assert.That(fighter.OnLadder, Is.Null, "Space did not let go");
            }
            finally
            {
                Object.Destroy(ladder.gameObject);
            }
        }

        private IEnumerator SettleOnGround()
        {
            float waited = 0f;
            while (waited < 2f && !_motor.IsGrounded)
            {
                yield return null;
                waited += Time.deltaTime;
            }

            yield return null;
            Assert.That(_motor.IsGrounded, Is.True, "player never reached the floor");
        }
    }
}
