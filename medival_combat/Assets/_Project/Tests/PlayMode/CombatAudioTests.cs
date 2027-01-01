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
    /// <summary>The fight's sounds: right sound for the event, silence when a clip is missing, capped voices.</summary>
    public class CombatAudioTests
    {
        private const string SwordPath = "Assets/_Project/Data/Weapons/W_ArmingSword.asset";

        private readonly List<Object> _spawned = new List<Object>();
        private readonly List<SoundId> _played = new List<SoundId>();
        private CombatAudio _audio;
        private int _previousFrameRate;

        /// <summary>The audio looks for new fighters once a second; this is long enough to be noticed.</summary>
        private const float NoticeSeconds = 1.1f;

        [SetUp]
        public void SetUp()
        {
            // On the wall clock, not TestClock.Fast: the voices these tests count play in real time.
            _previousFrameRate = Application.targetFrameRate;
            Application.targetFrameRate = 60;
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

            var go = new GameObject("Audio");
            _spawned.Add(go);
            _audio = go.AddComponent<CombatAudio>();
            _audio.Played += (id, _) => _played.Add(id);
        }

        [TearDown]
        public void TearDown()
        {
            foreach (Object o in _spawned)
            {
                Object.Destroy(o);
            }

            _spawned.Clear();
            _played.Clear();
            Application.targetFrameRate = _previousFrameRate;
        }

        [UnityTest]
        public IEnumerator MissingClips_PlayNothing_AndRaiseNoErrors()
        {
            Assert.That(_audio.Play(SoundId.HitFlesh, Vector3.zero), Is.False, "no library");
            _audio.Library = Library();
            Assert.That(_audio.Play(SoundId.HitStraw, Vector3.zero), Is.False, "no clip for straw");

            MeleeCombatant walker = Fighter("Walker", new Vector3(0f, 0f, -6f), 0f);
            yield return new WaitForSecondsRealtime(NoticeSeconds);
            for (int i = 0; i < 10; i++)
            {
                walker.transform.position += new Vector3(0f, 0f, 0.3f);
                yield return null;
            }

            Assert.That(_played, Is.Empty);
            Assert.That(_audio.ActiveVoices, Is.Zero);
        }

        [UnityTest]
        public IEnumerator Voices_AreCappedPerKind()
        {
            _audio.Library = Library(SoundId.HitFlesh, SoundId.Block);
            yield return null;
            int flesh = 0;
            for (int i = 0; i < 10; i++)
            {
                if (_audio.Play(SoundId.HitFlesh, Vector3.zero))
                {
                    flesh++;
                }
            }

            Assert.That(flesh, Is.EqualTo(6), "six impacts at once at most");
            Assert.That(_audio.Play(SoundId.Block, Vector3.zero), Is.True, "another kind still plays");
        }

        [UnityTest]
        public IEnumerator ACrowd_IsHeardLessTheFurtherHeGets_AndNotAtAllFarOff()
        {
            _audio.Library = Library(SoundId.CrowdCheer);
            var ear = new GameObject("Ear") { tag = "MainCamera" };
            ear.AddComponent<Camera>();
            _spawned.Add(ear);
            Assert.That(_audio.PlayCrowd(Vector3.zero, new Vector3(0f, 0f, 50f), 1f), Is.True);
            AudioSource voice = _audio.GetComponentInChildren<AudioSource>();
            float atHand = voice.volume, last = atHand;
            foreach (float off in new[] { 40f, 80f })
            {
                ear.transform.position = new Vector3(off, 0f, 25f);
                yield return null;
                Assert.That(voice.volume, Is.LessThan(last * 0.7f).And.GreaterThan(0f), $"while it still plays, {off} m off");
                last = voice.volume;
            }

            ear.transform.position = new Vector3(300f, 0f, 25f);
            yield return null;
            Assert.That(voice.volume, Is.Zero);
            voice.Stop();
            Assert.That(_audio.PlayCrowd(Vector3.zero, new Vector3(0f, 0f, 50f), 1f), Is.False, "nobody hears it");
        }

        [UnityTest]
        public IEnumerator HisOwnBlock_IsHeardThoughAllVoicesAreBusy()
        {
            _audio.Library = Library(SoundId.Block);
            yield return null;
            for (int i = 0; i < 4; i++)
            {
                Assert.That(_audio.Play(SoundId.Block, Vector3.zero), Is.True);
            }

            Assert.That(_audio.Play(SoundId.Block, Vector3.zero), Is.False, "four at once at most");
            Assert.That(_audio.Play(SoundId.Block, Vector3.zero, 1f, 1f, true), Is.True, "his own");
            Assert.That(_audio.ActiveVoices, Is.EqualTo(4), "in place of another");
        }

        [UnityTest]
        public IEnumerator ASidesHorn_SoundsAtHalf_AndAgainAtItsLast()
        {
            _audio.Library = Library(0.05f, SoundId.Horn);
            yield return null;
            var signals = new FightSignals();
            signals.Standing(true, 6, 10, Vector3.zero);
            Assert.That(_played, Is.Empty, "more than half stand");
            signals.Standing(true, 5, 10, Vector3.zero);
            signals.Standing(true, 4, 10, Vector3.zero);
            Assert.That(_played.Count, Is.EqualTo(1), "once at half");
            signals.Standing(true, 2, 10, Vector3.zero);
            signals.Standing(false, 1, 10, Vector3.zero);
            Assert.That(_played.Count, Is.EqualTo(3), "each side at its last");
            yield return new WaitForSeconds(CueTuning.HornAgain + 0.1f);
            signals.Tick();
            signals.Tick();
            Assert.That(_played.Count, Is.EqualTo(5), "and once more for each");
        }

        [UnityTest]
        public IEnumerator OnlyAWearyMan_IsHeardBreathing()
        {
            _audio.Library = Library(0.05f, SoundId.Breath);
            var ear = new GameObject("Ear") { tag = "MainCamera" };
            _spawned.Add(ear);
            ear.AddComponent<Camera>().transform.position = new Vector3(0f, 1.5f, -2f);
            MeleeCombatant man = Fighter("Man", Vector3.zero, 0f);
            yield return new WaitForSecondsRealtime(NoticeSeconds);
            Assert.That(_played, Is.Empty, "fresh");

            man.GetComponent<Stamina>().SetCurrent(0f);
            float until = Time.realtimeSinceStartup + 2f;
            while (!_played.Contains(SoundId.Breath) && Time.realtimeSinceStartup < until)
            {
                yield return null;
            }

            Assert.That(_played, Has.Member(SoundId.Breath), "worn out");
        }

        [UnityTest]
        public IEnumerator Footsteps_FollowTheGroundUnderfoot()
        {
            // Short steps, so earlier steps have finished before the next ones need a voice.
            _audio.Library = Library(0.05f, SoundId.StepSand, SoundId.StepStone);
            MeleeCombatant walker = Fighter("Walker", new Vector3(0f, 0f, -6f), 0f);
            yield return new WaitForSecondsRealtime(NoticeSeconds);
            for (int i = 0; i < 10; i++)
            {
                walker.transform.position += new Vector3(0f, 0f, 0.3f);
                yield return null;
            }

            Assert.That(_played.FindAll(id => id == SoundId.StepSand).Count, Is.GreaterThanOrEqualTo(3), "a step every 0.75 m on sand");
            Assert.That(_played, Has.No.Member(SoundId.StepStone));

            // Let the sand steps finish, so the stone steps have voices free.
            float until = Time.realtimeSinceStartup + 1f;
            while (_audio.ActiveVoices > 0 && Time.realtimeSinceStartup < until)
            {
                yield return null;
            }

            int before = _played.Count;
            walker.transform.position = new Vector3(20f, 0f, -6f);
            yield return null;
            Assert.That(_played.Count, Is.EqualTo(before), "being placed 20 m away is not a step");
            _played.Clear();
            for (int i = 0; i < 10; i++)
            {
                walker.transform.position += new Vector3(0f, 0f, 0.3f);
                yield return null;
            }

            Assert.That(_played.FindAll(id => id == SoundId.StepStone).Count, Is.GreaterThanOrEqualTo(3), "stone underfoot");
            Assert.That(_played, Has.No.Member(SoundId.StepSand));
        }

        /// <summary>A town or an army on the move fills every voice there is for steps and swings.</summary>
        [UnityTest]
        public IEnumerator AmongACrowd_HisOwnStepsAndSwingsAreStillHeard()
        {
            _audio.Library = Library(SoundId.StepSand, SoundId.Whoosh);
            var crowd = new List<MeleeCombatant>();
            for (int i = 0; i < 6; i++)
            {
                crowd.Add(Fighter($"Other {i}", new Vector3(i - 8f, 0f, -6f), 0f));
            }

            MeleeCombatant player = Fighter("Player", new Vector3(5f, 0f, -6f), 0f);
            player.gameObject.AddComponent<PlayerCombatInput>().enabled = false;
            yield return new WaitForSecondsRealtime(NoticeSeconds);

            int steps = 0, swings = 0;
            _audio.Played += (id, at) =>
            {
                bool his = Mathf.Abs(at.x - player.transform.position.x) < 0.5f;
                steps += his && id == SoundId.StepSand ? 1 : 0;
                swings += his && id == SoundId.Whoosh ? 1 : 0;
            };
            foreach (MeleeCombatant other in crowd)
            {
                Assert.That(other.TryStartAttack(SwingDirection.Left), Is.True);
            }

            for (int i = 0; i < 10; i++)
            {
                foreach (MeleeCombatant one in crowd)
                {
                    one.transform.position += new Vector3(0f, 0f, 0.3f);
                }

                yield return null;
                player.transform.position += new Vector3(0f, 0f, 0.3f);
            }

            Assert.That(_played.FindAll(id => id == SoundId.Whoosh).Count, Is.EqualTo(4), "the others fill the voices");
            Assert.That(player.TryStartAttack(SwingDirection.Left), Is.True);
            Assert.That(swings, Is.EqualTo(1), "his own swing");
            Assert.That(steps, Is.GreaterThanOrEqualTo(2), "his own steps, one every 0.75 m");
        }

        [UnityTest]
        public IEnumerator HeldBlock_RingsSteel_AndTheSwingWhooshes()
        {
            _audio.Library = Library(SoundId.Block, SoundId.Whoosh);
            MeleeCombatant a = Fighter("A", Vector3.zero, 0f);
            MeleeCombatant b = Fighter("B", new Vector3(0f, 0f, 0.9f), 180f);
            yield return new WaitForSecondsRealtime(NoticeSeconds); // the audio picks up both fighters

            Assert.That(b.TryStartBlock(), Is.True);
            yield return new WaitForSeconds(0.4f); // past the parry window
            Assert.That(a.TryStartAttack(SwingDirection.Left), Is.True);
            float end = Time.time + 1.5f;
            while (!_played.Contains(SoundId.Block) && Time.time < end)
            {
                yield return null;
            }

            Assert.That(_played, Has.Member(SoundId.Whoosh), "the swing");
            Assert.That(_played, Has.Member(SoundId.Block), "the block");
        }

        /// <summary>A library with a one-second silent clip for each of <paramref name="ids"/>.</summary>
        private SoundLibrary Library(params SoundId[] ids) => Library(1f, ids);

        /// <summary>A library with a silent clip of <paramref name="seconds"/> for each of <paramref name="ids"/>.</summary>
        private SoundLibrary Library(float seconds, params SoundId[] ids)
        {
            var library = ScriptableObject.CreateInstance<SoundLibrary>();
            _spawned.Add(library);
            var entries = new SoundLibrary.Entry[ids.Length];
            for (int i = 0; i < ids.Length; i++)
            {
                AudioClip clip = AudioClip.Create(ids[i].ToString(), Mathf.Max(1, Mathf.RoundToInt(44100 * seconds)), 1, 44100, false);
                _spawned.Add(clip);
                entries[i] = new SoundLibrary.Entry { id = ids[i], clips = new[] { clip }, volume = 0.5f, pitchSpread = 0f };
            }

            library.SetEntries(entries);
            return library;
        }

        private MeleeCombatant Fighter(string name, Vector3 feet, float yaw)
        {
            var go = new GameObject(name);
            _spawned.Add(go);
            go.transform.SetPositionAndRotation(feet, Quaternion.Euler(0f, yaw, 0f));
            var eye = new GameObject("Eye").transform;
            eye.SetParent(go.transform, false);
            eye.localPosition = new Vector3(0f, 1.42f, 0f);
            go.AddComponent<Health>();
            go.AddComponent<Stamina>();
            var torso = new GameObject("Torso");
            torso.transform.SetParent(go.transform, false);
            torso.transform.localPosition = new Vector3(0f, 1.3f, 0f);
            var capsule = torso.AddComponent<CapsuleCollider>();
            capsule.radius = 0.2f;
            capsule.height = 0.8f;
            capsule.isTrigger = true;
            torso.AddComponent<HitZone>();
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
