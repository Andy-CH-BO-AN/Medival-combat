using MedievalCombat.App;
using MedievalCombat.Arena;
using MedievalCombat.Career;
using MedievalCombat.Combat;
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

            if (Duty.Job.Kind == JobKind.Lesson)
            {
                TakeLesson();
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
        }

        private void OnDuelDecided(bool won) => _duel.Settlement = Settlement.Of(won, !_player.IsDead,
            won ? "任務完成" : "任務失敗", won ? Duty.Job.Title + "，解決了" : "你倒下了，有人把你抬回城裡");
    }
}
