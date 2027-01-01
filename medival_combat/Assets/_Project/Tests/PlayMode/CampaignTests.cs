using System.Collections;
using System.IO;
using System.Linq;
using System.Runtime.CompilerServices;
using MedievalCombat.AI;
using MedievalCombat.App;
using MedievalCombat.Arena;
using MedievalCombat.Battles;
using MedievalCombat.Career;
using MedievalCombat.Combat;
using MedievalCombat.Jobs;
using MedievalCombat.Modes;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;

namespace MedievalCombat.Tests
{
#if UNITY_EDITOR
    /// <summary>Three hundred against five hundred before the gates of Rome.</summary>
    public class CampaignTests
    {
        private Scene _scene;
        private string _career;

        [SetUp]
        public void OwnCareer()
        {
            _career = Path.Combine(Application.temporaryCachePath, "CampaignTests-" + System.Guid.NewGuid().ToString("N"));
            PlayerCareer.Current = new PlayerCareer(new CareerFile(Path.Combine(_career, "career.json")));
        }

        [UnityTearDown]
        public IEnumerator TearDown()
        {
            TestClock.Restore();
            GamePause.Reset();
            Duty.End();
            Duty.Travel = Blink.Into;
            Cursor.lockState = CursorLockMode.None;
            if (_scene.isLoaded)
            {
                yield return SceneManager.UnloadSceneAsync(_scene);
            }

            NavGround.Clear();
            PlayerCareer.Current = null;
            if (Directory.Exists(_career))
            {
                Directory.Delete(_career, true);
            }
        }

        // Long, but there is only one of it: sixty riders have to get out of the city through four lanes, and then 300 metres on.
        [UnityTest]
        public IEnumerator FromTheArenaOutOfTheGate_TheyDrawUp_GatherBeforeTheEnemyAndCharge_AndItIsDoneOnceHeIsHome()
        {
            Job job = JobBook.Find("march_rome");
            Assert.That((job.Mine, job.Theirs), Is.EqualTo((300, 500)));
            job = job.With(60, null); // the same army with smaller squads
            yield return SetOut(job);
            var campaign = Object.FindAnyObjectByType<CampaignRun>();
            yield return Until(() => campaign.IsReady, 240f);
            MeleeCombatant player = Object.FindAnyObjectByType<PlayerCombatInput>().GetComponent<MeleeCombatant>();
            Assert.That(campaign.Now, Is.EqualTo(CampaignRun.Stage.Speech));
            Assert.That(campaign.Mates.Append(player).Count(IsOnTheSand), Is.EqualTo(campaign.Mates.Count + 1), "he hears the senator with the officers and the heavy ones");
            yield return Until(() => campaign.IsRaised, 120f);
            Assert.That((campaign.Mates.Count, campaign.EnemiesStanding), Is.EqualTo((job.Mine - 1, job.Theirs)));
            Assert.That(campaign.Mates.Select(man => man.Ride), Is.All.Not.Null, "horses only");
            Assert.That(campaign.Enemies.Count(man => man.Ride != null), Is.EqualTo(job.Theirs / 5), "one in five of theirs rides");

            player.Ride.Motor.Place(CampaignRun.Gate + Vector3.up * 0.1f, 0f); // he has heard enough
            yield return Until(() => campaign.Now == CampaignRun.Stage.Advancing, 240f);
            Assert.That(campaign.Mates.Count(IsOutside), Is.GreaterThanOrEqualTo(campaign.Mates.Count * 9 / 10), "all four lanes led out of the gate");
            yield return Until(() => campaign.Now == CampaignRun.Stage.Charging, 150f);
            Assert.That(campaign.EnemiesStanding, Is.EqualTo(job.Theirs), "nobody rides at them alone");
            Assert.That(campaign.Mates.Count(man => Vector3.Distance(man.transform.position, CampaignRun.Gathering) < 120f), Is.GreaterThanOrEqualTo(campaign.Mates.Count * 4 / 5), "most have come when they charge");

            foreach (MeleeCombatant man in campaign.Enemies.ToArray())
            {
                Fell(man);
            }

            yield return Until(() => campaign.Now == CampaignRun.Stage.GoingHome, 5f);
            Assert.That(campaign.IsOver, Is.False, "he is not home yet: he stands at the gate");
            player.Ride.Motor.Place(CampaignRun.Home + Vector3.up * 0.1f, 0f);
            yield return Until(() => campaign.IsOver, 3f);
            Assert.That(PlayerCareer.Current.HasDone(job.Id), Is.True);
        }

        private static bool IsOnTheSand(MeleeCombatant man)
        {
            Vector3 at = man.transform.position;
            float x = at.x / ColosseumLayout.ArenaA, z = at.z / ColosseumLayout.ArenaB;
            return x * x + z * z < 1f;
        }

        private static bool IsOutside(MeleeCombatant man)
        {
            RomanCityLayout.Locate(man.transform.position.x, man.transform.position.z, out _, out float far);
            return far > RomanCityLayout.WallD;
        }

        private static void Fell(MeleeCombatant man) =>
            man.Health.ApplyHit(new HitInfo(BodyZone.Torso, 10000f, true, man.transform.position + Vector3.up, Vector3.back, 5f, null, null));

        /// <summary>He takes the job, and is where it is done.</summary>
        private IEnumerator SetOut(Job job)
        {
            Duty.Travel = _ => { };
            Duty.Accept(job);
            string path = $"Assets/_Project/Scenes/{job.Scene}.unity";
            yield return UnityEditor.SceneManagement.EditorSceneManager.LoadSceneAsyncInPlayMode(path, new LoadSceneParameters(LoadSceneMode.Additive));
            _scene = SceneManager.GetSceneByPath(path);
            TestClock.Fast();
            yield return null;
        }

        private static IEnumerator Until(System.Func<bool> done, float within, [CallerLineNumber] int line = 0)
        {
            float end = Time.time + within;
            while (!done() && Time.time < end)
            {
                yield return null;
            }

            Assert.That(done(), Is.True, $"in time: what line {line} waits for");
        }
    }
#endif
}
