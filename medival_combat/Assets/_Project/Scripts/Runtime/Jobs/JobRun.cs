using System.Linq;
using MedievalCombat.App;
using MedievalCombat.Arena;
using MedievalCombat.Battles;
using MedievalCombat.Career;
using MedievalCombat.Combat;
using MedievalCombat.Invasions;
using MedievalCombat.Modes;
using UnityEngine;

namespace MedievalCombat.Jobs
{
    /// <summary>
    /// Sees a job through in the scene it is done in: counts what the player does, and settles it when the
    /// fight is decided. Put there by <see cref="Duty"/>.
    /// </summary>
    public sealed class JobRun : MonoBehaviour
    {
        private MeleeCombatant _player;
        private DuelMatch _duel;
        private BattleMatch _battle;
        private Invasion _invasion;

        private void Awake()
        {
            if (Duty.Job.IsVenture)
            {
                Venture.TakeTheField(Duty.Job);
            }
        }

        private void Start()
        {
            var controls = FindAnyObjectByType<PlayerCombatInput>();
            _player = controls != null ? controls.GetComponent<MeleeCombatant>() : null;
            var pause = FindAnyObjectByType<PauseMenu>();
            if (pause != null)
            {
                pause.LeaveBy("放棄任務", Duty.GoHome, studio: false);
            }

            if (Duty.Job.Kind == JobKind.Defence)
            {
                gameObject.AddComponent<DefenceRun>();
                return;
            }

            if (Duty.Job.Kind == JobKind.Camp)
            {
                gameObject.AddComponent<CampRun>();
                return;
            }

            if (Duty.Job.Kind == JobKind.Patrol)
            {
                gameObject.AddComponent<PatrolRun>();
                return;
            }

            if (Duty.Job.Kind == JobKind.Race)
            {
                gameObject.AddComponent<RaceRun>();
                return;
            }

            if (Duty.Job.Kind == JobKind.Scouts)
            {
                gameObject.AddComponent<SweepRun>();
                return;
            }

            if (Duty.Job.Kind == JobKind.March)
            {
                gameObject.AddComponent<MarchRun>();
                return;
            }

            if (Duty.Job.Kind == JobKind.Campaign)
            {
                gameObject.AddComponent<CampaignRun>();
                return;
            }

            if (Duty.Job.Kind == JobKind.Escort)
            {
                gameObject.AddComponent<EscortRun>();
                return;
            }

            if (Duty.Job.Kind == JobKind.BowDuel)
            {
                gameObject.AddComponent<BowDuelRun>();
                return;
            }

            if (Duty.Job.Kind == JobKind.Butts)
            {
                gameObject.AddComponent<ButtsRun>();
                return;
            }

            if (Duty.Job.Kind == JobKind.Joust)
            {
                gameObject.AddComponent<JoustRun>();
                return;
            }

            if (Duty.Job.Kind == JobKind.Lesson)
            {
                TakeLesson();
                return;
            }

            _invasion = Invasion.Active;
            if (_invasion != null)
            {
                gameObject.AddComponent<Tally>().Keep(Duty.Score, _invasion.Player, man => man.Side == Sides.Second)
                    .With(() => _invasion.Current == Invasion.State.DrawingUp ? null : _invasion.Garrison.His.Members.Concat(_invasion.Garrison.Hired?.Members ?? new AI.DuelistBrain[0]).Select(brain => brain.GetComponent<MeleeCombatant>()));
                _invasion.Decided += OnInvasionOver;
                if (pause != null)
                {
                    pause.LeaveBy("結束任務，領報酬", EndTheInvasion, studio: false, WhatLeavingMeans);
                }

                return;
            }

            _battle = BattleMatch.Active;
            if (_battle != null)
            {
                gameObject.AddComponent<Tally>().Keep(Duty.Score, _battle.Player, IsSoldierOfTheirs)
                    .With(() => !Duty.Job.HasMates || _battle.Current == BattleMatch.State.DrawingUp ? null : _battle.Men(true));
                _battle.Decided += OnBattleDecided;
                return;
            }

            _duel = FindAnyObjectByType<DuelMatch>();
            if (_duel != null)
            {
                gameObject.AddComponent<Tally>().Keep(Duty.Score, _player, man => _duel.Opponent != null && man.gameObject == _duel.Opponent.gameObject);
                _duel.Decided += OnDuelDecided;
            }
        }

        /// <summary>What somebody who shows him how is worth, in points of the skill.</summary>
        private const float LessonIsWorth = 150f;

        private static Skill Teaches(int drill) => drill switch
        {
            1 => Skill.Bow,
            2 or 3 => Skill.Riding,
            _ => Skill.OneHanded,
        };

