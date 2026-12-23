using System.Collections;
using System.Collections.Generic;
using MedievalCombat.Combat;
using MedievalCombat.Feedback;
using MedievalCombat.Mounts;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;

namespace MedievalCombat.Tests
{
    /// <summary>What a mount sounds like and throws up: hooves and paws as they come down, cries, its fall.</summary>
    public class MountFeedbackTests
    {
        private MountTestWorld _world;
        private readonly List<MountSteps.Step> _steps = new List<MountSteps.Step>();
        private readonly List<SoundId> _played = new List<SoundId>();
        private GameObject _app;

        [SetUp]
        public void SetUp()
        {
            _world = new MountTestWorld();
            MountSteps.Any += _steps.Add;
        }

        [TearDown]
        public void TearDown()
        {
            MountSteps.Any -= _steps.Add;
            _steps.Clear();
            _played.Clear();
            if (_app != null)
            {
                Object.Destroy(_app);
            }

            _world.Clear();
        }

        private void Listen()
        {
            Application.targetFrameRate = 60; // sounds last as long as they last: played faster, they would run out of voices
            _app = new GameObject("App");
            var audio = _app.AddComponent<CombatAudio>();
            audio.Library = MountTestWorld.Load<SoundLibrary>("Assets/_Project/Audio/SoundLibrary.asset");
            audio.Played += (id, _) => _played.Add(id);
        }

        /// <summary>Four feet, once each a stride, in every gait of every mount, and none while it stands.</summary>
        [UnityTest]
        public IEnumerator EveryFootIsHeardOnceAStride([NUnit.Framework.Range(1, 9)] int number)
        {
            Mount mount = _world.Mount(number, Vector3.zero);
            for (float t = 0f; t < 1.5f; t += Time.deltaTime)
            {
                yield return null;
            }

            Assert.That(_steps, Is.Empty, "standing");
            foreach (bool full in new[] { false, true })
            {
                float drive = full ? 1f : mount.Definition.Gaits[0].at / mount.Definition.CruiseSpeed; // a walk
                yield return MountTestWorld.Drive(mount, 3.5f, drive, 0f, full); // up to speed
                _steps.Clear();
                Animator animator = mount.Body.Animator;
                float from = animator.GetCurrentAnimatorStateInfo(0).normalizedTime;
                yield return MountTestWorld.Drive(mount, 3f, drive, 0f, full);
                float strides = animator.GetCurrentAnimatorStateInfo(0).normalizedTime - from;
                Debug.Log($"ZZ {mount.name} {mount.Motor.Speed:0.0} m/s: {_steps.Count} steps in {strides:0.0} strides");
                Assert.That(_steps.Count / strides, Is.EqualTo(4f).Within(0.8f), $"{mount.name} at {mount.Motor.Speed:0.0} m/s");
            }
        }

        [UnityTest]
        public IEnumerator HoovesAndPawsAreHeard_NotTheRidersFeet([Values(1, 3)] int number)
        {
            Listen();
            MeleeCombatant rider = _world.Fighter(Vector3.zero, 0f, mount: number);
            yield return null;
            yield return MountTestWorld.Drive(rider.Ride, 3f);
            Assert.That(_played.FindAll(id => id == (number == 1 ? SoundId.HoofDirt : SoundId.PawStep)).Count, Is.GreaterThan(8));
            Assert.That(_played, Has.None.EqualTo(SoundId.StepSand).And.None.EqualTo(SoundId.StepStone));
        }

        [UnityTest]
        public IEnumerator ItCriesWhenHurt_AndIsHeardToFall([Values(1, 3)] int number)
        {
            Listen();
            Mount mount = _world.Mount(number, Vector3.zero);
            for (int i = 0; i < 5; i++)
            {
                yield return null;
            }

            SoundId cry = number == 1 ? SoundId.Snort : SoundId.Hiss;
            mount.Health.ApplyHit(new HitInfo(BodyZone.Torso, 20f, false, Vector3.zero, Vector3.forward, 0f, null, null));
            Assert.That(_played, Is.EqualTo(new[] { cry }));
            mount.Health.ApplyHit(new HitInfo(BodyZone.Torso, 500f, false, Vector3.zero, Vector3.forward, 0f, null, null));
            for (float t = 0f; t < 1f; t += Time.deltaTime)
            {
                yield return null;
            }

            Assert.That(_played, Has.Member(SoundId.MountFall));
        }

        [UnityTest]
        public IEnumerator DustFliesAtAGallop_NotAtAWalk()
        {
            _app = new GameObject("App");
            var effects = _app.AddComponent<ImpactEffects>();
            effects.Library = MountTestWorld.Load<ImpactEffectLibrary>("Assets/_Project/Prefabs/Effects/ImpactEffects.asset");
            Mount mount = _world.Mount(1, Vector3.zero);
            yield return null;
            yield return MountTestWorld.Drive(mount, 2f, 0.3f, 0f, false);
            Assert.That(mount.Motor.Speed, Is.LessThan(5f));
            Assert.That(effects.PlayedCount, Is.Zero);
            yield return MountTestWorld.Drive(mount, 3f);
            Assert.That(effects.PlayedCount, Is.GreaterThan(10));
        }
    }
}
