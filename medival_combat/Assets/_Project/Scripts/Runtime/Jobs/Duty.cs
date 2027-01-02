using System;
using System.Linq;
using MedievalCombat.App;
using MedievalCombat.Battles;
using MedievalCombat.Career;
using MedievalCombat.Invasions;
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
        private static (Vector3 at, float yaw)? _place, _from;

        /// <summary>The job he is on; null while he only walks about.</summary>
        public static Job Job { get; private set; }
        /// <summary>The scene where he took it, and comes back to.</summary>
        public static string Town { get; private set; } = GameScenes.TownExplore;
        /// <summary>Which round of a tournament this is, from 0.</summary>
        public static int Round { get; private set; }
        /// <summary>Whom he meets in this round; null where he meets more than one.</summary>
        public static Foe Foe => Job == null ? null : Job.Rounds != null ? Job.Rounds[Round] : Job.Foe;
        public static bool IsLastRound => Job?.Rounds == null || Round >= Job.Rounds.Length - 1;
        /// <summary>How well his enemies fight; those on his side always fight as picked in the arena.</summary>
        public static DuelDifficulty Difficulty => Job != null && Job.Easy ? DuelDifficulty.Easy : DuelSettings.Difficulty;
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
            Nourishment.Forget();
            Job = null;
            _place = _from = null;
            Await(null);
        }

        /// <summary>Takes this job and goes where it is done.</summary>
        /// <param name="post">Of an invasion: the place he wants to hold.</param>
        public static void Accept(Job job, Post post = null)
        {
            Town = SceneManager.GetActiveScene().name;
            PlayerCareer.OnDuty = true;
            Job = job;
            Round = 0;
            Score = new Score();
            _place = Expedition.StartOf(job);
            _from = job.IsFriendly ? WhereHeStands() : null;
            if (job.Kind is JobKind.Battle or JobKind.Bout)
            {
                BattleMatch.Prepare(Plan(job));
            }
            else if (job.Kind == JobKind.Invasion)
            {
                Stock stock = Stock.Found;
                (Foe[] hired, Action<int, Combat.MeleeCombatant> came) = Company.Called(false);
                Invasion.Prepare(new InvasionPlan
                {
                    Post = post ?? Posts.All[0], Player = PlayerCareer.Current.Pick(stock.Soldiers, stock.Weapons, stock.Mounts), Difficulty = Difficulty,
                    FighterPrefab = stock.FighterPrefab, Soldiers = stock.Soldiers, Weapons = stock.Weapons, Mounts = stock.Mounts,
                    Hired = hired, HiredCame = came,
                });
            }

            GoTo(job.Scene);
        }

        /// <summary>The next man of the tournament. What he has done so far counts on.</summary>
        public static void NextRound()
        {
            if (Job == null || _awaited != null)
            {
                return; // he pressed twice: on the way already
            }

            Round++;
            GoTo(Job.Scene);
        }

        /// <summary>From a fight among friends he comes back to where he was asked.</summary>
        private static (Vector3 at, float yaw)? WhereHeStands()
        {
            var player = UnityEngine.Object.FindAnyObjectByType<Combat.PlayerCombatInput>();
            return player != null ? (player.transform.position, player.transform.eulerAngles.y) : null;
        }

        private static BattlePlan Plan(Job job)
        {
            Stock stock = Stock.Found;
            FighterPick player = PlayerCareer.Current.Pick(stock.Soldiers, stock.Weapons, stock.Mounts);
            if (job.Bout != null)
            {
                player.Mount = 0; // on their own feet, all of them
                if (job.Bout.Fists)
                {
                    player.TakeWeapon(stock.Weapons, Mathf.Max(0, stock.Weapons.Find(FriendlyBout.BareHands)));
                    player.Shield = 0;
                }
            }

            (Foe[] hired, Action<int, Combat.MeleeCombatant> came) = job.Kind == JobKind.Battle ? Company.Called(job.Field == DuelField.Fortress ? false : null) : (null, null);
            return new BattlePlan
            {
                Hired = hired, HiredCame = came,
                Field = job.Field, Player = player, Bout = job.Bout,
                MySize = job.Bout != null ? job.Bout.Mates.Length + 1 : job.Mine, TheirSize = job.Bout != null ? job.Bout.Rivals.Length : job.Theirs, MyShares = job.Shares, TheirShares = job.Shares,
                Attackers = job.Attacks ? job.Mine : job.Theirs, Defenders = job.Attacks ? job.Theirs : job.Mine,
                Civilians = job.Civilians, KeepGuards = BattleSettings.KeepGuards(job.Attacks ? job.Theirs : job.Mine), PlayerAttacks = job.Attacks, AgainstBandits = job.Bandits,
                FighterPrefab = stock.FighterPrefab, Soldiers = stock.Soldiers, Weapons = stock.Weapons, Mounts = stock.Mounts,
            };
        }

        /// <summary>Done, given up or failed: back to the town.</summary>
        public static void GoHome()
        {
            if (Job == null || _awaited != null)
            {
                return; // on the way already
            }

            Company.CountTheFallen(); // he may have given up when they were dead
            if (_from != null)
            {
                (_place, _from) = (_from, null);
            }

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
