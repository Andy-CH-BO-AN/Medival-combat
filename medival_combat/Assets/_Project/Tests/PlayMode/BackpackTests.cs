using System;
using System.Collections;
using System.IO;
using MedievalCombat.Career;
using MedievalCombat.Characters;
using MedievalCombat.Combat;
using MedievalCombat.Jobs;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;
using Object = UnityEngine.Object;

namespace MedievalCombat.Tests
{
#if UNITY_EDITOR
    /// <summary>The pack on the ground: what he holds on to is eaten, what he is struck out of is not.</summary>
    public class BackpackTests
    {
        private string _folder;
        private GameObject _floor;
        private MeleeCombatant _player;
        private Backpack _pack;

        [SetUp]
        public void SetUp()
        {
            _folder = Path.Combine(Application.temporaryCachePath, "BackpackTests-" + Guid.NewGuid().ToString("N"));
            PlayerCareer.Current = new PlayerCareer(new CareerFile(Path.Combine(_folder, "career.json")));
            Nourishment.Forget();
            _floor = GameObject.CreatePrimitive(PrimitiveType.Plane);
            TestClock.Fast();
            GameObject go = Object.Instantiate(MountTestWorld.Load<GameObject>("Assets/_Project/Prefabs/Player.prefab"));
            _player = go.GetComponent<MeleeCombatant>();
            Backpack.GiveTo(_player);
            _pack = go.GetComponent<Backpack>();
            _pack.IsHeld = () => false;
        }

        [TearDown]
        public void TearDown()
        {
            TestClock.Restore();
            Object.Destroy(_player.gameObject);
            Object.Destroy(_floor);
            Nourishment.Forget();
            PlayerCareer.Current = null;
            if (Directory.Exists(_folder))
            {
                Directory.Delete(_folder, true);
            }
        }

        [UnityTest]
        public IEnumerator HeldToTheEnd_ItIsEaten_AndMendsHim_AndHisHandsAreFreeAgain()
        {
            yield return OpenAndLookAtTheBread();
            _player.Health.ApplyHit(Blow(0.5f)); // closes it
            Assert.That(_pack.IsOpen, Is.False, "nobody rummages in his pack while he is struck");
            yield return OpenAndLookAtTheBread();
            float hurt = _player.Health.Current;
            _pack.IsHeld = () => true;
            float end = Time.time + 6f;
            while (PlayerCareer.Current.InPack(Food.Bread) > 0)
            {
                Assert.That(Time.time, Is.LessThan(end), $"he never got it down (takes {_pack.Takes})");
                yield return null;
            }

            _pack.IsHeld = () => false;
            _pack.Close();
            end = Time.time + 3f;
            while (_player.Health.Current <= hurt || _player.AtWork != null || _player.CurrentPhase != MeleeCombatant.Phase.Idle)
            {
                Assert.That(Time.time, Is.LessThan(end), "it does him no good, or his hands are still full");
                yield return null;
            }

            Assert.That(_player.TryStartAttack(SwingDirection.Left), Is.True);
        }

        [UnityTest]
        public IEnumerator StruckWhileHeEats_HeStillHasTheBread_AndStandsUpright()
        {
            Transform eyes = _player.GetComponent<FirstPersonMotor>().CameraAnchor;
            float stood = eyes.localPosition.y;
            yield return OpenAndLookAtTheBread();
            Assert.That(eyes.localPosition.y, Is.LessThan(stood - 0.3f), "he crouches over it");
            _pack.IsHeld = () => true;
            float end = Time.time + 1.5f;
            while (_pack.Takes != Food.Bread)
            {
                Assert.That(Time.time, Is.LessThan(end), "he never took it");
                yield return null;
            }

            yield return new WaitForSeconds(0.8f); // the first bite
            _player.Health.ApplyHit(Blow(0.1f));
            Assert.That((_pack.IsOpen, PlayerCareer.Current.InPack(Food.Bread)), Is.EqualTo((false, 1)));
            _pack.IsHeld = () => false;
            end = Time.time + 1.5f;
            while (Mathf.Abs(eyes.localPosition.y - stood) > 0.01f)
            {
                Assert.That(Time.time, Is.LessThan(end), "he never stood up");
                yield return null;
            }
        }

        private HitInfo Blow(float share) => new HitInfo(BodyZone.Torso, _player.Health.Max * share, false, _player.transform.position + Vector3.up, Vector3.back, 1f, null, null);

        private IEnumerator OpenAndLookAtTheBread()
        {
            float end = Time.time + 4f;
            while (!_pack.TryOpen())
            {
                Assert.That(Time.time, Is.LessThan(end), "he cannot put his pack down");
                yield return null;
            }

            while (!_pack.IsReady)
            {
                Assert.That(Time.time, Is.LessThan(end), "it never opened");
                yield return null;
            }

            var motor = _player.GetComponent<FirstPersonMotor>();
            for (int i = 0; i < 10; i++) // his eyes are before his feet as he crouches, and go round with him: nearer each time
            {
                Vector3 way = _pack.PointOf(Food.Bread) - motor.CameraAnchor.position;
                float aside = Vector3.SignedAngle(_player.transform.forward, Vector3.ProjectOnPlane(way, Vector3.up), Vector3.up);
                motor.AddLook(new Vector2(aside, motor.Pitch - Mathf.Atan2(-way.y, new Vector2(way.x, way.z).magnitude) * Mathf.Rad2Deg));
                yield return null;
            }
        }
    }
#endif
}
