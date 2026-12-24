using MedievalCombat.Lobby;
using UnityEngine;

namespace MedievalCombat.Arena
{
    /// <summary>
    /// A lesson board by the milestone. Looking shows the drill; E starts it. A finished
    /// board says 已練過, and the next unfinished board is marked.
    /// </summary>
    public sealed class TrainingLessonBoard : Spot
    {
        [SerializeField] private int lesson;
        [SerializeField] private TextMesh face;
        [SerializeField] private GameObject mark;

        private TrainingLessons _lessons;

        public int Lesson => lesson;

        public void Configure(int index, TextMesh text, GameObject nextMark)
        {
            lesson = index;
            face = text;
            mark = nextMark;
        }

        public void Bind(TrainingLessons lessons) => _lessons = lessons;

        public void Show(string words, bool next)
        {
            if (face != null)
            {
                face.text = words;
            }

            if (mark != null)
            {
                mark.SetActive(next);
            }
        }

        public override Vector3 Point => transform.position + Vector3.up * 1.45f;
        public override float Size => 0.4f;
        public override float Reach => 14f;
        public override float NameHeight => 0.7f;
        public override string Title => TrainingLessons.NameOf(lesson);
        public override string Trait => _lessons != null ? _lessons.TraitOf(lesson) : null;
        public override string MineVerb => "開始";

        public override void UseMine() => _lessons?.Begin(lesson);
    }
}