        private void TakeLesson()
        {
            var lessons = FindAnyObjectByType<TrainingLessons>();
            int drill = Duty.Job.Lesson;
            lessons.Assigned = drill;
            var screen = gameObject.AddComponent<SettlementScreen>();
            lessons.Learned += done =>
            {
                if (done == drill && screen.Settlement == null)
                {
                    Duty.Score.Practice[(int)Teaches(drill)] += LessonIsWorth;
                    screen.Show(Settlement.Of(true, true, "訓練完成", Duty.Job.Title + "，學會了"));
                }
            };
        }

        private void OnDestroy()
        {
            if (_duel != null)
            {
                _duel.Decided -= OnDuelDecided;
            }

            if (_battle != null)
            {
                _battle.Decided -= OnBattleDecided;
            }

            if (_invasion != null)
            {
                _invasion.Decided -= OnInvasionOver;
            }
        }

        /// <summary>If the city is not held to the end: he has held out long enough to be paid in full (s).</summary>
        private const float LongEnough = 300f;

        /// <summary>He goes when he likes, and is paid for what he has done. Before they are drawn up there is nothing to be paid for.</summary>
        private void EndTheInvasion()
        {
            if (_invasion.Current == Invasion.State.DrawingUp)
            {
                Duty.GoHome();
                return;
            }

            _invasion.GiveUp();
        }

        private string WhatLeavingMeans()
        {
            if (_invasion.Current == Invasion.State.DrawingUp)
            {
                return "他們還沒來。現在走，沒有報酬。";
            }

            return _invasion.Held < LongEnough
                ? "城還沒守住，現在走算失敗。殺敵、傷害和元老的錢照給。"
                : "你撐滿五分鐘了，現在走也算完成。" + (_invasion.Player.IsDead ? "" : $"只是沒有打到最後的 {Duty.Job.Survival} 枚。");
        }

        private void OnInvasionOver()
        {
            bool won = _invasion.IsWon, done = won || _invasion.Held >= LongEnough;
            int left = _invasion.Senators.Left;
            Duty.Score.Senators = _invasion.Senators.Score;
            bool best = PlayerCareer.Current.Remember(_invasion.Plan.Post.Id, Mathf.FloorToInt(_invasion.Held), Duty.Score.Senators, Duty.Score.Kills);
            string says = won ? $"日耳曼人全倒下了，還有 {left} 位元老活著" : left > 0 ? $"你離開時，還有 {left} 位元老活著" : "最後一位元老也死了，日耳曼人帶著戰利品走了";
            gameObject.AddComponent<SettlementScreen>().Show(Settlement.Of(done, (won || left == 0) && !_invasion.Player.IsDead, won ? "城守住了" : $"你撐了 {InvasionHud.Clock(_invasion.Held)}",
                says + (won ? "" : done ? "。你撐滿五分鐘，算完成" : "。撐滿五分鐘才算完成") + (done && best ? "。這是你守這裡最久的一次" : "")));
        }

        /// <summary>Nobody is paid for those who only live in the fortress.</summary>
        private bool IsSoldierOfTheirs(MeleeCombatant man) => _battle.Men(false).Contains(man) && !_battle.Civilians.Contains(man);

        private void OnBattleDecided(bool won)
        {
            bool alive = !_battle.Player.IsDead;
            if (Duty.Job.IsFriendly)
            {
                bool fists = _battle.Plan.Bout.Fists;
                if (won && !fists)
                {
                    PlayerCareer.Current.Beat(_battle.Plan.Bout.Rivals.Select(foe => foe.Look));
                }

                bool free = _battle.Plan.Bout.FreeForAll;
                _battle.Settlement = Settlement.Of(won, alive, free ? won ? "你站到了最後" : "你倒下了" : won ? "你們贏了" : "你們輸了", fists
                    ? won ? "酒館裡的人又叫又跳，有人請你喝一杯" : "你躺在地上，聽見別人在數你的賭注"
                    : won ? "他們拍拍身上的土站起來，記住了你的名字" : "有人伸手把你拉起來：「再練練。」");
                return;
            }

            _battle.Settlement = Settlement.Of(won, alive, won ? "任務完成" : "任務失敗",
                !won ? "我方打輸了" : alive ? $"我方贏了，還有 {_battle.Standing(true)} 人站著" : "你倒下了，但我方贏了");
        }

        private void OnDuelDecided(bool won)
        {
            if (won && !Duty.IsLastRound)
            {
                _duel.Settlement = Settlement.Between($"第 {Duty.Round + 1} 場贏了", $"還有 {Duty.Job.Rounds.Length - Duty.Round - 1} 場。輸掉任何一場就結束");
                return;
            }

            _duel.Settlement = Settlement.Of(won, !_player.IsDead,
            won ? "任務完成" : "任務失敗", won ? Duty.Job.Title + "，解決了" : _duel.PlayerLeft ? "你走進閘門，離開了比賽" : "你倒下了，有人把你抬回城裡");
        }
    }
}
