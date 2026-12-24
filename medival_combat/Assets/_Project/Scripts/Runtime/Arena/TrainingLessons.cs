using MedievalCombat.App;
using MedievalCombat.Combat;
using MedievalCombat.UI;
using UnityEngine;

namespace MedievalCombat.Arena
{
    /// <summary>
    /// The five drills on the training ground. E on a board starts one; a large Song line at
    /// the bottom says what to do. Progress is remembered, and the settings' hint reset
    /// clears it. Lessons can be repeated or skipped.
    /// </summary>
    [DefaultExecutionOrder(-70)]
    public sealed class TrainingLessons : MonoBehaviour
    {
        public const string PrefsKey = "MedievalCombat.TrainingLessons";

        private static readonly string[] Names = { "近戰", "遠攻", "騎槍", "騎射", "單挑" };
        private static readonly string[] Steps =
        {
            "拿近戰武器，打倒木樁或陪練",
            "從武器架拿弓，到射箭欄射中任一箭靶",
            "騎上坐騎，平舉騎槍撞倒木樁",
            "騎在坐騎上，拿弓射中箭靶",
            "看著一位教官按 E，在繩圈裡打倒他",
        };

        private TrainingLessonBoard[] _boards = System.Array.Empty<TrainingLessonBoard>();
        private MeleeCombatant _player;
        private int _active = -1;
        private GUIStyle _style;
        private float _doneUntil = float.NegativeInfinity;

        public static string NameOf(int lesson) =>
            lesson >= 0 && lesson < Names.Length ? Names[lesson] : string.Empty;

        public static bool IsDone(int lesson) => (PlayerPrefs.GetInt(PrefsKey, 0) & (1 << lesson)) != 0;

        public static void Forget()
        {
            PlayerPrefs.DeleteKey(PrefsKey);
            PlayerPrefs.Save();
        }

        public string TraitOf(int lesson)
        {
            if (IsDone(lesson))
            {
                return "已練過";
            }

            return NextUnfinished() == lesson ? "下一課" : null;
        }

        private void Awake()
        {
            _boards = FindObjectsByType<TrainingLessonBoard>(FindObjectsInactive.Exclude);
            foreach (TrainingLessonBoard board in _boards)
            {
                board.Bind(this);
            }
        }

        private void Start()
        {
            var input = FindAnyObjectByType<PlayerCombatInput>();
            _player = input != null ? input.GetComponent<MeleeCombatant>() : null;
            MeleeCombatant.AnyHitLanded += OnHit;
            foreach (Health health in FindObjectsByType<Health>(FindObjectsInactive.Exclude))
            {
                health.Died += OnDied;
            }

            RefreshBoards();
        }

        private void OnDestroy()
        {
            MeleeCombatant.AnyHitLanded -= OnHit;
            foreach (Health health in FindObjectsByType<Health>(FindObjectsInactive.Exclude))
            {
                if (health != null)
                {
                    health.Died -= OnDied;
                }
            }
        }

        public void Begin(int lesson)
        {
            if (lesson < 0 || lesson >= Names.Length)
            {
                return;
            }

            _active = lesson;
            _doneUntil = float.NegativeInfinity;
            RefreshBoards();
        }

        private void OnHit(MeleeCombatant attacker, HitInfo hit, HitZone zone)
        {
            if (_player == null || attacker != _player || _active < 0 || zone == null)
            {
                return;
            }

            TrainingDummy dummy = zone.GetComponentInParent<TrainingDummy>();
            if (dummy == null)
            {
                return;
            }

            bool bow = hit.Weapon != null && hit.Weapon.IsBow;
            bool mounted = _player.Ride != null;
            bool archeryTarget = dummy.name.StartsWith("Target_");
            if (_active == 1 && bow && archeryTarget)
            {
                Finish();
            }
            else if (_active == 3 && bow && mounted && archeryTarget)
            {
                Finish();
            }
        }

        private void OnDied(Health health, HitInfo hit)
        {
            if (_player == null || _active < 0 || hit.Attacker != _player.gameObject)
            {
                return;
            }

            bool bow = hit.Weapon != null && hit.Weapon.IsBow;
            bool mounted = _player.Ride != null;
            TrainingDummy dummy = health.GetComponent<TrainingDummy>();
            SparringPartner sparring = health.GetComponent<SparringPartner>();
            TrainingInstructor instructor = health.GetComponent<TrainingInstructor>();

            if (_active == 0 && !bow && (dummy != null || sparring != null))
            {
                Finish();
            }
            else if (_active == 2 && mounted && hit.Kind == AttackKind.Lance && dummy != null)
            {
                Finish();
            }
            else if (_active == 4 && instructor != null)
            {
                Finish();
            }
        }

        private void Finish()
        {
            if (_active < 0)
            {
                return;
            }

            PlayerPrefs.SetInt(PrefsKey, PlayerPrefs.GetInt(PrefsKey, 0) | (1 << _active));
            PlayerPrefs.Save();
            _doneUntil = Time.time + 4f;
            _active = -1;
            RefreshBoards();
        }

        private int NextUnfinished()
        {
            for (int i = 0; i < Names.Length; i++)
            {
                if (!IsDone(i))
                {
                    return i;
                }
            }

            return -1;
        }

        private void RefreshBoards()
        {
            int next = NextUnfinished();
            foreach (TrainingLessonBoard board in _boards)
            {
                if (board == null)
                {
                    continue;
                }

                string words = IsDone(board.Lesson) ? "已練過" : NameOf(board.Lesson);
                board.Show(words, board.Lesson == next);
            }
        }

        private void OnGUI()
        {
            if (GamePause.IsPaused)
            {
                return;
            }

            string line = null;
            if (_active >= 0)
            {
                line = Steps[_active];
            }
            else if (Time.time < _doneUntil)
            {
                line = "已練過";
            }

            if (line == null || Event.current.type != EventType.Repaint)
            {
                return;
            }

            MenuStyle.Fit();
            if (_style == null || _style.font != MenuStyle.RowOn.font)
            {
                _style = new GUIStyle(MenuStyle.RowOn) { fontSize = 32, alignment = TextAnchor.MiddleCenter };
            }

            MenuStyle.Word(new Rect(0f, MenuStyle.Height - 170f, MenuStyle.Width, 50f), line, _style);
        }
    }
}
