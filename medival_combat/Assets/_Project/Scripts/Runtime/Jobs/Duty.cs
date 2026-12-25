using System;
using MedievalCombat.App;
using MedievalCombat.Career;
using MedievalCombat.Modes;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace MedievalCombat.Jobs
{
    /// <summary>
    /// The player's way as a sellsword from scene to scene: the town he is in, the job he is on, and back again.
    /// Between jobs <see cref="Job"/> is null. In the arena all of it is over (<see cref="End"/>).
    /// </summary>
    public static class Duty
    {
        private static string _awaited;
        private static (Vector3 at, float yaw)? _place;

        /// <summary>The job he is on; null while he only walks about.</summary>
        public static Job Job { get; private set; }
        /// <summary>The scene where he took it, and comes back to.</summary>
        public static string Town { get; private set; } = GameScenes.TownExplore;
        /// <summary>What he has done on it so far.</summary>
        public static Score Score { get; private set; } = new Score();

        /// <summary>How another scene is gone to; replaced by tests.</summary>
        public static Action<string> Travel { get; set; } = Blink.Into;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetOnDomainLoad()
        {
            End();
            Town = GameScenes.TownExplore;
            Travel = Blink.Into;
        }

        /// <summary>From now on he has only what he owns. The scene to go to.</summary>
        public static string Begin(string town)
        {
            End();
            PlayerCareer.OnDuty = true;
            return Town = town;
        }

        /// <summary>Back in the arena, where everything is free.</summary>
        public static void End()
        {
            PlayerCareer.OnDuty = false;
            Job = null;
            _place = null;
            Await(null);
        }

        /// <summary>Takes this job and goes where it is done.</summary>
        public static void Accept(Job job)
        {
            PlayerCareer.OnDuty = true;
            Job = job;
            Score = new Score();
            _place = null;
            GoTo(DuelSettings.SceneOf(job.Field));
        }

        /// <summary>Done, given up or failed: back to the town.</summary>
        public static void GoHome()
        {
            Job = null;
            Await(null);
            Travel(Town);
        }

        private static void GoTo(string scene)
        {
            Await(scene);
            Travel(scene);
        }

        private static void Await(string scene)
        {
            _awaited = scene;
            SceneManager.sceneLoaded -= OnSceneLoaded;
            if (scene != null)
            {
                SceneManager.sceneLoaded += OnSceneLoaded;
            }
        }

        /// <summary>After the Awake of what is in the scene and before its Start.</summary>
        private static void OnSceneLoaded(Scene scene, LoadSceneMode mode)
        {
            bool there = scene.name == _awaited;
            Await(null);
            if (Job == null || !there)
            {
                return;
            }

            var go = new GameObject("Job");
            SceneManager.MoveGameObjectToScene(go, scene);
            go.AddComponent<JobRun>();
        }

        /// <summary>The next time he comes into a scene he stands here: he only changed his clothes.</summary>
        public static void ComeBackHere(Vector3 at, float yaw) => _place = (at, yaw);

        public static bool TakePlace(out Vector3 at, out float yaw)
        {
            (at, yaw) = _place ?? default;
            bool there = _place != null;
            _place = null;
            return there;
        }
    }
}
